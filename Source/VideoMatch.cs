using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace MusicBeePlugin;

internal static class VideoMatch
{
    private const int MaxEntries = 2000;
    private const int MaxSubfolderDepth = 2;
    private const string Separator = " - ";
    private const RegexOptions IgnoreCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly HashSet<string> VideoExtensions = new HashSet<string>(
        new[] { ".mp4", ".m4v", ".webm", ".mov" }, StringComparer.OrdinalIgnoreCase);

    private static readonly Regex MediaTag = new Regex(
        @"[\[(]\s*(?<type>(?:official\s+)?(?:hd\s+)?(?:music\s+video|lyric(?:s)?\s+video|video|visuali[sz]er|audio|lyrics))\s*[\])]",
        IgnoreCase);

    private static readonly Regex QualityTag = new Regex(
        @"\s*(?:[\[(](?:(?:480|720|1080|1440|2160)p(?:60)?|[248]k|hd|uhd)[\])]|(?<=\s)(?:1080p|720p|HD))\s*$",
        IgnoreCase);

    private static readonly Regex FeatureTag = new Regex(
        @"\s+(?:[\[(](?:ft\.?|feat\.?|featuring|with)\s+(?<credits>[^)\]]+)[\])]|(?:ft\.?|feat\.?|featuring)\s+(?<credits>[^(\[\])]+?)(?=\s*[\[(]|$))",
        IgnoreCase);

    private static readonly Regex InstrumentalCredit = new Regex(
        @"\s+[\[(]with instrumental by [^)\]]+[\])]", IgnoreCase);

    private static readonly Regex AlternateVersion = new Regex(
        @"\b(?:remix(?:ed)?|live|acoustic|cover|clean|explicit|version|edition|instrumental|karaoke|demo|remaster(?:ed)?|reaction|sped|slowed|extended|edit|loop|nightcore|reverb|mix|part|pt|reprise|flip)\b",
        IgnoreCase);

    internal static string Find(string folder, string artist, string title)
    {
        if (string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(artist) ||
            string.IsNullOrWhiteSpace(title))
            return null;

        FileAttributes? rootAttributes = ReadAttributes(folder);
        if (rootAttributes == null ||
            (rootAttributes.Value & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
            return null;

        var track = new Credits(artist, title);
        if (track.Title.Length == 0 || track.Artist.Length == 0)
            return null;

        var directories = new Queue<Tuple<string, int>>();
        directories.Enqueue(Tuple.Create(folder, 0));
        int entries = 0;
        string bestPath = null;
        int bestScore = 0;
        bool tied = false;
        string barePath = null;
        int bareCount = 0;
        bool opposingArtist = false;

        while (directories.Count > 0)
        {
            var directory = directories.Dequeue();
            try
            {
                foreach (string path in Directory.EnumerateFileSystemEntries(directory.Item1))
                {
                    if (++entries > MaxEntries)
                        return null;

                    FileAttributes? attributes = ReadAttributes(path);
                    if (attributes == null || (attributes.Value & FileAttributes.ReparsePoint) != 0)
                        continue;

                    if ((attributes.Value & FileAttributes.Directory) != 0)
                    {
                        if (directory.Item2 < MaxSubfolderDepth)
                            directories.Enqueue(Tuple.Create(path, directory.Item2 + 1));
                        continue;
                    }

                    if (!VideoExtensions.Contains(Path.GetExtension(path)))
                        continue;

                    string stem = CleanStem(Path.GetFileNameWithoutExtension(path), out int mediaRank);
                    for (int split = stem.IndexOf(Separator, StringComparison.Ordinal);
                         split >= 0;
                         split = stem.IndexOf(Separator, split + Separator.Length, StringComparison.Ordinal))
                    {
                        var candidate = new Credits(stem.Substring(0, split), stem.Substring(split + Separator.Length));
                        if (candidate.Title != track.Title)
                            continue;

                        int creditRank = CreditRank(track, candidate);
                        if (creditRank == 0)
                        {
                            opposingArtist = true;
                            continue;
                        }

                        int score = mediaRank * 10 + creditRank;
                        if (score > bestScore)
                        {
                            bestPath = path;
                            bestScore = score;
                            tied = false;
                        }
                        else if (score == bestScore && bestPath != path)
                        {
                            tied = true;
                        }
                    }

                    var titleOnly = new Credits(string.Empty, stem);
                    if (titleOnly.Title == track.Title && titleOnly.Features.SetEquals(track.Features))
                    {
                        barePath = path;
                        bareCount++;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
        }

        if (bestPath != null)
            return tied ? null : bestPath;
        return bareCount == 1 && !opposingArtist ? barePath : null;
    }

    private static string CleanStem(string stem, out int mediaRank)
    {
        stem = Regex.Replace(stem.Replace('\u2013', '-').Replace('\u2014', '-'), @"\s+", " ").Trim();
        Match quality = QualityTag.Match(stem);
        if (quality.Success)
            stem = stem.Substring(0, quality.Index).TrimEnd();

        Match tag = MediaTag.Match(stem);
        mediaRank = 1;
        if (!tag.Success)
            return stem;

        string type = tag.Groups["type"].Value.ToLowerInvariant();
        if (type.Contains("lyric"))
            mediaRank = 4;
        else if (type.Contains("video"))
            mediaRank = type.StartsWith("official ", StringComparison.Ordinal) ? 7 : 6;
        else if (type.Contains("visuali"))
            mediaRank = 5;
        else
            mediaRank = 3;

        // Download names can append an uploader after the media label and a resolution.
        int uploader = stem.IndexOf(Separator, tag.Index + tag.Length, StringComparison.Ordinal);
        if (uploader >= 0 && quality.Success)
        {
            string channel = stem.Substring(uploader + Separator.Length);
            if (channel.Any(char.IsLetter) && !AlternateVersion.IsMatch(channel))
                stem = stem.Substring(0, uploader);
        }

        return MediaTag.Replace(stem, " ").Trim();
    }

    private static int CreditRank(Credits track, Credits candidate)
    {
        if (track.Artists.SetEquals(candidate.Artists) ||
            (track.Artist == candidate.Artist && track.Features.SetEquals(candidate.Features)))
            return 2;

        // Download titles often include a featured artist absent from MusicBee's artist tag.
        if (track.Features.Count == 0 && candidate.Features.Count > 0 && track.Artist == candidate.Artist &&
            !candidate.Features.Any(AlternateVersion.IsMatch))
            return 1;

        return 0;
    }

    private static FileAttributes? ReadAttributes(string path)
    {
        try { return File.GetAttributes(path); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (SecurityException) { return null; }
        catch (ArgumentException) { return null; }
        catch (NotSupportedException) { return null; }
    }

    private static string Key(string value)
    {
        var key = new StringBuilder(value.Length);
        foreach (char character in value.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(character))
                key.Append(char.ToLowerInvariant(character));
            else if (character == '&')
                key.Append(" and ");
            else if (character != '\'' && character != '\u2019' &&
                     CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                key.Append(' ');
        }
        return Regex.Replace(key.ToString(), @"\s+", " ").Trim();
    }

    private static IEnumerable<string> ArtistKeys(string names)
    {
        return Regex.Split(names, @"\s*(?:[;,&]|\s+and\s+|\s+/\s+)\s*", IgnoreCase)
            .Select(Key).Where(name => name.Length > 0);
    }

    private sealed class Credits
    {
        internal readonly string Artist;
        internal readonly string Title;
        internal readonly HashSet<string> Features = new HashSet<string>(StringComparer.Ordinal);
        internal readonly HashSet<string> Artists = new HashSet<string>(StringComparer.Ordinal);

        internal Credits(string artist, string title)
        {
            artist = FeatureTag.Replace(artist, AddFeature);
            title = FeatureTag.Replace(InstrumentalCredit.Replace(title, " "), AddFeature);
            Artist = Key(artist);
            Title = Key(title);
            Artists.UnionWith(ArtistKeys(artist));
            Artists.UnionWith(Features);
        }

        private string AddFeature(Match feature)
        {
            Features.UnionWith(ArtistKeys(feature.Groups["credits"].Value));
            return " ";
        }
    }
}
