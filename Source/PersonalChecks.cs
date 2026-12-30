using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MusicBeePlugin;
using View = MusicBeePlugin.Plugin.KaraokeLyricsControl;

static class PersonalChecks
{
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic;
    static object Get(object o, string key) => o.GetType().GetField(key, Flags).GetValue(o);
    static void Set(object o, string key, object value) => o.GetType().GetField(key, Flags).SetValue(o, value);
    static object Call(object o, string key, params object[] args) => o.GetType().GetMethod(key, Flags).Invoke(o,args);
    static int count;
    static void Check(bool condition, string text)
    {
        if (!condition) throw new Exception(text);
        count++;
        Console.WriteLine("PASS " + text);
    }
    delegate bool ActionCallback(string value);
    delegate string NextCallback();
    delegate string TagCallback(string file, Plugin.MetaDataType tag);
    static readonly List<Delegate> roots = new List<Delegate>();
    static IntPtr Bind(Delegate d) { roots.Add(d); return Marshal.GetFunctionPointerForDelegate(d); }
    static void Frame(Form window, string folder, string name)
    {
        using var b = new Bitmap(window.Width, window.Height);
        window.DrawToBitmap(b,new Rectangle(Point.Empty,window.Size));
        b.Save(Path.Combine(folder,"Personal"+name+".png"),ImageFormat.Png);
    }
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            var folder = Path.Combine(Path.GetTempPath(), "Personal-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string source = @"C:\Fiction\Now.flac";
            int position = 3900, paused = 0, cursor = 0;
            float volume = .8f;
            bool playing = true, accept = false;
            var library = Enumerable.Range(1, 35).Select(i => @"C:\Fiction\Track " + i + ".flac")
                .Concat(new[] { source, source, @"C:\Fiction\Track 4.flac", "https://example.invalid/token" }).ToArray();
            var queued = new List<string>();
            var api = new Plugin.MusicBeeApiInterface
            {
                Player_GetPlayState = () => playing ? Plugin.PlayState.Playing : Plugin.PlayState.Paused,
                Player_GetPosition = () => position,
                Player_SetPosition = p => { position = p; return true; },
                NowPlaying_GetDuration = () => 100000,
                Player_GetVolume = Bind(new View.SingingGetVolumeDelegate(() => volume)),
                Player_SetVolume = Bind(new View.SingingSetVolumeDelegate(v => { volume = v; return true; })),
                Player_PlayPause = Bind(new Plugin.PlayerActionDelegate(() => { paused++; playing = !playing; return true; })),
                NowPlayingList_QueueLast = Bind(new ActionCallback(file => {
                    if (!accept && queued.Count >= 3) return false; queued.Add(file); return true;
                })),
                Library_QueryFiles = Bind(new ActionCallback(query => query == "domain=Library")),
                Library_QueryGetNextFile = Bind(new NextCallback(() => cursor < library.Length ? library[cursor++] : null)),
                Library_GetFileTag = Bind(new TagCallback((file,tag) => tag == Plugin.MetaDataType.Artist ?
                    "Artist " + Path.GetFileNameWithoutExtension(file).Last() : tag == Plugin.MetaDataType.TrackTitle ?
                    Path.GetFileNameWithoutExtension(file) : "Dream pop"))
            };
            using var view = new View(api) { CacheFolder = folder, Size = new Size(650,480) };
            ((Timer)Get(view,"timer")).Stop();
            view.SetTrackIdentity("mock");
            view.SetTrackHeader("Nocturne", "Beyond the hills");
            view.SetAudioFile(source);
            view.SetLyrics(Plugin.LyricsLoader.ParseLrc("[00:03.00]A café by the bay\n[00:11.00]One blue lantern",100000,"fixture"));
            Call(view,"TickPersonal");
            string path = Path.Combine(folder,"personal-v31.json");
            var data = (View.PersonalHistory)Get(view,"personal");
            Check(!File.Exists(path) && !data.TrackListening && data.Listening.Count == 0,"Local listening history defaults off");
            Call(view,"SaveFavouriteLyric");
            Call(view,"SaveFavouriteLyric");
            Check(data.Favourites.Count == 1 && data.Favourites[0].Position == 3000,"Timed favourite saved once");
            data.TrackListening = true;
            var date = DateTime.Today;
            void Listen(long t, int p, bool active = true) => Call(view,"ListenPersonal",date,t,p,active);
            for(int i = 1; i <= 32; i++) Listen(1000L*i,1000*i);
            Listen(33000,75000);
            Listen(34000,76000,false);
            Listen(35000,77000);
            Listen(41000,83000);
            Check(data.Listening.Single().Milliseconds == 31000 && data.Listening.Single().Plays == 1,
                "Pauses, seeks and stalls excluded, count one qualified play");
            date = date.AddMonths(1);
            Listen(42000,84000);
            Check(data.Listening.Count == 2 && data.Listening.Last().Milliseconds == 1000, "Month rollover");
            Check((bool)Call(view,"SavePersonal"),"Atomic save");
            Set(view,"personal",null);
            Call(view,"LoadPersonal");
            data = (View.PersonalHistory)Get(view,"personal");
            Check(data.Favourites.Count == 1 && data.Listening.Count == 2 && data.TrackListening, "Local JSON roundtrip");
            using var w = (Form)Activator.CreateInstance(typeof(View).GetNestedType("PersonalWindow",BindingFlags.NonPublic),view);
            w.Opacity = 0;
            w.StartPosition = FormStartPosition.Manual;
            w.Location = new Point(-15000,-15000);
            w.Show();
            ((Timer)Get(w,"pulse")).Stop();
            ((Button)Get(w,"mix")).PerformClick();
            for (int i = 0; i < 50 && !((Button)Get(w,"queue")).Enabled; i++) Call(w,"UpdatePage");
            var list = (ListBox)Get(w,"rows");
            Check(list.Items.Count == 12 && queued.Count == 0, "12-track preview with no queue mutation");
            Frame(w,args[0],"Radio");
            ((Button)Get(w,"queue")).PerformClick();
            Check(queued.Count == 3 && list.Items.Count == 9, "Partial failures retain unqueued picks for retry");
            accept = true;
            ((Button)Get(w,"queue")).PerformClick();
            Check(queued.Distinct().Count() == 12 && !queued.Contains(source) && queued.All(s => s.StartsWith(@"C:\")),
                "Queue excludes current track, duplicates and streams");
            Call(w,"ShowPage",1); Frame(w,args[0],"Wrapped");
            Call(w,"ShowPage",2); Frame(w,args[0],"Favourites");
            var search = (TextBox)Get(w,"search");
            search.Text = "lantern";
            Check(((ListBox)Get(w,"rows")).SelectedItem == null,"Search filters results");
            search.Text = "CAFE";
            Set(view,"lyricOffsetMs",200);
            Call(w,"Jump");
            Check(position == 2800,"Search ignores accents and jump respects lyric offset");
            Call(w,"ShowPage",3);
            void Step(int seconds)
            {
                var end = (DateTime)Get(Get(view,"personalSleep"),"End");
                Call(view,"StepSleep",end.AddSeconds(-seconds));
            }
            Call(view,"StartSleep",5);
            Step(90);
            Check(volume == .8f && (double)Get(Get(view,"personalSleep"),"Dim") > 0, "Dim before final minute without touching volume");
            Step(30);
            Check(Math.Abs(volume-.4f) < .01f, "MusicBee gradual fade");
            Call(w,"RefreshSleep"); Frame(w,args[0],"Sleep");
            Step(0);
            Check(paused == 1 && !playing && volume == .8f, "Pause and restore original MusicBee volume");
            Call(view,"StartSleep",5); Step(0);
            Check(paused == 1 && !playing,"Never resume an already paused host");
            playing = true;
            Call(view,"StartSleep",5); Step(20);
            volume = .6f; Step(10);
            Check(volume == .6f && Get(view,"personalSleep") == null && playing, "Manual volume change wins");
            Call(view,"StartSleep",5); Step(10); Call(view,"StopPersonal");
            Check(volume == .6f && playing,"Shutdown restores in-progress fade");
            File.WriteAllText(path,"invalid");
            Set(view,"personal",null); Call(view,"LoadPersonal");
            Check(!(bool)Call(view,"SavePersonal") && File.ReadAllText(path) == "invalid","Damaged history is never overwritten");
            view.Stop();
            Console.WriteLine("Personal checks passed: " + count);
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}

