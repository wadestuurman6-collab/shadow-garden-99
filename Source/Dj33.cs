using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
namespace MusicBeePlugin;
public partial class Plugin {
 public sealed partial class KaraokeLyricsControl {
    private CancellationTokenSource mix33;
    void CancelDj33(){try{mix33?.Cancel();}catch{}}
    internal sealed class Features33 {
        public int Tempo, Key=-1;
        public double Energy;
        public string Scale=>Key<0?"":new[]{"C","C♯","D","E♭","E","F","F♯","G","A♭","A","B♭","B"}[Key%12]+(Key>11?"m":"");
        public int Fit(Features33 other){
            int m=0;
            if(Key>=0&&other.Key>=0){
                int a=(Key%12+(Key>=12?3:0))*7%12,b=(other.Key%12+(other.Key>=12?3:0))*7%12;
                int dist=Math.Min(Math.Abs(a-b),12-Math.Abs(a-b));m=26-7*dist;
            }
            return m+RadioSession.Transition(Tempo,other.Tempo)-(int)(Math.Abs(Energy-other.Energy)*33);
        }
        public static Features33 Analyse(float[] audio){
            const int rate=8192,n=4096;
            var f=new Features33();if(audio.Length<rate*3)return f;
            double[] chroma=new double[12],p=new double[n],q=new double[n];
            var curve=new double[audio.Length/128];double prev=0,level=0;
            for(int i=0;i<curve.Length;i++){
                double sum=0;for(int j=0;j<128;j++){var x=audio[i*128+j];sum+=x*x;}
                level+=sum;sum=Math.Sqrt(sum/128);curve[i]=Math.Max(0,sum-prev);prev=sum;
            }
            f.Energy=Math.Sqrt(level/audio.Length);if(f.Energy<.0001)return f;
            double max=0;
            for(int lag=21;lag<=59;lag++){
                double r=0,w=0,t=0;
                for(int i=lag;i<curve.Length;i++){double x=curve[i],y=curve[i-lag];r+=x*y;w+=x*x;t+=y*y;}
                double fit=r/Math.Sqrt(1e-12+w*t)*(1-.003*Math.Abs(lag-32));
                if(fit>.11&&fit>max){max=fit;f.Tempo=(int)Math.Round(3840.0/lag);}
            }
            for(int offset=0;offset+n<=audio.Length;offset+=n){
                for(int i=0;i<n;i++){p[i]=audio[offset+i]*(.5-.5*Math.Cos(i*2*Math.PI/n));q[i]=0;}
                for(int i=1,j=0;i<n;i++){int bit=n>>1;for(;(j&bit)!=0;bit>>=1)j^=bit;j^=bit;if(i<j)(p[i],p[j])=(p[j],p[i]);}
                for(int step=2;step<=n;step*=2){
                    double co=Math.Cos(2*Math.PI/step),si=-Math.Sin(2*Math.PI/step);
                    for(int first=0;first<n;first+=step){
                        double u=1,v=0;
                        for(int j=first;j<first+step/2;j++){
                            int k=j+step/2;double a=u*p[k]-v*q[k],b=v*p[k]+u*q[k];
                            p[k]=p[j]-a;q[k]=q[j]-b;p[j]+=a;q[j]+=b;
                            (u,v)=(u*co-v*si,u*si+v*co);
                        }
                    }
                }
                for(int i=33;i<=600;i++){
                    double freq=i*rate/(double)n,note=69+12*Math.Log(freq/440,2);
                    if(Math.Abs(Math.Round(note)-note)<.38)chroma[(int)Math.Round(note)%12]+=Math.Sqrt(p[i]*p[i]+q[i]*q[i])/Math.Sqrt(i);
                }
            }
            double[][] profiles={new[]{6.35,2.23,3.48,2.33,4.38,4.09,2.52,5.19,2.39,3.66,2.29,2.88},new[]{6.33,2.68,3.52,5.38,2.6,3.53,2.54,4.75,3.98,2.69,3.34,3.17}};
            double best=.38,mean=chroma.Average();
            for(int k=0;k<24;k++){
                var profile=profiles[k/12];double avg=profile.Average(),v=0,a=0,b=0;
                for(int i=0;i<12;i++){double x=chroma[(i+k)%12]-mean,y=profile[i]-avg;v+=x*y;a+=x*x;b+=y*y;}
                double corr=v/Math.Sqrt(a*b+1e-14);if(corr>best){best=corr;f.Key=k;}
            }
            return f;
        }
        public static Features33 Scan(PersonalItem song,CancellationToken stop){
            var skip=new Features33{Tempo=song.Bpm};
            try{
                string file=song.File;
                if(file.Length<4||file[1]!=':'||file.Contains("\"")||!Regex.IsMatch(file,@"\.(wav|mp3|flac|m4a|aac|opus|ogg|aiff|wma|ape|wv)$",RegexOptions.IgnoreCase)||new DriveInfo(Path.GetPathRoot(file)).DriveType!=DriveType.Fixed||!File.Exists(file))return skip;
                var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WinGet\Links\ffmpeg.exe");
                var cmd="-nostdin -v quiet -threads 1 -protocol_whitelist file -format_whitelist mp3,aac,mov,flac,wav,ogg,asf,aiff,ape,wv -i \""+file+"\" -t 48 -vn -map 0:a:0 -ac 1 -ar 8192 -f f32le pipe:1";
                using var proc=Process.Start(new ProcessStartInfo(exe,cmd){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true});
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop);
                timeout.CancelAfter(15000);
                using var guard=timeout.Token.Register(()=>{try{if(!proc.HasExited)proc.Kill();}catch{}});
                using var mem=new MemoryStream();proc.StandardOutput.BaseStream.CopyTo(mem);proc.WaitForExit();
                if(proc.ExitCode!=0||mem.Length==0)return skip;
                var x=new float[mem.Length/4];Buffer.BlockCopy(mem.GetBuffer(),0,x,0,x.Length*4);
                var result=Analyse(x);if(result.Tempo==0)result.Tempo=song.Bpm;return result;
            }catch{return skip;}
        }
    }
    private sealed partial class PersonalWindow {
        public int Revision33;
        public string[] Titles33()=>radio?.Done==true?radio.Picks.Select(t=>(t.Title+" · "+t.Artist).Replace("\n"," ")).Select(t=>t.Substring(0,Math.Min(145,t.Length))).ToArray():new string[0];
        public void Move33(int from,int to){
            if(radio?.Done!=true||from<0||to<0||from>=radio.Picks.Count||to>=radio.Picks.Count)return;
            var song=radio.Picks[from];radio.Picks.RemoveAt(from);radio.Picks.Insert(to,song);if(page==0)ShowMix();
        }
        private async void Match33(){
            if(radio?.Done!=true||radio.Picks.Count<2){Notify("Build a preview with at least two songs first.");return;}
            view.CancelDj33();using var cts=new CancellationTokenSource();view.mix33=cts;
            var tracks=radio.Picks.ToArray();var token=cts.Token;
            try{
                Notify("Measuring tempo, key and level locally…");
                var stats=await Task.Run(()=>tracks.ToDictionary(t=>t,t=>{token.ThrowIfCancellationRequested();return Features33.Scan(t,token);}),token);
                if(token.IsCancellationRequested||IsDisposed||page!=0||radio==null||!tracks.SequenceEqual(radio.Picks))return;
                var left=tracks.ToList();var order=new List<PersonalItem>();var current=tracks[0];
                while(left.Count>0){
                    left.Remove(current);order.Add(current);var f=stats[current];current.Bpm=f.Tempo;
                    current.Reason=(f.Tempo==0?"":f.Tempo+" BPM ")+f.Scale;
                    if(current.Reason=="")current.Reason="No estimate";
                    if(left.Count>0)current=left.OrderByDescending(t=>f.Fit(stats[t])).First();
                }
                radio.Picks.Clear();radio.Picks.AddRange(order);ShowMix();
                Notify(stats.Values.Count(v=>v.Key>=0)+" key estimates • preview sequenced by key, energy and BPM. Review before adding.");
            }catch(OperationCanceledException){}catch{if(!IsDisposed)Notify("Analysis unavailable. Rebuild the mix to try again.");}
            finally{if(view.mix33==cts)view.mix33=null;}
        }
    }
 }
}
