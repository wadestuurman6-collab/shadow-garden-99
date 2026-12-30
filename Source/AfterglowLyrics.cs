using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace MusicBeePlugin;
public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        public sealed class TimingRecipe
        {
            public string Fingerprint;
            public int[] Hits;
            public int Offset,ShiftA,ShiftB;
            public long A,B;
            public bool Parts;
        }
        private TimingRecipe recipe;
        private string TimingFile()
        {
            if(string.IsNullOrWhiteSpace(trackIdentity)||string.IsNullOrWhiteSpace(settingsFolder))return null;
            return Path.Combine(settingsFolder,"v31-alignment",Digest(trackIdentity)+".json");
        }
        private static string Digest(string s)
        {
            using var hash=System.Security.Cryptography.SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-","");
        }
        private static string LyricFingerprint(LyricsDocument source)
        {
            var s=new StringBuilder();
            foreach(var l in source.Lines)
            {
                s.Append(l.StartMs).Append('|').Append(l.EndMs).Append('|').Append(l.Text).Append('\n');
                foreach(var w in l.Words)s.Append(w.StartMs).Append(',').Append(w.EndMs).Append(w.Estimated?'*':'-').Append(w.Text).Append('\n');
            }
            return Digest(s.ToString());
        }
        private bool WriteTiming(bool clear)
        {
            try
            {
                var path=TimingFile();
                if(path==null || (!clear && (recipe==null || alignment==null || !ReferenceEquals(document,alignment.Preview))))return false;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                SingingTools.WriteAtomic(path,clear?"{}":new JavaScriptSerializer().Serialize(recipe));
                return true;
            }
            catch{return false;}
        }
        private LyricsDocument ReapplyTiming(LyricsDocument source)
        {
            if(parentPanel!=null || source==null || !source.IsSynced || source==alignmentOriginal || source==alignment?.Preview || timingPreviewActive)return source;
            try
            {
                var path=TimingFile();
                if(path==null || !File.Exists(path) || new FileInfo(path).Length>1500000)return source;
                var r=new JavaScriptSerializer().Deserialize<TimingRecipe>(File.ReadAllText(path));
                if(r?.Fingerprint==null || r.Fingerprint!=LyricFingerprint(source) || r.Hits?.Length>25000 || Math.Abs((long)r.Offset)>30000)return source;
                var result=new VocalAlignment(source,r.Offset,r.Hits,r.Parts,r.A,r.ShiftA,r.B,r.ShiftB);
                recipe=r;alignmentOriginal=source;alignment=result;
                return result.Preview;
            }
            catch{return source;}
        }

        // A shaped word is drawn through a moving curved boundary. The layout and timing
        // remain in MusicBee coordinates even with combining characters or right-to-left text.
        private bool RevealInk(Graphics g,LyricWord w,Font f,RectangleF box,StringFormat format,PointF origin,
            float fraction,Color baseInk,long ms)
        {
            int mode=LiveStyle.Lyrics;
            if(mode==0 || !Directing || !Drift || w==null || box.Width<2 || box.Height<2)return false;
            float value=Math.Max(0,Math.Min(1,fraction));
            float actual=Math.Min(box.Width,Math.Max(1,MeasureWord(g,w.Text.TrimEnd(),f,format)));
            bool rtl=w.Text.Any(c=>c>=0x590 && c<=0x8ff);
            float progress=rtl?1-value:value;
            float x=box.X+actual*progress,y=origin.Y+f.GetHeight(g)*.84f;
            var ink=LiveStyle.Accent(LiveStyle.Kind(artist),skyAccent);
            Color light=mode==1?gold:mode==2?FlowWordBlend(ink,Color.White,.57f):Color.FromArgb(129,249,232);
            using var brush=new SolidBrush(FlowWordBlend(baseInk,text,.38f));
            g.DrawString(w.Text,f,brush,origin,format);
            float r=Math.Min(5,box.Height*.095f);
            float wave=(float)Math.Sin(ms*.014)*r;
            float cap=rtl?box.Right+2:box.Left-2;
            var state=g.Save();
            try
            {
                using var clip=new GraphicsPath();
                float top=origin.Y-3,bottom=origin.Y+box.Height+4;
                clip.AddLine(cap,top,x,top);
                clip.AddBezier(x,top,x-wave,top+box.Height*.39f,x+wave*2,bottom-box.Height*.25f,x,bottom);
                clip.AddLine(x,bottom,cap,bottom);clip.CloseFigure();
                g.SetClip(clip,CombineMode.Intersect);
                using var flow=new LinearGradientBrush(new RectangleF(box.Left,origin.Y-2,box.Width,box.Height+5),
                    FlowWordBlend(light,Color.White,.72f),light,90);
                g.DrawString(w.Text,f,flow,origin,format);
            }
            finally{g.Restore(state);}
            if(enhancedGlow)
            {
                float glow=LiveStyle.Bloom*.01f;
                Halo(g,x,y-4,Math.Max(8,r*4),Math.Max(9,r*5),Color.FromArgb((int)(108*glow),light));
                using var spark=new SolidBrush(light);
                for(int i=1;i<=(mode==2?13:5);i++)
                {
                    float z=Frac(i*.317+ms*.00165);
                    float px=x+(rtl?1:-1)*z*Math.Min(mode==2?72:38,value*actual);
                    float py=y-z*r*(1.2f+(float)Math.Cos(12*z+ms*.009));
                    spark.Color=Color.FromArgb((int)(202*(1-z)*glow),light);
                    float d=(1-z)*r*.85f;g.FillEllipse(spark,px,py,d,d);
                }
            }
            if(wordUnderline)
            {
                using var p=new Pen(light,1.55f);
                g.DrawLine(p,rtl?box.Left+actual:box.Left,y+2,x,y+2);
            }
            return true;
        }
        private CancellationTokenSource languageJob;
        private LyricsDocument languageSource,languagePrior;
        private bool previouslyShown;
        private void StopLanguage(bool restore)
        {
            languageJob?.Cancel();languageJob=null;
            if(languageSource!=null)
            {
                if(restore && parallelLyrics!=null)
                {
                    showTranslation=previouslyShown;
                    SetParallelLyrics(new ParallelLyrics{Translation=languagePrior,Romaji=parallelLyrics.Romaji});
                    BroadcastOptions();ResetFlowChoreography();Invalidate();
                }
                languageSource=languagePrior=null;
            }
        }
        private async void StartLanguage(string pair)
        {
            if(document==null || document.Lines.Count==0 || document.Lines.Count>1600 || !document.IsSynced){Flash("Choose timed lyrics with up to 1,600 lines.");return;}
            if(pair!="ja_en" && pair!="ko_en" && pair!="en_es" && pair!="es_en" && pair!="it_en" && pair!="fr_en" && pair!="de_en" && pair!="en_fr")return;
            StopLanguage(true);
            var request=languageJob=new CancellationTokenSource();
            var source=document;
            string key=trackIdentity;
            int count=source.Lines.Count;
            int first=Math.Max(0,Math.Min(count-1,FindActiveLine(ReadPosition())));
            int[] order=Enumerable.Range(0,count).Select(i=>(i+first)%count).ToArray();
            string[] input=order.Select(i=>LyricTimeline.IsSectionHeading(source.Lines[i].Text)?"":(source.Lines[i].Text??"")).ToArray();
            var outDoc=new LyricsDocument{Source="Offline translation"};
            foreach(var row in source.Lines)outDoc.Lines.Add(new LyricLine{StartMs=row.StartMs,EndMs=row.EndMs,Text=""});
            bool same()=>!controlStopped && !IsDisposed && key==trackIdentity && document==source && languageJob==request;
            void ShowBatch(int start,string[] values)
            {
                if(!same())return;
                if(languageSource==null)
                {
                    languagePrior=parallelLyrics?.Translation;previouslyShown=showTranslation;
                    languageSource=source;showTranslation=true;
                    SetParallelLyrics(new ParallelLyrics{Translation=outDoc,Romaji=parallelLyrics?.Romaji});
                    BroadcastOptions();ResetFlowChoreography();
                }
                for(int i=0;i<values.Length && start+i<count;i++)outDoc.Lines[order[start+i]].Text=values[i]??"";
                Invalidate();immersiveControl?.Invalidate();
            }
            Flash("Translating on this PC…");
            try
            {
                var python=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\Python\Python312\python.exe");
                var tool=SingingEngineFiles.Extract("","Translate.py");
                var token=request.Token;
                await Task.Run(()=>TranslateLocal(python,tool,pair,input,(i,group)=>{
                    if(!token.IsCancellationRequested && !IsDisposed && IsHandleCreated)BeginInvoke(new Action(()=>ShowBatch(i,group)));
                },token));
                if(same())Flash("Offline translation   ·   "+pair.Replace("_"," → ").ToUpperInvariant());
            }
            catch(Exception){if(same()){StopLanguage(true);Flash("Translation unavailable. Check the local language pack.");}}
            finally{request.Dispose();if(languageJob==request)languageJob=null;}
        }
        private static void TranslateLocal(string python,string tool,string pair,string[] input,Action<int,string[]> output,CancellationToken token)
        {
            var psi=new ProcessStartInfo(python,"-I -S -B -X utf8 -u "+SingingTools.QuoteArgument(tool)+" "+pair){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
            token.ThrowIfCancellationRequested();
            using var p=Process.Start(psi);
            using var limit=new CancellationTokenSource(240000);
            using var stop=CancellationTokenSource.CreateLinkedTokenSource(token,limit.Token);
            using var cancel=stop.Token.Register(()=>{try{if(!p.HasExited)p.Kill();}catch{}});
            try
            {
                p.BeginErrorReadLine();
                var json=new JavaScriptSerializer{MaxJsonLength=4194304};
                var data=Encoding.UTF8.GetBytes(json.Serialize(input)+"\n");
                p.StandardInput.BaseStream.Write(data,0,data.Length);p.StandardInput.Close();
                int n=0;
                while(p.StandardOutput.ReadLine() is string row)
                {
                    string[] values=json.Deserialize<string[]>(row);
                    if(values==null || values.Length>6 || n+values.Length>input.Length)throw new InvalidDataException();
                    output(n,values);n+=values.Length;
                }
                p.WaitForExit();
                if(n!=input.Length || p.ExitCode!=0)throw new IOException();
            }
            finally{try{if(!p.HasExited)p.Kill();}catch{}}
        }
    }
}
