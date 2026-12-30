using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace MusicBeePlugin;
public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private static void ImageFade(Graphics g,Bitmap source,RectangleF box,float a)
        {
            if(a<=.001f || source==null)return;
            if(a>.999f){g.DrawImage(source,box);return;}
            using var attr=new ImageAttributes();
            attr.SetColorMatrix(new ColorMatrix{Matrix33=a});
            g.DrawImage(source,Rectangle.Round(box),0,0,source.Width,source.Height,GraphicsUnit.Pixel,attr);
        }
        private void DrawChangingCover(Graphics g,RectangleF box)
        {
            g.DrawImage(EclipseCover,box);
            ImageFade(g,outgoingCover,box,1-SceneMix);
        }
        private void DrawChangingTitle(Graphics g,bool slim,float x,float width)
        {
            float progress=SceneMix;
            bool old=progress<.46f;
            float a=old?1-progress/.46f:(progress-.46f)/.54f;
            float dy=(old?a-1:1-a)*7;
            string now=old?outgoingTitle:title;
            string by=old?outgoingArtist:artist;
            DrawHeaderText(g,string.IsNullOrWhiteSpace(now)?"Shadow Garden":now,GardenFont(slim?14:18,true),
                FlowWordBlend(bg,text,a),new RectangleF(x,30+dy,width,29));
            string line=string.IsNullOrWhiteSpace(by)?"After Hours":by;
            if(!old && width>320 && !string.IsNullOrWhiteSpace(RootView.albumName))line+="    /    "+RootView.albumName;
            DrawHeaderText(g,line,GardenFont(10),
                FlowWordBlend(bg,FlowWordBlend(lavender,White34,.38f),a),new RectangleF(x,57+dy,width,20));
        }
        private void DrawStartup(Graphics g,RectangleF box)
        {
            if(!Directing || !Drift || startupMs<=0 || startupMs>=1650)return;
            float f=startupMs/1650f;
            int a=(int)(255*Math.Min(1,(1-f)*4));
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using var shade=new SolidBrush(Color.FromArgb(a,15,8,35));
            g.FillRectangle(shade,box);
            g.TranslateTransform(box.X+box.Width*.5f,box.Y+box.Height*.5f);
            using var pin=new Pen(Color.FromArgb(a,gold),1.4f);
            using var glow=new Pen(Color.FromArgb(a/2,Aurora),5);
            using var silver=new Pen(Color.FromArgb(a,lavender),1.5f);
            for(int j=0;j<6;j++)
            {
                g.RotateTransform(60);
                g.DrawEllipse(silver,-5,-18,10,18);
            }
            g.RotateTransform(f*225);
            g.DrawArc(glow,-21,-21,42,42,10,f*340);
            g.DrawArc(pin,-21,-21,42,42,10,f*340);
            using var spark=new SolidBrush(Color.FromArgb(a,gold));
            g.FillEllipse(spark,18,-2.5f,5,5);
            g.FillEllipse(spark,-2.5f,-2.5f,5,5);
            g.Restore(state);
        }

        private static void Halo(Graphics g,float x,float y,float rx,float ry,Color c)
        {
            if(rx<1 || ry<1)return;
            using var path=new GraphicsPath();
            path.AddEllipse(x-rx,y-ry,rx*2,ry*2);
            using var glow=new PathGradientBrush(path){CenterColor=c,SurroundColors=new[]{Color.FromArgb(0,c)}};
            g.FillPath(glow,path);
        }
        private static PointF[][] terrain;
        private static PointF[][] MakeTerrain()
        {
            var ridges=new PointF[3][];
            var rng=new Random(387);
            for(int l=0;l<3;l++)
            {
                const int n=256;
                float[] y=new float[n+1];
                y[0]=y[n]=.6f;
                for(int stride=n;stride>=2;stride/=2)
                {
                    float noise=(float)Math.Pow(stride/256.0,.69);
                    for(int j=0;j<n;j+=stride)
                        y[j+stride/2]=(y[j]+y[j+stride])*.5f+((float)rng.NextDouble()-.5f)*noise;
                }
                var ridge=new PointF[n+3];
                ridge[0]=new PointF(0,1.015f);
                for(int i=0;i<=n;i++)
                {
                    float x=(float)i/n;
                    float side=(float)Math.Pow(Math.Abs(2*x-1),1.38);
                    float height=Math.Max(.015f,.065f+.58f*side+.31f*y[i]+.06f*(float)Math.Sin(28*x+l*2.8));
                    ridge[i+1]=new PointF(x,1-height*(1-l*.25f));
                }
                ridge[n+2]=new PointF(1,1.015f);
                ridges[l]=ridge;
            }
            return ridges;
        }
        private void DrawLandscape(Graphics g,int w,int h,double seconds)
        {
            if(w<120 || h<225)return;
            if(SceneMix<1)ImageFade(g,outgoingSky,new RectangleF(0,0,w,h),1-SceneMix);
            int index=document?.IsSynced==true?FindActiveLine(ReadPosition()):-1;
            scenePhase=Directing?DirectorPhase(eclipseClock,AudioDuration(),index):"AMBIENT";
            float pulse=DirectorPulse(eclipseClock);
            bool quiet=scenePhase=="QUIET" || scenePhase=="BRIDGE" || scenePhase=="OUTRO" || scenePhase=="BREAK";
            float level=scenePhase=="DROP"?1:scenePhase=="CHORUS" || scenePhase=="REFRAIN"?.84f:scenePhase=="BUILD"?.63f:quiet?.13f:.38f;
            if(!Drift)level=.38f;
            float light=Math.Max(0,Math.Min(1,(255-backgroundDim)/33f));
            if(light<=0)return;
            Color tone=FlowWordBlend(Aurora,quiet && Drift?Color.FromArgb(46,160,244):Color.FromArgb(251,96,186),.25f+level*.24f);
            Color shine=FlowWordBlend(tone,gold,.4f+.36f*level);
            var saved=g.Save();
            try
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                if(Directing && Drift)
                {
                    float u=w*.18f;
                    int intensity=(int)(light*(18+42*level+76*pulse));
                    Halo(g,0,h*.52f,u,h*.49f,Color.FromArgb(intensity,Aurora));
                    Halo(g,w,h*.48f,u,h*.49f,Color.FromArgb(intensity,tone));
                    using var ray=new Pen(Color.FromArgb((int)(light*(25+140*pulse)),shine),1.7f);
                    for(int edge=0;edge<2;edge++)
                    {
                        float y=h*(.54f+.04f*(float)Math.Sin(seconds*1.2+edge*Math.PI));
                        float d=h*(.018f+.08f*pulse);
                        float x=edge==0?1.5f:w-1.5f;
                        g.DrawLine(ray,x,y-d,x,y+d);
                    }
                    if(RootView.eclipseStars)
                    {
                        for(int j=0;j<20;j++)
                        {
                            float s=(float)((j*.414+seconds*(.045+.005*(j%6)))%1);
                            float x=(float)(w*(.09+.075*Math.Sin(21*j+s*4)));
                            float y=h*(.85f-.66f*s);
                            if(j%2==0)x=w-x;
                            ray.Color=Color.FromArgb((int)((35+level*93+pulse*75)*light*Math.Sin(Math.PI*s)),j%3==0?gold:tone);
                            g.DrawLine(ray,x,y,x+.35f,y+1+pulse*3);
                        }
                    }
                }
                if(!RootView.landscapeOn)return;
                float horizon=h-Math.Max(95,Math.Min(h*.28f,LyricsBottom+66));
                float height=Math.Min(245,h*.258f);
                float mx=w*(.825f+.024f*(float)Math.Sin(seconds*.1));
                float my=horizon-height*.59f;
                float radius=Math.Min(36,Math.Min(w*.044f,h*.031f));
                Halo(g,w*.62f,horizon,w*.92f,height*.84f,Color.FromArgb((int)(light*(74+level*38)),tone));
                Halo(g,mx,my,6*radius,4*radius,Color.FromArgb((int)(light*(104+44*level+50*pulse)),shine));
                using var brush=new SolidBrush(Color.FromArgb((int)(light*172),shine));
                using var pen=new Pen(Color.FromArgb((int)(light*70),lavender),1);
                g.FillEllipse(brush,mx-radius,my-radius,radius*2,radius*2);
                brush.Color=Color.FromArgb((int)(light*225),FlowWordBlend(Color.FromArgb(21,13,50),tone,.27f));
                g.FillEllipse(brush,mx-radius*.72f,my-radius*1.22f,radius*1.85f,radius*1.85f);
                for(int j=0;j<2;j++)
                {
                    float r=radius*(1.41f+j*.53f+pulse*.32f);
                    pen.Color=Color.FromArgb((int)(light*(50+50*pulse)/(j+1)),shine);
                    g.DrawEllipse(pen,mx-r,my-r,2*r,2*r);
                }
                terrain??=MakeTerrain();
                for(int l=0;l<3;l++)
                {
                    var state=g.Save();
                    float dx=(float)(w*(-.09+.05*Math.Sin(seconds*(.09+l*.05)+l*1.9)));
                    g.TranslateTransform(dx,horizon-height);g.ScaleTransform(w*1.18f,height);
                    brush.Color=Color.FromArgb((int)(light*(187+l*29)),FlowWordBlend(bg,tone,.29f-l*.13f));
                    g.FillPolygon(brush,terrain[l]);
                    g.Restore(state);
                }
                // Lake and thin bands of reflected moonlight.
                var water=new RectangleF(0,horizon,w,h-horizon);
                using var gradient=new LinearGradientBrush(water,Color.FromArgb((int)(light*175),FlowWordBlend(bg,Aurora,.32f)),Color.FromArgb(238,8,5,19),90);
                g.FillRectangle(gradient,water);
                for(int i=0;i<66;i++)
                {
                    float d=(float)((i*.61803399+seconds*.024)%1);
                    float y=horizon+d*(h-horizon)*.74f;
                    float x=(float)(mx+Math.Sin(i*16.6+seconds*.56)*(.75+d*1.5)*radius);
                    float len=radius*(.24f+.6f*d+.17f*(float)Math.Cos(i*13.3+seconds));
                    pen.Color=Color.FromArgb((int)(light*(1-d)*(53+38*level+42*pulse)),shine);
                    g.DrawLine(pen,x-len,y,x+len,y);
                }
                for(int i=0;i<4;i++)
                {
                    float p=(float)((seconds*.39+i*.25)%1);
                    float r=w*(.03f+.41f*p);
                    pen.Color=Color.FromArgb((int)(light*(1-p)*(36+76*pulse)),lavender);
                    g.DrawEllipse(pen,mx-r,horizon+7+p*38,r*2,3+r*.082f);
                }
            }
            finally{g.Restore(saved);}
        }
        private Bitmap reflectedCover;
        private static Bitmap Mirror(Bitmap source)
        {
            const int size=256, height=64;
            var result=new Bitmap(size,height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(result))
            {
                g.TranslateTransform(0,height);g.ScaleTransform(1,-1);
                g.DrawImage(source,0,0,size,height);
            }
            var data=result.LockBits(new Rectangle(0,0,size,height),ImageLockMode.ReadWrite,result.PixelFormat);
            try
            {
                var scan=new byte[size*4];
                for(int j=0;j<height;j++)
                {
                    IntPtr address=IntPtr.Add(data.Scan0,j*data.Stride);
                    System.Runtime.InteropServices.Marshal.Copy(address,scan,0,scan.Length);
                    float a=.36f*(1-j/(float)height)*(1-j/(float)height);
                    for(int i=0;i<scan.Length;i++)scan[i]=(byte)(scan[i]*a);
                    System.Runtime.InteropServices.Marshal.Copy(scan,0,address,scan.Length);
                }
            }finally{result.UnlockBits(data);}
            return result;
        }

        // Each vertical strip is projected through a pinhole camera. The same projection
        // drives the spine, foil rim and the upside-down, attenuated lake reflection.
        private void DrawFloatingCover(Graphics g,RectangleF box)
        {
            double t=Drift?eclipseClock*.001:0;
            float pulse=DirectorPulse(eclipseClock);
            double yaw=.27*Math.Cos(t*.72)+.065;
            double pitch=-.065+.055*Math.Sin(t*.53);
            float size=box.Width*(.806f+.018f*pulse), cx=box.X+box.Width*.5f;
            float cy=box.Y+box.Height*.46f+(float)Math.Sin(t*1.38)*size*.021f;
            PointF Project(float u,float v)
            {
                double x=u-.5,y=v-.5;
                double z=x*Math.Sin(yaw)+y*Math.Sin(pitch);
                double q=size/(1+z*.61);
                return new PointF(cx+(float)(x*Math.Cos(yaw)*q),cy+(float)((y*Math.Cos(pitch)-x*Math.Sin(yaw)*Math.Sin(pitch))*q));
            }
            var a=Project(0,0);var b=Project(1,0);var c=Project(1,1);var d=Project(0,1);
            float floor=Math.Max(c.Y,d.Y)+5;
            var saved=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Halo(g,cx,cy,size*.88f,size*.8f,Color.FromArgb((int)(105+pulse*68),Aurora));
            using var pen=new Pen(Color.FromArgb(115,lavender),1);
            using var spine=new SolidBrush(FlowWordBlend(Aurora,bg,.64f));
            float offset=(float)(Math.Sin(yaw)*size*.071);
            var edge=offset>0?b:a;var foot=offset>0?c:d;
            g.FillPolygon(spine,new[]{edge,foot,new PointF(foot.X+offset,foot.Y-2),new PointF(edge.X+offset,edge.Y+3)});
            var art=EclipseCover;
            const int slices=48;
            using var filter=new ImageAttributes();
            filter.SetWrapMode(WrapMode.TileFlipXY);
            var map=new PointF[3];
            g.InterpolationMode=InterpolationMode.Bilinear;
            for(int pass=0;pass<2;pass++)
            {
                if(pass==1 && (outgoingCover==null || SceneMix>=1))continue;
                var source=pass==1?outgoingCover:art;
                filter.SetColorMatrix(new ColorMatrix{Matrix33=pass==0?1:1-SceneMix});
                for(int i=0;i<slices;i++)
                {
                    float u=(float)i/slices;
                    map[0]=Project(u,0);map[1]=Project(u+1f/slices,0);map[2]=Project(u,1);
                    map[1].X+=.85f;
                    
                    var rect=new RectangleF(u*source.Width,0,source.Width/(float)slices+.5f,source.Height);
                    g.DrawImage(source,map,rect,GraphicsUnit.Pixel,filter);
                }
            }
            reflectedCover??=Mirror(art);
            map[0]=new PointF(d.X,floor+(floor-d.Y)*.19f);
            map[1]=new PointF(c.X,floor+(floor-c.Y)*.19f);
            map[2]=new PointF(a.X,floor+(floor-a.Y)*.19f);
            filter.SetColorMatrix(new ColorMatrix{Matrix33=SceneMix});
            g.DrawImage(reflectedCover,map,new RectangleF(0,0,reflectedCover.Width,reflectedCover.Height),GraphicsUnit.Pixel,filter);
            g.DrawPolygon(pen,new[]{a,b,c,d});
            using var rim=new Pen(Color.FromArgb(180,gold),1.45f);
            g.DrawLine(rim,a,b);
            g.Restore(saved);
        }
    }
}
