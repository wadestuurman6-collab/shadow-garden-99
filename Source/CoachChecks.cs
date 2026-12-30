using MusicBeePlugin;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using View=MusicBeePlugin.Plugin.KaraokeLyricsControl;

internal static class CoachChecks
{
    // All readings below are numerical fixtures. The test device cannot access audio.
    private sealed class Mic : ISingingMicrophone
    {
        public VoiceReading Reading {get;set;}=ReadingAt(220);
        public string Error {get;set;}="";
        public bool Recording=>false;
        public int SampleRate=>44100;
        public bool Closed,Started,Monitor;
        public void Configure(float gain,bool gate,bool monitor){Monitor=monitor;}
        public void Start(){Started=true;}
        public void Dispose(){Closed=true;}
        public void StartRecording(string path){throw new InvalidOperationException("Unexpected recording");}
        public void StopRecording(){throw new InvalidOperationException("Unexpected recording");}
    }
    private const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
    private static int count;
    private static VoiceReading ReadingAt(double hz)=>new VoiceReading{Frequency=hz,Rms=.12f,Confidence=.95};
    private static object Read(object target,string name)=>target.GetType().GetField(name,Flags).GetValue(target);
    private static void Set(object target,string name,object value)=>target.GetType().GetField(name,Flags).SetValue(target,value);
    private static object Call(object target,string name,params object[] args)=>target.GetType().GetMethod(name,Flags).Invoke(target,args);
    private static void Check(bool ok,string name)
    {
        if(!ok)throw new InvalidOperationException(name);
        Console.WriteLine("PASS "+name);count++;
    }
    [STAThread] private static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"sg-coach-"+Guid.NewGuid().ToString("N"))).FullName;
            int position=0,seeks=0;
            bool playing=true;
            var api=new Plugin.MusicBeeApiInterface{
                Player_GetPosition=()=>position,NowPlaying_GetDuration=()=>12000,
                Player_GetPlayState=()=>playing?Plugin.PlayState.Playing:Plugin.PlayState.Paused,
                Player_SetPosition=pos=>{position=pos;seeks++;return true;}
            };
            using var view=new View(api){CacheFolder=dir};
            ((Timer)Read(view,"timer")).Stop();
            view.SetTrackIdentity("mocks");
            view.SetTrackHeader("Shadow Garden","Violet Tide");
            view.SetAudioFile(Path.Combine(dir,"mock.wav"));
            var words=new Plugin.LyricsDocument{IsSynced=true};
            words.Lines.Add(new Plugin.LyricLine{StartMs=0,EndMs=2000,Text="Stay a little longer"});
            words.Lines.Add(new Plugin.LyricLine{StartMs=2000,EndMs=4000,Text="Let the tide come in"});
            words.Lines.Add(new Plugin.LyricLine{StartMs=4000,EndMs=8000,Text="Headlights on the water"});
            view.SetLyrics(words);
            Mic mic=null;
            Set(view,"singingMicFactory",new Func<int,int,ISingingMicrophone>((i,o)=>mic=new Mic()));
            var windowType=typeof(View).GetNestedType("CoachWindow",BindingFlags.NonPublic);
            Form NewWindow()
            {
                var form=(Form)Activator.CreateInstance(windowType,view);
                form.Opacity=0;
                form.StartPosition=FormStartPosition.Manual;
                form.Location=new Point(-15000,-15000);
                form.Show();
                ((Timer)Read(form,"pulse")).Stop();
                return form;
            }
            using var w=NewWindow();
            object plot=Read(w,"plot");
            Check(mic==null && !((Button)Read(w,"micButton")).Enabled,"No microphone or capture on open");
            Check(!Directory.Exists(Path.Combine(dir,"coach-bests")),"No score file on open");
            var guide=Enumerable.Repeat(5700,240).ToArray();
            Array.Clear(guide,120,10);
            Set(w,"guide",guide);Call(w,"Reset");
            Call(w,"ToggleMic");
            Check(mic.Started && !mic.Monitor && !mic.Recording,"Explicit start with monitoring and recording off");
            void Tick(){Call(w,"TickCoach");position+=80;}
            int Count()=> (int)Read(w,"score").GetType().GetProperty("Count").GetValue(Read(w,"score"));
            playing=false;for(int i=0;i<4;i++)Tick();
            Check(Count()==0,"Song scoring paused with MusicBee");
            playing=true;position=200;Tick();Tick();
            Check(Count()==1 && (int)Read(plot,"Score")==100,"Pitch on target");
            mic.Reading=ReadingAt(440);Tick();
            Check(Count()==2 && (int)Read(plot,"Score")==100,"Accept another octave when selected");
            mic.Reading=ReadingAt(220);mic.Reading.Confidence=.4;Tick();
            mic.Reading=ReadingAt(220);mic.Reading.Clipping=true;Tick();
            mic.Reading=ReadingAt(0);Tick();
            Check(Count()==2,"Clipped, quiet and uncertain input excluded");
            mic.Reading=ReadingAt(220);
            while(position<2200)Tick();
            mic.Reading=ReadingAt(245);
            while(position<4100)Tick();
            Check((int)Read(w,"weakest")==1 && ((Button)Read(w,"practise")).Enabled && seeks==0,
                "Difficult line proposed without automatic seeking");
            for(int i=0;i<19;i++){mic.Reading=ReadingAt(216+Math.Sin(i*.35)*2.5);Tick();}
            using(var frame=new Bitmap(w.Width,w.Height))
            {
                w.DrawToBitmap(frame,new Rectangle(Point.Empty,w.Size));
                frame.Save(Path.Combine(args[0],"Singing coach.png"),ImageFormat.Png);
            }
            int before=Count();position=6160;Tick();Tick();
            Check(before==Count(),"No score across a seek or unvoiced guide section");
            Call(w,"ToggleMic");
            Check(mic.Closed,"Stop disposes the microphone");
            int best=(int)Read(plot,"Best");
            Check(best>0 && best<100 && (int)Call(w,"ReadBest")==best,"Best persisted for this track only");
            ((CheckBox)Read(w,"octave")).Checked=false;
            Check((int)Read(plot,"Best")==-1,"Octave matching has a separate best");
            ((CheckBox)Read(w,"octave")).Checked=true;
            Call(w,"ToggleMic");position=200;mic.Reading=ReadingAt(247);
            for(int i=0;i<22;i++)Tick();
            Call(w,"LoopWeak");
            Check(seeks==1 && (bool)Read(view,"practiceEnabled"),"User can loop the weakest line");
            Set(w,"weakest",1);
            Call(w,"LoopWeak");
            Check(!(bool)Read(view,"practiceEnabled"),"Practice loop can stop");
            mic.Error="input gone";Tick();
            Check(mic.Closed && (int)Call(w,"ReadBest")==best,"Device disconnect releases microphone and preserves best");
            ((ComboBox)Read(w,"target")).SelectedIndex=22;
            Call(w,"ToggleMic");playing=false;
            for(int i=0;i<28;i++)Tick();
            Check((int)Read(plot,"Score")==100 && Count()==28,"Single note mode works without playback or AI");
            Set(view,"coachWindow",w);Call(view,"StopCoach");
            Check(mic.Closed && w.IsDisposed && Read(view,"coachWindow")==null,"Shutdown releases active coach microphone");
            view.SetTrackIdentity("other");
            using var second=NewWindow();
            ((ComboBox)Read(second,"target")).SelectedIndex=0;
            Check((int)Call(second,"ReadBest")==-1,"A new song has no inherited recording score");
            using(var helper=typeof(Plugin).Assembly.GetManifestResourceStream("ShadowGarden.Coach.py"))
                Check(helper!=null && helper.Length>2000,"Local guide helper embedded");
            view.Stop();
            Console.WriteLine("Coach checks passed: "+count);
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
