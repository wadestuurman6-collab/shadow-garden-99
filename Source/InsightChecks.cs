using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using MusicBeePlugin;
using View = MusicBeePlugin.Plugin.KaraokeLyricsControl;
using Item = MusicBeePlugin.Plugin.KaraokeLyricsControl.PersonalItem;
using History = MusicBeePlugin.Plugin.KaraokeLyricsControl.PersonalHistory;

static class InsightChecks
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static object Get(object o,string name)=>o.GetType().GetField(name,Flags).GetValue(o);
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Flags).SetValue(o,value);
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Flags).Invoke(o,args);
    static object New(string name,params object[] args)=>Activator.CreateInstance(typeof(View).GetNestedType(name,BindingFlags.NonPublic),args);
    static int count;
    static void Check(bool value,string text)
    {
        if(!value)throw new InvalidOperationException(text);
        Console.WriteLine("PASS "+text); count++;
    }
    delegate bool Query(string query);
    delegate string Next();
    delegate string Tag(string path,Plugin.MetaDataType field);
    static readonly List<Delegate> callbacks=new List<Delegate>();
    static IntPtr Register(Delegate cb){callbacks.Add(cb);return Marshal.GetFunctionPointerForDelegate(cb);}
    static void Shot(Form window,string path)
    {
        using var b=new Bitmap(window.Width,window.Height);
        window.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
        b.Save(path,ImageFormat.Png);
    }
    static void Hidden(Form f)
    {
        f.StartPosition=FormStartPosition.Manual;
        f.Location=new Point(-16000,-16000);
        f.Opacity=0;
        f.ShowInTaskbar=false;
        f.Show();
    }
    static History Demo(DateTime today)
    {
        var h=new History();
        var bands=new[]{"Saffron Sky","After Hours","Violet Tide","Juniper","Daybreak","Night Stream","Quartz"};
        var names=new[]{"The last ferry","First light","Out of view","The window seat","New moons","Postcards","Blue street"};
        var rng=new Random(1106);
        for(int m=1;m<=12;m++)
        {
            long remaining=0;
            for(int d=1;d<=DateTime.DaysInMonth(today.Year,m);d++)
            {
                DateTime date=new DateTime(today.Year,m,d);
                if(date>today || m<12 && rng.Next(100)<24)continue;
                long value=60000*rng.Next(1,81);
                h.Days[date.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)]=value;
                remaining+=value;
            }
            for(int n=0;n<bands.Length;n++)
            {
                long value=n+1==bands.Length?remaining:remaining*rng.Next(22,37)/100;
                remaining-=value;
                h.Listening.Add(new Item{Title=names[n],Artist=bands[n],Month=today.Year+"-"+m.ToString("00"),
                    Milliseconds=value,Plays=(int)(value/207000)});
            }
        }
        return h;
    }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            string temp=Path.Combine(Path.GetTempPath(),"Afterglow-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            string old=Path.Combine(temp,"personal-v30.json"), fresh=Path.Combine(temp,"personal-v31.json");
            string legacy=@"{""TrackListening"":false,""Favourites"":[{""Title"":""First light"",""Artist"":""Saffron Sky"",""Lyric"":""For the morning""}],""Listening"":[]}";
            File.WriteAllText(old,legacy);
            string FileAt(int n)=>@"C:\Fiction\Single "+n+".flac";
            var paths=Enumerable.Range(1,48).Select(FileAt).ToArray();
            int next=0;
            var api=new Plugin.MusicBeeApiInterface {
                NowPlaying_GetDuration=()=>181000,
                NowPlayingList_QueueLast=Register(new Query(file=>{throw new Exception("Preview must not queue tracks");})),
                Library_QueryFiles=Register(new Query(q=>{next=0;return q=="domain=Library";})),
                Library_QueryGetNextFile=Register(new Next(()=>next<paths.Length?paths[next++]:null)),
                Library_GetFileTag=Register(new Tag((file,key)=>{
                    int i=Array.IndexOf(paths,file);
                    if(key==Plugin.MetaDataType.TrackTitle)return "Single "+(i+1);
                    if(key==Plugin.MetaDataType.Artist)return "Artist "+(i%7+1);
                    if((int)key==64 && i<12)return "relaxed";
                    if((int)key==41 && i>=12 && i<24)return "165";
                    if((int)key==59 && i>=24 && i<36)return "Classical";
                    if((int)key==59 && i>=36)return "Dream pop";
                    return "";
                }))};
            using var view=new View(api){CacheFolder=temp};
            ((Timer)Get(view,"timer")).Stop();
            Call(view,"LoadPersonal");
            var h=(History)Get(view,"personal");
            Check(!h.TrackListening && h.Favourites.Single().Lyric=="For the morning" && h.Days.Count==0 && !File.Exists(fresh),"Legacy history opens with opt-in state intact");
            DateTime today=DateTime.Today;
            view.SetTrackIdentity("one");view.SetAudioFile(FileAt(1));view.SetTrackHeader("Artist 1","First light");
            void Tick(long ms,int position,bool playing=true)=>Call(view,"ListenPersonal",today,ms,position,playing);
            Tick(1000,1000);Tick(2000,2000);
            Check(h.Days.Count==0 && h.Listening.Count==0,"Tracking off suppresses both daily time and early changes");
            h.TrackListening=true;
            Tick(1000,1000);Tick(2000,2000);Tick(3000,3000);Tick(4000,4000);
            view.SetTrackIdentity("two");view.SetAudioFile(FileAt(2));Tick(5000,200);
            Check(h.Days.Values.Single()==3000 && h.Listening.Single().EarlyChanges==1,"Short continuous listen and track change detected");
            Tick(6000,1200);Tick(7000,2200);Tick(8000,3200);Tick(9000,3500,false);
            view.SetTrackIdentity("three");view.SetAudioFile(FileAt(3));Tick(10000,1000);
            Check(h.Listening.Sum(x=>x.EarlyChanges)==1,"Paused track changes are ignored");
            Check((bool)Call(view,"SavePersonal") && File.ReadAllText(old)==legacy && File.Exists(fresh),"V31 save preserves legacy JSON byte for byte");
            Set(view,"personal",null);Call(view,"LoadPersonal");h=(History)Get(view,"personal");
            Check(h.Days.Values.Single()==6000 && h.Listening[0].EarlyChanges==1,"Daily listening and early-change signals survive reload");
            var taste=New("RadioTaste",h,today);
            Check((int)Call(taste,"Adjust",FileAt(1))<0,"Early track changes reduce recommendation weight");
            h.Listening[0].Plays=1;
            Check((int)Call(New("RadioTaste",h,today),"Adjust",FileAt(1))==0,"Subsequent completed plays restore recommendation weight");
            Tick(11000,2000);Tick(12000,3000);Tick(13000,4000);Tick(14000,18000);
            view.SetTrackIdentity("four");view.SetAudioFile(FileAt(4));Tick(15000,1000);
            Check(h.Listening.Sum(x=>x.EarlyChanges)==1,"A seek followed by switching songs is not a skip");
            view.SetTrackIdentity("three");view.SetAudioFile(FileAt(3));
            string Day(int age)=>today.AddDays(-age).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            h.Favourites.Add(new Item{File=FileAt(8),LastDay=Day(53),Lyric="Saved"});
            h.Favourites.Add(new Item{File=FileAt(9),LastDay=Day(12),Lyric="New"});
            h.Listening.Add(new Item{File=FileAt(12),LastDay=Day(56),Plays=3});
            h.Listening.Add(new Item{File=FileAt(10),LastDay=Day(58),Plays=2});
            h.Listening.Add(new Item{File=FileAt(10),LastDay=Day(2),Plays=1});
            for(int mood=1;mood<=5;mood++)
            {
                var radio=New("RadioSession",view,mood);
                for(int step=0;step<80;step++)Call(radio,"Step");
                var items=(List<Item>)Get(radio,"Picks");
                if(mood==5)
                    Check(items.Count==2 && items.Any(i=>i.File==FileAt(8)) && items.Any(i=>i.File==FileAt(12)),"Rediscovery needs a saved or repeated track and no fresh plays");
                else Check(items.Count==(mood==1?11:12) && items.All(i=>Array.IndexOf(paths,i.File)/12==mood-1),"Mood "+mood+" selects only matching tags, genres or tempo");
            }
            var playlist=taste.GetType().GetMethod("Playlist",BindingFlags.Public|BindingFlags.Static);
            string exported=(string)playlist.Invoke(null,new object[]{new[]{new Item{File=FileAt(9)},new Item{File=FileAt(1)}}});
            Check(exported=="#EXTM3U\r\n"+FileAt(9)+"\r\n"+FileAt(1)+"\r\n","Playlist preserves preview order");
            bool blocked=false;
            try{playlist.Invoke(null,new object[]{new[]{new Item{File="https://example.invalid/song"}}});}
            catch(TargetInvocationException e){blocked=e.InnerException is InvalidDataException;}
            Check(blocked,"Playlist export excludes nonlocal entries");
            using(var player=(Form)New("PersonalWindow",view))
            {
                Hidden(player);((Timer)Get(player,"pulse")).Stop();
                ((ComboBox)Get(player,"mode")).SelectedIndex=2;
                ((Button)Get(player,"mix")).PerformClick();
                for(int i=0;i<60;i++)Call(player,"UpdatePage");
                var list=(ListBox)Get(player,"rows");
                Check(list.Items.Count==12 && ((Button)Get(player,"export")).Enabled,"Mood preview supports playlist export");
                Shot(player,Path.Combine(args[0],"PersonalEnergy.png"));
                Call(player,"ShowPage",1);
                Call(player,"OpenYear",2);
                var year=(Form)Get(player,"yearWindow");
                Check(year!=null && (int)Get(year,"page")==2,"Heatmap opens directly from Wrapped");
                player.Close();
                Check(year.IsDisposed,"Closing Personal studio releases the yearly viewer");
            }
            var last=new DateTime(2026,12,31);
            var demo=Demo(last);
            var snapshot=New("YearData",demo,2026,last);
            Check((long)Get(snapshot,"Total")==demo.Days.Values.Sum() && (int)Get(snapshot,"TrackCount")==7,"Annual totals group the same songs across months");
            Check((int)Get(snapshot,"CurrentRun")>=31 && (int)Get(snapshot,"BestRun")>=(int)Get(snapshot,"CurrentRun"),"Streaks cross a month boundary");
            var shortDays=new History();
            shortDays.Days["2026-12-29"]=145000;
            shortDays.Days["2026-12-30"]=30000;
            shortDays.Days["2026-12-31"]=29000;
            var partial=New("YearData",shortDays,2026,last);
            Check((int)Get(partial,"CurrentRun")==2 && (int)Get(partial,"ActiveDays")==2,"Only days with 30 seconds count, today has a grace period");
            Set(view,"safeMode",false);Set(view,"reduceMotion",false);
            using(var presentation=(Form)New("YearWindow",view,snapshot,0))
            {
                Hidden(presentation);
                Check((bool)Get(presentation,"automatic") && ((Timer)Get(presentation,"clock")).Enabled,"Annual story animates");
                Call(presentation,"Toggle");
                Check(!(bool)Get(presentation,"automatic"),"Space or pause stops the story clock");
                Call(presentation,"Navigate",3,false);
                Call(presentation,"Navigate",4,false);
                Check((int)Get(presentation,"page")==0,"Slide navigation wraps");
                for(int page=0;page<4;page++)
                {
                    Call(presentation,"Navigate",page,false);
                    Shot(presentation,Path.Combine(args[0],new[]{"Year","TopArtists","Heatmap","Achievements"}[page]+".png"));
                }
                Set(view,"reduceMotion",true);
                Call(presentation,"Navigate",0,true);
                Check(!(bool)Get(presentation,"automatic") && !((Timer)Get(presentation,"clock")).Enabled,"Reduced motion uses manual slides");
                presentation.Close();
            }
            h.Days[Day(430)]=50000;
            Call(view,"TrimHistory",today);
            Check(!h.Days.ContainsKey(Day(430)),"Daily data follows the 12-month retention period");
            view.Stop();
            Console.WriteLine("Insight checks passed: "+count);return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}

