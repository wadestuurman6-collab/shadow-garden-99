using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using MusicBeePlugin;

internal static class EstimatedWordTimingChecks
{
    private static int checks;
    private static void Verify(bool okay, string message)
    { if (!okay) throw new Exception("FAILED: " + message); checks++; Console.WriteLine("PASS " + message); }
    private static Plugin.LyricLine Line(string text, long start, long end)
    { return new Plugin.LyricLine { Text = text, StartMs = start, EndMs = end, EndIsInferred = true }; }
    private static bool Valid(Plugin.LyricLine line)
    {
        long previous = line.StartMs;
        foreach (var word in line.Words)
        {
            if (word.StartMs != previous || word.EndMs <= word.StartMs || word.EndMs > line.EndMs ||
                !word.Estimated || !word.EndIsInferred) return false;
            previous = word.EndMs;
        }
        return line.Words.Count > 0;
    }
    [STAThread]
    private static int Main()
    {
        try
        {
            var rapid = Line("One two three four", 1000, 1250);
            Verify(EstimatedWordTiming.Populate(rapid) && Valid(rapid), "A four-word 250ms phrase has bounded nonoverlapping estimates");
            Verify(rapid.Words.First().StartMs == 1000 && rapid.Words.Last().EndMs == 1250,
                "A rapid phrase begins at its source onset and finishes at its source end");
            Verify(String.Concat(rapid.Words.Select(word => word.Text)) == rapid.Text,
                "Estimation retains every lyric token and its original whitespace");
            var dense = Line("We go so fast all words stay here", 5000, 5100);
            Verify(EstimatedWordTiming.Populate(dense) && Valid(dense) && dense.Words.All(word => word.EndMs - word.StartMs < 80),
                "Dense rap phrases can use short word ranges without imposing an overlapping80ms floor");
            var tiny = Line("one two three", 0, 3);
            Verify(EstimatedWordTiming.Populate(tiny) && Valid(tiny) && tiny.Words.All(word => word.EndMs - word.StartMs == 1),
                "Millisecond partitions reserve positive time for every remaining token");
            var impossible = Line("one two three", 0, 2);
            Verify(!EstimatedWordTiming.Populate(impossible) && impossible.Words.Count == 0,
                "An impossibly short source retains line timing instead of invalid word intervals");
            var unicode = Line("夜空 🌙 keeps   shining\r\nbright!", 2000, 2430);
            Verify(EstimatedWordTiming.Populate(unicode) && Valid(unicode) && String.Concat(unicode.Words.Select(word => word.Text)) == unicode.Text,
                "Unicode, emoji, repeated spaces and line breaks preserve their text and source bounds");
            var instrumental = Line("Hold on", 3000, 60000);
            Verify(EstimatedWordTiming.Populate(instrumental) && instrumental.Words.Last().EndMs < 12000,
                "A short phrase is not stretched over an entire long instrumental interval");
            Verify(!Plugin.LyricTimeline.HasConfirmedEnd(instrumental),
                "Generated word ends do not invent a confirmed vocal pause");
            var exact = Line("Hold", 1000, 2000);
            var original = new Plugin.LyricWord { Text = "Hold", StartMs = 1200, EndMs = 1700 };
            exact.Words.Add(original);
            Verify(!EstimatedWordTiming.Populate(exact) && exact.Words.Count == 1 && Object.ReferenceEquals(exact.Words[0], original) &&
                original.StartMs == 1200 && original.EndMs == 1700 && !original.Estimated,
                "Existing exact word data is never replaced or shifted by the estimator");
            Verify(!EstimatedWordTiming.RepairInvalid(rapid), "A valid estimated line is retained exactly rather than re-estimated on load");
            var legacy = Line("Go now", 1000, 1100);
            legacy.Words.Add(new Plugin.LyricWord { Text = "Go ", StartMs = 1000, EndMs = 1300, Estimated = true });
            legacy.Words.Add(new Plugin.LyricWord { Text = "now", StartMs = 1250, EndMs = 1600, Estimated = true });
            Verify(EstimatedWordTiming.RepairInvalid(legacy) && Valid(legacy) && legacy.Words.Last().EndMs == 1100,
                "An invalid all-estimated legacy line repairs without overrunning its next cue");
            legacy.Words[0].Estimated = false; legacy.Words[1].EndMs = 1800;
            Verify(!EstimatedWordTiming.RepairInvalid(legacy) && legacy.Words[1].EndMs == 1800 && !legacy.Words[0].Estimated,
                "Mixed real and estimated timing edits protect the whole line from automated repairs");
            exact.EndMs = 1500;
            Verify(!EstimatedWordTiming.RepairInvalid(exact) && original.EndMs == 1700,
                "Outlying exact source timing is never silently corrected as an estimate");
            Verify(!EstimatedWordTiming.Populate(null) && !EstimatedWordTiming.Populate(Line("[Chorus]", 0, 1000)) &&
                !EstimatedWordTiming.Populate(Line(" ", 0, 1000)) && !EstimatedWordTiming.Populate(Line("bad", -1, 1000)) &&
                !EstimatedWordTiming.Populate(Line("bad", 1000, 1000)), "Invalid lines, section headings and unsynced text receive no fabricated words");
            var huge = Line("A final word", Int64.MaxValue - 400, Int64.MaxValue);
            Verify(EstimatedWordTiming.Populate(huge) && Valid(huge) && huge.Words.Last().EndMs == Int64.MaxValue,
                "Large source timestamps partition without overflow");
            var lrc = Plugin.LyricsLoader.ParseLrc("[00:01.000]One two three four\n[00:01.250]Next line\n[00:02.000]End", 4000, "RAPID FIXTURE");
            Verify(lrc.IsEstimatedWordTiming && Valid(lrc.Lines[0]) && lrc.Lines[0].Words.Last().EndMs <= 1250,
                "The actual LRC parser applies the bounded estimator to short consecutive cues");
            var extraFast = Plugin.LyricsLoader.ParseLrc("[00:01.000]We go now\n[00:01.100]Go again\n[00:02.000]End", 4000, "FAST FIXTURE");
            Verify(extraFast.Lines[0].EndMs == 1100 && Valid(extraFast.Lines[0]) && extraFast.Lines[0].Words.Last().EndMs == 1100,
                "The parser does not extend a100ms line to250ms beyond the next source cue");
            var api = new Plugin.MusicBeeApiInterface();
            using (var view = new Plugin.KaraokeLyricsControl(api))
            {
                var hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                ((Timer)view.GetType().GetField("timer", hidden).GetValue(view)).Stop();
                view.SetLyrics(lrc);
                view.GetType().GetField("animatedWordFlow", hidden).SetValue(view, true);
                bool enabled = (bool)view.GetType().GetMethod("UseAnimatedWordFlow", hidden).Invoke(view, new object[] { lrc.Lines[0] });
                Verify(enabled, "Fast parsed phrases retain animated word flow instead of falling back to line highlighting");
                Verify(!SignatureLayout.HasExactWords(lrc.Lines[0]) && lrc.Lines[0].Words.All(word => word.Estimated),
                    "Fast animated estimates remain explicitly estimated rather than claimed as exact sync");
                view.Stop();
            }
            for (int span = 1; span <= 300; span++)
            {
                var sample = Line("one two three four five six seven eight nine ten", 1000, 1000 + span);
                bool populated = EstimatedWordTiming.Populate(sample);
                if (span >= 10 && (!populated || !Valid(sample))) throw new Exception("Invalid partition at span " + span);
                if (span < 10 && populated) throw new Exception("Impossible partition at span " + span);
            }
            Verify(true, "Every source span from1to300ms yields either valid partitions or an honest line-only fallback");
            Console.WriteLine("ALL ESTIMATED WORD TIMING CHECKS PASSED (" + checks + ")"); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}

