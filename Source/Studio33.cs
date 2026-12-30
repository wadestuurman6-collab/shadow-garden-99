using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Media;
using System.Threading.Tasks;
namespace MusicBeePlugin;

internal sealed class VocalSettings {
    public volatile int Tune, Harmony, Compress, Gate;
    public volatile int[] Eq=new int[5];
}
internal sealed class VocalStrip {
    readonly double[] coeff=new double[4],z=new double[4],gain=new double[5];
    readonly float[] ring;
    readonly int span;
    int at;
    double env,gate=1,target,phase=.5,harmonic=.5,ratio=1,normal,wet;
    int[] last;
    bool bypass=true;
    public VocalStrip(int rate){
        span=Math.Max(80,rate*42/1000);ring=new float[span+10];
        int[] cuts={170,500,1700,5000};
        for(int i=0;i<4;i++)coeff[i]=1-Math.Exp(-2*Math.PI*cuts[i]/rate);
    }
    public void Setup(VocalSettings fx,VoiceReading voice){
        if(fx==null){bypass=true;return;}
        int[] eq=fx.Eq;
        if(eq!=last){for(int i=0;i<5;i++)gain[i]=Math.Pow(10,eq[i]/20d);last=eq;}
        bypass=fx.Tune==0&&fx.Harmony==0&&fx.Compress==0&&fx.Gate==0&&gain.All(x=>x==1);
        double hz=voice.Frequency;
        bool clear=hz>=60&&hz<1100&&voice.Confidence>=.80;
        double n=clear?SingingTools.NoteNumber(hz):0;
        target=clear?Math.Pow(2,(Math.Round(n)-n)*fx.Tune/1200.0):1;
        normal=fx.Compress*.01;wet=clear?fx.Harmony*.005:0;
        threshold=fx.Gate*.00015;active=fx.Tune>0;
    }
    bool active;
    double threshold;
    double Sample(double d){
        double x=at-3-d*span;if(x<0)x+=ring.Length;
        int i=(int)x;return ring[i]+(ring[(i+1)%ring.Length]-ring[i])*(x-i);
    }
    double Shift(ref double p,double r){
        p+=(1-r)/span;if(p<0)p+=1;if(p>=1)p-=1;
        double f=.5-.5*Math.Cos(2*Math.PI*p);
        return f*Sample(p)+(1-f)*Sample(p<.5?p+.5:p-.5);
    }
    public short Mix(short dry){
        if(bypass)return dry;
        double x=dry/32768d;env+=(Math.Abs(x)-env)*(Math.Abs(x)>env?.015:.0003);
        gate+=((env>threshold||threshold==0?1:.07)-gate)*.002;
        double lastBand=0,y=0;
        for(int i=0;i<4;i++){z[i]+=(x-z[i])*coeff[i];y+=(z[i]-lastBand)*gain[i];lastBand=z[i];}
        y+=(x-lastBand)*gain[4];y*=gate*(1+.32*normal)*Math.Pow(Math.Max(1,env/.19),-.72*normal);
        ring[at]=(float)y;ratio+=(target-ratio)*.002;
        double lead=active?Shift(ref phase,ratio):y;
        double sum=wet==0?lead:(lead+wet*Shift(ref harmonic,ratio*1.498307))/(1+wet*.65);
        at=(at+1)%ring.Length;return SingingTools.Limit(sum);
    }
}
public partial class Plugin {
 public sealed partial class KaraokeLyricsControl {
    readonly VocalSettings vocal33=new VocalSettings();
    bool syncCoach33,battle33;
    int battleNote=60;
    readonly List<int> heat33=new List<int>();
    static string Rank33(int score)=>score>=95?"Diamond":score>=86?"Platinum":score>=75?"Gold":score>=60?"Silver":"Bronze";
    sealed class DelayFit {
        readonly int[] counts=new int[13];
        readonly double[] loss=new double[13];
        int readings;
        public int Add(int[] guide,int ms,int voice){
            if(guide==null||voice<=0||ms<600||ms/50>=guide.Length||readings>=90)return -1;
            for(int j=0;j<13;j++){
                int g=guide[ms/50-j];if(g<=0)continue;
                counts[j]++;loss[j]+=Math.Min(240,Math.Abs(CoachStats.Difference(voice,g,true)));
            }
            if(++readings!=90)return -1;
            var ids=Enumerable.Range(0,13).Where(j=>counts[j]>52).OrderBy(j=>loss[j]/counts[j]).ToList();
            if(ids.Count<5||loss[ids.Last()]/counts[ids.Last()]-loss[ids[0]]/counts[ids[0]]<24)return -1;
            return ids[0]*50;
        }
    }
    void Voice33(){
        if(voice33!=null){voice33.Activate();return;}
        var f=voice33=Desk32("Voice lab    /    Live microphone effects",746,585);
        Label32(f,"MICROPHONE     /     Effects feed monitoring and new recordings. Coach always hears the dry input.",22,12,701,45);
        string[] names={"Bass","Low mid","Mid","Presence","Air"};
        for(int i=0;i<5;i++){
            int j=i;Dial33(f,names[i]+" dB",21+i*142,66,132,-9,9,vocal33.Eq[i],v=>{var a=(int[])vocal33.Eq.Clone();a[j]=v;vocal33.Eq=a;});
        }
        Dial33(f,"Pitch correction %",21,148,167,0,100,vocal33.Tune,v=>vocal33.Tune=v);
        Dial33(f,"Fifth harmony %",199,148,167,0,100,vocal33.Harmony,v=>vocal33.Harmony=v);
        Dial33(f,"Compressor %",377,148,167,0,100,vocal33.Compress,v=>vocal33.Compress=v);
        Dial33(f,"Noise gate %",554,148,167,0,100,vocal33.Gate,v=>vocal33.Gate=v);
        Check33(f,"Auto-fit coach delay",22,223,212,syncCoach33,v=>syncCoach33=v);
        Check33(f,"Duet pitch battle",245,223,206,battle33,v=>battle33=v);
        Label32(f,"Target",469,223,68,32);
        Pick33(f,537,226,169,Enumerable.Range(45,33).Select(x=>Tone32(100*x)).ToArray(),battleNote-45,v=>battleNote=v+45);
        Label32(f,"For a battle, pick a target and start two inputs. Hold that note together. Stop for the final score.\nAuto-fit uses the first 90 clear readings in Coach song mode to estimate the combined delay.",22,260,706,67);
        Label32(f,"PITCH ACCURACY     /     Recent coach readings     •     green in tune     •     amber close     •     rose off",22,333,706,36);
        var heat=new PictureBox{Bounds=new Rectangle(22,380,694,97),BackColor=Color.FromArgb(28,21,46)};
        f.Controls.Add(heat);heat.Paint+=(s,e)=>{
            if(heat33.Count==0)e.Graphics.DrawString("Sing in Coach to see your pitch history here.",f.Font,Brushes.Lavender,15,34);
            int start=Math.Max(0,heat33.Count-250);
            for(int j=start;j<heat33.Count;j++){int n=j-start;int d=Math.Abs(heat33[j]);e.Graphics.FillRectangle(d<=25?Brushes.Aquamarine:d<70?Brushes.Gold:Brushes.HotPink,n%50*13+20,n/50*17+9,10,14);}
        };
        var tm=new Timer{Interval=330};tm.Tick+=delegate{heat.Invalidate();};tm.Start();
        Key32(f,"Duet && effects",22,502,161,49,OpenDuet);Key32(f,"Coach",199,502,161,49,OpenCoach);
        Key32(f,"Compare takes",376,502,161,49,Compare33);Key32(f,"Bypass strip",553,502,161,49,()=>{
            vocal33.Eq=new int[5];vocal33.Tune=vocal33.Harmony=vocal33.Compress=vocal33.Gate=0;f.Close();Voice33();
        });
        f.FormClosed+=delegate{tm.Dispose();voice33=null;};f.Show();
    }
    static float[] Overview33(string file){
        using var reader=new PcmWaveReader(file);
        var points=new float[300];var samples=new float[1024*reader.Info.Channels];
        for(int i=0;i<points.Length;i++){
            reader.Seek((int)((long)i*reader.Info.DurationMs/points.Length));
            int n=reader.Read(samples,1024);
            for(int j=0;j<n;j++)points[i]=Math.Max(points[i],Math.Abs(samples[j*reader.Info.Channels]));
        }return points;
    }
    void Compare33(){
        if(takes33!=null){takes33.Activate();return;}
        var f=takes33=Desk32("A / B    •    Voice recordings",704,464);
        SavedVoiceTake[] takes;
        try{takes=SavedTakeLibrary.Read(Path.Combine(SingingEngineFiles.Shared,"takes"),singingMic?.Recording==true?singingTakePath:null).Where(x=>x.Playable).ToArray();}
        catch{takes=new SavedVoiceTake[0];}
        SoundPlayer sound=null;
        if(takes.Length==0)Label32(f,"Finish recording a take before comparing.",22,62,639,40);
        for(int j=0;j<2&&takes.Length>0;j++){
            int y=21+j*180,index=Math.Min(j,takes.Length-1);
            var box=new PictureBox{Bounds=new Rectangle(23,y+45,642,95),BackColor=Color.FromArgb(31,22,46)};f.Controls.Add(box);
            float[] peaks=null;int rev=0;
            box.Paint+=(s,e)=>{if(peaks==null)return;for(int k=0;k<300;k++){float h=1+peaks[k]*42;e.Graphics.DrawLine(y<100?Pens.Gold:Pens.Aquamarine,20+2*k,47-h,20+2*k,47+h);}};
            async void Load(int n){
                int ticket=++rev;index=n;peaks=null;box.Invalidate();
                try{var a=await Task.Run(()=>Overview33(takes[n].Path));if(!box.IsDisposed&&ticket==rev){peaks=a;box.Invalidate();}}catch{}
            }
            Pick33(f,23,y,484,takes.Select(t=>t.Name+" • "+t.DurationMilliseconds/1000+" s").ToArray(),index,Load);Load(index);
            Key32(f,j==0?"Play A":"Play B",522,y,142,33,()=>{try{sound?.Stop();sound?.Dispose();sound=new SoundPlayer(takes[index].Path);sound.Play();}catch{Flash("Cannot play this recording.");}});
        }
        Key32(f,"Stop",23,389,158,42,()=>sound?.Stop());Key32(f,"Take library",490,389,175,42,OpenTakeLibrary);
        f.FormClosed+=delegate{sound?.Stop();sound?.Dispose();takes33=null;};f.Show();
    }
 }
}
