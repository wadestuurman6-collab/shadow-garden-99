using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Collections.Generic;
namespace MusicBeePlugin;
public partial class Plugin {
 public sealed partial class KaraokeLyricsControl {
    string Breakdown33(int ms,string fallback){
        var a=bassPass?.Envelope;int j=ms/50;
        if(a==null||j<170||j>=a.Length)return fallback;
        float now=0,before=0;for(int n=0;n<40;n++){now+=a[j-n];before+=a[j-110-n];}
        return before>14 && now<before*.38?"BRIDGE":fallback;
    }
    sealed class Glass33:Button{
        bool over;
        internal string Symbol; internal Color Tone;
        public Glass33(){DoubleBuffered=true;}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Parent is PictureBox?Color.FromArgb(26,19,41):Parent?.BackColor??Color.Black);
            var box=new RectangleF(1,1,Width-3,Height-3);
            if(Symbol!=null){
                Prep34(g);bool hot=over||Focused;
                Panel34(g,box,13,hot?FlowWordBlend(BackColor,Tone,.13f):BackColor,Color.FromArgb(hot?190:43,Tone));
                Panel34(g,new RectangleF(13,Height/2-17,34,34),10,Color.FromArgb(24,Tone));
                Icon34(g,Symbol,30,Height*.5f,20,Tone);
                Write34(g,Text.Replace("&&","&"),Font,White34,55,0,Width-61,Height);
                return;
            }
            using var path=RoundedRect(box,Math.Min(13,Height/3));
            var c=Enabled?BackColor:Color.FromArgb(31,26,41);
            using var fill=new LinearGradientBrush(box,ControlPaint.Light(c,over?.35f:.11f),c,57f);
            using var edge=new Pen(Color.FromArgb(over||Focused?186:65,221,190,255),1);
            g.FillPath(fill,path);g.DrawPath(edge,path);
            using var align=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
            g.DrawString(Text.Replace("&&","&"),Font,Enabled?Brushes.White:Brushes.LightSlateGray,box,align);
        }
    }
    static readonly string[] Tour={"Automatic","Eternal Stadium","Tokyo Midnight","Heaven’s Gate","Beautiful Nightmares","Galaxy Arena","Underground","Ocean of Memories","End of the World"};
    static readonly string[] Palette33={"#9774f4","#9870ff","#f93c91","#ffd37a","#f43351","#6995ff","#e96224","#31dfce","#ff7636"};
    public sealed class DesignOptions {
        public bool Portraits=true, Trails35, Compact35;
        public int Place,Ink=1,Speed=100,Size=100,Bounce=65,Light,Intensity=100;
        public bool Low,Oled,Storm,Duet,Graph,Subtitles=true,Mural=true;
    }
    DesignOptions vision=new DesignOptions();
    bool eternal,full33,calibrating;
    int benchmark33;
    string stats33="Start Cinema for live frame times",calibration="";
    Form design33,profile33,voice33,takes33;
    void Read33(){
        try{
            var s=new JavaScriptSerializer().Deserialize<DesignOptions>(File.ReadAllText(Path.Combine(settingsFolder,"eternity.json")));
            if(s.Place>=0&&s.Place<=8&&s.Ink>=0&&s.Ink<=3&&s.Speed>=25&&s.Speed<=175&&s.Size>=65&&s.Size<=135&&s.Intensity>=25&&s.Intensity<=150&&s.Light>=0&&s.Light<=8&&s.Bounce>=0&&s.Bounce<=100)vision=s;
        }catch{}
    }
    void Save33(){
        try{if(!string.IsNullOrEmpty(settingsFolder))SingingTools.WriteAtomic(Path.Combine(settingsFolder,"eternity.json"),new JavaScriptSerializer().Serialize(vision));}catch{}
    }
    void Close33(){calendar35?.Close();vault?.Close();design33?.Close();profile33?.Close();voice33?.Close();takes33?.Close();CancelDj33();}
    void StartEternity(){
        OpenInfinity(true);eternal=true;full33=true;
        if(cinema!=null)cinema.Activate();
    }
    void NextVenue(){vision.Place=vision.Place%8+1;Save33();}
    void Stats33(string data){
        var a=data.Split(':');
        if(a.Length==4)stats33=a[1]+" FPS    •    median "+a[2]+" ms    •    95th percentile "+a[3]+" ms";
        else if(calibrating&&a.Length==2&&int.TryParse(a[1],out int speed)){
            calibrating=false;benchmark33=0;
            limit=speed>=135?144:speed>=109?120:speed>=82?90:speed>=49?60:30;
            if(speed<42)detail=0;
            calibration="Measured "+speed+" FPS   /   target set to "+limit+" FPS";Save32();Flash(calibration);
            if(cinema!=null)cinema.Text="Eternity   /   "+calibration+"   •   D   Design   •   M   Monitor   •   F11   Fullscreen";
        }
    }
    void Benchmark33(){
        Read32();if(safeMode||reduceMotion){Flash("Benchmark is off during reduced motion or safe mode.");return;}
        if(cinema==null)OpenInfinity(true);
        if(cinema==null)return;
        cinema.WindowState=FormWindowState.Normal;cinema.Activate();calibration="Measuring frame times for five seconds…";calibrating=true;benchmark33=Environment.TickCount&0x7fffffff;
    }
    static ComboBox Pick33(Form f,int x,int y,int w,string[] choices,int index,Action<int> update){
        var c=new ComboBox{Bounds=new Rectangle(x,y,w,32),DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Color.FromArgb(49,37,67),FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
        c.Items.AddRange(choices);c.SelectedIndex=Math.Max(0,Math.Min(index,choices.Length-1));c.SelectedIndexChanged+=delegate{update(c.SelectedIndex);};f.Controls.Add(c);return c;
    }
    static CheckBox Check33(Form f,string name,int x,int y,int w,bool start,Action<bool> update){
        var c=new CheckBox{Text=name,Checked=start,Bounds=new Rectangle(x,y,w,32)};f.Controls.Add(c);c.CheckedChanged+=delegate{update(c.Checked);};return c;
    }
    static TrackBar Dial33(Form f,string name,int x,int y,int width,int lo,int hi,int initial,Action<int> change){
        var l=Label32(f,name+"   "+initial,x,y,width,25);
        var t=new TrackBar{Minimum=lo,Maximum=hi,Value=initial,TickStyle=TickStyle.None,Bounds=new Rectangle(x,y+27,width,36)};
        t.ValueChanged+=delegate{l.Text=name+"   "+t.Value;change(t.Value);};f.Controls.Add(t);return t;
    }
    void Design33(){
        if(design33!=null){design33.Activate();return;}Read32();
        var f=design33=Desk32("World Tour    /    Visual designer",804,614);
        var title=Label32(f,"",22,11,759,34);
        var gallery=new PictureBox{Bounds=new Rectangle(20,56,764,196),Cursor=Cursors.Hand};
        f.Controls.Add(gallery);
        float now=0;
        gallery.Paint+=(sender,e)=>{
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            for(int j=1;j<=8;j++){
                int x=(j-1)%4*192,y=(j-1)/4*99;
                var box=new Rectangle(x,y,184,91);Color tone=ColorTranslator.FromHtml(Palette33[j]);
                using var sky=new LinearGradientBrush(box,Color.FromArgb(14,8,34),tone,94);
                using var line=new Pen(vision.Place==j?Color.White:Color.FromArgb(130,tone),vision.Place==j?3:1);
                using var ink=new SolidBrush(Color.FromArgb(232,10,6,21));
                using var lamp=new SolidBrush(tone);
                var clip=g.Save();g.SetClip(box);
                g.FillRectangle(sky,box);
                g.FillEllipse(lamp,x+96+26*(float)Math.Sin(now+j),y+9,j==8?53:33,j==8?53:33);
                if(j==8)g.FillEllipse(ink,x+98+26*(float)Math.Sin(now+j),y+11,49,49);
                if(j%2==1)for(int k=0;k<5;k++)g.DrawEllipse(line,x+14+k*10,y+8+k*4,155-k*20,88-k*7);
                for(int k=0;k<26;k++){
                    int h=6+(int)(Math.Abs(Math.Sin(k*3.57+j))*((j==2||j==6)?35:13));
                    g.FillRectangle(ink,x+8*k,y+67-h,8,h+7);if(j==2||j==6)g.FillRectangle(lamp,x+8*k+1,y+69-h,2,h-4);
                }
                g.FillRectangle(ink,x,y+61,184,30);g.DrawString(Tour[j],f.Font,Brushes.White,x+9,y+65);g.DrawRectangle(line,x+2,y+2,179,86);g.Restore(clip);
            }
        };
        void Select(int n){vision.Place=n;gallery.Invalidate();Save33();if(cinema!=null)cinema.stage=true;}
        gallery.MouseClick+=(s,e)=>Select(1+e.X/192+4*(e.Y/99));
        Key32(f,"Auto venue",22,262,135,37,()=>Select(0));
        Key32(f,"▶   Eternity",166,262,148,37,StartEternity);
        Key32(f,"Concert",322,262,144,37,()=>OpenInfinity(true));
        Key32(f,"Next screen",474,262,144,37,()=>cinema?.MoveScreen());
        Key32(f,"Benchmark",626,262,150,37,Benchmark33);
        Label32(f,"LYRIC FINISH",22,309,175,29);Label32(f,"LIGHT PALETTE",216,309,174,29);Label32(f,"FRAME TARGET",410,309,180,29);
        Pick33(f,22,341,176,new[]{"Pearl","Liquid neon","Gold foil","Crystal"},vision.Ink,i=>vision.Ink=i);
        Pick33(f,216,341,176,new[]{"Venue","Violet","Rose","Gold","Ruby","Blue","Copper","Aqua","Fire"},vision.Light,i=>vision.Light=i);
        int[] fps={30,60,90,120,144};
        Pick33(f,410,341,173,fps.Select(a=>a+" FPS").ToArray(),Array.IndexOf(fps,limit),i=>{limit=fps[i];Save32();});
        Check33(f,"Low power",608,336,151,vision.Low,v=>{vision.Low=v;if(v){limit=30;detail=0;Save32();}});
        Dial33(f,"Zoom %",22,382,181,65,135,vision.Size,v=>vision.Size=v);
        Dial33(f,"Camera %",216,382,181,25,175,vision.Speed,v=>vision.Speed=v);
        Dial33(f,"Bass lift %",410,382,181,0,100,vision.Bounce,v=>vision.Bounce=v);
        Dial33(f,"Light %",603,382,174,25,150,vision.Intensity,v=>vision.Intensity=v);
        Check33(f,"Duet split",22,450,173,vision.Duet,v=>vision.Duet=v);
        Check33(f,"Subtitles",216,450,175,vision.Subtitles,v=>vision.Subtitles=v);
        Check33(f,"OLED black",410,450,178,vision.Oled,v=>{vision.Oled=v;f.BackColor=v?Color.Black:Color.FromArgb(17,12,30);});
        Check33(f,"Frame graph",603,450,173,vision.Graph,v=>vision.Graph=v);
        Check33(f,"Album mural",22,486,175,vision.Mural,v=>vision.Mural=v);
        Check33(f,"Lightning flashes",216,486,180,vision.Storm,v=>vision.Storm=v);
        Key32(f,"Artist worlds",410,487,174,32,OpenWorldStudio);
        Key32(f,"Done",604,487,172,32,f.Close);
        var health=Label32(f,"",22,533,765,64);
        var timer=new Timer{Interval=150};
        void Refresh33(){
            title.Text="WORLD TOUR      /      "+Tour[vision.Place]+"      •      "+WorldNames[LiveStyle.Kind(artist)];
            health.Text=stats33+"   /   "+limit+" FPS target\n"+(calibration.Length>0?calibration:"Select a thumbnail for a live preview during a concert. V cycles venues.");
            if(!reduceMotion&&!safeMode){now+=.07f;gallery.Invalidate();}
        }
        timer.Tick+=delegate{Refresh33();};timer.Start();Refresh33();
        f.FormClosed+=delegate{timer.Dispose();design33=null;Save33();};f.Show();
    }
    void Profile33(){
        if(profile33!=null){profile33.Activate();return;}
        LoadPersonal();if(personal==null)return;
        var f=profile33=Desk32("Listener profile",727,547);
        long mins=Math.Max(personal.LifetimeMs,personal.Days.Values.Sum())/60000,plays=Math.Max(personal.LifetimePlays,personal.Listening.Sum(x=>(long)x.Plays));
        var days=personal.Days;int streak=0;DateTime date=DateTime.Today;
        if(!days.ContainsKey(date.ToString("yyyy-MM-dd")))date=date.AddDays(-1);
        while(days.ContainsKey(date.AddDays(-streak).ToString("yyyy-MM-dd")))streak++;
        var reports=new string[0];try{if(File.Exists(ReportFile))reports=File.ReadAllLines(ReportFile);}catch{}
        int best=reports.Select(x=>x.Length>=3&&int.TryParse(x.Substring(0,3),out var score)?score:0).DefaultIfEmpty().Max();
        long xp=mins+plays*3+reports.Length*25;
        var header=Label32(f,"Level "+(1+(int)Math.Sqrt(xp/100d))+"    /    "+xp.ToString("N0")+" XP",22,12,677,49);
        header.Font=new Font("Segoe UI Semibold",21);
        Label32(f,mins.ToString("N0")+" minutes    ·    "+plays.ToString("N0")+" plays    ·    "+streak+" day streak    ·    "+reports.Length+" vocal reports",24,67,683,33);
        Label32(f,"Best vocal rank    "+(reports.Length==0?"Unranked":Rank33(best))+"    /    "+(personal.TrackListening?"Local history active":"Listening history off • enable in Wrapped"),24,104,681,30);
        var list=new ListBox{Bounds=new Rectangle(22,152,681,270),BackColor=Color.FromArgb(32,23,49),ForeColor=Color.Lavender,HorizontalScrollbar=true,BorderStyle=BorderStyle.None};
        f.Controls.Add(list);
        list.Items.Add("  ARTIST LOYALTY    /    Last 12 months");
        foreach(var g in personal.Listening.GroupBy(x=>x.Artist).OrderByDescending(x=>x.Sum(t=>t.Plays)).Take(4)){
            var n=g.Sum(x=>x.Plays);list.Items.Add("  "+(n>=50?"Diamond":n>=20?"Gold":n>=5?"Silver":"Explorer")+"   ·   "+g.Key+"    /    "+n+" plays");
        }
        list.Items.Add("  MONTHLY TIMELINE    /    Most played");
        foreach(var g in personal.Listening.GroupBy(x=>x.Month).OrderByDescending(x=>x.Key))list.Items.Add("  "+g.Key+"     "+g.Sum(x=>x.Milliseconds)/60000+" min     "+g.OrderByDescending(x=>x.Plays).First().Title);
        list.Items.Add("  MOODS    /    Most played per tag");
        foreach(var g in personal.Listening.Where(x=>!string.IsNullOrWhiteSpace(x.Mood)).GroupBy(x=>x.Mood).OrderByDescending(g=>g.Sum(x=>x.Plays)))list.Items.Add("  "+g.Key+"    •    "+g.OrderByDescending(x=>x.Plays).First().Title);
        Label32(f,"Rewards    /    "+(xp<100?"100 XP unlocks Sunset. 500 XP unlocks Aurora.":"Choose a reward to apply its lighting and lyric finish."),22,432,686,42);
        Key32(f,"Wrapped && history",22,484,190,40,()=>{OpenPersonalStudio();personalWindow?.Wrapped33();});
        Key32(f,"Sunset   100 XP",224,484,151,40,()=>{vision.Light=8;vision.Ink=2;Save33();}).Enabled=xp>=100;
        Key32(f,"Aurora   500 XP",388,484,154,40,()=>{vision.Light=7;vision.Ink=3;Save33();}).Enabled=xp>=500;
        Key32(f,"Coach",555,484,148,40,OpenCoach);
        f.FormClosed+=delegate{profile33=null;header.Font.Dispose();};f.Show();
    }
 }
}
