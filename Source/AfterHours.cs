using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Runtime.InteropServices;
namespace MusicBeePlugin;
public partial class Plugin {
 public sealed partial class KaraokeLyricsControl {
    static readonly Color Night34=Color.FromArgb(10,13,21),Mist34=Color.FromArgb(160,173,197),Ice34=Color.FromArgb(105,231,255),
        White34=Color.FromArgb(247,249,255),Ink34=Color.FromArgb(4,14,24),Slate34=Color.FromArgb(25,31,45);
    static Font Type34(float size,int wt=0)=>new Font(wt==3?"Segoe UI Black":wt==2?"Segoe UI Semibold":wt==1?"Segoe UI Semibold":"Segoe UI",size,wt==2?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    static void Prep34(Graphics g){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
    }
    static void Write34(Graphics g,string value,Font face,Color color,float x,float y,float w,float h,int align=0){
        if(w<=0||h<=0||string.IsNullOrEmpty(value))return;
        using var ink=new SolidBrush(color);
        using var fmt=new StringFormat(StringFormatFlags.NoWrap){LineAlignment=StringAlignment.Center,Alignment=(StringAlignment)align,Trimming=StringTrimming.EllipsisCharacter};
        g.DrawString(value,face,ink,new RectangleF(x,y,w,h),fmt);
    }
    static void Panel34(Graphics g,RectangleF rect,float radius,Color color,Color border=default){
        if(rect.Width<2||rect.Height<2)return;
        using var mask=RoundedRect(rect,Math.Min(radius,Math.Min(rect.Width,rect.Height)*.5f));
        using var ink=new SolidBrush(color);g.FillPath(ink,mask);
        if(border.A!=0){using var edge=new Pen(border);g.DrawPath(edge,mask);}
    }
    static void Cover34(Graphics g,Image image,RectangleF box,float radius,float focus=.5f){
        if(image==null||box.Width<=0||box.Height<=0)return;
        var state=g.Save();
        if(radius>0){using var clip=RoundedRect(box,radius);g.SetClip(clip,CombineMode.Intersect);}
        float zoom=Math.Max(box.Width/image.Width,box.Height/image.Height);
        float w=box.Width/zoom,h=box.Height/zoom;
        g.DrawImage(image,box,new RectangleF((image.Width-w)*.5f,(image.Height-h)*focus,w,h),GraphicsUnit.Pixel);
        g.Restore(state);
        if(radius>0)Panel34(g,box,radius,Color.Transparent,Color.FromArgb(36,255,255,255));
    }
    static void Fade34(Graphics g,RectangleF r,Color a,Color b,float angle=0){
        if(r.Width<1||r.Height<1)return;
        using var ink=new LinearGradientBrush(r,a,b,angle){WrapMode=WrapMode.TileFlipXY};g.FillRectangle(ink,r);
    }
    static void Icon34(Graphics g,string key,float cx,float cy,float size,Color c){
        var old=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(cx,cy);g.ScaleTransform(size/24,size/24);
        using var p=new Pen(c,1.85f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        using var ink=new SolidBrush(c);
        void L(params float[] a){for(int k=0;k+3<a.Length;k+=2)g.DrawLine(p,a[k],a[k+1],a[k+2],a[k+3]);}
        void P(params float[] a){var pts=new PointF[a.Length/2];for(int k=0;k<pts.Length;k++)pts[k]=new PointF(a[k*2],a[k*2+1]);g.FillPolygon(ink,pts);}
        switch(key){
            case "play":P(-6,-9,9,0,-6,9);break;
            case "sound":for(int j=-2;j<=2;j++){float h=new[]{3,6,10,4,7}[j+2];L(j*4,-h,j*4,h);}break;
            case "add":L(-8,0,8,0);L(0,-8,0,8);break;
            case "check":L(-8,1,-2,7,9,-6);break;
            case "close":L(-6,-6,6,6);L(6,-6,-6,6);break;
            case "left":L(3,-7,-4,0,3,7);break;
            case "right":L(-3,-7,4,0,-3,7);break;
            case "down":L(-6,-3,0,3,6,-3);break;
            case "search":g.DrawEllipse(p,-9,-9,13,13);L(3,3,9,9);break;
            case "shuffle":L(-10,6,-6,6,5,-6,10,-6);L(7,-9,10,-6,7,-3);L(-10,-6,-6,-6,-3,-3);L(2,3,5,6,10,6);L(7,9,10,6,7,3);break;
            case "infinity":g.DrawBezier(p,0,0,13,-20,15,20,0,0);g.DrawBezier(p,0,0,-13,-20,-15,20,0,0);break;
            case "screen":using(var path=RoundedRect(new RectangleF(-10,-7,20,14),3))g.DrawPath(p,path);P(-2.5f,-4,4,0,-2.5f,4);break;
            case "deck":for(int i=-1;i<=1;i++){float y=i*7,x=i==0?-3:4;L(-10,y,x-3,y);L(x+3,y,10,y);g.DrawEllipse(p,x-2.5f,y-2.5f,5,5);}break;
            case "list":for(int i=-1;i<=1;i++){L(-9,i*6, i<=0?4:-2,i*6);}L(6,1,6,10);L(1.5f,5.5f,10.5f,5.5f);break;
            case "heart":case "loved":using(var path=new GraphicsPath()){
                path.AddBezier(0,-4,-6,-14,-18,-2,0,9);path.AddBezier(0,9,18,-2,6,-14,0,-4);
                if(key=="loved")g.FillPath(ink,path);else g.DrawPath(p,path);
            }break;
            case "loop":L(2,-10,6,-7,2,-4);L(6,-7,-5,-7);g.DrawArc(p,-10,-7,10,14,90,180);L(-5,7,5,7);g.DrawArc(p,0,-7,10,14,-57,147);break;
            case "full":for(int j=0;j<4;j++){L(-9,-3,-9,-8,-3,-8);g.RotateTransform(90);}break;
            case "float":g.DrawRectangle(p,-10,-8,20,16);g.FillRectangle(ink,-1,-1,9,7);break;
            case "more":for(int j=-1;j<=1;j++)g.FillEllipse(ink,7*j-1.65f,-1.65f,3.3f,3.3f);break;
            case "music":g.DrawEllipse(p,-9,2,7,6);g.DrawEllipse(p,3,0,7,6);L(-2,5,-2,-7,10,-9,10,3);break;
            case "mic":using(var path=RoundedRect(new RectangleF(-4,-10,8,13),4))g.DrawPath(p,path);g.DrawArc(p,-8,-9,16,16,0,180);L(0,7,0,10);break;
            case "phone":using(var path=RoundedRect(new RectangleF(-6,-10,12,20),2))g.DrawPath(p,path);L(-1,7,1,7);break;
            case "disc":g.DrawEllipse(p,-9,-9,18,18);g.DrawEllipse(p,-2,-2,4,4);g.DrawArc(p,-6,-6,12,12,188,70);break;
            case "portrait":g.DrawEllipse(p,-4,-9,8,8);g.DrawArc(p,-8,2,16,13,180,180);break;
            case "album":g.DrawRectangle(p,-9,-9,18,18);g.DrawEllipse(p,-5,-5,3,3);L(-8,6,-2,0,1,3,6,-2,9,1);break;
            default:for(int j=0;j<4;j++){P(0,-11,2,-2,0,0,-2,-2);g.RotateTransform(90);}break;
        }
        g.Restore(old);
    }
    static void Mark34(Graphics g,float x,float y,float height,Color c){
        var old=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(x,y);g.ScaleTransform(height/30,height/30);
        using var brush=new SolidBrush(c);
        for(int i=0;i<3;i++){
            using var path=new GraphicsPath(FillMode.Alternate);
            path.AddPolygon(new[]{new PointF(5,0),new PointF(21,0),new PointF(17,17),new PointF(6,30),new PointF(0,30),new PointF(10,17),new PointF(1,17)});
            path.AddPolygon(new[]{new PointF(9,5),new PointF(15,5),new PointF(13,12),new PointF(7,12)});
            g.FillPath(brush,path);g.TranslateTransform(19,0);
        }
        g.Restore(old);
    }
    sealed class Flat34:Button{
        internal string Glyph;
        internal int Style34;
        internal bool Active;
        bool hover,press;
        public Flat34(){DoubleBuffered=true;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;SetStyle(ControlStyles.SupportsTransparentBackColor,true);BackColor=Color.Transparent;Cursor=Cursors.Hand;}
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=press=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){press=true;Invalidate();base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e){press=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;Prep34(g);
            bool hot=hover||Focused;var primary=Style34==1;
            var tone=!Enabled?Color.FromArgb(94,106,126):primary?Ink34:Active?Ice34:White34;
            Color fill=!Enabled?Color.FromArgb(17,23,34):primary?hot?Color.White:Ice34:hot?Color.FromArgb(53,70,91):Style34==2?Color.FromArgb(178,7,12,24):Slate34;
            var border=hot?Color.FromArgb(199,Ice34):Style34==2?Color.FromArgb(79,White34):Color.FromArgb(32,White34);
            if(Style34!=3||hot||Active)Panel34(g,new RectangleF(1,press?3:1,Width-3,Height-4),Style34==4?9:Height*.5f,Active?Color.FromArgb(25,Ice34):fill,primary?Color.Transparent:border);
            float tw=Text.Length>0?Math.Min(Width-10,g.MeasureString(Text,Font).Width):0;
            bool icon=!string.IsNullOrEmpty(Glyph);
            float offset=icon?(tw>0?24:0):0,cy=Height*.5f+(press?1:-1);
            if(icon)Icon34(g,Glyph,tw==0?Width*.5f:(Width-tw-offset)*.5f+9,cy,18,tone);
            if(tw>0)Write34(g,Text,Font,tone,offset+1,cy-Height*.5f,Width-offset-2,Height,1);
        }
    }
    static Flat34 Act34(Control parent,string text,string glyph,int style,Font font,Action click){
        var b=new Flat34{Text=text,Glyph=glyph,Font=font,Style34=style,AccessibleName=text!=""?text:glyph};
        parent.Controls.Add(b);b.Click+=delegate{click();};return b;
    }
 }
}
