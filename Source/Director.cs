using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace MusicBeePlugin;
public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private bool directorOn=true, landscapeOn=true, artistTint=true, vocalParts=true, sleeveMode;
        private bool Directing => RootView.directorOn && UseEclipse;
        private void ToggleDirector()
        {
            RootView.directorOn=!RootView.directorOn;
            RootView.worldFault=false;
            if(!RootView.directorOn) RootView.ResetBass();
            RefreshDirector();
        }
        private void RefreshDirector()
        {
            var root=RootView;
            foreach(var view in new[]{root,root.immersiveControl})
            {
                if(view==null || view.IsDisposed) continue;
                view.paletteDirty=true;
                view.ResetFlowChoreography();
                view.BindDirectorParts();
            }
            UpdateEclipseViews();
        }
        private void ToggleSleeve()
        {
            if(!CanSpin && !RootView.sleeveMode) {Flash("Use Flow with a taller panel and turn off memory practice and song map.");return;}
            RootView.sleeveMode=!(RootView.recordMode && RootView.sleeveMode);
            RootView.recordMode=RootView.sleeveMode;
            UpdateEclipseViews();
        }
        private Color DirectorTint(Color source)
        {
            if(!Directing || !RootView.artistTint || !dynamicAlbumBackground || !RootView.signatureAlbumColor || string.IsNullOrWhiteSpace(artist)) return source;
            string a=artist.Trim().ToLowerInvariant();
            if(a.Contains("juice wrld")) return FlowWordBlend(source,Color.FromArgb(116,72,255),.84f);
            if(a.Contains("xxxtentacion")) return FlowWordBlend(source,Color.FromArgb(246,56,94),.84f);
            uint hash=17;
            foreach(char c in a) hash=unchecked(hash*31+c);
            double h=hash%360*Math.PI/180;
            int Channel(double x)=>(int)(148+104*Math.Cos(x));
            Color theme=Color.FromArgb(Channel(h),Channel(h-2.094),Channel(h+2.094));
            return FlowWordBlend(source,theme,albumArtwork==null?.48f:.19f);
        }

        // Only low-frequency level metadata is read. No audio is played, saved or uploaded.
        private sealed class BassPass : IDisposable
        {
            private readonly object gate=new object();
            private Process process;
            private volatile bool stopped;
            public volatile float[] Envelope;
            private readonly string file;
            public BassPass(string path)
            {
                file=path;
                ThreadPool.QueueUserWorkItem(_=>Scan());
            }
            private void Scan()
            {
                try
                {
                    string path=SingingTools.LocalAudioPath(file);
                    if(path.Length<4 || path[1]!=':' || path.IndexOf('"')>=0 ||
                        !Regex.IsMatch(path,@"\.(mp3|aac|m4a|flac|wav|ogg|opus|wma|aiff|alac|ape|wv)$",RegexOptions.IgnoreCase) ||
                        new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed) return;
                    string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WinGet\Links\ffmpeg.exe");
                    if(!File.Exists(exe)) return;
                    var start=new ProcessStartInfo(exe,"-nostdin -hide_banner -loglevel error -threads 1 -protocol_whitelist file -format_whitelist mp3,aac,mov,flac,wav,ogg,asf,aiff,ape,wv -i \""+path+
                        "\" -map 0:a:0 -vn -t 900 -af \"aresample=8000,lowpass=f=145,asetnsamples=n=400,astats=metadata=1:reset=1:measure_perchannel=none:measure_overall=RMS_level,ametadata=print:key=lavfi.astats.Overall.RMS_level:file=-\" -f null -")
                        { UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true };
                    using var task=new Process{StartInfo=start};
                    lock(gate)
                    {
                        if(stopped) return;
                        task.Start();process=task;
                    }
                    try
                    {
                        using var watchdog=new System.Threading.Timer(_=>{
                            lock(gate) { if(process==task) try{task.Kill();}catch{} }
                        },null,45000,Timeout.Infinite);
                        task.BeginErrorReadLine();
                        try{task.PriorityClass=ProcessPriorityClass.BelowNormal;} catch{}
                        var levels=new List<float>();
                        string row;
                        while(!stopped && (row=task.StandardOutput.ReadLine())!=null)
                        {
                            if(!row.StartsWith("lavfi.astats.Overall.RMS_level=",StringComparison.Ordinal)) continue;
                            float v;
                            bool valid=float.TryParse(row.Substring(row.IndexOf('=')+1),NumberStyles.Float,CultureInfo.InvariantCulture,out v);
                            levels.Add(valid && !float.IsNaN(v) && !float.IsInfinity(v)?v:-100);
                        }
                        if(!stopped && task.WaitForExit(5000) && task.ExitCode==0 && levels.Count>1)
                            Envelope=NormalizeBass(levels.ToArray());
                    }
                    finally
                    {
                        lock(gate){process=null;try{if(!task.HasExited)task.Kill();}catch{}}
                    }
                }
                catch(Exception){} // Streams and missing decoders use the live peak meter.
            }
            public void Dispose()
            {
                lock(gate){stopped=true;try{process?.Kill();}catch{}}
            }
        }
        private static float[] NormalizeBass(float[] values)
        {
            if(values.Length==0)return values;
            var sorted=(float[])values.Clone();
            Array.Sort(sorted);
            float ceiling=Math.Max(-42,sorted[(int)(sorted.Length*.95)]);
            float tail=0;
            for(int i=0;i<values.Length;i++)
            {
                float level=Math.Max(0,Math.Min(1,(values[i]-ceiling+23)/24));
                values[i]=tail=Math.Max(tail*.73f,level*level);
            }
            return values;
        }
        private BassPass bassPass;
        private void ResetBass(){bassPass?.Dispose();bassPass=null;}
        private bool CinemaMotion=>RootView.cinema!=null && !RootView.cinema.IsDisposed && !RootView.safeMode && !RootView.reduceMotion;
        private float DirectorPulse(int ms)
        {
            if((!Directing || !Drift || !audioReactive) && !CinemaMotion) return 0;
            var levels=RootView.bassPass?.Envelope;
            int sample=Math.Max(0,ms)/50;
            if(levels==null || sample>=levels.Length) return Math.Min(1,Math.Max(0,RootView.audioPeak));
            float a=levels[sample], b=levels[Math.Min(sample+1,levels.Length-1)];
            return a+(b-a)*(ms%50)/50f;
        }
        private int startupMs, mixMs=1000;
        private string outgoingTitle="",outgoingArtist="";
        private Bitmap outgoingCover, outgoingSky;
        private float SceneMix
        {
            get
            {
                if(!Drift || !Directing) return 1;
                float p=Math.Min(1,mixMs/850f);
                return p*p*(3-2*p);
            }
        }
        private void ReleaseOutgoing()
        {
            outgoingCover?.Dispose();outgoingCover=null;
            outgoingSky?.Dispose();outgoingSky=null;
            outgoingArtist=outgoingTitle="";
            departing?.Dispose();departing=null;
        }
        private void BeginSceneChange(string a,string name)
        {
            if(a==artist && name==title)return;
            paletteDirty=true;worldFault=false;
            ReleaseOutgoing();
            mixMs=1000;
            if(!Directing || !Drift || UseRequiemMini || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(name))return;
            outgoingTitle=title;outgoingArtist=artist;
            departing=worldCache;worldCache=null;worldKey="";
            outgoingCover=new Bitmap(EclipseCover,320,320);
            if(eclipseSky!=null)outgoingSky=(Bitmap)eclipseSky.Clone();
            mixMs=0;
        }
        private void TickDirector(int dt,bool playing)
        {
            if(controlStopped)return;
            if(parentPanel==null)
            {
                var listen=(audioReactive && Drift && Directing)||CinemaMotion;
                var wanted=playing && listen && !string.IsNullOrWhiteSpace(singingFileUrl);
                if(wanted && bassPass==null)bassPass=new BassPass(singingFileUrl);
                if(!listen)ResetBass();
            }
            if(!Drift || !Directing){if(!Drift || (!RootView.directorOn && IsHandleCreated))startupMs=2000;mixMs=1000;ReleaseOutgoing();return;}
            if(startupMs<1700 && IsHandleCreated && Visible && !string.IsNullOrWhiteSpace(title))
            {startupMs+=dt;Invalidate();}
            if(mixMs<850){mixMs+=dt;Invalidate();if(mixMs>=850)ReleaseOutgoing();}
        }
        private void StopDirector()
        {
            ReleaseOutgoing();ResetBass();
            if(widget!=null && !widget.IsDisposed)widget.Close();
            widget=null;
        }
        private sealed class Part
        {
            public int Side;
            public string Label="",Section="";
            public bool Backing,Inline;
        }
        private Part[] directorParts=Array.Empty<Part>();
        private static readonly Regex Credit=new Regex(@"^(?:\[(?:(?:verse|pre[- ]?chorus|chorus|hook|refrain|bridge|intro|outro|interlude|drop|break)[^:\]]{0,12}:\s*)?([^\[\]:]{1,40})\]|((?:singer\s+)?[AB]|both|together|[\p{L}][\p{L}\d.' -]{1,24}):\s+)",RegexOptions.IgnoreCase);
        private static string SectionName(string raw)
        {
            if(!raw.StartsWith("[") && !LyricTimeline.IsSectionHeading(raw))return "";
            var match=Regex.Match(raw,@"^[\[\s(]*(pre[- ]?chorus|build|chorus|hook|refrain|intro|outro|interlude|breakdown|break|verse|bridge|drop|solo)\b",RegexOptions.IgnoreCase);
            if(!match.Success)return "";
            string h=match.Groups[1].Value.ToUpperInvariant();
            return h.StartsWith("PRE")?"BUILD":h=="HOOK"||h=="REFRAIN"?"CHORUS":h=="BREAKDOWN"?"BREAK":h;
        }
        private void BindDirectorParts()
        {
            directorParts=new Part[document?.Lines.Count ?? 0];
            var names=new List<string>();
            string label="",section="";
            int side=0;
            for(int i=0;i<directorParts.Length;i++)
            {
                string raw=(document.Lines[i].Text??"").Trim();
                string cue=SectionName(raw);
                if(cue!=""){section=cue;label="";side=0;}
                var m=Credit.Match(raw);
                bool bracket=m.Success && m.Groups[1].Success;
                string name=m.Success?(bracket?m.Groups[1]:m.Groups[2]).Value.Trim():"";
                bool explicitRole=Regex.IsMatch(name,@"^(?:singer\s+)?[ab]$|^(?:both|together|all)$",RegexOptions.IgnoreCase);
                bool credit=m.Success && (explicitRole || (bracket && raw.Contains(":") && cue!="") ||
                    (name.Length>1 && artist.IndexOf(name,StringComparison.OrdinalIgnoreCase)>=0));
                int voice=side;string who=label;
                if(credit)
                {
                    who=name;
                    if(Regex.IsMatch(name,@"^(?:both|all|together)$|&| \+ ",RegexOptions.IgnoreCase)) voice=3;
                    else if(explicitRole) voice=name.EndsWith("b",StringComparison.OrdinalIgnoreCase)?2:1;
                    else
                    {
                        int idx=names.FindIndex(n=>string.Equals(n,name,StringComparison.OrdinalIgnoreCase));
                        if(idx<0){idx=names.Count;names.Add(name);}
                        voice=1+idx%2;
                    }
                    if(bracket){label=who;side=voice;}
                    raw=raw.Substring(m.Length).Trim();
                }
                bool backing=(raw.StartsWith("(")&&raw.EndsWith(")")) || Regex.IsMatch(raw,@"^\[(?:ad[- ]?libs?|backing|background vocals?)\]",RegexOptions.IgnoreCase);
                directorParts[i]=new Part{Side=voice,Label=who,Section=section,Backing=backing,Inline=!backing && raw.Contains("(") && raw.Contains(")")};
            }
        }
        private Part VoicePart(int i)
        {
            if(!RootView.vocalParts || !UseEclipse || RootView.memoryMode || i<0 || i>=directorParts.Length || document==null || i>=document.Lines.Count)return null;
            var p=directorParts[i];
            int assigned=EncoreSinger(document.Lines[i]);
            if(assigned<=0 || RootView.encorePlan==null)return p;
            return new Part{Side=assigned,Label=EncoreTools.SingerLabel(RootView.encorePlan,assigned),Section=p.Section,Backing=p.Backing,Inline=p.Inline};
        }
        private bool IsBackingPart(int i)=>VoicePart(i)?.Backing==true;
        private void PlaceDirectorPart(int i,List<WordLayout> runs,float width)
        {
            int side=VoicePart(i)?.Side??0;
            if(side!=1 && side!=2)return;
            foreach(var row in runs.GroupBy(r=>r.Bounds.Y))
            {
                float delta=side==1?-row.Min(r=>r.Bounds.Left):width-row.Max(r=>r.Bounds.Right);
                foreach(var run in row){var box=run.Bounds;box.X+=delta;run.Bounds=box;}
            }
        }
        private Color PartInk(Part p)=>p.Side==1?Color.FromArgb(123,226,253):p.Side==2?Color.FromArgb(255,154,210):p.Side==3?gold:lavender;
        private void DrawDirectorWords(Graphics g,int index,FlowBlock block,StringFormat format,long position,bool active,bool timed,Color ink)
        {
            var p=VoicePart(index);
            if(p!=null && (p.Side>0 || p.Backing))ink=Color.FromArgb(ink.A,FlowWordBlend(ink,PartInk(p),active?.78f:.4f));
            bool inline=false;
            foreach(var r in block.Runs)
            {
                if(p?.Inline==true && r.Word.Text.Contains("("))inline=true;
                bool small=p!=null && (inline || p.Backing);
                GraphicsState saved=null;
                if(small)
                {
                    saved=g.Save();
                    float dy=active && Drift?(float)Math.Sin(position*.005)*1.7f:0;
                    g.TranslateTransform(r.Bounds.X,r.Bounds.Y+dy+r.Bounds.Height*.5f);
                    if(inline)g.ScaleTransform(.8f,.8f);
                    g.TranslateTransform(-r.Bounds.X,-r.Bounds.Y-r.Bounds.Height*.5f);
                }
                try{DrawFlowMotionWord(g,r.Word,block.Font,r.Bounds,format,position,active,timed,small?Color.FromArgb(ink.A,FlowWordBlend(ink,lavender,.44f)):ink);}
                finally{if(saved!=null)g.Restore(saved);}
                if(inline && r.Word.Text.Contains(")"))inline=false;
            }
        }
        private string DirectorPhase(int ms,int duration,int i)
        {
            string section=i>=0 && i<directorParts.Length?directorParts[i].Section:"";
            if(section=="DROP" || section=="OUTRO")return section;
            if(duration>15000 && ms>=duration-5200)return "OUTRO";
            var levels=RootView.bassPass?.Envelope;
            int k=Math.Max(0,ms/50);
            if(((Drift && audioReactive)||CinemaMotion) && levels!=null && k>34 && k<levels.Length)
            {
                for(int n=k;n>k-12;n--)
                    if(levels[n]>.78f && levels[n-2]<.12f && levels[n-7]<.22f && levels[n-15]<.26f && levels[n-21]<.3f) return "DROP";
            }
            foreach(var cue in ChorusRanges(duration))
            {
                if(ms>=cue.StartMs && ms<cue.EndMs)return cue.Inferred?"REFRAIN":"CHORUS";
                if(ms<cue.StartMs && ms>=cue.StartMs-4200)return "BUILD";
            }
            if(section!="")return section;
            if(ms<4600 || (i<0 && document?.IsSynced==true))return "INTRO";
            if(document==null || !document.IsSynced)return "AMBIENT";
            if(((Drift && audioReactive)||CinemaMotion) && levels!=null && k>30 && k<levels.Length)
            {
                float sum=0;for(int n=k-30;n<=k;n++)sum+=levels[n];
                if(sum<1.8f)return "QUIET";
            }
            return "VERSE";
        }
        private string scenePhase="AMBIENT";
        private void DrawDirectorStatus(Graphics g,string timing,RectangleF box)
        {
            int i=document?.IsSynced==true?FindActiveLine(ReadPosition()):-1;
            var part=VoicePart(i);
            if(backgroundEnabled && !dynamicAlbumBackground && backdrop!=null) scenePhase=DirectorPhase(eclipseClock,AudioDuration(),i);
            string label=!string.IsNullOrWhiteSpace(part?.Label)?part.Label.ToUpperInvariant():part?.Backing==true?"BACKING":scenePhase;
            float w=Math.Min(118,box.Width*.32f);
            var tag=new RectangleF(box.X,box.Y+2,w,21);
            Color c=part!=null && part.Side!=0?PartInk(part):FlowWordBlend(Aurora,text,.50f);
            using var path=RoundedRect(tag,9);
            using var fill=new SolidBrush(Color.FromArgb(33,c));
            g.FillPath(fill,path);
            DrawHeaderText(g,label,GardenFont(7.5f,true),c,tag,true);
            float right=box.Width>355?75:51;
            DrawHeaderText(g,timing,GardenFont(7.5f),lavender,new RectangleF(tag.Right+2,box.Y,box.Width-w-right-4,25),true);
            var hit=new RectangleF(box.Right-right,box.Y,right,25);
            studioHits["personal"]=hit;
            DrawHeaderText(g,right>60?"STUDIO  ›":"STUDIO",GardenFont(7.5f,true),hit.Contains(mousePosition)?Color.White:gold,hit,true);
        }
    }
}

