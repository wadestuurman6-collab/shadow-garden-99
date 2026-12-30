using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MusicBeePlugin;

public static partial class StudioTools
{
    private static readonly Regex ChorusTitle = new Regex(
        @"^\s*\[\s*(?:chorus|hook|refrain)(?=\s|\d|[:\-–—\]])[^\]]{0,48}\]\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal readonly struct ChorusCue
    {
        internal readonly long Start, End;
        internal readonly bool Inferred;
        internal ChorusCue(long start, long end, bool inferred)
        { Start = start; End = end; Inferred = inferred; }
    }

    private static void AddCue(List<ChorusCue> cues, List<Plugin.LyricLine> lines, int first, int last, bool inferred)
    {
        long start = Plugin.LyricTimeline.VocalStart(lines[first]);
        long stop = Plugin.LyricTimeline.VocalEnd(lines[last]);
        long next = last + 1 < lines.Count && lines[last + 1] != null
            ? lines[last + 1].StartMs : long.MaxValue;
        if (stop <= lines[last].StartMs) stop = next;
        if (next > lines[last].StartMs) stop = Math.Min(next, stop);
        if (stop > start) cues.Add(new ChorusCue(start, stop, inferred));
    }

    private static bool LongBreak(Plugin.LyricLine left, Plugin.LyricLine right)
    {
        long end = left.EndMs;
        return right.StartMs - left.StartMs > 15000 ||
            (end > left.StartMs && right.StartMs - end >= 6500);
    }

    internal static List<ChorusCue> DetectChoruses(Plugin.LyricsDocument doc)
    {
        var cues = new List<ChorusCue>();
        var lines = doc?.Lines;
        if (lines == null || !doc.IsSynced || lines.Count == 0) return cues;
        bool named = false;
        int first = -1, last = -1;
        for (int i = 0; i <= lines.Count; i++)
        {
            var row = i == lines.Count ? null : lines[i];
            bool heading = row != null && (Plugin.LyricTimeline.IsSectionHeading(row.Text) ||
                ChorusTitle.IsMatch(row.Text ?? ""));
            if (row == null || heading || (first >= 0 && LongBreak(lines[last], row)))
            {
                if (first >= 0) AddCue(cues, lines, first, last, false);
                named = heading && ChorusTitle.IsMatch(row.Text ?? "");
                first = last = -1;
            }
            else if (named && SignatureLayout.IsSeekable(doc, row))
            {
                if (first < 0) first = i;
                last = i;
            }
        }
        if (cues.Count > 0 || lines.Count < 4 || lines.Count > 2500) return cues;

        // Intern adjacent rows, then extend each matching window by one row per
        // pass. Only non-overlapping copies count. This bounds work even when
        // every line in a file is the same. Never infer from a repeated word.
        var ids = new Dictionary<string,int>(StringComparer.Ordinal);
        var rowIds = new int[lines.Count];
        var keys = new int[lines.Count];
        var lengths = new int[lines.Count];
        var boundary = new bool[lines.Count];
        for (int i = 0; i < lines.Count; i++)
        {
            var row = lines[i];
            if (!SignatureLayout.IsSeekable(doc, row) || row.Text.Length > 600) continue;
            var key = SearchKey(row.Text);
            if (key.Length < 2) continue;
            if (!ids.TryGetValue(key, out int id)) ids.Add(key, id = ids.Count + 1);
            keys[i] = rowIds[i] = id;
            lengths[i] = key.Length;
            boundary[i] = i > 0 && rowIds[i - 1] != 0 && (lines[i - 1].StartMs >= row.StartMs ||
                LongBreak(lines[i - 1], row));
        }
        int bestScore = 0, bestWidth = 0;
        List<int> best = null;
        for (int width = 2; width <= Math.Min(12, lines.Count / 2); ++width)
        {
            var groups = new Dictionary<long,List<int>>();
            int[] expanded = new int[lines.Count];
            var all = new List<List<int>>();
            for (int i = 0; i + width <= lines.Count; ++i)
            {
                int end = i + width - 1;
                if (keys[i] == 0 || rowIds[end] == 0 || boundary[end] ||
                    lines[end].StartMs - lines[i].StartMs > 45000) continue;
                long key = ((long)keys[i] << 32) | (uint)rowIds[end];
                if (!groups.TryGetValue(key, out var starts))
                {
                    starts = new List<int>();
                    groups.Add(key, starts);
                    all.Add(starts);
                }
                if (starts.Count == 0 || i - starts[starts.Count - 1] >= width) starts.Add(i);
                expanded[i] = starts[0] + 1;
            }
            bool repeated = false;
            foreach (var starts in all)
            {
                if (starts.Count < 2) continue;
                repeated = true;
                int chars = 0;
                bool distinct = false;
                for (int j = starts[0]; j < starts[0] + width; j++)
                {
                    chars += lengths[j];
                    if (rowIds[j] != rowIds[starts[0]]) distinct = true;
                }
                if (!distinct || chars < 14) continue;
                int score = width * (Math.Min(starts.Count, 6) + 1);
                if (score <= bestScore) continue;
                bestScore = score;
                best = starts;
                bestWidth = width;
            }
            if (!repeated) break;
            keys = expanded;
        }
        if (best != null)
            foreach (int start in best) AddCue(cues, lines, start, start + bestWidth - 1, true);
        return cues;
    }
}

public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private readonly struct ChorusRange
        {
            public readonly int StartMs, EndMs;
            public readonly bool Inferred;
            public ChorusRange(int start, int end, bool inferred)
            { StartMs = start; EndMs = end; Inferred = inferred; }
        }

        private LyricsDocument chorusDoc;
        private string chorusIdentity;
        private int chorusDuration, chorusOffset;
        private List<StudioTools.ChorusCue> chorusCues;
        private ChorusRange[] projectedChoruses;
        private static readonly ChorusRange[] NoChoruses = new ChorusRange[0];

        private void ResetChorusTrack()
        {
            chorusDoc = null;
            chorusIdentity = null;
            chorusCues = null;
            projectedChoruses = null;
        }

        private void BindChorusLyrics()
        {
            ResetChorusTrack();
            if (parentPanel == null && document != null && document.IsSynced)
            {
                chorusDoc = document;
                chorusIdentity = trackIdentity;
                chorusCues = StudioTools.DetectChoruses(document);
            }
        }

        private ChorusRange[] ChorusRanges(int duration)
        {
            if (parentPanel != null) return document == RootView.document ? RootView.ChorusRanges(duration) : NoChoruses;
            if (controlStopped || duration <= 0 || chorusDoc != document || chorusIdentity != trackIdentity ||
                chorusCues == null || chorusCues.Count == 0 || !document.IsSynced) return NoChoruses;
            if (projectedChoruses != null && duration == chorusDuration && chorusOffset == lyricOffsetMs)
                return projectedChoruses;
            var markers = new List<ChorusRange>();
            foreach (var cue in chorusCues)
            {
                int a = RequiemTools.AudioTime(cue.Start, lyricOffsetMs, duration);
                int b = RequiemTools.AudioTime(cue.End, lyricOffsetMs, duration);
                if (RequiemTools.ValidRange(a, b, duration) &&
                    (markers.Count == 0 || a >= markers[markers.Count - 1].EndMs))
                    markers.Add(new ChorusRange(a, b, cue.Inferred));
                if (markers.Count == 64) break;
            }
            chorusDuration = duration;
            chorusOffset = lyricOffsetMs;
            return projectedChoruses = markers.ToArray();
        }

        private bool HasChorus => ChorusRanges(RootView.AudioDuration()).Length > 0;
        private void NextChorus() => NavigateChorus(false);
        private void LoopChorus() => NavigateChorus(true);

        private void NavigateChorus(bool loop)
        {
            var root = RootView;
            var markers = ChorusRanges(root.AudioDuration());
            if (markers.Length == 0)
            {
                root.Flash("No chorus found in the synced lyrics.");
                return;
            }
            int position = root.AudioPosition(), index = 0;
            for (int i = 0; i < markers.Length; i++)
            {
                if (position < markers[i].StartMs || (loop && position < markers[i].EndMs))
                { index = i; break; }
            }
            var target = markers[index];
            if (markers != ChorusRanges(root.AudioDuration())) return;
            if (loop ? root.StartPractice(target.StartMs, target.EndMs) : root.SeekAudio(target.StartMs))
            {
                root.FollowAfterJump();
                root.Flash((loop ? "Looping " : "") + (target.Inferred ? "Repeated passage " : "Chorus ") +
                    (index + 1) + " / " + markers.Length + "  ·  " + StudioTools.Clock(target.StartMs));
            }
            else root.Flash("MusicBee could not seek this track.");
        }
    }
}
