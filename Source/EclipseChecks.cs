using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using MusicBeePlugin;

static class EclipseChecks
{
    static int clock=10200, seeks, checks;
    static bool playing=true;
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static Plugin.KaraokeLyricsControl view;
    static object Get(string name) => view.GetType().GetField(name,Flags).GetValue(view);
    static void Set(string name,object value) => view.GetType().GetField(name,Flags).SetValue(view,value);
    static object Call(string name,params object[] args) => view.GetType().GetMethod(name,Flags).Invoke(view,args);
    static void Check(bool ok,string name)
    {
        if(!ok) throw new InvalidOperationException(name);
        Console.WriteLine("PASS "+name);checks++;
    }
    static void Key(Keys key)
    {
        var e=new KeyEventArgs(Keys.Control|Keys.Alt|key);
        Call("OnKeyDown",e);
        Check(e.Handled && e.SuppressKeyPress,"Handled Ctrl+Alt+"+key);
    }
    static Dictionary<string,RectangleF> Buttons=>(Dictionary<string,RectangleF>)Get("studioHits");
    static void Click(string name)
    {
        var r=Buttons[name];
        Call("OnLyricsMouseClick",view,new MouseEventArgs(MouseButtons.Left,1,(int)(r.X+r.Width/2),(int)(r.Y+r.Height/2),0));
    }
    static Plugin.LyricsDocument Sample()
    {
        var doc=new Plugin.LyricsDocument{IsSynced=true,HasTrueWordTiming=true,Source="Shadow Garden demo"};
        string[] lines={"Midnight on the pier","The last ferry leaves","We count the windows","Until they disappear",
            "Stay a little longer","Let the tide come in","The sky is turning violet","We can start again",
            "Headlights on the water","One by one they fade","Stay a little longer","Let the tide come in",
            "The sky is turning violet","We can start again","Midnight on the pier"};
        for(int i=0;i<lines.Length;i++)
        {
            var line=new Plugin.LyricLine{Text=lines[i],StartMs=500+i*2200,EndMs=2700+i*2200};
            string[] words=line.Text.Split(' ');
            for(int j=0;j<words.Length;j++)
                line.Words.Add(new Plugin.LyricWord{Text=words[j]+(j+1<words.Length?" ":""),StartMs=line.StartMs+2200*j/words.Length,
                    EndMs=line.StartMs+2200*(j+1)/words.Length});
            doc.Lines.Add(line);
        }
        return doc;
    }
    static Bitmap Render(string file=null)
    {
        var b=new Bitmap(view.Width,view.Height,PixelFormat.Format32bppPArgb);
        view.DrawToBitmap(b,view.ClientRectangle);
        if(file!=null) b.Save(file,ImageFormat.Png);
        return b;
    }
    static bool Matches(Bitmap a,Bitmap b)
    {
        for(int y=1;y<a.Height;y+=3) for(int x=0;x<a.Width;x+=3)
            if(a.GetPixel(x,y)!=b.GetPixel(x,y)) return false;
        return true;
    }
    static void Movies(string path)
    {
        Directory.CreateDirectory(path);
        const int width=460, height=820;
        using var both=new Bitmap(width*2+12,height);
        using var g=Graphics.FromImage(both);
        g.Clear(Color.FromArgb(7,5,14));
        for(int i=0;i<300;i++)
        {
            clock=6600+i*1000/30;
            Set("audioReactive",true);Set("audioPeak",(float)(.09+.79*Math.Pow(.5+.5*Math.Sin(i*.36),5)));
            Set("startupMs",i*33);Set("sleeveMode",i<210);
            Set("recordMode",false);
            Call("TickFlowChoreography",33);
            using(var left=Render()) g.DrawImageUnscaled(left,0,0);
            Set("recordMode",true);
            using(var right=Render()) g.DrawImageUnscaled(right,width+12,0);
            both.Save(Path.Combine(path,i.ToString("D4")+".png"),ImageFormat.Png);
        }
        Set("recordMode",false);Set("sleeveMode",false);Set("audioReactive",false);Set("audioPeak",0f);clock=10200;
    }

    [STAThread] static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            string dir=Path.Combine(Path.GetTempPath(),"eclipse-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string preview=args[0];
            var api=new Plugin.MusicBeeApiInterface {Player_GetPosition=()=>clock,NowPlaying_GetDuration=()=>35000,
                Player_GetPlayState=()=>playing?Plugin.PlayState.Playing:Plugin.PlayState.Paused,
                Player_SetPosition=pos=>{++seeks;clock=pos;return true;}};
            using var host=new Form {ClientSize=new Size(460,820), ShowInTaskbar=false,Opacity=0,
                StartPosition=FormStartPosition.Manual,Location=new Point(-12000,-12000)};
            using var control=new Plugin.KaraokeLyricsControl(api) {Dock=DockStyle.Fill,CacheFolder=dir};
            view=control;host.Controls.Add(view);host.Show();
            ((Timer)Get("timer")).Stop();
            foreach(var name in new[]{"cinematicMode","studioChrome","sovereignDisplay","highContrast","animatedWordFlow",
                "lyricsFlow","showSigil","dynamicAlbumBackground","atomicEffects","timelineMarkers","signatureAlbumColor"})
                Set(name,true);
            foreach(var name in new[]{"signatureStyle","songMapEnabled","audioReactive","safeMode","reduceMotion"}) Set(name,false);
            view.SetTrackIdentity("eclipse-demo");view.SetTrackHeader("Shadow Garden","Violet Tide");
            view.SetLyrics(Sample());
            string art=Environment.GetEnvironmentVariable("SG_REAL_COVER");
            if(File.Exists(art)){
                view.SetTrackHeader("Juice WRLD","Righteous");Set("albumName","Legends Never Die");
                using(var cover=new Bitmap(art))view.SetAlbumArtwork(cover);
                var read=(System.Threading.Tasks.Task<Bitmap>)Get("portrait34");
                Check(read!=null&&read.Wait(3500)&&read.Result!=null,"Real local portrait decoded");
                Set("mixMs",1000);Set("startupMs",2000);
                using(Render(Path.Combine(preview,"NowPlaying.png"))){}
                host.ClientSize=new Size(1160,740);
                using(Render(Path.Combine(preview,"NowPlayingWide.png"))){}
                Check((bool)Get("wide34"),"Wide lyrics have a dedicated portrait panel");
                var still=Get("still34");using(Render()){}
                Check(ReferenceEquals(still,Get("still34")),"Portrait is cached across frames");
                host.ClientSize=new Size(460,820);
                view.SetLoading("Searching for synced lyrics…");
                using(Render(Path.Combine(preview,"Poster.png"))){}
                Check((bool)Get("wide34"),"Poster fills the narrow player while waiting for lyrics");
                view.SetLyrics(Sample());
                view.SetAlbumArtwork(null);view.SetTrackHeader("Shadow Garden","Violet Tide");
                Set("albumName","");Set("mixMs",1000);Set("startupMs",2000);
            }
            using(Render(Path.Combine(preview,"Eclipse.png"))){}
            Check(Buttons.ContainsKey("nextChorus") && Buttons.ContainsKey("vinyl"),"Repeated passage and vinyl buttons");
            Click("vinylArt");
            using(Render(Path.Combine(preview,"Vinyl.png"))){}
            Check((bool)Get("recordMode")&&seeks==0,"Sleeve opens record with no seek");
            Check(File.ReadAllText(Path.Combine(dir,"v4-display.ini")).Contains("vinyl=True"),"Vinyl preference saved");
            Click("vinyl");Check(!(bool)Get("recordMode"),"Disc icon returns to lyrics");
            if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SG_FRAMES")))
                Movies(Environment.GetEnvironmentVariable("SG_FRAMES"));
            Key(Keys.R);playing=false;
            using(var paused=Render())
            {
                System.Threading.Thread.Sleep(65);
                using(var same=Render()) Check(Matches(paused,same),"Paused record and star field are stable");
                var texture=Get("pressing");var sky=Get("eclipseSky");
                clock+=1280;
                using(var advanced=Render()) Check(!Matches(paused,advanced),"Host seek changes record");
                Check(texture==Get("pressing")&&sky==Get("eclipseSky"),"Record and sky reuse cached textures");
            }
            Set("reduceMotion",true);
            using(var before=Render())
            {
                clock+=230;
                using(var after=Render())
                {
                    bool same=true;
                    for(int x=85;x<370;x+=2)for(int y=200;y<500;y+=2)
                        same &= before.GetPixel(x,y)==after.GetPixel(x,y);
                    Check(same,"Reduced motion freezes artwork");
                }
            }
            Set("reduceMotion",false);
            using(var cover=new Bitmap(120,120))
            {
                using(var painter=Graphics.FromImage(cover)) painter.Clear(Color.FromArgb(20,190,165));
                view.SetAlbumArtwork(cover);
                using(Render()){}
                var accent=(Color)Get("skyAccent");
                Check(accent.G>accent.R && !ReferenceEquals(cover,Get("albumArtwork")),"Cover colour extracted from an owned copy");
            }
            view.SetAlbumArtwork(null);Key(Keys.R);
            Key(Keys.C);
            Check(seeks==1 && clock==22500,"Next repeated passage jumps to the second refrain");
            Key(Keys.L); Check((bool)Get("practiceEnabled") && (int)Get("practiceStart")==22500,"Shortcut loops the refrain");
            Call("StopPractice","");
            foreach(int width in new[]{230,290,368,430,780,850,1120})
            {
                host.ClientSize=new Size(width,720);
                using(Render(width==290||width==1120?Path.Combine(preview,"Width"+width+".png"):null)){}
                var hits=Buttons.ToList();
                bool ok=hits.All(k=>k.Value.Left>=0 && k.Value.Right<=width+1);
                for(int a=0;a<hits.Count;a++) for(int b=a+1;b<hits.Count;b++)
                    ok &= RectangleF.Intersect(hits[a].Value,hits[b].Value).Width<.1f;
                Check(ok,"No overlapping button targets at "+width);
            }
            host.ClientSize=new Size(460,820);
            Set("recordMode",true);Set("memoryMode",true);
            Check(!(bool)view.GetType().GetProperty("ShowRecord",Flags).GetValue(view,null),"Memory mode suppresses vinyl lyric preview");
            Set("memoryMode",false);Set("recordMode",false);
            view.SetLoading("Searching for synced lyrics…");
            using(Render(Path.Combine(preview,"NoLyrics.png"))){}
            Check(!Buttons.ContainsKey("nextChorus"),"No stale chorus controls while loading");
            Set("eclipseEnabled",false); using(Render()){}
            Check(!Buttons.ContainsKey("vinyl"),"Classic view still available");
            view.Stop();
            Check(Get("eclipseSky")==null && Get("pressing")==null && Get("printedLabel")==null,"Disposal frees artwork");
            Console.WriteLine("Eclipse checks passed: "+checks);
            return 0;
        } catch(Exception ex) {Console.Error.WriteLine(ex);return 1;}
    }
}
