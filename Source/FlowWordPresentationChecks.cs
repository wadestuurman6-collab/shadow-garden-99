using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using MusicBeePlugin;

internal static class FlowWordPresentationChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;
    private static readonly Color BaseInk = Color.FromArgb(150, 150, 150);
    private static readonly MethodInfo Draw = typeof(Plugin.KaraokeLyricsControl).GetMethod("DrawFlowMotionWord", Hidden, null,
        new[] { typeof(Graphics), typeof(Plugin.LyricWord), typeof(Font), typeof(RectangleF), typeof(StringFormat), typeof(long), typeof(bool), typeof(bool), typeof(Color) }, null);
    private static void Verify(bool okay, string message) { if (!okay) throw new Exception("FAILED: " + message); checks++; Console.WriteLine("PASS " + message); }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name, Hidden).SetValue(target, value); }
    private static object Get(object target, string name) { return target.GetType().GetField(name, Hidden).GetValue(target); }
    private static StringFormat Format()
    {
        var result = (StringFormat)StringFormat.GenericTypographic.Clone();
        result.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap; return result;
    }
    private static void Paint(Plugin.KaraokeLyricsControl view, Graphics g, Plugin.LyricWord word, Font font, RectangleF bounds,
        StringFormat format, long position, bool activeLine, bool allow, Color ink)
    { Draw.Invoke(view, new object[] { g, word, font, bounds, format, position, activeLine, allow, ink }); }
    private static Bitmap Render(Plugin.KaraokeLyricsControl view, Plugin.LyricWord word, Font font, RectangleF bounds, long position, bool activeLine, bool allow, Color ink)
    {
        var image = new Bitmap(360, 105);
        using (Graphics g = Graphics.FromImage(image)) using (StringFormat format = Format())
        { g.Clear(Color.Black); g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; Paint(view, g, word, font, bounds, format, position, activeLine, allow, ink); }
        return image;
    }
    private static bool Equal(Bitmap first, Bitmap second)
    {
        for (int y = 0; y < first.Height; y++) for (int x = 0; x < first.Width; x++) if (first.GetPixel(x, y) != second.GetPixel(x, y)) return false;
        return true;
    }
    private static int Differences(Bitmap first, Bitmap second, Func<int, int, bool> include)
    {
        int count = 0;
        for (int y = 0; y < first.Height; y++) for (int x = 0; x < first.Width; x++)
            if (include(x, y) && first.GetPixel(x, y) != second.GetPixel(x, y)) count++;
        return count;
    }
    private static long InkEnergy(Bitmap image)
    {
        long sum = 0;
        for (int y = 0; y < image.Height; y++) for (int x = 0; x < image.Width; x++)
        { Color pixel = image.GetPixel(x, y); sum += pixel.R + pixel.G + pixel.B; }
        return sum;
    }
    private static long PixelDistance(Bitmap first, Bitmap second)
    {
        long distance = 0;
        for (int y = 0; y < first.Height; y++) for (int x = 0; x < first.Width; x++)
        {
            Color one = first.GetPixel(x, y), two = second.GetPixel(x, y);
            distance += Math.Abs(one.R - two.R) + Math.Abs(one.G - two.G) + Math.Abs(one.B - two.B);
        }
        return distance;
    }
    [STAThread]
    private static int Main(string[] args)
    {
        string scratch = Path.Combine(Path.GetTempPath(), "SG_FlowWord_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(scratch);
        Plugin.KaraokeLyricsControl view = null;
        try
        {
            var word = new Plugin.LyricWord { StartMs = 1000, EndMs = 2000, Text = "MMMMMMMM" };
            FlowWordPresentation.Frame frame = FlowWordPresentation.Sample(word, 999, true, true, false);
            Verify(frame.Allowed && !frame.Active && !frame.Complete && frame.Progress == 0 && frame.Glow == 0 && frame.Lift == 0,
                "The millisecond before a word has no fill, glow or motion");
            frame = FlowWordPresentation.Sample(word, 1000, true, true, false);
            Verify(frame.Active && frame.Progress == 0 && frame.Glow == 0 && frame.Lift == 0,
                "The exact onset activates the word without advancing its elapsed sweep");
            FlowWordPresentation.Frame attack = FlowWordPresentation.Sample(word, 1020, true, true, false);
            frame = FlowWordPresentation.Sample(word, 1500, true, true, false);
            Verify(attack.Glow > 0 && attack.Glow < frame.Glow && Math.Abs(frame.Progress - .5f) < .00001f && frame.Glow == 1 && frame.Lift == 1,
                "The decorative glow attacks smoothly while the real word clock controls progress");
            Verify(FlowWordPresentation.Sample(word, 1200, true, true, false).Lift == 1 &&
                FlowWordPresentation.Sample(word, 1800, true, true, false).Lift == 1,
                "A held vowel settles into one steady pose instead of drifting throughout its duration");
            Verify(FlowWordPresentation.Sample(word, 1000, true, true, false).Settle == 0 &&
                FlowWordPresentation.Sample(word, 1900, true, true, false).Settle == 0 &&
                FlowWordPresentation.Sample(word, 1980, true, true, false).Settle > .85f,
                "The reading-colour release occurs only inside the final part of the actual word");
            FlowWordPresentation.Frame release = FlowWordPresentation.Sample(word, 1980, true, true, false);
            Verify(release.Active && release.Progress > .97f && release.Glow > 0 && release.Glow < .15f && release.Lift < .1f,
                "Glow and lift settle before the word ends without moving its timing boundary");
            frame = FlowWordPresentation.Sample(word, 2000, true, true, false);
            Verify(!frame.Active && frame.Complete && frame.Progress == 1 && frame.Glow == 0 && frame.Lift == 0,
                "The exact end clears every active-word decoration without a lingering highlight");
            frame = FlowWordPresentation.Sample(word, 1500, true, true, true);
            Verify(frame.Active && frame.Progress == .5f && frame.Glow == 0 && frame.Lift == 0,
                "Reduced motion keeps source timing while removing decorative motion and glow");
            frame = FlowWordPresentation.Sample(word, 1500, false, true, false);
            Verify(!frame.Allowed && !frame.Active && frame.Progress == 0 && frame.Glow == 0,
                "A neighboring row cannot gain timed-word effects from a matching word timestamp");
            word.Estimated = true; frame = FlowWordPresentation.Sample(word, 1500, true, false, false);
            Verify(!frame.Allowed && frame.Progress == 0, "Without caller permission, estimated timing cannot produce a source-looking sweep");
            frame = FlowWordPresentation.Sample(word, 1500, true, true, false);
            Verify(frame.Active && frame.Progress == .5f && word.Estimated && word.StartMs == 1000 && word.EndMs == 2000,
                "Opted-in estimated presentation leaves the source timestamps and estimated flag untouched");
            word.Estimated = false;
            var shortWord = new Plugin.LyricWord { StartMs = 1000, EndMs = 1040 };
            Verify(FlowWordPresentation.Sample(shortWord, 1020, true, true, false).Lift == .25f,
                "Short syllables move less instead of producing rapid full-height bounces");
            Verify(!FlowWordPresentation.Sample(new Plugin.LyricWord { StartMs = 10, EndMs = 10 }, 10, true, true, false).Allowed &&
                !FlowWordPresentation.Sample(new Plugin.LyricWord { StartMs = -1, EndMs = 10 }, 0, true, true, false).Allowed &&
                !FlowWordPresentation.Sample(null, 0, true, true, false).Allowed, "Missing and invalid intervals never animate");
            frame = FlowWordPresentation.Sample(new Plugin.LyricWord { StartMs = Int64.MaxValue - 1000, EndMs = Int64.MaxValue }, Int64.MaxValue - 500, true, true, false);
            Verify(frame.Active && frame.Progress == .5f && frame.Glow == 1, "Large valid timestamps do not overflow or lose their elapsed fraction");

            Application.EnableVisualStyles();
            view = new Plugin.KaraokeLyricsControl(new Plugin.MusicBeeApiInterface()) { CacheFolder = scratch };
            ((Timer)Get(view, "timer")).Stop(); Set(view, "enhancedGlow", false); Set(view, "wordLift", false); Set(view, "sovereignDisplay", true);
            Verify(!(bool)Get(view, "wordUnderline"), "The optional word underline is off by default");
            using (var font = new Font("Segoe UI", 30, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var measure = new Bitmap(360, 105))
            {
                RectangleF bounds;
                using (Graphics g = Graphics.FromImage(measure)) using (StringFormat format = Format())
                { SizeF size = g.MeasureString(word.Text, font, PointF.Empty, format); bounds = new RectangleF(18, 24, size.Width, size.Height + 6); }
                using (Bitmap baseline = Render(view, word, font, bounds, 999, true, true, BaseInk))
                using (Bitmap onset = Render(view, word, font, bounds, 1000, true, true, BaseInk))
                using (Bitmap middle = Render(view, word, font, bounds, 1500, true, true, BaseInk))
                {
                    Verify(!Equal(baseline, onset) && InkEnergy(onset) > InkEnergy(baseline),
                        "The exact onset immediately makes the current word readable while elapsed sweep remains zero");
                    float edge = bounds.Left + bounds.Width * .5f;
                    Verify(Differences(onset, middle, delegate(int x, int y) { return x < edge; }) > 30 &&
                        Differences(onset, middle, delegate(int x, int y) { return x >= (int)Math.Ceiling(edge); }) == 0,
                        "The softened sweep changes elapsed glyphs while never painting ahead of the timestamp");
                    Set(view, "wordUnderline", true);
                    using (Bitmap underlined = Render(view, word, font, bounds, 1500, true, true, BaseInk))
                        Verify(Differences(middle, underlined, delegate(int x, int y) { return x < edge; }) > 15 &&
                            Differences(middle, underlined, delegate(int x, int y) { return x >= (int)Math.Ceiling(edge); }) == 0,
                            "Opting into the underline adds visible elapsed progress and no pixels ahead of the word clock");
                    using (Bitmap beforeUnderline = Render(view, word, font, bounds, 999, true, true, BaseInk))
                    using (Bitmap onsetUnderline = Render(view, word, font, bounds, 1000, true, true, BaseInk))
                        Verify(Equal(baseline, beforeUnderline) && Equal(onset, onsetUnderline),
                            "An enabled underline stays invisible before onset and at zero elapsed progress");
                    Set(view, "wordUnderline", false);
                    using (Bitmap disabledAgain = Render(view, word, font, bounds, 1500, true, true, BaseInk))
                        Verify(Equal(middle, disabledAgain), "Switching underline off restores the original word pixels exactly");
                    Set(view, "reduceMotion", true); Set(view, "enhancedGlow", true); Set(view, "wordLift", true);
                    using (Bitmap reduced = Render(view, word, font, bounds, 1500, true, true, BaseInk))
                        Verify(Equal(middle, reduced), "Reduced-motion pixels retain the same source sweep without halo or lift");
                    Set(view, "reduceMotion", false); Set(view, "enhancedGlow", false); Set(view, "wordLift", false);
                    word.Estimated = true;
                    using (Bitmap denied = Render(view, word, font, bounds, 1500, true, false, BaseInk))
                        Verify(Equal(baseline, denied), "Estimated words remain plain when their caller has not allowed animation");
                    word.Estimated = false;
                    if (args.Length > 0) { Directory.CreateDirectory(args[0]); middle.Save(Path.Combine(args[0], "Flow_Word_Soft_Sweep.png")); }
                }
                using (Bitmap end = Render(view, word, font, bounds, 2000, true, true, BaseInk))
                {
                    using (Bitmap middle = Render(view, word, font, bounds, 1500, true, true, BaseInk))
                    using (Bitmap nearEnd = Render(view, word, font, bounds, 1999, true, true, BaseInk))
                        Verify(PixelDistance(nearEnd, end) < PixelDistance(middle, end) * .035,
                            "The last sung frame settles nearly exactly into the completed glyph instead of a hard colour pop");
                    using (Bitmap oldTrail = Render(view, word, font, bounds, 2000, false, true, (Color)Get(view, "purplePast")))
                        Verify(InkEnergy(end) > InkEnergy(oldTrail) * 1.12,
                            "Completed words retain a more readable lavender trail while the next word takes focus");
                    Set(view, "enhancedGlow", true); Set(view, "wordLift", true);
                    Set(view, "wordUnderline", true);
                    using (Bitmap decoratedEnd = Render(view, word, font, bounds, 2000, true, true, BaseInk))
                    using (Bitmap later = Render(view, word, font, bounds, 2600, true, true, BaseInk))
                        Verify(Equal(end, decoratedEnd) && Equal(end, later), "Completed words have identical steady pixels with no post-word glow or movement");
                    Set(view, "wordUnderline", false);
                }
                Set(view, "enhancedGlow", false); Set(view, "wordLift", false);
                using (Bitmap completed = Render(view, word, font, bounds, 2000, true, true, BaseInk))
                using (Bitmap beforeRelease = Render(view, word, font, bounds, 1915, true, true, BaseInk))
                using (Bitmap inRelease = Render(view, word, font, bounds, 1965, true, true, BaseInk))
                using (Bitmap lastFrame = Render(view, word, font, bounds, 1995, true, true, BaseInk))
                    Verify(PixelDistance(beforeRelease, completed) > PixelDistance(inRelease, completed) &&
                        PixelDistance(inRelease, completed) > PixelDistance(lastFrame, completed),
                        "Held-note colour settles monotonically toward its reading trail before the source end");
                using (Bitmap before = Render(view, word, font, bounds, 999, true, true, BaseInk))
                {
                    Set(view, "enhancedGlow", false); Set(view, "wordLift", false);
                    using (Bitmap undecoratedBefore = Render(view, word, font, bounds, 999, true, true, BaseInk))
                        Verify(Equal(before, undecoratedBefore), "Enabling all effects cannot reveal the word before its actual onset");
                }
                Color neighborInk = Color.FromArgb(53, 180, 140, 230);
                using (Bitmap neighbor = Render(view, word, font, bounds, 2500, false, true, neighborInk))
                using (var reference = new Bitmap(360, 105))
                {
                    using (Graphics g = Graphics.FromImage(reference)) using (StringFormat format = Format()) using (var ink = new SolidBrush(neighborInk))
                    { g.Clear(Color.Black); g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.DrawString(word.Text, font, ink, bounds.Location, format); }
                    Verify(Equal(neighbor, reference), "Neighbor colors and opacity come entirely from the scene's supplied ink");
                }
                using (var clipped = new Bitmap(360, 105)) using (Graphics g = Graphics.FromImage(clipped)) using (StringFormat format = Format())
                {
                    Set(view, "wordUnderline", true);
                    g.Clear(Color.Black); g.TranslateTransform(7, 4); g.ScaleTransform(.8f, .8f); g.SetClip(new RectangleF(5, 5, 90, 65));
                    float[] transform = g.Transform.Elements; RectangleF clip = g.ClipBounds;
                    Paint(view, g, word, font, bounds, format, 1500, true, true, BaseInk);
                    Verify(transform.SequenceEqual(g.Transform.Elements) && clip == g.ClipBounds, "Word drawing restores the caller's scene transform and clipping exactly");
                }
                using (Bitmap first = Render(view, word, font, bounds, 1510, true, true, BaseInk))
                using (Bitmap second = Render(view, word, font, bounds, 1510, true, true, BaseInk))
                    Verify(Equal(first, second), "The same lyric timestamp always paints the same word without a second animation clock");
            }
            Console.WriteLine("Flow word presentation checks: " + checks + " passed."); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally
        {
            if (view != null) { view.Stop(); view.Dispose(); }
            if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
        }
    }
}

