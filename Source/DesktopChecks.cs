using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using MusicBeePlugin;
using View=MusicBeePlugin.Plugin.KaraokeLyricsControl;

// Only the studio preview and off-screen bitmaps are exercised. Never creates a real
// wallpaper surface, launches a full-screen display or changes a Windows setting.
static class DesktopChecks
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static int checks,clock=4100,seeks;
    static bool playing=true;
    static object Get(object o,string name)=>o.GetType().GetField(name,Flags).GetValue(o);
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Flags).SetValue(o,value);
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Flags).Invoke(o,args);
    static void Check(bool good,string text)
    {
        if(!good)throw new InvalidOperationException(text);
        Console.WriteLine("PASS "+text);checks++;
    }
    static Plugin.LyricsDocument Sample()
    {
        var doc=new Plugin.LyricsDocument{IsSynced=true,HasTrueWordTiming=true,Source="Scene demo"};
        string[] lines={"Violet tide","Stay a little longer","[Bridge]","Let the tide come in","Midnight on the pier"};
        for(int i=0;i<lines.Length;i++)
        {
            var line=new Plugin.LyricLine{Text=lines[i],StartMs=i*3000,EndMs=(i+1)*3000};
            var words=line.Text.Split(' ');
            for(int j=0;j<words.Length;j++)
                line.Words.Add(new Plugin.LyricWord{Text=words[j]+(j+1<words.Length?" ":""),StartMs=line.StartMs+3000*j/words.Length,
                    EndMs=line.StartMs+3000*(j+1)/words.Length});
            doc.Lines.Add(line);
        }
        return doc;
    }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            var api=new Plugin.MusicBeeApiInterface{Player_GetPosition=()=>clock,NowPlaying_GetDuration=()=>15000,
                Player_GetPlayState=()=>playing?Plugin.PlayState.Playing:Plugin.PlayState.Paused,Player_SetPosition=ms=>{seeks++;return true;}};
            string dir=Path.Combine(Path.GetTempPath(),"desktop-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            using var host=new Form{ClientSize=new Size(460,820),ShowInTaskbar=false,Opacity=0,
                StartPosition=FormStartPosition.Manual,Location=new Point(-11000,-11000)};
            using var view=new View(api){CacheFolder=dir,Dock=DockStyle.Fill};
            host.Controls.Add(view);host.Show();((Timer)Get(view,"timer")).Stop();
            foreach(var name in new[]{"cinematicMode","studioChrome","sovereignDisplay","lyricsFlow","dynamicAlbumBackground","atomicEffects"})Set(view,name,true);
            foreach(var name in new[]{"safeMode","signatureStyle","reduceMotion","audioReactive"})Set(view,name,false);
            view.SetTrackIdentity("demo");view.SetTrackHeader("Shadow Garden","Violet Tide");view.SetLyrics(Sample());
            var type=typeof(View).GetNestedType("DesktopStage",BindingFlags.NonPublic);
            using var studio=(Form)Activator.CreateInstance(type,view);
            studio.Opacity=0;studio.Location=new Point(-15000,-15000);studio.ShowInTaskbar=false;
            studio.Show();((Timer)Get(studio,"beat")).Stop();
            var displays=(ComboBox)Get(studio,"screens");
            Check(displays.Items.Count>=1 && displays.SelectedIndex==0,"An explicit display is selected");
            Check(!(bool)Get(studio,"active") && ((List<Control>)Get(studio,"outputs")).Count==0,"No surface opens without Start");
            Check((string)Get(studio,"line")=="Stay a little longer" && (string)Get(studio,"next")=="Let the tide come in","Synced lyrics skip headings");
            float p=(float)Get(studio,"progress");
            Check(p>.2f && p<.6f,"Karaoke reveal uses word-level timing");
            var modes=(Button[])Get(studio,"modes");
            Check(modes.Length==4 && modes.All(b=>!string.IsNullOrEmpty(b.Text)),"Four stage modes available");
            var modeType=type.GetNestedType("Mode",BindingFlags.NonPublic);
            var boundsMethod=type.GetMethod("OverlayBounds",BindingFlags.NonPublic|BindingFlags.Static);
            var left=new Rectangle(-1920,-300,1920,1050);
            var glass=(Rectangle)boundsMethod.Invoke(null,new object[]{left});
            Check(left.Contains(glass) && glass.Width>1300 && glass.Bottom<left.Bottom,"Transparent captions fit a left-hand monitor");
            Bitmap Render(string target,int width,int height,bool sample=true)
            {
                var bmp=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
                using var g=Graphics.FromImage(bmp);
                Call(studio,"PaintOutput",g,bmp.Size,Enum.Parse(modeType,target),sample);
                return bmp;
            }
            void Save(Bitmap b,string name)=>b.Save(Path.Combine(args[0],name+".png"),ImageFormat.Png);
            using(var preview=new Bitmap(studio.Width,studio.Height))
            {studio.DrawToBitmap(preview,new Rectangle(0,0,preview.Width,preview.Height));Save(preview,"DesktopStage");}
            foreach(string output in Enum.GetNames(modeType))
            {
                Call(studio,"SelectMode",(int)Enum.Parse(modeType,output));
                using var bmp=Render(output,1120,630);
                var pixels=new HashSet<int>();
                for(int y=0;y<bmp.Height;y+=7)for(int x=0;x<bmp.Width;x+=7)pixels.Add(bmp.GetPixel(x,y).ToArgb());
                Check(pixels.Count>25 && !(bool)Get(studio,"active"),output+" renders offline without launching a display");
                Save(bmp,"Stage"+output);
            }
            using(var portrait=Render("Concert",480,900))
                Save(portrait,"ConcertPortrait");
            Check(!(bool)Get(studio,"landscapeUnavailable"),"Shared scenery renders normally");
            using(var caption=Render("Lyrics",960,158,false))
            {
                var key=caption.GetPixel(0,0);
                int pixels=0;
                for(int y=1;y<caption.Height;y+=2)for(int x=1;x<caption.Width;x+=2)if(caption.GetPixel(x,y)!=key)pixels++;
                Check(key==Color.FromArgb(1,1,2) && pixels>150 && pixels<caption.Width*caption.Height/5,"Glass lyrics preserve a transparent background");
            }
            var shared=Get(studio,"shared");
            clock=10150;Call(studio,"ReadFrame");
            using(Render("Artwork",480,270)){}
            Check(ReferenceEquals(Get(studio,"shared"),shared) && (string)Get(studio,"line")=="Let the tide come in","Display changes reuse scene memory and follow host seeks");
            Set(view,"memoryMode",true);Call(studio,"ReadFrame");
            Check((string)Get(studio,"line")=="Violet Tide" && (string)Get(studio,"next")=="Shadow Garden","Memory practice hides both lyric lines");
            Set(view,"memoryMode",false);
            view.SetLoading("New track");Call(studio,"ReadFrame");
            Check((string)Get(studio,"line")=="Violet Tide" && (float)Get(studio,"progress")==0,"Track changes clear karaoke timing");
            Set(view,"desktopStage",studio);
            Call(view,"StopDesktopStage");
            Check(studio.IsDisposed && Get(view,"desktopStage")==null && Get(studio,"shared")==null,"Shutdown frees stage and cached scenery");
            Check(seeks==0,"Display rendering never seeks MusicBee");
            view.Stop();
            Console.WriteLine("Desktop checks passed: "+checks);
            return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
