using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace MusicBeePlugin;
public partial class Plugin {
 public sealed partial class KaraokeLyricsControl {
    // One pending local decode and one pre-scaled still per view. No network or I/O in Paint.
    string subject34;
    Task<Bitmap> portrait34;
    Bitmap still34;
    bool wide34;
    Bitmap source34;
    void Forget34(){
        var old=portrait34; portrait34=null;subject34=null;
        if(old!=null)old.ContinueWith(t=>{if(t.Status==TaskStatus.RanToCompletion)t.Result?.Dispose();});
        ClearStill34();
    }
    void ClearStill34(){still34?.Dispose(); still34=null;source34=null;}
    void Load34(){
        if(controlStopped || IsDisposed)return;
        string subject=Artist999(artist);
        if(subject34==subject)return;
        Forget34();subject34=subject;
        if(subject.Length==0)return;
        var read=Task.Run(()=>Still999(PortraitPath(subject),980));
        portrait34=read;
        read.ContinueWith(t=>{
            try{if(IsHandleCreated && !IsDisposed)BeginInvoke(new Action(()=>{if(portrait34==t)Invalidate();}));}
            catch(InvalidOperationException){}
        });
    }
    static readonly Color Shade34=Color.FromArgb(6,11,22);
    void Bake34(Bitmap photo,int w,int h,bool wide){
        if(still34!=null&&still34.Width==w&&still34.Height==h&&source34==photo&&wide34==wide)return;
        ClearStill34();wide34=wide;source34=photo;
        still34=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(still34);
        Prep34(g);
        if(wide){
            var box=new RectangleF(1,1,w-2,h-2);
            using(var clip=RoundedRect(box,Math.Min(30,w*.07f))){
                g.SetClip(clip);Cover34(g,photo,box,0,.37f);
                Fade34(g,new RectangleF(0,h*.41f,w,h*.59f),Color.FromArgb(0,Shade34),Shade34,90);
                Fade34(g,new RectangleF(0,h*.62f,w,h*.38f),Color.FromArgb(0,Shade34),Color.FromArgb(210,Shade34),90);
                Fade34(g,new RectangleF(0,0,w,h*.32f),Color.FromArgb(126,Shade34),Color.FromArgb(0,Shade34),90);
            }
            g.ResetClip();
            Panel34(g,box,Math.Min(30,w*.07f),Color.Transparent,Color.FromArgb(65,White34));
        }else{
            Cover34(g,photo,new RectangleF(0,0,w,h),0,.36f);
            Fade34(g,new RectangleF(0,0,w,h),Color.FromArgb(120,Shade34),Color.FromArgb(224,Shade34),90);
            // Pre-multiply once per size, keeping both the stars and adjacent lyrics readable.
            g.Dispose();
            var bounds=new Rectangle(0,0,w,h);
            var data=still34.LockBits(bounds,ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
            try{
                byte[] row=new byte[w*4];
                for(int y=0;y<h;y++){
                    float v=y/(float)h;
                    int a=(int)(249*Math.Min(1,Math.Min(v/.21f,(1-v)/.64f)));
                    var line=IntPtr.Add(data.Scan0,y*data.Stride);
                    System.Runtime.InteropServices.Marshal.Copy(line,row,0,row.Length);
                    for(int i=0;i<row.Length;i++)row[i]=(byte)((row[i]*a+127)/255);
                    System.Runtime.InteropServices.Marshal.Copy(row,0,line,row.Length);
                }
            }finally{still34.UnlockBits(data);}
        }
    }
    bool UsePortraitStage34=>UseEclipse && Directing && RootView.vision.Portraits && RootView.landscapeOn && !RootView.memoryMode &&
        !UseSongMap && !backgroundEnabled && LiveStyle.Scene==0 && lyricsFlow;
    float DrawPortrait34(Graphics g,bool waiting=false){
        if(parentPanel!=null && (!RootView.showFullscreenArtwork || RootView.immersiveArtPicture?.IsDisposed==false))return 0;
        if(!UsePortraitStage34||ClientSize.Width<278||ClientSize.Height-LyricsTop-LyricsBottom<285)return 0;
        if(subject34==null)Load34();
        var photo=portrait34?.Status==TaskStatus.RanToCompletion?portrait34.Result:null;
        int w=ClientSize.Width,h=(int)(ClientSize.Height-LyricsTop-LyricsBottom);
        bool wide=w>=846&&h>=346;
        if(waiting&&(photo==null||RootView.recordMode||RootView.sleeveMode||h<356))return 0;
        if(!wide&&!waiting){
            if(photo!=null&&h>=w*.72f){
                int ph=Math.Min((int)(w*.99f),(int)(h*.74f));
                Bake34(photo,w,ph,false);
                g.DrawImageUnscaled(still34,0,(int)LyricsTop);
            }
            return 0;
        }
        if(photo==null&&albumArtwork==null)return 0;
        int pad=Math.Max(22,(int)(w*.032f));
        float percent=parentPanel==null?.366f:Math.Max(.22f,RootView.fullscreenArtPercent*.01f);
        int panel=Math.Min(780,Math.Min(h-34,(int)(w*percent)));
        int tall=photo!=null?Math.Min(h-32,(int)(panel*1.29f)):panel;
        if(!wide){
            panel=Math.Min(w-40,Math.Min(600,h-64));
            pad=(w-panel)/2;tall=Math.Min(h-54,(int)(panel*1.29f));
        }
        int top=(int)LyricsTop+(h-tall-(wide?0:38))/2;
        float split=wide?panel+pad*1.55f:w;
        if(!wide)DrawHeaderText(g,message??"",GardenFont(10),White34,new RectangleF(21,top+tall+9,w-42,26),true);
        var save=g.Save();
        try {
            Prep34(g);
            if(photo==null){
                Cover34(g,albumArtwork,new RectangleF(pad,top,panel,tall),24);
                return split;
            }
            Bake34(photo,panel,tall,true);
            for(int i=3;i>0;i--)Panel34(g,new RectangleF(pad-i*3,top+5-i*3,panel+6*i,tall+6*i),32,Color.FromArgb(26,0,0,0));
            g.DrawImageUnscaled(still34,pad,top);
            float edge=panel*.063f,tx=pad+edge,ty=top+edge,inner=panel-2*edge;
            bool juice=subject34=="Juice WRLD";
            float seal=Math.Min(38,panel*.069f);
            if(juice) Mark34(g,tx,ty,seal,White34);
            else Icon34(g,"sound",tx+seal*.5f,ty+seal*.5f,seal,White34);
            float stamp=panel*.032f;
            using var caption=Type34(Math.Min(17,stamp),1);
            Write34(g,IsPlaybackActive()?"O N   A I R":"P A U S E D",caption,White34,tx,ty,inner,seal,2);
            float side=Math.Min(91,panel*.14f),baseY=top+tall-edge-side;
            using var strong=Type34(Math.Min(27,panel*.052f),2);
            using var small=Type34(Math.Min(19,panel*.038f),0);
            float infoX=tx;
            if(albumArtwork!=null){
                Cover34(g,albumArtwork,new RectangleF(tx,baseY,side,side),9);
                infoX+=side+edge*.55f;
            }
            string album=RootView.albumName;
            float rest=tx+inner-infoX;
            Write34(g,title,strong,White34,infoX,baseY-1,rest,string.IsNullOrWhiteSpace(album)?side:side*.57f);
            Write34(g,album,small,Color.FromArgb(197,218,238),infoX,baseY+side*.51f,rest,side*.5f);
            float size=Math.Min(82,panel*.119f);
            string name=subject34.ToUpperInvariant();
            using var probe=Type34(size,3);
            float fitted=Math.Max(size*.55f,Math.Min(size,size*inner/Math.Max(1,g.MeasureString(name,probe).Width)));
            using var headline=Type34(fitted,3);
            Write34(g,name,headline,White34,tx-panel*.01f,baseY-edge*.6f-size*1.33f,inner+panel*.02f,size*1.35f);
            return split;
        }finally{g.Restore(save);}
    }
 }
}
