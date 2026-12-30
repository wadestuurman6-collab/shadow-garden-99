using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace MusicBeePlugin;
public partial class Plugin {
 public sealed partial class KaraokeLyricsControl {
    static readonly string Home999=(Environment.GetEnvironmentVariable("SG_MUSIC_ROOT") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ShadowGarden", "Music")),Video999=(Environment.GetEnvironmentVariable("SG_VIDEOS_ROOT") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ShadowGarden", "Videos"));
    static readonly string[] Buckets999={"1. Released Discography","2. Unreleased Discography","3. Misc. Discography"};
    static string PortraitFolder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),"MusicBee","Artist Pictures","Thumb");
    VaultWindow vault;
    void OpenVault(){
        if(controlStopped||IsDisposed)return;
        if(vault!=null&&!vault.IsDisposed){vault.Activate();return;}
        vault=new VaultWindow(this);vault.FormClosed+=delegate{vault=null;};vault.Show();
    }
    static bool Juice(string artist,string path=""){
        string a=(artist??"").ToLowerInvariant();
        return a.Contains("juice wrld")||a.Contains("juicewrld")||a.Contains("juice the kidd")||a.Contains("juicethekidd")||
            (!string.IsNullOrEmpty(path)&&Buckets999.Any(b=>path.StartsWith(Path.Combine(Home999,b)+@"\",StringComparison.OrdinalIgnoreCase)));
    }
    static string Artist999(string name,string path=""){
        if(Juice(name,path))return "Juice WRLD";
        return (name??"").Split(';')[0].Trim();
    }
    static string PortraitPath(string artist){
        if(String.IsNullOrWhiteSpace(artist)||artist.Length>145||artist.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return null;
        string p=Path.Combine(PortraitFolder,artist+".jpg");
        return p;
    }
    static Bitmap Still999(string path,int side){
        try{
            if(string.IsNullOrEmpty(path)||!IsLocalSyncPath(path))return null;
            var file=new FileInfo(path);if(!file.Exists||file.Length>20000000||(file.Attributes&FileAttributes.ReparsePoint)!=0)return null;
            using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            using var source=Image.FromStream(input,false,false);
            if((long)source.Width*source.Height>24000000)return null;
            var bmp=new Bitmap(side,side);
            using var g=Graphics.FromImage(bmp);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.Clear(Color.Black);
            float r=side/(float)Math.Max(source.Width,source.Height);
            g.DrawImage(source,(side-source.Width*r)/2,(side-source.Height*r)/2,source.Width*r,source.Height*r);
            return bmp;
        }catch{return null;}
    }
    static string Portrait999(string artist){
        try{
            using var img=Still999(PortraitPath(artist),420);if(img==null)return "";
            using var buf=new MemoryStream();img.Save(buf,ImageFormat.Jpeg);return "data:image/jpeg;base64,"+Convert.ToBase64String(buf.ToArray());
        }catch{return "";}
    }
    sealed class Cut999 {
        public string Path,Title,Album,Cover,Canonical,Video;
        public int Set,Order;
        public override string ToString()=>Title;
    }
    static string MatchTitle35(string name,bool video=false){
        string n=name??"";
        if(video)n=Regex.Replace(n,@"[\(\[]\s*(?:official\s+)?(?:music video|video|audio|visuali[sz]er|lyric video|lyrics?)\s*[\)\]]","",RegexOptions.IgnoreCase);
        n=Regex.Replace(n,@"[\(\[]\s*(?:feat\.?|ft\.?|with)\s+[^)\]]+[\)\]]","",RegexOptions.IgnoreCase);
        if(!video)n=Regex.Replace(n,@"\s*[\(\[]\s*(?:v(?:ersion)?\.?\s*\d+|demo|original mix|og|take\s*\d+)\s*[\)\]]\s*$","",RegexOptions.IgnoreCase);
        return AlbumKey35(n);
    }
    static string Strip999(string name)=>Regex.Replace(name??"",@"^\d+\.\s*","");
    static IEnumerable<string> Files999(string dir,string ext,int depth=0){
        string[] paths,folders;
        try{
            if(depth>6||!Directory.Exists(dir)||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)yield break;
            paths=Directory.GetFiles(dir,ext);folders=Directory.GetDirectories(dir);
        }catch{yield break;}
        foreach(string p in paths){bool allowed=false;try{allowed=(File.GetAttributes(p)&FileAttributes.ReparsePoint)==0;}catch{}if(allowed)yield return p;}
        foreach(string child in folders)foreach(string p in Files999(child,ext,depth+1))yield return p;
    }
    static List<Cut999> Archive999(){
        var songs=new List<Cut999>();
        for(int j=0;j<3;j++){
            string source=Path.Combine(Home999,Buckets999[j]);
            var map=new Dictionary<string,string[]>();
            foreach(string p in Files999(source,"*.mp3").Take(15000)){
                string folder=p.Substring(source.Length+1).Split('\\')[0];
                int.TryParse(folder.Split('.')[0],out int id);
                string name=Path.GetFileNameWithoutExtension(p);
                if(!map.TryGetValue(folder,out var covers)){
                    covers=Files999(Path.Combine(Home999,"4. Cover Art",Buckets999[j],folder),"*.png").Take(40).ToArray();map[folder]=covers;
                }
                string cover=covers.FirstOrDefault(x=>Strip999(Path.GetFileNameWithoutExtension(x)).Equals(name,StringComparison.OrdinalIgnoreCase))??covers.FirstOrDefault();
                songs.Add(new Cut999{Set=j,Order=id,Album=Strip999(folder),Title=name,Path=p,Cover=cover});
            }
        }
        foreach(var p in Files999(Video999,"*.mp4").Take(2000)){
            string title=Regex.Replace(Path.GetFileNameWithoutExtension(p),@"^Juice WRLD - | - Juice WRLD \(\d+p\)$","",RegexOptions.IgnoreCase);
            songs.Add(new Cut999{Set=3,Order=1,Album="Local videos",Title=title,Path=p});
        }
        foreach(var p in Files999(PortraitFolder,"*.jpg").Take(350)){
            var n=Path.GetFileNameWithoutExtension(p);songs.Add(new Cut999{Set=4,Order=1,Album="MusicBee artist photo",Title=n,Path=p,Cover=p});
        }
        foreach(var p in Files999(Path.Combine(Home999,"4. Cover Art"),"*.png").Take(250)){
            songs.Add(new Cut999{Set=5,Order=1,Album="Local cover art",Title=Strip999(Path.GetFileNameWithoutExtension(p)),Path=p,Cover=p});
        }
        var clips=songs.Where(x=>x.Set==3).GroupBy(x=>MatchTitle35(x.Title,true)).Where(g=>g.Key.Length>0 && g.Count()==1).ToDictionary(g=>g.Key,g=>g.First().Path);
        foreach(var song in songs.Where(t=>t.Set<3)){
            song.Canonical=MatchTitle35(song.Title);
            if(song.Set==0)clips.TryGetValue(MatchTitle35(song.Title,true),out song.Video);
        }
        return songs.OrderBy(x=>x.Set).ThenBy(x=>x.Order).ThenBy(x=>x.Title,StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    private sealed class VaultWindow:Form {
        readonly KaraokeLyricsControl view;
        internal List<Cut999> tracks=new List<Cut999>();
        readonly List<Cut999> filtered=new List<Cut999>();
        sealed class SmoothList:ListBox {public SmoothList(){SetStyle(ControlStyles.OptimizedDoubleBuffer,true);}}
        readonly ListBox rows;
        readonly Label empty;
        readonly TextBox search;
        readonly Label status;
        readonly PictureBox hero,strip,nav,searchWrap,footer;
        readonly Flat34 discover,essentials,show,watch,panel,shuffleButton,albums,like,play,queue,add,back,next;
        readonly Font bold=Type34(15,1),small=Type34(13),meta=Type34(12,1),heading=Type34(20,2),micro=Type34(11,1);
        readonly Dictionary<string,Bitmap> bank=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,Task<Bitmap>> jobs=new Dictionary<string,Task<Bitmap>>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> stars=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Random rng=new Random();
        readonly Timer timer=new Timer{Interval=450};
        readonly ToolTip tips=new ToolTip();
        List<Cut999> feature=new List<Cut999>();
        int group,page,cols=6,pad=34,hover=-1,rowHot=-1,navHot=-1,screenW,headerHeight,coverSide;
        string album="",preview="",current;
        bool filling,ended,hearts;
        internal bool Loaded;
        string portrait=PortraitPath("Juice WRLD"),who="Juice WRLD";
        static readonly string[] groups={"Released","Sessions","Miscellany","Videos","Artists","Artwork"};
        int[] counts=new int[6];
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr value,string text);
        string Saved=>Path.Combine(view.settingsFolder,"vault-hearts.txt");
        PictureBox Sheet(PaintEventHandler painter){
            var c=new PictureBox{BackColor=Night34};Controls.Add(c);c.Paint+=painter;return c;
        }
        public VaultWindow(KaraokeLyricsControl owner){
            view=owner;Text="999 Vault    /    Shadow Garden";StartPosition=FormStartPosition.CenterScreen;
            DoubleBuffered=true;BackColor=Night34;ForeColor=White34;Font=Type34(14);
            MinimumSize=new Size(770,610);var r=Screen.FromControl(owner).WorkingArea;
            ClientSize=new Size(Math.Min(1180,r.Width-60),Math.Min(884,r.Height-70));
            hero=Sheet(Banner);nav=Sheet(Nav34);strip=Sheet(PaintAlbums);footer=Sheet(Footer34);searchWrap=Sheet(PaintSearch);
            discover=Act34(hero,"Discover","down",2,bold,Discover35);
            tips.SetToolTip(discover,"999 Radio, deep cuts, video matches, alternate versions and calendar");
            show=Act34(hero,"Eternity","infinity",2,bold,owner.StartEternity);
            panel=Act34(hero,"","deck",2,bold,owner.OpenInfinityHub);
            watch=Act34(hero,"Watch","screen",2,bold,owner.WatchInSync);
            essentials=Act34(hero,"999 Essentials","play",1,bold,Essentials);
            shuffleButton=Act34(hero,"Shuffle 9·9·9","shuffle",2,bold,Shuffle);
            tips.SetToolTip(panel,"Control Center");tips.SetToolTip(watch,"Watch the current MusicBee song in sync");
            tips.SetToolTip(essentials,"Preview 18 tracks from your collection");
            tips.SetToolTip(shuffleButton,"Preview nine releases, nine sessions and nine other tracks");
            nav.MouseMove+=(s,e)=>{int n=TabAt(e.X);if(n!=navHot){navHot=n;nav.Invalidate();}nav.Cursor=n<0?Cursors.Default:Cursors.Hand;};
            nav.MouseLeave+=delegate{navHot=-1;nav.Invalidate();};
            nav.MouseClick+=(s,e)=>{int n=TabAt(e.X);if(n>=0)Group(n);};
            strip.MouseMove+=(s,e)=>{int n=AlbumAt(e.Location);strip.Cursor=n>=0?Cursors.Hand:Cursors.Default;
                if(n!=hover){hover=n;strip.Invalidate();tips.SetToolTip(strip,n<0?"":group>=4?feature[n].Title:feature[n].Album);}};
            strip.MouseLeave+=delegate{hover=-1;strip.Invalidate();};
            strip.MouseClick+=(s,e)=>{
                int n=AlbumAt(e.Location);if(n<0)return;var item=feature[n];
                if(group>=4){search.Clear();rows.SelectedItem=item;PickArtist(item);return;}
                filling=true;search.Clear();filling=false;album=item.Album==album?"":item.Album;hearts=false;Filter();
            };
            back=Act34(strip,"","left",3,bold,()=>Turn(-1));next=Act34(strip,"","right",3,bold,()=>Turn(1));
            search=new TextBox{BackColor=Slate34,ForeColor=White34,Font=Type34(14),BorderStyle=BorderStyle.None,AccessibleName="Search this collection"};
            searchWrap.Controls.Add(search);
            search.HandleCreated+=delegate{SendMessage(search.Handle,0x1501,new IntPtr(1),"Search tracks or projects");};
            search.TextChanged+=delegate{Filter();searchWrap.Invalidate();};
            search.GotFocus+=delegate{searchWrap.Invalidate();};search.LostFocus+=delegate{searchWrap.Invalidate();};
            searchWrap.MouseClick+=(s,e)=>{if(e.X>searchWrap.Width-32)search.Clear();search.Focus();};
            albums=Act34(this,"All projects","down",4,small,PickAlbum);
            like=Act34(this,"Liked","heart",4,small,()=>{hearts=!hearts;Filter();});
            rows=new SmoothList{ForeColor=White34,BackColor=Night34,DrawMode=DrawMode.OwnerDrawFixed,BorderStyle=BorderStyle.None,IntegralHeight=false};
            Controls.Add(rows);rows.DrawItem+=PaintRow;
            empty=new Label{Text="Loading your collection…",TextAlign=ContentAlignment.MiddleCenter,Font=bold,ForeColor=Mist34,BackColor=Night34};
            Controls.Add(empty);empty.BringToFront();
            rows.MouseMove+=(s,e)=>{var n=rows.IndexFromPoint(e.Location);if(rowHot!=n){rowHot=n;rows.Invalidate();}rows.Cursor=group<3&&n>=0&&e.X>rows.ClientSize.Width-54?Cursors.Hand:Cursors.Default;};
            rows.MouseDown+=(s,e)=>{
                int i=rows.IndexFromPoint(e.Location);
                if(i<0||i>=filtered.Count||e.Button!=MouseButtons.Right)return;
                var chosen=filtered[i];if(chosen.Set>2)return;
                rows.SelectedIndex=i;
                var pop=new ContextMenuStrip{ShowImageMargin=false,Font=Font};
                pop.Items.Add("Compare versions",null,(a,b)=>{Mix35(5);source35=tracks.Where(t=>t.Set<3&&t.Canonical==chosen.Canonical).ToList();Filter();});
                if(chosen.Video!=null)pop.Items.Add("Open matching local video",null,(a,b)=>{
                    try{if(IsLocalSyncVideo(chosen.Video))System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(chosen.Video){UseShellExecute=true});}
                    catch{status.Text="Could not open local video.";}
                });
                pop.Items.Add("Show file path",null,(a,b)=>MessageBox.Show(this,chosen.Path,"Local file",MessageBoxButtons.OK,MessageBoxIcon.Information));
                pop.Closed+=delegate{pop.Dispose();};pop.Show(rows,e.Location);
            };
            rows.MouseLeave+=delegate{rowHot=-1;rows.Invalidate();};
            rows.MouseClick+=(s,e)=>{int i=rows.IndexFromPoint(e.Location);if(group<3&&i>=0&&i<filtered.Count&&e.X>rows.ClientSize.Width-54)Heart(filtered[i]);};
            rows.MouseDoubleClick+=(s,e)=>{if(rows.IndexFromPoint(e.Location)>=0&&e.X<rows.ClientSize.Width-54)Dispatch(false,false);};
            rows.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){Dispatch(false,false);e.Handled=e.SuppressKeyPress=true;}};
            rows.SelectedIndexChanged+=delegate{if(status!=null&&rows.SelectedItem is Cut999 s)status.Text=s.Album;if(group>=4&&rows.SelectedItem is Cut999 x)PickArtist(x);footer.Invalidate();};
            play=Act34(footer,"Play now","play",1,bold,()=>Dispatch(false,false));
            queue=Act34(footer,"Queue","add",0,bold,()=>Dispatch(true,false));
            add=Act34(footer,"Queue preview","list",0,bold,()=>Dispatch(true,true));
            tips.SetToolTip(add,"Append the visible selection of up to 40 songs");
            status=new Label{ForeColor=Mist34,BackColor=footer.BackColor,Font=small,Text="Opening your collection…",UseMnemonic=false,AutoEllipsis=true};
            footer.Controls.Add(status);
            KeyPreview=true;KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){if(search.TextLength>0)search.Clear();else Close();}
                if(e.Control&&e.KeyCode==Keys.F){search.Focus();search.SelectAll();e.SuppressKeyPress=true;}};
            Resize+=delegate{Arrange();};Arrange();
            Shown+=async delegate{
                Fetch(portrait);
                try{
                    if(!string.IsNullOrEmpty(view.settingsFolder)&&File.Exists(Saved))foreach(var file in File.ReadLines(Saved).Take(20000))stars.Add(file);
                }catch{}
                try{
                    var catalog=await Task.Run(Archive999);if(ended)return;tracks=catalog;
                    foreach(var track in tracks)counts[track.Set]++;
                    Loaded=true;Group(0);if(start35>=0)Go35(start35);
                }catch{if(!ended)status.Text="Check your local library folders.";}
            };
            timer.Tick+=delegate{
                if(view.singingFileUrl!=current){current=view.singingFileUrl;rows.Invalidate();}
            };timer.Start();
            FormClosed+=delegate{
                ended=true;reviewTicket35++;timer.Dispose();tips.Dispose();foreach(var img in bank.Values)img?.Dispose();bank.Clear();
            };
        }
        protected override void Dispose(bool disposing){
            base.Dispose(disposing);
            if(disposing){bold?.Dispose();small?.Dispose();heading?.Dispose();meta?.Dispose();micro?.Dispose();}
        }
        void Arrange(){
            if(WindowState==FormWindowState.Minimized)return;
            int w=screenW=ClientSize.Width,h=ClientSize.Height;
            pad=w<900?22:w<1180?30:38;
            int inner=w-pad*2;
            bool shortView=h<758;
            int top=headerHeight=Math.Min(316,Math.Max(172,(int)(h*.29)));
            int tabs=shortView?42:52;
            cols=Math.Min(10,Math.Max(5,inner/(shortView?132:168)));
            coverSide=Math.Min((inner-((cols-1)*18))/cols,Math.Min(182,(int)(h*.185)));
            int shelf=group==3?0:coverSide+(shortView?41:51);
            int y=top+tabs+shelf+8,bar=shortView?66:77;
            hero.SetBounds(0,0,w,top);nav.SetBounds(0,top,w,tabs);
            essentials.SetBounds(pad,top-(shortView?54:65),172,43);
            shuffleButton.SetBounds(pad+182,essentials.Top,163,43);
            discover.SetBounds(pad+355,essentials.Top,128,43);
            panel.SetBounds(w-pad-43,15,43,42);show.SetBounds(panel.Left-129,15,120,42);watch.SetBounds(show.Left-117,15,108,42);
            strip.Visible=shelf>0;strip.SetBounds(0,top+tabs,w,shelf);
            back.SetBounds(0,(shelf-46)/2,pad,36);next.SetBounds(w-pad,back.Top,pad,36);
            back.Visible=next.Visible=feature.Count>cols;
            if(page>=feature.Count)page=0;
            hover=-1;
            like.Visible=group<3;albums.Visible=group<3;
            like.SetBounds(w-pad-98,y,98,38);albums.SetBounds(like.Left-180,y,172,38);
            searchWrap.SetBounds((group<3?albums.Left-8:w-pad)-Math.Min(304,w/4),y,Math.Min(304,w/4),38);
            search.SetBounds(39,9,searchWrap.Width-71,22);
            rows.ItemHeight=shortView?39:47;
            rows.SetBounds(pad,y+50,inner,Math.Max(40,h-bar-y-50));
            empty.Bounds=rows.Bounds;
            footer.SetBounds(0,h-bar,w,bar);
            int by=(bar-42)/2;
            add.SetBounds(w-pad-178,by,178,44);queue.SetBounds(add.Left-123,by,114,44);
            play.SetBounds((group<3?queue.Left-8:w-pad)-139,by,139,44);
            status.SetBounds(pad+65,bar/2+1,play.Left-pad-83,23);
            Invalidate(true);
        }
        void FetchBatch(){foreach(var item in feature.Skip(page).Take(cols))Fetch(item.Cover);}
        async void Fetch(string path){
            if(ended||string.IsNullOrWhiteSpace(path)||bank.ContainsKey(path)||jobs.ContainsKey(path))return;
            int side=string.Equals(path,PortraitPath("Juice WRLD"),StringComparison.OrdinalIgnoreCase)?960:group>=4?560:320;
            var job=Task.Run(()=>Still999(path,side));jobs[path]=job;
            var result=await job;jobs.Remove(path);
            if(ended||IsDisposed){result?.Dispose();return;}
            if(bank.Count>=44){
                var old=bank.Keys.FirstOrDefault(x=>x!=portrait&&!feature.Skip(page).Take(cols).Any(v=>v.Cover==x)&&!filtered.Skip(Math.Max(0,rows.TopIndex)).Take(14).Any(v=>v.Cover==x));
                if(old!=null){bank[old]?.Dispose();bank.Remove(old);}
            }
            bank[path]=result;if(path==portrait)hero.Invalidate();strip.Invalidate();rows.Invalidate();footer.Invalidate();
        }
        void Picture(Graphics g,string path,RectangleF box,float corner){
            if(path!=null&&bank.TryGetValue(path,out var art)&&art!=null)Cover34(g,art,box,corner);
            else{Fetch(path);Panel34(g,box,corner,Slate34);Mark34(g,box.X+box.Width*.16f,box.Y+.32f*box.Height,box.Height*.34f,Ice34);}
        }
        void Banner(object sender,PaintEventArgs e){
            var g=e.Graphics;Prep34(g);
            float w=hero.Width,h=hero.Height;
            Color dark=Color.FromArgb(7,13,27);
            Fade34(g,hero.ClientRectangle,dark,Color.FromArgb(5,124,188));
            float span=Math.Max(w*.55f,h*1.84f),left=w-span;
            bool gallery=group>=4;
            if(bank.TryGetValue(portrait??"",out var img)&&img!=null){
                if(gallery){
                    float side=h*.9f;Cover34(g,img,new RectangleF(w*.58f-side*.4f,h*.05f,side,side),17);
                }else{
                    Cover34(g,img,new RectangleF(left,0,span,h),0,.33f);
                    Fade34(g,new RectangleF(left-2,0,span*.33f,h),Color.FromArgb(6,69,108),Color.FromArgb(0,6,69,108));
                }
            }
            using(var wash=new LinearGradientBrush(hero.ClientRectangle,dark,Color.Transparent,0f)){
                wash.InterpolationColors=new ColorBlend{
                    Positions=new[]{0f,.22f,.39f,.55f,.72f,1f},Colors=new[]{dark,Color.FromArgb(251,10,23,43),Color.FromArgb(221,9,37,68),Color.FromArgb(96,13,55,84),Color.FromArgb(0,8,21,38),Color.FromArgb(55,3,8,18)}};
                g.FillRectangle(wash,hero.ClientRectangle);
            }
            Fade34(g,new RectangleF(0,h*.6f,w,h*.4f),Color.FromArgb(0,Night34),Color.FromArgb(193,Night34),90);
            Fade34(g,new RectangleF(w*.65f,0,w*.35f,h*.37f),Color.FromArgb(77,Night34),Color.FromArgb(0,Night34),90);
            bool tight=h<237;
            float markY=tight?10:24;
            Mark34(g,pad,markY,tight?16:22,Ice34);
            using var accent=new Pen(Color.FromArgb(113,Ice34));
            g.DrawLine(accent,pad+53,markY+1,pad+53,markY+16);
            Write34(g,"S H A D O W   G A R D E N",meta,White34,pad+64,markY+(tight?-8:-5),224,31);
            float size=Math.Min(84,Math.Min(w*.075f,(essentials.Top-34-(tight?29:48))*.92f));
            if(who.Length>11)size=Math.Max(25,Math.Min(size,w*.74f/who.Length));
            using var titleFont=Type34(size,3);
            var main=who=="Juice WRLD"?"JUICE WRLD":who;
            float y=essentials.Top-34;
            Write34(g,main,titleFont,Color.White,pad-size*.074f,y-size*1.24f,w*.56f,size*1.27f);
            string caption=group>=4?(group==4?"MusicBee artist portraits":"Original cover art"):Loaded?
                (counts[0]+counts[1]+counts[2]).ToString("N0")+" tracks     /     "+counts[3]+" videos     /     "+counts[5]+" artworks":"999 Vault";
            Write34(g,caption,bold,Color.FromArgb(205,228,246),pad,y-7,w*.49f,28);
        }
        int TabAt(int x){
            int j=(int)Math.Floor((x-pad)*6d/(screenW-pad*2));return j<0||j>5?-1:j;
        }
        void Nav34(object sender,PaintEventArgs e){
            var g=e.Graphics;Prep34(g);float step=(screenW-pad*2)/6f;
            using var rule=new Pen(Color.FromArgb(39,White34));g.DrawLine(rule,pad,nav.Height-1,screenW-pad,nav.Height-1);
            for(int i=0;i<6;i++){
                float x=pad+i*step;string count=counts[i].ToString("N0");
                var color=group==i?Ice34:navHot==i?White34:Mist34;
                var label=screenW<910?small:bold;float tw=g.MeasureString(groups[i],label).Width;
                Write34(g,groups[i],label,color,x,0,step,nav.Height);
                if(tw+36<step)Write34(g,count,meta,group==i?Ice34:Mist34,x+tw+6,1,step-tw-6,nav.Height);
                if(group==i)Panel34(g,new RectangleF(x,nav.Height-3,Math.Min(step-11,tw+41),3),1,Ice34);
            }
        }
        Rectangle AlbumBox(int i){
            float stride=(screenW-pad*2-coverSide)/(float)(cols-1);
            return new Rectangle(pad+(int)Math.Round(i*stride),strip.Height-coverSide-32,coverSide,coverSide);
        }
        int AlbumAt(Point point){
            for(int j=0;j<cols&&page+j<feature.Count;j++){
                var box=AlbumBox(j);box.Height+=23;if(box.Contains(point))return page+j;
            }return -1;
        }
        void Turn(int d){
            int pages=(feature.Count+cols-1)/cols;if(pages==0)return;
            page=((page/cols+d+pages)%pages)*cols;hover=-1;FetchBatch();strip.Invalidate();
        }
        void PaintAlbums(object sender,PaintEventArgs e){
            var g=e.Graphics;Prep34(g);
            for(int j=0;j<cols&&page+j<feature.Count;j++){
                var item=feature[page+j];var box=AlbumBox(j);bool hot=hover==page+j,active=group<3?album==item.Album:portrait==item.Cover;
                if(hot)box.Y-=3;
                if(hot||active)Panel34(g,new RectangleF(box.X-3,box.Y-3,box.Width+6,box.Height+6),15,Color.FromArgb(59,Ice34),Ice34);
                Picture(g,item.Cover,box,11);
                if(hot||active){
                    using var dot=new SolidBrush(Ice34);g.FillEllipse(dot,box.Right-36,box.Bottom-36,27,27);
                    Icon34(g,active?"check":"right",box.Right-22.5f,box.Bottom-22.5f,16,Ink34);
                }
                Write34(g,group>=4?item.Title:item.Album,meta,hot||active?Ice34:White34,box.Left-1,strip.Height-28,box.Width+8,26);
            }
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);if(searchWrap==null)return;
            var g=e.Graphics;Prep34(g);
            string section=preview.Length>0?preview:album!=""?album:hearts?"Liked tracks":new[]{"Tracks","Session tracks","Other recordings","Video library","Artist gallery","Artwork"}[group];
            Write34(g,section+"   ·   "+filtered.Count.ToString("N0"),heading,White34,pad-1,searchWrap.Top,searchWrap.Left-pad-14,38);
        }
        void PaintSearch(object sender,PaintEventArgs e){
            var g=e.Graphics;Prep34(g);
            Panel34(g,new RectangleF(1,1,searchWrap.Width-3,searchWrap.Height-3),10,Slate34,search.Focused?Ice34:Color.FromArgb(38,White34));
            Icon34(g,"search",20,19,18,Mist34);if(search.TextLength>0)Icon34(g,"close",searchWrap.Width-16,19,16,Mist34);
        }
        void PaintRow(object sender,DrawItemEventArgs e){
            if(e.Index<0||e.Index>=filtered.Count)return;
            var item=filtered[e.Index];var g=e.Graphics;Prep34(g);
            int w=e.Bounds.Width,h=e.Bounds.Height,y=e.Bounds.Y;
            bool selected=(e.State&DrawItemState.Selected)!=0,playing=string.Equals(view.singingFileUrl,item.Path,StringComparison.OrdinalIgnoreCase);
            using var fill=new SolidBrush(Night34);g.FillRectangle(fill,e.Bounds);
            if(selected||rowHot==e.Index)Panel34(g,new RectangleF(0,y+1,w-1,h-2),9,selected?Color.FromArgb(23,46,65):Slate34);
            if(playing)Icon34(g,"sound",28,y+h/2,19,Ice34);
            else Write34(g,(e.Index+1).ToString("00"),small,selected?Ice34:Mist34,4,y,47,h,1);
            int side=h-12;
            Picture(g,item.Cover,new RectangleF(58,y+6,side,side),5);
            float head=58+side+14;float split=w*.515f;
            Write34(g,item.Title,bold,playing?Ice34:White34,head,y,split-head-(item.Video!=null?34:9),h);
            if(item.Video!=null)Icon34(g,"screen",split-19,y+h*.5f,17,Ice34);
            Write34(g,item.Album,small,selected?White34:Mist34,split,y,w*.298f,h);
            Write34(g,groups[item.Set],small,Mist34,w*.826f,y,w*.174f-55,h);
            if(item.Set<3){bool loved=stars.Contains(item.Path);Icon34(g,loved?"loved":"heart",w-28,y+h/2,19,loved?Ice34:Mist34);}
        }
        void Footer34(object sender,PaintEventArgs e){
            if(rows==null)return;
            var g=e.Graphics;Prep34(g);
            using var p=new Pen(Color.FromArgb(44,White34));g.DrawLine(p,0,0,footer.Width,0);
            var x=rows.SelectedItem as Cut999;
            int s=Math.Min(51,footer.Height-18);
            Picture(g,x?.Cover,new RectangleF(pad,(footer.Height-s)/2,s,s),8);
            Write34(g,x?.Title??"999 Vault",bold,White34,pad+63,footer.Height/2-22,Math.Max(10,play.Left-pad-77),24);
        }
        void PickArtist(Cut999 x){who=x.Title;portrait=x.Cover;Fetch(x.Cover);hero.Invalidate();strip.Invalidate();}
        void PickAlbum(){
            var menu=new ContextMenuStrip{ShowImageMargin=false,Font=Font};
            void Add(string name){
                var item=menu.Items.Add(name==""?"All projects":name.Replace("&","&&"));
                item.Click+=delegate{album=name;Filter();};
            }
            Add("");foreach(var p in (source35??tracks.Where(t=>t.Set==group).ToList()).Select(t=>t.Album).Distinct())Add(p);
            menu.Closed+=delegate{menu.Dispose();};menu.Show(albums,new Point(0,albums.Height));
        }
        int start35=-1;
        internal void Go35(int index){
            if(!Loaded){start35=index;return;}
            Group(0);
            var found=tracks.FirstOrDefault(t=>t.Set==0&&t.Order==Records35[index]);
            if(found!=null){album=found.Album;Filter();}
            else{search.Text=Names35[index];}
        }
        void Group(int j){
            if(!Loaded)return;
            stream35=0;source35=null;reviewTicket35++;group=j;filling=true;page=0;search.Clear();hearts=false;album="";preview="";hover=-1;
            var pins=new[]{12,7,11,14,22,4};
            var items=tracks.Where(t=>t.Set==group);
            feature=j>=4?items.ToList():j==3?new List<Cut999>():items.Where(t=>t.Cover!=null).GroupBy(x=>x.Album).Select(g=>g.First())
                .OrderBy(x=>group==0&&pins.Contains(x.Order)?Array.IndexOf(pins,x.Order):x.Order+10).ToList();
            if(j<4){who="Juice WRLD";portrait=PortraitPath(who);Fetch(portrait);}
            play.Text=j==5?"Artwork":j==4?"Portrait":j==3?"Open video":"Play now";
            play.Glyph=j>=4?"album":"play";queue.Visible=add.Visible=j<3;
            Arrange();FetchBatch();filling=false;Filter();hero.Invalidate();nav.Invalidate();
        }
        void Heart(Cut999 t){
            if(t.Set>2)return;
            bool save=stars.Add(t.Path);if(!save)stars.Remove(t.Path);
            try{
                if(string.IsNullOrWhiteSpace(view.settingsFolder))throw new IOException();
                SingingTools.WriteAtomic(Saved,string.Join(Environment.NewLine,stars));
                if(stream35==3){source35=tracks.Where(x=>x.Set<3&&stars.Contains(x.Path)).ToList();Filter();}else if(hearts)Filter();rows.Invalidate();
                status.Text=save?"Saved in Liked":"Removed from Liked";
            }catch{if(save)stars.Remove(t.Path);else stars.Add(t.Path);status.Text="Could not update Liked.";}
        }
        void Filter(){
            if(filling||ended)return;
            if(stream35==0)preview="";string q=search.Text.Trim();
            if(source35!=null){
                Fill(source35.Where(t=>(album.Length==0||t.Album==album)&&(!hearts||stars.Contains(t.Path))&&(t.Title+" "+t.Album).IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0));
                return;
            }
            var matches=tracks.Where(t=>t.Set==group&&(album.Length==0||t.Album==album)&&(!hearts||stars.Contains(t.Path))&&(t.Title+" "+t.Album).IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0);
            Fill(matches);
        }
        void Fill(IEnumerable<Cut999> input){
            rowHot=-1;
            var list=input.ToList();
            rows.BeginUpdate();rows.Items.Clear();filtered.Clear();filtered.AddRange(list);
            rows.Items.AddRange(filtered.ToArray());rows.EndUpdate();
            rows.Visible=rows.Items.Count!=0;empty.Visible=rows.Items.Count==0;
            empty.Text=hearts&&search.TextLength==0?"No likes here yet. Tap a heart beside a track to save it.":search.TextLength>0?"No matches. Try another search or clear the filter.":"No files found in this collection.";
            if(rows.Items.Count>0)rows.SelectedIndex=0;
            add.Enabled=filtered.Count>0&&filtered.Count<=40&&group<3;
            play.Enabled=queue.Enabled=filtered.Count>0;
            like.Active=hearts;like.Glyph=hearts?"loved":"heart";like.Invalidate();
            albums.Text=album==""?"All projects":album;albums.Invalidate();
            status.Text=filtered.Count==0?"No matches in "+groups[group]:preview.Length>0?preview+"   ·   "+filtered.Count+" tracks":filtered[0].Album;
            if(filtered.Count>0)Fetch(filtered[0].Cover);
            footer.Invalidate();strip.Invalidate();Invalidate();
        }
        int stream35;
        List<Cut999> source35;
        readonly HashSet<string> recent35=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Discover35(){
            if(!Loaded)return;
            var menu=new ContextMenuStrip{ShowImageMargin=false,Font=Font};
            void Pick(string text,Action f){menu.Items.Add(text,null,(s,e)=>f());}
            Pick("999 Radio    ·    27 fresh picks",()=>Mix35(1));
            Pick("Deep cuts    ·    least played",()=>Mix35(2));
            Pick("All liked tracks",()=>Mix35(3));
            Pick("Tracks with local videos",()=>Mix35(4));
            Pick("Compare takes and editions",()=>Mix35(5));
            Pick("Five albums    ·    in release order",()=>Mix35(6));
            Pick("Review identical files…",Duplicate35);
            menu.Items.Add(new ToolStripSeparator());
            Pick("3D bedroom",()=>view.Forever35(1));
            Pick("Album worlds",()=>view.Forever35(3));
            Pick("Listening calendar",view.Calendar35);
            Pick("Saved lyric lines",()=>{view.OpenPersonalStudio();view.personalWindow?.Favourites35();});
            menu.Closed+=delegate{menu.Dispose();};menu.Show(discover,new Point(0,discover.Height));
        }
        void Mix35(int index){
            if(!Loaded)return;Group(0);view.LoadPersonal();stream35=index;
            var pool=tracks.Where(x=>x.Set<3&&!string.IsNullOrEmpty(x.Canonical));
            string name="";
            if(index<=2){
                var history=(view.personal?.Listening??new List<PersonalItem>()).Where(x=>!string.IsNullOrEmpty(x.File))
                    .GroupBy(x=>x.File,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.Sum(t=>t.Plays),StringComparer.OrdinalIgnoreCase);
                int Plays(Cut999 x)=>history.TryGetValue(x.Path,out var n)?n:0;
                var available=pool.Where(t=>!string.Equals(t.Path,view.singingFileUrl,StringComparison.OrdinalIgnoreCase)).ToList();
                if(available.Where(t=>!recent35.Contains(t.Canonical)).Select(t=>t.Canonical).Distinct().Take(27).Count()<27)recent35.Clear();
                var groups=available.Where(t=>!recent35.Contains(t.Canonical)).GroupBy(t=>t.Canonical).ToList();
                var picks=groups.Select(g=>g.OrderBy(x=>index==2?Plays(x):stars.Contains(x.Path)?-1:0).ThenBy(x=>rng.Next()).First()).ToList();
                double Weight(Cut999 x)=>(stars.Contains(x.Path)?6:1)+Math.Min(3,Plays(x)*.55)+(x.Set==0?2:0);
                if(index==1)picks=picks.OrderBy(t=>-Math.Log(1-rng.NextDouble())/Weight(t)).Take(27).ToList();
                else picks=picks.OrderBy(Plays).ThenBy(t=>rng.Next()).Take(27).ToList();
                foreach(var item in picks)recent35.Add(item.Canonical);
                pool=picks;name=index==1?"999 Radio":history.Count>0?"Deep cuts":"Discovery shuffle";
            }else if(index==3){
                name="All liked";pool=pool.Where(t=>stars.Contains(t.Path));
            }else if(index==4){
                name="With video";pool=pool.Where(t=>t.Video!=null);
            }else if(index==5){
                name="Versions";pool=pool.GroupBy(t=>t.Canonical).Where(g=>g.Count()>1).OrderBy(g=>g.Key).SelectMany(g=>g.OrderBy(x=>x.Set).ThenBy(x=>x.Title));
            }else if(index==6){
                name="Album timeline";pool=pool.Where(t=>t.Set==0&&Array.IndexOf(Records35,t.Order)>=0).OrderBy(x=>Array.IndexOf(Records35,x.Order));
            }
            preview=name;source35=pool.ToList();Filter();
        }
        // Compare only same-size candidates and keep the original files untouched.
        bool reviewing35;
        async void Duplicate35(){
            if(reviewing35||!Loaded)return;
            Group(0);reviewing35=true;status.Text="Checking equal-size files…";
            int request=++reviewTicket35;
            var items=tracks.Where(t=>t.Set<3).ToList();
            try{
                var result=await Task.Run(()=>{
                    long Length(Cut999 x){try{return new FileInfo(x.Path).Length;}catch{return -1;}}
                    var same=new List<Cut999>();
                    using var sha=System.Security.Cryptography.SHA256.Create();
                    foreach(var match in items.GroupBy(Length).Where(g=>g.Key>0&&g.Count()>1)){
                        var map=new Dictionary<string,List<Cut999>>();
                        foreach(var x in match){
                            if(request!=reviewTicket35)return same;
                            try{
                                using var f=File.Open(x.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
                                var hash=Convert.ToBase64String(sha.ComputeHash(f));
                                if(!map.ContainsKey(hash))map[hash]=new List<Cut999>();map[hash].Add(x);
                            }catch{}
                        }
                        foreach(var group in map.Values.Where(g=>g.Count>1))same.AddRange(group);
                    }return same;
                });
                if(ended||reviewTicket35!=request)return;
                stream35=7;preview="Identical files";source35=result;Filter();
                if(result.Count==0)empty.Text="No identical files found among the readable tracks.";
            }catch{if(!ended)status.Text="Could not finish reviewing the files.";}
            finally{reviewing35=false;}
        }
        volatile int reviewTicket35;
        void Essentials(){
            if(!Loaded)return;Group(0);
            var titles=new[]{"Armed And Dangerous","Fast","Feeling","Hear Me Calling","Lean Wit' Me","All Girls Are The Same","Lucid Dreams","Used To","Empty","Robbery","Already Dead","Sometimes","Burn","Wishing Well","Righteous","Legends","734","Empty Out Your Pockets"};
            var set=titles.Select(name=>tracks.FirstOrDefault(c=>c.Set==0&&string.Equals(name,c.Title,StringComparison.OrdinalIgnoreCase))).Where(c=>c!=null);
            preview="999 Essentials";Fill(set);
        }
        void Shuffle(){
            if(!Loaded)return;Group(0);
            var mix=Enumerable.Range(0,3).SelectMany(s=>tracks.Where(t=>t.Set==s).OrderBy(t=>rng.Next()).Take(9)).OrderBy(t=>rng.Next());
            preview="Shuffle 9·9·9";Fill(mix);
        }
        void Dispatch(bool append,bool all){
            if(!(rows.SelectedItem is Cut999 x))return;
            try{
                if(x.Set>=4){
                    PickArtist(x);var pic=Still999(x.Cover,760);if(pic==null)return;
                    var w=Desk32(x.Title,680,680);w.BackgroundImage=pic;w.BackgroundImageLayout=ImageLayout.Zoom;w.FormBorderStyle=FormBorderStyle.Sizable;w.MaximizeBox=true;
                    w.FormClosed+=delegate{pic.Dispose();};w.Show(this);return;
                }
                if(x.Set==3){
                    if(IsLocalSyncVideo(x.Path))System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(x.Path){UseShellExecute=true});
                    return;
                }
                var api=view.api;var pointer=append?api.NowPlayingList_QueueLast:api.NowPlayingList_PlayNow;
                if(pointer==IntPtr.Zero){status.Text="MusicBee playback callback unavailable.";return;}
                var action=HostApiDelegates.Get<LibraryAction>(pointer);
                int count=0;var requested=all?filtered.Take(40).ToArray():new[]{x};
                foreach(var song in requested){
                    if(song.Set>=3||!IsLocalSyncPath(song.Path)||!File.Exists(song.Path)||!action(song.Path))break;count++;
                }
                status.Text=append?count+" of "+requested.Length+" appended to Now Playing.":count==1?"Now playing    /    "+x.Title:"Playback unavailable for this file.";
            }catch{status.Text="Check the file, device and playback settings.";}
        }
    }
 }
}



