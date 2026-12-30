using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using MusicBeePlugin;
using View=MusicBeePlugin.Plugin.KaraokeLyricsControl;

class DirectorChecks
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
            string dir=Path.Combine(Path.GetTempPath(),"director-"+Guid.NewGuid().ToString("N"));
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
            view.SetTrackIdentity("ascension-demo");view.SetTrackHeader("Shadow Garden","Violet Tide");
            var lyrics=Lines("[Verse 1: Aria]","Midnight on the pier","(In the quiet)","Until they disappear",
                "Stay a little longer","[Verse 2: Sol]","Let the tide come in","(Come in)","Headlights on the water",
                "One by one they fade","Both: Stay a little longer","[Bridge]","The sky is turning violet","We can start again","Midnight on the pier");
            view.SetLyrics(lyrics);
            Set("audioPeak",.7f);
            Check(Role(1)==1 && Role(6)==2 && Role(10)==3 && Role(12)==0,"Named section credits and together cues, cleared at bridge");
            Check((bool)Call("IsBackingPart",2)&&!(bool)Call("IsBackingPart",3),"Backing and lead vocals distinguished");
            Check((string)Call("DirectorPhase",26000,35000,11)=="BRIDGE" && (string)Call("DirectorPhase",33000,35000,12)=="OUTRO","Bridge and outro cues");
            using(Render(view,Shot("Duet"))){}
            Check((float)Call("DirectorPulse",clock)>.69f,"Live peak fallback");
            Set("reduceMotion",true);
            Check((float)Call("DirectorPulse",clock)==0,"Reduced motion freezes pulses");
            Set("reduceMotion",false);
            Key(Keys.A);
            using(Render(view,Shot("Floating cover"))){}
            Check((bool)Get("sleeveMode") && (bool)Get("recordMode") && seeks==0,"Floating cover opens without seeking");
            Check(File.ReadAllText(Path.Combine(dir,"v4-display.ini")).Contains("sleeve=True"),"Floating cover setting saved");
            Key(Keys.A);
            Key(Keys.D);
            Check(!(bool)Get("directorOn") && (float)Call("DirectorPulse",clock)==0,"Director can be disabled");
            Key(Keys.D);
            var sample=typeof(View).GetMethod("NormalizeBass",BindingFlags.NonPublic|BindingFlags.Static);
            float[] bass=(float[])sample.Invoke(null,new object[]{new float[]{-80,-7,-90,-90,-90,-90}});
            Check(bass[0]==0 && bass[1]>.8 && bass[2]<bass[1] && bass[3]>bass[4],"Bass response attacks and decays");
            var type=typeof(View).GetNestedType("GardenWidget",BindingFlags.NonPublic);
            using(var window=(Form)Activator.CreateInstance(type,view))
            {
                window.StartPosition=FormStartPosition.Manual;
                window.Location=new Point(-10000,-10000);window.Opacity=0;
                window.Show();using(Render(window,Shot("Desktop widget"))){}
                var hit=type.GetMethod("Hit",BindingFlags.NonPublic|BindingFlags.Static);
                Check((int)hit.Invoke(null,new object[]{new Point(198,145)})==1 &&
                    (int)hit.Invoke(null,new object[]{new Point(45,119)})==6,"Widget play and seek targets");
                type.GetMethod("OnMouseUp",Flags).Invoke(window,new object[]{new MouseEventArgs(MouseButtons.Left,1,200,119,0)});
                Check(seeks==1 && clock==17500,"Widget uses MusicBee seek callback");
                window.Close();
            }
            clock=10200;
            Call("OpenAlignment");
            var panel=(Form)Get("alignmentWindow");
            panel.Opacity=0;panel.Location=new Point(-11000,-11000);
            using(Render(panel,Shot("Vocal alignment"))){}
            ((Button)FindText(panel,"Preview")).PerformClick();
            Check(!ReferenceEquals(Get("document"),lyrics) && Get("alignment")!=null,"Alignment preview active");
            using(Render(view)){}
            ((Button)FindText(panel,"Restore original")).PerformClick();
            Check(ReferenceEquals(Get("document"),lyrics),"Original timing restored");
            panel.Close();
            Key(Keys.F);
            Check(Get("personal")!=null,"Favourite shortcut initializes gallery");
            view.SetTrackHeader("Juice WRLD","Colour study");
            Check(Get("outgoingCover")!=null && (int)Get("mixMs")==0,"Owned artwork during a transition");
            using(Render(view)){}
            Color a=(Color)Get("skyAccent");
            view.SetTrackHeader("XXXTentacion","Colour study");
            Call("TickDirector",900,true);
            using(Render(view)){}
            Color b=(Color)Get("skyAccent");
            Check(a.B>a.R && b.R>b.B && Get("outgoingCover")==null,"Artist palettes and transition disposal");
            Set("memoryMode",true);
            Check(Role(6)==0,"Memory practice hides singer assignments");
            Set("memoryMode",false);
            view.SetLoading("Loading");
            Check(Role(6)==0,"Track changes clear vocal credits");
            string wav=Environment.GetEnvironmentVariable("SG_SILENCE");
            if(!string.IsNullOrEmpty(wav))
            {
                view.SetAudioFile(wav);
                Call("TickDirector",50,true);
                var worker=Get("bassPass");
                var field=worker.GetType().GetField("Envelope");
                for(int i=0;i<200 && field.GetValue(worker)==null;i++)System.Threading.Thread.Sleep(50);
                var levels=(float[])field.GetValue(worker);
                Check(levels!=null && levels.Length>20 && levels.All(x=>x==0),"Local decoder returns zero bass for silence");
                view.SetTrackIdentity("new");
                Check(Get("bassPass")==null,"Track changes release decoder");
            }
            view.Stop();
            Console.WriteLine("Director checks passed: "+checks);return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
