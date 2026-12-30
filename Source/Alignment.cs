using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using Line = MusicBeePlugin.Plugin.LyricLine;
using Word = MusicBeePlugin.Plugin.LyricWord;
using Document = MusicBeePlugin.Plugin.LyricsDocument;

namespace MusicBeePlugin;

// A session owns a private timeline. A syllable is a clip over the already shaped
// word, never a new word. Word-level timing, wrapping and the raw source survive.
public sealed class VocalAlignment
{
    public sealed class Syllable
    {
        public string Prefix, Through;
        public long Start, End;
    }
    public readonly Dictionary<Word, Syllable[]> Highlights = new Dictionary<Word, Syllable[]>();
    public readonly Document Preview;
    public int AdjustedLines, AdjustedWords, Parts, MatchedParts;
    public int[] Events { get; private set; }
    public int Offset { get; private set; }

    private static readonly Regex Latin = new Regex(@"^([^\p{L}\p{M}]*)([a-zA-ZÀ-ÖØ-öø-ÿ]+)[^\p{L}\p{M}]*$");
    private static readonly Regex Nuclei = new Regex(@"[aeiouyàáâãäåæèéêëìíîïòóôõöøùúûüýÿ]+");
    private static readonly Regex Hangul = new Regex(@"^([^\p{L}\p{M}]*)([가-힣]+)[^\p{L}\p{M}]*$");

    public static int[] Breaks(string text)
    {
        // Be conservative around mixed scripts, grapheme clusters and phrases.
        if (string.IsNullOrWhiteSpace(text) || text.Length > 80) return new int[0];
        var block = Hangul.Match(text);
        if (block.Success) return Enumerable.Range(1, block.Groups[2].Length - 1)
            .Select(i => i + block.Groups[2].Index).ToArray();
        var match = Latin.Match(text);
        if (!match.Success) return new int[0];
        var stem = match.Groups[2].Value.ToLowerInvariant();
        int offset = match.Groups[2].Index;
        var groups = Nuclei.Matches(stem);
        var points = new List<int>();
        for (int i = 1; i < groups.Count; i++)
        {
            int index = groups[i].Index;
            if (index == stem.Length - 1 && stem[index] == 'e'
                && !(stem.EndsWith("le", StringComparison.Ordinal) && index >= 3
                    && groups[i-1].Index + groups[i-1].Length <= index - 2)) continue;
            if (i == 1 && groups[0].Value == "y" && groups[0].Index == 0) continue;
            int first = groups[i-1].Index + groups[i-1].Length;
            int cut = Math.Max(first, index - 1);
            if (index - first >= 2 && Regex.IsMatch(stem.Substring(index-2,2), "^(sh|th|ch|ph|wh|tr|pr|bl|pl|gr|cl|dr)$")) cut--;
            points.Add(offset + cut);
        }
        return points.ToArray();
    }

    private long Snap(long target, long radius)
    {
        if (Events.Length == 0 || radius < 1) return target;
        int ix = Array.BinarySearch(Events, (int)(target - Offset));
        if (ix >= 0) return target;
        ix = ~ix;
        long best = target;
        for (int n = Math.Max(0, ix-1); n <= Math.Min(ix, Events.Length-1); n++)
        {
            long hit = (long)Events[n] + Offset;
            if (hit >= 0 && Math.Abs(hit-target) <= radius)
            {
                best = hit;
                radius = Math.Abs(hit-target)-1;
            }
        }
        return best;
    }

    public VocalAlignment(Document input, int offset, int[] hits, bool syllables,
                          long first = 0, int deltaA = 0, long last = 0, int deltaB = 0)
    {
        if (input == null || !input.IsSynced || input.Lines.Count == 0 ||
            input.Lines.Any(l => l == null || l.Words == null || l.Words.Any(w => w == null)))
            throw new ArgumentException("Load timed lyrics first.");
        if (Math.Abs((long)deltaA) > 5000 || Math.Abs((long)deltaB) > 5000 ||
            (deltaA != deltaB && (last-first < 2500 || Math.Abs(deltaB-deltaA) > (last-first)*.4)))
            throw new ArgumentException("Choose A before B, farther apart, with moderate corrections.");
        Events = (hits ?? new int[0]).Where(t => t >= 0 && t <= 1200000).Distinct().OrderBy(t => t).ToArray();
        Offset = offset;
        long Map(long t)
        {
            if (t < 0) return t;
            double factor = deltaA == deltaB ? 0 : Math.Max(0, Math.Min(1, (double)(t-first)/(last-first)));
            return Math.Max(0, t + deltaA + (long)Math.Round(factor * (deltaB-deltaA)));
        }
        Preview = new Document { Raw = input.Raw, Source = input.Source, Quality = input.Quality,
            HasTrueWordTiming = input.HasTrueWordTiming, IsSynced = true, IsEstimatedWordTiming = input.IsEstimatedWordTiming };
        for (int i = 0; i < input.Lines.Count; i++)
        {
            Line old = input.Lines[i];
            long mapped = Map(old.StartMs), stop = Map(old.EndMs);
            bool timed = SignatureLayout.IsSeekable(input, old) && old.EndMs > old.StartMs;
            bool estimate = timed && old.Words.All(w => w.Estimated);
            long begin = mapped;
            if (estimate && !((deltaA != 0 || deltaB != 0) && (old.StartMs == first || old.StartMs == last)))
            {
                long radius = Math.Min(320, (stop-mapped)/3);
                if (i > 0) radius = Math.Min(radius, (mapped-Map(input.Lines[i-1].StartMs)-1)/2);
                if (i+1 < input.Lines.Count) radius = Math.Min(radius, (Map(input.Lines[i+1].StartMs)-mapped-1)/2);
                begin = Snap(mapped, radius);
            }
            if (timed && stop <= begin) throw new ArgumentException("This shift pushes a line before the song starts.");
            if (begin != old.StartMs && timed) AdjustedLines++;
            var line = new Line { StartMs=begin, EndMs=stop, Text=old.Text, EndIsInferred=old.EndIsInferred };
            Preview.Lines.Add(line);
            long InLine(long t)
            {
                if (begin == mapped || t < old.StartMs || t > old.EndMs) return Map(t);
                return begin + (long)Math.Round((Map(t)-mapped)*(double)(stop-begin)/(stop-mapped));
            }
            foreach (var w in old.Words)
            {
                var copy = new Word { StartMs = InLine(w.StartMs), EndMs = InLine(w.EndMs),
                    Estimated = w.Estimated, EndIsInferred = w.EndIsInferred, Text = w.Text };
                if (w.EndMs > w.StartMs && copy.EndMs <= copy.StartMs)
                    throw new ArgumentException("A correction would collapse a word. Use a smaller shift.");
                line.Words.Add(copy);
            }
            if (!timed) continue;
            if (estimate && (syllables || Events.Length > 0) && EstimatedWordTiming.Populate(line))
                Preview.IsEstimatedWordTiming = true;
            for (int j = 1; estimate && j < line.Words.Count; j++)
            {
                var prev = line.Words[j-1];
                var word = line.Words[j];
                if (prev.EndMs != word.StartMs) continue;
                long radius = Math.Min(130, Math.Min(prev.EndMs-prev.StartMs, word.EndMs-word.StartMs)/3);
                long snapped = Snap(word.StartMs, radius);
                if (snapped != word.StartMs) AdjustedWords++;
                prev.EndMs = word.StartMs = snapped;
            }
            if (syllables) foreach (Word w in line.Words) AddHighlight(w);
        }
    }

    private void AddHighlight(Word word)
    {
        int[] cuts = Breaks(word.Text);
        int count = cuts.Length + 1;
        long span = word.EndMs - word.StartMs;
        if (count == 1 || span < 65*count) return;
        var parts = new Syllable[count];
        long start = word.StartMs;
        for (int j=0; j<count; j++)
        {
            long inferred = word.StartMs + span * (j+1)/count;
            long end = j==count-1 ? word.EndMs : Snap(inferred, Math.Min(100, span / count / 3));
            if (end != inferred) MatchedParts++;
            parts[j] = new Syllable {
                Prefix = j==0 ? "" : word.Text.Substring(0,cuts[j-1]),
                Through = j==count-1 ? word.Text.TrimEnd() : word.Text.Substring(0,cuts[j]),
                Start = start, End = end
            };
            start = end;
        }
        Highlights.Add(word, parts);
        Parts += count;
    }
}

internal static class AlignmentWorker
{
    internal static int[] Detect(string audio, bool stem, int duration, IProgress<string> progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string script = SingingEngineFiles.Extract("", "Alignment.py");
        string python = SingingEngineFiles.RealPython(SingingEngineFiles.Python);
        string Q(string x) => SingingTools.QuoteArgument(x);
        var start = new ProcessStartInfo {
            FileName=python, WorkingDirectory=Path.GetDirectoryName(script), UseShellExecute=false, CreateNoWindow=true,
            Arguments="-I -B -X utf8 -u " + Q(script) + " " + Q(audio) + " " + Q(SingingEngineFiles.Root)
                      + (stem ? " stem " : " mix ") + duration.ToString(CultureInfo.InvariantCulture),
            RedirectStandardOutput=true, RedirectStandardError=true, StandardOutputEncoding=Encoding.UTF8
        };
        foreach (var name in new[] { "PYTHONHOME", "PYTHONPATH", "PYTHONEXECUTABLE", "__PYVENV_LAUNCHER__" })
            start.EnvironmentVariables.Remove(name);
        if (python != SingingEngineFiles.Python) start.EnvironmentVariables["__PYVENV_LAUNCHER__"] = SingingEngineFiles.Python;
        start.EnvironmentVariables["TORCH_HOME"] = Path.Combine(SingingEngineFiles.Root, "models");
        start.EnvironmentVariables["HF_HUB_OFFLINE"] = "1";
        token.ThrowIfCancellationRequested();
        using (var process = Process.Start(start))
        {
            process.BeginErrorReadLine();
            SingingProcessJob job = null;
            try { job = new SingingProcessJob(process); }
            catch (IOException) { } // Direct kill below also closes the decoder's pipe.
            using (job)
            using (token.Register(() => { try { if (!process.HasExited) process.Kill(); } catch { } }))
            {
                string result = null, problem = "Local analysis stopped. Check the Singing Room engine.", line;
                while ((line = process.StandardOutput.ReadLine()) != null)
                {
                    token.ThrowIfCancellationRequested();
                    if (line.StartsWith("stage ")) progress.Report(line.Substring(6));
                    if (line.StartsWith("hits ")) result = line.Substring(5);
                    if (line.StartsWith("problem ")) problem = line.Substring(8);
                }
                process.WaitForExit();
                token.ThrowIfCancellationRequested();
                if (result == null || process.ExitCode != 0) throw new InvalidOperationException(problem);
                if (result.Length == 0) throw new InvalidOperationException("No clear vocal entrances found. Try manual timing marks.");
                return result.Split(',').Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToArray();
            }
        }
    }
}

