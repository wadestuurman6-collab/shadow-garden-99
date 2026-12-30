using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MusicBeePlugin;
public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private static readonly string[] WorldNames={"Artist universe","Violet islands","Glass rain","Neon highway","Solar caldera","Moonlit lake","My photograph","Rose clouds","Midnight abyss","Iron district","Golden dunes","Blue hour","Silver streets","Chrome metropolis","Scarlet cathedral","Dream reef","Electric storm","Celestial gates","Ghost foundry","Burning ruins","Sunflower fields","Tidal bloom","Coral horizon","Lavender halo","Starlit forest","Velvet coastline","Plasma disco","Island sunset","Orbit station","Obsidian tower","Amethyst orbit","Prism sky","Ember peaks"};
        public sealed class WorldStyle
        {
            public string Name="Afterglow",Photo="";
            public int Scene, Colour, Light=74, Bloom=65, Blur, Speed=55, Count=58, Gravity=33, Motion=65, Lyrics=1;
            public bool Adaptive=true;
            public WorldStyle Copy()=> (WorldStyle)MemberwiseClone();
            private static readonly string[] Artists33={"future","playboi carti","mac miller","the kid laroi","kanye west","$uicideboy$","linkin park","tyler, the creator","sza","frank ocean","ariana grande","taylor swift","lana del rey","doja cat","bad bunny","metro boomin","21 savage","lil uzi vert","coldplay","imagine dragons"};
            public int Kind(string artist)
            {
                if(Scene>0 && Scene<WorldNames.Length)return Scene;
                string a=(artist??"").Trim().ToLowerInvariant();
                if(a.Contains("juice wrld"))return 1;
                if(a.Contains("xxxtentacion"))return 2;
                if(a.Contains("the weeknd"))return 3;
                if(a.Contains("travis scott"))return 4;
                if(a.Contains("lil peep"))return 7;
                if(a.Contains("billie eilish"))return 8;
                if(a.Contains("eminem"))return 9;
                if(a.Contains("post malone"))return 10;
                if(a.Contains("drake"))return 11;
                if(a.Contains("kendrick lamar"))return 12;
                for(int j=0;j<Artists33.Length;j++){
                    string name=Artists33[j];int found=a.IndexOf(name,StringComparison.Ordinal);if(found<0)continue;
                    int end=found+name.Length;
                    if((found==0||!char.IsLetterOrDigit(a[found-1]))&&(end==a.Length||!char.IsLetterOrDigit(a[end])))return j+13;
                }
                if(a.Contains("suicideboys"))return 18;
                if(a=="kanye"||a=="ye")return 17;
                if(a=="" || a=="shadow garden")return 1;
                uint seed=71;foreach(char c in a)seed=unchecked(seed*31+c);
                return (int)(seed%5)+1;
            }
            public Color Accent(int k,Color album)
            {
                if(Colour!=0)return Color.FromArgb(255,Color.FromArgb(Colour));
                if(k>=13&&k<=32)return ColorTranslator.FromHtml(new[]{"#72d4fd","#f83752","#5ee9cd","#2594ff","#ffd274","#90b181","#f76928","#ffd449","#4be6ba","#ff8466","#db93ff","#b8bbff","#da6c92","#fd67c7","#ffb456","#7067fb","#fc394e","#ac60ff","#6bffe4","#ff5b36"}[k-13]);
                if(k>=7 && k<=12)return ColorTranslator.FromHtml(new[]{"#FF86C9","#20DCC6","#C48353","#FBB642","#638BFF","#E4E3EA"}[k-7]);
                var tint=k==1?Color.FromArgb(148,80,255):k==2?Color.FromArgb(253,52,79):k==3?Color.FromArgb(255,60,161):
                    k==4?Color.FromArgb(255,115,42):Color.FromArgb(101,160,255);
                return FlowWordBlend(tint,album,k==2?.06f:.17f);
            }
        }
        private sealed class WorldLayer:IDisposable
        {
            public Bitmap Art;
            public int Kind;
            public Color Accent;
            public bool Missing;
            public void Dispose(){Art?.Dispose();Art=null;}
            // Paint the distant scene once. Camera movement, light, weather and foreground
            // silhouettes are tied to the playback clock in the separate animation pass.
            public WorldLayer(WorldStyle style,int kind,Color album,bool wide)
            {
                Kind=kind;Accent=style.Accent(kind,album);
                int w=wide?1240:680,h=wide?700:1060;
                var sky=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
                try
                {
                    using(var g=Graphics.FromImage(sky))
                    {
                        g.SmoothingMode=SmoothingMode.AntiAlias;
                        var random=new Random(3214+kind);
                        if(kind>=13&&kind<=32)kind=new[]{3,2,8,3,7,9,4,7,8,8,7,2,8,1,8,1,3,1,1,4}[kind-13];
                        var ink=Color.FromArgb(8,5,22);
                        var fire=kind==2?Color.FromArgb(176,177,196):kind==3?Color.FromArgb(255,132,54):kind==4?Color.FromArgb(253,76,16):kind==5?Color.FromArgb(106,189,242):Color.FromArgb(252,115,195);
                        if(kind>=7)fire=Accent;
                        if(kind==12)ink=Color.FromArgb(10,10,10);
                        var horizon=FlowWordBlend(fire,Accent,kind==2?.06f:.33f);
                        Color C(Color a,Color b,float f)=>FlowWordBlend(a,b,Math.Min(1,Math.Max(0,f)));
                        using var fill=new SolidBrush(ink);
                        using var line=new Pen(ink);
                        void Rect(Color c,float x,float y,float dx,float dy){fill.Color=c;g.FillRectangle(fill,x,y,dx,dy);}
                        void Orb(Color c,float x,float y,float radius){fill.Color=c;g.FillEllipse(fill,x-radius,y-radius,2*radius,2*radius);}
                        void Ray(Color c,float x1,float y1,float x2,float y2,float weight=1){line.Color=c;line.Width=weight;g.DrawLine(line,x1,y1,x2,y2);}
                        void Shape(Color c,params PointF[] points){fill.Color=c;g.FillPolygon(fill,points);}
                        float R()=> (float)random.NextDouble();
                        var air=kind==2?Color.FromArgb(106,112,132):C(Accent,Color.FromArgb(21,12,76),.42f);
                        using(var grad=new LinearGradientBrush(new Rectangle(0,0,w,h),ink,air,90f))
                        {
                            grad.InterpolationColors=new ColorBlend{Positions=new[]{0f,.27f,.52f,.68f,.82f,1f},
                                Colors=new[]{ink,C(ink,air,.26f),C(ink,air,.68f),C(horizon,ink,.28f),C(air,ink,.76f),ink}};
                            g.FillRectangle(grad,0,0,w,h);
                        }
                        float horizonY=h*.719f, size=Math.Min(w,h);
                        float sunX=w*(kind==3?.57f:kind==4?.24f:.755f);
                        float sunY=h*(kind==3?.596f:.297f);
                        float radius=size*(kind==3?.142f:kind==2?.083f:.103f);
                        Halo(g,sunX,sunY,radius*4.7f,radius*4.7f,Color.FromArgb(114,Accent));
                        // Thin trails of dust and small, variably bright stars.
                        if(kind!=2)
                        {
                            for(int i=0;i<6100;i++)
                            {
                                float x=w*R(),y=h*(.57f-.45f*x/w+.075f*(float)Math.Sin(x/w*7)+(R()+R()+R()-1.5f)*.17f);
                                float r=R();
                                Rect(Color.FromArgb((int)(14+r*r*65),i%3==0?fire:Color.White),x,y,.6f+r,.6f+r);
                            }
                        }
                        for(int i=0;i<(kind==2?50:1150);i++)
                        {
                            float x=w*R(),y=R()*horizonY,l=R();
                            Orb(Color.FromArgb((int)(50+175*l),i%7==0?horizon:Color.White),x,y,.29f+l*l*1.4f);
                            if(i%47==0){Ray(Color.FromArgb(140,Color.White),x-4,y,x+4,y);Ray(Color.FromArgb(168,Color.White),x,y-7,x,y+7);}
                        }
                        float bloom=style.Bloom/100f;
                        Halo(g,sunX,sunY,radius*2.4f,radius*2.4f,Color.FromArgb((int)(205*bloom),fire));
                        var sun=new RectangleF(sunX-radius,sunY-radius,2*radius,2*radius);
                        using(var disk=new LinearGradientBrush(sun,kind==2?Color.White:Color.FromArgb(255,235,169),horizon,90))
                            g.FillEllipse(disk,sun);
                        if(kind==3)
                        {
                            var state=g.Save();
                            using var clip=new GraphicsPath();clip.AddEllipse(sun);g.SetClip(clip);
                            for(int i=0;i<10;i++)Rect(C(air,ink,.42f),sun.Left,sunY+radius*(i*.117f-.18f),2*radius,1+i*.83f);
                            g.Restore(state);
                        }
                        if(kind==1 || kind==4 || kind==5 || kind==10)
                        {
                            Orb(C(ink,air,.23f),sunX+radius*.09f,sunY-radius*.108f,radius*.965f);
                            var save=g.Save();
                            g.TranslateTransform(sunX,sunY);g.RotateTransform(-22);
                            line.Color=Color.FromArgb(170,255,216,198);line.Width=1.7f;
                            g.DrawArc(line,-radius*1.77f,-radius*.31f,radius*3.54f,radius*.62f,-28,234);
                            line.Width=.8f;g.DrawArc(line,-radius*1.94f,-radius*.36f,radius*3.88f,radius*.72f,-35,241);
                            Orb(Color.White,-radius*1.41f,radius*.184f,3);
                            g.Restore(save);
                        }
                        if(kind==2 || kind==3 || kind==9 || kind==11 || kind==12)
                        {
                            // Individually lit windows in three depth planes, then a road with a common vanishing point.
                            for(int d=0;d<3;d++)
                            {
                                float x=-10;
                                while(x<w)
                                {
                                    float bw=size*(.013f+R()*.053f),height=h*(.043f+R()*.17f)*(1+d*.16f)*(.23f+1.5f*Math.Abs(x/w-.57f));
                                    float roof=horizonY-height;
                                    Color tower=C(ink,air,.40f-.17f*d);
                                    Color lamp=R()<.47?Accent:kind==2?Color.White:Color.FromArgb(73,215,255);
                                    Rect(tower,x,roof,bw,height+2);
                                    if(R()<.35){Rect(tower,x+bw*.32f,roof-13,bw*.3f,15);Ray(tower,x+bw*.5f,roof,x+bw*.5f,roof-34,2);Orb(Accent,x+bw*.5f,roof-35,1.9f);}
                                    for(float u=x+4;u<x+bw-2;u+=6)for(float y=roof+6;y<horizonY-2;y+=8)
                                        if(R()<.47)Rect(Color.FromArgb(45+(int)(R()*140),lamp),u,y,2,3);
                                    if(d==2)Rect(kind==2?Color.FromArgb(90,lamp):lamp,x,roof,1.8f,height);
                                    x+=bw+2;
                                }
                            }
                            Rect(C(ink,air,.09f),0,horizonY,w,h-horizonY);
                            if(kind==2)
                            {
                                // Displaced glints mirror the skyline through sheets of rain.
                                for(int j=0;j<100;j++)
                                {
                                    float x=w*R(),d=.05f+.23f*R();var lamp=j%6==0?Accent:Color.Silver;
                                    for(int k=0;k<39;k++)
                                    {
                                        float t=k/39f,y=horizonY+h*t*d,offset=R()*size*.02f*(.3f+t);
                                        Ray(Color.FromArgb((int)(95*R()*(1-t)),lamp),x-offset,y,x+offset,y,1+2*R());
                                    }
                                }
                                for(int j=0;j<190;j++)
                                {
                                    float x=R()*w,y=horizonY+R()*(h-horizonY);
                                    Ray(Color.FromArgb(40,air),x,y,x+R()*w*.06f,y);
                                }
                                for(int i=0;i<25;i++)
                                {
                                    float x=w*R(),y=h*(.1f+R()*.39f);
                                    Halo(g,x,y,w*.3f,h*.1f,Color.FromArgb(30,7,9,18));
                                }
                            }
                            else
                            {
                            for(int n=-9;n<=9;n++)
                            {
                                float x=w*.57f+n*w*.174f;
                                Ray(Color.FromArgb(n%3==0?224:89,n<0?Accent:fire),w*.57f,horizonY,x,h,1.9f);
                            }
                            for(int n=0;n<38;n++)
                            {
                                float y=horizonY+(h-horizonY)*n*n/1444f;
                                Ray(Color.FromArgb(35,Accent),0,y,w,y);
                            }
                            }
                            Halo(g,w*.57f,horizonY,w*.62f,h*.063f,Color.FromArgb((int)(178*bloom),Accent));
                        }
                        else
                        {
                            for(int d=0;d<4;d++)
                            {
                                float y0=h*(.625f+.057f*d),step=w/196f,noise=0;
                                PointF[] ridge=new PointF[200];
                                ridge[0]=new PointF(0,h);
                                for(int j=0;j<198;j++)
                                {
                                    float u=j/196f;
                                    noise=noise*.91f+(R()-.5f)*.016f;
                                    float v=.029f*(float)Math.Sin(u*16+1.78*d)+.06f*(float)Math.Cos(7*u+d*2)+noise;
                                    ridge[j+1]=new PointF(j*step,y0+h*v);
                                }
                                ridge[199]=new PointF(w+6,h);
                                Shape(C(ink,air,.51f-d*.157f),ridge);
                            }
                            if(kind==1)
                            {
                                void Island(float x,float y,float s)
                                {
                                    var stone=C(ink,air,.15f);
                                    Shape(stone,new PointF(x-s,y),new PointF(x+s,y),new PointF(x+.69f*s,y+s*.27f),new PointF(x+.52f*s,y+s*.30f),
                                        new PointF(x+s*.16f,y+s*.97f),new PointF(x-.05f*s,y+.52f*s),new PointF(x-.31f*s,y+.69f*s),new PointF(x-.63f*s,y+.27f*s));
                                    for(int i=0;i<15;i++)
                                    {
                                        float xx=x+s*(1.72f*R()-.86f),z=s*(R()*.55f+.05f);
                                        for(int m=0;m<3;m++)
                                        {
                                            float dx=z*(.12f+.045f*m),yy=y-m*z*.24f;
                                            Shape(stone,new PointF(xx-dx,yy),new PointF(xx+dx,yy),new PointF(xx,yy-z*.52f));
                                        }
                                    }
                                    Ray(horizon,x-s,y,x+s,y,1.7f);
                                    for(int i=0;i<10;i++)
                                    {
                                        float a=x+s*.52f+i*s*.011f;
                                        Ray(Color.FromArgb(35+(int)(120*R()),Color.FromArgb(130,227,254)),a,y,a+3,y+s*(.7f+1.02f*R()),1.3f);
                                    }
                                    Orb(Color.FromArgb(255,230,160),x-s*.22f,y-5,3);
                                }
                                Island(w*.18f,h*.385f,size*.11f);Island(w*.845f,h*.58f,size*.075f);Island(w*.43f,h*.245f,size*.039f);
                            }
                            if(kind==4)
                            {
                                float x=.72f*w,y=.56f*h;
                                Shape(C(ink,air,.106f),new PointF(x-w*.51f,h*.82f),new PointF(x-w*.13f,y+.073f*h),
                                    new PointF(x-26,y),new PointF(x+28,y),new PointF(x+w*.38f,h*.79f),new PointF(x+w*.35f,h),new PointF(x-w*.51f,h));
                                for(int i=0;i<17;i++)
                                {
                                    float u=(R()-.5f)*52,xx=x+u,yy=y;
                                    for(int j=0;j<21;j++)
                                    {
                                        float next=xx+u*.28f+(R()-.5f)*10,depth=yy+R()*h*.018f;
                                        Ray(Color.FromArgb(197-j*7,fire),xx,yy,next,depth,1+R()*3);
                                        xx=next;yy=depth;
                                    }
                                }
                                Halo(g,x,y,size*.21f,size*.16f,Color.FromArgb((int)(248*bloom),fire));
                                Ray(Color.Gold,x-27,y,x+28,y,3);
                                for(int i=0;i<275;i++)
                                {
                                    float u=R(),xx=x+(R()-.5f)*(size*.26f*u+45);
                                    Orb(Color.FromArgb((int)(224*(1-u)),i%3==0?Color.Gold:fire),xx,y-size*.31f*u,R()*2.4f);
                                }
                                for(int i=0;i<28;i++)
                                {
                                    float u=R(),xx=x+u*u*size*.28f+(R()-.5f)*size*.15f*u;
                                    Halo(g,xx,y-size*.4f*u,size*(.04f+.19f*u),size*(.035f+.09f*u),Color.FromArgb(47,28,9,29));
                                }
                                Halo(g,x,y-7,size*.12f,size*.05f,Color.FromArgb((int)(220*bloom),Color.OrangeRed));
                            }
                            if(kind==5)
                            {
                                Rect(C(ink,air,.19f),0,h*.78f,w,h*.22f);
                                for(int j=0;j<300;j++){float x=w*R(),y=h*(.78f+.22f*R());Ray(Color.FromArgb(20+(int)(R()*54),horizon),x,y,x+R()*55,y);}
                            }
                        }
                        if(kind==7)for(int j=0;j<84;j++)Halo(g,w*R(),h*(.37f+.62f*R()),w*.18f,h*.12f,Color.FromArgb(44,255,191,229));
                        if(kind==8){
                            Rect(Color.FromArgb(177,1,24,34),0,0,w,h);
                            for(int j=0;j<12;j++){float start=w*R();Shape(Color.FromArgb(11,81,243,224),new PointF(start,0),new PointF(start-w*.18f,h),new PointF(start-w*.3f,h));}
                            for(int j=0;j<122;j++){float x=R()*w,y=R()*h,r=R()*5+1;line.Color=Color.FromArgb(84,142,255,229);line.Width=1;g.DrawEllipse(line,x,y,r*2,r*2);}
                        }
                        if(kind==9)for(int j=0;j<6;j++){float x=w*R(),roof=h*(.21f+R()*.23f);Rect(ink,x,roof,18,h);for(int n=0;n<3;n++)Rect(Color.Sienna,x,roof+n*11,18,4);for(int n=0;n<15;n++)Orb(Color.FromArgb(25,49,46,51),x+9+n*3,roof-6-n*6,6+n);}
                        if(kind==10)for(int j=0;j<6;j++)for(int x=0;x<w;x+=3){
                            float y=h*(.58f+j*.078f+.057f*(float)Math.Sin(x*.009+j*1.4));Rect(C(Accent,ink,.28f+j*.127f),x,y,3,h-y);
                        }
                        if(kind==11||kind==12){
                            Rect(Color.FromArgb(245,12,13,24),0,h*.76f,w,h*.24f);
                            for(int j=0;j<320;j++){float x=w*R(),y=h*(.76f+.24f*R());Ray(Color.FromArgb((int)(R()*96),Accent),x,y,x+R()*27,y);}
                            if(kind==12)for(int j=-3;j<4;j++)Ray(Color.Silver,w*.5f,h*.76f,w*(.5f+j*.24f),h,2);
                        }
                        if(kind==6)
                        {
                            try
                            {
                                var file=new FileInfo(style.Photo);
                                if(!file.Exists || file.Length>32*1024*1024)throw new IOException();
                                using var stream=file.OpenRead();
                                using var original=Image.FromStream(stream,false,false);
                                if((long)original.Width*original.Height>24000000 || original.Width>16000 || original.Height>16000)throw new IOException();
                                float zoom=Math.Max(w/(float)original.Width,h/(float)original.Height);
                                g.DrawImage(original,(w-original.Width*zoom)/2,(h-original.Height*zoom)/2,original.Width*zoom,original.Height*zoom);
                            }
                            catch{Missing=true;}
                        }
                        Rect(Color.FromArgb(165-style.Light*145/100,7,4,19),0,0,w,h);
                    }
                    if(style.Blur>0)
                    {
                        float b=1+style.Blur*.25f;
                        var mini=new Bitmap(sky,(int)(w/b),(int)(h/b));
                        sky.Dispose();sky=mini;
                    }
                    Art=sky;
                }
                catch{sky.Dispose();throw;}
            }
        }

        private WorldLayer worldCache,stageCache,departing;
        private string worldKey="",stageKey="";
        private bool worldFault;
        
        private void DropWorlds()
        {
            
            worldCache?.Dispose();stageCache?.Dispose();departing?.Dispose();
            worldCache=stageCache=departing=null;
            worldKey=stageKey="";worldFault=false;
        }
        private WorldLayer GetWorld(bool stage,int w,int h)
        {
            var opt=LiveStyle;
            int k=opt.Kind(artist);
            bool wide=w>h;
            string key=opt.Name+"|"+k+"|"+wide+"|"+skyAccent.ToArgb();
            if(stage)
            {
                if(stageCache==null || stageKey!=key)
                {
                    var created=new WorldLayer(opt,k,skyAccent,wide);
                    stageCache?.Dispose();stageCache=created;stageKey=key;
                }
                return stageCache;
            }
            if(worldCache==null || worldKey!=key)
            {
                var created=new WorldLayer(opt,k,skyAccent,wide);
                worldCache?.Dispose();worldCache=created;worldKey=key;
            }
            return worldCache;
        }
        private void DrawStageWorld(Graphics g,int width,int height,int positionMs)
        {
            if(width<1||height<1||controlStopped)return;
            try
            {
                if(safeMode || worldFault){g.Clear(bg);return;}
                if(paletteDirty)UpdateSky();
                int index=document?.IsSynced==true?FindActiveLine(ReadPosition()):-1;
                scenePhase=Directing?DirectorPhase(positionMs,AudioDuration(),index):"AMBIENT";
                PaintWorld(g,GetWorld(true,width,height),LiveStyle,width,height,positionMs,DirectorPulse(positionMs),true);
            }
            catch{worldFault=true;g.Clear(bg);}
        }
        private bool DrawUniverse(Graphics g,int w,int h)
        {
            if(!RootView.landscapeOn || worldFault || !Directing || w<100 || h<148)return false;
            try
            {
                int index=document?.IsSynced==true?FindActiveLine(ReadPosition()):-1;
                scenePhase=DirectorPhase(eclipseClock,AudioDuration(),index);
                var scene=GetWorld(false,w,h);
                PaintWorld(g,scene,LiveStyle,w,h,eclipseClock,DirectorPulse(eclipseClock),false);
                if(departing!=null && SceneMix<1)
                {
                    ImageFade(g,departing.Art,new RectangleF(0,0,w,h),.86f*(1-SceneMix));
                    using var wash=new SolidBrush(Color.FromArgb((int)(72*(1-SceneMix)),bg));g.FillRectangle(wash,0,0,w,h);
                }
                else if(departing!=null){departing.Dispose();departing=null;}
                return true;
            }
            catch{worldFault=true;return false;}
        }
        private static float Frac(double x)=>(float)(x-Math.Floor(x));
        private static float Kick(float[] e,int ms,out float beat)
        {
            beat=0;
            if(e==null || ms<100 || ms/50>=e.Length)return 0;
            int last=ms/50;
            for(int i=last;i>=Math.Max(2,last-16);i--)
            {
                if(e[i]>.35f && e[i]-Math.Min(e[i-2],e[i-1])>.24f)
                {
                    beat=(ms-50*i)/850f;
                    return e[i]*(1-beat)*(1-beat);
                }
            }
            return 0;
        }
        private void PaintWorld(Graphics g,WorldLayer layer,WorldStyle opt,int w,int h,int pos,float peak,bool stage)
        {
            var save=g.Save();
            try
            {
                bool moving=Drift;
                bool quiet=scenePhase=="BRIDGE"||scenePhase=="QUIET"||scenePhase=="OUTRO";
                bool lift=scenePhase=="REFRAIN"||scenePhase=="CHORUS"||scenePhase=="DROP";
                float phase=0;
                float hit=moving && audioReactive?Kick(RootView.bassPass?.Envelope,pos,out phase):0;
                float motion=moving?opt.Motion*.01f:0;
                double t=moving?pos*.001:0;
                int kind=layer.Kind;
                float depth=motion*(.088f+.038f*(float)Math.Cos(t*.47)+(lift?.034f:0)+.08f*hit);
                float ratio=Math.Max((float)w/layer.Art.Width,(float)h/layer.Art.Height);
                float sw=layer.Art.Width*ratio*(1+depth),sh=layer.Art.Height*ratio*(1+depth);
                float sx=(w-sw)*(.5f+.38f*(float)Math.Sin(t*.187)*motion);
                float sy=(h-sh)*(.5f+.35f*(float)Math.Cos(t*.202)*motion);
                g.InterpolationMode=opt.Blur>0?InterpolationMode.Bilinear:InterpolationMode.Low;
                g.DrawImage(layer.Art,sx,sy,sw,sh);
                float size=Math.Min(w,h);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                Color hue=layer.Accent;
                double speed=.12+opt.Speed*.018;
                double particleTime=t*speed;
                // Ease across a bridge instead of jumping to a different particle position.
                if(quiet && moving && document!=null && document.IsSynced)
                {
                    int i=FindActiveLine(ReadPosition());
                    if(i>=0 && i<document.Lines.Count)
                    {
                        var l=document.Lines[i];
                        double len=Math.Max(1,l.EndMs-l.StartMs),u=Math.Max(0,Math.Min(1,(ReadPosition()-l.StartMs)/len));
                        particleTime+=.64*Math.Sin(u*Math.PI*2)*Math.Min(4500,len)*speed/(2000*Math.PI);
                    }
                }
                using var line=new Pen(hue,1);
                using var fill=new SolidBrush(hue);
                using var midnight=new SolidBrush(Color.FromArgb(stage?28:Math.Min(237,Math.Max(88,backgroundDim-85)),6,3,17));
                g.FillRectangle(midnight,0,0,w,h);
                if(!stage)
                {
                    using var veil=new LinearGradientBrush(new Rectangle(0,0,w,h),Color.Black,Color.Transparent,90f);
                    veil.InterpolationColors=new ColorBlend{Positions=new[]{0f,.20f,.49f,.70f,1f},
                        Colors=new[]{Color.FromArgb(142,6,3,17),Color.FromArgb(22,6,3,17),Color.FromArgb(94,6,3,17),Color.FromArgb(17,6,3,17),Color.FromArgb(215,6,3,17)}};
                    g.FillRectangle(veil,0,0,w,h);
                }
                if(kind==2)
                {
                    float flash=Frac(t/5.3+.38);
                    if(moving && flash<.072f)
                    {
                        float x=w*.23f,y=h*.12f;
                        float brightness=1-flash/.072f;
                        Halo(g,x,y+h*.12f,size*.29f,size*.31f,Color.FromArgb((int)(108*brightness),hue));
                        for(int n=0;n<20;n++)
                        {
                            float u=x+size*(float)Math.Sin(n*37.18)*.054f;
                            line.Color=Color.FromArgb((int)(56*brightness),hue);line.Width=5;
                            g.DrawLine(line,x,y,u,y+h*.018f);
                            line.Color=Color.FromArgb((int)(219*brightness),hue);line.Width=1.85f;
                            g.DrawLine(line,x,y,u,y+h*.018f);
                            if(n==5 || n==12){line.Width=.9f;g.DrawLines(line,new[]{new PointF(x,y),new PointF(x+size*.035f,y+size*.009f),new PointF(x+.06f*size,y+.05f*size)});}
                            x=u;y+=h*.018f;
                        }
                    }
                    for(int i=0;i<10;i++)
                    {
                        float x=w*Frac(.45+i*.347),y=h*Frac(i*.31+.021*particleTime);
                        float d=size*(.01f+.024f*Frac(i*.414));
                        fill.Color=Color.FromArgb(49,i%2==1?hue:Color.White);
                        g.FillPolygon(fill,new[]{new PointF(x,y),new PointF(x+d,y-d*.4f),new PointF(x+.15f*d,y+1.73f*d)});
                    }
                }
                if(kind==4 && moving && RootView.eclipseStars)
                {
                    for(int j=0;j<38;j++)
                    {
                        float u=Frac(particleTime*.43+j*.618);
                        float x=sx+sw*.72f+(float)Math.Sin(j*13.78)*size*(.018f+.122f*u);
                        float y=sy+sh*.56f-size*(.15f+.21f*Frac(j*.612))*u;
                        line.Color=Color.FromArgb((int)(210*(1-u)),j%3==0?Color.Gold:Color.OrangeRed);line.Width=.7f+1.45f*(1-u);
                        g.DrawLine(line,x,y,x+1,y+size*.01f);
                    }
                }
                if(kind==3)
                {
                    for(int j=0;j<12;j++)
                    {
                        float d=Frac(particleTime*.42+j/12f);d*=d;
                        float y=sy+sh*(.719f+d*.32f),x=sx+sw*(.57f+(j%2==1?-.43f:.34f)*d);
                        line.Color=Color.FromArgb(184,j%2==1?hue:Color.Cyan);line.Width=.9f+3*d;
                        g.DrawLine(line,x,y,x+(j%2==1?-1:1)*sw*d*.07f,y+sh*.05f*d);
                    }
                }
                if(RootView.eclipseStars)
                {
                    int total=(int)(opt.Count*(stage?2.25:1.29));
                    for(int i=1;i<=total;i++)
                    {
                        float z=Frac(i*.34858);
                        float x=Frac(i*.618034+.024*Math.Sin(i*2.19+t*.64))*w;
                        float drift=Frac(i*.387+particleTime*(kind==2?.4:.025)*(1+z)*(opt.Gravity-50)/25.0);
                        float y=h*(kind==2 && opt.Gravity<50?1-drift:drift);
                        float fade=(float)Math.Sin(drift*Math.PI);
                        int alpha=(int)(fade*Math.Min(240,68+105*z+54*peak));
                        Color c=Color.FromArgb(alpha,i%3==0?hue:kind==4?Color.Orange:Color.FromArgb(255,231,212));
                        if(kind==7){fill.Color=Color.FromArgb(alpha,255,104,181);float r=1+z*4;for(int petal=0;petal<5;petal++){double theta=petal*1.257+drift*7;g.FillEllipse(fill,x+r*(float)Math.Cos(theta),y+r*(float)Math.Sin(theta),r*1.7f,r*1.5f);}}
                        else if(kind==2||kind==3){line.Color=c;line.Width=.45f+.6f*z;g.DrawLine(line,x,y,x-3,y+h*.026f);}
                        else
                        {
                            float r=.35f+z*z*1.64f+hit;fill.Color=c;
                            g.FillEllipse(fill,x-r,y-r,r*2,r*2);
                            if(z>.92f){line.Width=.85f;line.Color=c;g.DrawLine(line,x-3*r,y,x+3*r,y);g.DrawLine(line,x,y-4*r,x,y+4*r);}
                        }
                    }
                }
                if(moving && kind==1 && RootView.eclipseStars)
                {
                    float u=Frac(t/6.9+.28);
                    if(u<.27f)
                    {
                        float x=(1-u*3.8f)*w,y=(.12f+u*.97f)*h;
                        using var streak=new LinearGradientBrush(new PointF(x,y),new PointF(x+w*.24f,y-h*.061f),Color.FromArgb(211,Color.White),Color.Transparent);
                        using var pen=new Pen(streak,1.5f);g.DrawLine(pen,x,y,x+w*.24f,y-h*.061f);
                    }
                }
                if(moving && opt.Bloom>0)
                {
                    int a=(int)((.26+.3*peak+hit*.46+(lift?.34:0))*opt.Bloom*1.5);
                    Halo(g,0,h*.54f,w*.32f,h*.43f,Color.FromArgb(a,hue));
                    Halo(g,w,h*.54f,w*.32f,h*.43f,Color.FromArgb(a,hue));
                    if(hit>.08f)
                    {
                        float r=size*(.11f+phase*.86f);
                        line.Color=Color.FromArgb((int)(107*hit),hue);line.Width=1.4f;
                        g.DrawEllipse(line,w*.5f-r,h*.51f-r,2*r,2*r);
                    }
                }
            }
            finally{g.Restore(save);}
        }
    }
}
