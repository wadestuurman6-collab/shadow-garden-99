using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using MusicBeePlugin;
using View=MusicBeePlugin.Plugin.KaraokeLyricsControl;

class AfterglowChecks
{
    static int clock=10200, seeks, checks;
    static bool playing=true;
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static View view;
    static object Get(string name)=>typeof(View).GetField(name,Flags).GetValue(view);
    static void Set(string name,object value)=>typeof(View).GetField(name,Flags).SetValue(view,value);
    static object Call(string name,params object[] args)=>typeof(View).GetMethod(name,Flags).Invoke(view,args);
    static void Check(bool ok,string name)
    {
        if(!ok)throw new InvalidOperationException(name);
        Console.WriteLine("PASS "+name);checks++;
    }
    static void Key(Keys key)
    {
        var e=new KeyEventArgs(Keys.Control|Keys.Alt|key);
        Call("OnKeyDown",e);
        Check(e.Handled && e.SuppressKeyPress,"Handled Ctrl+Alt+"+key);
    }
    static int Role(int index)
    {
        var p=Call("VoicePart",index);
        return p==null?0:(int)p.GetType().GetField("Side").GetValue(p);
    }
    static Plugin.LyricsDocument Lines(params string[] text)
    {
        var doc=new Plugin.LyricsDocument{IsSynced=true,HasTrueWordTiming=true,Source="Studio demo"};
        for(int i=0;i<text.Length;i++)
        {
            var line=new Plugin.LyricLine{Text=text[i],StartMs=500+i*2200,EndMs=2700+i*2200};
            string[] words=line.Text.Split(' ');
            for(int j=0;j<words.Length;j++)
                line.Words.Add(new Plugin.LyricWord{Text=words[j]+(j+1<words.Length?" ":""),StartMs=line.StartMs+2200*j/words.Length,
                    EndMs=line.StartMs+2200*(j+1)/words.Length});
            doc.Lines.Add(line);
        }
        return doc;
    }
    static Bitmap Render(Control control,string path=null)
    {
        var image=new Bitmap(control.Width,control.Height,PixelFormat.Format32bppPArgb);
        control.DrawToBitmap(image,control.ClientRectangle);
        if(path!=null)image.Save(path,ImageFormat.Png);
        return image;
    }
    static Control FindText(Control parent,string text)
    {
        foreach(Control c in parent.Controls)
        {
            if(c.Text==text)return c;
            var next=FindText(c,text);
            if(next!=null)return next;
        }
        return null;
    }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            string dir=Path.Combine(Path.GetTempPath(),"afterglow-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string Shot(string name)=>Path.Combine(args[0],name+".png");
            var api=new Plugin.MusicBeeApiInterface{Player_GetPosition=()=>clock,NowPlaying_GetDuration=()=>35000,
                Player_GetPlayState=()=>playing?Plugin.PlayState.Playing:Plugin.PlayState.Paused,
                Player_SetPosition=pos=>{++seeks;clock=pos;return true;}};
            using var host=new Form{ClientSize=new Size(460,820),ShowInTaskbar=false,Opacity=0,
                StartPosition=FormStartPosition.Manual,Location=new Point(-12000,-12000)};
            using var control=new View(api){Dock=DockStyle.Fill,CacheFolder=dir};
            view=control;host.Controls.Add(view);host.Show();
            ((Timer)Get("timer")).Stop();
            foreach(var name in new[]{"cinematicMode","studioChrome","sovereignDisplay","highContrast","animatedWordFlow",
                "lyricsFlow","showSigil","dynamicAlbumBackground","atomicEffects","timelineMarkers","signatureAlbumColor","audioReactive"})
                Set(name,true);
            foreach(var name in new[]{"signatureStyle","songMapEnabled","safeMode","reduceMotion"}) Set(name,false);

            string[] artists={"Juice WRLD","XXXTentacion","The Weeknd","Travis Scott"};
            string[] scenes={"Violet islands","Glass rain","Neon highway","Solar caldera"};
            var demo=Lines("The clock is quiet","Counting city lights","Every window glows","An hour before dawn",
                "Follow the skyline","To the edge of morning","A silver horizon","The ferry turns around",
                "A new day opens","There is still time","Follow the skyline","To the edge of morning","The air is blue","The road is open");
            var movies=Environment.GetEnvironmentVariable("SG_WORLD_MOVIE");
            string[] labels={"Islands","Rain","Highway","Caldera"};
            void Song(int n)
            {
                view.SetTrackHeader(artists[n],scenes[n]);
                view.SetTrackIdentity("scene-"+n);
                Call("SetUniverseAlbum","Demo "+n);
                view.SetLyrics(demo);
            }
            for(int i=0;i<4;i++)
            {
                Song(i);
                Set("mixMs",1000);
                using var frame=Render(view,Shot(labels[i]));
                Check(!(bool)Get("worldFault") && ((View.WorldStyle)Get("selectedStyle")).Kind(artists[i])==i+1,"Artist world / "+scenes[i]);
                using var art=new Bitmap(960,540);
                using(var g=Graphics.FromImage(art)) Call("DrawStageWorld",g,960,540,clock);
                art.Save(Shot(labels[i]+" stage"));
                var cached=Get("worldCache");using(Render(view)){}
                Check(cached!=null&&cached==Get("worldCache") && Get("stageCache")!=null,"Independent frame caches / "+scenes[i]);
            }
            Song(0);Set("mixMs",1000);
            using(Render(view)){}
            Key(Keys.U);
            var studio=(Form)Get("themeEditor");
            studio.Opacity=0;studio.Location=new Point(-12000,-12000);
            Application.DoEvents();
            using(Render(studio,Shot("Theme studio"))){}
            Check(studio.Visible && FindText(studio,"Save and apply")!=null,"Theme studio opens with live preview");
            studio.Close();
            for(int i=0;i<4;i++)
            {
                var theme=new View.WorldStyle{Name="Theme "+i,Scene=4-i,Count=42,Lyrics=i};
                Check((bool)Call("AssignScene",theme,i,false),"Save scope "+i);
            }
            Check(!File.ReadAllText(Path.Combine(dir,"afterglow-presets.json")).Contains("scene-0"),"Preset stores a track digest instead of its path");
            Set("universe",null);Call("SelectScene");
            Check(((View.WorldStyle)Get("selectedStyle")).Name=="Theme 3","Song has priority on disk reload");
            for(int i=3;i>=0;i--)
            {
                var target=i==0?"Afterglow":"Theme "+(i-1);
                Check((bool)Call("AssignScene",new View.WorldStyle(),i,true) && ((View.WorldStyle)Get("selectedStyle")).Name==target,"Unlink falls back to "+target);
            }
            var photo=new View.WorldStyle{Name="Local image",Scene=6,Photo=Shot("Caldera stage"),Blur=16,Motion=0};
            Check((bool)Call("AssignScene",photo,3,false),"Import local background");
            using(Render(view)){}
            var scene=Get("worldCache");
            Check(!(bool)scene.GetType().GetField("Missing").GetValue(scene),"Local background decoded");
            Call("AssignScene",photo,3,true);
            using(var flat=new Bitmap(120,120))
            {
                using(var g=Graphics.FromImage(flat))g.Clear(Color.DeepPink);
                view.SetAlbumArtwork(flat);view.SetAlbumArtwork(null);
                Call("WarmAlbum");
                Check(Get("albumArtwork")!=null && !ReferenceEquals(Get("albumArtwork"),flat),"Album preload uses owned cached art");
            }
            view.SetAlbumArtwork(null);
            Set("adaptiveCap",30);Check((int)Call("EffectiveFps",60)==30 && (int)Call("EffectiveFps",24)==24,"Paint budget honours configured limit");
            var local=Lines("Good morning.","A quiet train.","The city is near.","The blue sky.","See you tomorrow.");
            view.SetLyrics(local);
            Call("OpenAlignment");
            var panel=(Form)Get("alignmentWindow");
            panel.Opacity=0;panel.Location=new Point(-12000,-12000);
            ((Button)FindText(panel,"Preview")).PerformClick();
            ((Button)FindText(panel,"Save timing")).PerformClick();
            string path=(string)Call("TimingFile");
            Check(File.Exists(path)&&File.ReadAllText(path).Contains("Fingerprint"),"Save a reusable vocal recipe");
            panel.Close();view.SetLoading("Loading");view.SetLyrics(local);
            Check(!ReferenceEquals(local,view.Document) && Get("alignment")!=null,"Restore saved highlights on exact lyric source");
            view.SetLoading("Loading");var other=Lines("Brand new lyric source");view.SetLyrics(other);
            Check(ReferenceEquals(other,view.Document) && Get("alignment")==null,"A different lyric source is left alone");
            Check((bool)Call("WriteTiming",true),"Forget saved alignment");
            view.SetLyrics(local);Check(view.Document==local,"Clear returns to original timeline");
            var core=typeof(Plugin).Assembly.GetTypes().First(t=>t.Name=="SingingEngineFiles");
            core.GetField("TestRoot",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,dir);
            if(Environment.GetEnvironmentVariable("SG_LANG")=="1")
            {
                var prior=new Plugin.LyricsDocument();
                view.SetParallelLyrics(new Plugin.ParallelLyrics{Translation=prior});
                Call("StartLanguage","en_es");
                for(int i=0;i<1200 && Get("languageJob")!=null;i++){Application.DoEvents();System.Threading.Thread.Sleep(15);}
                Application.DoEvents();
                var side=(Plugin.ParallelLyrics)Get("parallelLyrics");
                Check(side.Translation!=null && side.Translation.Lines.Count==5 &&
                    side.Translation.Lines[0].Text.Contains("Buenos"),"Windows plugin translates an English fixture locally");
                clock=1280;using(Render(view,Shot("Translation"))){}
                Call("StopLanguage",true);
                Check(((Plugin.ParallelLyrics)Get("parallelLyrics")).Translation==prior,"Restores sidecar when translation stops");
            }
            Check(seeks==0,"Editing and preview do not move playback");
            if(!string.IsNullOrEmpty(movies))
            {
                Call("ReleaseAlbumBank");
                Directory.CreateDirectory(movies);
                using var screen=new Bitmap(1432,820,PixelFormat.Format32bppPArgb);
                using var g=Graphics.FromImage(screen);
                using var stage=new Bitmap(936,526,PixelFormat.Format32bppPArgb);
                using var art=Graphics.FromImage(stage);
                using var name=new Font("Segoe UI Semibold",34);
                using var sub=new Font("Segoe UI",16);
                using var id=new Font("Segoe UI Semibold",11);
                using var glow=new SolidBrush(Color.FromArgb(223,199,255));
                using var muted=new SolidBrush(Color.FromArgb(156,147,182));
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                Bitmap last=null;
                for(int f=0;f<420;f++)
                {
                    int sceneID=f/105,n=f%105;
                    if(n==0)
                    {
                        if(f!=0)last=(Bitmap)stage.Clone();
                        Song(sceneID);
                        Set("mixMs",f==0?1000:0);Set("startupMs",1800);
                    }
                    clock=7900+n*1000/30;
                    Set("audioPeak",(float)(.10+.77*Math.Pow(.5+.5*Math.Sin(f*.37),5)));
                    Call("TickFlowChoreography",33);
                    Set("mixMs",f<105?1000:Math.Min(1000,n*35));
                    g.Clear(Color.FromArgb(13,9,23));
                    using(var lyrics=Render(view))g.DrawImageUnscaled(lyrics,0,0);
                    Call("DrawStageWorld",art,936,526,clock);
                    g.DrawImageUnscaled(stage,478,101);
                    if(last!=null)
                    {
                        if(n<18){
                            using var filter=new ImageAttributes();
                            filter.SetColorMatrix(new ColorMatrix{Matrix33=1-n/18f});
                            g.DrawImage(last,new Rectangle(478,101,936,526),0,0,936,526,GraphicsUnit.Pixel,filter);
                        }else{last.Dispose();last=null;}
                    }
                    g.DrawString("S H A D O W   G A R D E N      /      V 3 1      +      A F T E R G L O W",id,glow,494,42);
                    g.DrawString("ARTIST WORLDS     /     0"+(sceneID+1)+"    OF    04",id,muted,1146,42);
                    g.DrawString(scenes[sceneID],name,Brushes.White,491,656);
                    g.DrawString(artists[sceneID]+"    /    Demo scene",sub,glow,496,729);
                    for(int j=0;j<4;j++)
                    {
                        g.FillRectangle(muted,1118+j*70,735,60,4);
                        if(j<=sceneID)g.FillRectangle(glow,1118+j*70,735,j==sceneID?60*n/104:60,4);
                    }
                    screen.Save(Path.Combine(movies,f.ToString("D4")+".png"),ImageFormat.Png);
                }
            }
            view.Stop();
            Check(Get("stageCache")==null && Get("worldCache")==null,"Shutdown frees cached textures");
            Console.WriteLine("Afterglow checks passed: "+checks);return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
