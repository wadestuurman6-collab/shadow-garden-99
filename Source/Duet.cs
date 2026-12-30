using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
namespace MusicBeePlugin;

internal sealed class RoomFx {
    readonly float[] tail,early,late;
    int a,b,c;
    public RoomFx(int rate){
        tail=new float[Math.Max(1,rate*295/1000)];
        early=new float[Math.Max(1,rate*43/1000)];
        late=new float[Math.Max(1,rate*73/1000)];
    }
    public short Mix(short dry,int echo,int room){
        if(room==0 && echo==0)return dry;
        float x=dry/32768f,y=tail[a],u=early[b],v=late[c];
        tail[a]=x+.32f*y;early[b]=x+.57f*v;late[c]=x-.48f*u;
        if(++a==tail.Length)a=0;if(++b==early.Length)b=0;if(++c==late.Length)c=0;
        double e=echo*.004,r=room*.0023;
        return SingingTools.Limit((x+e*y+r*(u+v))/(1+.55*e+.95*r));
    }
}
public partial class Plugin {
 public sealed partial class KaraokeLyricsControl {
    bool singingPair;
    int echo32,room32;
    static string Tone32(int cents){
        if(cents<=0)return "–";
        int n=(int)Math.Round(cents/100d);
        return new[]{"C","C♯","D","D♯","E","F","F♯","G","G♯","A","A♯","B"}[n%12]+(n/12-1);
    }
    string ReportFile=>Path.Combine(settingsFolder,"performances32.txt");
    void LogPerformance(string name,int score,List<int> notes,int weak){
        if(notes.Count<25||string.IsNullOrWhiteSpace(settingsFolder))return;
        try{
            var rows=File.Exists(ReportFile)?File.ReadAllLines(ReportFile):new string[0];notes.Sort();
            var row=score.ToString("000")+"%   "+Rank33(score)+"    "+DateTime.Now.ToString("yyyy-MM-dd HH:mm")+"     "+Tone32(notes[notes.Count/20])+" – "+Tone32(notes[notes.Count*19/20])+
                "     "+name.Replace("\n"," ").Replace("\r"," ")+(weak>=0?"   /   revisit line "+(weak+1):"");
            SingingTools.WriteAtomic(ReportFile,string.Join(Environment.NewLine,new[]{row}.Concat(rows.Take(99))));
        }catch{}
    }
    void ApplyFx(ISingingMicrophone m){if(m is SingingMicrophone mic){mic.Settings33=vocal33;mic.Echo=echo32;mic.Reverb=room32;}}
    void OpenDuet(){
        if(duet!=null&&!duet.IsDisposed){duet.Activate();return;}
        LoadSingingOptions();
        var f=duet=Desk32("Karaoke Studio 3.0",720,595);
        Label32(f,"VOCAL DESK    /    Pick two different inputs for duet. Leave input B off for solo.",20,10,685,33);
        var selectors=new ComboBox[2];var labels=new Label[2];var mics=new ISingingMicrophone[2];
        var battle=new[]{new CoachStats(),new CoachStats()};
        var notes=new[]{new List<int>(),new List<int>()};
        var devices=GardenWaveNative.Devices(true);
        for(int j=0;j<2;j++){
            var cb=selectors[j]=new ComboBox{Bounds=new Rectangle(20+345*j,49,333,33),DropDownStyle=ComboBoxStyle.DropDownList};
            if(j==1)cb.Items.Add("B   /   Off");
            foreach(var d in devices)if(j==0||d.Id>=0)cb.Items.Add(d);
            cb.SelectedIndex=0;f.Controls.Add(cb);
            labels[j]=Label32(f,j==0?"A    •    Mic off":"B    •    Mic off",20+j*345,82,330,35);
        }
        var status=Label32(f,"Recording is off. Use headphones for live monitoring.",20,165,690,31);
        var monitor=new CheckBox{Text="Monitor on headphones",Bounds=new Rectangle(498,118,210,42)};f.Controls.Add(monitor);
        Button record=null,start=null;
        void Stop(){
            for(int j=0;j<2;j++){try{mics[j]?.Dispose();}catch{}mics[j]=null;selectors[j].Enabled=true;}
            bool hadBattle=battle33&&battle.All(x=>x.Count>=10);singingPair=false;monitor.Enabled=true;record.Text="Record WAV";record.Enabled=false;start.Text="Start inputs";
            status.Text=hadBattle?"Battle   •   A "+battle[0].Mean+"%    /    B "+battle[1].Mean+"%    •    "+(battle[0].Mean==battle[1].Mean?"Tie":battle[0].Mean>battle[1].Mean?"A wins":"B wins"):"Inputs off. Open takes to replay saved recordings.";
        }
        start=Key32(f,"Start inputs",20,120,145,40,()=>{
            if(singingPair){Stop();return;}
            if(singingMic!=null||CoachMicActive){status.Text="Stop the coach or Singing Room microphone first.";return;}
            var a=(SingingDevice)selectors[0].SelectedItem;var b=selectors[1].SelectedItem as SingingDevice;
            if(b!=null&&(a.Id<0||a.Id==b.Id)){status.Text="For duet, select two different named microphones.";return;}
            try{
                for(int j=0;j<2;j++){
                    notes[j].Clear();battle[j].Clear();selectors[j].Enabled=false;labels[j].Text="Off";
                    if(!(selectors[j].SelectedItem is SingingDevice d))continue;
                    var m=mics[j]=singingMicFactory(d.Id,-1);ApplyFx(m);m.Configure(1,true,monitor.Checked);m.Start();
                }
                singingPair=true;monitor.Enabled=false;start.Text="Stop inputs";record.Enabled=true;status.Text="Listening   /   recording off";
            }catch{Stop();status.Text="Could not open both inputs. Check Windows microphone access and device selection.";}
        });
        record=Key32(f,"Record WAV",178,120,145,40,()=>{
            try{
                if(mics[0].Recording){
                    foreach(var m in mics)m?.StopRecording();record.Text="Record WAV";status.Text="Saved a voice-only WAV for each input.";return;
                }
                string dir=Path.Combine(SingingEngineFiles.Shared,"takes");Directory.CreateDirectory(dir);
                string take="Voice_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N").Substring(0,6);
                for(int j=0;j<2;j++)mics[j]?.StartRecording(Path.Combine(dir,take+(j==0?"_A.wav":"_B.wav")));
                record.Text="End recording";status.Text="●    Recording separate microphone tracks with current effects";
            }catch{Stop();status.Text="Recording interrupted. Check takes and available disk space.";}
        });record.Enabled=false;
        Key32(f,"Takes",336,120,145,40,OpenTakeLibrary);
        void Fx(){ApplyFx(singingMic);foreach(var mic in mics)ApplyFx(mic);}
        void Slider(int x,string name,int value,Action<int> change){
            var l=Label32(f,name+"   "+value+"%",x,202,219,30);
            var t=new TrackBar{Minimum=0,Maximum=100,TickStyle=TickStyle.None,Value=value,Bounds=new Rectangle(x,239,215,39)};
            t.ValueChanged+=delegate{l.Text=name+"   "+t.Value+"%";change(t.Value);};f.Controls.Add(t);
        }
        Slider(20,"Echo",echo32,v=>{echo32=v;Fx();});
        Slider(250,"Room reverb",room32,v=>{room32=v;Fx();});
        Slider(480,"Vocal removal",100-singingOptions.Guide,v=>{singingOptions.Guide=100-v;ConfigureInstrumental();SaveSingingOptions();});
        Label32(f,"Removal uses the separated vocal stem. Prepare it in Mix & record. FX apply to live monitor and WAV.",20,276,682,45);
        Key32(f,"Mix && record",20,332,150,39,()=>OpenSingingRoom(1));
        Key32(f,"Singing coach",182,332,150,39,OpenCoach);
        Label32(f,"COACH   /   Score • date • central 90% pitch range • song",20,381,510,35);
        Key32(f,"Voice lab",542,378,154,37,Voice33);
        var history=new ListBox{Bounds=new Rectangle(20,420,677,161),BackColor=f.BackColor,ForeColor=f.ForeColor,HorizontalScrollbar=true,BorderStyle=BorderStyle.None};
        f.Controls.Add(history);bool ranked=false;
        void List(){
            history.Items.Clear();
            try{if(File.Exists(ReportFile)){var a=File.ReadAllLines(ReportFile);history.Items.AddRange(ranked?a.OrderByDescending(x=>x).ToArray():a);}}catch{}
            if(history.Items.Count==0)history.Items.Add("Finish a coach session with 25 scored readings to see a report.");
        }
        Key32(f,"Latest / ranked",344,332,150,39,()=>{ranked=!ranked;List();});
        Key32(f,"Clear reports",506,332,190,39,()=>{
            if(MessageBox.Show(f,"Clear all saved performance reports?","Coach history",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            try{if(File.Exists(ReportFile))SingingTools.WriteAtomic(ReportFile,"");List();}catch{status.Text="Could not clear reports.";}
        });
        var timer=new Timer{Interval=120};
        timer.Tick+=delegate{
            for(int j=0;j<2;j++)if(mics[j]!=null){
                if(!string.IsNullOrEmpty(mics[j].Error)){Stop();status.Text="Input disconnected.";return;}
                int v=CoachStats.Pitch(mics[j].Reading);var n=notes[j];
                if(battle33&&mics[1]!=null&&v>0)battle[j].Add(CoachStats.Difference(v,battleNote*100,false));
                if(v>0){if(n.Count>=2400)n.RemoveRange(0,100);n.Add(v);}
                if(battle33&&mics[1]!=null){labels[j].Text=(j==0?"A":"B")+"   "+Tone32(v)+" → "+Tone32(battleNote*100)+"   •   "+Math.Max(0,battle[j].Mean)+"%";continue;}
                labels[j].Text=(j==0?"A":"B")+"   •   "+Tone32(v)+(n.Count>=8?"     Range   "+Tone32(n.Min())+" – "+Tone32(n.Max()):"");
            }
        };
        f.Activated+=delegate{List();};f.FormClosed+=delegate{timer.Dispose();Stop();duet=null;};f.Show();timer.Start();
    }
 }
}
