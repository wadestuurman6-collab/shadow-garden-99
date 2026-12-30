using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using MusicBeePlugin;

internal static class VisualChecks
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static int checks, position = 9250;
    private static object Read(object target, string name) { return target.GetType().GetField(name, Flags).GetValue(target); }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name, Flags).SetValue(target, value); }
    private static object Call(object target, string name, params object[] args) { return target.GetType().GetMethod(name, Flags).Invoke(target, args); }
    private static void Check(bool okay, string label)
    {
        if (!okay) throw new InvalidOperationException(label);
        Console.WriteLine("PASS " + label); checks++;
    }
    private static Plugin.LyricsDocument Song(bool wrapped, bool exact)
    {
        var doc = new Plugin.LyricsDocument { IsSynced = true, HasTrueWordTiming = exact, Source = "Visual fixture" };
        for (int i = 0; i < 9; i++)
        {
            string text = i == 4 && wrapped ? "Every small light along the avenue carries another quiet memory while the night keeps turning around us again and again" : "Light on the avenue";
            var line = new Plugin.LyricLine { Text = text, StartMs = 1000 + i * 2000, EndMs = 3000 + i * 2000 };
            string[] words = text.Split(' ');
            if (exact) for (int j = 0; j < words.Length; j++) line.Words.Add(new Plugin.LyricWord
                { Text = words[j] + (j + 1 < words.Length ? " " : ""), StartMs = line.StartMs + j * 2000 / words.Length,
                    EndMs = line.StartMs + (j + 1) * 2000 / words.Length });
            doc.Lines.Add(line);
        }
        return doc;
    }
    private static void WordBoundaries()
    {
        var word = new Plugin.LyricWord { Text = "Light", StartMs = 1000, EndMs = 1400 };
        foreach (long time in new long[] { 999, 1000, 1200, 1399, 1400, 1401 })
        {
            var sample = FlowWordPresentation.Sample(word, time, true, true, false);
            Check(sample.Allowed && sample.Active == (time >= 1000 && time < 1400) && sample.Complete == (time >= 1400)
                && Math.Abs(sample.Progress - Math.Max(0, Math.Min(1, (time - 1000) / 400f))) < 0.00001,
                "Word sample exact boundary " + time);
        }
        var still = FlowWordPresentation.Sample(word, 1200, true, true, true);
        Check(still.Active && still.Progress == .5f && still.Glow == 0 && still.Lift == 0, "Reduced motion preserves exact progress without animation");
        Check(!FlowWordPresentation.Sample(word, 1200, false, true, false).Allowed &&
            !FlowWordPresentation.Sample(word, 1200, true, false, false).Allowed, "Inactive and line-only words cannot animate");
        word.EndMs = word.StartMs;
        Check(!FlowWordPresentation.Sample(word, 1000, true, true, false).Allowed &&
            !FlowWordPresentation.Sample(null, 1000, true, true, false).Allowed, "Invalid and missing words cannot animate");
    }
    private static void Depth(Plugin.KaraokeLyricsControl view)
    {
        foreach (bool contrast in new[] { false, true })
        {
            Set(view, "highContrast", contrast);
            foreach (int direction in new[] { -1, 1 })
            {
                int previous = 256;
                for (int depth = 0; depth <= 5; depth++)
                {
                    Color ink = (Color)Call(view, "FlowTargetInk", 5 + direction * depth, 5, false);
                    Check(ink.A <= previous && (depth == 0 || depth >= 4 || ink.A < previous),
                        "Row ink depth " + depth + " direction " + direction + " contrast " + contrast);
                    previous = ink.A;
                }
            }
        }
        Set(view, "highContrast", false);
        Check(((Color)Call(view, "FlowTargetInk", 5, 5, true)).A > ((Color)Call(view, "FlowTargetInk", 6, 5, false)).A,
            "Active exact-word row remains stronger than adjacent rows");
    }
    private static Bitmap Render(Plugin.KaraokeLyricsControl view)
    {
        var bitmap = new Bitmap(view.Width, view.Height);
        view.DrawToBitmap(bitmap, new Rectangle(Point.Empty, view.Size)); return bitmap;
    }
    private static RectangleF[] Bounds(Plugin.KaraokeLyricsControl view)
    {
        var blocks = (IDictionary)Read(view, "flowBlocks");
        Check(blocks.Contains(4), "Normal paint builds the active flow block");
        return ((IEnumerable)Read(blocks[4], "Runs")).Cast<object>().Select(run => (RectangleF)Read(run, "Bounds")).ToArray();
    }
    private static bool SamePixels(Bitmap a, Bitmap b)
    {
        for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++) if (a.GetPixel(x, y) != b.GetPixel(x, y)) return false;
        return true;
    }
    [STAThread]
    private static int Main(string[] args)
    {
        string root = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        string scratch = Path.Combine(root, "scratch-visual-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try
        {
            Application.EnableVisualStyles(); WordBoundaries();
            var api = new Plugin.MusicBeeApiInterface { Player_GetPosition = delegate { return position; },
                Player_GetPlayState = delegate { return Plugin.PlayState.Paused; }, NowPlaying_GetDuration = delegate { return 22000; } };
            using (var host = new Form { ClientSize = new Size(430, 780), ShowInTaskbar = false, Opacity = 0,
                StartPosition = FormStartPosition.Manual, Location = new Point(-12000, -12000) })
            using (var view = new Plugin.KaraokeLyricsControl(api) { Dock = DockStyle.Fill, CacheFolder = scratch })
            {
                host.Controls.Add(view); host.Show(); ((System.Windows.Forms.Timer)Read(view, "timer")).Stop();
                foreach (string name in new[] { "signatureStyle", "songMapEnabled", "audioReactive", "showInstrumental", "flowInterludes" }) Set(view, name, false);
                Set(view, "animatedWordFlow", true); Set(view, "lyricsFlow", true); Set(view, "reduceMotion", false);
                view.SetTrackIdentity("visual-fixture"); view.SetTrackHeader("Visual fixture", "Light on the avenue"); Depth(view);
                Check(Read(view, "albumArtwork") == null, "Fixture uses no picture or artwork input");
                foreach (int width in new[] { 430, 1000 }) foreach (bool wrapped in new[] { false, true })
                {
                    position = 9250; host.ClientSize = new Size(width, 780); view.SetLyrics(Song(wrapped, true));
                    using (Bitmap first = Render(view))
                    {
                        RectangleF[] before = Bounds(view); int builds = (int)Read(view, "flowLayoutBuilds");
                        Check(before.All(r => r.Width > 0 && r.Height > 0 && r.X >= -1 && r.Right <= width - 46), "Word bounds fit width " + width);
                        Check(!wrapped || before.Select(r => r.Y).Distinct().Count() > 1, "Long line wraps at width " + width);
                        Thread.Sleep(100);
                        using (Bitmap second = Render(view)) Check(SamePixels(first, second), "Paused render has no wall-clock drift at " + width);
                        Check((int)Call(view, "ReadPosition") == position, "Paused playback retains supplied position");
                        position += 600; using (Bitmap advanced = Render(view)) { }
                        Check(before.SequenceEqual(Bounds(view)) && (int)Read(view, "flowLayoutBuilds") == builds, "Word phase never moves layout or rebuilds width " + width);
                        if (args.Length > 0) { Directory.CreateDirectory(args[0]); first.Save(Path.Combine(args[0], "preview-" + width + (wrapped ? "-wrapped.png" : "-short.png")), ImageFormat.Png); }
                    }
                }
                var lineOnly = Song(false, false); view.SetLyrics(lineOnly);
                Check(!SignatureLayout.HasExactWords(lineOnly.Lines[4]) && !(bool)Call(view, "UseAnimatedWordFlow", lineOnly.Lines[4]), "Line timing never claims exact words or fabricates a word sweep");
                using (Bitmap line = Render(view)) Check(((IDictionary)Read(view, "flowBlocks")).Count > 0, "No-artwork line timing renders through the normal paint path");
                Call(view, "OnLyricsMouseClick", view, new MouseEventArgs(MouseButtons.Right, 1, 20, 110, 0));
                var menu = ((IEnumerable<ContextMenuStrip>)Read(view, "ownedContextMenus")).Last();
                var items = menu.Items.OfType<ToolStripMenuItem>().ToList();
                int quick = items.FindIndex(item => item.Name == "ShadowGardenQuickSync");
                Check(quick >= 0 && items[quick + 1].Text == "Fix lyric sync", "Actual context menu preserves Quick sync above Fix lyric sync");
                menu.Close(); view.Stop();
            }
            Console.WriteLine("Visual checks passed: " + checks); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally
        {
            string allowed = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar + "scratch-visual-";
            if (Path.GetFullPath(scratch).StartsWith(allowed, StringComparison.OrdinalIgnoreCase)) Directory.Delete(scratch, true);
        }
    }
}
