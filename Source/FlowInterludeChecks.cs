using System;
using System.Collections;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using MusicBeePlugin;

internal static class FlowInterludeChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static int checks;
    private static void Verify(bool condition, string message)
    { if (!condition) throw new Exception("FAILED: " + message); checks++; Console.WriteLine("PASS " + message); }
    private static object Get(object value, string name) { return value.GetType().GetField(name, Hidden).GetValue(value); }
    private static void Set(object value, string name, object item) { value.GetType().GetField(name, Hidden).SetValue(value, item); }
    private static float Property(object value, string name) { return Convert.ToSingle(value.GetType().GetProperty(name, Hidden).GetValue(value, null)); }
    private static object Call(object value, string name, params object[] args) { return value.GetType().GetMethod(name, Hidden).Invoke(value, args); }
    private static Plugin.LyricLine Line(long start, long end, string text, bool inferred)
    { return new Plugin.LyricLine { StartMs = start, EndMs = end, Text = text, EndIsInferred = inferred }; }
    private static Plugin.LyricsDocument Intro()
    { return new Plugin.LyricsDocument { IsSynced = true, Lines = { Line(0, 2000, "[Intro]", true), Line(4000, 7000, "The quiet city finds a little light", true) } }; }
    private static Plugin.LyricsDocument Gap(bool inferred)
    { return new Plugin.LyricsDocument { IsSynced = true, Lines = { Line(1000, 2500, "Hold this moment", inferred), Line(8000, 11000, "We find our way back home", true) } }; }
    private static Bitmap Render(Plugin.KaraokeLyricsControl view, long at, out bool painted)
    {
        var bitmap = new Bitmap(view.Width, view.Height);
        using (Graphics g = Graphics.FromImage(bitmap))
        { g.Clear(Color.Black); painted = (bool)Call(view, "TryDrawFlowInterlude", g, at); }
        return bitmap;
    }
    private static bool Same(Bitmap first, Bitmap second)
    { for (int y = 0; y < first.Height; y++) for (int x = 0; x < first.Width; x++) if (first.GetPixel(x, y) != second.GetPixel(x, y)) return false; return true; }
    [STAThread]
    private static int Main(string[] args)
    {
        string scratch = Path.Combine(Path.GetTempPath(), "SG_Interlude_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try
        {
            var intro = Intro();
            var cue = FlowInterludeTimeline.Sample(intro, 0);
            Verify(cue.Show && cue.Intro && cue.NextIndex == 1 && cue.Remaining == 4000, "An intro heading yields to the first real upcoming lyric");
            cue = FlowInterludeTimeline.Sample(intro, 3999);
            Verify(cue.Show && cue.Remaining == 1 && cue.Arrival > .99f, "The countdown remains visible until the final millisecond before onset");
            Verify(!FlowInterludeTimeline.Sample(intro, 4000).Show, "At the exact source onset the interlude yields to the sung row");
            Verify(!FlowInterludeTimeline.Sample(Gap(true), 4000).Show, "An inferred line end cannot invent an instrumental break");
            cue = FlowInterludeTimeline.Sample(Gap(false), 4000);
            Verify(cue.Show && !cue.Intro && cue.NextIndex == 1 && cue.GapStart == 2500, "A confirmed end supports an interlude before the next lyric");
            Verify(!FlowInterludeTimeline.Sample(Gap(false), 2500).Show && !FlowInterludeTimeline.Sample(Gap(false), 2659).Show,
                "A short source-clock settling interval avoids flashing at the end of a phrase");
            Verify(FlowInterludeTimeline.Sample(Gap(false), 2660).Show, "The confirmed interlude becomes available after the settling interval");
            Verify(FlowInterludeTimeline.Sample(Gap(false), 7999).Show && !FlowInterludeTimeline.Sample(Gap(false), 8000).Show,
                "The interlude does not disappear early or remain visible after the next onset");
            var shortGap = Gap(false); shortGap.Lines[1].StartMs = 3800;
            Verify(!FlowInterludeTimeline.Sample(shortGap, 3000).Show, "A brief phrase pause retains the normal animated lyric scene");
            var exact = Intro(); exact.Lines[1].StartMs = 1000; exact.Lines[1].EndMs = 7000; exact.Lines[1].Text = "Light";
            exact.Lines[1].Words.Add(new Plugin.LyricWord { Text = "Light", StartMs = 3000, EndMs = 5000, EndIsInferred = false });
            cue = FlowInterludeTimeline.Sample(exact, 1800);
            Verify(cue.Show && cue.Remaining == 1200, "An early row label does not replace a later exact first-word onset");
            Verify(!FlowInterludeTimeline.Sample(exact, 3000).Show, "Exact word singing takes over on its verified onset");
            var overlap = Gap(false); overlap.Lines[0].EndMs = 9000;
            Verify(!FlowInterludeTimeline.Sample(overlap, 6000).Show, "A held overlapping phrase prevents a false quiet interlude");
            Verify(!FlowInterludeTimeline.Sample(Gap(false), 12000).Show, "The finished track cannot advertise a missing next lyric");
            var plain = Intro(); plain.IsSynced = false;
            Verify(!FlowInterludeTimeline.Sample(plain, 0).Show && !FlowInterludeTimeline.Sample(null, 0).Show, "Plain and missing lyrics do not gain a countdown");

            Application.EnableVisualStyles();
            using (var view = new Plugin.KaraokeLyricsControl(new Plugin.MusicBeeApiInterface()) { CacheFolder = scratch, Size = new Size(430, 720) })
            {
                ((Timer)Get(view, "timer")).Stop();
                Set(view, "signatureStyle", false); Set(view, "animatedWordFlow", true); Set(view, "flowInterludes", true);
                Set(view, "lyricsFlow", true); Set(view, "studioChrome", true); Set(view, "sovereignDisplay", true); Set(view, "songMapEnabled", false);
                Set(view, "reduceMotion", false); Set(view, "perSongTiming", false); view.SetLyrics(Intro());
                bool painted;
                using (var image = Render(view, 1500, out painted))
                {
                    Verify(painted && ((IEnumerable)Get(view, "hits")).Cast<object>().Count() == 1, "The real animated control draws a clickable upcoming lyric");
                    RectangleF card = (RectangleF)Get(view, "flowInterludeCard"), preview = (RectangleF)Get(view, "flowInterludePreview");
                    Verify(card.Contains(preview) && card.Left >= 8 && card.Right <= Property(view, "LyricsCanvasWidth") - 8 && card.Top >= Property(view, "LyricsTop") &&
                        card.Bottom <= view.Height - Property(view, "LyricsBottom"), "The measured card and lyric remain inside the actual lyric viewport");
                    object hit = ((IEnumerable)Get(view, "hits")).Cast<object>().Single();
                    Verify((long)Get(hit, "StartMs") == 4000, "The upcoming lyric click target points to its source onset");
                    if (args.Length > 0) { Directory.CreateDirectory(args[0]); image.Save(Path.Combine(args[0], "Flow_Interlude_Intro.png")); }
                }
                Set(view, "memoryMode", true);
                using (var hiddenFirst = Render(view, 1500, out painted))
                {
                    Verify(painted && !((IEnumerable)Get(view, "hits")).Cast<object>().Any(), "Memory mode hides the upcoming text and removes its seek target");
                    var other = Intro(); other.Lines[1].Text = "A completely different unrevealed sentence"; view.SetLyrics(other); Set(view, "memoryMode", true);
                    using (var hiddenSecond = Render(view, 1500, out painted))
                        Verify(Same(hiddenFirst, hiddenSecond), "Changing hidden upcoming lyrics cannot leak their content into interlude pixels");
                }
                Set(view, "memoryMode", false); view.SetLyrics(Intro()); Set(view, "flowInterludes", false);
                using (Render(view, 1000, out painted)) Verify(!painted, "The interlude display switch yields to the existing lyric scene");
                Set(view, "flowInterludes", true); Set(view, "flowBrowsing", true);
                using (Render(view, 1000, out painted)) Verify(!painted, "An interlude cannot take over while the user is browsing lyrics");
                Set(view, "flowBrowsing", false); Set(view, "reduceMotion", true);
                using (var still = Render(view, 1800, out painted))
                using (var stillAgain = Render(view, 1800, out painted)) Verify(Same(still, stillAgain), "A paused or repeated source-clock frame has deterministic interlude pixels");
                view.Size = new Size(260, 440); var longIntro = Intro(); longIntro.Lines[1].Text = "This is an intentionally long upcoming lyric that must wrap and stay inside the small reading area"; view.SetLyrics(longIntro);
                using (Render(view, 1500, out painted))
                {
                    RectangleF card = (RectangleF)Get(view, "flowInterludeCard"), preview = (RectangleF)Get(view, "flowInterludePreview");
                    Verify(!painted || card.Contains(preview) && card.Bottom <= view.Height - Property(view, "LyricsBottom") && card.Right <= Property(view, "LyricsCanvasWidth") - 8,
                        "A long line at narrow size stays measured and clipped instead of covering playback controls");
                }
                view.Size = new Size(430, 720);
                Set(view, "reduceMotion", false); view.SetLyrics(Gap(false));
                using (var gapImage = Render(view, 4000, out painted))
                    if (args.Length > 0) gapImage.Save(Path.Combine(args[0], "Flow_Interlude_Pause.png"));
                view.Size = new Size(620, 740); view.SetLyrics(Intro());
                using (var introImage = Render(view, 1500, out painted))
                    if (args.Length > 0) introImage.Save(Path.Combine(args[0], "Flow_Interlude_Wide_Intro.png"));
                view.Size = new Size(430, 720);
                using (var bitmap = new Bitmap(view.Width, view.Height))
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.SetClip(new Rectangle(20, 220, 260, 250)); RectangleF before = g.ClipBounds;
                    Call(view, "TryDrawFlowInterlude", g, (long)1500);
                    Verify(g.ClipBounds == before, "Interlude drawing restores its caller's graphics clipping state");
                }
                view.Stop();
            }
            Console.WriteLine("ALL FLOW INTERLUDE CHECKS PASSED (" + checks + ")"); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}

