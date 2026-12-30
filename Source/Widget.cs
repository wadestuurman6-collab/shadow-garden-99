using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MusicBeePlugin;
public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private GardenWidget widget;
        private Point? widgetPosition;
        private void ToggleWidget()
        {
            if(controlStopped)return;
            if(widget!=null && !widget.IsDisposed){widget.Close();return;}
            var window=new GardenWidget(this);
            var area=Screen.FromControl(this).WorkingArea;
            window.Location=widgetPosition.HasValue && Screen.FromPoint(widgetPosition.Value).WorkingArea.Contains(new Rectangle(widgetPosition.Value,window.Size))
                ? widgetPosition.Value:new Point(area.Right-window.Width-26,area.Bottom-window.Height-28);
            window.FormClosed+=delegate {widgetPosition=window.Location;if(widget==window)widget=null;};
            widget=window;
            window.Show();
        }
        private sealed class GardenWidget : Form
        {
            private readonly KaraokeLyricsControl player;
            private readonly Timer pulse=new Timer{Interval=80};
            private readonly ToolTip tip=new ToolTip();
            private Point? anchor;
            private Point hover=new Point(-1,-1);
            private string currentTip="";
            private int idle35;
            private void Compact35(bool small){
                if((ClientSize.Height==66)==small)return;
                ClientSize=small?new Size(310,66):new Size(400,178);
                using var cut=RoundedRect(ClientRectangle,small?32:19);
                Region=new Region(cut);
                var area=Screen.FromControl(this).WorkingArea;
                Location=new Point(Math.Max(area.Left,Math.Min(Left,area.Right-Width)),Math.Max(area.Top,Math.Min(Top,area.Bottom-Height)));
                Invalidate();
            }
            protected override void OnMouseEnter(EventArgs e){
                base.OnMouseEnter(e);idle35=0;Compact35(false);
            }
            private static readonly string[] actions={"previous","play","next","favourite","close","pin","seek"};
            private static readonly string[] help={"Previous track","Play or pause","Next track","Save this lyric","Close widget","Stay on top","Seek in this track"};
            private static readonly Rectangle[] buttons={new Rectangle(137,132,36,34),new Rectangle(182,131,36,36),new Rectangle(227,132,36,34),
                new Rectangle(343,132,40,34),new Rectangle(367,5,27,27),new Rectangle(333,5,33,27),new Rectangle(16,111,368,18)};
            public GardenWidget(KaraokeLyricsControl view)
            {
                player=view;Text="Shadow Garden · Now playing";
                AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
                ClientSize=new Size(400,178);ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
                DoubleBuffered=true;TopMost=true;BackColor=Color.FromArgb(14,9,27);
                using var silhouette=RoundedRect(ClientRectangle,19);
                Region=new Region(silhouette);
                pulse.Tick+=delegate{
                    if(player.controlStopped||player.IsDisposed){Close();return;}
                    if(Capture||Bounds.Contains(Cursor.Position))idle35=0;
                    else if(idle35<20)idle35++;
                    Compact35(player.vision.Compact35&&idle35>=18&&!Capture);Invalidate();
                };
                MouseClick+=(s,e)=>{
                    if(e.Button==MouseButtons.Right){
                        player.vision.Compact35=!player.vision.Compact35;player.Save33();
                        currentTip=player.vision.Compact35?"Move away to collapse":"Keep player expanded";
                        tip.Show(currentTip,this,e.X,e.Y,1600);
                    }
                };
                pulse.Start();
                AccessibleName=Text;
            }
            protected override bool ShowWithoutActivation=>true;
            protected override void Dispose(bool disposing)
            {
                if(disposing){pulse.Dispose();tip.Dispose();}
                base.Dispose(disposing);
            }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if(e.KeyCode==Keys.Escape)Close();
                else if(e.KeyCode==Keys.Space)player.PlaybackAction("play");
                else if(e.KeyCode==Keys.Right)player.PlaybackAction("next");
                else if(e.KeyCode==Keys.Left)player.PlaybackAction("previous");
                else if(e.KeyCode==Keys.F)player.SaveFavouriteLyric();
                else {base.OnKeyDown(e);return;}
                e.Handled=e.SuppressKeyPress=true;
            }
            private static int Hit(Point p)=>Array.FindIndex(buttons,r=>r.Contains(p));
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if(e.Button==MouseButtons.Left && Hit(e.Location)<0){anchor=e.Location;Capture=true;}
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                hover=e.Location;
                if(anchor.HasValue && Capture)
                {
                    Point p=Cursor.Position;
                    var screen=Screen.FromPoint(p).WorkingArea;
                    Location=new Point(Math.Max(screen.Left,Math.Min(screen.Right-Width,p.X-anchor.Value.X)),
                        Math.Max(screen.Top,Math.Min(screen.Bottom-Height,p.Y-anchor.Value.Y)));return;
                }
                int i=Hit(hover);
                Cursor=i<0?Cursors.SizeAll:Cursors.Hand;
                string msg=i<0?"Drag to move":help[i];
                if(currentTip!=msg){currentTip=msg;tip.SetToolTip(this,msg);}
                Invalidate();
            }
            protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=new Point(-1,-1);Invalidate();}
            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if(anchor.HasValue){anchor=null;Capture=false;return;}
                if(e.Button!=MouseButtons.Left || player.controlStopped)return;
                int i=Hit(e.Location);if(i<0)return;
                if(i<=2)player.PlaybackAction(actions[i]);
                if(i==3)player.SaveFavouriteLyric();
                if(i==4){Close();return;}
                if(i==5)TopMost=!TopMost;
                if(i==6 && player.AudioDuration()>0)
                    player.SeekAudio((int)(player.AudioDuration()*((e.X-buttons[i].Left)/(double)buttons[i].Width)));
                Invalidate();
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                if(player.controlStopped || player.IsDisposed)return;
                Graphics g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                player.UpdateSky();
                Color accent=player.Aurora;
                int pos=player.AudioPosition(), duration=player.AudioDuration();
                float power=player.DirectorPulse(pos);
                if(ClientSize.Height==66){
                    Prep34(g);g.Clear(Night34);Panel34(g,new RectangleF(1,1,307,63),31,Night34,Color.FromArgb(130,accent));
                    Cover34(g,player.EclipseCover,new RectangleF(10,9,48,48),24);
                    DrawHeaderText(g,player.title??"Shadow Garden",player.GardenFont(11,true),White34,new RectangleF(71,9,179,22));
                    DrawHeaderText(g,player.artist??"",player.GardenFont(9),Mist34,new RectangleF(71,31,184,21));
                    Icon34(g,player.IsPlaybackActive()?"sound":"play",276,32,23,Ice34);
                    if(duration>0){using var arc=new Pen(Ice34,2);g.DrawArc(arc,8,7,52,52,-90,Math.Min(360,360f*pos/duration));}
                    return;
                }
                using var ink=new SolidBrush(Color.FromArgb(18,10,36));
                using var edge=new Pen(Color.FromArgb(110,player.lavender));
                using var rim=RoundedRect(new RectangleF(1,1,398,176),18);
                g.FillPath(ink,rim);
                Halo(g,34,66,260,160,Color.FromArgb((int)(95+80*power),accent));
                g.DrawPath(edge,rim);
                var box=new RectangleF(16,15,86,86);
                var saved=g.Save();
                using(var cut=RoundedRect(box,13)){g.SetClip(cut);player.DrawChangingCover(g,box);}
                g.Restore(saved);
                DrawHeaderText(g,string.IsNullOrWhiteSpace(player.artist)?"SHADOW GARDEN":player.artist,player.GardenFont(8,true),player.lavender,new RectangleF(116,10,212,17));
                DrawHeaderText(g,string.IsNullOrWhiteSpace(player.title)?"Now playing":player.title,player.GardenFont(14,true),Color.White,new RectangleF(116,28,264,25));
                var doc=player.document;int clock=player.ReadPosition();
                int row=doc?.IsSynced==true?player.FindActiveLine(clock):-1;
                string current="Waiting for synced lyrics",next="";
                if(player.memoryMode)current="Memory practice";
                else if(row>=0 && row<doc.Lines.Count)
                {
                    current=doc.Lines[row].Text;
                    for(int i=row+1;i<doc.Lines.Count;++i)
                        if(SignatureLayout.IsSeekable(doc,doc.Lines[i])){next=doc.Lines[i].Text;break;}
                }
                if(!string.IsNullOrEmpty(player.flashMessage))next=player.flashMessage;
                DrawHeaderText(g,current,player.GardenFont(11,true),player.gold,new RectangleF(116,57,266,23));
                DrawHeaderText(g,next,player.GardenFont(9),player.lavender,new RectangleF(116,81,266,20));
                ink.Color=Color.FromArgb(78,player.lavender);g.FillRectangle(ink,16,118,368,3);
                if(duration>0)
                {
                    float w=Math.Max(0,Math.Min(1,pos/(float)duration))*368;
                    ink.Color=player.lavender;g.FillRectangle(ink,16,118,w,3);
                    ink.Color=player.gold;g.FillEllipse(ink,12+w,115.5f,8,8);
                }
                DrawHeaderText(g,StudioTools.Clock(pos)+"   /   "+StudioTools.Clock(duration),player.GardenFont(8),player.lavender,new RectangleF(17,131,115,36));
                for(int i=0;i<6;i++)
                {
                    Rectangle r=buttons[i];
                    Color c=r.Contains(hover)?player.gold:Color.White;
                    if(i==1){ink.Color=c;g.FillEllipse(ink,r);c=BackColor;}
                    if(i<=2)player.DrawPlaybackIcon(g,actions[i],r,c);
                    else DrawHeaderText(g,i==3?"♡":i==4?"×":TopMost?"PIN":"pin",player.GardenFont(i==5?7:15,true),i==5 && TopMost?player.gold:c,r,true);
                }
                if(player.personalSleep!=null)
                {
                    ink.Color=Color.FromArgb((int)(player.personalSleep.Dim*212),3,2,9);
                    g.FillRectangle(ink,ClientRectangle);
                }
            }
        }
    }
}
