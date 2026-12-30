using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MusicBeePlugin;
public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private DesktopStage desktopStage;
        private void OpenDesktopStage()
        {
            if (parentPanel != null) { RootView.OpenDesktopStage(); return; }
            if (controlStopped || IsDisposed) return;
            if (desktopStage != null && !desktopStage.IsDisposed)
            {
                desktopStage.WindowState=FormWindowState.Normal;
                desktopStage.Activate();
                return;
            }
            var stage = new DesktopStage(this);
            desktopStage=stage;
            stage.FormClosed += delegate { if (desktopStage==stage) desktopStage=null; };
            stage.Show();
        }
        private void StopDesktopStage()
        {
            var stage=desktopStage;
            desktopStage=null;
            if (stage!=null && !stage.IsDisposed) stage.Close();
        }

        // One controller owns its surfaces, timing snapshot and shared scenery.
        // Wallpaper uses the existing shell hierarchy only. Never change the user's wallpaper setting.
        private sealed class DesktopStage : Form
        {
            private enum Mode { Concert, Wallpaper, Lyrics, Artwork }
            private static readonly string[] Names={"Concert","Wallpaper","Glass lyrics","Art saver"};
            private static readonly string[] Notes={
                "The first display shows live lyrics. Additional displays pair the music with full-screen artwork.",
                "Animate the world behind your icons on compatible desktops. Minimize this window to keep it running.",
                "Float two lines over other windows. Mouse clicks pass through. Minimize this window to keep the lyrics visible.",
                "Start a borderless album-art screensaver. Move your mouse or press a key to leave."};
            private static readonly Color Ink=Color.FromArgb(13,10,24),Surface=Color.FromArgb(37,29,54),
                Paper=Color.FromArgb(249,247,255),Lilac=Color.FromArgb(200,168,255),Quiet=Color.FromArgb(193,183,211),
                Sun=Color.FromArgb(255,215,152),GlassKey=Color.FromArgb(1,1,2);
            private readonly KaraokeLyricsControl player;
            private readonly ComboBox screens;
            private readonly List<Control> outputs=new List<Control>();
            private readonly Timer beat=new Timer();
            private readonly Label help,message;
            private readonly Button start,stop;
            private readonly Button[] modes=new Button[Names.Length];
            private readonly PreviewCanvas preview;
            private readonly Font heading,medium,micro,normal;
            private readonly float scale;
            private Screen[] displays;
            private Mode mode;
            private int current,duration,clock,firstTick,lastCheck,paintTick,worldTick=-1,lastFrame,lastPreview;
            private int lastPosition=-1;
            private uint? inputStamp;
            private bool active,failed,closing,landscapeUnavailable;
            private Bitmap shared;
            private string song="",performer="",line="",next="";
            private float progress;
            private int U(int n)=>(int)Math.Round(n*scale);
            private T Place<T>(T control,int x,int y,int w,int h) where T:Control
            {
                control.Bounds=new Rectangle(U(x),U(y),U(w),U(h));
                Controls.Add(control);
                return control;
            }
            private Label LabelAt(string value,Font font,Color c,int x,int y,int w,int h)
                =>Place(new Label{Text=value,Font=font,ForeColor=c,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true},x,y,w,h);
            private Button ButtonAt(string value,int x,int y,int width,Action click)
            {
                var b=Place(new Button{Text=value,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,Font=medium,
                    BackColor=Surface,ForeColor=Paper,UseMnemonic=false},x,y,width,40);
                b.FlatAppearance.BorderSize=0;
                b.Click+=delegate{click();};
                return b;
            }
            public DesktopStage(KaraokeLyricsControl source)
            {
                player=source;
                AutoScaleMode=AutoScaleMode.None;
                DoubleBuffered=true;
                BackColor=Ink;
                ForeColor=Paper;
                FormBorderStyle=FormBorderStyle.FixedSingle;
                MaximizeBox=false;
                Text="Shadow Garden  /  Desktop stage";
                KeyPreview=true;
                using(var g=CreateGraphics())scale=Math.Max(1,g.DpiX/96f);
                normal=new Font("Segoe UI",10);medium=new Font("Segoe UI Semibold",10);
                heading=new Font("Segoe UI Semibold",23);micro=new Font("Segoe UI Semibold",8);
                Font=normal;
                var area=Screen.FromControl(source).WorkingArea;
                StartPosition=FormStartPosition.Manual;
                AutoScroll=true;
                AutoScrollMinSize=new Size(U(738),U(562));
                ClientSize=new Size(Math.Min(U(738),Math.Max(290,area.Width-48)),Math.Min(U(562),Math.Max(230,area.Height-67)));
                Location=new Point(area.Left+Math.Max(0,(area.Width-Width)/2),area.Top+Math.Max(0,(area.Height-Height)/2));
                LabelAt("S H A D O W    G A R D E N     /     3 1",micro,Sun,25,13,470,21);
                LabelAt("Desktop stage",heading,Paper,22,31,450,46);
                var badge=LabelAt("P R E V I E W",micro,Lilac,540,39,170,25);
                badge.TextAlign=ContentAlignment.MiddleRight;
                preview=Place(new PreviewCanvas(this),25,86,688,247);
                for(int i=0;i<modes.Length;i++)
                {
                    int j=i;modes[i]=ButtonAt(Names[i],25+i*174,349,166,()=>SelectMode(j));
                }
                help=LabelAt("",normal,Quiet,25,396,689,44);
                LabelAt("DISPLAY",micro,Sun,25,442,303,22);
                screens=Place(new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Display",
                    Font=normal,FlatStyle=FlatStyle.Flat,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=U(30),BackColor=Surface,ForeColor=Paper },25,468,358,39);
                screens.DrawItem+=delegate(object o,DrawItemEventArgs e)
                {
                    if(e.Index<0 || e.Index>=screens.Items.Count)return;
                    bool selected=(e.State&DrawItemState.Selected)!=0;
                    using var ink=new SolidBrush(selected?Lilac:Surface);
                    e.Graphics.FillRectangle(ink,e.Bounds);
                    var box=Rectangle.Inflate(e.Bounds,-8,0);
                    TextRenderer.DrawText(e.Graphics,(string)screens.Items[e.Index],normal,box,selected?Ink:Paper,
                        TextFormatFlags.Left|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
                };
                start=ButtonAt("Start concert",398,465,184,BeginStage);
                stop=ButtonAt("Stop   Esc",593,465,120,()=>EndStage("Stage stopped. Choose a display to start again."));
                message=LabelAt("",medium,Sun,25,511,690,42);
                RefreshScreens();
                SelectMode(0);
                ReadFrame();
                beat.Interval=110;
                beat.Tick+=delegate{Pump();};
                beat.Start();
            }
            private void RefreshScreens()
            {
                displays=Screen.AllScreens.OrderByDescending(s=>s.Primary).ThenBy(s=>s.Bounds.Left).ThenBy(s=>s.Bounds.Top).ToArray();
                screens.Items.Clear();
                for(int i=0;i<displays.Length;i++)
                {
                    var d=displays[i];
                    screens.Items.Add("Display "+(i+1)+(d.Primary?"   ·   Primary":"")+"   ·   "+d.Bounds.Width+" × "+d.Bounds.Height);
                }
                if(displays.Length>1)screens.Items.Add("All displays   ·   "+displays.Length+" screens");
                if(screens.Items.Count>0)screens.SelectedIndex=0;
            }
            private void SelectMode(int selected)
            {
                if(active || selected<0 || selected>=modes.Length)return;
                mode=(Mode)selected;
                help.Text=Notes[selected];
                if(mode==Mode.Concert && displays.Length<2)help.Text="Full-screen lyrics and artwork on the selected display. Connect another display for a second stage.";
                message.Text="Esc stops the stage. Close this window to end the session.";
                start.Text=new[]{"Start concert","Set live wallpaper","Float lyrics","Start art saver"}[selected];
                UpdateControls();
                preview.Invalidate();
            }
            private void UpdateControls()
            {
                for(int i=0;i<modes.Length;i++)
                {
                    bool selected=i==(int)mode;
                    modes[i].BackColor=selected?Lilac:Surface;
                    modes[i].ForeColor=selected?Ink:Paper;
                    modes[i].Enabled=!active || selected;
                }
                screens.Enabled=!active;
                start.Enabled=!active && screens.SelectedIndex>=0;
                start.BackColor=active?Surface:Lilac;start.ForeColor=Ink;
                stop.Enabled=active;
                stop.BackColor=active?Sun:Surface;stop.ForeColor=active?Ink:Quiet;
            }
            protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
            {
                if(keyData==Keys.Escape && !screens.DroppedDown)
                {
                    if(active)EndStage("Stage stopped.");else Close();
                    return true;
                }
                return base.ProcessCmdKey(ref msg,keyData);
            }
            private void BeginStage()
            {
                if(active || closing || screens.SelectedIndex<0 || displays.Length==0)return;
                int selection=screens.SelectedIndex;
                var targets=selection==displays.Length?displays:new[]{displays[selection]};
                try
                {
                    active=true;failed=false;
                    firstTick=lastCheck=Environment.TickCount;
                    inputStamp=null;
                    ReadFrame();
                    if(mode==Mode.Wallpaper)
                    {
                        var layer=ShellLayer.Find();
                        if(layer==null)
                        {
                            EndStage("No compatible desktop layer found. The preview stays available. Try Concert or Art saver.");
                            return;
                        }
                        foreach(var s in targets)
                        {
                            var canvas=new WallpaperCanvas(this,layer);
                            outputs.Add(canvas);
                            if(!canvas.Attach(s.Bounds))throw new InvalidOperationException();
                        }
                    }
                    else
                    {
                        for(int i=0;i<targets.Length;i++)
                        {
                            Mode surface=mode==Mode.Concert && i>0?Mode.Artwork:mode;
                            Rectangle area=mode==Mode.Lyrics?OverlayBounds(targets[i].WorkingArea):targets[i].Bounds;
                            var window=new StageSurface(this,surface,area);
                            outputs.Add(window);
                            window.Show();
                        }
                        if(mode!=Mode.Lyrics)((Form)outputs[0]).Activate();
                    }
                    message.Text=mode==Mode.Wallpaper || mode==Mode.Lyrics ?
                        "Running   ·   Minimize to hide the controls. Return here and press Esc to stop." :
                        "Running   ·   Esc or a click on a full-screen display stops the stage.";
                    UpdateControls();
                }
                catch (Exception)
                {
                    EndStage(mode==Mode.Wallpaper?"Desktop layer unavailable. Preview only. Try Concert or Art saver.":"Couldn’t open this display. Select an available display and try again.");
                }
            }
            private static Rectangle OverlayBounds(Rectangle area)
            {
                int w=Math.Min(1680,(int)(area.Width*.88f)),h=Math.Min(215,Math.Max(92,area.Height/6));
                return new Rectangle(area.Left+(area.Width-w)/2,area.Bottom-h-Math.Max(8,area.Height/27),w,h);
            }
            private void EndStage(string reason)
            {
                active=false;
                foreach(var surface in outputs.ToArray())
                    try{surface.Dispose();}catch{}
                outputs.Clear();
                if(closing || IsDisposed)return;
                message.Text=reason;
                UpdateControls();
                preview.Invalidate();
            }
            protected override void Dispose(bool disposing)
            {
                if(disposing && !closing)
                {
                    closing=true;beat.Dispose();EndStage("");
                    shared?.Dispose();shared=null;
                    heading.Dispose();medium.Dispose();normal.Dispose();micro.Dispose();
                }
                base.Dispose(disposing);
            }
            private void Pump()
            {
                if(closing)return;
                if(player.IsDisposed || player.controlStopped){Close();return;}
                try
                {
                    int now=Environment.TickCount;
                    if(unchecked(now-lastCheck)>=1200)
                    {
                        lastCheck=now;
                        var nowDisplays=Screen.AllScreens;
                        if(displays.Length!=nowDisplays.Length || !displays.All(s=>nowDisplays.Any(n=>n.DeviceName==s.DeviceName && n.Bounds==s.Bounds)))
                        {
                            if(active) EndStage("Display configuration changed. Select an available display.");
                            RefreshScreens();UpdateControls();
                        }
                    }
                    if(active && (failed || outputs.Any(o=>o.IsDisposed || !o.IsHandleCreated || (o is WallpaperCanvas w && !w.Connected))))
                    {
                        EndStage(failed?"The display couldn’t render. Preview restored.":"Desktop stage stopped.");
                        failed=false;
                    }
                    if(active && mode==Mode.Artwork && unchecked(now-firstTick)>1000)
                    {
                        uint? stamp=ShellLayer.LastInput();
                        if(inputStamp.HasValue && stamp.HasValue && inputStamp.Value!=stamp.Value)
                            EndStage("Screensaver ended.");
                        inputStamp=stamp;
                    }
                    bool visible=WindowState!=FormWindowState.Minimized && Visible;
                    bool playing=player.IsPlaybackActive();
                    int target=!active?visible?115:500:!playing || player.reduceMotion || player.safeMode ? 138:
                        mode==Mode.Lyrics?50:mode==Mode.Wallpaper?80:36;
                    if(beat.Interval!=target)beat.Interval=target;
                    if(!visible && !active)return;
                    ReadFrame();
                    if(active)
                    {
                        bool redraw=playing || lastPosition!=current || unchecked(now-lastFrame)>400;
                        if(redraw)foreach(var surface in outputs)surface.Invalidate();
                        if(redraw)lastFrame=now;
                        lastPosition=current;
                    }
                    if(visible && unchecked(now-lastPreview)>=104){preview.Invalidate();lastPreview=now;}
                }
                catch(Exception){if(active)EndStage("Display interrupted. Choose a display and restart.");}
            }
            private void ReadFrame()
            {
                paintTick=unchecked(paintTick+1);
                current=player.AudioPosition();duration=player.AudioDuration();clock=player.ReadPosition();
                song=string.IsNullOrWhiteSpace(player.title)?"Shadow Garden":player.title;
                performer=string.IsNullOrWhiteSpace(player.artist)?"Now playing":player.artist;
                var doc=player.document;
                line=song;next=performer;
                progress=0;
                if(player.memoryMode || doc?.IsSynced!=true)return;
                int idx=player.FindActiveLine(clock);
                if(idx<0 || idx>=doc.Lines.Count)return;
                var row=doc.Lines[idx];
                if(!SignatureLayout.IsSeekable(doc,row) || clock<row.StartMs || (row.EndMs>row.StartMs && clock>row.EndMs+1100))return;
                line=row.Text.Trim();next="";
                progress=LineProgress(row,clock);
                for(int i=idx+1;i<doc.Lines.Count;i++)
                    if(SignatureLayout.IsSeekable(doc,doc.Lines[i])){next=doc.Lines[i].Text.Trim();break;}
            }
            private static float Clamp(double x)=>(float)Math.Max(0,Math.Min(1,x));
            private static float LineProgress(LyricLine row,int time)
            {
                double total=0,done=0;
                foreach(var word in row.Words)
                {
                    int len=(word.Text??"").Length;
                    if(word.EndMs<=word.StartMs || len==0)continue;
                    total+=len;done+=len*Clamp((time-word.StartMs)/(double)(word.EndMs-word.StartMs));
                }
                return total>0?Clamp(done/total):Clamp((time-row.StartMs)/(double)Math.Max(1,row.EndMs-row.StartMs));
            }
            private void Scenery(Graphics target,RectangleF box)
            {
                // Stage windows share the same sampled landscape, while lyrics and sleeve art stay at native resolution.
                if(worldTick!=paintTick)
                {
                    shared??=new Bitmap(1024,576,PixelFormat.Format32bppPArgb);
                    using var g=Graphics.FromImage(shared);
                    g.Clear(Ink);
                    if(!landscapeUnavailable)try{player.DrawStageWorld(g,shared.Width,shared.Height,current);}
                        catch(Exception){landscapeUnavailable=true;}
                    if(landscapeUnavailable)
                    {
                        g.ResetTransform();g.ResetClip();
                        using var wash=new LinearGradientBrush(new Rectangle(0,0,shared.Width,shared.Height),Ink,Color.FromArgb(56,30,88),43);
                        g.FillRectangle(wash,0,0,shared.Width,shared.Height);
                        if(!player.safeMode){player.UpdateSky();g.DrawImage(player.eclipseSky,0,0,shared.Width,shared.Height);}
                    }
                    worldTick=paintTick;
                }
                float scale=Math.Max(box.Width/shared.Width,box.Height/shared.Height);
                float w=shared.Width*scale,h=shared.Height*scale;
                target.InterpolationMode=InterpolationMode.Bilinear;
                target.DrawImage(shared,box.X+(box.Width-w)*.5f,box.Y+(box.Height-h)*.5f,w,h);
            }
            private static void Lettering(Graphics g,string value,RectangleF box,float desired,Color color,bool heavy=false,
                bool left=false,float reveal=0,bool stroke=false)
            {
                if(string.IsNullOrWhiteSpace(value) || box.Width<=1 || box.Height<=1)return;
                if(value.Length>660)value=value.Substring(0,658)+"…";
                value=value.Replace('\r',' ').Replace('\n',' ');
                using var format=new StringFormat{LineAlignment=StringAlignment.Center,
                    Alignment=left?StringAlignment.Near:StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,
                    FormatFlags=StringFormatFlags.NoWrap};
                float size=Math.Max(7,desired);
                FontStyle style=heavy?FontStyle.Bold:FontStyle.Regular;
                using var baseFont=new Font("Segoe UI",size,style,GraphicsUnit.Pixel);
                float width=g.MeasureString(value,baseFont,int.MaxValue,format).Width;
                if(width>box.Width)size=Math.Max(Math.Max(7,size*.48f),size*(box.Width-3)/Math.Max(1,width));
                using var font=new Font("Segoe UI",size,style,GraphicsUnit.Pixel);
                using var ink=new SolidBrush(color);
                if(stroke)
                {
                    using var path=new GraphicsPath();
                    path.AddString(value,font.FontFamily,(int)style,size,box,format);
                    using var border=new Pen(Color.FromArgb(17,9,31),Math.Max(2.6f,size*.115f)){LineJoin=LineJoin.Round};
                    g.DrawPath(border,path);g.FillPath(ink,path);
                }
                else
                {
                    using var shadow=new SolidBrush(Color.FromArgb(123,12,8,20));
                    g.DrawString(value,font,shadow,new RectangleF(box.X,box.Y+1.1f,box.Width,box.Height),format);
                    g.DrawString(value,font,ink,box,format);
                }
                if(reveal<=0)return;
                float extent=Math.Min(box.Width,g.MeasureString(value,font,int.MaxValue,format).Width);
                var bounds=new RectangleF(box.X+(left?0:(box.Width-extent)*.5f),box.Y,Math.Max(.01f,extent*reveal),box.Height);
                var state=g.Save();
                g.SetClip(bounds,CombineMode.Intersect);
                using var lit=new LinearGradientBrush(bounds,Lilac,Sun,0f);
                g.DrawString(value,font,lit,box,format);
                g.Restore(state);
            }
            private void Sleeve(Graphics g,RectangleF box)
            {
                float r=box.Width*.045f;
                using var shade=new SolidBrush(Color.FromArgb(100,5,3,13));
                var shadow=box;shadow.Offset(0,r*.68f);
                using(var blur=RoundedRect(shadow,r))g.FillPath(shade,blur);
                using var mask=RoundedRect(box,r);
                var state=g.Save();
                g.SetClip(mask,CombineMode.Intersect);
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                player.DrawChangingCover(g,box);
                g.Restore(state);
                using var trim=new Pen(Color.FromArgb(105,Paper),Math.Max(.8f,box.Width*.003f));
                g.DrawPath(trim,mask);
            }
            private void PaintOutput(Graphics g,Size size,Mode target,bool sample=false)
            {
                if(player.controlStopped || closing || player.IsDisposed || size.Width<24 || size.Height<24)return;
                float w=size.Width,h=size.Height,unit=Math.Min(h,w*.72f);
                var rect=new RectangleF(0,0,w,h);
                var state=g.Save();
                try
                {
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    bool overlay=target==Mode.Lyrics && !sample;
                    if(overlay)g.Clear(GlassKey);
                    else
                    {
                        Scenery(g,rect);
                        if(target!=Mode.Wallpaper)
                        {
                            using var wash=new LinearGradientBrush(rect,Color.FromArgb(45,Ink),Color.FromArgb(128,Ink),90);
                            g.FillRectangle(wash,rect);
                        }
                    }
                    float amount=player.reduceMotion || player.safeMode?0:progress;
                    if(target==Mode.Lyrics)
                    {
                        float height=sample?h*.52f:h;
                        float y=sample?h*.27f:0;
                        Lettering(g,line,new RectangleF(.03f*w,y,.94f*w,height*.57f),height*.365f,Paper,true,false,amount,true);
                        Lettering(g,next,new RectangleF(.07f*w,y+height*.56f,.86f*w,height*.39f),height*.221f,Lilac,true,false,0,true);
                    }
                    else if(target==Mode.Concert)
                    {
                        float margin=w*.055f;
                        if(w/h>=1.25f)
                        {
                            float d=Math.Min(h*.56f,w*.295f);
                            Sleeve(g,new RectangleF(margin,h*.49f-d*.5f,d,d));
                            float x=margin+d+w*.053f,free=w-margin-x;
                            Lettering(g,performer+"    /    "+song,new RectangleF(x,h*.238f,free,h*.13f),unit*.037f,Sun,true,true);
                            Lettering(g,line,new RectangleF(x,h*.36f,free,h*.24f),Math.Min(unit*.123f,w*.069f),Paper,true,true,amount);
                            Lettering(g,next,new RectangleF(x,h*.61f,free,h*.13f),unit*.06f,Color.FromArgb(222,208,243),false,true);
                        }
                        else
                        {
                            float d=Math.Min(h*.345f,w*.67f);
                            Sleeve(g,new RectangleF((w-d)/2,h*.136f,d,d));
                            Lettering(g,song+"   /   "+performer,new RectangleF(margin,h*.49f,w-2*margin,h*.08f),unit*.049f,Sun,true);
                            Lettering(g,line,new RectangleF(margin,h*.574f,w-2*margin,h*.16f),unit*.102f,Paper,true,false,amount);
                            Lettering(g,next,new RectangleF(margin,h*.732f,w-2*margin,h*.077f),unit*.055f,Quiet);
                        }
                        Lettering(g,"S H A D O W    G A R D E N",new RectangleF(margin,h*.047f,w*.48f,h*.068f),unit*.029f,Color.FromArgb(231,216,255),true,true);
                        string times=StudioTools.Clock(current)+"    /    "+StudioTools.Clock(duration);
                        Lettering(g,times,new RectangleF(w-margin-unit*.26f,h*.047f,unit*.26f,h*.068f),unit*.029f,Quiet,true);
                        float rail=w-2*margin,bar=Math.Max(1.4f,unit*.0045f);
                        using var stripe=new SolidBrush(Color.FromArgb(57,Paper));
                        g.FillRectangle(stripe,margin,h*.895f,rail,bar);
                        if(duration>0)
                        {
                            float f=Clamp(current/(double)duration);
                            using var track=new LinearGradientBrush(new RectangleF(margin,h*.895f,rail,bar),Lilac,Sun,0f);
                            g.FillRectangle(track,margin,h*.895f,f*rail,bar);
                            stripe.Color=Sun;
                            g.FillEllipse(stripe,margin+f*rail-1.5f*bar,h*.895f-bar,3*bar,3*bar);
                        }
                    }
                    else if(target==Mode.Artwork)
                    {
                        float d=Math.Min(.54f*h,.72f*w);
                        double t=player.Drift?current*.001:0;
                        float cx=w*.5f+unit*.067f*(float)Math.Sin(t*.19);
                        float cy=h*.407f+unit*.025f*(float)Math.Sin(t*.33);
                        var art=new RectangleF(cx-d*.5f,cy-d*.5f,d,d);
                        Halo(g,cx,cy,d*.94f,d*.89f,Color.FromArgb(96,Lilac));
                        using var orbit=new Pen(Color.FromArgb(93,Lilac),Math.Max(1,d*.003f));
                        var orbitState=g.Save();
                        g.TranslateTransform(cx,cy);g.RotateTransform(-18);
                        g.DrawEllipse(orbit,-d*.94f,-d*.29f,d*1.88f,d*.58f);
                        using var planet=new SolidBrush(Sun);
                        double a=t*.37+2.78;
                        float r=Math.Max(2,d*.015f);
                        g.FillEllipse(planet,d*.94f*(float)Math.Cos(a)-r,d*.29f*(float)Math.Sin(a)-r,r*2,r*2);
                        g.Restore(orbitState);
                        Sleeve(g,art);
                        Lettering(g,song,new RectangleF(cx-w*.4f,art.Bottom+h*.041f,w*.8f,h*.107f),unit*.065f,Paper,true);
                        Lettering(g,performer,new RectangleF(cx-w*.4f,art.Bottom+h*.147f,w*.8f,h*.067f),unit*.037f,Lilac);
                    }
                    if(!sample && !overlay && target!=Mode.Wallpaper && unchecked(Environment.TickCount-firstTick)<2800)
                        Lettering(g,"Esc  /  Exit stage",new RectangleF(0,h*.927f,w,h*.058f),unit*.022f,Quiet);
                    if(!overlay && !sample && player.personalSleep!=null)
                    {
                        using var dim=new SolidBrush(Color.FromArgb((int)(player.personalSleep.Dim*210),Ink));
                        g.FillRectangle(dim,rect);
                    }
                }
                catch(Exception)
                {
                    g.Clear(target==Mode.Lyrics&&!sample?GlassKey:Ink);
                    if(!sample)failed=true;
                }
                finally{g.Restore(state);}
            }
            private sealed class PreviewCanvas : Control
            {
                private readonly DesktopStage owner;
                public PreviewCanvas(DesktopStage stage)
                {
                    owner=stage;DoubleBuffered=true;BackColor=Ink;
                }
                protected override void OnPaint(PaintEventArgs e)
                {
                    owner.PaintOutput(e.Graphics,ClientSize,owner.mode,true);
                    using var rim=new Pen(Color.FromArgb(70,Lilac));
                    e.Graphics.DrawRectangle(rim,0,0,Width-1,Height-1);
                }
            }
            private sealed class StageSurface : Form
            {
                private readonly DesktopStage owner;
                private readonly Mode kind;
                public StageSurface(DesktopStage owner,Mode kind,Rectangle area)
                {
                    this.owner=owner;this.kind=kind;
                    AutoScaleMode=AutoScaleMode.None;
                    DoubleBuffered=true;
                    FormBorderStyle=FormBorderStyle.None;
                    ShowInTaskbar=false;
                    Text="Shadow Garden  ·  "+Names[(int)kind];
                    StartPosition=FormStartPosition.Manual;
                    Bounds=area;
                    if(kind==Mode.Lyrics)
                    {
                        BackColor=GlassKey;TransparencyKey=GlassKey;
                        TopMost=true;
                    }
                    else BackColor=Ink;
                }
                protected override bool ShowWithoutActivation=>kind==Mode.Lyrics;
                protected override CreateParams CreateParams
                {
                    get
                    {
                        var cp=base.CreateParams;
                        if(kind==Mode.Lyrics)cp.ExStyle|=0x00080000|0x00000020|0x08000000|0x00000080;
                        return cp;
                    }
                }
                protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
                {
                    if(keyData==Keys.Escape || owner.mode==Mode.Artwork)
                    {
                        owner.EndStage("Desktop stage stopped.");return true;
                    }
                    return base.ProcessCmdKey(ref msg,keyData);
                }
                protected override void OnMouseDown(MouseEventArgs e)
                {
                    if(kind!=Mode.Lyrics)owner.EndStage("Desktop stage stopped.");
                }
                protected override void OnPaint(PaintEventArgs e)=>owner.PaintOutput(e.Graphics,ClientSize,kind);
            }
            // Discover only the local Explorer desktop. On recent Windows builds the
            // icon view and backdrop can share a composited Progman parent. Earlier
            // layouts may already expose an empty WorkerW beneath the icon host.
            private sealed class ShellLayer
            {
                private const int GwlExStyle=-20,NoRedirectionBitmap=0x00200000;
                public IntPtr Host,After;
                public bool Layered;
                [StructLayout(LayoutKind.Sequential)] private struct LastInputInfo {public uint Size,Tick;}
                [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInputInfo info);
                [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
                [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string kind,string title);
                [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle,out uint process);
                [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr handle,int index);
                [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr handle);
                [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr handle);
                [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr handle);
                [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr handle,ref Point p);
                [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr handle,out Rectangle area);
                [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window,IntPtr behind,int x,int y,int w,int h,uint flags);
                [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr window,uint key,byte opacity,uint flags);
                public static uint? LastInput()
                {
                    var info=new LastInputInfo{Size=(uint)Marshal.SizeOf(typeof(LastInputInfo))};
                    return GetLastInputInfo(ref info)?info.Tick:(uint?)null;
                }
                public static ShellLayer Find()
                {
                    IntPtr zero=IntPtr.Zero;
                    IntPtr shell=GetShellWindow();
                    if(shell==zero || GetWindowThreadProcessId(shell,out uint explorer)==0 || explorer==0)return null;
                    bool Valid(IntPtr h)=>h!=zero && GetWindowThreadProcessId(h,out uint p)!=0 && p==explorer && IsWindowVisible(h);
                    IntPtr view=FindWindowEx(shell,zero,"SHELLDLL_DefView",null);
                    IntPtr back=FindWindowEx(shell,zero,"WorkerW",null);
                    if(Valid(view) && Valid(shell) && (Valid(back) || (GetWindowLong(shell,GwlExStyle)&NoRedirectionBitmap)!=0))
                        return new ShellLayer{Host=shell,After=view,Layered=true};
                    IntPtr worker=zero;
                    bool seenView=false;
                    for(int i=0;i<96;i++)
                    {
                        worker=FindWindowEx(zero,worker,"WorkerW",null);
                        if(worker==zero)break;
                        if(!Valid(worker))continue;
                        if(Valid(FindWindowEx(worker,zero,"SHELLDLL_DefView",null)))seenView=true;
                        else if(seenView && GetClientRect(worker,out Rectangle r) && r.Width>=Screen.PrimaryScreen.Bounds.Width &&
                                r.Height>=Screen.PrimaryScreen.Bounds.Height && FindWindowEx(worker,zero,null,null)==zero)
                            return new ShellLayer{Host=worker,After=zero,Layered=false};
                    }
                    return null;
                }
                public bool Attached(IntPtr window)=>IsWindow(Host) && IsWindow(window) && GetParent(window)==Host &&
                    (!Layered || (IsWindow(After) && GetParent(After)==Host));
                public bool Place(IntPtr window,Rectangle r)
                {
                    // The plug-in owns this child from creation. No reparenting, changes
                    // to other windows, Explorer messages or persistent desktop settings.
                    if(!Attached(window))return false;
                    var origin=r.Location;
                    if(!ScreenToClient(Host,ref origin) || !GetClientRect(Host,out Rectangle area))return false;
                    if(!area.Contains(new Rectangle(origin,r.Size)))return false;
                    if(Layered && !SetLayeredWindowAttributes(window,0,255,2))return false;
                    return SetWindowPos(window,After,origin.X,origin.Y,r.Width,r.Height,0x0010|0x0040|0x0200);
                }
            }
            private sealed class WallpaperCanvas : Control
            {
                private readonly DesktopStage owner;
                private readonly ShellLayer layer;
                public WallpaperCanvas(DesktopStage owner,ShellLayer layer)
                {
                    this.owner=owner;this.layer=layer;
                    DoubleBuffered=true;BackColor=Ink;TabStop=false;
                }
                protected override CreateParams CreateParams
                {
                    get
                    {
                        var cp=base.CreateParams;
                        if(layer!=null)
                        {
                            cp.Parent=layer.Host;
                            cp.Style=0x40000000|0x08000000|0x04000000;
                            cp.ExStyle=0x08000000|(layer.Layered?0x00080000:0);
                        }
                        return cp;
                    }
                }
                public bool Attach(Rectangle area)
                {
                    Size=area.Size;
                    var child=Handle;
                    bool ok=layer.Place(child,area);
                    if(ok)Invalidate();
                    return ok;
                }
                public bool Connected=>IsHandleCreated && layer.Attached(Handle);
                protected override void OnPaint(PaintEventArgs e)=>owner.PaintOutput(e.Graphics,ClientSize,Mode.Wallpaper);
            }
        }
    }
}

