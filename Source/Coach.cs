using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Diagnostics;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace MusicBeePlugin;

public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private CoachWindow coachWindow;
        private bool CoachMicActive => coachWindow?.IsListening==true;
        private void StopCoach()
        {
            var active=coachWindow;
            coachWindow=null;
            if(active!=null && !active.IsDisposed) active.Close();
        }
        private void OpenCoach()
        {
            if(parentPanel!=null){RootView.OpenCoach();return;}
            if(controlStopped || IsDisposed) return;
            if(coachWindow!=null && !coachWindow.IsDisposed){coachWindow.Activate();return;}
            var w=new CoachWindow(this);
            coachWindow=w;
            w.FormClosed+=delegate{if(coachWindow==w)coachWindow=null;};
            w.Show(FindForm());
        }

        // Frequencies live only in this window. Scores are stored independently for
        // matching the lead voice, octave-flexible mode and single note exercises.
        private sealed class CoachWindow : Form
        {
            private readonly KaraokeLyricsControl view;
            private readonly string identity;
            private readonly System.Windows.Forms.Timer pulse=new System.Windows.Forms.Timer { Interval=80 };
            private readonly Label status, difficult, line;
            private readonly ComboBox input, target;
            private readonly CheckBox octave;
            private readonly NumericUpDown delay;
            private readonly Button analyse, micButton, practise;
            private readonly CoachPlot plot;
            private readonly Stopwatch elapsed=Stopwatch.StartNew();
            private readonly Dictionary<int,CoachStats> rank=new Dictionary<int,CoachStats>();
            private readonly Color ink=Color.FromArgb(16,11,28), panel=Color.FromArgb(36,27,55),
                paper=Color.FromArgb(248,242,255), mauve=Color.FromArgb(201,175,239), gold=Color.FromArgb(255,215,147);
            private ISingingMicrophone microphone;
            private CancellationTokenSource analysis;
            private LyricsDocument rankedDocument;
            private int rankedOffset;
            private int[] guide;
            private int weakest=-1, loopStart=-1, loopEnd=-1;
            private bool OwnsLoop=>view.practiceEnabled && loopStart>=0 && view.practiceStart==loopStart && view.practiceEnd==loopEnd;
            private int lastPosition=-1;
            private long lastTick;
            private bool closed;
            private DelayFit fit33=new DelayFit();
            private readonly List<int> notes32=new List<int>();
            private readonly CoachStats score=new CoachStats();
            private readonly float scale;
            private readonly Font heading, bold;
            public bool IsListening => microphone!=null;
            public bool IsAnalysing => analysis!=null;
            private bool Follow => target.SelectedIndex==0;
            private int FixedNote => 36+target.SelectedIndex-1;
            private bool Current => !closed && !IsDisposed && !view.IsDisposed && !view.controlStopped && identity==view.trackIdentity;

            private int U(int n)=>(int)Math.Round(n*scale);
            private T Place<T>(T c,int x,int y,int w,int h) where T : Control
            {
                c.Bounds=new Rectangle(U(x),U(y),U(w),U(h));
                Controls.Add(c);
                return c;
            }
            private Label Caption(string s,int x,int y,int w,int h,Color color,Font font=null)
                => Place(new Label{Text=s,UseMnemonic=false,AutoEllipsis=true,Font=font??Font,
                    ForeColor=color,TextAlign=ContentAlignment.MiddleLeft},x,y,w,h);
            private Button ActionAt(string s,int x,int y,int w,Action click,bool bright=false)
            {
                var b=Place(new Button{Text=s,FlatStyle=FlatStyle.Flat,BackColor=bright?mauve:panel,
                    ForeColor=bright?ink:paper,Cursor=Cursors.Hand,Font=bold},x,y,w,36);
                b.FlatAppearance.BorderSize=0;
                b.Click+=(sender,e)=>click();
                return b;
            }
            private ComboBox Choices(string name,int x,int y,int w)
                => Place(new ComboBox { AccessibleName=name,DropDownStyle=ComboBoxStyle.DropDownList,
                    FlatStyle=FlatStyle.Flat,BackColor=panel,ForeColor=paper,DropDownWidth=U(Math.Max(220,w)) },x,y,w,30);

            public CoachWindow(KaraokeLyricsControl owner)
            {
                view=owner;identity=owner.trackIdentity;
                AutoScaleMode=AutoScaleMode.None;
                using(var g=CreateGraphics())scale=Math.Max(1,g.DpiX/96f);
                Text="Singing coach  ·  Shadow Garden";
                StartPosition=FormStartPosition.CenterParent;
                KeyPreview=true;ShowInTaskbar=false;MaximizeBox=false;
                FormBorderStyle=FormBorderStyle.FixedDialog;
                BackColor=ink;ForeColor=paper;
                Font=new Font("Segoe UI",9.5f);
                heading=new Font("Segoe UI Semibold",19f);
                bold=new Font("Segoe UI Semibold",9.5f);
                AutoScroll=true;AutoScrollMinSize=new Size(U(746),U(588));
                var screen=Screen.FromControl(view).WorkingArea;
                ClientSize=new Size(Math.Min(U(746),Math.Max(320,screen.Width-40)),Math.Min(U(588),Math.Max(250,screen.Height-65)));
                Caption("S H A D O W   G A R D E N      /      S I N G I N G   C O A C H",22,11,505,23,gold,bold);
                Caption(string.IsNullOrWhiteSpace(view.title)?"Pitch practice":view.title,20,32,690,41,paper,heading);
                Caption("Microphone",22,81,270,21,mauve,bold);
                Caption("Target",311,81,217,21,mauve,bold);
                input=Choices("Microphone input",22,105,276);
                input.Items.AddRange(GardenWaveNative.Devices(true).ToArray());
                input.SelectedIndex=Math.Max(0,input.FindStringExact(view.singingOptions?.Microphone??""));
                target=Choices("Target pitch",311,105,214);
                target.Items.Add("Song vocals");
                for(int i=36;i<=84;i++)
                {
                    double hz=440*Math.Pow(2,(i-69)/12.0);
                    target.Items.Add(SingingTools.NoteName(hz)+"     ·     "+hz.ToString("0.0",CultureInfo.InvariantCulture)+" Hz");
                }
                bool song=!string.IsNullOrWhiteSpace(identity) && !string.IsNullOrWhiteSpace(view.singingFileUrl);
                target.SelectedIndex=song?0:22; // A3
                analyse=ActionAt("Analyse song",539,98,185,Analyse);
                octave=Place(new CheckBox{Text="Accept other octaves",Checked=true,ForeColor=paper,AutoSize=false},22,141,248,28);
                Caption("Mic delay (ms)",311,141,113,28,mauve);
                delay=Place(new NumericUpDown{Minimum=0,Maximum=600,Value=90,Increment=10,
                    AccessibleName="Mic delay in milliseconds",BackColor=panel,ForeColor=paper},429,142,96,26);
                micButton=ActionAt("Start mic",539,138,185,ToggleMic,true);
                plot=Place(new CoachPlot(),22,187,702,181);
                line=Caption("",23,375,701,30,paper,bold);
                difficult=Caption("",23,414,500,38,gold,bold);
                practise=ActionAt("Loop weak line",539,415,185,LoopWeak);
                status=Caption("",23,460,699,50,mauve);
                Caption("Use headphones. Only voiced moments count. Scores stay on this PC. No mic audio is saved.",23,509,702,27,paper);
                ActionAt("Close",611,541,113,Close);
                Caption("Pitch estimates can be less reliable with harmonies and background vocals.",23,540,570,37,mauve);
                target.SelectedIndexChanged+=(s,e)=>Reset();
                octave.CheckedChanged+=(s,e)=>Reset();
                KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;Close();}};
                pulse.Tick+=(s,e)=>TickCoach();
                Reset();
                pulse.Start();
            }

            private void Reset()
            {
                fit33=new DelayFit();notes32.Clear();rank.Clear();score.Clear();lastPosition=-1;
                rankedDocument=view.document;rankedOffset=view.lyricOffsetMs;
                weakest=-1;plot.ResetTrail();plot.Best=ReadBest();
                plot.Score=-1;plot.Reference=Follow?0:FixedNote*100;
                status.Text=Follow?(guide==null?"Analyse the current song locally, or choose a single note in Target to practise without analysis.":
                    "Guide ready. Start the mic and sing while MusicBee plays. Singing in tune scores up to 100%."):
                    "Hold the target note. The vertical distance between your voice and the gold line shows pitch error.";
                plot.Feedback="Mic off";
                plot.Invalidate();ControlsForState();UpdateWeak();ShowLyric(view.ReadPosition());
            }
            private void ControlsForState()
            {
                bool free=!IsListening && analysis==null;
                input.Enabled=target.Enabled=free;
                octave.Enabled=free && Follow;
                delay.Enabled=Follow;
                analyse.Enabled=Follow && !IsListening;
                analyse.Text=analysis!=null?"Cancel analysis":guide==null?"Analyse song":"Analyse again";
                micButton.Enabled=analysis==null && (!Follow || guide!=null);
                micButton.Text=IsListening?"Stop mic":"Start mic";
                micButton.BackColor=IsListening?gold:mauve;
            }

            private string ScorePath()
            {
                if(string.IsNullOrEmpty(view.settingsFolder) || (Follow && string.IsNullOrEmpty(identity)))return null;
                string tag=Follow?"song|"+identity+"|"+octave.Checked:"hold|"+FixedNote;
                using var sha=SHA256.Create();
                string key=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(tag))).Replace("-","");
                return Path.Combine(view.settingsFolder,"coach-bests",key+".txt");
            }
            private int ReadBest()
            {
                try
                {
                    string path=ScorePath();
                    if(path!=null && File.Exists(path) && new FileInfo(path).Length<16 &&
                        int.TryParse(File.ReadAllText(path),out int best) && best>=0 && best<=100)return best;
                }catch{}
                return -1;
            }
            private void SaveBest()
            {
                if(score.Count<25) {status.Text="Mic off. Sing for at least 25 clear readings to save a best score.";return;}
                if(score.Mean<=plot.Best) {status.Text="Mic off. Session score "+score.Mean+"%.";return;}
                try
                {
                    string path=ScorePath();
                    if(path==null)throw new IOException();
                    SingingTools.WriteAtomic(path,score.Mean.ToString(CultureInfo.InvariantCulture));
                    plot.Best=score.Mean;
                    status.Text="Mic off. New personal best saved   ·   "+plot.Best+"%.";
                }
                catch{status.Text="Mic off. Couldn’t save this score. Check the settings folder.";}
            }

            private void ToggleMic()
            {
                if(IsListening){EndMic();return;}
                if(!Current || analysis!=null || (Follow && guide==null))return;
                if(view.singingPair){status.Text="Stop duet inputs first.";return;}
                if(view.singingMic!=null){status.Text="Stop the Singing Room microphone first.";return;}
                ISingingMicrophone fresh=null;
                try
                {
                    int id=(input.SelectedItem as SingingDevice)?.Id??-1;
                    fresh=view.singingMicFactory(id,-1);
                    fresh.Configure(1f,true,false);
                    fresh.Start();
                    Reset();
                    microphone=fresh;
                    fresh=null;
                    lastTick=elapsed.ElapsedMilliseconds;
                    status.Text=Follow?"Mic on. MusicBee playback drives the guide. Adjust the delay if your voice reaches the display late.":
                        "Mic on. Keep a comfortable volume. Green means you are within 25 cents of the target.";
                    ControlsForState();
                }
                catch(Exception)
                {
                    try{fresh?.Dispose();}catch{}
                    if(IsListening)EndMic();
                    status.Text="Couldn’t open that microphone. Check Windows microphone access or choose another input.";
                }
            }
            private void EndMic()
            {
                var mic=microphone;microphone=null;
                if(mic==null)return;
                try{mic.Dispose();}catch{}
                SaveBest();view.LogPerformance(Follow?(view.title??"Song"):"Pitch target "+Tone32(FixedNote*100),score.Mean,notes32,weakest);
                plot.Voice=0;plot.Feedback="Mic off";plot.Invalidate();
                if(!closed)ControlsForState();
            }

            private async void Analyse()
            {
                if(analysis!=null){analysis.Cancel();return;}
                if(!Current || IsListening || !Follow)return;
                int duration=view.AudioDuration();
                string path=view.SingingSource();
                if(string.IsNullOrEmpty(identity) || string.IsNullOrEmpty(path) || duration<=0 || duration>1200000)
                {status.Text="Choose a local song up to 20 minutes long, or use a single note exercise.";return;}
                if(!SingingEngineFiles.Installed){status.Text="Set up the local Singing Room engine first, or choose a single note.";return;}
                if(view.singingPreparation!=null || view.alignmentAnalysis!=null){status.Text="Let the current vocal analysis finish first.";return;}
                var pending=analysis=new CancellationTokenSource();
                try
                {
                    ControlsForState();status.Text="Checking the vocal cache…";
                    string source=path;
                    foreach(string mode in new[]{"studio","fast"})
                    {
                        string folder=Path.Combine(SingingEngineFiles.Shared,"stems",SingingTools.CacheKey(path,mode));
                        var cached=SingingTools.ReadBacking(folder,duration);
                        if(cached!=null && cached.HasVocals && File.Exists(cached.VocalsPath)){source=cached.VocalsPath;break;}
                    }
                    var progress=new Progress<string>(s=>{if(Current && analysis==pending)status.Text=s;});
                    var next=await Task.Run(()=>CoachGuide.Read(source,source!=path,duration,progress,pending.Token));
                    if(!Current || pending.IsCancellationRequested) return;
                    if(path!=view.SingingSource() || duration!=view.AudioDuration()){status.Text="Song changed. Results discarded.";return;}
                    guide=next;Reset();
                }
                catch(Exception ex)
                {
                    if(Current) status.Text=pending.IsCancellationRequested?"Cancelled.":ex is InvalidOperationException?
                        ex.Message:"Vocal analysis unavailable. Check the local Singing Room engine.";
                }
                finally
                {
                    if(analysis==pending)analysis=null;
                    pending.Dispose();
                    if(Current)ControlsForState();
                }
            }

            private int ShowLyric(int lyricTime)
            {
                var doc=view.document;
                int index=doc?.IsSynced==true?view.FindActiveLine(lyricTime):-1;
                if(index>=0 && index<doc.Lines.Count && SignatureLayout.IsSeekable(doc,doc.Lines[index]) &&
                    lyricTime>=doc.Lines[index].StartMs && lyricTime<doc.Lines[index].EndMs)
                {
                    line.Text=view.memoryMode?"Memory practice":doc.Lines[index].Text;
                    return index;
                }
                line.Text=Follow?"Synced lyrics appear here when available.":"Hold a steady note and aim for the gold line.";
                return -1;
            }
            private void UpdateWeak()
            {
                weakest=-1;
                double low=101;
                foreach(var pair in rank)
                    if(pair.Value.Count>=7 && pair.Value.Mean<low){weakest=pair.Key;low=pair.Value.Mean;}
                practise.Enabled=OwnsLoop || (weakest>=0 && Follow);
                difficult.Text=weakest<0?(Follow?"Clear vocal readings reveal lines to revisit.":"Song mode identifies difficult lines."):
                    "Lowest line   ·   "+low+"%    /    "+(view.memoryMode?"Line "+(weakest+1):view.document.Lines[weakest].Text);
            }
            private void LoopWeak()
            {
                if(!Current)return;
                if(OwnsLoop)
                {
                    view.StopPractice("Practice loop off");loopStart=loopEnd=-1;
                    practise.Text="Loop weak line";UpdateWeak();return;
                }
                if(weakest<0 || !Follow || rankedDocument!=view.document || rankedOffset!=view.lyricOffsetMs)return;
                int at=RequiemTools.AudioTime(view.document.Lines[weakest].StartMs,view.lyricOffsetMs,view.AudioDuration());
                view.LoopSelectedLine(weakest);
                if(view.practiceEnabled && view.practiceStart==at)
                {
                    loopStart=view.practiceStart;loopEnd=view.practiceEnd;
                    practise.Text="Stop loop";
                }
                else status.Text="MusicBee could not loop this line.";
            }
            private void TickCoach()
            {
                if(!Current){if(!closed)Close();return;}
                try
                {
                    if(rankedDocument!=view.document || rankedOffset!=view.lyricOffsetMs)
                    {
                        rank.Clear();rankedDocument=view.document;rankedOffset=view.lyricOffsetMs;UpdateWeak();
                    }
                    int pos=view.AudioPosition();
                    int audioTime=pos-(int)delay.Value;
                    int current=ShowLyric(audioTime+view.lyricOffsetMs);
                    if(loopStart>=0 && !OwnsLoop){loopStart=loopEnd=-1;practise.Text="Loop weak line";UpdateWeak();}
                    bool playing=view.IsPlaybackActive();
                    int targetCents=Follow?(guide!=null && audioTime>=0 && audioTime/50<guide.Length?guide[audioTime/50]:0):FixedNote*100;
                    plot.Reference=targetCents;
                    if(!IsListening){plot.Invalidate();return;}
                    if(!string.IsNullOrWhiteSpace(microphone.Error))
                    {EndMic();status.Text="Microphone disconnected. Select the input again.";return;}
                    long now=elapsed.ElapsedMilliseconds;
                    int advance=pos-lastPosition;
                    long dt=now-lastTick;
                    bool canScore=!Follow || (playing && lastPosition>=0 && advance>0 && advance<=dt+260 && dt<1000);
                    if(!playing || lastPosition<0 || advance!=0 || dt>1500){lastTick=now;lastPosition=playing?pos:-1;}
                    if(Follow && (advance<0 || advance>dt+260))plot.ResetTrail();
                    var r=microphone.Reading;
                    int voice=CoachStats.Pitch(r);
                    plot.Voice=voice;
                    if(view.syncCoach33&&Follow&&canScore){
                        int fit=fit33.Add(guide,pos,voice);
                        if(fit>=0){delay.Value=fit;status.Text="Estimated combined delay   •   "+fit+" ms";}
                    }
                    int diff=voice>0 && targetCents>0?CoachStats.Difference(voice,targetCents,Follow && octave.Checked):0;
                    plot.Feedback=r?.Clipping==true?"Lower your level":Follow && !playing?"Paused":targetCents==0?"Vocal rest":
                        voice==0?"Listening…":Math.Abs(diff)<=25?"In tune":Math.Abs(diff)+" cents "+(diff>0?"sharp":"flat");
                    if(canScore && targetCents>0 && voice>0)
                    {
                        if(notes32.Count<30000)notes32.Add(voice);score.Add(diff);view.heat33.Add(diff);if(view.heat33.Count>600)view.heat33.RemoveRange(0,100);plot.Score=score.Mean;
                        if(Follow && current>=0)
                        {
                            if(!rank.TryGetValue(current,out var lineStats))rank.Add(current,lineStats=new CoachStats());
                            lineStats.Add(diff);
                            if(lineStats.Count==7 || score.Count%6==0)UpdateWeak();
                        }
                    }
                    if(canScore)plot.Sample(targetCents,voice>0 && targetCents>0?targetCents+diff:voice);
                    plot.Invalidate();
                }
                catch(Exception)
                {
                    EndMic();status.Text="Coach stopped. Reopen it to try again.";
                }
            }
            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                Shutdown();base.OnFormClosed(e);
            }
            private void Shutdown()
            {
                if(closed)return;
                closed=true;pulse.Stop();analysis?.Cancel();
                EndMic();guide=null;
                if(OwnsLoop && !view.IsDisposed && !view.controlStopped && identity==view.trackIdentity)view.StopPractice("Practice loop off");
            }
            protected override void Dispose(bool disposing)
            {
                if(disposing)
                {
                    Shutdown();pulse.Dispose();heading?.Dispose();bold?.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}

internal sealed class CoachStats
{
    public int Count { get; private set; }
    private double total;
    public int Mean=>Count==0?-1:(int)Math.Round(total/Count);
    public void Clear(){Count=0;total=0;}
    public void Add(int cents)
    {
        // 20 cents of vibrato or tuning error is inside the centre, a full
        // semitone off earns partial credit, two or more earn zero.
        total+=Math.Max(0,100-Math.Max(0,Math.Abs(cents)-20)*100.0/180);
        Count++;
    }
    public static int Difference(int actual,int goal,bool octave)
    {
        int d=actual-goal;
        return octave?d-1200*(int)Math.Round(d/1200.0):d;
    }
    public static int Pitch(VoiceReading reading)
    {
        if(reading==null || reading.Clipping || !(reading.Frequency>=60 && reading.Frequency<=1100) ||
            !(reading.Confidence>=.80) || !(reading.Rms>=.003))return 0;
        return (int)Math.Round(SingingTools.NoteNumber(reading.Frequency)*100);
    }
}

internal sealed class CoachPlot : Control
{
    private const int Span=74;
    private readonly int[] goldTrail=new int[Span], voiceTrail=new int[Span];
    private int head;
    private readonly Font label=new Font("Segoe UI Semibold",8f), display=new Font("Segoe UI Semibold",16f);
    private readonly Color gold=Color.FromArgb(255,214,140), teal=Color.FromArgb(118,242,211),
        lilac=Color.FromArgb(205,182,255);
    public int Reference,Voice,Score=-1,Best=-1;
    public string Feedback="Mic off";
    public CoachPlot()
    {
        DoubleBuffered=true;ResizeRedraw=true;
        AccessibleName="Pitch guide, microphone level and session score";
        BackColor=Color.FromArgb(25,19,40);
    }
    public void ResetTrail(){Array.Clear(goldTrail,0,Span);Array.Clear(voiceTrail,0,Span);head=0;}
    public void Sample(int pitch,int actual)
    {
        goldTrail[head]=pitch;voiceTrail[head]=actual;head=(head+1)%Span;
    }
    private static string NameOf(int cents)=>cents==0?"—":SingingTools.NoteName(440*Math.Pow(2,(cents-6900)/1200.0));
    protected override void OnPaint(PaintEventArgs e)
    {
        if(Width<100 || Height<60)return;
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        float u=Width/702f;
        using var wash=new LinearGradientBrush(ClientRectangle,Color.FromArgb(51,33,79),Color.FromArgb(22,17,36),6);
        g.FillRectangle(wash,ClientRectangle);
        void Draw(string s,Font f,Color c,int x,int y,int w,int h)
            => TextRenderer.DrawText(g,s,f,new Rectangle((int)(x*u),(int)(y*u),(int)(w*u),(int)(h*u)),c,
                TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
        void Stat(string name,string value,int x,int width,Color color)
        {
            Draw(name,label,color,x,9,width,16);
            Draw(value,display,Color.White,x,24,width,31);
        }
        Stat("TARGET",NameOf(Reference),15,96,gold);
        Stat("VOICE",NameOf(Voice),118,96,teal);
        Stat("PITCH",Feedback,222,260,lilac);
        Stat("SCORE",Score<0?"—":Score+"%",495,92,lilac);
        Stat("BEST",Best<0?"—":Best+"%",597,90,gold);
        float w=Width-32*u;
        using var faint=new Pen(Color.FromArgb(32,lilac),u);
        for(int k=0;k<=4;k++)g.DrawLine(faint,16*u,(66+24*k)*u,16*u+w,(66+24*k)*u);
        for(int k=0;k<=12;k++)g.DrawLine(faint,16*u+w*k/12,66*u,16*u+w*k/12,162*u);
        int center=Reference;
        for(int i=1;center==0 && i<=Span;i++)center=goldTrail[(head+Span-i)%Span];
        if(center==0)center=Voice==0?5700:Voice;
        int spread=220;
        foreach(int p in goldTrail)if(p!=0)spread=Math.Max(spread,Math.Abs(p-center)+90);
        float Y(int cents)=>(114-46*Math.Max(-1f,Math.Min(1f,(cents-center)/(float)spread)))*u;
        void Trace(int[] points,Color c)
        {
            using var glow=new Pen(Color.FromArgb(30,c),8*u){StartCap=LineCap.Round,EndCap=LineCap.Round};
            using var stroke=new Pen(c,2*u){StartCap=LineCap.Round,EndCap=LineCap.Round};
            using var dot=new SolidBrush(c);
            int last=0;PointF previous=PointF.Empty;
            for(int j=0;j<Span;j++)
            {
                int v=points[(head+j)%Span];
                if(v>0)
                {
                    PointF now=new PointF(16*u+j*w/(Span-1),Y(v));
                    if(last>0 && Math.Abs(last-v)<450)
                    {
                        g.DrawLine(glow,previous,now);g.DrawLine(stroke,previous,now);
                    }
                    else g.FillEllipse(dot,now.X-u,now.Y-u,2*u,2*u);
                    previous=now;
                    if(j+1==Span)g.FillEllipse(dot,now.X-4*u,now.Y-4*u,8*u,8*u);
                }
                last=v;
            }
        }
        Trace(goldTrail,gold);Trace(voiceTrail,teal);
        if(!goldTrail.Any(x=>x!=0))
            Draw("GOLD   Target       /       MINT   Your voice",label,lilac,222,99,350,30);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){label.Dispose();display.Dispose();}
        base.Dispose(disposing);
    }
}

internal static class CoachGuide
{
    internal static int[] Read(string source,bool stem,int duration,IProgress<string> progress,CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        SingingEngineFiles.Extract("","Alignment.py");
        string script=SingingEngineFiles.Extract("","Coach.py");
        string python=SingingEngineFiles.RealPython(SingingEngineFiles.Python);
        string Q(string arg)=>SingingTools.QuoteArgument(arg);
        var start=new ProcessStartInfo
        {
            FileName=python,WorkingDirectory=Path.GetDirectoryName(script),
            UseShellExecute=false,CreateNoWindow=true,
            Arguments="-I -B -X utf8 -u "+Q(script)+" "+Q(source)+" "+Q(SingingEngineFiles.Root)+
                      (stem?" stem ":" mix ")+duration.ToString(CultureInfo.InvariantCulture),
            RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8
        };
        foreach(string key in new[]{"PYTHONHOME","PYTHONPATH","PYTHONEXECUTABLE","__PYVENV_LAUNCHER__"})
            start.EnvironmentVariables.Remove(key);
        if(python!=SingingEngineFiles.Python)start.EnvironmentVariables["__PYVENV_LAUNCHER__"]=SingingEngineFiles.Python;
        start.EnvironmentVariables["TORCH_HOME"]=Path.Combine(SingingEngineFiles.Root,"models");
        start.EnvironmentVariables["HF_HUB_OFFLINE"]="1";
        cancellation.ThrowIfCancellationRequested();
        using var process=Process.Start(start);
        process.BeginErrorReadLine();
        SingingProcessJob job=null;
        try{job=new SingingProcessJob(process);} catch(IOException){}
        using (job)
        using (var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellation))
        using (timeout.Token.Register(()=>{try{if(!process.HasExited)process.Kill();}catch{}}))
        {
            timeout.CancelAfter(TimeSpan.FromMinutes(30));
            string result=null,problem="Vocal analysis stopped. Check the local Singing Room engine.",row;
            while((row=process.StandardOutput.ReadLine())!=null)
            {
                cancellation.ThrowIfCancellationRequested();
                if(row.StartsWith("stage "))progress.Report(row.Substring(6));
                if(row.StartsWith("guide "))result=row.Substring(6);
                if(row.StartsWith("problem "))problem=row.Substring(8);
            }
            process.WaitForExit();
            cancellation.ThrowIfCancellationRequested();
            if(process.ExitCode!=0 || string.IsNullOrEmpty(result) || result.Length>170000)
                throw new InvalidOperationException(problem);
            var notes=result.Split(',').Select(n=>int.Parse(n,CultureInfo.InvariantCulture)).ToArray();
            if(notes.Length>24040 || notes.Any(p=>p<0 || p>12700) || Math.Abs(notes.Length*50-duration)>1600)
                throw new InvalidDataException();
            return notes;
        }
    }
}
