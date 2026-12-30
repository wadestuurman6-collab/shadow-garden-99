using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using MusicBeePlugin;

internal static class VocalTimingChecks
{
    private static readonly BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;
    private static void Check(bool value, string label)
    { checks++; if (!value) throw new Exception("FAILED: " + label); Console.WriteLine("PASS " + label); }
    private static void Set(object target, string field, object value) { target.GetType().GetField(field, Hidden).SetValue(target, value); }
    private static object Call(object target, string method, params object[] arguments)
    { return target.GetType().GetMethod(method, Hidden).Invoke(target, arguments); }
    private static Bitmap Draw(Plugin.KaraokeLyricsControl view, Plugin.LyricLine line, int time)
    {
        var image = new Bitmap(700, 220);
        using (var g = Graphics.FromImage(image))
        { g.Clear(Color.Black); Call(view, "DrawFlowCurrent", g, line, (long)time, new RectangleF(30, 35, 630, 150), 30f); }
        return image;
    }
    private static int Different(Bitmap one, Bitmap two)
    {
        int different = 0;
        for (int y = 0; y < one.Height; y++) for (int x = 0; x < one.Width; x++)
            if (one.GetPixel(x, y) != two.GetPixel(x, y)) different++;
        return different;
    }

    [STAThread]
    private static int Main()
    {
        Plugin.KaraokeLyricsControl view = null;
        string scratch = Path.Combine(Path.GetTempPath(), "SG_Vocal_" + Guid.NewGuid().ToString("N"));
        try
        {
            var lineOnly = Plugin.LyricsLoader.ParseLrc("[00:00.000]First phrase with several words\n[00:10.000]Next phrase", 20000, "LINE FIXTURE");
            var first = lineOnly.Lines[0];
            Check(first.EndIsInferred && first.Words.All(word => word.Estimated && word.EndIsInferred),
                "Ordinary LRC keeps generated word durations explicitly estimated");
            Check(!lineOnly.HasTrueWordTiming && lineOnly.TimingBadge == "LINE SYNC", "Line-only sources advertise line timing without simulated word accuracy");
            Check(Plugin.LyricTimeline.ActiveLine(lineOnly, -1) == -1 && Plugin.LyricTimeline.ActiveLine(lineOnly, 0) == 0,
                "The first line activates exactly on its declared millisecond");
            Check(Plugin.LyricTimeline.ActiveLine(lineOnly, 9999) == 0 && Plugin.LyricTimeline.ActiveLine(lineOnly, 10000) == 1,
                "Adjacent line boundaries do not introduce an early or late row");
            Check(Plugin.LyricTimeline.IsSinging(first, 0) && Plugin.LyricTimeline.IsSinging(first, 9999) && !Plugin.LyricTimeline.IsSinging(first, 10000),
                "A line-only cue uses its whole declared range, ending exclusively");
            Check(Plugin.LyricTimeline.ActiveWord(first, 250) == -1 && Plugin.LyricTimeline.ActiveWord(first, 900) == -1,
                "Generated word weights never masquerade as active sung words");
            Check(!Plugin.LyricTimeline.HasConfirmedEnd(first), "An inferred next-row boundary is not evidence of a vocal pause");
            var cue = SignatureLayout.Cue(lineOnly, 0, 9000);
            Check(cue.Current == 0 && !cue.Waiting && !cue.ConfirmedPause, "A short estimated phrase does not invent silence before the next line");

            var exact = Plugin.LyricsLoader.ParseLrc("[00:00.000]<00:02.000>Hello <00:03.000>world<00:04.000>\n[00:06.000]Next line", 10000, "ELRC FIXTURE");
            var words = exact.Lines[0];
            Check(words.Words.Count == 2 && words.Words[1].EndMs == 4000 && !words.Words[1].EndIsInferred,
                "A terminal Enhanced LRC timestamp closes the last word without creating an empty sung word");
            Check(SignatureLayout.HasExactWords(words) && Plugin.LyricTimeline.VocalStart(words) == 2000 && Plugin.LyricTimeline.VocalEnd(words) == 4000,
                "Verified word boundaries override an earlier declared row start for vocal emphasis");
            Check(!Plugin.LyricTimeline.IsSinging(words, 1999) && Plugin.LyricTimeline.IsSinging(words, 2000) &&
                Plugin.LyricTimeline.IsSinging(words, 3999) && !Plugin.LyricTimeline.IsSinging(words, 4000),
                "Exact vocal emphasis uses a half-open interval with no pre-light or trailing grace");
            cue = SignatureLayout.Cue(exact, 0, 1999);
            Check(cue.Current == -1 && cue.Next == 0 && cue.Intro && cue.Waiting && cue.Remaining == 1,
                "A visible row waits for its first actual word onset and counts down to that word");
            cue = SignatureLayout.Cue(exact, 1, 2000);
            Check(cue.Current == 0 && !cue.Waiting && cue.Remaining == 4000,
                "A stale future row hint cannot advance vocal emphasis beyond raw playback");
            cue = SignatureLayout.Cue(exact, -1, 4000);
            Check(cue.Current == -1 && cue.Waiting && cue.ConfirmedPause && cue.Next == 1 && cue.Remaining == 2000,
                "An explicit word end ends emphasis immediately while preserving the next vocal cue");
            cue = SignatureLayout.Cue(exact, 1, 1999);
            Check(cue.Current == -1 && cue.Next == 0 && cue.Remaining == 1, "Seeking backward before onset immediately restores the waiting state");
            Check(Plugin.LyricTimeline.ActiveWord(words, 1999) == -1 && Plugin.LyricTimeline.ActiveWord(words, 2000) == 0 &&
                Plugin.LyricTimeline.ActiveWord(words, 3000) == 1 && Plugin.LyricTimeline.ActiveWord(words, 4000) == -1,
                "Word selection changes on exact onset and end boundaries");
            string exported = Plugin.LyricsTools.ExportEnhancedLrc(exact);
            var restored = Plugin.LyricsLoader.ParseLrc(exported, 10000, "ROUND TRIP");
            Check(restored.Lines[0].Words.Count == 2 && Plugin.LyricTimeline.VocalEnd(restored.Lines[0]) == 4000 &&
                Plugin.LyricTimeline.HasConfirmedEnd(restored.Lines[0]), "Export and reload preserve a source-provided final word boundary");

            var onsetOnly = Plugin.LyricsLoader.ParseLrc("[00:00.000]<00:02.000>Hello <00:03.000>world\n[00:10.000]Next line", 15000, "WORD STARTS");
            Check(onsetOnly.Lines[0].Words.Last().EndIsInferred && !Plugin.LyricTimeline.HasConfirmedEnd(onsetOnly.Lines[0]),
                "Word-start timestamps do not claim a verified final vocal end");
            Check(SignatureLayout.Cue(onsetOnly, 0, 8000).Current == 0,
                "A source with no recorded word end does not manufacture a silent gap");
            var malformed = Plugin.LyricsLoader.ParseLrc("[00:01.000]Untimed prefix <00:02.000>covered<00:03.000>\n[00:05.000]Next", 9000, "PARTIAL");
            Check(!malformed.HasTrueWordTiming && !SignatureLayout.HasExactWords(malformed.Lines[0]),
                "Partial word coverage cannot advertise exact word timing");
            malformed = Plugin.LyricsLoader.ParseLrc("[00:01.000]<00:03.000>one <00:02.000>two\n[00:05.000]Next", 9000, "REVERSED");
            Check(!malformed.HasTrueWordTiming && !SignatureLayout.HasExactWords(malformed.Lines[0]),
                "Backward word timestamps fall back to honest line timing");

            string yaml = "version: '1.0'\nlines:\n  - text: 'First'\n    start_ms: 1000\n    end_ms: 2000\n  - text: 'Next'\n    start_ms: 5000\n    end_ms: 6000\n";
            var ranged = Plugin.LyricsLoader.ParseLyricsfile(yaml, 10000, "EXPLICIT LINE ENDS");
            Check(!ranged.Lines[0].EndIsInferred && Plugin.LyricTimeline.HasConfirmedEnd(ranged.Lines[0]),
                "A source-provided line end remains distinguishable from an inferred duration");
            cue = SignatureLayout.Cue(ranged, 0, 2000);
            Check(cue.Current == -1 && cue.ConfirmedPause && cue.Next == 1 && cue.Remaining == 3000,
                "Explicit line ends stop whole-line emphasis without claiming word-level alignment");
            var copied = LyricsWorkshopTools.Copy(onsetOnly);
            Check(copied.Lines[0].EndIsInferred && copied.Lines[0].Words.Last().EndIsInferred,
                "Workshop document copies preserve inferred-boundary provenance");
            var sectioned = Plugin.LyricsLoader.ParseLrc("[00:00.000][Intro]\n[00:02.000]Sing\n[00:04.000]\n[00:06.000][Chorus]\n[00:08.000]Again\n[00:10.000][Outro]", 14000, "BREAKS");
            Check(sectioned.Lines[0].Words.Count == 0 && !Plugin.LyricTimeline.IsSinging(sectioned.Lines[0], 500),
                "A timestamped section heading never receives generated singing words");
            cue = SignatureLayout.Cue(sectioned, 2, 5000);
            Check(cue.Current == -1 && cue.Waiting && cue.Next == 4 && cue.Remaining == 3000, "Explicit blanks wait across section headings until the next sung line");
            Check(SignatureLayout.Cue(sectioned, 5, 11000).Finished, "An explicit outro finishes the vocal timeline without an invented next line");

            int raw = 0; Plugin.PlayState state = Plugin.PlayState.Paused;
            var api = new Plugin.MusicBeeApiInterface { Player_GetPosition = delegate { return raw; }, Player_GetPlayState = delegate { return state; } };
            view = new Plugin.KaraokeLyricsControl(api) { Size = new Size(700, 500) };
            ((System.Windows.Forms.Timer)view.GetType().GetField("timer", Hidden).GetValue(view)).Stop();
            Set(view, "signatureStyle", false); Set(view, "perSongTiming", false); Set(view, "lyricOffsetMs", -1000);
            Check((int)Call(view, "ReadPosition") == -1000 && !Plugin.LyricTimeline.IsSinging(first, (int)Call(view, "ReadPosition")),
                "A negative offset preserves pre-zero lyric time instead of pre-lighting a timestamp-zero line");
            raw = 999; Check((int)Call(view, "ReadPosition") == -1, "A delayed first line remains inactive one millisecond before its offset");
            raw = 1000; Check((int)Call(view, "ReadPosition") == 0, "The delayed timestamp-zero lyric starts at the exact calibrated time");
            raw = 3200; Set(view, "lyricOffsetMs", 0); int paused = (int)Call(view, "ReadPosition"); Thread.Sleep(35);
            Check(paused == 3200 && (int)Call(view, "ReadPosition") == paused, "A paused raw clock never advances through elapsed wall time");
            state = Plugin.PlayState.Playing; raw = 3110;
            Check((int)Call(view, "ReadPosition") == 3110, "A small backward seek is not held ahead by a monotonic clock filter");
            Thread.Sleep(25); Check((int)Call(view, "ReadPosition") == 3110, "Repeated stale host samples never extrapolate lyrics past the host clock");
            raw = 8500; Check((int)Call(view, "ReadPosition") == 8500, "A forward seek is accepted immediately");
            raw = Int32.MaxValue; Set(view, "lyricOffsetMs", 3000);
            Check((int)Call(view, "ReadPosition") == Int32.MaxValue, "Extreme raw host positions cannot overflow the effective lyric clock");
            Set(view, "lyricOffsetMs", 0); view.SetLyrics(lineOnly);
            using (var one = Draw(view, first, 250)) using (var two = Draw(view, first, 900))
                Check(Different(one, two) == 0, "Legacy flow renders line-only words with stable whole-line emphasis instead of guessed progressive sweeps");
            view.SetLyrics(exact);
            using (var one = Draw(view, words, 2200)) using (var two = Draw(view, words, 2700))
                Check(Different(one, two) > 20, "Verified word timings still produce actual progress through the sung word");
            using (var image = new Bitmap(700, 500)) using (var graphics = Graphics.FromImage(image))
            {
                view.SetLyrics(lineOnly);
                Check(!(bool)Call(view, "DrawInstrumentalBreak", graphics, 5000L), "Legacy interlude rendering cannot infer silence from generated word weights");
                view.SetLyrics(ranged);
                var longGap = Plugin.LyricsLoader.ParseLyricsfile(yaml.Replace("5000", "10000").Replace("6000", "11000"), 14000, "LONG EXPLICIT GAP");
                view.SetLyrics(longGap);
                Check((bool)Call(view, "DrawInstrumentalBreak", graphics, 5000L), "Legacy interlude rendering still recognizes an explicit source-provided long gap");
            }
            Directory.CreateDirectory(scratch); Plugin.LyricsLoader.SaveCache(scratch, "verified-end", exact);
            var cached = Plugin.LyricsLoader.LoadCache(scratch, "verified-end", 10000);
            Check(cached != null && Plugin.LyricTimeline.VocalEnd(cached.Lines[0]) == 4000 && Plugin.LyricTimeline.HasConfirmedEnd(cached.Lines[0]),
                "Persistent lyric caches preserve recorded terminal-word end boundaries");
            Console.WriteLine("ALL VOCAL TIMING CHECKS PASSED (" + checks + ")"); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally
        {
            if (view != null) { view.Stop(); view.Dispose(); }
            try { if (Directory.Exists(scratch)) Directory.Delete(scratch, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}

