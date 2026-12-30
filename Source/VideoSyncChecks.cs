using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using MusicBeePlugin;

static class VideoSyncChecks
{
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public;
    static readonly Type View=typeof(Plugin.KaraokeLyricsControl);
    static readonly Type Window=View.GetNestedType("SyncedVideoWindow",Flags);
    static object Read(object x,string field) => x.GetType().GetField(field,Flags).GetValue(x);
    static void Set(object x,string field,object value) => x.GetType().GetField(field,Flags).SetValue(x,value);
    static object Call(object x,string name,params object[] args) => x.GetType().GetMethod(name,Flags).Invoke(x,args);
    static int count, time=1250, seeks;
    static bool playing;
    static void Check(bool ok,string label) { if(!ok)throw new Exception(label); count++;Console.WriteLine("PASS "+label); }
    static void Wait(Func<bool> done,int timeout=8000)
    {
        var until=DateTime.UtcNow.AddMilliseconds(timeout);
        while(!done()) { Application.DoEvents(); Thread.Sleep(20); if(DateTime.UtcNow>until) throw new TimeoutException(); }
    }
    static bool Local(string path) => (bool)View.GetMethod("IsLocalSyncPath",Flags).Invoke(null,new object[]{path});
    static string MediaUrl(string path) => (string)Window.GetMethod("MediaUrl",Flags).Invoke(null,new object[]{path,1});
    static string Script(object core,string source)
    {
        var task=(Task<string>)Call(core,"ExecuteScriptAsync",source);
        Wait(()=>task.IsCompleted);
        return task.Result;
    }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            var dir=Path.Combine(Path.GetTempPath(),"sync-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var api=new Plugin.MusicBeeApiInterface {
                Player_GetPosition=()=>time, NowPlaying_GetDuration=()=>3000, Player_SetPosition=p=>{seeks++;return true;},
                Player_GetPlayState=()=>playing?Plugin.PlayState.Playing:Plugin.PlayState.Paused };
            using var host=new Form { Location = new Point(-12000,-12000), StartPosition=FormStartPosition.Manual,
                ShowInTaskbar=false, Opacity=0, ClientSize=new Size(700,550) };
            using var view=new Plugin.KaraokeLyricsControl(api){CacheFolder=dir,Dock=DockStyle.Fill};
            host.Controls.Add(view);host.Show();((System.Windows.Forms.Timer)Read(view,"timer")).Stop();
            view.SetTrackIdentity("sync-test");view.SetTrackHeader("Sample","Signal");
            var doc=new Plugin.LyricsDocument { IsSynced=true };
            doc.Lines.Add(new Plugin.LyricLine { StartMs=1000,EndMs=2000,Text="Open water" });
            doc.Lines.Add(new Plugin.LyricLine { StartMs=2200,EndMs=2500,Text="[Chorus]" });
            view.SetLyrics(doc); Set(view,"lyricOffsetMs",250);
            string Caption(int position) => (string)Call(view,"SyncCaption",position);
            Check(Caption(749)==""&&Caption(750)=="Open water","Captions respect the lyric offset");
            Check(Caption(1750)==""&&Caption(2000)=="","Gaps and headings stay hidden");
            Set(view,"memoryMode",true); Check(Caption(1000)=="","Memory practice suppresses video captions");
            Set(view,"memoryMode",false);
            Check(!Local("https://example.invalid")&&!Local(@"\\server\file.mp4")&&!Local("file:sample"),"Web and UNC paths rejected");
            string page=(string)Window.GetField("Page",Flags).GetRawConstantValue();
            string url=MediaUrl("a '#' & 100%.mp4");
            Check(url.Contains("%23")&&url.Contains("%25")&&!url.Contains("100%.mp4"),"Filename escaped for the local origin");
            Check(page.Contains("default-src 'none'")&&page.Contains("<video muted")&&page.Contains("cc.textContent=line"),"Offline policy, muted video and text-only captions");
            Form NewWindow(string file) => (Form)Activator.CreateInstance(Window,Flags,null,
                new object[]{view,Path.Combine(dir,file),new Func<bool>(()=>true)},null);
            var window=NewWindow("unused.mp4");
            Set(view,"syncedVideo",window);
            Check(!(bool)Window.GetProperty("Follow",Flags).GetValue(window,null),"Auto is opt-in");
            Call(window,"Adjust",1); Check((int)Read(window,"offset")==250,"Video offset advances independently");
            Call(window,"Adjust",0); Call(window,"Adjust",-1);
            Check((int)Read(window,"offset")==-250&&(int)Read(view,"lyricOffsetMs")==250,"Video offset leaves lyric calibration unchanged");
            Call(window,"ToggleCaptions");Check(!(bool)Read(window,"showCaptions"),"Caption toggle");
            Call(view,"StopSyncedVideo"); Check(Read(view,"syncedVideo")==null&&window.IsDisposed,"Closing releases the player");
            using(var restored=NewWindow("unused.mp4"))
            using(var other=NewWindow("different.mp4"))
            {
                Check((int)Read(restored,"offset")==-250&&(int)Read(other,"offset")==0,"Video offsets persist separately");
                Call(restored,"Adjust",0);
                using var reset=NewWindow("unused.mp4");
                Check((int)Read(reset,"offset")==0,"Reset is remembered");
                File.WriteAllText((string)Read(reset,"offsetPath"),"-9999999");
                using var bad=NewWindow("unused.mp4");
                Check((int)Read(bad,"offset")==0,"Corrupt video offset ignored");
            }
            Check(page.Contains("img-src data:")&&page.Contains("animation-play-state:paused")&&page.Contains(".still video"),
                "Cover art stays in memory and motion can be disabled");
            // An optional test run can pass a copy of the original silent 320x180 three-second test pattern.
            if(args.Length>0 && Path.GetFileName(args[0])=="Video_Test.mp4" && File.Exists(args[0]))
            {
                var library=Directory.CreateDirectory(Path.Combine(dir,"videos")).FullName;
                var sub=Directory.CreateDirectory(Path.Combine(library,"nested")).FullName;
                var fixture=Path.Combine(library,"Sample - Signal.mp4");
                File.Copy(args[0],fixture);File.Copy(args[0],Path.Combine(sub,"Sample - Morning.mp4"));
                File.WriteAllText(Path.Combine(dir,"video-library-folder.txt"),library);
                Call(view,"WatchInSync");
                Wait(()=>Read(view,"syncedVideo")!=null);
                var player=(Form)Read(view,"syncedVideo");
                player.Opacity=0; player.Location=new Point(-12000,-12000);
                try
                {
                    Wait(()=>Read(player,"core")!=null,18000);
                    object core=Read(player,"core");
                    bool Probe(string condition)=>Script(core,"!!(document.querySelector('video')&&("+condition+"))")=="true";
                    Wait(()=>Probe("v.readyState>=2 && Math.abs(v.currentTime-1.25)<.08"));
                    Check(Probe("v.muted&&v.paused&&v.videoWidth===320")&&(bool)core.GetType().GetProperty("IsMuted").GetValue(core,null),"Muted local fixture reaches paused host position");
                    Check(Probe("cc.textContent==='Open water'"),"Real browser renders synced caption");
                    time=550; Wait(()=>Probe("Math.abs(v.currentTime-.55)<.08"));
                    Check(Probe("v.paused"),"Paused seek follows host");
                    playing=true;Wait(()=>Probe("!v.paused"));Check(true,"Host play starts silent local video");
                    playing=false;time=1500;Call(player,"Adjust",1);Wait(()=>Probe("v.paused&&Math.abs(v.currentTime-1.75)<.08"));
                    Check(true,"Host pause and video offset applied");
                    void Change(string name)
                    {
                        view.SetTrackHeader("Sample",name);
                        view.SetTrackIdentity("test-"+name);
                    }
                    Call(player,"ToggleAuto");
                    Change("Blank");
                    using(var art=new Bitmap(50,50)) view.SetAlbumArtwork(art);
                    Wait(()=>Probe("!v.hasAttribute('src')&&v.paused&&document.getElementById('cover').naturalWidth===50"));
                    Check(Probe("document.getElementById('song').textContent==='Blank'&&!v.classList.contains('show')"),
                        "Missing match fades to current album art in the same player");
                    Set(view,"reduceMotion",true);
                    Wait(()=>Probe("document.body.classList.contains('still')"));
                    Check(true,"Reduced motion is respected live");
                    Set(view,"reduceMotion",false);
                    Change("Signal");Change("Morning");
                    Wait(()=>Probe("v.currentSrc.includes('Morning')&&v.readyState>=2&&v.classList.contains('show')"));
                    Check((int)Read(player,"offset")==0&&Probe("v.muted&&Math.abs(v.currentTime-1.5)<.08"),
                        "Rapid skips select only the latest nested video, with independent timing");
                    time=3500;Wait(()=>Probe("!v.classList.contains('show')"));
                    Check(Probe("v.paused"),"Video ending early returns to artwork");
                    time=1250;Change("Signal");
                    Wait(()=>Probe("v.currentSrc.includes('Signal')&&v.readyState>=2&&v.classList.contains('show')"));
                    Check((int)Read(player,"offset")==250&&Probe("v.muted&&Math.abs(v.currentTime-1.5)<.08"),
                        "Switching folders restores the original video's offset");
                    Set(player,"full",true);
                    Set(player,"lastActivity",DateTime.UtcNow.AddSeconds(-5));
                    Call(player,"UpdateControls");
                    Check(!((Panel)Read(player,"bar")).Visible,"Idle fullscreen controls hide");
                    Call(player,"RevealControls");
                    Check(((Panel)Read(player,"bar")).Visible,"Controls return on activity");
                    Set(player,"full",false);
                    Call(player,"ToggleAuto");
                    view.SetTrackIdentity("new-song");Wait(()=>player.IsDisposed);
                    Check(true,"Stale video closed on song change");
                    Change("Blank");
                    Call(view,"WatchAuto");
                    player=(Form)Read(view,"syncedVideo");
                    player.Opacity=0; player.Location=new Point(-12000,-12000);
                    Wait(()=>Read(player,"core")!=null,18000);
                    core=Read(player,"core");
                    Wait(()=>Probe("document.getElementById('song').textContent==='Blank'&&!v.hasAttribute('src')"));
                    Check(true,"Auto can start on an unmatched song without a picker");
                    Call(view,"StopSyncedVideo");Check(player.IsDisposed,"Auto closes on shutdown");
                }
                catch
                {
                    Console.Error.WriteLine(((Label)Read(player,"status")).Text);
                    if (Read(player,"core")!=null)
                        Console.Error.WriteLine(Script(Read(player,"core"),"[source,v.currentSrc,v.readyState,v.networkState,v.error&&v.error.message,v.currentTime,revision]"));
                    throw;
                }
            }
            Check(seeks==0,"No audio seeks sent to MusicBee");
            view.Stop();
            Console.WriteLine("Video sync checks passed: "+count);return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
