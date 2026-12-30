using System;
using System.IO;
using System.Drawing;
using System.Drawing.Text;
using System.Reflection;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Collections.Generic;
namespace MusicBeePlugin;
public partial class Plugin {
public sealed partial class KaraokeLyricsControl {
    private InfinityWindow cinema;
    private Form center,duet;
    private int detail=1,limit=60;
    private bool tune=true,loaded32;
    private int[] slots=Enumerable.Range(0,12).ToArray();
    private PrivateFontCollection fontPack;
    private FontFamily packFamily;
    private string fontFile="";
    private void StopInfinity(){
        cinema?.Close();center?.Close();duet?.Close();Close33();packFamily?.Dispose();packFamily=null;fontPack?.Dispose();fontPack=null;
    }
    private void BackupDisplay(bool restore){
        if(string.IsNullOrEmpty(settingsFolder))return;
        try{
            string file=Path.Combine(settingsFolder,"v4-display.ini"),bak=file+".last-good";
            bool Good(string p)=>File.Exists(p)&&new FileInfo(p).Length<65536 && File.ReadAllText(p).StartsWith("signatureStyle=")&&File.ReadAllText(p).Contains("vocalparts=");
            if(restore){if(!Good(file)&&Good(bak))File.Copy(bak,file,true);}
            else if(Good(file))File.Copy(file,bak,true);
        }catch{}
    }
    private void Read32(){
        if(loaded32 || string.IsNullOrEmpty(settingsFolder))return;
        loaded32=true;Read33();
        try{
            var a=File.ReadAllLines(Path.Combine(settingsFolder,"infinity.ini"));
            int[] order=a[0].Split(',').Select(int.Parse).ToArray();
            if(order.OrderBy(i=>i).SequenceEqual(slots))slots=order;
            if(int.TryParse(a[1],out int q)&&q>=0&&q<=2)detail=q;
            if(int.TryParse(a[2],out int hz)&&(hz==30||hz==60||hz==90||hz==120||hz==144))limit=hz;
            tune=a[3]!="False";
            if(a.Length>4 && a[4].Length>3 && a[4][1]==':' && File.Exists(a[4]))ChoosePack(a[4]);
        }catch{}
    }
    private void Save32(){
        try{if(!string.IsNullOrEmpty(settingsFolder))SingingTools.WriteAtomic(Path.Combine(settingsFolder,"infinity.ini"),string.Join("\n",string.Join(",",slots),detail,limit,tune,fontFile));}catch{}
    }
    private void ChoosePack(string path){
        var bag=new PrivateFontCollection();FontFamily family=null;
        try{
            if(path!=""){
                if(path.Length<4||path[1]!=':'||new FileInfo(path).Length>32000000)throw new ArgumentException();
                bag.AddFontFile(path);
                family=bag.Families.First(f=>f.IsStyleAvailable(FontStyle.Regular));
            }
            packFamily?.Dispose();fontPack?.Dispose();fontPack=bag;packFamily=family;fontFile=path;
            ResetFlowChoreography();Invalidate();
        }catch{bag.Dispose();Flash("Choose a TrueType family with a regular face.");}
    }
    private static byte[] Bundle(string name){
        using var s=typeof(Plugin).Assembly.GetManifestResourceStream("ShadowGarden."+name);
        using var buf=new MemoryStream();s.CopyTo(buf);return buf.ToArray();
    }
    private string SleeveUrl(int size){
        try{
            using var image=new Bitmap(size,size);
            using(var g=Graphics.FromImage(image)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.DrawImage(EclipseCover,0,0,size,size);}
            using var buffer=new MemoryStream();image.Save(buffer,System.Drawing.Imaging.ImageFormat.Jpeg);
            return "data:image/jpeg;base64,"+Convert.ToBase64String(buffer.ToArray());
        }catch{return "";}
    }
    private void OpenInfinity(bool concert){
        if(controlStopped||IsDisposed)return;Read32();eternal=false;
        if(cinema==null||cinema.IsDisposed){
            cinema=new InfinityWindow(this,concert);cinema.Show();
        }else {cinema.view35=0;cinema.stage=concert;cinema.WindowState=FormWindowState.Normal;cinema.Activate();}
    }
    private sealed class InfinityWindow:Form{
        internal bool stage;
        internal int view35;
        Task<string[]> photos35;
        bool sent35;
        string lastAlbum35;int era35;
        readonly KaraokeLyricsControl owner;
        object core;
        Timer clock=new Timer{Interval=64};
        bool busy,full;
        Rectangle old;
        FormWindowState state;
        string lastKey;
        Bitmap art;
        int noPage;
        public InfinityWindow(KaraokeLyricsControl player,bool concert){
            owner=player;stage=concert;Text="Shadow Garden   /   999 Forever      R  Bedroom     N  Night Drive     A  Albums     C  Stage     F11  Fullscreen";
            ClientSize=new Size(1100,650);MinimumSize=new Size(500,330);BackColor=Color.Black;StartPosition=FormStartPosition.CenterScreen;
            Shown+=StartBrowser;clock.Tick+=Step;FormClosed+=delegate{clock.Dispose();core=null;if(player.cinema==this){player.cinema=null;player.calibrating=false;player.benchmark33=0;player.full33=false;if(!player.audioReactive)player.ResetBass();}};
        }
        void Fallback(){
            if(IsDisposed||owner.controlStopped)return;Close();owner.OpenGpuStage();owner.Flash("WebGL unavailable • Classic cinema opened");
        }

            private static void Set(object target, string name, object value) =>
                target.GetType().GetProperty(name).SetValue(target, value, null);

            private async void StartBrowser(object sender, EventArgs args)
            {
                try
                {
                    var dir = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "ShadowGardenVideo");
                    var sdk = Assembly.LoadFrom(Path.Combine(dir, "Microsoft.Web.WebView2.Core.dll"));
                    var forms = Assembly.LoadFrom(Path.Combine(dir, "Microsoft.Web.WebView2.WinForms.dll"));
                    var companion = Assembly.LoadFrom(Path.Combine(dir, "ShadowGardenVideo.dll"));
                    var envType = sdk.GetType("Microsoft.Web.WebView2.Core.CoreWebView2Environment", true);
                    var browserType = forms.GetType("Microsoft.Web.WebView2.WinForms.WebView2", true);
                    Control browser;
                    // .NET Framework can report a null requesting assembly during reflection calls.
                    int uiThread = Environment.CurrentManagedThreadId;
                    ResolveEventHandler bind = (s, e) => e.Name == sdk.FullName &&
                        Environment.CurrentManagedThreadId == uiThread ? sdk : null;
                    AppDomain.CurrentDomain.AssemblyResolve += bind;
                    try
                    {
                        var host = companion.GetType("ShadowGarden.Video.VideoHost", true);
                        host.GetMethod("ConfigureLoader", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
                        browser = (Control)Activator.CreateInstance(browserType);
                    }
                    finally { AppDomain.CurrentDomain.AssemblyResolve -= bind; }
                    browser.Dock = DockStyle.Fill;
                    browser.TabStop = false;
                    Set(browser, "AllowExternalDrop", false);
                    Set(browser, "DefaultBackgroundColor", Color.Black);
                    Controls.Add(browser);
                    browser.BringToFront();
                    var storage = string.IsNullOrWhiteSpace(owner.settingsFolder)
                        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShadowGarden")
                        : owner.settingsFolder;
                    var create = (Task)envType.GetMethod("CreateAsync").Invoke(null, new object[] { null, Path.Combine(storage, "video-browser"), null });
                    await create;
                    if (IsDisposed || owner.controlStopped) return;
                    var environment = create.GetType().GetProperty("Result").GetValue(create, null);
                    await (Task)browserType.GetMethod("EnsureCoreWebView2Async", new[] { envType }).Invoke(browser, new[] { environment });
                    if (IsDisposed || owner.controlStopped) return;
                    core = browserType.GetProperty("CoreWebView2").GetValue(browser, null);
                    Set(core, "IsMuted", true);
                    var coreType = core.GetType();
                    var settings = coreType.GetProperty("Settings").GetValue(core, null);

                    Set(settings,"AreDevToolsEnabled",false);Set(settings,"AreDefaultContextMenusEnabled",false);
                    Set(settings,"AreHostObjectsAllowed",false);Set(settings,"IsWebMessageEnabled",false);
                    string html=System.Text.Encoding.UTF8.GetString(Bundle("Infinity.html")).Replace("/*FOREVER*/",System.Text.Encoding.UTF8.GetString(Bundle("Forever.js"))).Replace("/*ETERNITY*/",System.Text.Encoding.UTF8.GetString(Bundle("Eternity.js"))).Replace("/*THREE*/",System.Text.Encoding.UTF8.GetString(Bundle("three.min.js")));
                    coreType.GetMethod("NavigateToString").Invoke(core,new object[]{html});clock.Start();
                }catch{Fallback();}
            }
        internal void MoveScreen(){
            var screens=Screen.AllScreens;int i=Array.FindIndex(screens,x=>x.DeviceName==Screen.FromControl(this).DeviceName);
            if(screens.Length<2){owner.Flash("Connect a second screen to move the show.");return;}
            var dest=screens[(i+1)%screens.Length];WindowState=FormWindowState.Normal;
            Bounds=full?dest.Bounds:dest.WorkingArea;
        }
        private async void Step(object sender,EventArgs e){
            if(busy||IsDisposed||core==null||WindowState==FormWindowState.Minimized)return;
            busy=true;
            try{
                var p=owner;int ms=p.AudioPosition(),d=p.AudioDuration(),pos=p.ReadPosition();
                var doc=p.document;int i=doc?.IsSynced==true&&!p.memoryMode?p.FindActiveLine(pos):-1;
                string line="",next="";double progress=0;int word=-1,wordEnd=0;
                if(i>=0&&i<doc.Lines.Count){
                    var l=doc.Lines[i];
                    if(pos>=l.StartMs&&pos<l.EndMs&&SignatureLayout.IsSeekable(doc,l)){
                        line=l.Text??"";progress=Math.Min(1,(double)(pos-l.StartMs)/Math.Max(1,l.EndMs-l.StartMs));
                    }
                    if(line.Length>0 && l.Words?.Count>0){
                        int cursor=0;
                        foreach(var token in l.Words){
                            string tokenText=token.Text?.Trim();if(string.IsNullOrEmpty(tokenText))continue;
                            int start=line.IndexOf(tokenText,cursor,StringComparison.OrdinalIgnoreCase);if(start<0)break;
                            cursor=start+tokenText.Length;
                            if(pos<token.StartMs){progress=(double)start/line.Length;break;}
                            if(pos<token.EndMs){word=start;wordEnd=cursor;progress=(start+tokenText.Length*(double)(pos-token.StartMs)/Math.Max(1,token.EndMs-token.StartMs))/line.Length;break;}
                        }
                    }
                    if(i+1<doc.Lines.Count&&SignatureLayout.IsSeekable(doc,doc.Lines[i+1]))next=doc.Lines[i+1].Text;
                }
                var opt=p.LiveStyle;string act=Artist999(p.artist,p.singingFileUrl);int world=opt.Kind(act);
                string key=p.trackIdentity+"|"+p.title+"|"+p.artist+"|"+act;
                bool send=key!=lastKey||art!=p.albumArtwork;
                var settings=p.vision;
                string sub="";
                var alt=p.parallelLyrics?.Translation;
                if(settings.Subtitles&&line.Length>0&&alt!=null&&i>=0)sub=ParallelLyrics.AlignedText(alt,doc,i)??"";
                string phase=p.DirectorPhase(ms,d,i);
                if(line==""&&doc?.IsSynced==true&&i>=0&&i+1<doc.Lines.Count&&pos>doc.Lines[i].EndMs&&doc.Lines[i+1].StartMs-doc.Lines[i].EndMs>5300)phase="INSTRUMENTAL";
                if(phase=="VERSE"&&p.bassPass?.Envelope!=null)phase=p.Breakdown33(ms,phase);
                int venue=settings.Place;
                if(p.eternal&&venue==0)venue=1+(int)((uint)key.GetHashCode()%8);
                bool onStage=stage;
                if(p.eternal&&ms>6000&&d>15000&&ms<d-6200)onStage=phase!="QUIET"&&phase!="BRIDGE"&&phase!="INTRO"&&phase!="INSTRUMENTAL";
                if(p.eternal&&phase=="AMBIENT"&&d>30000)onStage=ms%48000<35000;
                if(p.eternal&&ms<5400)onStage=false;
                if(view35>0 && photos35==null)photos35=Task.Run(Jackets35);
                var jackets=!sent35&&photos35?.Status==TaskStatus.RanToCompletion?photos35.Result:null;
                if(lastAlbum35!=p.albumName||key!=lastKey){
                    lastAlbum35=p.albumName;era35=act=="Juice WRLD"?Album35(lastAlbum35,p.singingFileUrl):-1;
                }
                var packet=new {ms,d,key,act,view35,jackets,era=era35,trails=settings.Trails35,portrait=key!=lastKey?Portrait999(act):"",album=p.albumName??"",stage=onStage,world,venue,eternal=p.eternal,sub,ink=settings.Ink,dual=settings.Duet,light=settings.Light,
                    graph=settings.Graph,bench=p.benchmark33,low=settings.Low,speed=settings.Speed/100.0,scale=settings.Size/100.0,bounce=settings.Bounce/100.0,
                    flashes=settings.Storm,mural=settings.Mural,oled=settings.Oled,lights=settings.Intensity/100.0,name=WorldNames[world],tint="#"+(opt.Accent(world,p.skyAccent).ToArgb()&0xffffff).ToString("X6"),
                    title=p.title??"",artist=p.artist??"",img=send?p.SleeveUrl(512):"",still=p.safeMode||p.reduceMotion,playing=p.IsPlaybackActive(),
                    level=p.DirectorPulse(ms),cap=p.calibrating?144:p.limit,quality=p.detail,auto=p.tune&&!p.calibrating,phase,time=StudioTools.Clock(ms),line,next,progress,word,wordEnd};
                string js="typeof sync==='function'?sync("+new JavaScriptSerializer().Serialize(packet)+"):'wait'";
                var task=(Task<string>)core.GetType().GetMethod("ExecuteScriptAsync").Invoke(core,new object[]{js});
                string reply=(await task)?.Trim('"');if(IsDisposed)return;
                if(reply=="wait"||reply=="null"||reply==null){if(++noPage>120)Fallback();return;}
                lastKey=key;art=p.albumArtwork;noPage=0;if(jackets!=null)sent35=true;
                if(reply.StartsWith("fps:")||reply.StartsWith("score:"))p.Stats33(reply);
                if(p.full33&&reply!="failed"){p.full33=false;if(!full)reply="F11";}
                if(reply=="KeyC"||reply=="KeyV"||reply=="KeyE"||reply=="KeyB")view35=0;
                if(reply.Length==6&&reply.StartsWith("Album")&&reply[5]>='0'&&reply[5]<='4'){p.Browse35(reply[5]-'0');return;}
                switch(reply){
                    case "KeyR":case "KeyN":case "KeyA":case "KeyZ":
                        p.eternal=false;stage=false;view35=reply=="KeyR"?1:reply=="KeyN"?2:reply=="KeyA"?3:0;break;
                    case "failed":Fallback();break;
                    case "KeyC":p.eternal=false;stage=!onStage;break;
                    case "Digit9":p.OpenVault();break;
                    case "KeyE":p.eternal=!p.eternal;stage=true;break;
                    case "KeyD":p.Design33();break;
                    case "KeyB":p.Benchmark33();break;
                    case "KeyM":MoveScreen();break;
                    case "KeyV":p.NextVenue();stage=true;break;
                    case "Lighter":if(p.tune&&p.detail>0)p.detail--;break;
                    case "Escape":if(!full){Close();break;}goto case "F11";
                    case "F11":
                        if(!full){state=WindowState;old=state==FormWindowState.Normal?Bounds:RestoreBounds;var screen=Screen.FromControl(this);WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;Bounds=screen.Bounds;}
                        else {FormBorderStyle=FormBorderStyle.Sizable;Bounds=old;WindowState=state;}full=!full;break;
                    case "Space":p.PlaybackAction("play");break;
                    case "ArrowRight":p.PlaybackAction("next");break;
                    case "ArrowLeft":p.PlaybackAction("previous");break;
                }
            }catch{Fallback();}finally{busy=false;}
        }
    }

    private static Button Key32(Form f,string name,int x,int y,int w,int h,Action act){
        var b=new Glass33{Text=name,Bounds=new Rectangle(x,y,w,h),BackColor=Color.FromArgb(45,34,66),ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderColor=Color.FromArgb(91,70,123);b.FlatAppearance.MouseOverBackColor=Color.FromArgb(87,57,136);
        b.Click+=delegate{act();};f.Controls.Add(b);return b;
    }
    private static Form Desk32(string name,int w,int h){
        return new Form{Text="Shadow Garden    /    "+name,Font=new Font("Segoe UI",10),StartPosition=FormStartPosition.CenterScreen,
            BackColor=Color.FromArgb(17,12,30),ForeColor=Color.White,ClientSize=new Size(w,h),MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog};
    }
    private static Label Label32(Form f,string name,int x,int y,int w,int h){
        var l=new Label{UseMnemonic=false,Text=name,Bounds=new Rectangle(x,y,w,h),BackColor=Color.Transparent,ForeColor=Color.Lavender,TextAlign=ContentAlignment.MiddleLeft};f.Controls.Add(l);return l;
    }
    private static string Graphics32(){
        try{
            var cat=new PerformanceCounterCategory("GPU Engine");
            var names=cat.GetInstanceNames().Where(s=>s.EndsWith("engtype_3D")).Take(64);
            var counters=new List<PerformanceCounter>();
            try{
                foreach(string name in names){
                    try{var c=new PerformanceCounter("GPU Engine","Utilization Percentage",name,true);counters.Add(c);c.NextValue();}catch{}
                }
                if(counters.Count==0)return "GPU unavailable";
                System.Threading.Thread.Sleep(600);
                double sum=0;foreach(var c in counters)try{sum+=c.NextValue();}catch{}
                return "3D load ≈ "+Math.Min(100,Math.Round(sum))+"%";
            }finally{foreach(var c in counters)c.Dispose();}
        }catch{return "GPU unavailable";}
    }
    private void OpenInfinityHub(){
        if(center!=null&&!center.IsDisposed){center.Activate();return;}
        Read32();var f=center=Desk32("Control Center",872,738);
        f.BackColor=vision.Oled?Color.Black:Night34;
        f.AutoScroll=true;
        f.ClientSize=new Size(Math.Min(872,Math.Max(640,Screen.FromControl(this).WorkingArea.Width-46)),Math.Min(738,Screen.FromControl(this).WorkingArea.Height-57));
        var banner=new PictureBox{Bounds=new Rectangle(0,0,872,201),BackColor=Night34};
        f.Controls.Add(banner);
        var hero=Type34(49,3);var cap=Type34(12,1);var face34=Type34(15,1);var sub=Type34(14);
        Bitmap sleeve=null;
        async void Jacket(){
            var art=await Task.Run(()=>Still999(Path.Combine(Home999,"4. Cover Art",Buckets999[0],"12. Legends Never Die","Legends Never Die.png"),400));
            if(f.IsDisposed||banner.IsDisposed){art?.Dispose();return;}
            sleeve=art;banner.Tag="ready";banner.Invalidate();
        }
        if(albumArtwork==null)Jacket();else banner.Tag="ready";
        banner.Paint+=(s,e)=>{
            var g=e.Graphics;Prep34(g);
            Fade34(g,banner.ClientRectangle,Color.FromArgb(9,18,35),Color.FromArgb(29,67,102));
            using(var ellipse=new System.Drawing.Drawing2D.GraphicsPath()){
                ellipse.AddEllipse(235,-270,920,740);
                using var glow=new System.Drawing.Drawing2D.PathGradientBrush(ellipse){CenterColor=Color.FromArgb(147,37,194,249),SurroundColors=new[]{Color.FromArgb(0,18,25,50)}};
                g.FillPath(glow,ellipse);
            }
            using var ring=new Pen(Color.FromArgb(30,Ice34));
            for(int i=0;i<7;i++)g.DrawEllipse(ring,446-33*i,-94-31*i,520+66*i,374+62*i);
            // Jacket and the exposed portion of the vinyl.
            var vinyl=new RectangleF(604,12,184,184);
            using var baseInk=new System.Drawing.Drawing2D.LinearGradientBrush(vinyl,Color.FromArgb(5,9,21),Color.FromArgb(65,69,89),37f);
            baseInk.InterpolationColors=new System.Drawing.Drawing2D.ColorBlend{
                Colors=new[]{Night34,Color.FromArgb(42,56,83),Color.Black,Night34,Color.FromArgb(56,60,80),Color.Black},
                Positions=new[]{0f,.33f,.47f,.57f,.65f,1f}};
            g.FillEllipse(baseInk,vinyl);
            using var line=new Pen(Color.FromArgb(33,White34),.75f);
            for(int j=1;j<55;j+=3)g.DrawEllipse(line,RectangleF.Inflate(vinyl,-j,-j));
            using var labelInk=new SolidBrush(Ice34);g.FillEllipse(labelInk,662,70,68,68);
            g.FillEllipse(Brushes.Black,692,100,8,8);
            var save=g.Save();
            g.TranslateTransform(602,100);g.RotateTransform(-7f);
            Panel34(g,new RectangleF(-80,-72,165,163),9,Color.FromArgb(110,0,4,15));
            var jacket=new RectangleF(-81,-81,162,162);
            if(albumArtwork!=null||sleeve!=null)Cover34(g,albumArtwork??sleeve,jacket,7);
            else{Panel34(g,jacket,8,Night34);Mark34(g,-51,-26,52,Ice34);}
            g.Restore(save);
            Icon34(g,"sound",42,33,21,Ice34);
            Write34(g,"9 9 9    F O R E V E R      /      3 5",cap,Ice34,64,20,347,26);
            Write34(g,"Shadow Garden",hero,White34,27,43,482,69);
            Write34(g,string.IsNullOrWhiteSpace(title)?WorldNames[LiveStyle.Kind(artist)]:artist+"    /    "+title,sub,Color.FromArgb(207,222,242),31,104,418,26);
        };
        Act34(f,"Eternity","infinity",4,sub,StartEternity).Bounds=new Rectangle(453,214,114,36);
        Act34(f,"999 Vault","album",4,sub,OpenVault).Bounds=new Rectangle(575,214,117,36);
        Act34(banner,"Bedroom","disc",1,face34,()=>Forever35(1)).Bounds=new Rectangle(30,139,147,43);
        Act34(banner,"Night Drive","sound",2,face34,()=>Forever35(2)).Bounds=new Rectangle(184,139,147,43);
        Act34(banner,"Album worlds","album",2,face34,()=>Forever35(3)).Bounds=new Rectangle(338,139,166,43);
        var heading=Label32(f,"Your studio",29,211,154,42);heading.Font=Type34(21,2);heading.ForeColor=White34;
        Label32(f,"Drag tiles to reorder",172,212,244,42).ForeColor=Mist34;
        Act34(f,"Mini player","float",4,sub,ToggleWidget).Bounds=new Rectangle(701,214,143,36);
        void Tool(string name,string symbol,int col,Action act){
            Act34(f,name,symbol,4,face34,act).Bounds=new Rectangle(29+206*col,671,196,44);
        }
        Tool("World Tour","infinity",0,Design33);Tool("My profile","portrait",1,Profile33);Tool("Voice lab","mic",2,Voice33);Tool("Benchmark","sound",3,Benchmark33);
        string[] symbols={"music","screen","deck","mic","sound","disc","shuffle","phone","list","album","play","full"};
        Color[] tones={Ice34,Color.FromArgb(192,163,255),Color.FromArgb(255,174,196),Color.FromArgb(110,233,202)};
        string[] labels={"Live Concert","GPU Cinema 3.0","Theme studio","Duet & voice FX","Singing coach","Mix & record","Smart DJ","Phone remote","Vocal alignment","Take library","Synced video","Desktop stage"};
        Action[] open={()=>OpenInfinity(true),()=>OpenInfinity(false),OpenWorldStudio,OpenDuet,OpenCoach,()=>OpenSingingRoom(0),OpenPersonalStudio,OpenRemote,OpenAlignment,OpenTakeLibrary,WatchInSync,OpenDesktopStage};
        var keys=new List<Button>();
        void UpdateTiles(){
            for(int i=0;i<keys.Count;i++){
                keys[i].Text=labels[slots[i]].Replace("&","&&");
                var tile=(Glass33)keys[i];int idx=slots[i];
                tile.Symbol=symbols[idx];tile.Tone=tones[idx/3];tile.BackColor=idx<2?Color.FromArgb(17,46,62):Color.FromArgb(22,28,41);tile.Invalidate();
            }
        }
        for(int n=0;n<slots.Length;n++){
            int j=n;var b=Key32(f,"",29+j%4*206,258+j/4*70,196,62,()=>open[slots[j]]());
            keys.Add(b);b.AllowDrop=true;b.Font=face34;Point anchor=Point.Empty;
            b.MouseDown+=(s,e)=>anchor=e.Location;
            b.MouseMove+=(s,e)=>{if(e.Button==MouseButtons.Left&&Math.Abs(e.X-anchor.X)+Math.Abs(e.Y-anchor.Y)>10)b.DoDragDrop(b,DragDropEffects.Move);};
            b.DragOver+=(s,e)=>{if(e.Data.GetDataPresent(typeof(Glass33)) && keys.Contains(e.Data.GetData(typeof(Glass33)) as Button))e.Effect=DragDropEffects.Move;};
            b.DragDrop+=(s,e)=>{int i=keys.IndexOf(e.Data.GetData(typeof(Glass33)) as Button);if(i<0)return;(slots[i],slots[j])=(slots[j],slots[i]);UpdateTiles();Save32();};
        }
        UpdateTiles();
        var quality=Label32(f,"",31,463,795,41);quality.ForeColor=Mist34;
        var modes=new Flat34[4];
        void Status(){
            quality.Text="CINEMA     /     "+new[]{"Eco","Balanced","Ultra"}[detail]+"    •    "+limit+" FPS target";
            for(int k=0;k<4;k++)if(modes[k]!=null){
                bool on=k==3?tune:k==detail;
                var m=modes[k];if(on!=m.Active){m.Active=on;m.Glyph=on?"check":null;m.Invalidate();}
            }
        }
        for(int i=0;i<4;i++){
            int q=i;
            modes[q]=Act34(f,new[]{"Eco   30","Balanced   60","Ultra   120","Adaptive quality"}[q],null,4,sub,()=>{
                if(q==3)tune=!tune;
                else{detail=q;vision.Low=q==0;Save33();limit=30<<q;}
                Save32();Status();
            });
            modes[q].Bounds=new Rectangle(29+206*q,506,196,42);
        }
        Status();
        var face=Label32(f,"",31,558,395,41);face.ForeColor=Mist34;
        void ShowFace()=>face.Text="LYRIC TYPE     /     "+(packFamily?.Name??readingFont);
        ShowFace();
        Act34(f,"Import local font","add",4,sub,()=>{
            using var pick=new OpenFileDialog{Filter="Font files|*.ttf;*.otf"};
            if(pick.ShowDialog(f)==DialogResult.OK){ChoosePack(pick.FileName);ShowFace();Save32();}
        }).Bounds=new Rectangle(441,558,196,41);
        Act34(f,"Reset font",null,4,sub,()=>{ChoosePack("");ShowFace();Save32();}).Bounds=new Rectangle(647,558,196,41);
        Act34(f,"Listening calendar","music",4,sub,Calendar35).Bounds=new Rectangle(647,610,196,41);
        var monitor=Label32(f,"Measuring MusicBee load…",31,612,597,40);monitor.ForeColor=Mist34;
        f.FormClosed+=delegate{hero.Dispose();cap.Dispose();face34.Dispose();sub.Dispose();sleeve?.Dispose();heading.Font.Dispose();};
        var timer=new Timer{Interval=130};var elapsed=Stopwatch.StartNew();var process=Process.GetCurrentProcess();
        double cpu=process.TotalProcessorTime.TotalMilliseconds;long before=0;
        bool polling=false;string gpu="Sampling GPU";long refresh=0;
        timer.Tick+=async (s,e)=>{
            if(f.WindowState==FormWindowState.Minimized)return;
            long now=elapsed.ElapsedMilliseconds;if(now-before<1100)return;
            banner.Invalidate();
            process.Refresh();double current=process.TotalProcessorTime.TotalMilliseconds;
            monitor.Text="MusicBee    •    CPU "+((current-cpu)*100/Environment.ProcessorCount/(now-before)).ToString("0.0")+"%    •    "+process.WorkingSet64/1048576+" MB         System    •    "+gpu;
            before=now;cpu=current;Status();
            if(!polling&&now>refresh){polling=true;refresh=now+6000;gpu=await Task.Run(Graphics32);polling=false;}
        };
        f.FormClosed+=delegate{timer.Dispose();process.Dispose();center=null;};timer.Start();f.Show();
    }
}
}
