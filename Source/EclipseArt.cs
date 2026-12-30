using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MusicBeePlugin;

// The field is generated once at low resolution. Only its viewport and points of light move.
// The record uses a fixed specular reflection and a separately rotating printed label.
internal static class EclipseArt
{
    private static int Channel(double v) => (int)Math.Max(0, Math.Min(255, v));
    private static int Pixel(double r, double g, double b)
        => unchecked((int)0xff000000) | Channel(r) << 16 | Channel(g) << 8 | Channel(b);
    private static double Bell(double x) => Math.Exp(-x*x);
    private static Bitmap Texture(int width, int height, Func<double,double,int> paint)
    {
        var image = new Bitmap(width,height,PixelFormat.Format32bppPArgb);
        var bits = image.LockBits(new Rectangle(0,0,width,height), ImageLockMode.WriteOnly, image.PixelFormat);
        try
        {
            var row = new int[width];
            for (int y=0;y<height;y++)
            {
                double v=(y+.5)/height;
                for (int x=0;x<width;x++) row[x]=paint((x+.5)/width, v);
                Marshal.Copy(row,0,IntPtr.Add(bits.Scan0,y*bits.Stride),width);
            }
        }
        finally { image.UnlockBits(bits); }
        return image;
    }

    public static Color Palette(Bitmap cover, Color fallback)
    {
        if (cover==null) return fallback;
        double best=0;
        Color chosen=fallback;
        // Saturated midtones win over letterboxing, grey skies and white type.
        for(int y=1;y<12;y++) for(int x=1;x<12;x++)
        {
            var c=cover.GetPixel((int)((long)cover.Width*x/12),(int)((long)cover.Height*y/12));
            double score=c.GetSaturation()*(1-Math.Abs(c.GetBrightness()-.5)*1.65);
            if (score<=best || score<.25 || c.A<180) continue;
            best=score;
            int max=Math.Max(1,(int)Math.Max(c.R,Math.Max(c.G,c.B)));
            chosen=Color.FromArgb(54+c.R*190/max,48+c.G*174/max,64+c.B*188/max);
        }
        return chosen;
    }

    public static Bitmap Sky(Color accent, int dim)
    {
        var grain=new Random(77);
        double strength = Math.Min(1.28, Math.Max(0,(255-dim)/35.0));
        return Texture(180,240,(u,v)=>{
            double x=u-.5, y=v-.5;
            double s = Math.Sin(7*u+3*v+Math.Sin(12*v))*.046;
            double ray = v-.47+.32*x+s;
            double ribbon=.27*Bell(ray*6)+.22*Bell(ray*16)+.12*Bell((ray-.06)*27);
            double edge=.11+2.8*x*x;
            double a=strength*(.175*Bell((x+.37)*3)*Bell((y+.24)*3.6)
                +.18*Bell((x-.42)*3.4)*Bell((y-.14)*2.7)+edge*ribbon);
            double b=strength*(.12*Bell((y-.27)*5.5)*Bell((x+.34)*3.2)+.105*Bell((y+.42)*7)*Bell((x-.38)*3.4));
            double f=grain.NextDouble()*2.5;
            return Pixel(7+f+accent.R*a+230*b,5+f+accent.G*a+66*b,16+f+accent.B*a+190*b);
        });
    }

    public static Bitmap Cover()
    {
        var random=new Random(512);
        var bmp=Texture(196,196,(u,v)=>{
            double x=u-.5, y=v-.5, rad=Math.Sqrt(x*x+y*y), d=rad-.286;
            double flare=Bell((x-.207)*13)*Bell((y+.195)*15);
            double light=.45+.38*Math.Cos(Math.Atan2(y,x)+.8);
            double haze=Bell(d*6)*(.5+light)+Math.Exp(-Math.Abs(d)*45)*1.5;
            double rim=Bell(d*230);
            if (d<-.003) haze*=.08;
            int n=random.Next(6);
            return Pixel(10+n+82*haze+190*rim+205*flare,6+n+35*haze+206*rim+175*flare,
                23+n+141*haze+123*rim+75*flare);
        });
        using var g=Graphics.FromImage(bmp);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var p=new Pen(Color.FromArgb(143,255,225,174),1.7f);
        g.DrawLine(p,109,60,166,60);
        g.DrawLine(p,138,34,138,85);
        using var spark=new SolidBrush(Color.FromArgb(255,245,206));
        g.FillEllipse(spark,132,54,12,12);
        for(int i=0;i<85;i++)
        {
            int x=random.Next(196),y=random.Next(196);
            if((x-98)*(x-98)+(y-98)*(y-98)>3500) g.FillEllipse(spark,x,y,i%3+1,1.5f);
        }
        return bmp;
    }

    public static Bitmap Pressing(Color light)
    {
        const int size=500;
        var noise=new Random(139);
        var bmp=Texture(size,size,(u,v)=>{
            double x=2*u-1,y=2*v-1,r=Math.Sqrt(x*x+y*y);
            if (r>1) return 0;
            double q=(x*.56-y*.83)/(r+.001);
            double shine=Bell(q*2.6)*.36+Bell((q+.11)*8)*.25+Bell((q-.14)*14)*.15;
            double grooves=.81+.15*Math.Sin(475*r)+.09*Math.Cos(235*r);
            if (r<.445 || r>.958 || (r>.54 && (r*8)%1<.043)) grooves*=.42;
            double k=shine*grooves;
            double t=9+noise.NextDouble()*3+grooves*4+Math.Sin(r*482)*2;
            if (r>.981) t+=Math.Max(0,17-4100*Math.Abs(r-.991));
            return Pixel(t+light.R*k*.64,t-2+light.G*k*.76,t+8+light.B*k*.8);
        });
        using var g=Graphics.FromImage(bmp);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var groove=new Pen(Color.FromArgb(33,light),1f);
        for(int i=113;i<241;i+=3) g.DrawEllipse(groove,250-i,250-i,2*i,2*i);
        return bmp;
    }
}

public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private Bitmap eclipseSky, eclipseFallback, pressing, printedLabel;
        private Color skyAccent;
        private int skyDim=-1;
        private bool paletteDirty=true;
        private bool UseEclipse => RootView.eclipseEnabled && UseSovereign && !UseSignatureView &&
            !safeMode && themePreset!="White on Black";
        private bool ShowRecord => RootView.recordMode && CanSpin;
        private bool Drift => !reduceMotion && !safeMode && atomicEffects;
        private Bitmap EclipseCover => albumArtwork ?? (eclipseFallback ??= EclipseArt.Cover());
        private int eclipseClock;
        private Color Aurora => FlowWordBlend(purple,skyAccent,.56f);
        private void ClearEclipseArtwork()
        {
            printedLabel?.Dispose(); printedLabel=null;
            reflectedCover?.Dispose(); reflectedCover=null;
            paletteDirty=true;
        }
        private void ReleaseEclipse()
        {
            ClearEclipseArtwork();
            eclipseSky?.Dispose(); eclipseSky=null;
            eclipseFallback?.Dispose(); eclipseFallback=null;
            pressing?.Dispose(); pressing=null;
        }
        private bool lastAlbumMode;
        private int lastAccent;
        private void UpdateSky()
        {
            bool pick=RootView.signatureAlbumColor && dynamicAlbumBackground;
            if (paletteDirty || lastAlbumMode!=pick || lastAccent!=purple.ToArgb())
            {
                bool changed=lastAccent!=purple.ToArgb();
                lastAlbumMode=pick;lastAccent=purple.ToArgb();paletteDirty=false;
                Color next=EclipseArt.Palette(pick ? albumArtwork : null,Color.FromArgb(141,84,251));
                next=DirectorTint(next);
                if (skyAccent!=next || changed)
                {
                    skyAccent=next;
                    eclipseSky?.Dispose(); eclipseSky=null;
                    pressing?.Dispose(); pressing=null;
                }
            }
            if (skyDim!=backgroundDim) { eclipseSky?.Dispose(); eclipseSky=null;skyDim=backgroundDim; }
            eclipseSky ??= EclipseArt.Sky(Aurora,skyDim);
        }
        private void DrawEclipseSky(Graphics g)
        {
            UpdateSky();
            eclipseClock=AudioPosition();
            int w=ClientSize.Width,h=ClientSize.Height;
            if(DrawUniverse(g,w,h))return;
            double t=Drift?eclipseClock*.001:0;
            float peak=Drift && audioReactive ? Math.Max(0,Math.Min(1,audioPeak)) : 0;
            var old=g.InterpolationMode;
            g.InterpolationMode=InterpolationMode.Bilinear;
            float x=(float)(w*(.07+.055*Math.Sin(t*.18))), y=(float)(h*(.065+.047*Math.Cos(t*.14)));
            g.DrawImage(eclipseSky,-x,-y,w*1.16f,h*1.16f);
            g.InterpolationMode=old;
            DrawLandscape(g,w,h,t);
            if (!RootView.eclipseStars) return;
            int n=Math.Min(116,Math.Max(32,w*h/6400));
            using var star=new SolidBrush(Color.White);
            using var pen=new Pen(gold);
            for(int i=1;i<=n;i++)
            {
                float u=(float)((i*.61803398875 + .013*Math.Sin(i+t*.25))%1);
                float v=(float)((i*.36787944117 + 1.0 - (t*(.0018+.0006*(i%4)))%1)%1);
                float depth=(float)(.64+.35*Math.Cos(i*7.01+t*.96));
                float cx=u*w,cy=v*h;
                float a=Math.Abs(u-.5f)*2;
                int opacity=(int)Math.Min(225,(43+142*a*a+72*peak)*depth);
                float r=.6f+depth*(i%9==0?1.05f:.36f)+peak*.6f;
                star.Color=Color.FromArgb(opacity,i%4==0 ? gold : lavender);
                g.FillEllipse(star,cx-r,cy-r,r+r,r+r);
                if(i%9==0 && a>.46)
                {
                    pen.Color=star.Color;
                    g.DrawLine(pen,cx-2*r,cy,cx+2*r,cy);
                    g.DrawLine(pen,cx,cy-3*r,cx,cy+3*r);
                }
            }
        }

        private void DrawRecord(Graphics g, RectangleF box)
        {
            pressing ??= EclipseArt.Pressing(FlowWordBlend(Aurora,Color.White,.38f));
            if (printedLabel==null)
            {
                printedLabel=new Bitmap(210,210,PixelFormat.Format32bppPArgb);
                using var label=Graphics.FromImage(printedLabel);
                label.InterpolationMode=InterpolationMode.HighQualityBicubic;
                label.DrawImage(EclipseCover,new Rectangle(0,0,210,210));
            }
            float d=box.Width, cx=box.X+d/2, cy=box.Y+d/2;
            using var ring=new Pen(Color.FromArgb(80,Aurora),1.3f);
            using var border=new Pen(Color.FromArgb(95,lavender),1f);
            using var progress=new Pen(gold,2.3f);
            using var hole=new SolidBrush(Color.FromArgb(12,7,19));
            using var ticks=new Pen(Color.FromArgb(86,lavender),1.1f);
            float spin=Drift?(eclipseClock%12000)*.03f:0;
            var previous=g.InterpolationMode;
            g.InterpolationMode=InterpolationMode.Bilinear;
            g.DrawImage(pressing,box);
            g.InterpolationMode=previous;
            g.DrawEllipse(border,box);
            var track=RectangleF.Inflate(box,9,9);
            g.DrawEllipse(ring,track);
            int duration=AudioDuration();
            if(duration>0) g.DrawArc(progress,track,-90,Math.Min(360,360f*eclipseClock/duration));
            var state=g.Save();
            try
            {
                g.TranslateTransform(cx,cy);
                for(int j=0;j<60;j++)
                {
                    g.DrawLine(ticks,0,-d/2-15,0,-d/2-(j%5==0?21:17));
                    g.RotateTransform(6);
                }
                g.RotateTransform(spin);
                float r=d*.202f;
                using var path=new GraphicsPath();
                path.AddEllipse(-r,-r,2*r,2*r);
                var labelState=g.Save();
                g.SetClip(path,CombineMode.Intersect);
                g.DrawImage(printedLabel,-r,-r,2*r,2*r);
                g.Restore(labelState);
                g.DrawPath(border,path);
                g.DrawEllipse(ring,-r-4,-r-4,2*r+8,2*r+8);
                g.FillEllipse(hole,-4,-4,8,8);
                g.DrawEllipse(border,-4,-4,8,8);
                g.DrawLine(progress,0,-r-5,0,-r-8);
            }
            finally { g.Restore(state); }
        }

        private LyricLine vinylLine;
        private Font vinylFont;
        private float vinylWidth;
        private System.Collections.Generic.List<WordLayout> vinylRuns;
        private bool DrawVinylWords(Graphics g,LyricLine line,RectangleF region,Font font,int time)
        {
            if (!RootView.animatedWordFlow || !LyricTimeline.IsSinging(line,time)) return false;
            using var sf=TypographicFormat();
            if (line!=vinylLine || vinylFont!=font || region.Width!=vinylWidth)
            {
                vinylLine=line; vinylFont=font; vinylWidth=region.Width;
                vinylRuns=FlowWordsCoverText(line) && (SignatureLayout.HasExactWords(line)||UseAnimatedWordFlow(line))
                    ? LayoutWords(g,line.Words,font,sf,region.Width,0,0) : null;
            }
            if (vinylRuns==null || vinylRuns.Count==0) return false;
            float total=vinylRuns[vinylRuns.Count-1].Bounds.Bottom;
            if (total>region.Height || vinylRuns.Exists(r=>r.Bounds.Left<0)) return false;
            var state=g.Save();
            try
            {
                g.TranslateTransform(region.X,region.Y+(region.Height-total)*.5f);
                foreach(var run in vinylRuns)
                    DrawFlowMotionWord(g,run.Word,font,run.Bounds,sf,time,true,true,lavender);
            }
            finally {g.Restore(state);}
            return true;
        }

        private void DrawVinylScene(Graphics g, bool empty)
        {
            hits.Clear();
            float w=LyricsCanvasWidth, top=LyricsTop, h=ClientSize.Height-top-LyricsBottom;
            float split=empty?DrawPortrait34(g,true):0;
            if(split>=w && empty)return;
            w-=split;
            float caption=Math.Min(132,Math.Max(78,h*.23f));
            float d=Math.Min(478,Math.Min(w-78,h-caption-63));
            if (d<88) { if(empty) DrawEmpty(g); else DrawLyrics(g,ReadPosition());return; }
            float cy=top+(h-caption)*.5f;
            var box=new RectangleF(split+(w-d)*.5f,cy-d*.5f,d,d);
            if(RootView.sleeveMode) DrawFloatingCover(g,box); else DrawRecord(g,box);
            float lineTop=cy+d*.5f+32;
            float space=top+h-lineTop;
            int lyric=ReadPosition();
            int index=empty || !document.IsSynced ? -1 : FlowSungFocus(lyric);
            bool timed=index>=0 && index<document.Lines.Count && SignatureLayout.IsSeekable(document,document.Lines[index]);
            string first=timed?document.Lines[index].Text:title;
            string second=empty?message:artist;
            if(timed)
            {
                second="";
                for(int i=index+1;i<document.Lines.Count;i++)
                    if(SignatureLayout.IsSeekable(document,document.Lines[i])) {second=document.Lines[i].Text; break;}
            }
            if(string.IsNullOrWhiteSpace(first)) first="Shadow Garden";
            if(empty && string.IsNullOrWhiteSpace(second)) second="Waiting for a track";
            using var center=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,
                Trimming=StringTrimming.EllipsisWord,FormatFlags=StringFormatFlags.LineLimit };
            using var bright=new SolidBrush(text);
            using var dim=new SolidBrush(lavender);
            float main=Math.Min(90,space*.67f);
            Font f=GardenFont((float)Math.Round(Math.Min(23,Math.Max(13,w/26))),true);
            if(g.MeasureString(first,f,(int)w-44).Height>main) f=GardenFont(12.5f,true);
            RectangleF line=new RectangleF(split+20,lineTop,w-40,main);
            if(!timed || !DrawVinylWords(g,document.Lines[index],line,f,lyric))
                g.DrawString(first,f,bright,line,center);
            if (timed) hits.Add(new LineHit(line,document.Lines[index].StartMs));
            DrawHeaderText(g,second??"",GardenFont(10),dim.Color,new RectangleF(split+20,line.Bottom,w-40,Math.Min(32,space-main)),true);
        }
    }
}

