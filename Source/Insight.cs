using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace MusicBeePlugin;

public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private sealed class RadioTaste
        {
            private readonly Dictionary<string,int> costs = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            public readonly HashSet<string> Forgotten = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public RadioTaste(PersonalHistory data, DateTime today)
            {
                var saved = new HashSet<string>(data.Favourites.Select(f=>f.File),StringComparer.OrdinalIgnoreCase);
                string recent=MonthOf(today.AddMonths(-2));
                foreach(var group in data.Listening.Concat(data.Favourites)
                    .Where(t=>!string.IsNullOrWhiteSpace(t.File)).GroupBy(t=>t.File,StringComparer.OrdinalIgnoreCase))
                {
                    var live = group.Where(t=>string.CompareOrdinal(t.Month,recent)>=0);
                    long skips=live.Sum(t=>(long)t.EarlyChanges), plays=live.Sum(t=>(long)t.Plays);
                    // Repeated early changes count against this song. Completed plays repair its rank.
                    costs[group.Key] = -(int)Math.Min(34, Math.Max(0,skips-plays)*9);
                    if(!saved.Contains(group.Key) && group.Sum(t=>(long)t.Plays)<2)continue;
                    var latest = DateTime.MinValue;
                    foreach(var t in group)
                    {
                        if(!DateTime.TryParseExact(t.LastDay,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day))
                        {
                            if(!DateTime.TryParseExact(t.Month+"-01","yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out day))
                                continue;
                            day=day.AddDays(DateTime.DaysInMonth(day.Year,day.Month)-1);
                        }
                        if(day>latest)latest=day;
                    }
                    if(latest!=DateTime.MinValue && latest<=today.Date.AddDays(-45))Forgotten.Add(group.Key);
                }
            }
            public int Adjust(string file)=>costs.TryGetValue(file,out int n)?n:0;
            // Mood, Genre and BeatsPerMin are MusicBee metadata fields 64, 59 and 41.
            private static readonly string[] effects={
                "",@"chill|chillout|relax(?:ing|ed)?|serene|peaceful|calm|mellow|gentle|soothing|downtempo|laid.back",
                @"energ(?:y|etic|izing)|upbeat|happy|fast|intense|workout|dance|party|uplifting|powerful|excited",
                @"focus(?:ed)?|instrumental|study|concentration|meditation|atmospheric|ambient|minimal",
                @"after dark|moody|dark|noir|night|brooding|melanchol(?:ic|y)|sad|dreamy|sensual|romantic"
            };
            private static readonly string[] genres={
                "",@"ambient|chill(?:out)?|acoustic|bossa nova|downtempo|soul|reggae|smooth jazz|lo.fi|lounge",
                @"edm|dance|house|punk|metal|techno|trance|drum (?:and|&) bass|dnb|rock|dubstep|hardstyle",
                @"instrumental|classical|ambient|piano|post.rock|jazz|soundtrack|lo.fi|minimal|new age",
                @"dream pop|trip.hop|darkwave|synthwave|r&b|alternative r&b|emo rap|gothic|shoegaze|soul"
            };
            public static int MoodMatch(int id,string mood,string genre,string tempo,out string reason)
            {
                reason="";
                if(id<1 || id>4)return 0;
                bool Has(string source,string options)=>Regex.IsMatch(source??"",@"\b(?:"+options+@")\b",
                    RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
                if(Has(mood,effects[id])){reason="Mood tag";return 38;}
                if(Has(genre,genres[id])){reason="Genre";return 22;}
                if(double.TryParse(tempo,NumberStyles.Float,CultureInfo.InvariantCulture,out var bpm) && bpm>=45 && bpm<=220 &&
                    ((id==1 && bpm<=90) || (id==2 && bpm>=125) || (id==3 && bpm>90 && bpm<110) || (id==4 && bpm<=78)))
                {
                    reason=Math.Round(bpm)+" BPM";
                    return 11;
                }
                return 0;
            }
            public static string Playlist(IEnumerable<PersonalItem> items)
            {
                var paths = items.Select(i=>i.File).ToArray();
                if(paths.Length==0 || paths.Any(p=>string.IsNullOrEmpty(p) || p.IndexOfAny(new[]{'\n','\r','\0'})>=0 ||
                   !Path.IsPathRooted(p) || LocalFile(p).Length==0 || p.StartsWith(@"\\",StringComparison.Ordinal)))
                    throw new InvalidDataException();
                return "#EXTM3U\r\n"+string.Join("\r\n",paths)+"\r\n";
            }
        }
        private sealed partial class PersonalWindow
        {
            private YearWindow yearWindow;
            private static string MixPrompt(int n)
            {
                if(n==11)return "A repeatable daily selection from your library.";
                if(n==10)return "Explore lesser-played tracks by familiar artists, excluding saved favourites.";
                if(n>=6)return "Tempo and tag matches in a listening sequence. Fade times are suggestions.";
                if(n==5)return "Saved or replayed songs last seen at least 45 days ago in your local history.";
                if(n>0)return "Up to 12 matches from a library sample, using mood tags, genre and tempo.";
                return "Up to 12 songs picked from your library using this track, favourites and local history.";
            }
            private void SavePlaylist()
            {
                if(radio?.Done!=true || radio.Picks.Count==0)return;
                using var dialog=new SaveFileDialog{Title="Save the previewed tracks",FileName="Shadow Garden - "+mode.Text+".m3u8",
                    AddExtension=true,DefaultExt="m3u8",Filter="UTF-8 playlist (*.m3u8)|*.m3u8",OverwritePrompt=true};
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                if(!dialog.FileName.EndsWith(".m3u8",StringComparison.OrdinalIgnoreCase))
                {Notify("Choose a .m3u8 playlist file.");return;}
                try
                {
                    string contents=RadioTaste.Playlist(radio.Picks);
                    File.WriteAllText(dialog.FileName,contents,new UTF8Encoding(false));
                    Notify("Playlist saved   ·   "+Path.GetFileName(dialog.FileName));
                }
                catch {Notify("Couldn’t save this mix. Check the destination and local track paths.");}
            }
            private void OpenYear(int pageIndex)
            {
                if(yearWindow!=null && !yearWindow.IsDisposed)
                {
                    yearWindow.Close();
                }
                yearWindow=new YearWindow(view,new YearData(view.personal,month.Year,DateTime.Today),pageIndex);
                yearWindow.FormClosed+=delegate {yearWindow=null;};
                yearWindow.Show(this);
            }
        }

        private sealed class YearData
        {
            public readonly int Year;
            public readonly long[] Months = new long[12];
            public readonly Dictionary<DateTime,long> Days=new Dictionary<DateTime,long>();
            public readonly List<KeyValuePair<string,long>> Artists;
            public readonly long Total, Plays;
            public readonly DateTime First, Last;
            public readonly int TrackCount, CurrentRun, BestRun, ActiveDays;
            public readonly string Song, Singer;
            public readonly long SongTime;
            public YearData(PersonalHistory data,int year,DateTime today)
            {
                Year=year;
                DateTime cutoff=new DateTime(today.Year,today.Month,1).AddMonths(-11);
                First=year==cutoff.Year?cutoff:new DateTime(year,1,1);
                Last=year==today.Year?today.Date:new DateTime(year,12,31);
                string lo=MonthOf(First),hi=MonthOf(Last);
                var tracks=data.Listening.Where(t=>string.CompareOrdinal(t.Month,lo)>=0 && string.CompareOrdinal(t.Month,hi)<=0
                    && t.Milliseconds>0).ToList();
                foreach(var track in tracks)
                {
                    if(DateTime.TryParseExact(track.Month+"-01","yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day))
                        Months[day.Month-1]+=track.Milliseconds;
                }
                Total=Months.Sum();
                Plays=tracks.Sum(t=>(long)t.Plays);
                var songs=tracks.GroupBy(t=>t.Key,StringComparer.OrdinalIgnoreCase).OrderByDescending(g=>g.Sum(t=>t.Milliseconds)).ToList();
                TrackCount=songs.Count;
                if(songs.Count>0)
                {
                    Song=songs[0].First().Title;
                    Singer=songs[0].First().Artist;
                    SongTime=songs[0].Sum(t=>t.Milliseconds);
                }
                Artists=tracks.Where(t=>!string.IsNullOrWhiteSpace(t.Artist)).GroupBy(t=>t.Artist,StringComparer.OrdinalIgnoreCase)
                    .Select(g=>new KeyValuePair<string,long>(g.Key,g.Sum(t=>t.Milliseconds))).OrderByDescending(p=>p.Value).ToList();
                foreach(var entry in data.Days)
                {
                    if(DateTime.TryParseExact(entry.Key,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day)
                        && day>=First && day<=Last && entry.Value>0) Days[day]=entry.Value;
                }
                int run=0;
                for(DateTime day=First;day<=Last;day=day.AddDays(1))
                {
                    if(Days.TryGetValue(day,out long ms) && ms>=30000)
                    {
                        run++; ActiveDays++;
                        BestRun=Math.Max(BestRun,run);
                    }
                    else run=0;
                    if(day==Last || day==Last.AddDays(-1))
                    {
                        if(day!=Last || run>0 || day!=today.Date) CurrentRun=run;
                    }
                }
            }
        }

        private sealed class YearWindow : Form
        {
            private const int W=880,H=568;
            private readonly YearData data;
            private readonly KaraokeLyricsControl view;
            private readonly Timer clock=new Timer{Interval=40};
            private readonly Stopwatch elapsed=new Stopwatch();
            private readonly Font small=new Font("Segoe UI Semibold",14,FontStyle.Regular,GraphicsUnit.Pixel);
            private readonly Font mid=new Font("Segoe UI",18,FontStyle.Regular,GraphicsUnit.Pixel);
            private readonly Font title=new Font("Segoe UI Semibold",36,FontStyle.Regular,GraphicsUnit.Pixel);
            private readonly Font big=new Font("Segoe UI Semibold",61,FontStyle.Regular,GraphicsUnit.Pixel);
            private readonly Color gold=Color.FromArgb(255,217,163), accent=Color.FromArgb(197,148,255),
                quiet=Color.FromArgb(186,174,211), white=Color.FromArgb(249,246,255),
                cool=Color.FromArgb(111,226,212),shade=Color.FromArgb(46,35,71);
            private int page;
            private long held;
            private bool automatic;
            private PointF pointer=new PointF(-1,-1);
            private const int SlideTime=7800;
            private bool Motion=> !view.reduceMotion && !view.safeMode;
            private float SurfaceScale=>Math.Max(.1f,Math.Min(ClientSize.Width/(float)W,ClientSize.Height/(float)H));
            private long Progress=>held+elapsed.ElapsedMilliseconds;
            private int Hover=>pointer.Y>=493 && pointer.Y<550 && pointer.X>=556 && pointer.X<=843 ?
                Math.Min(2,(int)((pointer.X-556)/96)) : -1;
            public YearWindow(KaraokeLyricsControl source,YearData snapshot,int start)
            {
                view=source;data=snapshot;
                Text="Shadow Garden    /    "+data.Year+" Wrapped";
                StartPosition=FormStartPosition.CenterParent;
                AutoScaleMode=AutoScaleMode.None;
                FormBorderStyle=FormBorderStyle.FixedSingle;
                MaximizeBox=MinimizeBox=false;ShowInTaskbar=false;
                DoubleBuffered=true;BackColor=Color.FromArgb(13,9,25);KeyPreview=true;
                Rectangle room=Screen.FromControl(source).WorkingArea;
                float factor=Math.Min((room.Width-36f)/W,(room.Height-72f)/H);
                using(var g=CreateGraphics())factor=Math.Max(.35f,Math.Min(g.DpiX/96f,factor));
                ClientSize=new Size((int)Math.Round(W*factor),(int)Math.Round(H*factor));
                clock.Tick+=delegate
                {
                    if((!Motion || !Visible) && automatic)Pause();
                    if(automatic && Progress>=SlideTime)
                    {
                        if(page==3)Pause();
                        else Navigate(page+1,true);
                    }
                    if(!automatic)clock.Stop();
                    if(Visible)Invalidate();
                };
                Navigate(start,start==0 && Motion && data.Total>0);
            }
            private void Navigate(int at,bool run)
            {
                page=(at+4)%4;
                held=0;elapsed.Reset();
                automatic=run && Motion;
                if(automatic){elapsed.Start();clock.Start();}
                else clock.Stop();
                AccessibleName=Text+"   "+(page+1)+" of 4";
                Invalidate();
            }
            private void Pause(){held=Progress;elapsed.Reset();automatic=false;clock.Stop();Invalidate();}
            private void Toggle()
            {
                if(automatic){Pause();return;}
                if(!Motion){Navigate(0,false);return;}
                if(held>=SlideTime)Navigate((page+1)%4,true);
                else {automatic=true;elapsed.Restart();clock.Start();Invalidate();}
            }
            protected override void Dispose(bool disposing)
            {
                if(disposing){clock.Dispose();small.Dispose();mid.Dispose();title.Dispose();big.Dispose();}
                base.Dispose(disposing);
            }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if(e.KeyCode==Keys.Escape)Close();
                else if(e.KeyCode==Keys.Left) Navigate(page-1,false);
                else if(e.KeyCode==Keys.Right) Navigate(page+1,false);
                else if(e.KeyCode==Keys.Space)Toggle();
                else {base.OnKeyDown(e);return;}
                e.Handled=e.SuppressKeyPress=true;
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                pointer=new PointF(e.X/SurfaceScale,e.Y/SurfaceScale);
                Cursor=Hover<0?Cursors.Default:Cursors.Hand;Invalidate();
            }
            protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);pointer=new PointF(-1,-1);Invalidate();}
            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if(e.Button!=MouseButtons.Left)return;
                pointer=new PointF(e.X/SurfaceScale,e.Y/SurfaceScale);
                if(Hover==0)Navigate(page-1,false);
                if(Hover==1)Toggle();
                if(Hover==2)Navigate(page+1,page==3);
            }
            private void Box(Graphics g,Color c,float x,float y,float w,float h,float radius=9)
            {
                if(w<.4f || h<.4f)return;
                using var fill=new SolidBrush(c);
                var rect=new RectangleF(x,y,w,h);
                if(radius==0){g.FillRectangle(fill,rect);return;}
                using var shape=RoundedRect(rect,Math.Min(radius,Math.Min(w,h)*.49f));
                g.FillPath(fill,shape);
            }
            private static void Label(Graphics g,string text,Font font,Color c,float x,float y,float w,float h,bool center=false)
            {
                using var fmt=new StringFormat {Alignment=center?StringAlignment.Center:StringAlignment.Near,
                    LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter};
                using var pen=new SolidBrush(c);
                g.DrawString(text??"",font,pen,new RectangleF(x,y,w,h),fmt);
            }
            private static string Duration(long ms)
            {
                if(ms<60000)return ms/1000+" sec";
                long m=ms/60000;
                return m<60?m+" min":m/60+" h "+m%60+" min";
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;
                float scale=SurfaceScale;
                g.ScaleTransform(scale,scale);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                var theme=page==0?accent:page==1?gold:page==2?cool:Color.FromArgb(245,138,188);
                using(var bg=new LinearGradientBrush(new Rectangle(0,0,W,H),Color.FromArgb(10,8,22),Color.FromArgb(42,24,61),23))
                    g.FillRectangle(bg,0,0,W,H);
                double t=Motion?Progress*.001:0;
                float tween=automatic?(float)(1-Math.Pow(1-Math.Min(1,t/.76),3)):1;
                using var line=new Pen(theme,1.5f);
                var orbit=g.Save();
                g.TranslateTransform(741,155);g.RotateTransform(-22);
                for(int k=0;k<17;k++)
                {
                    line.Color=Color.FromArgb(23+k*3,theme);
                    float r=46+12*k,b=r*(float)(.41+.055*Math.Sin(.83*t+.31*k));
                    g.DrawEllipse(line,-r,-b,r*2,b*2);
                }
                using(var glow=new SolidBrush(theme))g.FillEllipse(glow,-43,-43,86,86);
                using(var cut=new SolidBrush(Color.FromArgb(40,24,58)))g.FillEllipse(cut,-26,-49,80,80);
                for(int k=0;k<5;k++)
                {
                    float a=(float)(t*.33+k*2.56);
                    float r=85+k*36;
                    float x=r*(float)Math.Cos(a), y=r*(float)Math.Sin(a)*.41f;
                    using var star=new SolidBrush(k==2?white:theme);
                    g.FillEllipse(star,x-3,y-3,6,6);
                }
                g.Restore(orbit);
                Label(g,"S H A D O W    G A R D E N      /      "+data.Year+"   W R A P P E D",small,theme,38,22,520,27);
                Label(g,data.First.ToString("dd MMM")+"   –   "+data.Last.ToString("dd MMM"),small,quiet,695,21,170,27,true);
                for(int i=0;i<4;i++)
                {
                    float x=41+i*201;
                    Box(g,shade,x,59,194,4,2);
                    if(i<=page) Box(g,theme,x,59,i<page||!automatic?194:(float)(194*Math.Min(1,Progress/(double)SlideTime)),4,2);
                }
                var section=g.Save();
                g.TranslateTransform(0,16*(1-tween));
                if(page==0)Overview(g,theme,tween);
                else if(page==1)Favourites(g,theme,tween);
                else if(page==2)Heatmap(g,theme);
                else Milestones(g,theme,tween);
                g.Restore(section);
                Label(g,(page+1).ToString("00")+"   /   04       "+(!Motion?"Manual":automatic?"Playing":"Paused")+"     ·     Arrows to browse, Esc to close",small,quiet,38,496,510,46);
                for(int i=0;i<3;i++)
                {
                    bool active=Hover==i;
                    float x=556+96*i;
                    Box(g,active?white:i==1?theme:shade,x,498,90,42);
                    string label=i==0?"Back":i==1?!Motion?"Home":automatic?"Pause":"Play":page==3?"Replay":"Next";
                    Label(g,label,small,active || i==1?BackColor:white,x,498,90,42,true);
                }
            }
            private void Overview(Graphics g,Color c,float tween)
            {
                Label(g,"Your listening time",mid,quiet,38,92,532,36);
                Label(g,Duration((long)(data.Total*tween)),big,white,35,122,604,87);
                string Count(long n,string noun)=>n.ToString("N0")+" "+noun+(n==1?"":"s");
                Label(g,Count(data.TrackCount,"track")+"     ·     "+Count(data.Artists.Count,"artist")+"     ·     "+Count(data.Plays,"play"),mid,c,38,209,622,34);
                Box(g,Color.FromArgb(220,19,14,36),40,264,796,208,15);
                long peak=data.Months.Max();
                Label(g,peak>0?"TIME BY MONTH":"Enable local tracking in Wrapped to start your year.",small,quiet,59,273,620,31);
                for(int m=0;m<12;m++)
                {
                    float x=65+63*m;
                    float h=peak==0?0:106*(float)data.Months[m]/peak*tween;
                    bool best=peak!=0 && data.Months[m]==peak;
                    if(m+1>=data.First.Month && m+1<=data.Last.Month)
                        Box(g,best?gold:h==0?shade:c,x,426-Math.Max(4,h),40,Math.Max(4,h),4);
                    Label(g,CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(m+1),small,best?gold:quiet,x-10,432,60,27,true);
                    if(h>0)Label(g,data.Months[m]<60000?"<1m":data.Months[m]<3600000?data.Months[m]/60000+"m":(data.Months[m]/3600000.0).ToString("0.#")+"h",
                        small,best?gold:white,x-10,400-h,60,23,true);
                }
            }
            private void Favourites(Graphics g,Color c,float tween)
            {
                Label(g,"Most time spent with",mid,quiet,38,91,554,35);
                Label(g,string.IsNullOrEmpty(data.Song)?"No title yet":data.Song,title,white,37,127,598,58);
                Label(g,(data.Singer??"")+"    "+Duration(data.SongTime),mid,c,38,189,627,37);
                Label(g,"TOP ARTISTS    /    LISTENING TIME",small,quiet,38,245,600,34);
                int rank=0;
                foreach(var entry in data.Artists.Take(5))
                {
                    float y=283+rank*38;
                    Label(g,(rank+1).ToString("00"),small,c,39,y,42,33);
                    Label(g,entry.Key,mid,white,81,y,264,33);
                    Box(g,shade,356,y+13,335,8,4);
                    Box(g,rank==0?c:accent,356,y+13,335*(float)entry.Value/data.Artists[0].Value*tween,8,4);
                    Label(g,Duration(entry.Value),small,quiet,710,y,128,33);rank++;
                }
                if(rank==0)Label(g,"Listen to tagged tracks with local tracking enabled.",mid,white,38,301,685,39);
            }
            private void Heatmap(Graphics g,Color c)
            {
                Label(g,"Your listening calendar",title,white,37,94,650,58);
                Label(g,data.ActiveDays+" active days   ·   "+data.CurrentRun+" day streak   ·   "+data.BestRun+" day best",mid,c,38,159,650,35);
                Label(g,"A day counts toward your streak after 30 seconds.",small,quiet,38,197,574,32);
                Box(g,Color.FromArgb(232,20,15,35),40,250,796,222,15);
                var jan=new DateTime(data.Year,1,1);
                var origin=jan.AddDays(-(((int)jan.DayOfWeek+6)%7));
                string detail=data.Days.Count==0?"Daily stats start with V31 while local tracking is on.":"Point at a day to see your listening time.";
                for(int j=0;j<7;j+=2)
                    Label(g,CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedDayName(origin.AddDays(j).DayOfWeek),small,quiet,48,291+j*17,52,19,true);
                for(DateTime d=jan;d.Year==data.Year;d=d.AddDays(1))
                {
                    int offset=(d-origin).Days;
                    float x=105+offset/7*13.3f,y=295+offset%7*17;
                    if(d.Day==1)Label(g,d.ToString("MMM"),small,quiet,x-4,257,54,31);
                    if(d<data.First || d>data.Last)continue;
                    data.Days.TryGetValue(d,out long ms);
                    var tile=new RectangleF(x,y,13.3f,17);
                    Color ink=ms==0?shade:ms<300000?Color.FromArgb(49,85,93):ms<1800000?Color.FromArgb(57,133,135):
                        ms<3600000?Color.FromArgb(83,188,177):c;
                    if(tile.Contains(pointer))
                    {
                        ink=white;
                        detail=d.ToString("ddd d MMM")+"   ·   "+(ms==0?"No listening recorded":Duration(ms));
                    }
                    Box(g,ink,x,y,10.4f,13,2.5f);
                }
                Label(g,detail,small,white,57,421,543,40);
                Label(g,"Less",small,quiet,611,421,43,40);
                Color[] ramp={shade,Color.FromArgb(49,85,93),Color.FromArgb(57,133,135),Color.FromArgb(83,188,177),c};
                for(int i=0;i<5;i++)Box(g,ramp[i],655+19*i,434,15,15,3);
                Label(g,"More",small,quiet,756,421,65,40);
            }
            private void Milestones(Graphics g,Color c,float tween)
            {
                var goals=new[]{("First hour",data.Total/60000,60L,"min"),
                    ("Seven in a row",(long)data.BestRun,7L,"days"),("New voices",(long)data.Artists.Count,20L,"artists"),
                    ("Century",data.Plays,100L,"plays"),("Deep dive",data.SongTime/60000,30L,"min on one track"),
                    ("Regular",(long)data.ActiveDays,50L,"active days")};
                int unlocked=goals.Count(a=>a.Item2>=a.Item3);
                Label(g,"Your achievements",title,white,37,94,616,59);
                Label(g,unlocked+" of "+goals.Length+" earned this year",mid,c,38,157,635,36);
                int ix=0;
                foreach(var goal in goals)
                {
                    int x=40+403*(ix%2),y=225+84*(ix/2);
                    bool earned=goal.Item2>=goal.Item3;
                    Color tone=earned?gold:c;
                    Box(g,Color.FromArgb(240,26,20,44),x,y,392,74,12);
                    Label(g,earned?"★":"◇",title,tone,x+8,y+5,52,56,true);
                    Label(g,goal.Item1,mid,white,x+67,y+6,309,27);
                    string detail=earned?"Earned   ·   "+goal.Item3+" "+goal.Item4:
                        goal.Item2+" / "+goal.Item3+" "+goal.Item4;
                    Label(g,detail,small,quiet,x+67,y+34,299,21);
                    Box(g,shade,x+67,y+60,304,4,2);
                    Box(g,tone,x+67,y+60,304*Math.Min(1,goal.Item2/(float)goal.Item3)*tween,4,2);
                    ix++;
                }
            }
        }
    }
}
