using System;
using System.Collections;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using MusicBeePlugin;
using View=MusicBeePlugin.Plugin.KaraokeLyricsControl;
static class ForeverChecks {
    const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static object Read(object v,string name)=>v.GetType().GetField(name,Flags).GetValue(v);
    static void Set(object v,string name,object value)=>v.GetType().GetField(name,Flags).SetValue(v,value);
    static object Call(object v,string name,params object[] args)=>v.GetType().GetMethod(name,Flags).Invoke(v,args);
    static object Static(string name,params object[] args)=>typeof(View).GetMethod(name,Flags).Invoke(null,args);
    static int count;
    static void Check(bool good,string name){if(!good)throw new Exception(name);count++;Console.WriteLine("PASS "+name);}
    [STAThread]static int Main(string[] args){
        try {
            Application.EnableVisualStyles();
            Check((int)Static("Album35","Death Race for Love (Bonus Track Version)","")==1,"Bonus edition uses original world");
            Check((int)Static("Album35","",@"D:\a\14. Fighting Demons\track.mp3")==3,"Music folder fallback");
            Check((int)Static("Album35","Not a mapped album","")==-1,"Unknown album remains unmapped");
            Check((string)Static("MatchTitle35","Version [v3]",false)=="version","Bracketed take key");
            Check((string)Static("MatchTitle35","Version (v2)",false)=="version","Numbered take key");
            Check((string)Static("MatchTitle35","Version (Remix)",false)!="version","Remix stays separate");
            var dir=Path.Combine(Path.GetTempPath(),"sg35-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            using var host=new Form { Location = new Point(-12000,-12000), StartPosition=FormStartPosition.Manual,
                ShowInTaskbar=false,Opacity=0,ClientSize=new Size(620,720)};
            var api=new Plugin.MusicBeeApiInterface{Player_GetPosition=()=>30000,NowPlaying_GetDuration=()=>190000,Player_GetPlayState=()=>Plugin.PlayState.Paused};
            using var view=new View(api){CacheFolder=dir,Dock=DockStyle.Fill};
            host.Controls.Add(view);host.Show();((System.Windows.Forms.Timer)Read(view,"timer")).Stop();
            view.SetTrackHeader("Shadow Garden","Evening light");
            var widget=typeof(View).GetNestedType("GardenWidget",Flags);
            using (var f=(Form)Activator.CreateInstance(widget,new object[]{view})){
                f.Location=host.Location;f.Show();Call(f,"Compact35",true);
                Check(f.ClientSize==new Size(310,66),"Compact player size");
                using(var image=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));image.Save(Path.Combine(args[0],"Compact35.png"));}
                Call(f,"OnMouseEnter",EventArgs.Empty);Check(f.ClientSize==new Size(400,178),"Hover restores controls");f.Close();
            }
            var vault=typeof(View).GetNestedType("VaultWindow",Flags);
            using(var f=(Form)Activator.CreateInstance(vault,new object[]{view})){
                Set(f,"Loaded",true);var list=(IList)Read(f,"tracks");
                for(int i=0;i<4;i++){
                    var type=typeof(View).GetNestedType("Cut999",Flags);var x=Activator.CreateInstance(type);
                    var path=Path.Combine(dir,"sample"+i+".bin");
                    File.WriteAllText(path,i<=1?"same":i==2?"diff":"longer");
                    Set(x,"Title","sample"+i);Set(x,"Album","Sample");Set(x,"Path",path);Set(x,"Canonical","sample"+i);list.Add(x);
                }
                Call(f,"Duplicate35");var until=DateTime.UtcNow.AddSeconds(15);
                while((bool)Read(f,"reviewing35")&&DateTime.UtcNow<until){Application.DoEvents();Thread.Sleep(10);}
                Check(((IList)Read(f,"filtered")).Count==2,"Only identical bytes matched");
                Check(Directory.EnumerateFiles(dir,"sample*.bin").Count()==4,"Review preserved all four files");
                Call(f,"Mix35",2);Check(((IList)Read(f,"filtered")).Count==4,"Deep cuts fall back to shuffle without history");
                Call(f,"Mix35",3);Check(((IList)Read(f,"filtered")).Count==0,"Likes start empty for an isolated profile");
            }
            var settings=Read(view,"vision");Set(settings,"Compact35",true);Set(settings,"Trails35",true);
            Call(view,"Save33");Set(settings,"Compact35",false);Call(view,"Read33");
            Check((bool)Read(Read(view,"vision"),"Compact35")&&(bool)Read(Read(view,"vision"),"Trails35"),"Both preferences survive reload");
            Check(!(bool)Read(Read(view,"personal"),"TrackListening"),"Listening history stays off by default");
            view.Stop();Console.WriteLine(count+" Forever checks passed.");return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
