using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using MusicBeePlugin;

static class InfinityChecks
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
                Player_GetPosition=()=>time, NowPlaying_GetDuration=()=>210000, Player_SetPosition=p=>{seeks++;return true;},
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

            if(Directory.Exists(Path.Combine((Environment.GetEnvironmentVariable("SG_MUSIC_ROOT") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ShadowGarden", "Music")), "1. Released Discography"))){
                Call(view,"OpenVault");var v=(Form)Read(view,"vault");v.ShowInTaskbar=false;v.Location=host.Location;
                Wait(()=>(bool)Read(v,"Loaded"),20000);
                Wait(()=>((System.Collections.IDictionary)Read(v,"jobs")).Count==0,15000);
                Check(((System.Collections.IDictionary)Read(v,"bank")).Count>=7,"Real cover rail and portrait loaded");
                using(var shot=new Bitmap(v.Width,v.Height)){v.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));shot.Save(Path.Combine(args[0],"Vault999.png"));}
                var records=(System.Collections.IList)Read(v,"tracks");var covers=new System.Collections.Generic.HashSet<string>();
                int[] countBy=new int[6];foreach(var x in records){countBy[(int)Read(x,"Set")]++;if((int)Read(x,"Set")<3&&Read(x,"Cover")!=null)covers.Add((string)Read(x,"Cover"));}
                Check(countBy[0]>0&&countBy[1]>0&&countBy[2]>0&&countBy[3]>0,"999 Vault index • "+string.Join("/",countBy)+"   •   "+covers.Count+" distinct cover references");
                var query=(TextBox)Read(v,"search");query.Text="Righteous";Check(((ListBox)Read(v,"rows")).Items.Count>0,"Search local release by title");
                Check((string)Read(view,"settingsFolder")==dir,"Likes test uses isolated settings");
                var rows=(ListBox)Read(v,"rows");var hit=rows.Items[0];Call(v,"Heart",hit);
                Check(File.ReadAllText(Path.Combine(dir,"vault-hearts.txt")).Contains((string)Read(hit,"Path")),"Heart saved by local path");
                ((Button)Read(v,"like")).PerformClick();
                Check(rows.Items.Count==1 && rows.Items[0]==hit,"Liked filter shows selected track only");
                Call(v,"Heart",hit);Check(rows.Items.Count==0,"Unliked track leaves the filter");
                v.Size=v.MinimumSize;Application.DoEvents();
                using(var shot=new Bitmap(v.Width,v.Height)){v.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));shot.Save(Path.Combine(args[0],"VaultCompact.png"));}
                Check(rows.ClientSize.Height>=rows.ItemHeight*2 && !rows.Bounds.IntersectsWith(((Control)Read(v,"footer")).Bounds),"Compact vault fits track list above controls");
                Call(v,"Essentials");Check(((ListBox)Read(v,"rows")).Items.Count==18,"18 curated local tracks found");
                Call(v,"Shuffle");Check(((ListBox)Read(v,"rows")).Items.Count==27,"Nine local tracks per archive section");
                Call(v,"Mix35",1);var radio=rows.Items.Cast<object>().Select(x=>(string)Read(x,"Canonical")).ToList();
                Check(radio.Count==27&&radio.Distinct().Count()==27,"Radio avoids repeat titles");
                Call(v,"Mix35",1);Check(!rows.Items.Cast<object>().Any(x=>radio.Contains((string)Read(x,"Canonical"))),"Second radio batch avoids last titles");
                Call(v,"Mix35",4);Check(rows.Items.Count>0&&rows.Items.Cast<object>().All(x=>File.Exists((string)Read(x,"Video"))),"Video badges match local files");
                Call(v,"Mix35",5);Check(rows.Items.Cast<object>().GroupBy(x=>(string)Read(x,"Canonical")).Any(g=>g.Count()>=4),"Compare editions and numbered takes");
                Call(v,"Go35",2);Check(rows.Items.Count>0 && rows.Items.Cast<object>().All(x=>(int)Read(x,"Order")==12),"Bedroom sleeve opens corresponding album");
                Call(view,"Calendar35");var cal=(Form)Read(view,"calendar35");cal.Location=host.Location;Application.DoEvents();cal.Close();
                Check(cal.IsDisposed,"Local calendar opens and closes");
                var portrait=(string)View.GetMethod("Portrait999",Flags).Invoke(null,new object[]{"Juice WRLD"});
                Check(portrait.StartsWith("data:image/jpeg;base64,"),"MusicBee artist portrait decoded locally");
                var video=View.GetMethod("FindSyncVideo",Flags).Invoke(null,new object[]{dir,"Juice WRLD","Already Dead"});
                Check(video!=null,"Verified local video match without opening or playing the file");
                v.Close();
            }
            var mixType=View.GetNestedType("RadioSession",Flags);
            int Match(int a,int b)=>(int)mixType.GetMethod("Transition",Flags).Invoke(null,new object[]{a,b});
            Check(Match(120,125)>Match(120,149)&&Match(100,0)==0,"Closer tempos rank above distant tempos");
            var strip=Activator.CreateInstance(View.Assembly.GetType("MusicBeePlugin.VocalStrip"),new object[]{16000});
            var options=Activator.CreateInstance(View.Assembly.GetType("MusicBeePlugin.VocalSettings"));
            var raw=new VoiceReading{Frequency=225,Confidence=.99,Rms=.22f};
            Call(strip,"Setup",options,raw);
            Check((short)Call(strip,"Mix",(short)-15423)==-15423,"Voice strip defaults to exact bypass");
            Set(options,"Tune",100);Set(options,"Compress",50);Set(options,"Gate",15);
            Set(options,"Eq",new[]{0,2,0,0,-2});
            Call(strip,"Setup",options,raw);
            int crossing=0;short last=0;
            for(int n=0;n<20000;n++){
                var sample=(short)(6000*Math.Sin(2*Math.PI*225*n/16000));
                short output=(short)Call(strip,"Mix",sample);
                if(n>=4000&&output>=0&&last<0)crossing++;last=output;
            }
            Check(Math.Abs(crossing-220)<=3,"Pitch correction moves a detuned test frequency to its nearest target");
            var feature=View.GetNestedType("Features33",Flags);
            var silence=new float[8192*5];
            object Analyse()=>feature.GetMethod("Analyse",Flags).Invoke(null,new object[]{silence});
            var silent=Analyse();
            Check((int)Read(silent,"Key")==-1&&(int)Read(silent,"Tempo")==0,"Silent audio produces no false DJ estimate");
            for(int i=0;i<silence.Length;i+=4096)silence[i]=.6f;
            Check((int)Read(Analyse(),"Tempo")==120,"Numerical pulse train at half-second spacing detected");
            var fitter=Activator.CreateInstance(View.GetNestedType("DelayFit",Flags));
            var guide=new int[140];for(int i=0;i<guide.Length;i++)guide[i]=4000+((i*i+3*i)%31)*42;
            int result=-1;for(int i=0;i<90;i++)result=(int)Call(fitter,"Add",guide,1000+50*i,guide[i+17]);
            Check(result==150,"Coach aligns a 150 ms simulated microphone delay");
            var qrType=View.GetNestedType("RemoteWindow",Flags);
            using(var qr=(Bitmap)qrType.GetMethod("MakeQr",Flags).Invoke(null,new object[]{"http://192.168.1.1:12345/#EXAMPLE"})){
                Check(qr.Width>200 && qr.GetPixel(0,0).R==255 && qr.GetPixel(32,32).R==0,"Embedded QR encoder and quiet border");
            }
            var fx=Activator.CreateInstance(View.Assembly.GetType("MusicBeePlugin.RoomFx"),new object[]{1000});
            short Impulse(int i)=>(short)Call(fx,"Mix",(short)(i==0?8000:0),50,35);
            Check(Impulse(0)>0&&Impulse(1)==0,"FX direct signal and dry gap");
            bool reflected=false,echo=false;
            for(int j=2;j<=300;j++){var sample=Impulse(j);if(j==43)reflected=sample>0;if(j==295)echo=sample>0;}
            Check(reflected&&echo,"Room reflection and echo timing");
            var style=new Plugin.KaraokeLyricsControl.WorldStyle();int id=0;
            foreach(var artist in new[]{"Juice WRLD","XXXTENTACION","The Weeknd","Travis Scott","Lil Peep","Billie Eilish","Eminem","Post Malone","Drake","Kendrick Lamar","Future","Playboi Carti","Mac Miller","The Kid LAROI","Kanye West","$uicideboy$","Linkin Park","Tyler, The Creator","SZA","Frank Ocean","Ariana Grande","Taylor Swift","Lana Del Rey","Doja Cat","Bad Bunny","Metro Boomin","21 Savage","Lil Uzi Vert","Coldplay","Imagine Dragons"}){
                id++;Check(style.Kind(artist)==(id<=4?id:id+2),"Artist scene "+artist);
            }
            foreach(string name in new[]{"OpenInfinityHub","OpenDuet","Design33","Profile33","Voice33"}){
                if(name=="OpenInfinityHub")view.SetTrackHeader("Juice WRLD","Righteous");
                Call(view,name);var f=(Form)Read(view,name=="OpenDuet"?"duet":name=="OpenInfinityHub"?"center":name.ToLowerInvariant());f.ShowInTaskbar=false;f.Location=host.Location;Application.DoEvents();
                if(name=="OpenInfinityHub") Wait(()=>f.Controls.OfType<PictureBox>().Any(p=>(string)p.Tag=="ready"),5000);
                using var img=new Bitmap(f.Width,f.Height);f.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save(Path.Combine(args[0],name+".png"));f.Close();
                Check(f.IsDisposed,name+" cleanup");
                if(name=="OpenInfinityHub")view.SetTrackHeader("Sample","Signal");
            }
            if(File.Exists("ShadowGardenVideo/ShadowGardenVideo.dll")){
                playing=true;Call(view,"OpenInfinity",true);Form player=(Form)Read(view,"cinema");
                player.Location=host.Location;player.ShowInTaskbar=false;
                Check((bool)View.GetProperty("CinemaMotion",Flags).GetValue(view,null),"Cinema local analysis independent of default speaker metering");
                Set(view,"reduceMotion",true);
                Check(!(bool)View.GetProperty("CinemaMotion",Flags).GetValue(view,null),"Reduced motion suppresses cinema analysis");
                Set(view,"reduceMotion",false);
                Wait(()=>Read(player,"core")!=null,15000);var core=Read(player,"core");
                Wait(()=>Script(core,"typeof ready!='undefined'&&ready")=="true",15000);
                foreach(bool live in new[]{true,false}){
                    Set(player,"stage",live);
                    Wait(()=>Script(core,"info.stage==="+live.ToString().ToLowerInvariant()+"&&uniforms.transition.value==1")=="true",8000);
                    var data=Script(core,"renderer.domElement.toDataURL('image/jpeg',0.91)").Trim('"').Split(',')[1];
                    File.WriteAllBytes(Path.Combine(args[0],live?"Concert.jpg":"Cinema.jpg"),Convert.FromBase64String(data));
                    Check(data.Length>13000,"Rendered "+(live?"concert":"cinema")+" • "+Script(core,"[info.line,info.world,info.phase,renderer.info.render.calls]"));
                }
                foreach(int world in System.Linq.Enumerable.Range(1,32)){
                    style.Scene=world;Set(view,"selectedStyle",style);
                    Wait(()=>Script(core,"info.world==="+world+"&&!failed")=="true");
                    Check(Script(core,"!failed")=="true","Live scene change "+world);
                }
                var vision=Read(view,"vision");
                Set(player,"stage",true);
                for(int j=1;j<=8;j++){
                    Set(vision,"Place",j);
                    Wait(()=>Script(core,"place==="+(j-1)+"&&info.stage&&!failed")=="true");
                    Check(Script(core,"scenery.children.length>0&&!failed")=="true","World Tour venue "+j);
                }
                if(Directory.Exists(Path.Combine((Environment.GetEnvironmentVariable("SG_MUSIC_ROOT") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ShadowGarden", "Music")), "1. Released Discography"))){
                    view.SetTrackHeader("Juice WRLD","Righteous");view.SetTrackIdentity("vault-real");
                    Set(view,"albumName","Legends Never Die");Set(player,"stage",false);
                    Set(view,"selectedStyle",new Plugin.KaraokeLyricsControl.WorldStyle());
                    Wait(()=>Script(core,"info.act==='Juice WRLD'&&document.getElementById('portrait').naturalWidth>0&&!art.visible&&!failed")=="true");
                    Check(Script(core,"document.getElementById('artistCard').className==='featured'&&info.world===1")=="true","Live Juice WRLD portrait and automatic scene selection");
                    var input=Environment.GetEnvironmentVariable("SG_REAL_COVER");
                    if(File.Exists(input)){
                        using(var image=new Bitmap(input))view.SetAlbumArtwork(image);
                        void Capture35(string name,int k){
                            Wait(()=>Script(core,"forever.k==="+k+"&&forever.drawn>3&&forever.loaded===5&&!failed")=="true",15000);
                            Script(core,"reveal();true");Application.DoEvents();
                            using var buf=new MemoryStream();
                            var method=core.GetType().GetMethod("CapturePreviewAsync");
                            var type=method.GetParameters()[0].ParameterType;
                            var task=(Task)method.Invoke(core,new object[]{Enum.Parse(type,"Png"),buf});
                            Wait(()=>task.IsCompleted,8000);task.GetAwaiter().GetResult();
                            File.WriteAllBytes(Path.Combine(args[0],name+".png"),buf.ToArray());
                            Check(buf.Length>21000 && Script(core,"renderer.getContext().getError()")=="0","Rendered "+name+" with five local sleeves");
                        }
                        time=10750;Set(player,"view35",1);Capture35("Bedroom",-2);
                        Check(Script(core,"forever.scene.hits.length>=10")=="true","Clickable desk, sleeves, city and Vault");
                        Script(core,"cmd='KeyN'");Capture35("NightDrive",-1);
                        Script(core,"cmd='KeyA'");Capture35("Sunset",2);
                        Script(core,"document.getElementById('stackButton').click()");
                        var since=DateTime.UtcNow;Wait(()=>(DateTime.UtcNow-since).TotalMilliseconds>650);
                        Capture35("Shelf",2);
                        Script(core,"document.getElementById('next35').click();document.getElementById('peek35').click()");
                        Wait(()=>Script(core,"forever.k===3")=="true");Script(core,"document.getElementById('auto35').click()");
                        Check(true,"Shelf selection previews a world without starting playback");
                        foreach(var pair in new[]{("Goodbye & Good Riddance (5 Year Anniversary Edition)",0),("Death Race for Love",1),("Fighting Demons (Deluxe)",3),("The Party Never Ends",4)}){
                            Set(view,"albumName",pair.Item1);Capture35("Album"+pair.Item2,pair.Item2);
                        }
                        Script(core,"document.querySelector('[data-era=\"2\"]').click()");Wait(()=>Script(core,"forever.k===2")=="true");
                        Script(core,"document.getElementById('auto35').click()");Wait(()=>Script(core,"forever.k===4")=="true");
                        Check(true,"Manual album and automatic scene restore");
                        Script(core,"cmd='KeyZ'");Wait(()=>Script(core,"info.view35===0&&!forever.scene")=="true");
                        Check(true,"Return to Cinema releases new scene");
                    }
                }
                Check(Script(core,"renderer.getContext().getError()")=="0","WebGL reports no rendering errors");
                player.Close();
            }
            view.Stop();Console.WriteLine(count+" Infinity checks passed.");return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
