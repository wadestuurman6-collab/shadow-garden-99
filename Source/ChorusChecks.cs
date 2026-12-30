using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using MusicBeePlugin;

static class ChorusChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static int checks, position, seeks, duration = 40000;
    private static Plugin.KaraokeLyricsControl view;
    private static object Call(string name, params object[] args) =>
        view.GetType().GetMethod(name, Hidden).Invoke(view, args);
    private static object Get(object obj, string name) => obj.GetType().GetField(name, Hidden).GetValue(obj);
    private static void Set(string name, object value) => view.GetType().GetField(name, Hidden).SetValue(view, value);
    private static Array Markers() => (Array)Call("ChorusRanges", duration);
    private static bool Available() => (bool)view.GetType().GetProperty("HasChorus", Hidden).GetValue(view, null);
    private static int Start(int index) => (int)Get(Markers().GetValue(index),"StartMs");
    private static int End(int index) => (int)Get(Markers().GetValue(index),"EndMs");
    private static void Check(bool ok, string label)
    { if (!ok) throw new Exception(label); checks++; Console.WriteLine("PASS " + label); }
    private static Plugin.LyricsDocument Song(params string[] rows)
    {
        var doc = new Plugin.LyricsDocument { IsSynced = true, Source = "Fixture" };
        for (int i = 0; i < rows.Length; i++)
            doc.Lines.Add(new Plugin.LyricLine { StartMs = 2000 + i * 2000, EndMs = 3900 + i * 2000, Text = rows[i] });
        return doc;
    }
    [STAThread] static int Main()
    {
        try
        {
            var api = new Plugin.MusicBeeApiInterface {
                Player_GetPosition = () => position, Player_GetPlayState = () => Plugin.PlayState.Paused,
                NowPlaying_GetDuration = () => duration,
                Player_SetPosition = target => { position = target; seeks++; return true; }
            };
            using var host = new Form { ClientSize = new Size(460, 800), ShowInTaskbar = false, Opacity = 0 };
            using var panel = new Plugin.KaraokeLyricsControl(api) { CacheFolder = Path.GetTempPath() };
            view = panel;
            host.Controls.Add(view); host.Show(); ((Timer)Get(view,"timer")).Stop();
            view.SetTrackIdentity("A"); Call("NextChorus");
            Check(!Available() && seeks == 0, "Missing document never seeks");
            var named = Song("[Pre-Chorus]", "A familiar phrase", "On the radio", "[Chorus 1: Lead]",
                "The city below", "And the rooftops above", "[Post-Chorus]", "A familiar phrase", "On the radio",
                "[Hook]", "Only the night", "[Refrain]", "The last train");
            view.SetLyrics(named); Set("lyricOffsetMs",250); Set("practicePreRoll",1000);
            Check(Available() && Markers().Length == 3 && seeks == 0, "Three named sections take priority over repeated words");
            Check(Start(0) == 9750 && End(0) == 13650, "First sung row and final vocal end apply the offset");
            Check(!(bool)Get(Markers().GetValue(0),"Inferred"),"Named chorus is explicit");
            Check(ReferenceEquals(Markers(), Markers()), "Repeated frames reuse marker array");
            Call("NextChorus"); Check(position == 9750 && seeks == 1, "Next from intro");
            Call("NextChorus"); Check(position == 21750 && seeks == 2, "Next from current chorus start");
            position = 22600;
            Call("LoopChorus");
            Check((int)Get(view,"practiceStart") == 21750 && (int)Get(view,"practiceEnd") == 23650 &&
                position == 20750 && seeks == 3, "Loop inside hook includes practice lead-in");
            position = 31000; Call("NextChorus");
            Check(position == 9750 && seeks == 4 && !(bool)Get(view,"practiceEnabled"), "Next after last chorus wraps and leaves old loop");
            Set("lyricOffsetMs",-300); Check(Start(0) == 10300 && End(0) == 14200, "Timing changes invalidate marker positions");
            duration = 10400; Check(!Available(), "Clamped ranges under half a second excluded");
            duration = 0; Call("LoopChorus"); Check(!Available() && seeks == 4, "Unknown duration cannot seek");
            duration = 40000; view.SetTrackIdentity("B"); Call("NextChorus");
            Check(!Available() && seeks == 4, "Stale lyrics cannot seek after track change");
            var inferred = Song("Intro", "The café closes", "Before midnight!", "And winter comes",
                "A single satellite", "THE CAFE CLOSES", "Before midnight", "And winter comes", "Last light");
            view.SetLyrics(inferred); Set("lyricOffsetMs",0);
            Check(Markers().Length == 2 && Start(0) == 4000 && End(0) == 9900 && Start(1) == 12000 &&
                (bool)Get(Markers().GetValue(0),"Inferred"), "Unlabeled chorus recognizes case, accents, punctuation and all three lines");
            using (var secondary = new Plugin.KaraokeLyricsControl(api) { CacheFolder = Path.GetTempPath() })
            {
                secondary.GetType().GetField("parentPanel",Hidden).SetValue(secondary,view);
                secondary.SetLyrics(inferred);
                position=10000;
                secondary.GetType().GetMethod("NextChorus", Hidden).Invoke(secondary,null);
                Check(position==12000 && seeks==5, "Fullscreen secondary delegates to primary track");
                secondary.Stop();
            }
            view.SetLoading("Next"); Call("NextChorus"); Check(!Available() && seeks == 5, "Loading state clears markers");
            view.SetLyrics(Song("Echo echo", "Echo echo", "Echo echo", "Echo echo"));
            Check(!Available(), "Single repeated line does not qualify");
            view.SetLyrics(Song("Eyes on the horizon", "[Verse]", "I still remember", "Eyes on the horizon", "[Verse 2]", "I still remember"));
            Check(!Available(),"Pattern cannot cross section headings");
            inferred.IsSynced=false;view.SetLyrics(inferred);Call("LoopChorus");
            Check(!Available() && seeks==5,"Untimed lyric text never enables chorus seeking");
            var parsed = Plugin.LyricsLoader.ParseLrc("[00:01.00][Chorus]\n[00:02.00]Morning arrives\n[00:04.00]Through the window\n[00:06.00][Verse]\n[00:07.00]Clouds gather",40000,"fixture");
            view.SetLyrics(parsed); Set("lyricOffsetMs",0);
            Check(Markers().Length == 1 && Start(0) == 2000 && End(0) <= 6000,"LRC parsing preserves a timestamped chorus label");
            view.Stop();
            Console.WriteLine("Chorus checks passed: " + checks);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
