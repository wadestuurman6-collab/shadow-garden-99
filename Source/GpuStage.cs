using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using W=System.Windows;
using WC=System.Windows.Controls;
using WM=System.Windows.Media;
using WI=System.Windows.Media.Imaging;
using WS=System.Windows.Shapes;
using ElementHost=System.Windows.Forms.Integration.ElementHost;
using Pointer=System.Windows.Input.Key;

namespace MusicBeePlugin;
public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        // Keep the panel independent of the optional WPF presentation assemblies.
        // No process-wide render preferences or graphics-driver settings are changed.
        private Form gpuStage;
        private void OpenGpuStage()
        {
            if(parentPanel!=null){RootView.OpenGpuStage();return;}
            if(controlStopped || IsDisposed)return;
            if(gpuStage!=null && !gpuStage.IsDisposed)
            {
                gpuStage.WindowState=FormWindowState.Normal;
                gpuStage.Activate();return;
            }
            try
            {
                var stage=CreateGpuWindow();
                gpuStage=stage;
                stage.FormClosed+=delegate{if(gpuStage==stage)gpuStage=null;};
                stage.Show();
            }
            catch(Exception)
            {
                StopGpuStage();
                OpenDesktopStage();
                Flash("WPF unavailable. Desktop stage opened instead.");
            }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private Form CreateGpuWindow()=>new GpuWindow(this);
        private void StopGpuStage()
        {
            var stage=gpuStage;gpuStage=null;
            if(stage!=null && !stage.IsDisposed){stage.Close();stage.Dispose();}
        }

        // The world and cover are rasterized on song or preset changes only. The WPF
        // compositor moves those textures and a small set of vector layers in between.
        private sealed class GpuWindow : Form
        {
            private readonly KaraokeLyricsControl player;
            private readonly Timer timer=new Timer();
            private readonly ElementHost host;
            private readonly WC.Grid root;
            private readonly WC.Canvas canvas;
            private readonly WC.Image world,cover;
            private readonly WC.TextBlock quality,lyric,upcoming,credit,track,timecode;
            private readonly WS.Rectangle progress;
            private readonly WM.TranslateTransform drift=new WM.TranslateTransform(),lift=new WM.TranslateTransform();
            private readonly WM.RotateTransform tilt=new WM.RotateTransform(),orbit=new WM.RotateTransform();
            private readonly WM.ScaleTransform glow=new WM.ScaleTransform(1,1);
            private readonly WM.TranslateTransform[] sparks=new WM.TranslateTransform[18];
            private static readonly WM.SolidColorBrush Wisteria=Ink(198,170,255),Pearl=Ink(255,247,255),
                Mute=Ink(206,190,221),Honey=Ink(255,218,151),Backdrop=Ink(13,8,26);
            private string songKey;
            private Bitmap priorCover;
            private WorldLayer previousLayer;
            private int beatMs,priorPosition=-1;
            private bool disposed,full,wasPlaying;
            private Rectangle saved;
            private FormWindowState former;
            private static WM.SolidColorBrush Ink(byte r,byte g,byte b,byte a=255)
            {
                var color=new WM.SolidColorBrush(WM.Color.FromArgb(a,r,g,b));color.Freeze();return color;
            }
            private T Place<T>(T item,double x,double y,double width,double height) where T:W.FrameworkElement
            {
                item.Width=width;item.Height=height;
                WC.Canvas.SetLeft(item,x);WC.Canvas.SetTop(item,y);
                canvas.Children.Add(item);
                return item;
            }
            private WC.TextBlock LabelAt(string value,double x,double y,double width,double size,WM.Brush ink,bool bold=false)
            {
                var label=new WC.TextBlock {Text=value,FontSize=size,FontFamily=new WM.FontFamily("Segoe UI"),
                    TextWrapping=W.TextWrapping.NoWrap,TextTrimming=W.TextTrimming.CharacterEllipsis,
                    FontWeight=bold?W.FontWeights.SemiBold:W.FontWeights.Normal,Foreground=ink};
                return Place(label,x,y,width,size*1.65);
            }
            public GpuWindow(KaraokeLyricsControl owner)
            {
                player=owner;
                BackColor=Color.FromArgb(13,8,26);
                Text="Shadow Garden    /    GPU stage";
                StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
                var area=Screen.FromControl(owner).WorkingArea;
                int w=Math.Min(1180,Math.Max(410,Math.Min(area.Width-70,(area.Height-110)*16/9)));
                ClientSize=new Size(w,w*9/16);MinimumSize=new Size(416,246);
                Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
                KeyPreview=true;
                host=new ElementHost{Dock=DockStyle.Fill,BackColor=BackColor};
                root=new WC.Grid{Background=Backdrop,ClipToBounds=true,Focusable=true};
                Controls.Add(host);
                canvas=new WC.Canvas{Width=1280,Height=720,ClipToBounds=true,Background=Backdrop};
                root.Children.Add(new WC.Viewbox{Child=canvas,Stretch=WM.Stretch.Uniform});
                world=Place(new WC.Image{Stretch=WM.Stretch.UniformToFill,RenderTransform=drift},-66,-42,1412,804);
                var shade=new WM.LinearGradientBrush(WM.Color.FromArgb(54,15,9,34),WM.Color.FromArgb(186,9,6,25),80);
                Place(new WS.Rectangle{Fill=shade},0,0,1280,720);
                for(int i=0;i<sparks.Length;i++)
                {
                    sparks[i]=new WM.TranslateTransform();
                    double d=2.1+i%4*.85;
                    Place(new WS.Ellipse{Fill=i%4==0?Honey:Wisteria,Opacity=.2+.1*(i%6),RenderTransform=sparks[i]},
                        42+(i*263)%1194,105+(i*193)%510,d,d);
                }
                var halo=new WM.RadialGradientBrush(WM.Color.FromArgb(180,144,76,255),WM.Color.FromArgb(0,93,47,237));
                Place(new WS.Ellipse{Fill=halo,RenderTransformOrigin=new W.Point(.5,.5),RenderTransform=glow},-61,17,706,686);
                var satellite=Place(new WC.Canvas{RenderTransform=orbit,RenderTransformOrigin=new W.Point(.5,.5)},21,190,542,331);
                satellite.Children.Add(new WS.Ellipse{Width=542,Height=331,Stroke=Ink(229,215,255,113),StrokeThickness=1.6});
                var point=new WS.Ellipse{Width=12,Height=12,Fill=Honey};
                WC.Canvas.SetLeft(point,534);WC.Canvas.SetTop(point,144);satellite.Children.Add(point);
                var stack=new WM.TransformGroup();stack.Children.Add(tilt);stack.Children.Add(lift);
                var sleeve=Place(new WC.Canvas{RenderTransformOrigin=new W.Point(.5,.5),RenderTransform=stack},111,176,362,362);
                var edge=new WS.Rectangle{Width=362,Height=362,RadiusX=21,RadiusY=21,Fill=Ink(247,229,252,163)};
                sleeve.Children.Add(edge);
                cover=new WC.Image{Width=358,Height=358,Stretch=WM.Stretch.UniformToFill,
                    Clip=new WM.RectangleGeometry(new W.Rect(0,0,358,358),19,19)};
                WC.Canvas.SetLeft(cover,2);WC.Canvas.SetTop(cover,2);sleeve.Children.Add(cover);
                LabelAt("S H A D O W    G A R D E N",70,48,450,18,Pearl,true);
                quality=LabelAt("",640,48,570,17,Wisteria,true);
                quality.TextAlignment=W.TextAlignment.Right;
                credit=LabelAt("",575,198,650,22,Honey,true);
                lyric=LabelAt("",572,246,648,64,Pearl,true);
                lyric.Height=181;lyric.TextWrapping=W.TextWrapping.Wrap;lyric.TextTrimming=W.TextTrimming.WordEllipsis;
                upcoming=LabelAt("",575,447,645,32,Mute);
                track=LabelAt("",70,592,850,22,Pearl,true);
                timecode=LabelAt("",941,592,267,20,Wisteria,true);timecode.TextAlignment=W.TextAlignment.Right;
                Place(new WS.Rectangle{Fill=Ink(246,234,255,62),RadiusX=2,RadiusY=2},70,638,1140,4);
                progress=Place(new WS.Rectangle{Fill=new WM.LinearGradientBrush(Wisteria.Color,Honey.Color,0d),RadiusX=2,RadiusY=2},70,638,1,4);
                LabelAt("F11    Fullscreen           Esc    Exit",70,663,800,16,Mute,true);
                root.PreviewKeyDown+=(s,e)=>{
                    if(e.Key==Pointer.Escape || e.Key==Pointer.F11)
                    {
                        e.Handled=true;
                        if(e.Key==Pointer.Escape)Close();else ToggleFull();
                    }
                };
                host.Child=root;
                timer.Interval=40;
                timer.Tick+=delegate{TickScene();};
                Shown+=delegate{if(!disposed){root.Focus();TickScene();if(!disposed)timer.Start();}};
            }
            private void ToggleFull()
            {
                if(!full)
                {
                    former=WindowState;saved=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
                    var display=Screen.FromControl(this);
                    WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;Bounds=display.Bounds;
                }
                else
                {
                    FormBorderStyle=FormBorderStyle.Sizable;Bounds=saved;WindowState=former;
                }
                full=!full;
            }
            protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
            {
                if(keyData==Keys.Escape){Close();return true;}
                if(keyData==Keys.F11){ToggleFull();return true;}
                return base.ProcessCmdKey(ref msg,keyData);
            }
            private static WI.BitmapSource Pixels(Bitmap source)
            {
                var area=new Rectangle(0,0,source.Width,source.Height);
                var data=source.LockBits(area,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
                try
                {
                    var tex=WI.BitmapSource.Create(area.Width,area.Height,96,96,WM.PixelFormats.Pbgra32,null,
                        data.Scan0,data.Stride*area.Height,data.Stride);
                    tex.Freeze();return tex;
                }
                finally{source.UnlockBits(data);}
            }
            private void BuildTextures(int now)
            {
                using var scene=new Bitmap(1280,720,PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(scene))player.DrawStageWorld(g,1280,720,now);
                world.Source=Pixels(scene);
                using var sleeve=new Bitmap(540,540,PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(sleeve))
                {
                    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(player.EclipseCover,0,0,540,540);
                }
                cover.Source=Pixels(sleeve);
            }
            private void TickScene()
            {
                if(disposed)return;
                if(player.IsDisposed || player.controlStopped){Close();return;}
                if(WindowState==FormWindowState.Minimized){timer.Interval=350;return;}
                try
                {
                    int now=player.AudioPosition(),duration=player.AudioDuration();
                    bool playing=player.IsPlaybackActive();
                    bool motion=player.Drift;
                    int tier=WM.RenderCapability.Tier>>16;
                    timer.Interval=!playing?170:!motion?100:tier>0?33:65;
                    string status=tier==0?"SOFTWARE   /   TIER 0":"WPF COMPOSITOR   /   TIER "+tier;
                    if(quality.Text!=status)quality.Text=status;
                    string key=player.trackIdentity+"\n"+player.title+"\n"+player.artist+"\n"+player.safeMode+"\n"+player.reduceMotion+"\n"+player.eclipseStars;
                    if(key!=songKey || priorCover!=player.albumArtwork || previousLayer!=player.stageCache || player.stageCache==null && !player.safeMode && !player.worldFault)
                    {
                        BuildTextures(now);songKey=key;priorCover=player.albumArtwork;previousLayer=player.stageCache;
                    }
                    if(playing || priorPosition<0 || !motion || (!wasPlaying && priorPosition!=now))beatMs=now;
                    priorPosition=now;wasPlaying=playing;
                    double t=motion?beatMs*.001:0;
                    double pulse=playing && motion?player.DirectorPulse(now):0;
                    drift.X=Math.Sin(.22*t)*47;drift.Y=Math.Sin(.26*t)*24;
                    tilt.Angle=Math.Sin(.65*t)*3.5;lift.Y=Math.Sin(t*.85)*14;
                    orbit.Angle=-22+Math.Sin(t*.43)*14;
                    glow.ScaleX=glow.ScaleY=1+Math.Sin(t*1.31)*.055+pulse*.14;
                    for(int i=0;i<sparks.Length;i++)
                    {
                        sparks[i].X=motion?Math.Cos(i+t*.32)*31:0;
                        sparks[i].Y=motion?Math.Sin(i+t*(.46+.09*(i%4)))*51:0;
                    }
                    string song=string.IsNullOrWhiteSpace(player.title)?"Shadow Garden":player.title;
                    string by=string.IsNullOrWhiteSpace(player.artist)?"Now playing":player.artist;
                    track.Text=song+"    /    "+by;
                    credit.Text=by;
                    string main=song,following="";
                    var doc=player.document;int position=player.ReadPosition();
                    if(!player.memoryMode && doc?.IsSynced==true)
                    {
                        int index=player.FindActiveLine(position);
                        if(index>=0 && index<doc.Lines.Count && SignatureLayout.IsSeekable(doc,doc.Lines[index]) &&
                            position<=doc.Lines[index].EndMs+1000)
                        {
                            main=doc.Lines[index].Text;
                            for(int i=index+1;i<doc.Lines.Count;i++)
                                if(SignatureLayout.IsSeekable(doc,doc.Lines[i])){following=doc.Lines[i].Text;break;}
                        }
                    }
                    if(lyric.Text!=main)
                    {
                        lyric.FontSize=main.Length>70?34:main.Length>36?46:main.Length>20?56:64;
                        lyric.Text=main;
                    }
                    if(upcoming.Text!=following)upcoming.Text=following;
                    timecode.Text=StudioTools.Clock(now)+"    /    "+StudioTools.Clock(duration);
                    progress.Width=duration>0?Math.Max(0,Math.Min(1140,1140.0*now/duration)):0;
                }
                catch(Exception)
                {
                    Close();
                    if(!player.controlStopped && !player.IsDisposed)
                    {
                        player.OpenDesktopStage();player.Flash("GPU stage stopped. Try Desktop stage.");
                    }
                }
            }
            protected override void Dispose(bool disposing)
            {
                if(disposing && !disposed)
                {
                    disposed=true;
                    timer.Dispose();
                    if(world!=null)world.Source=null;
                    if(cover!=null)cover.Source=null;
                    if(host!=null && !host.IsDisposed)host.Child=null;
                    priorCover=null;previousLayer=null;
                }
                base.Dispose(disposing);
            }
        }
    }
}
