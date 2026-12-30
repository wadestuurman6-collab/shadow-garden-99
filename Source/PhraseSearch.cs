using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MusicBeePlugin;

public static partial class StudioTools
{
    private static string SearchKey(string input)
    {
        string value = (input ?? "").Trim();
        try { value = value.Normalize(NormalizationForm.FormD); }
        catch (ArgumentException) { } // Keep malformed tag text searchable.
        var result = new StringBuilder(value.Length);
        bool gap = false;
        foreach (char c in value)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark ||
                c == '\'' || c == '’' || c == '‘') continue;
            if (char.IsWhiteSpace(c) || char.IsPunctuation(c)) { gap = result.Length != 0; continue; }
            if (gap) result.Append(' ');
            gap = false;
            result.Append(char.ToUpperInvariant(c));
        }
        return result.ToString();
    }

    // Each result retains its original row, so timestamps, accents and saved lyrics are untouched.
    public static List<int> FindPassages(Plugin.LyricsDocument doc, string query, out HashSet<int> pairs)
    {
        var rows = new List<int>();
        pairs = new HashSet<int>();
        if (doc == null) return rows;
        string raw = (query ?? "").Trim(), key = SearchKey(raw);
        bool split = key.Contains(" ");
        string previous = "";
        for (int i = 0; i < doc.Lines.Count; ++i)
        {
            string text = doc.Lines[i].Text ?? "";
            string current = key.Length == 0 ? "" : SearchKey(text);
            bool heading = Plugin.LyricTimeline.IsSectionHeading(text);
            if (split && !heading && previous.Length != 0 && current.Length != 0 &&
                (rows.Count == 0 || rows[rows.Count - 1] != i - 1))
            {
                int p = (previous + " " + current).IndexOf(key, StringComparison.Ordinal);
                if (p >= 0 && p < previous.Length && p + key.Length > previous.Length + 1)
                {
                    rows.Add(i - 1);
                    pairs.Add(i - 1);
                }
            }
            if (raw.Length == 0 || (key.Length != 0 && current.Contains(key)) ||
                CultureInfo.InvariantCulture.CompareInfo.IndexOf(text, raw,
                    CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
                rows.Add(i);
            previous = heading ? "" : current;
        }
        return rows;
    }
}
