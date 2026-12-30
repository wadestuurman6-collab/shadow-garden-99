using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using MusicBeePlugin;
using View=MusicBeePlugin.Plugin.KaraokeLyricsControl;

static class GpuChecks
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static int checks,clock=4120,seeks;
    static bool playing=true;
    static object Get(object o,string name)=>o.GetType().GetField(name,Flags).GetValue(o);
    static object Read(object o,string name)=>o.GetType().GetProperty(name,Flags).GetValue(o,null);
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Flags).SetValue(o,value);
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Flags).Invoke(o,args);
    static void Check(bool good,string text)
    {
        if(!good)throw new InvalidOperationException(text);
        Console.WriteLine("PASS "+text);checks++;
    }
    static void SavePreview(Form scene,string path)
    {
        var visual=Get(scene,"canvas");
        Call(visual,"UpdateLayout");
        var assembly=Get(scene,"drift").GetType().Assembly;
        Type T(string part)=>assembly.GetType("System.Windows.Media."+part,true);
        var format=T("PixelFormats").GetProperty("Pbgra32").GetValue(null,null);
        var bitmap=Activator.CreateInstance(T("Imaging.RenderTargetBitmap"),1280,720,96d,96d,format);
        Call(bitmap,"Render",visual);
        var encoder=Activator.CreateInstance(T("Imaging.PngBitmapEncoder"));
        var frame=T("Imaging.BitmapFrame").GetMethod("Create",new[]{T("Imaging.BitmapSource")}).Invoke(null,new[]{bitmap});
        var frames=Read(encoder,"Frames");
        Call(frames,"Add",frame);
        using(var file=File.Create(path))Call(encoder,"Save",file);
    }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            var api=new Plugin.MusicBeeApiInterface{Player_GetPosition=()=>clock,NowPlaying_GetDuration=()=>15000,
                Player_GetPlayState=()=>playing?Plugin.PlayState.Playing:Plugin.PlayState.Paused,Player_SetPosition=ms=>{seeks++;return true;}};
            string dir=Path.Combine(Path.GetTempPath(),"gpu-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            using var host=new Form{ClientSize=new Size(460,820),ShowInTaskbar=false,Opacity=0,
                StartPosition=FormStartPosition.Manual,Location=new Point(-11000,-11000)};
            using var view=new View(api){CacheFolder=dir,Dock=DockStyle.Fill};
            host.Controls.Add(view);host.Show();((Timer)Get(view,"timer")).Stop();
            foreach(var name in new[]{"cinematicMode","studioChrome","sovereignDisplay","lyricsFlow","dynamicAlbumBackground","atomicEffects"})Set(view,name,true);
            foreach(var name in new[]{"safeMode","signatureStyle","reduceMotion","audioReactive"})Set(view,name,false);
            view.SetTrackIdentity("compositor-demo");view.SetTrackHeader("Shadow Garden","Violet Tide");
            var doc=new Plugin.LyricsDocument{IsSynced=true,Source="Scene demo"};
            doc.Lines.Add(new Plugin.LyricLine{StartMs=2000,EndMs=6100,Text="Stay a little longer"});
            doc.Lines.Add(new Plugin.LyricLine{StartMs=6100,EndMs=11600,Text="Let the tide come in"});
            view.SetLyrics(doc);
            using var stage=(Form)Call(view,"CreateGpuWindow");
            stage.Opacity=0;stage.Location=new Point(-14000,-14000);stage.ShowInTaskbar=false;
            stage.Show();Application.DoEvents();
            ((Timer)Get(stage,"timer")).Stop();
            Check(!stage.IsDisposed,"Off-screen ElementHost opens");
            string Text(string label)=>(string)Read(Get(stage,label),"Text");
            double Angle()=>(double)Read(Get(stage,"tilt"),"Angle");
            Check(Text("quality").Contains("TIER"),"Shows the WPF capability tier");
            Check(Text("lyric")=="Stay a little longer" && Text("upcoming")=="Let the tide come in","Host-synced lyric pair");
            var art=Read(Get(stage,"cover"),"Source");
            var sky=Read(Get(stage,"world"),"Source");
            Check((bool)Read(art,"IsFrozen") && (bool)Read(sky,"IsFrozen"),"Cached textures are immutable");
            var preview=Path.Combine(args[0],"GpuStage.png");
            SavePreview(stage,preview);
            Check(new FileInfo(preview).Length>3000,"Composited WPF preview renders");
            double before=Angle();clock=6300;Call(stage,"TickScene");
            Check(Angle()!=before && Text("lyric")=="Let the tide come in","Moving cover and lyrics advance together");
            Check(ReferenceEquals(art,Read(Get(stage,"cover"),"Source")) && ReferenceEquals(sky,Read(Get(stage,"world"),"Source")),"Motion reuses both textures");
            playing=false;Call(stage,"TickScene");
            double paused=Angle();
            Call(stage,"TickScene");
            Check(paused==Angle(),"Paused composition stays still");
            Set(view,"reduceMotion",true);playing=true;clock=6900;Call(stage,"TickScene");
            Check(Math.Abs(Angle())<.001 && (double)Read(Get(stage,"lift"),"Y")==0,"Reduced motion disables cover movement");
            Set(view,"memoryMode",true);Call(stage,"TickScene");
            Check(Text("lyric")=="Violet Tide" && Text("upcoming")=="","Memory practice hides lyrics");
            Set(view,"gpuStage",stage);
            Call(view,"StopGpuStage");
            Check(stage.IsDisposed && Get(view,"gpuStage")==null && Read(Get(stage,"world"),"Source")==null,"Closing releases textures and host");
            Check(seeks==0,"GPU stage never seeks MusicBee");
            view.Stop();
            Console.WriteLine("GPU checks passed: "+checks);
            return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
