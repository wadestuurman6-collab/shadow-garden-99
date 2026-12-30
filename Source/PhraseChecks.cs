using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using MusicBeePlugin;

static class PhraseChecks
{
    static int position = 10800, duration = 30000, seeks, count;
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static Plugin.KaraokeLyricsControl view;
    static object Read(string name) => view.GetType().GetField(name, Flags).GetValue(view);
    static void Set(string name, object value) => view.GetType().GetField(name, Flags).SetValue(view, value);
    static object Call(string name, params object[] values) => view.GetType().GetMethod(name,Flags).Invoke(view,values);
    static void Check(bool ok, string msg) { if (!ok) throw new Exception(msg); count++; Console.WriteLine("PASS "+msg); }
    static void Frame(string path = null)
    {
        using var b = new Bitmap(view.Width, view.Height);
        view.DrawToBitmap(b, view.ClientRectangle);
        if (path != null) b.Save(path,ImageFormat.Png);
    }
    static RectangleF Rail => (RectangleF)Read("studioSeek");
    static int X(int time) => (int)Math.Round(Rail.Left + Rail.Width * time / duration);
    static MouseEventArgs Mouse(int time) => new MouseEventArgs(MouseButtons.Left,1,X(time),(int)Rail.Top+8,0);
    static void Start(int time, bool shift=true) { Call("BeginRailGesture",X(time),shift); }
    static void Finish(int time) { Call("OnMouseUp",Mouse(time)); }
    static Plugin.LyricsDocument Demo()
    {
        string[] lines = { "We left the city behind", "One last turn of the key", "No lights in the valley",
            "The road opens wide", "I hear the ocean", "Under the wheels", "Follow the shoreline",
            "All the way home", "Stay until sunrise", "When the sky turns gold" };
        var d = new Plugin.LyricsDocument { IsSynced=true,HasTrueWordTiming=true,Source="Original fixture" };
        for (int i=0;i<lines.Length;++i)
        {
            long start = 1000+i*2800;
            var row = new Plugin.LyricLine { Text=lines[i], StartMs=start, EndMs=start+2700 };
            var words = lines[i].Split(' ');
            for(int j=0;j<words.Length;j++)
                row.Words.Add(new Plugin.LyricWord { Text=words[j]+(j+1<words.Length?" ":""),
                    StartMs=start+j*2700/words.Length, EndMs=start+(j+1)*2700/words.Length });
            d.Lines.Add(row);
        }
        return d;
    }
    static void SearchTests()
    {
        var d = Plugin.LyricsLoader.ParseLrc("[00:01.00]Don’t wait, café\n[00:05.00]Lights in the sky\n[00:08.00][Chorus]\n[00:09.00]Here again\n[00:12.00]Here again",15000,"fixture");
        Check(StudioTools.FindLines(d,"DONT wait cafe").SequenceEqual(new[]{0}),"Case, accents and apostrophes");
        var results=StudioTools.FindPassages(d,"cafe   LIGHTS in",out var pairs);
        Check(results.SequenceEqual(new[]{0}) && pairs.SetEquals(new[]{0}),"Two-line phrase maps to its first timestamp");
        Check(StudioTools.FindLines(d,"lights in").SequenceEqual(new[]{1}),"No duplicate from preceding row");
        Check(StudioTools.FindLines(d,"sky chorus").Count==0 && StudioTools.FindLines(d,"sky here").Count==0,"Section markers break phrases");
        Check(StudioTools.FindLines(d,"again here").SequenceEqual(new[]{3}),"Repeated lyrics remain searchable");
        Check(StudioTools.FindLines(d,",").SequenceEqual(new[]{0}),"Literal punctuation query");
        Check(StudioTools.FindLines(d,"").Count==5 && StudioTools.FindLines(null,"").Count==0,"Empty search and no document");
    }
    [STAThread] static int Main(string[] args)
    {
        try {
            SearchTests();
            var directory=args[0];
            var api = new Plugin.MusicBeeApiInterface { Player_GetPosition=()=>position, Player_GetPlayState=()=>Plugin.PlayState.Paused,
                NowPlaying_GetDuration=()=>duration, Player_SetPosition=p=>{position=p; seeks++;return true;} };
            Application.EnableVisualStyles();
            using var host = new Form{ClientSize=new Size(460,820),ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,
                Location=new Point(-12000,-12000),Opacity=0 };
            using var surface = new Plugin.KaraokeLyricsControl(api){ Dock=DockStyle.Fill, CacheFolder=Path.GetTempPath() };
            view=surface; host.Controls.Add(view);host.Show(); ((Timer)Read("timer")).Stop();
            foreach(string key in new[]{"lyricsFlow","animatedWordFlow","studioChrome","cinematicMode","sovereignDisplay","highContrast"}) Set(key,true);
            foreach(string key in new[]{"signatureStyle","songMapEnabled","audioReactive","reduceMotion","flowInterludes"}) Set(key,false);
            view.SetTrackIdentity("Test"); view.SetTrackHeader("Shadow Garden","Coastline");
            var doc=Demo();view.SetLyrics(doc); Set("lyricOffsetMs",250);Set("practicePreRoll",1000);
            Frame(Path.Combine(directory,"Flow.png"));
            Check(Rail.Width>250,"Real Sovereign timeline exists");
            Call("OnMouseMove",Mouse(4000));Frame();
            Check(seeks==0,"Hover never seeks");
            Start(6900); Call("OnMouseMove",Mouse(13000));Frame(Path.Combine(directory,"Loop.png"));
            Check(seeks==0 && (bool)Read("phraseDrag"),"No seek before release");
            Finish(13000);Call("OnLyricsMouseClick",view,Mouse(13000));
            Check(seeks==1 && (int)Read("practiceStart")==6350 && (int)Read("practiceEnd")==14650 && position==5350,"Whole rows, offset, lead-in and only one seek");
            Frame();
            var stop=((Dictionary<string,RectangleF>)Read("studioHits"))["endloop"];
            Call("OnLyricsMouseClick",view,new MouseEventArgs(MouseButtons.Left,1,(int)stop.Left+4,(int)stop.Top+5,0));
            Check(!(bool)Read("practiceEnabled") && seeks==1,"Stop loop keeps playback position");
            Start(13000); Finish(6900);
            Check(seeks==2 && (int)Read("practiceStart")==6350 && (int)Read("practiceEnd")==14650,"Reverse drag selects same range");
            Start(4300);Finish(4300);
            Check(seeks==3 && (int)Read("practiceStart")==3550 && (int)Read("practiceEnd")==6250,"Shift-click loops a single lyric");
            Start(12000); Call("OnKeyDown",new KeyEventArgs(Keys.Escape));Finish(19000);
            Check(seeks==3 && !view.Capture && !(bool)Read("seekDragging"),"Escape cancels");
            Start(11000);view.Capture=false;Finish(21000);Check(seeks==3,"Loss of capture cancels");
            Start(4500);Set("lyricOffsetMs",350);Finish(5000);Check(seeks==3,"Changed timing cancels");
            Set("lyricOffsetMs",250);Start(6000);view.SetLyrics(Demo());Finish(11000);Check(seeks==3,"Changed document cancels");
            Start(4500);view.SetTrackIdentity("New");Finish(16000);Check(seeks==3,"Track switch cancels");
            view.SetLyrics(doc);Set("memoryMode",true);Frame();Start(4000);Frame();Finish(9500);
            Check(seeks==3,"Hidden lyrics cannot be selected for looping");
            Set("memoryMode",false);Set("flowBrowsing",true);Start(4000,false);Finish(18000);
            Check(seeks==4 && Math.Abs(position-18000)<80 && !(bool)Read("flowBrowsing"),"Normal seek and automatic live follow");
            Set("signatureStyle",true);Set("memoryMode",true);Frame();Call("OnMouseMove",Mouse(12000));Frame();
            Check(!(bool)view.GetType().GetProperty("CanPreviewWords",Flags).GetValue(view,null),"Memory mode disables text in the common seek preview");
            Set("memoryMode",false);Set("lyricOffsetMs",250);Frame();Call("OnMouseMove",Mouse(12000));Frame();
            Check((string)Read("signatureSeekPreviewLyric")=="I hear the ocean","Signature preview uses the adjusted position");
            Set("memoryMode",false);Set("signatureStyle",false);Set("sovereignDisplay",true);
            foreach(int width in new[]{290,430,1000})
            {
                host.ClientSize=new Size(width,740); Frame(); Start(8500);Call("OnMouseMove",Mouse(11500));Frame();
                Call("OnKeyDown",new KeyEventArgs(Keys.Escape));Check(seeks==4,"Preview at width "+width);
            }
            Set("sovereignDisplay",false);Frame();Start(4000);Call("OnMouseMove",Mouse(13000));Frame();Finish(13000);
            Check(seeks==5,"Requiem timeline loop");
            duration=0;Call("BeginRailGesture",80,true);Call("OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,80,200,0));Check(seeks==5,"Unknown duration cannot seek");
            view.Stop();Console.WriteLine("Phrase checks passed: "+count);return 0;
        } catch(Exception e) { Console.Error.WriteLine(e);return 1; }
    }
}
