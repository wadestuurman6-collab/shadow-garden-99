using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: RuntimeCompatibility(WrapNonExceptionThrows = true)]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
[assembly: CompilationRelaxations(8)]
[assembly: AssemblyTitle("Shadow Garden — Wade Stuurman")]
[assembly: AssemblyFileVersion("35.0.0.0")]
[assembly: AssemblyProduct("Shadow Garden 999 Forever Edition")]
[assembly: AssemblyCompany("Wade Stuurman")]
[assembly: AssemblyDescription("Shadow Garden V35 999 Forever Edition — made by Wade Stuurman — immersive lyrics, singing and local AI instrumentals")]
[assembly: AssemblyVersion("35.0.0.0")]
namespace MusicBeePlugin;

public partial class Plugin
{
	public struct MusicBeeApiInterface
	{
		public short InterfaceVersion;

		public short ApiRevision;

		public IntPtr MB_ReleaseString;

		public IntPtr MB_Trace;

		public Setting_GetPersistentStoragePathDelegate Setting_GetPersistentStoragePath;

		public IntPtr Setting_GetSkin;

		public IntPtr Setting_GetSkinElementColour;

		public IntPtr Setting_IsWindowBordersSkinned;

		public IntPtr Library_GetFileProperty;

		public IntPtr Library_GetFileTag;

		public IntPtr Library_SetFileTag;

		public IntPtr Library_CommitTagsToFile;

		public IntPtr Library_GetLyrics;

		public IntPtr Library_GetArtwork;

		public IntPtr Library_QueryFiles;

		public IntPtr Library_QueryGetNextFile;

		public Player_GetPositionDelegate Player_GetPosition;

		public Player_SetPositionDelegate Player_SetPosition;

		public Player_GetPlayStateDelegate Player_GetPlayState;

		public IntPtr Player_PlayPause;

		public IntPtr Player_Stop;

		public IntPtr Player_StopAfterCurrent;

		public IntPtr Player_PlayPreviousTrack;

		public IntPtr Player_PlayNextTrack;

		public IntPtr Player_StartAutoDj;

		public IntPtr Player_EndAutoDj;

		public IntPtr Player_GetVolume;

		public IntPtr Player_SetVolume;

		public IntPtr Player_GetMute;

		public IntPtr Player_SetMute;

		public IntPtr Player_GetShuffle;

		public IntPtr Player_SetShuffle;

		public IntPtr Player_GetRepeat;

		public IntPtr Player_SetRepeat;

		public IntPtr Player_GetEqualiserEnabled;

		public IntPtr Player_SetEqualiserEnabled;

		public IntPtr Player_GetDspEnabled;

		public IntPtr Player_SetDspEnabled;

		public IntPtr Player_GetScrobbleEnabled;

		public IntPtr Player_SetScrobbleEnabled;

		public NowPlaying_GetFileUrlDelegate NowPlaying_GetFileUrl;

		public NowPlaying_GetDurationDelegate NowPlaying_GetDuration;

		public IntPtr NowPlaying_GetFileProperty;

		public NowPlaying_GetFileTagDelegate NowPlaying_GetFileTag;

		public NowPlaying_GetLyricsDelegate NowPlaying_GetLyrics;

		public IntPtr NowPlaying_GetArtwork;
        public IntPtr NowPlayingList_Clear, NowPlayingList_QueryFiles, NowPlayingList_QueryGetNextFile,
            NowPlayingList_PlayNow, NowPlayingList_QueueNext, NowPlayingList_QueueLast;

		public void Initialise(IntPtr apiInterfacePtr)
		{
			this = (MusicBeeApiInterface)Marshal.PtrToStructure(apiInterfacePtr, typeof(MusicBeeApiInterface));
		}
	}

	[StructLayout(LayoutKind.Sequential)]
	public class PluginInfo
	{
		public short PluginInfoVersion;

		public PluginType Type;

		public string Name;

		public string Description;

		public string Author;

		public string TargetApplication;

		public short VersionMajor;

		public short VersionMinor;

		public short Revision;

		public short MinInterfaceVersion;

		public short MinApiRevision;

		public ReceiveNotificationFlags ReceiveNotifications;

		public int ConfigurationPanelHeight;
	}

	public enum PluginType
	{
		Unknown,
		General,
		LyricsRetrieval,
		ArtworkRetrieval,
		PanelView
	}

	[Flags]
	public enum ReceiveNotificationFlags
	{
		StartupOnly = 0,
		PlayerEvents = 1,
		DataStreamEvents = 2,
		TagEvents = 4,
		DownloadEvents = 8
	}

	public enum NotificationType
	{
		PluginStartup = 0,
		TrackChanged = 1,
		PlayStateChanged = 2,
		NowPlayingArtworkReady = 8,
		NowPlayingLyricsReady = 9,
		TrackChanging = 16,
		ShutdownStarted = 17,
		MusicBeeStarted = 34
	}

	public enum PluginCloseReason
	{
		MusicBeeClosing = 1,
		UserDisabled,
		StopNoUnload
	}

	public enum PlayState
	{
		Undefined = 0,
		Loading = 1,
		Playing = 3,
		Paused = 6,
		Stopped = 7
	}

	public enum MetaDataType
	{
		Album = 30,
		Artist = 32,
		TrackTitle = 65
	}

	public delegate string Setting_GetPersistentStoragePathDelegate();

	public delegate int Player_GetPositionDelegate();

	public delegate bool Player_SetPositionDelegate(int position);

	public delegate PlayState Player_GetPlayStateDelegate();

	public delegate string NowPlaying_GetFileUrlDelegate();

	public delegate int NowPlaying_GetDurationDelegate();

	public delegate string NowPlaying_GetFileTagDelegate(MetaDataType field);

	public delegate string NowPlaying_GetLyricsDelegate();

	public delegate string NowPlaying_GetArtworkDelegate();

	private sealed class LocalLoadJob
	{
		public int Kind;

		public int Generation;

		public int ArtworkRevision;

		public TrackSnapshot Track;

		public KaraokeLyricsControl Target;

		public string ArtworkReference = "";

		public string HostLyrics = "";

		public string CacheFolder = "";

		public bool ForceOnline;
	}

	private sealed class LocalLoadResult : IDisposable
	{
		public LocalLoadJob Job;

		public LyricsDocument Lyrics;

		public ParallelLyrics Parallel;

		public Bitmap Artwork;

		public void Dispose()
		{
			if (Artwork != null)
			{
				Artwork.Dispose();
				Artwork = null;
			}
		}
	}

	private sealed class DiagnosticEntry
	{
		public string Folder;

		public string Line;
	}

	private sealed class TrackSnapshot
	{
		public string Url = "";

		public string Artist = "";

		public string Title = "";

		public string Album = "";

		public int Duration;

		public string Key => Url + "\u001f" + Artist + "\u001f" + Title;

		public bool IsEmpty
		{
			get
			{
				if (string.IsNullOrWhiteSpace(Url) && string.IsNullOrWhiteSpace(Artist))
				{
					return string.IsNullOrWhiteSpace(Title);
				}
				return false;
			}
		}
	}

	public sealed class LyricsDocument
	{
		public List<LyricLine> Lines = new List<LyricLine>();

		public string Source = "";

		public string Raw = "";

		public bool HasTrueWordTiming;

		public bool IsEstimatedWordTiming;

		public bool IsSynced;

		public int Quality;

		public string TimingBadge
		{
			get
			{
				if (HasTrueWordTiming)
				{
					return "WORD SYNC • EXACT";
				}
				if (IsSynced)
				{
					return "LINE SYNC";
				}
				return "UNSYNCED";
			}
		}
	}

	public sealed class LyricLine
	{
		public long StartMs;

		public long EndMs;

		public bool EndIsInferred;

		public string Text = "";

		public List<LyricWord> Words = new List<LyricWord>();
	}

	public sealed class LyricWord
	{
		public long StartMs;

		public long EndMs;

		public bool EndIsInferred;

		public string Text = "";

		public bool Estimated;
	}

	public static class LyricsLoader
	{
		private static readonly Regex LrcTimeRegex = new Regex("\\[(\\d{1,3}):(\\d{1,2}(?:\\.\\d{1,3})?)\\]", RegexOptions.Compiled);

		private static readonly Regex WordTimeRegex = new Regex("<(\\d{1,3}):(\\d{1,2}(?:\\.\\d{1,3})?)>", RegexOptions.Compiled);

		private static readonly Regex OffsetRegex = new Regex("\\[offset:([+-]?\\d+)\\]", RegexOptions.IgnoreCase | RegexOptions.Compiled);

		public static LyricsDocument ChooseBetter(LyricsDocument a, LyricsDocument b)
		{
			if (a == null)
			{
				return b;
			}
			if (b == null)
			{
				return a;
			}
			if (b.Quality <= a.Quality)
			{
				return a;
			}
			return b;
		}

		public static LyricsDocument LoadLocalBest(string fileUrl, int duration)
		{
			string text = ToLocalPath(fileUrl);
			if (string.IsNullOrWhiteSpace(text) || !File.Exists(text))
			{
				return null;
			}
			string directoryName = Path.GetDirectoryName(text);
			string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(text);
			List<string> list = new List<string>();
			list.Add(Path.Combine(directoryName, fileNameWithoutExtension + ".lyricsfile.yaml"));
			list.Add(Path.Combine(directoryName, fileNameWithoutExtension + ".lyricsfile.yml"));
			list.Add(Path.Combine(directoryName, fileNameWithoutExtension + ".elrc"));
			list.Add(Path.Combine(directoryName, fileNameWithoutExtension + ".lrc"));
			string path = Path.Combine(directoryName, "Lyrics");
			list.Add(Path.Combine(path, fileNameWithoutExtension + ".lyricsfile.yaml"));
			list.Add(Path.Combine(path, fileNameWithoutExtension + ".elrc"));
			list.Add(Path.Combine(path, fileNameWithoutExtension + ".lrc"));
			LyricsDocument lyricsDocument = null;
			foreach (string item in list)
			{
				try
				{
					if (File.Exists(item))
					{
						string raw = File.ReadAllText(item, Encoding.UTF8);
						LyricsDocument b = ((!item.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase) && !item.EndsWith(".yml", StringComparison.OrdinalIgnoreCase)) ? ParseLrc(raw, duration, item.EndsWith(".elrc", StringComparison.OrdinalIgnoreCase) ? "LOCAL ENHANCED LRC" : "LOCAL LRC") : ParseLyricsfile(raw, duration, "LOCAL LYRICSFILE"));
						lyricsDocument = ChooseBetter(lyricsDocument, b);
					}
				}
				catch
				{
				}
			}
			return lyricsDocument;
		}

		public static LyricsDocument LoadCache(string cacheFolder, string fileUrl, int duration)
		{
			try
			{
				string path = Path.Combine(cacheFolder, CacheKey(fileUrl) + ".sglyrics");
				if (!File.Exists(path))
				{
					return null;
				}
				string text = File.ReadAllText(path, Encoding.UTF8);
				if (text.StartsWith("#SGK:LYRICSFILE\n"))
				{
					return ParseLyricsfile(text.Substring("#SGK:LYRICSFILE\n".Length), duration, "LRCLIB CACHE");
				}
				if (text.StartsWith("#SGK:LRC\n"))
				{
					return RestoreEditedWordFlags(ParseAny(text.Substring("#SGK:LRC\n".Length), duration, "KARAOKE CACHE"), text.Substring("#SGK:LRC\n".Length));
				}
				return ParseAny(text, duration, "KARAOKE CACHE");
			}
			catch
			{
				return null;
			}
		}

		private static LyricsDocument RestoreEditedWordFlags(LyricsDocument doc, string raw)
		{
			if (doc == null || raw.IndexOf("#SGK:EST:", StringComparison.Ordinal) < 0)
			{
				return doc;
			}
			foreach (Match item in Regex.Matches(raw, "#SGK:EST:(\\d+):(\\d+)"))
			{
				if (int.TryParse(item.Groups[1].Value, out var result) && int.TryParse(item.Groups[2].Value, out var result2) && result >= 0 && result < doc.Lines.Count && result2 >= 0 && result2 < doc.Lines[result].Words.Count)
				{
					doc.Lines[result].Words[result2].Estimated = true;
				}
			}
			foreach (LyricLine line in doc.Lines)
			{
				if (EstimatedWordTiming.RepairInvalid(line))
				{
					doc.IsEstimatedWordTiming = true;
				}
			}
			doc.HasTrueWordTiming = FullyWordTimed(doc);
			return doc;
		}

		public static void SaveCache(string cacheFolder, string fileUrl, LyricsDocument doc)
		{
			TrySaveCache(cacheFolder, fileUrl, doc);
		}

		public static bool TrySaveCache(string cacheFolder, string fileUrl, LyricsDocument doc)
		{
			if (doc == null || string.IsNullOrWhiteSpace(doc.Raw))
			{
				return false;
			}
			string text = null;
			try
			{
				Directory.CreateDirectory(cacheFolder);
				string text2 = Path.Combine(cacheFolder, CacheKey(fileUrl) + ".sglyrics");
				string text3 = (((doc.Source ?? "").IndexOf("LYRICSFILE", StringComparison.OrdinalIgnoreCase) >= 0) ? "#SGK:LYRICSFILE\n" : "#SGK:LRC\n");
				text = text2 + ".tmp-" + Guid.NewGuid().ToString("N");
				File.WriteAllText(text, text3 + doc.Raw, Encoding.UTF8);
				if (File.Exists(text2))
				{
					File.Replace(text, text2, null);
				}
				else
				{
					File.Move(text, text2);
				}
				return true;
			}
			catch
			{
				return false;
			}
			finally
			{
				if (text != null)
				{
					try
					{
						if (File.Exists(text))
						{
							File.Delete(text);
						}
					}
					catch
					{
					}
				}
			}
		}

		public static LyricsDocument ParseAny(string raw, int duration, string source)
		{
			if (string.IsNullOrWhiteSpace(raw))
			{
				return null;
			}
			if (raw.IndexOf("version:", StringComparison.OrdinalIgnoreCase) >= 0 && raw.IndexOf("lines:", StringComparison.OrdinalIgnoreCase) >= 0 && raw.IndexOf("start_ms:", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				LyricsDocument lyricsDocument = ParseLyricsfile(raw, duration, source + " • LYRICSFILE");
				if (lyricsDocument != null)
				{
					return lyricsDocument;
				}
			}
			if (LrcTimeRegex.IsMatch(raw))
			{
				return ParseLrc(raw, duration, source);
			}
			LyricsDocument lyricsDocument2 = new LyricsDocument();
			lyricsDocument2.Source = source;
			lyricsDocument2.Raw = raw;
			lyricsDocument2.IsSynced = false;
			lyricsDocument2.Quality = 5;
			string[] array = NormalizeNewlines(raw).Split('\n');
			foreach (string text in array)
			{
				string text2 = text.Trim();
				if (text2.Length != 0)
				{
					LyricLine lyricLine = new LyricLine();
					lyricLine.Text = text2;
					lyricsDocument2.Lines.Add(lyricLine);
				}
			}
			if (lyricsDocument2.Lines.Count != 0)
			{
				return lyricsDocument2;
			}
			return null;
		}

		public static LyricsDocument ParseLrc(string raw, int duration, string source)
		{
			if (string.IsNullOrWhiteSpace(raw))
			{
				return null;
			}
			LyricsDocument lyricsDocument = new LyricsDocument();
			lyricsDocument.Source = source;
			lyricsDocument.Raw = raw;
			lyricsDocument.IsSynced = true;
			int result = 0;
			Match match = OffsetRegex.Match(raw);
			if (match.Success)
			{
				int.TryParse(match.Groups[1].Value, out result);
			}
			string[] array = NormalizeNewlines(raw).Split('\n');
			foreach (string text in array)
			{
				MatchCollection matchCollection = LrcTimeRegex.Matches(text);
				if (matchCollection.Count == 0)
				{
					continue;
				}
				int num = matchCollection[matchCollection.Count - 1].Index + matchCollection[matchCollection.Count - 1].Length;
				string text2 = ((num < text.Length) ? text.Substring(num) : "");
				foreach (Match item in matchCollection)
				{
					LyricLine lyricLine = new LyricLine();
					lyricLine.StartMs = ParseTimestamp(item.Groups[1].Value, item.Groups[2].Value) + result;
					lyricLine.Text = StripWordTimestamps(text2).Trim();
					MatchCollection matchCollection2 = WordTimeRegex.Matches(text2);
					if (matchCollection2.Count > 0)
					{
						for (int j = 0; j < matchCollection2.Count; j++)
						{
							Match match3 = matchCollection2[j];
							int num2 = match3.Index + match3.Length;
							int num3 = ((j + 1 < matchCollection2.Count) ? matchCollection2[j + 1].Index : text2.Length);
							string text3 = text2.Substring(num2, num3 - num2);
							if (j == matchCollection2.Count - 1 && string.IsNullOrWhiteSpace(text3))
							{
								long num4 = ParseTimestamp(match3.Groups[1].Value, match3.Groups[2].Value) + result;
								if (lyricLine.Words.Count > 0 && num4 > lyricLine.Words[lyricLine.Words.Count - 1].StartMs)
								{
									lyricLine.Words[lyricLine.Words.Count - 1].EndMs = num4;
								}
							}
							else
							{
								LyricWord lyricWord = new LyricWord();
								lyricWord.StartMs = ParseTimestamp(match3.Groups[1].Value, match3.Groups[2].Value) + result;
								lyricWord.Text = text3;
								lyricWord.Estimated = false;
								lyricLine.Words.Add(lyricWord);
							}
						}
						if (lyricLine.Words.Count > 0)
						{
							lyricsDocument.HasTrueWordTiming = true;
						}
					}
					lyricsDocument.Lines.Add(lyricLine);
				}
			}
			lyricsDocument.Lines = (from l in lyricsDocument.Lines
				where l.StartMs >= 0
				orderby l.StartMs
				select l).ToList();
			if (lyricsDocument.Lines.Count == 0)
			{
				return null;
			}
			FinalizeTimings(lyricsDocument, duration);
			lyricsDocument.HasTrueWordTiming = FullyWordTimed(lyricsDocument);
			lyricsDocument.Quality = (lyricsDocument.HasTrueWordTiming ? 100 : 55);
			return lyricsDocument;
		}

		public static LyricsDocument ParseLyricsfile(string raw, int duration, string source)
		{
			if (string.IsNullOrWhiteSpace(raw))
			{
				return null;
			}
			LyricsDocument lyricsDocument = new LyricsDocument();
			lyricsDocument.Source = ((source.IndexOf("LYRICSFILE", StringComparison.OrdinalIgnoreCase) >= 0) ? source : (source + " • LYRICSFILE"));
			lyricsDocument.Raw = raw;
			lyricsDocument.IsSynced = true;
			string[] array = NormalizeNewlines(raw).Split('\n');
			bool flag = false;
			bool flag2 = false;
			int num = -1;
			int num2 = -1;
			LyricLine lyricLine = null;
			LyricWord lyricWord = null;
			string[] array2 = array;
			foreach (string text in array2)
			{
				int num3 = CountLeadingSpaces(text);
				string text2 = text.Trim();
				if (text2.Length == 0 || text2.StartsWith("#"))
				{
					continue;
				}
				if (text2 == "lines:")
				{
					flag = true;
					flag2 = false;
					num = num3;
				}
				else
				{
					if (!flag)
					{
						continue;
					}
					if (num3 <= num && (text2.StartsWith("plain:") || text2.StartsWith("metadata:")))
					{
						flag = false;
						break;
					}
					if (text2 == "words:" && lyricLine != null)
					{
						flag2 = true;
						num2 = num3;
						lyricWord = null;
					}
					else if (text2.StartsWith("- text:"))
					{
						string text3 = ParseYamlScalar(text2.Substring("- text:".Length).Trim());
						if (flag2 && num3 > num2 && lyricLine != null)
						{
							lyricWord = new LyricWord();
							lyricWord.Text = text3;
							lyricWord.Estimated = false;
							lyricLine.Words.Add(lyricWord);
						}
						else
						{
							lyricLine = new LyricLine();
							lyricLine.Text = text3;
							lyricsDocument.Lines.Add(lyricLine);
							flag2 = false;
							lyricWord = null;
						}
					}
					else if (text2.StartsWith("text:"))
					{
						string text4 = ParseYamlScalar(text2.Substring("text:".Length).Trim());
						if (flag2 && lyricWord != null && num3 > num2)
						{
							lyricWord.Text = text4;
						}
						else if (lyricLine != null)
						{
							lyricLine.Text = text4;
						}
					}
					else if (text2.StartsWith("start_ms:"))
					{
						long startMs = ParseLong(text2.Substring("start_ms:".Length).Trim());
						if (flag2 && lyricWord != null && num3 > num2)
						{
							lyricWord.StartMs = startMs;
						}
						else if (lyricLine != null)
						{
							lyricLine.StartMs = startMs;
						}
					}
					else if (text2.StartsWith("end_ms:"))
					{
						long endMs = ParseLong(text2.Substring("end_ms:".Length).Trim());
						if (flag2 && lyricWord != null && num3 > num2)
						{
							lyricWord.EndMs = endMs;
						}
						else if (lyricLine != null)
						{
							lyricLine.EndMs = endMs;
							lyricLine.EndIsInferred = false;
						}
					}
				}
			}
			lyricsDocument.Lines = (from l in lyricsDocument.Lines
				where l.StartMs >= 0
				orderby l.StartMs
				select l).ToList();
			if (lyricsDocument.Lines.Count == 0)
			{
				return null;
			}
			foreach (LyricLine line in lyricsDocument.Lines)
			{
				if (line.Words.Count <= 0)
				{
					continue;
				}
				lyricsDocument.HasTrueWordTiming = true;
				if (string.IsNullOrEmpty(line.Text))
				{
					line.Text = string.Concat(line.Words.Select((LyricWord w) => w.Text).ToArray());
				}
			}
			FinalizeTimings(lyricsDocument, duration);
			lyricsDocument.HasTrueWordTiming = FullyWordTimed(lyricsDocument);
			lyricsDocument.Quality = (lyricsDocument.HasTrueWordTiming ? 120 : 60);
			return lyricsDocument;
		}

		public static LyricsDocument FetchFromLrcLib(string artist, string title, string album, int duration)
		{
			try
			{
				string text = "https://lrclib.net/api/get?track_name=" + Uri.EscapeDataString(title) + "&artist_name=" + Uri.EscapeDataString(artist);
				if (!string.IsNullOrWhiteSpace(album))
				{
					text = text + "&album_name=" + Uri.EscapeDataString(album);
				}
				if (duration > 0)
				{
					text = text + "&duration=" + Math.Max(1, duration / 1000);
				}
				string json = DownloadJson(text);
				LyricsDocument lyricsDocument = ParseLrcLibRecord(json, duration, "LRCLIB");
				if (lyricsDocument != null)
				{
					return lyricsDocument;
				}
			}
			catch
			{
			}
			try
			{
				string url = "https://lrclib.net/api/search?track_name=" + Uri.EscapeDataString(title) + "&artist_name=" + Uri.EscapeDataString(artist);
				string input = DownloadJson(url);
				JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
				object obj2 = javaScriptSerializer.DeserializeObject(input);
				if (!(obj2 is object[] array))
				{
					return null;
				}
				LyricsDocument result = null;
				int num = int.MinValue;
				object[] array2 = array;
				foreach (object obj3 in array2)
				{
					if (!(obj3 is Dictionary<string, object> map))
					{
						continue;
					}
					LyricsDocument lyricsDocument2 = ParseLrcLibMap(map, duration, "LRCLIB SEARCH");
					if (lyricsDocument2 == null)
					{
						continue;
					}
					string actualTitle = GetString(map, "trackName");
					string actualArtist = GetString(map, "artistName");
					int actualDurationSec = GetInt(map, "duration");
					int num2 = LyricsMatch.CandidateScore(artist, title, duration, actualArtist, actualTitle, actualDurationSec);
					if (num2 >= 0)
					{
						num2 += lyricsDocument2.Quality;
						if (num2 > num)
						{
							num = num2;
							result = lyricsDocument2;
						}
					}
				}
				return result;
			}
			catch
			{
				return null;
			}
		}

		public static List<LyricsDocument> FetchCandidatesFromLrcLib(string artist, string title, int duration)
		{
			List<LyricsDocument> list = new List<LyricsDocument>();
			if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist))
			{
				return list;
			}
			try
			{
				string url = "https://lrclib.net/api/search?track_name=" + Uri.EscapeDataString(title) + "&artist_name=" + Uri.EscapeDataString(artist);
				JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
				if (!(javaScriptSerializer.DeserializeObject(DownloadJson(url)) is object[] source))
				{
					return list;
				}
				foreach (object item in source.Take(15))
				{
					if (!(item is Dictionary<string, object> map))
					{
						continue;
					}
					string s = GetString(map, "trackName");
					string s2 = GetString(map, "artistName");
					if (Normalize(s) != Normalize(title) || !Normalize(s2).Contains(Normalize(artist)))
					{
						continue;
					}
					int num = GetInt(map, "duration");
					if (duration <= 0 || num <= 0 || Math.Abs(duration / 1000 - num) <= 15)
					{
						LyricsDocument doc = ParseLrcLibMap(map, duration, "LRCLIB • " + GetString(map, "albumName"));
						if (doc != null && doc.IsSynced && !list.Any((LyricsDocument d) => d.Raw == doc.Raw))
						{
							list.Add(doc);
						}
					}
				}
			}
			catch
			{
			}
			return list;
		}

		private static string DownloadJson(string url)
		{
			HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(url);
			httpWebRequest.Timeout = 12000;
			httpWebRequest.ReadWriteTimeout = 12000;
			httpWebRequest.UserAgent = "ShadowGardenKaraoke/22.0 (MusicBee plugin)";
			httpWebRequest.Accept = "application/json";
			httpWebRequest.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
			using WebResponse webResponse = httpWebRequest.GetResponse();
			using Stream stream = webResponse.GetResponseStream();
			using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8);
			StringBuilder stringBuilder = new StringBuilder();
			char[] array = new char[8192];
			int num;
			while ((num = streamReader.Read(array, 0, array.Length)) > 0)
			{
				if (stringBuilder.Length + num > 4194304)
				{
					throw new InvalidDataException("The lyric service returned an oversized response.");
				}
				stringBuilder.Append(array, 0, num);
			}
			return stringBuilder.ToString();
		}

		private static LyricsDocument ParseLrcLibRecord(string json, int duration, string source)
		{
			if (string.IsNullOrWhiteSpace(json))
			{
				return null;
			}
			JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
			Dictionary<string, object> map = javaScriptSerializer.Deserialize<Dictionary<string, object>>(json);
			return ParseLrcLibMap(map, duration, source);
		}

		private static LyricsDocument ParseLrcLibMap(Dictionary<string, object> map, int duration, string source)
		{
			if (map == null)
			{
				return null;
			}
			string text = GetString(map, "lyricsfile");
			if (!string.IsNullOrWhiteSpace(text))
			{
				LyricsDocument lyricsDocument = ParseLyricsfile(text, duration, source + " • LYRICSFILE");
				if (lyricsDocument != null && lyricsDocument.HasTrueWordTiming)
				{
					return lyricsDocument;
				}
			}
			string text2 = GetString(map, "syncedLyrics");
			if (!string.IsNullOrWhiteSpace(text2))
			{
				LyricsDocument lyricsDocument2 = ParseLrc(text2, duration, source);
				if (lyricsDocument2 != null)
				{
					return lyricsDocument2;
				}
			}
			if (!string.IsNullOrWhiteSpace(text))
			{
				LyricsDocument lyricsDocument3 = ParseLyricsfile(text, duration, source + " • LYRICSFILE");
				if (lyricsDocument3 != null)
				{
					return lyricsDocument3;
				}
			}
			string raw = GetString(map, "plainLyrics");
			return ParseAny(raw, duration, source + " • PLAIN");
		}

		private static string GetString(Dictionary<string, object> map, string key)
		{
			if (map.TryGetValue(key, out var value) && value != null)
			{
				return Convert.ToString(value);
			}
			return "";
		}

		private static int GetInt(Dictionary<string, object> map, string key)
		{
			if (map.TryGetValue(key, out var value) && value != null)
			{
				if (int.TryParse(Convert.ToString(value), out var result))
				{
					return result;
				}
				if (double.TryParse(Convert.ToString(value), NumberStyles.Any, CultureInfo.InvariantCulture, out var result2))
				{
					return (int)Math.Round(result2);
				}
			}
			return 0;
		}

		private static bool FullyWordTimed(LyricsDocument doc)
		{
			List<LyricLine> list = doc.Lines.Where((LyricLine line) => !string.IsNullOrWhiteSpace(line.Text) && !LyricTimeline.IsSectionHeading(line.Text)).ToList();
			if (list.Count > 0)
			{
				return list.All(SignatureLayout.HasExactWords);
			}
			return false;
		}

		private static void FinalizeTimings(LyricsDocument doc, int duration)
		{
			for (int i = 0; i < doc.Lines.Count; i++)
			{
				LyricLine lyricLine = doc.Lines[i];
				if (lyricLine.EndMs <= lyricLine.StartMs)
				{
					lyricLine.EndIsInferred = true;
					if (i + 1 < doc.Lines.Count)
					{
						lyricLine.EndMs = ((doc.Lines[i + 1].StartMs > lyricLine.StartMs) ? doc.Lines[i + 1].StartMs : (lyricLine.StartMs + 250));
					}
					else if (duration > lyricLine.StartMs)
					{
						lyricLine.EndMs = duration;
					}
					else
					{
						lyricLine.EndMs = lyricLine.StartMs + 5000;
					}
				}
				if (lyricLine.Words.Count > 0)
				{
					for (int j = 0; j < lyricLine.Words.Count; j++)
					{
						LyricWord lyricWord = lyricLine.Words[j];
						if (lyricWord.EndMs <= lyricWord.StartMs)
						{
							lyricWord.EndIsInferred = true;
							if (j + 1 < lyricLine.Words.Count)
							{
								lyricWord.EndMs = lyricLine.Words[j + 1].StartMs;
							}
							else
							{
								lyricWord.EndMs = lyricLine.EndMs;
							}
						}
					}
				}
				else if (!string.IsNullOrWhiteSpace(lyricLine.Text) && !LyricTimeline.IsSectionHeading(lyricLine.Text))
				{
					BuildEstimatedWords(lyricLine);
					if (lyricLine.Words.Count > 0)
					{
						doc.IsEstimatedWordTiming = true;
					}
				}
			}
		}

		private static void BuildEstimatedWords(LyricLine line)
		{
			EstimatedWordTiming.Populate(line);
		}

		private static string StripWordTimestamps(string input)
		{
			return WordTimeRegex.Replace(input, "");
		}

		private static long ParseTimestamp(string minutes, string seconds)
		{
			int result = 0;
			double result2 = 0.0;
			int.TryParse(minutes, out result);
			double.TryParse(seconds, NumberStyles.Any, CultureInfo.InvariantCulture, out result2);
			return (long)(((double)result * 60.0 + result2) * 1000.0);
		}

		private static string NormalizeNewlines(string s)
		{
			return s.Replace("\r\n", "\n").Replace("\r", "\n");
		}

		private static string ToLocalPath(string fileUrl)
		{
			try
			{
				if (string.IsNullOrWhiteSpace(fileUrl))
				{
					return "";
				}
				if (fileUrl.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
				{
					return new Uri(fileUrl).LocalPath;
				}
				return fileUrl;
			}
			catch
			{
				return fileUrl;
			}
		}

		private static string CacheKey(string input)
		{
			if (input == null)
			{
				input = "";
			}
			using SHA1 sHA = SHA1.Create();
			byte[] array = sHA.ComputeHash(Encoding.UTF8.GetBytes(input.ToLowerInvariant()));
			StringBuilder stringBuilder = new StringBuilder();
			byte[] array2 = array;
			foreach (byte b in array2)
			{
				stringBuilder.Append(b.ToString("x2"));
			}
			return stringBuilder.ToString();
		}

		private static int CountLeadingSpaces(string s)
		{
			int i;
			for (i = 0; i < s.Length && s[i] == ' '; i++)
			{
			}
			return i;
		}

		private static long ParseLong(string s)
		{
			if (!long.TryParse(s.Trim(), out var result))
			{
				return 0L;
			}
			return result;
		}

		private static string ParseYamlScalar(string s)
		{
			s = s.Trim();
			if (s.Length >= 2 && s[0] == '\'' && s[s.Length - 1] == '\'')
			{
				return s.Substring(1, s.Length - 2).Replace("''", "'");
			}
			if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"')
			{
				string text = s.Substring(1, s.Length - 2);
				text = text.Replace("\\\"", "\"");
				text = text.Replace("\\n", "\n");
				return text.Replace("\\\\", "\\");
			}
			return s;
		}

		private static string Normalize(string s)
		{
			if (s == null)
			{
				return "";
			}
			StringBuilder stringBuilder = new StringBuilder();
			string text = s.ToLowerInvariant();
			foreach (char c in text)
			{
				if (char.IsLetterOrDigit(c))
				{
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString();
		}
	}

	public static class LyricTimeline
	{
		private static readonly Regex SectionPattern = new Regex("^\\s*\\[(?:intro|outro|verse|pre-chorus|post-chorus|chorus|hook|refrain|bridge|break|drop|interlude|instrumental)(?:[^\\]]{0,48})\\]\\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

		public static bool IsSectionHeading(string text)
		{
			if (!string.IsNullOrEmpty(text))
			{
				return SectionPattern.IsMatch(text);
			}
			return false;
		}

		public static int ActiveLine(LyricsDocument doc, long position)
		{
			if (doc == null || doc.Lines == null || doc.Lines.Count == 0)
			{
				return -1;
			}
			if (!doc.IsSynced)
			{
				return 0;
			}
			int num = 0;
			int num2 = doc.Lines.Count - 1;
			int result = -1;
			while (num <= num2)
			{
				int num3 = num + (num2 - num) / 2;
				if (doc.Lines[num3].StartMs <= position)
				{
					result = num3;
					num = num3 + 1;
				}
				else
				{
					num2 = num3 - 1;
				}
			}
			return result;
		}

		public static int ActiveWord(LyricLine line, long position)
		{
			if (line == null || line.Words == null)
			{
				return -1;
			}
			for (int i = 0; i < line.Words.Count; i++)
			{
				if (line.Words[i] != null && !line.Words[i].Estimated && line.Words[i].EndMs > line.Words[i].StartMs && position >= line.Words[i].StartMs && position < line.Words[i].EndMs)
				{
					return i;
				}
			}
			return -1;
		}

		public static long VocalStart(LyricLine line)
		{
			if (line == null)
			{
				return 0L;
			}
			if (!SignatureLayout.HasExactWords(line))
			{
				return line.StartMs;
			}
			return line.Words[0].StartMs;
		}

		public static long VocalEnd(LyricLine line)
		{
			if (line == null)
			{
				return 0L;
			}
			if (SignatureLayout.HasExactWords(line))
			{
				LyricWord lyricWord = line.Words[line.Words.Count - 1];
				if (!lyricWord.EndIsInferred)
				{
					return lyricWord.EndMs;
				}
			}
			return line.EndMs;
		}

		public static bool HasConfirmedEnd(LyricLine line)
		{
			if (line == null || line.EndMs <= line.StartMs)
			{
				return false;
			}
			if (SignatureLayout.HasExactWords(line) && !line.Words[line.Words.Count - 1].EndIsInferred)
			{
				return true;
			}
			return !line.EndIsInferred;
		}

		public static bool IsSinging(LyricLine line, long position)
		{
			if (line == null || string.IsNullOrWhiteSpace(line.Text) || IsSectionHeading(line.Text))
			{
				return false;
			}
			long num = VocalStart(line);
			long num2 = VocalEnd(line);
			if (position >= num && num2 > num)
			{
				return position < num2;
			}
			return false;
		}

		public static float Clamp01(float value)
		{
			return Math.Max(0f, Math.Min(1f, value));
		}
	}

	public static class LyricsTools
	{
		private static NumericUpDown Number(long value)
		{
			NumericUpDown numericUpDown = new NumericUpDown();
			numericUpDown.Minimum = 0m;
			numericUpDown.Maximum = 86400000m;
			numericUpDown.Increment = 50m;
			numericUpDown.Value = Math.Max(0L, Math.Min(86400000L, value));
			numericUpDown.Width = 135;
			return numericUpDown;
		}

		private static LyricsDocument Clone(LyricsDocument input)
		{
			LyricsDocument lyricsDocument = new LyricsDocument();
			lyricsDocument.Source = "USER EDITED ENHANCED LRC";
			lyricsDocument.IsSynced = true;
			lyricsDocument.Quality = 999;
			foreach (LyricLine line in input.Lines)
			{
				LyricLine lyricLine = new LyricLine();
				lyricLine.Text = line.Text;
				lyricLine.StartMs = line.StartMs;
				lyricLine.EndMs = line.EndMs;
				lyricLine.EndIsInferred = line.EndIsInferred;
				foreach (LyricWord word in line.Words)
				{
					lyricLine.Words.Add(new LyricWord
					{
						Text = word.Text,
						StartMs = word.StartMs,
						EndMs = word.EndMs,
						EndIsInferred = word.EndIsInferred,
						Estimated = word.Estimated
					});
				}
				lyricsDocument.Lines.Add(lyricLine);
			}
			return lyricsDocument;
		}

		public static LyricsDocument ChooseSource(IWin32Window owner, List<LyricsDocument> sources)
		{
			if (sources.Count == 0)
			{
				MessageBox.Show(owner, "No alternative timed lyrics found.", "Shadow Garden Lyrics");
				return null;
			}
			using Form form = new Form();
			form.Text = "Shadow Garden — choose lyrics";
			form.Size = new Size(675, 490);
			form.StartPosition = FormStartPosition.CenterParent;
			form.BackColor = Color.FromArgb(12, 9, 19);
			form.ForeColor = Color.White;
			ListBox list = new ListBox();
			list.Dock = DockStyle.Top;
			list.Height = 190;
			list.BackColor = Color.FromArgb(24, 17, 36);
			list.ForeColor = Color.FromArgb(230, 215, 250);
			foreach (LyricsDocument source in sources)
			{
				list.Items.Add(source.TimingBadge + " • " + source.Source + " • " + source.Lines.Count + " lines");
			}
			TextBox preview = new TextBox();
			preview.Dock = DockStyle.Fill;
			preview.Multiline = true;
			preview.ScrollBars = ScrollBars.Vertical;
			preview.ReadOnly = true;
			preview.BackColor = Color.FromArgb(10, 7, 17);
			preview.ForeColor = Color.FromArgb(215, 195, 238);
			list.SelectedIndexChanged += delegate
			{
				if (list.SelectedIndex >= 0)
				{
					preview.Text = string.Join(Environment.NewLine, (from l in sources[list.SelectedIndex].Lines.Take(28)
						select l.Text).ToArray());
				}
			};
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.Height = 48;
			flowLayoutPanel.Dock = DockStyle.Bottom;
			flowLayoutPanel.FlowDirection = FlowDirection.RightToLeft;
			Button button = new Button();
			button.Text = "Use & save for this song";
			button.Width = 185;
			button.DialogResult = DialogResult.OK;
			Button button2 = new Button();
			button2.Text = "Cancel";
			button2.DialogResult = DialogResult.Cancel;
			flowLayoutPanel.Controls.Add(button);
			flowLayoutPanel.Controls.Add(button2);
			form.Controls.Add(preview);
			form.Controls.Add(list);
			form.Controls.Add(flowLayoutPanel);
			form.AcceptButton = button;
			form.CancelButton = button2;
			list.SelectedIndex = 0;
			if (form.ShowDialog(owner) != DialogResult.OK || list.SelectedIndex < 0)
			{
				return null;
			}
			return sources[list.SelectedIndex];
		}

		public static LyricsDocument EditLyrics(IWin32Window owner, LyricsDocument existing)
		{
			LyricsDocument edited = Clone(existing);
			if (edited.Lines.Count == 0)
			{
				return null;
			}
			using (Form form = new Form())
			{
				form.Text = "Shadow Garden — line & word timing editor";
				form.Size = new Size(830, 615);
				form.StartPosition = FormStartPosition.CenterParent;
				form.BackColor = Color.FromArgb(12, 9, 19);
				form.ForeColor = Color.FromArgb(225, 215, 240);
				TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
				tableLayoutPanel.Dock = DockStyle.Fill;
				tableLayoutPanel.ColumnCount = 2;
				tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 47f));
				tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 53f));
				ListBox lines = new ListBox();
				lines.Dock = DockStyle.Fill;
				lines.BackColor = Color.FromArgb(22, 15, 35);
				lines.ForeColor = Color.White;
				Panel panel = new Panel();
				panel.Dock = DockStyle.Fill;
				panel.BackColor = Color.FromArgb(15, 10, 25);
				TextBox text = new TextBox();
				text.SetBounds(12, 12, 360, 27);
				text.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
				Label label = new Label();
				label.SetBounds(12, 42, 365, 36);
				label.Text = "Times in milliseconds. Select a word to refine it.";
				label.ForeColor = Color.FromArgb(192, 174, 211);
				NumericUpDown lineStart = Number(0L);
				lineStart.SetBounds(12, 80, 140, 28);
				NumericUpDown lineEnd = Number(0L);
				lineEnd.SetBounds(165, 80, 140, 28);
				Button button = new Button();
				button.SetBounds(12, 113, 177, 31);
				button.Text = "Apply line changes";
				ListBox words = new ListBox();
				words.SetBounds(12, 152, 361, 177);
				words.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
				words.BackColor = Color.FromArgb(21, 14, 33);
				words.ForeColor = Color.White;
				TextBox wordText = new TextBox();
				wordText.SetBounds(12, 335, 360, 27);
				wordText.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
				NumericUpDown wordStart = Number(0L);
				wordStart.SetBounds(12, 368, 140, 28);
				NumericUpDown wordEnd = Number(0L);
				wordEnd.SetBounds(165, 368, 140, 28);
				Button button2 = new Button();
				button2.SetBounds(12, 402, 177, 31);
				button2.Text = "Apply word timing";
				Label label2 = new Label();
				label2.SetBounds(12, 441, 360, 59);
				label2.ForeColor = Color.FromArgb(190, 171, 206);
				label2.Text = "Estimated words only become exact after you correct and verify every word in that line.";
				Button button3 = new Button();
				button3.Text = "Save for this song";
				button3.SetBounds(202, 510, 171, 36);
				button3.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
				button3.DialogResult = DialogResult.OK;
				Button button4 = new Button();
				button4.Text = "Cancel";
				button4.SetBounds(12, 510, 100, 36);
				button4.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
				button4.DialogResult = DialogResult.Cancel;
				panel.Controls.AddRange(new Control[13]
				{
					text, label, lineStart, lineEnd, button, words, wordText, wordStart, wordEnd, button2,
					label2, button3, button4
				});
				tableLayoutPanel.Controls.Add(lines, 0, 0);
				tableLayoutPanel.Controls.Add(panel, 1, 0);
				form.Controls.Add(tableLayoutPanel);
				Action fillWords = delegate
				{
					words.Items.Clear();
					if (lines.SelectedIndex >= 0)
					{
						foreach (LyricWord word in edited.Lines[lines.SelectedIndex].Words)
						{
							words.Items.Add(word.StartMs + " - " + word.Text.Trim());
						}
						if (words.Items.Count > 0)
						{
							words.SelectedIndex = 0;
						}
					}
				};
				lines.SelectedIndexChanged += delegate
				{
					if (lines.SelectedIndex >= 0)
					{
						LyricLine lyricLine = edited.Lines[lines.SelectedIndex];
						text.Text = lyricLine.Text;
						lineStart.Value = Math.Max(0m, Math.Min(lineStart.Maximum, lyricLine.StartMs));
						lineEnd.Value = Math.Max(0m, Math.Min(lineEnd.Maximum, lyricLine.EndMs));
						fillWords();
					}
				};
				words.SelectedIndexChanged += delegate
				{
					if (lines.SelectedIndex >= 0 && words.SelectedIndex >= 0)
					{
						LyricWord lyricWord = edited.Lines[lines.SelectedIndex].Words[words.SelectedIndex];
						wordText.Text = lyricWord.Text;
						wordStart.Value = Math.Max(0m, Math.Min(wordStart.Maximum, lyricWord.StartMs));
						wordEnd.Value = Math.Max(0m, Math.Min(wordEnd.Maximum, lyricWord.EndMs));
					}
				};
				button.Click += delegate
				{
					if (lines.SelectedIndex >= 0)
					{
						LyricLine lyricLine = edited.Lines[lines.SelectedIndex];
						long num = (long)lineStart.Value - lyricLine.StartMs;
						if (lyricLine.Text != text.Text && lyricLine.Words.Count > 0)
						{
							MatchCollection matchCollection = Regex.Matches(text.Text, "\\S+\\s*");
							if (matchCollection.Count == lyricLine.Words.Count)
							{
								for (int i = 0; i < matchCollection.Count; i++)
								{
									lyricLine.Words[i].Text = matchCollection[i].Value;
								}
							}
							else
							{
								lyricLine.Words.Clear();
							}
						}
						lyricLine.Text = text.Text;
						lyricLine.StartMs = (long)lineStart.Value;
						lyricLine.EndMs = Math.Max(lyricLine.StartMs + 80, (long)lineEnd.Value);
						lyricLine.EndIsInferred = false;
						foreach (LyricWord word2 in lyricLine.Words)
						{
							word2.StartMs = Math.Max(0L, word2.StartMs + num);
							word2.EndMs = Math.Max(word2.StartMs + 80, word2.EndMs + num);
						}
						int selectedIndex = lines.SelectedIndex;
						lines.Items[selectedIndex] = lyricLine.StartMs + " - " + lyricLine.Text;
						fillWords();
					}
				};
				button2.Click += delegate
				{
					if (lines.SelectedIndex >= 0 && words.SelectedIndex >= 0)
					{
						LyricWord lyricWord = edited.Lines[lines.SelectedIndex].Words[words.SelectedIndex];
						lyricWord.Text = wordText.Text;
						lyricWord.StartMs = (long)wordStart.Value;
						lyricWord.EndMs = Math.Max(lyricWord.StartMs + 80, (long)wordEnd.Value);
						lyricWord.EndIsInferred = false;
						lyricWord.Estimated = false;
						LyricLine lyricLine = edited.Lines[lines.SelectedIndex];
						lyricLine.Text = string.Concat(lyricLine.Words.Select((LyricWord token) => token.Text).ToArray());
						lines.Items[lines.SelectedIndex] = lyricLine.StartMs + " - " + lyricLine.Text;
						int selectedIndex = words.SelectedIndex;
						words.Items[selectedIndex] = lyricWord.StartMs + " - " + lyricWord.Text.Trim();
					}
				};
				foreach (LyricLine line in edited.Lines)
				{
					lines.Items.Add(line.StartMs + " - " + line.Text);
				}
				lines.SelectedIndex = 0;
				if (form.ShowDialog(owner) != DialogResult.OK)
				{
					return null;
				}
			}
			edited.Lines = edited.Lines.OrderBy((LyricLine l) => l.StartMs).ToList();
			List<LyricLine> list = edited.Lines.Where((LyricLine l) => !string.IsNullOrWhiteSpace(l.Text) && !LyricTimeline.IsSectionHeading(l.Text)).ToList();
			edited.HasTrueWordTiming = list.Count > 0 && list.All(SignatureLayout.HasExactWords);
			edited.Raw = ExportEnhancedLrc(edited);
			edited.Quality = 999;
			return edited;
		}

		public static string ExportEnhancedLrc(LyricsDocument doc)
		{
			StringBuilder stringBuilder = new StringBuilder();
			foreach (LyricLine line in doc.Lines)
			{
				stringBuilder.Append(Stamp(line.StartMs, '['));
				if (line.Words.Count == 0)
				{
					stringBuilder.Append(line.Text);
				}
				else
				{
					foreach (LyricWord word in line.Words)
					{
						stringBuilder.Append(Stamp(word.StartMs, '<'));
						stringBuilder.Append(word.Text);
					}
				}
				if (line.Words.Count > 0)
				{
					LyricWord lyricWord = line.Words[line.Words.Count - 1];
					if (!lyricWord.Estimated && !lyricWord.EndIsInferred && lyricWord.EndMs > lyricWord.StartMs)
					{
						stringBuilder.Append(Stamp(lyricWord.EndMs, '<'));
					}
				}
				stringBuilder.AppendLine();
			}
			for (int i = 0; i < doc.Lines.Count; i++)
			{
				for (int j = 0; j < doc.Lines[i].Words.Count; j++)
				{
					if (doc.Lines[i].Words[j].Estimated)
					{
						stringBuilder.AppendLine("#SGK:EST:" + i + ":" + j);
					}
				}
			}
			return stringBuilder.ToString();
		}

		private static string Stamp(long ms, char bracket)
		{
			if (ms < 0)
			{
				ms = 0L;
			}
			long num = ms / 60000;
			double num2 = (double)(ms % 60000) / 1000.0;
			return string.Format(CultureInfo.InvariantCulture, (bracket == '[') ? "[{0:00}:{1:00.000}]" : "<{0:00}:{1:00.000}>", num, num2);
		}
	}

	public sealed class ParallelLyrics
	{
		public LyricsDocument Romaji;

		public LyricsDocument Translation;

		public static ParallelLyrics Load(string songUrl, int duration)
		{
			ParallelLyrics parallelLyrics = new ParallelLyrics();
			try
			{
				if (string.IsNullOrWhiteSpace(songUrl))
				{
					return parallelLyrics;
				}
				string path = (songUrl.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ? new Uri(songUrl).LocalPath : songUrl);
				if (!File.Exists(path))
				{
					return parallelLyrics;
				}
				string directoryName = Path.GetDirectoryName(path);
				string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(path);
				parallelLyrics.Romaji = ReadSidecar(directoryName, fileNameWithoutExtension, "romaji", duration);
				parallelLyrics.Translation = ReadSidecar(directoryName, fileNameWithoutExtension, "translation", duration);
			}
			catch
			{
			}
			return parallelLyrics;
		}

		private static LyricsDocument ReadSidecar(string dir, string name, string kind, int duration)
		{
			string[] array = new string[2]
			{
				dir,
				Path.Combine(dir, "Lyrics")
			};
			foreach (string path in array)
			{
				string[] array2 = new string[2] { ".lrc", ".txt" };
				foreach (string text in array2)
				{
					string path2 = Path.Combine(path, name + "." + kind + text);
					try
					{
						if (!File.Exists(path2))
						{
							continue;
						}
						return LyricsLoader.ParseAny(File.ReadAllText(path2, Encoding.UTF8), duration, kind.ToUpperInvariant());
					}
					catch
					{
					}
				}
			}
			return null;
		}

		public static string AlignedText(LyricsDocument side, LyricsDocument original, int originalIndex)
		{
			if (side == null || original == null || originalIndex < 0 || originalIndex >= original.Lines.Count || side.Lines.Count == 0)
			{
				return "";
			}
			if (!side.IsSynced)
			{
				if (side.Lines.Count != original.Lines.Count)
				{
					return "";
				}
				return side.Lines[originalIndex].Text;
			}
			long startMs = original.Lines[originalIndex].StartMs;
			LyricLine lyricLine = null;
			long num = 1601L;
			foreach (LyricLine line in side.Lines)
			{
				long num2 = Math.Abs(line.StartMs - startMs);
				if (num2 < num)
				{
					num = num2;
					lyricLine = line;
				}
			}
			if (lyricLine != null)
			{
				return lyricLine.Text;
			}
			return "";
		}
	}

	public static class LyricsMatch
	{
		private static string Normalize(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return "";
			}
			StringBuilder stringBuilder = new StringBuilder();
			string text = value.ToLowerInvariant();
			foreach (char c in text)
			{
				if (char.IsLetterOrDigit(c))
				{
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString();
		}

		public static int CandidateScore(string artist, string title, int durationMs, string actualArtist, string actualTitle, int actualDurationSec)
		{
			string text = Normalize(title);
			string text2 = Normalize(artist);
			string text3 = Normalize(actualTitle);
			string text4 = Normalize(actualArtist);
			if (text.Length == 0 || text2.Length == 0 || text3.Length == 0 || text4.Length == 0)
			{
				return -1;
			}
			if (text != text3)
			{
				return -1;
			}
			if (text4 != text2 && !text4.Contains(text2) && !text2.Contains(text4))
			{
				return -1;
			}
			if (durationMs > 0 && actualDurationSec > 0 && Math.Abs(durationMs / 1000 - actualDurationSec) > 12)
			{
				return -1;
			}
			int num = 35;
			if (text4 == text2)
			{
				num += 20;
			}
			if (durationMs > 0 && actualDurationSec > 0)
			{
				num += Math.Max(0, 12 - Math.Abs(durationMs / 1000 - actualDurationSec));
			}
			return num;
		}
	}

	public sealed partial class KaraokeLyricsControl : Control
	{
		private sealed class LineHit
		{
			public RectangleF Bounds;

			public long StartMs;

			public LineHit(RectangleF bounds, long startMs)
			{
				Bounds = bounds;
				StartMs = startMs;
			}
		}

		private sealed class WordLayout
		{
			public LyricWord Word;

			public RectangleF Bounds;
		}

		private sealed class MapHit
		{
			public RectangleF Bounds;

			public int Index;

			public int PositionMs = -1;

			public MapHit(RectangleF bounds, int index)
			{
				Bounds = bounds;
				Index = index;
			}
		}

		private sealed class GardenMenuColors : ProfessionalColorTable
		{
			private readonly Color background;

			private readonly Color selected;

			private readonly Color border;

			private readonly Color accent;

			public override Color ToolStripDropDownBackground => background;

			public override Color ImageMarginGradientBegin => background;

			public override Color ImageMarginGradientMiddle => background;

			public override Color ImageMarginGradientEnd => background;

			public override Color MenuItemSelected => selected;

			public override Color MenuItemSelectedGradientBegin => selected;

			public override Color MenuItemSelectedGradientEnd => selected;

			public override Color MenuItemPressedGradientBegin => selected;

			public override Color MenuItemPressedGradientMiddle => selected;

			public override Color MenuItemPressedGradientEnd => selected;

			public override Color MenuItemBorder => accent;

			public override Color MenuBorder => border;

			public override Color SeparatorDark => border;

			public override Color SeparatorLight => border;

			public override Color CheckBackground => accent;

			public override Color CheckSelectedBackground => accent;

			public override Color CheckPressedBackground => accent;

			public GardenMenuColors(Color background, Color selected, Color border, Color accent)
			{
				this.background = background;
				this.selected = selected;
				this.border = border;
				this.accent = accent;
				base.UseSystemColors = false;
			}
		}

		public delegate float SingingGetVolumeDelegate();

		public delegate bool SingingSetVolumeDelegate(float volume);

		public delegate bool SingingGetMuteDelegate();

		private sealed class SignatureRow
		{
			public SignatureLayout.TextBlock Main;

			public SignatureLayout.TextBlock Roman;

			public SignatureLayout.TextBlock Translation;

			public float MainHeight;

			public float RomanTop;

			public float TranslationTop;

			public bool Heading;

			public bool Empty;

			public bool Exact;
		}

		private sealed class FlowBlock : IDisposable
		{
			public Font Font;

			public readonly List<WordLayout> Runs = new List<WordLayout>();

			public float Height;

			public bool HasStableWordUnits = true;

			public void Dispose()
			{
				if (Font != null)
				{
					Font.Dispose();
					Font = null;
				}
			}
		}

		private sealed class PerformanceLook
		{
			public bool Signature;

			public bool Album;

			public bool Studio;

			public bool Cinema;

			public bool Sovereign;

			public bool Flow;

			public bool Focus;

			public bool Solo;

			public bool Still;

			public bool Memory;

			public float Scale;

			public PerformanceLook(KaraokeLyricsControl view)
			{
				Signature = view.signatureStyle;
				Album = view.signatureAlbumColor;
				Studio = view.studioChrome;
				Cinema = view.cinematicMode;
				Sovereign = view.sovereignDisplay;
				Flow = view.lyricsFlow;
				Focus = view.focusMode;
				Solo = view.soloMode;
				Still = view.reduceMotion;
				Memory = view.memoryMode;
				Scale = view.signatureLineScale;
			}

			public void Restore(KaraokeLyricsControl view)
			{
				view.signatureStyle = Signature;
				view.signatureAlbumColor = Album;
				view.studioChrome = Studio;
				view.cinematicMode = Cinema;
				view.sovereignDisplay = Sovereign;
				view.lyricsFlow = Flow;
				view.focusMode = Focus;
				view.soloMode = Solo;
				view.reduceMotion = Still;
				view.memoryMode = Memory;
				view.signatureLineScale = Scale;
			}
		}

		private bool controlStopped;

		private MusicBeeApiInterface api;

		private readonly AuthoritativeLyricClock lyricClock = new AuthoritativeLyricClock();

		private readonly Func<int> lyricPositionReader;

		private System.Windows.Forms.Timer timer;

		private LyricsDocument document;

		private string artist = "";

		private string title = "";

		private string message = "Waiting for a track…";

		private List<LineHit> hits = new List<LineHit>();

		private readonly Dictionary<string, float> wordWidthCache = new Dictionary<string, float>(StringComparer.Ordinal);

		private readonly Dictionary<string, float> lineHeightCache = new Dictionary<string, float>(StringComparer.Ordinal);

		private int lastActiveLine = -1;

		private float transition = 1f;

		private int lastTimerTick = Environment.TickCount;

		private int lastArtworkRetryTick = Environment.TickCount;

		private int artworkRetryCount;

		private int lastTrackCheckTick = Environment.TickCount;

		private int lastRenderedPosition = -1;

		private bool lastPlaybackActive;

		private bool lyricsFlow = true;

		private bool alignCenter = true;

		private float lyricScale = 1f;

		private int lyricOffsetMs;

		private bool enhancedGlow = true;

		private bool focusMode;

		private bool showInstrumental = true;

		private bool soloMode;

		private bool highContrast = true;

		private bool reduceMotion;

		private int frameRate = 60;

		private float flowTravel;

		private string settingsFolder = "";

		private string backgroundPath = "";

		private bool backgroundEnabled;

		private Bitmap backdrop;

		private Bitmap albumArtwork;

		private PictureBox immersiveArtPicture;

		private Label immersiveTrackLabel;

		private KaraokeLyricsControl parentPanel;

		private Form immersiveWindow;

		private string trackIdentity = "";

		private string preferredMonitor = "__SECONDARY__";

		private bool showFullscreenArtwork = true;

		private bool dynamicAlbumBackground = true;

		private bool perSongTiming = true;

		private bool atomicEffects = true;

		private string themePreset = "Deep Black";

		private KaraokeLyricsControl immersiveControl;

		private ParallelLyrics parallelLyrics = new ParallelLyrics();

		private bool showRomaji = true;

		private bool showTranslation = true;

		private Form miniWindow;

		private KaraokeLyricsControl miniControl;

		private bool floatingTopmost = true;

		private bool immersiveToolbar = true;

		private bool audioReactive;

		private AudioPeakMeter audioMeter;

		private float audioPeak;

		private int lastAudioTick = Environment.TickCount;

		private int lastDisplayCheckTick = Environment.TickCount;

		private bool safeMode;

		private int miniOpacity = 95;

		private bool miniClickThrough;

		private bool miniLocked;

		private int backgroundDim = 218;

		private bool repeatLine;

		private bool showHelpOnStart;

		private int bookmarkedMs = -1;

		private string bookmarkIdentity = "";

		private bool updatingRepeat;

		private Form settingsHub;

		private Point mousePosition = new Point(-9999, -9999);

		private bool cinematicMode = true;

		private bool showSigil;

		private bool showLineProgress = true;

		private Color bg = Color.FromArgb(6, 4, 11);

		private Color bg2 = Color.FromArgb(14, 9, 23);

		private Color panel = Color.FromArgb(18, 12, 29);

		private Color panelBright = Color.FromArgb(27, 17, 42);

		private Color purple = Color.FromArgb(176, 103, 255);

		private Color purplePast = Color.FromArgb(124, 70, 191);

		private Color purpleDeep = Color.FromArgb(82, 45, 126);

		private Color lavender = Color.FromArgb(191, 178, 207);

		private Color text = Color.FromArgb(238, 232, 246);

		private Color muted = Color.FromArgb(103, 91, 119);

		private Color gold = Color.FromArgb(235, 213, 159);

		private Color goldDeep = Color.FromArgb(198, 163, 92);

		private Color divider = Color.FromArgb(52, 35, 70);

		private RectangleF flowInterludeCard;

		private RectangleF flowInterludePreview;

		private bool flowBrowsing;

		private bool flowSceneBrowsing;

		private int flowBrowseIndex = -1;

		private long flowWheelRemainder;

		private RectangleF flowBrowseResumeBounds;

		private bool studioChrome = true;

		private readonly Dictionary<string, RectangleF> studioHits = new Dictionary<string, RectangleF>(StringComparer.Ordinal);

		private RectangleF studioSeek;

		private readonly ToolTip studioTip = new ToolTip();

		private string studioHover = "";

		private Form lyricSearch;

		private Form musicVideoWindow;
		private bool findingCurrentVideo;

		private string requiemPreset = "Sovereign";

		private string accentChoice = "Lavender";

		private int customAccentArgb = Color.FromArgb(182, 135, 250).ToArgb();

		private bool timelineMarkers = true;

		private volatile bool offlineLyrics;

		private bool miniRequiem = true;

		private string miniLayout = "Card";

		private bool miniNextLine = true;

		private float miniFontScale = 1f;

		private bool practiceEnabled;

		private int practiceStart = -1;

		private int practiceEnd = -1;

		private int practicePreRoll = 1000;

		private int practiceRepeats;

		private string practiceIdentity = "";

		private List<SavedMoment> savedMoments = new List<SavedMoment>();

		private string flashMessage = "";

		private int flashUntil;

		private bool seekDragging;

		private bool skipSeekClick;

		private int seekPreview;

		private string seekIdentity = "";

		private RectangleF miniLineBounds;

		private RectangleF miniNextBounds;

		private int miniLinePosition = -1;

		private int miniNextPosition = -1;

		private Form timelineWindow;

		private Form practiceWindow;

		private Form appearanceWindow;

		private Form overlayWindow;

		private bool timelineShowsMoments;

		private Action updateNavigator;

		private Action updatePractice;

		private int lastNavigatorTick = Environment.TickCount;

		private readonly HashSet<ContextMenuStrip> ownedContextMenus = new HashSet<ContextMenuStrip>();

		private bool sovereignDisplay = true;

		private bool songMapEnabled = true;

		private bool wordLift = true;

		private bool memoryMode;

		private bool memoryRevealed;

		private int memoryLine = -1;

		private int mapStart;

		private bool mapFollow = true;

		private RectangleF mapBounds;

		private RectangleF memoryBounds;

		private readonly List<MapHit> mapHits = new List<MapHit>();

		private readonly Dictionary<string, Font> sovereignFonts = new Dictionary<string, Font>();

		private Form commandWindow;

		private Form timingWindow;

		private Form cardWindow;

		private Form keyboardWindow;

		private bool fullscreenAutoHide = true;

		private bool fullscreenChromeHidden;

		private bool mapShowsMoments;

		private int lastFullscreenActivity = Environment.TickCount;

		private int fullscreenArtPercent = 28;

		private string readingFont = "Segoe UI";

		private string cardFormat = "Landscape";

		private string cardStyle = "Midnight";

		private string cardSignature = "LOWLEND";

		private int readingSpacing = 100;

		private int readingAnchor = 52;

		private bool cardCenterQuote;

		private int practicePassGoal;

		private int practicePasses;

		private int activePassGoal;

		private int activePracticePreRoll;

		private List<PracticePassage> savedPassages = new List<PracticePassage>();

		private readonly List<PracticePassage> practiceSet = new List<PracticePassage>();

		private int practiceSetIndex = -1;

		private bool startingPracticeSet;

		private DateTime sessionStarted = DateTime.UtcNow;

		private long sessionListeningMs;

		private long sessionPracticeMs;

		private long sessionPasses;

		private long sessionPassages;

		private long sessionSets;

		private readonly HashSet<string> sessionTracks = new HashSet<string>(StringComparer.Ordinal);

		private Form passageWindow;

		private Form readingWindow;

		private Form sessionWindow;

		private Action updatePassages;

		private Form encoreWindow;

		private EncoreSongPlan encorePlan = new EncoreSongPlan();

		private bool stageCues;

		private LyricsDocument previousEncoreLyrics;

		private int previousEncoreOffset;

		private readonly Dictionary<LyricLine, int> encoreRoles = new Dictionary<LyricLine, int>();

		private readonly Dictionary<LyricLine, int> encorePaces = new Dictionary<LyricLine, int>();

		private string lastEncoreCue = "";

		private RectangleF encoreCueBounds;

		private Form singingWindow;

		private ISingingMicrophone singingMic;

		private IInstrumentalPlayer singingPlayer;

		private MusicBeeVolumeLease singingVolume;

		private ISingingPreparation singingPreparation;

		private Process singingSetupProcess;

		private bool singingAwaitingSetup;

		private bool singingAutoPlay;

		private bool singingPausedForPreparation;

		private string singingPendingTrack = "";

		private string singingJobFolder = "";

		private int singingPendingOutput = -1;

		private int singingJobDuration;

		private DateTime singingSetupStarted;

		private SingingOptions singingOptions = new SingingOptions();

		private BackingTrack singingBacking;

		private string singingFileUrl = "";

		private string singingMessage = "Mic is off. Start singing when you are ready.";

		private string singingTakePath = "";

		private string singingRestoreError = "";

		private bool singingOptionsLoaded;

		private bool singingImporting;

		private volatile int singingGeneration;

		private int lastSingingTick;

		private Action refreshSingingWindow;

		private RectangleF singingCueBounds;

		private Func<int, int, ISingingMicrophone> singingMicFactory = (int input, int output) => new SingingMicrophone(input, output);

		private Func<BackingTrack, int, IInstrumentalPlayer> singingPlayerFactory = (BackingTrack track, int output) => new InstrumentalPlayer(track, output);

		private Func<ISingingPreparation> singingPreparationFactory = () => new StemPreparation();

		private Func<string, string, Process> singingSetupFactory;

		private Form takesLibraryWindow;

		private bool signatureStyle = true;

		private bool signatureAlbumColor = true;

		private float signatureLineScale = 1f;

		private float signaturePreviewLineScale = 1f;

		private bool signatureSizePreviewPending;

		private bool signatureSizeSavePending;

		private int signatureSizeSaveDue;

		private System.Windows.Forms.Timer signatureSizeTimer;

		private LyricsDocument signatureDocument;

		private LyricsDocument signatureRomanDocument;

		private LyricsDocument signatureTranslationDocument;

		private SignatureRow[] signatureRows;

		private float[] signatureTops;

		private float[] signatureHeights;

		private string signatureMetricKey = "";

		private string signatureTrack = "";

		private float signatureTotalHeight;

		private float signatureScroll = float.NaN;

		private float signatureTarget;

		private float signatureFontSize;

		private float signatureBodyWidth;

		private long signatureLastFrame;

		private bool signatureBrowsing;

		private RectangleF signatureViewport;

		private RectangleF signatureResumeBounds;

		private SignatureLayout.CueState signatureCue = new SignatureLayout.CueState();

		private int signatureLayoutBuilds;

		private int signatureVocalLine = -1;

		private int signatureVocalWord = -1;

		private RectangleF signatureVocalWordBounds;

		private readonly SignatureMotion signatureMotion = new SignatureMotion();

		private readonly SignatureMotion signatureBrowseMotion = new SignatureMotion();

		private Bitmap signaturePaletteArtwork;

		private bool signaturePaletteReady;

		private Color signatureSurface = Color.FromArgb(58, 36, 85);

		private int signaturePaletteBuilds;

		private bool signatureRemainingTime;

		private RectangleF signatureSeekPreviewBounds;

		private int signatureSeekPreviewPosition;

		private string signatureSeekPreviewLyric = "";

		private Form signatureStudioWindow;

		private Form signatureShareWindow;

		private Form signatureAboutWindow;

		private readonly PulseScrollMotion pulseFlowMotion = new PulseScrollMotion();

		private bool animatedWordFlow;

		private bool wordUnderline;

		private bool flowInterludes = true;

		private readonly FlowChoreography flowChoreography = new FlowChoreography();

		private readonly Dictionary<int, FlowBlock> flowBlocks = new Dictionary<int, FlowBlock>();

		private LyricsDocument flowSceneDocument;

		private string flowSceneKey = "";

		private int flowSceneActive = -1;

		private int flowLayoutBuilds;

		private long flowLastPosition = long.MinValue;

		private bool timingPreviewActive;

		private string timingPreviewTrack;

		private LyricsDocument timingPreviewDocument;

		private int timingPreviewBaselineOffset;

		private int timingPreviewExpectedOffset;

		private bool timingPreviewBaselinePerSong;

		private long timingChangeSerial;

		private long timingPreviewSerial;

		private string LastTimingSaveError = "";

		private Form signatureSongToolsWindow;

		private Form performanceHubWindow;

		private PerformanceLook previousPerformanceLook;

		private Form lyricsWorkshopWindow;

		private bool closeLyricsWorkshopWithoutPrompt;

		public string CacheFolder
		{
			get
			{
				return settingsFolder;
			}
			set
			{
				settingsFolder = value ?? "";
				LoadPreferences();
			}
		}

		public LyricsDocument Document => document;

		public string CurrentTitle => title;

		internal bool LoadingIsStopped => controlStopped;

		private bool FlowBrowseAvailable
		{
			get
			{
				if (!UseSignatureView && !ShowRecord && lyricsFlow && RootView.animatedWordFlow && document != null && document.IsSynced && document.Lines.Count > 0 && !soloMode)
				{
					return !RootView.memoryMode;
				}
				return false;
			}
		}

		private bool FlowIsBrowsing
		{
			get
			{
				if (flowBrowsing)
				{
					return FlowBrowseAvailable;
				}
				return false;
			}
		}

		private RectangleF FlowBrowseViewport => new RectangleF(6f, LyricsTop, Math.Max(1f, LyricsCanvasWidth - 12f), Math.Max(1f, (float)base.ClientSize.Height - LyricsTop - LyricsBottom));

		private bool UseStudioChrome
		{
			get
			{
				if (studioChrome && cinematicMode && base.ClientSize.Width >= 230)
				{
					return base.ClientSize.Height >= 355;
				}
				return false;
			}
		}

		private float LyricsTop => (FullscreenChromeHidden ? 24f : (UseSignatureView ? SignatureLyricsTop : (UseSovereign ? 122f : (UseStudioChrome ? 156f : (cinematicMode ? 76f : 15f))))) + EncoreCueHeight + SingingCueHeight;

		private float LyricsBottom
		{
			get
			{
				if (!FullscreenChromeHidden)
				{
					if (!UseSignatureView)
					{
						if (!UseSovereign)
						{
							if (!UseStudioChrome)
							{
								return 34f;
							}
							return 116f;
						}
						return 112f;
					}
					return SignatureLyricsBottom;
				}
				return 24f;
			}
		}

		private KaraokeLyricsControl RootView => parentPanel ?? this;

		public bool OfflineLyrics => RootView.offlineLyrics;

		private bool UseRequiemMini
		{
			get
			{
				if (miniRequiem && parentPanel != null)
				{
					return object.ReferenceEquals(parentPanel.miniControl, this);
				}
				return false;
			}
		}

		private bool UseSovereign
		{
			get
			{
				if (sovereignDisplay && UseStudioChrome)
				{
					return !UseRequiemMini;
				}
				return false;
			}
		}

		private bool UseSongMap
		{
			get
			{
				if (UseSovereign && !UseSignatureView && !FullscreenChromeHidden && songMapEnabled && lyricsFlow && document != null && document.IsSynced && base.ClientSize.Width >= 960)
				{
					return base.ClientSize.Height >= 500;
				}
				return false;
			}
		}

		private float LyricsCanvasWidth => base.ClientSize.Width - (UseSongMap ? 296 : 0);

		private bool FullscreenChromeHidden
		{
			get
			{
				if (fullscreenChromeHidden && fullscreenAutoHide && UseSovereign && parentPanel != null)
				{
					return object.ReferenceEquals(parentPanel.immersiveControl, this);
				}
				return false;
			}
		}

		private bool GardenToolOpen
		{
			get
			{
				if (!SignatureWindowsOpen)
				{
					return new Form[]
					{
                        RootView.personalWindow, RootView.alignmentWindow, RootView.themeEditor, RootView.desktopStage, RootView.coachWindow, RootView.remoteWindow,
						commandWindow, timingWindow, cardWindow, keyboardWindow, readingWindow, passageWindow, practiceWindow, sessionWindow, appearanceWindow, timelineWindow,
						overlayWindow, settingsHub, lyricSearch, encoreWindow, singingWindow
					}.Any((Form w) => w != null && !w.IsDisposed && w.Visible);
				}
				return true;
			}
		}

		private bool ShowEncoreCue
		{
			get
			{
				if (RootView.stageCues && !UseRequiemMini && base.ClientSize.Width >= 300 && base.ClientSize.Height >= 480 && document != null && document.IsSynced)
				{
					return document.Lines.Count > 0;
				}
				return false;
			}
		}

		private float EncoreCueHeight
		{
			get
			{
				if (!ShowEncoreCue)
				{
					return 0f;
				}
				return 35f;
			}
		}

		private bool ShowSingingCue
		{
			get
			{
				if (RootView.singingMic != null && !UseRequiemMini && UseStudioChrome && base.ClientSize.Width >= 300)
				{
					return base.ClientSize.Height >= 480;
				}
				return false;
			}
		}

		private float SingingCueHeight
		{
			get
			{
				if (!ShowSingingCue)
				{
					return 0f;
				}
				return 34f;
			}
		}

		private bool UseSignatureView
		{
			get
			{
				if (!RootView.AlignmentHighlightsActive && signatureStyle && UseStudioChrome && sovereignDisplay && !UseRequiemMini && lyricsFlow)
				{
					return !RootView.memoryMode;
				}
				return false;
			}
		}

		private float SignatureLineScale
		{
			get
			{
				if (!RootView.signatureSizePreviewPending)
				{
					return RootView.signatureLineScale;
				}
				return RootView.signaturePreviewLineScale;
			}
		}

		private bool SignatureIsBrowsing => signatureBrowsing;

		private RectangleF SignatureResumeBounds => signatureResumeBounds;

		private Color SignatureVocalAccent => Color.FromArgb(190, 237, 255);

		private bool SignatureWideChrome
		{
			get
			{
				if (base.ClientSize.Width >= 720)
				{
					return base.ClientSize.Height >= 500;
				}
				return false;
			}
		}

		private bool SignatureTwoToolRows => base.ClientSize.Width < 560;

		private bool SignatureShortChrome
		{
			get
			{
				if (base.ClientSize.Width >= 360)
				{
					return base.ClientSize.Height < 420;
				}
				return true;
			}
		}

		private float SignatureHeaderHeight
		{
			get
			{
				if (!SignatureTwoToolRows)
				{
					if (!SignatureWideChrome)
					{
						return 158f;
					}
					return 170f;
				}
				if (!SignatureShortChrome)
				{
					return 204f;
				}
				return 178f;
			}
		}

		private float SignatureLyricsTop
		{
			get
			{
				if (!FullscreenChromeHidden)
				{
					return SignatureHeaderHeight;
				}
				return 24f;
			}
		}

		private float SignatureLyricsBottom
		{
			get
			{
				if (!FullscreenChromeHidden)
				{
					return 108f;
				}
				return 24f;
			}
		}

		private Color SignatureSurfaceColor
		{
			get
			{
				EnsureSignaturePalette();
				if (!RootView.signatureAlbumColor)
				{
					return Color.FromArgb(36, 39, 48);
				}
				return signatureSurface;
			}
		}

		private Color SignatureInk => Color.FromArgb(250, 250, 252);

		private Color SignatureMutedInk => Color.FromArgb(208, 210, 219);

		private bool SignatureWindowsOpen
		{
			get
			{
				if (!PerformanceHubOpen && !LyricsWorkshopOpen && !SignatureSongToolsOpen)
				{
					return new Form[3] { signatureStudioWindow, signatureShareWindow, signatureAboutWindow }.Any((Form window) => window != null && !window.IsDisposed);
				}
				return true;
			}
		}

		private int TimingPreferenceOffset
		{
			get
			{
				KaraokeLyricsControl rootView = RootView;
				if (!rootView.timingPreviewActive)
				{
					return rootView.lyricOffsetMs;
				}
				return rootView.timingPreviewBaselineOffset;
			}
		}

		private bool TimingPreferencePerSong
		{
			get
			{
				KaraokeLyricsControl rootView = RootView;
				if (!rootView.timingPreviewActive)
				{
					return rootView.perSongTiming;
				}
				return rootView.timingPreviewBaselinePerSong;
			}
		}

		private bool SignatureSongToolsOpen
		{
			get
			{
				if (signatureSongToolsWindow != null)
				{
					return !signatureSongToolsWindow.IsDisposed;
				}
				return false;
			}
		}

		private bool PerformanceHubOpen
		{
			get
			{
				if (performanceHubWindow != null)
				{
					return !performanceHubWindow.IsDisposed;
				}
				return false;
			}
		}

		private bool LyricsWorkshopOpen
		{
			get
			{
				if (lyricsWorkshopWindow != null)
				{
					return !lyricsWorkshopWindow.IsDisposed;
				}
				return false;
			}
		}

		public event EventHandler RequestReload;

		public event EventHandler RequestOnlineRefresh;

		public event Action<LyricsDocument> ManualLyricsSaved;

		public event EventHandler SourcePickerRequested;

		public event EventHandler TrackCheckRequested;

		public event EventHandler ArtworkRefreshRequested;

		internal event EventHandler LoadingStopped;

		private float GetLyricScaleValue()
		{
			return lyricScale;
		}

		private void SetTheme(string preset, bool persist)
		{
			if (parentPanel != null && persist)
			{
				parentPanel.SetTheme(preset, persist: true);
				return;
			}
			themePreset = preset;
			switch (preset)
			{
			case "Deep Black":
				bg = Color.FromArgb(1, 1, 3);
				bg2 = Color.FromArgb(5, 4, 8);
				panel = Color.FromArgb(9, 7, 13);
				panelBright = Color.FromArgb(19, 12, 28);
				purple = Color.FromArgb(161, 105, 235);
				purplePast = Color.FromArgb(119, 75, 166);
				purpleDeep = Color.FromArgb(70, 40, 108);
				muted = Color.FromArgb(116, 106, 127);
				break;
			case "Atomic Purple":
				bg = Color.FromArgb(10, 5, 22);
				bg2 = Color.FromArgb(21, 10, 40);
				panel = Color.FromArgb(26, 13, 47);
				panelBright = Color.FromArgb(46, 20, 77);
				purple = Color.FromArgb(208, 143, 255);
				purplePast = Color.FromArgb(155, 95, 217);
				purpleDeep = Color.FromArgb(119, 59, 186);
				muted = Color.FromArgb(150, 127, 171);
				break;
			case "Moonlight":
				bg = Color.FromArgb(2, 7, 17);
				bg2 = Color.FromArgb(7, 13, 28);
				panel = Color.FromArgb(10, 20, 36);
				panelBright = Color.FromArgb(16, 34, 56);
				purple = Color.FromArgb(121, 178, 245);
				purplePast = Color.FromArgb(74, 118, 177);
				purpleDeep = Color.FromArgb(38, 66, 116);
				muted = Color.FromArgb(127, 143, 162);
				break;
			case "White on Black":
				bg = Color.Black;
				bg2 = Color.FromArgb(5, 5, 5);
				panel = Color.FromArgb(14, 14, 14);
				panelBright = Color.FromArgb(28, 28, 28);
				purple = Color.White;
				purplePast = Color.FromArgb(183, 183, 183);
				purpleDeep = Color.FromArgb(78, 78, 78);
				muted = Color.FromArgb(160, 160, 160);
				break;
			case "Minimal":
				bg = Color.FromArgb(8, 8, 11);
				bg2 = Color.FromArgb(13, 13, 17);
				panel = Color.FromArgb(20, 19, 24);
				panelBright = Color.FromArgb(30, 28, 36);
				purple = Color.FromArgb(174, 149, 203);
				purplePast = Color.FromArgb(126, 117, 139);
				purpleDeep = Color.FromArgb(66, 58, 78);
				muted = Color.FromArgb(116, 112, 121);
				break;
			default:
				themePreset = "Shadow Garden";
				bg = Color.FromArgb(6, 4, 11);
				bg2 = Color.FromArgb(14, 9, 23);
				panel = Color.FromArgb(18, 12, 29);
				panelBright = Color.FromArgb(27, 17, 42);
				purple = Color.FromArgb(176, 103, 255);
				purplePast = Color.FromArgb(124, 70, 191);
				purpleDeep = Color.FromArgb(82, 45, 126);
				muted = Color.FromArgb(103, 91, 119);
				break;
			}
			ApplyRequiemAccent();
			BackColor = bg;
			if (immersiveControl != null && !immersiveControl.IsDisposed)
			{
				immersiveControl.SetTheme(themePreset, persist: false);
			}
			if (miniControl != null && !miniControl.IsDisposed)
			{
				miniControl.SetTheme(themePreset, persist: false);
			}
			if (persist)
			{
				SavePreferences();
			}
			Invalidate();
		}

		public KaraokeLyricsControl(MusicBeeApiInterface apiInterface)
		{
			api = apiInterface;
			lyricPositionReader = delegate
			{
				if (api.Player_GetPosition == null)
				{
					throw new InvalidOperationException("Playback position is unavailable.");
				}
				return api.Player_GetPosition();
			};
			SetTheme("Deep Black", persist: false);
			SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
			BackColor = bg;
			ForeColor = lavender;
			Cursor = Cursors.Default;
			base.TabStop = true;
			timer = new System.Windows.Forms.Timer();
			timer.Interval = 1000 / frameRate;
			timer.Tick += delegate
			{
				int tickCount = Environment.TickCount;
				int num = tickCount - lastTimerTick;
				if (num < 0 || num > 1000)
				{
					num = 30;
				}
				lastTimerTick = tickCount;
				bool flag = IsPlaybackActive();
				if (transition < 1f)
				{
					transition += (float)num / (reduceMotion ? 1f : 340f);
					if (transition > 1f)
					{
						transition = 1f;
					}
				}
				TickDirector(num,flag);
                TickPulseVocalMotion(num);
				if (TickFlowChoreography(num))
				{
					Invalidate();
				}
				if (tickCount - lastTrackCheckTick >= 160 || tickCount - lastTrackCheckTick < 0)
				{
					lastTrackCheckTick = tickCount;
                    if (parentPanel==null && !controlStopped) TickPersonal();
					if (this.TrackCheckRequested != null)
					{
						this.TrackCheckRequested(this, EventArgs.Empty);
					}
				}
				TickAscension(num);
				if (TickSignatureLyrics(num))
				{
					Invalidate();
				}
				TickRequiem();
				TickSinging();
				if (albumArtwork == null && artworkRetryCount < 12 && !string.IsNullOrWhiteSpace(title) && (tickCount - lastArtworkRetryTick >= 1000 || tickCount - lastArtworkRetryTick < 0))
				{
					lastArtworkRetryTick = tickCount;
					artworkRetryCount++;
					if (this.ArtworkRefreshRequested != null)
					{
						this.ArtworkRefreshRequested(this, EventArgs.Empty);
					}
				}
				if (audioReactive && !safeMode && !reduceMotion && flag && (tickCount - lastAudioTick >= 125 || tickCount - lastAudioTick < 0))
				{
					lastAudioTick = tickCount;
					if (audioMeter == null)
					{
						audioMeter = new AudioPeakMeter();
					}
					float num2 = audioMeter.ReadPeak();
					audioPeak = audioPeak * 0.58f + num2 * 0.42f;
				}
				int num3 = ReadPosition();
				if (parentPanel == null && immersiveWindow != null && !immersiveWindow.IsDisposed && (tickCount - lastDisplayCheckTick >= 1000 || tickCount - lastDisplayCheckTick < 0))
				{
					lastDisplayCheckTick = tickCount;
					try
					{
						Screen screen = ResolveImmersiveScreen();
						if (screen != null && immersiveWindow.Bounds != screen.Bounds)
						{
							immersiveWindow.Bounds = screen.Bounds;
						}
					}
					catch
					{
					}
				}
				if (repeatLine && parentPanel == null && !updatingRepeat && document != null && document.IsSynced && flag)
				{
					RepeatCurrentLine(num3);
				}
				if (reduceMotion)
				{
					transition = 1f;
					flowTravel = 0f;
				}
				RefreshLyricFrameCadence(flag);
				bool flag2 = flag != lastPlaybackActive;
				lastPlaybackActive = flag;
				if (!base.IsDisposed && (flag2 || num3 != lastRenderedPosition || transition < 1f || Math.Abs(flowTravel) > 0.35f))
				{
					lastRenderedPosition = num3;
					Invalidate();
				}
			};
			base.AccessibleName = "Shadow Garden Karaoke";
			base.AccessibleDescription = "Space: play or pause. Scroll: browse lyrics. Home: back to live. Ctrl+F: find lyrics. Ctrl+comma: display settings.";
			timer.Start();
			base.MouseClick += OnLyricsMouseClick;
			base.MouseMove += OnLyricsMouseMove;
			base.MouseLeave += delegate
			{
				mousePosition = new Point(-9999, -9999);
				Cursor = Cursors.Default;
				Invalidate();
			};
		}

		public void Stop()
		{
			if (controlStopped)
			{
				return;
			}
			lyricClock.Reset();
			ResetFlowChoreography();
			if (parentPanel == null)
			{
				CancelTimingPreview();
			}
			Forget34();StopInfinity();StopRemote();StopGpuStage();StopDesktopStage();StopCoach();StopLanguage(false);
            themeEditor?.Close();DropWorlds();ReleaseAlbumBank();
            StopPersonal();
            StopAlignment();
            StopDirector();
            controlStopped = true;
            StopSyncedVideo();
            ReleaseEclipse();
            ResetChorusTrack();
			CloseMusicVideos();
			if (this.LoadingStopped != null)
			{
				this.LoadingStopped(this, EventArgs.Empty);
			}
			studioHits.Clear();
			studioSeek = RectangleF.Empty;
			hits.Clear();
			mapHits.Clear();
			memoryBounds = RectangleF.Empty;
			mapBounds = RectangleF.Empty;
			if (timer != null)
			{
				timer.Stop();
				timer.Dispose();
				timer = null;
			}
			ReleaseSingingResources();
			ReleaseEncoreResources();
			ReleaseAscensionResources();
			CloseSignatureWindows();
			ResetSignatureLyrics();
			ReleaseSovereignResources();
			DisposeContextMenus();
			CloseRequiemWindows();
			if (immersiveWindow != null && !immersiveWindow.IsDisposed && parentPanel == null)
			{
				try
				{
					immersiveWindow.Close();
				}
				catch
				{
				}
			}
			if (lyricSearch != null && !lyricSearch.IsDisposed)
			{
				lyricSearch.Close();
			}
			studioTip.Dispose();
			if (audioMeter != null)
			{
				audioMeter.Dispose();
				audioMeter = null;
			}
			if (settingsHub != null && !settingsHub.IsDisposed && parentPanel == null)
			{
				try
				{
					settingsHub.Close();
				}
				catch
				{
				}
			}
			if (miniWindow != null && !miniWindow.IsDisposed && parentPanel == null)
			{
				try
				{
					miniWindow.Close();
				}
				catch
				{
				}
			}
			if (backdrop != null)
			{
				backdrop.Dispose();
				backdrop = null;
			}
			if (albumArtwork != null)
			{
				albumArtwork.Dispose();
				albumArtwork = null;
			}
			if (timer != null)
			{
				timer.Stop();
				timer.Dispose();
				timer = null;
			}
		}

		public void SetTrackIdentity(string key)
		{
			ResetFlowChoreography();
			if (parentPanel == null)
			{
				CancelTimingPreview();
			}
			bool flag = trackIdentity != (key ?? "");
			if (flag)
			{
                ResetChorusTrack();
                StopCoach(); StopLanguage(true);
                StopAlignment();
                ResetBass();
                OnSyncTrackChanged();
				lyricClock.Reset();
			}
			if (flag)
			{
				ResetSingingTrack();
			}
			CloseEncoreStudio();
			trackIdentity = key ?? "";
            if(flag){albumName="";SelectScene();}
			ResetEncoreTrack(flag);
			ResetTrackTools();
			ResetAscensionTrack();
			ResetSovereignTrack();
			ResetSignatureLyrics();
			artworkRetryCount = 0;
			SetAlbumArtwork(null);
			if (perSongTiming)
			{
				lyricOffsetMs = LoadTrackOffset(trackIdentity);
			}
			repeatLine = false;
			if (bookmarkIdentity != trackIdentity)
			{
				bookmarkedMs = -1;
			}
			lastRenderedPosition = -1;
			if (immersiveControl != null && !immersiveControl.IsDisposed)
			{
				immersiveControl.SetTrackIdentity(trackIdentity);
			}
			if (miniControl != null && !miniControl.IsDisposed)
			{
				miniControl.SetTrackIdentity(trackIdentity);
			}
		}

		public void SetParallelLyrics(ParallelLyrics incoming)
		{
			parallelLyrics = incoming ?? new ParallelLyrics();
			if (immersiveControl != null && !immersiveControl.IsDisposed)
			{
				immersiveControl.SetParallelLyrics(parallelLyrics);
			}
			if (miniControl != null && !miniControl.IsDisposed)
			{
				miniControl.SetParallelLyrics(parallelLyrics);
			}
			Invalidate();
		}

		private int ParallelSubtitleHeight()
		{
			int num = 0;
			if (showRomaji && parallelLyrics != null && parallelLyrics.Romaji != null)
			{
				num++;
			}
			if (showTranslation && parallelLyrics != null && parallelLyrics.Translation != null)
			{
				num++;
			}
			return num switch
			{
				1 => 30, 
				0 => 0, 
				_ => 54, 
			};
		}

		private void DrawParallelSubtitles(Graphics g, int originalIndex, RectangleF lyricArea)
		{
			if (document == null || parallelLyrics == null || ParallelSubtitleHeight() == 0)
			{
				return;
			}
			string text = (showRomaji ? ParallelLyrics.AlignedText(parallelLyrics.Romaji, document, originalIndex) : "");
			string text2 = (showTranslation ? ParallelLyrics.AlignedText(parallelLyrics.Translation, document, originalIndex) : "");
			int num = ((!string.IsNullOrWhiteSpace(text)) ? 1 : 0) + ((!string.IsNullOrWhiteSpace(text2)) ? 1 : 0);
			if (num == 0)
			{
				return;
			}
			float num2 = lyricArea.Bottom - (float)(lyricsFlow ? 4 : 20) - (float)(num * 25);
			using Font font = new Font("Segoe UI", 10.5f);
			using Font font2 = new Font("Segoe UI", 10.1f);
			using Brush brush = new SolidBrush(Color.FromArgb(216, purple));
			using Brush brush2 = new SolidBrush(Color.FromArgb(215, lavender));
			using StringFormat format = FlowFormat();
			if (!string.IsNullOrWhiteSpace(text))
			{
				g.DrawString(text, font, brush, new RectangleF(lyricArea.X + 8f, num2, lyricArea.Width - 16f, 27f), format);
				num2 += 25f;
			}
			if (!string.IsNullOrWhiteSpace(text2))
			{
				g.DrawString(text2, font2, brush2, new RectangleF(lyricArea.X + 8f, num2, lyricArea.Width - 16f, 27f), format);
			}
		}

		private string OffsetFile(string key)
		{
			using SHA1 sHA = SHA1.Create();
			byte[] array = sHA.ComputeHash(Encoding.UTF8.GetBytes(key ?? ""));
			string text = BitConverter.ToString(array).Replace("-", "");
			return Path.Combine(settingsFolder, "timing", text + ".txt");
		}

		private int LoadTrackOffset(string key)
		{
			if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(settingsFolder))
			{
				return 0;
			}
			try
			{
				string path = OffsetFile(key);
				if (File.Exists(path) && int.TryParse(File.ReadAllText(path), out var result))
				{
					return Math.Max(-3000, Math.Min(3000, result));
				}
			}
			catch
			{
			}
			return 0;
		}

		private void SaveTrackOffset()
		{
			if (!perSongTiming || string.IsNullOrWhiteSpace(trackIdentity) || string.IsNullOrWhiteSpace(settingsFolder))
			{
				return;
			}
			try
			{
				string path = OffsetFile(trackIdentity);
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				SingingTools.WriteAtomic(path, lyricOffsetMs.ToString(CultureInfo.InvariantCulture));
			}
			catch
			{
			}
		}

		public void SetAlbumArtwork(Bitmap incoming)
		{
            RememberCover(incoming);
            ClearEclipseArtwork();
			if (albumArtwork != null)
			{
				albumArtwork.Dispose();
				albumArtwork = null;
			}
			if (incoming != null)
			{
				albumArtwork = (Bitmap)incoming.Clone();
			}
			if (immersiveArtPicture != null && !immersiveArtPicture.IsDisposed)
			{
				Image image = immersiveArtPicture.Image;
				immersiveArtPicture.Image = ((albumArtwork == null) ? null : ((Image)albumArtwork.Clone()));
				if (immersiveArtPicture.Image == null)
				{
					try
					{
						string text = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "ShadowGarden_Eclipse_Fallback.png");
						if (File.Exists(text))
						{
							using Image original = Image.FromFile(text);
							immersiveArtPicture.Image = new Bitmap(original);
						}
					}
					catch
					{
					}
				}
				image?.Dispose();
			}
			if (immersiveControl != null && !immersiveControl.IsDisposed)
			{
				immersiveControl.SetAlbumArtwork(incoming);
			}
			if (miniControl != null && !miniControl.IsDisposed)
			{
				miniControl.SetAlbumArtwork(incoming);
			}
			if (dynamicAlbumBackground)
			{
				ApplyAlbumBackground();
			}
			ApplyRequiemAccent();
			lastRenderedPosition = -1;
			Invalidate();
		}

		private void ApplyAlbumBackground()
		{
			if (!dynamicAlbumBackground || albumArtwork == null)
			{
				if (backdrop != null)
				{
					backdrop.Dispose();
					backdrop = null;
				}
				if (backgroundEnabled && File.Exists(backgroundPath))
				{
					SetBackgroundImage(backgroundPath);
				}
				Invalidate();
			}
			else
			{
				Bitmap bitmap = SovereignTools.CreateBackdrop(albumArtwork);
				if (backdrop != null)
				{
					backdrop.Dispose();
				}
				backdrop = bitmap;
				Invalidate();
			}
		}

		public void SetTrackHeader(string newArtist, string newTitle)
		{
			BeginSceneChange(newArtist ?? "", newTitle ?? "");
            artist = newArtist ?? "";
            if(RootView.vision.Portraits) Load34();else Forget34();
			title = newTitle ?? "";
			if (immersiveControl != null && !immersiveControl.IsDisposed)
			{
				immersiveControl.SetTrackHeader(artist, title);
			}
			if (miniControl != null && !miniControl.IsDisposed)
			{
				miniControl.SetTrackHeader(artist, title);
			}
			if (immersiveTrackLabel != null && !immersiveTrackLabel.IsDisposed)
			{
				immersiveTrackLabel.Text = title + "\n" + artist;
			}
			Invalidate();
		}

		public void SetLyrics(LyricsDocument doc)
		{
			if(parentPanel==null && doc!=document)
            {
                if(languageJob!=null || languageSource!=null) StopLanguage(true);
                doc=ReapplyTiming(doc);
            }
            if (phraseDrag && doc != document) ClearRailGesture();
			ResetFlowChoreography();
			if (parentPanel == null)
			{
				CancelTimingPreview();
			}
			if (document != doc)
			{
				ResetEncoreLyrics();
				ResetSovereignTrack();
			}
			ResetSignatureLyrics();
			document = doc;
            BindChorusLyrics();
            BindDirectorParts();
			wordWidthCache.Clear();
			lineHeightCache.Clear();
			message = "";
			lastActiveLine = -1;
			transition = 1f;
			flowTravel = 0f;
			lastRenderedPosition = -1;
			if (immersiveControl != null && !immersiveControl.IsDisposed)
			{
				immersiveControl.SetLyrics(doc);
			}
			if (miniControl != null && !miniControl.IsDisposed)
			{
				miniControl.SetLyrics(doc);
			}
			Invalidate();
		}

		public void SetStatus(string value)
		{
			if (document == null)
			{
				message = value ?? "";
			}
			Invalidate();
		}

		public void SetLoading(string value)
		{
            StopLanguage(true); StopAlignment();
			lyricClock.Reset();
			ResetFlowChoreography();
			ResetEncoreLyrics();
			ResetSovereignTrack();
			ResetSignatureLyrics();
			document = null;
            BindChorusLyrics();
            BindDirectorParts();
			wordWidthCache.Clear();
			lineHeightCache.Clear();
			hits.Clear();
			if (albumArtwork == null)
			{
				lastArtworkRetryTick = Environment.TickCount;
			}
			lastActiveLine = -1;
			transition = 1f;
			message = value ?? "";
			lastRenderedPosition = -1;
			flowTravel = 0f;
			if (immersiveControl != null && !immersiveControl.IsDisposed)
			{
				immersiveControl.SetLoading(message);
			}
			if (miniControl != null && !miniControl.IsDisposed)
			{
				miniControl.SetLoading(message);
			}
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
        {
            long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
            PaintCore(e);
            if(!controlStopped) {DrawSleepDim(e.Graphics); TrackPaintTime(stamp);}
        }

        private void PaintCore(PaintEventArgs e)
		{
			if (controlStopped)
			{
				e.Graphics.Clear(BackColor);
				return;
			}
			base.OnPaint(e);
			Graphics graphics = e.Graphics;
			memoryBounds = RectangleF.Empty;
			mapHits.Clear();
			mapBounds = RectangleF.Empty;
			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = (sovereignDisplay ? TextRenderingHint.AntiAliasGridFit : TextRenderingHint.ClearTypeGridFit);
			if (UseRequiemMini)
			{
				studioHits.Clear();
				studioSeek = RectangleF.Empty;
				hits.Clear();
				DrawRequiemMini(graphics);
				return;
			}
			if (UseSignatureView)
			{
				studioHits.Clear();
				studioSeek = RectangleF.Empty;
				hits.Clear();
				DrawSignatureBackground(graphics);
				if (!FullscreenChromeHidden)
				{
					DrawSignatureHeader(graphics);
				}
				DrawSignatureLyrics(graphics, ReadPosition());
				DrawEncoreCue(graphics);
				DrawSingingCue(graphics);
				if (!FullscreenChromeHidden)
				{
					DrawSignatureTransport(graphics);
				}
				return;
			}
			if (UseEclipse)
            {
                if (backgroundEnabled && !dynamicAlbumBackground && backdrop != null)
                { UpdateSky(); eclipseClock=AudioPosition(); DrawBackground(graphics); }
                else DrawEclipseSky(graphics);
            }
            else DrawBackground(graphics);
			if (showSigil && !UseSovereign)
			{
				DrawShadowGardenSigil(graphics);
			}
			studioHits.Clear();
			studioSeek = RectangleF.Empty;
			if (UseSovereign)
			{
				if (!FullscreenChromeHidden)
				{
					DrawSovereignHeader(graphics);
				}
			}
			else if (UseStudioChrome)
			{
				DrawRequiemHeader(graphics);
			}
			else
			{
				DrawHeader(graphics);
			}
			GraphicsState gstate = graphics.Save();
			if (UseStudioChrome)
			{
				graphics.SetClip(new RectangleF(0f, LyricsTop, LyricsCanvasWidth, Math.Max(1f, (float)base.ClientSize.Height - LyricsTop - LyricsBottom)));
			}
			try
			{
				if (document == null || document.Lines.Count == 0)
				{
					if (UseEclipse && !RootView.memoryMode && !string.IsNullOrWhiteSpace(title) &&
                        ClientSize.Height-LyricsTop-LyricsBottom>=260) DrawVinylScene(graphics,true);
                    else DrawEmpty(graphics);
					return;
				}
				int num = 0;
				try
				{
					num = ReadPosition();
				}
				catch
				{
				}
				if (ShowRecord) DrawVinylScene(graphics,false);
                else if (!TryDrawFlowInterlude(graphics, num) && (FlowIsBrowsing || !document.IsSynced || document.Lines.Count <= 0 || num + 250 >= document.Lines[0].StartMs || !DrawPreRoll(graphics, num)) && (FlowIsBrowsing || !showInstrumental || !document.IsSynced || !DrawInstrumentalBreak(graphics, num)))
				{
					if ((lyricsFlow || RootView.memoryMode) && document.IsSynced)
					{
						DrawBeautifulFlow(graphics, num);
					}
					else
					{
						DrawLyrics(graphics, num);
					}
				}
			}
			finally
			{
				graphics.Restore(gstate);
				DrawSovereignEdges(graphics);
				DrawEncoreCue(graphics);
				DrawSingingCue(graphics);
				DrawSongMap(graphics, ReadPosition());
				if (UseSovereign)
				{
					if (!FullscreenChromeHidden)
					{
						DrawSovereignTransport(graphics);
					}
				}
				else if (UseStudioChrome)
				{
					DrawRequiemTransport(graphics);
				}
			}
		}

		private bool IsPlaybackActive()
		{
			try
			{
				return api.Player_GetPlayState != null && api.Player_GetPlayState() == PlayState.Playing;
			}
			catch
			{
				return false;
			}
		}

		private void RefreshLyricFrameCadence(bool playing)
		{
			if (timer == null || controlStopped)
			{
				return;
			}
			Form form = FindForm();
			bool visible = base.Visible && (form == null || form.WindowState != FormWindowState.Minimized);
			bool hasMotion = (Directing && Drift && (mixMs<850 || startupMs<1700 && !string.IsNullOrWhiteSpace(title))) || transition < 1f || Math.Abs(flowTravel) > 0.35f || flowChoreography.IsAnimating || (UseSignatureView && (signatureMotion.IsAnimating || signatureBrowseMotion.IsAnimating));
			int num = LyricFrameCadence.Interval(EffectiveFps(frameRate), playing, visible, hasMotion);
			if (timer.Interval != num)
			{
				if (num < timer.Interval)
				{
					lastTimerTick = Environment.TickCount;
				}
				timer.Interval = num;
			}
		}

		private void RepeatCurrentLine(int current)
		{
			int num = FindActiveLine(current);
			if (num < 0 || num >= document.Lines.Count || api.Player_SetPosition == null)
			{
				return;
			}
			LyricLine lyricLine = document.Lines[num];
			long num2 = lyricLine.EndMs;
			if (num + 1 < document.Lines.Count)
			{
				num2 = Math.Min(num2, document.Lines[num + 1].StartMs);
			}
			if (num2 <= lyricLine.StartMs || current < num2 - 60)
			{
				return;
			}
			try
			{
				updatingRepeat = true;
				api.Player_SetPosition((int)Math.Max(0L, lyricLine.StartMs - lyricOffsetMs));
			}
			catch
			{
			}
			finally
			{
				updatingRepeat = false;
			}
		}

		private int ReadPosition()
		{
			return lyricClock.Read(lyricPositionReader, lyricOffsetMs);
		}

		private void AdjustLyricOffset(int difference)
		{
			if (parentPanel != null)
			{
				parentPanel.AdjustLyricOffset(difference);
				return;
			}
			CancelTimingPreview();
			lyricOffsetMs = Math.Max(-3000, Math.Min(3000, (int)Math.Max(-2147483648L, Math.Min(2147483647L, (long)lyricOffsetMs + (long)difference))));
			if (perSongTiming)
			{
				SaveTrackOffset();
			}
			BroadcastOptions();
			lastRenderedPosition = -1;
			SavePreferences();
			if (immersiveControl != null && !immersiveControl.IsDisposed)
			{
				immersiveControl.lyricOffsetMs = lyricOffsetMs;
				immersiveControl.lastRenderedPosition = -1;
				immersiveControl.Invalidate();
			}
			Invalidate();
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (controlStopped || CancelRailGesture(e) || EclipseShortcut(e) || QuickSyncDialog.HandleKey(this, e) || HandleFlowBrowseKey(e) || HandleSignatureShortcut(e) || HandleRequiemShortcut(e))
			{
				return;
			}
			if (e.Control && e.KeyCode == Keys.F)
			{
				OpenLyricSearch();
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.Space && !e.Control && !e.Alt)
			{
				PlaybackAction("play");
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.OemOpenBrackets && e.Shift)
			{
				AdjustLyricOffset(25);
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.OemCloseBrackets && e.Shift)
			{
				AdjustLyricOffset(-25);
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.OemOpenBrackets && e.Control)
			{
				AdjustLyricOffset(250);
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.OemCloseBrackets && e.Control)
			{
				AdjustLyricOffset(-250);
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.OemOpenBrackets)
			{
				AdjustLyricOffset(100);
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.OemCloseBrackets)
			{
				AdjustLyricOffset(-100);
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.Prior || e.KeyCode == Keys.Next)
			{
				JumpSection(e.KeyCode == Keys.Next);
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
			{
				SeekRelative((e.KeyCode == Keys.Right) ? 5000 : (-5000));
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.B)
			{
				if (e.Control)
				{
					RecallBookmark();
				}
				else
				{
					SaveBookmark();
				}
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.L)
			{
				repeatLine = !repeatLine;
				if (repeatLine)
				{
					RootView.StopPractice("");
				}
				SavePreferences();
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
			{
				int num = FindActiveLine(ReadPosition());
				int index = Math.Max(0, Math.Min((document != null) ? (document.Lines.Count - 1) : 0, num + ((e.KeyCode != Keys.Up) ? 1 : (-1))));
				if (document != null && document.Lines.Count > 0 && api.Player_SetPosition != null && document.IsSynced)
				{
					SeekAudio(RequiemTools.AudioTime(document.Lines[index].StartMs, lyricOffsetMs, AudioDuration()));
				}
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else
			{
				base.OnKeyDown(e);
			}
		}

		private void SeekRelative(int milliseconds)
		{
			SeekAudio((int)Math.Max(0L, Math.Min(2147483647L, (long)AudioPosition() + (long)milliseconds)));
		}

		private void JumpSection(bool forward)
		{
			if (document != null && document.Lines.Count != 0 && api.Player_SetPosition != null)
			{
				int num = EminenceExtras.SectionIndex(document, FindActiveLine(ReadPosition()), forward);
				if (num >= 0 && num < document.Lines.Count && document.IsSynced)
				{
					SeekAudio(RequiemTools.AudioTime(document.Lines[num].StartMs, lyricOffsetMs, AudioDuration()));
				}
			}
		}

		private void SaveBookmark()
		{
			bookmarkIdentity = trackIdentity;
			bookmarkedMs = ReadPosition() - lyricOffsetMs;
			if (parentPanel != null)
			{
				parentPanel.bookmarkIdentity = bookmarkIdentity;
				parentPanel.bookmarkedMs = bookmarkedMs;
			}
		}

		private void RecallBookmark()
		{
			if (parentPanel != null)
			{
				parentPanel.RecallBookmark();
			}
			else if (!(bookmarkIdentity != trackIdentity) && bookmarkedMs >= 0 && api.Player_SetPosition != null)
			{
				SeekAudio(bookmarkedMs);
			}
		}

		private bool DrawPreRoll(Graphics g, long position)
		{
			if (document == null || document.Lines.Count == 0)
			{
				return false;
			}
			long num = document.Lines[0].StartMs - position;
			if (num <= 250)
			{
				return false;
			}
			hits.Clear();
			float num2 = (float)base.ClientSize.Height * 0.47f;
			string text = document.Lines[0].Text ?? "";
			if (text.Length > 105)
			{
				text = text.Substring(0, 105) + "…";
			}
			using (Font font = new Font("Segoe UI Semibold", 9f))
			{
				using Font font2 = new Font("Segoe UI Semibold", Math.Max(14f, Math.Min(23f, (float)base.ClientSize.Width / 26f)));
				using Brush brush = new SolidBrush(goldDeep);
				using Brush brush2 = new SolidBrush(highContrast ? lavender : muted);
				using StringFormat format = CenterFormat();
				g.DrawString("SHADOW GARDEN  //  UP NEXT", font, brush, new RectangleF(15f, num2 - 83f, Math.Max(1, base.ClientSize.Width - 30), 28f), format);
				RectangleF rectangleF = new RectangleF(23f, num2 - 36f, Math.Max(1, base.ClientSize.Width - 46), 92f);
				g.DrawString(text, font2, brush2, rectangleF, format);
				hits.Add(new LineHit(rectangleF, document.Lines[0].StartMs));
				g.DrawString("BEGINS IN " + Math.Max(1, (int)Math.Ceiling((double)num / 1000.0)) + "s", font, brush, new RectangleF(15f, num2 + 72f, Math.Max(1, base.ClientSize.Width - 30), 27f), format);
			}
			DrawFooter(g, position, -1);
			return true;
		}

		private bool DrawInstrumentalBreak(Graphics g, long position)
		{
			if (document == null || document.Lines.Count < 2)
			{
				return false;
			}
			int num = FindActiveLine(position);
			if (num < 0 || num + 1 >= document.Lines.Count)
			{
				return false;
			}
			LyricLine lyricLine = document.Lines[num];
			LyricLine lyricLine2 = document.Lines[num + 1];
			if (!LyricTimeline.HasConfirmedEnd(lyricLine))
			{
				return false;
			}
			long num2 = LyricTimeline.VocalEnd(lyricLine);
			if (num2 < lyricLine.StartMs || lyricLine2.StartMs - num2 < 5500 || position < num2 + 1100 || lyricLine2.StartMs - position < 1500)
			{
				return false;
			}
			hits.Clear();
			float num3 = (float)base.ClientSize.Height * 0.48f;
			hits.Add(new LineHit(new RectangleF(23f, num3 + 3f, Math.Max(1, base.ClientSize.Width - 46), 60f), lyricLine2.StartMs));
			using (Font font = new Font("Segoe UI Semibold", Math.Max(13f, Math.Min(21f, (float)base.ClientSize.Width / 23f))))
			{
				using Font font2 = new Font("Segoe UI", 10f);
				using Font font3 = new Font("Segoe UI", 8.2f);
				using Brush brush = new SolidBrush(gold);
				using Brush brush2 = new SolidBrush(lavender);
				using Brush brush3 = new SolidBrush(muted);
				using StringFormat format = CenterFormat();
				g.DrawString("♪  INSTRUMENTAL", font, brush, new RectangleF(12f, num3 - 57f, Math.Max(1, base.ClientSize.Width - 24), 49f), format);
				string text = lyricLine2.Text ?? "";
				if (text.Length > 100)
				{
					text = text.Substring(0, 100) + "…";
				}
				g.DrawString(text, font2, brush2, new RectangleF(23f, num3 + 3f, Math.Max(1, base.ClientSize.Width - 46), 60f), format);
				int val = (int)Math.Ceiling((double)(lyricLine2.StartMs - position) / 1000.0);
				g.DrawString("NEXT LINE IN " + Math.Max(1, val) + "s", font3, brush3, new RectangleF(14f, num3 + 72f, Math.Max(1, base.ClientSize.Width - 28), 29f), format);
			}
			DrawFooter(g, position, num);
			return true;
		}

		private void DrawBackground(Graphics g)
		{
			Rectangle clientRectangle = base.ClientRectangle;
			if (clientRectangle.Width <= 0 || clientRectangle.Height <= 0)
			{
				return;
			}
			if ((backgroundEnabled || dynamicAlbumBackground) && backdrop != null)
			{
				InterpolationMode interpolationMode = g.InterpolationMode;
				g.InterpolationMode = InterpolationMode.HighQualityBilinear;
				g.DrawImage(backdrop, clientRectangle);
				g.InterpolationMode = interpolationMode;
				using Brush brush = new SolidBrush(Color.FromArgb(backgroundDim, bg));
				g.FillRectangle(brush, clientRectangle);
			}
			using (LinearGradientBrush brush2 = new LinearGradientBrush(clientRectangle, Color.FromArgb(((backgroundEnabled || dynamicAlbumBackground) && backdrop != null) ? Math.Min(255, 90 + (backgroundDim - 190)) : 255, bg2), Color.FromArgb(((backgroundEnabled || dynamicAlbumBackground) && backdrop != null) ? Math.Min(255, 135 + (backgroundDim - 190)) : 255, bg), LinearGradientMode.Vertical))
			{
				g.FillRectangle(brush2, clientRectangle);
			}
			Rectangle rect = new Rectangle(Math.Max(-80, base.ClientSize.Width / 2 - 260), Math.Max(40, base.ClientSize.Height / 2 - 210), 520, 420);
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				graphicsPath.AddEllipse(rect);
				using PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath);
				pathGradientBrush.CenterColor = Color.FromArgb(28, purpleDeep);
				pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(0, purpleDeep) };
				g.FillPath(pathGradientBrush, graphicsPath);
			}
			using (LinearGradientBrush brush3 = new LinearGradientBrush(new Rectangle(0, 0, base.ClientSize.Width, 80), Color.FromArgb(120, bg), Color.FromArgb(0, bg), LinearGradientMode.Vertical))
			{
				g.FillRectangle(brush3, 0, 0, base.ClientSize.Width, 80);
			}
			using LinearGradientBrush brush4 = new LinearGradientBrush(new Rectangle(0, Math.Max(0, base.ClientSize.Height - 90), base.ClientSize.Width, 90), Color.FromArgb(0, bg), Color.FromArgb(155, bg), LinearGradientMode.Vertical);
			g.FillRectangle(brush4, 0, Math.Max(0, base.ClientSize.Height - 90), base.ClientSize.Width, 90);
		}

		private void DrawShadowGardenSigil(Graphics g)
		{
			float num = (float)base.ClientSize.Width * 0.5f;
			float num2 = (float)base.ClientSize.Height * 0.49f;
			float num3 = Math.Min((float)base.ClientSize.Width * 0.33f, (float)base.ClientSize.Height * 0.3f);
			if (atomicEffects && !reduceMotion && document != null && document.IsSynced)
			{
				int num4 = ReadPosition();
				int num5 = LyricTimeline.ActiveLine(document, num4);
				if (num5 >= 0 && num5 < document.Lines.Count)
				{
					int num6 = LyricTimeline.ActiveWord(document.Lines[num5], num4);
					if (num6 >= 0)
					{
						LyricWord lyricWord = document.Lines[num5].Words[num6];
						float num7 = ((lyricWord.EndMs > lyricWord.StartMs) ? LyricTimeline.Clamp01((float)(num4 - lyricWord.StartMs) / (float)(lyricWord.EndMs - lyricWord.StartMs)) : 0f);
						num3 *= 1f + 0.025f * (float)Math.Sin((double)num7 * Math.PI);
					}
				}
			}
			if (audioReactive && !reduceMotion)
			{
				num3 *= 1f + 0.1f * Math.Max(0f, Math.Min(1f, audioPeak));
			}
			if (num3 < 45f)
			{
				return;
			}
			int alpha = ((audioReactive && !reduceMotion) ? (17 + (int)(75f * audioPeak)) : 17);
			int alpha2 = ((audioReactive && !reduceMotion) ? (11 + (int)(42f * audioPeak)) : 11);
			using (Pen pen = new Pen(Color.FromArgb(alpha, purple), 1.2f))
			{
				using Pen pen2 = new Pen(Color.FromArgb(alpha2, goldDeep), 1f);
				g.DrawEllipse(pen, num - num3, num2 - num3, num3 * 2f, num3 * 2f);
				g.DrawEllipse(pen, num - num3 * 0.76f, num2 - num3 * 0.76f, num3 * 1.52f, num3 * 1.52f);
				g.DrawEllipse(pen2, num - num3 * 0.51f, num2 - num3 * 0.51f, num3 * 1.02f, num3 * 1.02f);
				for (int i = 0; i < 7; i++)
				{
					double num8 = -Math.PI / 2.0 + (double)i * 0.8975979010256552;
					float num9 = num + (float)Math.Cos(num8) * num3 * 0.89f;
					float num10 = num2 + (float)Math.Sin(num8) * num3 * 0.89f;
					g.DrawLine(pen2, num9 - 3f, num10, num9 + 3f, num10);
					g.DrawLine(pen2, num9, num10 - 3f, num9, num10 + 3f);
				}
			}
			PointF[] points = new PointF[4]
			{
				new PointF(num, num2 - num3 * 0.24f),
				new PointF(num + num3 * 0.075f, num2),
				new PointF(num, num2 + num3 * 0.24f),
				new PointF(num - num3 * 0.075f, num2)
			};
			using SolidBrush brush = new SolidBrush(Color.FromArgb(16, gold));
			g.FillPolygon(brush, points);
		}

		private void DrawHeader(Graphics g)
		{
			if (!cinematicMode)
			{
				return;
			}
			int num = base.ClientSize.Width;
			using (Font font = new Font("Segoe UI", 8.5f, FontStyle.Bold))
			{
				using Font font2 = new Font("Segoe UI", (num < 360) ? 11f : 12f, FontStyle.Bold);
				using Font font3 = new Font("Segoe UI", 9.5f);
				string text = ((document == null) ? "" : StudioTools.TimingLabel(document, FindActiveLine(ReadPosition())));
				int num2 = ((text.Length != 0) ? (TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding).Width + 20) : 0);
				bool flag = num >= 440 && num2 < num - 215;
				float num3 = (flag ? (num - num2 - 42) : (num - 28));
				DrawHeaderText(g, "SHADOW GARDEN", font, gold, new RectangleF(14f, 5f, num3, 20f));
				DrawHeaderText(g, string.IsNullOrWhiteSpace(title) ? "Waiting for music…" : title, font2, this.text, new RectangleF(14f, 26f, num - 28, 23f));
				DrawHeaderText(g, artist, font3, lavender, new RectangleF(14f, 49f, num - 28, 20f));
				if (flag)
				{
					RectangleF rectangleF = new RectangleF(num - num2 - 14, 5f, num2, 22f);
					using (GraphicsPath path = RoundedRect(rectangleF, 10f))
					{
						using SolidBrush brush = new SolidBrush(panel);
						using Pen pen = new Pen(purpleDeep);
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
					DrawHeaderText(g, text, font, purple, rectangleF, centered: true);
				}
			}
			using Pen pen2 = new Pen(Color.FromArgb(65, purpleDeep));
			g.DrawLine(pen2, 14, 71, num - 14, 71);
		}

		private void DrawEmpty(Graphics g)
		{
			string s = (string.IsNullOrWhiteSpace(message) ? "No synchronized lyrics found." : message);
			using Font font = new Font("Segoe UI Symbol", 25f);
			using Font font2 = new Font("Segoe UI Semibold", 13f);
			using Font font3 = new Font("Segoe UI", 8.5f);
			using Brush brush = new SolidBrush(purple);
			using Brush brush2 = new SolidBrush(lavender);
			using Brush brush3 = new SolidBrush(muted);
			using StringFormat format = CenterFormat();
			RectangleF layoutRectangle = new RectangleF(10f, (float)base.ClientSize.Height * 0.35f, base.ClientSize.Width - 20, 45f);
			g.DrawString("✦", font, brush, layoutRectangle, format);
			RectangleF layoutRectangle2 = new RectangleF(18f, (float)base.ClientSize.Height * 0.45f, base.ClientSize.Width - 36, 60f);
			g.DrawString(s, font2, brush2, layoutRectangle2, format);
			RectangleF layoutRectangle3 = new RectangleF(18f, (float)base.ClientSize.Height * 0.59f, base.ClientSize.Width - 36, 45f);
			g.DrawString("Waiting in the shadows for synchronized timing…", font3, brush3, layoutRectangle3, format);
		}

		private float FlowFontSize(bool active)
		{
			float num = Math.Max(210f, LyricsCanvasWidth);
			float num2 = ((num < 430f) ? 20f : ((num < 700f) ? 25f : Math.Min(43f, 26f + (num - 700f) / 55f)));
			num2 *= lyricScale;
			if (!active)
			{
				return Math.Max(12f, num2 * 0.71f);
			}
			return num2;
		}

		private float FitActiveFlowFont(Graphics g, LyricLine line, float suggestedSize, float availableWidth)
		{
			if (line == null)
			{
				return suggestedSize;
			}
			string text = line.Text ?? "";
			if (text.Length > 105)
			{
				suggestedSize *= 0.87f;
			}
			else if (text.Length > 70)
			{
				suggestedSize *= 0.94f;
			}
			if (line.Words == null || line.Words.Count == 0)
			{
				return suggestedSize;
			}
			using (Font font = ReadingFont(suggestedSize, active: true))
			{
				using StringFormat sf = TypographicFormat();
				float num = 0f;
				foreach (LyricWord word in line.Words)
				{
					num = Math.Max(num, MeasureWord(g, word.Text, font, sf));
				}
				if (num > availableWidth - 5f && availableWidth > 50f)
				{
					suggestedSize *= (availableWidth - 5f) / num;
				}
			}
			return Math.Max(10.5f, suggestedSize);
		}

		private float FlowLineHeight(Graphics g, LyricLine line, float size, float usableWidth)
		{
			string text = ((line == null) ? "" : (line.Text ?? ""));
			string key = (int)usableWidth + "|" + size.ToString("0.00", CultureInfo.InvariantCulture) + "|" + g.DpiX.ToString("0", CultureInfo.InvariantCulture) + "|" + text;
			if (lineHeightCache.TryGetValue(key, out var value))
			{
				return value;
			}
			using Font font = ReadingFont(size, active: true);
			SizeF sizeF = g.MeasureString((text.Length == 0) ? " " : text, font, (int)Math.Max(100f, usableWidth));
			value = Math.Max(font.Height + 12, sizeF.Height + 18f);
			if (lineHeightCache.Count > 500)
			{
				lineHeightCache.Clear();
			}
			lineHeightCache[key] = value;
			return value;
		}

		private void DrawBeautifulFlow(Graphics g, long position)
		{
			DrawChoreographedFlow(g, position);
		}

		private void DrawFlowNeighbour(Graphics g, LyricLine line, RectangleF area, int relative, float fontSize)
		{
			int alpha = Math.Abs(relative) switch
			{
				3 => highContrast ? 76 : 57, 
				2 => highContrast ? 131 : 100, 
				1 => highContrast ? 208 : 151, 
				_ => 37, 
			};
			bool flag = area.Contains(mousePosition);
			Color color = (flag ? gold : ((relative < 0) ? Color.FromArgb(alpha, purplePast) : Color.FromArgb(alpha, lavender)));
			using (Font font = ReadingFont(fontSize, active: false))
			{
				using Brush brush = new SolidBrush(color);
				using StringFormat format = FlowFormat();
				g.DrawString((RootView.memoryMode && relative > 0) ? "Next line hidden" : line.Text, font, brush, area, format);
			}
			if (flag)
			{
				using (Pen pen = new Pen(Color.FromArgb(135, purple), 2f))
				{
					g.DrawLine(pen, area.Left, area.Bottom - 3f, area.Right, area.Bottom - 3f);
				}
			}
		}

		private Color SungWordColor(LyricWord word, long position)
		{
			if (position < word.StartMs)
			{
				if (!highContrast)
				{
					return muted;
				}
				return lavender;
			}
			if (position < word.EndMs)
			{
				if (!highContrast)
				{
					return muted;
				}
				return lavender;
			}
			long num = position - word.EndMs;
			if (reduceMotion || num >= 240)
			{
				return purplePast;
			}
			float num2 = LyricTimeline.Clamp01((float)num / 240f);
			return Color.FromArgb((int)((float)(int)gold.R + (float)(purplePast.R - gold.R) * num2), (int)((float)(int)gold.G + (float)(purplePast.G - gold.G) * num2), (int)((float)(int)gold.B + (float)(purplePast.B - gold.B) * num2));
		}

		private void DrawFlowCurrent(Graphics g, LyricLine line, long position, RectangleF area, float size)
		{
			if (string.IsNullOrEmpty(line.Text) && line.Words.Count == 0)
			{
				return;
			}
			if (LyricTimeline.IsSectionHeading(line.Text))
			{
				using (Font font = new Font("Segoe UI Semibold", Math.Max(10f, size * 0.48f)))
				{
					using Brush brush = new SolidBrush(goldDeep);
					using StringFormat format = FlowFormat();
					g.DrawString(line.Text, font, brush, area, format);
					return;
				}
			}
			if (DrawMemoryPrompt(g, line, position, area, size))
			{
				return;
			}
			DrawPulseLineAccent(g, line, position, area, size);
			using Font font2 = ReadingFont(size, active: true);
			using StringFormat stringFormat = TypographicFormat();
			List<LyricWord> words = line.Words;
			bool flag = UseAnimatedWordFlow(line);
			if (!SignatureLayout.HasExactWords(line) && !flag)
			{
				using (Brush brush2 = new SolidBrush(LyricTimeline.IsSinging(line, position) ? gold : muted))
				{
					using StringFormat format2 = FlowFormat();
					g.DrawString(line.Text, font2, brush2, area, format2);
					return;
				}
			}
			List<WordLayout> list = LayoutWords(g, words, font2, stringFormat, area.Width, area.Left, area.Top + 4f);
			if (!alignCenter && list.Count > 0)
			{
				float num = -999999f;
				float num2 = 0f;
				foreach (WordLayout item in list)
				{
					if (Math.Abs(item.Bounds.Y - num) > 2f)
					{
						num = item.Bounds.Y;
						num2 = area.Left + 2f - item.Bounds.X;
					}
					RectangleF bounds = item.Bounds;
					bounds.X += num2;
					item.Bounds = bounds;
				}
			}
			foreach (WordLayout item2 in list)
			{
				LyricWord word = item2.Word;
				RectangleF bounds2 = item2.Bounds;
				if (bounds2.Width <= 1f || bounds2.Height <= 1f)
				{
					continue;
				}
				bool flag2 = (!word.Estimated || flag) && position >= word.StartMs && position < word.EndMs;
				if (flag2 && sovereignDisplay && wordLift && !reduceMotion && word.EndMs > word.StartMs)
				{
					bounds2.Y -= (float)Math.Sin(Math.PI * (double)(position - word.StartMs) / (double)(word.EndMs - word.StartMs)) * Math.Min(3f, size * 0.08f);
				}
				using (Brush brush3 = new SolidBrush(SungWordColor(word, position)))
				{
					g.DrawString(word.Text, font2, brush3, bounds2.X, bounds2.Y, stringFormat);
				}
				if (!flag2)
				{
					continue;
				}
				float val = ((word.EndMs > word.StartMs) ? ((float)(position - word.StartMs) / (float)(word.EndMs - word.StartMs)) : 1f);
				val = Math.Max(0f, Math.Min(1f, val));
				if (enhancedGlow && !reduceMotion)
				{
					using Brush brush4 = new SolidBrush(Color.FromArgb(43, purple));
					g.DrawString(word.Text, font2, brush4, bounds2.X - 1f, bounds2.Y - 1f, stringFormat);
					g.DrawString(word.Text, font2, brush4, bounds2.X + 1f, bounds2.Y + 1f, stringFormat);
				}
				GraphicsState gstate = g.Save();
				try
				{
					g.SetClip(new RectangleF(bounds2.Left - 1f, bounds2.Top - 2f, Math.Max(1f, bounds2.Width * val + 1f), bounds2.Height + 5f));
					using Brush brush5 = new LinearGradientBrush(bounds2, sovereignDisplay ? Color.FromArgb(245, 240, 255) : gold, sovereignDisplay ? purple : Color.FromArgb(255, 245, 208), LinearGradientMode.Horizontal);
					g.DrawString(word.Text, font2, brush5, bounds2.X, bounds2.Y, stringFormat);
				}
				finally
				{
					g.Restore(gstate);
				}
				if (enhancedGlow && !reduceMotion && !sovereignDisplay && val > 0.02f)
				{
					DrawAtomicSpark(g, bounds2.Left + bounds2.Width * val, bounds2.Bottom - 3f, 1.55f);
				}
			}
		}

		private StringFormat FlowFormat()
		{
			StringFormat stringFormat = new StringFormat();
			stringFormat.Alignment = (alignCenter ? StringAlignment.Center : StringAlignment.Near);
			stringFormat.LineAlignment = StringAlignment.Center;
			stringFormat.Trimming = StringTrimming.None;
			return stringFormat;
		}

		private float GetAtomicCardHeight(Graphics g, LyricLine line)
		{
			float size = Math.Max(13.5f, Math.Min(20.5f, (float)base.ClientSize.Width / 27f));
			float num = Math.Max(100f, (float)base.ClientSize.Width - 84f);
			int num2 = 1;
			using Font font = ReadingFont(size, active: true);
			using StringFormat sf = TypographicFormat();
			if (line.Words != null && line.Words.Count > 0)
			{
				float num3 = 0f;
				foreach (LyricWord word in line.Words)
				{
					float num4 = MeasureWord(g, word.Text, font, sf);
					if (num3 > 0f && num3 + num4 > num)
					{
						num2++;
						num3 = 0f;
					}
					num3 += num4;
				}
			}
			else if (!string.IsNullOrEmpty(line.Text))
			{
				num2 = Math.Max(1, (int)Math.Ceiling(g.MeasureString(line.Text, font, (int)num).Height / Math.Max(1f, font.GetHeight(g))));
			}
			float val = 55f + (float)num2 * ((float)font.Height + 9f);
			return Math.Min(Math.Max((base.ClientSize.Width < 420) ? 142f : 126f, val) + (float)ParallelSubtitleHeight(), Math.Max(145f, (float)base.ClientSize.Height - 145f));
		}

		private void DrawLyrics(Graphics g, long position)
		{
			hits.Clear();
			int num = FindActiveLine(position);
			if (num < 0)
			{
				num = 0;
			}
			if (num != lastActiveLine)
			{
				lastActiveLine = num;
				transition = 0f;
			}
			float num2 = 1f - (float)Math.Pow(1f - transition, 3.0);
			float lyricsTop = LyricsTop;
			float num3 = (float)base.ClientSize.Height - LyricsBottom;
			float num4 = lyricsTop + (num3 - lyricsTop) * ((float)readingAnchor / 100f);
			num4 += (1f - num2) * 13f;
			int num5 = ((!soloMode) ? (focusMode ? 1 : (cinematicMode ? 3 : 2)) : 0);
			int num6 = ((!soloMode) ? (focusMode ? 1 : (cinematicMode ? 3 : 2)) : 0);
			float atomicCardHeight = GetAtomicCardHeight(g, document.Lines[num]);
			RectangleF rectangleF = new RectangleF(18f, num4 - atomicCardHeight / 2f, Math.Max(1, base.ClientSize.Width - 36), atomicCardHeight);
			float num7 = rectangleF.Top - 47f;
			int num8 = num - 1;
			int num9 = 1;
			while (num8 >= 0 && num9 <= num5)
			{
				RectangleF rectangleF2 = new RectangleF(18f, num7 - 34f * (float)(num9 - 1), Math.Max(1, base.ClientSize.Width - 36), 35f);
				hits.Add(new LineHit(rectangleF2, document.Lines[num8].StartMs));
				DrawOtherLine(g, document.Lines[num8], -num9, rectangleF2);
				num8--;
				num9++;
			}
			hits.Add(new LineHit(rectangleF, document.Lines[num].StartMs));
			DrawCurrentLine(g, document.Lines[num], position, rectangleF);
			DrawParallelSubtitles(g, num, rectangleF);
			float num10 = rectangleF.Bottom + 20f;
			int num11 = num + 1;
			int num12 = 1;
			while (num11 < document.Lines.Count && num12 <= num6)
			{
				RectangleF rectangleF3 = new RectangleF(18f, num10 + 35f * (float)(num12 - 1), Math.Max(1, base.ClientSize.Width - 36), 35f);
				hits.Add(new LineHit(rectangleF3, document.Lines[num11].StartMs));
				DrawOtherLine(g, document.Lines[num11], num12, rectangleF3);
				num11++;
				num12++;
			}
			DrawFooter(g, position, num);
		}

		private void DrawCurrentLine(Graphics g, LyricLine line, long position, RectangleF region)
		{
			double a = (double)position / 215.0;
			int num = (reduceMotion ? 18 : ((int)(18.0 + (Math.Sin(a) + 1.0) * 10.0)));
			using (GraphicsPath path = RoundedRect(region, 15f))
			{
				using LinearGradientBrush brush = new LinearGradientBrush(region, Color.FromArgb(215, panelBright), Color.FromArgb(178, panel), LinearGradientMode.Vertical);
				using Pen pen = new Pen(Color.FromArgb(80 + num, purpleDeep), 1.2f);
				g.FillPath(brush, path);
				g.DrawPath(pen, path);
			}
			using (LinearGradientBrush brush2 = new LinearGradientBrush(new RectangleF(region.X + 25f, region.Y + 1f, Math.Max(1f, region.Width - 50f), 2f), Color.FromArgb(0, gold), goldDeep, LinearGradientMode.Horizontal))
			{
				g.FillRectangle(brush2, region.X + 25f, region.Y + 1f, Math.Max(1f, region.Width - 50f), 1.5f);
			}
			using (Font font = new Font("Segoe UI Semibold", 7f))
			{
				using Brush brush3 = new SolidBrush(goldDeep);
				string text = (LyricTimeline.IsSinging(line, position) ? "NOW SINGING" : ((position < LyricTimeline.VocalStart(line)) ? "UP NEXT" : "LYRICS"));
				string s = text + (SignatureLayout.HasExactWords(line) ? "  •  WORD TIMING" : (UseAnimatedWordFlow(line) ? "  •  WORD FLOW · ESTIMATED" : "  •  LINE TIMING"));
				g.DrawString(s, font, brush3, region.X + 15f, region.Y + 10f);
			}
			if (LyricTimeline.IsSectionHeading(line.Text))
			{
				using (Font font2 = new Font("Segoe UI Semibold", 11.5f))
				{
					using Brush brush4 = new SolidBrush(goldDeep);
					using StringFormat format = CenterFormat();
					g.DrawString(line.Text, font2, brush4, new RectangleF(region.X + 16f, region.Y + 42f, region.Width - 32f, 44f), format);
					return;
				}
			}
			float size = Math.Max(13.5f, Math.Min(20.5f, (float)base.ClientSize.Width / 27f));
			using Font font3 = ReadingFont(size, active: true);
			using StringFormat stringFormat = TypographicFormat();
			List<LyricWord> words = line.Words;
			bool flag = UseAnimatedWordFlow(line);
			if (!SignatureLayout.HasExactWords(line) && !flag)
			{
				using Brush brush5 = new SolidBrush(LyricTimeline.IsSinging(line, position) ? gold : muted);
				using StringFormat format2 = CenterFormat();
				g.DrawString(layoutRectangle: new RectangleF(region.X + 20f, region.Y + 29f, region.Width - 40f, region.Height - 54f), s: line.Text, font: font3, brush: brush5, format: format2);
			}
			else
			{
				List<WordLayout> list = LayoutWords(g, words, font3, stringFormat, Math.Max(120f, region.Width - 48f), region.X + 24f, region.Y + 34f);
				foreach (WordLayout item in list)
				{
					LyricWord word = item.Word;
					RectangleF bounds = item.Bounds;
					bool flag2 = (!word.Estimated || flag) && position >= word.StartMs && position < word.EndMs;
					Color color = SungWordColor(word, position);
					using (Brush brush6 = new SolidBrush(color))
					{
						g.DrawString(word.Text, font3, brush6, bounds.X, bounds.Y, stringFormat);
					}
					if (!flag2)
					{
						continue;
					}
					for (int num2 = ((enhancedGlow && !reduceMotion) ? 4 : 0); num2 >= 1; num2--)
					{
						int alpha = 7 + (6 - num2) * 5;
						using Brush brush7 = new SolidBrush(Color.FromArgb(alpha, purple));
						g.DrawString(word.Text, font3, brush7, bounds.X - (float)num2 * 0.25f, bounds.Y, stringFormat);
					}
					float num3 = 0f;
					if (word.EndMs > word.StartMs)
					{
						num3 = (float)(position - word.StartMs) / (float)(word.EndMs - word.StartMs);
						num3 = Math.Max(0f, Math.Min(1f, num3));
					}
					GraphicsState gstate = g.Save();
					RectangleF clip = new RectangleF(bounds.X - 1f, bounds.Y - 3f, Math.Max(1f, bounds.Width * num3 + 2f), bounds.Height + 9f);
					g.SetClip(clip);
					using (LinearGradientBrush brush8 = new LinearGradientBrush(bounds, gold, Color.FromArgb(255, 246, 219), LinearGradientMode.Horizontal))
					{
						g.DrawString(word.Text, font3, brush8, bounds.X, bounds.Y, stringFormat);
					}
					g.Restore(gstate);
					float num4 = bounds.X + bounds.Width * num3;
					float num5 = bounds.Bottom + 2f;
					if (enhancedGlow && !reduceMotion)
					{
						DrawAtomicSpark(g, num4, num5, 2.4f + (float)Math.Sin((double)position / 85.0) * 0.5f);
					}
					using Pen pen2 = new Pen(gold, 1.8f);
					pen2.StartCap = LineCap.Round;
					pen2.EndCap = LineCap.Round;
					g.DrawLine(pen2, bounds.X, bounds.Bottom + 1f, bounds.X + bounds.Width * num3, bounds.Bottom + 1f);
				}
			}
			if (!showLineProgress)
			{
				return;
			}
			long num6 = Math.Max(1L, line.EndMs - line.StartMs);
			float val = (float)(position - line.StartMs) / (float)num6;
			val = Math.Max(0f, Math.Min(1f, val));
			float num7 = Math.Min(Math.Max(150f, region.Width * 0.62f), 430f);
			float num8 = region.X + (region.Width - num7) / 2f;
			float num9 = region.Bottom - 15f;
			using (GraphicsPath path2 = RoundedRect(new RectangleF(num8, num9, num7, 3.5f), 2f))
			{
				using Brush brush9 = new SolidBrush(divider);
				g.FillPath(brush9, path2);
			}
			if (!(val > 0f))
			{
				return;
			}
			RectangleF rect = new RectangleF(num8, num9, Math.Max(2f, num7 * val), 3.5f);
			using GraphicsPath path3 = RoundedRect(rect, 2f);
			using LinearGradientBrush brush10 = new LinearGradientBrush(rect, purple, gold, LinearGradientMode.Horizontal);
			g.FillPath(brush10, path3);
		}

		private List<WordLayout> LayoutWords(Graphics g, List<LyricWord> words, Font font, StringFormat sf, float maxWidth, float left, float top)
		{
			List<WordLayout> list = new List<WordLayout>();
			List<List<WordLayout>> list2 = new List<List<WordLayout>>();
			List<WordLayout> list3 = new List<WordLayout>();
			float num = 0f;
			foreach (LyricWord word in words)
			{
				float num2 = MeasureWord(g, word.Text, font, sf);
				float num3 = font.Height + 5;
				if (list3.Count > 0 && num + num2 > maxWidth)
				{
					list2.Add(list3);
					list3 = new List<WordLayout>();
					num = 0f;
				}
				WordLayout wordLayout = new WordLayout();
				wordLayout.Word = word;
				wordLayout.Bounds = new RectangleF(0f, 0f, num2, num3);
				list3.Add(wordLayout);
				num += num2;
			}
			if (list3.Count > 0)
			{
				list2.Add(list3);
			}
			float num4 = (float)font.Height + 9f;
			float num5 = top;
			foreach (List<WordLayout> item in list2)
			{
				float num6 = 0f;
				foreach (WordLayout item2 in item)
				{
					num6 += item2.Bounds.Width;
				}
				float num7 = left + (maxWidth - num6) / 2f;
				foreach (WordLayout item3 in item)
				{
					item3.Bounds = new RectangleF(num7, num5, item3.Bounds.Width, item3.Bounds.Height);
					list.Add(item3);
					num7 += item3.Bounds.Width;
				}
				num5 += num4;
			}
			return list;
		}

		private void DrawOtherLine(Graphics g, LyricLine line, int relative, RectangleF region)
		{
			int num = Math.Abs(relative);
			bool flag = relative < 0;
			int alpha = num switch
			{
				2 => 108, 
				1 => 170, 
				_ => 62, 
			};
			Color color = (flag ? Color.FromArgb(alpha, purplePast) : Color.FromArgb(alpha, lavender));
			bool flag2 = region.Contains(mousePosition);
			if (flag2)
			{
				RectangleF rect = new RectangleF(region.X + 8f, region.Y + 2f, region.Width - 16f, region.Height - 4f);
				using (GraphicsPath path = RoundedRect(rect, 8f))
				{
					using Brush brush = new SolidBrush(Color.FromArgb(35, purpleDeep));
					g.FillPath(brush, path);
				}
				color = gold;
			}
			using (Font font = ReadingFont((num <= 1) ? 10.4f : 9.4f, active: false))
			{
				using Brush brush2 = new SolidBrush(color);
				using StringFormat format = CenterFormat();
				g.DrawString(line.Text, font, brush2, region, format);
			}
			if (!flag2)
			{
				return;
			}
			using Font font2 = new Font("Segoe UI Symbol", 7f);
			using Brush brush3 = new SolidBrush(goldDeep);
			g.DrawString("▶", font2, brush3, region.X + 12f, region.Y + 10f);
		}

		private void DrawFooter(Graphics g, long position, int activeIndex)
		{
			if (UseStudioChrome)
			{
				return;
			}
			bool flag = activeIndex >= 0 && activeIndex < document.Lines.Count && document.Lines[activeIndex].Words.Count > 0 && document.Lines[activeIndex].Words.All((LyricWord w) => !w.Estimated);
			bool flag2 = activeIndex >= 0 && activeIndex < document.Lines.Count && document.Lines[activeIndex].Words.Any((LyricWord w) => !w.Estimated);
			string text = (flag ? "EXACT WORD SYNC" : (flag2 ? "MIXED WORD TIMING" : ((activeIndex >= 0 && activeIndex < document.Lines.Count && UseAnimatedWordFlow(document.Lines[activeIndex])) ? "WORD FLOW · ESTIMATED" : (document.IsSynced ? "LINE SYNC" : "STATIC LYRICS"))));
			string s = FormatTime(Math.Max(0L, position - lyricOffsetMs));
			string text2 = ((lyricOffsetMs == 0) ? "" : ("  " + ((lyricOffsetMs > 0) ? "+" : "") + lyricOffsetMs + "ms"));
			using Font font = new Font("Segoe UI", 7.4f);
			using Brush brush = new SolidBrush(flag ? gold : purple);
			using Brush brush2 = new SolidBrush(muted);
			float num = base.ClientSize.Height - 23;
			float num2 = g.MeasureString(s, font).Width;
			float num3 = (float)base.ClientSize.Width - num2 - 32f;
			if (num3 > 115f)
			{
				string text3 = "✦  " + text;
				if (num3 > 320f)
				{
					text3 += text2;
				}
				using StringFormat stringFormat = new StringFormat();
				stringFormat.Trimming = StringTrimming.EllipsisCharacter;
				stringFormat.FormatFlags = StringFormatFlags.NoWrap;
				g.DrawString(text3, font, brush, new RectangleF(11f, num, Math.Max(1f, num3 - 8f), 17f), stringFormat);
			}
			g.DrawString(s, font, brush2, Math.Max(10f, (float)base.ClientSize.Width - num2 - 12f), num);
		}

		private void DrawAtomicSpark(Graphics g, float x, float y, float radius)
		{
			using (Brush brush = new SolidBrush(Color.FromArgb(45, purple)))
			{
				g.FillEllipse(brush, x - radius * 2f, y - radius * 2f, radius * 4f, radius * 4f);
			}
			using Brush brush2 = new SolidBrush(gold);
			g.FillEllipse(brush2, x - radius, y - radius, radius * 2f, radius * 2f);
		}

		private int FindActiveLine(long position)
		{
			return LyricTimeline.ActiveLine(document, position);
		}

		private void OnLyricsMouseMove(object sender, MouseEventArgs e)
		{
			if (controlStopped)
			{
				return;
			}
			RevealFullscreenControls();
			mousePosition = e.Location;
			bool flag = ((!UseRequiemMini) ? StudioHover(e.Location) : ((miniLinePosition >= 0 && miniLineBounds.Contains(e.Location)) || (miniNextPosition >= 0 && miniNextBounds.Contains(e.Location))));
			foreach (LineHit hit in hits)
			{
				if (hit.Bounds.Contains(e.Location))
				{
					flag = true;
					break;
				}
			}
			flag = flag || FlowBrowseHover(e.Location) || (UseSongMap && mapBounds.Contains(e.Location)) || (RootView.memoryMode && !RootView.memoryRevealed && memoryBounds.Contains(e.Location));
			Cursor = (flag ? Cursors.Hand : Cursors.Default);
			Invalidate();
		}

		private void OnLyricsMouseClick(object sender, MouseEventArgs e)
		{
			if (controlStopped)
			{
				return;
			}
			if (FullscreenChromeHidden)
			{
				RevealFullscreenControls();
				return;
			}
			RevealFullscreenControls();
			if (e.Button == MouseButtons.Left)
			{
				Focus();
				if (seekDragging || HandleFlowBrowseClick(e) || HandleSignatureResume(e) || HandleSignatureChromeClick(e) || HandleSovereignClick(e) || HandleRequiemMiniClick(e) || HandleStudioClick(e) || (float)e.Y < LyricsTop || (float)e.Y > (float)base.ClientSize.Height - LyricsBottom)
				{
					return;
				}
				foreach (LineHit hit in hits)
				{
					if (hit.Bounds.Contains(e.Location))
					{
						if (UseSignatureView)
						{
							SignatureResumeFollow();
						}
						SeekAudio(RequiemTools.AudioTime(hit.StartMs, lyricOffsetMs, AudioDuration()));
						return;
					}
				}
			}
			if (e.Button != MouseButtons.Right)
			{
				return;
			}
			ContextMenuStrip menu = CreateOwnedContextMenu();
			AddSovereignMenuItems(menu);
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("Word underline");
			toolStripMenuItem.Checked = RootView.wordUnderline;
			ToolStripMenuItem toolStripMenuItem2 = toolStripMenuItem;
			toolStripMenuItem2.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					RootView.wordUnderline = !RootView.wordUnderline;
					RootView.SignatureOptionsChanged();
				});
			};
			menu.Items.Add(toolStripMenuItem2);
			ToolStripMenuItem toolStripMenuItem3 = new ToolStripMenuItem("Lyric timeline (Ctrl+J)");
			toolStripMenuItem3.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					RootView.OpenTimeline(momentsOnly: false);
				});
			};
			menu.Items.Add(toolStripMenuItem3);
			ToolStripMenuItem toolStripMenuItem4 = new ToolStripMenuItem("A/B practice (Ctrl+P)");
			toolStripMenuItem4.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					RootView.OpenPractice();
				});
			};
			menu.Items.Add(toolStripMenuItem4);
			ToolStripMenuItem toolStripMenuItem5 = new ToolStripMenuItem("Appearance studio and presets");
			toolStripMenuItem5.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					if (RootView.UseSignatureView)
					{
						RootView.OpenSignatureStudio();
					}
					else
					{
						RootView.OpenAppearance();
					}
				});
			};
			menu.Items.Add(toolStripMenuItem5);
            
			ToolStripMenuItem toolStripMenuItem6 = new ToolStripMenuItem("Floating overlay designer");
			toolStripMenuItem6.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					RootView.OpenOverlayDesigner();
				});
			};
			menu.Items.Add(toolStripMenuItem6);
			ToolStripMenuItem toolStripMenuItem7 = new ToolStripMenuItem("Saved moments (Ctrl+Shift+B)");
			toolStripMenuItem7.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					RootView.OpenTimeline(momentsOnly: true);
				});
			};
			menu.Items.Add(toolStripMenuItem7);
			menu.Items.Add(new ToolStripSeparator());
			ToolStripMenuItem toolStripMenuItem8 = new ToolStripMenuItem("Find lyrics in this song (Ctrl+F)");
			toolStripMenuItem8.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					OpenLyricSearch();
				});
			};
			menu.Items.Add(toolStripMenuItem8);
			ToolStripMenuItem toolStripMenuItem9 = new ToolStripMenuItem("Requiem V10 header & playback controls");
			toolStripMenuItem9.Checked = studioChrome;
			toolStripMenuItem9.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					studioChrome = !studioChrome;
					BroadcastOptions();
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem9);
			menu.Items.Add(new ToolStripSeparator());
			ToolStripMenuItem toolStripMenuItem10 = new ToolStripMenuItem("Beautiful Flow (large scrolling lyrics)");
			toolStripMenuItem10.Checked = lyricsFlow;
			toolStripMenuItem10.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					lyricsFlow = true;
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem10);
			ToolStripMenuItem toolStripMenuItem11 = new ToolStripMenuItem("Atomic Card (classic V3 look)");
			toolStripMenuItem11.Checked = !lyricsFlow;
			toolStripMenuItem11.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					lyricsFlow = false;
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem11);
			ToolStripMenuItem toolStripMenuItem12 = new ToolStripMenuItem("Center-align lyrics");
			toolStripMenuItem12.Checked = alignCenter;
			toolStripMenuItem12.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					alignCenter = !alignCenter;
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem12);
			ToolStripMenuItem toolStripMenuItem13 = new ToolStripMenuItem("Lyrics timing  (" + ((lyricOffsetMs > 0) ? "+" : "") + lyricOffsetMs + " ms)");
			ToolStripMenuItem toolStripMenuItem14 = new ToolStripMenuItem("Lyrics are late → advance 100 ms   [");
			toolStripMenuItem14.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					AdjustLyricOffset(100);
				});
			};
			toolStripMenuItem13.DropDownItems.Add(toolStripMenuItem14);
			ToolStripMenuItem toolStripMenuItem15 = new ToolStripMenuItem("Lyrics are early → delay 100 ms   ]");
			toolStripMenuItem15.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					AdjustLyricOffset(-100);
				});
			};
			toolStripMenuItem13.DropDownItems.Add(toolStripMenuItem15);
			ToolStripMenuItem toolStripMenuItem16 = new ToolStripMenuItem("Fine tune: advance 50 ms");
			toolStripMenuItem16.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					AdjustLyricOffset(50);
				});
			};
			toolStripMenuItem13.DropDownItems.Add(toolStripMenuItem16);
			ToolStripMenuItem toolStripMenuItem17 = new ToolStripMenuItem("Fine tune: delay 50 ms");
			toolStripMenuItem17.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					AdjustLyricOffset(-50);
				});
			};
			toolStripMenuItem13.DropDownItems.Add(toolStripMenuItem17);
			toolStripMenuItem13.DropDownItems.Add(new ToolStripSeparator());
			ToolStripMenuItem toolStripMenuItem18 = new ToolStripMenuItem("Reset timing to 0 ms");
			toolStripMenuItem18.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					CancelTimingPreview();
					AdjustLyricOffset(-lyricOffsetMs);
				});
			};
			toolStripMenuItem13.DropDownItems.Add(toolStripMenuItem18);
			menu.Items.Add(toolStripMenuItem13);
			ToolStripMenuItem toolStripMenuItem19 = new ToolStripMenuItem("Focus mode (less surrounding text)");
			toolStripMenuItem19.Checked = focusMode;
			toolStripMenuItem19.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					focusMode = !focusMode;
					if (immersiveControl != null && !immersiveControl.IsDisposed)
					{
						immersiveControl.focusMode = focusMode;
					}
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem19);
			ToolStripMenuItem toolStripMenuItem20 = new ToolStripMenuItem("Solo lyrics (only current phrase)");
			toolStripMenuItem20.Checked = soloMode;
			toolStripMenuItem20.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					soloMode = !soloMode;
					if (immersiveControl != null && !immersiveControl.IsDisposed)
					{
						immersiveControl.soloMode = soloMode;
					}
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem20);
			ToolStripMenuItem toolStripMenuItem21 = new ToolStripMenuItem("High-contrast lyrics on dark backgrounds");
			toolStripMenuItem21.Checked = highContrast;
			toolStripMenuItem21.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					highContrast = !highContrast;
					if (immersiveControl != null && !immersiveControl.IsDisposed)
					{
						immersiveControl.highContrast = highContrast;
					}
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem21);
			ToolStripMenuItem toolStripMenuItem22 = new ToolStripMenuItem("Reduce motion (no lyric slide / animated spark)");
			toolStripMenuItem22.Checked = reduceMotion;
			toolStripMenuItem22.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					reduceMotion = !reduceMotion;
					if (immersiveControl != null && !immersiveControl.IsDisposed)
					{
						immersiveControl.reduceMotion = reduceMotion;
					}
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem22);
			ToolStripMenuItem toolStripMenuItem23 = new ToolStripMenuItem("Enhanced Atomic gold word glow");
			toolStripMenuItem23.Checked = enhancedGlow;
			toolStripMenuItem23.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					enhancedGlow = !enhancedGlow;
					if (immersiveControl != null && !immersiveControl.IsDisposed)
					{
						immersiveControl.enhancedGlow = enhancedGlow;
					}
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem23);
			ToolStripMenuItem toolStripMenuItem24 = new ToolStripMenuItem("Show instrumental-break interludes");
			toolStripMenuItem24.Checked = showInstrumental;
			toolStripMenuItem24.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					showInstrumental = !showInstrumental;
					if (immersiveControl != null && !immersiveControl.IsDisposed)
					{
						immersiveControl.showInstrumental = showInstrumental;
					}
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem24);
			ToolStripMenuItem toolStripMenuItem25 = new ToolStripMenuItem("Full-screen display (saved)");
			ToolStripMenuItem toolStripMenuItem26 = new ToolStripMenuItem("Secondary monitor (recommended)");
			toolStripMenuItem26.Checked = preferredMonitor == "__SECONDARY__";
			toolStripMenuItem26.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					preferredMonitor = "__SECONDARY__";
					SavePreferences();
					ReopenImmersiveIfOpen();
				});
			};
			toolStripMenuItem25.DropDownItems.Add(toolStripMenuItem26);
			ToolStripMenuItem toolStripMenuItem27 = new ToolStripMenuItem("Follow MusicBee window");
			toolStripMenuItem27.Checked = preferredMonitor == "__FOLLOW__";
			toolStripMenuItem27.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					preferredMonitor = "__FOLLOW__";
					SavePreferences();
					ReopenImmersiveIfOpen();
				});
			};
			toolStripMenuItem25.DropDownItems.Add(toolStripMenuItem27);
			int num = 0;
			Screen[] allScreens = Screen.AllScreens;
			foreach (Screen screen in allScreens)
			{
				num++;
				string device = screen.DeviceName;
				ToolStripMenuItem toolStripMenuItem28 = new ToolStripMenuItem("Monitor " + num + (screen.Primary ? " (primary)" : "") + " — " + screen.Bounds.Width + "x" + screen.Bounds.Height);
				toolStripMenuItem28.Checked = preferredMonitor == device;
				toolStripMenuItem28.Click += delegate
				{
					RunMenuAction(menu, delegate
					{
						preferredMonitor = device;
						SavePreferences();
						ReopenImmersiveIfOpen();
					});
				};
				toolStripMenuItem25.DropDownItems.Add(toolStripMenuItem28);
			}
			menu.Items.Add(toolStripMenuItem25);
			ToolStripMenuItem toolStripMenuItem29 = new ToolStripMenuItem("Full-screen: album art on left / lyrics on right");
			toolStripMenuItem29.Checked = showFullscreenArtwork;
			toolStripMenuItem29.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					showFullscreenArtwork = !showFullscreenArtwork;
					SavePreferences();
					ReopenImmersiveIfOpen();
				});
			};
			menu.Items.Add(toolStripMenuItem29);
			ToolStripMenuItem toolStripMenuItem30 = new ToolStripMenuItem("Color themes");
			string[] array = new string[6] { "Shadow Garden", "Deep Black", "Atomic Purple", "Minimal", "Moonlight", "White on Black" };
			foreach (string text in array)
			{
				string choiceName = text;
				ToolStripMenuItem toolStripMenuItem31 = new ToolStripMenuItem(text);
				toolStripMenuItem31.Checked = themePreset == text;
				toolStripMenuItem31.Click += delegate
				{
					RunMenuAction(menu, delegate
					{
						SetTheme(choiceName, persist: true);
					});
				};
				toolStripMenuItem30.DropDownItems.Add(toolStripMenuItem31);
			}
			menu.Items.Add(toolStripMenuItem30);
			ToolStripMenuItem toolStripMenuItem32 = new ToolStripMenuItem("Dynamic album-art background (dim + blurred)");
			toolStripMenuItem32.Checked = dynamicAlbumBackground;
			toolStripMenuItem32.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					dynamicAlbumBackground = !dynamicAlbumBackground;
					ApplyAlbumBackground();
					SavePreferences();
				});
			};
			menu.Items.Add(toolStripMenuItem32);
			ToolStripMenuItem toolStripMenuItem33 = new ToolStripMenuItem("Atomic sigil responds to word progress");
			toolStripMenuItem33.Checked = atomicEffects;
			toolStripMenuItem33.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					atomicEffects = !atomicEffects;
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem33);
			ToolStripMenuItem toolStripMenuItem34 = new ToolStripMenuItem("Save lyric calibration separately for each song");
			toolStripMenuItem34.Checked = perSongTiming;
			toolStripMenuItem34.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					KaraokeLyricsControl rootView = RootView;
					rootView.CancelTimingPreview();
					rootView.perSongTiming = !rootView.perSongTiming;
					if (rootView.perSongTiming)
					{
						rootView.lyricOffsetMs = rootView.LoadTrackOffset(rootView.trackIdentity);
					}
					rootView.BroadcastOptions();
					rootView.SavePreferences();
					rootView.RefreshGardenViews();
				});
			};
			menu.Items.Add(toolStripMenuItem34);
			ToolStripMenuItem toolStripMenuItem35 = new ToolStripMenuItem("Anime subtitle sidecars (.romaji/.translation LRC)");
			ToolStripMenuItem toolStripMenuItem36 = new ToolStripMenuItem("Show romaji subtitles");
			toolStripMenuItem36.Checked = showRomaji;
			toolStripMenuItem36.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					showRomaji = !showRomaji;
					if (immersiveControl != null && !immersiveControl.IsDisposed)
					{
						immersiveControl.showRomaji = showRomaji;
					}
					if (miniControl != null && !miniControl.IsDisposed)
					{
						miniControl.showRomaji = showRomaji;
					}
					SavePreferences();
					Invalidate();
				});
			};
			toolStripMenuItem35.DropDownItems.Add(toolStripMenuItem36);
			ToolStripMenuItem toolStripMenuItem37 = new ToolStripMenuItem("Show translation subtitles");
			toolStripMenuItem37.Checked = showTranslation;
			toolStripMenuItem37.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					showTranslation = !showTranslation;
					if (immersiveControl != null && !immersiveControl.IsDisposed)
					{
						immersiveControl.showTranslation = showTranslation;
					}
					if (miniControl != null && !miniControl.IsDisposed)
					{
						miniControl.showTranslation = showTranslation;
					}
					SavePreferences();
					Invalidate();
				});
			};
			toolStripMenuItem35.DropDownItems.Add(toolStripMenuItem37);
			menu.Items.Add(toolStripMenuItem35);
			ToolStripMenuItem toolStripMenuItem38 = new ToolStripMenuItem((miniWindow == null || miniWindow.IsDisposed) ? "Open floating mini lyrics" : "Close floating mini lyrics");
			toolStripMenuItem38.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					if (parentPanel != null)
					{
						parentPanel.ToggleMiniLyrics();
					}
					else
					{
						ToggleMiniLyrics();
					}
				});
			};
			menu.Items.Add(toolStripMenuItem38);
			ToolStripMenuItem toolStripMenuItem39 = new ToolStripMenuItem("Audio-reactive Atomic sigil (default speaker output)");
			toolStripMenuItem39.Checked = audioReactive;
			toolStripMenuItem39.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					audioReactive = !audioReactive;
					if (!audioReactive && audioMeter != null)
					{
						audioMeter.Dispose();
						audioMeter = null;
						audioPeak = 0f;
					}
					if (immersiveControl != null && !immersiveControl.IsDisposed)
					{
						immersiveControl.audioReactive = audioReactive;
					}
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem39);
			ToolStripMenuItem toolStripMenuItem40 = new ToolStripMenuItem("Immersive: auto-hide playback/lyrics toolbar");
			toolStripMenuItem40.Checked = immersiveToolbar;
			toolStripMenuItem40.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					immersiveToolbar = !immersiveToolbar;
					SavePreferences();
					ReopenImmersiveIfOpen();
				});
			};
			menu.Items.Add(toolStripMenuItem40);
			ToolStripMenuItem toolStripMenuItem41 = new ToolStripMenuItem("Edit current lyrics and word timestamps...");
			toolStripMenuItem41.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					OpenLyricsWorkshop();
				});
			};
			menu.Items.Add(toolStripMenuItem41);
			ToolStripMenuItem toolStripMenuItem42 = new ToolStripMenuItem("Browse and choose synchronized lyric source...");
			toolStripMenuItem42.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					if (this.SourcePickerRequested != null)
					{
						this.SourcePickerRequested(this, EventArgs.Empty);
					}
				});
			};
			menu.Items.Add(toolStripMenuItem42);
			ToolStripMenuItem toolStripMenuItem43 = new ToolStripMenuItem((immersiveWindow == null) ? "Open immersive full-screen (Esc to close)" : "Exit immersive full-screen");
			toolStripMenuItem43.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					if (immersiveWindow != null && !immersiveWindow.IsDisposed)
					{
						immersiveWindow.Close();
					}
					else
					{
						OpenImmersiveWindow();
					}
				});
			};
			menu.Items.Add(toolStripMenuItem43);
			menu.Items.Add(new ToolStripSeparator());
			ToolStripMenuItem toolStripMenuItem44 = new ToolStripMenuItem("Lyrics size");
			int[] array2 = new int[7] { 85, 100, 115, 130, 150, 175, 200 };
			foreach (int num3 in array2)
			{
				int desired = num3;
				ToolStripMenuItem toolStripMenuItem45 = new ToolStripMenuItem(num3 + "%");
				toolStripMenuItem45.Checked = Math.Abs(lyricScale * 100f - (float)num3) < 1f;
				toolStripMenuItem45.Click += delegate
				{
					RunMenuAction(menu, delegate
					{
						lyricScale = (float)desired / 100f;
						SavePreferences();
						Invalidate();
					});
				};
				toolStripMenuItem44.DropDownItems.Add(toolStripMenuItem45);
			}
			menu.Items.Add(toolStripMenuItem44);
			ToolStripMenuItem toolStripMenuItem46 = new ToolStripMenuItem("Animation speed / PC performance");
			array2 = new int[3] { 20, 30, 60 };
			foreach (int num4 in array2)
			{
				int desired2 = num4;
				ToolStripMenuItem toolStripMenuItem47 = new ToolStripMenuItem(num4 switch
				{
					30 => "30 FPS - Balanced (recommended)", 
					20 => "20 FPS - Power saving", 
					_ => "60 FPS - Extra smooth", 
				});
				toolStripMenuItem47.Checked = frameRate == num4;
				toolStripMenuItem47.Click += delegate
				{
					RunMenuAction(menu, delegate
					{
						frameRate = desired2;
						if (timer != null)
						{
							timer.Interval = 1000 / frameRate;
						}
						SavePreferences();
					});
				};
				toolStripMenuItem46.DropDownItems.Add(toolStripMenuItem47);
			}
			menu.Items.Add(toolStripMenuItem46);
			ToolStripMenuItem toolStripMenuItem48 = new ToolStripMenuItem("Choose blurred background image...");
			toolStripMenuItem48.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					using OpenFileDialog openFileDialog = new OpenFileDialog();
					openFileDialog.Title = "Shadow Garden - Choose background";
					openFileDialog.Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp;*.webp|All files|*.*";
					if (openFileDialog.ShowDialog() == DialogResult.OK)
					{
						SetBackgroundImage(openFileDialog.FileName);
						SavePreferences();
					}
				});
			};
			menu.Items.Add(toolStripMenuItem48);
			ToolStripMenuItem toolStripMenuItem49 = new ToolStripMenuItem("Show selected background image");
			toolStripMenuItem49.Checked = backgroundEnabled && backdrop != null;
			toolStripMenuItem49.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					backgroundEnabled = !backgroundEnabled;
					if (backgroundEnabled && backdrop == null)
					{
						SetBackgroundImage(backgroundPath);
					}
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem49);
			menu.Items.Add(new ToolStripSeparator());
			ToolStripMenuItem toolStripMenuItem50 = new ToolStripMenuItem("Reload lyrics");
			toolStripMenuItem50.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					if (this.RequestReload != null)
					{
						this.RequestReload(this, EventArgs.Empty);
					}
				});
			};
			menu.Items.Add(toolStripMenuItem50);
			ToolStripMenuItem toolStripMenuItem51 = new ToolStripMenuItem("Force LRCLIB word-sync refresh");
			toolStripMenuItem51.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					if (this.RequestOnlineRefresh != null)
					{
						this.RequestOnlineRefresh(this, EventArgs.Empty);
					}
				});
			};
			menu.Items.Add(toolStripMenuItem51);
			menu.Items.Add(new ToolStripSeparator());
			ToolStripMenuItem toolStripMenuItem52 = new ToolStripMenuItem("Cinematic header");
			toolStripMenuItem52.Checked = cinematicMode;
			toolStripMenuItem52.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					cinematicMode = !cinematicMode;
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem52);
			ToolStripMenuItem toolStripMenuItem53 = new ToolStripMenuItem("Shadow Garden sigil");
			toolStripMenuItem53.Checked = showSigil;
			toolStripMenuItem53.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					showSigil = !showSigil;
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem53);
			ToolStripMenuItem toolStripMenuItem54 = new ToolStripMenuItem("Active-line progress");
			toolStripMenuItem54.Checked = showLineProgress;
			toolStripMenuItem54.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					showLineProgress = !showLineProgress;
					SavePreferences();
					Invalidate();
				});
			};
			menu.Items.Add(toolStripMenuItem54);
			menu.Items.Add(new ToolStripSeparator());
			ToolStripMenuItem toolStripMenuItem55 = new ToolStripMenuItem((document != null && document.HasTrueWordTiming) ? "Timing: EXACT WORD SYNC" : "Timing: LINE SYNC");
			toolStripMenuItem55.Enabled = false;
			menu.Items.Add(toolStripMenuItem55);
			menu.Items.Add(new ToolStripSeparator());
			ToolStripMenuItem toolStripMenuItem56 = new ToolStripMenuItem("V8.1 FINAL CUT — settings & 40+ tools...");
			toolStripMenuItem56.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					ShowSettingsHub();
				});
			};
			menu.Items.Insert(0, toolStripMenuItem56);
			ToolStripMenuItem toolStripMenuItem57 = new ToolStripMenuItem("V8.1 floating overlay controls (recover/unlock here)");
			ToolStripMenuItem toolStripMenuItem58 = new ToolStripMenuItem("Always on top");
			toolStripMenuItem58.Checked = floatingTopmost;
			toolStripMenuItem58.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					ToggleMiniOption("topmost");
				});
			};
			toolStripMenuItem57.DropDownItems.Add(toolStripMenuItem58);
			ToolStripMenuItem toolStripMenuItem59 = new ToolStripMenuItem("Click-through (turn OFF here to unlock)");
			toolStripMenuItem59.Checked = miniClickThrough;
			toolStripMenuItem59.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					ToggleMiniOption("clickThrough");
				});
			};
			toolStripMenuItem57.DropDownItems.Add(toolStripMenuItem59);
			ToolStripMenuItem toolStripMenuItem60 = new ToolStripMenuItem("Lock placement");
			toolStripMenuItem60.Checked = miniLocked;
			toolStripMenuItem60.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					ToggleMiniOption("locked");
				});
			};
			toolStripMenuItem57.DropDownItems.Add(toolStripMenuItem60);
			ToolStripMenuItem toolStripMenuItem61 = new ToolStripMenuItem("Overlay opacity");
			array2 = new int[4] { 100, 95, 85, 70 };
			foreach (int num5 in array2)
			{
				int chosen = num5;
				ToolStripMenuItem toolStripMenuItem62 = new ToolStripMenuItem(num5 + "%");
				toolStripMenuItem62.Checked = miniOpacity == chosen;
				toolStripMenuItem62.Click += delegate
				{
					RunMenuAction(menu, delegate
					{
						SetMiniOpacity(chosen);
					});
				};
				toolStripMenuItem61.DropDownItems.Add(toolStripMenuItem62);
			}
			toolStripMenuItem57.DropDownItems.Add(toolStripMenuItem61);
			ToolStripMenuItem toolStripMenuItem63 = new ToolStripMenuItem("Move to corner");
			array = new string[4] { "Top left", "Top right", "Bottom left", "Bottom right" };
			foreach (string text2 in array)
			{
				string label = text2;
				ToolStripMenuItem toolStripMenuItem64 = new ToolStripMenuItem(label);
				toolStripMenuItem64.Click += delegate
				{
					RunMenuAction(menu, delegate
					{
						int corner = ((!(label == "Top left")) ? ((label == "Top right") ? 1 : ((label == "Bottom left") ? 2 : 3)) : 0);
						DockMini(corner);
					});
				};
				toolStripMenuItem63.DropDownItems.Add(toolStripMenuItem64);
			}
			toolStripMenuItem57.DropDownItems.Add(toolStripMenuItem63);
			menu.Items.Add(toolStripMenuItem57);
			ToolStripMenuItem toolStripMenuItem65 = new ToolStripMenuItem("V8.1 lyrics & timestamp tools");
			ToolStripMenuItem toolStripMenuItem66 = new ToolStripMenuItem("Import LRC / ELRC / TXT...");
			toolStripMenuItem66.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					ImportLyrics();
				});
			};
			toolStripMenuItem65.DropDownItems.Add(toolStripMenuItem66);
			ToolStripMenuItem toolStripMenuItem67 = new ToolStripMenuItem("Export regular LRC...");
			toolStripMenuItem67.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					ExportLyrics("lrc");
				});
			};
			toolStripMenuItem65.DropDownItems.Add(toolStripMenuItem67);
			ToolStripMenuItem toolStripMenuItem68 = new ToolStripMenuItem("Export word-timed ELRC...");
			toolStripMenuItem68.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					ExportLyrics("elrc");
				});
			};
			toolStripMenuItem65.DropDownItems.Add(toolStripMenuItem68);
			ToolStripMenuItem toolStripMenuItem69 = new ToolStripMenuItem("Export text...");
			toolStripMenuItem69.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					ExportLyrics("txt");
				});
			};
			toolStripMenuItem65.DropDownItems.Add(toolStripMenuItem69);
			ToolStripMenuItem toolStripMenuItem70 = new ToolStripMenuItem("Copy current lyric");
			toolStripMenuItem70.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					CopyLyrics(wholeSong: false);
				});
			};
			toolStripMenuItem65.DropDownItems.Add(toolStripMenuItem70);
			ToolStripMenuItem toolStripMenuItem71 = new ToolStripMenuItem("Copy all lyrics");
			toolStripMenuItem71.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					CopyLyrics(wholeSong: true);
				});
			};
			toolStripMenuItem65.DropDownItems.Add(toolStripMenuItem71);
			ToolStripMenuItem toolStripMenuItem72 = new ToolStripMenuItem("Reload local anime subtitles");
			toolStripMenuItem72.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					RefreshSidecars();
				});
			};
			toolStripMenuItem65.DropDownItems.Add(toolStripMenuItem72);
			ToolStripMenuItem toolStripMenuItem73 = new ToolStripMenuItem("Source & timing quality");
			toolStripMenuItem73.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					ShowQuality();
				});
			};
			toolStripMenuItem65.DropDownItems.Add(toolStripMenuItem73);
			ToolStripMenuItem toolStripMenuItem74 = new ToolStripMenuItem("Loop current lyric line (L)");
			toolStripMenuItem74.Checked = repeatLine;
			toolStripMenuItem74.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					repeatLine = !repeatLine;
					if (repeatLine)
					{
						RootView.StopPractice("");
					}
					SavePreferences();
				});
			};
			toolStripMenuItem65.DropDownItems.Add(toolStripMenuItem74);
			toolStripMenuItem65.DropDownItems.Add(new ToolStripSeparator());
			ToolStripMenuItem toolStripMenuItem75 = new ToolStripMenuItem("Advance lyrics 25 ms");
			toolStripMenuItem75.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					AdjustLyricOffset(25);
				});
			};
			toolStripMenuItem65.DropDownItems.Add(toolStripMenuItem75);
			ToolStripMenuItem toolStripMenuItem76 = new ToolStripMenuItem("Delay lyrics 25 ms");
			toolStripMenuItem76.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					AdjustLyricOffset(-25);
				});
			};
			toolStripMenuItem65.DropDownItems.Add(toolStripMenuItem76);
			menu.Items.Add(toolStripMenuItem65);
			ToolStripMenuItem toolStripMenuItem77 = new ToolStripMenuItem("V8.1 diagnostics / recovery...");
			toolStripMenuItem77.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					ShowDiagnostics();
				});
			};
			menu.Items.Add(toolStripMenuItem77);
			ToolStripMenuItem toolStripMenuItem78 = new ToolStripMenuItem("V8.1 keyboard shortcuts...");
			toolStripMenuItem78.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					ShortcutHelp();
				});
			};
			menu.Items.Add(toolStripMenuItem78);
			CompactLyricsMenu(menu);
			menu.Show(this, e.Location);
		}

		private void ApplySafeMode(bool persist)
		{
			if (!safeMode)
			{
				if (persist)
				{
					SavePreferences();
				}
				return;
			}
			audioReactive = false;
			atomicEffects = false;
			enhancedGlow = false;
			dynamicAlbumBackground = false;
			showSigil = false;
			reduceMotion = true;
			frameRate = 20;
			if (audioMeter != null)
			{
				audioMeter.Dispose();
				audioMeter = null;
			}
			if (timer != null)
			{
				timer.Interval = 50;
			}
			ApplyAlbumBackground();
			BroadcastOptions();
			if (persist)
			{
				SavePreferences();
			}
		}

		private void BroadcastOptions()
		{
			if (parentPanel != null)
			{
				parentPanel.BroadcastOptions();
				return;
			}
			KaraokeLyricsControl[] array = new KaraokeLyricsControl[2] { immersiveControl, miniControl };
			foreach (KaraokeLyricsControl karaokeLyricsControl in array)
			{
				if (karaokeLyricsControl != null && !karaokeLyricsControl.IsDisposed)
				{
					CopyRequiemOptions(karaokeLyricsControl);
					karaokeLyricsControl.lyricOffsetMs = lyricOffsetMs;
					karaokeLyricsControl.perSongTiming = perSongTiming;
					karaokeLyricsControl.studioChrome = studioChrome;
					if (karaokeLyricsControl == immersiveControl)
					{
						karaokeLyricsControl.cinematicMode = cinematicMode;
					}
					karaokeLyricsControl.focusMode = focusMode;
					karaokeLyricsControl.soloMode = soloMode || karaokeLyricsControl == miniControl;
					karaokeLyricsControl.highContrast = highContrast;
					karaokeLyricsControl.reduceMotion = reduceMotion;
					karaokeLyricsControl.enhancedGlow = enhancedGlow;
					karaokeLyricsControl.showInstrumental = showInstrumental;
					karaokeLyricsControl.showRomaji = showRomaji;
					karaokeLyricsControl.showTranslation = showTranslation;
					karaokeLyricsControl.backgroundDim = backgroundDim;
					karaokeLyricsControl.safeMode = safeMode;
					karaokeLyricsControl.showSigil = showSigil && karaokeLyricsControl != miniControl;
					karaokeLyricsControl.audioReactive = audioReactive && karaokeLyricsControl != miniControl;
					karaokeLyricsControl.atomicEffects = atomicEffects;
					karaokeLyricsControl.frameRate = ((karaokeLyricsControl == miniControl) ? 20 : frameRate);
					if (karaokeLyricsControl.timer != null)
					{
						karaokeLyricsControl.timer.Interval = 1000 / karaokeLyricsControl.frameRate;
					}
					karaokeLyricsControl.lastRenderedPosition = -1;
					karaokeLyricsControl.Invalidate();
				}
			}
			Invalidate();
		}

		private void ToggleMiniOption(string which)
		{
			if (parentPanel != null)
			{
				parentPanel.ToggleMiniOption(which);
				return;
			}
			switch (which)
			{
			case "topmost":
				floatingTopmost = !floatingTopmost;
				break;
			case "clickThrough":
				miniClickThrough = !miniClickThrough;
				break;
			case "locked":
				miniLocked = !miniLocked;
				break;
			}
			if (miniWindow != null && !miniWindow.IsDisposed)
			{
				miniWindow.TopMost = floatingTopmost;
				miniWindow.FormBorderStyle = ((!miniLocked) ? FormBorderStyle.SizableToolWindow : FormBorderStyle.None);
				if (miniWindow is EminenceFloatingWindow eminenceFloatingWindow)
				{
					eminenceFloatingWindow.ClickThrough = miniClickThrough;
				}
			}
			SavePreferences();
		}

		private void SetMiniOpacity(int percent)
		{
			if (parentPanel != null)
			{
				parentPanel.SetMiniOpacity(percent);
				return;
			}
			miniOpacity = Math.Max(65, Math.Min(100, percent));
			if (miniWindow != null && !miniWindow.IsDisposed)
			{
				miniWindow.Opacity = (double)miniOpacity / 100.0;
			}
			SavePreferences();
		}

		private void DockMini(int corner)
		{
			if (parentPanel != null)
			{
				parentPanel.DockMini(corner);
				return;
			}
			if (miniWindow == null || miniWindow.IsDisposed)
			{
				ToggleMiniLyrics();
			}
			if (miniWindow != null && !miniWindow.IsDisposed)
			{
				Rectangle workingArea = ResolveImmersiveScreen().WorkingArea;
				int num = ((corner == 1 || corner == 3) ? (workingArea.Right - miniWindow.Width - 12) : (workingArea.Left + 12));
				int num2 = ((corner == 2 || corner == 3) ? (workingArea.Bottom - miniWindow.Height - 12) : (workingArea.Top + 12));
				miniWindow.Location = new Point(num, num2);
			}
		}

		private void CycleDisplay()
		{
			if (parentPanel != null)
			{
				parentPanel.CycleDisplay();
				return;
			}
			Screen[] allScreens = Screen.AllScreens;
			if (allScreens.Length != 0)
			{
				string current = ResolveImmersiveScreen().DeviceName;
				int num = Array.FindIndex(allScreens, (Screen d) => d.DeviceName == current);
				preferredMonitor = allScreens[(num + 1) % allScreens.Length].DeviceName;
				SavePreferences();
				ReopenImmersiveIfOpen();
			}
		}

		private void ShortcutHelp()
		{
			RootView.OpenKeyboardGuide();
		}

		private string ActiveLyricText()
		{
			if (document == null || document.Lines.Count == 0)
			{
				return "";
			}
			int num = FindActiveLine(ReadPosition());
			if (num < 0 || num >= document.Lines.Count)
			{
				return "";
			}
			return document.Lines[num].Text ?? "";
		}

		private void CopyLyrics(bool wholeSong)
		{
			if (parentPanel != null)
			{
				parentPanel.CopyLyrics(wholeSong);
				return;
			}
			string value = (wholeSong ? EminenceExtras.PlainText(document) : ActiveLyricText());
			if (string.IsNullOrWhiteSpace(value))
			{
				return;
			}
			try
			{
				Clipboard.SetText(value);
			}
			catch (Exception ex)
			{
				MessageBox.Show("Clipboard unavailable: " + ex.Message);
			}
		}

		private void ImportLyrics()
		{
			if (parentPanel != null)
			{
				parentPanel.ImportLyrics();
				return;
			}
			string text = trackIdentity;
			using OpenFileDialog openFileDialog = new OpenFileDialog();
			openFileDialog.Title = "Import lyrics for the CURRENT track";
			openFileDialog.Filter = "LRC or text|*.lrc;*.elrc;*.txt|All files|*.*";
			if (openFileDialog.ShowDialog(FindForm()) != DialogResult.OK)
			{
				return;
			}
			try
			{
				string text2 = File.ReadAllText(openFileDialog.FileName, Encoding.UTF8);
				if (text2.Length > 2000000)
				{
					throw new InvalidOperationException("File too large");
				}
				int duration = (int)((document == null || document.Lines.Count == 0) ? 240000 : Math.Min(2147483647L, document.Lines[document.Lines.Count - 1].EndMs + 5000));
				LyricsDocument lyricsDocument = LyricsLoader.ParseAny(text2, duration, "USER IMPORT • " + Path.GetFileName(openFileDialog.FileName));
				if (lyricsDocument == null || lyricsDocument.Lines.Count == 0)
				{
					throw new InvalidOperationException("No usable lyrics found");
				}
				if (text != trackIdentity)
				{
					throw new InvalidOperationException("The song changed while choosing the file. Import again for the song you want.");
				}
				if (MessageBox.Show(FindForm(), "Use " + lyricsDocument.Lines.Count + " imported lines for this song? This saves to the plugin cache, not your music file.", "Import lyrics", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
				{
					if (text != trackIdentity)
					{
						throw new InvalidOperationException("The song changed before import finished. No lyrics were saved.");
					}
					lyricsDocument.Quality = 999;
					if (this.ManualLyricsSaved != null)
					{
						this.ManualLyricsSaved(lyricsDocument);
					}
					else
					{
						SetLyrics(lyricsDocument);
					}
				}
			}
			catch (Exception ex)
			{
				MessageBox.Show(FindForm(), ex.Message, "Import failed", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
			}
		}

		private void ExportLyrics(string format)
		{
			if (parentPanel != null)
			{
				parentPanel.ExportLyrics(format);
			}
			else
			{
				if (document == null || document.Lines.Count == 0)
				{
					return;
				}
				if ((!(format == "lrc") && !(format == "elrc")) || document.IsSynced)
				{
					string contents = ((format == "txt") ? EminenceExtras.PlainText(document) : ((format == "elrc") ? LyricsTools.ExportEnhancedLrc(document) : EminenceExtras.StandardLrc(document)));
					using SaveFileDialog saveFileDialog = new SaveFileDialog();
					saveFileDialog.FileName = "ShadowGarden-lyrics." + format;
					saveFileDialog.Filter = ((format == "txt") ? "Text|*.txt" : ("Lyrics|*." + format));
					if (saveFileDialog.ShowDialog(FindForm()) != DialogResult.OK)
					{
						return;
					}
					try
					{
						File.WriteAllText(saveFileDialog.FileName, contents, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
						return;
					}
					catch (Exception ex)
					{
						MessageBox.Show(FindForm(), ex.Message, "Export failed");
						return;
					}
				}
				MessageBox.Show(FindForm(), "This lyric source has no line timestamps. Export TXT instead; the plugin will not invent timed LRC data.", "Untimed lyrics", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
			}
		}

		private void RefreshSidecars()
		{
			if (parentPanel != null)
			{
				parentPanel.RefreshSidecars();
				return;
			}
			string text = EminenceExtras.SongPath(trackIdentity);
			if (!string.IsNullOrWhiteSpace(text))
			{
				int duration = (int)((document != null && document.Lines.Count != 0) ? Math.Min(2147483647L, document.Lines[document.Lines.Count - 1].EndMs) : 0);
				SetParallelLyrics(ParallelLyrics.Load(text, duration));
			}
		}

		private void ShowQuality()
		{
			if (parentPanel != null)
			{
				parentPanel.ShowQuality();
			}
			else
			{
				MessageBox.Show(FindForm(), EminenceExtras.QualityReport(document), "Current lyrics — timing and source", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
			}
		}

		private void OpenCacheFolder()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenCacheFolder();
				return;
			}
			try
			{
				Directory.CreateDirectory(settingsFolder);
				Process.Start("explorer.exe", settingsFolder);
			}
			catch (Exception ex)
			{
				MessageBox.Show(FindForm(), ex.Message);
			}
		}

		private void ShowDiagnostics()
		{
			if (parentPanel != null)
			{
				parentPanel.ShowDiagnostics();
				return;
			}
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("SHADOW GARDEN KARAOKE 8.1 // DIAGNOSTICS").AppendLine("Track: " + title).AppendLine("Artist: " + artist)
				.AppendLine("Timing offset: " + lyricOffsetMs + " ms")
				.AppendLine("Preferred display: " + preferredMonitor)
				.AppendLine("Detected displays: " + Screen.AllScreens.Length)
				.AppendLine("Full-screen open: " + (immersiveWindow != null && !immersiveWindow.IsDisposed))
				.AppendLine("Floating window open: " + (miniWindow != null && !miniWindow.IsDisposed))
				.AppendLine("Safe mode: " + safeMode)
				.AppendLine("Frame rate: " + frameRate)
				.AppendLine("Cache folder: " + settingsFolder)
				.AppendLine(EminenceExtras.QualityReport(document));
			try
			{
				if (Directory.Exists(settingsFolder))
				{
					FileInfo[] files = new DirectoryInfo(settingsFolder).GetFiles("*", SearchOption.AllDirectories);
					stringBuilder.AppendLine("Cached files: " + files.Length);
					stringBuilder.AppendLine("Cache bytes: " + files.Sum((FileInfo f) => f.Length));
				}
			}
			catch
			{
				stringBuilder.AppendLine("Cache statistics: unavailable");
			}
			using Form form = new Form();
			form.Text = "Shadow Garden // Diagnostics";
			form.Size = new Size(710, 500);
			form.StartPosition = FormStartPosition.CenterScreen;
			form.BackColor = Color.FromArgb(8, 6, 15);
			TextBox details = new TextBox();
			details.Multiline = true;
			details.ReadOnly = true;
			details.ScrollBars = ScrollBars.Both;
			details.Font = new Font("Consolas", 10f);
			details.ForeColor = Color.FromArgb(230, 220, 245);
			details.BackColor = Color.FromArgb(15, 11, 25);
			details.Dock = DockStyle.Fill;
			details.Text = stringBuilder.ToString();
			Button button = new Button();
			button.Text = "Copy diagnostics";
			button.Dock = DockStyle.Bottom;
			button.Height = 38;
			button.Click += delegate
			{
				try
				{
					Clipboard.SetText(details.Text);
				}
				catch
				{
					MessageBox.Show("Clipboard not available");
				}
			};
			form.Controls.Add(details);
			form.Controls.Add(button);
			form.ShowDialog(FindForm());
		}

		private void ExportSettings()
		{
			if (parentPanel != null)
			{
				parentPanel.ExportSettings();
				return;
			}
			SavePreferences();
			using SaveFileDialog saveFileDialog = new SaveFileDialog();
			saveFileDialog.Title = "Back up display settings";
			saveFileDialog.Filter = "INI configuration|*.ini";
			saveFileDialog.FileName = "ShadowGarden-v81-settings.ini";
			if (saveFileDialog.ShowDialog(FindForm()) != DialogResult.OK)
			{
				return;
			}
			try
			{
				File.Copy(Path.Combine(settingsFolder, "v4-display.ini"), saveFileDialog.FileName, overwrite: true);
			}
			catch (Exception ex)
			{
				MessageBox.Show(FindForm(), ex.Message);
			}
		}

		private void ImportSettings()
		{
			if (parentPanel != null)
			{
				parentPanel.ImportSettings();
				return;
			}
			using OpenFileDialog openFileDialog = new OpenFileDialog();
			openFileDialog.Title = "Import display settings";
			openFileDialog.Filter = "INI configuration|*.ini";
			if (openFileDialog.ShowDialog(FindForm()) != DialogResult.OK || MessageBox.Show(FindForm(), "Back up your current display settings and load these? Lyric caches are not touched.", "Import settings", MessageBoxButtons.YesNo) != DialogResult.Yes)
			{
				return;
			}
			try
			{
				string text = EminenceExtras.ValidatedPreferences(File.ReadAllText(openFileDialog.FileName));
				if (string.IsNullOrWhiteSpace(text))
				{
					throw new InvalidOperationException("No supported options found");
				}
				CancelTimingPreview();
				string text2 = Path.Combine(settingsFolder, "v4-display.ini");
				Directory.CreateDirectory(settingsFolder);
				if (File.Exists(text2))
				{
					File.Copy(text2, text2 + ".pre-v81.bak", overwrite: true);
				}
				File.WriteAllText(text2, text, Encoding.UTF8);
				LoadPreferences();
				BroadcastOptions();
				ReopenImmersiveIfOpen();
			}
			catch (Exception ex)
			{
				MessageBox.Show(FindForm(), ex.Message, "Import failed");
			}
		}

		private void ResetDisplaySettings()
		{
			if (parentPanel != null)
			{
				parentPanel.ResetDisplaySettings();
			}
			else
			{
				if (MessageBox.Show(FindForm(), "Reset display preferences? Lyric cache and corrected timestamps are preserved.", "Reset only appearance/settings", MessageBoxButtons.YesNo) != DialogResult.Yes)
				{
					return;
				}
				try
				{
					CancelTimingPreview();
					string text = Path.Combine(settingsFolder, "v4-display.ini");
					if (File.Exists(text))
					{
						File.Copy(text, text + ".pre-reset.bak", overwrite: true);
					}
					if (File.Exists(text))
					{
						File.Delete(text);
					}
					lyricsFlow = true;
					alignCenter = true;
					lyricScale = 1f;
					lyricOffsetMs = 0;
					enhancedGlow = true;
					focusMode = false;
					soloMode = false;
					highContrast = true;
					reduceMotion = false;
					showInstrumental = true;
					frameRate = 30;
					preferredMonitor = "__SECONDARY__";
					showFullscreenArtwork = true;
					dynamicAlbumBackground = false;
					perSongTiming = true;
					atomicEffects = true;
					showSigil = true;
					cinematicMode = true;
					showLineProgress = true;
					backgroundEnabled = false;
					showRomaji = true;
					showTranslation = true;
					floatingTopmost = true;
					immersiveToolbar = true;
					audioReactive = false;
					safeMode = false;
					studioChrome = true;
					miniOpacity = 95;
					miniClickThrough = false;
					miniLocked = false;
					backgroundDim = 218;
					repeatLine = false;
					requiemPreset = "Studio";
					accentChoice = "Lavender";
					customAccentArgb = Color.FromArgb(182, 135, 250).ToArgb();
					timelineMarkers = true;
					offlineLyrics = false;
					miniRequiem = true;
					miniLayout = "Card";
					miniNextLine = true;
					miniFontScale = 1f;
					practicePreRoll = 1000;
					practiceEnabled = false;
					if (timer != null)
					{
						timer.Interval = 1000 / frameRate;
					}
					eclipseEnabled=eclipseStars=directorOn=landscapeOn=artistTint=vocalParts=true;
                    recordMode=sleeveMode=false;
                    SetTheme("Shadow Garden", persist: false);
                    BroadcastOptions();
                    RefreshDirector();
                    ReopenImmersiveIfOpen();
				}
				catch (Exception ex)
				{
					MessageBox.Show(FindForm(), ex.Message, "Reset failed");
				}
			}
		}

		private static FlowLayoutPanel NewHubPage(TabControl tabs, string name)
		{
			TabPage tabPage = new TabPage(name);
			tabPage.BackColor = Color.FromArgb(12, 9, 20);
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.Dock = DockStyle.Fill;
			flowLayoutPanel.FlowDirection = FlowDirection.TopDown;
			flowLayoutPanel.WrapContents = false;
			flowLayoutPanel.AutoScroll = true;
			flowLayoutPanel.Padding = new Padding(16);
			flowLayoutPanel.BackColor = tabPage.BackColor;
			tabPage.Controls.Add(flowLayoutPanel);
			tabs.TabPages.Add(tabPage);
			return flowLayoutPanel;
		}

		private static void HubAction(FlowLayoutPanel page, string title, Action action)
		{
			Button button = new Button();
			button.Text = title;
			button.Width = 465;
			button.Height = 35;
			button.TextAlign = ContentAlignment.MiddleLeft;
			button.FlatStyle = FlatStyle.Flat;
			button.ForeColor = Color.FromArgb(239, 230, 250);
			button.BackColor = Color.FromArgb(32, 22, 48);
			button.FlatAppearance.BorderColor = Color.FromArgb(73, 44, 108);
			button.Margin = new Padding(4);
			button.Click += delegate
			{
				action();
			};
			page.Controls.Add(button);
		}

		private static void HubToggle(FlowLayoutPanel page, string title, bool initial, Action<bool> change)
		{
			CheckBox c = new CheckBox();
			c.Text = title;
			c.Checked = initial;
			c.Width = 470;
			c.Height = 34;
			c.ForeColor = Color.FromArgb(231, 224, 245);
			c.Margin = new Padding(4);
			c.CheckedChanged += delegate
			{
				change(c.Checked);
			};
			page.Controls.Add(c);
		}

		public void OpenSettings()
		{
			ShowSettingsHub();
		}

		private void ShowSettingsHub()
		{
			if (parentPanel != null)
			{
				parentPanel.ShowSettingsHub();
				return;
			}
			if (settingsHub != null && !settingsHub.IsDisposed)
			{
				settingsHub.BringToFront();
				settingsHub.Activate();
				return;
			}
			Form form = (settingsHub = new Form());
			form.Text = "Shadow Garden // Requiem V10 Settings & Tools";
			form.StartPosition = FormStartPosition.CenterScreen;
			form.Size = new Size(740, 625);
			form.MinimumSize = new Size(610, 520);
			form.BackColor = Color.FromArgb(8, 6, 15);
			TabControl tabControl = new TabControl();
			tabControl.Dock = DockStyle.Fill;
			FlowLayoutPanel page = NewHubPage(tabControl, "Appearance");
			HubToggle(page, "Studio header, album cover & playback controls", studioChrome, delegate(bool val)
			{
				studioChrome = val;
				BroadcastOptions();
				SavePreferences();
				Invalidate();
			});
			HubAction(page, "Stage setup — quick views and singing tools", OpenPerformanceHub);
			HubAction(page, "Lyrics Workshop — paste, check and edit", OpenLyricsWorkshop);
			HubAction(page, "Pulse Edition — lyrics and appearance", OpenSignatureStudio);
			HubAction(page, "Classic appearance studio & presets", OpenAppearance);
			HubAction(page, "Theme: Shadow Garden", delegate
			{
				SetTheme("Shadow Garden", persist: true);
			});
			HubAction(page, "Theme: Deep Black", delegate
			{
				SetTheme("Deep Black", persist: true);
			});
			HubAction(page, "Theme: Moonlight", delegate
			{
				SetTheme("Moonlight", persist: true);
			});
			HubAction(page, "Theme: White on Black (accessibility)", delegate
			{
				SetTheme("White on Black", persist: true);
				highContrast = true;
				BroadcastOptions();
				SavePreferences();
			});
			HubAction(page, "Text size 100%", delegate
			{
				lyricScale = 1f;
				SavePreferences();
				Invalidate();
			});
			HubAction(page, "Text size 150%", delegate
			{
				lyricScale = 1.5f;
				SavePreferences();
				Invalidate();
			});
			HubAction(page, "Text size 200%", delegate
			{
				lyricScale = 2f;
				SavePreferences();
				Invalidate();
			});
			HubAction(page, "Background dim: 75%", delegate
			{
				backgroundDim = 190;
				BroadcastOptions();
				SavePreferences();
			});
			HubAction(page, "Background dim: 85%", delegate
			{
				backgroundDim = 218;
				BroadcastOptions();
				SavePreferences();
			});
			HubAction(page, "Background dim: 96%", delegate
			{
				backgroundDim = 245;
				BroadcastOptions();
				SavePreferences();
			});
			HubToggle(page, "High-contrast lyrics", highContrast, delegate(bool val)
			{
				highContrast = val;
				BroadcastOptions();
				SavePreferences();
			});
			FlowLayoutPanel page2 = NewHubPage(tabControl, "Lyrics");
			HubAction(page2, "Lyric timeline (Ctrl+J)", delegate
			{
				OpenTimeline(momentsOnly: false);
			});
			HubAction(page2, "A/B practice (Ctrl+P)", OpenPractice);
			HubAction(page2, "Saved moments (Ctrl+Shift+B)", delegate
			{
				OpenTimeline(momentsOnly: true);
			});
			HubToggle(page2, "Offline lyrics: local / cached / MusicBee only", offlineLyrics, delegate(bool val)
			{
				offlineLyrics = val;
				BroadcastOptions();
				SavePreferences();
			});
			HubAction(page2, "Find lyrics & jump to a line (Ctrl+F)", OpenLyricSearch);
			HubToggle(page2, "Focus mode", focusMode, delegate(bool val)
			{
				focusMode = val;
				BroadcastOptions();
				SavePreferences();
			});
			HubToggle(page2, "Solo lyrics", soloMode, delegate(bool val)
			{
				soloMode = val;
				BroadcastOptions();
				SavePreferences();
			});
			HubToggle(page2, "Romaji subtitles", showRomaji, delegate(bool val)
			{
				showRomaji = val;
				BroadcastOptions();
				SavePreferences();
			});
			HubToggle(page2, "English/translated subtitles", showTranslation, delegate(bool val)
			{
				showTranslation = val;
				BroadcastOptions();
				SavePreferences();
			});
			HubToggle(page2, "Instrumental countdown", showInstrumental, delegate(bool val)
			{
				showInstrumental = val;
				BroadcastOptions();
				SavePreferences();
			});
			HubAction(page2, "Import LRC / enhanced LRC / text for this song", ImportLyrics);
			HubAction(page2, "Export ordinary .lrc", delegate
			{
				ExportLyrics("lrc");
			});
			HubAction(page2, "Export enhanced .elrc", delegate
			{
				ExportLyrics("elrc");
			});
			HubAction(page2, "Export plain-text .txt", delegate
			{
				ExportLyrics("txt");
			});
			HubAction(page2, "Copy current lyric", delegate
			{
				CopyLyrics(wholeSong: false);
			});
			HubAction(page2, "Copy entire song's lyrics", delegate
			{
				CopyLyrics(wholeSong: true);
			});
			HubAction(page2, "Reload romaji/translation sidecars", RefreshSidecars);
			HubAction(page2, "Current source & word timing report", ShowQuality);
			FlowLayoutPanel page3 = NewHubPage(tabControl, "Synchronization");
			HubAction(page3, "Advance lyrics 25 ms", delegate
			{
				AdjustLyricOffset(25);
			});
			HubAction(page3, "Delay lyrics 25 ms", delegate
			{
				AdjustLyricOffset(-25);
			});
			HubAction(page3, "Advance lyrics 100 ms", delegate
			{
				AdjustLyricOffset(100);
			});
			HubAction(page3, "Delay lyrics 100 ms", delegate
			{
				AdjustLyricOffset(-100);
			});
			HubAction(page3, "Reset THIS track's offset", delegate
			{
				CancelTimingPreview();
				AdjustLyricOffset(-lyricOffsetMs);
			});
			HubAction(page3, "Bookmark current song position", SaveBookmark);
			HubAction(page3, "Go to bookmark", RecallBookmark);
			HubToggle(page3, "Loop current lyric line", repeatLine, delegate(bool val)
			{
				repeatLine = val;
				if (repeatLine)
				{
					StopPractice("");
				}
				SavePreferences();
			});
			HubAction(page3, "Previous song section", delegate
			{
				JumpSection(forward: false);
			});
			HubAction(page3, "Next song section", delegate
			{
				JumpSection(forward: true);
			});
			FlowLayoutPanel page4 = NewHubPage(tabControl, "Displays & Mini");
			HubAction(page4, "Open/close full-screen lyrics", delegate
			{
				if (immersiveWindow != null && !immersiveWindow.IsDisposed)
				{
					immersiveWindow.Close();
				}
				else
				{
					OpenImmersiveWindow();
				}
			});
			HubAction(page4, "Cycle full-screen to next monitor", CycleDisplay);
			HubAction(page4, "Prefer secondary monitor", delegate
			{
				preferredMonitor = "__SECONDARY__";
				SavePreferences();
				ReopenImmersiveIfOpen();
			});
			HubToggle(page4, "Full-screen: album art + lyrics", showFullscreenArtwork, delegate(bool val)
			{
				showFullscreenArtwork = val;
				SavePreferences();
				ReopenImmersiveIfOpen();
			});
			HubAction(page4, "Open/close floating mini lyrics", ToggleMiniLyrics);
			HubToggle(page4, "Floating window always on top", floatingTopmost, delegate(bool val)
			{
				if (floatingTopmost != val)
				{
					ToggleMiniOption("topmost");
				}
			});
			HubToggle(page4, "Floating window click-through (disable HERE to unlock)", miniClickThrough, delegate(bool val)
			{
				if (miniClickThrough != val)
				{
					ToggleMiniOption("clickThrough");
				}
			});
			HubToggle(page4, "Floating window: lock position", miniLocked, delegate(bool val)
			{
				if (miniLocked != val)
				{
					ToggleMiniOption("locked");
				}
			});
			HubAction(page4, "Mini window opacity 100%", delegate
			{
				SetMiniOpacity(100);
			});
			HubAction(page4, "Mini window opacity 85%", delegate
			{
				SetMiniOpacity(85);
			});
			HubAction(page4, "Mini window opacity 70%", delegate
			{
				SetMiniOpacity(70);
			});
			HubAction(page4, "Dock mini: top left", delegate
			{
				DockMini(0);
			});
			HubAction(page4, "Dock mini: top right", delegate
			{
				DockMini(1);
			});
			HubAction(page4, "Dock mini: bottom left", delegate
			{
				DockMini(2);
			});
			HubAction(page4, "Dock mini: bottom right", delegate
			{
				DockMini(3);
			});
			FlowLayoutPanel page5 = NewHubPage(tabControl, "Effects");
			HubToggle(page5, "Audio-reactive Atomic effect", audioReactive, delegate(bool val)
			{
				audioReactive = val;
				BroadcastOptions();
				SavePreferences();
			});
			HubToggle(page5, "Atomic sigil", showSigil, delegate(bool val)
			{
				showSigil = val;
				BroadcastOptions();
				SavePreferences();
			});
			HubToggle(page5, "Enhanced gold word glow", enhancedGlow, delegate(bool val)
			{
				enhancedGlow = val;
				BroadcastOptions();
				SavePreferences();
			});
			HubToggle(page5, "Dimmed dynamic album-art background", dynamicAlbumBackground, delegate(bool val)
			{
				dynamicAlbumBackground = val;
				ApplyAlbumBackground();
				if (immersiveControl != null && !immersiveControl.IsDisposed)
				{
					immersiveControl.dynamicAlbumBackground = val;
					immersiveControl.ApplyAlbumBackground();
				}
				SavePreferences();
			});
			HubToggle(page5, "SAFE MODE (disables optional effects)", safeMode, delegate(bool val)
			{
				safeMode = val;
				ApplySafeMode(persist: true);
				BroadcastOptions();
				SavePreferences();
			});
			FlowLayoutPanel page6 = NewHubPage(tabControl, "Performance");
			HubAction(page6, "20 FPS — energy saver", delegate
			{
				frameRate = 20;
				if (timer != null)
				{
					timer.Interval = 50;
				}
				BroadcastOptions();
				SavePreferences();
			});
			HubAction(page6, "30 FPS — balanced", delegate
			{
				frameRate = 30;
				if (timer != null)
				{
					timer.Interval = 1000 / frameRate;
				}
				BroadcastOptions();
				SavePreferences();
			});
			HubAction(page6, "60 FPS — smooth", delegate
			{
				frameRate = 60;
				if (timer != null)
				{
					timer.Interval = 16;
				}
				BroadcastOptions();
				SavePreferences();
			});
			HubToggle(page6, "Reduced motion", reduceMotion, delegate(bool val)
			{
				reduceMotion = val;
				BroadcastOptions();
				SavePreferences();
			});
			FlowLayoutPanel page7 = NewHubPage(tabControl, "Tools & Recovery");
			HubAction(page7, "Keyboard shortcuts", ShortcutHelp);
			HubAction(page7, "System diagnostics + Copy", ShowDiagnostics);
			HubAction(page7, "Open lyric cache / saved corrections", OpenCacheFolder);
			HubAction(page7, "Export settings backup (.ini)", ExportSettings);
			HubAction(page7, "Import settings (.ini, auto-backup first)", ImportSettings);
			HubAction(page7, "Reset DISPLAY settings only", ResetDisplaySettings);
			form.Controls.Add(tabControl);
			form.FormClosed += delegate
			{
				settingsHub = null;
			};
			form.Show();
			form.BringToFront();
		}

		private void SavePreferences()
		{
			try
			{
				if (!string.IsNullOrWhiteSpace(settingsFolder))
				{
					Directory.CreateDirectory(settingsFolder);
					BackupDisplay(false);
                    SingingTools.WriteAtomic(Path.Combine(settingsFolder, "v4-display.ini"), string.Join(Environment.NewLine, "signatureStyle=" + signatureStyle, "signatureAlbumColor=" + signatureAlbumColor, "signatureLineScale=" + signatureLineScale.ToString(CultureInfo.InvariantCulture), "mode=" + (lyricsFlow ? "flow" : "atomic"), "offset=" + TimingPreferenceOffset, "glow=" + enhancedGlow, "focus=" + focusMode, "solo=" + soloMode, "contrast=" + highContrast, "reducedMotion=" + reduceMotion, "instrumental=" + showInstrumental, "center=" + alignCenter, "size=" + lyricScale.ToString(CultureInfo.InvariantCulture), "fps=" + frameRate, "sigil=" + showSigil, "header=" + cinematicMode, "progress=" + showLineProgress, "background=" + backgroundEnabled, "image=" + backgroundPath, "monitor=" + preferredMonitor, "fullArt=" + showFullscreenArtwork, "albumBackground=" + dynamicAlbumBackground, "perSongTiming=" + TimingPreferencePerSong, "atomicEffects=" + atomicEffects, "theme=" + themePreset, "showRomaji=" + showRomaji, "showTranslation=" + showTranslation, "floatingTopmost=" + floatingTopmost, "immersiveToolbar=" + immersiveToolbar, "audioReactive=" + audioReactive, "safeMode=" + safeMode, "miniOpacity=" + miniOpacity, "miniClickThrough=" + miniClickThrough, "miniLocked=" + miniLocked, "backgroundDim=" + backgroundDim, "repeatLine=" + repeatLine, "showHelpOnStart=" + showHelpOnStart, "studioChrome=" + studioChrome, "requiemPreset=" + requiemPreset, "accentChoice=" + accentChoice, "customAccentArgb=" + customAccentArgb, "timelineMarkers=" + timelineMarkers, "offlineLyrics=" + offlineLyrics, "miniRequiem=" + miniRequiem, "miniLayout=" + miniLayout, "miniNextLine=" + miniNextLine, "miniFontScale=" + miniFontScale.ToString(CultureInfo.InvariantCulture), "practicePreRoll=" + practicePreRoll, "sovereignDisplay=" + sovereignDisplay, "songMapEnabled=" + songMapEnabled, "wordLift=" + wordLift, "animatedWordFlow=" + RootView.animatedWordFlow, "wordUnderline=" + RootView.wordUnderline, "flowInterludes=" + RootView.flowInterludes, "fullscreenAutoHide=" + RootView.fullscreenAutoHide, "fullscreenArtPercent=" + RootView.fullscreenArtPercent, "readingFont=" + RootView.readingFont, "readingSpacing=" + RootView.readingSpacing, "readingAnchor=" + RootView.readingAnchor, "mapShowsMoments=" + RootView.mapShowsMoments, "practicePassGoal=" + RootView.practicePassGoal, "cardFormat=" + RootView.cardFormat, "cardStyle=" + RootView.cardStyle, "cardSignature=" + AscensionTools.CleanText(RootView.cardSignature, 60), "cardCenterQuote=" + RootView.cardCenterQuote, "stageCues=" + RootView.stageCues, "eclipse=" + RootView.eclipseEnabled, "starlight=" + RootView.eclipseStars, "vinyl=" + RootView.recordMode, "director=" + RootView.directorOn, "landscape=" + RootView.landscapeOn, "sleeve=" + RootView.sleeveMode, "artisttint=" + RootView.artistTint, "vocalparts=" + RootView.vocalParts));
				}
			}
			catch
			{
			}
		}

		private void LoadPreferences()
		{
			try
			{
				Read32();BackupDisplay(true);
                string path = Path.Combine(settingsFolder, "v4-display.ini");
				if (!File.Exists(path))
				{
					return;
				}
				string[] array = File.ReadAllLines(path);
				foreach (string text in array)
				{
					int num = text.IndexOf('=');
					if (num < 0)
					{
						continue;
					}
					string text2 = text.Substring(0, num).Trim();
					string text3 = text.Substring(num + 1).Trim();
					bool result2;
					float result3;
					int result;
					switch (text2)
					{
					case "signatureStyle":
						if (bool.TryParse(text3, out result2))
						{
							signatureStyle = result2;
						}
						break;
					case "animatedWordFlow":
						if (bool.TryParse(text3, out result2))
						{
							animatedWordFlow = result2;
						}
						break;
					case "signatureAlbumColor":
						if (bool.TryParse(text3, out result2))
						{
							signatureAlbumColor = result2;
						}
						break;
					case "signatureLineScale":
						if (float.TryParse(text3, NumberStyles.Float, CultureInfo.InvariantCulture, out result3) && !float.IsNaN(result3) && !float.IsInfinity(result3))
						{
							signatureLineScale = Math.Max(0.8f, Math.Min(1.5f, result3));
						}
						break;
					case "mode":
						lyricsFlow = text3 == "flow";
						break;
					case "eclipse": if (bool.TryParse(text3,out result2)) eclipseEnabled=result2; break;
                    case "starlight": if (bool.TryParse(text3,out result2)) eclipseStars=result2; break;
                    case "director": if (bool.TryParse(text3,out result2)) directorOn=result2; break;
                    case "landscape": if (bool.TryParse(text3,out result2)) landscapeOn=result2; break;
                    case "sleeve": if (bool.TryParse(text3,out result2)) sleeveMode=result2; break;
                    case "artisttint": if (bool.TryParse(text3,out result2)) artistTint=result2; break;
                    case "vocalparts": if (bool.TryParse(text3,out result2)) vocalParts=result2; break;
                    case "vinyl": if (bool.TryParse(text3,out result2)) recordMode=result2; break;
                    case "stageCues":
						if (bool.TryParse(text3, out result2))
						{
							stageCues = result2;
						}
						break;
					case "offset":
						if (int.TryParse(text3, out result))
						{
							lyricOffsetMs = Math.Max(-3000, Math.Min(3000, result));
						}
						break;
					case "glow":
						if (bool.TryParse(text3, out result2))
						{
							enhancedGlow = result2;
						}
						break;
					case "focus":
						if (bool.TryParse(text3, out result2))
						{
							focusMode = result2;
						}
						break;
					case "solo":
						if (bool.TryParse(text3, out result2))
						{
							soloMode = result2;
						}
						break;
					case "contrast":
						if (bool.TryParse(text3, out result2))
						{
							highContrast = result2;
						}
						break;
					case "reducedMotion":
						if (bool.TryParse(text3, out result2))
						{
							reduceMotion = result2;
						}
						break;
					case "instrumental":
						if (bool.TryParse(text3, out result2))
						{
							showInstrumental = result2;
						}
						break;
					case "center":
						if (bool.TryParse(text3, out result2))
						{
							alignCenter = result2;
						}
						break;
					case "size":
						if (float.TryParse(text3, NumberStyles.Any, CultureInfo.InvariantCulture, out result3) && !float.IsNaN(result3))
						{
							lyricScale = Math.Max(0.75f, Math.Min(2f, result3));
						}
						break;
					case "fps":
						if (int.TryParse(text3, out result))
						{
							frameRate = ((result == 20 || result == 60) ? result : 30);
						}
						break;
					case "sigil":
						if (bool.TryParse(text3, out result2))
						{
							showSigil = result2;
						}
						break;
					case "header":
						if (bool.TryParse(text3, out result2))
						{
							cinematicMode = result2;
						}
						break;
					case "progress":
						if (bool.TryParse(text3, out result2))
						{
							showLineProgress = result2;
						}
						break;
					case "background":
						if (bool.TryParse(text3, out result2))
						{
							backgroundEnabled = result2;
						}
						break;
					case "image":
						backgroundPath = text3;
						break;
					case "monitor":
						preferredMonitor = text3;
						break;
					case "fullArt":
						if (bool.TryParse(text3, out result2))
						{
							showFullscreenArtwork = result2;
						}
						break;
					case "albumBackground":
						if (bool.TryParse(text3, out result2))
						{
							dynamicAlbumBackground = result2;
						}
						break;
					case "perSongTiming":
						if (bool.TryParse(text3, out result2))
						{
							perSongTiming = result2;
						}
						break;
					case "atomicEffects":
						if (bool.TryParse(text3, out result2))
						{
							atomicEffects = result2;
						}
						break;
					case "theme":
						themePreset = text3;
						break;
					case "showRomaji":
						if (bool.TryParse(text3, out result2))
						{
							showRomaji = result2;
						}
						break;
					case "showTranslation":
						if (bool.TryParse(text3, out result2))
						{
							showTranslation = result2;
						}
						break;
					case "floatingTopmost":
						if (bool.TryParse(text3, out result2))
						{
							floatingTopmost = result2;
						}
						break;
					case "immersiveToolbar":
						if (bool.TryParse(text3, out result2))
						{
							immersiveToolbar = result2;
						}
						break;
					case "audioReactive":
						if (bool.TryParse(text3, out result2))
						{
							audioReactive = result2;
						}
						break;
					case "safeMode":
						if (bool.TryParse(text3, out result2))
						{
							safeMode = result2;
						}
						break;
					case "miniOpacity":
						if (int.TryParse(text3, out result))
						{
							miniOpacity = Math.Max(65, Math.Min(100, result));
						}
						break;
					case "miniClickThrough":
						if (bool.TryParse(text3, out result2))
						{
							miniClickThrough = result2;
						}
						break;
					case "miniLocked":
						if (bool.TryParse(text3, out result2))
						{
							miniLocked = result2;
						}
						break;
					case "backgroundDim":
						if (int.TryParse(text3, out result))
						{
							backgroundDim = Math.Max(190, Math.Min(245, result));
						}
						break;
					case "repeatLine":
						if (bool.TryParse(text3, out result2))
						{
							repeatLine = result2;
						}
						break;
					case "showHelpOnStart":
						if (bool.TryParse(text3, out result2))
						{
							showHelpOnStart = result2;
						}
						break;
					case "studioChrome":
						if (bool.TryParse(text3, out result2))
						{
							studioChrome = result2;
						}
						break;
					case "requiemPreset":
						if (new string[6] { "Sovereign", "Studio", "Focus", "Cinema", "Gaming", "Stream" }.Contains(text3))
						{
							requiemPreset = text3;
						}
						break;
					case "accentChoice":
						if (new string[7] { "Lavender", "Ice", "Rose", "Mint", "Amber", "Cover", "Custom" }.Contains(text3))
						{
							accentChoice = text3;
						}
						break;
					case "customAccentArgb":
						if (int.TryParse(text3, out result))
						{
							customAccentArgb = result;
						}
						break;
					case "timelineMarkers":
						if (bool.TryParse(text3, out result2))
						{
							timelineMarkers = result2;
						}
						break;
					case "offlineLyrics":
						if (bool.TryParse(text3, out result2))
						{
							offlineLyrics = result2;
						}
						break;
					case "miniRequiem":
						if (bool.TryParse(text3, out result2))
						{
							miniRequiem = result2;
						}
						break;
					case "miniLayout":
						if (new string[4] { "Card", "Lyrics", "Compact", "Stream" }.Contains(text3))
						{
							miniLayout = text3;
						}
						break;
					case "miniNextLine":
						if (bool.TryParse(text3, out result2))
						{
							miniNextLine = result2;
						}
						break;
					case "miniFontScale":
						if (float.TryParse(text3, NumberStyles.Float, CultureInfo.InvariantCulture, out result3) && !float.IsNaN(result3))
						{
							miniFontScale = Math.Max(0.75f, Math.Min(1.5f, result3));
						}
						break;
					case "sovereignDisplay":
						if (bool.TryParse(text3, out result2))
						{
							sovereignDisplay = result2;
						}
						break;
					case "songMapEnabled":
						if (bool.TryParse(text3, out result2))
						{
							songMapEnabled = result2;
						}
						break;
					case "wordLift":
						if (bool.TryParse(text3, out result2))
						{
							wordLift = result2;
						}
						break;
					case "wordUnderline":
						if (bool.TryParse(text3, out result2))
						{
							wordUnderline = result2;
						}
						break;
					case "flowInterludes":
						if (bool.TryParse(text3, out result2))
						{
							flowInterludes = result2;
						}
						break;
					case "fullscreenAutoHide":
						if (bool.TryParse(text3, out result2))
						{
							fullscreenAutoHide = result2;
						}
						break;
					case "fullscreenArtPercent":
						if (int.TryParse(text3, out result))
						{
							fullscreenArtPercent = Math.Max(20, Math.Min(45, result));
						}
						break;
					case "readingFont":
						if (AscensionTools.ReadingFonts.Contains(text3))
						{
							readingFont = text3;
						}
						break;
					case "readingSpacing":
						if (int.TryParse(text3, out result))
						{
							readingSpacing = Math.Max(70, Math.Min(160, result));
						}
						break;
					case "readingAnchor":
						if (int.TryParse(text3, out result))
						{
							readingAnchor = Math.Max(35, Math.Min(65, result));
						}
						break;
					case "mapShowsMoments":
						if (bool.TryParse(text3, out result2))
						{
							mapShowsMoments = result2;
						}
						break;
					case "practicePassGoal":
						if (int.TryParse(text3, out result))
						{
							practicePassGoal = Math.Max(0, Math.Min(100, result));
						}
						break;
					case "cardFormat":
						if (AscensionTools.CardFormats.Contains(text3))
						{
							cardFormat = text3;
						}
						break;
					case "cardStyle":
						if (AscensionTools.CardStyles.Contains(text3))
						{
							cardStyle = text3;
						}
						break;
					case "cardSignature":
						cardSignature = AscensionTools.CleanText(text3, 60);
						break;
					case "cardCenterQuote":
						if (bool.TryParse(text3, out result2))
						{
							cardCenterQuote = result2;
						}
						break;
					case "practicePreRoll":
						if (int.TryParse(text3, out result))
						{
							practicePreRoll = Math.Max(0, Math.Min(3000, result));
						}
						break;
					}
				}
				if (safeMode)
				{
					ApplySafeMode(persist: false);
				}
				if (timer != null)
				{
					timer.Interval = 1000 / frameRate;
				}
				SetTheme(themePreset, persist: false);
				if (backgroundEnabled && File.Exists(backgroundPath))
				{
					SetBackgroundImage(backgroundPath);
				}
			}
			catch
			{
			}
		}

		private void SetBackgroundImage(string path)
		{
			if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
			{
				return;
			}
			try
			{
				using (Image image = Image.FromFile(path))
				{
					Bitmap bitmap = SovereignTools.CreateBackdrop(image);
					if (backdrop != null)
					{
						backdrop.Dispose();
					}
					backdrop = bitmap;
				}
				backgroundPath = path;
				backgroundEnabled = true;
				Invalidate();
			}
			catch
			{
			}
		}

		private string MonitorFontPath(string device)
		{
			using SHA1 sHA = SHA1.Create();
			string text = BitConverter.ToString(sHA.ComputeHash(Encoding.UTF8.GetBytes(device ?? ""))).Replace("-", "");
			return Path.Combine(settingsFolder, "monitors", text + ".txt");
		}

		private float LoadMonitorFont(string device, float fallback)
		{
			try
			{
				string path = MonitorFontPath(device);
				if (File.Exists(path) && float.TryParse(File.ReadAllText(path), NumberStyles.Any, CultureInfo.InvariantCulture, out var result))
				{
					return Math.Max(0.75f, Math.Min(2f, result));
				}
			}
			catch
			{
			}
			return fallback;
		}

		private void AdjustImmersiveFont(float step)
		{
			if (immersiveControl != null && !immersiveControl.IsDisposed && immersiveWindow != null && !immersiveWindow.IsDisposed)
			{
				float num = Math.Max(0.75f, Math.Min(2f, immersiveControl.GetLyricScaleValue() + step));
				immersiveControl.lyricScale = num;
				try
				{
					string path = MonitorFontPath(Screen.FromControl(immersiveWindow).DeviceName);
					Directory.CreateDirectory(Path.GetDirectoryName(path));
					File.WriteAllText(path, num.ToString(CultureInfo.InvariantCulture));
				}
				catch
				{
				}
				immersiveControl.Invalidate();
			}
		}

		private Screen ResolveImmersiveScreen()
		{
			Screen[] allScreens = Screen.AllScreens;
			if (preferredMonitor == "__SECONDARY__")
			{
				return allScreens.FirstOrDefault((Screen screen) => !screen.Primary) ?? Screen.PrimaryScreen;
			}
			if (preferredMonitor == "__FOLLOW__")
			{
				return Screen.FromControl((Control)(((object)FindForm()) ?? ((object)this)));
			}
			return allScreens.FirstOrDefault((Screen screen) => screen.DeviceName == preferredMonitor) ?? Screen.PrimaryScreen ?? Screen.FromControl((Control)(((object)FindForm()) ?? ((object)this)));
		}

		private void ReopenImmersiveIfOpen()
		{
			if (parentPanel != null)
			{
				parentPanel.preferredMonitor = preferredMonitor;
				parentPanel.showFullscreenArtwork = showFullscreenArtwork;
				parentPanel.SavePreferences();
				parentPanel.ReopenImmersiveIfOpen();
			}
			else if (immersiveWindow != null && !immersiveWindow.IsDisposed)
			{
				Form form = immersiveWindow;
				form.Close();
				OpenImmersiveWindow();
			}
		}

		private void ToggleMiniLyrics()
		{
			if (parentPanel != null)
			{
				parentPanel.ToggleMiniLyrics();
				return;
			}
			if (miniWindow != null && !miniWindow.IsDisposed)
			{
				miniWindow.Close();
				return;
			}
			Screen screen = ResolveImmersiveScreen();
			EminenceFloatingWindow window = new EminenceFloatingWindow();
			miniWindow = window;
			window.Text = "Shadow Garden // Floating Lyrics";
			window.StartPosition = FormStartPosition.Manual;
			window.FormBorderStyle = FormBorderStyle.SizableToolWindow;
			window.MinimumSize = new Size(360, 135);
			Size size = ((miniLayout == "Stream") ? new Size(960, 160) : ((miniLayout == "Compact") ? new Size(480, 175) : new Size(660, 240)));
			window.Size = new Size(Math.Min(size.Width, screen.WorkingArea.Width - 20), size.Height);
			window.Location = new Point(screen.WorkingArea.Right - window.Width - 24, screen.WorkingArea.Bottom - window.Height - 24);
			window.TopMost = floatingTopmost;
			window.Opacity = (double)miniOpacity / 100.0;
			window.ClickThrough = miniClickThrough;
			if (miniLocked)
			{
				window.FormBorderStyle = FormBorderStyle.None;
			}
			try
			{
				string path = Path.Combine(settingsFolder, "v81-floating.bounds");
				if (File.Exists(path))
				{
					string[] array = File.ReadAllText(path).Split(',');
					if (array.Length == 4 && int.TryParse(array[0], out var result) && int.TryParse(array[1], out var result2) && int.TryParse(array[2], out var result3) && int.TryParse(array[3], out var result4))
					{
						window.Bounds = EminenceExtras.KeepVisible(new Rectangle(result, result2, Math.Max(360, result3), Math.Max(175, result4)), Screen.AllScreens.Select((Screen d) => d.WorkingArea).ToArray());
					}
				}
			}
			catch
			{
			}
			window.BackColor = bg;
			KaraokeLyricsControl karaokeLyricsControl = (miniControl = new KaraokeLyricsControl(api));
			karaokeLyricsControl.parentPanel = this;
			karaokeLyricsControl.CacheFolder = settingsFolder;
			karaokeLyricsControl.Dock = DockStyle.Fill;
			karaokeLyricsControl.cinematicMode = false;
			karaokeLyricsControl.lyricsFlow = true;
			karaokeLyricsControl.soloMode = true;
			karaokeLyricsControl.showSigil = false;
			karaokeLyricsControl.showLineProgress = false;
			karaokeLyricsControl.focusMode = true;
			karaokeLyricsControl.frameRate = 20;
			karaokeLyricsControl.timer.Interval = 50;
			karaokeLyricsControl.lyricScale = 1.05f;
			karaokeLyricsControl.safeMode = safeMode;
			karaokeLyricsControl.backgroundDim = backgroundDim;
			karaokeLyricsControl.parallelLyrics = parallelLyrics;
			karaokeLyricsControl.showRomaji = showRomaji;
			karaokeLyricsControl.showTranslation = showTranslation;
			CopyRequiemOptions(karaokeLyricsControl);
			karaokeLyricsControl.SetTheme(themePreset, persist: false);
			karaokeLyricsControl.SetTrackIdentity(trackIdentity);
			karaokeLyricsControl.SetTrackHeader(artist, title);
			if (albumArtwork != null)
			{
				karaokeLyricsControl.SetAlbumArtwork(albumArtwork);
			}
			if (document == null)
			{
				karaokeLyricsControl.SetLoading(message);
			}
			else
			{
				karaokeLyricsControl.SetLyrics(document);
			}
			window.Controls.Add(karaokeLyricsControl);
			window.FormClosed += delegate
			{
				try
				{
					if (window.WindowState == FormWindowState.Normal && !string.IsNullOrEmpty(settingsFolder))
					{
						Directory.CreateDirectory(settingsFolder);
						Rectangle bounds = window.Bounds;
						File.WriteAllText(Path.Combine(settingsFolder, "v81-floating.bounds"), bounds.X + "," + bounds.Y + "," + bounds.Width + "," + bounds.Height);
					}
				}
				catch
				{
				}
				if (miniControl != null)
				{
					miniControl.Stop();
					miniControl = null;
				}
				miniWindow = null;
			};
			window.Show();
		}

		private void AddImmersiveToolbar(Form window, KaraokeLyricsControl view)
		{
			if (!immersiveToolbar || sovereignDisplay)
			{
				return;
			}
			Panel strip = new Panel();
			strip.Height = 57;
			strip.Dock = DockStyle.Bottom;
			strip.BackColor = Color.FromArgb(14, 10, 23);
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.Dock = DockStyle.Fill;
			flowLayoutPanel.WrapContents = false;
			flowLayoutPanel.AutoScroll = true;
			flowLayoutPanel.Padding = new Padding(14, 9, 6, 0);
			flowLayoutPanel.BackColor = strip.BackColor;
			Label time = new Label();
			time.AutoSize = true;
			time.Text = "0:00";
			time.Margin = new Padding(18, 10, 18, 0);
			time.ForeColor = Color.FromArgb(235, 213, 159);
			flowLayoutPanel.Controls.Add(time);
			Button button = ImmersiveButton("Close  Esc");
			button.Click += delegate
			{
				window.Close();
			};
			flowLayoutPanel.Controls.Add(button);
			Button button2 = ImmersiveButton("Lyrics +100 ms  [");
			button2.Click += delegate
			{
				AdjustLyricOffset(100);
			};
			flowLayoutPanel.Controls.Add(button2);
			Button button3 = ImmersiveButton("Lyrics -100 ms  ]");
			button3.Click += delegate
			{
				AdjustLyricOffset(-100);
			};
			flowLayoutPanel.Controls.Add(button3);
			Button button4 = ImmersiveButton("Next monitor");
			button4.Click += delegate
			{
				CycleDisplay();
			};
			flowLayoutPanel.Controls.Add(button4);
			Button button5 = ImmersiveButton("Settings");
			button5.Click += delegate
			{
				ShowSettingsHub();
			};
			flowLayoutPanel.Controls.Add(button5);
			Button button6 = ImmersiveButton("Text +");
			button6.Click += delegate
			{
				AdjustImmersiveFont(0.1f);
			};
			flowLayoutPanel.Controls.Add(button6);
			Button button7 = ImmersiveButton("Text -");
			button7.Click += delegate
			{
				AdjustImmersiveFont(-0.1f);
			};
			flowLayoutPanel.Controls.Add(button7);
			strip.Controls.Add(flowLayoutPanel);
			window.Controls.Add(strip);
			strip.SendToBack();
			Point lastCursor = Cursor.Position;
			DateTime lastActivity = DateTime.UtcNow;
			System.Windows.Forms.Timer hide = new System.Windows.Forms.Timer();
			hide.Interval = 250;
			hide.Tick += delegate
			{
				if (window.IsDisposed)
				{
					hide.Stop();
					hide.Dispose();
					return;
				}
				Point position = Cursor.Position;
				if (position != lastCursor && window.Bounds.Contains(position))
				{
					lastActivity = DateTime.UtcNow;
					lastCursor = position;
					strip.Visible = true;
				}
				if (strip.Bounds.Contains(window.PointToClient(position)))
				{
					lastActivity = DateTime.UtcNow;
				}
				if ((DateTime.UtcNow - lastActivity).TotalSeconds > 3.0)
				{
					strip.Visible = false;
				}
				try
				{
					long val = ((api.Player_GetPosition != null) ? api.Player_GetPosition() : 0);
					time.Text = TimeSpan.FromMilliseconds(Math.Max(0L, val)).ToString("mm\\:ss");
				}
				catch
				{
				}
			};
			window.FormClosed += delegate
			{
				hide.Stop();
				hide.Dispose();
			};
			hide.Start();
		}

		private static Button ImmersiveButton(string title)
		{
			Button button = new Button();
			button.AutoSize = true;
			button.Text = title;
			button.Height = 32;
			button.FlatStyle = FlatStyle.Flat;
			button.FlatAppearance.BorderColor = Color.FromArgb(76, 46, 110);
			button.BackColor = Color.FromArgb(28, 19, 42);
			button.ForeColor = Color.FromArgb(232, 220, 248);
			button.Font = new Font("Segoe UI", 9f);
			button.Margin = new Padding(3, 1, 8, 0);
			return button;
		}

		private void OpenImmersiveWindow()
		{
			if (immersiveWindow != null && !immersiveWindow.IsDisposed)
			{
				immersiveWindow.Activate();
				return;
			}
			Form window = new Form();
			immersiveWindow = window;
			window.Text = "Shadow Garden // Beautiful Lyrics";
			window.BackColor = bg;
			window.FormBorderStyle = FormBorderStyle.None;
			window.StartPosition = FormStartPosition.Manual;
			Screen screen = ResolveImmersiveScreen();
			window.Bounds = screen.Bounds;
			window.WindowState = FormWindowState.Normal;
			window.ShowInTaskbar = true;
			window.KeyPreview = true;
			KaraokeLyricsControl view = new KaraokeLyricsControl(api);
			immersiveControl = view;
			view.immersiveWindow = window;
			view.parentPanel = this;
			view.CacheFolder = settingsFolder;
			view.lyricOffsetMs = lyricOffsetMs;
			view.soloMode = soloMode;
			view.enhancedGlow = enhancedGlow;
			view.focusMode = focusMode;
			view.showInstrumental = showInstrumental;
			view.showSigil = showSigil;
			view.atomicEffects = atomicEffects;
			view.frameRate = frameRate;
			if (view.timer != null)
			{
				view.timer.Interval = 1000 / view.frameRate;
			}
			view.highContrast = highContrast;
			view.reduceMotion = reduceMotion;
			view.SetTrackHeader(artist, title);
			if (document != null)
			{
				view.SetLyrics(document);
			}
			else
			{
				view.SetLoading(message);
			}
			view.SourcePickerRequested += delegate
			{
				if (this.SourcePickerRequested != null)
				{
					this.SourcePickerRequested(this, EventArgs.Empty);
				}
			};
			view.ManualLyricsSaved += delegate(LyricsDocument changed)
			{
				if (this.ManualLyricsSaved != null)
				{
					this.ManualLyricsSaved(changed);
				}
			};
			view.Dock = DockStyle.Fill;
			view.preferredMonitor = preferredMonitor;
			view.showFullscreenArtwork = showFullscreenArtwork;
			view.dynamicAlbumBackground = dynamicAlbumBackground;
			view.backgroundEnabled = backgroundEnabled;
			view.backgroundPath = backgroundPath;
			view.perSongTiming = perSongTiming;
			view.trackIdentity = trackIdentity;
			view.lyricsFlow = lyricsFlow;
			view.parallelLyrics = parallelLyrics;
			view.showRomaji = showRomaji;
			view.showTranslation = showTranslation;
			view.audioReactive = audioReactive;
			CopyRequiemOptions(view);
			view.lyricScale = LoadMonitorFont(screen.DeviceName, lyricScale);
			view.safeMode = safeMode;
			view.backgroundDim = backgroundDim;
			view.studioChrome = studioChrome;
			view.repeatLine = false;
			view.themePreset = themePreset;
			view.SetTheme(themePreset, persist: false);
			if (albumArtwork != null)
			{
				view.SetAlbumArtwork(albumArtwork);
			}
			if (showFullscreenArtwork && screen.Bounds.Width >= 900 && !(UsePortraitStage34 && !ShowRecord))
			{
				TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
				tableLayoutPanel.Dock = DockStyle.Fill;
				tableLayoutPanel.BackColor = bg;
				tableLayoutPanel.ColumnCount = 2;
				tableLayoutPanel.RowCount = 1;
				tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, sovereignDisplay ? fullscreenArtPercent : 41));
				tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, sovereignDisplay ? (100 - fullscreenArtPercent) : 59));
				Panel panel = new Panel();
				panel.BackColor = bg;
				panel.Dock = DockStyle.Fill;
				PictureBox pictureBox = (sovereignDisplay ? new SovereignCoverBox() : new PictureBox());
				pictureBox.Dock = DockStyle.Fill;
				pictureBox.Padding = new Padding(45);
				pictureBox.SizeMode = PictureBoxSizeMode.Zoom;
				pictureBox.BackColor = bg;
				if (albumArtwork != null)
				{
					pictureBox.Image = (Image)albumArtwork.Clone();
				}
				else
				{
					try
					{
						string text = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "ShadowGarden_Eclipse_Fallback.png");
						if (File.Exists(text))
						{
							using Image original = Image.FromFile(text);
							pictureBox.Image = new Bitmap(original);
						}
					}
					catch
					{
					}
				}
				immersiveArtPicture = pictureBox;
				Label label = new Label();
				label.AutoSize = false;
				label.Height = 104;
				label.Dock = DockStyle.Bottom;
				label.ForeColor = (sovereignDisplay ? lavender : gold);
				label.BackColor = bg;
				label.TextAlign = ContentAlignment.MiddleCenter;
				label.Font = new Font("Segoe UI Semibold", 15f);
				label.Text = title + "\n" + artist;
				immersiveTrackLabel = label;
				panel.Controls.Add(pictureBox);
				panel.Controls.Add(label);
				tableLayoutPanel.Controls.Add(panel, 0, 0);
				tableLayoutPanel.Controls.Add(view, 1, 0);
				window.Controls.Add(tableLayoutPanel);
			}
			else
			{
				window.Controls.Add(view);
			}
			AddImmersiveToolbar(window, view);
			HookFullscreenActivity(window, view);
			window.KeyDown += delegate(object sender, KeyEventArgs args)
			{
				if (!view.CancelRailGesture(args) && !view.EclipseShortcut(args) && !view.HandleSignatureShortcut(args) && !HandleRequiemShortcut(args))
				{
					if (args.Control && args.KeyCode == Keys.F)
					{
						OpenLyricSearch();
						args.Handled = true;
						args.SuppressKeyPress = true;
					}
					else if (args.KeyCode == Keys.Escape || args.KeyCode == Keys.F11)
					{
						args.Handled = true;
						window.Close();
					}
					else if (args.KeyCode == Keys.OemOpenBrackets)
					{
						AdjustLyricOffset(args.Shift ? 25 : (args.Control ? 250 : 100));
						args.Handled = true;
						args.SuppressKeyPress = true;
					}
					else if (args.KeyCode == Keys.OemCloseBrackets)
					{
						AdjustLyricOffset(args.Shift ? (-25) : (args.Control ? (-250) : (-100)));
						args.Handled = true;
						args.SuppressKeyPress = true;
					}
					else if (args.Control && args.Shift && args.KeyCode == Keys.M)
					{
						CycleDisplay();
						args.Handled = true;
						args.SuppressKeyPress = true;
					}
					else if (args.KeyCode == Keys.A)
					{
						showFullscreenArtwork = !showFullscreenArtwork;
						SavePreferences();
						ReopenImmersiveIfOpen();
						args.Handled = true;
					}
					else if (args.KeyCode == Keys.F)
					{
						focusMode = !focusMode;
						BroadcastOptions();
						SavePreferences();
						args.Handled = true;
					}
					else if (args.KeyCode == Keys.S)
					{
						soloMode = !soloMode;
						BroadcastOptions();
						SavePreferences();
						args.Handled = true;
					}
					else if (args.KeyCode == Keys.R)
					{
						showRomaji = !showRomaji;
						BroadcastOptions();
						SavePreferences();
						args.Handled = true;
					}
					else if (args.KeyCode == Keys.T)
					{
						showTranslation = !showTranslation;
						BroadcastOptions();
						SavePreferences();
						args.Handled = true;
					}
					else if (args.KeyCode == Keys.H)
					{
						ShortcutHelp();
						args.Handled = true;
					}
					else if (args.Control && (args.KeyCode == Keys.Oemplus || args.KeyCode == Keys.Add))
					{
						AdjustImmersiveFont(0.1f);
						args.Handled = true;
					}
					else if (args.Control && (args.KeyCode == Keys.OemMinus || args.KeyCode == Keys.Subtract))
					{
						AdjustImmersiveFont(-0.1f);
						args.Handled = true;
					}
				}
			};
			window.FormClosed += delegate
			{
				if (immersiveControl != null)
				{
					lyricOffsetMs = immersiveControl.lyricOffsetMs;
					enhancedGlow = immersiveControl.enhancedGlow;
					focusMode = immersiveControl.focusMode;
					soloMode = immersiveControl.soloMode;
					highContrast = immersiveControl.highContrast;
					reduceMotion = immersiveControl.reduceMotion;
					showInstrumental = immersiveControl.showInstrumental;
					SavePreferences();
					immersiveControl.immersiveWindow = null;
					immersiveControl.Stop();
					immersiveControl = null;
				}
				if (immersiveArtPicture != null)
				{
					Image image = immersiveArtPicture.Image;
					immersiveArtPicture.Image = null;
					image?.Dispose();
					immersiveArtPicture = null;
				}
				immersiveTrackLabel = null;
				immersiveWindow = null;
				Invalidate();
			};
			window.Show();
			window.Bounds = screen.Bounds;
			window.Activate();
		}

		private float MeasureWord(Graphics g, string value, Font font, StringFormat sf)
		{
			if (string.IsNullOrEmpty(value))
			{
				return 0f;
			}
			string key = font.FontFamily.Name + "|" + font.Size.ToString("0.00", CultureInfo.InvariantCulture) + "|" + (int)font.Style + "|" + g.DpiX.ToString("0", CultureInfo.InvariantCulture) + "|" + value;
			if (wordWidthCache.TryGetValue(key, out var value2))
			{
				return value2;
			}
			value2 = g.MeasureString(value, font, new PointF(0f, 0f), sf).Width;
			if (wordWidthCache.Count > 8000)
			{
				wordWidthCache.Clear();
			}
			wordWidthCache[key] = value2;
			return value2;
		}

		private static StringFormat TypographicFormat()
		{
			StringFormat stringFormat = (StringFormat)StringFormat.GenericTypographic.Clone();
			stringFormat.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
			return stringFormat;
		}

		private static StringFormat CenterFormat()
		{
			StringFormat stringFormat = new StringFormat();
			stringFormat.Alignment = StringAlignment.Center;
			stringFormat.LineAlignment = StringAlignment.Center;
			stringFormat.Trimming = StringTrimming.EllipsisCharacter;
			return stringFormat;
		}

		private static GraphicsPath RoundedRect(RectangleF rect, float radius)
		{
			float num = Math.Min(Math.Min(radius * 2f, rect.Width), rect.Height);
			GraphicsPath graphicsPath = new GraphicsPath();
			if (num <= 1f)
			{
				graphicsPath.AddRectangle(rect);
				return graphicsPath;
			}
			graphicsPath.AddArc(rect.X, rect.Y, num, num, 180f, 90f);
			graphicsPath.AddArc(rect.Right - num, rect.Y, num, num, 270f, 90f);
			graphicsPath.AddArc(rect.Right - num, rect.Bottom - num, num, num, 0f, 90f);
			graphicsPath.AddArc(rect.X, rect.Bottom - num, num, num, 90f, 90f);
			graphicsPath.CloseFigure();
			return graphicsPath;
		}

		private static string FormatTime(long ms)
		{
			if (ms < 0)
			{
				ms = 0L;
			}
			TimeSpan timeSpan = TimeSpan.FromMilliseconds(ms);
			if (timeSpan.TotalHours >= 1.0)
			{
				return $"{(int)timeSpan.TotalHours}:{timeSpan.Minutes:00}:{timeSpan.Seconds:00}";
			}
			return $"{(int)timeSpan.TotalMinutes}:{timeSpan.Seconds:00}";
		}

		private bool TryDrawFlowInterlude(Graphics g, long position)
		{
			flowInterludeCard = (flowInterludePreview = RectangleF.Empty);
			if (g == null || UseSignatureView || !RootView.animatedWordFlow || !RootView.flowInterludes || !lyricsFlow || FlowIsBrowsing)
			{
				return false;
			}
			FlowInterludeTimeline.Frame frame = FlowInterludeTimeline.Sample(document, position);
			if (!frame.Show || frame.NextIndex < 0)
			{
				return false;
			}
			if (!frame.Intro && !showInstrumental)
			{
				return false;
			}
			float lyricsCanvasWidth = LyricsCanvasWidth;
			RectangleF rectangleF = new RectangleF(8f, LyricsTop + 7f, Math.Max(1f, lyricsCanvasWidth - 16f), Math.Max(1f, (float)base.ClientSize.Height - LyricsTop - LyricsBottom - 14f));
			if (rectangleF.Width < 90f || rectangleF.Height < 120f)
			{
				return false;
			}
			bool flag = RootView.memoryMode;
			string s = (flag ? "Next line hidden" : (document.Lines[frame.NextIndex].Text ?? ""));
			float num = Math.Min(620f, rectangleF.Width - 10f);
			float num2 = Math.Max(36f, num - 36f);
			float num3 = Math.Max(14f, Math.Min(FlowFontSize(active: true) * 0.86f, (rectangleF.Width < 300f) ? 24 : 31));
			float num4 = Math.Max(30f, Math.Min(rectangleF.Height - 108f, 160f));
			using StringFormat stringFormat = CenterFormat();
			stringFormat.Trimming = StringTrimming.EllipsisWord;
			Font font = null;
			try
			{
				float num5 = 0f;
				for (int i = 0; i < 8; i++)
				{
					font?.Dispose();
					font = ReadingFont(num3, active: true);
					num5 = g.MeasureString(s, font, new SizeF(num2, 10000f), stringFormat).Height;
					if (num5 <= num4 || num3 <= 14f)
					{
						break;
					}
					num3 = Math.Max(14f, num3 - 2f);
				}
				float num6 = Math.Min(num4, Math.Max(font.GetHeight(g) + 5f, num5));
				float num7 = Math.Min(rectangleF.Height, Math.Max(120f, num6 + 106f));
				float num8 = rectangleF.Top + rectangleF.Height * ((float)readingAnchor / 100f);
				float num9 = Math.Max(rectangleF.Top, Math.Min(rectangleF.Bottom - num7, num8 - num7 * 0.5f));
				flowInterludeCard = new RectangleF(rectangleF.X + (rectangleF.Width - num) * 0.5f, num9, num, num7);
				float num10 = ((num7 < 150f) ? 34 : 43);
				num6 = Math.Min(num6, Math.Max(20f, num7 - num10 - 64f));
				flowInterludePreview = new RectangleF(flowInterludeCard.X + 18f, num9 + num10, num2, num6);
				hits.Clear();
				GraphicsState gstate = g.Save();
				try
				{
					g.SetClip(rectangleF, CombineMode.Intersect);
					float num11 = (reduceMotion ? 1f : LyricTimeline.Clamp01((float)(position - frame.GapStart) / 240f));
					using (GraphicsPath path = RoundedRect(flowInterludeCard, Math.Min(20f, num7 * 0.1f)))
					{
						using LinearGradientBrush brush = new LinearGradientBrush(flowInterludeCard, Color.FromArgb((int)(94f * num11), 41, 31, 63), Color.FromArgb((int)(36f * num11), 19, 13, 30), 90f);
						using Pen pen = new Pen(Color.FromArgb((int)(35f * num11), lavender));
						g.FillPath(brush, path);
						g.DrawPath(pen, path);
					}
					using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(210, lavender)))
					{
						using SolidBrush brush3 = new SolidBrush(flag ? muted : text);
						g.DrawString(frame.Intro ? "UP NEXT" : "TAKE A BREATH", GardenFont((rectangleF.Width < 300f) ? 7.3f : 8.3f, bold: true), brush2, new RectangleF(flowInterludeCard.X + 12f, num9 + 15f, num - 24f, 20f), stringFormat);
						g.DrawString(s, font, brush3, flowInterludePreview, stringFormat);
						string s2 = "NEXT LINE IN " + SignatureLayout.CountdownSeconds(frame.Remaining) + "s";
						g.DrawString(s2, GardenFont(8f, bold: true), brush2, new RectangleF(flowInterludeCard.X + 12f, flowInterludePreview.Bottom + 12f, num - 24f, 20f), stringFormat);
					}
					float num12 = flowInterludeCard.Bottom - 17f;
					float num13 = flowInterludeCard.X + num * 0.5f - 18f;
					for (int j = 0; j < 3; j++)
					{
						float num14 = (reduceMotion ? ((float)((frame.Arrival * 3f >= (float)(j + 1)) ? 1 : 0)) : LyricTimeline.Clamp01(frame.Arrival * 3f - (float)j));
						Color color = Color.FromArgb((int)(55f + num14 * 165f), lavender);
						using SolidBrush brush4 = new SolidBrush(color);
						g.FillEllipse(brush4, num13 + (float)(j * 15), num12, 6f, 6f);
					}
				}
				finally
				{
					g.Restore(gstate);
				}
				if (!flag)
				{
					hits.Add(new LineHit(RectangleF.Intersect(flowInterludePreview, rectangleF), LyricTimeline.VocalStart(document.Lines[frame.NextIndex])));
				}
				DrawFooter(g, position, frame.NextIndex);
				return true;
			}
			finally
			{
				font?.Dispose();
			}
		}

		private void ResetFlowBrowse()
		{
			flowBrowsing = (flowSceneBrowsing = false);
			flowBrowseIndex = -1;
			flowWheelRemainder = 0L;
			flowBrowseResumeBounds = RectangleF.Empty;
		}

		private bool HandleFlowBrowseWheel(MouseEventArgs e)
		{
			if (!FlowBrowseAvailable || e == null || e.Delta == 0 || !FlowBrowseViewport.Contains(e.Location))
			{
				return false;
			}
			Focus();
			flowWheelRemainder += e.Delta;
			int num = (int)Math.Max(-6L, Math.Min(6L, flowWheelRemainder / 120));
			flowWheelRemainder %= 120L;
			if (num == 0)
			{
				return true;
			}
			int num2 = (FlowIsBrowsing ? flowBrowseIndex : FlowSungFocus(ReadPosition()));
			int num3 = Math.Max(0, Math.Min(document.Lines.Count - 1, num2 - num));
			if (num3 != num2)
			{
				flowBrowseIndex = num3;
				flowBrowsing = true;
				Invalidate();
			}
			return true;
		}

		private void FlowResumeFollow()
		{
			flowBrowsing = false;
			flowBrowseIndex = -1;
			flowWheelRemainder = 0L;
			flowBrowseResumeBounds = RectangleF.Empty;
			Invalidate();
		}

		private bool HandleFlowBrowseKey(KeyEventArgs e)
		{
			if (!FlowIsBrowsing || e == null || e.Control || e.Alt || e.Shift || (e.KeyCode != Keys.Home && e.KeyCode != Keys.Escape))
			{
				return false;
			}
			FlowResumeFollow();
			bool handled = (e.SuppressKeyPress = true);
			e.Handled = handled;
			return true;
		}

		private bool FlowBrowseHover(Point point)
		{
			if (FlowIsBrowsing)
			{
				return flowBrowseResumeBounds.Contains(point);
			}
			return false;
		}

		private bool HandleFlowBrowseClick(MouseEventArgs e)
		{
			if (!FlowIsBrowsing || e == null || e.Button != MouseButtons.Left)
			{
				return false;
			}
			if (flowBrowseResumeBounds.Contains(e.Location))
			{
				FlowResumeFollow();
				return true;
			}
			if (!FlowBrowseViewport.Contains(e.Location))
			{
				return false;
			}
			foreach (LineHit hit in hits)
			{
				if (hit.Bounds.Contains(e.Location))
				{
					SeekAudio(RequiemTools.AudioTime(hit.StartMs, lyricOffsetMs, AudioDuration()));
					FlowResumeFollow();
					return true;
				}
			}
			return false;
		}

		private Color FlowBrowseInk(int index, int focus, int live)
		{
			int num = Math.Abs(index - focus);
			int alpha = ((index == live) ? 240 : (num switch
			{
				2 => 132, 
				1 => 184, 
				0 => 222, 
				_ => 84, 
			}));
			return Color.FromArgb(alpha, lavender);
		}

		private void DrawFlowBrowseResume(Graphics g)
		{
			flowBrowseResumeBounds = RectangleF.Empty;
			if (!FlowIsBrowsing)
			{
				return;
			}
			RectangleF flowBrowseViewport = FlowBrowseViewport;
			if (flowBrowseViewport.Width < 90f || flowBrowseViewport.Height < 48f)
			{
				return;
			}
			float num = Math.Min(152f, flowBrowseViewport.Width - 16f);
			float num2 = 31f;
			flowBrowseResumeBounds = new RectangleF(flowBrowseViewport.X + (flowBrowseViewport.Width - num) * 0.5f, flowBrowseViewport.Bottom - num2 - 4f, num, num2);
			using (GraphicsPath path = RoundedRect(flowBrowseResumeBounds, 15f))
			{
				using SolidBrush brush = new SolidBrush(Color.FromArgb(250, panel));
				using Pen pen = new Pen(Color.FromArgb(160, purple), 1f);
				g.FillPath(brush, path);
				g.DrawPath(pen, path);
			}
			RectangleF bounds = flowBrowseResumeBounds;
			bounds.X += 7f;
			bounds.Width -= 14f;
			DrawHeaderText(g, "Back to live  ·  Home", GardenFont(8.4f, bold: true), text, bounds, centered: true);
		}

		private int AudioPosition()
		{
			try
			{
				return (api.Player_GetPosition != null) ? Math.Max(0, api.Player_GetPosition()) : 0;
			}
			catch
			{
				return 0;
			}
		}

		private int AudioDuration()
		{
			try
			{
				return (api.NowPlaying_GetDuration != null) ? Math.Max(0, api.NowPlaying_GetDuration()) : 0;
			}
			catch
			{
				return 0;
			}
		}

		private void PlaybackAction(string action)
		{
			IntPtr intPtr = ((action == "previous") ? api.Player_PlayPreviousTrack : ((action == "next") ? api.Player_PlayNextTrack : api.Player_PlayPause));
			if (intPtr == IntPtr.Zero)
			{
				return;
			}
			try
			{
				PlayerActionDelegate playerActionDelegate = HostApiDelegates.Get<PlayerActionDelegate>(intPtr);
				if (playerActionDelegate() && action != "play")
				{
					RootView.practiceEnabled = false;
				}
				lastRenderedPosition = -1;
				Invalidate();
			}
			catch
			{
				SetStatus("Playback control is unavailable in this MusicBee session.");
			}
		}

		private void DrawStudioText(Graphics g, string value, Font f, Color color, RectangleF bounds)
		{
			using Brush brush = new SolidBrush(color);
			using StringFormat stringFormat = new StringFormat();
			stringFormat.Trimming = StringTrimming.EllipsisCharacter;
			stringFormat.FormatFlags = StringFormatFlags.NoWrap;
			g.DrawString(value, f, brush, bounds, stringFormat);
		}

		private void DrawStudioHeader(Graphics g)
		{
			float num = base.ClientSize.Width;
			RectangleF rect = new RectangleF(16f, 17f, 49f, 49f);
			using (GraphicsPath graphicsPath = RoundedRect(rect, 9f))
			{
				using (Brush brush = new SolidBrush(panelBright))
				{
					g.FillPath(brush, graphicsPath);
				}
				if (albumArtwork != null)
				{
					GraphicsState gstate = g.Save();
					g.SetClip(graphicsPath);
					g.DrawImage(albumArtwork, rect);
					g.Restore(gstate);
				}
				else
				{
					PointF[] points = new PointF[4]
					{
						new PointF(40f, 27f),
						new PointF(49f, 41f),
						new PointF(40f, 56f),
						new PointF(31f, 41f)
					};
					using (Brush brush2 = new SolidBrush(purple))
					{
						g.FillPolygon(brush2, points);
					}
					using Pen pen = new Pen(gold, 1f);
					g.DrawLine(pen, 40, 33, 40, 50);
				}
				using Pen pen2 = new Pen(Color.FromArgb(95, purpleDeep));
				g.DrawPath(pen2, graphicsPath);
			}
			using (Font font = new Font("Segoe UI", 8.5f, FontStyle.Bold))
			{
				using Font font2 = new Font("Segoe UI Semibold", (num < 360f) ? 10f : 12f);
				using Font font3 = new Font("Segoe UI", 9.5f);
				DrawHeaderText(g, (num < 350f) ? "SHADOW GARDEN" : "SHADOW GARDEN  /  LOWLEND", font, goldDeep, new RectangleF(78f, 14f, num - 93f, 14f));
				DrawHeaderText(g, string.IsNullOrWhiteSpace(title) ? "Choose something to play" : title, font2, text, new RectangleF(77f, 31f, num - 92f, 23f));
				DrawHeaderText(g, string.IsNullOrWhiteSpace(artist) ? "KARAOKE / LOWLEND" : artist, font3, lavender, new RectangleF(78f, 55f, num - 93f, 18f));
			}
			string[] array = new string[4] { "search", "fullscreen", "mini", "settings" };
			string[] array2 = ((num < 355f) ? new string[4] { "Find", "Full", "Mini", "Setup" } : new string[4] { "Find lyrics", "Fullscreen", "Mini lyrics", "Settings" });
			float num2 = (num - 35f) / 4f;
			for (int i = 0; i < array.Length; i++)
			{
				DrawStudioButton(g, array[i], array2[i], new RectangleF(16f + (float)i * (num2 + 1f), 82f, num2 - 4f, 26f), primary: false);
			}
			using Pen pen3 = new Pen(Color.FromArgb(75, divider));
			g.DrawLine(pen3, 16f, 117f, num - 16f, 117f);
		}

		private void DrawStudioButton(Graphics g, string name, string label, RectangleF bounds, bool primary)
		{
			studioHits[name] = bounds;
			bool flag = bounds.Contains(mousePosition);
			using (GraphicsPath path = RoundedRect(bounds, Math.Min(12f, bounds.Height / 2f)))
			{
				using Brush brush = new SolidBrush(primary ? purple : (flag ? panelBright : panel));
				using Pen pen = new Pen(Color.FromArgb(flag ? 130 : 60, purpleDeep));
				g.FillPath(brush, path);
				if (!primary)
				{
					g.DrawPath(pen, path);
				}
			}
			switch (name)
			{
			case "play":
			case "previous":
			case "next":
				DrawPlaybackIcon(g, name, bounds, primary ? bg : lavender);
				return;
			}
			using Font font = new Font("Segoe UI", (base.ClientSize.Width < 355) ? 7.3f : 8f);
			using Brush brush2 = new SolidBrush(flag ? text : lavender);
			using StringFormat format = CenterFormat();
			g.DrawString(label, font, brush2, bounds, format);
		}

		private void DrawPlaybackIcon(Graphics g, string name, RectangleF r, Color c)
		{
			float num = r.X + r.Width / 2f;
			float num2 = r.Y + r.Height / 2f;
			using Brush brush = new SolidBrush(c);
			if (name == "play" && IsPlaybackActive())
			{
				g.FillRectangle(brush, num - 5f, num2 - 6f, 3f, 12f);
				g.FillRectangle(brush, num + 2f, num2 - 6f, 3f, 12f);
				return;
			}
			bool flag = name == "previous";
			float num3 = ((!flag) ? 1 : (-1));
			PointF[] points = new PointF[3]
			{
				new PointF(num - 4f * num3, num2 - 6f),
				new PointF(num + 5f * num3, num2),
				new PointF(num - 4f * num3, num2 + 6f)
			};
			g.FillPolygon(brush, points);
			if (name != "play")
			{
				g.FillRectangle(brush, flag ? (num - 7f) : (num + 6f), num2 - 6f, 2f, 12f);
			}
		}

		private void DrawStudioTransport(Graphics g)
		{
			float num = base.ClientSize.Width;
			float num2 = base.ClientSize.Height - 78;
			using (Brush brush = new SolidBrush(Color.FromArgb(247, bg)))
			{
				g.FillRectangle(brush, 0f, num2, num, 78f);
			}
			using (Pen pen = new Pen(Color.FromArgb(65, divider)))
			{
				g.DrawLine(pen, 16f, num2, num - 16f, num2);
			}
			int num3 = AudioDuration();
			int num4 = AudioPosition();
			float num5 = ((num3 > 0) ? Math.Max(0f, Math.Min(1f, (float)num4 / (float)num3)) : 0f);
			studioSeek = new RectangleF(17f, num2 + 10f, num - 34f, 13f);
			using (Pen pen2 = new Pen(panelBright, 3f))
			{
				using Pen pen3 = new Pen(purple, 3f);
				LineCap startCap = (pen2.EndCap = LineCap.Round);
				pen2.StartCap = startCap;
				LineCap startCap2 = (pen3.EndCap = LineCap.Round);
				pen3.StartCap = startCap2;
				g.DrawLine(pen2, studioSeek.Left, num2 + 16f, studioSeek.Right, num2 + 16f);
				if (num5 > 0f)
				{
					g.DrawLine(pen3, studioSeek.Left, num2 + 16f, studioSeek.Left + studioSeek.Width * num5, num2 + 16f);
				}
				if (studioSeek.Contains(mousePosition) && num3 > 0)
				{
					using Brush brush2 = new SolidBrush(gold);
					g.FillEllipse(brush2, studioSeek.Left + studioSeek.Width * num5 - 3.5f, num2 + 12.5f, 7f, 7f);
				}
			}
			using (Font f = new Font("Segoe UI", 7.5f))
			{
				DrawStudioText(g, StudioTools.Clock(num4), f, lavender, new RectangleF(17f, num2 + 29f, 46f, 17f));
				DrawStudioText(g, (num3 > 0) ? StudioTools.Clock(num3) : "LIVE", f, muted, new RectangleF(num - 57f, num2 + 29f, 45f, 17f));
			}
			float num6 = num / 2f;
			DrawStudioButton(g, "previous", "", new RectangleF(num6 - 54f, num2 + 25f, 29f, 27f), primary: false);
			DrawStudioButton(g, "play", "", new RectangleF(num6 - 18f, num2 + 21f, 36f, 35f), primary: true);
			DrawStudioButton(g, "next", "", new RectangleF(num6 + 25f, num2 + 25f, 29f, 27f), primary: false);
			using Font font = new Font("Segoe UI", 7f);
			string text = StudioTools.TimingLabel(document, FindActiveLine(ReadPosition()));
			if (lyricOffsetMs != 0 && num > 345f)
			{
				object obj = text;
				text = string.Concat(obj, "   ", (lyricOffsetMs > 0) ? "+" : "", lyricOffsetMs, "ms");
			}
			using Brush brush3 = new SolidBrush(text.StartsWith("EXACT") ? goldDeep : muted);
			using StringFormat format = CenterFormat();
			g.DrawString(text, font, brush3, new RectangleF(17f, num2 + 59f, num - 34f, 16f), format);
		}

		private bool HandleStudioClick(MouseEventArgs e)
		{
			if (!UseStudioChrome || e.Button != MouseButtons.Left)
			{
				return false;
			}
			if (studioSeek.Contains(e.Location))
			{
				if (seekDragging)
				{
					return true;
				}
				if (skipSeekClick)
				{
					skipSeekClick = false;
					return true;
				}
				int num = AudioDuration();
				if (num > 0)
				{
					SeekAudio(StudioTools.SeekPosition(((float)e.X - studioSeek.Left) / studioSeek.Width, num));
				}
				return true;
			}
			foreach (KeyValuePair<string, RectangleF> studioHit in studioHits)
			{
				if (!studioHit.Value.Contains(e.Location))
				{
					continue;
				}
				string key = studioHit.Key;
				if (key == "commands")
				{
					RootView.OpenCommandPalette();
					return true;
				}
				if (key == "videos")
				{
					RootView.OpenMusicVideos();
					return true;
				}
				if(key=="vault999"){RootView.OpenVault();return true;}
                if(key=="cinema32"){RootView.OpenInfinity(false);return true;}
                if (key=="personal") {RootView.OpenPersonalStudio();return true;}
                if (key == "vinyl" || key == "vinylArt") { ToggleVinyl(); return true; }
                if (key == "nextChorus") { NextChorus(); return true; }
                if (key == "endloop") { RootView.StopPractice("Practice loop off"); return true; }
				if (key == "watchsong")
				{
					RootView.WatchCurrentSong();
					return true;
				}
				if (HandleRequiemAction(key))
				{
					return true;
				}
				switch (key)
				{
				case "search":
					OpenLyricSearch();
					break;
				case "settings":
					RootView.ShowSettingsHub();
					break;
				case "mini":
					RootView.ToggleMiniLyrics();
					break;
				case "fullscreen":
					if (parentPanel != null)
					{
						FindForm()?.Close();
					}
					else
					{
						RootView.OpenImmersiveWindow();
					}
					break;
				default:
					PlaybackAction(key);
					break;
				}
				return true;
			}
			return false;
		}

		private bool StudioHover(Point location)
		{
			string text = "";
			if (UseStudioChrome)
			{
				if (studioSeek.Contains(location) && AudioDuration() > 0)
				{
					text = "Seek in song";
				}
				foreach (KeyValuePair<string, RectangleF> studioHit in studioHits)
				{
					if (studioHit.Value.Contains(location))
					{
						if(studioHit.Key=="vault999"){text="Juice WRLD   /   999 Vault";break;}
                        if(studioHit.Key=="cinema32"){text="GPU Cinema 2.0 • C switches to Live Concert";break;}
                        if (studioHit.Key=="personal") {text="Personal studio · radio, Wrapped, favourites and sleep"; break;}
                        if (studioHit.Key == "vinylArt" || studioHit.Key=="vinyl") { text="Switch vinyl and lyrics (Ctrl+Alt+R)"; break; }
                        if (studioHit.Key == "nextChorus") { text="Next chorus (Ctrl+Alt+C) · Loop chorus (Ctrl+Alt+L)"; break; }
                        if (studioHit.Key == "watchsong")
						{
							text = "Watch the current song from your video folder";
							break;
						}
						text = ((studioHit.Key == "search") ? "Find lyrics (Ctrl+F)" : ((studioHit.Key == "videos") ? "Music videos · YouTube and videos on this PC" : ((studioHit.Key == "play") ? "Play / pause (Space)" : ((studioHit.Key == "replayline") ? "Replay current line with 2-second lead-in (Ctrl+Enter)" : ((studioHit.Key == "loopline") ? "Loop current line (Ctrl+Shift+L)" : ((studioHit.Key == "save") ? "Save moment (Ctrl+M)" : ((studioHit.Key == "commands") ? "Search tools (Ctrl+K)" : studioHit.Key)))))));
					}
				}
			}
			if (UseSignatureView)
			{
				text = SignatureChromeHoverText(location);
				if (SignatureResumeBounds.Contains(location))
				{
					text = "Return to current lyrics";
				}
			}
			if (text != studioHover)
			{
				studioHover = text;
				studioTip.SetToolTip(this, text);
			}
			return text.Length > 0;
		}

		private void OpenLyricSearch()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenLyricSearch();
				return;
			}
			if (lyricSearch != null && !lyricSearch.IsDisposed)
			{
				lyricSearch.Activate();
				return;
			}
			LyricsDocument snapshot = document;
			string identity = trackIdentity;
			Form window = new Form();
			lyricSearch = window;
			window.Text = "Shadow Garden // Find & rehearse";
			window.Size = new Size(760, 560);
			window.MinimumSize = new Size(430, 360);
			window.StartPosition = FormStartPosition.CenterParent;
			window.BackColor = bg;
			window.ForeColor = text;
			window.Font = new Font("Segoe UI", 10f);
			window.Padding = new Padding(18);
			window.KeyPreview = true;
			TextBox search = new TextBox
			{
				Dock = DockStyle.Top,
				BackColor = panelBright,
				ForeColor = text,
				BorderStyle = BorderStyle.FixedSingle,
				AccessibleName = "Search current song lyrics"
			};
			Label hint = new Label
			{
				Dock = DockStyle.Bottom,
				Height = 58,
				ForeColor = lavender,
				Text = "Type a phrase. Enter jumps to a line; Ctrl+L loops it."
			};
			ListBox list = new ListBox
			{
				Dock = DockStyle.Fill,
				BackColor = this.panel,
				ForeColor = text,
				BorderStyle = BorderStyle.None,
				IntegralHeight = false,
				HorizontalScrollbar = true,
				AccessibleName = "Matching lyric lines"
			};
			Panel panel = new Panel();
			panel.Dock = DockStyle.Top;
			panel.Height = 14;
			Panel value = panel;
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.Dock = DockStyle.Bottom;
			flowLayoutPanel.Height = 82;
			flowLayoutPanel.WrapContents = true;
			flowLayoutPanel.AutoScroll = true;
			FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
			CheckBox leadIn = new CheckBox
			{
				Text = "2-second lead-in",
				AutoSize = true,
				ForeColor = lavender,
				AccessibleName = "Search vocal lead-in",
				Margin = new Padding(8, 9, 4, 4)
			};
			window.Controls.Add(list);
			window.Controls.Add(value);
			window.Controls.Add(search);
			window.Controls.Add(flowLayoutPanel2);
			window.Controls.Add(hint);
			List<int> matches = new List<int>();
            HashSet<int> pairs = new HashSet<int>();
			Func<bool> current = () => trackIdentity == identity && object.ReferenceEquals(document, snapshot);
			Func<int> selected = () => (list.SelectedIndex < 0 || list.SelectedIndex >= matches.Count) ? (-1) : matches[list.SelectedIndex];
			Action requireCurrent = delegate
			{
				hint.Text = "The song or lyrics changed. Choose Refresh lyrics to search the current song.";
			};
			Action refill = delegate
			{
				int item = selected();
				matches = StudioTools.FindPassages(snapshot, search.Text, out pairs);
                int duration = AudioDuration();
				list.BeginUpdate();
				list.Items.Clear();
				foreach (int item2 in matches)
				{
					LyricLine lyricLine = snapshot.Lines[item2];
					string display = lyricLine.Text + (pairs.Contains(item2) ? "  /  " + snapshot.Lines[item2 + 1].Text : "");
                    list.Items.Add((snapshot.IsSynced ? (StudioTools.Clock(RequiemTools.AudioTime(lyricLine.StartMs, lyricOffsetMs, duration)) + "   ") : "") + display);
				}
				list.EndUpdate();
				if (list.Items.Count > 0)
				{
					list.SelectedIndex = Math.Max(0, matches.IndexOf(item));
				}
				hint.Text = ((snapshot == null) ? "No lyrics loaded. Refresh after lyrics become available." : ((matches.Count == 0) ? "Try a shorter phrase. Search can span two adjacent lines." : (matches.Count + " matches · " + (snapshot.IsSynced ? "Enter to jump · Ctrl+L to loop · Ctrl+C to copy the match" : "Text only · Copy line is available; jumping needs timed lyrics."))));
			};
			Action jump = delegate
			{
				if (!current())
				{
					requireCurrent();
				}
				else
				{
					int num = selected();
					if (snapshot == null || !snapshot.IsSynced || num < 0)
					{
						hint.Text = "Select a timestamped lyric line to jump.";
					}
					else
					{
						int num2 = RequiemTools.AudioTime(snapshot.Lines[num].StartMs, lyricOffsetMs, AudioDuration());
						if (leadIn.Checked)
						{
							num2 = Math.Max(0, num2 - 2000);
						}
						if (SeekAudio(num2))
						{
                            FollowAfterJump();
							window.Close();
						}
						else
						{
							hint.Text = "MusicBee could not seek this track.";
						}
					}
				}
			};
			Action loop = delegate
			{
				if (!current())
				{
					requireCurrent();
				}
				else
				{
					int num = selected();
					if (snapshot == null || !snapshot.IsSynced || num < 0)
					{
						hint.Text = "Looping needs a selected timestamped line.";
					}
					else
					{
						int last = pairs.Contains(num) ? num + 1 : num;
                        long end = last + 1 < snapshot.Lines.Count ? snapshot.Lines[last + 1].StartMs : snapshot.Lines[last].EndMs;
                        int duration = AudioDuration();
                        bool started = StartPractice(RequiemTools.AudioTime(snapshot.Lines[num].StartMs, lyricOffsetMs, duration),
                            RequiemTools.AudioTime(end, lyricOffsetMs, duration));
                        if (started) FollowAfterJump();
                        hint.Text = started ? "Looping this passage. Escape returns to lyrics." : "This passage has no usable loop range.";
					}
				}
			};
			Action copy = delegate
			{
				if (!current())
				{
					requireCurrent();
				}
				else
				{
					int num = selected();
					if (snapshot != null && num >= 0)
					{
						try
						{
							Clipboard.SetText((snapshot.Lines[num].Text ?? "") + (pairs.Contains(num) ? Environment.NewLine + snapshot.Lines[num + 1].Text : ""));
							hint.Text = "Selected lyric copied.";
						}
						catch (Exception ex)
						{
							hint.Text = "Could not copy: " + ex.Message;
						}
					}
				}
			};
			flowLayoutPanel2.Controls.Add(RequiemButton("Jump to line", jump));
			flowLayoutPanel2.Controls.Add(RequiemButton("Loop line", loop));
			flowLayoutPanel2.Controls.Add(RequiemButton("Copy line", copy));
			flowLayoutPanel2.Controls.Add(RequiemButton("Refresh lyrics", delegate
			{
				snapshot = document;
				identity = trackIdentity;
				refill();
			}));
			flowLayoutPanel2.Controls.Add(leadIn);
			search.TextChanged += delegate
			{
				refill();
			};
			search.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Down && list.Items.Count > 0)
				{
					list.Focus();
					e.SuppressKeyPress = true;
				}
			};
			window.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Escape)
				{
					window.Close();
					e.SuppressKeyPress = true;
				}
				else if (e.KeyCode == Keys.Return && (search.Focused || list.Focused || window.ActiveControl == null))
				{
					jump();
					e.SuppressKeyPress = true;
				}
				else if (e.Control && e.KeyCode == Keys.L)
				{
					loop();
					e.SuppressKeyPress = true;
				}
				else if (e.Control && e.KeyCode == Keys.C && list.Focused)
				{
					copy();
					e.SuppressKeyPress = true;
				}
				else if (e.Control && e.KeyCode == Keys.F)
				{
					search.Focus();
					search.SelectAll();
					e.SuppressKeyPress = true;
				}
			};
			list.DoubleClick += delegate
			{
				jump();
			};
			window.Shown += delegate
			{
				Rectangle workingArea = Screen.FromControl(this).WorkingArea;
				window.Size = new Size(Math.Min(window.Width, workingArea.Width), Math.Min(window.Height, workingArea.Height));
				window.Location = new Point(Math.Max(workingArea.Left, Math.Min(workingArea.Right - window.Width, window.Left)), Math.Max(workingArea.Top, Math.Min(workingArea.Bottom - window.Height, window.Top)));
				search.Focus();
			};
			window.FormClosed += delegate
			{
				lyricSearch = null;
				window.Dispose();
			};
			refill();
			window.Show(FindForm());
		}

		private async void WatchCurrentSong()
		{
			if (parentPanel != null)
			{
				RootView.WatchCurrentSong();
				return;
			}
			if (controlStopped || findingCurrentVideo || string.IsNullOrWhiteSpace(title)) return;
			string song = title, performer = artist, track = trackIdentity, storage = settingsFolder;
			findingCurrentVideo = true;
			try
			{
				Flash("Looking for this song in your video folder…");
				string folder = null;
				string match = await Task.Run(() =>
				{
					folder = ReadVideoFolder(storage);
					return folder == null ? null : VideoMatch.Find(folder, performer, song);
				});
				if (!controlStopped && !IsDisposed) TrackCheckRequested?.Invoke(this, EventArgs.Empty);
				if (controlStopped || IsDisposed || track != trackIdentity || song != title || performer != artist) return;
				if (folder == null)
				{
					OpenMusicVideos();
					Flash("Choose a folder in Videos to find local matches.");
					return;
				}
				if (match == null)
				{
					Flash("No clear local match. Open Videos to browse or search.");
					return;
				}
				OpenMusicVideos();
				Form player = musicVideoWindow;
				if (player == null || player.IsDisposed) return;
				MethodInfo openLocal = player.GetType().GetMethod("OpenLocalVideo", new[] { typeof(string) });
				if (openLocal == null || !(bool)openLocal.Invoke(player, new object[] { match }))
					Flash("The video player couldn’t open the matched file.");
			}
			catch (Exception)
			{
				if (!controlStopped && !IsDisposed) Flash("Couldn’t look up this song. Open Videos to browse your folder.");
			}
			finally { findingCurrentVideo = false; }
		}

		private static string ReadVideoFolder(string storage)
		{
			if (string.IsNullOrWhiteSpace(storage)) return null;
			string path = Path.Combine(storage, "video-library-folder.txt");
			var file = new FileInfo(path);
			if (!file.Exists || file.Length > 4096) return null;
			string folder = File.ReadAllText(path).Trim();
			return string.IsNullOrWhiteSpace(folder) ? null : folder;
		}

		private void OpenMusicVideos()
		{
			if (parentPanel != null)
			{
				RootView.OpenMusicVideos();
			}
			else
			{
				if (controlStopped)
				{
					return;
				}
				if (musicVideoWindow == null || musicVideoWindow.IsDisposed)
				{
					try
					{
						string path = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "ShadowGardenVideo");
						string text = Path.Combine(path, "ShadowGardenVideo.dll");
						if (!File.Exists(text))
						{
							throw new FileNotFoundException("The video player is missing. Reinstall the complete Shadow Garden video package.");
						}
						Assembly assembly = Assembly.LoadFrom(text);
						Type type = assembly.GetType("ShadowGarden.Video.VideoHost", throwOnError: true);
						string text2 = (string.IsNullOrWhiteSpace(settingsFolder) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShadowGarden") : settingsFolder);
						string text3 = ((artist ?? "").Trim() + " " + (title ?? "").Trim()).Trim();
						if (text3.Length > 0)
						{
							text3 += " official music video";
						}
						Form window = (Form)type.GetMethod("Create", BindingFlags.Static | BindingFlags.Public).Invoke(null, new object[3]
						{
							text3,
							text2,
							new Action(PauseMusicForVideo)
						});
						musicVideoWindow = window;
						window.FormClosed += delegate
						{
							if (object.ReferenceEquals(musicVideoWindow, window))
							{
								musicVideoWindow = null;
							}
						};
						Form form = FindForm();
						if (form != null && !form.IsDisposed)
						{
							window.Show(form);
						}
						else
						{
							window.Show();
						}
						return;
					}
					catch (Exception ex)
					{
						if (musicVideoWindow != null)
						{
							musicVideoWindow.Dispose();
							musicVideoWindow = null;
						}
						MessageBox.Show(FindForm(), "The video player could not start.\n\n" + ex.GetBaseException().Message, "Shadow Garden · Music videos", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
						return;
					}
				}
				if (musicVideoWindow.WindowState == FormWindowState.Minimized)
				{
					musicVideoWindow.WindowState = FormWindowState.Normal;
				}
				musicVideoWindow.Activate();
			}
		}

		private void PauseMusicForVideo()
		{
			if (controlStopped)
			{
				return;
			}
			try
			{
				if (api.Player_GetPlayState != null && api.Player_GetPlayState() == PlayState.Playing)
				{
					PlaybackAction("play");
				}
			}
			catch
			{
			}
		}

		private void CloseMusicVideos()
		{
			if (musicVideoWindow == null)
			{
				return;
			}
			Form form = musicVideoWindow;
			musicVideoWindow = null;
			try
			{
				form.Close();
			}
			finally
			{
				form.Dispose();
			}
		}

		private void Flash(string messageText)
		{
			if (parentPanel != null)
			{
				parentPanel.Flash(messageText);
				return;
			}
			flashMessage = messageText;
			flashUntil = Environment.TickCount + 3500;
			Invalidate();
			if (miniControl != null)
			{
				miniControl.Invalidate();
			}
			if (immersiveControl != null)
			{
				immersiveControl.Invalidate();
			}
		}

		private void CopyRequiemOptions(KaraokeLyricsControl view)
		{
			CopySovereignOptions(view);
			view.requiemPreset = requiemPreset;
			view.accentChoice = accentChoice;
			view.customAccentArgb = customAccentArgb;
			view.timelineMarkers = timelineMarkers;
			view.offlineLyrics = offlineLyrics;
			view.lyricOffsetMs = lyricOffsetMs;
			view.miniRequiem = miniRequiem;
			view.miniLayout = miniLayout;
			view.miniNextLine = miniNextLine;
			view.miniFontScale = miniFontScale;
			view.lyricsFlow = lyricsFlow;
			view.alignCenter = alignCenter;
			if (view != miniControl)
			{
				view.lyricScale = lyricScale;
			}
			view.dynamicAlbumBackground = dynamicAlbumBackground;
			view.ApplyRequiemAccent();
			if (view.dynamicAlbumBackground)
			{
				view.ApplyAlbumBackground();
			}
		}

		private void ResetTrackTools()
		{
			if (seekDragging) ClearRailGesture();
			if (practiceWindow != null && !practiceWindow.IsDisposed)
			{
				practiceWindow.Close();
			}
			practiceEnabled = false;
			practiceStart = -1;
			practiceEnd = -1;
			practiceRepeats = 0;
			practiceIdentity = trackIdentity;
			seekDragging = false;
			base.Capture = false;
			flashMessage = "";
			if (parentPanel == null)
			{
				savedMoments = RequiemTools.LoadMoments(settingsFolder, trackIdentity, AudioDuration());
			}
			if (updateNavigator != null)
			{
				updateNavigator();
			}
		}

		private void TickRequiem()
		{
			if (parentPanel != null)
			{
				return;
			}
			int tickCount = Environment.TickCount;
			if (flashMessage.Length > 0 && tickCount - flashUntil >= 0)
			{
				flashMessage = "";
				Invalidate();
				if (immersiveControl != null)
				{
					immersiveControl.Invalidate();
				}
			}
			TickPractice();
			if (updateNavigator != null && tickCount - lastNavigatorTick >= 250)
			{
				lastNavigatorTick = tickCount;
				updateNavigator();
			}
		}

		private bool SeekAudio(int position)
		{
			if (parentPanel != null)
			{
				return parentPanel.SeekAudio(position);
			}
			int num = AudioDuration();
			position = Math.Max(0, (num > 0) ? Math.Min(num, position) : position);
			try
			{
				if (api.Player_SetPosition == null || !api.Player_SetPosition(position))
				{
					return false;
				}
				if (practiceEnabled && (position < practiceStart || position >= practiceEnd))
				{
					StopPractice("");
				}
				lastRenderedPosition = -1;
				Invalidate();
				return true;
			}
			catch
			{
				return false;
			}
		}

		private void MarkPractice(bool end)
		{
			if (parentPanel != null)
			{
				parentPanel.MarkPractice(end);
				return;
			}
			if (AudioDuration() <= 0)
			{
				Flash("This track has no known duration.");
				return;
			}
			if (end)
			{
				practiceEnd = AudioPosition();
			}
			else
			{
				practiceStart = AudioPosition();
			}
			StopPractice("");
			practiceRepeats = (practicePasses = 0);
			practiceIdentity = trackIdentity;
			Flash((end ? "B" : "A") + " set at " + StudioTools.Clock(AudioPosition()));
			if (updatePractice != null)
			{
				updatePractice();
			}
		}

		private bool StartPractice(int start, int end)
		{
			if (parentPanel != null)
			{
				return parentPanel.StartPractice(start, end);
			}
			if (!RequiemTools.ValidRange(start, end, AudioDuration()))
			{
				Flash("Choose A and B at least half a second apart.");
				return false;
			}
			if (api.Player_SetPosition == null)
			{
				return false;
			}
			practiceStart = start;
			practiceEnd = end;
			practiceIdentity = trackIdentity;
			practiceRepeats = 0;
			repeatLine = false;
			PreparePracticePasses();
			try
			{
				practiceEnabled = api.Player_SetPosition(RequiemTools.PreRollStart(start, activePracticePreRoll));
			}
			catch
			{
				practiceEnabled = false;
			}
			if (!practiceEnabled)
			{
				ClearPracticeSet();
			}
			Flash(practiceEnabled ? ("Practice loop on · " + PracticeProgress()) : "MusicBee could not seek this track.");
			return practiceEnabled;
		}

		private void TogglePractice()
		{
			if (parentPanel != null)
			{
				parentPanel.TogglePractice();
			}
			else if (practiceEnabled)
			{
				StopPractice("Practice loop off");
			}
			else
			{
				StartPractice(practiceStart, practiceEnd);
			}
		}

		private void TickPractice()
		{
			if (!practiceEnabled || practiceIdentity != trackIdentity || !IsPlaybackActive() || api.Player_SetPosition == null)
			{
				return;
			}
			if (!RequiemTools.ValidRange(practiceStart, practiceEnd, AudioDuration()))
			{
				StopPractice("");
			}
			else
			{
				if (AudioPosition() < practiceEnd || FinishPracticePass())
				{
					return;
				}
				try
				{
					if (api.Player_SetPosition(RequiemTools.PreRollStart(practiceStart, activePracticePreRoll)))
					{
						practiceRepeats++;
						Invalidate();
						if (immersiveControl != null)
						{
							immersiveControl.Invalidate();
						}
					}
					else
					{
						StopPractice("MusicBee could not repeat this passage.");
					}
				}
				catch
				{
					StopPractice("MusicBee could not repeat this passage.");
				}
			}
		}

		private void LoopSelectedLine(int index)
		{
			if (parentPanel != null)
			{
				parentPanel.LoopSelectedLine(index);
				return;
			}
			if (document == null || !document.IsSynced || index < 0 || index >= document.Lines.Count)
			{
				Flash("This lyric source has no line timestamps.");
				return;
			}
			LyricLine lyricLine = document.Lines[index];
			long lyricTime = ((index + 1 < document.Lines.Count) ? document.Lines[index + 1].StartMs : lyricLine.EndMs);
			StartPractice(RequiemTools.AudioTime(lyricLine.StartMs, lyricOffsetMs, AudioDuration()), RequiemTools.AudioTime(lyricTime, lyricOffsetMs, AudioDuration()));
		}

		private void SaveMoment(int position, string label)
		{
			if (parentPanel != null)
			{
				parentPanel.SaveMoment(position, label);
				return;
			}
			position = Math.Max(0, (AudioDuration() > 0) ? Math.Min(position, AudioDuration()) : position);
			List<SavedMoment> list = savedMoments.Where((SavedMoment m) => m.PositionMs != position).ToList();
			if (list.Count >= 128)
			{
				Flash("This song already has 128 saved moments.");
				return;
			}
			list.Add(new SavedMoment
			{
				PositionMs = Math.Max(0, position),
				Label = label
			});
			if (!RequiemTools.SaveMoments(settingsFolder, trackIdentity, list))
			{
				Flash("Could not save this bookmark.");
				return;
			}
			savedMoments = RequiemTools.NormalizeMoments(list, AudioDuration());
			Flash("Saved " + StudioTools.Clock(position));
			if (updateNavigator != null)
			{
				updateNavigator();
			}
		}

		private void SaveCurrentMoment()
		{
			if (parentPanel != null)
			{
				parentPanel.SaveCurrentMoment();
				return;
			}
			int num = FindActiveLine(ReadPosition());
			SaveMoment(AudioPosition(), (document != null && num >= 0) ? document.Lines[num].Text : title);
		}

		private void ApplyRequiemAccent()
		{
			if (!(themePreset == "White on Black"))
			{
				Color color = (purple = ((accentChoice == "Cover") ? RequiemTools.CoverAccent(albumArtwork) : RequiemTools.Accent(accentChoice, customAccentArgb)));
				purplePast = Color.FromArgb((int)((double)(int)color.R * 0.65), (int)((double)(int)color.G * 0.65), (int)((double)(int)color.B * 0.65));
				purpleDeep = Color.FromArgb((int)((double)(int)color.R * 0.32), (int)((double)(int)color.G * 0.32), (int)((double)(int)color.B * 0.32));
				divider = Color.FromArgb((int)((double)(int)color.R * 0.23), (int)((double)(int)color.G * 0.23), (int)((double)(int)color.B * 0.23));
				Invalidate();
			}
		}

		private void ApplyRequiemPreset(string name)
		{
			if (parentPanel != null)
			{
				parentPanel.ApplyRequiemPreset(name);
				return;
			}
			requiemPreset = name;
			studioChrome = true;
			cinematicMode = true;
			lyricsFlow = true;
			focusMode = false;
			soloMode = false;
			reduceMotion = false;
			showSigil = true;
			frameRate = 30;
			safeMode = false;
			lyricScale = 1f;
			dynamicAlbumBackground = true;
			showFullscreenArtwork = true;
			miniClickThrough = false;
			enhancedGlow = true;
			immersiveToolbar = true;
			backgroundDim = 218;
			miniLayout = "Card";
			backgroundEnabled = false;
			alignCenter = true;
			miniOpacity = 95;
			floatingTopmost = true;
			miniRequiem = true;
			if (miniWindow is EminenceFloatingWindow { IsDisposed: false } eminenceFloatingWindow)
			{
				eminenceFloatingWindow.ClickThrough = false;
			}
			SetTheme("Deep Black", persist: false);
			switch (name)
			{
			case "Focus":
				focusMode = true;
				soloMode = true;
				reduceMotion = true;
				showSigil = false;
				lyricScale = 1.15f;
				break;
			case "Cinema":
				lyricScale = 1.2f;
				backgroundDim = 225;
				immersiveToolbar = false;
				break;
			case "Gaming":
				frameRate = 20;
				reduceMotion = true;
				showSigil = false;
				enhancedGlow = false;
				dynamicAlbumBackground = false;
				miniLayout = "Compact";
				break;
			case "Stream":
				miniLayout = "Stream";
				miniOpacity = 100;
				floatingTopmost = true;
				reduceMotion = true;
				showSigil = false;
				break;
			}
			if (timer != null)
			{
				timer.Interval = 1000 / frameRate;
			}
			ApplyAlbumBackground();
			BroadcastOptions();
			SavePreferences();
			ConfigureMiniWindow(open: false);
			ReopenImmersiveIfOpen();
			Flash(name + " preset applied");
		}

		private bool HandleRequiemShortcut(KeyEventArgs e)
		{
			if (HandleSovereignShortcut(e))
			{
				return true;
			}
			if (!e.Control || e.Alt)
			{
				return false;
			}
			if (e.KeyCode == Keys.J)
			{
				RootView.OpenTimeline(momentsOnly: false);
			}
			else if (e.KeyCode == Keys.P)
			{
				RootView.OpenPractice();
			}
			else if (e.KeyCode == Keys.M && !e.Shift)
			{
				RootView.SaveCurrentMoment();
			}
			else
			{
				if (e.KeyCode != Keys.B || !e.Shift)
				{
					return false;
				}
				RootView.OpenTimeline(momentsOnly: true);
			}
			e.Handled = true;
			e.SuppressKeyPress = true;
			return true;
		}

		private bool HandleRequiemAction(string action)
		{
			switch (action)
			{
			case "timeline":
				RootView.OpenTimeline(momentsOnly: false);
				break;
			case "moments":
				RootView.OpenTimeline(momentsOnly: true);
				break;
			case "practice":
				RootView.OpenPractice();
				break;
			case "look":
				RootView.OpenAppearance();
				break;
			case "overlay":
				RootView.OpenOverlayDesigner();
				break;
			case "tools":
				RootView.OpenRequiemMenu(new Point(16, 113));
				break;
			case "markA":
				RootView.MarkPractice(end: false);
				break;
			case "markB":
				RootView.MarkPractice(end: true);
				break;
			case "loop":
				RootView.TogglePractice();
				break;
			case "save":
				RootView.SaveCurrentMoment();
				break;
			default:
				return false;
			}
			return true;
		}

		private void DrawRequiemHeader(Graphics g)
		{
			DrawStudioHeader(g);
			using (Brush brush = new SolidBrush(bg))
			{
				g.FillRectangle(brush, 0, 78, base.ClientSize.Width, 76);
			}
			string[] array = new string[8] { "timeline", "practice", "overlay", "look", "search", "fullscreen", "mini", "tools" };
			string[] array2 = ((base.ClientSize.Width < 360) ? new string[8] { "Lines", "Loop", "Overlay", "Look", "Find", "Full", "Mini", "More" } : new string[8] { "Timeline", "Practice", "Overlay", "Appearance", "Find lyrics", "Fullscreen", "Mini lyrics", "More tools" });
			float num = (float)(base.ClientSize.Width - 35) / 4f;
			for (int i = 0; i < array.Length; i++)
			{
				DrawStudioButton(g, array[i], array2[i], new RectangleF(16f + (float)(i % 4) * (num + 1f), 82 + i / 4 * 34, num - 4f, 27f), primary: false);
			}
			using (Pen pen = new Pen(Color.FromArgb(75, divider)))
			{
				g.DrawLine(pen, 16, 152, base.ClientSize.Width - 16, 152);
			}
			studioHits.Remove("settings");
		}

		private void DrawRequiemTransport(Graphics g)
		{
			float num = base.ClientSize.Width;
			float num2 = base.ClientSize.Height - 112;
			using (Brush brush = new SolidBrush(Color.FromArgb(247, bg)))
			{
				g.FillRectangle(brush, 0f, num2, num, 112f);
			}
			using (Pen pen = new Pen(Color.FromArgb(75, divider)))
			{
				g.DrawLine(pen, 16f, num2, num - 16f, num2);
			}
			int num3 = AudioDuration();
			int num4 = (seekDragging ? seekPreview : AudioPosition());
			studioSeek = new RectangleF(17f, num2 + 9f, num - 34f, 16f);
			float num5 = ((num3 > 0) ? Math.Max(0f, Math.Min(1f, (float)num4 / (float)num3)) : 0f);
			KaraokeLyricsControl rootView = RootView;
			if (num3 > 0 && RequiemTools.ValidRange(rootView.practiceStart, rootView.practiceEnd, num3))
			{
				using Brush brush2 = new SolidBrush(Color.FromArgb(45, purple));
				g.FillRectangle(brush2, studioSeek.Left + studioSeek.Width * (float)rootView.practiceStart / (float)num3, num2 + 5f, studioSeek.Width * (float)(rootView.practiceEnd - rootView.practiceStart) / (float)num3, 24f);
			}
			using (Pen pen2 = new Pen(panelBright, 3f))
			{
				using Pen pen3 = new Pen(purple, 3f);
				LineCap lineCap = (pen3.EndCap = LineCap.Round);
				LineCap lineCap3 = (pen3.StartCap = lineCap);
				LineCap startCap = (pen2.EndCap = lineCap3);
				pen2.StartCap = startCap;
				g.DrawLine(pen2, studioSeek.Left, num2 + 17f, studioSeek.Right, num2 + 17f);
				if (num5 > 0f)
				{
					g.DrawLine(pen3, studioSeek.Left, num2 + 17f, studioSeek.Left + studioSeek.Width * num5, num2 + 17f);
				}
			}
			if (timelineMarkers && num3 > 0)
			{
				if (document != null && document.IsSynced)
				{
					using Pen pen4 = new Pen(Color.FromArgb(115, lavender));
					foreach (LyricLine item in document.Lines.Take(250))
					{
						float num6 = studioSeek.Left + studioSeek.Width * (float)RequiemTools.AudioTime(item.StartMs, lyricOffsetMs, num3) / (float)num3;
						g.DrawLine(pen4, num6, num2 + 13f, num6, num2 + 20f);
					}
				}
				using Brush brush3 = new SolidBrush(gold);
				foreach (SavedMoment savedMoment in rootView.savedMoments)
				{
					float num7 = studioSeek.Left + studioSeek.Width * (float)savedMoment.PositionMs / (float)num3;
					g.FillEllipse(brush3, num7 - 2f, num2 + 26f, 4f, 4f);
				}
			}
			if (studioSeek.Contains(mousePosition) || seekDragging)
			{
				using Brush brush4 = new SolidBrush(gold);
				g.FillEllipse(brush4, studioSeek.Left + studioSeek.Width * num5 - 4f, num2 + 13f, 8f, 8f);
			}
			using (Font f = new Font("Segoe UI", 7.5f))
			{
				DrawStudioText(g, StudioTools.Clock(num4), f, lavender, new RectangleF(17f, num2 + 39f, 46f, 17f));
				DrawStudioText(g, (num3 > 0) ? StudioTools.Clock(num3) : "LIVE", f, muted, new RectangleF(num - 57f, num2 + 39f, 45f, 17f));
			}
			float num8 = num / 2f;
			DrawStudioButton(g, "previous", "", new RectangleF(num8 - 54f, num2 + 35f, 29f, 27f), primary: false);
			DrawStudioButton(g, "play", "", new RectangleF(num8 - 18f, num2 + 31f, 36f, 35f), primary: true);
			DrawStudioButton(g, "next", "", new RectangleF(num8 + 25f, num2 + 35f, 29f, 27f), primary: false);
			using (Font font = new Font("Segoe UI", 7f))
			{
				using Brush brush5 = new SolidBrush(lavender);
				using StringFormat format = CenterFormat();
				string s = ((rootView.flashMessage.Length > 0) ? rootView.flashMessage : (rootView.practiceEnabled ? ("A/B LOOP  " + StudioTools.Clock(rootView.practiceStart) + " — " + StudioTools.Clock(rootView.practiceEnd) + "  /  " + rootView.practiceRepeats + " repeats") : (StudioTools.TimingLabel(document, FindActiveLine(ReadPosition())) + (offlineLyrics ? "  /  OFFLINE" : ""))));
				g.DrawString(s, font, brush5, new RectangleF(12f, num2 + 68f, num - 24f, 16f), format);
			}
			float num9 = (num - 36f) / 4f;
			string[] array = new string[4] { "markA", "markB", "loop", "save" };
			string[] array2 = new string[4]
			{
				"Set A",
				"Set B",
				rootView.practiceEnabled ? "Loop off" : "Loop A/B",
				"Save moment"
			};
			for (int i = 0; i < 4; i++)
			{
				DrawStudioButton(g, array[i], array2[i], new RectangleF(16f + (float)i * (num9 + 1f), num2 + 87f, num9 - 4f, 21f), primary: false);
			}
			DrawSeekLyricPreview(g);
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left && UseStudioChrome && studioSeek.Contains(e.Location) && AudioDuration() > 0)
			{
				Focus();
				BeginRailGesture(e.X, (ModifierKeys & Keys.Shift) != 0);
            }
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (seekDragging)
            {
                int duration = AudioDuration();
                if (!GestureCurrent(duration)) { ClearRailGesture(); return; }
                seekPreview = PointerTime(e.X, duration);
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (seekDragging && e.Button == MouseButtons.Left) CommitRailGesture(e.X);
		}

		protected override void OnMouseCaptureChanged(EventArgs e)
		{
			base.OnMouseCaptureChanged(e);
			if (!base.Capture && seekDragging) ClearRailGesture();
		}

		private bool HandleRequiemMiniClick(MouseEventArgs e)
		{
			if (!UseRequiemMini || e.Button != MouseButtons.Left)
			{
				return false;
			}
			if (miniLineBounds.Contains(e.Location) && miniLinePosition >= 0)
			{
				SeekAudio(miniLinePosition);
			}
			else if (miniNextBounds.Contains(e.Location) && miniNextPosition >= 0)
			{
				SeekAudio(miniNextPosition);
			}
			return true;
		}

		private void DrawRequiemMini(Graphics g)
		{
			DrawBackground(g);
			miniLineBounds = RectangleF.Empty;
			miniNextBounds = RectangleF.Empty;
			miniLinePosition = -1;
			miniNextPosition = -1;
			float num = base.ClientSize.Width;
			float num2 = base.ClientSize.Height;
			bool flag = miniLayout == "Lyrics";
			bool flag2 = miniLayout == "Compact";
			bool flag3 = miniLayout == "Stream";
			float num3 = 16f;
			float num4 = (flag ? 18 : 75);
			float num5 = Math.Max(40f, num2 - num4 - (float)(miniNextLine ? 43 : 17));
			if (!flag)
			{
				RectangleF rect = (flag3 ? new RectangleF(16f, Math.Max(12f, (num2 - 88f) / 2f), 88f, 88f) : (flag2 ? new RectangleF(14f, 48f, 76f, 76f) : new RectangleF(16f, 14f, 44f, 44f)));
				if (albumArtwork != null)
				{
					using GraphicsPath clip = RoundedRect(rect, 8f);
					GraphicsState gstate = g.Save();
					g.SetClip(clip);
					g.DrawImage(albumArtwork, rect);
					g.Restore(gstate);
				}
				else
				{
					using Brush brush = new SolidBrush(purpleDeep);
					g.FillRectangle(brush, rect);
				}
				if (flag3 || flag2)
				{
					num3 = (flag3 ? 126 : 108);
					num4 = (flag3 ? 46 : 65);
					num5 = Math.Max(38f, num2 - num4 - 32f);
				}
				using (Font f = new Font("Segoe UI Semibold", flag2 ? 8.5f : 9.5f))
				{
					DrawStudioText(g, title, f, text, new RectangleF(flag3 ? 126 : (flag2 ? 108 : 75), flag3 ? 18 : (flag2 ? 34 : 14), Math.Max(20f, num - (float)(flag3 ? 142 : (flag2 ? 124 : 92))), 22f));
				}
				using Font f2 = new Font("Segoe UI", 7.8f);
				DrawStudioText(g, artist, f2, lavender, new RectangleF(flag3 ? 126 : (flag2 ? 108 : 75), flag3 ? (num2 - 25f) : (flag2 ? (num2 - 23f) : 39f), Math.Max(20f, num - (float)(flag3 ? 142 : (flag2 ? 124 : 92))), 18f));
			}
			RectangleF rectangleF = new RectangleF(num3, num4, Math.Max(40f, num - num3 - 16f), num5);
			int num6 = FindActiveLine(ReadPosition());
			if (document != null && document.Lines.Count > 0)
			{
				if (num6 < 0)
				{
					using Font font = new Font("Segoe UI", 14f);
					using Brush brush2 = new SolidBrush(lavender);
					using StringFormat format = CenterFormat();
					g.DrawString("Begins in " + Math.Max(1, (int)Math.Ceiling((double)(document.Lines[0].StartMs - ReadPosition()) / 1000.0)) + "s", font, brush2, rectangleF, format);
				}
				else
				{
					miniLineBounds = rectangleF;
					if (document.IsSynced)
					{
						miniLinePosition = RequiemTools.AudioTime(document.Lines[num6].StartMs, lyricOffsetMs, AudioDuration());
					}
					float suggestedSize = (flag2 ? 17f : (flag3 ? 24f : 22f)) * miniFontScale;
					suggestedSize = FitActiveFlowFont(g, document.Lines[num6], suggestedSize, rectangleF.Width);
					GraphicsState gstate2 = g.Save();
					g.SetClip(rectangleF);
					DrawFlowCurrent(g, document.Lines[num6], ReadPosition(), rectangleF, suggestedSize);
					g.Restore(gstate2);
				}
				if (miniNextLine && !flag2 && !flag3 && num6 + 1 < document.Lines.Count && !RootView.memoryMode)
				{
					int index = Math.Max(0, num6 + 1);
					miniNextBounds = new RectangleF(16f, num2 - 33f, num - 32f, 24f);
					if (document.IsSynced)
					{
						miniNextPosition = RequiemTools.AudioTime(document.Lines[index].StartMs, lyricOffsetMs, AudioDuration());
					}
					using Font f3 = new Font("Segoe UI", 8.5f);
					DrawStudioText(g, "NEXT  " + document.Lines[index].Text, f3, muted, miniNextBounds);
				}
			}
			else
			{
				using Font font2 = new Font("Segoe UI", 12f);
				using Brush brush3 = new SolidBrush(lavender);
				using StringFormat format2 = CenterFormat();
				g.DrawString(string.IsNullOrWhiteSpace(message) ? "Lyrics unavailable" : message, font2, brush3, rectangleF, format2);
			}
			using Pen pen = new Pen(purple, 2f);
			g.DrawLine(pen, 16f, num2 - 4f, num - 16f, num2 - 4f);
		}

		private void ConfigureMiniWindow(bool open)
		{
			if (parentPanel != null)
			{
				parentPanel.ConfigureMiniWindow(open);
				return;
			}
			if (open && (miniWindow == null || miniWindow.IsDisposed))
			{
				ToggleMiniLyrics();
			}
			if (miniWindow != null && !miniWindow.IsDisposed)
			{
				miniWindow.MinimumSize = new Size(360, 135);
				if (miniLayout == "Stream")
				{
					miniWindow.Size = new Size(960, 160);
				}
				else if (miniLayout == "Compact")
				{
					miniWindow.Size = new Size(480, 175);
				}
				else
				{
					miniWindow.Size = new Size(660, 240);
				}
				miniWindow.Bounds = EminenceExtras.KeepVisible(miniWindow.Bounds, Screen.AllScreens.Select((Screen s) => s.WorkingArea).ToArray());
				miniWindow.TopMost = floatingTopmost;
				miniWindow.Opacity = (double)miniOpacity / 100.0;
				if (miniControl != null)
				{
					CopyRequiemOptions(miniControl);
					miniControl.Invalidate();
				}
			}
		}

		private void CloseRequiemWindows()
		{
			Form[] array = new Form[4] { timelineWindow, practiceWindow, appearanceWindow, overlayWindow };
			foreach (Form form in array)
			{
				if (form != null && !form.IsDisposed)
				{
					form.Close();
				}
			}
			updateNavigator = null;
			updatePractice = null;
		}

		private Form RequiemWindow(string caption, Size size)
		{
			Form window = new Form
			{
				Text = "Shadow Garden // " + caption,
				Size = size,
				MinimumSize = new Size(650, 430),
				StartPosition = FormStartPosition.CenterParent,
				BackColor = bg,
				ForeColor = text,
				Padding = new Padding(18),
				Font = new Font("Segoe UI", 9.5f),
				KeyPreview = true,
				AutoScaleMode = AutoScaleMode.Dpi
			};
			window.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Escape)
				{
					window.Close();
					e.SuppressKeyPress = true;
				}
			};
			window.Shown += delegate
			{
				Rectangle workingArea = Screen.FromControl(this).WorkingArea;
				window.MinimumSize = new Size(Math.Min(window.MinimumSize.Width, Math.Max(300, workingArea.Width - 24)), Math.Min(window.MinimumSize.Height, Math.Max(240, workingArea.Height - 24)));
				window.Size = new Size(Math.Min(window.Width, Math.Max(300, workingArea.Width - 24)), Math.Min(window.Height, Math.Max(240, workingArea.Height - 24)));
				window.Location = new Point(Math.Max(workingArea.Left, Math.Min(workingArea.Right - window.Width, window.Left)), Math.Max(workingArea.Top, Math.Min(workingArea.Bottom - window.Height, window.Top)));
			};
			return window;
		}

		private Button RequiemButton(string label, Action click)
		{
			Button button = new Button();
			button.Text = label;
			button.AutoSize = true;
			button.MinimumSize = new Size(108, 32);
			button.Height = 34;
			button.FlatStyle = FlatStyle.Flat;
			button.BackColor = panelBright;
			button.ForeColor = text;
			button.Margin = new Padding(4);
			button.AccessibleName = label;
			button.UseVisualStyleBackColor = false;
			button.Cursor = Cursors.Hand;
			button.AutoEllipsis = true;
			button.Padding = new Padding(6, 2, 6, 2);
			Button button2 = button;
			button2.FlatAppearance.BorderColor = divider;
			button2.FlatAppearance.MouseOverBackColor = Color.FromArgb((panelBright.R * 3 + purple.R) / 4, (panelBright.G * 3 + purple.G) / 4, (panelBright.B * 3 + purple.B) / 4);
			button2.FlatAppearance.MouseDownBackColor = panel;
			button2.Click += delegate
			{
				click();
			};
			return button2;
		}

		private void RequiemTitle(FlowLayoutPanel page, string titleText, string description)
		{
			page.Controls.Add(new Label
			{
				Text = titleText,
				Width = 590,
				Height = 27,
				ForeColor = purple,
				Font = new Font("Segoe UI Semibold", 14f)
			});
			page.Controls.Add(new Label
			{
				Text = description,
				Width = 590,
				Height = 44,
				ForeColor = lavender
			});
		}

		private FlowLayoutPanel RequiemPage(Form window)
		{
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.Dock = DockStyle.Fill;
			flowLayoutPanel.FlowDirection = FlowDirection.TopDown;
			flowLayoutPanel.WrapContents = false;
			flowLayoutPanel.AutoScroll = true;
			flowLayoutPanel.BackColor = bg;
			FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
			window.Controls.Add(flowLayoutPanel2);
			return flowLayoutPanel2;
		}

		private ComboBox RequiemChoice(FlowLayoutPanel page, string labelText, string[] options, string selected, Action<string> change)
		{
			page.Controls.Add(new Label
			{
				Text = labelText,
				Height = 23,
				Width = 570,
				ForeColor = lavender,
				Margin = new Padding(4, 12, 4, 0)
			});
			ComboBox c = new ComboBox
			{
				DropDownStyle = ComboBoxStyle.DropDownList,
				Width = 565,
				BackColor = panelBright,
				ForeColor = text,
				AccessibleName = labelText
			};
			c.Items.AddRange(options);
			c.SelectedItem = (options.Contains(selected) ? selected : options[0]);
			c.SelectedIndexChanged += delegate
			{
				change((string)c.SelectedItem);
			};
			page.Controls.Add(c);
			return c;
		}

		private void RequiemToggle(FlowLayoutPanel page, string labelText, bool value, Action<bool> change)
		{
			CheckBox c = new CheckBox
			{
				Text = labelText,
				Checked = value,
				Width = 580,
				Height = 31,
				ForeColor = lavender
			};
			c.CheckedChanged += delegate
			{
				change(c.Checked);
			};
			page.Controls.Add(c);
		}

		private TrackBar RequiemSlider(FlowLayoutPanel page, string labelText, int min, int max, int value, Action<int> change)
		{
			Label label = new Label
			{
				Text = labelText + ": " + value,
				Height = 26,
				Width = 570,
				ForeColor = lavender,
				Margin = new Padding(4, 12, 4, 0)
			};
			page.Controls.Add(label);
			TrackBar slider = new TrackBar
			{
				Minimum = min,
				Maximum = max,
				Value = Math.Max(min, Math.Min(max, value)),
				Width = 565,
				Height = 42,
				TickStyle = TickStyle.None,
				SmallChange = 1,
				LargeChange = 5,
				AccessibleName = labelText
			};
			slider.Scroll += delegate
			{
				label.Text = labelText + ": " + slider.Value;
				change(slider.Value);
			};
			page.Controls.Add(slider);
			return slider;
		}

		private void OpenRequiemMenu(Point at)
		{
			if (parentPanel != null)
			{
				parentPanel.OpenRequiemMenu(at);
				return;
			}
			ContextMenuStrip menu = CreateOwnedContextMenu();
			AddSovereignMenuItems(menu);
			Action<string, Action> action = delegate(string caption, Action action2)
			{
				ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(caption);
				toolStripMenuItem.Click += delegate
				{
					RunMenuAction(menu, action2);
				};
				menu.Items.Add(toolStripMenuItem);
			};
			action("Full-song timeline  (Ctrl+J)", delegate
			{
				OpenTimeline(momentsOnly: false);
			});
			action("Saved moments  (Ctrl+Shift+B)", delegate
			{
				OpenTimeline(momentsOnly: true);
			});
			action("Save this position  (Ctrl+M)", SaveCurrentMoment);
			action("Practice A/B loop", OpenPractice);
			menu.Items.Add(new ToolStripSeparator());
			action("Appearance and presets", OpenAppearance);
			action("Floating overlay designer", OpenOverlayDesigner);
			ToolStripMenuItem offline = new ToolStripMenuItem("Offline lyrics (skip online lookup)")
			{
				Checked = offlineLyrics,
				CheckOnClick = true
			};
			offline.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					offlineLyrics = offline.Checked;
					BroadcastOptions();
					SavePreferences();
					Flash(offlineLyrics ? "Offline lyrics on" : "Online lyrics lookup enabled");
				});
			};
			menu.Items.Add(offline);
			action("Existing settings, editor and recovery tools", ShowSettingsHub);
			menu.Show(this, at);
		}

		private void OpenTimeline(bool momentsOnly)
		{
			if (parentPanel != null)
			{
				parentPanel.OpenTimeline(momentsOnly);
				return;
			}
			if (timelineWindow != null && !timelineWindow.IsDisposed)
			{
				if (timelineShowsMoments == momentsOnly)
				{
					timelineWindow.Activate();
					return;
				}
				timelineWindow.Close();
			}
			timelineShowsMoments = momentsOnly;
			Form window = RequiemWindow(momentsOnly ? "Saved moments" : "Lyric timeline", new Size(850, 660));
			timelineWindow = window;
			LyricsDocument navDoc = document;
			string navIdentity = trackIdentity;
			List<SavedMoment> navMoments = savedMoments;
			List<int> matches = new List<int>();
			List<SavedMoment> momentRows = new List<SavedMoment>();
			ListBox list = new ListBox
			{
				Dock = DockStyle.Fill,
				BackColor = panel,
				ForeColor = text,
				BorderStyle = BorderStyle.None,
				DrawMode = DrawMode.OwnerDrawFixed,
				ItemHeight = 46,
				IntegralHeight = false,
				AccessibleName = "Song timeline"
			};
			TextBox search = new TextBox
			{
				Dock = DockStyle.Top,
				BackColor = panelBright,
				ForeColor = text,
				BorderStyle = BorderStyle.FixedSingle,
				AccessibleName = "Filter timeline",
				AccessibleDescription = "Filter the song, then use Up and Down to select a result. Enter jumps; Ctrl+Enter loops the selected line."
			};
			Label label = new Label();
			label.Text = (momentsOnly ? "Filter saved moments" : "Filter lyrics by phrase");
			label.Dock = DockStyle.Top;
			label.Height = 25;
			label.ForeColor = lavender;
			Label value = label;
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.Dock = DockStyle.Top;
			flowLayoutPanel.Height = 44;
			flowLayoutPanel.WrapContents = false;
			flowLayoutPanel.AutoScroll = true;
			FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
			CheckBox follow = new CheckBox
			{
				Text = "Follow current line",
				Checked = !momentsOnly,
				AutoSize = true,
				Height = 32,
				ForeColor = lavender,
				Margin = new Padding(4, 10, 8, 4),
				Visible = !momentsOnly
			};
			Label status = new Label
			{
				Dock = DockStyle.Bottom,
				Height = 53,
				ForeColor = lavender
			};
			FlowLayoutPanel actions = new FlowLayoutPanel
			{
				Dock = DockStyle.Bottom,
				Height = (momentsOnly ? 90 : 132),
				WrapContents = true,
				AutoScroll = true
			};
			window.Controls.Add(list);
			window.Controls.Add(flowLayoutPanel2);
			window.Controls.Add(search);
			window.Controls.Add(value);
			window.Controls.Add(actions);
			window.Controls.Add(status);
			flowLayoutPanel2.Controls.Add(follow);
			flowLayoutPanel2.Controls.Add(RequiemButton(momentsOnly ? "Current position" : "Current line", delegate
			{
				search.Text = "";
				if (momentsOnly)
				{
					int num = momentRows.FindLastIndex((SavedMoment m) => m.PositionMs <= AudioPosition());
					if (num >= 0)
					{
						list.SelectedIndex = num;
					}
				}
				else
				{
					follow.Checked = true;
					if (updateNavigator != null)
					{
						updateNavigator();
					}
				}
				list.Focus();
			}));
			flowLayoutPanel2.Controls.Add(RequiemButton("Clear filter", delegate
			{
				search.Text = "";
				search.Focus();
			}));
			Func<bool> current = () => navIdentity == trackIdentity && (momentsOnly || object.ReferenceEquals(navDoc, document));
			Func<int> selected = () => (list.SelectedIndex >= 0 && list.SelectedIndex < matches.Count) ? matches[list.SelectedIndex] : (-1);
			Func<int> selectedTime = delegate
			{
				if (!current() || list.SelectedIndex < 0)
				{
					return -1;
				}
				if (momentsOnly)
				{
					if (list.SelectedIndex >= momentRows.Count)
					{
						return -1;
					}
					return momentRows[list.SelectedIndex].PositionMs;
				}
				int num = selected();
				return (num < 0 || navDoc == null || !navDoc.IsSynced) ? (-1) : RequiemTools.AudioTime(navDoc.Lines[num].StartMs, lyricOffsetMs, AudioDuration());
			};
			Action refreshSelection = null;
			Action refill = delegate
			{
				bool flag = navIdentity == trackIdentity && object.ReferenceEquals(navDoc, document);
				int item = selected();
				int previousMoment = ((list.SelectedIndex >= 0 && list.SelectedIndex < momentRows.Count) ? momentRows[list.SelectedIndex].PositionMs : (-1));
				navDoc = document;
				navIdentity = trackIdentity;
				navMoments = savedMoments;
				list.BeginUpdate();
				list.Items.Clear();
				if (momentsOnly)
				{
					momentRows = savedMoments.Where((SavedMoment m) => m.Label.IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
					foreach (SavedMoment item2 in momentRows)
					{
						list.Items.Add(item2.Label);
					}
				}
				else
				{
					matches = StudioTools.FindLines(document, search.Text);
					foreach (int item3 in matches)
					{
						list.Items.Add(document.Lines[item3].Text);
					}
				}
				list.EndUpdate();
				if (list.Items.Count > 0)
				{
					int num = ((!flag) ? (-1) : (momentsOnly ? momentRows.FindIndex((SavedMoment m) => m.PositionMs == previousMoment) : matches.IndexOf(item)));
					if (num < 0 && !momentsOnly && string.IsNullOrWhiteSpace(search.Text))
					{
						num = matches.IndexOf(FindActiveLine(ReadPosition()));
					}
					list.SelectedIndex = ((num >= 0) ? num : 0);
				}
				if (refreshSelection != null)
				{
					refreshSelection();
				}
			};
			Action jump = delegate
			{
				int num = selectedTime();
				if (num >= 0)
				{
					SeekAudio(num);
				}
				else
				{
					Flash("This lyric has no seekable timestamp.");
				}
			};
			list.DrawItem += delegate(object sender, DrawItemEventArgs e)
			{
				if (e.Index >= 0 && e.Index < list.Items.Count)
				{
					using (Brush brush = new SolidBrush(((e.State & DrawItemState.Selected) != DrawItemState.None) ? panelBright : panel))
					{
						e.Graphics.FillRectangle(brush, e.Bounds);
					}
					string text = "TEXT";
					string value2 = list.Items[e.Index].ToString();
					bool flag = false;
					bool flag2 = false;
					if (momentsOnly && e.Index < momentRows.Count)
					{
						text = StudioTools.Clock(momentRows[e.Index].PositionMs);
						flag2 = true;
					}
					else if (navDoc != null && e.Index < matches.Count)
					{
						int index = matches[e.Index];
						flag = index == FindActiveLine(ReadPosition());
						if (navDoc.IsSynced)
						{
							text = StudioTools.Clock(RequiemTools.AudioTime(navDoc.Lines[index].StartMs, lyricOffsetMs, AudioDuration()));
						}
						flag2 = savedMoments.Any((SavedMoment m) => Math.Abs((long)m.PositionMs - (long)RequiemTools.AudioTime(navDoc.Lines[index].StartMs, lyricOffsetMs, AudioDuration())) < 300);
					}
					if (flag)
					{
						using Brush brush2 = new SolidBrush(purple);
						e.Graphics.FillRectangle(brush2, e.Bounds.Left, e.Bounds.Top, 3, e.Bounds.Height);
					}
					using (Font f = new Font("Segoe UI", 8.5f))
					{
						DrawStudioText(e.Graphics, text + (flag2 ? "  *" : ""), f, flag ? purple : muted, new RectangleF(e.Bounds.Left + 12, e.Bounds.Top + 13, 86f, 22f));
					}
					using (Font f2 = new Font("Segoe UI", 10.5f))
					{
						DrawStudioText(e.Graphics, value2, f2, flag ? this.text : lavender, new RectangleF(e.Bounds.Left + 99, e.Bounds.Top + 12, Math.Max(1, e.Bounds.Width - 113), 26f));
					}
					e.DrawFocusRectangle();
				}
			};
			List<Button> seekActions = new List<Button>();
			Action<string, Action> action = delegate(string label2, Action click)
			{
				Button button = RequiemButton(label2, click);
				seekActions.Add(button);
				actions.Controls.Add(button);
			};
			action("Jump to line", jump);
			if (!momentsOnly)
			{
				action("Loop selected line", delegate
				{
					if (current())
					{
						LoopSelectedLine(selected());
					}
				});
				action("Save selected", delegate
				{
					int num = selectedTime();
					int num2 = selected();
					if (num >= 0 && num2 >= 0)
					{
						SaveMoment(num, navDoc.Lines[num2].Text);
					}
				});
				action("Set A here", delegate
				{
					int num = selectedTime();
					if (num >= 0)
					{
						StopPractice("");
						practiceStart = num;
						practiceIdentity = trackIdentity;
						Flash("A set at " + StudioTools.Clock(num));
					}
				});
				action("Set B after line", delegate
				{
					int num = selected();
					if (current() && navDoc != null && navDoc.IsSynced && num >= 0)
					{
						practiceEnd = RequiemTools.AudioTime((num + 1 < navDoc.Lines.Count) ? navDoc.Lines[num + 1].StartMs : navDoc.Lines[num].EndMs, lyricOffsetMs, AudioDuration());
						StopPractice("");
						practiceIdentity = trackIdentity;
						Flash("B set at " + StudioTools.Clock(practiceEnd));
					}
				});
				action("Match line to now", delegate
				{
					int num = selected();
					if (current() && navDoc != null && navDoc.IsSynced && num >= 0)
					{
						int num2 = RequiemTools.CalibratedOffset(navDoc.Lines[num].StartMs, AudioPosition());
						AdjustLyricOffset(num2 - lyricOffsetMs);
						Flash("This song's lyric offset is " + num2 + "ms");
					}
				});
			}
			else
			{
				actions.Controls.Add(RequiemButton("Save current position", SaveCurrentMoment));
				actions.Controls.Add(RequiemButton("Delete selected", delegate
				{
					if (current() && list.SelectedIndex >= 0 && list.SelectedIndex < momentRows.Count)
					{
						List<SavedMoment> items = savedMoments.Where((SavedMoment m) => m.PositionMs != momentRows[list.SelectedIndex].PositionMs).ToList();
						if (RequiemTools.SaveMoments(settingsFolder, trackIdentity, items))
						{
							savedMoments = items;
							refill();
						}
						else
						{
							Flash("Could not remove this saved moment.");
						}
					}
				}));
			}
			actions.Controls.Add(RequiemButton("Practice controls", OpenPractice));
			refreshSelection = delegate
			{
				bool enabled = selectedTime() >= 0;
				foreach (Button item4 in seekActions)
				{
					item4.Enabled = enabled;
				}
			};
			updateNavigator = delegate
			{
				if (!window.IsDisposed)
				{
					if (navIdentity != trackIdentity || !object.ReferenceEquals(navDoc, document) || !object.ReferenceEquals(navMoments, savedMoments))
					{
						refill();
					}
					if (follow.Checked && !momentsOnly && document != null)
					{
						int item = FindActiveLine(ReadPosition());
						int num = matches.IndexOf(item);
						if (num >= 0)
						{
							list.SelectedIndex = num;
						}
					}
					status.Text = ((list.Items.Count != 0) ? (title + "  /  " + StudioTools.Clock(AudioPosition()) + "  /  " + list.Items.Count + " " + (momentsOnly ? "saved moments" : "lines") + (practiceEnabled ? "  /  A/B loop active" : "")) : (string.IsNullOrWhiteSpace(search.Text) ? ("No " + (momentsOnly ? "saved moments" : "lyrics") + " loaded for this song.") : "No matches. Try a shorter phrase or clear the filter."));
					Label label2 = status;
					label2.Text = label2.Text + "\n" + ((!momentsOnly && navDoc != null && !navDoc.IsSynced) ? "Text-only lyrics: timestamps are needed to jump or loop." : ("↑ / ↓ selects · Enter jumps" + ((!momentsOnly) ? " · Ctrl+Enter loops" : "") + " · Ctrl+F filters"));
					refreshSelection();
					list.Invalidate();
				}
			};
			search.TextChanged += delegate
			{
				follow.Checked = false;
				refill();
				if (updateNavigator != null)
				{
					updateNavigator();
				}
			};
			follow.CheckedChanged += delegate
			{
				if (follow.Checked && updateNavigator != null)
				{
					updateNavigator();
				}
			};
			list.MouseDown += delegate
			{
				follow.Checked = false;
			};
			list.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
				{
					follow.Checked = false;
				}
			};
			list.SelectedIndexChanged += delegate
			{
				refreshSelection();
			};
			search.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if ((e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) && list.Items.Count > 0)
				{
					follow.Checked = false;
					list.SelectedIndex = Math.Max(0, Math.Min(list.Items.Count - 1, list.SelectedIndex + ((e.KeyCode != Keys.Up) ? 1 : (-1))));
					e.SuppressKeyPress = true;
				}
			};
			list.DoubleClick += delegate
			{
				jump();
			};
			window.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.Control && e.KeyCode == Keys.F)
				{
					search.Focus();
					search.SelectAll();
					e.SuppressKeyPress = true;
				}
				else if (e.KeyCode == Keys.Return && (search.Focused || list.Focused))
				{
					if (e.Control && !momentsOnly)
					{
						if (current() && selectedTime() >= 0)
						{
							LoopSelectedLine(selected());
						}
					}
					else
					{
						jump();
					}
					e.SuppressKeyPress = true;
				}
			};
			window.FormClosed += delegate
			{
				updateNavigator = null;
				timelineWindow = null;
				window.Dispose();
			};
			refill();
			updateNavigator();
			window.Show(FindForm());
			search.Focus();
		}

		private void OpenPractice()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenPractice();
				return;
			}
			if (practiceWindow != null && !practiceWindow.IsDisposed)
			{
				practiceWindow.Activate();
				return;
			}
			Form window = RequiemWindow("A/B practice", new Size(670, 720));
			practiceWindow = window;
			FlowLayoutPanel page = RequiemPage(window);
			RequiemTitle(page, "Repeat the part you want to learn", "A/B uses actual audio time. Add a short lead-in, then repeat the same passage.");
			decimal duration = (decimal)AudioDuration() / 1000m;
			Func<string, int, NumericUpDown> func = delegate(string labelText, int initial)
			{
				page.Controls.Add(new Label
				{
					Text = labelText + " (seconds)",
					Width = 570,
					Height = 24,
					ForeColor = lavender
				});
				NumericUpDown numericUpDown = new NumericUpDown
				{
					Minimum = 0m,
					Maximum = Math.Max(1m, duration),
					DecimalPlaces = 3,
					Increment = 0.100m,
					Value = Math.Min((decimal)Math.Max(0, initial) / 1000m, Math.Max(1m, duration)),
					Width = 565,
					BackColor = panelBright,
					ForeColor = text,
					AccessibleName = labelText
				};
				page.Controls.Add(numericUpDown);
				return numericUpDown;
			};
			NumericUpDown start = func("A — start", (practiceStart >= 0) ? practiceStart : AudioPosition());
			NumericUpDown end = func("B — end", (practiceEnd >= 0) ? practiceEnd : Math.Min(AudioDuration(), AudioPosition() + 5000));
			practiceStart = (int)(start.Value * 1000m);
			practiceEnd = (int)(end.Value * 1000m);
			practiceIdentity = trackIdentity;
			bool refreshing = false;
			start.ValueChanged += delegate
			{
				if (!refreshing)
				{
					practiceStart = (int)(start.Value * 1000m);
					StopPractice("");
					Invalidate();
				}
			};
			end.ValueChanged += delegate
			{
				if (!refreshing)
				{
					practiceEnd = (int)(end.Value * 1000m);
					StopPractice("");
					Invalidate();
				}
			};
			page.Controls.Add(new Label
			{
				Text = "Pass target (0 = unlimited)",
				Width = 570,
				Height = 24,
				ForeColor = lavender
			});
			NumericUpDown goal = new NumericUpDown
			{
				Minimum = 0m,
				Maximum = 100m,
				Value = practicePassGoal,
				Width = 565,
				BackColor = panelBright,
				ForeColor = text,
				AccessibleName = "Practice pass target"
			};
			page.Controls.Add(goal);
			goal.ValueChanged += delegate
			{
				if (!refreshing)
				{
					StopPractice("");
					practicePassGoal = (int)goal.Value;
					SavePreferences();
				}
			};
			updatePractice = delegate
			{
				refreshing = true;
				goal.Value = practicePassGoal;
				start.Value = Math.Max(0m, Math.Min(start.Maximum, (decimal)practiceStart / 1000m));
				end.Value = Math.Max(0m, Math.Min(end.Maximum, (decimal)practiceEnd / 1000m));
				refreshing = false;
			};
			TrackBar leadIn = RequiemSlider(page, "Lead-in milliseconds", 0, 3000, practicePreRoll, delegate(int value)
			{
				StopPractice("");
				practicePreRoll = value;
				SavePreferences();
			});
			Action updateEndpoints = updatePractice;
			updatePractice = delegate
			{
				updateEndpoints();
				leadIn.Value = practicePreRoll;
			};
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.Width = 590;
			flowLayoutPanel.Height = 85;
			flowLayoutPanel.WrapContents = true;
			FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
			page.Controls.Add(flowLayoutPanel2);
			flowLayoutPanel2.Controls.Add(RequiemButton("Set A at playback", delegate
			{
				MarkPractice(end: false);
				start.Value = Math.Max(0m, Math.Min(start.Maximum, (decimal)practiceStart / 1000m));
			}));
			flowLayoutPanel2.Controls.Add(RequiemButton("Set B at playback", delegate
			{
				MarkPractice(end: true);
				end.Value = Math.Max(0m, Math.Min(end.Maximum, (decimal)practiceEnd / 1000m));
			}));
			flowLayoutPanel2.Controls.Add(RequiemButton("Start A/B loop", delegate
			{
				StartPractice((int)(start.Value * 1000m), (int)(end.Value * 1000m));
			}));
			flowLayoutPanel2.Controls.Add(RequiemButton("Stop loop", delegate
			{
				StopPractice("Practice loop off");
			}));
			flowLayoutPanel2.Controls.Add(RequiemButton("Loop current line", delegate
			{
				LoopSelectedLine(FindActiveLine(ReadPosition()));
				updatePractice();
			}));
			page.Controls.Add(RequiemButton("Save / run practice passages", OpenPassageLibrary));
			page.Controls.Add(RequiemButton("Session dashboard", OpenSessionDashboard));
			Label info = new Label
			{
				Width = 590,
				Height = 68,
				ForeColor = lavender
			};
			page.Controls.Add(info);
			System.Windows.Forms.Timer refresh = new System.Windows.Forms.Timer
			{
				Interval = 250
			};
			Action updateInfo = delegate
			{
				updatePractice();
				info.Text = title + "\n" + (practiceEnabled ? "LOOP ON" : "LOOP OFF") + "  /  " + PracticeProgress() + "  /  " + StudioTools.Clock(AudioPosition()) + "\nSeeking outside A/B switches the practice loop off.";
			};
			refresh.Tick += delegate
			{
				updateInfo();
			};
			updateInfo();
			refresh.Start();
			window.FormClosed += delegate
			{
				refresh.Stop();
				refresh.Dispose();
				practiceWindow = null;
				updatePractice = null;
				window.Dispose();
			};
			window.Show(FindForm());
		}

		private void OpenAppearance()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenAppearance();
				return;
			}
			if (appearanceWindow != null && !appearanceWindow.IsDisposed)
			{
				appearanceWindow.Activate();
				return;
			}
			Form window = RequiemWindow("Appearance studio", new Size(680, 750));
			appearanceWindow = window;
			FlowLayoutPanel flowLayoutPanel = RequiemPage(window);
			RequiemTitle(flowLayoutPanel, "Make the whole setup feel like yours", "Presets change the main view and floating layout. Colours keep the dark Shadow Garden base.");
			RequiemChoice(flowLayoutPanel, "Preset", new string[6] { "Sovereign", "Studio", "Focus", "Cinema", "Gaming", "Stream" }, requiemPreset, delegate(string value)
			{
				if (value == "Sovereign")
				{
					ApplySovereignPreset();
				}
				else
				{
					ApplyRequiemPreset(value);
				}
				window.BeginInvoke((MethodInvoker)delegate
				{
					window.Close();
					OpenAppearance();
				});
			});
			RequiemToggle(flowLayoutPanel, "Sovereign display", sovereignDisplay, delegate(bool value)
			{
				sovereignDisplay = value;
				BroadcastOptions();
				SavePreferences();
			});
			RequiemToggle(flowLayoutPanel, "Wide-window song map", songMapEnabled, delegate(bool value)
			{
				songMapEnabled = value;
				BroadcastOptions();
				SavePreferences();
			});
			RequiemToggle(flowLayoutPanel, "Subtle active-word lift", wordLift, delegate(bool value)
			{
				wordLift = value;
				BroadcastOptions();
				SavePreferences();
			});
			flowLayoutPanel.Controls.Add(RequiemButton("Reading and fullscreen studio", OpenReadingStudio));
			RequiemChoice(flowLayoutPanel, "Accent colour", new string[7] { "Lavender", "Ice", "Rose", "Mint", "Amber", "Cover", "Custom" }, accentChoice, delegate(string value)
			{
				accentChoice = value;
				ApplyRequiemAccent();
				BroadcastOptions();
				SavePreferences();
			});
			flowLayoutPanel.Controls.Add(RequiemButton("Pick a custom accent", delegate
			{
				using ColorDialog colorDialog = new ColorDialog
				{
					Color = purple,
					FullOpen = true
				};
				if (colorDialog.ShowDialog(window) == DialogResult.OK)
				{
					customAccentArgb = colorDialog.Color.ToArgb();
					accentChoice = "Custom";
					ApplyRequiemAccent();
					BroadcastOptions();
					SavePreferences();
					window.Close();
					OpenAppearance();
				}
			}));
			RequiemSlider(flowLayoutPanel, "Lyric size percent", 75, 200, (int)(lyricScale * 100f), delegate(int value)
			{
				lyricScale = (float)value / 100f;
				BroadcastOptions();
				SavePreferences();
				Invalidate();
			});
			RequiemSlider(flowLayoutPanel, "Background darkness", 190, 245, backgroundDim, delegate(int value)
			{
				backgroundDim = value;
				BroadcastOptions();
				SavePreferences();
			});
			RequiemToggle(flowLayoutPanel, "Soft background from the current cover", dynamicAlbumBackground, delegate(bool value)
			{
				dynamicAlbumBackground = value;
				ApplyAlbumBackground();
				BroadcastOptions();
				SavePreferences();
			});
			RequiemToggle(flowLayoutPanel, "Center the lyrics (off = left aligned)", alignCenter, delegate(bool value)
			{
				alignCenter = value;
				BroadcastOptions();
				SavePreferences();
				Invalidate();
			});
			RequiemToggle(flowLayoutPanel, "Lyric and bookmark markers on the seek bar", timelineMarkers, delegate(bool value)
			{
				timelineMarkers = value;
				BroadcastOptions();
				SavePreferences();
			});
			RequiemToggle(flowLayoutPanel, "Reduced motion", reduceMotion, delegate(bool value)
			{
				reduceMotion = value;
				BroadcastOptions();
				SavePreferences();
			});
			RequiemChoice(flowLayoutPanel, "Frame rate", new string[3] { "20", "30", "60" }, frameRate.ToString(), delegate(string value)
			{
				frameRate = int.Parse(value);
				if (timer != null)
				{
					timer.Interval = 1000 / frameRate;
				}
				BroadcastOptions();
				SavePreferences();
			});
			window.FormClosed += delegate
			{
				appearanceWindow = null;
				window.Dispose();
			};
			window.Show(FindForm());
		}

		private void OpenOverlayDesigner()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenOverlayDesigner();
				return;
			}
			if (overlayWindow != null && !overlayWindow.IsDisposed)
			{
				overlayWindow.Activate();
				return;
			}
			Form window = RequiemWindow("Floating overlay", new Size(680, 690));
			overlayWindow = window;
			FlowLayoutPanel flowLayoutPanel = RequiemPage(window);
			RequiemTitle(flowLayoutPanel, "Four layouts for your desktop or stream", "Card, clean lyrics, a small cover widget, or a wide strip for an OBS window capture.");
			RequiemChoice(flowLayoutPanel, "Layout", new string[4] { "Card", "Lyrics", "Compact", "Stream" }, miniLayout, delegate(string value)
			{
				miniLayout = value;
				miniRequiem = true;
				BroadcastOptions();
				SavePreferences();
				ConfigureMiniWindow(open: true);
			});
			RequiemSlider(flowLayoutPanel, "Lyric size percent", 75, 150, (int)(miniFontScale * 100f), delegate(int value)
			{
				miniFontScale = (float)value / 100f;
				BroadcastOptions();
				SavePreferences();
			});
			RequiemSlider(flowLayoutPanel, "Window opacity percent", 65, 100, miniOpacity, delegate(int value)
			{
				SetMiniOpacity(value);
			});
			RequiemToggle(flowLayoutPanel, "Show the next lyric on Card and Lyrics layouts", miniNextLine, delegate(bool value)
			{
				miniNextLine = value;
				BroadcastOptions();
				SavePreferences();
			});
			RequiemToggle(flowLayoutPanel, "Always on top", floatingTopmost, delegate(bool value)
			{
				if (floatingTopmost != value)
				{
					ToggleMiniOption("topmost");
				}
			});
			RequiemToggle(flowLayoutPanel, "Click-through (turn off here to click the overlay)", miniClickThrough, delegate(bool value)
			{
				if (miniClickThrough != value)
				{
					ToggleMiniOption("clickThrough");
				}
			});
			RequiemToggle(flowLayoutPanel, "Lock the frame", miniLocked, delegate(bool value)
			{
				if (miniLocked != value)
				{
					ToggleMiniOption("locked");
				}
			});
			flowLayoutPanel.Controls.Add(RequiemButton("Open / refresh preview", delegate
			{
				ConfigureMiniWindow(open: true);
			}));
			flowLayoutPanel.Controls.Add(RequiemButton("Close floating window", delegate
			{
				if (miniWindow != null && !miniWindow.IsDisposed)
				{
					miniWindow.Close();
				}
			}));
			FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel();
			flowLayoutPanel2.Width = 590;
			flowLayoutPanel2.Height = 80;
			flowLayoutPanel2.WrapContents = true;
			FlowLayoutPanel flowLayoutPanel3 = flowLayoutPanel2;
			flowLayoutPanel.Controls.Add(flowLayoutPanel3);
			string[] array = new string[4] { "Top left", "Top right", "Bottom left", "Bottom right" };
			for (int num = 0; num < 4; num++)
			{
				int corner = num;
				flowLayoutPanel3.Controls.Add(RequiemButton(array[num], delegate
				{
					DockMini(corner);
				}));
			}
			flowLayoutPanel.Controls.Add(new Label
			{
				Text = "In OBS, add Window Capture and choose Shadow Garden // Floating Lyrics. The strip has a dark background.",
				Width = 590,
				Height = 52,
				ForeColor = muted
			});
			window.FormClosed += delegate
			{
				overlayWindow = null;
				window.Dispose();
			};
			window.Show(FindForm());
		}

		private ContextMenuStrip CreateOwnedContextMenu()
		{
			SafeContextMenuStrip menu = new SafeContextMenuStrip();
			ownedContextMenus.Add(menu);
			menu.LifetimeReleased += delegate
			{
				ownedContextMenus.Remove(menu);
			};
			return menu;
		}

		private static void RunMenuAction(ContextMenuStrip menu, Action action)
		{
			if (menu is SafeContextMenuStrip safeContextMenuStrip)
			{
				safeContextMenuStrip.RunAction(action);
			}
			else
			{
				action();
			}
		}

		private void DisposeContextMenus()
		{
			foreach (ContextMenuStrip item in new List<ContextMenuStrip>(ownedContextMenus))
			{
				item.Dispose();
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				Stop();
			}
			base.Dispose(disposing);
		}

		private Font GardenFont(float size, bool bold = false)
		{
			string key = size.ToString("0.00", CultureInfo.InvariantCulture) + (bold ? "b" : "r");
			if (sovereignFonts.TryGetValue(key, out var value))
			{
				return value;
			}
			value = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
			sovereignFonts.Add(key, value);
			return value;
		}

		private void CopySovereignOptions(KaraokeLyricsControl view)
		{
			view.sovereignDisplay = sovereignDisplay;
			view.songMapEnabled = songMapEnabled;
			view.wordLift = wordLift;
			view.animatedWordFlow = animatedWordFlow;
			view.wordUnderline = wordUnderline;
			view.flowInterludes = flowInterludes;
			CopyAscensionOptions(view);
			CopySignatureOptions(view);
		}

		private void ResetSovereignTrack()
		{
			mapFollow = true;
			mapStart = 0;
			mapHits.Clear();
			memoryMode = false;
			memoryRevealed = false;
			memoryLine = -1;
			if (timingWindow != null && !timingWindow.IsDisposed)
			{
				timingWindow.Close();
			}
			if (cardWindow != null && !cardWindow.IsDisposed)
			{
				cardWindow.Close();
			}
		}

		private void ReleaseSovereignResources()
		{
			Form[] array = new Form[4] { commandWindow, timingWindow, cardWindow, keyboardWindow };
			foreach (Form form in array)
			{
				if (form != null && !form.IsDisposed)
				{
					form.Close();
				}
			}
			commandWindow = (timingWindow = (cardWindow = (keyboardWindow = null)));
			foreach (Font value in sovereignFonts.Values)
			{
				value.Dispose();
			}
			sovereignFonts.Clear();
		}

		private void RefreshGardenViews()
		{
			KaraokeLyricsControl[] array = new KaraokeLyricsControl[3] { this, miniControl, immersiveControl };
			foreach (KaraokeLyricsControl karaokeLyricsControl in array)
			{
				if (karaokeLyricsControl != null && !karaokeLyricsControl.IsDisposed)
				{
					karaokeLyricsControl.lastRenderedPosition = -1;
					karaokeLyricsControl.Invalidate();
				}
			}
		}

		private void ApplySovereignPreset()
		{
			if (parentPanel != null)
			{
				parentPanel.ApplySovereignPreset();
				return;
			}
			sovereignDisplay = true;
			wordLift = true;
			songMapEnabled = true;
			ApplyRequiemPreset("Studio");
			requiemPreset = "Sovereign";
			frameRate = 60;
			showSigil = false;
			backgroundDim = 220;
			lyricScale = 1.08f;
			if (timer != null)
			{
				timer.Interval = 16;
			}
			BroadcastOptions();
			SavePreferences();
			ReopenImmersiveIfOpen();
			Flash("Sovereign quality preset applied");
		}

		private void ToggleMemoryMode()
		{
			if (parentPanel != null)
			{
				parentPanel.ToggleMemoryMode();
				return;
			}
			if (document == null || !document.IsSynced)
			{
				Flash("Memory practice needs timestamped lyrics.");
				return;
			}
			memoryMode = !memoryMode;
			memoryRevealed = false;
			memoryLine = -1;
			lyricsFlow = true;
			BroadcastOptions();
			RefreshGardenViews();
			Flash(memoryMode ? "Memory practice on · R reveals the line" : "Memory practice off");
		}

		private void RevealMemoryLine()
		{
			if (parentPanel != null)
			{
				parentPanel.RevealMemoryLine();
			}
			else if (memoryMode)
			{
				memoryLine = FindActiveLine(ReadPosition());
				memoryRevealed = true;
				RefreshGardenViews();
			}
		}

		private bool DrawMemoryPrompt(Graphics g, LyricLine line, long position, RectangleF area, float size)
		{
			KaraokeLyricsControl rootView = RootView;
			if (!rootView.memoryMode)
			{
				return false;
			}
			int num = FindActiveLine(position);
			if (num != rootView.memoryLine)
			{
				rootView.memoryLine = num;
				rootView.memoryRevealed = false;
			}
			if (rootView.memoryRevealed)
			{
				return false;
			}
			memoryBounds = area;
			using (StringFormat format = CenterFormat())
			{
				using SolidBrush brush = new SolidBrush(text);
				g.DrawString("Your turn", GardenFont(Math.Max(16f, size * 0.9f), bold: true), brush, new RectangleF(area.X, area.Y, area.Width, Math.Max(30f, area.Height - 28f)), format);
			}
			using (StringFormat format2 = CenterFormat())
			{
				using SolidBrush brush2 = new SolidBrush(lavender);
				g.DrawString("Press R or click to reveal", GardenFont(9.5f), brush2, new RectangleF(area.X, area.Bottom - 28f, area.Width, 25f), format2);
			}
			float num2 = ((line.EndMs > line.StartMs) ? LyricTimeline.Clamp01((float)(position - line.StartMs) / (float)(line.EndMs - line.StartMs)) : 0f);
			float num3 = Math.Min(140f, area.Width * 0.4f);
			float num4 = area.X + (area.Width - num3) / 2f;
			using (Pen pen = new Pen(Color.FromArgb(60, purple), 2f))
			{
				using Pen pen2 = new Pen(purple, 2f);
				g.DrawLine(pen, num4, area.Bottom + 5f, num4 + num3, area.Bottom + 5f);
				if (num2 > 0f)
				{
					g.DrawLine(pen2, num4, area.Bottom + 5f, num4 + num3 * num2, area.Bottom + 5f);
				}
			}
			return true;
		}

		private bool HandleSovereignShortcut(KeyEventArgs e)
		{
			if (HandleSingingShortcut(e))
			{
				return true;
			}
			if (HandleEncoreShortcut(e))
			{
				return true;
			}
			if (HandleAscensionShortcut(e))
			{
				return true;
			}
			if (e.Alt)
			{
				return false;
			}
			if (e.KeyCode == Keys.F1)
			{
				RootView.OpenKeyboardGuide();
			}
			else if (e.Control && e.KeyCode == Keys.Return)
			{
				RootView.ReplayCurrentLine();
			}
			else if (e.Control && e.Shift && e.KeyCode == Keys.L)
			{
				RootView.LoopSelectedLine(RootView.FindActiveLine(RootView.ReadPosition()));
			}
			else if (e.Control && e.KeyCode == Keys.K)
			{
				RootView.OpenCommandPalette();
			}
			else if (e.Control && e.Shift && e.KeyCode == Keys.S)
			{
				if (RootView.UseSignatureView)
				{
					RootView.OpenSignatureShare();
				}
				else
				{
					RootView.OpenLyricCard();
				}
			}
			else if (e.Control && e.Shift && e.KeyCode == Keys.T)
			{
				RootView.OpenTimingCoach();
			}
			else if (e.Control && e.KeyCode == Keys.R)
			{
				RootView.ToggleMemoryMode();
			}
			else
			{
				if (e.Control || e.KeyCode != Keys.R || !RootView.memoryMode)
				{
					return false;
				}
				RootView.RevealMemoryLine();
			}
			e.Handled = true;
			e.SuppressKeyPress = true;
			return true;
		}

		private void ExecuteGardenCommand(string id)
		{
			if (parentPanel != null)
			{
				parentPanel.ExecuteGardenCommand(id);
			}
			else
			{
				if (controlStopped || ExecuteSingingCommand(id) || ExecuteEncoreCommand(id) || ExecuteAscensionCommand(id))
				{
					return;
				}
				switch (id)
				{
				case "videos":
					OpenMusicVideos();
					return;
				case "watchsong":
					WatchCurrentSong();
					return;
				case "replayline":
					ReplayCurrentLine();
					return;
				case "loopline":
					LoopSelectedLine(FindActiveLine(ReadPosition()));
					return;
				case "keyguide":
					OpenKeyboardGuide();
					return;
				case "memory":
					ToggleMemoryMode();
					return;
				case "reveal":
					RevealMemoryLine();
					return;
				case "coach":
					OpenTimingCoach();
					return;
				case "card":
					if (UseSignatureView)
					{
						OpenSignatureShare();
					}
					else
					{
						OpenLyricCard();
					}
					return;
				case "stage":
					OpenPerformanceHub();
					return;
				case "workshop":
					OpenLyricsWorkshop();
					return;
				case "songtools":
					OpenSignatureSongTools();
					return;
				case "signature":
					OpenSignatureStudio();
					return;
				case "about":
					OpenSignatureAbout();
					return;
				case "commands":
					OpenCommandPalette();
					return;
				case "sovereign":
					ApplySovereignPreset();
					return;
				case "gaming":
					ApplyRequiemPreset("Gaming");
					return;
				case "cinema":
					ApplyRequiemPreset("Cinema");
					return;
				case "stream":
					ApplyRequiemPreset("Stream");
					return;
				case "fullscreen":
					OpenImmersiveWindow();
					return;
				case "mini":
					ToggleMiniLyrics();
					return;
				case "search":
					OpenLyricSearch();
					return;
				case "settings":
					ShowSettingsHub();
					return;
				case "offset0":
					CancelTimingPreview();
					AdjustLyricOffset(-lyricOffsetMs);
					Flash("Song timing reset");
					return;
				case "map":
					songMapEnabled = !songMapEnabled;
					break;
				case "legacy":
					sovereignDisplay = !sovereignDisplay;
					ReopenImmersiveIfOpen();
					break;
				case "lift":
					wordLift = !wordLift;
					break;
				case "motion":
					reduceMotion = !reduceMotion;
					break;
				case "offline":
					offlineLyrics = !offlineLyrics;
					Flash(offlineLyrics ? "Offline lyrics on" : "Online lyrics lookup enabled");
					break;
				case "cover":
					accentChoice = "Cover";
					ApplyRequiemAccent();
					break;
				case "lavender":
					accentChoice = "Lavender";
					ApplyRequiemAccent();
					break;
				case "contrast":
					highContrast = !highContrast;
					break;
				default:
					HandleRequiemAction(id);
					return;
				}
				BroadcastOptions();
				SavePreferences();
				RefreshGardenViews();
			}
		}

		private void ReplayCurrentLine()
		{
			if (parentPanel != null)
			{
				parentPanel.ReplayCurrentLine();
				return;
			}
			int i = FindActiveLine(ReadPosition());
			if (document == null || !document.IsSynced || i < 0 || i >= document.Lines.Count)
			{
				Flash("Replay needs lyrics with line timestamps.");
				return;
			}
			for (; i < document.Lines.Count - 1 && LyricTimeline.IsSectionHeading(document.Lines[i].Text); i++)
			{
			}
			int num = RequiemTools.AudioTime(document.Lines[i].StartMs, lyricOffsetMs, AudioDuration());
			int position = Math.Max(0, num - 2000);
			if (SeekAudio(position))
			{
				Flash("Replay line " + (i + 1) + " · 2-second lead-in");
			}
			else
			{
				Flash("MusicBee could not seek this track.");
			}
		}

		private void AddSovereignMenuItems(ContextMenuStrip menu)
		{
			string[] array = new string[6] { "videos", "commands", "sovereign", "memory", "coach", "card" };
			string[] array2 = new string[6] { "Music videos · YouTube & local files", "Command launcher (Ctrl+K)", "Sovereign quality preset", "Sing from memory (Ctrl+R)", "Timing coach (Ctrl+Shift+T)", "Create lyric card (Ctrl+Shift+S)" };
			for (int i = 0; i < array.Length; i++)
			{
				string id = array[i];
				ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(array2[i]);
				if (id == "memory")
				{
					toolStripMenuItem.Checked = RootView.memoryMode;
				}
				toolStripMenuItem.Click += delegate
				{
					RunMenuAction(menu, delegate
					{
						RootView.ExecuteGardenCommand(id);
					});
				};
				menu.Items.Add(toolStripMenuItem);
			}
			AddAscensionMenuItems(menu);
			menu.Items.Add(new ToolStripSeparator());
		}

		private void DrawSovereignButton(Graphics g, string id, string label, RectangleF r, bool primary = false)
		{
			studioHits[id] = r;
			bool flag = r.Contains(mousePosition);
			using (GraphicsPath path = RoundedRect(r, Math.Min(10f, r.Height / 2f)))
			{
				using SolidBrush brush = new SolidBrush(primary ? purple : Color.FromArgb(flag ? 245 : 175, flag ? panelBright : panel));
				using Pen pen = new Pen(Color.FromArgb(flag ? 120 : 50, purple));
				g.FillPath(brush, path);
				if (!primary)
				{
					g.DrawPath(pen, path);
				}
			}
			switch (id)
			{
			case "play":
			case "previous":
			case "next":
				DrawPlaybackIcon(g, id, r, primary ? bg : text);
				break;
			default:
				DrawHeaderText(g, label, GardenFont((base.ClientSize.Width < 380) ? 8.5f : 9.5f), primary ? bg : (flag ? text : lavender), r, centered: true);
				break;
			}
		}

		private void DrawSovereignHeader(Graphics g)
        {
            float num = base.ClientSize.Width;
            if (UseEclipse) {
                if (!ShowRecord && document!=null && !UseSongMap && LyricsTop>0)
                {
                    using var upper=new LinearGradientBrush(new RectangleF(0,0,num,LyricsTop),
                        Color.FromArgb(10,bg),Color.FromArgb(125,bg),90f);
                    g.FillRectangle(upper,0,0,num,LyricsTop);
                }
                EclipseHeader(g);
            }
            else
            {
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(215, bg)))
			{
				g.FillRectangle(brush, 0f, 0f, num, 110f);
			}
			RectangleF rect = new RectangleF(18f, 16f, 54f, 54f);
			using (GraphicsPath clip = RoundedRect(rect, 12f))
			{
				GraphicsState gstate = g.Save();
				g.SetClip(clip);
				if (albumArtwork != null)
				{
					float side = Math.Min(albumArtwork.Width, albumArtwork.Height);
                    g.DrawImage(albumArtwork, rect, new RectangleF((albumArtwork.Width - side) / 2,
                        (albumArtwork.Height - side) / 2, side, side), GraphicsUnit.Pixel);
                }
                else DrawEclipse(g, rect);
                g.Restore(gstate);
			}
			float num2 = 86f;
			DrawHeaderText(g, "SHADOW GARDEN  /  ENCORE", GardenFont(8.5f, bold: true), purple, new RectangleF(num2, 13f, Math.Max(30f, num - num2 - 102f), 16f));
			if (num >= 300f)
			{
				DrawSovereignButton(g, "songtools", "Sync", new RectangleF(num - 84f, 9f, 66f, 22f));
			}
			DrawHeaderText(g, string.IsNullOrWhiteSpace(title) ? "Waiting for a track" : title, GardenFont((num < 380f) ? 14 : 18, bold: true), text, new RectangleF(num2, 30f, num - num2 - 18f, 29f));
			DrawHeaderText(g, string.IsNullOrWhiteSpace(artist) ? "Sovereign / LOWLEND" : artist, GardenFont(10f), lavender, new RectangleF(num2, 59f, num - num2 - 18f, 18f));
			}
            string[] array = new string[5] { "practice", "fullscreen", "videos", "overlay", "commands" };
			string[] array2 = ((num < 560f) ? new string[5] { "Loop", "Full", "Videos", "Float", "More" } : new string[5] { "Practice", "Fullscreen", "Videos", "Floating", "More tools" });
			if (parentPanel != null)
			{
				array2[1] = ((num < 560f) ? "Exit" : "Exit fullscreen");
			}
			if (num >= 420f)
			{
				array = new[] { "practice", "fullscreen", "watchsong", "videos", "overlay", "commands" };
				array2 = new[] { array2[0], array2[1], "Watch", "Videos", array2[3], array2[4] };
			}
			if (RootView.practiceEnabled)
            {
                array[0] = "endloop";
                array2[0] = num < 520 ? "Stop" : "Stop loop";
            }
            if(UseEclipse) { EclipseBar(g,array,array2); return; }
            float num3 = (num - 36f) / array.Length;
			for (int i = 0; i < array.Length; i++)
			{
				DrawSovereignButton(g, array[i], array2[i], new RectangleF(18f + (float)i * num3, 83f, num3 - 5f, 27f), array[i] == "endloop");
			}
			using Pen pen = new Pen(Color.FromArgb(45, purple));
			g.DrawLine(pen, 18f, 118f, num - 18f, 118f);
		}

		private void DrawSovereignTransport(Graphics g)
		{
			float num = base.ClientSize.Width;
			float num2 = base.ClientSize.Height - 108;
			if(!UseEclipse) using (SolidBrush brush = new SolidBrush(Color.FromArgb(247, bg)))
			{
				g.FillRectangle(brush, 0f, num2, num, 108f);
			}
			KaraokeLyricsControl rootView = RootView;
			int num3 = AudioDuration();
			int num4 = (seekDragging ? seekPreview : AudioPosition());
			studioSeek = new RectangleF(20f, num2 + 6f, num - 40f, 20f);
			float num5 = ((num3 > 0) ? LyricTimeline.Clamp01((float)num4 / (float)num3) : 0f);
			if (num3 > 0 && RequiemTools.ValidRange(rootView.practiceStart, rootView.practiceEnd, num3))
			{
				using SolidBrush brush2 = new SolidBrush(Color.FromArgb(45, purple));
				g.FillRectangle(brush2, studioSeek.Left + studioSeek.Width * (float)rootView.practiceStart / (float)num3, num2 + 6f, studioSeek.Width * (float)(rootView.practiceEnd - rootView.practiceStart) / (float)num3, 20f);
			}
			if(UseEclipse) EclipseTrack(g,num3,num5,num2+16);
            else using (Pen pen = new Pen(panelBright, 4f))
			{
				using Pen pen2 = new Pen(purple, 4f);
				LineCap lineCap = (pen2.EndCap = LineCap.Round);
				LineCap lineCap3 = (pen2.StartCap = lineCap);
				LineCap startCap = (pen.EndCap = lineCap3);
				pen.StartCap = startCap;
				g.DrawLine(pen, studioSeek.Left, num2 + 16f, studioSeek.Right, num2 + 16f);
				if (num5 > 0f)
				{
					g.DrawLine(pen2, studioSeek.Left, num2 + 16f, studioSeek.Left + studioSeek.Width * num5, num2 + 16f);
				}
			}
			if (timelineMarkers && num3 > 0)
			{
				if (document != null && document.IsSynced)
				{
					using Pen pen3 = new Pen(Color.FromArgb(75, lavender));
					foreach (LyricLine item in document.Lines.Take(250))
					{
						float num6 = studioSeek.Left + studioSeek.Width * (float)RequiemTools.AudioTime(item.StartMs, lyricOffsetMs, num3) / (float)num3;
						g.DrawLine(pen3, num6, num2 + 13f, num6, num2 + 19f);
					}
				}
				using SolidBrush brush3 = new SolidBrush(gold);
				foreach (SavedMoment savedMoment in rootView.savedMoments)
				{
					float num7 = studioSeek.Left + studioSeek.Width * (float)savedMoment.PositionMs / (float)num3;
					g.FillEllipse(brush3, num7 - 2f, num2 + 26f, 4f, 4f);
				}
			}
			if (seekDragging || studioSeek.Contains(mousePosition))
			{
				using SolidBrush brush4 = new SolidBrush(text);
				g.FillEllipse(brush4, studioSeek.Left + studioSeek.Width * num5 - 5f, num2 + 11f, 10f, 10f);
			}
			float num8 = num/2f;
            if (UseEclipse) EclipsePlayback(g,num8,num2,num3,num4);
            else {
            DrawStudioText(g, StudioTools.Clock(num4), GardenFont(8f), lavender, new RectangleF(20f, num2 + 37f, 50f, 18f));
			DrawStudioText(g, (num3 > 0) ? StudioTools.Clock(num3) : "LIVE", GardenFont(8f), muted, new RectangleF(num - 70f, num2 + 37f, 50f, 18f));
			
			DrawSovereignButton(g, "previous", "", new RectangleF(num8 - 68f, num2 + 30f, 36f, 32f));
			DrawSovereignButton(g, "play", "", new RectangleF(num8 - 23f, num2 + 25f, 46f, 42f), primary: true);
			DrawSovereignButton(g, "next", "", new RectangleF(num8 + 32f, num2 + 30f, 36f, 32f));
			}
            if (num >= (UseEclipse ? 850f : 780f))
			{
				DrawSovereignButton(g, "replayline", "Replay line", new RectangleF(num8 - (UseEclipse?345:306), num2 + 31f, 105f, 31f));
				DrawSovereignButton(g, "loopline", "Loop line", new RectangleF(num8 - (UseEclipse?232:193), num2 + 31f, 105f, 31f));
				DrawSovereignButton(g, "search", "Find lyrics", new RectangleF(num8 + (UseEclipse?127:88), num2 + 31f, 105f, 31f));
				DrawSovereignButton(g, "save", "Save moment", new RectangleF(num8 + (UseEclipse?240:201), num2 + 31f, 105f, 31f));
			}
			string s = ((rootView.flashMessage.Length > 0) ? rootView.flashMessage : (rootView.practiceEnabled ? ("LOOP  " + StudioTools.Clock(rootView.practiceStart) + " — " + StudioTools.Clock(rootView.practiceEnd) + "  ·  " + rootView.PracticeProgress()) : (rootView.memoryMode ? "MEMORY PRACTICE  ·  R TO REVEAL" : (SovereignTimingLabel() + (offlineLyrics ? "  ·  OFFLINE" : "") + ((lyricOffsetMs != 0) ? ("  ·  " + ((lyricOffsetMs > 0) ? "+" : "") + lyricOffsetMs + " ms") : "")))));
			using (StringFormat format = CenterFormat())
			{
				using SolidBrush brush5 = new SolidBrush(lavender);
				if (UseEclipse && rootView.directorOn && rootView.flashMessage.Length==0 && !rootView.memoryMode && !rootView.practiceEnabled && num>=306)
                    DrawDirectorStatus(g,s,new RectangleF(16f,num2+73f,num-32f,25f));
                else g.DrawString(s, GardenFont(7.8f), brush5, new RectangleF(16f, num2 + 73f, num - 32f, 25f), format);
			}
			DrawSeekLyricPreview(g);
		}

		private string SovereignTimingLabel()
		{
			int num = FindActiveLine(ReadPosition());
			LyricLine line = ((document != null && num >= 0 && num < document.Lines.Count) ? document.Lines[num] : null);
			if (!UseAnimatedWordFlow(line))
			{
				return StudioTools.TimingLabel(document, num);
			}
			return "WORD FLOW · ESTIMATED";
		}

		private void DrawSeekLyricPreview(Graphics g) => DrawPhrasePreview(g, false);

		private void DrawSongMap(Graphics g, long position)
		{
			mapHits.Clear();
			mapBounds = RectangleF.Empty;
			if (!UseSongMap)
			{
				return;
			}
			mapBounds = new RectangleF(base.ClientSize.Width - 284, LyricsTop + 12f, 264f, Math.Max(60f, (float)base.ClientSize.Height - LyricsTop - LyricsBottom - 24f));
			using (GraphicsPath path = RoundedRect(mapBounds, 16f))
			{
				using SolidBrush brush = new SolidBrush(Color.FromArgb(215, panel));
				using Pen pen = new Pen(Color.FromArgb(50, purple));
				g.FillPath(brush, path);
				g.DrawPath(pen, path);
			}
			DrawStudioText(g, "SONG MAP", GardenFont(8.5f, bold: true), purple, new RectangleF(mapBounds.X + 16f, mapBounds.Y + 14f, 140f, 20f));
			DrawSovereignButton(r: new RectangleF(mapBounds.Right - 80f, mapBounds.Y + 10f, 64f, 26f), g: g, id: "mapFollow", label: mapFollow ? "Following" : "Follow");
			DrawSovereignButton(g, "mapMode", mapShowsMoments ? "MOMENTS  /  show lyrics" : "LYRICS  /  show moments", new RectangleF(mapBounds.X + 16f, mapBounds.Y + 44f, mapBounds.Width - 32f, 25f));
			if (mapShowsMoments)
			{
				DrawMomentMap(g);
				return;
			}
			if (document == null || document.Lines.Count == 0)
			{
				DrawStudioText(g, "Lyrics appear here when loaded.", GardenFont(9f), lavender, new RectangleF(mapBounds.X + 16f, mapBounds.Y + 56f, 232f, 60f));
				return;
			}
			int num = FindActiveLine(position);
			int num2 = Math.Max(1, (int)((mapBounds.Height - 132f) / 58f));
			int val = Math.Max(0, document.Lines.Count - num2);
			if (mapFollow)
			{
				mapStart = Math.Max(0, Math.Min(val, num - num2 / 3));
			}
			else
			{
				mapStart = Math.Max(0, Math.Min(val, mapStart));
			}
			for (int i = 0; i < num2 && mapStart + i < document.Lines.Count; i++)
			{
				int num3 = mapStart + i;
				LyricLine lyricLine = document.Lines[num3];
				RectangleF rectangleF = new RectangleF(mapBounds.X + 10f, mapBounds.Y + 85f + (float)(i * 58), mapBounds.Width - 20f, 53f);
				mapHits.Add(new MapHit(rectangleF, num3));
				bool flag = num3 == num;
				bool flag2 = rectangleF.Contains(mousePosition);
				if (flag || flag2)
				{
					using GraphicsPath path2 = RoundedRect(rectangleF, 8f);
					using SolidBrush brush2 = new SolidBrush(flag ? Color.FromArgb(55, purple) : panelBright);
					g.FillPath(brush2, path2);
				}
				DrawStudioText(g, (num3 + 1).ToString("00") + "   " + (document.IsSynced ? StudioTools.Clock(RequiemTools.AudioTime(lyricLine.StartMs, lyricOffsetMs, AudioDuration())) : "TEXT"), GardenFont(7.5f, bold: true), flag ? purple : muted, new RectangleF(rectangleF.X + 10f, rectangleF.Y + 5f, rectangleF.Width - 20f, 16f));
				string value = ((RootView.memoryMode && (num3 > num || (flag && !RootView.memoryRevealed))) ? (flag ? "Hidden · press R to reveal" : "Upcoming line hidden") : lyricLine.Text);
				DrawStudioText(g, value, GardenFont(9f, flag), flag ? text : lavender, new RectangleF(rectangleF.X + 10f, rectangleF.Y + 23f, rectangleF.Width - 20f, 25f));
			}
			DrawStudioText(g, mapStart + 1 + "–" + Math.Min(document.Lines.Count, mapStart + num2) + " / " + document.Lines.Count + "  ·  scroll to browse", GardenFont(7.5f), muted, new RectangleF(mapBounds.X + 16f, mapBounds.Bottom - 31f, mapBounds.Width - 32f, 22f));
		}

		private void DrawMomentMap(Graphics g)
		{
			List<SavedMoment> list = RootView.savedMoments;
			if (list.Count == 0)
			{
				DrawStudioText(g, "No saved moments yet.\nCtrl+M saves the current position.", GardenFont(10f), lavender, new RectangleF(mapBounds.X + 16f, mapBounds.Y + 90f, mapBounds.Width - 32f, 100f));
				return;
			}
			int num = list.FindLastIndex((SavedMoment m) => m.PositionMs <= AudioPosition());
			int num2 = Math.Max(1, (int)((mapBounds.Height - 132f) / 58f));
			int val = Math.Max(0, list.Count - num2);
			if (mapFollow)
			{
				mapStart = Math.Max(0, Math.Min(val, num - num2 / 3));
			}
			else
			{
				mapStart = Math.Max(0, Math.Min(val, mapStart));
			}
			for (int num3 = 0; num3 < num2 && mapStart + num3 < list.Count; num3++)
			{
				int num4 = mapStart + num3;
				SavedMoment savedMoment = list[num4];
				RectangleF rectangleF = new RectangleF(mapBounds.X + 10f, mapBounds.Y + 85f + (float)(num3 * 58), mapBounds.Width - 20f, 53f);
				mapHits.Add(new MapHit(rectangleF, num4)
				{
					PositionMs = savedMoment.PositionMs
				});
				bool flag = num4 == num;
				bool flag2 = rectangleF.Contains(mousePosition);
				if (flag || flag2)
				{
					using GraphicsPath path = RoundedRect(rectangleF, 8f);
					using SolidBrush brush = new SolidBrush(flag ? Color.FromArgb(55, purple) : panelBright);
					g.FillPath(brush, path);
				}
				DrawStudioText(g, StudioTools.Clock(savedMoment.PositionMs) + "   SAVED MOMENT", GardenFont(7.5f, bold: true), gold, new RectangleF(rectangleF.X + 10f, rectangleF.Y + 5f, rectangleF.Width - 20f, 16f));
				string value = (RootView.memoryMode ? "Saved moment · lyrics hidden" : savedMoment.Label);
				DrawStudioText(g, value, GardenFont(9f, flag), flag ? text : lavender, new RectangleF(rectangleF.X + 10f, rectangleF.Y + 23f, rectangleF.Width - 20f, 25f));
			}
			DrawStudioText(g, mapStart + 1 + "–" + Math.Min(list.Count, mapStart + num2) + " / " + list.Count + " moments · Ctrl+M to save", GardenFont(7.5f), muted, new RectangleF(mapBounds.X + 16f, mapBounds.Bottom - 31f, mapBounds.Width - 32f, 22f));
		}

		private void DrawSovereignEdges(Graphics g)
        {
            if (!UseSovereign) return;
            float width = LyricsCanvasWidth;
            float bottom = ClientSize.Height - LyricsBottom;
            float available = bottom - LyricsTop;
            if (width <= 0 || available <= 1) return;
            float depth = Math.Min(70, Math.Max(24, available * .12f));
            if(UseEclipse && (ShowRecord || document==null)) return;
            if (UseEclipse)
            {
                // Carry the same fade through the adjoining margins so a moving row fades cleanly.
                if (!FullscreenChromeHidden && !UseSongMap)
                {
                    using var lower=new LinearGradientBrush(new RectangleF(0,bottom,width,LyricsBottom),
                        Color.FromArgb(170,bg),Color.FromArgb(62,bg),90f);
                    g.FillRectangle(lower,0,bottom,width,LyricsBottom);
                }
            }
            depth = Math.Min(depth, available * .3f);
            RectangleF topFade = new RectangleF(0, LyricsTop, width, depth);
            RectangleF bottomFade = new RectangleF(0, bottom - depth, width, depth);
            using (LinearGradientBrush top = new LinearGradientBrush(topFade, Color.FromArgb(UseEclipse?125:224, bg), Color.FromArgb(0, bg), 90f))
            using (LinearGradientBrush tail = new LinearGradientBrush(bottomFade, Color.FromArgb(0, bg), Color.FromArgb(UseEclipse?170:238, bg), 90f))
            {
                g.FillRectangle(top, topFade);
                g.FillRectangle(tail, bottomFade);
            }
        }

private bool HandleSovereignClick(MouseEventArgs e)
		{
			if (e.Button != MouseButtons.Left)
			{
				return false;
			}
			if (UseSovereign)
			{
				string[] array = new string[4] { "replayline", "loopline", "keyguide", "songtools" };
				foreach (string text in array)
				{
					if (studioHits.TryGetValue(text, out var value) && value.Contains(e.Location))
					{
						RootView.ExecuteGardenCommand(text);
						return true;
					}
				}
			}
			if (RootView.memoryMode && !RootView.memoryRevealed && memoryBounds.Contains(e.Location))
			{
				RootView.RevealMemoryLine();
				return true;
			}
			if (UseSongMap && mapBounds.Contains(e.Location))
			{
				if (studioHits.TryGetValue("mapMode", out var value2) && value2.Contains(e.Location))
				{
					RootView.ExecuteGardenCommand("mapmoments");
					return true;
				}
				if (studioHits.TryGetValue("mapFollow", out var value3) && value3.Contains(e.Location))
				{
					mapFollow = true;
					Invalidate();
					return true;
				}
				foreach (MapHit mapHit in mapHits)
				{
					if (mapHit.Bounds.Contains(e.Location))
					{
						if (mapHit.PositionMs >= 0)
						{
							SeekAudio(mapHit.PositionMs);
						}
						else if (document != null && document.IsSynced)
						{
							SeekAudio(RequiemTools.AudioTime(document.Lines[mapHit.Index].StartMs, lyricOffsetMs, AudioDuration()));
						}
						else
						{
							Flash("This source has no timestamps.");
						}
						return true;
					}
				}
				return true;
			}
			return false;
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			if (!controlStopped && !HandleFlowBrowseWheel(e) && !HandleSignatureWheel(e))
			{
				if (UseSongMap && mapBounds.Contains(e.Location) && document != null)
				{
					int num = (mapShowsMoments ? RootView.savedMoments.Count : document.Lines.Count);
					mapFollow = false;
					mapStart = Math.Max(0, Math.Min(num - 1, mapStart - ((e.Delta > 0) ? 3 : (-3))));
					Invalidate();
				}
				else
				{
					base.OnMouseWheel(e);
				}
			}
		}

		private void OpenCommandPalette()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenCommandPalette();
				return;
			}
			if (commandWindow != null && !commandWindow.IsDisposed)
			{
				commandWindow.Activate();
				return;
			}
			Form window = RequiemWindow("Command launcher", new Size(730, 630));
			commandWindow = window;
			window.MinimumSize = new Size(440, 360);
			Label label = new Label();
			label.Text = "What do you want to do?";
			label.Dock = DockStyle.Top;
			label.Height = 43;
			label.Font = new Font("Segoe UI", 18f, FontStyle.Bold);
			label.ForeColor = this.text;
			Label value = label;
			TextBox search = new TextBox
			{
				Dock = DockStyle.Top,
				Font = new Font("Segoe UI", 14f),
				BackColor = panelBright,
				ForeColor = this.text,
				BorderStyle = BorderStyle.FixedSingle,
				AccessibleName = "Search commands"
			};
			Panel panel = new Panel();
			panel.Dock = DockStyle.Top;
			panel.Height = 14;
			Panel value2 = panel;
			FlowLayoutPanel quick = new FlowLayoutPanel
			{
				Dock = DockStyle.Top,
				Height = 44,
				WrapContents = true,
				AccessibleName = "Quick rehearsal actions"
			};
			window.Resize += delegate
			{
				quick.Height = ((window.ClientSize.Width < 570) ? 86 : 44);
			};
			string[] array = new string[3] { "replayline", "loopline", "keyguide" };
			foreach (string text in array)
			{
				string action = text;
				quick.Controls.Add(RequiemButton((text == "replayline") ? "Replay line" : ((text == "loopline") ? "Loop current line" : "Keyboard guide (F1)"), delegate
				{
					window.Close();
					ExecuteGardenCommand(action);
				}));
			}
			ListBox list = new ListBox
			{
				Dock = DockStyle.Fill,
				BackColor = bg,
				ForeColor = this.text,
				BorderStyle = BorderStyle.None,
				DrawMode = DrawMode.OwnerDrawFixed,
				ItemHeight = 65,
				IntegralHeight = false,
				AccessibleName = "Garden commands"
			};
			Label hint = new Label
			{
				Dock = DockStyle.Bottom,
				Height = 36,
				ForeColor = lavender,
				Text = "Type to filter · ↑ / ↓ to select · Enter to run · Esc to close"
			};
			window.Controls.Add(list);
			window.Controls.Add(value2);
			window.Controls.Add(quick);
			window.Controls.Add(search);
			window.Controls.Add(value);
			window.Controls.Add(hint);
			Action refill = delegate
			{
				list.BeginUpdate();
				list.Items.Clear();
				foreach (GardenCommand item in SovereignTools.FindCommands(search.Text))
				{
					list.Items.Add(item);
				}
				if (list.Items.Count > 0)
				{
					list.SelectedIndex = 0;
				}
				list.EndUpdate();
				hint.Text = ((list.Items.Count == 0) ? "No matching command. Try lyrics, loop, colours, timing or export." : (list.Items.Count + " commands · ↑ / ↓ to select · Enter to run · Esc to close"));
			};
			list.DrawItem += delegate(object sender, DrawItemEventArgs e)
			{
				if (e.Index < 0)
				{
					return;
				}
				GardenCommand gardenCommand = (GardenCommand)list.Items[e.Index];
				bool flag = (e.State & DrawItemState.Selected) != 0;
				using (SolidBrush brush = new SolidBrush(bg))
				{
					e.Graphics.FillRectangle(brush, e.Bounds);
				}
				RectangleF rect = new RectangleF(e.Bounds.X + 1, e.Bounds.Y + 2, e.Bounds.Width - 3, e.Bounds.Height - 5);
				if (flag)
				{
					using GraphicsPath path = RoundedRect(rect, 10f);
					using SolidBrush brush2 = new SolidBrush(panelBright);
					e.Graphics.FillPath(brush2, path);
				}
				using (SolidBrush brush3 = new SolidBrush(flag ? this.text : lavender))
				{
					using StringFormat format = new StringFormat
					{
						Trimming = StringTrimming.EllipsisCharacter
					};
					e.Graphics.DrawString(gardenCommand.Title, GardenFont(11f, bold: true), brush3, new RectangleF(rect.X + 14f, rect.Y + 8f, rect.Width - 150f, 24f), format);
				}
				using (SolidBrush brush4 = new SolidBrush(muted))
				{
					using StringFormat format2 = new StringFormat
					{
						Trimming = StringTrimming.EllipsisCharacter
					};
					e.Graphics.DrawString(gardenCommand.Detail, GardenFont(8.7f), brush4, new RectangleF(rect.X + 14f, rect.Y + 34f, rect.Width - 28f, 22f), format2);
				}
				using SolidBrush brush5 = new SolidBrush(purple);
				using StringFormat format3 = new StringFormat
				{
					Alignment = StringAlignment.Far
				};
				e.Graphics.DrawString(gardenCommand.Shortcut, GardenFont(8f), brush5, new RectangleF(rect.Right - 128f, rect.Y + 11f, 113f, 20f), format3);
			};
			Action execute = delegate
			{
				if (list.SelectedItem != null)
				{
					string id = ((GardenCommand)list.SelectedItem).Id;
					window.Close();
					ExecuteGardenCommand(id);
				}
			};
			search.TextChanged += delegate
			{
				refill();
			};
			list.DoubleClick += delegate
			{
				execute();
			};
			KeyEventHandler value3 = delegate(object sender, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Return)
				{
					execute();
					e.SuppressKeyPress = true;
				}
				else if (sender == search && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) && list.Items.Count > 0)
				{
					list.SelectedIndex = Math.Max(0, Math.Min(list.Items.Count - 1, list.SelectedIndex + ((e.KeyCode != Keys.Up) ? 1 : (-1))));
					e.SuppressKeyPress = true;
				}
			};
			search.KeyDown += value3;
			list.KeyDown += value3;
			window.FormClosed += delegate
			{
				if (commandWindow == window)
				{
					commandWindow = null;
				}
			};
			refill();
			window.Show(FindForm());
			search.Focus();
		}

		private void OpenKeyboardGuide()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenKeyboardGuide();
				return;
			}
			if (keyboardWindow != null && !keyboardWindow.IsDisposed)
			{
				keyboardWindow.Activate();
				return;
			}
			Form window = RequiemWindow("Keyboard guide", new Size(800, 670));
			keyboardWindow = window;
			Label label = new Label();
			label.Text = "Your rehearsal shortcuts";
			label.Dock = DockStyle.Top;
			label.Height = 36;
			label.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
			label.ForeColor = text;
			Label value = label;
			Label label2 = new Label();
			label2.Dock = DockStyle.Top;
			label2.Height = 48;
			label2.ForeColor = lavender;
			label2.Text = "Click the lyrics to focus the panel, then use these keys.\nSearch by action or key; the command launcher also provides clickable tools.";
			Label value2 = label2;
			TextBox search = new TextBox
			{
				Dock = DockStyle.Top,
				BackColor = panelBright,
				ForeColor = text,
				BorderStyle = BorderStyle.FixedSingle,
				AccessibleName = "Filter keyboard shortcuts"
			};
			ListBox list = new ListBox
			{
				Dock = DockStyle.Fill,
				BackColor = panel,
				ForeColor = text,
				BorderStyle = BorderStyle.None,
				DrawMode = DrawMode.OwnerDrawFixed,
				ItemHeight = 62,
				IntegralHeight = false,
				AccessibleName = "Keyboard shortcuts"
			};
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.Dock = DockStyle.Bottom;
			flowLayoutPanel.Height = 46;
			FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
			flowLayoutPanel2.Controls.Add(RequiemButton("Open command launcher", delegate
			{
				window.Close();
				OpenCommandPalette();
			}));
			flowLayoutPanel2.Controls.Add(RequiemButton("Close guide", delegate
			{
				window.Close();
				Focus();
			}));
			window.Controls.Add(list);
			window.Controls.Add(search);
			window.Controls.Add(value2);
			window.Controls.Add(value);
			window.Controls.Add(flowLayoutPanel2);
			List<GardenCommand> shortcuts = new List<GardenCommand>
			{
				new GardenCommand("replayline", "Replay the current line", "Seek to two seconds before its start, using this song's lyric offset.", "Ctrl+Enter", "restart lead in"),
				new GardenCommand("loopline", "Loop the current line", "Start an A/B loop around the current lyric.", "Ctrl+Shift+L", "repeat practice"),
				new GardenCommand("play", "Play or pause", "Toggle playback in the lyric panel.", "Space", "transport music"),
				new GardenCommand("linemove", "Previous or next lyric", "Jump to the adjacent timestamped line.", "↑ / ↓", "up down navigate seek"),
				new GardenCommand("sectionmove", "Previous or next section", "Jump between detected sections of the song.", "Page Up / Down", "verse chorus navigate"),
				new GardenCommand("seek", "Seek five seconds", "Move backward or forward in the track.", "← / →", "left right skip transport"),
				new GardenCommand("timing", "Adjust lyric timing", "[ shows words earlier; ] shows them later. Add Shift for 25 ms, Ctrl for 250 ms.", "[ / ]", "sync offset delay"),
				new GardenCommand("commands", "Open the command launcher", "Search every installed tool and run the selected action with Enter.", "Ctrl+K", "tools find menu"),
				new GardenCommand("keyguide", "Open this keyboard guide", "Browse and filter the available keyboard shortcuts.", "F1", "help"),
				new GardenCommand("quickbookmark", "Set a quick return point", "Panel: remember a temporary playback position. Changing songs clears the return point.", "B", "bookmark temporary"),
				new GardenCommand("quickreturn", "Return to the quick bookmark", "Panel: jump back to the position set with B in this song.", "Ctrl+B", "bookmark recall return"),
				new GardenCommand("linerepeat", "Toggle panel line repeat", "Panel: repeat the current lyric until you turn this off. Ctrl+Shift+L starts an A/B line loop.", "L", "loop legacy practice"),
				new GardenCommand("reveal", "Reveal a memory-practice line", "While memory practice is on, show the current hidden words until the next line.", "R", "memory prompt hint"),
				new GardenCommand("fullscreenexit", "Exit fullscreen", "Return to the MusicBee lyric panel.", "Esc / F11", "close screen"),
				new GardenCommand("monitor", "Move fullscreen to the next monitor", "Switch the screen used by fullscreen lyrics.", "Ctrl+Shift+M", "display"),
				new GardenCommand("fullscreenart", "Fullscreen: toggle artwork", "Show or hide the album-art panel beside the lyrics.", "A", "cover layout"),
				new GardenCommand("fullscreenfocus", "Fullscreen: toggle focus", "Change the focus treatment around the active lyric.", "F", "focus reading"),
				new GardenCommand("fullscreensolo", "Fullscreen: toggle solo lyrics", "Show the active lyric in isolation.", "S", "solo reading"),
				new GardenCommand("fullscreenromaji", "Fullscreen: toggle romaji", "With memory practice off, show or hide available romaji lyrics. R reveals words during memory practice.", "R", "romanized translation"),
				new GardenCommand("fullscreentranslation", "Fullscreen: toggle translation", "Show or hide the available translated lyrics.", "T", "translated language subtitles"),
				new GardenCommand("fullscreenhelp", "Fullscreen: open keyboard help", "Open this searchable keyboard guide.", "H", "help guide"),
				new GardenCommand("fullscreensize", "Fullscreen: resize lyrics", "Increase or decrease the lyric size for the current monitor.", "Ctrl + / -", "font text size zoom")
			};
			shortcuts.AddRange(from c in SovereignTools.Commands()
				where c.Id != "reveal" && !string.IsNullOrWhiteSpace(c.Shortcut)
				select c);
			Action refill = delegate
			{
				string[] tokens = search.Text.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
				list.BeginUpdate();
				list.Items.Clear();
				foreach (GardenCommand item in shortcuts.Where((GardenCommand c) => tokens.All((string t) => (c.Title + " " + c.Detail + " " + c.Shortcut + " " + c.Keywords).IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0)))
				{
					list.Items.Add(item);
				}
				if (list.Items.Count > 0)
				{
					list.SelectedIndex = 0;
				}
				list.EndUpdate();
			};
			list.DrawItem += delegate(object sender, DrawItemEventArgs e)
			{
				if (e.Index >= 0)
				{
					GardenCommand gardenCommand = (GardenCommand)list.Items[e.Index];
					using (SolidBrush brush = new SolidBrush(((e.State & DrawItemState.Selected) != DrawItemState.None) ? panelBright : panel))
					{
						e.Graphics.FillRectangle(brush, e.Bounds);
					}
					float num = Math.Min(150f, (float)e.Bounds.Width * 0.28f);
					DrawStudioText(e.Graphics, gardenCommand.Shortcut, GardenFont(9.5f, bold: true), purple, new RectangleF(e.Bounds.X + 12, e.Bounds.Y + 10, num - 20f, 25f));
					DrawStudioText(e.Graphics, gardenCommand.Title, GardenFont(10.5f, bold: true), text, new RectangleF((float)e.Bounds.X + num, e.Bounds.Y + 7, (float)e.Bounds.Width - num - 12f, 24f));
					DrawStudioText(e.Graphics, gardenCommand.Detail, GardenFont(8.5f), lavender, new RectangleF((float)e.Bounds.X + num, e.Bounds.Y + 31, (float)e.Bounds.Width - num - 12f, 26f));
					e.DrawFocusRectangle();
				}
			};
			search.TextChanged += delegate
			{
				refill();
			};
			search.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if ((e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) && list.Items.Count > 0)
				{
					list.SelectedIndex = Math.Max(0, Math.Min(list.Items.Count - 1, list.SelectedIndex + ((e.KeyCode != Keys.Up) ? 1 : (-1))));
					e.SuppressKeyPress = true;
				}
			};
			window.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.Control && e.KeyCode == Keys.F)
				{
					search.Focus();
					search.SelectAll();
					e.SuppressKeyPress = true;
				}
			};
			window.FormClosed += delegate
			{
				if (keyboardWindow == window)
				{
					keyboardWindow = null;
				}
			};
			refill();
			window.Show(FindForm());
			search.Focus();
		}

		private void OpenTimingCoach()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenTimingCoach();
				return;
			}
			if (timingWindow != null && !timingWindow.IsDisposed)
			{
				timingWindow.Activate();
				return;
			}
			if (document == null || !document.IsSynced || document.Lines.Count == 0)
			{
				Flash("The timing coach needs timestamped lyrics.");
				return;
			}
			LyricsDocument snapshot = document;
			string identity = trackIdentity;
			Form window = RequiemWindow("Timing coach", new Size(850, 670));
			timingWindow = window;
			Label label = new Label();
			label.Text = "Match the words to what you hear";
			label.Dock = DockStyle.Top;
			label.Height = 38;
			label.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
			label.ForeColor = text;
			Label value = label;
			Label label2 = new Label();
			label2.Dock = DockStyle.Top;
			label2.Height = 67;
			label2.ForeColor = lavender;
			label2.Text = "Choose a line. Click Capture as its first word begins in the audio. Repeat with at least three different lines.\nThe coach uses consistent taps and skips outliers. Results are limited to ±3 seconds.";
			Label value2 = label2;
			ListBox list = new ListBox
			{
				Dock = DockStyle.Fill,
				BackColor = panel,
				ForeColor = text,
				BorderStyle = BorderStyle.None,
				Font = new Font("Segoe UI", 11f),
				IntegralHeight = false,
				ItemHeight = 30,
				AccessibleName = "Timing coach lines"
			};
			Label result = new Label
			{
				Dock = DockStyle.Bottom,
				Height = 70,
				ForeColor = lavender,
				AccessibleName = "Timing estimate"
			};
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.Dock = DockStyle.Bottom;
			flowLayoutPanel.Height = 95;
			flowLayoutPanel.AutoScroll = true;
			FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
			Dictionary<int, int> offsets = new Dictionary<int, int>();
			List<int> order = new List<int>();
			Button button = RequiemButton("Capture this line now", delegate
			{
			});
			Button undo = RequiemButton("Undo last tap", delegate
			{
			});
			Button apply = RequiemButton("Apply song timing", delegate
			{
			});
			apply.Enabled = false;
			flowLayoutPanel2.Controls.Add(button);
			flowLayoutPanel2.Controls.Add(undo);
			flowLayoutPanel2.Controls.Add(apply);
			window.Controls.Add(list);
			window.Controls.Add(value2);
			window.Controls.Add(value);
			window.Controls.Add(flowLayoutPanel2);
			window.Controls.Add(result);
			for (int num = 0; num < snapshot.Lines.Count; num++)
			{
				list.Items.Add(StudioTools.Clock(snapshot.Lines[num].StartMs) + "   " + snapshot.Lines[num].Text);
			}
			list.SelectedIndex = Math.Max(0, Math.Min(snapshot.Lines.Count - 1, FindActiveLine(ReadPosition())));
			Func<bool> current = () => document == snapshot && trackIdentity == identity;
			Action update = delegate
			{
				TimingEstimate timingEstimate = SovereignTools.EstimateTiming(order.Select((int i) => offsets[i]));
				apply.Enabled = timingEstimate.Ready;
				undo.Enabled = order.Count > 0;
				result.Text = ((order.Count == 0) ? "No taps yet. Playback stays under your control; the coach changes timing only when you apply it." : (timingEstimate.Accepted + " consistent starts / " + timingEstimate.Total + " captured  ·  " + timingEstimate.SpreadMs + " ms spread\n" + (timingEstimate.Ready ? ("Suggested offset: " + ((timingEstimate.OffsetMs >= 0) ? "+" : "") + timingEstimate.OffsetMs + " ms. Ready to apply.") : "Capture at least three consistent starts. Undo a tap if you missed the beginning.")));
			};
			button.Click += delegate
			{
				if (!current())
				{
					window.Close();
				}
				else
				{
					int selectedIndex = list.SelectedIndex;
					if (selectedIndex >= 0)
					{
						if (!IsPlaybackActive())
						{
							result.Text = "Start playback, then capture when this line begins.";
						}
						else if (LyricTimeline.IsSectionHeading(snapshot.Lines[selectedIndex].Text))
						{
							result.Text = "Choose a sung lyric instead of a section heading.";
						}
						else
						{
							long num2 = snapshot.Lines[selectedIndex].StartMs - AudioPosition();
							if (num2 < -3000 || num2 > 3000)
							{
								result.Text = "That tap is more than three seconds from this line. Choose the line you hear and try again.";
							}
							else
							{
								if (!offsets.ContainsKey(selectedIndex))
								{
									if (order.Count >= 9)
									{
										offsets.Remove(order[0]);
										order.RemoveAt(0);
									}
									order.Add(selectedIndex);
								}
								offsets[selectedIndex] = (int)num2;
								int i;
								for (i = selectedIndex + 1; i < snapshot.Lines.Count && LyricTimeline.IsSectionHeading(snapshot.Lines[i].Text); i++)
								{
								}
								if (i < snapshot.Lines.Count)
								{
									list.SelectedIndex = i;
								}
								update();
							}
						}
					}
				}
			};
			undo.Click += delegate
			{
				if (order.Count != 0)
				{
					int num2 = order[order.Count - 1];
					offsets.Remove(num2);
					order.RemoveAt(order.Count - 1);
					list.SelectedIndex = num2;
					update();
				}
			};
			apply.Click += delegate
			{
				if (!current())
				{
					window.Close();
				}
				else
				{
					TimingEstimate timingEstimate = SovereignTools.EstimateTiming(order.Select((int i) => offsets[i]));
					if (timingEstimate.Ready)
					{
						AdjustLyricOffset(timingEstimate.OffsetMs - lyricOffsetMs);
						Flash("Saved song timing: " + lyricOffsetMs + " ms");
						result.Text = "Applied " + ((lyricOffsetMs >= 0) ? "+" : "") + lyricOffsetMs + " ms to this song. Listen and capture again if needed.";
					}
				}
			};
			window.FormClosed += delegate
			{
				if (timingWindow == window)
				{
					timingWindow = null;
				}
			};
			update();
			window.Show(FindForm());
		}

		private void OpenLyricCard()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenLyricCard();
				return;
			}
			if (cardWindow != null && !cardWindow.IsDisposed)
			{
				cardWindow.Activate();
				return;
			}
			if (document == null || document.Lines.Count == 0)
			{
				Flash("Load lyrics before creating a card.");
				return;
			}
			LyricsDocument snapshot = document;
			string identity = trackIdentity;
			Image cover = ((albumArtwork == null) ? null : new Bitmap(albumArtwork));
			Form window = RequiemWindow("Lyric card studio", new Size(980, 750));
			cardWindow = window;
			Panel panel = new Panel();
			panel.Dock = DockStyle.Top;
			panel.Height = 183;
			panel.Width = window.ClientSize.Width - 36;
			Panel panel2 = panel;
			Label label = new Label();
			label.Text = "Make a moment worth keeping";
			label.Dock = DockStyle.Top;
			label.Height = 41;
			label.Font = new Font("Segoe UI", 17f, FontStyle.Bold);
			label.ForeColor = text;
			Label value = label;
			ComboBox line = new ComboBox
			{
				DropDownStyle = ComboBoxStyle.DropDownList,
				BackColor = panelBright,
				ForeColor = text,
				AccessibleName = "Card starting line",
				Left = 0,
				Top = 44,
				Width = 535,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
			};
			Label label2 = new Label();
			label2.Text = "Lines";
			label2.Left = 550;
			label2.Top = 50;
			label2.Width = 48;
			label2.ForeColor = lavender;
			label2.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			Label value2 = label2;
			NumericUpDown count = new NumericUpDown
			{
				Minimum = 1m,
				Maximum = 4m,
				Value = 1m,
				Left = 597,
				Top = 45,
				Width = 57,
				BackColor = panelBright,
				ForeColor = text,
				AccessibleName = "Card line count",
				Anchor = (AnchorStyles.Top | AnchorStyles.Right)
			};
			ComboBox format = new ComboBox
			{
				DropDownStyle = ComboBoxStyle.DropDownList,
				Left = 666,
				Top = 44,
				Width = 230,
				BackColor = panelBright,
				ForeColor = text,
				AccessibleName = "Card format",
				Anchor = (AnchorStyles.Top | AnchorStyles.Right)
			};
			format.Items.AddRange(new object[3] { "Landscape · 1600 × 900", "Portrait · 1080 × 1920", "Square · 1080 × 1080" });
			format.SelectedIndex = Array.IndexOf(AscensionTools.CardFormats, cardFormat);
			ComboBox style = new ComboBox
			{
				DropDownStyle = ComboBoxStyle.DropDownList,
				Left = 0,
				Top = 86,
				Width = 195,
				BackColor = panelBright,
				ForeColor = text,
				AccessibleName = "Card style"
			};
			style.Items.AddRange(AscensionTools.CardStyles);
			style.SelectedItem = cardStyle;
			TextBox signature = new TextBox
			{
				Left = 265,
				Top = 86,
				Width = 388,
				MaxLength = 60,
				Text = cardSignature,
				BackColor = panelBright,
				ForeColor = text,
				AccessibleName = "Card signature",
				Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
			};
			Label label3 = new Label();
			label3.Text = "Credit";
			label3.Left = 209;
			label3.Top = 91;
			label3.Width = 54;
			label3.ForeColor = lavender;
			Label value3 = label3;
			CheckBox centered = new CheckBox
			{
				Text = "Center quote",
				Checked = cardCenterQuote,
				Left = 669,
				Top = 84,
				Width = 210,
				Height = 33,
				ForeColor = lavender,
				AccessibleName = "Center card quote",
				Anchor = (AnchorStyles.Top | AnchorStyles.Right)
			};
			Label label4 = new Label();
			label4.Text = "Select up to four lines. Your album cover and current accent travel with the card.";
			label4.Left = 0;
			label4.Top = 140;
			label4.Width = 890;
			label4.Height = 31;
			label4.ForeColor = lavender;
			Label value4 = label4;
			panel2.Controls.Add(style);
			panel2.Controls.Add(signature);
			panel2.Controls.Add(value3);
			panel2.Controls.Add(centered);
			panel2.Controls.Add(line);
			panel2.Controls.Add(value2);
			panel2.Controls.Add(count);
			panel2.Controls.Add(format);
			panel2.Controls.Add(value4);
			panel2.Controls.Add(value);
			PictureBox preview = new PictureBox
			{
				Dock = DockStyle.Fill,
				SizeMode = PictureBoxSizeMode.Zoom,
				BackColor = Color.FromArgb(5, 4, 9),
				AccessibleName = "Lyric card preview"
			};
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.Dock = DockStyle.Bottom;
			flowLayoutPanel.Height = 52;
			flowLayoutPanel.FlowDirection = FlowDirection.RightToLeft;
			FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
			Button save = RequiemButton("Save PNG", delegate
			{
			});
			flowLayoutPanel2.Controls.Add(save);
			window.Controls.Add(preview);
			window.Controls.Add(panel2);
			window.Controls.Add(flowLayoutPanel2);
			for (int num = 0; num < snapshot.Lines.Count; num++)
			{
				line.Items.Add((num + 1).ToString("00") + "   " + snapshot.Lines[num].Text);
			}
			line.SelectedIndex = Math.Max(0, Math.Min(snapshot.Lines.Count - 1, FindActiveLine(ReadPosition())));
			Action render = delegate
			{
				string text = SovereignTools.CardText(snapshot, line.SelectedIndex, (int)count.Value);
				cardFormat = AscensionTools.CardFormats[format.SelectedIndex];
				cardStyle = (string)style.SelectedItem;
				cardSignature = AscensionTools.CleanText(signature.Text, 60);
				cardCenterQuote = centered.Checked;
				Image image = SovereignTools.RenderCard(artist, title, text, cover, purple, new LyricCardOptions
				{
					Format = cardFormat,
					Style = cardStyle,
					Signature = cardSignature,
					CenterQuote = cardCenterQuote
				});
				Image image2 = preview.Image;
				preview.Image = image;
				image2?.Dispose();
				save.Enabled = text.Length > 0;
			};
			line.SelectedIndexChanged += delegate
			{
				render();
			};
			count.ValueChanged += delegate
			{
				render();
			};
			format.SelectedIndexChanged += delegate
			{
				render();
			};
			style.SelectedIndexChanged += delegate
			{
				render();
			};
			signature.TextChanged += delegate
			{
				render();
			};
			centered.CheckedChanged += delegate
			{
				render();
			};
			save.Click += delegate
			{
				if (identity != trackIdentity || document != snapshot)
				{
					window.Close();
					return;
				}
				using SaveFileDialog saveFileDialog = new SaveFileDialog
				{
					Filter = "PNG image|*.png",
					DefaultExt = "png",
					AddExtension = true,
					FileName = "LOWLEND_lyric_card_" + cardFormat.ToLowerInvariant() + ".png"
				};
				if (saveFileDialog.ShowDialog(window) == DialogResult.OK)
				{
					try
					{
						preview.Image.Save(saveFileDialog.FileName, ImageFormat.Png);
						Flash("Lyric card saved");
						return;
					}
					catch (Exception ex)
					{
						MessageBox.Show(window, "Could not save this image. " + ex.Message, "Shadow Garden", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
						return;
					}
				}
			};
			window.FormClosed += delegate
			{
				Image image = preview.Image;
				preview.Image = null;
				image?.Dispose();
				if (cover != null)
				{
					cover.Dispose();
				}
				SavePreferences();
				if (cardWindow == window)
				{
					cardWindow = null;
				}
			};
			render();
			window.Show(FindForm());
		}

		private Font ReadingFont(float size, bool active)
		{
			if(RootView.packFamily!=null)return new Font(RootView.packFamily,size,active && RootView.packFamily.IsStyleAvailable(FontStyle.Bold)?FontStyle.Bold:FontStyle.Regular);
            if (readingFont == "Segoe UI")
			{
				return new Font(active ? "Segoe UI Semibold" : "Segoe UI", size);
			}
			return new Font(readingFont, size, active ? FontStyle.Bold : FontStyle.Regular);
		}

		private void CopyAscensionOptions(KaraokeLyricsControl view)
		{
			bool flag = view.readingFont != readingFont || view.readingSpacing != readingSpacing || view.readingAnchor != readingAnchor;
			view.readingFont = readingFont;
			view.readingSpacing = readingSpacing;
			view.readingAnchor = readingAnchor;
			view.fullscreenAutoHide = fullscreenAutoHide;
			view.fullscreenArtPercent = fullscreenArtPercent;
			if (view.mapShowsMoments != mapShowsMoments)
			{
				view.mapFollow = true;
				view.mapStart = 0;
			}
			view.mapShowsMoments = mapShowsMoments;
			if (flag)
			{
				view.ResetReadingGeometry();
			}
			if (!fullscreenAutoHide)
			{
				view.RevealFullscreenControls();
			}
		}

		private void ResetReadingGeometry()
		{
			wordWidthCache.Clear();
			lineHeightCache.Clear();
			lastActiveLine = -1;
			flowTravel = 0f;
			lastRenderedPosition = -1;
			Invalidate();
		}

		private void ReadingChanged()
		{
			ResetReadingGeometry();
			BroadcastOptions();
			SavePreferences();
			RefreshGardenViews();
		}

		private void RevealFullscreenControls()
		{
			lastFullscreenActivity = Environment.TickCount;
			if (fullscreenChromeHidden)
			{
				fullscreenChromeHidden = false;
				ResetReadingGeometry();
			}
		}

		private static void HookFullscreenActivity(Control surface, KaraokeLyricsControl view)
		{
			surface.MouseMove += delegate
			{
				if (!view.controlStopped)
				{
					view.RevealFullscreenControls();
				}
			};
			if (!object.ReferenceEquals(surface, view))
			{
				surface.MouseDown += delegate
				{
					if (!view.controlStopped)
					{
						view.RevealFullscreenControls();
					}
				};
			}
			surface.KeyDown += delegate
			{
				if (!view.controlStopped)
				{
					view.RevealFullscreenControls();
				}
			};
			foreach (Control control in surface.Controls)
			{
				HookFullscreenActivity(control, view);
			}
		}

		private void TickAscension(int elapsed)
		{
			if (controlStopped)
			{
				return;
			}
			if (parentPanel == null)
			{
				if (IsPlaybackActive() && trackIdentity.Length > 0)
				{
					int num = Math.Max(0, Math.Min(1000, elapsed));
					sessionListeningMs += num;
					sessionTracks.Add(trackIdentity);
					if (practiceEnabled)
					{
						sessionPracticeMs += num;
					}
				}
			}
			else if (fullscreenAutoHide && UseSovereign && object.ReferenceEquals(parentPanel.immersiveControl, this))
			{
				bool flag = Environment.TickCount - lastFullscreenActivity >= 3200 && !seekDragging && ownedContextMenus.Count == 0 && !RootView.GardenToolOpen;
				if (flag != fullscreenChromeHidden)
				{
					fullscreenChromeHidden = flag;
					ResetReadingGeometry();
				}
			}
		}

		private void ResetAscensionTrack()
		{
			ClearPracticeSet();
			practicePasses = 0;
			activePassGoal = 0;
			if (passageWindow != null && !passageWindow.IsDisposed)
			{
				passageWindow.Close();
			}
			if (parentPanel == null)
			{
				savedPassages = AscensionTools.LoadPassages(settingsFolder, trackIdentity, AudioDuration());
			}
			RevealFullscreenControls();
		}

		private void ReleaseAscensionResources()
		{
			practiceEnabled = false;
			ClearPracticeSet();
			Form[] array = new Form[3] { passageWindow, readingWindow, sessionWindow };
			foreach (Form form in array)
			{
				if (form != null && !form.IsDisposed)
				{
					form.Close();
				}
			}
			passageWindow = (readingWindow = (sessionWindow = null));
			updatePassages = null;
		}

		private void ClearPracticeSet()
		{
			practiceSet.Clear();
			practiceSetIndex = -1;
		}

		private void StopPractice(string messageText)
		{
			if (parentPanel != null)
			{
				parentPanel.StopPractice(messageText);
				return;
			}
			practiceEnabled = false;
			ClearPracticeSet();
			RefreshGardenViews();
			if (messageText.Length > 0)
			{
				Flash(messageText);
			}
		}

		private void PreparePracticePasses()
		{
			if (!startingPracticeSet)
			{
				ClearPracticeSet();
			}
			PracticePassage practicePassage = ((startingPracticeSet && practiceSetIndex >= 0 && practiceSetIndex < practiceSet.Count) ? practiceSet[practiceSetIndex] : null);
			practicePasses = 0;
			activePassGoal = practicePassage?.Passes ?? practicePassGoal;
			activePracticePreRoll = practicePassage?.LeadInMs ?? practicePreRoll;
		}

		private bool FinishPracticePass()
		{
			practicePasses++;
			sessionPasses++;
			if (activePassGoal == 0 || practicePasses < activePassGoal)
			{
				return false;
			}
			practiceEnabled = false;
			sessionPassages++;
			if (practiceSetIndex >= 0)
			{
				if (practiceSetIndex + 1 < practiceSet.Count)
				{
					practiceSetIndex++;
					RunPracticeSetPassage();
					return true;
				}
				sessionSets++;
				ClearPracticeSet();
				Flash("Practice set complete · well played");
			}
			else
			{
				Flash("Pass target complete · " + practicePasses + " passes");
			}
			RefreshGardenViews();
			return true;
		}

		private bool RunPracticeSetPassage()
		{
			if (practiceSetIndex < 0 || practiceSetIndex >= practiceSet.Count)
			{
				return false;
			}
			PracticePassage practicePassage = practiceSet[practiceSetIndex];
			startingPracticeSet = true;
			bool flag;
			try
			{
				flag = StartPractice(practicePassage.StartMs, practicePassage.EndMs);
			}
			finally
			{
				startingPracticeSet = false;
			}
			if (!flag)
			{
				StopPractice("Could not start the next passage.");
				return false;
			}
			Flash("SET " + (practiceSetIndex + 1) + " / " + practiceSet.Count + " · " + practicePassage.Name);
			return true;
		}

		private bool StartPracticeSet(IEnumerable<PracticePassage> passages)
		{
			if (parentPanel != null)
			{
				return parentPanel.StartPracticeSet(passages);
			}
			List<PracticePassage> list = AscensionTools.NormalizePassages(passages, AudioDuration());
			if (list.Count == 0 || AudioDuration() <= 0)
			{
				Flash("Select a saved passage for this song.");
				return false;
			}
			practiceEnabled = false;
			ClearPracticeSet();
			practiceSet.AddRange(list.Select((PracticePassage p) => p.Copy()));
			practiceSetIndex = 0;
			return RunPracticeSetPassage();
		}

		private bool StorePracticePassage(string name, int passes)
		{
			if (!RequiemTools.ValidRange(practiceStart, practiceEnd, AudioDuration()))
			{
				Flash("Choose valid A/B endpoints first.");
				return false;
			}
			PracticePassage previous = savedPassages.FirstOrDefault((PracticePassage p) => p.StartMs == practiceStart && p.EndMs == practiceEnd);
			List<PracticePassage> list = savedPassages.Where((PracticePassage p) => p != previous).ToList();
			if (list.Count >= 32)
			{
				Flash("This song already has 32 saved passages.");
				return false;
			}
			list.Add(new PracticePassage
			{
				Id = ((previous != null) ? previous.Id : Guid.NewGuid().ToString("N")),
				Name = name,
				StartMs = practiceStart,
				EndMs = practiceEnd,
				LeadInMs = practicePreRoll,
				Passes = passes
			});
			if (!AscensionTools.SavePassages(settingsFolder, trackIdentity, list))
			{
				Flash("Could not save this passage.");
				return false;
			}
			savedPassages = AscensionTools.NormalizePassages(list, AudioDuration());
			if (updatePassages != null)
			{
				updatePassages();
			}
			Flash("Practice passage saved");
			return true;
		}

		private void LoadPracticePassage(PracticePassage passage)
		{
			if (passage != null && RequiemTools.ValidRange(passage.StartMs, passage.EndMs, AudioDuration()))
			{
				StopPractice("");
				practiceStart = passage.StartMs;
				practiceEnd = passage.EndMs;
				practiceIdentity = trackIdentity;
				practicePreRoll = passage.LeadInMs;
				practicePassGoal = passage.Passes;
				practicePasses = (practiceRepeats = 0);
				if (updatePractice != null)
				{
					updatePractice();
				}
				SavePreferences();
				RefreshGardenViews();
				Flash("Loaded " + passage.Name);
			}
		}

		private string PracticeProgress()
		{
			string text = practicePasses + " / " + ((activePassGoal == 0) ? "∞" : activePassGoal.ToString()) + " passes";
			if (practiceSetIndex >= 0)
			{
				text = "SET " + (practiceSetIndex + 1) + " / " + practiceSet.Count + "  ·  " + text;
			}
			return text;
		}

		private string SessionReport()
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("SHADOW GARDEN // ASCENSION SESSION");
			stringBuilder.AppendLine("Started (UTC): " + sessionStarted.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
			stringBuilder.AppendLine("Exported (UTC): " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
			stringBuilder.AppendLine("Playback time: " + AscensionTools.SessionTime(sessionListeningMs));
			stringBuilder.AppendLine("A/B practice time: " + AscensionTools.SessionTime(sessionPracticeMs));
			stringBuilder.AppendLine("Songs played: " + sessionTracks.Count);
			stringBuilder.AppendLine("Completed A/B passes: " + sessionPasses);
			stringBuilder.AppendLine("Completed pass targets: " + sessionPassages);
			stringBuilder.AppendLine("Completed practice sets: " + sessionSets);
			stringBuilder.AppendLine("Current song: " + AscensionTools.CleanText(artist, 120) + " / " + AscensionTools.CleanText(title, 160));
			stringBuilder.AppendLine("These are playback counters. No microphone analysis or vocal scoring.");
			return stringBuilder.ToString();
		}

		private void ResetSession()
		{
			sessionStarted = DateTime.UtcNow;
			sessionListeningMs = (sessionPracticeMs = (sessionPasses = (sessionPassages = (sessionSets = 0L))));
			sessionTracks.Clear();
			Flash("Session counters reset");
		}

		private bool HandleAscensionShortcut(KeyEventArgs e)
		{
			RevealFullscreenControls();
			if (!e.Control || !e.Shift || e.Alt)
			{
				return false;
			}
			if (e.KeyCode == Keys.G)
			{
				RootView.OpenPassageLibrary();
			}
			else if (e.KeyCode == Keys.D)
			{
				RootView.OpenSessionDashboard();
			}
			else
			{
				if (e.KeyCode != Keys.H)
				{
					return false;
				}
				RootView.ExecuteGardenCommand("autohide");
			}
			e.Handled = true;
			e.SuppressKeyPress = true;
			return true;
		}

		private bool ExecuteAscensionCommand(string id)
		{
			switch (id)
			{
			case "passages":
				OpenPassageLibrary();
				return true;
			case "session":
				OpenSessionDashboard();
				return true;
			case "reading":
				OpenReadingStudio();
				return true;
			case "stoppractice":
				StopPractice("Practice stopped");
				return true;
			case "runset":
				StartPracticeSet(savedPassages);
				return true;
			case "savepassage":
				OpenPassageLibrary();
				return true;
			case "autohide":
				fullscreenAutoHide = !fullscreenAutoHide;
				BroadcastOptions();
				SavePreferences();
				Flash(fullscreenAutoHide ? "Fullscreen controls auto-hide" : "Fullscreen controls stay visible");
				return true;
			case "mapmoments":
				mapShowsMoments = !mapShowsMoments;
				mapFollow = true;
				mapStart = 0;
				BroadcastOptions();
				SavePreferences();
				RefreshGardenViews();
				return true;
			case "artwork":
				showFullscreenArtwork = !showFullscreenArtwork;
				SavePreferences();
				ReopenImmersiveIfOpen();
				return true;
			case "readingreset":
				readingFont = "Segoe UI";
				readingSpacing = 100;
				readingAnchor = 52;
				ReadingChanged();
				Flash("Reading layout reset");
				return true;
			default:
				return false;
			}
		}

		private void AddAscensionMenuItems(ContextMenuStrip menu)
		{
			string[] array = new string[4] { "passages", "session", "reading", "autohide" };
			string[] array2 = new string[4] { "Saved practice passages (Ctrl+Shift+G)", "Session dashboard (Ctrl+Shift+D)", "Reading and fullscreen studio", "Auto-hide fullscreen controls (Ctrl+Shift+H)" };
			for (int i = 0; i < array.Length; i++)
			{
				string id = array[i];
				ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(array2[i]);
				if (id == "autohide")
				{
					toolStripMenuItem.Checked = RootView.fullscreenAutoHide;
				}
				toolStripMenuItem.Click += delegate
				{
					RunMenuAction(menu, delegate
					{
						RootView.ExecuteGardenCommand(id);
					});
				};
				menu.Items.Add(toolStripMenuItem);
			}
		}

		private void OpenPassageLibrary()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenPassageLibrary();
			}
			else
			{
				if (controlStopped)
				{
					return;
				}
				if (passageWindow != null && !passageWindow.IsDisposed)
				{
					passageWindow.Activate();
					return;
				}
				Form window = RequiemWindow("Practice passages", new Size(920, 790));
				passageWindow = window;
				window.MinimumSize = new Size(760, 650);
				string identity = trackIdentity;
				Label label = new Label();
				label.Text = "Build a practice set for this song";
				label.Dock = DockStyle.Top;
				label.Height = 35;
				label.Font = new Font("Segoe UI", 17f, FontStyle.Bold);
				label.ForeColor = text;
				Label value = label;
				Label label2 = new Label();
				label2.Text = "Save the current A/B range. Select one or several passages; a set runs in audio order.";
				label2.Dock = DockStyle.Top;
				label2.Height = 41;
				label2.ForeColor = lavender;
				Label value2 = label2;
				ListBox list = new ListBox
				{
					Dock = DockStyle.Fill,
					BackColor = this.panel,
					ForeColor = text,
					BorderStyle = BorderStyle.None,
					SelectionMode = SelectionMode.MultiExtended,
					DrawMode = DrawMode.OwnerDrawFixed,
					ItemHeight = 67,
					IntegralHeight = false,
					AccessibleName = "Saved practice passages"
				};
				Panel panel = new Panel();
				panel.Dock = DockStyle.Bottom;
				panel.Height = 139;
				Panel panel2 = panel;
				Label range = new Label
				{
					Text = "",
					Dock = DockStyle.Top,
					Height = 32,
					ForeColor = purple,
					AccessibleName = "Current passage range"
				};
				Label label3 = new Label();
				label3.Text = "Passage name";
				label3.Left = 0;
				label3.Top = 35;
				label3.Width = 410;
				label3.Height = 23;
				label3.ForeColor = lavender;
				Label value3 = label3;
				TextBox name = new TextBox
				{
					Left = 0,
					Top = 62,
					Width = 520,
					MaxLength = 80,
					BackColor = panelBright,
					ForeColor = text,
					Text = "Passage " + StudioTools.Clock(Math.Max(0, practiceStart)),
					AccessibleName = "Passage name",
					Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
				};
				panel2.Width = window.ClientSize.Width - 36;
				Label label4 = new Label();
				label4.Text = "Passes per passage";
				label4.Left = 550;
				label4.Top = 35;
				label4.Width = 240;
				label4.ForeColor = lavender;
				label4.Anchor = AnchorStyles.Top | AnchorStyles.Right;
				Label value4 = label4;
				NumericUpDown passes = new NumericUpDown
				{
					Minimum = 1m,
					Maximum = 100m,
					Value = Math.Max(1, (practicePassGoal == 0) ? 3 : practicePassGoal),
					Left = 550,
					Top = 62,
					Width = 210,
					BackColor = panelBright,
					ForeColor = text,
					AccessibleName = "Saved passage passes",
					Anchor = (AnchorStyles.Top | AnchorStyles.Right)
				};
				Label lead = new Label
				{
					Text = "Saved lead-in: " + practicePreRoll + " ms · change A/B and lead-in in Practice controls.",
					Left = 0,
					Top = 103,
					Width = 820,
					Height = 30,
					ForeColor = muted,
					Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
				};
				panel2.Controls.Add(range);
				panel2.Controls.Add(value3);
				panel2.Controls.Add(name);
				panel2.Controls.Add(value4);
				panel2.Controls.Add(passes);
				panel2.Controls.Add(lead);
				FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
				flowLayoutPanel.Dock = DockStyle.Bottom;
				flowLayoutPanel.Height = 97;
				flowLayoutPanel.AutoScroll = true;
				flowLayoutPanel.WrapContents = true;
				FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
				Label status = new Label
				{
					Dock = DockStyle.Bottom,
					Height = 39,
					ForeColor = lavender,
					AccessibleName = "Passage library status"
				};
				window.Controls.Add(list);
				window.Controls.Add(value2);
				window.Controls.Add(value);
				window.Controls.Add(panel2);
				window.Controls.Add(flowLayoutPanel2);
				window.Controls.Add(status);
				Func<PracticePassage> selected = () => list.SelectedItem as PracticePassage;
				Action refill = delegate
				{
					if (!window.IsDisposed && !(identity != trackIdentity))
					{
						string text = ((selected() != null) ? selected().Id : "");
						list.BeginUpdate();
						list.Items.Clear();
						foreach (PracticePassage savedPassage in savedPassages)
						{
							list.Items.Add(savedPassage);
						}
						list.EndUpdate();
						for (int i = 0; i < list.Items.Count; i++)
						{
							if (((PracticePassage)list.Items[i]).Id == text)
							{
								list.SetSelected(i, value: true);
							}
						}
						range.Text = "A/B  " + ((practiceStart >= 0) ? StudioTools.Clock(practiceStart) : "unset") + " — " + ((practiceEnd >= 0) ? StudioTools.Clock(practiceEnd) : "unset");
						lead.Text = "Saved lead-in: " + practicePreRoll + " ms · change A/B and lead-in in Practice controls.";
						status.Text = savedPassages.Count + " / 32 saved passages · " + title;
					}
				};
				updatePassages = refill;
				list.DrawItem += delegate(object sender, DrawItemEventArgs e)
				{
					if (e.Index >= 0 && e.Index < list.Items.Count)
					{
						PracticePassage practicePassage = (PracticePassage)list.Items[e.Index];
						bool flag = (e.State & DrawItemState.Selected) != 0;
						using (SolidBrush brush = new SolidBrush(flag ? panelBright : this.panel))
						{
							e.Graphics.FillRectangle(brush, e.Bounds);
						}
						if (flag)
						{
							using SolidBrush brush2 = new SolidBrush(purple);
							e.Graphics.FillRectangle(brush2, e.Bounds.Left, e.Bounds.Top, 3, e.Bounds.Height);
						}
						DrawStudioText(e.Graphics, practicePassage.Name, GardenFont(11f, bold: true), text, new RectangleF(e.Bounds.X + 16, e.Bounds.Y + 8, e.Bounds.Width - 32, 27f));
						DrawStudioText(e.Graphics, StudioTools.Clock(practicePassage.StartMs) + " — " + StudioTools.Clock(practicePassage.EndMs) + "  ·  " + practicePassage.Passes + " passes  ·  " + practicePassage.LeadInMs + " ms lead-in", GardenFont(8.5f), lavender, new RectangleF(e.Bounds.X + 16, e.Bounds.Y + 38, e.Bounds.Width - 32, 21f));
						e.DrawFocusRectangle();
					}
				};
				flowLayoutPanel2.Controls.Add(RequiemButton("Save current A/B", delegate
				{
					if (identity == trackIdentity && StorePracticePassage(name.Text, (int)passes.Value))
					{
						refill();
					}
				}));
				flowLayoutPanel2.Controls.Add(RequiemButton("Load selected A/B", delegate
				{
					if (identity == trackIdentity)
					{
						LoadPracticePassage(selected());
						refill();
					}
				}));
				flowLayoutPanel2.Controls.Add(RequiemButton("Run selected", delegate
				{
					if (identity == trackIdentity && selected() != null)
					{
						StartPracticeSet(new PracticePassage[1] { selected() });
						status.Text = PracticeProgress();
					}
				}));
				flowLayoutPanel2.Controls.Add(RequiemButton("Run selected set", delegate
				{
					if (identity == trackIdentity)
					{
						StartPracticeSet(list.SelectedItems.Cast<PracticePassage>());
						status.Text = (practiceEnabled ? PracticeProgress() : "Select one or several passages first.");
					}
				}));
				flowLayoutPanel2.Controls.Add(RequiemButton("Stop practice", delegate
				{
					StopPractice("Practice stopped");
				}));
				flowLayoutPanel2.Controls.Add(RequiemButton("Delete selected", delegate
				{
					if (!(identity != trackIdentity) && list.SelectedItems.Count != 0)
					{
						string[] ids = (from PracticePassage p in list.SelectedItems
							select p.Id).ToArray();
						List<PracticePassage> items = savedPassages.Where((PracticePassage p) => !ids.Contains(p.Id)).ToList();
						if (AscensionTools.SavePassages(settingsFolder, trackIdentity, items))
						{
							savedPassages = items;
							refill();
							Flash("Selected passages removed");
						}
						else
						{
							Flash("Could not remove those passages.");
						}
					}
				}));
				flowLayoutPanel2.Controls.Add(RequiemButton("Practice controls", OpenPractice));
				list.SelectedIndexChanged += delegate
				{
					PracticePassage practicePassage = selected();
					if (practicePassage != null)
					{
						name.Text = practicePassage.Name;
						passes.Value = practicePassage.Passes;
					}
				};
				list.DoubleClick += delegate
				{
					if (identity == trackIdentity)
					{
						LoadPracticePassage(selected());
					}
					refill();
				};
				window.FormClosed += delegate
				{
					if (passageWindow == window)
					{
						passageWindow = null;
						updatePassages = null;
					}
				};
				refill();
				window.Show(FindForm());
			}
		}

		private void OpenReadingStudio()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenReadingStudio();
			}
			else
			{
				if (controlStopped)
				{
					return;
				}
				if (readingWindow != null && !readingWindow.IsDisposed)
				{
					readingWindow.Activate();
					return;
				}
				Form window = RequiemWindow("Reading and fullscreen", new Size(680, 820));
				readingWindow = window;
				FlowLayoutPanel flowLayoutPanel = RequiemPage(window);
				RequiemTitle(flowLayoutPanel, "Let the words breathe", "Tune the lyric type, spacing and position. Fullscreen can quietly hide its controls while you sing.");
				RequiemChoice(flowLayoutPanel, "Lyric font", AscensionTools.ReadingFonts, readingFont, delegate(string value)
				{
					readingFont = value;
					ReadingChanged();
				});
				RequiemSlider(flowLayoutPanel, "Flow line spacing percent", 70, 160, readingSpacing, delegate(int value)
				{
					readingSpacing = value;
					ReadingChanged();
				});
				RequiemSlider(flowLayoutPanel, "Active line height percent", 35, 65, readingAnchor, delegate(int value)
				{
					readingAnchor = value;
					ReadingChanged();
				});
				RequiemSlider(flowLayoutPanel, "Lyric size percent", 75, 200, (int)(lyricScale * 100f), delegate(int value)
				{
					lyricScale = (float)value / 100f;
					ReadingChanged();
				});
				RequiemToggle(flowLayoutPanel, "Fullscreen controls hide after 3 seconds; move the mouse to reveal", fullscreenAutoHide, delegate(bool value)
				{
					fullscreenAutoHide = value;
					BroadcastOptions();
					SavePreferences();
				});
				RequiemToggle(flowLayoutPanel, "Show artwork beside fullscreen lyrics", showFullscreenArtwork, delegate(bool value)
				{
					showFullscreenArtwork = value;
					SavePreferences();
					ReopenImmersiveIfOpen();
				});
				RequiemSlider(flowLayoutPanel, "Fullscreen artwork width percent", 20, 45, fullscreenArtPercent, delegate(int value)
				{
					fullscreenArtPercent = value;
					BroadcastOptions();
					SavePreferences();
					if (immersiveWindow != null && !immersiveWindow.IsDisposed)
					{
						TableLayoutPanel tableLayoutPanel = immersiveWindow.Controls.OfType<TableLayoutPanel>().FirstOrDefault();
						if (tableLayoutPanel != null && tableLayoutPanel.ColumnStyles.Count == 2 && sovereignDisplay)
						{
							tableLayoutPanel.ColumnStyles[0].Width = value;
							tableLayoutPanel.ColumnStyles[1].Width = 100 - value;
						}
					}
				});
				flowLayoutPanel.Controls.Add(RequiemButton("Reset reading layout", delegate
				{
					ExecuteGardenCommand("readingreset");
					window.Close();
					OpenReadingStudio();
				}));
				flowLayoutPanel.Controls.Add(RequiemButton("Open fullscreen", OpenImmersiveWindow));
				flowLayoutPanel.Controls.Add(new Label
				{
					Text = "Font appearance depends on the fonts installed in Windows. Escape always exits fullscreen. The docked panel keeps its controls visible.",
					Width = 585,
					Height = 65,
					ForeColor = muted,
					Margin = new Padding(4, 12, 4, 4)
				});
				window.FormClosed += delegate
				{
					if (readingWindow == window)
					{
						readingWindow = null;
					}
				};
				window.Show(FindForm());
			}
		}

		private void OpenSessionDashboard()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenSessionDashboard();
			}
			else
			{
				if (controlStopped)
				{
					return;
				}
				if (sessionWindow != null && !sessionWindow.IsDisposed)
				{
					sessionWindow.Activate();
					return;
				}
				Form window = RequiemWindow("Session dashboard", new Size(830, 700));
				sessionWindow = window;
				Label label = new Label();
				label.Text = "Every passage is progress";
				label.Dock = DockStyle.Top;
				label.Height = 45;
				label.Font = new Font("Segoe UI", 20f, FontStyle.Bold);
				label.ForeColor = text;
				Label value = label;
				Label label2 = new Label();
				label2.Text = "Live counters for this plugin session. Paused playback adds no time. You can save a text report.";
				label2.Dock = DockStyle.Top;
				label2.Height = 48;
				label2.ForeColor = lavender;
				Label value2 = label2;
				Label summary = new Label
				{
					Dock = DockStyle.Top,
					Height = 340,
					Font = new Font("Segoe UI", 16f),
					ForeColor = text,
					Padding = new Padding(20, 22, 20, 20),
					AccessibleName = "Session totals"
				};
				Panel panel = new Panel();
				panel.Dock = DockStyle.Fill;
				panel.AutoScroll = true;
				panel.AccessibleName = "Scrollable session totals";
				Panel panel2 = panel;
				panel2.Controls.Add(summary);
				Label label3 = new Label();
				label3.Dock = DockStyle.Bottom;
				label3.Height = 70;
				label3.ForeColor = muted;
				label3.Text = "Completed passes count when an active A/B loop reaches B. Pass targets count when a finite goal finishes. These counters use playback; they do not grade your voice.";
				Label value3 = label3;
				FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
				flowLayoutPanel.Dock = DockStyle.Bottom;
				flowLayoutPanel.Height = 52;
				FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
				window.Controls.Add(panel2);
				window.Controls.Add(value2);
				window.Controls.Add(value);
				window.Controls.Add(value3);
				window.Controls.Add(flowLayoutPanel2);
				Action refresh = delegate
				{
					summary.Text = "PLAYBACK              " + AscensionTools.SessionTime(sessionListeningMs) + "\n\nA/B PRACTICE          " + AscensionTools.SessionTime(sessionPracticeMs) + "\n\nSONGS PLAYED          " + sessionTracks.Count + "\n\nCOMPLETED PASSES      " + sessionPasses + "\n\nPASS TARGETS          " + sessionPassages + "       SETS   " + sessionSets;
				};
				flowLayoutPanel2.Controls.Add(RequiemButton("Save session report", delegate
				{
					using SaveFileDialog saveFileDialog = new SaveFileDialog
					{
						Filter = "Text report|*.txt",
						DefaultExt = "txt",
						AddExtension = true,
						FileName = "Shadow_Garden_session_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".txt"
					};
					if (saveFileDialog.ShowDialog(window) == DialogResult.OK)
					{
						try
						{
							File.WriteAllText(saveFileDialog.FileName, SessionReport());
							Flash("Session report saved");
							return;
						}
						catch (Exception ex)
						{
							MessageBox.Show(window, "Could not save this report. " + ex.Message, "Shadow Garden", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
							return;
						}
					}
				}));
				flowLayoutPanel2.Controls.Add(RequiemButton("Reset session counters", delegate
				{
					ResetSession();
					refresh();
				}));
				flowLayoutPanel2.Controls.Add(RequiemButton("Practice passages", OpenPassageLibrary));
				System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer
				{
					Interval = 500
				};
				clock.Tick += delegate
				{
					refresh();
				};
				window.FormClosed += delegate
				{
					clock.Stop();
					clock.Dispose();
					if (sessionWindow == window)
					{
						sessionWindow = null;
					}
				};
				refresh();
				clock.Start();
				window.Show(FindForm());
			}
		}

		private static void DrawHeaderText(Graphics g, string value, Font font, Color color, RectangleF bounds, bool centered = false)
		{
			Rectangle bounds2 = Rectangle.Round(bounds);
			if (bounds2.Width > 0 && bounds2.Height > 0)
			{
				TextFormatFlags textFormatFlags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.PreserveGraphicsTranslateTransform | TextFormatFlags.NoPadding;
				if (centered)
				{
					textFormatFlags |= TextFormatFlags.HorizontalCenter;
				}
				TextRenderer.DrawText(g, FitHeaderText(g, value, font, bounds2.Width), font, bounds2, color, textFormatFlags);
			}
		}

		private static string FitHeaderText(Graphics g, string value, Font font, int width)
		{
			value = AscensionTools.CleanText(value, 512);
			TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
			if (TextRenderer.MeasureText(g, value, font, Size.Empty, flags).Width <= width)
			{
				return value;
			}
			if (TextRenderer.MeasureText(g, "…", font, Size.Empty, flags).Width > width)
			{
				return "";
			}
			int num = 0;
			int num2 = value.Length;
			while (num < num2)
			{
				int num3 = num + (num2 - num + 1) / 2;
				int length = ((num3 > 0 && num3 < value.Length && char.IsHighSurrogate(value[num3 - 1])) ? (num3 - 1) : num3);
				if (TextRenderer.MeasureText(g, value.Substring(0, length) + "…", font, Size.Empty, flags).Width <= width)
				{
					num = num3;
				}
				else
				{
					num2 = num3 - 1;
				}
			}
			if (num > 0 && num < value.Length && char.IsHighSurrogate(value[num - 1]))
			{
				num--;
			}
			return value.Substring(0, num) + "…";
		}

		private void CompactLyricsMenu(ContextMenuStrip menu)
		{
			List<ToolStripItem> source = menu.Items.Cast<ToolStripItem>().ToList();
			menu.Items.Clear();
			List<ToolStripMenuItem> remaining = source.OfType<ToolStripMenuItem>().ToList();
			foreach (ToolStripSeparator item in source.OfType<ToolStripSeparator>())
			{
				item.Dispose();
			}
			Func<string, ToolStripMenuItem> take = delegate(string prefix)
			{
				ToolStripMenuItem toolStripMenuItem7 = remaining.FirstOrDefault((ToolStripMenuItem i) => i.Text.StartsWith(prefix, StringComparison.Ordinal));
				if (toolStripMenuItem7 != null)
				{
					remaining.Remove(toolStripMenuItem7);
				}
				return toolStripMenuItem7;
			};
			Action<ToolStripItemCollection, string, string> action = delegate(ToolStripItemCollection target, string prefix, string caption)
			{
				ToolStripMenuItem toolStripMenuItem7 = take(prefix);
				if (toolStripMenuItem7 != null)
				{
					if (caption != null)
					{
						toolStripMenuItem7.Text = caption;
					}
					target.Add(toolStripMenuItem7);
				}
			};
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("Stage setup (Ctrl+Shift+O)");
			toolStripMenuItem.Click += delegate
			{
				RunMenuAction(menu, RootView.OpenPerformanceHub);
			};
			menu.Items.Add(toolStripMenuItem);
			ToolStripMenuItem toolStripMenuItem2 = new ToolStripMenuItem("Lyrics Workshop (Ctrl+Shift+W)");
			toolStripMenuItem2.Click += delegate
			{
				RunMenuAction(menu, RootView.OpenLyricsWorkshop);
			};
			menu.Items.Add(toolStripMenuItem2);
			ToolStripMenuItem toolStripMenuItem3 = new ToolStripMenuItem("Fix lyric sync");
			toolStripMenuItem3.Click += delegate
			{
				RunMenuAction(menu, RootView.OpenSignatureSongTools);
			};
			menu.Items.Add(toolStripMenuItem3);
			action(menu.Items, "Find lyrics in this song", null);
			action(menu.Items, "Music videos", null);
			var watch = new ToolStripMenuItem("Watch current song");
			watch.Click += delegate { RunMenuAction(menu, RootView.WatchCurrentSong); };
			menu.Items.Add(watch);
			action(menu.Items, remaining.Any((ToolStripMenuItem i) => i.Text.StartsWith("Open immersive full-screen", StringComparison.Ordinal)) ? "Open immersive full-screen" : "Exit immersive full-screen", "Fullscreen");
			action(menu.Items, remaining.Any((ToolStripMenuItem i) => i.Text.StartsWith("Open floating mini lyrics", StringComparison.Ordinal)) ? "Open floating mini lyrics" : "Close floating mini lyrics", "Floating lyrics");
			foreach (ToolStripMenuItem item2 in menu.Items.OfType<ToolStripMenuItem>())
			{
				if (item2.Text == "Fullscreen")
				{
					item2.Checked = RootView.immersiveWindow != null && !RootView.immersiveWindow.IsDisposed;
				}
				if (item2.Text == "Floating lyrics")
				{
					item2.Checked = RootView.miniWindow != null && !RootView.miniWindow.IsDisposed;
				}
			}
			ToolStripMenuItem toolStripMenuItem4 = new ToolStripMenuItem("Practice");
			string[] array = new string[7] { "A/B practice", "Saved practice passages", "Sing from memory", "Timing coach", "Session dashboard", "Lyric timeline", "Saved moments" };
			foreach (string arg in array)
			{
				action(toolStripMenuItem4.DropDownItems, arg, null);
			}
			AddEncoreEntry(toolStripMenuItem4, menu);
			AddSingingEntry(toolStripMenuItem4, menu);
			menu.Items.Add(toolStripMenuItem4);
			action(menu.Items, "Appearance studio and presets", "Appearance");
			action(menu.Items, "Command launcher", null);
			menu.Items.Add(new ToolStripSeparator());
			ToolStripMenuItem toolStripMenuItem5 = new ToolStripMenuItem("Advanced");
			ToolStripMenuItem toolStripMenuItem6 = new ToolStripMenuItem("Signature Edition — by Wade Stuurman");
			toolStripMenuItem6.Click += delegate
			{
				RunMenuAction(menu, RootView.OpenSignatureStudio);
			};
			toolStripMenuItem5.DropDownItems.Add(toolStripMenuItem6);
			action(toolStripMenuItem5.DropDownItems, "V8.1 FINAL CUT", "All settings…");
			action(toolStripMenuItem5.DropDownItems, "Reading and fullscreen studio", null);
			action(toolStripMenuItem5.DropDownItems, "Sovereign quality preset", null);
			action(toolStripMenuItem5.DropDownItems, "Create lyric card", null);
			Dictionary<string, ToolStripMenuItem> dictionary = new Dictionary<string, ToolStripMenuItem>();
			string[] array2 = new string[6] { "Display and layout", "Fullscreen and overlay", "Motion and performance", "Lyrics and sources", "Timing", "Help and recovery" };
			foreach (string key in array2)
			{
				ToolStripMenuItem value = new ToolStripMenuItem(key);
				dictionary.Add(key, value);
				toolStripMenuItem5.DropDownItems.Add(value);
			}
			foreach (ToolStripMenuItem item3 in remaining)
			{
				string text = item3.Text.ToLowerInvariant();
				string key2 = "Display and layout";
				if (text.Contains("diagnostic") || text.Contains("keyboard") || text.Contains("recovery"))
				{
					key2 = "Help and recovery";
				}
				else if (text.Contains("fullscreen") || text.Contains("full-screen") || text.Contains("immersive") || text.Contains("floating") || text.Contains("overlay"))
				{
					key2 = "Fullscreen and overlay";
				}
				else if (text.StartsWith("lyrics timing") || text.StartsWith("timing:") || text.Contains("calibration"))
				{
					key2 = "Timing";
				}
				else if (text.Contains("motion") || text.Contains("glow") || text.Contains("sigil") || text.Contains("atomic sparks") || text.Contains("animation") || text.Contains("audio-reactive"))
				{
					key2 = "Motion and performance";
				}
				else if (text.Contains("source") || text.Contains("edit current") || text.Contains("lrclib") || text.Contains("reload") || text.Contains("subtitle") || text.Contains("timestamp tools"))
				{
					key2 = "Lyrics and sources";
				}
				if (item3.Text.StartsWith("V8.1 ", StringComparison.Ordinal))
				{
					item3.Text = item3.Text.Substring(5);
				}
				if (item3.Text == "Requiem V10 header & playback controls")
				{
					item3.Text = "Classic header and playback controls";
				}
				dictionary[key2].DropDownItems.Add(item3);
			}
			menu.Items.Add(toolStripMenuItem5);
            QuickSyncDialog.AddMenu(this, menu);
            AddEclipseEntries(menu);
			Font font = new Font("Segoe UI", 10f);
			menu.Font = font;
			menu.BackColor = panel;
			menu.ForeColor = this.text;
			menu.ShowImageMargin = false;
			menu.ShowCheckMargin = true;
			menu.Renderer = new ToolStripProfessionalRenderer(new GardenMenuColors(panel, panelBright, divider, purpleDeep));
			foreach (ToolStripItem item4 in WalkMenuItems(menu.Items))
			{
				item4.ForeColor = this.text;
				item4.BackColor = panel;
			}
			if (menu is SafeContextMenuStrip safeContextMenuStrip)
			{
				safeContextMenuStrip.LifetimeReleased += delegate
				{
					font.Dispose();
				};
			}
		}

		private static IEnumerable<ToolStripItem> WalkMenuItems(ToolStripItemCollection items)
		{
			foreach (ToolStripItem item in items)
			{
				yield return item;
				if (!(item is ToolStripMenuItem group))
				{
					continue;
				}
				foreach (ToolStripItem item2 in WalkMenuItems(group.DropDownItems))
				{
					yield return item2;
				}
			}
		}

		private void CloseEncoreStudio()
		{
			if (encoreWindow != null && !encoreWindow.IsDisposed)
			{
				encoreWindow.Close();
			}
			encoreWindow = null;
		}

		private void ResetEncoreLyrics()
		{
			CloseEncoreStudio();
			encoreRoles.Clear();
			encorePaces.Clear();
			lastEncoreCue = "";
			encoreCueBounds = RectangleF.Empty;
		}

		private void ResetEncoreTrack(bool changed)
		{
			ResetEncoreLyrics();
			if (changed)
			{
				previousEncoreLyrics = null;
				previousEncoreOffset = 0;
			}
			if (parentPanel == null)
			{
				encorePlan = EncoreTools.LoadPlan(settingsFolder, trackIdentity);
			}
		}

		private void ReleaseEncoreResources()
		{
			CloseEncoreStudio();
			encoreRoles.Clear();
			encorePaces.Clear();
			previousEncoreLyrics = null;
		}

		private bool SaveEncorePlan()
		{
			encorePlan = EncoreTools.NormalizePlan(encorePlan);
			encoreRoles.Clear();
			return EncoreTools.SavePlan(settingsFolder, trackIdentity, encorePlan);
		}

		private int EncoreSinger(LyricLine line)
		{
			if (!RootView.encoreRoles.TryGetValue(line, out var value))
			{
				value = EncoreTools.SingerFor(RootView.encorePlan, line);
				RootView.encoreRoles[line] = value;
			}
			return value;
		}

		private int EncorePace(LyricLine line)
		{
			if (!RootView.encorePaces.TryGetValue(line, out var value))
			{
				value = EncoreTools.Pace(line);
				RootView.encorePaces[line] = value;
			}
			return value;
		}

		private bool UseEncoreTiming(TapSyncSession session, string identity)
		{
			if (controlStopped || identity.Length == 0 || identity != trackIdentity || session == null)
			{
				return false;
			}
			LyricsDocument lyricsDocument = session.Build();
			if (lyricsDocument == null)
			{
				Flash("Capture every lyric line before applying this draft.");
				return false;
			}
			LyricsDocument lyricsDocument2 = document;
			int num = lyricOffsetMs;
			try
			{
				if (this.ManualLyricsSaved != null)
				{
					this.ManualLyricsSaved(lyricsDocument);
				}
				else
				{
					SetLyrics(lyricsDocument);
				}
			}
			catch (Exception error)
			{
				EncoreTimingSaveFailed("Could not save timing. Your draft is kept. ", error);
				return false;
			}
			previousEncoreLyrics = lyricsDocument2;
			previousEncoreOffset = num;
			AdjustLyricOffset(-lyricOffsetMs);
			Flash("New line timing saved for this song · word flow is estimated");
			return true;
		}

		private bool RestoreEncoreTiming()
		{
			if (controlStopped || previousEncoreLyrics == null)
			{
				Flash("There is no previous lyric version in this session.");
				return false;
			}
			LyricsDocument lyricsDocument = previousEncoreLyrics;
			int num = previousEncoreOffset;
			try
			{
				if (this.ManualLyricsSaved != null)
				{
					this.ManualLyricsSaved(lyricsDocument);
				}
				else
				{
					SetLyrics(lyricsDocument);
				}
			}
			catch (Exception error)
			{
				EncoreTimingSaveFailed("Could not restore timing. Your previous version is kept. ", error);
				return false;
			}
			previousEncoreLyrics = null;
			AdjustLyricOffset(num - lyricOffsetMs);
			Flash("Previous lyrics and song offset restored");
			return true;
		}

		private void EncoreTimingSaveFailed(string explanation, Exception error)
		{
			string messageText = explanation + AscensionTools.CleanText(error.Message, 140);
			Flash(messageText);
			if (encoreWindow != null && !encoreWindow.IsDisposed)
			{
				Label label = encoreWindow.Controls.OfType<Label>().FirstOrDefault((Label label2) => label2.AccessibleName == "Encore status");
				if (label != null)
				{
					label.Text = messageText;
				}
			}
		}

		private bool SaveEncoreSections(IEnumerable<RehearsalSection> selected, int passes, int lead)
		{
			if (parentPanel != null)
			{
				return parentPanel.SaveEncoreSections(selected, passes, lead);
			}
			List<PracticePassage> list = savedPassages.Select((PracticePassage p) => p.Copy()).ToList();
			int num = 0;
			foreach (RehearsalSection section in (selected ?? ((IEnumerable<RehearsalSection>)new RehearsalSection[0])).Where((RehearsalSection s) => s != null))
			{
				if (!RequiemTools.ValidRange(section.StartMs, section.EndMs, AudioDuration()))
				{
					continue;
				}
				PracticePassage practicePassage = list.FirstOrDefault((PracticePassage p) => p.StartMs == section.StartMs && p.EndMs == section.EndMs);
				if (practicePassage != null || list.Count < 32)
				{
					if (practicePassage == null)
					{
						PracticePassage practicePassage2 = new PracticePassage();
						practicePassage2.Id = Guid.NewGuid().ToString("N");
						practicePassage = practicePassage2;
						list.Add(practicePassage);
					}
					practicePassage.StartMs = section.StartMs;
					practicePassage.EndMs = section.EndMs;
					practicePassage.Name = section.Name;
					practicePassage.Passes = Math.Max(1, Math.Min(100, passes));
					practicePassage.LeadInMs = Math.Max(0, Math.Min(3000, lead));
					num++;
				}
			}
			if (num == 0)
			{
				Flash("Choose a section; saved passages are limited to 32 per song.");
				return false;
			}
			if (!AscensionTools.SavePassages(settingsFolder, trackIdentity, list))
			{
				Flash("Could not save these rehearsal sections.");
				return false;
			}
			savedPassages = AscensionTools.NormalizePassages(list, AudioDuration());
			if (updatePassages != null)
			{
				updatePassages();
			}
			Flash(num + " rehearsal sections saved");
			return true;
		}

		private bool RunEncoreSections(IEnumerable<RehearsalSection> selected, int passes, int lead)
		{
			return StartPracticeSet(from s in selected ?? ((IEnumerable<RehearsalSection>)new RehearsalSection[0])
				where s != null
				select new PracticePassage
				{
					Name = s.Name,
					StartMs = s.StartMs,
					EndMs = s.EndMs,
					Passes = passes,
					LeadInMs = lead
				});
		}

		private bool SeekVocalLeadIn()
		{
			if (parentPanel != null)
			{
				return parentPanel.SeekVocalLeadIn();
			}
			PerformanceCue performanceCue = EncoreTools.Cue(document, ReadPosition());
			if (performanceCue.NextIndex < 0)
			{
				Flash("Skip lead-in is available during an intro or a long vocal gap.");
				return false;
			}
			int num = RequiemTools.PreRollStart(RequiemTools.AudioTime(document.Lines[performanceCue.NextIndex].StartMs, lyricOffsetMs, AudioDuration()), 2000);
			if (num <= AudioPosition())
			{
				Flash("The next vocals are already within the lead-in.");
				return false;
			}
			bool flag = SeekAudio(num);
			if (flag)
			{
				Flash("Two-second vocal lead-in");
			}
			return flag;
		}

		private void DrawEncoreCue(Graphics g)
		{
			lastEncoreCue = "";
			encoreCueBounds = RectangleF.Empty;
			if (!ShowEncoreCue)
			{
				return;
			}
			float lyricsCanvasWidth = LyricsCanvasWidth;
			encoreCueBounds = new RectangleF(18f, LyricsTop - EncoreCueHeight - SingingCueHeight + 2f, Math.Max(1f, lyricsCanvasWidth - 36f), 27f);
			long num = ReadPosition();
			PerformanceCue performanceCue = EncoreTools.Cue(document, num);
			int num2 = ((performanceCue.NextIndex >= 0) ? performanceCue.NextIndex : FindActiveLine(num));
			if (num2 < 0 || num2 >= document.Lines.Count)
			{
				return;
			}
			LyricLine line = document.Lines[num2];
			int num3 = EncoreSinger(line);
			string text = EncoreTools.SingerLabel(RootView.encorePlan, num3);
			Color color = num3 switch
			{
				3 => Color.FromArgb(140, 224, 203), 
				2 => gold, 
				_ => purple, 
			};
			if (performanceCue.NextIndex >= 0)
			{
				int num4 = Math.Max(1, (int)Math.Ceiling((double)performanceCue.RemainingMs / 1000.0));
				lastEncoreCue = ((performanceCue.RemainingMs <= 3000) ? "GET READY  " : (performanceCue.Instrumental ? "VOCALS RETURN  " : "FIRST VOCALS  ")) + num4 + "s  ·  " + text + (performanceCue.Estimated ? "  ·  estimated" : "");
			}
			else
			{
				lastEncoreCue = text + "  ·  LINE " + (num2 + 1) + " / " + document.Lines.Count;
				if (lyricsCanvasWidth >= 430f && EncorePace(line) > 0)
				{
					object obj = lastEncoreCue;
					lastEncoreCue = string.Concat(obj, "  ·  ≈", EncorePace(line), " words/min");
				}
			}
			using (GraphicsPath path = RoundedRect(encoreCueBounds, 10f))
			{
				using SolidBrush brush = new SolidBrush(panelBright);
				using Pen pen = new Pen(Color.FromArgb(110, color));
				g.FillPath(brush, path);
				g.DrawPath(pen, path);
			}
			DrawHeaderText(g, lastEncoreCue, GardenFont(9f, bold: true), color, new RectangleF(encoreCueBounds.X + 8f, encoreCueBounds.Y, encoreCueBounds.Width - 16f, encoreCueBounds.Height), centered: true);
		}

		private bool HandleEncoreShortcut(KeyEventArgs e)
		{
			if (!e.Control || !e.Shift || e.Alt)
			{
				return false;
			}
			if (e.KeyCode == Keys.E)
			{
				RootView.OpenEncoreStudio(0);
			}
			else
			{
				if (e.KeyCode != Keys.N)
				{
					return false;
				}
				RootView.SeekVocalLeadIn();
			}
			e.Handled = true;
			e.SuppressKeyPress = true;
			return true;
		}

		private bool ExecuteEncoreCommand(string id)
		{
			switch (id)
			{
			case "encore":
			case "sections":
				OpenEncoreStudio(0);
				return true;
			case "tapsync":
				OpenEncoreStudio(1);
				return true;
			case "duet":
			case "notes":
				OpenEncoreStudio(2);
				return true;
			case "subtitles":
				OpenEncoreStudio(3);
				return true;
			case "stagecues":
				stageCues = !stageCues;
				ResetReadingGeometry();
				BroadcastOptions();
				SavePreferences();
				RefreshGardenViews();
				Flash(stageCues ? "Stage cues enabled" : "Stage cues hidden");
				return true;
			case "vocallead":
				SeekVocalLeadIn();
				return true;
			case "restoretiming":
				RestoreEncoreTiming();
				return true;
			default:
				return false;
			}
		}

		private void AddEncoreEntry(ToolStripMenuItem practice, ContextMenuStrip menu)
		{
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("Encore Studio (Ctrl+Shift+E)");
			toolStripMenuItem.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					RootView.OpenEncoreStudio(0);
				});
			};
			practice.DropDownItems.Insert(0, toolStripMenuItem);
		}

		private DataGridView EncoreGrid(string name, params string[] columns)
		{
			DataGridView dataGridView = new DataGridView();
			dataGridView.Dock = DockStyle.Fill;
			dataGridView.BackgroundColor = panel;
			dataGridView.ForeColor = this.text;
			dataGridView.BorderStyle = BorderStyle.None;
			dataGridView.GridColor = divider;
			dataGridView.ReadOnly = true;
			dataGridView.AllowUserToAddRows = false;
			dataGridView.AllowUserToDeleteRows = false;
			dataGridView.AllowUserToResizeRows = false;
			dataGridView.RowHeadersVisible = false;
			dataGridView.MultiSelect = true;
			dataGridView.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
			dataGridView.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
			dataGridView.EnableHeadersVisualStyles = false;
			dataGridView.AccessibleName = name;
			dataGridView.ColumnHeadersHeight = 34;
			dataGridView.ScrollBars = ScrollBars.Vertical;
			DataGridView dataGridView2 = dataGridView;
			dataGridView2.DefaultCellStyle.BackColor = panel;
			dataGridView2.DefaultCellStyle.ForeColor = this.text;
			dataGridView2.DefaultCellStyle.SelectionBackColor = purpleDeep;
			dataGridView2.DefaultCellStyle.SelectionForeColor = Color.White;
			dataGridView2.AlternatingRowsDefaultCellStyle.BackColor = panelBright;
			dataGridView2.ColumnHeadersDefaultCellStyle.BackColor = panelBright;
			dataGridView2.ColumnHeadersDefaultCellStyle.ForeColor = lavender;
			dataGridView2.RowTemplate.Height = 32;
			foreach (string text in columns)
			{
				int index = dataGridView2.Columns.Add(text, text);
				dataGridView2.Columns[index].SortMode = DataGridViewColumnSortMode.NotSortable;
			}
			return dataGridView2;
		}

		private Label EncoreHelp(string value)
		{
			Label label = new Label();
			label.Text = value;
			label.Dock = DockStyle.Top;
			label.Height = 54;
			label.ForeColor = lavender;
			label.Padding = new Padding(2, 6, 2, 2);
			return label;
		}

		private FlowLayoutPanel EncoreActions(int height)
		{
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.Dock = DockStyle.Bottom;
			flowLayoutPanel.Height = height;
			flowLayoutPanel.WrapContents = true;
			flowLayoutPanel.AutoScroll = true;
			flowLayoutPanel.Padding = new Padding(0, 7, 0, 0);
			return flowLayoutPanel;
		}

		private NumericUpDown EncoreNumber(string name, int min, int max, int value, int width)
		{
			NumericUpDown numericUpDown = new NumericUpDown();
			numericUpDown.Minimum = min;
			numericUpDown.Maximum = max;
			numericUpDown.Value = Math.Max(min, Math.Min(max, value));
			numericUpDown.Width = width;
			numericUpDown.BackColor = panelBright;
			numericUpDown.ForeColor = text;
			numericUpDown.AccessibleName = name;
			numericUpDown.Margin = new Padding(4, 8, 12, 4);
			return numericUpDown;
		}

		private void OpenEncoreStudio(int pageIndex)
		{
			if (parentPanel != null)
			{
				parentPanel.OpenEncoreStudio(pageIndex);
			}
			else
			{
				if (controlStopped)
				{
					return;
				}
				if (encoreWindow != null && !encoreWindow.IsDisposed)
				{
					EncorePages encorePages = encoreWindow.Controls.OfType<EncorePages>().First();
					encorePages.SelectedIndex = Math.Max(0, Math.Min(3, pageIndex));
					encoreWindow.Activate();
					return;
				}
				Form window = RequiemWindow("Encore Studio", new Size(1000, 800));
				window.MinimumSize = new Size(800, 660);
				encoreWindow = window;
				string identity = trackIdentity;
				LyricsDocument snapshot = document;
				int duration = AudioDuration();
				Func<bool> current = () => !controlStopped && !window.IsDisposed && identity == trackIdentity && object.ReferenceEquals(snapshot, document);
				TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
				tableLayoutPanel.Dock = DockStyle.Top;
				tableLayoutPanel.Height = 68;
				tableLayoutPanel.ColumnCount = 2;
				tableLayoutPanel.RowCount = 2;
				TableLayoutPanel tableLayoutPanel2 = tableLayoutPanel;
				tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70f));
				tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
				tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
				tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
				tableLayoutPanel2.Controls.Add(new Label
				{
					Text = "ENCORE STUDIO",
					Dock = DockStyle.Fill,
					Font = new Font("Segoe UI", 18f, FontStyle.Bold),
					ForeColor = purple
				}, 0, 0);
				tableLayoutPanel2.Controls.Add(new Label
				{
					Text = ((title.Length > 0) ? (title + "  /  " + artist) : "Play a song to start"),
					Dock = DockStyle.Fill,
					AutoEllipsis = true,
					ForeColor = lavender
				}, 0, 1);
				Label clock = new Label
				{
					Dock = DockStyle.Fill,
					ForeColor = gold,
					TextAlign = ContentAlignment.MiddleRight,
					AccessibleName = "Encore playback clock",
					Text = (IsPlaybackActive() ? "PLAYING  " : "PAUSED  ") + StudioTools.Clock(AudioPosition()) + " / " + StudioTools.Clock(duration)
				};
				tableLayoutPanel2.Controls.Add(clock, 1, 0);
				tableLayoutPanel2.Controls.Add(new Label
				{
					Text = "F8 stamp  ·  F7 undo",
					Dock = DockStyle.Fill,
					ForeColor = lavender,
					TextAlign = ContentAlignment.MiddleRight
				}, 1, 1);
				Label status = new Label
				{
					Dock = DockStyle.Bottom,
					Height = 42,
					ForeColor = lavender,
					AccessibleName = "Encore status",
					Padding = new Padding(3, 8, 3, 2)
				};
				EncorePages tabs = new EncorePages(bg, text, purple, panelBright, divider)
				{
					Dock = DockStyle.Fill,
					AccessibleName = "Encore pages"
				};
				string[] array = new string[4] { "Rehearse", "Tap sync", "Duet & notes", "Subtitles" };
				foreach (string name in array)
				{
					tabs.AddPage(name);
				}
				window.Controls.Add(tabs);
				window.Controls.Add(tableLayoutPanel2);
				window.Controls.Add(status);
				List<RehearsalSection> sections = EncoreTools.Sections(snapshot, lyricOffsetMs, duration);
				Panel panel = tabs.Pages[0];
				DataGridView sectionGrid = EncoreGrid("Suggested rehearsal sections", "Passage", "Audio range", "Lines", "Peak pace");
				sectionGrid.Columns[0].FillWeight = 48f;
				sectionGrid.Columns[1].FillWeight = 23f;
				sectionGrid.Columns[2].FillWeight = 10f;
				sectionGrid.Columns[3].FillWeight = 19f;
				foreach (RehearsalSection item in sections)
				{
					int index = sectionGrid.Rows.Add(item.Name, StudioTools.Clock(item.StartMs) + " — " + StudioTools.Clock(item.EndMs), (item.LastLine - item.FirstLine + 1).ToString(), "≈" + item.PeakWpm + " words/min");
					sectionGrid.Rows[index].Tag = item;
				}
				Func<List<RehearsalSection>> selectedSections = () => (from DataGridViewRow row in sectionGrid.SelectedRows
					select row.Tag as RehearsalSection into s
					where s != null
					orderby s.StartMs
					select s).ToList();
				FlowLayoutPanel flowLayoutPanel = EncoreActions(115);
				NumericUpDown passes = EncoreNumber("Encore section passes", 1, 100, 3, 60);
				NumericUpDown lead = EncoreNumber("Encore section lead-in", 0, 3000, 1000, 90);
				lead.Increment = 250m;
				flowLayoutPanel.Controls.Add(new Label
				{
					Text = "Passes",
					AutoSize = true,
					ForeColor = lavender,
					Margin = new Padding(4, 12, 0, 0)
				});
				flowLayoutPanel.Controls.Add(passes);
				flowLayoutPanel.Controls.Add(new Label
				{
					Text = "Lead-in ms",
					AutoSize = true,
					ForeColor = lavender,
					Margin = new Padding(4, 12, 0, 0)
				});
				flowLayoutPanel.Controls.Add(lead);
				flowLayoutPanel.Controls.Add(RequiemButton("Run selected", delegate
				{
					if (current())
					{
						status.Text = (RunEncoreSections(selectedSections(), (int)passes.Value, (int)lead.Value) ? "Practice set started. Press Play if paused; final passes advance automatically." : "Choose a valid rehearsal section.");
					}
				}));
				flowLayoutPanel.Controls.Add(RequiemButton("Save selected", delegate
				{
					if (current())
					{
						status.Text = (SaveEncoreSections(selectedSections(), (int)passes.Value, (int)lead.Value) ? "Saved to this song's passage library." : "Could not save sections. Choose a range and check the 32-passage limit.");
					}
				}));
				flowLayoutPanel.Controls.Add(RequiemButton("Select repeats", delegate
				{
					sectionGrid.ClearSelection();
					foreach (DataGridViewRow item2 in (IEnumerable)sectionGrid.Rows)
					{
						if (((RehearsalSection)item2.Tag).Repeated)
						{
							item2.Selected = true;
						}
					}
					status.Text = "Repeated wording is detected from matching pairs of lyric lines.";
				}));
				flowLayoutPanel.Controls.Add(RequiemButton("Select fastest", delegate
				{
					sectionGrid.ClearSelection();
					RehearsalSection rehearsalSection = sections.OrderByDescending((RehearsalSection s) => s.PeakWpm).FirstOrDefault();
					if (rehearsalSection != null)
					{
						foreach (DataGridViewRow item3 in (IEnumerable)sectionGrid.Rows)
						{
							if (object.ReferenceEquals(item3.Tag, rehearsalSection))
							{
								item3.Selected = true;
							}
						}
					}
					status.Text = "Pace is an estimate from words and lyric timestamps; it does not score your voice.";
				}));
				flowLayoutPanel.Controls.Add(RequiemButton("Passage library", OpenPassageLibrary));
				CheckBox cuesToggle = new CheckBox
				{
					Text = "Stage cues",
					Checked = stageCues,
					AutoSize = true,
					ForeColor = lavender,
					AccessibleName = "Show stage cues",
					Margin = new Padding(10, 10, 4, 4)
				};
				cuesToggle.CheckedChanged += delegate
				{
					if (current() && cuesToggle.Checked != stageCues)
					{
						ExecuteGardenCommand("stagecues");
					}
				};
				flowLayoutPanel.Controls.Add(cuesToggle);
				sectionGrid.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs args)
				{
					if (current() && args.RowIndex >= 0)
					{
						SeekAudio(((RehearsalSection)sectionGrid.Rows[args.RowIndex].Tag).StartMs);
					}
				};
				panel.Controls.Add(sectionGrid);
				panel.Controls.Add(EncoreHelp("Select one or several passages, then run or save them. Labels come from section headings, repeated wording and gaps. Double-click a row to seek."));
				panel.Controls.Add(flowLayoutPanel);
				TapSyncDraft tapSyncDraft = EncoreTools.LoadDraft(settingsFolder, identity, duration);
				if (tapSyncDraft.Lines.Count == 0)
				{
					tapSyncDraft = EncoreTools.FromText((snapshot == null) ? "" : string.Join("\n", snapshot.Lines.Select((LyricLine l) => l.Text).ToArray()));
				}
				TapSyncSession sync = new TapSyncSession(tapSyncDraft, duration);
				Panel panel2 = tabs.Pages[1];
				Panel panel3 = new Panel();
				panel3.Dock = DockStyle.Top;
				panel3.Height = 135;
				Panel panel4 = panel3;
				TextBox input = new TextBox
				{
					Dock = DockStyle.Fill,
					Multiline = true,
					ScrollBars = ScrollBars.Vertical,
					MaxLength = 900000,
					BackColor = panelBright,
					ForeColor = text,
					AccessibleName = "Tap-sync lyric text",
					Text = string.Join(Environment.NewLine, sync.Draft.Lines.ToArray())
				};
				panel4.Controls.Add(input);
				panel4.Controls.Add(EncoreHelp("Paste one lyric line per row. Update the draft, play the song, then press F8 at each line's start. F7 undoes a stamp. Line timing highlights whole lines."));
				DataGridView tapGrid = EncoreGrid("Tap-sync lines", "Line", "Lyric", "Audio cue");
				tapGrid.MultiSelect = false;
				tapGrid.Columns[0].FillWeight = 9f;
				tapGrid.Columns[1].FillWeight = 72f;
				tapGrid.Columns[2].FillWeight = 19f;
				FlowLayoutPanel flowLayoutPanel2 = EncoreActions(144);
				NumericUpDown manual = EncoreNumber("Manual tap cue milliseconds", 0, Math.Max(1, duration), 0, 115);
				manual.Increment = 100m;
				Action<int> refillTap = delegate(int select)
				{
					tapGrid.Rows.Clear();
					for (int i = 0; i < sync.Draft.Lines.Count; i++)
					{
						tapGrid.Rows.Add((i + 1).ToString("00"), sync.Draft.Lines[i], (sync.Draft.Stamps[i] >= 0) ? EncoreTools.SubtitleTime(sync.Draft.Stamps[i], vtt: true) : "not stamped");
					}
					tapGrid.ClearSelection();
					if (tapGrid.Rows.Count > 0)
					{
						int index3 = Math.Max(0, Math.Min(select, tapGrid.Rows.Count - 1));
						tapGrid.CurrentCell = tapGrid.Rows[index3].Cells[0];
						tapGrid.Rows[index3].Selected = true;
					}
				};
				Action saveDraft = delegate
				{
					if (!EncoreTools.SaveDraft(settingsFolder, identity, sync.Draft, duration))
					{
						status.Text += "  Draft could not be saved; export an LRC when complete.";
					}
				};
				Action<int, int> updateTap = delegate(int changed, int select)
				{
					if (changed >= 0 && changed < tapGrid.Rows.Count)
					{
						tapGrid.Rows[changed].Cells[2].Value = ((sync.Draft.Stamps[changed] >= 0) ? EncoreTools.SubtitleTime(sync.Draft.Stamps[changed], vtt: true) : "not stamped");
					}
					if (tapGrid.Rows.Count != 0)
					{
						int index3 = Math.Max(0, Math.Min(select, tapGrid.Rows.Count - 1));
						tapGrid.ClearSelection();
						tapGrid.CurrentCell = tapGrid.Rows[index3].Cells[0];
						tapGrid.Rows[index3].Selected = true;
					}
				};
				Action capture = delegate
				{
					if (current())
					{
						if (!IsPlaybackActive())
						{
							status.Text = "Play the song before stamping. Manual cue correction also works while paused.";
						}
						else
						{
							int num3 = ((tapGrid.CurrentCell == null) ? (-1) : tapGrid.CurrentCell.RowIndex);
							if (!sync.Capture(num3, AudioPosition()))
							{
								status.Text = sync.Error;
							}
							else
							{
								int arg = ((num3 + 1 < sync.Draft.Lines.Count) ? (num3 + 1) : num3);
								updateTap(num3, arg);
								status.Text = sync.Completed + " / " + sync.Draft.Lines.Count + " lines stamped. Draft saved for this song.";
								saveDraft();
							}
						}
					}
				};
				Action undo = delegate
				{
					if (current())
					{
						int num3 = sync.Undo();
						if (num3 >= 0)
						{
							updateTap(num3, num3);
							status.Text = "Previous cue restored. Draft saved.";
							saveDraft();
						}
						else
						{
							status.Text = "No stamp to undo in this open studio.";
						}
					}
				};
				flowLayoutPanel2.Controls.Add(RequiemButton("Stamp line (F8)", capture));
				flowLayoutPanel2.Controls.Add(RequiemButton("Undo stamp (F7)", undo));
				flowLayoutPanel2.Controls.Add(RequiemButton("Update draft from text", delegate
				{
					if (current())
					{
						TapSyncDraft tapSyncDraft2 = EncoreTools.FromText(input.Text);
						if (tapSyncDraft2.Lines.Count == 0)
						{
							status.Text = "Paste some lyric lines first.";
						}
						else
						{
							for (int i = 0; i < Math.Min(tapSyncDraft2.Lines.Count, sync.Draft.Lines.Count); i++)
							{
								if (tapSyncDraft2.Lines[i] == sync.Draft.Lines[i])
								{
									tapSyncDraft2.Stamps[i] = sync.Draft.Stamps[i];
								}
							}
							sync = new TapSyncSession(tapSyncDraft2, duration);
							refillTap(Math.Max(0, sync.NextUntimed));
							status.Text = "Draft updated. Matching lines in the same row retain their cues; changed rows need stamping.";
							saveDraft();
						}
					}
				}));
				flowLayoutPanel2.Controls.Add(RequiemButton("Use new timing", delegate
				{
					if (current())
					{
						if (sync.Build() == null)
						{
							status.Text = "Stamp every line before applying this draft.";
						}
						else
						{
							saveDraft();
							UseEncoreTiming(sync, identity);
						}
					}
				}));
				flowLayoutPanel2.Controls.Add(RequiemButton("Restore previous timing", delegate
				{
					if (current())
					{
						RestoreEncoreTiming();
					}
				}));
				flowLayoutPanel2.Controls.Add(RequiemButton("Export LRC", delegate
				{
					string text = EncoreTools.DraftLrc(sync.Draft);
					if (text.Length == 0)
					{
						status.Text = "Stamp every line before exporting an LRC.";
					}
					else
					{
						EncoreSaveText(window, current, text, "LRC lyrics (*.lrc)|*.lrc", "lrc", status);
					}
				}));
				flowLayoutPanel2.Controls.Add(RequiemButton("Play / pause", delegate
				{
					if (current())
					{
						PlaybackAction("play");
					}
				}));
				flowLayoutPanel2.Controls.Add(new Label
				{
					Text = "Cue ms",
					AutoSize = true,
					ForeColor = lavender,
					Margin = new Padding(7, 13, 0, 0)
				});
				flowLayoutPanel2.Controls.Add(manual);
				flowLayoutPanel2.Controls.Add(RequiemButton("Apply manual cue", delegate
				{
					if (current())
					{
						int num3 = ((tapGrid.CurrentCell == null) ? (-1) : tapGrid.CurrentCell.RowIndex);
						if (!sync.Capture(num3, (int)manual.Value))
						{
							status.Text = sync.Error;
						}
						else
						{
							updateTap(num3, num3);
							status.Text = "Manual cue applied. F7 can undo it.";
							saveDraft();
						}
					}
				}));
				tapGrid.SelectionChanged += delegate
				{
					int num3 = ((tapGrid.CurrentCell == null) ? (-1) : tapGrid.CurrentCell.RowIndex);
					if (num3 >= 0 && num3 < sync.Draft.Stamps.Count && sync.Draft.Stamps[num3] >= 0)
					{
						manual.Value = Math.Min(manual.Maximum, sync.Draft.Stamps[num3]);
					}
				};
				panel2.Controls.Add(tapGrid);
				panel2.Controls.Add(panel4);
				panel2.Controls.Add(flowLayoutPanel2);
				refillTap(Math.Max(0, sync.NextUntimed));
				bool f8Held = false;
				bool f7Held = false;
				window.KeyDown += delegate(object sender, KeyEventArgs args)
				{
					if (tabs.SelectedIndex == 1 && !args.Control && !args.Alt && !args.Shift)
					{
						if (args.KeyCode == Keys.F8)
						{
							if (!f8Held)
							{
								capture();
							}
							f8Held = true;
							args.Handled = true;
							args.SuppressKeyPress = true;
						}
						else if (args.KeyCode == Keys.F7)
						{
							if (!f7Held)
							{
								undo();
							}
							f7Held = true;
							args.Handled = true;
							args.SuppressKeyPress = true;
						}
					}
				};
				window.KeyUp += delegate(object sender, KeyEventArgs args)
				{
					if (args.KeyCode == Keys.F8)
					{
						f8Held = false;
					}
					if (args.KeyCode == Keys.F7)
					{
						f7Held = false;
					}
				};
				window.Deactivate += delegate
				{
					f8Held = (f7Held = false);
				};
				Panel panel5 = tabs.Pages[2];
				TableLayoutPanel tableLayoutPanel3 = new TableLayoutPanel();
				tableLayoutPanel3.Dock = DockStyle.Top;
				tableLayoutPanel3.Height = 92;
				tableLayoutPanel3.ColumnCount = 2;
				tableLayoutPanel3.RowCount = 2;
				TableLayoutPanel tableLayoutPanel4 = tableLayoutPanel3;
				tableLayoutPanel4.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
				tableLayoutPanel4.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
				tableLayoutPanel4.Controls.Add(new Label
				{
					Text = "Singer A / lavender",
					ForeColor = purple,
					Dock = DockStyle.Fill
				}, 0, 0);
				tableLayoutPanel4.Controls.Add(new Label
				{
					Text = "Singer B / gold",
					ForeColor = gold,
					Dock = DockStyle.Fill
				}, 1, 0);
				TextBox singerA = new TextBox
				{
					Text = encorePlan.SingerA,
					MaxLength = 32,
					BackColor = panelBright,
					ForeColor = text,
					Dock = DockStyle.Top,
					AccessibleName = "Singer A name"
				};
				TextBox singerB = new TextBox
				{
					Text = encorePlan.SingerB,
					MaxLength = 32,
					BackColor = panelBright,
					ForeColor = text,
					Dock = DockStyle.Top,
					AccessibleName = "Singer B name"
				};
				tableLayoutPanel4.Controls.Add(singerA, 0, 1);
				tableLayoutPanel4.Controls.Add(singerB, 1, 1);
				TableLayoutPanel tableLayoutPanel5 = new TableLayoutPanel();
				tableLayoutPanel5.Dock = DockStyle.Fill;
				tableLayoutPanel5.ColumnCount = 2;
				tableLayoutPanel5.RowCount = 1;
				TableLayoutPanel tableLayoutPanel6 = tableLayoutPanel5;
				tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60f));
				tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
				DataGridView duetGrid = EncoreGrid("Duet lyric parts", "Line", "Lyric", "Singer");
				duetGrid.Columns[0].FillWeight = 10f;
				duetGrid.Columns[1].FillWeight = 64f;
				duetGrid.Columns[2].FillWeight = 26f;
				if (snapshot != null)
				{
					for (int num2 = 0; num2 < Math.Min(1500, snapshot.Lines.Count); num2++)
					{
						if (!LyricTimeline.IsSectionHeading(snapshot.Lines[num2].Text))
						{
							int index2 = duetGrid.Rows.Add(num2 + 1, snapshot.Lines[num2].Text, EncoreTools.SingerLabel(encorePlan, EncoreSinger(snapshot.Lines[num2])));
							duetGrid.Rows[index2].Tag = num2;
						}
					}
				}
				Panel panel6 = new Panel();
				panel6.Dock = DockStyle.Fill;
				panel6.Padding = new Padding(10, 0, 0, 0);
				Panel panel7 = panel6;
				TextBox notes = new TextBox
				{
					Multiline = true,
					ScrollBars = ScrollBars.Vertical,
					Dock = DockStyle.Fill,
					BackColor = panelBright,
					ForeColor = text,
					Text = encorePlan.Notes.Replace("\n", Environment.NewLine),
					MaxLength = 16000,
					AccessibleName = "Song rehearsal notes"
				};
				panel7.Controls.Add(notes);
				panel7.Controls.Add(new Label
				{
					Text = "Song notes / breathing / delivery",
					Dock = DockStyle.Top,
					Height = 29,
					ForeColor = lavender
				});
				tableLayoutPanel6.Controls.Add(duetGrid, 0, 0);
				tableLayoutPanel6.Controls.Add(panel7, 1, 0);
				bool dirty = false;
				int lastNoteEdit = Environment.TickCount;
				Action markDirty = delegate
				{
					dirty = true;
					lastNoteEdit = Environment.TickCount;
					status.Text = "Notes and names save automatically after typing stops.";
				};
				singerA.TextChanged += delegate
				{
					markDirty();
				};
				singerB.TextChanged += delegate
				{
					markDirty();
				};
				notes.TextChanged += delegate
				{
					markDirty();
				};
				Action refillRoles = delegate
				{
					foreach (DataGridViewRow item4 in (IEnumerable)duetGrid.Rows)
					{
						LyricLine line = snapshot.Lines[(int)item4.Tag];
						int num3 = EncoreSinger(line);
						item4.Cells[2].Value = EncoreTools.SingerLabel(encorePlan, num3);
						item4.Cells[2].Style.ForeColor = num3 switch
						{
							1 => purple, 
							3 => Color.FromArgb(140, 224, 203), 
							2 => gold, 
							_ => lavender, 
						};
					}
				};
				Func<bool> saveNotes = delegate
				{
					if (!current())
					{
						return false;
					}
					encorePlan.Notes = notes.Text;
					encorePlan.SingerA = singerA.Text;
					encorePlan.SingerB = singerB.Text;
					bool flag = SaveEncorePlan();
					dirty = !flag;
					lastNoteEdit = Environment.TickCount;
					status.Text = (flag ? "Song notes and duet roles saved." : "Could not save song notes. Your text is still in this window.");
					refillRoles();
					RefreshGardenViews();
					return flag;
				};
				Action<int> assign = delegate(int role)
				{
					if (current() && snapshot != null)
					{
						List<LyricLine> list = (from DataGridViewRow row in duetGrid.SelectedRows
							select snapshot.Lines[(int)row.Tag]).ToList();
						if (list.Count == 0)
						{
							status.Text = "Select one or several lyric rows first.";
						}
						else
						{
							EncoreTools.AssignSinger(encorePlan, list, role); ResetFlowChoreography(); immersiveControl?.ResetFlowChoreography();
							encoreRoles.Clear();
							dirty = true;
							if (role > 0 && !stageCues)
							{
								ExecuteGardenCommand("stagecues");
								cuesToggle.Checked = true;
							}
							saveNotes();
						}
					}
				};
				FlowLayoutPanel flowLayoutPanel3 = EncoreActions(58);
				flowLayoutPanel3.Controls.Add(RequiemButton("Assign A", delegate
				{
					assign(1);
				}));
				flowLayoutPanel3.Controls.Add(RequiemButton("Assign B", delegate
				{
					assign(2);
				}));
				flowLayoutPanel3.Controls.Add(RequiemButton("Together", delegate
				{
					assign(3);
				}));
				flowLayoutPanel3.Controls.Add(RequiemButton("Clear selected", delegate
				{
					assign(0);
				}));
				flowLayoutPanel3.Controls.Add(RequiemButton("Save notes", delegate
				{
					saveNotes();
				}));
				panel5.Controls.Add(tableLayoutPanel6);
				panel5.Controls.Add(tableLayoutPanel4);
				panel5.Controls.Add(EncoreHelp("Select lyric rows with Ctrl or Shift, then assign a singer. Stage cues show whose part is next; this guides rehearsal and does not separate vocals."));
				panel5.Controls.Add(flowLayoutPanel3);
				refillRoles();
				Panel panel8 = tabs.Pages[3];
				TextBox exportPreview = new TextBox
				{
					Dock = DockStyle.Fill,
					Multiline = true,
					ReadOnly = true,
					WordWrap = false,
					ScrollBars = ScrollBars.Both,
					BackColor = this.panel,
					ForeColor = text,
					Font = new Font("Consolas", 10f),
					AccessibleName = "Video subtitle preview"
				};
				FlowLayoutPanel flowLayoutPanel4 = EncoreActions(68);
				ComboBox format = new ComboBox
				{
					DropDownStyle = ComboBoxStyle.DropDownList,
					Width = 110,
					BackColor = panelBright,
					ForeColor = text,
					AccessibleName = "Subtitle format",
					Margin = new Padding(4, 10, 8, 4)
				};
				format.Items.AddRange(EncoreTools.SubtitleFormats);
				format.SelectedIndex = 0;
				CheckBox offset = new CheckBox
				{
					Text = "Include song offset",
					Checked = true,
					AutoSize = true,
					ForeColor = lavender,
					AccessibleName = "Include subtitle offset",
					Margin = new Padding(4, 12, 8, 4)
				};
				CheckBox roles = new CheckBox
				{
					Text = "Include singer labels",
					Checked = false,
					AutoSize = true,
					ForeColor = lavender,
					AccessibleName = "Include subtitle singer labels",
					Margin = new Padding(4, 12, 8, 4)
				};
				Action preview = delegate
				{
					exportPreview.Text = EncoreTools.Subtitles(snapshot, offset.Checked ? lyricOffsetMs : 0, duration, (string)format.SelectedItem, roles.Checked ? encorePlan : null).Replace("\n", Environment.NewLine);
				};
				format.SelectedIndexChanged += delegate
				{
					preview();
				};
				offset.CheckedChanged += delegate
				{
					preview();
				};
				roles.CheckedChanged += delegate
				{
					preview();
				};
				flowLayoutPanel4.Controls.Add(format);
				flowLayoutPanel4.Controls.Add(offset);
				flowLayoutPanel4.Controls.Add(roles);
				flowLayoutPanel4.Controls.Add(RequiemButton("Save subtitles", delegate
				{
					if (current())
					{
						string text = EncoreTools.Subtitles(snapshot, offset.Checked ? lyricOffsetMs : 0, duration, (string)format.SelectedItem, roles.Checked ? encorePlan : null);
						if (text.Length == 0 || text == "WEBVTT\n\n")
						{
							status.Text = "Subtitle export needs timed lyrics and a known song duration.";
						}
						else
						{
							bool flag = (string)format.SelectedItem == "WebVTT";
							EncoreSaveText(window, current, text, flag ? "WebVTT subtitles (*.vtt)|*.vtt" : "SRT subtitles (*.srt)|*.srt", flag ? "vtt" : "srt", status);
						}
					}
				}));
				panel8.Controls.Add(exportPreview);
				panel8.Controls.Add(EncoreHelp("Export the current song as SRT for your video editor or WebVTT. Cues follow existing lyric timing, stop at vocal ends, and include the song offset when checked."));
				panel8.Controls.Add(flowLayoutPanel4);
				preview();
				tabs.SelectedIndexChanged += delegate
				{
					if (tabs.SelectedIndex == 3)
					{
						preview();
					}
				};
				tabs.SelectedIndex = Math.Max(0, Math.Min(3, pageIndex));
				status.Text = sections.Count + " rehearsal sections · drafts, notes and duet roles are saved per song.";
				System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer
				{
					Interval = 200
				};
				tick.Tick += delegate
				{
					if (current())
					{
						clock.Text = (IsPlaybackActive() ? "PLAYING  " : "PAUSED  ") + StudioTools.Clock(AudioPosition()) + " / " + StudioTools.Clock(duration);
						if (dirty && Environment.TickCount - lastNoteEdit >= 1200)
						{
							saveNotes();
						}
					}
				};
				window.FormClosing += delegate
				{
					if (dirty && current())
					{
						saveNotes();
					}
				};
				window.FormClosed += delegate
				{
					tick.Stop();
					tick.Dispose();
					if (object.ReferenceEquals(encoreWindow, window))
					{
						encoreWindow = null;
					}
				};
				window.Show(FindForm());
				tick.Start();
			}
		}

		private void EncoreSaveText(Form window, Func<bool> current, string content, string filter, string extension, Label status)
		{
			if (!current())
			{
				return;
			}
			SaveFileDialog saveFileDialog = new SaveFileDialog();
			saveFileDialog.Filter = filter;
			saveFileDialog.DefaultExt = extension;
			saveFileDialog.AddExtension = true;
			saveFileDialog.FileName = EncoreTools.ExportName(title) + "." + extension;
			using SaveFileDialog saveFileDialog2 = saveFileDialog;
			if (saveFileDialog2.ShowDialog(window) != DialogResult.OK || !current())
			{
				return;
			}
			try
			{
				File.WriteAllText(saveFileDialog2.FileName, content.Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				status.Text = "Saved " + Path.GetFileName(saveFileDialog2.FileName);
			}
			catch (Exception ex)
			{
				status.Text = "Could not save: " + AscensionTools.CleanText(ex.Message, 150);
			}
		}

		public void SetAudioFile(string url)
		{
			singingFileUrl = url ?? "";
		}

		private string SingingSource()
		{
			string url = singingFileUrl;
			try
			{
				if (api.NowPlaying_GetFileUrl != null)
				{
					url = api.NowPlaying_GetFileUrl();
				}
			}
			catch (Exception)
			{
			}
			return SingingTools.LocalAudioPath(url);
		}

		private string SingingBackingFolder()
		{
			string text = SingingSource();
			if (text.Length != 0)
			{
				return Path.Combine(SingingEngineFiles.Shared, "stems", SingingTools.CacheKey(text, singingOptions.Profile));
			}
			return "";
		}

		private void LoadSingingOptions()
		{
			if (singingOptionsLoaded)
			{
				return;
			}
			singingOptionsLoaded = true;
			try
			{
				string text = Path.Combine(settingsFolder, "singing-v14.json");
				if (File.Exists(text) && new FileInfo(text).Length < 16384)
				{
					singingOptions = new JavaScriptSerializer().Deserialize<SingingOptions>(File.ReadAllText(text)) ?? new SingingOptions();
				}
			}
			catch (Exception)
			{
				singingOptions = new SingingOptions();
			}
			singingOptions.Gain = Math.Max(0, Math.Min(300, singingOptions.Gain));
			singingOptions.Backing = Math.Max(0, Math.Min(100, singingOptions.Backing));
			singingOptions.Guide = Math.Max(0, Math.Min(100, singingOptions.Guide));
			singingOptions.Offset = Math.Max(-500, Math.Min(500, singingOptions.Offset));
			if (singingOptions.Device != "auto" && singingOptions.Device != "cpu" && singingOptions.Device != "cuda")
			{
				singingOptions.Device = "auto";
			}
			if (singingOptions.Profile != "studio" && singingOptions.Profile != "fast")
			{
				singingOptions.Profile = "studio";
			}
		}

		private void SaveSingingOptions()
		{
			if (string.IsNullOrWhiteSpace(settingsFolder))
			{
				return;
			}
			try
			{
				SingingTools.WriteAtomic(Path.Combine(settingsFolder, "singing-v14.json"), new JavaScriptSerializer().Serialize(singingOptions));
			}
			catch (Exception ex)
			{
				singingMessage = "Could not save singing preferences: " + ex.Message;
			}
		}

		private void SingingStatus(string message)
		{
			singingMessage = message;
			if (refreshSingingWindow != null)
			{
				refreshSingingWindow();
			}
		}

		private void RefreshBacking()
		{
			singingBacking = null;
			try
			{
				string text = SingingBackingFolder();
				if (text.Length > 0)
				{
					singingBacking = SingingTools.ReadBacking(text, AudioDuration());
				}
				if (singingBacking == null && singingOptions.Profile == "studio" && SingingSource().Length > 0 && !string.IsNullOrWhiteSpace(settingsFolder))
				{
					singingBacking = SingingTools.ReadBacking(Path.Combine(settingsFolder, "singing-stems", SingingTools.CacheKey(SingingSource())), AudioDuration());
				}
			}
			catch (Exception ex)
			{
				SingingStatus("Cannot read the instrumental cache: " + ex.Message);
			}
		}

		private bool StartSinging(int input, int output, bool monitor)
		{
			if (parentPanel != null)
			{
				return parentPanel.StartSinging(input, output, monitor);
			}
			if(singingPair){Flash("Stop the duet inputs first.");return false;}
            if (CoachMicActive) { Flash("Stop the coach microphone first."); return false; }
            if (controlStopped || singingMic != null)
			{
				return false;
			}
			ISingingMicrophone singingMicrophone = null;
			try
			{
				singingMicrophone = singingMicFactory(input, output);ApplyFx(singingMicrophone);
				singingMicrophone.Configure((float)singingOptions.Gain / 100f, singingOptions.Gate, monitor);
				singingMicrophone.Start();
				singingMic = singingMicrophone;
				ResetReadingGeometry();
				RefreshGardenViews();
				SingingStatus(monitor ? "Mic live · headphone monitoring on." : "Mic live · level and sung-note detection on. Monitoring is off.");
				return true;
			}
			catch (Exception ex)
			{
				singingMicrophone?.Dispose();
				SingingStatus("Could not start the mic: " + ex.Message);
				return false;
			}
		}

		private void StopMicrophone()
		{
			if (singingMic != null)
			{
				ISingingMicrophone singingMicrophone = singingMic;
				singingMic = null;
				try
				{
					singingMicrophone.Dispose();
				}
				catch (Exception ex)
				{
					singingMessage = "Could not finish microphone cleanup: " + ex.Message;
				}
				ResetReadingGeometry();
				RefreshGardenViews();
			}
		}

		private bool SingingMuted()
		{
			if (api.Player_GetMute != IntPtr.Zero)
			{
				return HostApiDelegates.Get<SingingGetMuteDelegate>(api.Player_GetMute)();
			}
			return false;
		}

		private bool StartInstrumental(int output)
		{
			if (parentPanel != null)
			{
				return parentPanel.StartInstrumental(output);
            }
            if (personalSleep != null) { Flash("Cancel the sleep timer before starting instrumental mode"); return false; }
			if (controlStopped || singingImporting || singingPreparation != null || singingPlayer != null)
			{
				return false;
			}
			RefreshBacking();
			if (singingBacking == null)
			{
				SingingStatus("Prepare this song or import its full-length instrumental WAV on the Instrumental page.");
				return false;
			}
			IInstrumentalPlayer instrumentalPlayer = null;
			MusicBeeVolumeLease musicBeeVolumeLease = null;
			try
			{
				if (SingingMuted())
				{
					throw new InvalidOperationException("Unmute MusicBee before starting instrumental mode.");
				}
				if (api.Player_GetVolume == IntPtr.Zero || api.Player_SetVolume == IntPtr.Zero)
				{
					throw new InvalidOperationException("This MusicBee host does not provide volume control.");
				}
				SingingGetVolumeDelegate read = HostApiDelegates.Get<SingingGetVolumeDelegate>(api.Player_GetVolume);
				SingingSetVolumeDelegate write = HostApiDelegates.Get<SingingSetVolumeDelegate>(api.Player_SetVolume);
				musicBeeVolumeLease = new MusicBeeVolumeLease(() => read(), (float value) => write(value));
				instrumentalPlayer = singingPlayerFactory(singingBacking, output);
				instrumentalPlayer.Sync(AudioPosition(), playing: false);
				instrumentalPlayer.Start();
				musicBeeVolumeLease.Acquire();
				singingVolume = musicBeeVolumeLease;
				singingPlayer = instrumentalPlayer;
				singingRestoreError = "";
				ConfigureInstrumental();
				instrumentalPlayer.Sync(AudioPosition(), IsPlaybackActive());
				SingingStatus("Instrumental active · MusicBee controls timing. Adjust backing and guide levels here; Stop restores the original.");
				return true;
			}
			catch (Exception ex)
			{
				if (instrumentalPlayer != null)
				{
					try
					{
						instrumentalPlayer.Dispose();
					}
					catch (Exception)
					{
					}
				}
				string text = "";
				if (musicBeeVolumeLease != null)
				{
					try
					{
						musicBeeVolumeLease.Dispose();
					}
					catch (Exception ex3)
					{
						text = " Restore MusicBee's volume manually: " + ex3.Message;
						Flash(text);
					}
				}
				singingVolume = null;
				singingPlayer = null;
				SingingStatus("Could not start instrumental mode: " + ex.Message + text);
				return false;
			}
		}

		private void ConfigureInstrumental()
		{
			if (singingPlayer != null && singingVolume != null)
			{
				singingPlayer.Configure(singingVolume.Original * (float)singingOptions.Backing / 100f, (singingBacking != null && singingBacking.HasVocals) ? ((float)singingOptions.Guide / 100f) : 0f, singingOptions.Offset);
			}
		}

		private bool StopInstrumental()
		{
			IInstrumentalPlayer instrumentalPlayer = singingPlayer;
			singingPlayer = null;
			if (instrumentalPlayer != null)
			{
				try
				{
					instrumentalPlayer.Dispose();
				}
				catch (Exception ex)
				{
					singingMessage = "Instrumental cleanup failed: " + ex.Message;
				}
			}
			MusicBeeVolumeLease musicBeeVolumeLease = singingVolume;
			singingVolume = null;
			if (musicBeeVolumeLease != null)
			{
				singingRestoreError = "";
				try
				{
					musicBeeVolumeLease.Dispose();
				}
				catch (Exception ex2)
				{
					singingRestoreError = "Restore MusicBee's volume manually: " + ex2.Message;
					singingMessage = singingRestoreError;
					Flash(singingRestoreError);
				}
			}
			return singingRestoreError.Length == 0;
		}

		private void StopSinging()
		{
			ResetSingingAutoPlay(restorePlayback: true);
			StopMicrophone();
			bool flag = StopInstrumental();
			SingingStatus((!flag) ? singingRestoreError : ((singingTakePath.Length > 0) ? ("Mic off · take saved: " + singingTakePath) : "Mic off · original MusicBee playback restored."));
		}

		private void RecordSingingTake()
		{
			if (singingMic == null)
			{
				SingingStatus("Start singing before recording your voice.");
				return;
			}
			try
			{
				if (singingMic.Recording)
				{
					singingMic.StopRecording();
					SingingStatus("Voice-only WAV saved: " + singingTakePath);
					return;
				}
				string text = Path.Combine(SingingEngineFiles.Shared, "takes");
				Directory.CreateDirectory(text);
				string path = Path.Combine(text, "Voice_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".wav");
				singingMic.StartRecording(path);
				singingTakePath = path;
				SingingStatus("Recording your mic only. Click Finish take or Stop singing to save the WAV.");
			}
			catch (Exception ex)
			{
				SingingStatus("Could not record the take: " + ex.Message);
			}
		}

		private void PrepareInstrumental()
        {
            if (coachWindow?.IsAnalysing==true || alignmentAnalysis!=null)
            {
                SingingStatus("Wait for the other vocal analysis to finish.");
                return;
            }
			if (controlStopped || this.singingPreparation != null || singingImporting)
			{
				return;
			}
			if (singingPlayer != null)
			{
				SingingStatus("Return to original playback before preparing a new instrumental.");
				return;
			}
			try
			{
				string text = SingingSource();
				string text2 = SingingBackingFolder();
				if (text.Length == 0 || text2.Length == 0)
				{
					throw new InvalidOperationException("AI preparation needs a local song file. Streams cannot be prepared.");
				}
				if (AudioDuration() <= 0 || AudioDuration() > 1200000)
				{
					throw new InvalidOperationException("Choose a local song with a known duration of up to 20 minutes.");
				}
				ISingingPreparation singingPreparation = singingPreparationFactory();
				try
				{
					singingPreparation.Start(settingsFolder, text, text2, singingOptions.Device, singingOptions.Profile);
				}
				catch
				{
					singingPreparation.Dispose();
					throw;
				}
				singingJobFolder = text2;
				singingJobDuration = AudioDuration();
				this.singingPreparation = singingPreparation;
				SingingStatus("Preparing the local instrumental. The progress and any error appear here.");
			}
			catch (Exception ex)
			{
				ResetSingingAutoPlay(restorePlayback: true);
				SingingStatus(ex.Message);
			}
		}

		private bool SetSingingPlayback(bool playing)
		{
			if (IsPlaybackActive() == playing)
			{
				return true;
			}
			if (api.Player_PlayPause == IntPtr.Zero)
			{
				return false;
			}
			try
			{
				PlayerActionDelegate playerActionDelegate = HostApiDelegates.Get<PlayerActionDelegate>(api.Player_PlayPause);
				return playerActionDelegate() && IsPlaybackActive() == playing;
			}
			catch (Exception)
			{
				return false;
			}
		}

		private void MakeAndPlayInstrumental(int output)
		{
			if (parentPanel != null)
			{
				parentPanel.MakeAndPlayInstrumental(output);
			}
			else
			{
				if (controlStopped)
				{
					return;
				}
				if (singingPlayer != null)
				{
					if (StopInstrumental())
					{
						SingingStatus("Original MusicBee playback restored.");
					}
					return;
				}
				if (!singingImporting && singingPreparation == null && !singingAwaitingSetup)
				{
					try
					{
						LoadSingingOptions();
						if (SingingSource().Length == 0)
						{
							throw new InvalidOperationException("Choose a song file stored on this PC.");
						}
						singingOptions.Guide = 0;
						if (singingOptions.Backing == 0)
						{
							singingOptions.Backing = 100;
						}
						SaveSingingOptions();
						RefreshBacking();
						if (singingBacking != null)
						{
							if (StartInstrumental(output))
							{
								SetSingingPlayback(playing: true);
								SingingStatus("INSTRUMENTAL ONLY · guide vocals 0%. The microphone stays off until you start it.");
							}
						}
						else
						{
							singingAutoPlay = true;
							singingPendingTrack = trackIdentity;
							singingPendingOutput = output;
							singingPausedForPreparation = IsPlaybackActive() && SetSingingPlayback(playing: false);
							if (!SingingEngineFiles.Installed)
							{
								BeginSingingSetup(singingOptions.Device);
							}
							else
							{
								PrepareInstrumental();
							}
						}
						return;
					}
					catch (Exception ex)
					{
						ResetSingingAutoPlay(restorePlayback: true);
						SingingStatus(ex.Message);
						return;
					}
				}
				SingingStatus("Finish or cancel the active preparation first.");
			}
		}

		private void BeginSingingSetup(string device)
		{
			if (singingAwaitingSetup || singingPreparation != null || singingImporting)
			{
				return;
			}
			try
			{
				Directory.CreateDirectory(SingingEngineFiles.Root);
				string path = Path.Combine(SingingEngineFiles.Root, "ready-v15.json");
				if (File.Exists(path))
				{
					File.Delete(path);
				}
				singingSetupStarted = DateTime.UtcNow;
				singingOptions.Device = device;
				SaveSingingOptions();
				if (singingSetupFactory == null)
				{
					singingSetupFactory = (string requested, string profile) => SingingEngineFiles.Setup(settingsFolder, requested, profile);
				}
				singingSetupProcess = singingSetupFactory(device, singingOptions.Profile);
				singingAwaitingSetup = true;
				SingingStatus("Setting up the local AI engine. The setup window shows downloads; preparation follows when ready.");
			}
			catch (Exception ex)
			{
				ResetSingingAutoPlay(restorePlayback: true);
				SingingStatus("AI setup could not start: " + ex.Message);
			}
		}

		private void RetrySingingCpu()
		{
			if (singingPreparation == null && !singingImporting && !singingAwaitingSetup)
			{
				singingOptions.Device = "cpu";
				SaveSingingOptions();
				if (SingingEngineFiles.Installed)
				{
					MakeAndPlayInstrumental(singingPendingOutput);
					return;
				}
				singingAutoPlay = true;
				singingPendingTrack = trackIdentity;
				singingPausedForPreparation = IsPlaybackActive() && SetSingingPlayback(playing: false);
				BeginSingingSetup("cpu");
			}
		}

		private void ResetSingingAutoPlay(bool restorePlayback)
		{
			bool flag = restorePlayback && singingPausedForPreparation && singingPendingTrack == trackIdentity;
			singingAutoPlay = false;
			singingPausedForPreparation = false;
			singingPendingTrack = "";
			if (flag)
			{
				SetSingingPlayback(playing: true);
			}
		}

		private void CancelPreparation()
		{
			ResetSingingAutoPlay(restorePlayback: true);
			if (singingImporting)
			{
				singingGeneration++;
				singingImporting = false;
				SingingStatus("Instrumental import cancelled. Completed cache is preserved.");
			}
			if (singingAwaitingSetup)
			{
				singingAwaitingSetup = false;
				if (singingSetupProcess != null)
				{
					singingSetupProcess.Dispose();
					singingSetupProcess = null;
				}
				SingingStatus("Automatic preparation stopped. The visible setup window can finish independently.");
			}
			if (this.singingPreparation != null)
			{
				ISingingPreparation singingPreparation = this.singingPreparation;
				this.singingPreparation = null;
				singingPreparation.Dispose();
				SingingStatus("Instrumental preparation cancelled. Any completed cache is preserved.");
			}
		}

		private void ImportInstrumental(string path)
		{
			if (singingPreparation != null || singingImporting || singingPlayer != null || controlStopped)
			{
				return;
			}
			try
			{
				string folder = SingingBackingFolder();
				int duration = AudioDuration();
				int generation = singingGeneration;
				if (folder.Length == 0)
				{
					throw new InvalidOperationException("Choose a local MusicBee song before importing its matching instrumental.");
				}
				singingImporting = true;
				SingingStatus("Checking and copying the instrumental WAV…");
				ThreadPool.QueueUserWorkItem(delegate
				{
					string failure = "";
					try
					{
						if (generation == singingGeneration)
						{
							SingingTools.ImportBacking(path, folder, duration, () => generation != singingGeneration);
						}
					}
					catch (Exception ex2)
					{
						failure = ex2.Message;
					}
					try
					{
						if (!base.IsDisposed && base.IsHandleCreated)
						{
							BeginInvoke((Action)delegate
							{
								if (generation == singingGeneration && !controlStopped)
								{
									singingImporting = false;
									RefreshBacking();
									SingingStatus((failure.Length == 0) ? "Instrumental imported. Match its start point with the original song before singing." : ("Import failed: " + failure));
								}
							});
						}
					}
					catch (InvalidOperationException)
					{
					}
				});
			}
			catch (Exception ex)
			{
				singingImporting = false;
				SingingStatus("Import failed: " + ex.Message);
			}
		}

		private void TickSinging()
		{
			if (parentPanel != null || controlStopped)
			{
				return;
			}
			int tickCount = Environment.TickCount;
			if (tickCount - lastSingingTick >= 0 && tickCount - lastSingingTick < 50)
			{
				return;
			}
			lastSingingTick = tickCount;
			if (singingMic != null && singingMic.Error.Length > 0)
			{
				string error = singingMic.Error;
				StopMicrophone();
				SingingStatus("Mic stopped: " + error);
			}
			if (singingPlayer != null)
			{
				try
				{
					if (singingPlayer.Error.Length > 0)
					{
						throw new IOException(singingPlayer.Error);
					}
					if (SingingMuted() || !singingVolume.StillOwned())
					{
						bool flag = StopInstrumental();
						SingingStatus(flag ? "Original playback restored after a MusicBee volume or mute change." : singingRestoreError);
					}
					else
					{
						singingPlayer.Sync(AudioPosition(), IsPlaybackActive());
					}
				}
				catch (Exception ex)
				{
					bool flag2 = StopInstrumental();
					SingingStatus("Instrumental stopped: " + ex.Message + (flag2 ? "" : (" · " + singingRestoreError)));
				}
			}
			if (singingAutoPlay && IsPlaybackActive())
			{
				singingPausedForPreparation = false;
			}
			if (singingAwaitingSetup)
			{
				SingingJobState singingJobState = SingingPaths.ReadState(SingingEngineFiles.SetupStatus);
				bool flag3 = singingJobState != null && File.GetLastWriteTimeUtc(SingingEngineFiles.SetupStatus) >= singingSetupStarted.AddSeconds(-2.0);
				if (SingingEngineFiles.Installed)
				{
					singingAwaitingSetup = false;
					if (singingSetupProcess != null)
					{
						singingSetupProcess.Dispose();
						singingSetupProcess = null;
					}
					if (singingAutoPlay && singingPendingTrack == trackIdentity)
					{
						PrepareInstrumental();
					}
					else
					{
						SingingStatus("AI engine and model are ready. Make & play instrumental is available.");
					}
				}
				else if (flag3 && singingJobState.Completed && !singingJobState.Success)
				{
					singingAwaitingSetup = false;
					ResetSingingAutoPlay(restorePlayback: true);
					if (singingSetupProcess != null)
					{
						singingSetupProcess.Dispose();
						singingSetupProcess = null;
					}
					SingingStatus(singingJobState.Message + " Use Repair / CPU to retry.");
				}
				else if (singingSetupProcess != null && singingSetupProcess.HasExited)
				{
					singingAwaitingSetup = false;
					ResetSingingAutoPlay(restorePlayback: true);
					SingingStatus("AI setup closed before it was ready. Use Repair / CPU; the setup log has the details.");
					singingSetupProcess.Dispose();
					singingSetupProcess = null;
				}
				else if (flag3)
				{
					singingMessage = singingJobState.Message;
				}
			}
			if (singingPreparation != null)
			{
				if (singingPreparation.Finished)
				{
					bool succeeded = singingPreparation.Succeeded;
					string text = singingPreparation.Message;
					BackingTrack backingTrack = null;
					try
					{
						backingTrack = SingingTools.ReadBacking(singingJobFolder, singingJobDuration);
					}
					catch (Exception ex2)
					{
						text = ex2.Message;
					}
					try
					{
						SingingTools.WriteAtomic(Path.Combine(SingingEngineFiles.Shared, "last-job.log"), singingPreparation.Log);
					}
					catch (Exception)
					{
					}
					singingPreparation.Dispose();
					singingPreparation = null;
					RefreshBacking();
					if (succeeded && backingTrack != null && singingAutoPlay && singingPendingTrack == trackIdentity && singingWindow != null && !singingWindow.IsDisposed)
					{
						bool flag4 = singingPausedForPreparation;
						ResetSingingAutoPlay(restorePlayback: false);
						singingOptions.Guide = 0;
						if (StartInstrumental(singingPendingOutput))
						{
							if (api.Player_SetPosition != null)
							{
								api.Player_SetPosition(0);
							}
							SetSingingPlayback(playing: true);
							SingingStatus("INSTRUMENTAL ONLY · starting from the beginning. Guide vocals 0%.");
						}
						else if (flag4)
						{
							SetSingingPlayback(playing: true);
						}
					}
					else
					{
						ResetSingingAutoPlay(restorePlayback: true);
						if (succeeded && backingTrack == null)
						{
							text = "The worker finished but no matching full-length backing was saved.";
						}
						SingingStatus((succeeded && backingTrack != null) ? "Instrumental saved. Select its song and quality, then Play instrumental only." : ("AI preparation failed: " + text + " · Retry CPU or open Details."));
					}
				}
				else
				{
					singingMessage = singingPreparation.Message;
				}
			}
			if (singingMic != null)
			{
				RefreshGardenViews();
			}
		}

		private void CloseSingingRoom()
		{
			Form form = singingWindow;
			singingWindow = null;
			if (form != null && !form.IsDisposed)
			{
				form.Close();
			}
		}

		private void ReleaseSingingResources(bool cancelJobs = true)
		{
			singingGeneration++;
			singingImporting = false;
			ResetSingingAutoPlay(restorePlayback: false);
			CloseTakeLibrary();
			CloseSingingRoom();
			StopMicrophone();
			StopInstrumental();
			if (cancelJobs)
			{
				CancelPreparation();
				singingAwaitingSetup = false;
				if (singingSetupProcess != null)
				{
					singingSetupProcess.Dispose();
					singingSetupProcess = null;
				}
			}
			refreshSingingWindow = null;
			singingBacking = null;
			singingCueBounds = RectangleF.Empty;
		}

		private void ResetSingingTrack()
		{
			ReleaseSingingResources(cancelJobs: false);
			singingFileUrl = "";
			singingTakePath = "";
			singingMessage = "Choose instrumental-only playback, or start your microphone on Sing.";
		}

		private bool HandleSingingShortcut(KeyEventArgs e)
		{
			if (!e.Control || !e.Shift || e.Alt || e.KeyCode != Keys.V)
			{
				return false;
			}
			RootView.OpenSingingRoom(1);
			e.Handled = true;
			e.SuppressKeyPress = true;
			return true;
		}

		private bool ExecuteSingingCommand(string id)
		{
			switch (id)
			{
			case "singing":
				OpenSingingRoom(0);
				return true;
			case "instrumental":
				OpenSingingRoom(1);
				return true;
			case "singingengine":
				OpenSingingRoom(2);
				return true;
			case "stopsinging":
				StopSinging();
				return true;
			case "singingtakes":
				OpenSingingFolder("singing-takes");
				return true;
			default:
				return false;
			}
		}

		private void OpenSingingFolder(string subfolder)
		{
			try
			{
				string text = Path.Combine(SingingEngineFiles.Shared, (subfolder == "singing-stems") ? "stems" : "takes");
				Directory.CreateDirectory(text);
				ProcessStartInfo processStartInfo = new ProcessStartInfo(text);
				processStartInfo.UseShellExecute = true;
				Process.Start(processStartInfo);
			}
			catch (Exception ex)
			{
				SingingStatus("Could not open the folder: " + ex.Message);
			}
		}

		private void AddSingingEntry(ToolStripMenuItem practice, ContextMenuStrip menu)
		{
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("Singing Room (Ctrl+Shift+V)");
			toolStripMenuItem.Click += delegate
			{
				RunMenuAction(menu, delegate
				{
					RootView.OpenSingingRoom(1);
				});
			};
			practice.DropDownItems.Insert(0, toolStripMenuItem);
		}

		private void DrawSingingCue(Graphics graphics)
		{
			singingCueBounds = RectangleF.Empty;
			if (!ShowSingingCue)
			{
				return;
			}
			VoiceReading reading = RootView.singingMic.Reading;
			singingCueBounds = new RectangleF(18f, LyricsTop - SingingCueHeight + 2f, Math.Max(1f, LyricsCanvasWidth - 36f), 27f);
			using (GraphicsPath path = RoundedRect(singingCueBounds, 10f))
			{
				using SolidBrush brush = new SolidBrush(panelBright);
				graphics.FillPath(brush, path);
			}
			string value = "MIC LIVE" + (RootView.singingMic.Recording ? " · REC" : "") + "  ·  " + reading.Note + (reading.Clipping ? "  ·  lower mic level" : "");
			DrawHeaderText(graphics, value, GardenFont(9f, bold: true), reading.Clipping ? gold : purple, new RectangleF(singingCueBounds.X + 9f, singingCueBounds.Y, singingCueBounds.Width - 90f, 27f));
			float num = singingCueBounds.Right - 75f;
			float num2 = singingCueBounds.Y + 11f;
			using Pen pen = new Pen(divider, 4f);
			using Pen pen2 = new Pen(reading.Clipping ? gold : purple, 4f);
			graphics.DrawLine(pen, num, num2, num + 60f, num2);
			graphics.DrawLine(pen2, num, num2, num + 60f * Math.Min(1f, reading.Peak), num2);
		}

		private Button SingingButton(string label, Action click)
		{
			GardenStudioButton gardenStudioButton = new GardenStudioButton();
			gardenStudioButton.Text = label;
			gardenStudioButton.AutoSize = true;
			gardenStudioButton.MinimumSize = new Size(108, 34);
			gardenStudioButton.Height = 34;
			gardenStudioButton.FlatStyle = FlatStyle.Flat;
			gardenStudioButton.BackColor = panelBright;
			gardenStudioButton.ForeColor = text;
			gardenStudioButton.Margin = new Padding(4);
			gardenStudioButton.AccessibleName = label;
			GardenStudioButton gardenStudioButton2 = gardenStudioButton;
			gardenStudioButton2.FlatAppearance.BorderColor = divider;
			gardenStudioButton2.Click += delegate
			{
				click();
			};
			return gardenStudioButton2;
		}

		private Label SingingLabel(string caption, int height = 25)
		{
			Label label = new Label();
			label.Text = caption;
			label.AutoEllipsis = true;
			label.Height = height;
			label.Dock = DockStyle.Top;
			label.ForeColor = lavender;
			label.Padding = new Padding(2, 4, 2, 1);
			return label;
		}

		private FlowLayoutPanel SingingFlow()
		{
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.Dock = DockStyle.Fill;
			flowLayoutPanel.AutoScroll = true;
			flowLayoutPanel.FlowDirection = FlowDirection.TopDown;
			flowLayoutPanel.WrapContents = false;
			flowLayoutPanel.Padding = new Padding(8);
			flowLayoutPanel.BackColor = bg;
			return flowLayoutPanel;
		}

		private void SingingFlowText(FlowLayoutPanel page, string caption, string body)
		{
			page.Controls.Add(new Label
			{
				Text = caption,
				AutoSize = false,
				Width = 640,
				Height = 36,
				ForeColor = purple,
				Font = GardenFont(15f, bold: true),
				Margin = new Padding(4, 10, 4, 0)
			});
			page.Controls.Add(new Label
			{
				Text = body,
				Width = 640,
				Height = 65,
				ForeColor = lavender,
				Margin = new Padding(4, 5, 4, 12)
			});
		}

		private Panel SingingSlider(string caption, string name, int min, int max, int initial, Action<int> change, string suffix)
		{
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Top;
			tableLayoutPanel.Height = 72;
			tableLayoutPanel.ColumnCount = 1;
			tableLayoutPanel.RowCount = 2;
			tableLayoutPanel.Padding = new Padding(2, 0, 2, 0);
			TableLayoutPanel tableLayoutPanel2 = tableLayoutPanel;
			tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));
			tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			Label label = SingingLabel(caption + "  " + initial + suffix);
			label.Dock = DockStyle.Fill;
			label.Margin = Padding.Empty;
			GardenAudioSlider slider = new GardenAudioSlider
			{
				AccessibleName = name,
				Minimum = min,
				Maximum = max,
				Value = initial,
				Height = 34,
				Dock = DockStyle.Fill,
				BackColor = bg,
				Accent = purple,
				Rail = divider,
				Margin = Padding.Empty
			};
			slider.ValueChanged += delegate
			{
				label.Text = caption + "  " + slider.Value + suffix;
				change(slider.Value);
				SaveSingingOptions();
			};
			tableLayoutPanel2.Controls.Add(label, 0, 0);
			tableLayoutPanel2.Controls.Add(slider, 0, 1);
			return tableLayoutPanel2;
		}

		private void OpenSingingRoom(int pageIndex)
		{
			if (parentPanel != null)
			{
				parentPanel.OpenSingingRoom(pageIndex);
			}
			else
			{
				if (controlStopped)
				{
					return;
				}
				if (singingWindow != null && !singingWindow.IsDisposed)
				{
					singingWindow.Controls.OfType<EncorePages>().First().SelectedIndex = Math.Max(0, Math.Min(2, pageIndex));
					singingWindow.Activate();
					return;
				}
				LoadSingingOptions();
				RefreshBacking();
				Form window = RequiemWindow("Singing Room · V17", new Size(1020, 900));
				window.MinimumSize = new Size(780, 710);
				singingWindow = window;
				TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
				tableLayoutPanel.Dock = DockStyle.Top;
				tableLayoutPanel.Height = 79;
				tableLayoutPanel.ColumnCount = 2;
				tableLayoutPanel.RowCount = 2;
				TableLayoutPanel tableLayoutPanel2 = tableLayoutPanel;
				tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70f));
				tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
				tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));
				tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
				tableLayoutPanel2.Controls.Add(new Label
				{
					Text = ((title.Length > 0) ? (title + "  /  " + artist) : "Mic practice works even without a song"),
					AutoEllipsis = true,
					Dock = DockStyle.Fill,
					ForeColor = lavender,
					AccessibleName = "Singing song title"
				}, 0, 1);
				tableLayoutPanel2.Controls.Add(new Label
				{
					Text = "LIVE STUDIO",
					Font = GardenFont(23f, bold: true),
					ForeColor = purple,
					Dock = DockStyle.Fill
				}, 0, 0);
				Button playPause = SingingButton("Play / pause", delegate
				{
					PlaybackAction("play");
				});
				playPause.Dock = DockStyle.Fill;
				playPause.Margin = new Padding(5, 5, 5, 6);
				tableLayoutPanel2.Controls.Add(playPause, 1, 0);
				Label clock = new Label
				{
					Dock = DockStyle.Fill,
					ForeColor = gold,
					TextAlign = ContentAlignment.TopRight,
					AccessibleName = "Singing playback clock"
				};
				tableLayoutPanel2.Controls.Add(clock, 1, 1);
				Label status = new Label
				{
					Dock = DockStyle.Bottom,
					Height = 68,
					Padding = new Padding(4, 9, 4, 2),
					ForeColor = lavender,
					Text = singingMessage,
					AccessibleName = "Singing status"
				};
				EncorePages encorePages = new EncorePages(bg, text, purple, panelBright, divider, 3);
				encorePages.Dock = DockStyle.Fill;
				encorePages.AccessibleName = "Singing pages";
				EncorePages encorePages2 = encorePages;
				string[] array = new string[3] { "Sing", "Instrumental", "Setup" };
				foreach (string name in array)
				{
					encorePages2.AddPage(name);
				}
				window.Controls.Add(encorePages2);
				window.Controls.Add(tableLayoutPanel2);
				window.Controls.Add(status);
				Panel panel = encorePages2.Pages[0];
				panel.AutoScroll = true;
				TableLayoutPanel tableLayoutPanel3 = new TableLayoutPanel();
				tableLayoutPanel3.Dock = DockStyle.Top;
				tableLayoutPanel3.Height = 678;
				tableLayoutPanel3.ColumnCount = 1;
				tableLayoutPanel3.RowCount = 6;
				tableLayoutPanel3.Padding = new Padding(4);
				TableLayoutPanel tableLayoutPanel4 = tableLayoutPanel3;
				float[] array2 = new float[6] { 122f, 92f, 220f, 80f, 72f, 84f };
				foreach (float num2 in array2)
				{
					tableLayoutPanel4.RowStyles.Add(new RowStyle(SizeType.Absolute, num2));
				}
				panel.Controls.Add(tableLayoutPanel4);
				SingingVoiceDisplay display = new SingingVoiceDisplay
				{
					Dock = DockStyle.Fill,
					BackColor = this.panel,
					ForeColor = text,
					Accent = purple,
					Muted = lavender
				};
				tableLayoutPanel4.Controls.Add(display, 0, 2);
				TableLayoutPanel tableLayoutPanel5 = new TableLayoutPanel();
				tableLayoutPanel5.Dock = DockStyle.Fill;
				tableLayoutPanel5.ColumnCount = 2;
				tableLayoutPanel5.RowCount = 2;
				tableLayoutPanel5.Padding = new Padding(0, 8, 0, 0);
				TableLayoutPanel tableLayoutPanel6 = tableLayoutPanel5;
				tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
				tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
				tableLayoutPanel6.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));
				tableLayoutPanel6.RowStyles.Add(new RowStyle(SizeType.Absolute, 50f));
				tableLayoutPanel6.Controls.Add(SingingLabel("Microphone input"), 0, 0);
				tableLayoutPanel6.Controls.Add(SingingLabel("Headphones / backing output"), 1, 0);
				GardenStudioChoice input = new GardenStudioChoice
				{
					Dock = DockStyle.Top,
					DropDownStyle = ComboBoxStyle.DropDownList,
					FlatStyle = FlatStyle.Flat,
					BackColor = panelBright,
					ForeColor = text,
					AccessibleName = "Singing microphone"
				};
				GardenStudioChoice output = new GardenStudioChoice
				{
					Dock = DockStyle.Top,
					DropDownStyle = ComboBoxStyle.DropDownList,
					FlatStyle = FlatStyle.Flat,
					BackColor = panelBright,
					ForeColor = text,
					AccessibleName = "Singing playback output"
				};
				tableLayoutPanel6.Controls.Add(input, 0, 1);
				tableLayoutPanel6.Controls.Add(output, 1, 1);
				tableLayoutPanel4.Controls.Add(tableLayoutPanel6, 0, 3);
				ComboBox backingOutput = null;
				bool updatingOutputs = false;
				Action action = delegate
				{
					updatingOutputs = true;
					try
					{
						GardenStudioChoice[] array4 = new GardenStudioChoice[2] { input, output };
						foreach (GardenStudioChoice gardenStudioChoice in array4)
						{
							bool flag = gardenStudioChoice == input;
							string text = (flag ? singingOptions.Microphone : singingOptions.Output);
							gardenStudioChoice.Items.Clear();
							foreach (SingingDevice item in GardenWaveNative.Devices(flag))
							{
								gardenStudioChoice.Items.Add(item);
							}
							int val = -1;
							for (int j = 0; j < gardenStudioChoice.Items.Count; j++)
							{
								if (((SingingDevice)gardenStudioChoice.Items[j]).Name == text)
								{
									val = j;
									break;
								}
							}
							gardenStudioChoice.SelectedIndex = ((gardenStudioChoice.Items.Count == 0) ? (-1) : Math.Max(0, val));
						}
						if (backingOutput != null)
						{
							backingOutput.Items.Clear();
							foreach (object item2 in output.Items)
							{
								backingOutput.Items.Add(item2);
							}
							backingOutput.SelectedIndex = output.SelectedIndex;
						}
					}
					finally
					{
						updatingOutputs = false;
					}
				};
				action();
				input.SelectedIndexChanged += delegate
				{
					if (input.SelectedItem != null)
					{
						singingOptions.Microphone = input.SelectedItem.ToString();
						SaveSingingOptions();
					}
				};
				output.SelectedIndexChanged += delegate
				{
					if (output.SelectedItem != null)
					{
						singingOptions.Output = output.SelectedItem.ToString();
						SaveSingingOptions();
					}
				};
				Func<int> inputId = () => (!(input.SelectedItem is SingingDevice)) ? (-1) : ((SingingDevice)input.SelectedItem).Id;
				Func<int> outputId = () => (!(output.SelectedItem is SingingDevice)) ? (-1) : ((SingingDevice)output.SelectedItem).Id;
				tableLayoutPanel4.Controls.Add(SingingSlider("Mic output gain", "Singing mic gain", 0, 300, singingOptions.Gain, delegate(int gain)
				{
					singingOptions.Gain = gain;
				}, "%"), 0, 4);
				FlowLayoutPanel toggles = new FlowLayoutPanel
				{
					Dock = DockStyle.Fill,
					WrapContents = true,
					Padding = new Padding(2, 4, 2, 2)
				};
				CheckBox monitor = new CheckBox
				{
					Text = "Hear myself (use headphones)",
					AutoSize = true,
					ForeColor = lavender,
					AccessibleName = "Singing mic monitoring",
					Margin = new Padding(4, 8, 20, 4)
				};
				CheckBox gate = new CheckBox
				{
					Text = "Quiet-room noise gate",
					Checked = singingOptions.Gate,
					AutoSize = true,
					ForeColor = lavender,
					AccessibleName = "Singing noise gate",
					Margin = new Padding(4, 8, 4, 4)
				};
				monitor.CheckedChanged += delegate
				{
					if (singingMic != null)
					{
						singingMic.Configure((float)singingOptions.Gain / 100f, singingOptions.Gate, monitor.Checked);
					}
				};
				gate.CheckedChanged += delegate
				{
					singingOptions.Gate = gate.Checked;
					SaveSingingOptions();
				};
				toggles.Controls.Add(monitor);
				toggles.Controls.Add(gate);
				toggles.Controls.Add(new Label
				{
					Text = "Note detection shows your pitch, not a song score. Keep the backing out of the mic for a clearer reading.",
					Width = 680,
					Height = 36,
					ForeColor = lavender,
					Margin = new Padding(4, 5, 4, 0)
				});
				tableLayoutPanel4.Controls.Add(toggles, 0, 5);
				Panel panel2 = new Panel();
				panel2.Dock = DockStyle.Fill;
				Panel panel3 = panel2;
				Label recordingStatus = new Label
				{
					Dock = DockStyle.Bottom,
					Height = 28,
					ForeColor = lavender,
					Padding = new Padding(5, 2, 0, 0),
					AutoEllipsis = true,
					AccessibleName = "Voice recording status",
					Text = "Voice-only WAV · start singing, then record a take"
				};
				LiveTakeStatus takeStatus = new LiveTakeStatus();
				Stopwatch sessionClock = Stopwatch.StartNew();
				string displayedTake = "";
				string savedTakeInfo = "";
				FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
				flowLayoutPanel.Dock = DockStyle.Fill;
				flowLayoutPanel.WrapContents = true;
				flowLayoutPanel.AutoScroll = false;
				FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
				panel3.Controls.Add(flowLayoutPanel2);
				panel3.Controls.Add(recordingStatus);
				Button start = SingingButton("Start singing", delegate
				{
					if (singingMic == null)
					{
						StartSinging(inputId(), outputId(), monitor.Checked);
					}
					else
					{
						StopSinging();
					}
				});
				start.MinimumSize = new Size(158, 40);
				start.ForeColor = purple;
				start.FlatAppearance.BorderColor = purple;
				Button record = SingingButton("Record voice WAV", delegate
				{
					RecordSingingTake();
					takeStatus.Update(singingMic != null && singingMic.Recording, clipping: false, sessionClock.ElapsedMilliseconds);
					if (refreshSingingWindow != null)
					{
						refreshSingingWindow();
					}
				});
				Button refreshButton = SingingButton("Refresh devices", action);
				flowLayoutPanel2.Controls.Add(start);
				flowLayoutPanel2.Controls.Add(record);
				flowLayoutPanel2.Controls.Add(refreshButton);
				flowLayoutPanel2.Controls.Add(SingingButton("Open saved takes", delegate
				{
					OpenTakeLibrary();
				}));
				flowLayoutPanel2.Controls.Add(SingingButton("Fullscreen lyrics", OpenImmersiveWindow));
				Panel panel4 = new Panel();
				panel4.Dock = DockStyle.Fill;
				panel4.BackColor = this.panel;
				panel4.Padding = new Padding(14, 8, 14, 8);
				Panel panel5 = panel4;
				Label lyric = new Label
				{
					Dock = DockStyle.Fill,
					Font = GardenFont(22f, bold: true),
					ForeColor = text,
					AccessibleName = "Singing current lyric",
					AutoEllipsis = true,
					TextAlign = ContentAlignment.MiddleLeft
				};
				Label nextLyric = new Label
				{
					Dock = DockStyle.Bottom,
					Height = 30,
					ForeColor = lavender,
					AutoEllipsis = true,
					AccessibleName = "Singing next lyric"
				};
				panel5.Controls.Add(lyric);
				panel5.Controls.Add(nextLyric);
				tableLayoutPanel4.Controls.Add(panel5, 0, 0);
				tableLayoutPanel4.Controls.Add(panel3, 0, 1);
				toggles.SizeChanged += delegate
				{
					foreach (Label item3 in toggles.Controls.OfType<Label>())
					{
						item3.Width = Math.Max(200, toggles.ClientSize.Width - 18);
					}
				};
				TableLayoutPanel tableLayoutPanel7 = new TableLayoutPanel();
				tableLayoutPanel7.Dock = DockStyle.Bottom;
				tableLayoutPanel7.Height = 104;
				tableLayoutPanel7.ColumnCount = 1;
				tableLayoutPanel7.RowCount = 2;
				TableLayoutPanel tableLayoutPanel8 = tableLayoutPanel7;
				tableLayoutPanel8.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
				tableLayoutPanel8.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
				GardenAudioSlider scrub = new GardenAudioSlider
				{
					Dock = DockStyle.Fill,
					Maximum = 1000,
					BackColor = bg,
					Accent = purple,
					AccessibleName = "Song position"
				};
				bool updatingScrub = false;
				scrub.ValueCommitted += delegate
				{
					if (!updatingScrub && AudioDuration() > 0)
					{
						SeekAudio((int)((long)AudioDuration() * (long)scrub.Value / 1000));
					}
				};
				tableLayoutPanel8.Controls.Add(scrub, 0, 0);
				FlowLayoutPanel flowLayoutPanel3 = new FlowLayoutPanel();
				flowLayoutPanel3.Dock = DockStyle.Fill;
				flowLayoutPanel3.AutoScroll = true;
				flowLayoutPanel3.WrapContents = false;
				FlowLayoutPanel flowLayoutPanel4 = flowLayoutPanel3;
				flowLayoutPanel4.Controls.Add(SingingButton("−10 seconds", delegate
				{
					SeekAudio(AudioPosition() - 10000);
				}));
				flowLayoutPanel4.Controls.Add(SingingButton("+10 seconds", delegate
				{
					SeekAudio(AudioPosition() + 10000);
				}));
				flowLayoutPanel4.Controls.Add(SingingButton("Vocal lead-in", delegate
				{
					SeekVocalLeadIn();
				}));
				flowLayoutPanel4.Controls.Add(SingingButton("A/B practice", OpenPractice));
				flowLayoutPanel4.Controls.Add(SingingButton("Fullscreen", OpenImmersiveWindow));
				tableLayoutPanel8.Controls.Add(flowLayoutPanel4, 0, 1);
				window.Controls.Add(tableLayoutPanel8);
				window.Controls.SetChildIndex(tableLayoutPanel8, 2);
				ToolTip tips = new ToolTip
				{
					AutoPopDelay = 8000,
					InitialDelay = 400,
					ReshowDelay = 100
				};
				tips.SetToolTip(scrub, "Drag to preview a position; release to seek. Arrow keys make small jumps; Shift makes larger jumps.");
				tips.SetToolTip(record, "Records this microphone as a voice-only WAV. Finish take or Stop singing saves the file.");
				tips.SetToolTip(playPause, "Play or pause (Ctrl+Space). Ctrl+Left / Ctrl+Right skips ten seconds. Ctrl+F opens fullscreen lyrics.");
				Panel panel6 = encorePages2.Pages[1];
				panel6.AutoScroll = true;
				TableLayoutPanel tableLayoutPanel9 = new TableLayoutPanel();
				tableLayoutPanel9.Dock = DockStyle.Top;
				tableLayoutPanel9.Height = 420;
				tableLayoutPanel9.ColumnCount = 1;
				tableLayoutPanel9.RowCount = 7;
				tableLayoutPanel9.Padding = new Padding(1);
				TableLayoutPanel tableLayoutPanel10 = tableLayoutPanel9;
				int[] array3 = new int[7] { 54, 72, 54, 68, 60, 46, 56 };
				foreach (int num3 in array3)
				{
					tableLayoutPanel10.RowStyles.Add(new RowStyle(SizeType.Absolute, num3));
				}
				panel6.Controls.Add(tableLayoutPanel10);
				FlowLayoutPanel flowLayoutPanel5 = new FlowLayoutPanel();
				flowLayoutPanel5.Dock = DockStyle.Fill;
				flowLayoutPanel5.WrapContents = true;
				flowLayoutPanel5.AutoScroll = true;
				FlowLayoutPanel flowLayoutPanel6 = flowLayoutPanel5;
				Button prepare = SingingButton("Prepare this song", PrepareInstrumental);
				Button cancel = SingingButton("Cancel preparation", CancelPreparation);
				Button import = SingingButton("Import instrumental WAV", delegate
				{
					using OpenFileDialog openFileDialog = new OpenFileDialog
					{
						Title = "Full-length instrumental for this song",
						Filter = "PCM wave audio|*.wav",
						CheckFileExists = true
					};
					if (openFileDialog.ShowDialog(window) == DialogResult.OK)
					{
						ImportInstrumental(openFileDialog.FileName);
					}
				});
				Button useBacking = SingingButton("Make & play instrumental", delegate
				{
					MakeAndPlayInstrumental(outputId());
				});
				useBacking.MinimumSize = new Size(235, 43);
				useBacking.Font = GardenFont(11f, bold: true);
				useBacking.ForeColor = purple;
				useBacking.FlatAppearance.BorderColor = purple;
				Button restart = SingingButton("Restart song", delegate
				{
					if (api.Player_SetPosition != null)
					{
						api.Player_SetPosition(0);
					}
					SetSingingPlayback(playing: true);
				});
				FlowLayoutPanel flowLayoutPanel7 = new FlowLayoutPanel();
				flowLayoutPanel7.Dock = DockStyle.Fill;
				flowLayoutPanel7.WrapContents = true;
				flowLayoutPanel7.Padding = new Padding(0, 4, 0, 0);
				FlowLayoutPanel flowLayoutPanel8 = flowLayoutPanel7;
				flowLayoutPanel8.Controls.Add(useBacking);
				flowLayoutPanel8.Controls.Add(restart);
				Label cacheStatus = new Label
				{
					Dock = DockStyle.Fill,
					ForeColor = gold,
					AccessibleName = "Singing backing status",
					Padding = new Padding(4, 7, 4, 2)
				};
				useBacking.UseMnemonic = false;
				cacheStatus.UseMnemonic = false;
				Label label = SingingLabel("Play the beat with artist guide vocals OFF. Setup, preparation and switching happen from one button. Mic input is optional.", 52);
				label.Dock = DockStyle.Fill;
				TableLayoutPanel tableLayoutPanel11 = new TableLayoutPanel();
				tableLayoutPanel11.Dock = DockStyle.Fill;
				tableLayoutPanel11.ColumnCount = 2;
				tableLayoutPanel11.RowCount = 2;
				TableLayoutPanel tableLayoutPanel12 = tableLayoutPanel11;
				tableLayoutPanel12.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
				tableLayoutPanel12.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
				tableLayoutPanel12.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
				tableLayoutPanel12.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
				tableLayoutPanel12.Controls.Add(SingingLabel("Instrumental quality"), 0, 0);
				tableLayoutPanel12.Controls.Add(SingingLabel("Instrumental playback output"), 1, 0);
				GardenStudioChoice quality = new GardenStudioChoice
				{
					Dock = DockStyle.Top,
					DropDownStyle = ComboBoxStyle.DropDownList,
					FlatStyle = FlatStyle.Flat,
					BackColor = panelBright,
					ForeColor = text,
					AccessibleName = "Instrumental quality"
				};
				quality.Items.AddRange(new object[2] { "Studio · highest quality", "Faster · single model" });
				quality.SelectedIndex = ((singingOptions.Profile == "fast") ? 1 : 0);
				quality.SelectedIndexChanged += delegate
				{
					singingOptions.Profile = ((quality.SelectedIndex == 1) ? "fast" : "studio");
					SaveSingingOptions();
					RefreshBacking();
				};
				backingOutput = new GardenStudioChoice
				{
					Dock = DockStyle.Top,
					DropDownStyle = ComboBoxStyle.DropDownList,
					FlatStyle = FlatStyle.Flat,
					BackColor = panelBright,
					ForeColor = text,
					AccessibleName = "Instrumental output"
				};
				foreach (object item4 in output.Items)
				{
					backingOutput.Items.Add(item4);
				}
				backingOutput.SelectedIndex = output.SelectedIndex;
				backingOutput.SelectedIndexChanged += delegate
				{
					if (!updatingOutputs && output.SelectedIndex != backingOutput.SelectedIndex)
					{
						output.SelectedIndex = backingOutput.SelectedIndex;
					}
				};
				output.SelectedIndexChanged += delegate
				{
					if (!updatingOutputs && backingOutput.SelectedIndex != output.SelectedIndex)
					{
						backingOutput.SelectedIndex = output.SelectedIndex;
					}
				};
				tableLayoutPanel12.Controls.Add(quality, 0, 1);
				tableLayoutPanel12.Controls.Add(backingOutput, 1, 1);
				SingingProgressDisplay progress = new SingingProgressDisplay
				{
					Dock = DockStyle.Fill,
					BackColor = bg,
					ForeColor = lavender,
					Accent = purple,
					Font = window.Font
				};
				Button retryCpu = SingingButton("Retry CPU", RetrySingingCpu);
				Button value = SingingButton("Details", ShowSingingDetails);
				flowLayoutPanel6.Controls.Add(prepare);
				flowLayoutPanel6.Controls.Add(import);
				flowLayoutPanel6.Controls.Add(cancel);
				flowLayoutPanel6.Controls.Add(retryCpu);
				flowLayoutPanel6.Controls.Add(value);
				CheckBox advanced = new CheckBox
				{
					Text = "Show backing, guide-vocal and alignment controls",
					AutoSize = true,
					ForeColor = lavender,
					AccessibleName = "Instrumental advanced controls",
					Margin = new Padding(4, 9, 4, 3)
				};
				FlowLayoutPanel flowLayoutPanel9 = new FlowLayoutPanel();
				flowLayoutPanel9.Dock = DockStyle.Fill;
				FlowLayoutPanel flowLayoutPanel10 = flowLayoutPanel9;
				flowLayoutPanel10.Controls.Add(advanced);
				TableLayoutPanel instrumentBody = new TableLayoutPanel
				{
					Dock = DockStyle.Top,
					Height = 300,
					ColumnCount = 1,
					RowCount = 4,
					Visible = false
				};
				array3 = new int[4] { 72, 72, 72, 84 };
				foreach (int num4 in array3)
				{
					instrumentBody.RowStyles.Add(new RowStyle(SizeType.Absolute, num4));
				}
				Label label2 = SingingLabel("Guide 0% plays the instrumental stem only. Use shared audio output in MusicBee.\nPreparation pauses the song; closing the room stops auto-play while the cache can finish in the background.", 78);
				label2.Dock = DockStyle.Fill;
				Panel offset = SingingSlider("Backing alignment", "Singing backing offset", -500, 500, singingOptions.Offset, delegate(int offset2)
				{
					singingOptions.Offset = offset2;
					ConfigureInstrumental();
				}, " ms");
				Panel guide = SingingSlider("Guide vocals", "Singing guide vocals", 0, 100, singingOptions.Guide, delegate(int guide2)
				{
					singingOptions.Guide = guide2;
					ConfigureInstrumental();
				}, "%");
				Panel level = SingingSlider("Backing level", "Singing backing level", 0, 100, singingOptions.Backing, delegate(int backing)
				{
					singingOptions.Backing = backing;
					ConfigureInstrumental();
				}, "%");
				instrumentBody.Controls.Add(level, 0, 0);
				instrumentBody.Controls.Add(guide, 0, 1);
				instrumentBody.Controls.Add(offset, 0, 2);
				instrumentBody.Controls.Add(label2, 0, 3);
				advanced.CheckedChanged += delegate
				{
					instrumentBody.Visible = advanced.Checked;
				};
				Panel instrumentalContent = new Panel
				{
					Dock = DockStyle.Top,
					Height = 430
				};
				panel6.Controls.Remove(tableLayoutPanel10);
				instrumentalContent.Controls.Add(instrumentBody);
				instrumentalContent.Controls.Add(tableLayoutPanel10);
				panel6.Controls.Add(instrumentalContent);
				advanced.CheckedChanged += delegate
				{
					instrumentalContent.Height = (advanced.Checked ? 730 : 430);
				};
				tableLayoutPanel10.Controls.Add(label, 0, 0);
				tableLayoutPanel10.Controls.Add(tableLayoutPanel12, 0, 1);
				tableLayoutPanel10.Controls.Add(flowLayoutPanel8, 0, 2);
				tableLayoutPanel10.Controls.Add(cacheStatus, 0, 3);
				tableLayoutPanel10.Controls.Add(progress, 0, 4);
				tableLayoutPanel10.Controls.Add(flowLayoutPanel10, 0, 5);
				tableLayoutPanel10.Controls.Add(flowLayoutPanel6, 0, 6);
				FlowLayoutPanel setup = SingingFlow();
				encorePages2.Pages[2].Controls.Add(setup);
				SingingFlowText(setup, "Local AI engine", "Make & play instrumental handles first setup for you. This shared engine folder also works with Store MusicBee. Setup validates the real AI libraries and model weights before showing READY. Downloads can be several GB.");
				Label engineStatus = new Label
				{
					Width = 650,
					Height = 28,
					ForeColor = gold,
					AccessibleName = "Singing engine status"
				};
				setup.Controls.Add(engineStatus);
				FlowLayoutPanel flowLayoutPanel11 = new FlowLayoutPanel();
				flowLayoutPanel11.Width = 680;
				flowLayoutPanel11.Height = 90;
				flowLayoutPanel11.WrapContents = true;
				FlowLayoutPanel flowLayoutPanel12 = flowLayoutPanel11;
				Action<string> install = delegate(string device)
				{
					if (singingPreparation != null || singingImporting || singingAwaitingSetup)
					{
						SingingStatus("Finish or cancel the current preparation before changing the engine.");
					}
					else
					{
						BeginSingingSetup(device);
					}
				};
				flowLayoutPanel12.Controls.Add(SingingButton("Set up GPU / Auto", delegate
				{
					install("auto");
				}));
				flowLayoutPanel12.Controls.Add(SingingButton("Repair / CPU", delegate
				{
					install("cpu");
				}));
				flowLayoutPanel12.Controls.Add(SingingButton("Refresh engine status", delegate
				{
					RefreshBacking();
					SingingStatus(SingingEngineFiles.Installed ? "AI engine is installed. Prepare a song on the Instrumental page." : "AI engine is not installed yet. Mic input and imported WAVs are ready to use.");
				}));
				setup.Controls.Add(flowLayoutPanel12);
				GardenStudioChoice processing = new GardenStudioChoice
				{
					Width = 400,
					DropDownStyle = ComboBoxStyle.DropDownList,
					FlatStyle = FlatStyle.Flat,
					BackColor = panelBright,
					ForeColor = text,
					AccessibleName = "Singing processing device"
				};
				processing.Items.AddRange(new object[3] { "Auto · use CUDA when available", "CPU · lower GPU use", "CUDA · require the NVIDIA engine" });
				processing.SelectedIndex = ((singingOptions.Device == "cpu") ? 1 : ((singingOptions.Device == "cuda") ? 2 : 0));
				processing.SelectedIndexChanged += delegate
				{
					singingOptions.Device = (new string[3] { "auto", "cpu", "cuda" })[processing.SelectedIndex];
					SaveSingingOptions();
				};
				setup.Controls.Add(new Label
				{
					Text = "Preparation device",
					Width = 640,
					Height = 27,
					ForeColor = lavender
				});
				setup.Controls.Add(processing);
				SingingFlowText(setup, "If the microphone stays quiet", "Enable Windows Settings → Privacy & security → Microphone → Let desktop apps access your microphone. Pick the right input on Sing, then Start singing. Mic output gain changes monitoring and recordings; use Windows input level if the input clips.");
				SingingFlowText(setup, "Monitoring and audio output", "Use headphones for Hear myself. This shared Windows audio path has driver-dependent delay; an audio interface's direct monitor is usually faster. Choose the same playback device for the mic and backing. Set MusicBee's audio output to shared mode if another app cannot open it.");
				FlowLayoutPanel flowLayoutPanel13 = new FlowLayoutPanel();
				flowLayoutPanel13.Width = 680;
				flowLayoutPanel13.Height = 90;
				flowLayoutPanel13.WrapContents = true;
				FlowLayoutPanel flowLayoutPanel14 = flowLayoutPanel13;
				flowLayoutPanel14.Controls.Add(SingingButton("Open instrumental cache", delegate
				{
					OpenSingingFolder("singing-stems");
				}));
				flowLayoutPanel14.Controls.Add(SingingButton("Open engine log", delegate
				{
					string path = Path.Combine(SingingEngineFiles.Root, "setup-v15.log");
					OpenSingingLog(path);
				}));
				flowLayoutPanel14.Controls.Add(SingingButton("Open job log", delegate
				{
					ShowSingingDetails();
				}));
				setup.Controls.Add(flowLayoutPanel14);
				setup.SizeChanged += delegate
				{
					int num5 = Math.Max(300, setup.ClientSize.Width - 32);
					foreach (Control control in setup.Controls)
					{
						control.Width = ((control == processing) ? Math.Min(500, num5) : num5);
					}
				};
				refreshSingingWindow = delegate
				{
					if (!window.IsDisposed)
					{
						bool flag = singingMic != null;
						bool flag2 = singingPlayer != null;
						bool flag3 = singingPreparation != null || singingImporting || singingAwaitingSetup;
						display.Live = flag;
						display.Recording = flag && singingMic.Recording;
						display.Reading = (flag ? singingMic.Reading : new VoiceReading());
						takeStatus.Update(display.Recording, flag && display.Reading.Clipping, sessionClock.ElapsedMilliseconds);
						display.RecordingClock = LiveTakeStatus.Clock(takeStatus.ElapsedMilliseconds);
						display.SamplePitch();
						display.Invalidate();
						if (!display.Recording && displayedTake != singingTakePath)
						{
							displayedTake = singingTakePath;
							savedTakeInfo = "";
							if (displayedTake.Length > 0)
							{
								try
								{
									savedTakeInfo = "Saved  ·  " + LiveTakeStatus.Clock(PcmWaveInfo.Read(displayedTake).DurationMs) + "  ·  " + Path.GetFileName(displayedTake);
								}
								catch (Exception)
								{
									savedTakeInfo = "Open saved takes to check your latest WAV";
								}
							}
						}
						recordingStatus.Text = (display.Recording ? ("RECORDING  " + display.RecordingClock + "  ·  " + (takeStatus.Clipping ? "CLIPPING · lower the mic level before the next take" : "voice only · Finish take saves your WAV")) : ((savedTakeInfo.Length > 0) ? savedTakeInfo : (flag ? "Mic ready  ·  Record voice WAV to capture a take" : "Voice-only WAV  ·  start singing, then record a take")));
						recordingStatus.ForeColor = ((!display.Recording) ? lavender : (takeStatus.Clipping ? gold : purple));
						start.Text = (flag ? "Stop singing" : "Start singing");
						start.AccessibleName = start.Text;
						record.Text = (display.Recording ? "Finish take" : "Record voice WAV");
						record.AccessibleName = record.Text;
						record.Enabled = flag;
						GardenStudioChoice gardenStudioChoice = input;
						GardenStudioChoice gardenStudioChoice2 = output;
						bool flag4 = (refreshButton.Enabled = !flag && !flag2);
						bool enabled = (gardenStudioChoice2.Enabled = flag4);
						gardenStudioChoice.Enabled = enabled;
						if (flag)
						{
							singingMic.Configure((float)singingOptions.Gain / 100f, singingOptions.Gate, monitor.Checked);
						}
						useBacking.Text = (flag2 ? "Return to original" : ((singingBacking != null) ? "Play instrumental only" : "Make & play instrumental"));
						useBacking.AccessibleName = useBacking.Text;
						useBacking.Enabled = flag2 || !flag3;
						restart.Enabled = flag2;
						prepare.Enabled = !flag3 && !flag2 && SingingEngineFiles.Installed;
						import.Enabled = !flag3 && !flag2;
						cancel.Enabled = flag3;
						quality.Enabled = !flag3 && !flag2;
						backingOutput.Enabled = !flag && !flag2;
						retryCpu.Enabled = !flag3 && !flag2;
						guide.Enabled = singingBacking != null && singingBacking.HasVocals;
						cacheStatus.Text = (flag2 ? (((singingOptions.Guide == 0) ? "INSTRUMENTAL ONLY" : "GUIDE PRACTICE") + "  ·  " + singingBacking.Model + "\nArtist guide vocals " + singingOptions.Guide + "% · microphone " + (flag ? "live" : "off")) : (flag3 ? singingMessage : ((singingBacking == null) ? "Not prepared yet. Make & play instrumental sets up the engine, prepares this song and switches automatically." : ("READY  ·  " + singingBacking.Model))));
						progress.Busy = flag3;
						progress.Pulse += 4;
						progress.Percent = ((singingPreparation != null) ? singingPreparation.Percent : (-1));
						progress.Caption = ((singingPreparation != null) ? (singingPreparation.Message + " · " + StudioTools.Clock(singingPreparation.ElapsedSeconds * 1000) + ((singingPreparation.Percent >= 0 && singingPreparation.Stage == "separating") ? " (current pass)" : "")) : (flag3 ? singingMessage : (flag2 ? "Playing the cached backing · no preparation delay" : "Studio prioritises quality; Faster uses one model. Residual vocals can remain.")));
						progress.Invalidate();
						engineStatus.Text = (SingingEngineFiles.Installed ? "ENGINE READY · real model validation passed" : "ENGINE NEEDS SETUP · Make & play handles it");
						Panel[] array4 = new Panel[3] { level, guide, offset };
						foreach (Panel panel7 in array4)
						{
							GardenAudioSlider gardenAudioSlider = panel7.Controls.OfType<GardenAudioSlider>().First();
							int num5 = ((panel7 == level) ? singingOptions.Backing : ((panel7 == guide) ? singingOptions.Guide : singingOptions.Offset));
							if (gardenAudioSlider.Value != num5)
							{
								gardenAudioSlider.Value = num5;
							}
						}
						status.Text = singingMessage;
						playPause.Text = (IsPlaybackActive() ? "Pause" : "Play");
						scrub.Enabled = AudioDuration() > 0;
						if (!scrub.IsDragging)
						{
							updatingScrub = true;
							scrub.Value = (int)((AudioDuration() > 0) ? Math.Min(1000L, (long)AudioPosition() * 1000L / AudioDuration()) : 0);
							updatingScrub = false;
						}
						int num6 = ((document == null) ? (-1) : FindActiveLine(ReadPosition()));
						nextLyric.Text = ((document != null && num6 + 1 >= 0 && num6 + 1 < document.Lines.Count) ? ("UP NEXT  ·  " + document.Lines[num6 + 1].Text) : "");
						clock.Text = (scrub.IsDragging ? "SEEK TO  " : (IsPlaybackActive() ? "PLAYING  " : "PAUSED  ")) + StudioTools.Clock((int)(scrub.IsDragging ? ((long)AudioDuration() * (long)scrub.Value / 1000) : AudioPosition())) + " / " + StudioTools.Clock(AudioDuration());
						lyric.Text = (string.IsNullOrWhiteSpace(ActiveLyricText()) ? "Your next line appears here" : ActiveLyricText());
					}
				};
				window.KeyDown += delegate(object sender, KeyEventArgs e)
				{
					if (e.Control)
					{
						if (e.KeyCode == Keys.Space)
						{
							PlaybackAction("play");
						}
						else if (e.KeyCode == Keys.Left)
						{
							SeekAudio(AudioPosition() - 10000);
						}
						else if (e.KeyCode == Keys.Right)
						{
							SeekAudio(AudioPosition() + 10000);
						}
						else
						{
							if (e.KeyCode != Keys.F)
							{
								return;
							}
							OpenImmersiveWindow();
						}
						e.SuppressKeyPress = true;
						e.Handled = true;
					}
				};
				System.Windows.Forms.Timer live = new System.Windows.Forms.Timer
				{
					Interval = 100
				};
				live.Tick += delegate
				{
					if (refreshSingingWindow != null)
					{
						refreshSingingWindow();
					}
				};
				window.FormClosed += delegate
				{
					live.Stop();
					live.Dispose();
					tips.Dispose();
					singingGeneration++;
					singingImporting = false;
					refreshSingingWindow = null;
					ResetSingingAutoPlay(restorePlayback: true);
					StopMicrophone();
					StopInstrumental();
					SaveSingingOptions();
					if (object.ReferenceEquals(singingWindow, window))
					{
						singingWindow = null;
					}
				};
				encorePages2.SelectedIndex = Math.Max(0, Math.Min(2, pageIndex));
				refreshSingingWindow();
				live.Start();
				window.Show(FindForm());
			}
		}

		private void ShowSingingDetails()
		{
			Form form = RequiemWindow("Instrumental details", new Size(850, 620));
			string text = ((singingPreparation != null) ? singingPreparation.Log : "");
			if (text.Length == 0)
			{
				try
				{
					string path = Path.Combine(SingingEngineFiles.Shared, "last-job.log");
					if (File.Exists(path))
					{
						text = File.ReadAllText(path);
					}
				}
				catch (Exception)
				{
				}
			}
			string info = "Shadow Garden V17\r\n" + singingMessage + "\r\n\r\nShared folder: " + SingingEngineFiles.Shared + "\r\nAI engine: " + SingingEngineFiles.Root + "\r\nQuality: " + singingOptions.Profile + " · device: " + singingOptions.Device + "\r\n\r\n" + text;
			form.Controls.Add(new TextBox
			{
				Dock = DockStyle.Fill,
				Multiline = true,
				ReadOnly = true,
				ScrollBars = ScrollBars.Both,
				BackColor = panel,
				ForeColor = this.text,
				Font = new Font("Consolas", 10f),
				Text = info,
				WordWrap = false
			});
			Button button = SingingButton("Copy details", delegate
			{
				try
				{
					Clipboard.SetText(info);
				}
				catch (Exception)
				{
				}
			});
			button.Dock = DockStyle.Bottom;
			form.Controls.Add(button);
			form.Show(FindForm());
		}

		private void OpenSingingLog(string path)
		{
			try
			{
				if (!File.Exists(path))
				{
					SingingStatus("There is no log yet. It appears after setup or an AI preparation job.");
					return;
				}
				ProcessStartInfo processStartInfo = new ProcessStartInfo();
				processStartInfo.FileName = "notepad.exe";
				processStartInfo.Arguments = SingingTools.QuoteArgument(path);
				processStartInfo.UseShellExecute = true;
				Process.Start(processStartInfo);
			}
			catch (Exception ex)
			{
				SingingStatus("Could not open the log: " + ex.Message);
			}
		}

		private void CloseTakeLibrary()
		{
			if (takesLibraryWindow != null && !takesLibraryWindow.IsDisposed)
			{
				takesLibraryWindow.Close();
			}
			takesLibraryWindow = null;
		}

		private void OpenTakeLibrary()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenTakeLibrary();
				return;
			}
			if (takesLibraryWindow != null && !takesLibraryWindow.IsDisposed)
			{
				takesLibraryWindow.Activate();
				return;
			}
			string folder = Path.Combine(SingingEngineFiles.Shared, "takes");
			Form window = RequiemWindow("Saved voice takes", new Size(900, 610));
			window.MinimumSize = new Size(720, 460);
			takesLibraryWindow = window;
			Label label = new Label();
			label.Dock = DockStyle.Top;
			label.Height = 62;
			label.ForeColor = lavender;
			label.Text = "YOUR VOICE TAKES\r\nPreview a saved WAV, open it in your audio app, or reveal it in its folder. The original song is not included.";
			label.Padding = new Padding(4, 3, 4, 8);
			Label value = label;
			ListView list = new ListView
			{
				Dock = DockStyle.Fill,
				View = View.Details,
				FullRowSelect = true,
				MultiSelect = false,
				HideSelection = false,
				BackColor = this.panel,
				ForeColor = text,
				BorderStyle = BorderStyle.None,
				AccessibleName = "Saved voice takes",
				OwnerDraw = true
			};
			list.Columns.Add("Saved take", 350);
			list.Columns.Add("Duration", 90);
			list.Columns.Add("Recorded", 170);
			list.Columns.Add("Size", 90);
			list.DrawColumnHeader += delegate(object sender, DrawListViewColumnHeaderEventArgs e)
			{
				using (SolidBrush brush = new SolidBrush(panelBright))
				{
					e.Graphics.FillRectangle(brush, e.Bounds);
				}
				Rectangle bounds = e.Bounds;
				bounds.Inflate(-6, 0);
				TextRenderer.DrawText(e.Graphics, e.Header.Text, list.Font, bounds, lavender, TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
			};
			list.DrawSubItem += delegate(object sender, DrawListViewSubItemEventArgs e)
			{
				using (SolidBrush brush = new SolidBrush(e.Item.Selected ? panelBright : this.panel))
				{
					e.Graphics.FillRectangle(brush, e.Bounds);
				}
				Rectangle bounds = e.Bounds;
				bounds.Inflate(-6, 0);
				SavedVoiceTake savedVoiceTake = (SavedVoiceTake)e.Item.Tag;
				TextRenderer.DrawText(e.Graphics, e.SubItem.Text, list.Font, bounds, e.Item.Selected ? text : (savedVoiceTake.Playable ? lavender : gold), TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			};
			Panel panel = new Panel();
			panel.Dock = DockStyle.Bottom;
			panel.Height = 110;
			Panel panel2 = panel;
			Label details = new Label
			{
				Dock = DockStyle.Top,
				Height = 52,
				ForeColor = lavender,
				AutoEllipsis = true,
				Padding = new Padding(4, 7, 4, 3),
				AccessibleName = "Saved take details"
			};
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.Dock = DockStyle.Fill;
			flowLayoutPanel.AutoScroll = true;
			flowLayoutPanel.WrapContents = false;
			flowLayoutPanel.Padding = new Padding(0, 3, 0, 0);
			FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
			panel2.Controls.Add(flowLayoutPanel2);
			panel2.Controls.Add(details);
			window.Controls.Add(list);
			window.Controls.Add(value);
			window.Controls.Add(panel2);
			SoundPlayer player = null;
			Stopwatch previewClock = new Stopwatch();
			int previewDuration = 0;
			Func<SavedVoiceTake> selected = () => (list.SelectedItems.Count != 0) ? ((SavedVoiceTake)list.SelectedItems[0].Tag) : null;
			Action stop = delegate
			{
				previewClock.Reset();
				if (player == null)
				{
					return;
				}
				SoundPlayer soundPlayer = player;
				player = null;
				try
				{
					soundPlayer.Stop();
					soundPlayer.Dispose();
				}
				catch (Exception)
				{
				}
			};
			Button preview = null;
			Button stopButton = null;
			Button open = null;
			Button reveal = null;
			Action showDetails = delegate
			{
				SavedVoiceTake savedVoiceTake = selected();
				preview.Enabled = savedVoiceTake?.Playable ?? false;
				Button button = open;
				bool enabled = (reveal.Enabled = savedVoiceTake != null);
				button.Enabled = enabled;
				stopButton.Enabled = player != null;
				details.Text = ((savedVoiceTake == null) ? "Select a take. The newest 500 WAV files are shown; an active recording appears after it is finished." : (savedVoiceTake.Playable ? (savedVoiceTake.Name + "  ·  " + LiveTakeStatus.Clock(savedVoiceTake.DurationMilliseconds) + "  ·  " + savedVoiceTake.SampleRate.ToString("N0", CultureInfo.CurrentCulture) + " Hz  ·  " + ((savedVoiceTake.Channels == 1) ? "mono" : (savedVoiceTake.Channels + " channels"))) : savedVoiceTake.Problem));
			};
			preview = SingingButton("Preview voice", delegate
			{
				SavedVoiceTake take = selected();
				if (take != null && take.Playable)
				{
					stop();
					if (take.Bytes <= 67108864)
					{
						try
						{
							SoundPlayer sound = new SoundPlayer(take.Path);
							player = sound;
							sound.LoadCompleted += delegate(object sender, AsyncCompletedEventArgs e)
							{
								if (!window.IsDisposed && player == sound)
								{
									if (e.Error == null && !e.Cancelled)
									{
										try
										{
											sound.Play();
											previewDuration = take.DurationMilliseconds;
											previewClock.Restart();
											stopButton.Enabled = true;
											details.Text = "PREVIEW  ·  " + take.Name + "  ·  Stop preview ends playback";
											return;
										}
										catch (Exception ex2)
										{
											stop();
											showDetails();
											details.Text = "Preview failed: " + ex2.Message;
											return;
										}
									}
									stop();
									showDetails();
									details.Text = "Preview could not load: " + ((e.Error == null) ? "cancelled" : e.Error.Message);
								}
							};
							sound.LoadAsync();
							stopButton.Enabled = true;
							details.Text = "Loading voice preview…";
							return;
						}
						catch (Exception ex)
						{
							stop();
							showDetails();
							details.Text = "Preview failed: " + ex.Message;
							return;
						}
					}
					details.Text = "Use Open file to play takes larger than 64 MB in your audio app.";
				}
			});
			stopButton = SingingButton("Stop preview", delegate
			{
				stop();
				showDetails();
			});
			open = SingingButton("Open file", delegate
			{
				SavedVoiceTake savedVoiceTake = selected();
				if (savedVoiceTake == null)
				{
					return;
				}
				stop();
				try
				{
					Process.Start(new ProcessStartInfo
					{
						FileName = savedVoiceTake.Path,
						UseShellExecute = true
					});
				}
				catch (Exception ex)
				{
					details.Text = "Could not open the take: " + ex.Message;
				}
			});
			reveal = SingingButton("Show in folder", delegate
			{
				SavedVoiceTake savedVoiceTake = selected();
				if (savedVoiceTake == null)
				{
					return;
				}
				try
				{
					Process.Start(new ProcessStartInfo
					{
						FileName = "explorer.exe",
						Arguments = "/select," + SingingTools.QuoteArgument(savedVoiceTake.Path),
						UseShellExecute = true
					});
				}
				catch (Exception ex)
				{
					details.Text = "Could not reveal the take: " + ex.Message;
				}
			});
			Action action = delegate
			{
				string b = ((selected() == null) ? "" : selected().Path);
				stop();
				list.BeginUpdate();
				try
				{
					list.Items.Clear();
					SavedVoiceTake[] array = SavedTakeLibrary.Read(folder, (singingMic != null && singingMic.Recording) ? singingTakePath : "");
					foreach (SavedVoiceTake savedVoiceTake in array)
					{
						ListViewItem listViewItem = new ListViewItem(new string[4]
						{
							savedVoiceTake.Name,
							savedVoiceTake.Playable ? LiveTakeStatus.Clock(savedVoiceTake.DurationMilliseconds) : "—",
							savedVoiceTake.Modified.ToString("g", CultureInfo.CurrentCulture),
							((double)savedVoiceTake.Bytes / 1048576.0).ToString("0.0", CultureInfo.CurrentCulture) + " MB"
						})
						{
							Tag = savedVoiceTake
						};
						list.Items.Add(listViewItem);
						if (string.Equals(savedVoiceTake.Path, b, StringComparison.OrdinalIgnoreCase))
						{
							listViewItem.Selected = true;
						}
					}
					showDetails();
					if (list.Items.Count == 0)
					{
						details.Text = "No saved takes yet. Start singing and record a voice WAV in the Singing Room.";
					}
				}
				catch (Exception ex)
				{
					details.Text = "Could not read the takes folder: " + ex.Message;
				}
				finally
				{
					list.EndUpdate();
				}
			};
			flowLayoutPanel2.Controls.Add(preview);
			flowLayoutPanel2.Controls.Add(stopButton);
			flowLayoutPanel2.Controls.Add(open);
			flowLayoutPanel2.Controls.Add(reveal);
			flowLayoutPanel2.Controls.Add(SingingButton("Refresh takes", action));
			list.SelectedIndexChanged += delegate
			{
				stop();
				showDetails();
			};
			list.DoubleClick += delegate
			{
				if (preview.Enabled)
				{
					preview.PerformClick();
				}
			};
			list.SizeChanged += delegate
			{
				if (list.ClientSize.Width > 450)
				{
					list.Columns[0].Width = Math.Max(150, list.ClientSize.Width - 380);
				}
			};
			System.Windows.Forms.Timer previewTimer = new System.Windows.Forms.Timer
			{
				Interval = 250
			};
			previewTimer.Tick += delegate
			{
				if (previewClock.IsRunning && previewClock.ElapsedMilliseconds >= previewDuration + 250)
				{
					stop();
					showDetails();
				}
			};
			window.FormClosed += delegate
			{
				previewTimer.Stop();
				previewTimer.Dispose();
				stop();
				if (object.ReferenceEquals(takesLibraryWindow, window))
				{
					takesLibraryWindow = null;
				}
			};
			previewTimer.Start();
			action();
			window.Show((singingWindow != null && !singingWindow.IsDisposed) ? singingWindow : FindForm());
		}

		private void CopySignatureOptions(KaraokeLyricsControl view)
		{
			bool flag = view.signatureStyle != signatureStyle || view.signatureAlbumColor != signatureAlbumColor;
			view.signatureStyle = signatureStyle;
			view.signatureAlbumColor = signatureAlbumColor;
			view.signatureLineScale = signatureLineScale;
			if (flag)
			{
				view.ResetSignatureLyrics();
			}
		}

		private void SignatureOptionsChanged()
		{
			if (parentPanel != null)
			{
				parentPanel.SignatureOptionsChanged();
				return;
			}
			signatureSizePreviewPending = (signatureSizeSavePending = false);
			if (signatureSizeTimer != null)
			{
				signatureSizeTimer.Stop();
			}
			if (float.IsNaN(signatureLineScale) || float.IsInfinity(signatureLineScale))
			{
				signatureLineScale = 1f;
			}
			signatureLineScale = Math.Max(0.8f, Math.Min(1.5f, signatureLineScale));
			if (signatureStyle)
			{
				studioChrome = true;
				cinematicMode = true;
				sovereignDisplay = true;
				lyricsFlow = true;
			}
			ResetSignatureLyrics();
			ResetReadingGeometry();
			BroadcastOptions();
			SavePreferences();
			RefreshGardenViews();
		}

		private void QueueSignatureLineScale(float value)
		{
			if (parentPanel != null)
			{
				parentPanel.QueueSignatureLineScale(value);
			}
			else
			{
				if (controlStopped || base.IsDisposed || base.Disposing)
				{
					return;
				}
				if (float.IsNaN(value) || float.IsInfinity(value))
				{
					value = 1f;
				}
				value = Math.Max(0.8f, Math.Min(1.5f, value));
				if (Math.Abs(signatureLineScale - value) < 0.0005f)
				{
					return;
				}
				if (!signatureSizePreviewPending)
				{
					signaturePreviewLineScale = signatureLineScale;
				}
				signatureLineScale = value;
				signatureSizePreviewPending = (signatureSizeSavePending = true);
				signatureSizeSaveDue = Environment.TickCount + 400;
				if (signatureSizeTimer == null)
				{
					signatureSizeTimer = new System.Windows.Forms.Timer
					{
						Interval = 50
					};
					signatureSizeTimer.Tick += delegate
					{
						TickSignatureSizeChanges();
					};
				}
				if (!signatureSizeTimer.Enabled)
				{
					signatureSizeTimer.Start();
				}
			}
		}

		private void ApplySignatureSizePreview()
		{
			if (!signatureSizePreviewPending)
			{
				return;
			}
			signatureSizePreviewPending = false;
			if (controlStopped || base.IsDisposed || base.Disposing)
			{
				return;
			}
			KaraokeLyricsControl[] array = new KaraokeLyricsControl[3] { this, immersiveControl, miniControl };
			foreach (KaraokeLyricsControl karaokeLyricsControl in array)
			{
				if (karaokeLyricsControl != null && !karaokeLyricsControl.IsDisposed && !karaokeLyricsControl.controlStopped)
				{
					karaokeLyricsControl.signatureLineScale = signatureLineScale;
					karaokeLyricsControl.lastRenderedPosition = -1;
					karaokeLyricsControl.Invalidate();
				}
			}
		}

		private void TickSignatureSizeChanges()
		{
			ApplySignatureSizePreview();
			if (signatureSizeSavePending && Environment.TickCount - signatureSizeSaveDue >= 0)
			{
				signatureSizeSavePending = false;
				SavePreferences();
			}
			if (!signatureSizePreviewPending && !signatureSizeSavePending && signatureSizeTimer != null)
			{
				signatureSizeTimer.Stop();
			}
		}

		private void FlushSignatureSizeChanges()
		{
			ApplySignatureSizePreview();
			if (signatureSizeSavePending)
			{
				signatureSizeSavePending = false;
				SavePreferences();
			}
			if (signatureSizeTimer != null)
			{
				signatureSizeTimer.Stop();
			}
		}

		private void ReleaseSignatureSizeChanges()
		{
			FlushSignatureSizeChanges();
			if (signatureSizeTimer != null)
			{
				signatureSizeTimer.Dispose();
				signatureSizeTimer = null;
			}
		}

		private bool HandleSignatureResume(MouseEventArgs e)
		{
			if (!UseSignatureView || e.Button != MouseButtons.Left || !SignatureResumeBounds.Contains(e.Location))
			{
				return false;
			}
			SignatureResumeFollow();
			return true;
		}

		private bool HandleSignatureShortcut(KeyEventArgs e)
		{
			if (e.Alt)
			{
				return false;
			}
			if (e.Control && e.Shift && e.KeyCode == Keys.O)
			{
				RootView.OpenPerformanceHub();
			}
			else if (e.Control && e.Shift && e.KeyCode == Keys.W)
			{
				RootView.OpenLyricsWorkshop();
			}
			else if (e.Control && e.Shift && e.KeyCode == Keys.I)
			{
				RootView.OpenSignatureSongTools();
			}
			else if (e.Control && e.KeyCode == Keys.Oemcomma)
			{
				RootView.OpenSignatureStudio();
			}
			else if (UseSignatureView && e.KeyCode == Keys.Home && !e.Control)
			{
				SignatureResumeFollow();
			}
			else if (UseSignatureView && e.Control && (e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add))
			{
				RootView.signatureLineScale += 0.1f;
				RootView.SignatureOptionsChanged();
			}
			else
			{
				if (!UseSignatureView || !e.Control || (e.KeyCode != Keys.OemMinus && e.KeyCode != Keys.Subtract))
				{
					return false;
				}
				RootView.signatureLineScale -= 0.1f;
				RootView.SignatureOptionsChanged();
			}
			e.Handled = true;
			e.SuppressKeyPress = true;
			return true;
		}

		private bool TickSignatureLyrics(int delta)
		{
			if (UseSignatureView && signatureRows != null)
			{
				if (!float.IsNaN(signatureScroll) && !signatureMotion.IsAnimating)
				{
					if (signatureBrowsing)
					{
						return signatureBrowseMotion.IsAnimating;
					}
					return false;
				}
				return true;
			}
			return false;
		}

		private void ResetSignatureLyrics()
		{
			signatureDocument = (signatureRomanDocument = (signatureTranslationDocument = null));
			signatureRows = null;
			signatureTops = (signatureHeights = null);
			signatureMetricKey = "";
			signatureTrack = trackIdentity;
			signatureScroll = float.NaN;
			signatureTarget = 0f;
			signatureLastFrame = 0L;
			signatureMotion.Reset();
			signatureBrowseMotion.Reset();
			signatureBrowsing = false;
			signatureResumeBounds = RectangleF.Empty;
			signatureCue = new SignatureLayout.CueState();
			signatureVocalLine = (signatureVocalWord = -1);
			signatureVocalWordBounds = RectangleF.Empty;
		}

		private void SignatureResumeFollow()
		{
			if (signatureBrowsing)
			{
				signatureMotion.Sync(signatureScroll, ReadPosition());
			}
			signatureBrowsing = false;
			signatureResumeBounds = RectangleF.Empty;
			signatureLastFrame = 0L;
			Invalidate();
		}

		private bool HandleSignatureWheel(MouseEventArgs e)
		{
			if (!UseSignatureView || soloMode || signatureRows == null || e.Delta == 0 || !signatureViewport.Contains(e.Location))
			{
				return false;
			}
			if (float.IsNaN(signatureScroll))
			{
				signatureScroll = signatureTarget;
			}
			if (!signatureBrowsing)
			{
				signatureBrowseMotion.Sync(signatureScroll);
			}
			float num = (float)e.Delta / 120f * Math.Max(44f, signatureFontSize * 3.7f);
			float lastFollow = SignatureLayout.FollowOffset(signatureTops[signatureRows.Length - 1], signatureHeights[signatureRows.Length - 1], signatureViewport.Height);
			signatureTarget = SignatureLayout.BrowseOffset((signatureBrowsing ? signatureTarget : signatureScroll) - num, signatureTotalHeight, signatureViewport.Height, lastFollow);
			signatureBrowsing = true;
			Focus();
			Invalidate();
			return true;
		}

		private void EnsureSignatureLayout(Graphics g, float width)
		{
			float val = ((base.ClientSize.Width < 300 && (float)base.ClientSize.Height - LyricsTop - LyricsBottom < 160f) ? 17.5f : 19.5f);
			signatureFontSize = Math.Max(val, Math.Min(43f, (float)base.ClientSize.Width / 23.5f)) * Math.Max(0.75f, Math.Min(1.6f, SignatureLineScale));
			width = SignatureLayout.BodyWidth(width, signatureFontSize);
			LyricsDocument lyricsDocument = ((parallelLyrics != null && showRomaji) ? parallelLyrics.Romaji : null);
			LyricsDocument lyricsDocument2 = ((parallelLyrics != null && showTranslation) ? parallelLyrics.Translation : null);
			Font font = GardenFont(signatureFontSize, bold: true);
			Font small = GardenFont(Math.Max(10.5f, signatureFontSize * 0.44f));
			string text = width.ToString("0.0", CultureInfo.InvariantCulture) + "|" + signatureFontSize.ToString("0.00", CultureInfo.InvariantCulture) + "|" + font.FontFamily.Name + "|" + g.DpiX + "|" + g.DpiY + "|" + signatureViewport.Height.ToString("0.0", CultureInfo.InvariantCulture);
			if (signatureRows != null && object.ReferenceEquals(document, signatureDocument) && object.ReferenceEquals(lyricsDocument, signatureRomanDocument) && object.ReferenceEquals(lyricsDocument2, signatureTranslationDocument) && signatureRows.Length == document.Lines.Count && text == signatureMetricKey)
			{
				return;
			}
			bool flag = !object.ReferenceEquals(document, signatureDocument) || signatureTrack != trackIdentity;
			signatureMetricKey = text;
			signatureDocument = document;
			signatureRomanDocument = lyricsDocument;
			signatureTranslationDocument = lyricsDocument2;
			signatureTrack = trackIdentity;
			signatureLayoutBuilds++;
			signatureRows = new SignatureRow[document.Lines.Count];
			signatureTops = new float[signatureRows.Length];
			signatureHeights = new float[signatureRows.Length];
			signatureTotalHeight = 0f;
			signatureBodyWidth = width;
			Dictionary<string, float> measurements = new Dictionary<string, float>();
			StringFormat sf = SignatureTextFormat();
			try
			{
				for (int i = 0; i < signatureRows.Length; i++)
				{
					LyricLine lyricLine = document.Lines[i];
					SignatureRow signatureRow = new SignatureRow();
					signatureRow.Heading = LyricTimeline.IsSectionHeading(lyricLine.Text);
					signatureRow.Empty = string.IsNullOrWhiteSpace(lyricLine.Text);
					signatureRow.Exact = document.IsSynced && SignatureLayout.HasExactWords(lyricLine);
					Font lyricFont = (signatureRow.Heading ? small : font);
					Func<string, float> measure = delegate(string text2)
					{
						string key = lyricFont.Size + "|" + text2;
						if (!measurements.TryGetValue(key, out var value3))
						{
							value3 = g.MeasureString(text2, lyricFont, PointF.Empty, sf).Width;
							measurements[key] = value3;
						}
						return value3;
					};
					signatureRow.Main = SignatureLayout.Wrap(signatureRow.Empty ? "• • •" : lyricLine.Text, (document.IsSynced && !signatureRow.Heading && !signatureRow.Empty) ? lyricLine : null, width, lyricFont.GetHeight(g) * 1.16f, measure);
					signatureRow.MainHeight = signatureRow.Main.Height;
					float num = signatureRow.MainHeight;
					Func<string, float> measure2 = delegate(string text2)
					{
						string key = small.Size + "s|" + text2;
						if (!measurements.TryGetValue(key, out var value3))
						{
							value3 = g.MeasureString(text2, small, PointF.Empty, sf).Width;
							measurements[key] = value3;
						}
						return value3;
					};
					string value = SignatureParallelText(lyricsDocument, i);
					string value2 = SignatureParallelText(lyricsDocument2, i);
					if (!signatureRow.Heading && !signatureRow.Empty && !string.IsNullOrWhiteSpace(value))
					{
						signatureRow.RomanTop = num + 7f;
						signatureRow.Roman = SignatureLayout.Wrap(value, null, width, small.GetHeight(g) * 1.19f, measure2);
						num = signatureRow.RomanTop + signatureRow.Roman.Height;
					}
					if (!signatureRow.Heading && !signatureRow.Empty && !string.IsNullOrWhiteSpace(value2))
					{
						signatureRow.TranslationTop = num + 5f;
						signatureRow.Translation = SignatureLayout.Wrap(value2, null, width, small.GetHeight(g) * 1.19f, measure2);
						num = signatureRow.TranslationTop + signatureRow.Translation.Height;
					}
					signatureTops[i] = signatureTotalHeight;
					signatureHeights[i] = num;
					signatureRows[i] = signatureRow;
					signatureTotalHeight += num + Math.Max(23f, signatureFontSize * 0.7f);
				}
			}
			finally
			{
				if (sf != null)
				{
					((IDisposable)sf).Dispose();
				}
			}
			signatureMotion.Reset();
			if (flag)
			{
				signatureBrowsing = false;
				signatureScroll = float.NaN;
				signatureLastFrame = 0L;
				signatureBrowseMotion.Reset();
			}
			else if (signatureBrowsing && signatureRows.Length > 0)
			{
				float lastFollow = SignatureLayout.FollowOffset(signatureTops[signatureRows.Length - 1], signatureHeights[signatureRows.Length - 1], signatureViewport.Height);
				signatureTarget = SignatureLayout.BrowseOffset(signatureTarget, signatureTotalHeight, signatureViewport.Height, lastFollow);
				signatureScroll = SignatureLayout.BrowseOffset(signatureScroll, signatureTotalHeight, signatureViewport.Height, lastFollow);
				signatureBrowseMotion.Sync(signatureScroll);
			}
		}

		private static StringFormat SignatureTextFormat()
		{
			StringFormat stringFormat = (StringFormat)StringFormat.GenericTypographic.Clone();
			stringFormat.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
			stringFormat.Alignment = StringAlignment.Near;
			stringFormat.LineAlignment = StringAlignment.Near;
			stringFormat.Trimming = StringTrimming.None;
			return stringFormat;
		}

		private string SignatureParallelText(LyricsDocument side, int index)
		{
			if (side == null || side.Lines == null || side.Lines.Count == 0)
			{
				return "";
			}
			if (!side.IsSynced)
			{
				if (side.Lines.Count != document.Lines.Count)
				{
					return "";
				}
				return side.Lines[index].Text;
			}
			long startMs = document.Lines[index].StartMs;
			int num = 0;
			int num2 = side.Lines.Count - 1;
			while (num <= num2)
			{
				int num3 = num + (num2 - num) / 2;
				if (side.Lines[num3].StartMs < startMs)
				{
					num = num3 + 1;
				}
				else
				{
					num2 = num3 - 1;
				}
			}
			int num4 = -1;
			long num5 = 1601L;
			for (int i = Math.Max(0, num - 1); i <= Math.Min(side.Lines.Count - 1, num); i++)
			{
				long num6 = Math.Abs(side.Lines[i].StartMs - startMs);
				if (num6 < num5)
				{
					num4 = i;
					num5 = num6;
				}
			}
			if (num4 >= 0)
			{
				return side.Lines[num4].Text;
			}
			return "";
		}

		private void DrawSignatureBlock(Graphics g, SignatureLayout.TextBlock block, Font font, float x, float y, Color color, bool exactSweep, long position, bool vocalDepth = false)
		{
			if (block == null)
			{
				return;
			}
			using StringFormat format = SignatureTextFormat();
			using Brush brush = new SolidBrush(color);
			using Brush brush2 = new SolidBrush(SignatureInk);
			foreach (SignatureLayout.Run run in block.Runs)
			{
				RectangleF bounds = run.Bounds;
				bounds.Offset(x, y);
				if (bounds.Bottom < signatureViewport.Top || bounds.Top > signatureViewport.Bottom)
				{
					continue;
				}
				bool flag = exactSweep && signatureVocalWord >= 0 && run.Word != null && object.ReferenceEquals(run.Word, document.Lines[signatureVocalLine].Words[signatureVocalWord]);
				float num = ((flag && !reduceMotion) ? (1.8f * (float)Math.Sin(Math.PI * Math.Min(1.0, (double)(position - run.Word.StartMs) / 150.0))) : 0f);
				PointF point = new PointF(bounds.X, bounds.Y - num);
				if (vocalDepth)
				{
					using SolidBrush brush3 = new SolidBrush(Color.FromArgb(48, Color.Black));
					g.DrawString(run.Text, font, brush3, new PointF(point.X, point.Y + 2f), format);
				}
				if (flag)
				{
					using (SolidBrush brush4 = new SolidBrush(SignatureVocalAccent))
					{
						g.DrawString(run.Text, font, brush4, point, format);
					}
					RectangleF rectangleF = RectangleF.Intersect(bounds, signatureViewport);
					signatureVocalWordBounds = (signatureVocalWordBounds.IsEmpty ? rectangleF : RectangleF.Union(signatureVocalWordBounds, rectangleF));
					float num2 = bounds.Y + font.GetHeight(g) + 1f;
					using Pen pen = new Pen(Color.FromArgb(65, SignatureVocalAccent), 1.3f);
					g.DrawLine(pen, bounds.Left, num2, bounds.Right, num2);
				}
				else
				{
					g.DrawString(run.Text, font, brush, point, format);
				}
				if (!exactSweep || run.Word == null)
				{
					continue;
				}
				float num3 = SignatureLayout.SweepWidth(run, position);
				if (num3 <= 0f)
				{
					continue;
				}
				GraphicsState gstate = g.Save();
				g.SetClip(new RectangleF(bounds.X, bounds.Y - 2f, num3, bounds.Height + 4f), CombineMode.Intersect);
				g.DrawString(run.Text, font, brush2, point, format);
				g.Restore(gstate);
				if (flag)
				{
					using Pen pen2 = new Pen(SignatureVocalAccent, 2.1f);
					LineCap startCap = (pen2.EndCap = LineCap.Round);
					pen2.StartCap = startCap;
					g.DrawLine(pen2, bounds.X, bounds.Y + font.GetHeight(g) + 1f, bounds.X + num3, bounds.Y + font.GetHeight(g) + 1f);
				}
			}
		}

		private void DrawSignatureLyrics(Graphics g, int position)
		{
			hits.Clear();
			signatureResumeBounds = RectangleF.Empty;
			signatureVocalLine = (signatureVocalWord = -1);
			signatureVocalWordBounds = RectangleF.Empty;
			if (document == null || document.Lines.Count == 0)
			{
				signatureRows = null;
				float num = Math.Max(25f, Math.Min(96f, (float)base.ClientSize.Width * 0.071f));
				float num2 = Math.Max(20f, (float)base.ClientSize.Width - 2f * num);
				float num3 = Math.Max(24f, (float)base.ClientSize.Height - LyricsTop - LyricsBottom);
				float size = Math.Max(21f, Math.Min(42f, (float)base.ClientSize.Width / 22f));
				using (Brush brush = new SolidBrush(SignatureInk))
				{
					g.DrawString("Your music.\nYour moment.", GardenFont(size, bold: true), brush, new RectangleF(num, LyricsTop + num3 * 0.2f, num2, Math.Max(100f, num3 * 0.47f)));
				}
				string s = ((!string.IsNullOrWhiteSpace(message)) ? message : (string.IsNullOrWhiteSpace(title) ? "Play a track to load its lyrics." : "No lyrics for this track yet. Open Studio to add a local LRC or TXT file."));
				using Brush brush2 = new SolidBrush(SignatureMutedInk);
				g.DrawString(s, GardenFont(10.5f), brush2, new RectangleF(num, LyricsTop + num3 * 0.69f, num2, Math.Max(48f, num3 * 0.26f)));
				return;
			}
			float num4 = Math.Max(25f, Math.Min(96f, (float)base.ClientSize.Width * 0.071f));
			float num5 = (float)base.ClientSize.Height - LyricsTop - LyricsBottom;
			bool flag = num5 < 160f;
			float num6 = (flag ? 4 : 57);
			float num7 = ((!flag) ? 39 : ((signatureBrowsing && document.IsSynced) ? 39 : 4));
			signatureViewport = new RectangleF(num4, LyricsTop + num6, Math.Max(20f, (float)base.ClientSize.Width - num4 * 2f), Math.Max(24f, num5 - num6 - num7));
			EnsureSignatureLayout(g, signatureViewport.Width);
			if (soloMode && signatureBrowsing)
			{
				SignatureResumeFollow();
			}
			int num8 = (document.IsSynced ? FindActiveLine(position) : (-1));
			signatureCue = SignatureLayout.Cue(document, num8, position);
			signatureVocalLine = (signatureCue.Waiting ? (-1) : signatureCue.Current);
			if (signatureVocalLine >= 0 && signatureRows[signatureVocalLine].Exact)
			{
				for (int i = 0; i < document.Lines[signatureVocalLine].Words.Count; i++)
				{
					LyricWord lyricWord = document.Lines[signatureVocalLine].Words[i];
					if (position >= lyricWord.StartMs && position < lyricWord.EndMs)
					{
						signatureVocalWord = i;
						break;
					}
				}
			}
			int num9 = SignatureSungFollow(num8);
			float num10 = SignatureFollowTarget(num9, position);
			if (signatureCue.Intro && signatureVocalLine < 0)
			{
				num10 -= Math.Min(48f, signatureViewport.Height * 0.1f);
			}
			long timestamp = Stopwatch.GetTimestamp();
			double elapsedSeconds = ((signatureLastFrame == 0) ? (1.0 / 60.0) : ((double)(timestamp - signatureLastFrame) / (double)Stopwatch.Frequency));
			signatureLastFrame = timestamp;
			float num11 = signatureMotion.Step(num10, num9, position, elapsedSeconds, reduceMotion);
			if (signatureBrowsing)
			{
				signatureScroll = signatureBrowseMotion.Step(signatureTarget, -1, 0L, elapsedSeconds, reduceMotion);
			}
			else
			{
				signatureTarget = num10;
				signatureScroll = num11;
			}
			int num12 = SignatureLayout.FirstVisible(signatureTops, signatureHeights, signatureScroll - 4f);
			Font font = GardenFont(signatureFontSize, bold: true);
			Font font2 = GardenFont(Math.Max(10.5f, signatureFontSize * 0.44f));
			GraphicsState gstate = g.Save();
			g.SetClip(signatureViewport, CombineMode.Intersect);
			try
			{
				for (int j = num12; j < signatureRows.Length; j++)
				{
					float num13 = signatureViewport.Top + signatureTops[j] - signatureScroll;
					if (num13 >= signatureViewport.Bottom)
					{
						break;
					}
					if (document.IsSynced && ((soloMode && j != num9) || (focusMode && !signatureBrowsing && Math.Abs(j - num9) > 1)))
					{
						continue;
					}
					SignatureRow signatureRow = signatureRows[j];
					LyricLine lyricLine = document.Lines[j];
					RectangleF rectangleF = new RectangleF(signatureViewport.X, num13, signatureViewport.Width, signatureHeights[j]);
					bool flag2 = document.IsSynced && j == signatureVocalLine;
					bool flag3 = SignatureLayout.IsSeekable(document, lyricLine) && rectangleF.Contains(mousePosition);
					bool flag4 = RootView.memoryMode && !RootView.memoryRevealed && j >= num8 && num8 >= 0;
					float num14 = (flag2 ? 1 : 0);
					Color first = SignatureLayout.InactiveInk(SignatureSurfaceColor, SignatureInk, document.IsSynced && j < num8, highContrast);
					Color color = (document.IsSynced ? SignatureBlend(first, SignatureInk, num14) : SignatureMutedInk);
					if (signatureCue.Waiting && j == signatureCue.Next)
					{
						color = SignatureBlend(first, SignatureInk, 0.22f);
					}
					if (signatureRow.Heading || signatureRow.Empty)
					{
						color = Color.FromArgb(190, SignatureInk);
					}
					else if (flag3)
					{
						color = SignatureInk;
					}
					bool flag5 = flag2 && !signatureRow.Heading && !flag4 && signatureRow.Exact;
					if (flag5 && !flag3)
					{
						color = SignatureBlend(first, SignatureBlend(SignatureSurfaceColor, SignatureInk, highContrast ? 0.7f : 0.46f), num14);
					}
					if (flag4 && flag2)
					{
						memoryBounds = RectangleF.Intersect(rectangleF, signatureViewport);
						DrawMemoryPrompt(g, lyricLine, position, rectangleF, signatureFontSize);
					}
					else if (flag4)
					{
						using Brush brush3 = new SolidBrush(SignatureMutedInk);
						g.DrawString("Next line hidden", font, brush3, rectangleF.Location);
					}
					else
					{
						if (flag2 && !signatureRow.Heading)
						{
							RectangleF rect = new RectangleF(rectangleF.X, rectangleF.Y - 4f, Math.Min(rectangleF.Width, signatureBodyWidth + 12f), signatureRow.MainHeight + 8f);
							using GraphicsPath path = RoundedRect(rect, 8f);
							using SolidBrush brush4 = new SolidBrush(Color.FromArgb(highContrast ? 18 : 10, SignatureVocalAccent));
							g.FillPath(brush4, path);
						}
						DrawSignatureBlock(g, signatureRow.Main, signatureRow.Heading ? font2 : font, rectangleF.X, rectangleF.Y, color, flag5, position, flag2);
						DrawSignatureBlock(g, signatureRow.Roman, font2, rectangleF.X, rectangleF.Y + signatureRow.RomanTop, SignatureBlend(SignatureMutedInk, SignatureInk, num14 * 0.86f), exactSweep: false, position);
						DrawSignatureBlock(g, signatureRow.Translation, font2, rectangleF.X, rectangleF.Y + signatureRow.TranslationTop, SignatureBlend(SignatureMutedInk, SignatureInk, num14 * 0.72f), exactSweep: false, position);
					}
					RectangleF bounds = RectangleF.Intersect(rectangleF, signatureViewport);
					if (SignatureLayout.IsSeekable(document, lyricLine) && bounds.Width > 0f && bounds.Height > 3f)
					{
						hits.Add(new LineHit(bounds, lyricLine.StartMs));
					}
					if (flag3 && !flag4)
					{
						using Pen pen = new Pen(Color.FromArgb(150, SignatureInk), 1.2f);
						g.DrawLine(pen, bounds.X, Math.Min(bounds.Bottom - 2f, rectangleF.Top + signatureRow.MainHeight - 1f), Math.Min(bounds.Right, rectangleF.X + signatureBodyWidth), Math.Min(bounds.Bottom - 2f, rectangleF.Top + signatureRow.MainHeight - 1f));
					}
				}
			}
			finally
			{
				g.Restore(gstate);
			}
			DrawSignatureEdge(g, top: true);
			DrawSignatureEdge(g, top: false);
			if (!flag)
			{
				DrawSignatureCue(g);
			}
			if (signatureBrowsing && document.IsSynced)
			{
				float num15 = Math.Min(210, base.ClientSize.Width - 36);
				signatureResumeBounds = new RectangleF(((float)base.ClientSize.Width - num15) / 2f, signatureViewport.Bottom + 5f, num15, 31f);
				using (GraphicsPath path2 = RoundedRect(signatureResumeBounds, 15f))
				{
					using Brush brush5 = new SolidBrush(SignatureInk);
					g.FillPath(brush5, path2);
				}
				using Brush brush6 = new SolidBrush(SignatureSurfaceColor);
				using StringFormat format = CenterFormat();
				g.DrawString("Return to current lyrics", GardenFont(9f, bold: true), brush6, signatureResumeBounds, format);
				return;
			}
			if (flag)
			{
				return;
			}
			string s2 = ((!document.IsSynced) ? "Plain lyrics · playback timing unavailable" : (signatureBrowsing ? "Browsing lyrics" : "Scroll to explore  ·  Click a line to jump"));
			using Brush brush7 = new SolidBrush(Color.FromArgb(160, SignatureInk));
			using StringFormat format2 = CenterFormat();
			g.DrawString(s2, GardenFont(8.1f), brush7, new RectangleF(num4, signatureViewport.Bottom + 8f, signatureViewport.Width, 24f), format2);
		}

		private float SignatureFollowTarget(int index, long position)
		{
			return SignatureLayout.FollowOffset(signatureTops[index], signatureHeights[index], signatureViewport.Height) + SignatureLayout.ReadingOffset(signatureRows[index].Main, position, signatureViewport.Height);
		}

		private int SignatureSungFollow(int declaredActive)
		{
			if (signatureVocalLine >= 0)
			{
				return signatureVocalLine;
			}
			for (int num = Math.Min(declaredActive, signatureRows.Length - 1); num >= 0; num--)
			{
				if (SignatureLayout.IsSeekable(document, document.Lines[num]) && (signatureCue.Next != num || num < declaredActive))
				{
					return num;
				}
			}
			return Math.Max(0, Math.Min(signatureRows.Length - 1, (signatureCue.Next >= 0) ? signatureCue.Next : 0));
		}

		private void DrawSignatureCue(Graphics g)
		{
			SignatureLayout.CueState cueState = signatureCue;
			string value = ((!document.IsSynced) ? "READ ALONG" : (signatureBrowsing ? "BROWSING LYRICS" : (cueState.Finished ? "LYRICS COMPLETE" : ((!cueState.Waiting) ? (string.IsNullOrWhiteSpace(cueState.Section) ? "SING ALONG" : cueState.Section.ToUpperInvariant()) : (cueState.Intro ? "GET READY" : (cueState.ConfirmedPause ? "VOCAL PAUSE" : "INSTRUMENTAL"))))));
			string value2 = ((!document.IsSynced) ? "Untimed lyrics · scroll at your own pace" : ((cueState.Next >= 0) ? ("Next: " + document.Lines[cueState.Next].Text.Replace('\n', ' ').Replace('\r', ' ')) : "Stay for the music."));
			string text = ((document.IsSynced && cueState.Next >= 0) ? ((cueState.Waiting ? "IN " : "NEXT ") + ((cueState.Remaining <= 60000) ? (SignatureLayout.CountdownSeconds(cueState.Remaining) + "s") : StudioTools.Clock(cueState.Remaining))) : "");
			float num = ((text.Length != 0) ? 88 : 0);
			DrawHeaderText(bounds: new RectangleF(signatureViewport.X, LyricsTop + 6f, Math.Max(8f, signatureViewport.Width - num - 8f), 17f), g: g, value: value, font: GardenFont(8.3f, bold: true), color: SignatureMutedInk);
			DrawHeaderText(g, value2, GardenFont((base.ClientSize.Width < 360) ? 9f : 10.5f), SignatureBlend(SignatureMutedInk, SignatureInk, 0.25f), new RectangleF(signatureViewport.X, LyricsTop + 25f, signatureViewport.Width, 21f));
			if (num > 0f)
			{
				StringFormat stringFormat = new StringFormat();
				stringFormat.Alignment = StringAlignment.Far;
				using (StringFormat format = stringFormat)
				{
					using SolidBrush brush = new SolidBrush(cueState.Waiting ? SignatureInk : SignatureMutedInk);
					g.DrawString(text, GardenFont(8.3f, bold: true), brush, new RectangleF(signatureViewport.Right - num, LyricsTop + 6f, num, 17f), format);
				}
				if (cueState.Waiting && cueState.Remaining > 0 && cueState.Remaining <= 3000 && signatureViewport.Width >= 300f)
				{
					int num2 = SignatureLayout.CountdownSeconds(cueState.Remaining);
					for (int i = 0; i < 3; i++)
					{
						RectangleF rect = new RectangleF(signatureViewport.Right - num - 37f + (float)(i * 12), LyricsTop + 10f, 6f, 6f);
						using SolidBrush brush2 = new SolidBrush(Color.FromArgb((i < 3 - num2) ? 245 : 85, SignatureInk));
						g.FillEllipse(brush2, rect);
					}
				}
			}
			using Pen pen = new Pen(Color.FromArgb(28, SignatureInk));
			g.DrawLine(pen, signatureViewport.X, LyricsTop + 49f, signatureViewport.Right, LyricsTop + 49f);
		}

		private void DrawSignatureEdge(Graphics g, bool top)
		{
			float num = Math.Min(26f, signatureViewport.Height * 0.12f);
			RectangleF rect = new RectangleF(signatureViewport.X - 1f, top ? signatureViewport.Top : (signatureViewport.Bottom - num), signatureViewport.Width + 2f, num);
			Color baseColor = SignatureBackdropColorAt(rect.Top + rect.Height * 0.5f);
			Color color = Color.FromArgb(255, baseColor);
			Color color2 = Color.FromArgb(0, baseColor);
			using LinearGradientBrush brush = new LinearGradientBrush(rect, top ? color : color2, top ? color2 : color, 90f);
			g.FillRectangle(brush, rect);
		}

		private static Color SignatureBlend(Color first, Color second, float amount)
		{
			return Color.FromArgb((int)((float)(int)first.R + (float)(second.R - first.R) * amount), (int)((float)(int)first.G + (float)(second.G - first.G) * amount), (int)((float)(int)first.B + (float)(second.B - first.B) * amount));
		}

		private void EnsureSignaturePalette()
		{
			if (signaturePaletteReady && object.ReferenceEquals(signaturePaletteArtwork, albumArtwork))
			{
				return;
			}
			signaturePaletteReady = true;
			signaturePaletteArtwork = albumArtwork;
			signaturePaletteBuilds++;
			signatureSurface = Color.FromArgb(58, 36, 85);
			if (albumArtwork == null)
			{
				return;
			}
			double num = 0.0;
			double num2 = 0.0;
			double num3 = 0.0;
			double num4 = 0.0;
			try
			{
				for (int i = 0; i < 8; i++)
				{
					for (int j = 0; j < 8; j++)
					{
						Color pixel = albumArtwork.GetPixel(Math.Min(albumArtwork.Width - 1, (2 * j + 1) * albumArtwork.Width / 16), Math.Min(albumArtwork.Height - 1, (2 * i + 1) * albumArtwork.Height / 16));
						int num5 = Math.Max(pixel.R, Math.Max(pixel.G, pixel.B));
						int num6 = Math.Min(pixel.R, Math.Min(pixel.G, pixel.B));
						double num7 = 0.25 + (double)(num5 - num6) / 255.0;
						num += (double)(int)pixel.R * num7;
						num2 += (double)(int)pixel.G * num7;
						num3 += (double)(int)pixel.B * num7;
						num4 += num7;
					}
				}
				if (num4 <= 0.0)
				{
					return;
				}
				num /= num4;
				num2 /= num4;
				num3 /= num4;
				double num8 = Math.Max(num, Math.Max(num2, num3));
				double num9 = Math.Min(num, Math.Min(num2, num3));
				if (num8 - num9 < 14.0)
				{
					signatureSurface = Color.FromArgb(45, 52, 67);
					return;
				}
				double num10 = 142.0 / Math.Max(142.0, num8);
				Color color = Color.FromArgb((int)Math.Max(23.0, num * num10), (int)Math.Max(23.0, num2 * num10), (int)Math.Max(23.0, num3 * num10));
				for (int k = 0; k < 24; k++)
				{
					if (!(SignatureLuminance(SignatureShade(color, 1.06f)) > 0.09))
					{
						break;
					}
					color = SignatureShade(color, 0.94f);
				}
				signatureSurface = color;
			}
			catch (ArgumentException)
			{
				signatureSurface = Color.FromArgb(58, 36, 85);
			}
			catch (ObjectDisposedException)
			{
				signatureSurface = Color.FromArgb(58, 36, 85);
			}
		}

		private static Color SignatureShade(Color color, float scale)
		{
			return Color.FromArgb(Math.Max(0, Math.Min(255, (int)((float)(int)color.R * scale))), Math.Max(0, Math.Min(255, (int)((float)(int)color.G * scale))), Math.Max(0, Math.Min(255, (int)((float)(int)color.B * scale))));
		}

		private static double SignatureLuminance(Color color)
		{
			Func<int, double> func = delegate(int value)
			{
				double num = (double)value / 255.0;
				return (!(num <= 0.04045)) ? Math.Pow((num + 0.055) / 1.055, 2.4) : (num / 12.92);
			};
			return 0.2126 * func(color.R) + 0.7152 * func(color.G) + 0.0722 * func(color.B);
		}

		private Color SignatureBackdropColorAt(float y)
		{
			return SignatureShade(SignatureSurfaceColor, 1.06f - 0.4f * Math.Max(0f, Math.Min(1f, y / (float)Math.Max(1, base.ClientSize.Height))));
		}

		private void DrawSignatureBackground(Graphics g)
		{
			Color signatureSurfaceColor = SignatureSurfaceColor;
			if (base.ClientSize.Width <= 0 || base.ClientSize.Height <= 0)
			{
				return;
			}
			using (LinearGradientBrush brush = new LinearGradientBrush(base.ClientRectangle, SignatureShade(signatureSurfaceColor, 1.06f), SignatureShade(signatureSurfaceColor, 0.66f), 90f))
			{
				g.FillRectangle(brush, base.ClientRectangle);
			}
			if (!highContrast)
			{
				using GraphicsPath graphicsPath = new GraphicsPath();
				graphicsPath.AddEllipse((float)(-base.Width) * 0.2f, (float)base.Height * 0.02f, (float)base.Width * 1.12f, (float)base.Height * 0.82f);
				using PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath);
				pathGradientBrush.CenterColor = Color.FromArgb(19, 170, 226, 255);
				pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(0, 170, 226, 255) };
				g.FillPath(pathGradientBrush, graphicsPath);
			}
			using Pen pen = new Pen(Color.FromArgb(12, Color.White));
			g.DrawLine(pen, 0, 0, base.Width, 0);
		}

		private void DrawSignatureMark(Graphics g, RectangleF bounds, Color ink)
		{
			SignatureCards.Mark(g, bounds, ink);
		}

		private void DrawSignatureHeader(Graphics g)
		{
			if (FullscreenChromeHidden)
			{
				return;
			}
			bool signatureWideChrome = SignatureWideChrome;
			bool signatureShortChrome = SignatureShortChrome;
			float width = base.ClientSize.Width;
			float margin = ((width < 360f) ? 14 : (signatureWideChrome ? 24 : 18));
			RectangleF value = new RectangleF(margin, 7f, Math.Min(width - margin * 2f, signatureWideChrome ? 280 : 247), 33f);
			studioHits["sigAbout"] = value;
			DrawSignatureMark(g, new RectangleF(margin, 10f, 24f, 24f), SignatureInk);
			DrawHeaderText(g, "SHADOW GARDEN", GardenFont(signatureWideChrome ? 9.2f : 8.2f, bold: true), SignatureInk, new RectangleF(margin + 33f, 7f, value.Width - 33f, 18f));
			DrawHeaderText(g, signatureWideChrome ? "by Wade Stuurman  ·  999 Forever Edition 35" : "by Wade Stuurman  ·  V35", GardenFont(7.7f), SignatureMutedInk, new RectangleF(margin + 33f, 23f, value.Width - 33f, 15f));
			if (signatureWideChrome)
			{
				DrawSignatureButton(g, "sigStage", "Stage", new RectangleF(width - margin - 300f, 7f, 78f, 36f));
				DrawSignatureButton(g, "sigStudio", "Studio", new RectangleF(width - margin - 214f, 7f, 78f, 36f));
				DrawSignatureButton(g, "sigShare", "Lyric card", new RectangleF(width - margin - 128f, 7f, 78f, 36f));
				DrawSignatureButton(g, "sigFullscreen", "", new RectangleF(width - margin - 42f, 7f, 42f, 36f));
			}
			float num = (signatureWideChrome ? 64 : (signatureShortChrome ? 42 : 56));
			RectangleF rectangleF = new RectangleF(margin, signatureWideChrome ? 49 : (signatureShortChrome ? 43 : 48), num, num);
			studioHits["sigArtwork"] = rectangleF;
			using (GraphicsPath path = RoundedRect(new RectangleF(rectangleF.X, rectangleF.Y + 4f, rectangleF.Width, rectangleF.Height), 9f))
			{
				using SolidBrush brush = new SolidBrush(Color.FromArgb(50, Color.Black));
				g.FillPath(brush, path);
			}
			using (GraphicsPath graphicsPath = RoundedRect(rectangleF, 7f))
			{
				using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(48, Color.White)))
				{
					g.FillPath(brush2, graphicsPath);
				}
				if (albumArtwork != null)
				{
					GraphicsState gstate = g.Save();
					g.SetClip(graphicsPath);
					float num2 = Math.Min(albumArtwork.Width, albumArtwork.Height);
					g.DrawImage(albumArtwork, rectangleF, new RectangleF(((float)albumArtwork.Width - num2) / 2f, ((float)albumArtwork.Height - num2) / 2f, num2, num2), GraphicsUnit.Pixel);
					g.Restore(gstate);
				}
				else
				{
					DrawSignatureMark(g, new RectangleF(rectangleF.X + num * 0.22f, rectangleF.Y + num * 0.22f, num * 0.56f, num * 0.56f), SignatureMutedInk);
				}
				using Pen pen = new Pen(Color.FromArgb(42, Color.White));
				g.DrawPath(pen, graphicsPath);
			}
			float num3 = rectangleF.Right + (float)(signatureWideChrome ? 17 : 12);
			float num4 = Math.Max(1f, width - num3 - margin);
			if (signatureWideChrome)
			{
				DrawHeaderText(g, IsPlaybackActive() ? "NOW PLAYING" : "PAUSED", GardenFont(8f, bold: true), SignatureMutedInk, new RectangleF(num3, 46f, num4, 17f));
			}
			DrawHeaderText(g, string.IsNullOrWhiteSpace(title) ? "Find your next favourite moment" : title, GardenFont((width < 320f) ? 11.5f : ((float)(signatureWideChrome ? 22 : ((width < 560f) ? 15 : 17))), bold: true), SignatureInk, new RectangleF(num3, signatureWideChrome ? 64 : (signatureShortChrome ? 39 : 47), num4, signatureWideChrome ? 32 : 28));
			DrawHeaderText(g, string.IsNullOrWhiteSpace(artist) ? "Choose a song in MusicBee" : artist, GardenFont((width < 320f) ? 8.5f : 10.5f), SignatureMutedInk, new RectangleF(num3, signatureWideChrome ? 98 : (signatureShortChrome ? 66 : 79), num4, 21f));
			List<string> actions = new List<string> { "sigFollow", "sigFind" };
			List<string> captions = new List<string>
			{
				SignatureIsBrowsing ? "Resume lyrics" : "Following",
				signatureWideChrome ? "Find lyrics" : "Find"
			};
			List<float> widths = new List<float>
			{
				signatureWideChrome ? 100 : 77,
				signatureWideChrome ? 82 : 48
			};
			if (!signatureWideChrome)
			{
				actions.Add("sigStage");
				captions.Add("Stage");
				widths.Add(64f);
			}
			Action<string, string, float> action = delegate(string item, string caption, float buttonWidth)
			{
				if (widths.Sum() + (float)(actions.Count * 6) + buttonWidth <= width - margin * 2f)
				{
					actions.Add(item);
					captions.Add(caption);
					widths.Add(buttonWidth);
				}
			};
			action("sigSync", "Sync", 62f);
			if (!signatureWideChrome && !SignatureTwoToolRows)
			{
				action("sigStudio", "Studio", 70f);
				action("sigWorkshop", "Lyrics", 72f);
				action("sigFullscreen", "", 38f);
				action("sigShare", "Lyric card", 78f);
			}
			if (signatureWideChrome)
			{
				action("sigWorkshop", "Lyrics", 74f);
			}
			if (signatureWideChrome)
			{
				action("sigAppearance", "Display", 76f);
			}
			if (SignatureSubtitleAvailable(translation: true))
			{
				action("sigTranslation", "Translation", 108f);
			}
			if (SignatureSubtitleAvailable(translation: false))
			{
				action("sigRomaji", "Romaji", 82f);
			}
			action("sigMini", "Mini lyrics", 90f);
			if (!signatureWideChrome && SignatureTwoToolRows)
			{
				action("sigAppearance", "Display", 76f);
			}
			action("sigShortcuts", "Shortcuts", 84f);
			bool flag = actions.Contains("sigMini");
			bool flag2 = actions.Contains("sigShortcuts");
			DrawSignatureToolRow(g, actions, captions, widths, margin, SignatureHeaderHeight - (float)(SignatureTwoToolRows ? 84 : 42));
			if (SignatureTwoToolRows)
			{
				actions.Clear();
				captions.Clear();
				widths.Clear();
				actions.Add("sigStudio");
				captions.Add("Studio");
				widths.Add(65f);
				actions.Add("sigWorkshop");
				captions.Add("Lyrics");
				widths.Add(66f);
				action("sigFullscreen", "", 38f);
				action("sigShare", "Lyric card", 78f);
				if (!flag)
				{
					action("sigMini", "Mini lyrics", 90f);
				}
				if (!flag2)
				{
					action("sigShortcuts", "Shortcuts", 84f);
				}
				DrawSignatureToolRow(g, actions, captions, widths, margin, SignatureHeaderHeight - 42f);
			}
		}

		private void DrawSignatureToolRow(Graphics g, IList<string> actions, IList<string> captions, IList<float> widths, float x, float y)
		{
			for (int i = 0; i < actions.Count; i++)
			{
				bool flag = (!(actions[i] == "sigTranslation") && !(actions[i] == "sigRomaji")) || SignatureSubtitleAvailable(actions[i] == "sigTranslation");
				bool selected = (actions[i] == "sigFollow" && !SignatureIsBrowsing) || (actions[i] == "sigTranslation" && flag && showTranslation) || (actions[i] == "sigRomaji" && flag && showRomaji);
				string caption = (flag ? captions[i] : ((actions[i] == "sigTranslation") ? "No translation" : "No romaji"));
				if (actions[i] == "sigFollow" && SignatureIsBrowsing && !SignatureWideChrome)
				{
					caption = "Resume";
				}
				DrawSignatureButton(g, actions[i], caption, new RectangleF(x, y, widths[i], 36f), selected, flag);
				x += widths[i] + 6f;
			}
		}

		private bool SignatureSubtitleAvailable(bool translation)
		{
			LyricsDocument lyricsDocument = ((parallelLyrics == null) ? null : (translation ? parallelLyrics.Translation : parallelLyrics.Romaji));
			if (lyricsDocument != null && lyricsDocument.Lines != null)
			{
				return lyricsDocument.Lines.Any((LyricLine line) => line != null && !string.IsNullOrWhiteSpace(line.Text));
			}
			return false;
		}

		private void DrawSignatureButton(Graphics g, string id, string caption, RectangleF bounds, bool selected = false, bool available = true)
		{
			studioHits[id] = bounds;
			bool flag = bounds.Contains(mousePosition);
			Color color = (selected ? SignatureShade(SignatureSurfaceColor, 0.8f) : (available ? SignatureInk : SignatureMutedInk));
			using (GraphicsPath path = RoundedRect(bounds, bounds.Height / 2f))
			{
				using (SolidBrush brush = new SolidBrush(selected ? Color.FromArgb(244, 246, 250) : Color.FromArgb((flag && available) ? 48 : (available ? 18 : 8), Color.White)))
				{
					g.FillPath(brush, path);
				}
				using Pen pen = new Pen(Color.FromArgb((flag && available) ? 105 : (available ? 62 : 25), Color.White));
				g.DrawPath(pen, path);
			}
			switch (id)
			{
			case "play":
			case "previous":
			case "next":
				DrawPlaybackIcon(g, id, bounds, color);
				break;
			case "sigFullscreen":
				DrawSignatureFullscreenIcon(g, bounds, color);
				break;
			default:
				DrawHeaderText(g, caption, GardenFont(8.6f, selected), color, bounds, centered: true);
				break;
			}
		}

		private static void DrawSignatureFullscreenIcon(Graphics g, RectangleF bounds, Color color)
		{
			float num = bounds.X + bounds.Width / 2f;
			float num2 = bounds.Y + bounds.Height / 2f;
			using Pen pen = new Pen(color, 1.6f);
			LineCap startCap = (pen.EndCap = LineCap.Round);
			pen.StartCap = startCap;
			int[] array = new int[2] { -1, 1 };
			foreach (int num3 in array)
			{
				int[] array2 = new int[2] { -1, 1 };
				foreach (int num4 in array2)
				{
					g.DrawLine(pen, num + (float)(num3 * 3), num2 + (float)(num4 * 7), num + (float)(num3 * 7), num2 + (float)(num4 * 7));
					g.DrawLine(pen, num + (float)(num3 * 7), num2 + (float)(num4 * 7), num + (float)(num3 * 7), num2 + (float)(num4 * 3));
				}
			}
		}

		private void DrawSignatureTransport(Graphics g)
		{
			if (FullscreenChromeHidden)
			{
				return;
			}
			float num = base.ClientSize.Width;
			float num2 = base.ClientSize.Height - 108;
			float num3 = ((num < 360f) ? 14 : (SignatureWideChrome ? 24 : 18));
			signatureSeekPreviewBounds = RectangleF.Empty;
			signatureSeekPreviewLyric = "";
			using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(0f, num2, num, 108f), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(80, 0, 0, 0), 90f))
			{
				g.FillRectangle(brush, 0f, num2, num, 108f);
			}
			int num4 = AudioDuration();
			int num5 = (seekDragging ? seekPreview : AudioPosition());
			float num6 = ((num4 > 0) ? Math.Max(0f, Math.Min(1f, (float)num5 / (float)num4)) : 0f);
			studioSeek = new RectangleF(num3 + 2f, num2 + 4f, Math.Max(1f, num - num3 * 2f - 4f), 25f);
			if (RootView.practiceEnabled && num4 > 0 && RequiemTools.ValidRange(RootView.practiceStart, RootView.practiceEnd, num4))
			{
				using SolidBrush brush2 = new SolidBrush(Color.FromArgb(28, Color.White));
				g.FillRectangle(brush2, studioSeek.Left + studioSeek.Width * (float)RootView.practiceStart / (float)num4, num2 + 7f, studioSeek.Width * (float)(RootView.practiceEnd - RootView.practiceStart) / (float)num4, 20f);
			}
			using (Pen pen = new Pen(Color.FromArgb(60, Color.White), 3f))
			{
				using Pen pen2 = new Pen(SignatureInk, 3f);
				LineCap lineCap = (pen2.EndCap = LineCap.Round);
				LineCap lineCap3 = (pen2.StartCap = lineCap);
				LineCap startCap = (pen.EndCap = lineCap3);
				pen.StartCap = startCap;
				g.DrawLine(pen, studioSeek.Left, num2 + 17f, studioSeek.Right, num2 + 17f);
				if (num6 > 0f)
				{
					g.DrawLine(pen2, studioSeek.Left, num2 + 17f, studioSeek.Left + studioSeek.Width * num6, num2 + 17f);
				}
			}
			if (num4 > 0 && (studioSeek.Contains(mousePosition) || seekDragging))
			{
				using SolidBrush brush3 = new SolidBrush(SignatureInk);
				g.FillEllipse(brush3, studioSeek.Left + studioSeek.Width * num6 - 4f, num2 + 13f, 8f, 8f);
			}
			if (RootView.practiceEnabled && num4 > 0 && RequiemTools.ValidRange(RootView.practiceStart, RootView.practiceEnd, num4))
			{
				using Pen pen3 = new Pen(SignatureInk, 1.5f);
				float num7 = studioSeek.Left + studioSeek.Width * (float)RootView.practiceStart / (float)num4;
				float num8 = studioSeek.Left + studioSeek.Width * (float)RootView.practiceEnd / (float)num4;
				g.DrawLine(pen3, num7, num2 + 9f, num7, num2 + 24f);
				g.DrawLine(pen3, num8, num2 + 9f, num8, num2 + 24f);
			}
			float num9 = ((num < 300f) ? 36 : 54);
			DrawHeaderText(g, StudioTools.Clock(num5), GardenFont(8.3f), SignatureMutedInk, new RectangleF(num3, num2 + 40f, num9, 23f));
			RectangleF rectangleF = new RectangleF(num - num3 - num9, num2 + 36f, num9, 32f);
			studioHits["sigClock"] = rectangleF;
			string value = ((num4 <= 0) ? "LIVE" : (signatureRemainingTime ? ("−" + StudioTools.Clock(Math.Max(0, num4 - num5))) : StudioTools.Clock(num4)));
			if (rectangleF.Contains(mousePosition))
			{
				using GraphicsPath path = RoundedRect(rectangleF, 10f);
				using SolidBrush brush4 = new SolidBrush(Color.FromArgb(24, Color.White));
				g.FillPath(brush4, path);
			}
			DrawHeaderText(g, value, GardenFont(8.3f), SignatureMutedInk, rectangleF, centered: true);
			float num10 = num / 2f;
			float num11 = ((num < 300f) ? 62 : 70);
			DrawSignatureButton(g, "previous", "", new RectangleF(num10 - num11, num2 + 33f, 34f, 34f));
			DrawSignatureButton(g, "play", "", new RectangleF(num10 - 23f, num2 + 27f, 46f, 46f), selected: true);
			DrawSignatureButton(g, "next", "", new RectangleF(num10 + num11 - 34f, num2 + 33f, 34f, 34f));
			bool available = num4 > 0 && api.Player_SetPosition != null;
			if (num >= 380f)
			{
				DrawSignatureButton(g, "sigBack10", "−10", new RectangleF(num10 - 118f, num2 + 34f, 40f, 32f), selected: false, available);
				DrawSignatureButton(g, "sigForward10", "+10", new RectangleF(num10 + 78f, num2 + 34f, 40f, 32f), selected: false, available);
			}
			bool flag = document != null && document.IsSynced && document.Lines.Count > 0;
			if (num >= 760f)
			{
				DrawSignatureButton(g, "sigReplay", "Replay line", new RectangleF(num10 - 226f, num2 + 34f, 96f, 32f), selected: false, flag);
				DrawSignatureButton(g, "sigLoop", RootView.practiceEnabled ? "Stop loop" : "Loop line", new RectangleF(num10 + 130f, num2 + 34f, 96f, 32f), RootView.practiceEnabled, flag || RootView.practiceEnabled);
			}
			string text = SignatureTimingSummary();
			if (!string.IsNullOrWhiteSpace(RootView.flashMessage))
			{
				text = RootView.flashMessage;
			}
			if (num < 440f && text.StartsWith("Add a .translation", StringComparison.Ordinal))
			{
				text = "Translation sidecar needed";
			}
			if (num < 440f && text.StartsWith("Add a .romaji", StringComparison.Ordinal))
			{
				text = "Romaji sidecar needed";
			}
			RectangleF rectangleF2 = new RectangleF(num3, num2 + 77f, num - num3 * 2f, 28f);
			if (num >= 760f && string.IsNullOrWhiteSpace(RootView.flashMessage))
			{
				rectangleF2 = new RectangleF(num10 - 125f, num2 + 77f, 250f, 28f);
				string value2 = ((document == null || string.IsNullOrWhiteSpace(document.Source)) ? "LYRICS" : AscensionTools.CleanText(document.Source, 70));
				DrawHeaderText(g, value2, GardenFont(7.8f), SignatureMutedInk, new RectangleF(num3, num2 + 82f, Math.Max(1f, rectangleF2.Left - num3 - 16f), 20f));
				DrawHeaderText(g, RootView.practiceEnabled ? "PRACTICE LOOP ON" : (IsPlaybackActive() ? "PLAYING" : "PAUSED"), GardenFont(7.8f), SignatureMutedInk, new RectangleF(rectangleF2.Right + 16f, num2 + 82f, Math.Max(1f, num - num3 - rectangleF2.Right - 16f), 20f), centered: true);
			}
			studioHits["sigTiming"] = rectangleF2;
			if (rectangleF2.Contains(mousePosition))
			{
				using GraphicsPath path2 = RoundedRect(rectangleF2, 10f);
				using SolidBrush brush5 = new SolidBrush(Color.FromArgb(18, Color.White));
				g.FillPath(brush5, path2);
			}
			DrawHeaderText(g, text, GardenFont(8.3f), SignatureMutedInk, rectangleF2, centered: true);
			if (seekDragging || studioSeek.Contains(mousePosition))
			{
				DrawSignatureSeekPreview(g);
			}
		}

		private string SignatureTimingSummary()
		{
			if (document == null || document.Lines.Count == 0)
			{
				return "Song details  ·  lyrics pending";
			}
			if (!document.IsSynced)
			{
				return "Untimed lyrics  ·  Song details";
			}
			int num = FindActiveLine(ReadPosition());
			string text = ((num >= 0 && num < document.Lines.Count && SignatureLayout.HasExactWords(document.Lines[num])) ? "Word sync" : "Line sync");
			if (lyricOffsetMs != 0)
			{
				object obj = text;
				text = string.Concat(obj, "  ·  ", (lyricOffsetMs > 0) ? "+" : "", lyricOffsetMs, " ms");
			}
			return text + "  ·  Details";
		}

		private void DrawSignatureSeekPreview(Graphics g) => DrawPhrasePreview(g, true);

		private bool HandleSignatureChromeClick(MouseEventArgs e)
		{
			if (!UseSignatureView || e.Button != MouseButtons.Left || FullscreenChromeHidden)
			{
				return false;
			}
			if (studioSeek.Contains(e.Location))
			{
				if (seekDragging)
				{
					return true;
				}
				if (skipSeekClick)
				{
					skipSeekClick = false;
					return true;
				}
				if (AudioDuration() > 0)
				{
					SeekAudio(StudioTools.SeekPosition(((float)e.X - studioSeek.Left) / studioSeek.Width, AudioDuration()));
				}
				return true;
			}
			foreach (KeyValuePair<string, RectangleF> studioHit in studioHits)
			{
				if (!studioHit.Value.Contains(e.Location))
				{
					continue;
				}
				switch (studioHit.Key)
				{
				case "sigAbout":
					RootView.OpenSignatureAbout();
					return true;
				case "sigArtwork":
					RootView.OpenImmersiveWindow();
					return true;
				case "sigFollow":
					SignatureResumeFollow();
					return true;
				case "sigFind":
					OpenLyricSearch();
					return true;
				case "sigSync":
					RootView.OpenSignatureSongTools();
					return true;
				case "sigStage":
					RootView.OpenPerformanceHub();
					return true;
				case "sigWorkshop":
					RootView.OpenLyricsWorkshop();
					return true;
				case "sigStudio":
				case "sigAppearance":
					RootView.OpenSignatureStudio();
					return true;
				case "sigShare":
					RootView.OpenSignatureShare();
					return true;
				case "sigShortcuts":
					RootView.OpenKeyboardGuide();
					return true;
				case "sigFullscreen":
					if (parentPanel != null && object.ReferenceEquals(RootView.immersiveControl, this))
					{
						FindForm()?.Close();
					}
					else
					{
						RootView.OpenImmersiveWindow();
					}
					return true;
				case "sigMini":
					RootView.ToggleMiniLyrics();
					return true;
				case "sigClock":
					signatureRemainingTime = !signatureRemainingTime;
					Invalidate();
					return true;
				case "sigTiming":
					RootView.OpenSignatureSongTools();
					return true;
				case "sigBack10":
				case "sigForward10":
					if (AudioDuration() > 0 && api.Player_SetPosition != null)
					{
						SeekRelative((studioHit.Key == "sigBack10") ? (-10000) : 10000);
						SignatureResumeFollow();
					}
					else
					{
						RootView.Flash("Ten-second seeking needs a track with a known duration.");
					}
					return true;
				case "sigTranslation":
				case "sigRomaji":
				{
					bool flag = studioHit.Key == "sigTranslation";
					if (!SignatureSubtitleAvailable(flag))
					{
						RootView.Flash(flag ? "Add a .translation.lrc or .translation.txt sidecar for this song." : "Add a .romaji.lrc or .romaji.txt sidecar for this song.");
						return true;
					}
					if (flag)
					{
						RootView.showTranslation = !RootView.showTranslation;
					}
					else
					{
						RootView.showRomaji = !RootView.showRomaji;
					}
					RootView.BroadcastOptions();
					RootView.SavePreferences();
					RootView.RefreshGardenViews();
					return true;
				}
				case "sigReplay":
					RootView.ReplayCurrentLine();
					SignatureResumeFollow();
					return true;
				case "sigLoop":
					if (RootView.practiceEnabled)
					{
						RootView.StopPractice("Practice loop off");
					}
					else
					{
						RootView.LoopSelectedLine(RootView.FindActiveLine(RootView.ReadPosition()));
					}
					SignatureResumeFollow();
					return true;
				case "play":
				case "previous":
				case "next":
					PlaybackAction(studioHit.Key);
					return true;
				}
			}
			return false;
		}

		private string SignatureChromeHoverText(Point location)
		{
			if (!UseSignatureView || FullscreenChromeHidden)
			{
				return "";
			}
			if (studioSeek.Contains(location))
			{
				return "Seek through this song · drag to preview lyrics";
			}
			foreach (KeyValuePair<string, RectangleF> studioHit in studioHits)
			{
				if (studioHit.Value.Contains(location))
				{
					switch (studioHit.Key)
					{
					case "sigAbout":
						return "Shadow Garden Pulse Edition · made by Wade Stuurman";
					case "sigArtwork":
						return "Open this song in fullscreen lyrics";
					case "sigFollow":
						return SignatureIsBrowsing ? "Resume following the song" : "Lyrics follow playback · scroll to browse";
					case "sigFind":
						return "Find a lyric and rehearse it (Ctrl+F)";
					case "sigSync":
						return "Fix early or late lyrics and tap a line to match the singer";
					case "sigStage":
						return "Stage · prepare this song, your microphone and a practice session";
					case "sigWorkshop":
						return "Lyrics Workshop · check timing, import lyrics and fix this song";
					case "sigStudio":
						return "Your studio · appearance, singing and all tools (Ctrl+,)";
					case "sigAppearance":
						return "Change the lyric view and reading preferences";
					case "sigShare":
						return "Create a lyric card and save it as an image on this computer";
					case "sigShortcuts":
						return "Keyboard shortcuts for lyrics, playback and practice";
					case "sigFullscreen":
						return "Open or close fullscreen lyrics";
					case "sigMini":
						return "Open or close floating lyrics";
					case "sigClock":
						return signatureRemainingTime ? "Showing time remaining · click for total duration" : "Showing total duration · click for time remaining";
					case "sigTiming":
						return "Song details and timing adjustments (Ctrl+Shift+I)" + ((document == null || string.IsNullOrWhiteSpace(document.Source)) ? "" : (" · " + document.Source));
					case "sigBack10":
						return "Back ten seconds";
					case "sigForward10":
						return "Forward ten seconds";
					case "sigTranslation":
						return SignatureSubtitleAvailable(translation: true) ? "Show or hide this song's translation" : "No translation sidecar for this song · add .translation.lrc or .translation.txt";
					case "sigRomaji":
						return SignatureSubtitleAvailable(translation: false) ? "Show or hide this song's romaji" : "No romaji sidecar for this song · add .romaji.lrc or .romaji.txt";
					case "sigReplay":
						return "Replay this line with a two-second lead-in (Ctrl+Enter)";
					case "sigLoop":
						return "Loop or stop repeating the current line (Ctrl+Shift+L)";
					case "play":
						return "Play / pause (Space)";
					case "previous":
						return "Previous track";
					case "next":
						return "Next track";
					}
				}
			}
			return "";
		}

		private void CloseSignatureWindows()
		{
			ReleaseSignatureSizeChanges();
			ClosePerformanceHub();
			CloseLyricsWorkshop();
			CloseSignatureSongTools();
			Form[] array = new Form[3] { signatureStudioWindow, signatureShareWindow, signatureAboutWindow };
			foreach (Form form in array)
			{
				if (form != null && !form.IsDisposed)
				{
					form.Close();
				}
			}
			signatureStudioWindow = (signatureShareWindow = (signatureAboutWindow = null));
		}

		private Form SignatureWindow(string caption, Size size)
		{
			Form form = RequiemWindow(caption, size);
			form.Text = "Shadow Garden · " + caption + " · Wade Stuurman";
			form.BackColor = Color.FromArgb(18, 19, 26);
			form.ForeColor = Color.FromArgb(245, 245, 249);
			form.Padding = new Padding(24);
			return form;
		}

		private Panel SignatureHeading(Form window, string caption, string detail)
		{
			SignaturePaintPanel heading = new SignaturePaintPanel
			{
				Dock = DockStyle.Top,
				Height = 106,
				AccessibleName = caption
			};
			heading.Paint += delegate(object sender, PaintEventArgs e)
			{
				SignatureCards.Mark(e.Graphics, new RectangleF(1f, 7f, 47f, 47f), Color.FromArgb(186, 173, 255));
				DrawStudioText(e.Graphics, "SHADOW GARDEN", GardenFont(8.5f, bold: true), Color.FromArgb(186, 173, 255), new RectangleF(61f, 5f, heading.Width - 61, 20f));
				DrawStudioText(e.Graphics, caption, GardenFont(20f, bold: true), Color.White, new RectangleF(60f, 24f, heading.Width - 60, 44f));
				DrawStudioText(e.Graphics, detail, GardenFont(9f), Color.FromArgb(170, 172, 189), new RectangleF(0f, 76f, heading.Width, 28f));
			};
			window.Controls.Add(heading);
			return heading;
		}

		private Button SignatureButton(string label, Action click)
		{
			Button button = RequiemButton(label, click);
			button.BackColor = Color.FromArgb(43, 40, 61);
			button.ForeColor = Color.White;
			button.FlatAppearance.BorderColor = Color.FromArgb(73, 67, 99);
			button.Margin = new Padding(0, 4, 9, 4);
			button.Padding = new Padding(12, 4, 12, 4);
			return button;
		}

		private FlowLayoutPanel SignatureActions(Form window)
		{
			FlowLayoutPanel actions = new FlowLayoutPanel
			{
				Dock = DockStyle.Bottom,
				Height = 108,
				WrapContents = true,
				AutoScroll = false
			};
			actions.SizeChanged += delegate
			{
				int num = Math.Max(48, actions.GetPreferredSize(new Size(Math.Max(260, actions.ClientSize.Width), 0)).Height + 8);
				if (actions.Height != num)
				{
					actions.Height = num;
				}
			};
			actions.ControlAdded += delegate
			{
				int num = Math.Max(48, actions.GetPreferredSize(new Size(Math.Max(260, actions.ClientSize.Width), 0)).Height + 8);
				if (actions.Height != num)
				{
					actions.Height = num;
				}
			};
			window.Controls.Add(actions);
			return actions;
		}

		private void OpenSignatureStudio()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenSignatureStudio();
			}
			else
			{
				if (controlStopped || base.IsDisposed || base.Disposing)
				{
					return;
				}
				if (signatureStudioWindow == null || signatureStudioWindow.IsDisposed)
				{
					Form window = SignatureWindow("Your lyrics, your way", new Size(700, 790));
					signatureStudioWindow = window;
					window.MinimumSize = new Size(560, 510);
					FlowLayoutPanel page = new FlowLayoutPanel
					{
						Dock = DockStyle.Fill,
						AutoScroll = true,
						FlowDirection = FlowDirection.TopDown,
						WrapContents = false
					};
					window.Controls.Add(page);
					FlowLayoutPanel flowLayoutPanel = SignatureActions(window);
					SignatureHeading(window, "Your lyrics, your way", "Encore Flow edition 26  ·  Made by Wade Stuurman");
					bool syncingOptions = false;
					Func<string, string, CheckBox> func = delegate(string text, string detail)
					{
						Panel panel3 = new Panel
						{
							Width = 620,
							Height = 76,
							Margin = new Padding(0, 0, 0, 7),
							BackColor = Color.FromArgb(27, 28, 39)
						};
						CheckBox checkBox = new CheckBox
						{
							Text = text,
							Left = 14,
							Top = 11,
							Width = 586,
							Height = 29,
							Font = GardenFont(10f, bold: true),
							ForeColor = Color.White,
							AccessibleName = text,
							Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
						};
						Label value2 = new Label
						{
							Text = detail,
							Left = 35,
							Top = 42,
							Width = 560,
							Height = 27,
							ForeColor = Color.FromArgb(172, 174, 190),
							AccessibleName = text + " description",
							AutoEllipsis = true,
							Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
						};
						panel3.Controls.Add(checkBox);
						panel3.Controls.Add(value2);
						page.Controls.Add(panel3);
						return checkBox;
					};
					CheckBox animated = null;
					CheckBox style = func("Signature lyrics view", "Vocal-timed focus, icy word accents, and a flowing album-colour canvas.");
					style.Text = "Pulse lyrics view";
					style.Checked = signatureStyle;
					style.CheckedChanged += delegate
					{
						if (!syncingOptions)
						{
							signatureStyle = style.Checked;
							if (signatureStyle)
							{
								animatedWordFlow = false;
								syncingOptions = true;
								try
								{
									if (animated != null)
									{
										animated.Checked = false;
									}
								}
								finally
								{
									syncingOptions = false;
								}
							}
							SignatureOptionsChanged();
						}
					};
					animated = func("Animated word flow", "Classic moving words and sweeps. Word timing is estimated when the source only has line timestamps.");
					animated.Checked = animatedWordFlow;
					CheckBox interludes = func("Interlude cards", "A calm next-line preview and countdown during intros and confirmed vocal breaks.");
					interludes.Checked = flowInterludes;
					interludes.CheckedChanged += delegate
					{
						if (!syncingOptions)
						{
							flowInterludes = interludes.Checked;
							SignatureOptionsChanged();
						}
					};
					CheckBox underline = func("Word underline", "Show a thin progress line beneath the word being sung.");
					underline.Checked = wordUnderline;
					underline.CheckedChanged += delegate
					{
						if (!syncingOptions)
						{
							wordUnderline = underline.Checked;
							SignatureOptionsChanged();
						}
					};
					CheckBox colour = func("Colours from the album artwork", "Give each song its own atmosphere. Missing artwork uses the garden violet.");
					colour.Checked = signatureAlbumColor;
					colour.CheckedChanged += delegate
					{
						if (!syncingOptions)
						{
							signatureAlbumColor = colour.Checked;
							SignatureOptionsChanged();
						}
					};
					Panel panel = new Panel();
					panel.Width = 620;
					panel.Height = 94;
					panel.Margin = new Padding(0, 0, 0, 7);
					panel.BackColor = Color.FromArgb(27, 28, 39);
					Panel panel2 = panel;
					Label sizeLabel = new Label
					{
						Text = "Lyric size",
						Left = 14,
						Top = 12,
						Width = 570,
						Height = 24,
						Font = GardenFont(10f, bold: true),
						ForeColor = Color.White,
						AccessibleName = "Lyric size value",
						Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
					};
					TrackBar size = new TrackBar
					{
						Minimum = 80,
						Maximum = 150,
						TickFrequency = 10,
						SmallChange = 5,
						LargeChange = 10,
						Value = Math.Max(80, Math.Min(150, (int)Math.Round(signatureLineScale * 100f))),
						Left = 9,
						Top = 41,
						Width = 594,
						Height = 42,
						AccessibleName = "Signature lyric size",
						Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
					};
					sizeLabel.Text = "Lyric size  ·  " + size.Value + "%";
					size.ValueChanged += delegate
					{
						sizeLabel.Text = "Lyric size  ·  " + size.Value + "%";
						if (!syncingOptions)
						{
							QueueSignatureLineScale((float)size.Value / 100f);
						}
					};
					panel2.Controls.Add(sizeLabel);
					panel2.Controls.Add(size);
					page.Controls.Add(panel2);
					CheckBox motion = func("Reduced motion", "Keep the current line in place without animated travel.");
					motion.Checked = reduceMotion;
					motion.CheckedChanged += delegate
					{
						if (!syncingOptions)
						{
							reduceMotion = motion.Checked;
							SignatureOptionsChanged();
						}
					};
					animated.CheckedChanged += delegate
					{
						if (!syncingOptions)
						{
							animatedWordFlow = animated.Checked;
							if (animatedWordFlow)
							{
								signatureStyle = false;
								lyricsFlow = (sovereignDisplay = (studioChrome = true));
								reduceMotion = false;
								syncingOptions = true;
								try
								{
									style.Checked = false;
									motion.Checked = false;
								}
								finally
								{
									syncingOptions = false;
								}
							}
							SignatureOptionsChanged();
						}
					};
					bool flag = SignatureSubtitleAvailable(translation: false);
					bool flag2 = SignatureSubtitleAvailable(translation: true);
					CheckBox roman = func("Romaji subtitles", flag ? "Sidecar loaded for this song. Display aligned romanized text when available." : "No romaji sidecar is loaded. Add a matching .romaji.lrc or .romaji.txt file.");
					roman.Checked = showRomaji;
					roman.CheckedChanged += delegate
					{
						if (!syncingOptions)
						{
							showRomaji = roman.Checked;
							SignatureOptionsChanged();
						}
					};
					CheckBox translated = func("Translated subtitles", flag2 ? "Sidecar loaded for this song. Display aligned translated text when available." : "No translation sidecar is loaded. Add a matching .translation.lrc or .translation.txt file.");
					translated.Checked = showTranslation;
					translated.CheckedChanged += delegate
					{
						if (!syncingOptions)
						{
							showTranslation = translated.Checked;
							SignatureOptionsChanged();
						}
					};
					Label label = new Label();
					label.Width = 620;
					label.Height = 67;
					label.ForeColor = Color.FromArgb(172, 174, 190);
					label.Margin = new Padding(0, 12, 0, 9);
					label.Text = "Click a timed line to jump to it. Scroll to browse, then use Back to current.\nExact word highlighting uses real word timestamps from the source.\nAnimated word flow estimates word timing from line timestamps.\nTranslations and romaji come from your files; they are never guessed.";
					Label value = label;
					page.Controls.Add(value);
					flowLayoutPanel.Controls.Add(SignatureButton("Stage setup", OpenPerformanceHub));
					flowLayoutPanel.Controls.Add(SignatureButton("Lyrics Workshop", OpenLyricsWorkshop));
					flowLayoutPanel.Controls.Add(SignatureButton("Find a lyric", OpenLyricSearch));
					flowLayoutPanel.Controls.Add(SignatureButton("Fullscreen", OpenImmersiveWindow));
					flowLayoutPanel.Controls.Add(SignatureButton("Mini lyrics", ToggleMiniLyrics));
					flowLayoutPanel.Controls.Add(SignatureButton("Create lyric card", OpenSignatureShare));
					flowLayoutPanel.Controls.Add(SignatureButton("Timing & lyrics", OpenSignatureSongTools));
					flowLayoutPanel.Controls.Add(SignatureButton("All studio tools", ShowSettingsHub));
					flowLayoutPanel.Controls.Add(SignatureButton("About", OpenSignatureAbout));
					window.Resize += delegate
					{
						foreach (Control control2 in page.Controls)
						{
							control2.Width = Math.Max(260, page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 3);
						}
					};
					window.FormClosed += delegate
					{
						FlushSignatureSizeChanges();
						if (signatureStudioWindow == window)
						{
							signatureStudioWindow = null;
						}
					};
					System.Windows.Forms.Timer availabilityTimer = new System.Windows.Forms.Timer
					{
						Interval = 750
					};
					availabilityTimer.Tick += delegate
					{
						if (window.IsDisposed)
						{
							return;
						}
						bool flag3 = SignatureSubtitleAvailable(translation: false);
						bool flag4 = SignatureSubtitleAvailable(translation: true);
						roman.Parent.Controls.OfType<Label>().First().Text = (flag3 ? "Sidecar loaded for this song. Display aligned romanized text when available." : "No romaji sidecar is loaded. Add a matching .romaji.lrc or .romaji.txt file.");
						translated.Parent.Controls.OfType<Label>().First().Text = (flag4 ? "Sidecar loaded for this song. Display aligned translated text when available." : "No translation sidecar is loaded. Add a matching .translation.lrc or .translation.txt file.");
						syncingOptions = true;
						try
						{
							style.Checked = signatureStyle;
							animated.Checked = animatedWordFlow;
							colour.Checked = signatureAlbumColor;
							motion.Checked = reduceMotion;
							roman.Checked = showRomaji;
							translated.Checked = showTranslation;
							underline.Checked = wordUnderline;
							interludes.Checked = flowInterludes;
							size.Value = Math.Max(80, Math.Min(150, (int)Math.Round(signatureLineScale * 100f)));
						}
						finally
						{
							syncingOptions = false;
						}
					};
					window.FormClosed += delegate
					{
						availabilityTimer.Stop();
						availabilityTimer.Dispose();
					};
					window.Show(FindForm());
					availabilityTimer.Start();
					{
						foreach (Control control3 in page.Controls)
						{
							control3.Width = Math.Max(260, page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 3);
						}
						return;
					}
				}
				signatureStudioWindow.Activate();
			}
		}

		private void OpenSignatureShare()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenSignatureShare();
			}
			else
			{
				if (controlStopped || base.IsDisposed || base.Disposing)
				{
					return;
				}
				if (signatureShareWindow != null && !signatureShareWindow.IsDisposed)
				{
					signatureShareWindow.Activate();
					return;
				}
				if (document == null || document.Lines.Count == 0)
				{
					Flash("Load lyrics before creating a card.");
					return;
				}
				string snapshotTitle = title;
				string snapshotArtist = artist;
				int value = FindActiveLine(ReadPosition());
				int[] array = (from index in Enumerable.Range(0, document.Lines.Count)
					where !string.IsNullOrWhiteSpace(document.Lines[index].Text) && !LyricTimeline.IsSectionHeading(document.Lines[index].Text)
					select index).ToArray();
				string[] source = array.Select((int index) => document.Lines[index].Text).ToArray();
				if (source.Length == 0)
				{
					Flash("Choose lyrics with sung lines before creating a card.");
					return;
				}
				Image cover = ((albumArtwork == null) ? null : new Bitmap(albumArtwork));
				Color surface = SignatureSurfaceColor;
				Form window = SignatureWindow("Create a lyric card", new Size(1050, 790));
				signatureShareWindow = window;
				window.MinimumSize = new Size(680, 600);
				TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
				tableLayoutPanel.Dock = DockStyle.Fill;
				tableLayoutPanel.ColumnCount = 2;
				tableLayoutPanel.RowCount = 1;
				TableLayoutPanel tableLayoutPanel2 = tableLayoutPanel;
				tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 49f));
				tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 51f));
				Panel panel = new Panel();
				panel.Dock = DockStyle.Fill;
				panel.Padding = new Padding(0, 0, 18, 0);
				Panel panel2 = panel;
				Panel panel3 = new Panel();
				panel3.Dock = DockStyle.Fill;
				panel3.Padding = new Padding(8, 0, 0, 0);
				panel3.BackColor = Color.FromArgb(13, 14, 21);
				Panel panel4 = panel3;
				Label label = new Label();
				label.Dock = DockStyle.Top;
				label.Height = 36;
				label.Text = "Choose lyrics  ·  " + source.Length + " available lines";
				label.Font = GardenFont(11f, bold: true);
				label.ForeColor = Color.White;
				Label value2 = label;
				CheckedListBox list = new CheckedListBox
				{
					Dock = DockStyle.Fill,
					BorderStyle = BorderStyle.None,
					BackColor = Color.FromArgb(27, 28, 39),
					ForeColor = Color.White,
					CheckOnClick = true,
					IntegralHeight = false,
					Font = GardenFont(10.5f),
					AccessibleName = "Lyric card lines",
					HorizontalScrollbar = true
				};
				list.Items.AddRange(source);
				TableLayoutPanel tableLayoutPanel3 = new TableLayoutPanel();
				tableLayoutPanel3.Dock = DockStyle.Bottom;
				tableLayoutPanel3.Height = 108;
				tableLayoutPanel3.ColumnCount = 1;
				tableLayoutPanel3.RowCount = 4;
				tableLayoutPanel3.Padding = new Padding(0, 8, 0, 0);
				TableLayoutPanel tableLayoutPanel4 = tableLayoutPanel3;
				tableLayoutPanel4.RowStyles.Add(new RowStyle(SizeType.Absolute, 22f));
				tableLayoutPanel4.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
				tableLayoutPanel4.RowStyles.Add(new RowStyle(SizeType.Absolute, 22f));
				tableLayoutPanel4.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
				Label label2 = new Label();
				label2.Dock = DockStyle.Fill;
				label2.Text = "Card design";
				label2.ForeColor = Color.FromArgb(172, 174, 190);
				label2.Margin = Padding.Empty;
				Label control = label2;
				ComboBox template = new ComboBox
				{
					Dock = DockStyle.Fill,
					DropDownStyle = ComboBoxStyle.DropDownList,
					BackColor = Color.FromArgb(43, 40, 61),
					ForeColor = Color.White,
					AccessibleName = "Lyric card template",
					Margin = Padding.Empty
				};
				template.Items.AddRange(new object[2] { "Midnight", "Paper" });
				if (cover != null)
				{
					template.Items.Add("Cover wash");
				}
				template.SelectedIndex = 0;
				ComboBox format = new ComboBox
				{
					Dock = DockStyle.Fill,
					DropDownStyle = ComboBoxStyle.DropDownList,
					BackColor = Color.FromArgb(43, 40, 61),
					ForeColor = Color.White,
					Margin = Padding.Empty,
					AccessibleName = "Lyric card format"
				};
				format.Items.AddRange(new object[3] { "Square · 1080 × 1080", "Portrait · 1080 × 1350", "Landscape · 1600 × 900" });
				format.SelectedIndex = 0;
				Label label3 = new Label();
				label3.Dock = DockStyle.Fill;
				label3.Text = "Export size";
				label3.ForeColor = Color.FromArgb(172, 174, 190);
				label3.Margin = Padding.Empty;
				Label control2 = label3;
				tableLayoutPanel4.Controls.Add(control, 0, 0);
				tableLayoutPanel4.Controls.Add(template, 0, 1);
				tableLayoutPanel4.Controls.Add(control2, 0, 2);
				tableLayoutPanel4.Controls.Add(format, 0, 3);
				Label status = new Label
				{
					Dock = DockStyle.Bottom,
					Height = 76,
					ForeColor = Color.FromArgb(196, 186, 255),
					AccessibleName = "Lyric card status",
					Padding = new Padding(0, 12, 0, 0)
				};
				panel2.Controls.Add(list);
				panel2.Controls.Add(value2);
				panel2.Controls.Add(tableLayoutPanel4);
				panel2.Controls.Add(status);
				PictureBox preview = new PictureBox
				{
					Dock = DockStyle.Fill,
					SizeMode = PictureBoxSizeMode.Zoom,
					AccessibleName = "Lyric card preview"
				};
				panel4.Controls.Add(preview);
				tableLayoutPanel2.Controls.Add(panel2, 0, 0);
				tableLayoutPanel2.Controls.Add(panel4, 1, 0);
				window.Controls.Add(tableLayoutPanel2);
				FlowLayoutPanel flowLayoutPanel = SignatureActions(window);
				SignatureHeading(window, "Create a lyric card", "A snapshot of " + (string.IsNullOrWhiteSpace(snapshotTitle) ? "this song" : snapshotTitle) + "  ·  Select, preview, save.");
				Button save = SignatureButton("Save PNG", delegate
				{
				});
				Button copy = SignatureButton("Copy image", delegate
				{
				});
				flowLayoutPanel.Controls.Add(save);
				flowLayoutPanel.Controls.Add(copy);
				flowLayoutPanel.Controls.Add(SignatureButton("Clear selection", delegate
				{
					for (int i = 0; i < list.Items.Count; i++)
					{
						list.SetItemChecked(i, value: false);
					}
				}));
				flowLayoutPanel.Controls.Add(SignatureButton("Use current song", delegate
				{
					window.Close();
					OpenSignatureShare();
				}));
				flowLayoutPanel.Controls.Add(SignatureButton("Close", window.Close));
				Action update = delegate
				{
					if (!window.IsDisposed && !window.Disposing)
					{
						string[] array2 = list.CheckedItems.Cast<string>().ToArray();
						string text = SignatureCards.Validate(array2);
						Bitmap bitmap = null;
						float typeSize = 0f;
						if (text.Length == 0)
						{
							try
							{
								bitmap = SignatureCards.Render(array2, snapshotTitle, snapshotArtist, cover, surface, (SignatureCardStyle)template.SelectedIndex, (SignatureCardFormat)format.SelectedIndex, out typeSize);
							}
							catch (ArgumentException ex)
							{
								text = ex.Message.Split('\r', '\n')[0];
							}
						}
						Image image = preview.Image;
						preview.Image = bitmap;
						image?.Dispose();
						Button button = save;
						bool enabled = (copy.Enabled = bitmap != null);
						button.Enabled = enabled;
						status.Text = ((text.Length == 0) ? (array2.Length + " / 4 lines  ·  " + array2.Sum((string line) => line.Length) + " / 1,000 characters\n" + bitmap.Width + " × " + bitmap.Height + "  ·  " + typeSize.ToString("0", CultureInfo.InvariantCulture) + " px type\n" + ((cover == null) ? "Cover wash needs artwork. Use current song to refresh." : "Snapshot kept. Use current song to refresh.")) : text);
					}
				};
				bool previewQueued = false;
				Action queueUpdate = delegate
				{
					if (!previewQueued && window.IsHandleCreated && !window.IsDisposed && !window.Disposing)
					{
						previewQueued = true;
						window.BeginInvoke((Action)delegate
						{
							previewQueued = false;
							update();
						});
					}
				};
				list.ItemCheck += delegate(object sender, ItemCheckEventArgs e)
				{
					if (e.NewValue == CheckState.Checked)
					{
						List<string> list2 = list.CheckedItems.Cast<string>().ToList();
						list2.Add(source[e.Index]);
						string text = SignatureCards.Validate(list2);
						if (text.Length > 0)
						{
							e.NewValue = CheckState.Unchecked;
							status.Text = text;
							return;
						}
					}
					queueUpdate();
				};
				format.SelectedIndexChanged += delegate
				{
					update();
				};
				template.SelectedIndexChanged += delegate
				{
					update();
				};
				save.Click += delegate
				{
					if (preview.Image == null)
					{
						return;
					}
					using SaveFileDialog saveFileDialog = new SaveFileDialog
					{
						Title = "Save your Shadow Garden lyric card",
						Filter = "PNG image (*.png)|*.png",
						DefaultExt = "png",
						AddExtension = true,
						FileName = "Shadow_Garden_Lyric_Card.png",
						OverwritePrompt = true
					};
					if (saveFileDialog.ShowDialog(window) == DialogResult.OK)
					{
						try
						{
							preview.Image.Save(saveFileDialog.FileName, ImageFormat.Png);
							status.Text = "Saved your lyric card as a PNG image.";
							return;
						}
						catch (Exception ex)
						{
							status.Text = "Could not save the card: " + ex.Message;
							return;
						}
					}
				};
				copy.Click += delegate
				{
					if (preview.Image == null)
					{
						return;
					}
					try
					{
						Clipboard.SetImage(preview.Image);
						status.Text = "Image copied. Paste it into an app of your choice.";
					}
					catch (Exception ex)
					{
						status.Text = "Could not copy the image: " + ex.Message;
					}
				};
				window.FormClosed += delegate
				{
					if (signatureShareWindow == window)
					{
						signatureShareWindow = null;
					}
					Image image = preview.Image;
					preview.Image = null;
					image?.Dispose();
					if (cover != null)
					{
						cover.Dispose();
					}
				};
				window.Show(FindForm());
				int num = Array.IndexOf(array, value);
				if (num < 0)
				{
					num = 0;
				}
				if (source[num].Length > 1000)
				{
					num = Array.FindIndex(source, (string line) => line.Length <= 1000);
				}
				if (num >= 0)
				{
					list.SetItemChecked(num, value: true);
				}
				else
				{
					update();
				}
			}
		}

		private void OpenSignatureAbout()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenSignatureAbout();
			}
			else
			{
				if (controlStopped || base.IsDisposed || base.Disposing)
				{
					return;
				}
				if (signatureAboutWindow != null && !signatureAboutWindow.IsDisposed)
				{
					signatureAboutWindow.Activate();
					return;
				}
				Form window = SignatureWindow("Made for the music", new Size(670, 560));
				signatureAboutWindow = window;
				window.MinimumSize = new Size(480, 400);
				FlowLayoutPanel bodyPanel = new FlowLayoutPanel
				{
					Dock = DockStyle.Fill,
					AutoScroll = true,
					WrapContents = false,
					FlowDirection = FlowDirection.TopDown
				};
				Label body = new Label
				{
					AutoSize = true,
					MaximumSize = new Size(600, 0),
					Padding = new Padding(0, 14, 0, 18),
					ForeColor = Color.FromArgb(193, 194, 208),
					Text = "SHADOW GARDEN  /  999 FOREVER EDITION 35\nVersion 35.0.0.0\n\nMade by Wade Stuurman\n\nA lyric and karaoke studio for MusicBee. Big, readable lyrics.\nA colour palette shaped by your music. A space to rehearse.\n\nCtrl+Alt+U opens Theme studio. Ctrl+Alt+9 opens 999 Vault. Ctrl+Alt+E starts Eternity. Ctrl+Alt+I opens Control Center. Ctrl+Alt+J starts Live Concert.\nCtrl+Alt+W opens the widget. Ctrl+Alt+F saves a lyric.\nCtrl+Alt+C jumps to the chorus. Ctrl+Alt+V opens synced video.\nCtrl+F finds phrases across two lines.\nAnimated word flow restores classic moving words; timing is estimated for line-timed lyrics.\nKeep a favourite moment as a Midnight, Paper or Cover wash card.\n\nLyric timing and subtitles depend on the source you load.\nAlbum artwork and lyrics remain the property of their owners.\n\nAn independent project. No affiliation with Spotify or MusicBee.",
					AccessibleName = "About Shadow Garden",
					Font = GardenFont(11f)
				};
				FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
				flowLayoutPanel.Dock = DockStyle.Bottom;
				flowLayoutPanel.Height = 48;
				FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
				flowLayoutPanel2.Controls.Add(SignatureButton("Your lyrics, your way", OpenSignatureStudio));
				flowLayoutPanel2.Controls.Add(SignatureButton("Close", window.Close));
				bodyPanel.Controls.Add(body);
				window.Controls.Add(bodyPanel);
				window.Controls.Add(flowLayoutPanel2);
				window.Resize += delegate
				{
					body.MaximumSize = new Size(Math.Max(220, bodyPanel.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 8), 0);
				};
				SignatureHeading(window, "Made for the music", "Wade Stuurman  ·  Shadow Garden");
				window.FormClosed += delegate
				{
					if (signatureAboutWindow == window)
					{
						signatureAboutWindow = null;
					}
				};
				window.Show(FindForm());
			}
		}

		private void BeginPulseVocalMotion(float distance)
		{
			pulseFlowMotion.Start(distance, reduceMotion);
			flowTravel = pulseFlowMotion.Offset;
		}

		private void TickPulseVocalMotion(int delta)
		{
			if (flowTravel == 0f && pulseFlowMotion.IsMoving)
			{
				pulseFlowMotion.Start(0f, reducedMotion: true);
			}
			flowTravel = pulseFlowMotion.Advance(delta, reduceMotion);
		}

		private void DrawPulseLineAccent(Graphics g, LyricLine line, long position, RectangleF area, float size)
		{
			if (!UseSovereign || !LyricTimeline.IsSinging(line, position) || area.Width <= 0f || area.Height <= 0f)
			{
				return;
			}
			Color baseColor = Color.FromArgb(173, 158, 255);
			RectangleF rect = new RectangleF(area.X - 5f, area.Y - 2f, area.Width + 10f, area.Height + 4f);
			using (GraphicsPath path = RoundedRect(rect, 14f))
			{
				using LinearGradientBrush brush = new LinearGradientBrush(rect, Color.FromArgb(highContrast ? 21 : 14, baseColor), Color.FromArgb(0, baseColor), LinearGradientMode.Horizontal);
				g.FillPath(brush, path);
			}
			float num = Math.Min(34f, Math.Max(14f, size * 0.8f));
			float num2 = area.X - 12f;
			float num3 = area.Y + (area.Height - num) * 0.5f;
			using Pen pen = new Pen(Color.FromArgb(30, baseColor), 7f);
			using Pen pen2 = new Pen(Color.FromArgb(229, 221, 255), 2.5f);
			LineCap lineCap = (pen2.EndCap = LineCap.Round);
			LineCap lineCap3 = (pen2.StartCap = lineCap);
			LineCap startCap = (pen.EndCap = lineCap3);
			pen.StartCap = startCap;
			g.DrawLine(pen, num2, num3, num2, num3 + num);
			g.DrawLine(pen2, num2, num3, num2, num3 + num);
		}

		private bool UseAnimatedWordFlow(LyricLine line)
		{
			if ((!RootView.animatedWordFlow && !RootView.AlignmentHighlightsActive) || document == null || !document.IsSynced || line == null || line.StartMs < 0 || line.EndMs <= line.StartMs || string.IsNullOrWhiteSpace(line.Text) || LyricTimeline.IsSectionHeading(line.Text) || line.Words == null || line.Words.Count == 0)
			{
				return false;
			}
			int num = 0;
			long num2 = line.StartMs;
			foreach (LyricWord word in line.Words)
			{
				if (word == null || !word.Estimated || string.IsNullOrWhiteSpace(word.Text) || word.StartMs < num2 || word.StartMs < line.StartMs || word.EndMs <= word.StartMs || word.EndMs > line.EndMs)
				{
					return false;
				}
				string text = word.Text.Trim();
				int num3 = line.Text.IndexOf(text, num, StringComparison.Ordinal);
				if (num3 < 0 || !string.IsNullOrWhiteSpace(line.Text.Substring(num, num3 - num)))
				{
					return false;
				}
				num = num3 + text.Length;
				num2 = word.EndMs;
			}
			return string.IsNullOrWhiteSpace(line.Text.Substring(num));
		}

		private bool TickFlowChoreography(int delta)
		{
			return flowChoreography.Advance(delta, reduceMotion);
		}

		private void ResetFlowChoreography()
		{
			ResetFlowBrowse();
            vinylLine=null; vinylRuns=null; vinylFont=null;
			flowChoreography.Reset();
			foreach (FlowBlock value in flowBlocks.Values)
			{
				value.Dispose();
			}
			flowBlocks.Clear();
			flowSceneDocument = null;
			flowSceneKey = "";
			flowSceneActive = -1;
			flowLastPosition = long.MinValue;
		}

		private static bool FlowWordsCoverText(LyricLine line)
		{
			if (line.Words == null || line.Words.Count == 0)
			{
				return false;
			}
			int num = 0;
			foreach (LyricWord word in line.Words)
			{
				if (word == null || string.IsNullOrWhiteSpace(word.Text))
				{
					return false;
				}
				string text = word.Text.Trim();
				int num2 = line.Text.IndexOf(text, num, StringComparison.Ordinal);
				if (num2 < 0 || !string.IsNullOrWhiteSpace(line.Text.Substring(num, num2 - num)))
				{
					return false;
				}
				num = num2 + text.Length;
			}
			return string.IsNullOrWhiteSpace(line.Text.Substring(num));
		}

		private FlowBlock GetFlowBlock(Graphics g, int index, float width)
		{
			if (flowBlocks.TryGetValue(index, out var value))
			{
				return value;
			}
			LyricLine lyricLine = document.Lines[index];
			float num = FitActiveFlowFont(g, lyricLine, FlowFontSize(active: true), width);
            if (IsBackingPart(index)) num *= .78f;
			if (LyricTimeline.IsSectionHeading(lyricLine.Text))
			{
				num *= 0.56f;
			}
			FlowBlock block = new FlowBlock
			{
				Font = ReadingFont(num, active: true)
			};
			List<LyricWord> list = new List<LyricWord>();
			if (FlowWordsCoverText(lyricLine))
			{
				list.AddRange(lyricLine.Words);
			}
			else
			{
				foreach (Match item in Regex.Matches(lyricLine.Text ?? "", "\\r\\n|\\r|\\n|\\S+[^\\S\\r\\n]*"))
				{
					list.Add(new LyricWord
					{
						Text = item.Value,
						StartMs = lyricLine.StartMs,
						EndMs = lyricLine.EndMs,
						Estimated = true
					});
				}
			}
			float top = 5f;
			StringFormat sf = TypographicFormat();
			try
			{
				List<LyricWord> paragraph = new List<LyricWord>();
				Action action = delegate
				{
					List<WordLayout> list2 = LayoutWords(g, paragraph, block.Font, sf, width, 0f, top);
					if (!alignCenter)
					{
						float num4 = float.NaN;
						float num5 = 0f;
						foreach (WordLayout item2 in list2)
						{
							if (float.IsNaN(num4) || Math.Abs(item2.Bounds.Y - num4) > 1f)
							{
								num4 = item2.Bounds.Y;
								num5 = 0f - item2.Bounds.X;
							}
							RectangleF bounds = item2.Bounds;
							bounds.X += num5;
							item2.Bounds = bounds;
						}
					}
					PlaceDirectorPart(index,list2,width);
                    block.Runs.AddRange(list2);
					top = ((list2.Count > 0) ? (list2.Max((WordLayout run) => run.Bounds.Bottom) + 4f) : (top + (float)block.Font.Height + 9f));
					paragraph.Clear();
				};
				foreach (LyricWord item3 in list)
				{
					string text = (item3.Text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
					string[] array = text.Split('\n');
					int num2 = array.Count((string part) => !string.IsNullOrWhiteSpace(part));
					if (num2 > 1)
					{
						block.HasStableWordUnits = false;
					}
					for (int num3 = 0; num3 < array.Length; num3++)
					{
						if (!string.IsNullOrWhiteSpace(array[num3]))
						{
							paragraph.Add((array.Length == 1) ? item3 : new LyricWord
							{
								Text = array[num3],
								StartMs = item3.StartMs,
								EndMs = item3.EndMs,
								Estimated = item3.Estimated,
								EndIsInferred = item3.EndIsInferred
							});
						}
						if (num3 < array.Length - 1)
						{
							action();
						}
					}
				}
				if (paragraph.Count > 0 || block.Runs.Count == 0)
				{
					action();
				}
			}
			finally
			{
				if (sf != null)
				{
					((IDisposable)sf).Dispose();
				}
			}
			block.Height = Math.Max(block.Font.Height + 12, top + 7f) + (float)ParallelSubtitleHeight();
			flowBlocks[index] = block;
			flowLayoutBuilds++;
			return block;
		}

		private Color FlowTargetInk(int index, int active, bool timedWord)
        {
            if (index == active) return timedWord ? (highContrast ? (UsePortraitStage34?White34:lavender) : muted) : gold;
            int distance = Math.Abs(index - active);
            bool upcoming = index > active;
            int alpha = distance == 1 ? (upcoming ? 218 : 156) :
                distance == 2 ? (upcoming ? 142 : 96) : distance == 3 ? 66 : 30;
            if (highContrast)
            {
                alpha = distance == 1 ? (upcoming ? 245 : 211) :
                    distance == 2 ? (upcoming ? 185 : 153) : distance == 3 ? 108 : 56;
                if (UsePortraitStage34 && distance<=2) return Color.FromArgb(alpha,FlowWordBlend(lavender,White34,upcoming?.74f:.54f));
                return Color.FromArgb(alpha, upcoming ? FlowWordBlend(lavender, text, .35f) :
                    FlowWordBlend(lavender, purplePast, .18f));
            }
            alpha = (int)(alpha * .83f);
            Color ink = upcoming ? lavender : FlowWordBlend(purplePast, lavender, .16f);
            return Color.FromArgb(alpha, ink);
        }

private int FlowSungFocus(long position)
		{
			int num = FindActiveLine(position);
			for (int num2 = num; num2 >= 0; num2--)
			{
				if (SignatureLayout.IsSeekable(document, document.Lines[num2]) && position >= LyricTimeline.VocalStart(document.Lines[num2]))
				{
					return num2;
				}
			}
			for (int i = 0; i < document.Lines.Count; i++)
			{
				if (SignatureLayout.IsSeekable(document, document.Lines[i]))
				{
					return i;
				}
			}
			return Math.Max(0, num);
		}

		private bool FlowAdjacentSungRows(int one, int two)
		{
			if (one < 0 || two < 0 || Math.Abs(one - two) > 8)
			{
				return false;
			}
			for (int i = Math.Min(one, two) + 1; i < Math.Max(one, two); i++)
			{
				if (SignatureLayout.IsSeekable(document, document.Lines[i]))
				{
					return false;
				}
			}
			return true;
		}

		private int FlowTransitionDuration(int active, long position)
		{
			for (int i = active + 1; i < document.Lines.Count && i <= active + 8; i++)
			{
				LyricLine line = document.Lines[i];
				if (SignatureLayout.IsSeekable(document, line))
				{
					long num = LyricTimeline.VocalStart(line) - position;
					if (num > 0)
					{
						return (int)Math.Max(90.0, Math.Min(280.0, (double)num * 0.72));
					}
				}
			}
			return 280;
		}

		private void DrawFlowFocusAccent(Graphics g, RectangleF area, float size, float emphasis,
			FlowBlock block, long position, bool timedWords)
        {
            if (!UseSovereign || area.Width <= 0 || area.Height <= 0) return;
            float strength = reduceMotion ? 1 : .22f + .78f * Math.Max(0, Math.Min(1, emphasis));
            Color accent = FlowWordBlend(purple, lavender, .42f);
            if (RootView.signatureAlbumColor && albumArtwork != null && themePreset != "White on Black")
            {
                EnsureSignaturePalette();
                accent = FlowWordBlend(accent, signatureSurface, .72f);
            }
            RectangleF surface = new RectangleF(area.X - 5, area.Y - 3, area.Width + 10, area.Height + 6);
            using (GraphicsPath shape = RoundedRect(surface, 16))
            using (LinearGradientBrush wash = new LinearGradientBrush(surface,
                Color.FromArgb((int)((UseEclipse?75:30) * strength), accent), Color.FromArgb((int)((UseEclipse?109:7) * strength), UseEclipse?Night34:accent), 105f))
            using (Pen border = new Pen(Color.FromArgb((int)((UseEclipse?60:23) * strength), lavender), 1))
            {
                g.FillPath(wash, shape);
                if (timedWords && enhancedGlow && !reduceMotion && !safeMode && !FlowIsBrowsing)
                    DrawFlowWordLight(g, shape, block, position, accent, strength);
                g.DrawPath(border, shape);
            }
            float railHeight = Math.Min(38, Math.Max(16, size * .85f));
            float railX = area.X - 12, railY = area.Y + (area.Height - railHeight) * .5f;
            using (Pen halo = new Pen(Color.FromArgb((int)(24 * strength), accent), 6))
            using (Pen rail = new Pen(Color.FromArgb((int)(235 * strength), UseEclipse?FlowWordBlend(Aurora,White34,.7f):text), UseEclipse?3.5f:2.25f))
            {
                halo.StartCap = halo.EndCap = rail.StartCap = rail.EndCap = LineCap.Round;
                g.DrawLine(halo, railX, railY, railX, railY + railHeight);
                g.DrawLine(rail, railX, railY, railX, railY + railHeight);
            }
        }

		private static void DrawFlowWordLight(Graphics g, GraphicsPath card, FlowBlock block,
			long position, Color accent, float strength)
		{
			foreach (WordLayout run in block.Runs)
			{
				FlowWordPresentation.Frame frame = FlowWordPresentation.Sample(run.Word, position, true, true, false);
				if (!frame.Active) continue;
				int opacity = (int)(70 * strength * frame.Glow);
				if (opacity == 0) return;
				RectangleF glyph = run.Bounds;
				float x = glyph.Left + glyph.Width * (.2f + .6f * frame.Progress);
				float radius = Math.Max(65, Math.Min(150, glyph.Width * .8f + 34));
				float verticalRadius = Math.Max(24, glyph.Height * .9f);
				using var spot = new GraphicsPath();
				spot.AddEllipse(x - radius, glyph.Top + glyph.Height * .5f - verticalRadius, radius * 2, verticalRadius * 2);
				using var light = new PathGradientBrush(spot);
				light.CenterColor = Color.FromArgb(opacity, accent);
				light.SurroundColors = new[] { Color.FromArgb(0, accent) };
				GraphicsState clip = g.Save();
				try
				{
					g.SetClip(card, CombineMode.Intersect);
					g.FillPath(light, spot);
				}
				finally { g.Restore(clip); }
				return;
			}
		}

private void DrawChoreographedFlow(Graphics g, long position)
		{
			hits.Clear();
			if (flowBrowsing && !FlowBrowseAvailable)
			{
				ResetFlowBrowse();
			}
			int num = FlowSungFocus(position);
			int num2 = (FlowIsBrowsing ? Math.Max(0, Math.Min(document.Lines.Count - 1, flowBrowseIndex)) : num);
			if (num2 >= document.Lines.Count)
			{
				return;
			}
			float split34 = DrawPortrait34(g);
            float num3 = Math.Max(120f, LyricsCanvasWidth - split34 - 48f);
			string text = num3.ToString("0.00", CultureInfo.InvariantCulture) + "|" + base.ClientSize.Height + "|" + FlowFontSize(active: true).ToString("0.00", CultureInfo.InvariantCulture) + "|" + readingFont + "|" + readingSpacing + "|" + readingAnchor + "|" + alignCenter + "|" + LyricsTop + "|" + LyricsBottom + "|" + g.DpiX + "|" + g.DpiY + "|" + ParallelSubtitleHeight() + "|" + soloMode + "|" + focusMode + "|" + highContrast + "|" + themePreset + "|" + gold.ToArgb() + "|" + lavender.ToArgb() + "|" + purplePast.ToArgb();
			bool flag = !object.ReferenceEquals(flowSceneDocument, document) || flowSceneKey != text || lastActiveLine < 0;
			if (flag)
			{
				bool flag2 = FlowIsBrowsing && (flowSceneDocument == null || object.ReferenceEquals(flowSceneDocument, document));
				int num4 = flowBrowseIndex;
				ResetFlowChoreography();
				flowSceneDocument = document;
				flowSceneKey = text;
				if (flag2)
				{
					flowBrowsing = true;
					flowBrowseIndex = num4;
				}
				else
				{
					num2 = num;
				}
			}
			bool flag3 = flowLastPosition != long.MinValue && (position < flowLastPosition - 150 || position - flowLastPosition > 600);
			bool flag4 = num2 != flowSceneActive || flowSceneBrowsing != FlowIsBrowsing;
			bool flag5 = flag || flag3 || (reduceMotion && (flag4 || flowChoreography.IsAnimating)) || !flowChoreography.HasScene || !FlowAdjacentSungRows(num2, flowSceneActive);
			int num5 = ((!soloMode) ? (focusMode ? 1 : ((base.ClientSize.Height < 500) ? 2 : 4)) : 0);
			if (flag4 || flag5)
			{
				int first = Math.Max(0, num2 - num5 - 2);
				int last = Math.Min(document.Lines.Count - 1, num2 + num5 + 2);
				if (!flag5)
				{
					first = Math.Max(0, Math.Min(first, flowSceneActive - num5 - 2));
					last = Math.Min(document.Lines.Count - 1, Math.Max(last, flowSceneActive + num5 + 2));
				}
				int[] array = flowBlocks.Keys.Where((int i) => i < first || i > last).ToArray();
				foreach (int key in array)
				{
					flowBlocks[key].Dispose();
					flowBlocks.Remove(key);
				}
				Dictionary<int, FlowChoreography.RowPose> dictionary = new Dictionary<int, FlowChoreography.RowPose>();
				float num7 = LyricsTop + ((float)base.ClientSize.Height - LyricsTop - LyricsBottom) * ((float)readingAnchor / 100f);
				float num8 = num7 - GetFlowBlock(g, num2, num3).Height * 0.5f;
				float num9 = Math.Max(12f, FlowFontSize(active: false) * 0.85f) * (float)readingSpacing / 100f;
				for (int num10 = num2; num10 >= first; num10--)
				{
					float num11 = ((num10 == num2) ? 1f : 0.71f);
					if (num10 != num2)
					{
						num8 -= GetFlowBlock(g, num10, num3).Height * num11 + num9;
					}
					dictionary[num10] = new FlowChoreography.RowPose
					{
						Index = num10,
						Top = num8,
						Scale = num11,
						Emphasis = ((num10 == num2) ? 1 : 0),
						Ink = (FlowIsBrowsing ? FlowBrowseInk(num10, num2, num) : FlowTargetInk(num10, num2, SignatureLayout.HasExactWords(document.Lines[num10]) || UseAnimatedWordFlow(document.Lines[num10])))
					};
				}
				num8 = dictionary[num2].Top + GetFlowBlock(g, num2, num3).Height + num9;
				for (int num12 = num2 + 1; num12 <= last; num12++)
				{
					dictionary[num12] = new FlowChoreography.RowPose
					{
						Index = num12,
						Top = num8,
						Scale = 0.71f,
						Ink = (FlowIsBrowsing ? FlowBrowseInk(num12, num2, num) : FlowTargetInk(num12, num2, timedWord: false))
					};
					num8 += GetFlowBlock(g, num12, num3).Height * 0.71f + num9;
				}
				flowChoreography.SetTarget(dictionary.Values, !flag5, FlowTransitionDuration(num2, position));
				RefreshLyricFrameCadence(IsPlaybackActive());
				flowSceneActive = num2;
				flowSceneBrowsing = FlowIsBrowsing;
			}
			flowLastPosition = position;
			lastActiveLine = num;
			RectangleF rectangleF = new RectangleF(6f, LyricsTop, Math.Max(10f, LyricsCanvasWidth - 12f), Math.Max(1f, (float)base.ClientSize.Height - LyricsTop - LyricsBottom));
			GraphicsState gstate = g.Save();
			g.SetClip(rectangleF, CombineMode.Intersect);
			try
			{
				using StringFormat stringFormat = TypographicFormat();
				foreach (FlowChoreography.RowPose row in flowChoreography.Rows)
				{
					if (!flowBlocks.TryGetValue(row.Index, out var value))
					{
						continue;
					}
					float dx = 24f + split34 + num3 * (1f - row.Scale) * 0.5f;
					RectangleF rectangleF2 = new RectangleF(dx, row.Top, num3 * row.Scale, value.Height * row.Scale);
					RectangleF bounds = RectangleF.Intersect(rectangleF2, rectangleF);
					if (bounds.Height <= 0f || row.Ink.A == 0 || Math.Abs(row.Index - num2) > num5 + 1 || (soloMode && row.Index != num2))
					{
						continue;
					}
					LyricLine lyricLine = document.Lines[row.Index];
					if (SignatureLayout.IsSeekable(document, lyricLine))
					{
						hits.Add(new LineHit(bounds, lyricLine.StartMs));
					}
					bool flag6 = row.Index == num && LyricTimeline.IsSinging(lyricLine, position);
					if (row.Index == num2 && DrawMemoryPrompt(g, lyricLine, position, rectangleF2, value.Font.Size * row.Scale))
					{
						continue;
					}
					GraphicsState gstate2 = g.Save();
					try
					{
						g.TranslateTransform(dx, row.Top);
						g.ScaleTransform(row.Scale, row.Scale);
						bool timedWords = value.HasStableWordUnits && (SignatureLayout.HasExactWords(lyricLine) || UseAnimatedWordFlow(lyricLine));
						if (flag6)
						{
							DrawFlowFocusAccent(g, new RectangleF(0f, 0f, num3, value.Height), value.Font.Size, row.Emphasis, value, position, timedWords);
						}
						g.TextRenderingHint = TextRenderingHint.AntiAlias;
						if (RootView.memoryMode && row.Index > num2)
						{
							using SolidBrush brush = new SolidBrush(row.Ink);
							g.DrawString("Next line hidden", value.Font, brush, PointF.Empty, stringFormat);
						}
						else
						{
							Color baseInk = ((rectangleF2.Contains(mousePosition) && !flag6) ? gold : row.Ink);
							if (row.Index == num2 && !flag6 && !timedWords)
							{
								baseInk = muted;
							}
							DrawDirectorWords(g,row.Index,value,stringFormat,position,flag6,timedWords,baseInk);
						}
						if (row.Index == num2 && (!RootView.memoryMode || RootView.memoryRevealed))
						{
							DrawParallelSubtitles(g, num2, new RectangleF(0f, 0f, num3, value.Height));
						}
					}
					finally
					{
						g.Restore(gstate2);
					}
				}
			}
			finally
			{
				g.Restore(gstate);
			}
			DrawFlowBrowseResume(g);
			DrawFooter(g, position, num);
		}

		private void DrawFlowMotionWord(Graphics g, LyricWord word, Font font, RectangleF bounds, StringFormat sf, long position, bool activeLine, bool allowTimedWord)
		{
			Color baseInk = ((!activeLine) ? ((word != null && position >= word.EndMs) ? purplePast : lavender) : ((!allowTimedWord) ? gold : (highContrast ? lavender : muted)));
			DrawFlowMotionWord(g, word, font, bounds, sf, position, activeLine, allowTimedWord, baseInk);
		}

		private void DrawFlowMotionWord(Graphics g, LyricWord word, Font font, RectangleF bounds, StringFormat sf, long position, bool activeLine, bool allowTimedWord, Color baseInk)
		{
			if (g == null || word == null || font == null || string.IsNullOrEmpty(word.Text) || bounds.Width <= 0f || bounds.Height <= 0f || float.IsNaN(bounds.X) || float.IsNaN(bounds.Y) || float.IsNaN(bounds.Width) || float.IsNaN(bounds.Height) || float.IsInfinity(bounds.X) || float.IsInfinity(bounds.Y) || float.IsInfinity(bounds.Width) || float.IsInfinity(bounds.Height))
			{
				return;
			}
			FlowWordPresentation.Frame frame = FlowWordPresentation.Sample(word, position, activeLine, allowTimedWord, reduceMotion);
            GraphicsState wordState = null;
            try
            {
                if (frame.Active && wordLift && sovereignDisplay && !reduceMotion)
                {
                    wordState = g.Save();
                    float scale = 1 + .024f * frame.Lift;
                    float centerX = bounds.X + bounds.Width * .5f;
                    float baseline = bounds.Y + font.GetHeight(g) * .75f;
                    g.TranslateTransform(centerX, baseline);
                    g.ScaleTransform(scale, scale);
                    g.TranslateTransform(-centerX, -baseline);
                }
			float num = ((wordLift && sovereignDisplay) ? (frame.Lift * Math.Min(1.6f, font.SizeInPoints * 0.045f)) : 0f);
			PointF point = new PointF(bounds.X, bounds.Y - num);
			Color color = UseEclipse ? FlowWordBlend(lavender,text,.32f) : FlowWordBlend(purplePast, lavender, 0.38f);
			if (frame.Active && enhancedGlow && frame.Glow > 0f)
			{
				int alpha = (int)Math.Round(26f * frame.Glow);
				using SolidBrush brush = new SolidBrush(Color.FromArgb(alpha, purple));
				g.DrawString(word.Text, font, brush, new PointF(point.X - 0.85f, point.Y), sf);
				g.DrawString(word.Text, font, brush, new PointF(point.X + 0.85f, point.Y), sf);
			}
			if (frame.Active)
			{
				if (DrawAlignmentSyllable(g,word,font,bounds,sf,point,position,baseInk)) return;
                if(RevealInk(g,word,font,bounds,sf,point,frame.Progress,baseInk,position))return;
                Color first = FlowWordBlend(baseInk, text, highContrast ? 0.83f : 0.62f);
				Color first2 = FlowWordBlend(first, lavender, 0.21f);
				using (LinearGradientBrush brush2 = new LinearGradientBrush(new RectangleF(bounds.X, point.Y, bounds.Width, bounds.Height), FlowWordBlend(first, color, frame.Settle), FlowWordBlend(first2, color, frame.Settle), LinearGradientMode.Vertical))
				{
					g.DrawString(word.Text, font, brush2, point, sf);
				}
				float progress = frame.Progress;
				float num2 = bounds.Width * progress;
				if (num2 <= 0f)
				{
					return;
				}
				if (RootView.wordUnderline)
				{
					float num3 = Math.Min(bounds.Bottom - 2f, point.Y + font.GetHeight(g) + 1f);
					GraphicsState gstate = g.Save();
					try
					{
						g.SetClip(new RectangleF(bounds.Left, point.Y - 3f, num2, bounds.Height + 6f), CombineMode.Intersect);
						using Pen pen = new Pen(Color.FromArgb((int)Math.Round((float)(highContrast ? 205 : 145) * (1f - frame.Settle)), gold), Math.Max(1f, Math.Min(1.7f, font.SizeInPoints * 0.055f)));
						LineCap startCap = (pen.EndCap = LineCap.Flat);
						pen.StartCap = startCap;
						g.DrawLine(pen, bounds.Left, num3, bounds.Left + num2, num3);
					}
					finally
					{
						g.Restore(gstate);
					}
				}
				float num4 = Math.Min(progress, Math.Min(3f, Math.Max(1.25f, font.SizeInPoints * 0.055f)) / bounds.Width);
				float num5 = Math.Max(0f, progress - num4);
				int alpha2 = (int)Math.Round(255f * (1f - frame.Settle));
				Color color2 = Color.FromArgb(alpha2, FlowWordBlend(gold, text, 0.27f));
				Color color3 = Color.FromArgb(alpha2, FlowWordBlend(gold, text, 0.64f));
				Color baseColor = FlowWordBlend(color2, color3, progress);
				ColorBlend colorBlend = new ColorBlend();
				if (progress >= 0.999999f)
				{
					colorBlend.Positions = new float[3]
					{
						0f,
						Math.Max(1E-06f, num5),
						1f
					};
					colorBlend.Colors = new Color[3]
					{
						color2,
						FlowWordBlend(color2, color3, num5),
						Color.FromArgb(0, color3)
					};
				}
				else if (num5 > 1E-06f)
				{
					colorBlend.Positions = new float[4] { 0f, num5, progress, 1f };
					colorBlend.Colors = new Color[4]
					{
						color2,
						FlowWordBlend(color2, color3, num5),
						Color.FromArgb(0, baseColor),
						Color.FromArgb(0, color3)
					};
				}
				else
				{
					colorBlend.Positions = new float[3] { 0f, progress, 1f };
					colorBlend.Colors = new Color[3]
					{
						color2,
						Color.FromArgb(0, baseColor),
						Color.FromArgb(0, color3)
					};
				}
				GraphicsState gstate2 = g.Save();
				try
				{
					g.SetClip(new RectangleF(bounds.Left, point.Y - 3f, num2, bounds.Height + 6f), CombineMode.Intersect);
					using LinearGradientBrush linearGradientBrush = new LinearGradientBrush(new RectangleF(bounds.X, point.Y, bounds.Width, bounds.Height), color2, color3, LinearGradientMode.Horizontal);
					linearGradientBrush.InterpolationColors = colorBlend;
					g.DrawString(word.Text, font, linearGradientBrush, point, sf);
					return;
				}
				finally
				{
					g.Restore(gstate2);
				}
			}
			using SolidBrush brush3 = new SolidBrush(frame.Complete ? color : baseInk);
			g.DrawString(word.Text, font, brush3, point, sf);
            }
            finally { if (wordState != null) g.Restore(wordState); }
		}

		private static Color FlowWordBlend(Color first, Color second, float amount)
		{
			return Color.FromArgb((int)((float)(int)first.A + (float)(second.A - first.A) * amount), (int)((float)(int)first.R + (float)(second.R - first.R) * amount), (int)((float)(int)first.G + (float)(second.G - first.G) * amount), (int)((float)(int)first.B + (float)(second.B - first.B) * amount));
		}

		private void RefreshTimingPreviewViews()
		{
			BroadcastOptions();
			lastRenderedPosition = -1;
			Invalidate();
		}

		private void CancelTimingPreview()
		{
			if (parentPanel != null)
			{
				parentPanel.CancelTimingPreview();
				return;
			}
			bool flag = timingPreviewActive && timingPreviewSerial == timingChangeSerial && timingPreviewTrack == trackIdentity && object.ReferenceEquals(timingPreviewDocument, document) && lyricOffsetMs == timingPreviewExpectedOffset;
			timingPreviewActive = false;
			timingChangeSerial++;
			if (flag)
			{
				lyricOffsetMs = timingPreviewBaselineOffset;
				perSongTiming = timingPreviewBaselinePerSong;
				RefreshTimingPreviewViews();
			}
		}

		private void PreviewLyricOffset(int absolute)
		{
			if (parentPanel != null)
			{
				parentPanel.PreviewLyricOffset(absolute);
			}
			else if (!string.IsNullOrWhiteSpace(trackIdentity) && document != null && document.IsSynced)
			{
				if (timingPreviewActive && (timingPreviewTrack != trackIdentity || !object.ReferenceEquals(timingPreviewDocument, document)))
				{
					CancelTimingPreview();
				}
				if (!timingPreviewActive)
				{
					timingPreviewBaselineOffset = lyricOffsetMs;
					timingPreviewBaselinePerSong = perSongTiming;
					timingPreviewTrack = trackIdentity;
					timingPreviewDocument = document;
					timingPreviewActive = true;
				}
				lyricOffsetMs = Math.Max(-3000, Math.Min(3000, absolute));
				timingPreviewExpectedOffset = lyricOffsetMs;
				timingPreviewSerial = ++timingChangeSerial;
				RefreshTimingPreviewViews();
			}
		}

		private static string TimingPreferences(string original, int offset, bool perSong)
		{
			List<string> list = new List<string>();
			string[] array = (original ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
			foreach (string text in array)
			{
				if (!text.StartsWith("offset=", StringComparison.Ordinal) && !text.StartsWith("perSongTiming=", StringComparison.Ordinal) && text.Length > 0)
				{
					list.Add(text);
				}
			}
			list.Add("offset=" + offset.ToString(CultureInfo.InvariantCulture));
			list.Add("perSongTiming=" + perSong);
			return string.Join(Environment.NewLine, list);
		}

		private bool TrySaveLyricOffsetScope(bool everySong)
		{
			if (parentPanel != null)
			{
				return parentPanel.TrySaveLyricOffsetScope(everySong);
			}
			LastTimingSaveError = "";
			if (string.IsNullOrWhiteSpace(trackIdentity) || document == null || !document.IsSynced)
			{
				LastTimingSaveError = "Choose a song with timed lyrics first.";
				return false;
			}
			if (timingPreviewActive && (timingPreviewTrack != trackIdentity || !object.ReferenceEquals(timingPreviewDocument, document) || timingPreviewSerial != timingChangeSerial || lyricOffsetMs != timingPreviewExpectedOffset))
			{
				CancelTimingPreview();
				LastTimingSaveError = "The song, lyric source or timing changed. Start a new calibration.";
				return false;
			}
			string text = null;
			string text2 = null;
			string text3 = null;
			string original = null;
			bool flag = false;
			bool flag2 = false;
			bool flag3 = false;
			try
			{
				if (string.IsNullOrWhiteSpace(settingsFolder))
				{
					throw new IOException("The plugin's settings folder is unavailable.");
				}
				Directory.CreateDirectory(settingsFolder);
				text3 = Path.Combine(settingsFolder, "v4-display.ini");
				if (!File.Exists(text3))
				{
					SavePreferences();
				}
				if (!File.Exists(text3))
				{
					throw new IOException("Display preferences could not be created.");
				}
				if (new FileInfo(text3).Length > 2097152)
				{
					throw new IOException("The display preferences file is unexpectedly large.");
				}
				original = File.ReadAllText(text3, Encoding.UTF8);
				string text4 = TimingPreferences(original, lyricOffsetMs, !everySong);
				if (!everySong)
				{
					text = OffsetFile(trackIdentity);
					flag2 = File.Exists(text);
					if (flag2)
					{
						if (new FileInfo(text).Length > 1024)
						{
							throw new IOException("This song's saved timing file is unexpectedly large.");
						}
						text2 = File.ReadAllText(text, Encoding.UTF8);
					}
					Directory.CreateDirectory(Path.GetDirectoryName(text));
					SingingTools.WriteAtomic(text, lyricOffsetMs.ToString(CultureInfo.InvariantCulture));
					flag = true;
				}
				SingingTools.WriteAtomic(text3, text4);
				flag3 = true;
				if (File.ReadAllText(text3, Encoding.UTF8) != text4)
				{
					throw new IOException("Saved timing preferences could not be verified.");
				}
				if (flag && File.ReadAllText(text, Encoding.UTF8) != lyricOffsetMs.ToString(CultureInfo.InvariantCulture))
				{
					throw new IOException("Saved song timing could not be verified.");
				}
				timingPreviewActive = false;
				perSongTiming = !everySong;
				timingChangeSerial++;
				RefreshTimingPreviewViews();
				return true;
			}
			catch (Exception ex)
			{
				LastTimingSaveError = ex.Message;
				if (flag3)
				{
					try
					{
						SingingTools.WriteAtomic(text3, original);
					}
					catch (Exception ex2)
					{
						LastTimingSaveError = LastTimingSaveError + " Previous display timing could not be restored: " + ex2.Message;
					}
				}
				if (flag)
				{
					try
					{
						if (flag2)
						{
							SingingTools.WriteAtomic(text, text2);
						}
						else
						{
							File.Delete(text);
						}
					}
					catch (Exception ex3)
					{
						LastTimingSaveError = LastTimingSaveError + " Previous song timing could not be restored: " + ex3.Message;
					}
				}
				return false;
			}
		}

		private void CloseSignatureSongTools()
		{
			if (SignatureSongToolsOpen)
			{
				signatureSongToolsWindow.Close();
			}
			signatureSongToolsWindow = null;
		}

		private void OpenSignatureSongTools()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenSignatureSongTools();
			}
			else
			{
				if (controlStopped || base.IsDisposed || base.Disposing)
				{
					return;
				}
				if (SignatureSongToolsOpen)
				{
					signatureSongToolsWindow.Activate();
					return;
				}
				Form window = SignatureWindow("Timing & lyrics", new Size(800, 900));
				signatureSongToolsWindow = window;
				window.MinimumSize = new Size(550, 530);
				FlowLayoutPanel page = new FlowLayoutPanel
				{
					Dock = DockStyle.Fill,
					AutoScroll = true,
					WrapContents = false,
					FlowDirection = FlowDirection.TopDown
				};
				window.Controls.Add(page);
				SignatureHeading(window, "Timing & lyrics", "Understand the source. Match the words to what you hear.");
				Color foreColor = Color.FromArgb(181, 184, 200);
				Color backColor = Color.FromArgb(27, 28, 39);
				Label song = new Label
				{
					Width = 670,
					Height = 52,
					ForeColor = Color.White,
					Font = GardenFont(12f, bold: true),
					AccessibleName = "Timing tools song",
					AutoEllipsis = true
				};
				Label current = new Label
				{
					Width = 670,
					Height = 58,
					BackColor = backColor,
					ForeColor = Color.FromArgb(211, 199, 255),
					Padding = new Padding(12),
					AccessibleName = "Timing tools current lyric",
					AutoEllipsis = true
				};
				TextBox details = new TextBox
				{
					Width = 670,
					Height = 176,
					Multiline = true,
					ReadOnly = true,
					ScrollBars = ScrollBars.Vertical,
					BackColor = backColor,
					ForeColor = Color.FromArgb(233, 233, 242),
					BorderStyle = BorderStyle.FixedSingle,
					Font = GardenFont(9.5f),
					AccessibleName = "Timing source report"
				};
				Label guidance = new Label
				{
					Width = 670,
					Height = 68,
					ForeColor = foreColor,
					AccessibleName = "Timing source guidance"
				};
				Label offset = new Label
				{
					Width = 670,
					Height = 48,
					Font = GardenFont(10f, bold: true),
					ForeColor = Color.White,
					AccessibleName = "Song timing offset"
				};
				FlowLayoutPanel nudges = new FlowLayoutPanel
				{
					Width = 670,
					Height = 136,
					WrapContents = true,
					AutoScroll = true
				};
				Label label = new Label();
				label.Width = 670;
				label.Height = 62;
				label.ForeColor = foreColor;
				label.Text = "Choose what you hear: early lyrics need a delay; late lyrics need an advance.\nChanges are a live preview until you save. This shifts display timing, not the audio.\nThe range is ±3 seconds; bad line or word timestamps need a better source.";
				Label label2 = label;
				FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
				flowLayoutPanel.Width = 670;
				flowLayoutPanel.Height = 96;
				flowLayoutPanel.WrapContents = true;
				flowLayoutPanel.AutoScroll = true;
				flowLayoutPanel.AccessibleName = "Timing save scope";
				FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
				ComboBox scope = new ComboBox
				{
					Width = 290,
					DropDownStyle = ComboBoxStyle.DropDownList,
					AccessibleName = "Save timing for",
					BackColor = backColor,
					ForeColor = Color.White,
					Font = GardenFont(9.5f)
				};
				scope.Items.AddRange(new object[2] { "Every song (device timing)", "This song only" });
				flowLayoutPanel2.Controls.Add(new Label
				{
					Width = 670,
					Height = 22,
					ForeColor = foreColor,
					Text = "Save this correction for (choose a scope):"
				});
				flowLayoutPanel2.Controls.Add(scope);
				Label label3 = new Label();
				label3.Width = 670;
				label3.Height = 50;
				label3.ForeColor = foreColor;
				label3.AccessibleName = "Calibration instructions";
				label3.Text = "For an exact reference, select a lyric below. Play before it, then tap as the singer starts that line.\nYour tap sets a constant offset; it does not detect vocals or repair word timestamps.";
				Label label4 = label3;
				ListBox selectedLines = new ListBox
				{
					Width = 670,
					Height = 128,
					IntegralHeight = false,
					HorizontalScrollbar = true,
					BackColor = backColor,
					ForeColor = Color.White,
					Font = GardenFont(10f),
					AccessibleName = "Calibration lyric line"
				};
				FlowLayoutPanel flowLayoutPanel3 = new FlowLayoutPanel();
				flowLayoutPanel3.Width = 670;
				flowLayoutPanel3.Height = 56;
				flowLayoutPanel3.WrapContents = true;
				flowLayoutPanel3.AutoScroll = true;
				FlowLayoutPanel flowLayoutPanel4 = flowLayoutPanel3;
				FlowLayoutPanel flowLayoutPanel5 = new FlowLayoutPanel();
				flowLayoutPanel5.Width = 670;
				flowLayoutPanel5.Height = 138;
				flowLayoutPanel5.WrapContents = true;
				flowLayoutPanel5.AutoScroll = true;
				FlowLayoutPanel flowLayoutPanel6 = flowLayoutPanel5;
				Label notice = new Label
				{
					Width = 670,
					Height = 64,
					ForeColor = Color.FromArgb(211, 199, 255),
					AccessibleName = "Timing tools status"
				};
				Control[] array = new Control[13]
				{
					song, offset, nudges, label2, flowLayoutPanel2, label4, selectedLines, flowLayoutPanel4, notice, current,
					guidance, details, flowLayoutPanel6
				};
				foreach (Control control in array)
				{
					control.Margin = new Padding(0, 0, 0, 10);
					page.Controls.Add(control);
				}
				LyricsDocument displayedDocument = null;
				string displayedTrack = null;
				List<Button> timingButtons = new List<Button>();
				Action refresh = null;
				Action updateCurrent = null;
				Action<Action> forCurrentSong = delegate(Action action2)
				{
					try
					{
						if (this.TrackCheckRequested != null)
						{
							this.TrackCheckRequested(this, EventArgs.Empty);
						}
					}
					catch (Exception ex)
					{
						notice.Text = "Could not check the current song: " + ex.Message;
						return;
					}
					if (displayedTrack != trackIdentity || !object.ReferenceEquals(displayedDocument, document))
					{
						refresh();
						notice.Text = "The song or source changed. Check the updated details, then try again.";
					}
					else
					{
						action2();
						refresh();
					}
				};
				Action<string, int> action = delegate(string caption, int difference)
				{
					Button button4 = SignatureButton(caption, delegate
					{
						forCurrentSong(delegate
						{
							PreviewLyricOffset((int)Math.Max(-3000L, Math.Min(3000L, (long)lyricOffsetMs + (long)difference)));
							notice.Text = "Preview: " + SignatureSyncTools.Describe(lyricOffsetMs) + ". Choose a scope and Save timing to keep it.";
						});
					});
					timingButtons.Add(button4);
					nudges.Controls.Add(button4);
				};
				action("Lyrics are early · delay 50 ms", SignatureSyncTools.SymptomNudge(lyricsAreEarly: true, 50));
				action("Lyrics are late · advance 50 ms", SignatureSyncTools.SymptomNudge(lyricsAreEarly: false, 50));
				action("Delay 250 ms", -250);
				action("Advance 250 ms", 250);
				action("Advance 1 second", 1000);
				Button button = SignatureButton("Reset timing to zero", delegate
				{
					forCurrentSong(delegate
					{
						PreviewLyricOffset(0);
						notice.Text = "Zero-offset preview. Save with your chosen scope to keep the reset.";
					});
				});
				timingButtons.Add(button);
				nudges.Controls.Add(button);
				Button saveTiming = SignatureButton("Save timing", delegate
				{
					if (scope.SelectedIndex < 0)
					{
						notice.Text = "Choose Every song or This song only before saving.";
					}
					else
					{
						bool everySong = scope.SelectedIndex == 0;
						forCurrentSong(delegate
						{
							if (TrySaveLyricOffsetScope(everySong))
							{
								notice.Text = "Saved: " + SignatureSyncTools.Describe(lyricOffsetMs) + (everySong ? " for every song. Existing song-specific files are kept." : " for this song only.");
							}
							else
							{
								notice.Text = "Timing was not saved: " + LastTimingSaveError + " Your preview is still available.";
							}
						});
					}
				});
				Button cancelPreview = SignatureButton("Undo preview", delegate
				{
					forCurrentSong(delegate
					{
						CancelTimingPreview();
						notice.Text = "Unsaved timing preview undone.";
					});
				});
				flowLayoutPanel2.Controls.Add(saveTiming);
				flowLayoutPanel2.Controls.Add(cancelPreview);
				int tapPressedPosition = -1;
				int tapPressedTick = 0;
				Action captureTapPress = delegate
				{
					try
					{
						tapPressedPosition = ((api.Player_GetPosition == null) ? (-1) : api.Player_GetPosition());
						tapPressedTick = Environment.TickCount;
					}
					catch
					{
						tapPressedPosition = -1;
					}
				};
				Button align = SignatureButton("Tap when this line starts", delegate
				{
					int actual;
					try
					{
						if (api.Player_GetPosition == null)
						{
							notice.Text = "Playback position is unavailable.";
							return;
						}
						int num = Environment.TickCount - tapPressedTick;
						actual = ((tapPressedPosition >= 0 && num >= 0 && num <= 1500) ? tapPressedPosition : api.Player_GetPosition());
						tapPressedPosition = -1;
						if (api.Player_GetPlayState != null && api.Player_GetPlayState() != PlayState.Playing)
						{
							notice.Text = "Start playback, then tap as the selected line begins.";
							return;
						}
					}
					catch (Exception ex)
					{
						notice.Text = "Could not read playback time: " + ex.Message;
						return;
					}
					SignatureSyncTools.LineChoice chosen = selectedLines.SelectedItem as SignatureSyncTools.LineChoice;
					if (chosen == null)
					{
						notice.Text = "Select the sung line you want to align first.";
					}
					else
					{
						forCurrentSong(delegate
						{
							int offset2;
							string error;
							if (chosen.Index < 0 || chosen.Index >= document.Lines.Count || document.Lines[chosen.Index] == null || LyricTimeline.VocalStart(document.Lines[chosen.Index]) != chosen.StartMs || document.Lines[chosen.Index].Text != chosen.Text)
							{
								notice.Text = "The selected lyric changed. Refresh details and select the line again.";
							}
							else if (!SignatureSyncTools.TryAlign(chosen.StartMs, actual, out offset2, out error))
							{
								notice.Text = error;
							}
							else
							{
								PreviewLyricOffset(offset2);
								notice.Text = "Tap preview: " + SignatureSyncTools.Describe(offset2) + ". Listen again; Save timing keeps it for your chosen scope.";
							}
						});
					}
				});
				align.MouseDown += delegate(object sender, MouseEventArgs e)
				{
					if (e.Button == MouseButtons.Left)
					{
						captureTapPress();
					}
				};
				align.KeyDown += delegate(object sender, KeyEventArgs e)
				{
					if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Return)
					{
						captureTapPress();
					}
				};
				Button beforeLine = SignatureButton("Go 2 sec before line", delegate
				{
					SignatureSyncTools.LineChoice chosen = selectedLines.SelectedItem as SignatureSyncTools.LineChoice;
					if (chosen != null)
					{
						forCurrentSong(delegate
						{
							SeekAudio(Math.Max(0, RequiemTools.AudioTime(chosen.StartMs, lyricOffsetMs, AudioDuration()) - 2000));
							notice.Text = "Ready before the selected line. Play, then tap as the singer begins.";
						});
					}
				});
				flowLayoutPanel4.Controls.Add(align);
				flowLayoutPanel4.Controls.Add(beforeLine);
				selectedLines.SelectedIndexChanged += delegate
				{
					align.Enabled = selectedLines.SelectedIndex >= 0;
					beforeLine.Enabled = align.Enabled && api.Player_SetPosition != null;
				};
				scope.SelectedIndexChanged += delegate
				{
					saveTiming.Enabled = scope.SelectedIndex >= 0 && document != null && document.IsSynced;
				};
				Button coach = SignatureButton("Timing coach", delegate
				{
					forCurrentSong(OpenTimingCoach);
				});
				Button tap = SignatureButton("Tap sync", delegate
				{
					forCurrentSong(delegate
					{
						OpenEncoreStudio(1);
					});
				});
				Button import = SignatureButton("Import lyrics", delegate
				{
					forCurrentSong(ImportLyrics);
				});
				Button exportText = SignatureButton("Export TXT", delegate
				{
					forCurrentSong(delegate
					{
						ExportLyrics("txt");
					});
				});
				Button exportTimed = SignatureButton("Export LRC", delegate
				{
					forCurrentSong(delegate
					{
						ExportLyrics("lrc");
					});
				});
				Button reload = SignatureButton("Reload subtitles", delegate
				{
					forCurrentSong(RefreshSidecars);
				});
				Button button2 = SignatureButton("Copy report", delegate
				{
					refresh();
					try
					{
						Clipboard.SetText(details.Text);
						notice.Text = "Song timing report copied.";
					}
					catch (Exception ex)
					{
						notice.Text = "Clipboard unavailable: " + ex.Message;
					}
				});
				Button button3 = SignatureButton("Refresh details", delegate
				{
					refresh();
					notice.Text = "Details refreshed for the current song.";
				});
				flowLayoutPanel6.Controls.AddRange(new Control[8] { coach, tap, import, exportText, exportTimed, reload, button2, button3 });
				refresh = delegate
				{
					if (displayedTrack != trackIdentity || !object.ReferenceEquals(displayedDocument, document))
					{
						CancelTimingPreview();
						selectedLines.Items.Clear();
						scope.SelectedIndex = -1;
						foreach (SignatureSyncTools.LineChoice item in SignatureSyncTools.TimedLines(document))
						{
							selectedLines.Items.Add(item);
						}
						selectedLines.SelectedIndex = -1;
					}
					displayedTrack = trackIdentity;
					displayedDocument = document;
					SignatureSongAudit.Summary summary = SignatureSongAudit.Inspect(document);
					bool roman = parallelLyrics != null && parallelLyrics.Romaji != null && parallelLyrics.Romaji.Lines.Count > 0;
					bool translation = parallelLyrics != null && parallelLyrics.Translation != null && parallelLyrics.Translation.Lines.Count > 0;
					song.Text = (string.IsNullOrWhiteSpace(title) ? "No track selected" : title) + "\n" + (artist ?? "");
					details.Text = (timingPreviewActive ? "UNSAVED TIMING PREVIEW\r\n" : "") + SignatureSongAudit.Report(document, title, artist, lyricOffsetMs, perSongTiming, roman, translation);
					guidance.Text = summary.Guidance;
					offset.Text = "Display timing: " + SignatureSyncTools.Describe(lyricOffsetMs) + " (" + ((lyricOffsetMs >= 0) ? "+" : "") + lyricOffsetMs + " ms)\n" + (timingPreviewActive ? "Unsaved preview · choose a scope, then Save timing" : (perSongTiming ? "Current scope: this song" : "Current scope: every song / device timing"));
					bool flag = document != null && document.IsSynced && summary.SungLines > 0;
					foreach (Button item2 in timingButtons)
					{
						item2.Enabled = flag;
					}
					coach.Enabled = flag;
					exportTimed.Enabled = flag;
					exportText.Enabled = summary.SungLines > 0;
					import.Enabled = !string.IsNullOrWhiteSpace(trackIdentity);
					tap.Enabled = !string.IsNullOrWhiteSpace(trackIdentity);
					selectedLines.Enabled = flag;
					align.Enabled = flag && selectedLines.SelectedIndex >= 0;
					beforeLine.Enabled = align.Enabled && api.Player_SetPosition != null;
					saveTiming.Enabled = flag && !string.IsNullOrWhiteSpace(trackIdentity) && scope.SelectedIndex >= 0;
					cancelPreview.Enabled = timingPreviewActive;
					reload.Enabled = !string.IsNullOrWhiteSpace(EminenceExtras.SongPath(trackIdentity));
					if (updateCurrent != null)
					{
						updateCurrent();
					}
				};
				updateCurrent = delegate
				{
					if (document == null || !document.IsSynced)
					{
						current.Text = "UNTIMED LYRICS\nPlayback position is unavailable for this source.";
					}
					else
					{
						string text = ActiveLyricText();
						current.Text = ((string.IsNullOrWhiteSpace(text) || LyricTimeline.IsSectionHeading(text)) ? "CURRENT LINE\nWaiting for a sung lyric" : ("CURRENT LINE\n" + text));
					}
				};
				System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer
				{
					Interval = 400
				};
				int lastOffset = lyricOffsetMs;
				ParallelLyrics lastParallel = parallelLyrics;
				bool lastPerSong = perSongTiming;
				clock.Tick += delegate
				{
					if (!window.IsDisposed)
					{
						bool flag = displayedTrack != trackIdentity || !object.ReferenceEquals(displayedDocument, document);
						if (displayedTrack != trackIdentity || !object.ReferenceEquals(displayedDocument, document) || lastOffset != lyricOffsetMs || lastParallel != parallelLyrics || lastPerSong != perSongTiming)
						{
							refresh();
							lastOffset = lyricOffsetMs;
							lastParallel = parallelLyrics;
							lastPerSong = perSongTiming;
							if (flag)
							{
								notice.Text = "Song or source changed. Unsaved calibration was cancelled; select a new reference line.";
							}
						}
						updateCurrent();
					}
				};
				window.Resize += delegate
				{
					foreach (Control control3 in page.Controls)
					{
						control3.Width = Math.Max(260, page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 3);
					}
				};
				window.FormClosed += delegate
				{
					CancelTimingPreview();
					clock.Stop();
					clock.Dispose();
					if (signatureSongToolsWindow == window)
					{
						signatureSongToolsWindow = null;
					}
				};
				refresh();
				updateCurrent();
				window.Show(FindForm());
				foreach (Control control4 in page.Controls)
				{
					control4.Width = Math.Max(260, page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 3);
				}
				clock.Start();
			}
		}

		private void ClosePerformanceHub()
		{
			if (PerformanceHubOpen)
			{
				performanceHubWindow.Close();
			}
			performanceHubWindow = null;
		}

		private void CommitPerformanceLook()
		{
			ResetSignatureLyrics();
			ResetReadingGeometry();
			BroadcastOptions();
			SavePreferences();
			RefreshGardenViews();
		}

		private void ApplyPerformanceLook(string name)
		{
			if (parentPanel != null)
			{
				parentPanel.ApplyPerformanceLook(name);
			}
			else
			{
				if (controlStopped || base.IsDisposed || base.Disposing || (name != "Flow" && name != "Sing" && name != "Still" && name != "Classic"))
				{
					return;
				}
				previousPerformanceLook = new PerformanceLook(this);
				if (name == "Classic")
				{
					signatureStyle = false;
				}
				else
				{
					signatureStyle = true;
					studioChrome = true;
					cinematicMode = true;
					sovereignDisplay = true;
					lyricsFlow = true;
					soloMode = false;
					memoryMode = false;
					signatureAlbumColor = true;
					focusMode = name != "Flow";
					if (name == "Still")
					{
						reduceMotion = true;
					}
					signatureLineScale = ((name == "Sing") ? 1.2f : ((name == "Still") ? 1.1f : 1f));
				}
				CommitPerformanceLook();
				Flash((name == "Classic") ? "Classic view restored" : (name + " view ready"));
			}
		}

		private void UndoPerformanceLook()
		{
			if (parentPanel != null)
			{
				parentPanel.UndoPerformanceLook();
			}
			else if (previousPerformanceLook != null && !controlStopped)
			{
				previousPerformanceLook.Restore(this);
				previousPerformanceLook = null;
				CommitPerformanceLook();
				Flash("Previous view restored");
			}
		}

		private void OpenPerformanceHub()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenPerformanceHub();
			}
			else
			{
				if (controlStopped || base.IsDisposed || base.Disposing)
				{
					return;
				}
				if (PerformanceHubOpen)
				{
					performanceHubWindow.Activate();
					return;
				}
				Form window = SignatureWindow("Get ready to sing", new Size(740, 800));
				performanceHubWindow = window;
				window.MinimumSize = new Size(520, 560);
				FlowLayoutPanel page = new FlowLayoutPanel
				{
					Dock = DockStyle.Fill,
					AutoScroll = true,
					FlowDirection = FlowDirection.TopDown,
					WrapContents = false,
					AccessibleName = "Stage setup"
				};
				window.Controls.Add(page);
				FlowLayoutPanel flowLayoutPanel = SignatureActions(window);
				SignatureHeading(window, "Get ready to sing", "Pulse 22  ·  Your view, lyrics and singing tools in one place.");
				Label song = new Label
				{
					Height = 112,
					Width = 660,
					Padding = new Padding(14, 12, 14, 8),
					Margin = new Padding(0, 0, 0, 12),
					BackColor = Color.FromArgb(27, 28, 39),
					ForeColor = Color.FromArgb(224, 222, 239),
					AccessibleName = "Stage song status"
				};
				page.Controls.Add(song);
				Action<string, string, string> action = delegate(string name, string titleText, string detail)
				{
					Panel panel = new Panel
					{
						Width = 660,
						Height = 112,
						Margin = new Padding(0, 0, 0, 10),
						Padding = new Padding(14),
						BackColor = Color.FromArgb(27, 28, 39),
						AccessibleName = titleText
					};
					Label value2 = new Label
					{
						Text = titleText,
						Dock = DockStyle.Top,
						Height = 26,
						Font = GardenFont(11f, bold: true),
						ForeColor = Color.White
					};
					Label value3 = new Label
					{
						Text = detail,
						Dock = DockStyle.Fill,
						Padding = new Padding(0, 5, 8, 0),
						ForeColor = Color.FromArgb(190, 187, 209),
						AccessibleName = titleText + " description"
					};
					Button button = SignatureButton("Use " + name, delegate
					{
						ApplyPerformanceLook(name);
					});
					button.Dock = DockStyle.Right;
					button.Width = 112;
					button.AccessibleName = "Use " + name + " view";
					panel.Controls.Add(value3);
					panel.Controls.Add(button);
					panel.Controls.Add(value2);
					page.Controls.Add(panel);
				};
				action("Flow", "Read with the music", "Large scrolling lyrics with surrounding lines. Album colours follow the song.");
				action("Sing", "Put the words first", "Bigger lyrics with fewer neighboring lines. Use Fullscreen when you're ready.");
				action("Still", "A calmer canvas", "Focused lyrics with reduced motion. The current line changes without animated travel.");
				Label label = new Label();
				label.Width = 660;
				label.Height = 66;
				label.Padding = new Padding(1, 8, 0, 0);
				label.ForeColor = Color.FromArgb(190, 187, 209);
				label.Text = "Real word timings give you word highlighting. Line-only lyrics highlight a whole line.\nUse Lyrics Workshop to paste or fix lyrics, or Timing & lyrics to adjust a song's offset.";
				label.AccessibleName = "Stage timing guidance";
				Label value = label;
				page.Controls.Add(value);
				Button undo = SignatureButton("Undo view change", UndoPerformanceLook);
				flowLayoutPanel.Controls.Add(SignatureButton("Lyrics Workshop", OpenLyricsWorkshop));
				flowLayoutPanel.Controls.Add(SignatureButton("Timing & lyrics", OpenSignatureSongTools));
				flowLayoutPanel.Controls.Add(SignatureButton("Singing Room", delegate
				{
					OpenSingingRoom(0);
				}));
				flowLayoutPanel.Controls.Add(SignatureButton("Fullscreen", OpenImmersiveWindow));
				flowLayoutPanel.Controls.Add(SignatureButton("Classic view", delegate
				{
					ApplyPerformanceLook("Classic");
				}));
				flowLayoutPanel.Controls.Add(undo);
				flowLayoutPanel.Controls.Add(SignatureButton("Fine-tune appearance", OpenSignatureStudio));
				Action refresh = delegate
				{
					if (!window.IsDisposed)
					{
						SignatureSongAudit.Summary summary = SignatureSongAudit.Inspect(document);
						string text = ((!UseSignatureView) ? "Classic / custom" : (reduceMotion ? "Signature · reduced motion" : (focusMode ? "Signature · focused" : "Signature · flowing")));
						song.Text = (string.IsNullOrWhiteSpace(title) ? "Choose a song in MusicBee" : title) + (string.IsNullOrWhiteSpace(artist) ? "" : ("  —  " + artist)) + "\n\n" + summary.Mode + "\nView: " + text + "  ·  Lyric size: " + Math.Round(signatureLineScale * 100f) + "%";
						undo.Enabled = previousPerformanceLook != null;
					}
				};
				Action resize = delegate
				{
					foreach (Control control in page.Controls)
					{
						control.Width = Math.Max(260, page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 3);
					}
				};
				System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer
				{
					Interval = 400
				};
				clock.Tick += delegate
				{
					refresh();
				};
				window.Resize += delegate
				{
					resize();
				};
				window.FormClosed += delegate
				{
					clock.Stop();
					clock.Dispose();
					if (performanceHubWindow == window)
					{
						performanceHubWindow = null;
					}
				};
				refresh();
				window.Show(FindForm());
				resize();
				clock.Start();
			}
		}

		private void CloseLyricsWorkshop()
		{
			closeLyricsWorkshopWithoutPrompt = true;
			if (LyricsWorkshopOpen)
			{
				lyricsWorkshopWindow.Close();
			}
			lyricsWorkshopWindow = null;
			closeLyricsWorkshopWithoutPrompt = false;
		}

		private void OpenLyricsWorkshop()
		{
			if (parentPanel != null)
			{
				parentPanel.OpenLyricsWorkshop();
			}
			else
			{
				if (controlStopped || base.IsDisposed || base.Disposing)
				{
					return;
				}
				if (LyricsWorkshopOpen)
				{
					lyricsWorkshopWindow.Activate();
					return;
				}
				Form window = SignatureWindow("Lyrics workshop", new Size(1060, 850));
				lyricsWorkshopWindow = window;
				window.MinimumSize = new Size(790, 640);
				window.KeyPreview = true;
				TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
				tableLayoutPanel.Dock = DockStyle.Fill;
				tableLayoutPanel.ColumnCount = 1;
				tableLayoutPanel.RowCount = 7;
				tableLayoutPanel.Margin = Padding.Empty;
				TableLayoutPanel tableLayoutPanel2 = tableLayoutPanel;
				tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
				tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 56f));
				tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 49f));
				tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 58f));
				tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
				tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 95f));
				tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 72f));
				tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 43f));
				window.Controls.Add(tableLayoutPanel2);
				SignatureHeading(window, "Lyrics workshop", "Fix the words. Check the timing. Keep your music files safe.");
				Color backColor = Color.FromArgb(27, 28, 39);
				Color foreColor = Color.FromArgb(185, 188, 204);
				Label song = new Label
				{
					Dock = DockStyle.Fill,
					Font = GardenFont(11f, bold: true),
					ForeColor = Color.White,
					AccessibleName = "Workshop captured song",
					AutoEllipsis = true
				};
				Label label = new Label();
				label.Dock = DockStyle.Fill;
				label.ForeColor = foreColor;
				label.Font = GardenFont(9f);
				label.Text = "Apply replaces this song's lyrics in the plugin cache. Music files, tags and subtitle sidecars stay untouched.\nPaste plain text, LRC, Enhanced LRC or Lyricsfile. Original source data stays in the editor.";
				Label control = label;
				SplitContainer splitContainer = new SplitContainer();
				splitContainer.Dock = DockStyle.Fill;
				splitContainer.Orientation = Orientation.Vertical;
				splitContainer.Size = new Size(940, 390);
				splitContainer.SplitterDistance = 470;
				splitContainer.BackColor = backColor;
				splitContainer.SplitterWidth = 7;
				splitContainer.Panel1MinSize = 220;
				splitContainer.Panel2MinSize = 220;
				SplitContainer splitContainer2 = splitContainer;
				TextBox editor = new TextBox
				{
					Dock = DockStyle.Fill,
					Multiline = true,
					AcceptsReturn = true,
					AcceptsTab = false,
					ScrollBars = ScrollBars.Both,
					WordWrap = false,
					MaxLength = 2000000,
					BackColor = backColor,
					ForeColor = Color.FromArgb(242, 240, 251),
					BorderStyle = BorderStyle.FixedSingle,
					Font = new Font("Consolas", 10.5f),
					AccessibleName = "Workshop lyric source"
				};
				ListView preview = new ListView
				{
					Dock = DockStyle.Fill,
					View = View.Details,
					FullRowSelect = true,
					HideSelection = false,
					BackColor = backColor,
					ForeColor = Color.FromArgb(242, 240, 251),
					BorderStyle = BorderStyle.FixedSingle,
					Font = GardenFont(9.5f),
					AccessibleName = "Workshop parsed preview"
				};
				preview.Columns.Add("Start", 77);
				preview.Columns.Add("Lyrics", 235);
				preview.Columns.Add("Timing", 122);
				splitContainer2.Panel1.Controls.Add(editor);
				splitContainer2.Panel2.Controls.Add(preview);
				TextBox report = new TextBox
				{
					Dock = DockStyle.Fill,
					Multiline = true,
					ReadOnly = true,
					ScrollBars = ScrollBars.Vertical,
					BackColor = backColor,
					ForeColor = foreColor,
					BorderStyle = BorderStyle.FixedSingle,
					Font = GardenFont(9f),
					AccessibleName = "Workshop timing report"
				};
				FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
				flowLayoutPanel.Dock = DockStyle.Fill;
				flowLayoutPanel.WrapContents = true;
				flowLayoutPanel.AutoScroll = true;
				FlowLayoutPanel flowLayoutPanel2 = flowLayoutPanel;
				Label notice = new Label
				{
					Dock = DockStyle.Fill,
					ForeColor = Color.FromArgb(214, 201, 255),
					Font = GardenFont(9f),
					AccessibleName = "Workshop status",
					AutoEllipsis = true
				};
				TableLayoutPanel tableLayoutPanel3 = new TableLayoutPanel();
				tableLayoutPanel3.Dock = DockStyle.Fill;
				tableLayoutPanel3.ColumnCount = 3;
				tableLayoutPanel3.RowCount = 1;
				tableLayoutPanel3.Margin = Padding.Empty;
				TableLayoutPanel tableLayoutPanel4 = tableLayoutPanel3;
				tableLayoutPanel4.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
				tableLayoutPanel4.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 152f));
				tableLayoutPanel4.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 152f));
				Label recoveryStatus = new Label
				{
					Dock = DockStyle.Fill,
					ForeColor = foreColor,
					Font = GardenFont(9f),
					AccessibleName = "Workshop recovery status",
					AutoEllipsis = true,
					TextAlign = ContentAlignment.MiddleLeft
				};
				tableLayoutPanel2.Controls.Add(song, 0, 0);
				tableLayoutPanel2.Controls.Add(control, 0, 1);
				tableLayoutPanel2.Controls.Add(tableLayoutPanel4, 0, 2);
				tableLayoutPanel2.Controls.Add(splitContainer2, 0, 3);
				tableLayoutPanel2.Controls.Add(report, 0, 4);
				tableLayoutPanel2.Controls.Add(flowLayoutPanel2, 0, 5);
				tableLayoutPanel2.Controls.Add(notice, 0, 6);
				string capturedTrack = "";
				string initialText = "";
				string validatedText = null;
				string capturedTitle = "";
				string capturedArtist = "";
				string capturedSourceHash = "";
				int capturedDuration = 0;
				LyricsDocument capturedLive = null;
				LyricsDocument capturedCopy = null;
				LyricsDocument validated = null;
				bool loading = false;
				bool applied = false;
				WorkshopDraftStore recoveryStore = new WorkshopDraftStore(settingsFolder);
				WorkshopDraftStore.Draft pendingRecovery = null;
				bool recoveryReadFailed = false;
				long recoveryRevision = recoveryStore.Advance();
				System.Windows.Forms.Timer draftTimer = new System.Windows.Forms.Timer
				{
					Interval = 850
				};
				Func<bool> dirty = () => LyricsWorkshopTools.Normalize(editor.Text) != LyricsWorkshopTools.Normalize(initialText);
				Func<bool> current = () => !string.IsNullOrWhiteSpace(capturedTrack) && capturedTrack == trackIdentity && object.ReferenceEquals(capturedLive, document);
				Button apply = null;
				Button saveLrc = null;
				Button restoreDraft = null;
				Button discardDraft = null;
				Action refreshRecoveryActions = delegate
				{
					editor.ReadOnly = pendingRecovery != null || recoveryReadFailed || string.IsNullOrWhiteSpace(capturedTrack);
					if (restoreDraft != null)
					{
						restoreDraft.Enabled = pendingRecovery != null;
					}
					if (discardDraft != null)
					{
						discardDraft.Enabled = pendingRecovery != null || recoveryReadFailed || dirty();
					}
				};
				Func<WorkshopDraftStore.Draft> recoverySnapshot = () => new WorkshopDraftStore.Draft
				{
					Track = capturedTrack,
					SourceHash = capturedSourceHash,
					Title = new string(capturedTitle.Take(2048).ToArray()),
					Artist = new string(capturedArtist.Take(2048).ToArray()),
					Text = editor.Text
				};
				Func<bool> flushRecovery = delegate
				{
					draftTimer.Stop();
					if (pendingRecovery != null || recoveryReadFailed)
					{
						return true;
					}
					if (string.IsNullOrWhiteSpace(capturedTrack))
					{
						if (!dirty())
						{
							return true;
						}
						recoveryStatus.Text = "This draft has no captured song. Save TXT before closing.";
						return false;
					}
					recoveryRevision = recoveryStore.Advance();
					try
					{
						if (dirty() && !applied)
						{
							recoveryStore.Save(recoverySnapshot(), recoveryRevision);
							recoveryStatus.Text = "Draft saved for recovery. Applying it is always your choice.";
						}
						else
						{
							recoveryStore.Clear(capturedTrack, recoveryRevision);
						}
						return true;
					}
					catch (Exception ex)
					{
						recoveryStatus.Text = "Recovery could not save: " + ex.Message;
						notice.Text = "Your typed draft is still here. Save TXT or keep this window open and retry.";
						return false;
					}
				};
				draftTimer.Tick += delegate
				{
					draftTimer.Stop();
					if (pendingRecovery == null && !recoveryReadFailed && !string.IsNullOrWhiteSpace(capturedTrack))
					{
						WorkshopDraftStore.Draft snapshot = recoverySnapshot();
						long revision = recoveryRevision;
						bool hasEdits = dirty() && !applied;
						ThreadPool.QueueUserWorkItem(delegate
						{
							string failure = null;
							bool saved = false;
							try
							{
								saved = (hasEdits ? recoveryStore.Save(snapshot, revision) : recoveryStore.Clear(snapshot.Track, revision));
							}
							catch (Exception ex)
							{
								failure = ex.Message;
							}
							if (window.IsDisposed || window.Disposing || !window.IsHandleCreated)
							{
								return;
							}
							try
							{
								window.BeginInvoke((MethodInvoker)delegate
								{
									if (!window.IsDisposed && revision == recoveryRevision)
									{
										if (failure != null)
										{
											recoveryStatus.Text = "Recovery could not save: " + failure;
											notice.Text = "Your typed draft is still here. Save TXT or keep this window open and retry.";
										}
										else if (saved)
										{
											recoveryStatus.Text = (hasEdits ? "Draft saved for recovery. Applying it is always your choice." : "Recovery is ready. Edits are saved after you pause typing.");
										}
									}
								});
							}
							catch (InvalidOperationException)
							{
							}
						});
					}
				};
				Action clearPreview = delegate
				{
					validated = null;
					validatedText = null;
					preview.Items.Clear();
					report.Text = "Validate to see the parsed lines and timing quality.\r\nLine-only timestamps cannot provide exact word-by-word singing.";
					if (apply != null)
					{
						apply.Enabled = false;
					}
					if (saveLrc != null)
					{
						saveLrc.Enabled = false;
					}
				};
				Func<bool> validate = delegate
				{
					clearPreview();
					LyricsWorkshopTools.Result result = LyricsWorkshopTools.Inspect(editor.Text, capturedDuration);
					if (!result.IsValid)
					{
						notice.Text = result.Error;
						return false;
					}
					validated = ((!dirty() && capturedCopy != null) ? LyricsWorkshopTools.Copy(capturedCopy) : result.Document);
					validatedText = editor.Text;
					report.Text = LyricsWorkshopTools.Describe(validated, result.Warning);
					preview.BeginUpdate();
					try
					{
						foreach (LyricLine item in validated.Lines.Take(500))
						{
							ListViewItem value = new ListViewItem(validated.IsSynced ? StudioTools.Clock((int)Math.Min(2147483647L, item.StartMs)) : "—")
							{
								SubItems = 
								{
									item.Text,
									LyricsWorkshopTools.LineMode(item, validated.IsSynced)
								}
							};
							preview.Items.Add(value);
						}
					}
					finally
					{
						preview.EndUpdate();
					}
					apply.Enabled = current() && pendingRecovery == null && !recoveryReadFailed;
					saveLrc.Enabled = validated.IsSynced;
					notice.Text = (current() ? ("Validated. Ready to apply to " + capturedTitle + ".") : "Validated draft kept. The song or source changed; load the current song before applying.") + ((validated.Lines.Count > 500) ? " Preview shows the first 500 lines." : "");
					return true;
				};
				Action load = delegate
				{
					draftTimer.Stop();
					recoveryRevision = recoveryStore.Advance();
					capturedTrack = trackIdentity;
					capturedLive = document;
					capturedCopy = LyricsWorkshopTools.Copy(document);
					capturedDuration = AudioDuration();
					capturedTitle = (string.IsNullOrWhiteSpace(title) ? "No track selected" : title);
					capturedArtist = artist ?? "";
					string text = LyricsWorkshopTools.InitialText(capturedCopy);
					if (capturedCopy != null && string.IsNullOrWhiteSpace(capturedCopy.Raw))
					{
						capturedCopy.Raw = text;
					}
					loading = true;
					editor.Text = ((text.Length <= 2000000) ? LyricsWorkshopTools.Normalize(text).Replace("\n", Environment.NewLine) : "");
					initialText = editor.Text;
					capturedSourceHash = WorkshopDraftStore.Fingerprint(LyricsWorkshopTools.Normalize(initialText));
					loading = false;
					applied = false;
					pendingRecovery = null;
					recoveryReadFailed = false;
					song.Text = capturedTitle + "  ·  " + capturedArtist + "\nCaptured source: " + ((capturedCopy == null) ? "No lyrics loaded — paste your own" : capturedCopy.Source);
					clearPreview();
					if (text.Length > 2000000)
					{
						notice.Text = "The loaded source is too large for the workshop. Paste a smaller draft; your current lyrics are unchanged.";
					}
					else if (!string.IsNullOrWhiteSpace(editor.Text))
					{
						validate();
					}
					else
					{
						notice.Text = "Paste lyrics, then choose Validate. Ctrl+Enter validates; Ctrl+Shift+Enter applies.";
					}
					recoveryStatus.Text = "Recovery is ready. Edits are saved after you pause typing.";
					if (!string.IsNullOrWhiteSpace(capturedTrack))
					{
						try
						{
							pendingRecovery = recoveryStore.Read(capturedTrack);
							if (pendingRecovery != null && LyricsWorkshopTools.Normalize(pendingRecovery.Text) == LyricsWorkshopTools.Normalize(initialText))
							{
								recoveryStore.Clear(capturedTrack, recoveryRevision);
								pendingRecovery = null;
							}
							if (pendingRecovery != null)
							{
								recoveryStatus.Text = "Unfinished draft saved " + pendingRecovery.SavedUtc.ToLocalTime().ToString("g") + ". Restore or discard to continue." + ((pendingRecovery.SourceHash == capturedSourceHash) ? "" : " The loaded lyric source has changed; review before applying.");
								apply.Enabled = false;
								notice.Text = "Choose Restore draft or Discard draft to continue. Your loaded lyrics are unchanged.";
							}
						}
						catch (Exception ex)
						{
							recoveryReadFailed = true;
							apply.Enabled = false;
							recoveryStatus.Text = "Recovery could not be read: " + ex.Message + " Discard it to start a new draft.";
						}
					}
					else
					{
						recoveryStatus.Text = "Choose a song to enable draft recovery.";
					}
					refreshRecoveryActions();
				};
				Button button = SignatureButton("Load current song", delegate
				{
					if (flushRecovery())
					{
						load();
					}
				});
				Button check = SignatureButton("Validate", delegate
				{
					validate();
				});
				apply = SignatureButton("Apply to this song", delegate
				{
					if (pendingRecovery != null || recoveryReadFailed)
					{
						notice.Text = "Choose Restore draft or Discard draft before applying. Your current lyrics are unchanged.";
					}
					else
					{
						try
						{
							if (this.TrackCheckRequested != null)
							{
								this.TrackCheckRequested(this, EventArgs.Empty);
							}
						}
						catch (Exception ex)
						{
							notice.Text = "Could not check the current song: " + ex.Message;
							return;
						}
						if (!current())
						{
							apply.Enabled = false;
							notice.Text = "The song or lyric source changed. Your draft is kept. Load the current song before applying.";
						}
						else if ((validated != null && !(validatedText != editor.Text)) || validate())
						{
							if (current())
							{
								LyricsDocument lyricsDocument = LyricsWorkshopTools.Copy(validated);
								lyricsDocument.Quality = 999;
								try
								{
									if (this.ManualLyricsSaved != null)
									{
										this.ManualLyricsSaved(lyricsDocument);
									}
									else
									{
										SetLyrics(lyricsDocument);
									}
									capturedLive = document;
									capturedCopy = LyricsWorkshopTools.Copy(lyricsDocument);
									initialText = editor.Text;
									applied = true;
									apply.Enabled = false;
									notice.Text = "Applied to " + capturedTitle + ((this.ManualLyricsSaved == null) ? " in this view." : " through the plugin's lyric cache.") + " Music files are untouched.";
									draftTimer.Stop();
									recoveryRevision = recoveryStore.Advance();
									try
									{
										recoveryStore.Clear(capturedTrack, recoveryRevision);
										recoveryStatus.Text = "Applied successfully. The recovery draft has been cleared.";
									}
									catch (Exception ex2)
									{
										recoveryStatus.Text = "Lyrics applied, but recovery cleanup failed: " + ex2.Message;
									}
									refreshRecoveryActions();
									return;
								}
								catch (Exception ex3)
								{
									notice.Text = "Could not apply the draft: " + ex3.Message;
									return;
								}
							}
							apply.Enabled = false;
							notice.Text = "The song changed before apply. Nothing was saved; your draft is kept.";
						}
					}
				});
				Action<bool> save = delegate(bool timed)
				{
					if ((validated != null && !(validatedText != editor.Text)) || validate())
					{
						LyricsDocument lyricsDocument = LyricsWorkshopTools.Copy(validated);
						if (!timed || lyricsDocument.IsSynced)
						{
							string text = ((!timed) ? EminenceExtras.PlainText(lyricsDocument) : ((lyricsDocument.Raw != null && lyricsDocument.Raw.IndexOf("start_ms:", StringComparison.OrdinalIgnoreCase) < 0) ? lyricsDocument.Raw : LyricsTools.ExportEnhancedLrc(lyricsDocument)));
							if (timed && string.IsNullOrWhiteSpace(text))
							{
								text = LyricsTools.ExportEnhancedLrc(lyricsDocument);
							}
							string text2 = string.Concat(from letter in capturedTitle.Take(64)
								select (!Path.GetInvalidFileNameChars().Contains(letter)) ? letter : '_');
							using SaveFileDialog saveFileDialog = new SaveFileDialog
							{
								Title = (timed ? "Save this workshop draft as LRC" : "Save this workshop draft as TXT"),
								FileName = text2 + (timed ? ".lrc" : ".txt"),
								Filter = (timed ? "LRC lyrics|*.lrc" : "Text lyrics|*.txt"),
								AddExtension = true,
								OverwritePrompt = true
							};
							if (saveFileDialog.ShowDialog(window) != DialogResult.OK)
							{
								return;
							}
							try
							{
								File.WriteAllText(saveFileDialog.FileName, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
								notice.Text = "Saved the captured draft. Applying it is a separate action.";
								return;
							}
							catch (Exception ex)
							{
								notice.Text = "Could not save the draft: " + ex.Message;
								return;
							}
						}
						notice.Text = "This draft has no timestamps. Save TXT or use Tap sync first.";
					}
				};
				Button saveText = SignatureButton("Save TXT…", delegate
				{
					save(obj: false);
				});
				saveLrc = SignatureButton("Save LRC…", delegate
				{
					save(obj: true);
				});
				restoreDraft = SignatureButton("Restore draft", delegate
				{
					if (pendingRecovery != null && string.Equals(pendingRecovery.Track, capturedTrack, StringComparison.Ordinal))
					{
						loading = true;
						editor.Text = LyricsWorkshopTools.Normalize(pendingRecovery.Text).Replace("\n", Environment.NewLine);
						loading = false;
						pendingRecovery = null;
						applied = false;
						recoveryRevision = recoveryStore.Advance();
						clearPreview();
						refreshRecoveryActions();
						recoveryStatus.Text = "Recovered into the editor. Validate and review before applying.";
						notice.Text = "Recovered draft only; your loaded lyrics are unchanged.";
						if (dirty())
						{
							draftTimer.Start();
						}
						editor.Focus();
					}
				});
				discardDraft = SignatureButton("Discard draft", delegate
				{
					if (pendingRecovery != null || recoveryReadFailed || !dirty() || MessageBox.Show(window, "Discard this unfinished draft? Your loaded lyrics will stay unchanged.", "Discard draft", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
					{
						draftTimer.Stop();
						recoveryRevision = recoveryStore.Advance();
						try
						{
							recoveryStore.Clear(capturedTrack, recoveryRevision);
						}
						catch (Exception ex)
						{
							recoveryStatus.Text = "Could not discard recovery: " + ex.Message;
							notice.Text = "Your draft is still here; nothing was discarded.";
							return;
						}
						pendingRecovery = null;
						recoveryReadFailed = false;
						loading = true;
						editor.Text = initialText;
						loading = false;
						applied = false;
						clearPreview();
						refreshRecoveryActions();
						recoveryStatus.Text = "Recovery draft discarded. Your loaded lyrics are unchanged.";
						notice.Text = "Ready to edit the captured source.";
					}
				});
				Button button2 = restoreDraft;
				DockStyle dock = (discardDraft.Dock = DockStyle.Fill);
				button2.Dock = dock;
				tableLayoutPanel4.Controls.Add(recoveryStatus, 0, 0);
				tableLayoutPanel4.Controls.Add(restoreDraft, 1, 0);
				tableLayoutPanel4.Controls.Add(discardDraft, 2, 0);
				flowLayoutPanel2.Controls.AddRange(new Control[5] { button, check, apply, saveText, saveLrc });
				editor.TextChanged += delegate
				{
					if (!loading)
					{
						clearPreview();
						applied = false;
						recoveryRevision = recoveryStore.Advance();
						draftTimer.Stop();
						refreshRecoveryActions();
						if (pendingRecovery == null && !recoveryReadFailed)
						{
							recoveryStatus.Text = "Saving your recovery draft after you pause typing…";
							draftTimer.Start();
						}
						notice.Text = "Draft edited. Validate before applying. Ctrl+Enter validates; Ctrl+Shift+Enter applies.";
					}
				};
				window.KeyDown += delegate(object sender, KeyEventArgs e)
				{
					if (e.Control && e.KeyCode == Keys.Return)
					{
						if (e.Shift)
						{
							if (apply.Enabled)
							{
								apply.PerformClick();
							}
							else if (validate() && apply.Enabled)
							{
								apply.PerformClick();
							}
						}
						else
						{
							check.PerformClick();
						}
						bool handled = (e.SuppressKeyPress = true);
						e.Handled = handled;
					}
					else if (e.Control && e.KeyCode == Keys.S)
					{
						saveText.PerformClick();
						bool handled2 = (e.SuppressKeyPress = true);
						e.Handled = handled2;
					}
				};
				System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer
				{
					Interval = 300
				};
				clock.Tick += delegate
				{
					if (!current())
					{
						apply.Enabled = false;
						notice.Text = "The song or lyric source changed. Your draft is kept. Save it or choose Load current song.";
					}
				};
				window.FormClosing += delegate(object sender, FormClosingEventArgs e)
				{
					if (!flushRecovery() && !closeLyricsWorkshopWithoutPrompt && !controlStopped)
					{
						e.Cancel = true;
					}
				};
				window.FormClosed += delegate
				{
					draftTimer.Stop();
					draftTimer.Dispose();
					recoveryRevision = recoveryStore.Advance();
					clock.Stop();
					clock.Dispose();
					if (lyricsWorkshopWindow == window)
					{
						lyricsWorkshopWindow = null;
					}
				};
				load();
				window.Show(FindForm());
				splitContainer2.SplitterDistance = Math.Max(220, splitContainer2.ClientSize.Width / 2);
				clock.Start();
				editor.Focus();
			}
		}
	}

	public delegate bool PlayerActionDelegate();

	public const short PluginInfoVersion = 1;

	public const short MinInterfaceVersion = 43;

	public const short MinApiRevision = 57;

	private const int MaximumDiagnosticBytes = 1048576;

	private MusicBeeApiInterface api;

	private PluginInfo about = new PluginInfo();

	private volatile KaraokeLyricsControl karaokeControl;

	private Control hostPanel;

	private string cacheFolder;

	private string currentTrackKey = "";

	private volatile int loadGeneration;

	private string onlineAttemptKey = "";

	private volatile bool stopping;

	private readonly object localLoadGate = new object();

	private readonly LocalLoadJob[] pendingLocalLoads = new LocalLoadJob[3];

	private readonly List<LocalLoadResult> pendingLocalResults = new List<LocalLoadResult>();

	private bool localLoaderRunning;

	private int artworkRevision;

	private volatile KaraokeLyricsControl localLoadTarget;

	private Func<string, string, Bitmap> artworkDecoder;

	private readonly object diagnosticQueueGate = new object();

	private readonly Queue<DiagnosticEntry> diagnosticQueue = new Queue<DiagnosticEntry>();

	private bool diagnosticWriterRunning;

	private static readonly object diagnosticFileGate = new object();

	public PluginInfo Initialise(IntPtr apiInterfacePtr)
	{
		api = default(MusicBeeApiInterface);
		api.Initialise(apiInterfacePtr);
		about.PluginInfoVersion = 1;
		about.Type = PluginType.General;
		about.Name = "Shadow Garden Karaoke";
		about.Description = "V35 999 Forever Edition — immersive synced lyrics, lyric cards, singing studio and local AI instrumentals. Made by Wade Stuurman.";
		about.Author = "Wade Stuurman";
		about.TargetApplication = "Shadow Garden Karaoke";
		Version version = typeof(Plugin).Assembly.GetName().Version;
		about.VersionMajor = (short)version.Major;
		about.VersionMinor = (short)version.Minor;
		about.Revision = (short)version.Build;
		about.MinInterfaceVersion = 43;
		about.MinApiRevision = 57;
		about.ReceiveNotifications = ReceiveNotificationFlags.PlayerEvents;
		about.ConfigurationPanelHeight = 0;
		try
		{
			string path = ((api.Setting_GetPersistentStoragePath != null) ? api.Setting_GetPersistentStoragePath() : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
			cacheFolder = Path.Combine(path, "ShadowGardenKaraoke");
			Directory.CreateDirectory(cacheFolder);
		}
		catch
		{
			cacheFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MusicBee", "ShadowGardenKaraoke");
			Directory.CreateDirectory(cacheFolder);
		}
		try
		{
			ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
		}
		catch
		{
		}
		return about;
	}

	public bool Configure(IntPtr panelHandle)
	{
		MessageBox.Show("Shadow Garden V35 — 999 Forever Edition\nMade by Wade Stuurman\n\nAdd Shadow Garden from MusicBee's Panel Arrangement / layout editor.\n\nClick the album cover for vinyl. Right-click for chorus and video controls.\nCtrl+Alt+C jumps to the chorus. Ctrl+Alt+L loops it.\nCtrl+Alt+V opens a muted local video synced to MusicBee.\nShift-drag the timeline to loop lines. Press Esc during a drag to cancel.\nCtrl+F searches across adjacent lines.\nAppearance (Ctrl+,): lyric size, album colours, subtitles and reduced motion.\nLyric card (Ctrl+Shift+S): select lyric lines and save a card as a PNG.\nStudio (Ctrl+Shift+V): singing, recordings and local AI instrumentals.\n\nExact word highlighting needs word-timed lyrics (Enhanced LRC or Lyricsfile).\nOrdinary LRC follows whole lines. Translation and romaji use your sidecar files.\n\nF1 shows shortcuts. Right-click for all tools and lyric-source options.", "Shadow Garden — Wade Stuurman", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
		return false;
	}

	public void SaveSettings()
	{
	}

	public void Close(PluginCloseReason reason)
	{
		stopping = true;
		loadGeneration++;
		CancelLocalLoads();
		KaraokeLyricsControl target = karaokeControl;
		if (target == null)
		{
			return;
		}
		try
		{
			if (target.IsHandleCreated && target.InvokeRequired)
			{
				target.BeginInvoke((MethodInvoker)delegate
				{
					if (!target.IsDisposed)
					{
						target.Stop();
					}
				});
			}
			else if (!target.IsDisposed)
			{
				target.Stop();
			}
		}
		catch (InvalidOperationException)
		{
		}
	}

	public void Uninstall()
	{
	}

	public int OnDockablePanelCreated(Control panel)
	{
		if (panel == null || panel.IsDisposed)
		{
			return -1;
		}
		QueuePanelAttach(panel);
		return -1;
	}

	private void QueuePanelAttach(Control panel)
	{
		if (panel == null || panel.IsDisposed)
		{
			return;
		}
		if (!panel.IsHandleCreated)
		{
			LogStartup("Dock panel handle not ready; waiting for HandleCreated.");
			EventHandler ready = null;
			ready = delegate
			{
				try
				{
					panel.HandleCreated -= ready;
				}
				catch
				{
				}
				QueuePanelAttach(panel);
			};
			panel.HandleCreated += ready;
			return;
		}
		try
		{
			if (panel.InvokeRequired)
			{
				LogStartup("Dock callback arrived off UI thread; queuing UI attach.");
				panel.BeginInvoke((MethodInvoker)delegate
				{
					if (!panel.IsDisposed)
					{
						AttachKaraokePanel(panel);
					}
				});
			}
			else
			{
				AttachKaraokePanel(panel);
			}
		}
		catch (InvalidOperationException ex)
		{
			LogStartup("Panel queue failed: " + ex.Message);
		}
		catch (Exception ex2)
		{
			LogStartup("Panel queue failed: " + ex2.GetType().Name + ": " + ex2.Message);
		}
	}

	private void AttachKaraokePanel(Control panel)
	{
		if (panel == null || panel.IsDisposed)
		{
			return;
		}
		if (panel.InvokeRequired)
		{
			try
			{
				panel.BeginInvoke((MethodInvoker)delegate
				{
					if (!panel.IsDisposed)
					{
						AttachKaraokePanel(panel);
					}
				});
				return;
			}
			catch
			{
				return;
			}
		}
		if (object.ReferenceEquals(hostPanel, panel) && karaokeControl != null && !karaokeControl.IsDisposed && object.ReferenceEquals(karaokeControl.Parent, panel))
		{
			karaokeControl.Dock = DockStyle.Fill;
			karaokeControl.Visible = true;
			karaokeControl.BringToFront();
			panel.Invalidate();
			return;
		}
		if (karaokeControl != null && !karaokeControl.IsDisposed)
		{
			try
			{
				karaokeControl.Stop();
			}
			catch
			{
			}
			try
			{
				if (karaokeControl.Parent != null)
				{
					karaokeControl.Parent.Controls.Remove(karaokeControl);
				}
				karaokeControl.Dispose();
			}
			catch
			{
			}
		}
		stopping = false;
		loadGeneration++;
		CancelLocalLoads();
		currentTrackKey = "";
		onlineAttemptKey = "";
		hostPanel = panel;
		KaraokeLyricsControl control = new KaraokeLyricsControl(api);
		control.Dock = DockStyle.Fill;
		control.CacheFolder = cacheFolder;
		control.RequestReload += delegate
		{
			ReloadCurrentTrack(forceOnline: false);
		};
		control.RequestOnlineRefresh += delegate
		{
			ReloadCurrentTrack(forceOnline: true);
		};
		control.TrackCheckRequested += delegate
		{
			PollCurrentTrack(forceReload: false);
		};
		control.ArtworkRefreshRequested += delegate
		{
			RefreshCurrentArtwork();
		};
		control.ManualLyricsSaved += delegate(LyricsDocument edited)
		{
			if (edited == null || string.IsNullOrEmpty(currentTrackKey))
			{
				throw new InvalidOperationException("Choose a song before saving edited lyrics.");
			}
			edited.Quality = 999;
			if (!LyricsLoader.TrySaveCache(cacheFolder, "manual|" + currentTrackKey, edited))
			{
				throw new IOException("The lyric cache could not be saved. Your draft is kept; check the cache folder and try again.");
			}
			KaraokeLyricsControl karaokeLyricsControl = karaokeControl;
			if (karaokeLyricsControl != null && !karaokeLyricsControl.IsDisposed)
			{
				karaokeLyricsControl.SetLyrics(edited);
			}
		};
		control.SourcePickerRequested += delegate
		{
			SelectLyricsSource();
		};
		karaokeControl = control;
		control.SetLoading("Starting Shadow Garden…");
		panel.Controls.Add(control);
		control.BringToFront();
		control.Visible = true;
		control.Invalidate();
		panel.Invalidate();
		LogStartup("Panel attached. UI thread=" + Thread.CurrentThread.ManagedThreadId + ", handle=" + control.IsHandleCreated + ", size=" + control.Width + "x" + control.Height);
		try
		{
			panel.BeginInvoke((MethodInvoker)delegate
			{
				if (!stopping && !control.IsDisposed && object.ReferenceEquals(control, karaokeControl))
				{
					PollCurrentTrack(forceReload: true);
				}
			});
		}
		catch (InvalidOperationException)
		{
			LogStartup("Initial track read deferred to polling timer.");
		}
	}

	private void LogStartup(string text)
	{
		if (string.IsNullOrWhiteSpace(cacheFolder))
		{
			return;
		}
		string text2 = (text ?? "").Replace('\r', ' ').Replace('\n', ' ');
		if (text2.Length > 2048)
		{
			text2 = text2.Substring(0, 2048) + "...";
		}
		DiagnosticEntry diagnosticEntry = new DiagnosticEntry();
		diagnosticEntry.Folder = cacheFolder;
		diagnosticEntry.Line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [T" + Thread.CurrentThread.ManagedThreadId + "] " + text2 + Environment.NewLine;
		DiagnosticEntry item = diagnosticEntry;
		lock (diagnosticQueueGate)
		{
			if (diagnosticQueue.Count >= 64)
			{
				diagnosticQueue.Dequeue();
			}
			diagnosticQueue.Enqueue(item);
			if (diagnosticWriterRunning)
			{
				return;
			}
			diagnosticWriterRunning = true;
		}
		ThreadPool.QueueUserWorkItem(delegate
		{
			DrainDiagnostics();
		});
	}

	private void DrainDiagnostics()
	{
		while (true)
		{
			DiagnosticEntry diagnosticEntry;
			lock (diagnosticQueueGate)
			{
				if (diagnosticQueue.Count == 0)
				{
					diagnosticWriterRunning = false;
					break;
				}
				diagnosticEntry = diagnosticQueue.Dequeue();
			}
			try
			{
				AppendDiagnosticLine(diagnosticEntry.Folder, diagnosticEntry.Line);
			}
			catch (Exception)
			{
			}
		}
	}

	private static void AppendDiagnosticLine(string folder, string line)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(line);
		lock (diagnosticFileGate)
		{
			Directory.CreateDirectory(folder);
			string text = Path.Combine(folder, "startup.log");
			string path = Path.Combine(folder, "startup.previous.log");
			if (File.Exists(text) && new FileInfo(text).Length + bytes.Length > 1048576)
			{
				using (FileStream fileStream = new FileStream(text, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					using FileStream fileStream2 = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
					fileStream.Position = Math.Max(0L, fileStream.Length - 1048576);
					byte[] array = new byte[8192];
					int count;
					while ((count = fileStream.Read(array, 0, array.Length)) > 0)
					{
						fileStream2.Write(array, 0, count);
					}
				}
				File.Delete(text);
			}
			using FileStream fileStream3 = new FileStream(text, FileMode.Append, FileAccess.Write, FileShare.Read);
			fileStream3.Write(bytes, 0, Math.Min(bytes.Length, 1048576));
		}
	}

	public List<ToolStripItem> GetHeaderMenuItems()
	{
		List<ToolStripItem> list = new List<ToolStripItem>();
		ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("Reload lyrics");
		toolStripMenuItem.Click += delegate
		{
			ReloadCurrentTrack(forceOnline: false);
		};
		list.Add(toolStripMenuItem);
		ToolStripMenuItem toolStripMenuItem2 = new ToolStripMenuItem("Force LRCLIB refresh");
		toolStripMenuItem2.Click += delegate
		{
			ReloadCurrentTrack(forceOnline: true);
		};
		list.Add(toolStripMenuItem2);
		ToolStripMenuItem toolStripMenuItem3 = new ToolStripMenuItem("Open karaoke cache folder");
		toolStripMenuItem3.Click += delegate
		{
			try
			{
				Directory.CreateDirectory(cacheFolder);
				Process.Start("explorer.exe", cacheFolder);
			}
			catch
			{
			}
		};
		list.Add(toolStripMenuItem3);
		ToolStripMenuItem toolStripMenuItem4 = new ToolStripMenuItem("Timing legend");
		toolStripMenuItem4.Click += delegate
		{
			MessageBox.Show("WORD SYNC • EXACT = real word timestamps from Lyricsfile or Enhanced LRC.\n\nLINE SYNC = normal line timestamps. Each line highlights at its start; individual word timing is unavailable.\n\nFor true singer-accurate highlighting, the lyrics source must contain word timestamps.", "Shadow Garden Karaoke");
		};
		list.Add(toolStripMenuItem4);
		ToolStripMenuItem toolStripMenuItem5 = new ToolStripMenuItem("Shadow Garden V35 / Wade Stuurman");
		toolStripMenuItem5.Click += delegate
		{
			MessageBox.Show("Shadow Garden V35 — Made by Wade Stuurman\n\nAutomatic track checks: every ~160 ms\nBackground results: locked to the active song\nOld lyrics: cleared on track change\n\nDetected track: " + ((karaokeControl == null) ? "(none)" : karaokeControl.CurrentTitle), "Shadow Garden V35 — Made by Wade Stuurman");
		};
		list.Add(toolStripMenuItem5);
		ToolStripMenuItem toolStripMenuItem6 = new ToolStripMenuItem("V8.1 — Open settings and recovery tools...");
		toolStripMenuItem6.Click += delegate
		{
			KaraokeLyricsControl karaokeLyricsControl = karaokeControl;
			if (karaokeLyricsControl != null && !karaokeLyricsControl.IsDisposed)
			{
				karaokeLyricsControl.OpenSettings();
			}
		};
		list.Add(toolStripMenuItem6);
		return list;
	}

	public void ReceiveNotification(string sourceFileUrl, NotificationType type)
	{
		if (stopping)
		{
			return;
		}
		switch (type)
		{
		case NotificationType.PluginStartup:
		case NotificationType.TrackChanged:
		case NotificationType.PlayStateChanged:
		case NotificationType.TrackChanging:
		case NotificationType.MusicBeeStarted:
			DispatchToPanel(delegate
			{
				PollCurrentTrack(forceReload: false);
			});
			break;
		case NotificationType.NowPlayingArtworkReady:
			DispatchToPanel(delegate
			{
				RefreshCurrentArtwork();
			});
			break;
		case NotificationType.NowPlayingLyricsReady:
			DispatchToPanel(delegate
			{
				RefreshReadyLyrics();
			});
			break;
		}
	}

	private void DispatchToPanel(MethodInvoker action)
	{
		KaraokeLyricsControl target = karaokeControl;
		if (stopping || target == null || target.IsDisposed || !target.IsHandleCreated)
		{
			return;
		}
		try
		{
			if (target.InvokeRequired)
			{
				target.BeginInvoke((MethodInvoker)delegate
				{
					if (!stopping && object.ReferenceEquals(target, karaokeControl) && !target.IsDisposed)
					{
						action();
					}
				});
			}
			else
			{
				action();
			}
		}
		catch (InvalidOperationException)
		{
		}
	}

	private TrackSnapshot ReadTrack()
	{
		TrackSnapshot trackSnapshot = new TrackSnapshot();
		trackSnapshot.Url = SafeCall(api.NowPlaying_GetFileUrl);
		trackSnapshot.Artist = SafeTag(MetaDataType.Artist);
		trackSnapshot.Title = SafeTag(MetaDataType.TrackTitle);
		trackSnapshot.Album = SafeTag(MetaDataType.Album);
		trackSnapshot.Duration = SafeDuration();
		return trackSnapshot;
	}

	private void PollCurrentTrack(bool forceReload)
	{
		if (stopping || karaokeControl == null || karaokeControl.IsDisposed)
		{
			return;
		}
		if (karaokeControl.InvokeRequired)
		{
			DispatchToPanel(delegate
			{
				PollCurrentTrack(forceReload);
			});
			return;
		}
		TrackSnapshot trackSnapshot = ReadTrack();
		string a = (trackSnapshot.IsEmpty ? "" : trackSnapshot.Key);
		if (forceReload || !string.Equals(a, currentTrackKey, StringComparison.Ordinal))
		{
			currentTrackKey = a;
			int generation = ++loadGeneration;
			onlineAttemptKey = "";
			if (trackSnapshot.IsEmpty)
			{
				karaokeControl.SetTrackIdentity("");
				karaokeControl.SetTrackHeader("", "");
				karaokeControl.SetLoading("Waiting for the next track…");
			}
			else
			{
				LoadTrack(trackSnapshot, generation, forceOnline: false);
			}
		}
	}

	private void ReloadCurrentTrack(bool forceOnline)
	{
		if (stopping || karaokeControl == null || karaokeControl.IsDisposed)
		{
			return;
		}
		if (karaokeControl.InvokeRequired)
		{
			DispatchToPanel(delegate
			{
				ReloadCurrentTrack(forceOnline);
			});
			return;
		}
		TrackSnapshot trackSnapshot = ReadTrack();
		currentTrackKey = (trackSnapshot.IsEmpty ? "" : trackSnapshot.Key);
		int generation = ++loadGeneration;
		onlineAttemptKey = "";
		if (trackSnapshot.IsEmpty)
		{
			karaokeControl.SetTrackIdentity("");
			karaokeControl.SetTrackHeader("", "");
			karaokeControl.SetLoading("Waiting for the next track…");
		}
		else
		{
			LoadTrack(trackSnapshot, generation, forceOnline);
		}
	}

	private void LoadTrack(TrackSnapshot track, int generation, bool forceOnline)
	{
		KaraokeLyricsControl karaokeLyricsControl = karaokeControl;
		if (!stopping && karaokeLyricsControl != null && !karaokeLyricsControl.IsDisposed && !karaokeLyricsControl.LoadingIsStopped)
		{
			WatchLocalLoadTarget(karaokeLyricsControl);
			karaokeLyricsControl.SetTrackHeader(track.Artist, track.Title);
			karaokeLyricsControl.SetTrackIdentity(track.Key);
			karaokeLyricsControl.SetAudioFile(track.Url);
            karaokeLyricsControl.SetUniverseAlbum(track.Album);
			karaokeLyricsControl.SetParallelLyrics(null);
			karaokeLyricsControl.SetLoading("Finding lyrics for this track…");
			QueueLocalLoad(new LocalLoadJob
			{
				Kind = 0,
				Track = track,
				Target = karaokeLyricsControl,
				Generation = generation,
				ArtworkRevision = ++artworkRevision,
				HostLyrics = SafeCall(api.NowPlaying_GetLyrics),
				ArtworkReference = ReadArtworkReference(),
				CacheFolder = cacheFolder,
				ForceOnline = forceOnline
			});
		}
	}

	private LyricsDocument LoadLocalLyrics(LocalLoadJob job)
	{
		TrackSnapshot track = job.Track;
		LyricsDocument lyricsDocument = LyricsLoader.LoadCache(job.CacheFolder, "manual|" + track.Key, track.Duration);
		if (lyricsDocument != null)
		{
			lyricsDocument.Source = "SAVED CHOICE • " + lyricsDocument.Source;
			lyricsDocument.Quality = 999;
		}
		LyricsDocument a = lyricsDocument ?? LyricsLoader.LoadLocalBest(track.Url, track.Duration);
		a = LyricsLoader.ChooseBetter(a, LyricsLoader.LoadCache(job.CacheFolder, track.Key, track.Duration));
		if (a == null && !string.IsNullOrWhiteSpace(track.Url) && !track.Url.StartsWith("http:", StringComparison.OrdinalIgnoreCase) && !track.Url.StartsWith("https:", StringComparison.OrdinalIgnoreCase))
		{
			a = LyricsLoader.LoadCache(job.CacheFolder, track.Url, track.Duration);
		}
		LyricsDocument b = LyricsLoader.ParseAny(job.HostLyrics, track.Duration, "MUSICBEE LYRICS");
		return LyricsLoader.ChooseBetter(a, b);
	}

	private void RefreshCurrentArtwork()
	{
		if (stopping || karaokeControl == null || karaokeControl.IsDisposed)
		{
			return;
		}
		if (karaokeControl.InvokeRequired)
		{
			DispatchToPanel(RefreshCurrentArtwork);
			return;
		}
		TrackSnapshot trackSnapshot = ReadTrack();
		if (!trackSnapshot.IsEmpty && string.Equals(trackSnapshot.Key, currentTrackKey, StringComparison.Ordinal))
		{
			WatchLocalLoadTarget(karaokeControl);
			QueueLocalLoad(new LocalLoadJob
			{
				Kind = 1,
				Track = trackSnapshot,
				Target = karaokeControl,
				Generation = loadGeneration,
				ArtworkRevision = ++artworkRevision,
				ArtworkReference = ReadArtworkReference()
			});
		}
	}

	private void RefreshReadyLyrics()
	{
		if (stopping || karaokeControl == null || karaokeControl.IsDisposed)
		{
			return;
		}
		if (karaokeControl.InvokeRequired)
		{
			DispatchToPanel(RefreshReadyLyrics);
			return;
		}
		PollCurrentTrack(forceReload: false);
		TrackSnapshot trackSnapshot = ReadTrack();
		if (!trackSnapshot.IsEmpty && string.Equals(trackSnapshot.Key, currentTrackKey, StringComparison.Ordinal))
		{
			WatchLocalLoadTarget(karaokeControl);
			QueueLocalLoad(new LocalLoadJob
			{
				Kind = 2,
				Track = trackSnapshot,
				Target = karaokeControl,
				Generation = loadGeneration,
				HostLyrics = SafeCall(api.NowPlaying_GetLyrics)
			});
		}
	}

	private void WatchLocalLoadTarget(KaraokeLyricsControl target)
	{
		if (object.ReferenceEquals(localLoadTarget, target))
		{
			return;
		}
		CancelLocalLoads();
		localLoadTarget = target;
		target.LoadingStopped += delegate
		{
			if (object.ReferenceEquals(localLoadTarget, target))
			{
				CancelLocalLoads();
			}
		};
		target.Disposed += delegate
		{
			if (object.ReferenceEquals(localLoadTarget, target))
			{
				CancelLocalLoads();
			}
		};
	}

	private void CancelLocalLoads()
	{
		lock (localLoadGate)
		{
			Array.Clear(pendingLocalLoads, 0, pendingLocalLoads.Length);
			foreach (LocalLoadResult pendingLocalResult in pendingLocalResults)
			{
				pendingLocalResult.Dispose();
			}
			pendingLocalResults.Clear();
			localLoadTarget = null;
		}
	}

	private bool LocalLoadIsCurrent(LocalLoadJob job)
	{
		if (!stopping && !job.Target.LoadingIsStopped && job.Generation == loadGeneration && object.ReferenceEquals(job.Target, karaokeControl))
		{
			return object.ReferenceEquals(job.Target, localLoadTarget);
		}
		return false;
	}

	private void QueueLocalLoad(LocalLoadJob job)
	{
		lock (localLoadGate)
		{
			pendingLocalLoads[job.Kind] = job;
			if (localLoaderRunning)
			{
				return;
			}
			localLoaderRunning = true;
		}
		ThreadPool.QueueUserWorkItem(delegate
		{
			DrainLocalLoads();
		});
	}

	private void DrainLocalLoads()
	{
		while (true)
		{
			LocalLoadJob localLoadJob = null;
			lock (localLoadGate)
			{
				for (int i = 0; i < pendingLocalLoads.Length; i++)
				{
					if (pendingLocalLoads[i] != null)
					{
						localLoadJob = pendingLocalLoads[i];
						pendingLocalLoads[i] = null;
						break;
					}
				}
				if (localLoadJob == null)
				{
					localLoaderRunning = false;
					break;
				}
			}
			if (!LocalLoadIsCurrent(localLoadJob))
			{
				continue;
			}
			LocalLoadResult result = new LocalLoadResult
			{
				Job = localLoadJob
			};
			try
			{
				if (localLoadJob.Kind == 0)
				{
					result.Parallel = ParallelLyrics.Load(localLoadJob.Track.Url, localLoadJob.Track.Duration);
					if (LocalLoadIsCurrent(localLoadJob))
					{
						result.Lyrics = LoadLocalLyrics(localLoadJob);
					}
				}
				else if (localLoadJob.Kind == 2)
				{
					result.Lyrics = LyricsLoader.ParseAny(localLoadJob.HostLyrics, localLoadJob.Track.Duration, "MUSICBEE LYRICS");
				}
				if (localLoadJob.Kind != 2 && LocalLoadIsCurrent(localLoadJob))
				{
					result.Artwork = ((artworkDecoder == null) ? DecodeAlbumArtwork(localLoadJob.Track.Url, localLoadJob.ArtworkReference) : artworkDecoder(localLoadJob.Track.Url, localLoadJob.ArtworkReference));
				}
			}
			catch (Exception ex)
			{
				LogStartup("Local track load failed: " + ex.GetType().Name + ": " + ex.Message);
			}
			lock (localLoadGate)
			{
				if (!LocalLoadIsCurrent(localLoadJob))
				{
					result.Dispose();
					continue;
				}
				for (int num = pendingLocalResults.Count - 1; num >= 0; num--)
				{
					if (pendingLocalResults[num].Job.Kind == localLoadJob.Kind || !LocalLoadIsCurrent(pendingLocalResults[num].Job))
					{
						pendingLocalResults[num].Dispose();
						pendingLocalResults.RemoveAt(num);
					}
				}
				pendingLocalResults.Add(result);
			}
			try
			{
				localLoadJob.Target.BeginInvoke((MethodInvoker)delegate
				{
					ApplyLocalLoad(result);
				});
			}
			catch (InvalidOperationException)
			{
				lock (localLoadGate)
				{
					pendingLocalResults.Remove(result);
					result.Dispose();
				}
			}
		}
	}

	private void ApplyLocalLoad(LocalLoadResult result)
	{
		lock (localLoadGate)
		{
			if (!pendingLocalResults.Remove(result))
			{
				return;
			}
		}
		try
		{
			LocalLoadJob job = result.Job;
			if (!LocalLoadIsCurrent(job) || job.Target.IsDisposed || !string.Equals(job.Track.Key, currentTrackKey, StringComparison.Ordinal))
			{
				return;
			}
			KaraokeLyricsControl target = job.Target;
			if (job.Kind == 0)
			{
				target.SetParallelLyrics(result.Parallel);
			}
			if (job.Kind != 2 && job.ArtworkRevision == artworkRevision && result.Artwork != null)
			{
				target.SetAlbumArtwork(result.Artwork);
			}
			LyricsDocument lyricsDocument = LyricsLoader.ChooseBetter(target.Document, result.Lyrics);
			if (lyricsDocument != null && !object.ReferenceEquals(lyricsDocument, target.Document))
			{
				target.SetLyrics(lyricsDocument);
			}
			if (job.Kind == 0)
			{
				bool flag = !target.OfflineLyrics && (job.ForceOnline || lyricsDocument == null || (!lyricsDocument.HasTrueWordTiming && lyricsDocument.Quality < 999));
				if (target.OfflineLyrics && lyricsDocument == null)
				{
					target.SetLoading("Offline mode: add local lyrics or use a cached source.");
				}
				if (flag)
				{
					FetchBetterLyrics(job.Track, job.Generation, job.ForceOnline);
				}
				else
				{
					onlineAttemptKey = job.Track.Key;
				}
			}
		}
		finally
		{
			result.Dispose();
		}
	}

	private void FetchBetterLyrics(TrackSnapshot track, int generation, bool forceOnline)
	{
		if ((karaokeControl != null && karaokeControl.OfflineLyrics) || string.IsNullOrWhiteSpace(track.Artist) || string.IsNullOrWhiteSpace(track.Title) || (!forceOnline && string.Equals(onlineAttemptKey, track.Key, StringComparison.Ordinal)))
		{
			return;
		}
		onlineAttemptKey = track.Key;
		string requestKey = track.Key;
		string artist = track.Artist;
		string title = track.Title;
		string album = track.Album;
		int duration = track.Duration;
		KaraokeLyricsControl target = karaokeControl;
		ThreadPool.QueueUserWorkItem(delegate
		{
			if (!stopping && generation == loadGeneration && target != null && !target.OfflineLyrics)
			{
				LyricsDocument online = LyricsLoader.FetchFromLrcLib(artist, title, album, duration);
				if (online != null)
				{
					LyricsLoader.SaveCache(cacheFolder, requestKey, online);
				}
				if (!stopping && generation == loadGeneration && target != null && !target.IsDisposed)
				{
					try
					{
						target.BeginInvoke((MethodInvoker)delegate
						{
							if (!stopping && !target.IsDisposed && !target.OfflineLyrics && object.ReferenceEquals(target, karaokeControl) && generation == loadGeneration && string.Equals(requestKey, currentTrackKey, StringComparison.Ordinal))
							{
								if (online == null)
								{
									if (target.Document == null)
									{
										target.SetLoading("No synchronized lyrics found for this song.");
									}
								}
								else
								{
									LyricsDocument document = target.Document;
									if (document == null || online.Quality > document.Quality)
									{
										target.SetLyrics(online);
									}
								}
							}
						});
					}
					catch (InvalidOperationException)
					{
					}
				}
			}
		});
	}

	private Bitmap FindAlbumArtwork(string fileUrl)
	{
		return DecodeAlbumArtwork(fileUrl, ReadArtworkReference());
	}

	private string ReadArtworkReference()
	{
		try
		{
			if (api.NowPlaying_GetArtwork != IntPtr.Zero)
			{
				NowPlaying_GetArtworkDelegate nowPlaying_GetArtworkDelegate = HostApiDelegates.Get<NowPlaying_GetArtworkDelegate>(api.NowPlaying_GetArtwork);
				return nowPlaying_GetArtworkDelegate() ?? "";
			}
		}
		catch (Exception ex)
		{
			LogStartup("Artwork API error: " + ex.GetType().Name + ": " + ex.Message);
		}
		return "";
	}

	private Bitmap DecodeAlbumArtwork(string fileUrl, string reference)
	{
		Bitmap bitmap = LoadArtworkReference(reference);
		if (bitmap != null)
		{
			ReportArtwork("MusicBee");
			return bitmap;
		}
		
		try
		{
			string text = ((fileUrl == null) ? "" : fileUrl.Trim().Trim('"'));
			if (Uri.TryCreate(text, UriKind.Absolute, out var result) && result.IsFile)
			{
				text = result.LocalPath;
			}
			if (!File.Exists(text))
			{
				ReportArtwork("fallback");
				return null;
			}
			string directoryName = Path.GetDirectoryName(text);
			string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(text);
			string[] array = new string[16]
			{
				Path.Combine(directoryName, "cover.jpg"),
				Path.Combine(directoryName, "folder.jpg"),
				Path.Combine(directoryName, "front.jpg"),
				Path.Combine(directoryName, "album.jpg"),
				Path.Combine(directoryName, "cover.jpeg"),
				Path.Combine(directoryName, "folder.jpeg"),
				Path.Combine(directoryName, "front.jpeg"),
				Path.Combine(directoryName, "album.jpeg"),
				Path.Combine(directoryName, "cover.png"),
				Path.Combine(directoryName, "folder.png"),
				Path.Combine(directoryName, "front.png"),
				Path.Combine(directoryName, "album.png"),
				Path.Combine(directoryName, "AlbumArtSmall.jpg"),
				Path.Combine(directoryName, fileNameWithoutExtension + ".jpg"),
				Path.Combine(directoryName, fileNameWithoutExtension + ".jpeg"),
				Path.Combine(directoryName, fileNameWithoutExtension + ".png")
			};
			foreach (string text2 in array)
			{
				if (File.Exists(text2))
				{
					using (Image original = Image.FromFile(text2))
					{
						ReportArtwork("local cover");
						return ResizeArtwork(original);
					}
				}
			}
		}
		catch (Exception ex)
		{
			LogStartup("Folder artwork error: " + ex.GetType().Name + ": " + ex.Message);
		}
		ReportArtwork("fallback");
		return null;
	}

	private Bitmap LoadArtworkReference(string reference)
	{
		if (string.IsNullOrWhiteSpace(reference))
		{
			return null;
		}
		string text = reference.Trim().Trim('"');
		try
		{
			string text2 = text;
			if (Uri.TryCreate(text, UriKind.Absolute, out var result))
			{
				text2 = (result.IsFile ? result.LocalPath : "");
			}
			if (!string.IsNullOrWhiteSpace(text2) && File.Exists(text2))
			{
				using (Image original = Image.FromFile(text2))
				{
					return ResizeArtwork(original);
				}
			}
		}
		catch
		{
		}
		try
		{
			string text3 = text;
			int num = text3.IndexOf(',');
			if (text3.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase) && num >= 0)
			{
				text3 = text3.Substring(num + 1);
			}
			if (text3.Length > 64 && text3.Length <= 18000000 && text3.IndexOf("://", StringComparison.Ordinal) < 0 && text3.IndexOf('\\') < 0)
			{
				byte[] buffer = Convert.FromBase64String(text3);
				using MemoryStream stream = new MemoryStream(buffer);
				using Image original2 = Image.FromStream(stream);
				return ResizeArtwork(original2);
			}
		}
		catch
		{
		}
		return null;
	}

	private string lastArtworkSource;
    private void ReportArtwork(string source)
    {
        if (Interlocked.Exchange(ref lastArtworkSource, source) != source)
            LogStartup("Artwork source: " + source);
    }

    private static Bitmap ResizeArtwork(Image original)
	{
		Bitmap bitmap = new Bitmap(700, 700);
		using Graphics graphics = Graphics.FromImage(bitmap);
		graphics.Clear(Color.FromArgb(6, 4, 11));
		graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
		float num = Math.Min(700f / (float)original.Width, 700f / (float)original.Height);
		int num2 = Math.Max(1, (int)((float)original.Width * num));
		int num3 = Math.Max(1, (int)((float)original.Height * num));
		graphics.DrawImage(original, (700 - num2) / 2, (700 - num3) / 2, num2, num3);
		return bitmap;
	}

	private void SelectLyricsSource()
	{
		TrackSnapshot track = ReadTrack();
		KaraokeLyricsControl target = karaokeControl;
		if (track.IsEmpty || target == null || target.IsDisposed)
		{
			return;
		}
		string key = track.Key;
		int generation = loadGeneration;
		List<LyricsDocument> candidates = new List<LyricsDocument>();
		LyricsDocument lyricsDocument = LyricsLoader.LoadLocalBest(track.Url, track.Duration);
		LyricsDocument lyricsDocument2 = LyricsLoader.LoadCache(cacheFolder, key, track.Duration);
		LyricsDocument lyricsDocument3 = LyricsLoader.ParseAny(SafeCall(api.NowPlaying_GetLyrics), track.Duration, "MUSICBEE LYRICS");
		LyricsDocument[] array = new LyricsDocument[4] { lyricsDocument, lyricsDocument2, lyricsDocument3, target.Document };
		foreach (LyricsDocument doc in array)
		{
			if (doc != null && doc.IsSynced && !candidates.Any((LyricsDocument d) => d.Raw == doc.Raw))
			{
				candidates.Add(doc);
			}
		}
		if (target.OfflineLyrics)
		{
			LyricsDocument lyricsDocument4 = LyricsTools.ChooseSource(target.FindForm(), candidates.OrderByDescending((LyricsDocument d) => d.Quality).ToList());
			if (lyricsDocument4 != null && !stopping && generation == loadGeneration && key == currentTrackKey && !target.IsDisposed && object.ReferenceEquals(target, karaokeControl))
			{
				if (!LyricsLoader.TrySaveCache(cacheFolder, "manual|" + key, lyricsDocument4))
				{
					MessageBox.Show(target.FindForm(), "The lyric cache could not be saved. The current lyrics are unchanged.", "Lyrics not saved");
					return;
				}
				lyricsDocument4.Quality = 999;
				target.SetLyrics(lyricsDocument4);
			}
			return;
		}
		target.SetStatus("Looking for alternate LRCLIB lyrics…");
		ThreadPool.QueueUserWorkItem(delegate
		{
			if (!stopping && generation == loadGeneration && !target.OfflineLyrics)
			{
				List<LyricsDocument> list = LyricsLoader.FetchCandidatesFromLrcLib(track.Artist, track.Title, track.Duration);
				foreach (LyricsDocument doc2 in list)
				{
					if (!candidates.Any((LyricsDocument d) => d.Raw == doc2.Raw))
					{
						candidates.Add(doc2);
					}
				}
				DispatchToPanel(delegate
				{
					if (generation == loadGeneration && !(key != currentTrackKey) && !target.IsDisposed && !target.OfflineLyrics)
					{
						LyricsDocument lyricsDocument5 = LyricsTools.ChooseSource(target.FindForm(), candidates.OrderByDescending((LyricsDocument d) => d.Quality).ToList());
						if (lyricsDocument5 != null && !stopping && generation == loadGeneration && !(key != currentTrackKey) && !target.IsDisposed && !target.OfflineLyrics && object.ReferenceEquals(target, karaokeControl))
						{
							if (!LyricsLoader.TrySaveCache(cacheFolder, "manual|" + key, lyricsDocument5))
							{
								MessageBox.Show(target.FindForm(), "The lyric cache could not be saved. The current lyrics are unchanged.", "Lyrics not saved");
							}
							else
							{
								lyricsDocument5.Quality = 999;
								target.SetLyrics(lyricsDocument5);
							}
						}
					}
				});
			}
		});
	}

	private string SafeTag(MetaDataType type)
	{
		try
		{
			if (api.NowPlaying_GetFileTag == null)
			{
				return "";
			}
			return api.NowPlaying_GetFileTag(type) ?? "";
		}
		catch
		{
			return "";
		}
	}

	private int SafeDuration()
	{
		try
		{
			if (api.NowPlaying_GetDuration == null)
			{
				return 0;
			}
			return api.NowPlaying_GetDuration();
		}
		catch
		{
			return 0;
		}
	}

	private static string SafeCall(NowPlaying_GetFileUrlDelegate fn)
	{
		try
		{
			return (fn == null) ? "" : (fn() ?? "");
		}
		catch
		{
			return "";
		}
	}

	private static string SafeCall(NowPlaying_GetLyricsDelegate fn)
	{
		try
		{
			return (fn == null) ? "" : (fn() ?? "");
		}
		catch
		{
			return "";
		}
	}
}
public sealed class AuthoritativeLyricClock
{
	private int lastPosition;

	public void Reset()
	{
		lastPosition = 0;
	}

	public int Read(Func<int> readPosition, int offsetMilliseconds)
	{
		TryRead(readPosition, offsetMilliseconds, out var position);
		return position;
	}

	public bool TryRead(Func<int> readPosition, int offsetMilliseconds, out int position)
	{
		bool result = false;
		try
		{
			if (readPosition != null)
			{
				lastPosition = readPosition();
				result = true;
			}
		}
		catch
		{
		}
		long val = (long)lastPosition + (long)offsetMilliseconds;
		position = (int)Math.Max(-2147483648L, Math.Min(2147483647L, val));
		return result;
	}
}
public static class EstimatedWordTiming
{
	public static bool Populate(Plugin.LyricLine line)
	{
		if (line == null || line.StartMs < 0 || line.EndMs <= line.StartMs || string.IsNullOrWhiteSpace(line.Text) || Plugin.LyricTimeline.IsSectionHeading(line.Text) || line.Words == null || line.Words.Count != 0)
		{
			return false;
		}
		MatchCollection matchCollection = Regex.Matches(line.Text, "\\S+\\s*");
		long num = line.EndMs - line.StartMs;
		if (matchCollection.Count == 0 || matchCollection.Count > num || matchCollection.Count > 9000)
		{
			return false;
		}
		List<double> list = new List<double>(matchCollection.Count);
		double num2 = 0.0;
		long num3 = 0L;
		foreach (Match item in matchCollection)
		{
			string text = item.Value.Trim();
			double num4 = Math.Max(1.0, (double)text.Length * 0.32);
			if (text.EndsWith(",") || text.EndsWith(";") || text.EndsWith(":"))
			{
				num4 += 0.8;
			}
			if (text.EndsWith(".") || text.EndsWith("!") || text.EndsWith("?"))
			{
				num4 += 1.5;
			}
			list.Add(num4);
			num2 += num4;
			num3 += (long)(num4 * 240.0);
		}
		long num5 = Math.Min(num, Math.Max(matchCollection.Count, Math.Max(900L, Math.Min(9000L, num3))));
		long num6 = line.StartMs + num5;
		long num7 = line.StartMs;
		double num8 = 0.0;
		List<Plugin.LyricWord> list2 = new List<Plugin.LyricWord>(matchCollection.Count);
		for (int i = 0; i < matchCollection.Count; i++)
		{
			num8 += list[i];
			long val = ((i == matchCollection.Count - 1) ? num6 : (line.StartMs + (long)((double)num5 * (num8 / num2))));
			int num9 = matchCollection.Count - i - 1;
			long num10 = Math.Max(num7 + 1, Math.Min(num6 - num9, val));
			list2.Add(new Plugin.LyricWord
			{
				Text = matchCollection[i].Value,
				StartMs = num7,
				EndMs = num10,
				Estimated = true,
				EndIsInferred = true
			});
			num7 = num10;
		}
		line.Words.AddRange(list2);
		return true;
	}

	public static bool RepairInvalid(Plugin.LyricLine line)
	{
		if (line == null || line.StartMs < 0 || line.EndMs <= line.StartMs || string.IsNullOrWhiteSpace(line.Text) || Plugin.LyricTimeline.IsSectionHeading(line.Text) || line.Words == null || line.Words.Count == 0)
		{
			return false;
		}
		bool flag = true;
		long num = line.StartMs;
		int num2 = 0;
		foreach (Plugin.LyricWord word in line.Words)
		{
			if (word == null || !word.Estimated)
			{
				return false;
			}
			if (word.StartMs < num || word.EndMs <= word.StartMs || word.EndMs > line.EndMs)
			{
				flag = false;
			}
			num = word.EndMs;
			string text = (word.Text ?? "").Trim();
			int num3 = ((text.Length == 0) ? (-1) : line.Text.IndexOf(text, num2, StringComparison.Ordinal));
			if (num3 < 0 || !string.IsNullOrWhiteSpace(line.Text.Substring(num2, num3 - num2)))
			{
				flag = false;
			}
			if (num3 >= 0)
			{
				num2 = num3 + text.Length;
			}
		}
		if (!string.IsNullOrWhiteSpace(line.Text.Substring(num2)))
		{
			flag = false;
		}
		if (flag)
		{
			return false;
		}
		line.Words.Clear();
		Populate(line);
		return true;
	}
}
public static class FlowInterludeTimeline
{
	public struct Frame
	{
		public bool Show;

		public bool Intro;

		public int NextIndex;

		public long Remaining;

		public long GapStart;

		public float Arrival;
	}

	public static Frame Sample(Plugin.LyricsDocument document, long position)
	{
		Frame result = new Frame
		{
			NextIndex = -1
		};
		if (document == null || !document.IsSynced || document.Lines == null || document.Lines.Count == 0)
		{
			return result;
		}
		int num = -1;
		int num2 = -1;
		long num3 = long.MaxValue;
		for (int i = 0; i < document.Lines.Count; i++)
		{
			Plugin.LyricLine line = document.Lines[i];
			if (!SignatureLayout.IsSeekable(document, line))
			{
				continue;
			}
			long num4 = Plugin.LyricTimeline.VocalStart(line);
			if (num4 <= position)
			{
				if (Plugin.LyricTimeline.IsSinging(line, position))
				{
					return result;
				}
				num = i;
			}
			else if (num4 < num3)
			{
				num2 = i;
				num3 = num4;
			}
		}
		if (num2 < 0 || num3 <= position)
		{
			return result;
		}
		bool flag = num < 0;
		long num5 = 0L;
		if (flag)
		{
			if (num3 < 1250)
			{
				return result;
			}
		}
		else
		{
			Plugin.LyricLine line2 = document.Lines[num];
			if (!Plugin.LyricTimeline.HasConfirmedEnd(line2))
			{
				return result;
			}
			num5 = Plugin.LyricTimeline.VocalEnd(line2);
			if (num5 < 0 || num3 - num5 < 1800 || position < num5 + 160)
			{
				return result;
			}
		}
		result.Show = true;
		result.Intro = flag;
		result.NextIndex = num2;
		result.Remaining = num3 - position;
		result.GapStart = num5;
		result.Arrival = Plugin.LyricTimeline.Clamp01(1f - (float)result.Remaining / 3000f);
		return result;
	}
}
public static class LyricFrameCadence
{
	public const int IdleMilliseconds = 100;

	public const int HiddenMilliseconds = 200;

	public static int Interval(int requestedFps, bool playing, bool visible, bool hasMotion)
	{
		if (!visible)
		{
			return 200;
		}
		if (!playing && !hasMotion)
		{
			return 100;
		}
		int num = Math.Max(20, Math.Min(60, requestedFps));
		return 1000 / num;
	}
}
internal sealed class AudioPeakMeter : IDisposable
{
	[ComImport]
	[Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
	private class MMDeviceEnumeratorClass
	{
	}

	[ComImport]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
	private interface IMMDeviceEnumerator
	{
		void EnumAudioEndpoints(int flow, int mask, out IntPtr collection);

		void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);

		void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);

		void RegisterEndpointNotificationCallback(IntPtr callback);

		void UnregisterEndpointNotificationCallback(IntPtr callback);
	}

	[ComImport]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	[Guid("D666063F-1587-4E43-81F1-B948E807363F")]
	private interface IMMDevice
	{
		void Activate(ref Guid iid, int clsCtx, IntPtr activation, [MarshalAs(UnmanagedType.IUnknown)] out object meter);

		void OpenPropertyStore(int access, out IntPtr store);

		void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);

		void GetState(out int state);
	}

	[ComImport]
	[Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IAudioMeterInformation
	{
		void GetPeakValue(out float peak);

		void GetMeteringChannelCount(out int count);

		void GetChannelsPeakValues(int count, [Out] float[] peaks);

		void QueryHardwareSupport(out int mask);
	}

	private IMMDeviceEnumerator enumerator;

	private IMMDevice endpoint;

	private IAudioMeterInformation meter;

	private int retryAfterTick;

	public float ReadPeak()
	{
		try
		{
			if (meter == null)
			{
				int tickCount = Environment.TickCount;
				if (tickCount - retryAfterTick < 0)
				{
					return 0f;
				}
				enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorClass();
				enumerator.GetDefaultAudioEndpoint(0, 1, out endpoint);
				Guid iid = new Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064");
				endpoint.Activate(ref iid, 23, IntPtr.Zero, out var obj);
				meter = obj as IAudioMeterInformation;
			}
			if (meter == null)
			{
				return 0f;
			}
			meter.GetPeakValue(out var peak);
			return Math.Max(0f, Math.Min(1f, peak));
		}
		catch
		{
			Dispose();
			retryAfterTick = Environment.TickCount + 4000;
			return 0f;
		}
	}

	public void Dispose()
	{
		if (meter != null)
		{
			Marshal.ReleaseComObject(meter);
			meter = null;
		}
		if (endpoint != null)
		{
			Marshal.ReleaseComObject(endpoint);
			endpoint = null;
		}
		if (enumerator != null)
		{
			Marshal.ReleaseComObject(enumerator);
			enumerator = null;
		}
	}
}
public static class EminenceExtras
{
	public static Rectangle KeepVisible(Rectangle desired, Rectangle[] workingAreas)
	{
		if (workingAreas == null || workingAreas.Length == 0)
		{
			return desired;
		}
		foreach (Rectangle a in workingAreas)
		{
			Rectangle rectangle = Rectangle.Intersect(a, desired);
			if (rectangle.Width >= 90 && rectangle.Height >= 70)
			{
				return desired;
			}
		}
		Rectangle rectangle2 = workingAreas[0];
		int num = Math.Max(280, Math.Min(desired.Width, rectangle2.Width));
		int num2 = Math.Max(160, Math.Min(desired.Height, rectangle2.Height));
		return new Rectangle(Math.Max(rectangle2.Left, Math.Min(rectangle2.Right - num, desired.X)), Math.Max(rectangle2.Top, Math.Min(rectangle2.Bottom - num2, desired.Y)), num, num2);
	}

	public static string LrcStamp(long millis)
	{
		millis = Math.Max(0L, millis);
		long num = millis / 60000;
		long num2 = millis % 60000;
		return string.Format(CultureInfo.InvariantCulture, "[{0:00}:{1:00}.{2:000}]", num, num2 / 1000, num2 % 1000);
	}

	public static string StandardLrc(Plugin.LyricsDocument doc)
	{
		if (doc == null)
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder();
		foreach (Plugin.LyricLine line in doc.Lines)
		{
			if (doc.IsSynced)
			{
				stringBuilder.Append(LrcStamp(line.StartMs));
			}
			stringBuilder.AppendLine(line.Text ?? "");
		}
		return stringBuilder.ToString();
	}

	public static string PlainText(Plugin.LyricsDocument doc)
	{
		if (doc == null)
		{
			return "";
		}
		return string.Join(Environment.NewLine, doc.Lines.Select((Plugin.LyricLine line) => line.Text ?? "").ToArray());
	}

	public static string QualityReport(Plugin.LyricsDocument doc)
	{
		if (doc == null)
		{
			return "No lyrics loaded";
		}
		int num = 0;
		int num2 = 0;
		foreach (Plugin.LyricLine line in doc.Lines)
		{
			foreach (Plugin.LyricWord word in line.Words)
			{
				if (word.Estimated)
				{
					num2++;
				}
				else
				{
					num++;
				}
			}
		}
		return doc.TimingBadge + Environment.NewLine + "Source: " + doc.Source + Environment.NewLine + "Lines: " + doc.Lines.Count + Environment.NewLine + "Verified word timestamps: " + num + Environment.NewLine + "Estimated word timings: " + num2 + Environment.NewLine + "Synchronized lines: " + doc.IsSynced;
	}

	public static int SectionIndex(Plugin.LyricsDocument doc, int active, bool forward)
	{
		if (doc == null || doc.Lines.Count == 0)
		{
			return -1;
		}
		int num = (forward ? 1 : (-1));
		int num2 = active + num;
		while (num2 >= 0 && num2 < doc.Lines.Count)
		{
			if (Plugin.LyricTimeline.IsSectionHeading(doc.Lines[num2].Text))
			{
				if (forward && num2 + 1 < doc.Lines.Count)
				{
					return num2 + 1;
				}
				if (forward)
				{
					return num2;
				}
				if (num2 + 1 < active)
				{
					return num2 + 1;
				}
				num2 += num;
			}
			else
			{
				num2 += num;
			}
		}
		if (!forward)
		{
			return 0;
		}
		return doc.Lines.Count - 1;
	}

	public static string SongPath(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return "";
		}
		string text = key.Split('\u001f')[0];
		if (text.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
		{
			try
			{
				return new Uri(text).LocalPath;
			}
			catch
			{
				return "";
			}
		}
		return text;
	}

	public static string ValidatedPreferences(string input)
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		hashSet.Add("signatureStyle");
		hashSet.Add("signatureAlbumColor");
		hashSet.Add("signatureLineScale");
		hashSet.Add("mode");
		hashSet.Add("offset");
		hashSet.Add("glow");
		hashSet.Add("focus");
		hashSet.Add("solo");
		hashSet.Add("contrast");
		hashSet.Add("reducedMotion");
		hashSet.Add("instrumental");
		hashSet.Add("center");
		hashSet.Add("size");
		hashSet.Add("fps");
		hashSet.Add("sigil");
		hashSet.Add("header");
		hashSet.Add("progress");
		hashSet.Add("background");
		hashSet.Add("image");
		hashSet.Add("monitor");
		hashSet.Add("fullArt");
		hashSet.Add("albumBackground");
		hashSet.Add("perSongTiming");
		hashSet.Add("atomicEffects");
		hashSet.Add("theme");
		hashSet.Add("showRomaji");
		hashSet.Add("showTranslation");
		hashSet.Add("floatingTopmost");
		hashSet.Add("immersiveToolbar");
		hashSet.Add("audioReactive");
		hashSet.Add("safeMode");
		hashSet.Add("miniOpacity");
		hashSet.Add("miniClickThrough");
		hashSet.Add("miniLocked");
		hashSet.Add("backgroundDim");
		hashSet.Add("repeatLine");
		hashSet.Add("showHelpOnStart");
		hashSet.Add("studioChrome");
		hashSet.Add("requiemPreset");
		hashSet.Add("accentChoice");
		hashSet.Add("customAccentArgb");
		hashSet.Add("timelineMarkers");
		hashSet.Add("offlineLyrics");
		hashSet.Add("miniRequiem");
		hashSet.Add("miniLayout");
		hashSet.Add("miniNextLine");
		hashSet.Add("miniFontScale");
		hashSet.Add("practicePreRoll");
		HashSet<string> hashSet2 = hashSet;
		StringBuilder stringBuilder = new StringBuilder();
		string[] array = (input ?? "").Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
		foreach (string text in array)
		{
			int num = text.IndexOf('=');
			if (num <= 0 || text.Length > 4096)
			{
				continue;
			}
			string text2 = text.Substring(0, num).Trim();
			if (hashSet2.Contains(text2))
			{
				string text3 = text.Substring(num + 1).Trim();
				if (text3.IndexOf('\0') == -1)
				{
					stringBuilder.Append(text2).Append('=').AppendLine(text3);
				}
			}
		}
		return stringBuilder.ToString();
	}
}
public sealed class EminenceFloatingWindow : Form
{
	private bool clickThrough;

	public bool ClickThrough
	{
		get
		{
			return clickThrough;
		}
		set
		{
			if (clickThrough != value)
			{
				clickThrough = value;
				if (base.IsHandleCreated)
				{
					RecreateHandle();
				}
			}
		}
	}

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			if (clickThrough)
			{
				createParams.ExStyle |= 524320;
			}
			return createParams;
		}
	}
}
public static partial class StudioTools
{
	public static string TimingLabel(Plugin.LyricsDocument doc, int index)
	{
		if (doc == null)
		{
			return "NO LYRICS";
		}
		if (!doc.IsSynced)
		{
			return "STATIC LYRICS";
		}
		if (index < 0 || index >= doc.Lines.Count)
		{
			return "LINE SYNC";
		}
		List<Plugin.LyricWord> words = doc.Lines[index].Words;
		if (SignatureLayout.HasExactWords(doc.Lines[index]))
		{
			return "EXACT WORD SYNC";
		}
		if (words.Any((Plugin.LyricWord w) => !w.Estimated))
		{
			return "MIXED WORD TIMING";
		}
		return "LINE SYNC";
	}

	public static int SeekPosition(double fraction, int duration)
	{
		if (duration <= 0 || double.IsNaN(fraction))
		{
			return 0;
		}
		fraction = Math.Max(0.0, Math.Min(1.0, fraction));
		return (int)Math.Min(duration, Math.Round(fraction * (double)duration));
	}

	public static List<int> FindLines(Plugin.LyricsDocument doc, string query)
        => FindPassages(doc, query, out _);

    public static string Clock(long ms)
	{
		ms = Math.Max(0L, ms);
		return (ms / 60000).ToString("00") + ":" + (ms / 1000 % 60).ToString("00");
	}
}
public sealed class SavedMoment
{
	public int PositionMs;

	public string Label = "";
}
public static class RequiemTools
{
	public static bool ValidRange(int start, int end, int duration)
	{
		if (duration > 0 && start >= 0 && end <= duration)
		{
			return (long)end - (long)start >= 500;
		}
		return false;
	}

	public static int AudioTime(long lyricTime, int offset, int duration)
	{
		long num = ((duration > 0) ? duration : int.MaxValue);
		if (lyricTime <= offset)
		{
			return 0;
		}
		if (lyricTime >= num + offset)
		{
			return (int)num;
		}
		return (int)(lyricTime - offset);
	}

	public static int CalibratedOffset(long lineStart, int audioPosition)
	{
		if (lineStart <= (long)audioPosition - 3000L)
		{
			return -3000;
		}
		if (lineStart >= (long)audioPosition + 3000L)
		{
			return 3000;
		}
		return (int)(lineStart - audioPosition);
	}

	public static int PreRollStart(int start, int preroll)
	{
		return Math.Max(0, start - Math.Max(0, Math.Min(3000, preroll)));
	}

	public static Color Accent(string name, int customArgb)
	{
		return name switch
		{
			"Ice" => Color.FromArgb(121, 199, 255), 
			"Rose" => Color.FromArgb(246, 136, 184), 
			"Mint" => Color.FromArgb(119, 223, 185), 
			"Amber" => Color.FromArgb(239, 196, 117), 
			"Custom" => ReadableAccent(Color.FromArgb(customArgb)), 
			_ => Color.FromArgb(182, 135, 250), 
		};
	}

	public static Color ReadableAccent(Color c)
	{
		double num = 0.2126 * (double)(int)c.R + 0.7152 * (double)(int)c.G + 0.0722 * (double)(int)c.B;
		if (num < 105.0)
		{
			double num2 = (125.0 - num) / (255.0 - num);
			c = Color.FromArgb((int)((double)(int)c.R + (double)(255 - c.R) * num2), (int)((double)(int)c.G + (double)(255 - c.G) * num2), (int)((double)(int)c.B + (double)(255 - c.B) * num2));
		}
		return Color.FromArgb(255, c.R, c.G, c.B);
	}

	public static Color CoverAccent(Bitmap art)
	{
		if (art == null)
		{
			return Accent("Lavender", 0);
		}
		long num = 0L;
		long num2 = 0L;
		long num3 = 0L;
		int num4 = 0;
		int num5 = Math.Max(1, art.Width / 12);
		int num6 = Math.Max(1, art.Height / 12);
		for (int i = 0; i < art.Height; i += num6)
		{
			for (int j = 0; j < art.Width; j += num5)
			{
				Color pixel = art.GetPixel(j, i);
				if (pixel.A >= 128)
				{
					num += pixel.R;
					num2 += pixel.G;
					num3 += pixel.B;
					num4++;
				}
			}
		}
		if (num4 != 0)
		{
			return ReadableAccent(Color.FromArgb((int)(num / num4), (int)(num2 / num4), (int)(num3 / num4)));
		}
		return Accent("Lavender", 0);
	}

	public static string BookmarkPath(string folder, string identity)
	{
		if (string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(identity))
		{
			return "";
		}
		using SHA256 sHA = SHA256.Create();
		string text = BitConverter.ToString(sHA.ComputeHash(Encoding.UTF8.GetBytes(identity))).Replace("-", "");
		return Path.Combine(Path.Combine(folder, "v10-bookmarks"), text + ".json");
	}

	public static List<SavedMoment> NormalizeMoments(IEnumerable<SavedMoment> items, int duration)
	{
		return (from m in (from m in items ?? ((IEnumerable<SavedMoment>)new SavedMoment[0])
				where m != null && m.PositionMs >= 0 && (duration <= 0 || m.PositionMs <= duration)
				group m by m.PositionMs into @group
				select @group.First() into m
				orderby m.PositionMs
				select m).Take(128)
			select new SavedMoment
			{
				PositionMs = m.PositionMs,
				Label = CleanLabel(m.Label)
			}).ToList();
	}

	private static string CleanLabel(string value)
	{
		value = (value ?? "Saved position").Replace("\r", " ").Replace("\n", " ");
		return value.Substring(0, Math.Min(120, value.Length));
	}

	public static List<SavedMoment> LoadMoments(string folder, string identity, int duration)
	{
		try
		{
			string text = BookmarkPath(folder, identity);
			if (text.Length == 0 || !File.Exists(text) || new FileInfo(text).Length > 131072)
			{
				return new List<SavedMoment>();
			}
			return NormalizeMoments(new JavaScriptSerializer().Deserialize<List<SavedMoment>>(File.ReadAllText(text)), duration);
		}
		catch
		{
			return new List<SavedMoment>();
		}
	}

	public static bool SaveMoments(string folder, string identity, IEnumerable<SavedMoment> items)
	{
		string text = "";
		try
		{
			string text2 = BookmarkPath(folder, identity);
			if (text2.Length == 0)
			{
				return false;
			}
			Directory.CreateDirectory(Path.GetDirectoryName(text2));
			text = text2 + ".tmp-" + Guid.NewGuid().ToString("N");
			File.WriteAllText(text, new JavaScriptSerializer().Serialize(NormalizeMoments(items, 0)), Encoding.UTF8);
			if (File.Exists(text2))
			{
				File.Replace(text, text2, null);
			}
			else
			{
				File.Move(text, text2);
			}
			return true;
		}
		catch
		{
			return false;
		}
		finally
		{
			if (text.Length > 0 && File.Exists(text))
			{
				try
				{
					File.Delete(text);
				}
				catch
				{
				}
			}
		}
	}
}
public sealed class SafeContextMenuStrip : ContextMenuStrip
{
	private int dispatchDepth;

	private bool disposeRequested;

	private bool idleRegistered;

	internal event EventHandler LifetimeReleased;

	public void RunAction(Action action)
	{
		dispatchDepth++;
		try
		{
			action();
		}
		finally
		{
			EndDispatch();
		}
	}

	protected override void WndProc(ref Message message)
	{
		dispatchDepth++;
		try
		{
			base.WndProc(ref message);
		}
		finally
		{
			EndDispatch();
		}
	}

	protected override void OnItemClicked(ToolStripItemClickedEventArgs e)
	{
		dispatchDepth++;
		try
		{
			base.OnItemClicked(e);
		}
		finally
		{
			EndDispatch();
		}
	}

	protected override void SetVisibleCore(bool visible)
	{
		dispatchDepth++;
		try
		{
			base.SetVisibleCore(visible);
		}
		finally
		{
			EndDispatch();
		}
	}

	protected override void OnClosed(ToolStripDropDownClosedEventArgs e)
	{
		dispatchDepth++;
		try
		{
			base.OnClosed(e);
			if (!base.IsDisposed && !base.Disposing)
			{
				disposeRequested = true;
			}
		}
		finally
		{
			EndDispatch();
		}
	}

	private void EndDispatch()
	{
		dispatchDepth--;
		if (dispatchDepth == 0 && disposeRequested && !base.IsDisposed && !base.Disposing && !idleRegistered)
		{
			idleRegistered = true;
			Application.Idle += DisposeAtIdle;
		}
	}

	private void DisposeAtIdle(object sender, EventArgs e)
	{
		if (dispatchDepth == 0)
		{
			RemoveIdleHandler();
			if (disposeRequested && !base.IsDisposed && !base.Disposing)
			{
				disposeRequested = false;
				Dispose();
			}
		}
	}

	private void RemoveIdleHandler()
	{
		if (idleRegistered)
		{
			Application.Idle -= DisposeAtIdle;
			idleRegistered = false;
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && (base.IsDisposed || base.Disposing))
		{
			return;
		}
		if (disposing && dispatchDepth != 0)
		{
			disposeRequested = true;
			return;
		}
		if (disposing)
		{
			RemoveIdleHandler();
		}
		try
		{
			base.Dispose(disposing);
		}
		finally
		{
			if (disposing && base.IsDisposed)
			{
				EventHandler lifetimeReleased = this.LifetimeReleased;
				this.LifetimeReleased = null;
				lifetimeReleased?.Invoke(this, EventArgs.Empty);
			}
		}
	}
}
public sealed class GardenCommand
{
	public string Id;

	public string Title;

	public string Detail;

	public string Shortcut;

	public string Keywords;

	public GardenCommand(string id, string title, string detail, string shortcut, string keywords)
	{
		Id = id;
		Title = title;
		Detail = detail;
		Shortcut = shortcut;
		Keywords = keywords;
	}

	public override string ToString()
	{
		return Title;
	}
}
public sealed class TimingEstimate
{
	public int OffsetMs;

	public int SpreadMs;

	public int Accepted;

	public int Total;

	public bool Ready
	{
		get
		{
			if (Accepted >= 3)
			{
				return SpreadMs <= 350;
			}
			return false;
		}
	}
}
public static class SovereignTools
{
	public static Bitmap CreateBackdrop(Image image)
	{
		Bitmap bitmap = new Bitmap(128, 128, PixelFormat.Format32bppArgb);
		try
		{
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.Clear(Color.FromArgb(9, 8, 15));
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				if (image != null)
				{
					float num = Math.Max(128f / (float)image.Width, 128f / (float)image.Height);
					float num2 = (float)image.Width * num;
					float num3 = (float)image.Height * num;
					graphics.DrawImage(image, new RectangleF((128f - num2) / 2f, (128f - num3) / 2f, num2, num3));
				}
			}
			int[] array = new int[16384];
			BitmapData bitmapData = bitmap.LockBits(new Rectangle(0, 0, 128, 128), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
			try
			{
				Marshal.Copy(bitmapData.Scan0, array, 0, array.Length);
				for (int i = 0; i < 3; i++)
				{
					array = Blur(array, 128, 5, vertical: false);
					array = Blur(array, 128, 5, vertical: true);
				}
				Marshal.Copy(array, 0, bitmapData.Scan0, array.Length);
			}
			finally
			{
				bitmap.UnlockBits(bitmapData);
			}
			return bitmap;
		}
		catch
		{
			bitmap.Dispose();
			throw;
		}
	}

	private static int[] Blur(int[] pixels, int size, int radius, bool vertical)
	{
		int[] array = new int[pixels.Length];
		int num = radius * 2 + 1;
		for (int i = 0; i < size; i++)
		{
			for (int j = 0; j < size; j++)
			{
				int num2 = 0;
				int num3 = 0;
				int num4 = 0;
				for (int k = -radius; k <= radius; k++)
				{
					int num5 = (vertical ? j : Math.Max(0, Math.Min(size - 1, j + k)));
					int num6 = (vertical ? Math.Max(0, Math.Min(size - 1, i + k)) : i);
					int num7 = pixels[num6 * size + num5];
					num2 += (num7 >> 16) & 0xFF;
					num3 += (num7 >> 8) & 0xFF;
					num4 += num7 & 0xFF;
				}
				array[i * size + j] = -16777216 | (num2 / num << 16) | (num3 / num << 8) | (num4 / num);
			}
		}
		return array;
	}

	public static List<GardenCommand> Commands()
	{
		List<GardenCommand> list = new List<GardenCommand>();
		list.Add(new GardenCommand("videos", "Music videos", "Watch YouTube or open a video saved on your PC.", "", "video youtube local mp4 cinema watch"));
		list.Add(new GardenCommand("stage", "Stage setup", "Choose Flow, Sing or Still, and get your lyrics ready.", "Ctrl+Shift+O", "spotlight setup focus karaoke preset"));
		list.Add(new GardenCommand("workshop", "Lyrics Workshop", "Paste, check and edit the current song lyrics.", "Ctrl+Shift+W", "edit paste repair lrc elrc text lyrics"));
		list.Add(new GardenCommand("signature", "Open Flow appearance", "Wade Stuurman edition: lyric size, album colours and display tools.", "Ctrl+,", "signature studio lyrics appearance new"));
		list.Add(new GardenCommand("songtools", "Timing & lyrics", "Inspect real word coverage, fix the song offset and manage lyric files.", "Ctrl+Shift+I", "sync source words inspect repair timing lyrics"));
		list.Add(new GardenCommand("about", "About Shadow Garden", "Made by Wade Stuurman. Release version and credits.", "", "author version wade stuurman credits"));
		list.Add(new GardenCommand("timeline", "Open song timeline", "Search lines and jump to a timestamp.", "Ctrl+J", "lyrics find navigate browse"));
		list.Add(new GardenCommand("practice", "Practice a verse", "Set A/B and repeat an audio passage.", "Ctrl+P", "loop repeat chorus lead in"));
		list.Add(new GardenCommand("memory", "Sing from memory", "Hide the current and upcoming words; reveal when needed.", "Ctrl+R", "karaoke challenge learn hide"));
		list.Add(new GardenCommand("reveal", "Reveal this line", "Show the hidden words until the next line.", "R", "memory prompt hint"));
		list.Add(new GardenCommand("coach", "Open timing coach", "Capture several lyric starts to estimate a song offset.", "Ctrl+Shift+T", "sync calibrate latency delay tap"));
		list.Add(new GardenCommand("card", "Create a lyric card", "Preview and save a landscape, portrait or square PNG.", "Ctrl+Shift+S", "quote export share image wallpaper"));
		list.Add(new GardenCommand("save", "Save this moment", "Bookmark the current audio position.", "Ctrl+M", "favourite favorite bookmark"));
		list.Add(new GardenCommand("moments", "Open saved moments", "Return to your bookmarks for this song.", "Ctrl+Shift+B", "favourite favorite"));
		list.Add(new GardenCommand("look", "Change appearance", "Colours, display size, motion and presets.", "", "accent theme font lavender"));
		list.Add(new GardenCommand("overlay", "Design floating lyrics", "Layout, opacity, docking and click-through.", "", "obs stream widget"));
		list.Add(new GardenCommand("mini", "Toggle floating lyrics", "Open or close the desktop lyric window.", "", "overlay desktop widget"));
		list.Add(new GardenCommand("fullscreen", "Open fullscreen", "Use the selected monitor for album art and lyrics.", "", "cinema screen monitor"));
		list.Add(new GardenCommand("map", "Toggle the song map", "Show a scrollable lyric rail in wide windows.", "", "sidebar navigator follow"));
		list.Add(new GardenCommand("sovereign", "Use Sovereign quality preset", "Clean display, 60 fps, artwork backdrop and word lift.", "", "premium best quality reset"));
		list.Add(new GardenCommand("gaming", "Use Gaming preset", "Reduced motion and a compact floating window.", "", "performance frames fps"));
		list.Add(new GardenCommand("cinema", "Use Cinema preset", "Larger words with a subdued album backdrop.", "", "movie focus"));
		list.Add(new GardenCommand("stream", "Use Stream preset", "Wide floating lyrics for a window capture.", "", "obs broadcast"));
		list.Add(new GardenCommand("legacy", "Toggle Sovereign display", "Switch between the new display and Requiem controls.", "", "layout classic old"));
		list.Add(new GardenCommand("lift", "Toggle word lift", "A subtle lift follows the active timed word.", "", "animation motion"));
		list.Add(new GardenCommand("motion", "Toggle reduced motion", "Use still lyric transitions and no word lift.", "", "accessibility animation"));
		list.Add(new GardenCommand("offline", "Toggle offline lyrics", "Use local, cached or MusicBee-provided lyrics.", "", "network lrclib internet"));
		list.Add(new GardenCommand("markA", "Set practice start here", "Use the current audio position for A.", "", "loop endpoint start"));
		list.Add(new GardenCommand("markB", "Set practice end here", "Use the current audio position for B.", "", "loop endpoint end"));
		list.Add(new GardenCommand("loop", "Toggle A/B loop", "Start or stop the selected practice range.", "", "repeat verse"));
		list.Add(new GardenCommand("search", "Find a lyric phrase", "Search the current song.", "Ctrl+F", "lyrics text"));
		list.Add(new GardenCommand("settings", "Open all settings", "Lyric editor, sources, monitors and recovery.", "", "help import export reload"));
		list.Add(new GardenCommand("offset0", "Reset this song's timing", "Return the lyric offset to zero.", "", "sync calibrate delay"));
		list.Add(new GardenCommand("cover", "Use a cover accent", "Derive the accent colour from current album artwork.", "", "palette art color colour"));
		list.Add(new GardenCommand("lavender", "Use lavender accent", "Return to LOWLEND's lavender colours.", "", "purple color colour"));
		list.Add(new GardenCommand("contrast", "Toggle high contrast", "Make neighbouring lyrics easier to read.", "", "accessibility readable text"));
		list.Add(new GardenCommand("passages", "Open practice passages", "Save named A/B ranges and run a practice set.", "Ctrl+Shift+G", "library chorus verse repertoire"));
		list.Add(new GardenCommand("session", "Open session dashboard", "Playback time, completed passes and text reports.", "Ctrl+Shift+D", "statistics stats progress practice"));
		list.Add(new GardenCommand("reading", "Open reading and fullscreen studio", "Font, line spacing, active position and artwork width.", "", "type typography layout"));
		list.Add(new GardenCommand("stoppractice", "Stop practice", "Stop an A/B loop and cancel its practice set.", "", "abort cancel repeat"));
		list.Add(new GardenCommand("runset", "Run all saved passages", "Run this song's saved ranges in audio order.", "", "practice sequence queue"));
		list.Add(new GardenCommand("savepassage", "Save a practice passage", "Open the passage library to name and save current A/B.", "", "store loop bookmark"));
		list.Add(new GardenCommand("autohide", "Toggle fullscreen auto-hide", "Hide controls after idle; move the mouse to reveal.", "Ctrl+Shift+H", "immersive clean controls"));
		list.Add(new GardenCommand("mapmoments", "Switch song map to lyrics / moments", "Browse timestamped lines or saved audio bookmarks.", "", "sidebar favourites favorites"));
		list.Add(new GardenCommand("artwork", "Toggle fullscreen artwork", "Switch between artwork beside lyrics and lyrics only.", "", "cover cinema layout"));
		list.Add(new GardenCommand("readingreset", "Reset reading layout", "Restore the default lyric font, spacing and position.", "", "type typography reset"));
		list.Add(new GardenCommand("encore", "Open Encore Studio", "Rehearsal sections, tap sync, duet notes and subtitle export.", "Ctrl+Shift+E", "performance tools new"));
		list.Add(new GardenCommand("sections", "Suggest rehearsal sections", "Find repeated passages, dense lines and usable practice ranges.", "", "verse hook chorus difficult fast words"));
		list.Add(new GardenCommand("tapsync", "Create line timing with taps", "Paste lyrics and stamp each line at the current audio position.", "", "lrc unsynced manual timestamp F8"));
		list.Add(new GardenCommand("duet", "Assign duet parts", "Select lines for singer A, singer B or both.", "", "partner together roles"));
		list.Add(new GardenCommand("notes", "Write rehearsal notes", "Remember song-specific cues, breathing and performance notes.", "", "song notebook journal"));
		list.Add(new GardenCommand("subtitles", "Export video subtitles", "Save SRT or WebVTT using this song's lyric timing and offset.", "", "captions editing movavi shorts video"));
		list.Add(new GardenCommand("stagecues", "Toggle stage cues", "Show singer labels, entry countdowns and estimated wording pace.", "", "duet vocals countdown performance"));
		list.Add(new GardenCommand("vocallead", "Skip to vocal lead-in", "During an intro or long gap, seek to two seconds before the next vocals.", "Ctrl+Shift+N", "instrumental skip intro entry"));
		list.Add(new GardenCommand("restoretiming", "Restore previous lyric timing", "Undo the last applied tap-sync lyric version in this song session.", "", "undo revert previous lrc"));
		list.Add(new GardenCommand("singing", "Open Singing Room", "Microphone input, live note detection, headphone monitoring and voice takes.", "Ctrl+Shift+V", "karaoke sing mic voice pitch audio input"));
		list.Add(new GardenCommand("instrumental", "Prepare / play an instrumental", "Local AI vocal separation, imported backing WAVs and guide vocals.", "", "remove artist singer vocals beat accompaniment stems"));
		list.Add(new GardenCommand("singingengine", "Set up the local AI engine", "Install the isolated CPU / CUDA vocal-removal engine.", "", "demucs htdemucs python setup gpu nvidia"));
		list.Add(new GardenCommand("stopsinging", "Stop singing and restore original audio", "Close the microphone and restore MusicBee's original volume.", "", "mic off stop monitor silence panic"));
		list.Add(new GardenCommand("singingtakes", "Open saved voice takes", "Browse voice-only WAV recordings from Singing Room.", "", "recording microphone wav export folder"));
		return list;
	}

	public static List<GardenCommand> FindCommands(string query)
	{
		string q = (query ?? "").Trim().ToLowerInvariant();
		string[] tokens = q.Split(new char[4] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
		return (from c in Commands()
			where tokens.All((string t) => (c.Title + " " + c.Detail + " " + c.Keywords + " " + c.Shortcut + " " + c.Id).IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0)
			orderby (q.Length <= 0 || !c.Title.StartsWith(q, StringComparison.OrdinalIgnoreCase)) ? ((q.Length > 0 && c.Title.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ? 1 : 0) : 2 descending
			select c).ToList();
	}

	public static TimingEstimate EstimateTiming(IEnumerable<int> samples)
	{
		List<int> list = (from v in (samples ?? Enumerable.Empty<int>()).Where((int v) => v >= -3000 && v <= 3000).Take(9)
			orderby v
			select v).ToList();
		TimingEstimate timingEstimate = new TimingEstimate();
		timingEstimate.Total = list.Count;
		TimingEstimate timingEstimate2 = timingEstimate;
		if (list.Count == 0)
		{
			return timingEstimate2;
		}
		int middle = Median(list);
		List<int> list2 = list.Where((int v) => Math.Abs(v - middle) <= 250).ToList();
		timingEstimate2.Accepted = list2.Count;
		timingEstimate2.OffsetMs = Median(list2);
		timingEstimate2.SpreadMs = ((list2.Count > 0) ? (list2.Last() - list2.First()) : 0);
		return timingEstimate2;
	}

	private static int Median(List<int> values)
	{
		if (values.Count == 0)
		{
			return 0;
		}
		int count = values.Count;
		if (count % 2 != 1)
		{
			return (int)Math.Round((double)(values[count / 2 - 1] + values[count / 2]) / 2.0);
		}
		return values[count / 2];
	}

	public static string CardText(Plugin.LyricsDocument doc, int start, int count)
	{
		if (doc == null || start < 0 || start >= doc.Lines.Count)
		{
			return "";
		}
		string text = string.Join("\n", (from line in doc.Lines.Skip(start).Take(Math.Max(1, Math.Min(4, count)))
			select line.Text ?? "" into s
			where s.Length > 0
			select s).ToArray());
		if (text.Length <= 600)
		{
			return text;
		}
		int length = (char.IsHighSurrogate(text[596]) ? 596 : 597);
		return text.Substring(0, length) + "…";
	}

	public static Bitmap RenderCard(string artist, string title, string quote, Image artwork, Color accent, bool portrait)
	{
		return RenderCard(artist, title, quote, artwork, accent, new LyricCardOptions
		{
			Format = (portrait ? "Portrait" : "Landscape")
		});
	}

	public static Bitmap RenderCard(string artist, string title, string quote, Image artwork, Color accent, LyricCardOptions options)
	{
		options = AscensionTools.NormalizeCard(options);
		bool flag = options.Format == "Portrait";
		bool flag2 = options.Format == "Square";
		bool flag3 = options.Style == "Paper";
		int num = ((flag || flag2) ? 1080 : 1600);
		int num2 = (flag ? 1920 : (flag2 ? 1080 : 900));
		Bitmap bitmap = new Bitmap(num, num2);
		try
		{
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
				graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
				Color color = (flag3 ? Color.FromArgb(241, 237, 228) : Color.FromArgb(9, 8, 15));
				Color color2 = (flag3 ? Color.FromArgb(37, 29, 47) : Color.FromArgb(244, 240, 255));
				Color color3 = (flag3 ? Color.FromArgb(106, 92, 116) : Color.FromArgb(172, 164, 191));
				if (flag3)
				{
					accent = Color.FromArgb((int)((double)(int)accent.R * 0.48), (int)((double)(int)accent.G * 0.48), (int)((double)(int)accent.B * 0.48));
				}
				using (LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(0, 0, num, num2), flag3 ? Color.FromArgb(255, 251, 243) : Color.FromArgb(29, 20, 44), color, 65f))
				{
					graphics.FillRectangle(brush, 0, 0, num, num2);
				}
				if (options.Style == "Cover wash" && artwork != null)
				{
					using (Bitmap image = CreateBackdrop(artwork))
					{
						graphics.DrawImage(image, new Rectangle(0, 0, num, num2));
					}
					using SolidBrush brush2 = new SolidBrush(Color.FromArgb(192, 9, 8, 15));
					graphics.FillRectangle(brush2, 0, 0, num, num2);
				}
				using (GraphicsPath graphicsPath = new GraphicsPath())
				{
					graphicsPath.AddEllipse(-num / 4, -num2 / 5, num * 3 / 2, num2);
					using PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath);
					pathGradientBrush.CenterColor = Color.FromArgb(65, accent);
					pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(0, accent) };
					graphics.FillPath(pathGradientBrush, graphicsPath);
				}
				float num3 = (flag ? 84 : (flag2 ? 76 : 94));
				float num4 = (flag ? 330 : (flag2 ? 168 : 190));
				RectangleF rectangleF = new RectangleF(num3, flag ? 150 : (flag2 ? 82 : 102), num4, num4);
				using (GraphicsPath clip = Round(rectangleF, 24f))
				{
					GraphicsState gstate = graphics.Save();
					graphics.SetClip(clip);
					if (artwork != null)
					{
						float num5 = Math.Max(rectangleF.Width / (float)artwork.Width, rectangleF.Height / (float)artwork.Height);
						float num6 = (float)artwork.Width * num5;
						float num7 = (float)artwork.Height * num5;
						graphics.DrawImage(artwork, new RectangleF(rectangleF.X + (rectangleF.Width - num6) / 2f, rectangleF.Y + (rectangleF.Height - num7) / 2f, num6, num7));
					}
					else
					{
						using LinearGradientBrush brush3 = new LinearGradientBrush(rectangleF, Color.FromArgb(70, accent), Color.FromArgb(31, 25, 45), 45f);
						graphics.FillRectangle(brush3, rectangleF);
					}
					graphics.Restore(gstate);
				}
				RectangleF rectangleF2 = (flag ? new RectangleF(num3, rectangleF.Bottom + 45f, (float)num - 2f * num3, 170f) : new RectangleF(rectangleF.Right + 42f, rectangleF.Top + 10f, (float)num - rectangleF.Right - num3 - 42f, 160f));
				using (Font font = new Font("Segoe UI", flag ? 15 : 13, FontStyle.Bold))
				{
					using Font font2 = new Font("Segoe UI", flag ? 30 : (flag2 ? 24 : 31), FontStyle.Bold);
					using Font font3 = new Font("Segoe UI", flag ? 19 : (flag2 ? 15 : 18));
					using SolidBrush brush4 = new SolidBrush(accent);
					using SolidBrush brush5 = new SolidBrush(color2);
					using SolidBrush brush6 = new SolidBrush(color3);
					StringFormat stringFormat = new StringFormat();
					stringFormat.Trimming = StringTrimming.EllipsisCharacter;
					using StringFormat format = stringFormat;
					graphics.DrawString("ON REPEAT", font, brush4, rectangleF2.X, rectangleF2.Y);
					graphics.DrawString(title ?? "", font2, brush5, new RectangleF(rectangleF2.X, rectangleF2.Y + 34f, rectangleF2.Width, 80f), format);
					graphics.DrawString(artist ?? "", font3, brush6, new RectangleF(rectangleF2.X, rectangleF2.Y + 116f, rectangleF2.Width, 52f), format);
				}
				RectangleF layoutRectangle = (flag ? new RectangleF(num3, 790f, (float)num - 2f * num3, 780f) : (flag2 ? new RectangleF(num3, 340f, (float)num - 2f * num3, 540f) : new RectangleF(num3, 350f, (float)num - 2f * num3, 380f)));
				StringFormat stringFormat2 = new StringFormat();
				stringFormat2.Alignment = (options.CenterQuote ? StringAlignment.Center : StringAlignment.Near);
				stringFormat2.LineAlignment = StringAlignment.Center;
				using (StringFormat format2 = stringFormat2)
				{
					string text = quote ?? "";
					if (text.Length > 600)
					{
						int length = (char.IsHighSurrogate(text[596]) ? 596 : 597);
						text = text.Substring(0, length) + "…";
					}
					float num8;
					for (num8 = (flag ? 48 : 42); num8 > 16f; num8 -= 2f)
					{
						using Font font4 = new Font("Segoe UI", num8, FontStyle.Bold);
						if (graphics.MeasureString(text, font4, (int)layoutRectangle.Width, format2).Height <= layoutRectangle.Height - 20f)
						{
							break;
						}
					}
					using Font font5 = new Font("Segoe UI", num8, FontStyle.Bold);
					using SolidBrush brush7 = new SolidBrush(color2);
					graphics.DrawString(text, font5, brush7, layoutRectangle, format2);
				}
				using (Pen pen = new Pen(Color.FromArgb(100, accent), 2f))
				{
					graphics.DrawLine(pen, num3, num2 - 106, (float)num - num3, num2 - 106);
				}
				using Font font6 = new Font("Segoe UI", flag ? 14 : 12, FontStyle.Bold);
				using SolidBrush brush8 = new SolidBrush(accent);
				graphics.DrawString((options.Signature.Length > 0) ? (options.Signature + "  /  SHADOW GARDEN") : "SHADOW GARDEN", font6, brush8, new RectangleF(num3, num2 - 82, (float)num - 2f * num3, 60f));
			}
			return bitmap;
		}
		catch
		{
			bitmap.Dispose();
			throw;
		}
	}

	private static GraphicsPath Round(RectangleF r, float radius)
	{
		float num = radius * 2f;
		GraphicsPath graphicsPath = new GraphicsPath();
		graphicsPath.AddArc(r.X, r.Y, num, num, 180f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Y, num, num, 270f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
		graphicsPath.AddArc(r.X, r.Bottom - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		return graphicsPath;
	}
}
public sealed class SovereignCoverBox : PictureBox
{
	public SovereignCoverBox()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(BackColor);
		if (base.Image == null)
		{
			return;
		}
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
		graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
		float num = Math.Max(1, Math.Min(base.ClientSize.Width - 72, base.ClientSize.Height - 122));
		RectangleF r = new RectangleF(((float)base.ClientSize.Width - num) / 2f, ((float)base.ClientSize.Height - num) / 2f, num, num);
		using (GraphicsPath graphicsPath = new GraphicsPath())
		{
			graphicsPath.AddEllipse(r.X - 36f, r.Y - 36f, r.Width + 72f, r.Height + 72f);
			using PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath);
			pathGradientBrush.CenterColor = Color.FromArgb(40, 142, 86, 220);
			pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(0, 142, 86, 220) };
			graphics.FillPath(pathGradientBrush, graphicsPath);
		}
		using (GraphicsPath graphicsPath2 = Round(r, 20f))
		{
			GraphicsState gstate = graphics.Save();
			graphics.SetClip(graphicsPath2);
			float num2 = Math.Max(r.Width / (float)base.Image.Width, r.Height / (float)base.Image.Height);
			float num3 = (float)base.Image.Width * num2;
			float num4 = (float)base.Image.Height * num2;
			graphics.DrawImage(base.Image, new RectangleF(r.X + (r.Width - num3) / 2f, r.Y + (r.Height - num4) / 2f, num3, num4));
			graphics.Restore(gstate);
			using Pen pen = new Pen(Color.FromArgb(60, 182, 135, 250), 1f);
			graphics.DrawPath(pen, graphicsPath2);
		}
		using Font font = new Font("Segoe UI", 8f, FontStyle.Bold);
		using SolidBrush brush = new SolidBrush(Color.FromArgb(163, 146, 183));
		StringFormat stringFormat = new StringFormat();
		stringFormat.Alignment = StringAlignment.Center;
		using StringFormat format = stringFormat;
		graphics.DrawString("NOW PLAYING", font, brush, new RectangleF(0f, r.Top - 38f, base.ClientSize.Width, 26f), format);
	}

	private static GraphicsPath Round(RectangleF r, float radius)
	{
		float num = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
		GraphicsPath graphicsPath = new GraphicsPath();
		graphicsPath.AddArc(r.X, r.Y, num, num, 180f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Y, num, num, 270f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
		graphicsPath.AddArc(r.X, r.Bottom - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		return graphicsPath;
	}
}
public sealed class PracticePassage
{
	public string Id = "";

	public string Name = "";

	public int StartMs;

	public int EndMs;

	public int LeadInMs = 1000;

	public int Passes = 3;

	public PracticePassage Copy()
	{
		PracticePassage practicePassage = new PracticePassage();
		practicePassage.Id = Id;
		practicePassage.Name = Name;
		practicePassage.StartMs = StartMs;
		practicePassage.EndMs = EndMs;
		practicePassage.LeadInMs = LeadInMs;
		practicePassage.Passes = Passes;
		return practicePassage;
	}
}
public sealed class LyricCardOptions
{
	public string Format = "Landscape";

	public string Style = "Midnight";

	public string Signature = "LOWLEND";

	public bool CenterQuote;
}
public static class AscensionTools
{
	public static readonly string[] ReadingFonts = new string[5] { "Segoe UI", "Calibri", "Arial", "Tahoma", "Consolas" };

	public static readonly string[] CardFormats = new string[3] { "Landscape", "Portrait", "Square" };

	public static readonly string[] CardStyles = new string[3] { "Midnight", "Cover wash", "Paper" };

	public static string CleanText(string value, int limit)
	{
		value = new string((value ?? "").Select((char c) => (!char.IsControl(c)) ? c : ' ').ToArray()).Trim();
		int num = Math.Min(Math.Max(0, limit), value.Length);
		if (num > 0 && num < value.Length && char.IsHighSurrogate(value[num - 1]))
		{
			num--;
		}
		return value.Substring(0, num);
	}

	public static List<PracticePassage> NormalizePassages(IEnumerable<PracticePassage> items, int duration)
	{
		HashSet<string> usedIds = new HashSet<string>(StringComparer.Ordinal);
		return (from p in items ?? ((IEnumerable<PracticePassage>)new PracticePassage[0])
			where p != null && RequiemTools.ValidRange(p.StartMs, p.EndMs, (duration > 0) ? duration : int.MaxValue)
			group p by p.StartMs.ToString() + ":" + p.EndMs into g
			select g.First() into p
			orderby p.StartMs, p.EndMs
			select p).Take(32).Select(delegate(PracticePassage p)
		{
			string text = CleanText(p.Name, 80);
			Guid result;
			string text2 = (Guid.TryParse(p.Id, out result) ? result.ToString("N") : Guid.NewGuid().ToString("N"));
			if (!usedIds.Add(text2))
			{
				text2 = Guid.NewGuid().ToString("N");
				usedIds.Add(text2);
			}
			return new PracticePassage
			{
				Id = text2,
				Name = ((text.Length > 0) ? text : "Saved passage"),
				StartMs = p.StartMs,
				EndMs = p.EndMs,
				LeadInMs = Math.Max(0, Math.Min(3000, p.LeadInMs)),
				Passes = Math.Max(1, Math.Min(100, p.Passes))
			};
		}).ToList();
	}

	public static string PassagePath(string folder, string identity)
	{
		string text = RequiemTools.BookmarkPath(folder, identity);
		if (text.Length != 0)
		{
			return Path.Combine(Path.Combine(folder, "v12-passages"), Path.GetFileName(text));
		}
		return "";
	}

	public static List<PracticePassage> LoadPassages(string folder, string identity, int duration)
	{
		try
		{
			string text = PassagePath(folder, identity);
			if (text.Length == 0 || !File.Exists(text) || new FileInfo(text).Length > 131072)
			{
				return new List<PracticePassage>();
			}
			return NormalizePassages(new JavaScriptSerializer().Deserialize<List<PracticePassage>>(File.ReadAllText(text)), duration);
		}
		catch
		{
			return new List<PracticePassage>();
		}
	}

	public static bool SavePassages(string folder, string identity, IEnumerable<PracticePassage> items)
	{
		string text = "";
		try
		{
			string text2 = PassagePath(folder, identity);
			if (text2.Length == 0)
			{
				return false;
			}
			Directory.CreateDirectory(Path.GetDirectoryName(text2));
			text = text2 + ".tmp-" + Guid.NewGuid().ToString("N");
			File.WriteAllText(text, new JavaScriptSerializer().Serialize(NormalizePassages(items, 0)), Encoding.UTF8);
			if (File.Exists(text2))
			{
				File.Replace(text, text2, null);
			}
			else
			{
				File.Move(text, text2);
			}
			return true;
		}
		catch
		{
			return false;
		}
		finally
		{
			if (text.Length > 0 && File.Exists(text))
			{
				try
				{
					File.Delete(text);
				}
				catch
				{
				}
			}
		}
	}

	public static LyricCardOptions NormalizeCard(LyricCardOptions options)
	{
		options = options ?? new LyricCardOptions();
		LyricCardOptions lyricCardOptions = new LyricCardOptions();
		lyricCardOptions.Format = (CardFormats.Contains(options.Format) ? options.Format : "Landscape");
		lyricCardOptions.Style = (CardStyles.Contains(options.Style) ? options.Style : "Midnight");
		lyricCardOptions.Signature = CleanText(options.Signature, 60);
		lyricCardOptions.CenterQuote = options.CenterQuote;
		return lyricCardOptions;
	}

	public static string SessionTime(long milliseconds)
	{
		long num = Math.Max(0L, milliseconds) / 1000;
		if (num < 3600)
		{
			return (num / 60).ToString("00") + ":" + (num % 60).ToString("00");
		}
		return num / 3600 + ":" + (num / 60 % 60).ToString("00") + ":" + (num % 60).ToString("00");
	}
}
public sealed class TapSyncDraft
{
	public List<string> Lines = new List<string>();

	public List<int> Stamps = new List<int>();
}
public sealed class TapSyncSession
{
	private sealed class Change
	{
		public int Index;

		public int Before;
	}

	private readonly List<Change> undo = new List<Change>();

	public readonly TapSyncDraft Draft;

	public readonly int Duration;

	public string Error = "";

	public int Completed => Draft.Stamps.Count((int t) => t >= 0);

	public int NextUntimed => Draft.Stamps.FindIndex((int t) => t < 0);

	public TapSyncSession(TapSyncDraft draft, int duration)
	{
		Draft = EncoreTools.NormalizeDraft(draft, duration);
		Duration = duration;
	}

	public bool Capture(int index, int position)
	{
		Error = "";
		if (index < 0 || index >= Draft.Lines.Count)
		{
			Error = "Select a lyric line first.";
			return false;
		}
		if (Duration <= 0 || position < 0 || position > Duration - 80)
		{
			Error = "This timestamp needs to fall inside a song with a known duration.";
			return false;
		}
		if (position < 80L * (long)index || position > Duration - 80L * (long)(Draft.Lines.Count - index))
		{
			Error = "Leave enough timing space for the other lines in this draft.";
			return false;
		}
		for (int num = index - 1; num >= 0; num--)
		{
			if (Draft.Stamps[num] >= 0)
			{
				if ((long)position - (long)Draft.Stamps[num] >= 80L * (long)(index - num))
				{
					break;
				}
				Error = "The cue must follow earlier lines in this draft.";
				return false;
			}
		}
		for (int i = index + 1; i < Draft.Stamps.Count; i++)
		{
			if (Draft.Stamps[i] >= 0)
			{
				if ((long)Draft.Stamps[i] - (long)position >= 80L * (long)(i - index))
				{
					break;
				}
				Error = "The cue must precede later lines in this draft.";
				return false;
			}
		}
		undo.Add(new Change
		{
			Index = index,
			Before = Draft.Stamps[index]
		});
		if (undo.Count > 3000)
		{
			undo.RemoveAt(0);
		}
		Draft.Stamps[index] = position;
		return true;
	}

	public int Undo()
	{
		if (undo.Count == 0)
		{
			return -1;
		}
		Change change = undo[undo.Count - 1];
		undo.RemoveAt(undo.Count - 1);
		Draft.Stamps[change.Index] = change.Before;
		Error = "";
		return change.Index;
	}

	public Plugin.LyricsDocument Build()
	{
		if (Draft.Lines.Count == 0 || Completed != Draft.Lines.Count || Duration <= 0)
		{
			return null;
		}
		string raw = EncoreTools.DraftLrc(Draft);
		Plugin.LyricsDocument lyricsDocument = Plugin.LyricsLoader.ParseLrc(raw, Duration, "USER TAP SYNC / LINE TIMING");
		lyricsDocument.Quality = 999;
		return lyricsDocument;
	}
}
public sealed class EncoreRole
{
	public string Key = "";

	public int Singer;
}
public sealed class EncoreSongPlan
{
	public string Notes = "";

	public string SingerA = "LOWLEND";

	public string SingerB = "Singer B";

	public List<EncoreRole> Roles = new List<EncoreRole>();
}
public sealed class RehearsalSection
{
	public string Name = "";

	public int FirstLine;

	public int LastLine;

	public int StartMs;

	public int EndMs;

	public int PeakWpm;

	public bool Repeated;

	public override string ToString()
	{
		return Name;
	}
}
public sealed class PerformanceCue
{
	public int NextIndex = -1;

	public long RemainingMs;

	public bool Estimated;

	public bool Instrumental;
}
public static class EncoreTools
{
	private sealed class SubtitleCue
	{
		public long Start;

		public long End;

		public string Text;
	}

	public const int MaxLines = 1500;

	public static readonly string[] SubtitleFormats = new string[2] { "SRT", "WebVTT" };

	private static readonly Regex Words = new Regex("\\S+", RegexOptions.Compiled);

	private static readonly Regex LyricTags = new Regex("(?:\\[\\d{1,3}:\\d{1,2}(?:[.:]\\d{1,3})?\\]|<\\d{1,3}:\\d{1,2}(?:[.:]\\d{1,3})?>|\\[(?:offset|ar|ti|al|by|length|re):[^\\]]*\\])", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static string PlainLine(string value)
	{
		return AscensionTools.CleanText(LyricTags.Replace(value ?? "", ""), 600);
	}

	public static TapSyncDraft FromText(string value)
	{
		TapSyncDraft tapSyncDraft = new TapSyncDraft();
		string[] array = (value ?? "").Replace("\r", "").Split('\n');
		foreach (string value2 in array)
		{
			string text = PlainLine(value2);
			if (text.Length != 0 && !Plugin.LyricTimeline.IsSectionHeading(text))
			{
				tapSyncDraft.Lines.Add(text);
				tapSyncDraft.Stamps.Add(-1);
				if (tapSyncDraft.Lines.Count >= 1500)
				{
					break;
				}
			}
		}
		return tapSyncDraft;
	}

	public static TapSyncDraft NormalizeDraft(TapSyncDraft input, int duration)
	{
		TapSyncDraft tapSyncDraft = new TapSyncDraft();
		if (input == null || input.Lines == null)
		{
			return tapSyncDraft;
		}
		int num = -80;
		int num2 = -1;
		for (int i = 0; i < Math.Min(1500, input.Lines.Count); i++)
		{
			string text = PlainLine(input.Lines[i]);
			if (text.Length != 0 && !Plugin.LyricTimeline.IsSectionHeading(text))
			{
				int num3 = ((input.Stamps != null && i < input.Stamps.Count) ? input.Stamps[i] : (-1));
				int count = tapSyncDraft.Lines.Count;
				if (num3 < 0 || num3 > ((duration > 0) ? (duration - 80) : 86400000) || (long)num3 - (long)num < 80L * (long)(count - num2))
				{
					num3 = -1;
				}
				if (num3 >= 0)
				{
					num = num3;
					num2 = count;
				}
				tapSyncDraft.Lines.Add(text);
				tapSyncDraft.Stamps.Add(num3);
			}
		}
		return tapSyncDraft;
	}

	public static string DraftLrc(TapSyncDraft draft)
	{
		if (draft == null || draft.Lines == null || draft.Stamps == null || draft.Lines.Count == 0 || draft.Lines.Count != draft.Stamps.Count || draft.Stamps.Any((int t) => t < 0))
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder();
		for (int num = 0; num < draft.Lines.Count; num++)
		{
			int num2 = draft.Stamps[num];
			stringBuilder.AppendFormat(CultureInfo.InvariantCulture, "[{0:00}:{1:00}.{2:000}]", num2 / 60000, num2 / 1000 % 60, num2 % 1000);
			stringBuilder.AppendLine(AscensionTools.CleanText(draft.Lines[num], 600));
		}
		return stringBuilder.ToString();
	}

	public static string SongPath(string folder, string identity, string kind)
	{
		string text = RequiemTools.BookmarkPath(folder, identity);
		if (text.Length != 0)
		{
			return Path.Combine(Path.Combine(folder, (kind == "draft") ? "v13-sync-drafts" : "v13-rehearsal"), Path.GetFileName(text));
		}
		return "";
	}

	private static JavaScriptSerializer Serializer()
	{
		JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
		javaScriptSerializer.MaxJsonLength = 2097152;
		javaScriptSerializer.RecursionLimit = 32;
		return javaScriptSerializer;
	}

	private static T ReadJson<T>(string path, int byteLimit) where T : new()
	{
		try
		{
			if (path.Length == 0 || !File.Exists(path) || new FileInfo(path).Length > byteLimit)
			{
				return new T();
			}
			return Serializer().Deserialize<T>(File.ReadAllText(path, Encoding.UTF8));
		}
		catch
		{
			return new T();
		}
	}

	private static bool WriteJson(string path, object value)
	{
		string text = "";
		try
		{
			if (path.Length == 0)
			{
				return false;
			}
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			text = path + ".tmp-" + Guid.NewGuid().ToString("N");
			File.WriteAllText(text, Serializer().Serialize(value), Encoding.UTF8);
			if (File.Exists(path))
			{
				File.Replace(text, path, null);
			}
			else
			{
				File.Move(text, path);
			}
			return true;
		}
		catch
		{
			return false;
		}
		finally
		{
			if (text.Length > 0 && File.Exists(text))
			{
				try
				{
					File.Delete(text);
				}
				catch
				{
				}
			}
		}
	}

	public static TapSyncDraft LoadDraft(string folder, string identity, int duration)
	{
		return NormalizeDraft(ReadJson<TapSyncDraft>(SongPath(folder, identity, "draft"), 4194304), duration);
	}

	public static bool SaveDraft(string folder, string identity, TapSyncDraft draft, int duration)
	{
		return WriteJson(SongPath(folder, identity, "draft"), NormalizeDraft(draft, duration));
	}

	public static EncoreSongPlan NormalizePlan(EncoreSongPlan value)
	{
		value = value ?? new EncoreSongPlan();
		string source = (value.Notes ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
		source = new string(source.Where((char c) => !char.IsControl(c) || c == '\n' || c == '\t').ToArray());
		int num = Math.Min(16000, source.Length);
		if (num > 0 && num < source.Length && char.IsHighSurrogate(source[num - 1]))
		{
			num--;
		}
		string text = AscensionTools.CleanText(value.SingerA, 32);
		string text2 = AscensionTools.CleanText(value.SingerB, 32);
		EncoreSongPlan encoreSongPlan = new EncoreSongPlan();
		encoreSongPlan.Notes = source.Substring(0, num);
		encoreSongPlan.SingerA = ((text.Length > 0) ? text : "Singer A");
		encoreSongPlan.SingerB = ((text2.Length > 0) ? text2 : "Singer B");
		encoreSongPlan.Roles = (from r in (from r in value.Roles ?? new List<EncoreRole>()
				where r != null && r.Key != null && Regex.IsMatch(r.Key, "^[A-F0-9]{64}$") && r.Singer >= 1 && r.Singer <= 3
				group r by r.Key into g
				select g.Last()).Take(1500)
			select new EncoreRole
			{
				Key = r.Key,
				Singer = r.Singer
			}).ToList();
		return encoreSongPlan;
	}

	public static EncoreSongPlan LoadPlan(string folder, string identity)
	{
		return NormalizePlan(ReadJson<EncoreSongPlan>(SongPath(folder, identity, "plan"), 524288));
	}

	public static bool SavePlan(string folder, string identity, EncoreSongPlan value)
	{
		return WriteJson(SongPath(folder, identity, "plan"), NormalizePlan(value));
	}

	public static string LineKey(Plugin.LyricLine line)
	{
		if (line == null)
		{
			return "";
		}
		string s = line.StartMs.ToString(CultureInfo.InvariantCulture) + "|" + AscensionTools.CleanText(line.Text, 4000);
		using SHA256 sHA = SHA256.Create();
		return BitConverter.ToString(sHA.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "");
	}

	public static int SingerFor(EncoreSongPlan plan, Plugin.LyricLine line)
	{
		if (plan == null || plan.Roles == null || line == null)
		{
			return 0;
		}
		string key = LineKey(line);
		return plan.Roles.LastOrDefault((EncoreRole r) => r != null && r.Key == key)?.Singer ?? 0;
	}

	public static void AssignSinger(EncoreSongPlan plan, IEnumerable<Plugin.LyricLine> lines, int singer)
	{
		if (plan == null || singer < 0 || singer > 3)
		{
			return;
		}
		if (plan.Roles == null)
		{
			plan.Roles = new List<EncoreRole>();
		}
		foreach (Plugin.LyricLine item in (lines ?? ((IEnumerable<Plugin.LyricLine>)new Plugin.LyricLine[0])).Where((Plugin.LyricLine l) => l != null && !Plugin.LyricTimeline.IsSectionHeading(l.Text)).Take(1500))
		{
			string key = LineKey(item);
			plan.Roles.RemoveAll((EncoreRole r) => r == null || r.Key == key);
			if (singer > 0)
			{
				plan.Roles.Add(new EncoreRole
				{
					Key = key,
					Singer = singer
				});
			}
		}
		plan.Roles = NormalizePlan(plan).Roles;
	}

	public static string SingerLabel(EncoreSongPlan plan, int role)
	{
		return role switch
		{
			3 => "TOGETHER", 
			2 => plan.SingerB, 
			1 => plan.SingerA, 
			_ => "SOLO", 
		};
	}

	public static int WordCount(string value)
	{
		return Words.Matches(value ?? "").Count;
	}

	public static string ExportName(string title)
	{
		HashSet<char> invalid = new HashSet<char>(Path.GetInvalidFileNameChars().Concat(new char[9] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }));
		string text = new string((from c in AscensionTools.CleanText(title, 80)
			select (!invalid.Contains(c)) ? c : '_').ToArray()).Trim('.', ' ');
		return "Shadow_Garden_" + ((text.Length == 0) ? "Lyrics" : text);
	}

	public static long VocalEnd(Plugin.LyricLine line)
	{
		if (line == null)
		{
			return 0L;
		}
		long val = ((line.Words != null && line.Words.Count > 0) ? line.Words.Max((Plugin.LyricWord w) => w.EndMs) : line.EndMs);
		return Math.Max(line.StartMs + 80, val);
	}

	public static int Pace(Plugin.LyricLine line)
	{
		if (line == null || Plugin.LyricTimeline.IsSectionHeading(line.Text))
		{
			return 0;
		}
		return (int)Math.Min(9999.0, Math.Round((double)WordCount(line.Text) * 60000.0 / (double)Math.Max(500L, VocalEnd(line) - line.StartMs)));
	}

	public static PerformanceCue Cue(Plugin.LyricsDocument doc, long lyricPosition)
	{
		PerformanceCue performanceCue = new PerformanceCue();
		if (doc == null || !doc.IsSynced || doc.Lines == null)
		{
			return performanceCue;
		}
		int num = -1;
		for (int i = 0; i < doc.Lines.Count; i++)
		{
			Plugin.LyricLine lyricLine = doc.Lines[i];
			if (string.IsNullOrWhiteSpace(lyricLine.Text) || Plugin.LyricTimeline.IsSectionHeading(lyricLine.Text))
			{
				continue;
			}
			if (lyricLine.StartMs <= lyricPosition)
			{
				num = i;
				continue;
			}
			long num2 = ((num >= 0) ? VocalEnd(doc.Lines[num]) : 0);
			if (num < 0 || (lyricLine.StartMs - num2 >= 5500 && lyricPosition >= num2 + 800))
			{
				performanceCue.NextIndex = i;
				performanceCue.RemainingMs = lyricLine.StartMs - lyricPosition;
				performanceCue.Instrumental = num >= 0;
				performanceCue.Estimated = !doc.HasTrueWordTiming || (num >= 0 && doc.Lines[num].Words.Any((Plugin.LyricWord w) => w.Estimated));
			}
			return performanceCue;
		}
		return performanceCue;
	}

	public static List<RehearsalSection> Sections(Plugin.LyricsDocument doc, int offset, int duration)
	{
		List<RehearsalSection> list = new List<RehearsalSection>();
		if (doc == null || !doc.IsSynced || doc.Lines == null || duration <= 0)
		{
			return list;
		}
		List<int> sung = (from i in Enumerable.Range(0, doc.Lines.Count)
			where !string.IsNullOrWhiteSpace(doc.Lines[i].Text) && !Plugin.LyricTimeline.IsSectionHeading(doc.Lines[i].Text)
			select i).Take(1500).ToList();
		if (sung.Count == 0)
		{
			return list;
		}
		SortedDictionary<int, string> sortedDictionary = new SortedDictionary<int, string>();
		sortedDictionary[sung[0]] = "Passage 1";
		HashSet<int> repeats = new HashSet<int>();
		Dictionary<string, List<int>> dictionary = new Dictionary<string, List<int>>(StringComparer.Ordinal);
		for (int num = 0; num + 1 < sung.Count; num++)
		{
			string text = AscensionTools.CleanText(doc.Lines[sung[num]].Text, 600).ToLowerInvariant();
			string text2 = AscensionTools.CleanText(doc.Lines[sung[num + 1]].Text, 600).ToLowerInvariant();
			if (WordCount(text) >= 3 && WordCount(text2) >= 3)
			{
				string key = text + "\n" + text2;
				if (!dictionary.TryGetValue(key, out var value))
				{
					dictionary.Add(key, value = new List<int>());
				}
				value.Add(num);
			}
		}
		foreach (List<int> item in from v in dictionary.Values
			where v.Count >= 2
			orderby v[0]
			select v)
		{
			if (item.Any((int s) => repeats.Any((int i) => Math.Abs(sung.IndexOf(i) - s) < 2)))
			{
				continue;
			}
			foreach (int item2 in item)
			{
				repeats.Add(sung[item2]);
				sortedDictionary[sung[item2]] = "Repeated passage";
			}
		}
		int num2 = 0;
		long startMs = doc.Lines[sung[0]].StartMs;
		for (int num3 = 0; num3 < sung.Count; num3++)
		{
			int num4 = sung[num3];
			int num5 = ((num3 > 0) ? sung[num3 - 1] : (-1));
			string text3 = "";
			for (int num6 = num5 + 1; num6 < num4; num6++)
			{
				if (Plugin.LyricTimeline.IsSectionHeading(doc.Lines[num6].Text))
				{
					text3 = AscensionTools.CleanText(doc.Lines[num6].Text, 60).Trim('[', ']');
				}
			}
			bool flag = num5 >= 0 && doc.Lines[num4].StartMs - VocalEnd(doc.Lines[num5]) >= 6500;
			if (text3.Length > 0)
			{
				sortedDictionary[num4] = text3;
			}
			else if (!sortedDictionary.ContainsKey(num4) && (flag || num2 >= 8 || doc.Lines[num4].StartMs - startMs >= 40000))
			{
				sortedDictionary[num4] = "Passage " + (sortedDictionary.Count + 1);
			}
			if (sortedDictionary.ContainsKey(num4))
			{
				num2 = 0;
				startMs = doc.Lines[num4].StartMs;
			}
			num2++;
		}
		List<int> list2 = sortedDictionary.Keys.ToList();
		int num7 = 0;
		for (int num8 = 0; num8 < list2.Count; num8++)
		{
			if (list.Count >= 32)
			{
				break;
			}
			int first = list2[num8];
			int stop = ((num8 + 1 < list2.Count) ? list2[num8 + 1] : doc.Lines.Count);
			int last = sung.Last((int i) => i >= first && i < stop);
			int num9 = RequiemTools.AudioTime(doc.Lines[first].StartMs, offset, duration);
			long num10 = VocalEnd(doc.Lines[last]);
			if (num8 + 1 < list2.Count)
			{
				num10 = Math.Min(num10, doc.Lines[stop].StartMs);
			}
			int num11 = RequiemTools.AudioTime(num10, offset, duration);
			if (RequiemTools.ValidRange(num9, num11, duration))
			{
				string name = ((sortedDictionary[first] == "Repeated passage") ? ("Repeated passage " + ++num7) : (sortedDictionary[first] + (repeats.Contains(first) ? " · repeat" : "")));
				list.Add(new RehearsalSection
				{
					Name = name,
					FirstLine = first,
					LastLine = last,
					StartMs = num9,
					EndMs = num11,
					Repeated = repeats.Contains(first),
					PeakWpm = sung.Where((int i) => i >= first && i <= last).Max((int i) => Pace(doc.Lines[i]))
				});
			}
		}
		return list;
	}

	public static string Subtitles(Plugin.LyricsDocument doc, int offset, int duration, string format, EncoreSongPlan plan)
	{
		if (doc == null || !doc.IsSynced || duration <= 0 || !SubtitleFormats.Contains(format))
		{
			return "";
		}
		List<SubtitleCue> list = (from l in doc.Lines.Where((Plugin.LyricLine l) => l != null && !string.IsNullOrWhiteSpace(l.Text) && !Plugin.LyricTimeline.IsSectionHeading(l.Text)).Take(1500)
			select new SubtitleCue
			{
				Start = Math.Max(0L, l.StartMs - offset),
				End = Math.Min(duration, VocalEnd(l) - offset),
				Text = ((plan != null && SingerFor(plan, l) > 0) ? ("[" + AscensionTools.CleanText(SingerLabel(plan, SingerFor(plan, l)), 32) + "] ") : "") + AscensionTools.CleanText(l.Text, 4000)
			} into c
			where c.Start < duration && c.End > c.Start
			group c by c.Start into g
			select new SubtitleCue
			{
				Start = g.Key,
				End = g.Max((SubtitleCue c) => c.End),
				Text = string.Join("\n", g.Select((SubtitleCue c) => c.Text).Distinct().ToArray())
			} into c
			orderby c.Start
			select c).ToList();
		StringBuilder stringBuilder = new StringBuilder();
		bool flag = format == "WebVTT";
		if (flag)
		{
			stringBuilder.Append("WEBVTT\n\n");
		}
		int num = 0;
		for (int num2 = 0; num2 < list.Count; num2++)
		{
			SubtitleCue subtitleCue = list[num2];
			long num3 = ((num2 + 1 < list.Count) ? Math.Min(subtitleCue.End, list[num2 + 1].Start) : subtitleCue.End);
			if (num3 > subtitleCue.Start)
			{
				if (!flag)
				{
					stringBuilder.Append(++num).Append('\n');
				}
				stringBuilder.Append(SubtitleTime(subtitleCue.Start, flag)).Append(" --> ").Append(SubtitleTime(num3, flag))
					.Append('\n');
				string text = subtitleCue.Text.Replace("-->", "→");
				text = text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
				stringBuilder.Append(text).Append("\n\n");
			}
		}
		return stringBuilder.ToString();
	}

	public static string SubtitleTime(long ms, bool vtt)
	{
		ms = Math.Max(0L, ms);
		return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}{3}{4:000}", ms / 3600000, ms / 60000 % 60, ms / 1000 % 60, vtt ? "." : ",", ms % 1000);
	}
}
public sealed class EncorePages : Panel
{
	public readonly List<Panel> Pages = new List<Panel>();

	private readonly List<Button> buttons = new List<Button>();

	private readonly Panel body;

	private readonly TableLayoutPanel navigation;

	private readonly Color background;

	private readonly Color foreground;

	private readonly Color accent;

	private readonly Color selectedColor;

	private readonly Color border;

	private int selected;

	public int SelectedIndex
	{
		get
		{
			return selected;
		}
		set
		{
			int num = Math.Max(0, Math.Min(Pages.Count - 1, value));
			if (num != selected)
			{
				selected = num;
				for (int i = 0; i < Pages.Count; i++)
				{
					Pages[i].Visible = i == selected;
					buttons[i].ForeColor = ((i == selected) ? accent : foreground);
					buttons[i].BackColor = ((i == selected) ? selectedColor : background);
					buttons[i].FlatAppearance.BorderColor = ((i == selected) ? accent : border);
				}
				Pages[selected].BringToFront();
				if (this.SelectedIndexChanged != null)
				{
					this.SelectedIndexChanged(this, EventArgs.Empty);
				}
			}
		}
	}

	public event EventHandler SelectedIndexChanged;

	public EncorePages(Color bg, Color text, Color purple, Color selectedBg, Color divider, int columns = 4)
	{
		background = bg;
		foreground = text;
		accent = purple;
		selectedColor = selectedBg;
		border = divider;
		BackColor = bg;
		body = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = bg
		};
		columns = Math.Max(1, Math.Min(6, columns));
		navigation = new TableLayoutPanel
		{
			Dock = DockStyle.Top,
			Height = 42,
			ColumnCount = columns,
			RowCount = 1,
			BackColor = bg
		};
		for (int i = 0; i < columns; i++)
		{
			navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / (float)columns));
		}
		base.Controls.Add(body);
		base.Controls.Add(navigation);
	}

	public void AddPage(string name)
	{
		int index = Pages.Count;
		Panel panel = new Panel();
		panel.Dock = DockStyle.Fill;
		panel.BackColor = background;
		panel.ForeColor = foreground;
		panel.Padding = new Padding(10);
		panel.Visible = index == selected;
		Panel panel2 = panel;
		Pages.Add(panel2);
		body.Controls.Add(panel2);
		Button button = new Button();
		button.Text = name;
		button.AccessibleName = name + " page";
		button.Dock = DockStyle.Fill;
		button.FlatStyle = FlatStyle.Flat;
		button.UseMnemonic = false;
		button.Margin = new Padding(2, 1, 2, 5);
		button.ForeColor = ((index == selected) ? accent : foreground);
		button.BackColor = ((index == selected) ? selectedColor : background);
		Button button2 = button;
		button2.FlatAppearance.BorderColor = ((index == selected) ? accent : border);
		button2.Click += delegate
		{
			SelectedIndex = index;
		};
		buttons.Add(button2);
		navigation.Controls.Add(button2, index, 0);
	}
}
public sealed class VoiceReading
{
	public float Peak;

	public float Rms;

	public double Frequency;

	public double Confidence;

	public bool Clipping;

	public string Note = "—";

	public int Cents;
}
public static class SingingTools
{
	public const string EngineVersion = "15.0.0";

	public const int MaximumSongMs = 1200000;

	public static double Decibels(double amplitude)
	{
		if (!(amplitude <= 1E-06))
		{
			return 20.0 * Math.Log10(amplitude);
		}
		return -120.0;
	}

	public static double NoteNumber(double hz)
	{
		if (!(hz > 0.0))
		{
			return double.NaN;
		}
		return 69.0 + 12.0 * Math.Log(hz / 440.0, 2.0);
	}

	public static string NoteName(double hz)
	{
		double num = NoteNumber(hz);
		if (double.IsNaN(num) || double.IsInfinity(num) || num < 0.0 || num > 127.0)
		{
			return "—";
		}
		int num2 = (int)Math.Round(num);
		return (new string[12]
		{
			"C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯", "A",
			"A♯", "B"
		})[num2 % 12] + (num2 / 12 - 1);
	}

	public static VoiceReading Analyse(float[] samples, int rate)
	{
		VoiceReading voiceReading = new VoiceReading();
		if (samples == null || samples.Length < 512 || rate < 4000)
		{
			return voiceReading;
		}
		double num = 0.0;
		double num2 = 0.0;
		foreach (float num3 in samples)
		{
			num2 += (double)num3;
			voiceReading.Peak = Math.Max(voiceReading.Peak, Math.Abs(num3));
			num += (double)(num3 * num3);
		}
		num2 /= (double)samples.Length;
		voiceReading.Rms = (float)Math.Sqrt(num / (double)samples.Length);
		voiceReading.Clipping = voiceReading.Peak >= 0.985f;
		if (voiceReading.Rms < 0.004f)
		{
			return voiceReading;
		}
		int num4 = Math.Max(2, rate / 1100);
		int num5 = Math.Min(rate / 60, samples.Length / 2 - 1);
		int num6 = samples.Length - num5;
		double[] array = new double[num5 + 1];
		double num7 = 0.0;
		for (int j = 1; j <= num5; j++)
		{
			double num8 = 0.0;
			for (int k = 0; k < num6; k++)
			{
				double num9 = (double)samples[k] - num2 - ((double)samples[k + j] - num2);
				num8 += num9 * num9;
			}
			num7 += num8;
			array[j] = ((num7 > 0.0) ? (num8 * (double)j / num7) : 1.0);
		}
		int num10 = 0;
		for (int l = num4; l < num5; l++)
		{
			if (!(array[l] >= 0.16))
			{
				for (; l + 1 <= num5 && array[l + 1] < array[l]; l++)
				{
				}
				num10 = l;
				break;
			}
		}
		if (num10 == 0)
		{
			return voiceReading;
		}
		double num11 = num10;
		if (num10 > 1 && num10 < num5)
		{
			double num12 = array[num10 - 1];
			double num13 = array[num10];
			double num14 = array[num10 + 1];
			double num15 = 2.0 * (2.0 * num13 - num14 - num12);
			if (Math.Abs(num15) > 1E-06)
			{
				num11 += (num14 - num12) / num15;
			}
		}
		voiceReading.Frequency = (double)rate / num11;
		voiceReading.Confidence = Math.Max(0.0, Math.Min(1.0, 1.0 - array[num10]));
		voiceReading.Note = NoteName(voiceReading.Frequency);
		double num16 = NoteNumber(voiceReading.Frequency);
		voiceReading.Cents = (int)Math.Round((num16 - Math.Round(num16)) * 100.0);
		return voiceReading;
	}

	public static short Limit(double sample)
	{
		return (short)Math.Round(Math.Max(-1.0, Math.Min(0.999969, sample)) * 32768.0);
	}

	public static void Mix16(float[] instrumental, float[] vocals, int count, int vocalCount, float volume, float guide, byte[] destination)
	{
		if (instrumental == null || destination == null || count < 0 || count > instrumental.Length || count * 2 > destination.Length || vocalCount < 0 || vocalCount > count || vocalCount > ((vocals != null) ? vocals.Length : 0))
		{
			throw new ArgumentException("Invalid stem buffer lengths.");
		}
		volume = Math.Max(0f, Math.Min(1f, volume));
		guide = Math.Max(0f, Math.Min(1f, guide));
		for (int i = 0; i < count; i++)
		{
			double num = instrumental[i] + ((i < vocalCount) ? (vocals[i] * guide) : 0f);
			short num2 = Limit(num * (double)volume);
			destination[i * 2] = (byte)num2;
			destination[i * 2 + 1] = (byte)(num2 >> 8);
		}
	}

	public static int BackingTarget(int position, int offset, bool playing, long elapsed, int duration)
	{
		long num = ((playing && elapsed >= 0 && elapsed <= 500) ? elapsed : 0);
		return (int)Math.Max(0L, Math.Min(duration, (long)position + (long)Math.Max(-500, Math.Min(500, offset)) + num));
	}

	public static string LocalAudioPath(string url)
	{
		if (string.IsNullOrWhiteSpace(url))
		{
			return "";
		}
		if (Uri.TryCreate(url, UriKind.Absolute, out var result) && !result.IsFile)
		{
			return "";
		}
		string path = ((result != null && result.IsFile) ? result.LocalPath : url);
		try
		{
			return File.Exists(path) ? Path.GetFullPath(path) : "";
		}
		catch (Exception)
		{
			return "";
		}
	}

	public static string CacheKey(string path)
	{
		return CacheKey(path, "studio");
	}

	public static string CacheKey(string path, string profile)
	{
		if (profile != "studio" && profile != "fast")
		{
			throw new ArgumentException("Unknown instrumental quality.");
		}
		FileInfo fileInfo = new FileInfo(path);
		string s = Path.GetFullPath(path) + "|" + fileInfo.Length + "|" + fileInfo.LastWriteTimeUtc.Ticks + ((profile == "studio") ? "|htdemucs_ft-v14" : "|htdemucs-fast-v15");
		using SHA256 sHA = SHA256.Create();
		return BitConverter.ToString(sHA.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").ToLowerInvariant();
	}

	public static string QuoteArgument(string value)
	{
		StringBuilder stringBuilder = new StringBuilder("\"");
		int num = 0;
		string text = value ?? "";
		foreach (char c in text)
		{
			switch (c)
			{
			case '\\':
				num++;
				break;
			case '"':
				stringBuilder.Append('\\', num * 2 + 1).Append(c);
				num = 0;
				break;
			default:
				stringBuilder.Append('\\', num).Append(c);
				num = 0;
				break;
			}
		}
		return stringBuilder.Append('\\', num * 2).Append('"').ToString();
	}

	public static bool DurationMatches(PcmWaveInfo wave, int duration)
	{
		if (wave != null && duration > 0 && Math.Abs(wave.DurationMs - duration) <= 1500)
		{
			return wave.DurationMs <= 1200000;
		}
		return false;
	}

	public static void WriteAtomic(string path, string text)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		string text2 = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
		try
		{
			using (FileStream fileStream = new FileStream(text2, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
				byte[] bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text);
				fileStream.Write(bytes, 0, bytes.Length);
				fileStream.Flush(flushToDisk: true);
			}
			if (File.Exists(path))
			{
				File.Replace(text2, path, null);
			}
			else
			{
				File.Move(text2, path);
			}
		}
		finally
		{
			if (File.Exists(text2))
			{
				File.Delete(text2);
			}
		}
	}

	public static BackingTrack ReadBacking(string folder, int duration)
	{
		try
		{
			string text = Path.Combine(folder, "backing.json");
			if (!File.Exists(text) || new FileInfo(text).Length > 65536)
			{
				return null;
			}
			BackingTrack backingTrack = new JavaScriptSerializer().Deserialize<BackingTrack>(File.ReadAllText(text));
			if (backingTrack == null || backingTrack.Version != 1 || (!string.IsNullOrEmpty(backingTrack.Generation) && !Regex.IsMatch(backingTrack.Generation, "^[a-zA-Z0-9_-]{1,64}$")))
			{
				return null;
			}
			backingTrack.Folder = folder;
			PcmWaveInfo pcmWaveInfo = PcmWaveInfo.Read(backingTrack.InstrumentalPath);
			if (!DurationMatches(pcmWaveInfo, duration))
			{
				return null;
			}
			if (backingTrack.HasVocals)
			{
				PcmWaveInfo pcmWaveInfo2 = PcmWaveInfo.Read(backingTrack.VocalsPath);
				if (pcmWaveInfo.SampleRate != pcmWaveInfo2.SampleRate || pcmWaveInfo.Channels != pcmWaveInfo2.Channels || pcmWaveInfo.FrameCount != pcmWaveInfo2.FrameCount)
				{
					return null;
				}
			}
			return backingTrack;
		}
		catch (Exception)
		{
			return null;
		}
	}

	public static BackingTrack ImportBacking(string input, string folder, int duration, Func<bool> cancelled = null)
	{
		PcmWaveInfo wave = PcmWaveInfo.Read(input);
		if (!DurationMatches(wave, duration))
		{
			throw new InvalidDataException("Choose the full-song WAV with the same duration and start point as this track (within 1.5 seconds).");
		}
		Directory.CreateDirectory(folder);
		string text = "import-" + Guid.NewGuid().ToString("N");
		string text2 = Path.Combine(folder, text);
		bool flag = false;
		using FileStream fileStream = new FileStream(Path.Combine(folder, "preparing.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
		try
		{
			fileStream.Lock(0L, 1L);
			Directory.CreateDirectory(text2);
			using (FileStream fileStream2 = File.OpenRead(input))
			{
				using FileStream fileStream3 = new FileStream(Path.Combine(text2, "instrumental.wav"), FileMode.CreateNew, FileAccess.Write, FileShare.None);
				byte[] array = new byte[262144];
				int count;
				while ((count = fileStream2.Read(array, 0, array.Length)) > 0)
				{
					if (cancelled != null && cancelled())
					{
						throw new OperationCanceledException("Instrumental import cancelled.");
					}
					fileStream3.Write(array, 0, count);
				}
				fileStream3.Flush(flushToDisk: true);
			}
			if (cancelled != null && cancelled())
			{
				throw new OperationCanceledException("Instrumental import cancelled.");
			}
			PcmWaveInfo wave2 = PcmWaveInfo.Read(Path.Combine(text2, "instrumental.wav"));
			if (!DurationMatches(wave2, duration))
			{
				throw new InvalidDataException("The WAV changed while being imported.");
			}
			BackingTrack backingTrack = new BackingTrack();
			backingTrack.Version = 1;
			backingTrack.Model = "Imported instrumental";
			backingTrack.HasVocals = false;
			backingTrack.Folder = folder;
			backingTrack.Generation = text;
			BackingTrack backingTrack2 = backingTrack;
			WriteAtomic(Path.Combine(folder, "backing.json"), new JavaScriptSerializer().Serialize(backingTrack2));
			flag = true;
			return backingTrack2;
		}
		finally
		{
			if (!flag && Directory.Exists(text2))
			{
				Directory.Delete(text2, recursive: true);
			}
		}
	}
}
public sealed class BackingTrack
{
	public int Version = 1;

	public string Model = "htdemucs_ft";

	public string Device = "";

	public string Folder = "";

	public string Generation = "";

	public bool HasVocals;

	public string InstrumentalPath => Path.Combine(Folder, Generation ?? "", "instrumental.wav");

	public string VocalsPath => Path.Combine(Folder, Generation ?? "", "vocals.wav");
}
public sealed class PcmWaveInfo
{
	public int SampleRate;

	public int Channels;

	public int Bits;

	public int BlockAlign;

	public long DataOffset;

	public long DataLength;

	public long FrameCount => DataLength / BlockAlign;

	public int DurationMs => (int)(FrameCount * 1000 / SampleRate);

	public static PcmWaveInfo Read(string path)
	{
		using FileStream fileStream = File.OpenRead(path);
		using BinaryReader binaryReader = new BinaryReader(fileStream);
		if (fileStream.Length < 44 || fileStream.Length > 1073741824)
		{
			throw new InvalidDataException("Use a PCM WAV of up to 1 GB.");
		}
		if (binaryReader.ReadUInt32() != 1179011410)
		{
			throw new InvalidDataException("This file is not a RIFF WAV.");
		}
		long num = (long)binaryReader.ReadUInt32() + 8L;
		if (binaryReader.ReadUInt32() != 1163280727 || num > fileStream.Length || num < 44)
		{
			throw new InvalidDataException("The WAV header is incomplete.");
		}
		PcmWaveInfo pcmWaveInfo = new PcmWaveInfo();
		bool flag = false;
		bool flag2 = false;
		while (fileStream.Position + 8 <= num)
		{
			uint num2 = binaryReader.ReadUInt32();
			uint num3 = binaryReader.ReadUInt32();
			long position = fileStream.Position;
			long num4 = position + num3;
			if (num4 > num || num4 < position)
			{
				throw new InvalidDataException("A WAV chunk is truncated.");
			}
			switch (num2)
			{
			case 544501094u:
			{
				if (num3 < 16)
				{
					throw new InvalidDataException("The WAV format is truncated.");
				}
				int num5 = binaryReader.ReadUInt16();
				pcmWaveInfo.Channels = binaryReader.ReadUInt16();
				pcmWaveInfo.SampleRate = binaryReader.ReadInt32();
				uint num6 = binaryReader.ReadUInt32();
				pcmWaveInfo.BlockAlign = binaryReader.ReadUInt16();
				pcmWaveInfo.Bits = binaryReader.ReadUInt16();
				if (num5 == 65534 && num3 >= 40)
				{
					if (binaryReader.ReadUInt16() < 22)
					{
						throw new InvalidDataException("Invalid extended WAV format.");
					}
					int num7 = binaryReader.ReadUInt16();
					binaryReader.ReadUInt32();
					byte[] b = binaryReader.ReadBytes(16);
					num5 = ((!(new Guid(b) != new Guid("00000001-0000-0010-8000-00aa00389b71")) && num7 == pcmWaveInfo.Bits) ? 1 : 0);
				}
				if (num5 != 1 || (pcmWaveInfo.Channels != 1 && pcmWaveInfo.Channels != 2) || (pcmWaveInfo.Bits != 16 && pcmWaveInfo.Bits != 24) || pcmWaveInfo.SampleRate < 16000 || pcmWaveInfo.SampleRate > 96000 || pcmWaveInfo.BlockAlign != pcmWaveInfo.Channels * pcmWaveInfo.Bits / 8 || num6 != pcmWaveInfo.SampleRate * pcmWaveInfo.BlockAlign)
				{
					throw new InvalidDataException("Use mono or stereo PCM WAV, 16/24-bit, 16–96 kHz. Convert float WAV or MP3 to PCM first.");
				}
				flag = true;
				break;
			}
			case 1635017060u:
				if (!flag2)
				{
					pcmWaveInfo.DataOffset = position;
					pcmWaveInfo.DataLength = num3;
					flag2 = true;
				}
				break;
			}
			fileStream.Position = num4 + (num3 & 1);
		}
		if (!flag || !flag2 || pcmWaveInfo.DataLength == 0 || pcmWaveInfo.DataLength % pcmWaveInfo.BlockAlign != 0)
		{
			throw new InvalidDataException("The WAV contains no complete PCM audio frames.");
		}
		return pcmWaveInfo;
	}
}
internal sealed class PcmWaveReader : IDisposable
{
	private readonly FileStream stream;

	public readonly PcmWaveInfo Info;

	private byte[] buffer = new byte[0];

	public PcmWaveReader(string path)
	{
		Info = PcmWaveInfo.Read(path);
		stream = File.OpenRead(path);
		Seek(0);
	}

	public void Seek(int milliseconds)
	{
		long num = Math.Max(0L, Math.Min(Info.FrameCount, (long)milliseconds * (long)Info.SampleRate / 1000));
		stream.Position = Info.DataOffset + num * Info.BlockAlign;
	}

	public int Read(float[] destination, int frames)
	{
		int num = (int)Math.Min(frames * Info.BlockAlign, Info.DataOffset + Info.DataLength - stream.Position);
		if (buffer.Length < num)
		{
			buffer = new byte[num];
		}
		int i;
		int num2;
		for (i = 0; i < num; i += num2)
		{
			num2 = stream.Read(buffer, i, num - i);
			if (num2 == 0)
			{
				break;
			}
		}
		int num3 = i / (Info.Bits / 8);
		for (int j = 0; j < num3; j++)
		{
			int num4 = j * Info.Bits / 8;
			if (Info.Bits == 16)
			{
				destination[j] = (float)(short)(buffer[num4] | (buffer[num4 + 1] << 8)) / 32768f;
				continue;
			}
			int num5 = buffer[num4] | (buffer[num4 + 1] << 8) | (buffer[num4 + 2] << 16);
			if ((num5 & 0x800000) != 0)
			{
				num5 |= -16777216;
			}
			destination[j] = (float)num5 / 8388608f;
		}
		return num3 / Info.Channels;
	}

	public void Dispose()
	{
		stream.Dispose();
	}
}
public sealed class VoiceWaveWriter : IDisposable
{
	private readonly FileStream stream;

	private readonly BinaryWriter writer;

	private readonly int rate;

	private long length;

	private long checkpoint;

	private bool closed;

	public VoiceWaveWriter(string path, int sampleRate)
	{
		if (sampleRate < 8000 || sampleRate > 192000)
		{
			throw new ArgumentOutOfRangeException("sampleRate");
		}
		rate = sampleRate;
		stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
		writer = new BinaryWriter(stream);
		Header(0u);
	}

	private void Header(uint bytes)
	{
		stream.Position = 0L;
		writer.Write(1179011410u);
		writer.Write(bytes + 36);
		writer.Write(1163280727u);
		writer.Write(544501094u);
		writer.Write(16u);
		writer.Write((ushort)1);
		writer.Write((ushort)1);
		writer.Write(rate);
		writer.Write(rate * 2);
		writer.Write((ushort)2);
		writer.Write((ushort)16);
		writer.Write(1635017060u);
		writer.Write(bytes);
	}

	public void Write(byte[] pcm, int count)
	{
		if (closed)
		{
			throw new ObjectDisposedException("Voice recording");
		}
		if (pcm == null)
		{
			throw new ArgumentNullException("pcm");
		}
		if (count < 0 || count > pcm.Length || (count & 1) != 0)
		{
			throw new ArgumentOutOfRangeException("count");
		}
		if (length + count > (long)rate * 2L * 7200)
		{
			throw new IOException("The two-hour voice recording limit was reached. Save this take and start another.");
		}
		writer.Write(pcm, 0, count);
		length += count;
		if (length - checkpoint >= (long)rate * 4L)
		{
			Header((uint)length);
			stream.Position = 44 + length;
			writer.Flush();
			checkpoint = length;
		}
	}

	public void Dispose()
	{
		if (closed)
		{
			return;
		}
		closed = true;
		try
		{
			Header((uint)length);
			writer.Flush();
			stream.Flush(flushToDisk: true);
		}
		finally
		{
			writer.Dispose();
		}
	}
}
public sealed class MusicBeeVolumeLease : IDisposable
{
	private readonly Func<float> get;

	private readonly Func<float, bool> set;

	public float Original { get; private set; }

	public bool Active { get; private set; }

	public MusicBeeVolumeLease(Func<float> read, Func<float, bool> write)
	{
		get = read;
		set = write;
	}

	public void Acquire()
	{
		if (Active)
		{
			return;
		}
		if (get == null || set == null)
		{
			throw new InvalidOperationException("MusicBee volume control is unavailable.");
		}
		Original = get();
		if (float.IsNaN(Original) || Original <= 0f || Original > 1f)
		{
			throw new InvalidOperationException("Raise MusicBee's volume before starting instrumental mode.");
		}
		try
		{
			if (!set(0f) || Math.Abs(get()) > 0.0005f)
			{
				throw new InvalidOperationException("MusicBee could not silence the original track. Use shared audio output and try again.");
			}
		}
		catch
		{
			try
			{
				if (Math.Abs(get()) <= 0.0005f)
				{
					set(Original);
				}
			}
			catch (Exception)
			{
			}
			throw;
		}
		Active = true;
	}

	public bool StillOwned()
	{
		if (Active)
		{
			return Math.Abs(get()) <= 0.0005f;
		}
		return false;
	}

	public void Dispose()
	{
		if (Active)
		{
			Active = false;
			if (Math.Abs(get()) <= 0.0005f && !set(Original))
			{
				throw new InvalidOperationException("MusicBee could not restore its volume. Set it manually to " + Math.Round(Original * 100f) + "%.");
			}
		}
	}
}
public sealed class SingingDevice
{
	public int Id;

	public string Name;

	public override string ToString()
	{
		return Name;
	}
}
public interface ISingingMicrophone : IDisposable
{
	VoiceReading Reading { get; }

	string Error { get; }

	bool Recording { get; }

	int SampleRate { get; }

	void Start();

	void Configure(float gain, bool gate, bool monitor);

	void StartRecording(string path);

	void StopRecording();
}
public interface IInstrumentalPlayer : IDisposable
{
	string Error { get; }

	void Start();

	void Sync(int position, bool playing);

	void Configure(float volume, float guide, int offset);
}
internal static class GardenWaveNative
{
	[StructLayout(LayoutKind.Sequential, Pack = 2)]
	internal struct Format
	{
		public ushort Tag;

		public ushort Channels;

		public uint Rate;

		public uint BytesPerSecond;

		public ushort Align;

		public ushort Bits;

		public ushort Extra;

		public static Format Pcm(int rate, int channels)
		{
			return new Format
			{
				Tag = 1,
				Channels = (ushort)channels,
				Rate = (uint)rate,
				BytesPerSecond = (uint)(rate * channels * 2),
				Align = (ushort)(channels * 2),
				Bits = 16
			};
		}
	}

	internal struct Header
	{
		public IntPtr Data;

		public uint Length;

		public uint Recorded;

		public UIntPtr User;

		public uint Flags;

		public uint Loops;

		public IntPtr Next;

		public UIntPtr Reserved;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct InputCaps
	{
		public ushort Manufacturer;

		public ushort Product;

		public uint Version;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string Name;

		public uint Formats;

		public ushort Channels;

		public ushort Reserved;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct OutputCaps
	{
		public ushort Manufacturer;

		public ushort Product;

		public uint Version;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string Name;

		public uint Formats;

		public ushort Channels;

		public ushort Reserved;

		public uint Support;
	}

	[StructLayout(LayoutKind.Explicit, Size = 12)]
	internal struct Time
	{
		[FieldOffset(0)]
		public uint Type;

		[FieldOffset(4)]
		public uint Value;
	}

	internal sealed class Buffer : IDisposable
	{
		public readonly IntPtr Data;

		public readonly IntPtr Pointer;

		public readonly int Capacity;

		public bool Prepared;

		public Buffer(int capacity)
		{
			Capacity = capacity;
			Data = Marshal.AllocHGlobal(capacity);
			Pointer = Marshal.AllocHGlobal((int)HeaderSize);
			Marshal.StructureToPtr(new Header
			{
				Data = Data,
				Length = (uint)capacity
			}, Pointer, fDeleteOld: false);
		}

		public void Copy(byte[] bytes, int length)
		{
			Marshal.Copy(bytes, 0, Data, length);
			Marshal.WriteInt32(Pointer, IntPtr.Size, length);
		}

		public void Dispose()
		{
			Marshal.FreeHGlobal(Pointer);
			Marshal.FreeHGlobal(Data);
		}
	}

	internal static readonly uint HeaderSize = (uint)Marshal.SizeOf(typeof(Header));

	private static readonly int FlagsOffset = (int)Marshal.OffsetOf(typeof(Header), "Flags");

	internal static bool Supported => Environment.OSVersion.Platform == PlatformID.Win32NT;

	[DllImport("winmm.dll")]
	internal static extern uint waveInGetNumDevs();

	[DllImport("winmm.dll")]
	internal static extern uint waveOutGetNumDevs();

	[DllImport("winmm.dll", CharSet = CharSet.Unicode)]
	private static extern uint waveInGetDevCapsW(UIntPtr id, out InputCaps caps, uint size);

	[DllImport("winmm.dll", CharSet = CharSet.Unicode)]
	private static extern uint waveOutGetDevCapsW(UIntPtr id, out OutputCaps caps, uint size);

	[DllImport("winmm.dll")]
	internal static extern uint waveInOpen(out IntPtr handle, uint id, ref Format format, IntPtr callback, UIntPtr instance, uint flags);

	[DllImport("winmm.dll")]
	internal static extern uint waveInPrepareHeader(IntPtr handle, IntPtr header, uint size);

	[DllImport("winmm.dll")]
	internal static extern uint waveInUnprepareHeader(IntPtr handle, IntPtr header, uint size);

	[DllImport("winmm.dll")]
	internal static extern uint waveInAddBuffer(IntPtr handle, IntPtr header, uint size);

	[DllImport("winmm.dll")]
	internal static extern uint waveInStart(IntPtr handle);

	[DllImport("winmm.dll")]
	internal static extern uint waveInReset(IntPtr handle);

	[DllImport("winmm.dll")]
	internal static extern uint waveInClose(IntPtr handle);

	[DllImport("winmm.dll")]
	internal static extern uint waveOutOpen(out IntPtr handle, uint id, ref Format format, IntPtr callback, UIntPtr instance, uint flags);

	[DllImport("winmm.dll")]
	internal static extern uint waveOutPrepareHeader(IntPtr handle, IntPtr header, uint size);

	[DllImport("winmm.dll")]
	internal static extern uint waveOutUnprepareHeader(IntPtr handle, IntPtr header, uint size);

	[DllImport("winmm.dll")]
	internal static extern uint waveOutWrite(IntPtr handle, IntPtr header, uint size);

	[DllImport("winmm.dll")]
	internal static extern uint waveOutReset(IntPtr handle);

	[DllImport("winmm.dll")]
	internal static extern uint waveOutPause(IntPtr handle);

	[DllImport("winmm.dll")]
	internal static extern uint waveOutRestart(IntPtr handle);

	[DllImport("winmm.dll")]
	internal static extern uint waveOutGetPosition(IntPtr handle, ref Time time, uint size);

	[DllImport("winmm.dll")]
	internal static extern uint waveOutClose(IntPtr handle);

	internal static void Check(uint result, string action)
	{
		if (result != 0)
		{
			throw new IOException(action + " (Windows audio error " + result + "). Check the device, Windows microphone access and shared audio output.");
		}
	}

	internal static uint Flags(IntPtr header)
	{
		return (uint)Marshal.ReadInt32(header, FlagsOffset);
	}

	internal static List<SingingDevice> Devices(bool input)
	{
		List<SingingDevice> list = new List<SingingDevice>();
		list.Add(new SingingDevice
		{
			Id = -1,
			Name = (input ? "Windows default microphone" : "Windows default playback")
		});
		if (!Supported)
		{
			return list;
		}
		try
		{
			uint num = (input ? waveInGetNumDevs() : waveOutGetNumDevs());
			for (uint num2 = 0u; num2 < num; num2++)
			{
				string text = "";
				OutputCaps caps2;
				if (input)
				{
					if (waveInGetDevCapsW(new UIntPtr(num2), out var caps, (uint)Marshal.SizeOf(typeof(InputCaps))) == 0)
					{
						text = caps.Name;
					}
				}
				else if (waveOutGetDevCapsW(new UIntPtr(num2), out caps2, (uint)Marshal.SizeOf(typeof(OutputCaps))) == 0)
				{
					text = caps2.Name;
				}
				if (!string.IsNullOrWhiteSpace(text))
				{
					list.Add(new SingingDevice
					{
						Id = (int)num2,
						Name = text
					});
				}
			}
		}
		catch (Exception)
		{
		}
		return list;
	}
}
internal sealed class GardenWaveOutput : IDisposable
{
	private IntPtr handle;

	private readonly List<GardenWaveNative.Buffer> buffers = new List<GardenWaveNative.Buffer>();

	private readonly int rate;

	private readonly int align;

	private int next;

	public bool CanWrite => (GardenWaveNative.Flags(buffers[next].Pointer) & 0x10) == 0;

	public int PositionMs
	{
		get
		{
			GardenWaveNative.Time time = new GardenWaveNative.Time
			{
				Type = 4u
			};
			GardenWaveNative.Check(GardenWaveNative.waveOutGetPosition(handle, ref time, 12u), "Cannot read playback position");
			if (time.Type == 4)
			{
				return (int)((long)time.Value * 1000L / (rate * align));
			}
			if (time.Type == 2)
			{
				return (int)((long)time.Value * 1000L / rate);
			}
			if (time.Type == 1)
			{
				return (int)time.Value;
			}
			throw new IOException("This playback device does not report a usable audio clock.");
		}
	}

	public GardenWaveOutput(int device, int sampleRate, int channels, int bytes, int count)
	{
		rate = sampleRate;
		align = channels * 2;
		GardenWaveNative.Format format = GardenWaveNative.Format.Pcm(rate, channels);
		GardenWaveNative.Check(GardenWaveNative.waveOutOpen(out handle, (uint)device, ref format, IntPtr.Zero, UIntPtr.Zero, 0u), "Cannot open the playback device");
		try
		{
			for (int i = 0; i < count; i++)
			{
				GardenWaveNative.Buffer buffer = new GardenWaveNative.Buffer(bytes);
				buffers.Add(buffer);
				GardenWaveNative.Check(GardenWaveNative.waveOutPrepareHeader(handle, buffer.Pointer, GardenWaveNative.HeaderSize), "Cannot prepare playback");
				buffer.Prepared = true;
			}
		}
		catch
		{
			Dispose();
			throw;
		}
	}

	public bool Write(byte[] bytes, int length)
	{
		if (!CanWrite)
		{
			return false;
		}
		GardenWaveNative.Buffer buffer = buffers[next];
		if (length > buffer.Capacity || length <= 0 || length % align != 0)
		{
			throw new InvalidDataException("Invalid playback buffer size.");
		}
		buffer.Copy(bytes, length);
		GardenWaveNative.Check(GardenWaveNative.waveOutWrite(handle, buffer.Pointer, GardenWaveNative.HeaderSize), "The playback device stopped accepting audio");
		next = (next + 1) % buffers.Count;
		return true;
	}

	public void Reset()
	{
		GardenWaveNative.Check(GardenWaveNative.waveOutReset(handle), "Cannot reset playback");
		next = 0;
	}

	public void Pause()
	{
		GardenWaveNative.Check(GardenWaveNative.waveOutPause(handle), "Cannot pause playback");
	}

	public void Resume()
	{
		GardenWaveNative.Check(GardenWaveNative.waveOutRestart(handle), "Cannot resume playback");
	}

	public void Dispose()
	{
		if (handle == IntPtr.Zero)
		{
			return;
		}
		GardenWaveNative.waveOutReset(handle);
		foreach (GardenWaveNative.Buffer buffer in buffers)
		{
			if (!buffer.Prepared || GardenWaveNative.waveOutUnprepareHeader(handle, buffer.Pointer, GardenWaveNative.HeaderSize) == 0)
			{
				buffer.Dispose();
			}
		}
		buffers.Clear();
		GardenWaveNative.waveOutClose(handle);
		handle = IntPtr.Zero;
	}
}
public sealed class SingingMicrophone : ISingingMicrophone, IDisposable
{
	public volatile int Echo,Reverb;
    internal volatile VocalSettings Settings33;
    private readonly int inputDevice;

	private readonly int outputDevice;

	private readonly object sync = new object();

	private Thread worker;

	private volatile bool stopping;

	private float gain = 1f;

	private bool gate = true;

	private bool monitor;

	private VoiceReading reading = new VoiceReading();

	private string error = "";

	private VoiceWaveWriter recorder;

	private readonly ManualResetEvent ready = new ManualResetEvent(initialState: false);

	private int rate;

	public VoiceReading Reading
	{
		get
		{
			lock (sync)
			{
				return reading;
			}
		}
	}

	public string Error
	{
		get
		{
			lock (sync)
			{
				return error;
			}
		}
	}

	public bool Recording
	{
		get
		{
			lock (sync)
			{
				return recorder != null;
			}
		}
	}

	public int SampleRate => rate;

	public SingingMicrophone(int input, int output)
	{
		inputDevice = input;
		outputDevice = output;
	}

	public void Configure(float value, bool noiseGate, bool hear)
	{
		lock (sync)
		{
			gain = Math.Max(0f, Math.Min(3f, value));
			gate = noiseGate;
			monitor = hear;
		}
	}

	public void Start()
	{
		if (!GardenWaveNative.Supported)
		{
			throw new PlatformNotSupportedException("Microphone capture runs on Windows inside MusicBee.");
		}
		if (worker != null)
		{
			throw new InvalidOperationException("The microphone is already running.");
		}
		worker = new Thread(Run)
		{
			IsBackground = true,
			Name = "Shadow Garden microphone"
		};
		worker.Start();
		if (!ready.WaitOne(5000))
		{
			Dispose();
			throw new IOException("The microphone did not open within five seconds.");
		}
		if (Error.Length > 0)
		{
			string message = Error;
			Dispose();
			throw new IOException(message);
		}
	}

	public void StartRecording(string path)
	{
		lock (sync)
		{
			if (worker == null || stopping || Error.Length > 0)
			{
				throw new InvalidOperationException("Start singing before recording your voice.");
			}
			if (recorder != null)
			{
				throw new InvalidOperationException("Finish the current recording first.");
			}
			recorder = new VoiceWaveWriter(path, rate);
		}
	}

	public void StopRecording()
	{
		lock (sync)
		{
			if (recorder != null)
			{
				VoiceWaveWriter voiceWaveWriter = recorder;
				recorder = null;
				voiceWaveWriter.Dispose();
			}
		}
	}

	private void Run()
	{
		IntPtr handle = IntPtr.Zero;
		List<GardenWaveNative.Buffer> list = new List<GardenWaveNative.Buffer>();
		GardenWaveOutput gardenWaveOutput = null;
		using AutoResetEvent autoResetEvent = new AutoResetEvent(initialState: false);
		try
		{
			uint num = 0u;
			int[] array = new int[3] { 48000, 44100, 16000 };
			foreach (int num2 in array)
			{
				GardenWaveNative.Format format = GardenWaveNative.Format.Pcm(num2, 1);
				num = GardenWaveNative.waveInOpen(out handle, (uint)inputDevice, ref format, autoResetEvent.SafeWaitHandle.DangerousGetHandle(), UIntPtr.Zero, 327680u);
				if (num == 0)
				{
					rate = num2;
					break;
				}
			}
			GardenWaveNative.Check(num, "Cannot open the microphone");
			int num3 = rate / 50 * 2;
			for (int j = 0; j < 6; j++)
			{
				GardenWaveNative.Buffer buffer = new GardenWaveNative.Buffer(num3);
				list.Add(buffer);
				GardenWaveNative.Check(GardenWaveNative.waveInPrepareHeader(handle, buffer.Pointer, GardenWaveNative.HeaderSize), "Cannot prepare microphone input");
				buffer.Prepared = true;
				GardenWaveNative.Check(GardenWaveNative.waveInAddBuffer(handle, buffer.Pointer, GardenWaveNative.HeaderSize), "Cannot queue microphone input");
			}
			GardenWaveNative.Check(GardenWaveNative.waveInStart(handle), "Cannot start microphone input");
			ready.Set();
			byte[] array2 = new byte[num3];
			var fx32=new RoomFx(rate);var strip33=new VocalStrip(rate);
            float[] array3 = new float[6144];
			int num4 = 0;
			int num5 = 0;
			int num6 = 0;
			double num7 = 0.0;
			VoiceReading voiceReading = new VoiceReading();
			Stopwatch stopwatch = Stopwatch.StartNew();
			long num8 = 0L;
			while (!stopping)
			{
				autoResetEvent.WaitOne(10);
				float num9;
				bool flag;
				bool flag2;
				lock (sync)
				{
					num9 = gain;
					flag = gate;
					flag2 = monitor;
				}
				if (!flag2 && gardenWaveOutput != null)
				{
					gardenWaveOutput.Dispose();
					gardenWaveOutput = null;
				}
				if (flag2 && gardenWaveOutput == null)
				{
					try
					{
						gardenWaveOutput = new GardenWaveOutput(outputDevice, rate, 1, num3, 3);
					}
					catch (Exception ex)
					{
						lock (sync)
						{
							monitor = false;
							error = "Monitoring failed: " + ex.Message;
						}
						flag2 = false;
					}
				}
				for (int k = 0; k < list.Count; k++)
				{
					GardenWaveNative.Buffer buffer2 = list[num6];
					if ((GardenWaveNative.Flags(buffer2.Pointer) & 1) == 0)
					{
						break;
					}
					int num10 = (int)Math.Min(((GardenWaveNative.Header)Marshal.PtrToStructure(buffer2.Pointer, typeof(GardenWaveNative.Header))).Recorded, (uint)num3) & -2;
					Marshal.Copy(buffer2.Data, array2, 0, num10);
					float num11 = 0f;
					double num12 = 0.0;
					for (int l = 0; l < num10; l += 2)
					{
						float num13 = (float)(short)(array2[l] | (array2[l + 1] << 8)) / 32768f;
						num11 = Math.Max(num11, Math.Abs(num13));
						num12 += (double)(num13 * num13);
					}
					double num14 = ((num10 > 0) ? Math.Sqrt(num12 / (double)(num10 / 2)) : 0.0);
					strip33.Setup(Settings33,voiceReading);
                    double num15 = ((!flag || num14 >= 0.003 || (double)num11 >= 0.015) ? 1 : 0);
					for (int m = 0; m < num10; m += 2)
					{
						float num16 = (float)(short)(array2[m] | (array2[m + 1] << 8)) / 32768f;
						num7 += (num15 - num7) * ((num15 > num7) ? 0.025 : 0.0015);
						short num17 = SingingTools.Limit((double)(num16 * num9) * (flag ? num7 : 1.0));
						num17=fx32.Mix(strip33.Mix(num17),Echo,Reverb);
                        array2[m] = (byte)num17;
						array2[m + 1] = (byte)(num17 >> 8);
						if (num4 == array3.Length)
						{
							Array.Copy(array3, array3.Length / 2, array3, 0, array3.Length / 2);
							num4 = array3.Length / 2;
						}
						array3[num4++] = num16;
						num5++;
					}
					if (num5 >= rate / 12 && num4 >= rate / 8)
					{
						int num18 = Math.Max(1, rate / 12000);
						int num19 = Math.Min(1536, num4 / num18);
						float[] array4 = new float[num19];
						int num20 = num4 - num19 * num18;
						for (int n = 0; n < num19; n++)
						{
							array4[n] = array3[num20 + n * num18];
						}
						voiceReading = SingingTools.Analyse(array4, rate / num18);
						num5 = 0;
					}
					if (num10 > 0)
					{
						num8 = stopwatch.ElapsedMilliseconds;
						lock (sync)
						{
							reading = new VoiceReading
							{
								Peak = num11,
								Rms = (float)num14,
								Clipping = (num11 >= 0.985f || num11 * num9 >= 0.985f),
								Frequency = voiceReading.Frequency,
								Confidence = voiceReading.Confidence,
								Note = voiceReading.Note,
								Cents = voiceReading.Cents
							};
							if (recorder != null)
							{
								try
								{
									recorder.Write(array2, num10);
								}
								catch (Exception ex2)
								{
									error = "Recording stopped: " + ex2.Message;
									try
									{
										recorder.Dispose();
									}
									catch (Exception)
									{
									}
									recorder = null;
								}
							}
						}
						gardenWaveOutput?.Write(array2, num10);
					}
					if (!stopping)
					{
						GardenWaveNative.Check(GardenWaveNative.waveInAddBuffer(handle, buffer2.Pointer, GardenWaveNative.HeaderSize), "The microphone disconnected");
					}
					num6 = (num6 + 1) % list.Count;
				}
				if (stopwatch.ElapsedMilliseconds - num8 > 5000)
				{
					throw new IOException("The microphone stopped returning audio. Reconnect or select another input.");
				}
			}
		}
		catch (Exception ex4)
		{
			lock (sync)
			{
				error = ex4.Message;
			}
		}
		finally
		{
			ready.Set();
			if (handle != IntPtr.Zero)
			{
				GardenWaveNative.waveInReset(handle);
				foreach (GardenWaveNative.Buffer item in list)
				{
					if (!item.Prepared || GardenWaveNative.waveInUnprepareHeader(handle, item.Pointer, GardenWaveNative.HeaderSize) == 0)
					{
						item.Dispose();
					}
				}
				GardenWaveNative.waveInClose(handle);
			}
			gardenWaveOutput?.Dispose();
			try
			{
				StopRecording();
			}
			catch (Exception ex5)
			{
				lock (sync)
				{
					error = "Could not finish the voice WAV: " + ex5.Message;
				}
			}
			stopping = true;
		}
	}

	public void Dispose()
	{
		stopping = true;
		Thread thread = worker;
		if (thread != null && thread != Thread.CurrentThread)
		{
			thread.Join(2000);
		}
		if (thread == null || !thread.IsAlive)
		{
			ready.Dispose();
			worker = null;
		}
	}
}
public sealed class InstrumentalPlayer : IInstrumentalPlayer, IDisposable
{
	private readonly BackingTrack track;

	private readonly int outputDevice;

	private readonly object sync = new object();

	private readonly Stopwatch clock = Stopwatch.StartNew();

	private readonly ManualResetEvent ready = new ManualResetEvent(initialState: false);

	private Thread worker;

	private volatile bool stopping;

	private int position;

	private int offset;

	private long updated;

	private bool playing;

	private float volume = 0.65f;

	private float guide;

	private string error = "";

	public string Error
	{
		get
		{
			lock (sync)
			{
				return error;
			}
		}
	}

	public InstrumentalPlayer(BackingTrack backing, int output)
	{
		track = backing;
		outputDevice = output;
	}

	public void Sync(int milliseconds, bool active)
	{
		lock (sync)
		{
			position = Math.Max(0, milliseconds);
			playing = active;
			updated = clock.ElapsedMilliseconds;
		}
	}

	public void Configure(float level, float vocals, int milliseconds)
	{
		lock (sync)
		{
			volume = Math.Max(0f, Math.Min(1f, level));
			guide = Math.Max(0f, Math.Min(1f, vocals));
			offset = Math.Max(-500, Math.Min(500, milliseconds));
		}
	}

	public void Start()
	{
		if (!GardenWaveNative.Supported)
		{
			throw new PlatformNotSupportedException("Instrumental playback runs on Windows inside MusicBee.");
		}
		if (worker != null)
		{
			throw new InvalidOperationException("The backing track is already running.");
		}
		worker = new Thread(Run)
		{
			IsBackground = true,
			Name = "Shadow Garden instrumental"
		};
		worker.Start();
		if (!ready.WaitOne(5000))
		{
			Dispose();
			throw new IOException("The playback device did not open within five seconds.");
		}
		if (Error.Length > 0)
		{
			string message = Error;
			Dispose();
			throw new IOException(message);
		}
	}

	private void Run()
	{
		try
		{
			using PcmWaveReader pcmWaveReader = new PcmWaveReader(track.InstrumentalPath);
			using PcmWaveReader pcmWaveReader2 = (track.HasVocals ? new PcmWaveReader(track.VocalsPath) : null);
			using GardenWaveOutput gardenWaveOutput = new GardenWaveOutput(outputDevice, pcmWaveReader.Info.SampleRate, pcmWaveReader.Info.Channels, 1024 * pcmWaveReader.Info.Channels * 2, 3);
			gardenWaveOutput.Pause();
			ready.Set();
			int num = -1;
			bool flag = false;
			float[] array = new float[1024 * pcmWaveReader.Info.Channels];
			float[] array2 = new float[array.Length];
			byte[] array3 = new byte[array.Length * 2];
			while (!stopping)
			{
				bool flag2;
				int num3;
				float num4;
				float num5;
				lock (sync)
				{
					long num2 = clock.ElapsedMilliseconds - updated;
					flag2 = playing && num2 <= 500;
					num3 = SingingTools.BackingTarget(position, offset, flag2, num2, pcmWaveReader.Info.DurationMs);
					num4 = volume;
					num5 = guide;
				}
				int num6 = ((num < 0) ? (-999999) : (num + gardenWaveOutput.PositionMs));
				if (num < 0 || Math.Abs(num6 - num3) > 140 || (flag2 && !flag))
				{
					gardenWaveOutput.Reset();
					gardenWaveOutput.Pause();
					pcmWaveReader.Seek(num3);
					pcmWaveReader2?.Seek(num3);
					num = num3;
					num6 = num3;
				}
				if (!flag2)
				{
					if (flag)
					{
						gardenWaveOutput.Pause();
					}
					flag = false;
					Thread.Sleep(8);
					continue;
				}
				while (gardenWaveOutput.CanWrite && !stopping)
				{
					int num7 = pcmWaveReader.Read(array, 1024);
					if (num7 == 0)
					{
						break;
					}
					int num8 = pcmWaveReader2?.Read(array2, num7) ?? 0;
					int num9 = num7 * pcmWaveReader.Info.Channels;
					SingingTools.Mix16(array, array2, num9, num8 * pcmWaveReader.Info.Channels, num4, num5, array3);
					gardenWaveOutput.Write(array3, num9 * 2);
				}
				if (!flag)
				{
					gardenWaveOutput.Resume();
				}
				flag = true;
				Thread.Sleep(6);
			}
		}
		catch (Exception ex)
		{
			lock (sync)
			{
				error = ex.Message;
			}
		}
		finally
		{
			ready.Set();
			stopping = true;
		}
	}

	public void Dispose()
	{
		stopping = true;
		Thread thread = worker;
		if (thread != null && thread != Thread.CurrentThread)
		{
			thread.Join(2000);
		}
		if (thread == null || !thread.IsAlive)
		{
			ready.Dispose();
			worker = null;
		}
	}
}
internal static class SingingEngineFiles
{
	internal static string TestRoot;

	internal static string Shared => TestRoot ?? SingingPaths.SharedRoot(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

	internal static string Root => Path.Combine(Shared, "SingingEngine");

	internal static string Python => Path.Combine(Root, ".venv", "Scripts", "python.exe");

	internal static string SetupStatus => Path.Combine(Root, "setup-status.json");

	internal static bool Installed
	{
		get
		{
			try
			{
				string text = Path.Combine(Root, "ready-v15.json");
				if (!File.Exists(Python) || !File.Exists(text) || new FileInfo(text).Length > 16384)
				{
					return false;
				}
				Dictionary<string, object> dictionary = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(text));
				object value;
				return dictionary != null && dictionary.TryGetValue("Version", out value) && Convert.ToString(value) == "15.0.0";
			}
			catch (Exception)
			{
				return false;
			}
		}
	}

	internal static string Extract(string cache, string name)
	{
		string text = Path.Combine(Shared, "tools-v15");
		Directory.CreateDirectory(text);
		string text2 = Path.Combine(text, name);
		using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ShadowGarden." + name))
		{
			if (stream == null)
			{
				throw new IOException("The singing helper is missing. Reinstall the complete release package.");
			}
			using MemoryStream memoryStream = new MemoryStream();
			stream.CopyTo(memoryStream);
			byte[] array = memoryStream.ToArray();
			if (!File.Exists(text2) || !Equal(File.ReadAllBytes(text2), array))
			{
				string text3 = text2 + "." + Guid.NewGuid().ToString("N") + ".tmp";
				try
				{
					File.WriteAllBytes(text3, array);
					if (File.Exists(text2))
					{
						File.Replace(text3, text2, null);
					}
					else
					{
						File.Move(text3, text2);
					}
				}
				finally
				{
					if (File.Exists(text3))
					{
						File.Delete(text3);
					}
				}
			}
		}
		return text2;
	}

	private static bool Equal(byte[] a, byte[] b)
	{
		if (a.Length != b.Length)
		{
			return false;
		}
		for (int i = 0; i < a.Length; i++)
		{
			if (a[i] != b[i])
			{
				return false;
			}
		}
		return true;
	}

	internal static Process Setup(string cache, string device, string profile = "studio")
	{
		if (!GardenWaveNative.Supported)
		{
			throw new PlatformNotSupportedException("Run Singing Room setup on your Windows PC.");
		}
		Directory.CreateDirectory(Root);
		string value = Extract(cache, "SetupSingingEngine.ps1");
		string value2 = Extract(cache, "shadow_singing_worker.py");
		string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Sysnative", "WindowsPowerShell", "v1.0", "powershell.exe");
		if (!File.Exists(text))
		{
			text = "powershell.exe";
		}
		ProcessStartInfo processStartInfo = new ProcessStartInfo();
		processStartInfo.FileName = text;
		processStartInfo.UseShellExecute = true;
		processStartInfo.Arguments = "-NoProfile -ExecutionPolicy Bypass -File " + SingingTools.QuoteArgument(value) + " -WorkerPath " + SingingTools.QuoteArgument(value2) + " -EngineRoot " + SingingTools.QuoteArgument(Root) + " -Device " + SingingTools.QuoteArgument(device) + " -Profile " + SingingTools.QuoteArgument(profile) + " -CloseWhenDone";
		return Process.Start(processStartInfo);
	}

	internal static string RealPython(string python)
	{
		if (!GardenWaveNative.Supported)
		{
			return python;
		}
		try
		{
			string text = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(python)), "pyvenv.cfg");
			string path = "";
			string text2 = "";
			if (!File.Exists(text) || new FileInfo(text).Length > 16384)
			{
				return python;
			}
			string[] array = File.ReadAllLines(text);
			foreach (string text3 in array)
			{
				int num = text3.IndexOf('=');
				if (num >= 0)
				{
					string text4 = text3.Substring(0, num).Trim();
					string text5 = text3.Substring(num + 1).Trim();
					if (text4 == "home")
					{
						path = text5;
					}
					else if (text4 == "executable")
					{
						text2 = text5;
					}
				}
			}
			if (File.Exists(text2))
			{
				return text2;
			}
			string text6 = Path.Combine(path, "python.exe");
			if (File.Exists(text6))
			{
				return text6;
			}
		}
		catch (Exception)
		{
		}
		return python;
	}
}
internal sealed class SingingProcessJob : IDisposable
{
	private struct BasicLimit
	{
		public long ProcessTime;

		public long JobTime;

		public uint Flags;

		public UIntPtr MinWorking;

		public UIntPtr MaxWorking;

		public uint ActiveProcesses;

		public UIntPtr Affinity;

		public uint Priority;

		public uint Scheduling;
	}

	private struct IoCounters
	{
		public ulong ReadOperations;

		public ulong WriteOperations;

		public ulong OtherOperations;

		public ulong ReadBytes;

		public ulong WriteBytes;

		public ulong OtherBytes;
	}

	private struct ExtendedLimit
	{
		public BasicLimit Basic;

		public IoCounters Io;

		public UIntPtr ProcessMemory;

		public UIntPtr JobMemory;

		public UIntPtr PeakProcessMemory;

		public UIntPtr PeakJobMemory;
	}

	private IntPtr handle;

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern IntPtr CreateJobObject(IntPtr attributes, string name);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool SetInformationJobObject(IntPtr job, int type, ref ExtendedLimit info, uint size);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(IntPtr handle);

	internal SingingProcessJob(Process process)
	{
		if (GardenWaveNative.Supported && !process.HasExited)
		{
			handle = CreateJobObject(IntPtr.Zero, null);
			ExtendedLimit info = new ExtendedLimit
			{
				Basic = 
				{
					Flags = 8192u
				}
			};
			if (handle == IntPtr.Zero || !SetInformationJobObject(handle, 9, ref info, (uint)Marshal.SizeOf(typeof(ExtendedLimit))) || !AssignProcessToJobObject(handle, process.Handle))
			{
				int lastWin32Error = Marshal.GetLastWin32Error();
				Dispose();
				throw new IOException("Windows job assignment unavailable (" + lastWin32Error + "). Using explicit process-tree cancellation.");
			}
		}
	}

	public void Dispose()
	{
		if (handle != IntPtr.Zero)
		{
			CloseHandle(handle);
			handle = IntPtr.Zero;
		}
	}
}
public interface ISingingPreparation : IDisposable
{
	string Message { get; }

	string Log { get; }

	string Stage { get; }

	string Error { get; }

	int Percent { get; }

	int ElapsedSeconds { get; }

	bool Finished { get; }

	bool Succeeded { get; }

	void Start(string cache, string source, string folder, string device, string profile);
}
public sealed class StemPreparation : ISingingPreparation, IDisposable
{
	private readonly object sync = new object();

	private readonly Stopwatch clock = new Stopwatch();

	private readonly StringBuilder log = new StringBuilder();

	private Thread coordinator;

	private volatile bool cancelled;

	private volatile bool finished;

	private bool succeeded;

	private string message = "Starting local AI…";

	private string error = "";

	private string stage = "starting";

	private string statusPath = "";

	private string cancelPath = "";

	private int percent = -1;

	private int lastStatusRead;

	public string Message
	{
		get
		{
			RefreshState();
			lock (sync)
			{
				return message;
			}
		}
	}

	public string Stage
	{
		get
		{
			RefreshState();
			lock (sync)
			{
				return stage;
			}
		}
	}

	public string Error
	{
		get
		{
			lock (sync)
			{
				return error;
			}
		}
	}

	public string Log
	{
		get
		{
			lock (sync)
			{
				return log.ToString();
			}
		}
	}

	public int Percent
	{
		get
		{
			RefreshState();
			lock (sync)
			{
				return percent;
			}
		}
	}

	public int ElapsedSeconds => (int)clock.Elapsed.TotalSeconds;

	public bool Finished => finished;

	public bool Succeeded
	{
		get
		{
			if (finished)
			{
				return succeeded;
			}
			return false;
		}
	}

	private void Append(string value)
	{
		lock (sync)
		{
			log.AppendLine(value);
			if (log.Length > 64000)
			{
				log.Remove(0, log.Length - 56000);
			}
		}
	}

	private void Update(string value, string phase)
	{
		lock (sync)
		{
			message = value;
			stage = phase;
			percent = -1;
		}
	}

	private void RefreshState()
	{
		if (finished || statusPath.Length == 0)
		{
			return;
		}
		int tickCount = Environment.TickCount;
		if (tickCount - lastStatusRead >= 0 && tickCount - lastStatusRead < 200)
		{
			return;
		}
		lastStatusRead = tickCount;
		SingingJobState singingJobState = SingingPaths.ReadState(statusPath);
		if (singingJobState == null)
		{
			return;
		}
		lock (sync)
		{
			if (singingJobState.Message.Length > 0)
			{
				message = singingJobState.Message;
			}
			stage = singingJobState.Stage;
			percent = singingJobState.Percent;
		}
	}

	public void Start(string cache, string source, string folder, string device)
	{
		Start(cache, source, folder, device, "studio");
	}

	public void Start(string cache, string source, string folder, string device, string profile)
	{
		if (!SingingEngineFiles.Installed)
		{
			throw new InvalidOperationException("Set up or repair the AI engine first.");
		}
		string script = SingingEngineFiles.Extract(cache, "shadow_singing_worker.py");
		string work = Path.Combine(SingingEngineFiles.Shared, "jobs", Guid.NewGuid().ToString("N"));
		StartWithInterpreter(SingingEngineFiles.Python, script, work, source, folder, device, profile);
	}

	public void StartWithInterpreter(string python, string script, string work, string source, string folder, string device, string profile)
	{
		if (coordinator != null || cancelled)
		{
			throw new InvalidOperationException("This preparation job has already been used.");
		}
		if (profile != "studio" && profile != "fast")
		{
			throw new ArgumentException("Unknown instrumental quality.");
		}
		if (device != "auto" && device != "cpu" && device != "cuda")
		{
			throw new ArgumentException("Unknown processing device.");
		}
		source = Path.GetFullPath(source);
		work = Path.GetFullPath(work);
		if (Directory.Exists(work) && Directory.GetFileSystemEntries(work).Length > 0)
		{
			throw new IOException("The AI job folder is already in use. Start a new preparation job.");
		}
		Directory.CreateDirectory(work);
		cancelPath = Path.Combine(work, "cancel");
		statusPath = Path.Combine(work, "status.json");
		clock.Start();
		coordinator = new Thread((ThreadStart)delegate
		{
			Run(python, script, work, source, folder, device, profile);
		})
		{
			IsBackground = true,
			Name = "Shadow Garden AI preparation"
		};
		coordinator.Start();
	}

	private void ReadStream(StreamReader reader)
	{
		try
		{
			string value;
			while ((value = reader.ReadLine()) != null)
			{
				Append(value);
			}
		}
		catch (IOException)
		{
		}
		catch (ObjectDisposedException)
		{
		}
	}

	private void Run(string python, string script, string work, string source, string folder, string device, string profile)
	{
		Process process = null;
		SingingProcessJob singingProcessJob = null;
		string text = "";
		Thread thread = null;
		Thread thread2 = null;
		try
		{
			FileInfo fileInfo = new FileInfo(source);
			long length = fileInfo.Length;
			long ticks = fileInfo.LastWriteTimeUtc.Ticks;
			string text2 = Path.GetExtension(source);
			if (text2.Length > 16)
			{
				text2 = ".audio";
			}
			text = Path.Combine(work, "source" + text2);
			Update("Copying a safe local song snapshot…", "copying");
			using (FileStream fileStream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
			{
				using FileStream fileStream2 = new FileStream(text, FileMode.CreateNew, FileAccess.Write, FileShare.None);
				byte[] array = new byte[262144];
				int count;
				while ((count = fileStream.Read(array, 0, array.Length)) > 0)
				{
					if (cancelled)
					{
						throw new OperationCanceledException();
					}
					fileStream2.Write(array, 0, count);
				}
				fileStream2.Flush(flushToDisk: true);
			}
			if (cancelled)
			{
				throw new OperationCanceledException();
			}
			fileInfo.Refresh();
			if (!fileInfo.Exists || fileInfo.Length != length || fileInfo.LastWriteTimeUtc.Ticks != ticks)
			{
				throw new IOException("The original song changed while copying. Prepare it again.");
			}
			string text3 = Path.Combine(work, "job.json");
			SingingTools.WriteAtomic(text3, new JavaScriptSerializer().Serialize(new
			{
				Source = text,
				Folder = folder,
				CancelFile = cancelPath,
				StatusFile = statusPath,
				Device = device,
				Profile = profile,
				OriginalSource = source,
				OriginalLength = length,
				OriginalModifiedUtcTicks = ticks
			}));
			string text4 = SingingEngineFiles.RealPython(python);
			ProcessStartInfo processStartInfo = new ProcessStartInfo();
			processStartInfo.FileName = text4;
			processStartInfo.WorkingDirectory = work;
			processStartInfo.Arguments = "-I -X utf8 -u " + SingingTools.QuoteArgument(script) + " --job " + SingingTools.QuoteArgument(text3);
			processStartInfo.UseShellExecute = false;
			processStartInfo.CreateNoWindow = true;
			processStartInfo.RedirectStandardOutput = true;
			processStartInfo.RedirectStandardError = true;
			processStartInfo.StandardOutputEncoding = Encoding.UTF8;
			processStartInfo.StandardErrorEncoding = Encoding.UTF8;
			ProcessStartInfo processStartInfo2 = processStartInfo;
			string[] array2 = new string[4] { "PYTHONHOME", "PYTHONPATH", "PYTHONEXECUTABLE", "__PYVENV_LAUNCHER__" };
			foreach (string key in array2)
			{
				processStartInfo2.EnvironmentVariables.Remove(key);
			}
			if (text4 != python)
			{
				processStartInfo2.EnvironmentVariables["__PYVENV_LAUNCHER__"] = python;
			}
			processStartInfo2.EnvironmentVariables["TORCH_HOME"] = Path.Combine(SingingEngineFiles.Root, "models");
			Append("[launch] Python: " + text4 + " · working folder: " + work);
			Update("Starting the 64-bit AI worker…", "starting");
			Process process2 = new Process();
			process2.StartInfo = processStartInfo2;
			process = process2;
			process.Start();
			StreamReader standardOutput = process.StandardOutput;
			StreamReader standardError = process.StandardError;
			Thread thread3 = new Thread((ThreadStart)delegate
			{
				ReadStream(standardOutput);
			});
			thread3.IsBackground = true;
			thread = thread3;
			Thread thread4 = new Thread((ThreadStart)delegate
			{
				ReadStream(standardError);
			});
			thread4.IsBackground = true;
			thread2 = thread4;
			thread.Start();
			thread2.Start();
			try
			{
				singingProcessJob = new SingingProcessJob(process);
			}
			catch (Exception ex)
			{
				Append("[warning] " + ex.Message);
			}
			while (!process.WaitForExit(150))
			{
				RefreshState();
				if (!cancelled)
				{
					continue;
				}
				File.WriteAllText(cancelPath, "cancel");
				if (!process.WaitForExit(2500))
				{
					if (singingProcessJob != null)
					{
						singingProcessJob.Dispose();
						singingProcessJob = null;
					}
					if (!process.HasExited)
					{
						KillTree(process);
					}
				}
				break;
			}
			if (!process.HasExited)
			{
				process.WaitForExit(3000);
			}
			thread?.Join(2000);
			thread2?.Join(2000);
			if (cancelled)
			{
				throw new OperationCanceledException();
			}
			SingingJobState singingJobState = SingingPaths.ReadState(statusPath);
			if (process.ExitCode != 0 || singingJobState == null || !singingJobState.Completed || !singingJobState.Success)
			{
				throw new IOException(SingingPaths.Failure(process.ExitCode, (singingJobState == null) ? "" : singingJobState.Error, Log));
			}
			fileInfo.Refresh();
			if (fileInfo.Length != length || fileInfo.LastWriteTimeUtc.Ticks != ticks)
			{
				throw new IOException("The original song changed while preparing. Prepare it again.");
			}
			lock (sync)
			{
				succeeded = true;
				message = singingJobState.Message;
				stage = "ready";
				percent = 100;
			}
		}
		catch (OperationCanceledException)
		{
			lock (sync)
			{
				error = "Preparation cancelled. Completed instrumentals are preserved.";
				message = error;
				stage = "cancelled";
				percent = -1;
			}
		}
		catch (Exception ex3)
		{
			Append(ex3.ToString());
			lock (sync)
			{
				error = ex3.Message;
				message = error;
				stage = "failed";
				percent = -1;
			}
		}
		finally
		{
			singingProcessJob?.Dispose();
			if (process != null)
			{
				try
				{
					if (!process.HasExited)
					{
						KillTree(process);
					}
				}
				catch (Exception)
				{
				}
				process.Dispose();
			}
			if (text.Length > 0)
			{
				try
				{
					File.Delete(text);
				}
				catch (Exception)
				{
				}
			}
			clock.Stop();
			finished = true;
		}
	}

	private static void KillTree(Process process)
	{
		if (GardenWaveNative.Supported)
		{
			ProcessStartInfo processStartInfo = new ProcessStartInfo();
			processStartInfo.FileName = "taskkill.exe";
			processStartInfo.Arguments = "/PID " + process.Id + " /T /F";
			processStartInfo.UseShellExecute = false;
			processStartInfo.CreateNoWindow = true;
			processStartInfo.RedirectStandardOutput = true;
			processStartInfo.RedirectStandardError = true;
			using Process process2 = Process.Start(processStartInfo);
			if (process2 != null && !process2.WaitForExit(3000))
			{
				process2.Kill();
			}
		}
		if (!process.HasExited)
		{
			process.Kill();
		}
	}

	public void Dispose()
	{
		cancelled = true;
		if (cancelPath.Length > 0)
		{
			try
			{
				File.WriteAllText(cancelPath, "cancel");
			}
			catch (Exception)
			{
			}
		}
		if (coordinator != null && coordinator != Thread.CurrentThread && coordinator.IsAlive)
		{
			coordinator.Join(500);
		}
	}
}
public sealed class SingingOptions
{
	public string Microphone = "Windows default microphone";

	public string Output = "Windows default playback";

	public string Device = "auto";

	public string Profile = "studio";

	public int Gain = 100;

	public int Backing = 100;

	public int Guide;

	public int Offset;

	public bool Gate = true;
}
public sealed class GardenStudioButton : Button
{
	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		if (!base.Enabled)
		{
			using (SolidBrush brush = new SolidBrush(BackColor))
			{
				e.Graphics.FillRectangle(brush, base.ClientRectangle);
			}
			ControlPaint.DrawBorder(e.Graphics, base.ClientRectangle, base.FlatAppearance.BorderColor, ButtonBorderStyle.Solid);
			TextRenderer.DrawText(e.Graphics, Text, Font, base.ClientRectangle, Color.FromArgb(139, 129, 157), TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		}
	}
}
public sealed class GardenStudioChoice : ComboBox
{
	public GardenStudioChoice()
	{
		base.DrawMode = DrawMode.OwnerDrawFixed;
		base.FlatStyle = FlatStyle.Flat;
		base.ItemHeight = 22;
	}

	protected override void OnDrawItem(DrawItemEventArgs e)
	{
		Color color = (((e.State & DrawItemState.Selected) != DrawItemState.None && base.Enabled) ? Color.FromArgb(61, 43, 83) : BackColor);
		using (SolidBrush brush = new SolidBrush(color))
		{
			e.Graphics.FillRectangle(brush, e.Bounds);
		}
		string text = ((e.Index >= 0 && e.Index < base.Items.Count) ? GetItemText(base.Items[e.Index]) : Text);
		Rectangle bounds = e.Bounds;
		bounds.X += 4;
		bounds.Width = Math.Max(1, bounds.Width - 8);
		TextRenderer.DrawText(e.Graphics, text, Font, bounds, base.Enabled ? ForeColor : Color.FromArgb(139, 129, 157), TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		if ((e.State & DrawItemState.Focus) != DrawItemState.None)
		{
			e.DrawFocusRectangle();
		}
		base.OnDrawItem(e);
	}
}
public sealed class GardenAudioSlider : Control
{
	private sealed class SliderAccess : ControlAccessibleObject
	{
		private readonly GardenAudioSlider slider;

		public override string Value
		{
			get
			{
				return slider.Value.ToString(CultureInfo.InvariantCulture);
			}
			set
			{
				if (int.TryParse(value, out var result))
				{
					slider.Value = result;
					slider.CommitValue();
				}
			}
		}

		public SliderAccess(GardenAudioSlider owner)
			: base(owner)
		{
			slider = owner;
		}
	}

	private int minimum;

	private int maximum = 100;

	private int value;

	private bool dragging;

	public Color Accent = Color.FromArgb(182, 135, 250);

	public Color Rail = Color.FromArgb(47, 38, 59);

	public bool IsDragging => dragging;

	public int Minimum
	{
		get
		{
			return minimum;
		}
		set
		{
			if (value > maximum)
			{
				throw new ArgumentOutOfRangeException("Minimum");
			}
			minimum = value;
			Value = this.value;
			Invalidate();
		}
	}

	public int Maximum
	{
		get
		{
			return maximum;
		}
		set
		{
			if (value < minimum)
			{
				throw new ArgumentOutOfRangeException("Maximum");
			}
			maximum = value;
			Value = this.value;
			Invalidate();
		}
	}

	public int Value
	{
		get
		{
			return value;
		}
		set
		{
			int num = Math.Max(minimum, Math.Min(maximum, value));
			if (this.value != num)
			{
				this.value = num;
				Invalidate();
				if (this.ValueChanged != null)
				{
					this.ValueChanged(this, EventArgs.Empty);
				}
				AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
			}
		}
	}

	public event EventHandler ValueChanged;

	public event EventHandler ValueCommitted;

	private void CommitValue()
	{
		if (this.ValueCommitted != null)
		{
			this.ValueCommitted(this, EventArgs.Empty);
		}
	}

	public GardenAudioSlider()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		base.Height = 34;
		base.TabStop = true;
		base.AccessibleRole = AccessibleRole.Slider;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		float num = 11f;
		float num2 = Math.Max(num, base.Width - 11);
		float num3 = (float)base.Height / 2f;
		float num4 = ((maximum > minimum) ? ((float)(value - minimum) / (float)(maximum - minimum)) : 0f);
		float num5 = num + (num2 - num) * num4;
		Color color = (base.Enabled ? Accent : Color.FromArgb(74, 62, 88));
		using (Pen pen = new Pen(Rail, 4f))
		{
			using Pen pen2 = new Pen(color, 4f);
			LineCap lineCap = (pen2.EndCap = LineCap.Round);
			LineCap lineCap3 = (pen2.StartCap = lineCap);
			LineCap startCap = (pen.EndCap = lineCap3);
			pen.StartCap = startCap;
			graphics.DrawLine(pen, num, num3, num2, num3);
			if (num5 > num)
			{
				graphics.DrawLine(pen2, num, num3, num5, num3);
			}
		}
		using (SolidBrush brush = new SolidBrush(color))
		{
			graphics.FillEllipse(brush, num5 - 6f, num3 - 6f, 12f, 12f);
		}
		if (Focused)
		{
			using (Pen pen3 = new Pen(color, 1f))
			{
				graphics.DrawEllipse(pen3, num5 - 9f, num3 - 9f, 18f, 18f);
			}
		}
	}

	private void SetFromMouse(int x)
	{
		double num = Math.Max(0.0, Math.Min(1.0, (double)(x - 11) / (double)Math.Max(1, base.Width - 22)));
		Value = minimum + (int)Math.Round((double)(maximum - minimum) * num);
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		base.OnMouseDown(e);
		if (e.Button == MouseButtons.Left && base.Enabled)
		{
			Focus();
			dragging = true;
			base.Capture = true;
			SetFromMouse(e.X);
		}
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		if (dragging)
		{
			SetFromMouse(e.X);
		}
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		base.OnMouseUp(e);
		if (dragging && e.Button == MouseButtons.Left)
		{
			SetFromMouse(e.X);
			dragging = false;
			base.Capture = false;
			CommitValue();
		}
	}

	protected override void OnMouseCaptureChanged(EventArgs e)
	{
		base.OnMouseCaptureChanged(e);
		if (!base.Capture)
		{
			dragging = false;
		}
	}

	protected override void OnGotFocus(EventArgs e)
	{
		base.OnGotFocus(e);
		Invalidate();
	}

	protected override void OnLostFocus(EventArgs e)
	{
		base.OnLostFocus(e);
		Invalidate();
	}

	protected override bool IsInputKey(Keys key)
	{
		Keys keys = key & Keys.KeyCode;
		if (keys != Keys.Left && keys != Keys.Right && keys != Keys.Up && keys != Keys.Down && keys != Keys.Home && keys != Keys.End && keys != Keys.Prior && keys != Keys.Next)
		{
			return base.IsInputKey(key);
		}
		return true;
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down)
		{
			Value -= ((!e.Shift) ? 1 : 10);
		}
		else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up)
		{
			Value += ((!e.Shift) ? 1 : 10);
		}
		else if (e.KeyCode == Keys.Prior)
		{
			Value += 10;
		}
		else if (e.KeyCode == Keys.Next)
		{
			Value -= 10;
		}
		else if (e.KeyCode == Keys.Home)
		{
			Value = minimum;
		}
		else
		{
			if (e.KeyCode != Keys.End)
			{
				return;
			}
			Value = maximum;
		}
		CommitValue();
		e.Handled = true;
		e.SuppressKeyPress = true;
	}

	protected override AccessibleObject CreateAccessibilityInstance()
	{
		return new SliderAccess(this);
	}
}
public sealed class SingingVoiceDisplay : Control
{
	public VoiceReading Reading = new VoiceReading();

	public bool Live;

	public bool Recording;

	private readonly LivePitchHistory pitchHistory = new LivePitchHistory();

	private readonly Stopwatch historyClock = Stopwatch.StartNew();

	public string RecordingClock = "";

	public Color Accent = Color.FromArgb(182, 135, 250);

	public Color Muted = Color.FromArgb(169, 156, 190);

	private readonly Font big = new Font("Segoe UI", 40f, FontStyle.Bold);

	private readonly Font small = new Font("Segoe UI", 10f);

	public void SamplePitch()
	{
		if (!Live)
		{
			pitchHistory.Clear();
		}
		else
		{
			pitchHistory.Add(historyClock.ElapsedMilliseconds, Reading);
		}
	}

	public SingingVoiceDisplay()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		base.AccessibleName = "Live microphone level and detected note";
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		Graphics graphics = e.Graphics;
		graphics.Clear(BackColor);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		int num = base.ClientSize.Width;
		int num2 = base.ClientSize.Height;
		Color foreColor = (Live ? Accent : Muted);
		TextRenderer.DrawText(graphics, (!Live) ? "MICROPHONE OFF" : (Recording ? ("REC  " + RecordingClock + "  ·  VOICE ONLY") : "MIC LIVE  ·  READY TO RECORD"), small, new Rectangle(18, 14, Math.Max(1, num - 36), 24), foreColor, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
		TextRenderer.DrawText(graphics, Live ? Reading.Note : "—", big, new Rectangle(12, 40, 165, 75), Live ? ForeColor : Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		string text = ((Live && Reading.Frequency > 0.0) ? (Reading.Frequency.ToString("0.0", CultureInfo.InvariantCulture) + " Hz  ·  " + ((Reading.Cents > 0) ? "+" : "") + Reading.Cents + ((Math.Abs(Reading.Cents) == 1) ? " cent" : " cents") + " from nearest note") : (Live ? "Sing a sustained note to detect its pitch" : "Start singing to hear and measure your mic"));
		TextRenderer.DrawText(graphics, text, small, new Rectangle(180, 65, Math.Max(1, num - 195), 46), Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
		if (num2 >= 210)
		{
			Rectangle rectangle = new Rectangle(20, 110, Math.Max(1, num - 40), 30);
			using (Pen pen = new Pen(Color.FromArgb(60, 50, 75)))
			{
				graphics.DrawLine(pen, rectangle.Left, rectangle.Top + 15, rectangle.Right, rectangle.Top + 15);
			}
			long elapsedMilliseconds = historyClock.ElapsedMilliseconds;
			PitchTracePoint[] array = pitchHistory.Snapshot(elapsedMilliseconds);
			using (Pen pen2 = new Pen(Accent, 2f))
			{
				for (int i = 1; i < array.Length; i++)
				{
					if (LivePitchHistory.CanConnect(array[i - 1], array[i]))
					{
						graphics.DrawLine(pen2, (float)rectangle.Left + LivePitchHistory.Position(array[i - 1].Milliseconds, elapsedMilliseconds) * (float)rectangle.Width, (float)(rectangle.Top + 15) - array[i - 1].Cents * 0.26f, (float)rectangle.Left + LivePitchHistory.Position(array[i].Milliseconds, elapsedMilliseconds) * (float)rectangle.Width, (float)(rectangle.Top + 15) - array[i].Cents * 0.26f);
					}
				}
			}
			TextRenderer.DrawText(graphics, "PITCH STEADINESS · last 12 seconds · centre = nearest note", small, new Rectangle(20, 140, Math.Max(1, num - 40), 22), Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
		}
		int num3 = 20;
		int num4 = Math.Max(num3 + 1, num - 20);
		int num5 = Math.Max(120, num2 - 46);
		int num6 = num4 - num3;
		using (SolidBrush brush = new SolidBrush(Color.FromArgb(40, 34, 51)))
		{
			graphics.FillRectangle(brush, num3, num5, num6, 9);
		}
		float num7 = (Live ? Math.Max(0f, Math.Min(1f, (float)(SingingTools.Decibels(Reading.Peak) + 60.0) / 60f)) : 0f);
		using (SolidBrush brush2 = new SolidBrush((Reading.Clipping && Live) ? Color.FromArgb(243, 190, 105) : Accent))
		{
			graphics.FillRectangle(brush2, num3, num5, (float)num6 * num7, 9f);
		}
		string text2 = ((!Live) ? "Your microphone opens only after Start singing" : (Reading.Clipping ? "CLIPPING · lower mic input level or output gain" : ("Input peak " + SingingTools.Decibels(Reading.Peak).ToString("0.0", CultureInfo.InvariantCulture) + " dBFS  ·  " + ((Reading.Frequency > 0.0) ? (Math.Round(Reading.Confidence * 100.0) + "% pitch confidence") : "waiting for voice"))));
		TextRenderer.DrawText(graphics, text2, small, new Rectangle(num3, num5 + 16, num6, 24), Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			big.Dispose();
			small.Dispose();
		}
		base.Dispose(disposing);
	}
}
public sealed class SingingProgressDisplay : Control
{
	public int Percent = -1;

	public int Pulse;

	public bool Busy;

	public string Caption = "Ready when you are";

	public Color Accent = Color.FromArgb(182, 135, 250);

	public SingingProgressDisplay()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		base.Height = 56;
		base.AccessibleName = "Instrumental preparation progress";
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		int num = Math.Max(1, base.Width - 8);
		TextRenderer.DrawText(e.Graphics, Caption, Font, new Rectangle(4, 1, num, 29), ForeColor, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		Rectangle rect = new Rectangle(4, 38, num, 6);
		using (SolidBrush brush = new SolidBrush(Color.FromArgb(47, 38, 59)))
		{
			e.Graphics.FillRectangle(brush, rect);
		}
		if (Percent >= 0)
		{
			using (SolidBrush brush2 = new SolidBrush(Accent))
			{
				e.Graphics.FillRectangle(brush2, 4f, 38f, (float)(num * Math.Max(0, Math.Min(100, Percent))) / 100f, 6f);
				return;
			}
		}
		if (Busy)
		{
			using (SolidBrush brush3 = new SolidBrush(Accent))
			{
				e.Graphics.FillRectangle(brush3, 4 + Pulse % 100 * Math.Max(1, num - num / 4) / 100, 38, Math.Max(1, num / 4), 6);
			}
		}
	}
}
public sealed class SingingJobState
{
	public string Stage = "waiting";

	public string Message = "";

	public string Error = "";

	public string UpdatedUtc = "";

	public int Percent = -1;

	public bool Completed;

	public bool Success;
}
public static class SingingPaths
{
	public static string SharedRoot(string userProfile)
	{
		if (string.IsNullOrWhiteSpace(userProfile) || !Path.IsPathRooted(userProfile))
		{
			throw new IOException("Windows did not provide a usable user folder.");
		}
		return Path.Combine(userProfile, "ShadowGardenKaraoke");
	}

	public static SingingJobState ReadState(string path)
	{
		try
		{
			if (!File.Exists(path) || new FileInfo(path).Length > 32768)
			{
				return null;
			}
			SingingJobState singingJobState = new JavaScriptSerializer().Deserialize<SingingJobState>(File.ReadAllText(path));
			if (singingJobState == null)
			{
				return null;
			}
			singingJobState.Stage = singingJobState.Stage ?? "waiting";
			singingJobState.Message = singingJobState.Message ?? "";
			singingJobState.Error = singingJobState.Error ?? "";
			singingJobState.UpdatedUtc = singingJobState.UpdatedUtc ?? "";
			singingJobState.Percent = Math.Max(-1, Math.Min(100, singingJobState.Percent));
			return singingJobState;
		}
		catch (Exception)
		{
			return null;
		}
	}

	public static string Failure(int exitCode, string reported, string log)
	{
		if (!string.IsNullOrWhiteSpace(reported) && reported != "Preparing…" && reported != "Preparing...")
		{
			return reported;
		}
		string text = LastUsefulLine(log);
		if (text.Length > 0)
		{
			return "AI preparation failed: " + text;
		}
		uint num = (uint)exitCode;
		string text2 = num switch
		{
			3221225794u => "A Windows AI library could not initialise. Try Repair / CPU.", 
			3221225595u => "Windows rejected the AI runtime architecture. Repair the 64-bit AI engine.", 
			3221225781u => "A required Windows DLL is missing. Repair the AI engine and its Visual C++ runtime.", 
			_ => (exitCode == 0) ? "The AI process ended without publishing an instrumental. Run Repair / CPU." : "The AI process stopped before reporting a result. Try Repair / CPU.", 
		};
		return text2 + " (exit " + exitCode + ", 0x" + num.ToString("X8") + ")";
	}

	private static string LastUsefulLine(string log)
	{
		string[] array = (log ?? "").Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
		for (int num = array.Length - 1; num >= 0; num--)
		{
			string text = array[num].Trim();
			if (!text.StartsWith("[launch]", StringComparison.Ordinal) && !text.StartsWith("[warning]", StringComparison.Ordinal) && !text.StartsWith("{", StringComparison.Ordinal))
			{
				if (text.Length <= 520)
				{
					return text;
				}
				return text.Substring(text.Length - 520);
			}
		}
		return "";
	}
}
public static class HostApiDelegates
{
	public static T Get<T>(IntPtr pointer) where T : class
	{
		if (pointer == IntPtr.Zero)
		{
			throw new ArgumentException("MusicBee did not provide this callback.", "pointer");
		}
		return Bind<T>(Marshal.GetDelegateForFunctionPointer(pointer, typeof(T)));
	}

	public static T Bind<T>(Delegate callback) where T : class
	{
		if ((object)callback == null)
		{
			throw new ArgumentNullException("callback");
		}
		Type typeFromHandle = typeof(T);
		if (!typeof(MulticastDelegate).IsAssignableFrom(typeFromHandle))
		{
			throw new ArgumentException("The callback signature must be a delegate type.");
		}
		if (callback is T result)
		{
			return result;
		}
		return (T)(object)Delegate.CreateDelegate(typeFromHandle, callback, "Invoke", ignoreCase: false, throwOnBindFailure: true);
	}
}
public sealed class PitchTracePoint
{
	public readonly long Milliseconds;

	public readonly float Cents;

	public PitchTracePoint(long milliseconds, float cents)
	{
		Milliseconds = milliseconds;
		Cents = cents;
	}
}
public sealed class LivePitchHistory
{
	public const int WindowMilliseconds = 12000;

	private readonly Queue<PitchTracePoint> samples = new Queue<PitchTracePoint>();

	private long last = -1L;

	public void Clear()
	{
		samples.Clear();
		last = -1L;
	}

	public void Add(long milliseconds, VoiceReading reading)
	{
		milliseconds = Math.Max(0L, milliseconds);
		if (last > milliseconds)
		{
			Clear();
		}
		float cents = ((reading != null && reading.Frequency > 0.0 && !double.IsNaN(reading.Frequency) && !double.IsInfinity(reading.Frequency) && reading.Confidence >= 0.7) ? ((float)Math.Max(-50, Math.Min(50, reading.Cents))) : float.NaN);
		if (last != milliseconds)
		{
			samples.Enqueue(new PitchTracePoint(milliseconds, cents));
			last = milliseconds;
			Trim(milliseconds);
			while (samples.Count > 512)
			{
				samples.Dequeue();
			}
		}
	}

	private void Trim(long milliseconds)
	{
		while (samples.Count > 0 && samples.Peek().Milliseconds < milliseconds - 12000)
		{
			samples.Dequeue();
		}
	}

	public PitchTracePoint[] Snapshot(long milliseconds)
	{
		Trim(milliseconds);
		return samples.ToArray();
	}

	public static float Position(long sample, long now)
	{
		return Math.Max(0f, Math.Min(1f, 1f - (float)(now - sample) / 12000f));
	}

	public static bool CanConnect(PitchTracePoint first, PitchTracePoint second)
	{
		if (!float.IsNaN(first.Cents) && !float.IsNaN(second.Cents))
		{
			return second.Milliseconds - first.Milliseconds <= 500;
		}
		return false;
	}
}
public sealed class LiveTakeStatus
{
	private long started = -1L;

	private long clippingUntil = -1L;

	public bool Recording { get; private set; }

	public long ElapsedMilliseconds { get; private set; }

	public bool Clipping { get; private set; }

	public void Update(bool recording, bool clipping, long now)
	{
		now = Math.Max(0L, now);
		if (recording && (!Recording || now < started))
		{
			started = now;
			clippingUntil = -1L;
		}
		if (recording || Recording)
		{
			ElapsedMilliseconds = Math.Max(0L, now - started);
		}
		if (clipping && recording)
		{
			clippingUntil = now + 1500;
		}
		Recording = recording;
		Clipping = recording && clippingUntil >= now;
	}

	public static string Clock(long milliseconds)
	{
		long num = Math.Max(0L, milliseconds) / 1000;
		if (num < 3600)
		{
			return (num / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (num % 60).ToString("00", CultureInfo.InvariantCulture);
		}
		return (num / 3600).ToString(CultureInfo.InvariantCulture) + ":" + (num / 60 % 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (num % 60).ToString("00", CultureInfo.InvariantCulture);
	}
}
public sealed class SavedVoiceTake
{
	public string Path;

	public string Name;

	public string Problem;

	public DateTime Modified;

	public long Bytes;

	public int DurationMilliseconds;

	public int SampleRate;

	public int Channels;

	public bool Playable => string.IsNullOrEmpty(Problem);
}
public static class SavedTakeLibrary
{
	public static SavedVoiceTake[] Read(string folder, string activePath)
	{
		if (!Directory.Exists(folder))
		{
			return new SavedVoiceTake[0];
		}
		List<SavedVoiceTake> list = new List<SavedVoiceTake>();
		foreach (FileInfo item in (from f in new DirectoryInfo(folder).GetFiles("*.wav")
			orderby f.LastWriteTimeUtc descending
			select f).Take(500))
		{
			SavedVoiceTake savedVoiceTake = new SavedVoiceTake();
			savedVoiceTake.Path = item.FullName;
			savedVoiceTake.Name = item.Name;
			savedVoiceTake.Modified = item.LastWriteTime;
			savedVoiceTake.Bytes = item.Length;
			SavedVoiceTake savedVoiceTake2 = savedVoiceTake;
			if (string.Equals(item.FullName, activePath, StringComparison.OrdinalIgnoreCase))
			{
				savedVoiceTake2.Problem = "Recording · finish this take first";
			}
			else
			{
				try
				{
					PcmWaveInfo pcmWaveInfo = PcmWaveInfo.Read(item.FullName);
					savedVoiceTake2.DurationMilliseconds = pcmWaveInfo.DurationMs;
					savedVoiceTake2.SampleRate = pcmWaveInfo.SampleRate;
					savedVoiceTake2.Channels = pcmWaveInfo.Channels;
					if (savedVoiceTake2.DurationMilliseconds <= 0)
					{
						savedVoiceTake2.Problem = "No audio recorded";
					}
				}
				catch (Exception ex)
				{
					savedVoiceTake2.Problem = "Cannot preview: " + ex.Message;
				}
			}
			list.Add(savedVoiceTake2);
		}
		return list.ToArray();
	}
}
public static class SignatureLayout
{
	public sealed class Run
	{
		public string Text;

		public RectangleF Bounds;

		public Plugin.LyricWord Word;

		public float WordOffset;

		public float WordWidth;
	}

	public sealed class TextBlock
	{
		public readonly List<Run> Runs = new List<Run>();

		public float Height;
	}

	public sealed class CueState
	{
		public int Current = -1;

		public int Next = -1;

		public int Focus = -1;

		public long Remaining;

		public bool Waiting;

		public bool Intro;

		public bool ConfirmedPause;

		public bool Finished;

		public string Section = "";
	}

	private sealed class Span
	{
		public string Text;

		public Plugin.LyricWord Word;
	}

	public static CueState Cue(Plugin.LyricsDocument doc, int active, long position)
	{
		CueState cueState = new CueState();
		if (doc == null || !doc.IsSynced || doc.Lines == null || doc.Lines.Count == 0)
		{
			return cueState;
		}
		active = Plugin.LyricTimeline.ActiveLine(doc, position);
		for (int num = active; num >= 0; num--)
		{
			if (Plugin.LyricTimeline.IsSectionHeading(doc.Lines[num].Text))
			{
				cueState.Section = doc.Lines[num].Text.Trim().Trim('[', ']');
				break;
			}
		}
		bool flag = false;
		for (int i = 0; i <= active; i++)
		{
			if (IsSeekable(doc, doc.Lines[i]) && position >= Plugin.LyricTimeline.VocalStart(doc.Lines[i]))
			{
				flag = true;
				break;
			}
		}
		bool flag2 = active >= 0 && IsSeekable(doc, doc.Lines[active]);
		bool flag3 = flag2 && position < Plugin.LyricTimeline.VocalStart(doc.Lines[active]);
		if (flag2 && Plugin.LyricTimeline.IsSinging(doc.Lines[active], position))
		{
			cueState.Current = active;
		}
		for (int j = (flag3 ? active : (active + 1)); j < doc.Lines.Count; j++)
		{
			if (IsSeekable(doc, doc.Lines[j]))
			{
				cueState.Next = j;
				break;
			}
		}
		cueState.Intro = !flag;
		cueState.Waiting = cueState.Current < 0;
		cueState.ConfirmedPause = cueState.Waiting && !cueState.Intro && active >= 0 && (!flag2 || (Plugin.LyricTimeline.HasConfirmedEnd(doc.Lines[active]) && position >= Plugin.LyricTimeline.VocalEnd(doc.Lines[active])));
		cueState.Finished = cueState.Next < 0 && cueState.Waiting;
		cueState.Remaining = ((cueState.Next >= 0) ? Math.Max(0L, Plugin.LyricTimeline.VocalStart(doc.Lines[cueState.Next]) - position) : 0);
		cueState.Focus = ((cueState.Waiting && cueState.Next >= 0) ? cueState.Next : ((cueState.Current >= 0) ? cueState.Current : active));
		return cueState;
	}

	public static float BodyWidth(float viewportWidth, float fontSize)
	{
		return Math.Max(8f, Math.Min(viewportWidth, Math.Max(760f, fontSize * 24f)));
	}

	public static float ReadingOffset(TextBlock block, long position, float viewportHeight)
	{
		if (block == null || block.Height <= viewportHeight * 0.85f)
		{
			return 0f;
		}
		Plugin.LyricWord lyricWord = null;
		foreach (Run run in block.Runs)
		{
			if (run.Word != null && !run.Word.Estimated && run.Word.StartMs <= position)
			{
				lyricWord = run.Word;
			}
		}
		if (lyricWord == null)
		{
			return 0f;
		}
		float num = 0f;
		float num2 = 0f;
		foreach (Run run2 in block.Runs)
		{
			if (run2.Word == lyricWord)
			{
				num = Plugin.LyricTimeline.Clamp01((float)(position - lyricWord.StartMs) / (float)Math.Max(1L, lyricWord.EndMs - lyricWord.StartMs)) * run2.WordWidth;
				num2 = run2.Bounds.Top;
				if (num < run2.WordOffset + run2.Bounds.Width)
				{
					break;
				}
			}
		}
		return Math.Max(0f, Math.Min(block.Height - viewportHeight + 24f, num2 - viewportHeight * 0.24f));
	}

	public static int CountdownSeconds(long remaining)
	{
		if (remaining > 0)
		{
			return (int)Math.Min(2147483647L, remaining / 1000 + ((remaining % 1000 > 0) ? 1 : 0));
		}
		return 0;
	}

	public static bool IsSeekable(Plugin.LyricsDocument doc, Plugin.LyricLine line)
	{
		if (doc != null && doc.IsSynced && line != null && line.StartMs >= 0 && !string.IsNullOrWhiteSpace(line.Text))
		{
			return !Plugin.LyricTimeline.IsSectionHeading(line.Text);
		}
		return false;
	}

	public static bool HasExactWords(Plugin.LyricLine line)
	{
		if (line == null || line.StartMs < 0 || line.EndMs <= line.StartMs || line.Words == null || line.Words.Count == 0)
		{
			return false;
		}
		int num = 0;
		string text = line.Text ?? "";
		long num2 = -1L;
		foreach (Plugin.LyricWord word in line.Words)
		{
			if (word == null || word.Estimated || word.StartMs < 0 || word.EndMs <= word.StartMs || word.StartMs < line.StartMs || word.EndMs > line.EndMs || word.StartMs < num2 || string.IsNullOrWhiteSpace(word.Text))
			{
				return false;
			}
			string text2 = word.Text.Trim();
			int num3 = text.IndexOf(text2, num, StringComparison.Ordinal);
			if (num3 < 0 || !string.IsNullOrWhiteSpace(text.Substring(num, num3 - num)))
			{
				return false;
			}
			num = num3 + text2.Length;
			num2 = word.EndMs;
		}
		return string.IsNullOrWhiteSpace(text.Substring(num));
	}

	private static List<Span> Spans(string text, Plugin.LyricLine line)
	{
		List<Span> list = new List<Span>();
		int num = 0;
		if (HasExactWords(line))
		{
			foreach (Plugin.LyricWord word in line.Words)
			{
				string text2 = word.Text.Trim();
				int num2 = text.IndexOf(text2, num, StringComparison.Ordinal);
				if (num2 > num)
				{
					list.Add(new Span
					{
						Text = text.Substring(num, num2 - num)
					});
				}
				list.Add(new Span
				{
					Text = text2,
					Word = word
				});
				num = num2 + text2.Length;
			}
		}
		if (num < text.Length)
		{
			list.Add(new Span
			{
				Text = text.Substring(num)
			});
		}
		return list;
	}

	public static TextBlock Wrap(string text, Plugin.LyricLine line, float width, float lineHeight, Func<string, float> measure)
	{
		text = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
		width = Math.Max(8f, width);
		lineHeight = Math.Max(1f, lineHeight);
		TextBlock textBlock = new TextBlock();
		float num = 0f;
		float num2 = 0f;
		Dictionary<Plugin.LyricWord, float> dictionary = new Dictionary<Plugin.LyricWord, float>();
		foreach (Span item in Spans(text, line))
		{
			foreach (Match item2 in Regex.Matches(item.Text, "\\n|[^\\S\\n]+|[^\\s]+"))
			{
				string value = item2.Value;
				if (value == "\n")
				{
					num = 0f;
					num2 += lineHeight;
					continue;
				}
				bool flag = string.IsNullOrWhiteSpace(value);
				float num3 = measure(value);
				if (flag)
				{
					if (num > 0f && num + num3 <= width)
					{
						num += num3;
					}
					continue;
				}
				if (num > 0f && num + num3 > width)
				{
					num = 0f;
					num2 += lineHeight;
				}
				List<string> list = new List<string>();
				if (num3 <= width)
				{
					list.Add(value);
				}
				else
				{
					string text2 = "";
					TextElementEnumerator textElementEnumerator = StringInfo.GetTextElementEnumerator(value);
					while (textElementEnumerator.MoveNext())
					{
						string text3 = (string)textElementEnumerator.Current;
						if (text2.Length > 0 && measure(text2 + text3) > width)
						{
							list.Add(text2);
							text2 = "";
						}
						text2 += text3;
					}
					if (text2.Length > 0)
					{
						list.Add(text2);
					}
				}
				foreach (string item3 in list)
				{
					float num4 = measure(item3);
					if (num > 0f && num + num4 > width)
					{
						num = 0f;
						num2 += lineHeight;
					}
					float value2 = 0f;
					if (item.Word != null)
					{
						dictionary.TryGetValue(item.Word, out value2);
					}
					textBlock.Runs.Add(new Run
					{
						Text = item3,
						Bounds = new RectangleF(num, num2, num4, lineHeight),
						Word = item.Word,
						WordOffset = value2
					});
					if (item.Word != null)
					{
						dictionary[item.Word] = value2 + num4;
					}
					num += num4;
				}
			}
		}
		foreach (Run run in textBlock.Runs)
		{
			if (run.Word != null)
			{
				run.WordWidth = dictionary[run.Word];
			}
		}
		textBlock.Height = num2 + lineHeight;
		return textBlock;
	}

	public static float SweepWidth(Run run, long position)
	{
		if (run == null || run.Word == null || run.Word.Estimated || run.Word.EndMs <= run.Word.StartMs)
		{
			return 0f;
		}
		float num = Plugin.LyricTimeline.Clamp01((float)(position - run.Word.StartMs) / (float)(run.Word.EndMs - run.Word.StartMs));
		return Math.Max(0f, Math.Min(run.Bounds.Width, num * run.WordWidth - run.WordOffset));
	}

	public static float FollowOffset(float lineTop, float lineHeight, float viewportHeight)
	{
		float num = Math.Max(12f, Math.Min(viewportHeight * 0.48f - lineHeight * 0.5f, viewportHeight - lineHeight - 20f));
		return lineTop - num;
	}

	public static Color InactiveInk(Color surface, Color ink, bool past, bool highContrast)
	{
		float num = (float)(int)surface.R * 0.2126f + (float)(int)surface.G * 0.7152f + (float)(int)surface.B * 0.0722f;
		Color color = ((past || num < 108f) ? ink : Color.Black);
		float num2 = ((!past) ? (highContrast ? 0.66f : ((num < 108f) ? 0.43f : 0.78f)) : (highContrast ? 0.73f : 0.55f));
		return Color.FromArgb((int)((float)(int)surface.R + (float)(color.R - surface.R) * num2), (int)((float)(int)surface.G + (float)(color.G - surface.G) * num2), (int)((float)(int)surface.B + (float)(color.B - surface.B) * num2));
	}

	public static float BrowseOffset(float value, float totalHeight, float viewportHeight, float lastFollow)
	{
		float val = 0f - Math.Max(12f, viewportHeight * 0.48f);
		float val2 = Math.Max(lastFollow, Math.Max(0f, totalHeight - viewportHeight + 24f));
		return Math.Max(val, Math.Min(val2, value));
	}

	public static float Ease(float value, float target, double seconds, bool reducedMotion)
	{
		if (reducedMotion || float.IsNaN(value) || Math.Abs(target - value) < 0.35f)
		{
			return target;
		}
		return value + (target - value) * (float)(1.0 - Math.Exp((0.0 - Math.Max(0.0, Math.Min(0.12, seconds))) * 12.0));
	}

	public static int FirstVisible(float[] tops, float[] heights, float offset)
	{
		int num = 0;
		int num2 = tops.Length - 1;
		int result = tops.Length;
		while (num <= num2)
		{
			int num3 = num + (num2 - num) / 2;
			if (tops[num3] + heights[num3] >= offset)
			{
				result = num3;
				num2 = num3 - 1;
			}
			else
			{
				num = num3 + 1;
			}
		}
		return result;
	}
}
public enum SignatureCardStyle
{
	Midnight,
	Paper,
	CoverWash
}
public enum SignatureCardFormat
{
	Square,
	Portrait,
	Landscape
}
public static class SignatureCards
{
	public const int MaximumLines = 4;

	public const int MaximumCharacters = 1000;

	public static string Validate(IEnumerable<string> lines)
	{
		if (lines == null)
		{
			return "Choose at least one lyric line.";
		}
		string[] array = lines.ToArray();
		if (array.Length == 0)
		{
			return "Choose at least one lyric line.";
		}
		if (array.Length > 4)
		{
			return "Choose up to four lyric lines.";
		}
		if (array.Any(string.IsNullOrWhiteSpace))
		{
			return "Choose a line that contains lyrics.";
		}
		if (((IEnumerable<string>)array).Sum((Func<string, long>)((string line) => line.Length)) > 1000)
		{
			return "Choose a shorter selection (up to 1,000 characters).";
		}
		return "";
	}

	public static Bitmap Render(IEnumerable<string> lines, string title, string artist, Image artwork, Color surface, bool portrait)
	{
		return Render(lines, title, artist, artwork, surface, SignatureCardStyle.Midnight, portrait ? SignatureCardFormat.Portrait : SignatureCardFormat.Square);
	}

	public static Size Dimensions(SignatureCardFormat format)
	{
		return format switch
		{
			SignatureCardFormat.Square => new Size(1080, 1080), 
			SignatureCardFormat.Portrait => new Size(1080, 1350), 
			SignatureCardFormat.Landscape => new Size(1600, 900), 
			_ => throw new ArgumentOutOfRangeException("format"), 
		};
	}

	public static Bitmap Render(IEnumerable<string> lines, string title, string artist, Image artwork, Color surface, SignatureCardStyle style, SignatureCardFormat format)
	{
		float typeSize;
		return Render(lines, title, artist, artwork, surface, style, format, out typeSize);
	}

	public static Bitmap Render(IEnumerable<string> lines, string title, string artist, Image artwork, Color surface, SignatureCardStyle style, SignatureCardFormat format, out float typeSize)
	{
		typeSize = 0f;
		string[] array = ((lines == null) ? new string[0] : lines.ToArray());
		string text = Validate(array);
		if (text.Length > 0)
		{
			throw new ArgumentException(text, "lines");
		}
		if (!Enum.IsDefined(typeof(SignatureCardStyle), style))
		{
			throw new ArgumentOutOfRangeException("style");
		}
		if (style == SignatureCardStyle.CoverWash && artwork == null)
		{
			throw new ArgumentException("Cover wash needs album artwork. Choose Midnight or Paper for this song.", "artwork");
		}
		Size size = Dimensions(format);
		bool flag = format == SignatureCardFormat.Portrait;
		bool flag2 = format == SignatureCardFormat.Landscape;
		bool flag3 = style == SignatureCardStyle.Paper;
		Bitmap bitmap = new Bitmap(size.Width, size.Height);
		try
		{
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
				Color color = (flag3 ? Color.FromArgb(31, 40, 36) : Color.White);
				Color color2 = (flag3 ? Color.FromArgb(80, 87, 80) : Color.FromArgb(205, Color.White));
				Color ink = (flag3 ? Color.FromArgb(50, 92, 73) : Color.FromArgb(224, Color.White));
				Rectangle rect = new Rectangle(Point.Empty, size);
				if (flag3)
				{
					graphics.Clear(Color.FromArgb(245, 240, 229));
					using (LinearGradientBrush brush = new LinearGradientBrush(rect, Color.FromArgb(24, 213, 194, 156), Color.FromArgb(0, 213, 194, 156), 135f))
					{
						graphics.FillRectangle(brush, rect);
					}
					using SolidBrush brush2 = new SolidBrush(Color.FromArgb(50, 92, 73));
					graphics.FillRectangle(brush2, 0, 0, 14, bitmap.Height);
				}
				else if (style == SignatureCardStyle.CoverWash)
				{
					graphics.Clear(Color.FromArgb(4, 6, 13));
					DrawCover(graphics, artwork, new RectangleF(0f, 0f, bitmap.Width, bitmap.Height));
					using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(184, 4, 6, 13)))
					{
						graphics.FillRectangle(brush3, rect);
					}
					using LinearGradientBrush brush4 = new LinearGradientBrush(rect, Color.FromArgb(15, 4, 6, 13), Color.FromArgb(160, 4, 6, 13), 90f);
					graphics.FillRectangle(brush4, rect);
				}
				else
				{
					Color color3 = Darken(surface, 0.94f);
					Color color4 = Darken(surface, 0.48f);
					using (LinearGradientBrush brush5 = new LinearGradientBrush(rect, color3, color4, 90f))
					{
						graphics.FillRectangle(brush5, rect);
					}
					using SolidBrush brush6 = new SolidBrush(Color.FromArgb(24, Color.White));
					graphics.FillEllipse(brush6, bitmap.Width - 430, -230, 660, 660);
				}
				float num = (flag2 ? 96 : 76);
				float num2 = (float)bitmap.Width - num;
				using (Pen pen = new Pen(Color.FromArgb(flag3 ? 35 : 38, color), 2f))
				{
					graphics.DrawRectangle(pen, 28, 28, bitmap.Width - 57, bitmap.Height - 57);
				}
				Mark(graphics, new RectangleF(num, 75f, 64f, 64f), ink);
				using (Font font = new Font("Segoe UI", 21f, FontStyle.Bold, GraphicsUnit.Pixel))
				{
					using SolidBrush brush7 = new SolidBrush(color);
					graphics.DrawString("SHADOW GARDEN", font, brush7, num + 84f, 80f);
				}
				using (Font font2 = new Font("Segoe UI", 18f, FontStyle.Regular, GraphicsUnit.Pixel))
				{
					using SolidBrush brush8 = new SolidBrush(color2);
					graphics.DrawString(flag3 ? "Notes from the music" : "A moment in the music", font2, brush8, num + 84f, 111f);
				}
				if (flag2 || flag3)
				{
					using Font font3 = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Pixel);
					using SolidBrush brush9 = new SolidBrush(color2);
					StringFormat stringFormat = new StringFormat();
					stringFormat.Alignment = StringAlignment.Far;
					using StringFormat format2 = stringFormat;
					graphics.DrawString(flag3 ? "THE LYRIC COLLECTION" : "INFINITY / 32", font3, brush9, new RectangleF(num2 - 270f, 86f, 270f, 28f), format2);
				}
				float num3 = (flag ? 247 : (flag2 ? 192 : 213));
				float num4 = bitmap.Height - (flag2 ? 190 : 220);
				RectangleF layoutRectangle = new RectangleF(num, num3, num2 - num, num4 - num3 - 48f);
				string text2 = string.Join("\n", array);
				using (StringFormat stringFormat2 = new StringFormat(StringFormatFlags.LineLimit))
				{
					stringFormat2.Trimming = StringTrimming.None;
					float num5 = (flag2 ? 68 : 70);
					if (array.Length <= 2)
					{
						num5 = (flag ? 92 : (flag2 ? 85 : 83));
					}
					Font font4 = null;
					try
					{
						while (true)
						{
							font4?.Dispose();
							font4 = new Font(flag3 ? "Georgia" : "Segoe UI", num5, (!flag3) ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
							SizeF sizeF = graphics.MeasureString(text2, font4, new SizeF(layoutRectangle.Width, 10000f), stringFormat2);
							if (sizeF.Height <= layoutRectangle.Height && sizeF.Width <= layoutRectangle.Width + 1f)
							{
								break;
							}
							num5 -= 2f;
							if (num5 < 24f)
							{
								throw new ArgumentException("This selection is too long for a card. Choose fewer or shorter lines.", "lines");
							}
						}
						typeSize = num5;
						using SolidBrush brush10 = new SolidBrush(color);
						graphics.DrawString(text2, font4, brush10, layoutRectangle, stringFormat2);
					}
					finally
					{
						font4?.Dispose();
					}
				}
				using (Pen pen2 = new Pen(Color.FromArgb(flag3 ? 55 : 70, color), 1f))
				{
					graphics.DrawLine(pen2, num, num4, num2, num4);
				}
				float num6 = num;
				if (artwork != null)
				{
					DrawCover(graphics, artwork, new RectangleF(num, num4 + 31f, 94f, 94f));
					num6 = num + 118f;
				}
				StringFormat stringFormat3 = new StringFormat();
				stringFormat3.Trimming = StringTrimming.EllipsisCharacter;
				stringFormat3.FormatFlags = StringFormatFlags.NoWrap;
				using (StringFormat format3 = stringFormat3)
				{
					using Font font5 = new Font("Segoe UI", 30f, FontStyle.Bold, GraphicsUnit.Pixel);
					using SolidBrush brush11 = new SolidBrush(color);
					graphics.DrawString(string.IsNullOrWhiteSpace(title) ? "Untitled track" : title, font5, brush11, new RectangleF(num6, num4 + 34f, num2 - num6, 44f), format3);
				}
				StringFormat stringFormat4 = new StringFormat();
				stringFormat4.Trimming = StringTrimming.EllipsisCharacter;
				stringFormat4.FormatFlags = StringFormatFlags.NoWrap;
				using (StringFormat format4 = stringFormat4)
				{
					using Font font6 = new Font("Segoe UI", 23f, FontStyle.Regular, GraphicsUnit.Pixel);
					using SolidBrush brush12 = new SolidBrush(color2);
					graphics.DrawString(string.IsNullOrWhiteSpace(artist) ? "Your lyric collection" : artist, font6, brush12, new RectangleF(num6, num4 + 83f, num2 - num6, 35f), format4);
				}
				using Font font7 = new Font("Segoe UI", 18f, FontStyle.Regular, GraphicsUnit.Pixel);
				using SolidBrush brush13 = new SolidBrush(color2);
				graphics.DrawString("Made by Wade Stuurman  /  Shadow Garden", font7, brush13, num, bitmap.Height - 65);
			}
			return bitmap;
		}
		catch
		{
			bitmap.Dispose();
			throw;
		}
	}

	internal static Color Darken(Color colour, float amount)
	{
		return Color.FromArgb(Math.Max(16, Math.Min(110, (int)((float)(int)colour.R * amount))), Math.Max(17, Math.Min(110, (int)((float)(int)colour.G * amount))), Math.Max(24, Math.Min(140, (int)((float)(int)colour.B * amount))));
	}

	internal static void Mark(Graphics g, RectangleF area, Color ink)
	{
		using Pen pen = new Pen(ink, Math.Max(2f, area.Width / 20f));
		pen.StartCap = LineCap.Round;
		pen.EndCap = LineCap.Round;
		pen.LineJoin = LineJoin.Round;
		float x = area.X;
		float y = area.Y;
		float width = area.Width;
		float height = area.Height;
		g.DrawLines(pen, new PointF[5]
		{
			new PointF(x + 0.07f * width, y + 0.25f * height),
			new PointF(x + 0.22f * width, y + 0.73f * height),
			new PointF(x + 0.38f * width, y + 0.39f * height),
			new PointF(x + 0.53f * width, y + 0.73f * height),
			new PointF(x + 0.68f * width, y + 0.25f * height)
		});
		g.DrawBezier(pen, x + 0.93f * width, y + 0.28f * height, x + 0.57f * width, y + 0.14f * height, x + 0.58f * width, y + 0.53f * height, x + 0.78f * width, y + 0.5f * height);
		g.DrawBezier(pen, x + 0.78f * width, y + 0.5f * height, x + 1.04f * width, y + 0.48f * height, x + 0.95f * width, y + 0.86f * height, x + 0.65f * width, y + 0.72f * height);
	}

	private static void DrawCover(Graphics g, Image artwork, RectangleF bounds)
	{
		float num = Math.Max(bounds.Width / (float)artwork.Width, bounds.Height / (float)artwork.Height);
		float num2 = bounds.Width / num;
		float num3 = bounds.Height / num;
		g.DrawImage(artwork, bounds, new RectangleF(((float)artwork.Width - num2) / 2f, ((float)artwork.Height - num3) / 2f, num2, num3), GraphicsUnit.Pixel);
	}
}
internal sealed class SignaturePaintPanel : Panel
{
	public SignaturePaintPanel()
	{
		DoubleBuffered = true;
		base.ResizeRedraw = true;
	}
}
public sealed class SignatureMotion
{
	public const double ScrollDuration = 0.32;

	public const double FocusDuration = 0.18;

	private bool initialized;

	private bool suspendSeekDetection;

	private float scroll;

	private float target;

	private float origin;

	private double scrollTime = 0.32;

	private double focusTime = 0.18;

	private int active = -1;

	private long lastPosition;

	private long stablePosition;

	private readonly Dictionary<int, float> focusOrigin = new Dictionary<int, float>();

	public float Scroll => scroll;

	public int Active => active;

	public long Position => stablePosition;

	public bool IsAnimating
	{
		get
		{
			if (initialized)
			{
				if (!(scrollTime < 0.32))
				{
					return focusTime < 0.18;
				}
				return true;
			}
			return false;
		}
	}

	public void Reset()
	{
		initialized = (suspendSeekDetection = false);
		scroll = (target = (origin = 0f));
		scrollTime = 0.32;
		focusTime = 0.18;
		active = -1;
		lastPosition = (stablePosition = 0L);
		focusOrigin.Clear();
	}

	public void Sync(float visibleScroll)
	{
		if (Finite(visibleScroll))
		{
			initialized = true;
			scroll = (origin = (target = visibleScroll));
			scrollTime = 0.32;
			suspendSeekDetection = true;
		}
	}

	public void Sync(float visibleScroll, long audioPosition)
	{
		Sync(visibleScroll);
		lastPosition = (stablePosition = audioPosition);
		suspendSeekDetection = false;
	}

	public float FocusWeight(int index)
	{
		if (!initialized || index < 0)
		{
			return 0f;
		}
		focusOrigin.TryGetValue(index, out var value);
		float num = ((index == active) ? 1 : 0);
		return value + (num - value) * Smooth((float)(focusTime / 0.18));
	}

	public float Step(float wanted, int nextActive, long audioPosition, double elapsedSeconds, bool reducedMotion)
	{
		if (!Finite(wanted))
		{
			wanted = (initialized ? target : 0f);
		}
		double num = ((double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds)) ? 0.0 : Math.Max(0.0, elapsedSeconds));
		long num2 = (initialized ? (audioPosition - lastPosition) : 0);
		bool flag = initialized && !suspendSeekDetection && (num2 < -150 || audioPosition < stablePosition - 150 || (num2 < 0 && nextActive != active) || (double)num2 > Math.Max(1800.0, num * 1000.0 + 850.0));
		if (initialized && !suspendSeekDetection && !flag && audioPosition < lastPosition && nextActive == active)
		{
			wanted = target;
		}
		stablePosition = audioPosition;
		lastPosition = audioPosition;
		suspendSeekDetection = false;
		if (!initialized || reducedMotion || flag)
		{
			initialized = true;
			active = nextActive;
			scroll = (origin = (target = wanted));
			scrollTime = 0.32;
			focusTime = 0.18;
			focusOrigin.Clear();
			return scroll;
		}
		if (nextActive != active)
		{
			Dictionary<int, float> dictionary = new Dictionary<int, float>();
			foreach (int key in focusOrigin.Keys)
			{
				float num3 = FocusWeight(key);
				if (num3 > 0.0001f)
				{
					dictionary[key] = num3;
				}
			}
			if (active >= 0)
			{
				dictionary[active] = FocusWeight(active);
			}
			focusOrigin.Clear();
			foreach (KeyValuePair<int, float> item in dictionary)
			{
				focusOrigin[item.Key] = item.Value;
			}
			active = nextActive;
			focusTime = 0.0;
		}
		if (Math.Abs(wanted - target) > 0.01f)
		{
			origin = scroll;
			target = wanted;
			scrollTime = 0.0;
		}
		scrollTime = Math.Min(0.32, scrollTime + num);
		focusTime = Math.Min(0.18, focusTime + num);
		float num4 = (float)(scrollTime / 0.32);
		float num5 = 1f - (1f - num4) * (1f - num4) * (1f - num4);
		scroll = ((scrollTime >= 0.32) ? target : (origin + (target - origin) * num5));
		if (focusTime >= 0.18)
		{
			focusOrigin.Clear();
		}
		return scroll;
	}

	private static float Smooth(float phase)
	{
		phase = Math.Max(0f, Math.Min(1f, phase));
		return phase * phase * (3f - 2f * phase);
	}

	private static bool Finite(float value)
	{
		if (!float.IsNaN(value))
		{
			return !float.IsInfinity(value);
		}
		return false;
	}
}
public sealed class PulseScrollMotion
{
	public const int DurationMilliseconds = 180;

	private float origin;

	private int elapsed = 180;

	public float Offset { get; private set; }

	public bool IsMoving
	{
		get
		{
			if (elapsed < 180)
			{
				return Offset != 0f;
			}
			return false;
		}
	}

	public void Start(float distance, bool reducedMotion)
	{
		origin = ((float.IsNaN(distance) || float.IsInfinity(distance) || reducedMotion) ? 0f : distance);
		elapsed = ((origin == 0f) ? 180 : 0);
		Offset = origin;
	}

	public float Advance(int milliseconds, bool reducedMotion)
	{
		if (reducedMotion)
		{
			Start(0f, reducedMotion: true);
			return 0f;
		}
		elapsed = (int)Math.Min(180L, (long)elapsed + (long)Math.Max(0, milliseconds));
		float num = 1f - (float)elapsed / 180f;
		Offset = ((elapsed >= 180) ? 0f : (origin * num * num * num));
		return Offset;
	}
}
public sealed class FlowChoreography
{
	public sealed class RowPose
	{
		public int Index;

		public float Top;

		public float Scale;

		public float Emphasis;

		public Color Ink;

		public RowPose Copy()
		{
			return (RowPose)MemberwiseClone();
		}
	}

	private sealed class RowVelocity
	{
		public float Top;

		public float Scale;

		public float Emphasis;
	}

	public const int DurationMilliseconds = 280;

	public const int MinimumDurationMilliseconds = 90;

	private readonly Dictionary<int, RowPose> current = new Dictionary<int, RowPose>();

	private readonly Dictionary<int, RowPose> origin = new Dictionary<int, RowPose>();

	private readonly Dictionary<int, RowPose> destination = new Dictionary<int, RowPose>();

	private readonly Dictionary<int, RowVelocity> velocity = new Dictionary<int, RowVelocity>();

	private readonly Dictionary<int, RowVelocity> originVelocity = new Dictionary<int, RowVelocity>();

	private int elapsed = 280;

	private int duration = 280;

	public bool IsAnimating => elapsed < duration;

	public int TransitionDurationMilliseconds => duration;

	public bool HasScene => current.Count > 0;

	public IList<RowPose> Rows => (from row in current.Values
		orderby row.Index
		select row.Copy()).ToList();

	public void Reset()
	{
		current.Clear();
		origin.Clear();
		destination.Clear();
		velocity.Clear();
		originVelocity.Clear();
		duration = 280;
		elapsed = duration;
	}

	public void SetTarget(IEnumerable<RowPose> rows, bool animate)
	{
		SetTarget(rows, animate, 280);
	}

	public void SetTarget(IEnumerable<RowPose> rows, bool animate, int milliseconds)
	{
		List<RowPose> list = rows.ToList();
		bool flag = animate && current.Count > 0;
		duration = Math.Max(90, Math.Min(280, milliseconds));
		origin.Clear();
		destination.Clear();
		originVelocity.Clear();
		foreach (RowPose item in list)
		{
			if (!current.TryGetValue(item.Index, out var value))
			{
				value = item.Copy();
				if (flag)
				{
					value.Ink = Color.FromArgb(0, item.Ink);
				}
			}
			origin[item.Index] = value.Copy();
			destination[item.Index] = item.Copy();
			if (!flag || !velocity.TryGetValue(item.Index, out var value2))
			{
				value2 = new RowVelocity();
			}
			originVelocity[item.Index] = new RowVelocity
			{
				Top = LimitVelocity(value2.Top, item.Top - value.Top, duration),
				Scale = LimitVelocity(value2.Scale, item.Scale - value.Scale, duration),
				Emphasis = LimitVelocity(value2.Emphasis, item.Emphasis - value.Emphasis, duration)
			};
		}
		current.Clear();
		velocity.Clear();
		elapsed = ((!flag) ? duration : 0);
		Update();
	}

	public bool Advance(int milliseconds, bool reducedMotion)
	{
		bool isAnimating = IsAnimating;
		if (!isAnimating)
		{
			return false;
		}
		elapsed = (int)(reducedMotion ? duration : Math.Min(duration, (long)elapsed + (long)Math.Max(0, milliseconds)));
		Update();
		return isAnimating;
	}

	private void Update()
	{
		float num = (float)elapsed / (float)duration;
		float num2 = 1f - (1f - num) * (1f - num);
		float amount = num2 * num2 * (3f - 2f * num2);
		foreach (KeyValuePair<int, RowPose> item in destination)
		{
			RowPose value = item.Value;
			RowPose rowPose = origin[item.Key];
			RowVelocity rowVelocity = originVelocity[item.Key];
			if (!velocity.TryGetValue(item.Key, out var value2))
			{
				value2 = (velocity[item.Key] = new RowVelocity());
			}
			if (!current.TryGetValue(item.Key, out var value3))
			{
				value3 = (current[item.Key] = new RowPose
				{
					Index = item.Key
				});
			}
			value3.Top = Travel(rowPose.Top, value.Top, rowVelocity.Top, num, duration, out value2.Top);
			value3.Scale = Travel(rowPose.Scale, value.Scale, rowVelocity.Scale, num, duration, out value2.Scale);
			value3.Emphasis = Travel(rowPose.Emphasis, value.Emphasis, rowVelocity.Emphasis, num, duration, out value2.Emphasis);
			value3.Ink = Color.FromArgb(Channel(rowPose.Ink.A, value.Ink.A, amount), Channel(rowPose.Ink.R, value.Ink.R, amount), Channel(rowPose.Ink.G, value.Ink.G, amount), Channel(rowPose.Ink.B, value.Ink.B, amount));
		}
	}

	private static float LimitVelocity(float speed, float distance, int milliseconds)
	{
		if (distance == 0f || speed * distance <= 0f)
		{
			return 0f;
		}
		float val = 6f * Math.Abs(distance) / (float)milliseconds;
		return (float)Math.Sign(distance) * Math.Min(Math.Abs(speed), val);
	}

	private static float Travel(float from, float to, float speed, float phase, int milliseconds, out float nextSpeed)
	{
		if (phase >= 1f)
		{
			nextSpeed = 0f;
			return to;
		}
		if (phase <= 0f)
		{
			nextSpeed = speed;
			return from;
		}
		float num = phase;
		phase = 1f - (1f - num) * (1f - num);
		float num2 = phase * phase;
		float num3 = num2 * phase;
		float num4 = to - from;
		float num5 = speed * (float)milliseconds * 0.5f;
		float val = from + num4 * (3f * num2 - 2f * num3) + num5 * (num3 - 2f * num2 + phase);
		nextSpeed = (num4 * (6f * phase - 6f * num2) + num5 * (3f * num2 - 4f * phase + 1f)) * (2f * (1f - num)) / (float)milliseconds;
		return Math.Max(Math.Min(from, to), Math.Min(Math.Max(from, to), val));
	}

	private static float Mix(float from, float to, float amount)
	{
		return from + (to - from) * amount;
	}

	private static int Channel(int from, int to, float amount)
	{
		return (int)Math.Round(Mix(from, to, amount));
	}
}
public static class FlowWordPresentation
{
	public struct Frame
	{
		public bool Allowed;

		public bool Active;

		public bool Complete;

		public float Progress;

		public float Glow;

		public float Lift;

		public float Settle;
	}

	public static Frame Sample(Plugin.LyricWord word, long position, bool activeLine, bool allowTimedWord, bool reducedMotion)
	{
		Frame result = default(Frame);
		if (!activeLine || !allowTimedWord || word == null || word.StartMs < 0 || word.EndMs <= word.StartMs)
		{
			return result;
		}
		result.Allowed = true;
		result.Complete = position >= word.EndMs;
		result.Active = position >= word.StartMs && position < word.EndMs;
		if (result.Complete)
		{
			result.Progress = 1f;
			return result;
		}
		if (!result.Active)
		{
			return result;
		}
		double num = word.EndMs - word.StartMs;
		double num2 = position - word.StartMs;
		double num3 = word.EndMs - position;
		result.Progress = (float)Math.Max(0.0, Math.Min(1.0, num2 / num));
		result.Settle = 1f - Smooth(num3 / Math.Min(85.0, num * 0.24));
		if (reducedMotion)
		{
			return result;
		}
		double num4 = Math.Min(65.0, num * 0.22);
		double num5 = Math.Min(90.0, num * 0.25);
		result.Glow = Smooth(num2 / num4) * Smooth(num3 / num5);
		double num6 = ((num > 360.0) ? ((double)(Smooth(num2 / 80.0) * Smooth(num3 / 120.0))) : Math.Sin(Math.PI * (double)result.Progress));
		result.Lift = (float)(num6 * Math.Min(1.0, num / 160.0));
		return result;
	}

	private static float Smooth(double value)
	{
		float num = (float)Math.Max(0.0, Math.Min(1.0, value));
		return num * num * (3f - 2f * num);
	}
}
public static class SignatureSongAudit
{
	public sealed class Summary
	{
		public int SungLines;

		public int ExactLines;

		public int EstimatedLines;

		public int IncompleteLines;

		public int LineOnlyLines;

		public int InvalidLines;

		public int BackwardsLines;

		public bool Synced;

		public string Mode
		{
			get
			{
				if (SungLines == 0)
				{
					return "No sung lyrics loaded";
				}
				if (!Synced)
				{
					return "Plain text - scroll to read";
				}
				if (InvalidLines > 0 || BackwardsLines > 0)
				{
					return "Timing needs review";
				}
				if (ExactLines == SungLines)
				{
					return "Exact word timing";
				}
				if (ExactLines > 0)
				{
					return "Mixed timing - exact words on supported lines";
				}
				return "Line timing - whole-line highlighting";
			}
		}

		public string Guidance
		{
			get
			{
				if (SungLines == 0)
				{
					return "Import an LRC or TXT file to get started.";
				}
				if (!Synced)
				{
					return "This source has no playback timestamps. Import LRC or use Tap sync to create timing.";
				}
				if (InvalidLines > 0 || BackwardsLines > 0)
				{
					return "Some line timing needs checking. Inspect the source before relying on lyric seeks.";
				}
				if (ExactLines == SungLines)
				{
					return "Real word timestamps are available. If the whole song is early or late, adjust the song offset below.";
				}
				return "Line timing cannot tell exactly when each word is sung. Import Enhanced LRC or Lyricsfile with real word timestamps for word sweeps.";
			}
		}
	}

	public static Summary Inspect(Plugin.LyricsDocument document)
	{
		Summary summary = new Summary();
		summary.Synced = document?.IsSynced ?? false;
		Summary summary2 = summary;
		if (document == null || document.Lines == null)
		{
			return summary2;
		}
		long num = -1L;
		foreach (Plugin.LyricLine line in document.Lines)
		{
			if (line == null)
			{
				summary2.InvalidLines++;
			}
			else
			{
				if (string.IsNullOrWhiteSpace(line.Text) || Plugin.LyricTimeline.IsSectionHeading(line.Text))
				{
					continue;
				}
				summary2.SungLines++;
				bool flag = !summary2.Synced || (line.StartMs >= 0 && line.EndMs > line.StartMs);
				if (!flag)
				{
					summary2.InvalidLines++;
				}
				if (summary2.Synced)
				{
					if (num > line.StartMs)
					{
						summary2.BackwardsLines++;
					}
					num = line.StartMs;
				}
				if (!summary2.Synced || line.Words == null || line.Words.Count == 0)
				{
					summary2.LineOnlyLines++;
				}
				else if (flag && SignatureLayout.HasExactWords(line))
				{
					summary2.ExactLines++;
				}
				else if (line.Words.Any((Plugin.LyricWord word) => word?.Estimated ?? false))
				{
					summary2.EstimatedLines++;
				}
				else
				{
					summary2.IncompleteLines++;
				}
			}
		}
		return summary2;
	}

	public static string Report(Plugin.LyricsDocument document, string title, string artist, int offset, bool perSong, bool roman, bool translation)
	{
		Summary summary = Inspect(document);
		return new StringBuilder().AppendLine("SHADOW GARDEN V35 / TIMING & LYRICS").AppendLine("Made by Wade Stuurman").AppendLine("Track: " + (string.IsNullOrWhiteSpace(title) ? "No track title" : title))
			.AppendLine("Artist: " + (artist ?? ""))
			.AppendLine("Source: " + ((document == null) ? "No lyrics" : (document.Source ?? "Unknown")))
			.AppendLine()
			.AppendLine(summary.Mode)
			.AppendLine("Sung lines: " + summary.SungLines)
			.AppendLine("Exact-word lines: " + summary.ExactLines)
			.AppendLine("Estimated-word lines: " + summary.EstimatedLines)
			.AppendLine("Incomplete/invalid word lines: " + summary.IncompleteLines)
			.AppendLine("Line-only/plain text lines: " + summary.LineOnlyLines)
			.AppendLine("Invalid line timestamps: " + summary.InvalidLines + "; backwards lines: " + summary.BackwardsLines)
			.AppendLine("Song offset: " + ((offset >= 0) ? "+" : "") + offset + " ms (" + (perSong ? "saved per song" : "session setting") + ")")
			.AppendLine("Romaji: " + (roman ? "loaded" : "not loaded") + "; translation: " + (translation ? "loaded" : "not loaded"))
			.AppendLine()
			.Append(summary.Guidance)
			.ToString();
	}
}
public static class SignatureSyncTools
{
	public sealed class LineChoice
	{
		public int Index;

		public long StartMs;

		public string Text;

		public override string ToString()
		{
			return StudioTools.Clock((int)Math.Min(2147483647L, StartMs)) + "  " + Text;
		}
	}

	public const int MaximumOffsetMs = 3000;

	public static int SymptomNudge(bool lyricsAreEarly, int milliseconds)
	{
		return ((!lyricsAreEarly) ? 1 : (-1)) * Math.Max(0, Math.Min(250, milliseconds));
	}

	public static bool TryAlign(long lineStart, int actualAudioPosition, out int offset, out string error)
	{
		offset = 0;
		error = "";
		if (lineStart < 0 || actualAudioPosition < 0)
		{
			error = "Choose a timed sung line and start playback before tapping.";
			return false;
		}
		long num = lineStart - actualAudioPosition;
		if (num < -3000 || num > 3000)
		{
			error = "That tap needs more than 3 seconds of correction. Check the selected line and lyric source, then try again.";
			return false;
		}
		offset = (int)num;
		return true;
	}

	public static string Describe(int offset)
	{
		if (offset != 0)
		{
			return Math.Abs((long)offset) + " ms " + ((offset > 0) ? "earlier" : "later");
		}
		return "No timing shift";
	}

	public static List<LineChoice> TimedLines(Plugin.LyricsDocument document)
	{
		List<LineChoice> list = new List<LineChoice>();
		if (document == null || !document.IsSynced)
		{
			return list;
		}
		for (int i = 0; i < document.Lines.Count; i++)
		{
			if (list.Count >= 6000)
			{
				break;
			}
			Plugin.LyricLine lyricLine = document.Lines[i];
			if (lyricLine != null && lyricLine.StartMs >= 0 && lyricLine.EndMs > lyricLine.StartMs && !string.IsNullOrWhiteSpace(lyricLine.Text) && !Plugin.LyricTimeline.IsSectionHeading(lyricLine.Text))
			{
				list.Add(new LineChoice
				{
					Index = i,
					StartMs = Plugin.LyricTimeline.VocalStart(lyricLine),
					Text = lyricLine.Text
				});
			}
		}
		return list;
	}
}
public sealed class WorkshopDraftStore
{
	public sealed class Draft
	{
		public string Track = "";

		public string SourceHash = "";

		public string Title = "";

		public string Artist = "";

		public string Text = "";

		public DateTime SavedUtc;
	}

	private const int Magic = 826558291;

	private readonly string root;

	private readonly object gate = new object();

	private long generation;

	private static readonly UTF8Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

	public WorkshopDraftStore(string cacheFolder)
	{
		root = (string.IsNullOrWhiteSpace(cacheFolder) ? "" : Path.Combine(cacheFolder, "workshop-drafts"));
	}

	public static string Fingerprint(string value)
	{
		using SHA256 sHA = SHA256.Create();
		return BitConverter.ToString(sHA.ComputeHash(Utf8.GetBytes(value ?? ""))).Replace("-", "").ToLowerInvariant();
	}

	public long Advance()
	{
		return Interlocked.Increment(ref generation);
	}

	private string FileFor(string track)
	{
		if (root.Length == 0)
		{
			throw new IOException("The plugin's cache folder is unavailable.");
		}
		if (string.IsNullOrWhiteSpace(track) || track.Length > 32768)
		{
			throw new IOException("Select a song before saving a recovery draft.");
		}
		return Path.Combine(root, Fingerprint(track) + ".sgdraft");
	}

	private static void WriteText(BinaryWriter output, string value, int limit)
	{
		value = value ?? "";
		if (value.Length > limit)
		{
			throw new IOException("The recovery draft contains a field that is too large.");
		}
		byte[] bytes = Utf8.GetBytes(value);
		output.Write(bytes.Length);
		output.Write(bytes);
	}

	private static string ReadText(BinaryReader input, int limit)
	{
		int num = input.ReadInt32();
		if (num < 0 || num > limit * 3 || num > input.BaseStream.Length - input.BaseStream.Position)
		{
			throw new IOException("The saved recovery draft is damaged or too large.");
		}
		string text = Utf8.GetString(input.ReadBytes(num));
		if (text.Length > limit)
		{
			throw new IOException("The saved recovery draft is too large.");
		}
		return text;
	}

	public Draft Read(string track)
	{
		lock (gate)
		{
			string path = FileFor(track);
			if (!File.Exists(path))
			{
				return null;
			}
			using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
			using BinaryReader binaryReader = new BinaryReader(fileStream, Utf8);
			if (fileStream.Length > 6500000 || binaryReader.ReadInt32() != 826558291)
			{
				throw new IOException("The saved recovery draft is damaged or too large.");
			}
			bool flag = binaryReader.ReadBoolean();
			long num = binaryReader.ReadInt64();
			Draft draft = new Draft();
			draft.Track = ReadText(binaryReader, 32768);
			draft.SourceHash = ReadText(binaryReader, 64);
			draft.Title = ReadText(binaryReader, 2048);
			draft.Artist = ReadText(binaryReader, 2048);
			draft.Text = ReadText(binaryReader, 2000000);
			Draft draft2 = draft;
			if (!string.Equals(draft2.Track, track, StringComparison.Ordinal) || fileStream.Position != fileStream.Length)
			{
				throw new IOException("The recovery draft does not match this song.");
			}
			if (num < DateTime.MinValue.Ticks || num > DateTime.MaxValue.Ticks)
			{
				throw new IOException("The recovery draft's saved date is invalid.");
			}
			draft2.SavedUtc = new DateTime(num, DateTimeKind.Utc);
			return flag ? null : draft2;
		}
	}

	private void Write(Draft draft, bool cleared)
	{
		string text = FileFor(draft.Track);
		string text2 = text + "." + Guid.NewGuid().ToString("N") + ".tmp";
		Directory.CreateDirectory(root);
		try
		{
			using (FileStream fileStream = new FileStream(text2, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
				using BinaryWriter binaryWriter = new BinaryWriter(fileStream, Utf8);
				binaryWriter.Write(826558291);
				binaryWriter.Write(cleared);
				binaryWriter.Write(DateTime.UtcNow.Ticks);
				WriteText(binaryWriter, draft.Track, 32768);
				WriteText(binaryWriter, draft.SourceHash, 64);
				WriteText(binaryWriter, draft.Title, 2048);
				WriteText(binaryWriter, draft.Artist, 2048);
				WriteText(binaryWriter, cleared ? "" : draft.Text, 2000000);
				binaryWriter.Flush();
				fileStream.Flush(flushToDisk: true);
			}
			if (File.Exists(text))
			{
				File.Replace(text2, text, null);
			}
			else
			{
				File.Move(text2, text);
			}
		}
		finally
		{
			try
			{
				if (File.Exists(text2))
				{
					File.Delete(text2);
				}
			}
			catch
			{
			}
		}
	}

	public bool Save(Draft draft, long expectedGeneration)
	{
		if (draft == null)
		{
			throw new ArgumentNullException("draft");
		}
		lock (gate)
		{
			if (Interlocked.Read(ref generation) != expectedGeneration)
			{
				return false;
			}
			Write(draft, cleared: false);
			return true;
		}
	}

	public bool Clear(string track, long expectedGeneration)
	{
		lock (gate)
		{
			if (Interlocked.Read(ref generation) != expectedGeneration)
			{
				return false;
			}
			string path = FileFor(track);
			if (!File.Exists(path))
			{
				return true;
			}
			Write(new Draft
			{
				Track = track
			}, cleared: true);
			try
			{
				File.Delete(path);
			}
			catch
			{
			}
			return true;
		}
	}
}
public static class LyricsWorkshopTools
{
	public sealed class Result
	{
		public Plugin.LyricsDocument Document;

		public string Error = "";

		public string Warning = "";

		public string Report = "";

		public bool IsValid
		{
			get
			{
				if (Document != null)
				{
					return Error.Length == 0;
				}
				return false;
			}
		}
	}

	public const int MaximumCharacters = 2000000;

	public const int MaximumRows = 6000;

	public const int MaximumRowCharacters = 8000;

	private static readonly Regex Stamp = new Regex("\\[(\\d{1,3}):(\\d{1,2}(?:\\.\\d{1,3})?)\\]");

	private static readonly Regex AnyStamp = new Regex("[\\[<]\\d+:[^\\]>]*(?:[\\]>]|$)");

	private static readonly Regex ExactStamp = new Regex("^[\\[<](\\d{1,3}):(\\d{1,2}(?:\\.\\d{1,3})?)[\\]>]$");

	private static readonly Regex Metadata = new Regex("^\\[(?:ar|al|ti|au|by|re|ve|length|offset):[^\\]]*\\]$", RegexOptions.IgnoreCase);

	public static string Normalize(string value)
	{
		return (value ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
	}

	public static Plugin.LyricsDocument Copy(Plugin.LyricsDocument source)
	{
		if (source == null)
		{
			return null;
		}
		Plugin.LyricsDocument lyricsDocument = new Plugin.LyricsDocument();
		lyricsDocument.Source = source.Source;
		lyricsDocument.Raw = source.Raw;
		lyricsDocument.HasTrueWordTiming = source.HasTrueWordTiming;
		lyricsDocument.IsEstimatedWordTiming = source.IsEstimatedWordTiming;
		lyricsDocument.IsSynced = source.IsSynced;
		lyricsDocument.Quality = source.Quality;
		Plugin.LyricsDocument lyricsDocument2 = lyricsDocument;
		foreach (Plugin.LyricLine line in source.Lines)
		{
			if (line == null)
			{
				continue;
			}
			Plugin.LyricLine lyricLine = new Plugin.LyricLine();
			lyricLine.Text = line.Text;
			lyricLine.StartMs = line.StartMs;
			lyricLine.EndMs = line.EndMs;
			lyricLine.EndIsInferred = line.EndIsInferred;
			Plugin.LyricLine lyricLine2 = lyricLine;
			foreach (Plugin.LyricWord word in line.Words)
			{
				if (word != null)
				{
					lyricLine2.Words.Add(new Plugin.LyricWord
					{
						Text = word.Text,
						StartMs = word.StartMs,
						EndMs = word.EndMs,
						EndIsInferred = word.EndIsInferred,
						Estimated = word.Estimated
					});
				}
			}
			lyricsDocument2.Lines.Add(lyricLine2);
		}
		return lyricsDocument2;
	}

	public static string InitialText(Plugin.LyricsDocument source)
	{
		if (source == null || source.Lines.Count == 0)
		{
			return "";
		}
		if (!string.IsNullOrWhiteSpace(source.Raw))
		{
			return source.Raw;
		}
		if (!source.IsSynced)
		{
			return EminenceExtras.PlainText(source);
		}
		return Plugin.LyricsTools.ExportEnhancedLrc(source);
	}

	public static Result Inspect(string input, int duration)
	{
		Result result = new Result();
		if (string.IsNullOrWhiteSpace(input))
		{
			result.Error = "Paste or type some lyrics first.";
			return result;
		}
		if (input.Length > 2000000)
		{
			result.Error = "This draft is too large. Use up to 2,000,000 characters.";
			return result;
		}
		if (input.IndexOf('\0') >= 0)
		{
			result.Error = "This looks like a binary file. Use plain text, LRC, Enhanced LRC or Lyricsfile.";
			return result;
		}
		string[] array = Normalize(input).Split('\n');
		if (array.Length > 6000)
		{
			result.Error = "Use up to 6,000 source lines in one draft.";
			return result;
		}
		if (array.Any((string row) => row.Length > 8000))
		{
			result.Error = "A source line is too long. Split lines longer than 8,000 characters.";
			return result;
		}
		bool flag = input.IndexOf("version:", StringComparison.OrdinalIgnoreCase) >= 0 && input.IndexOf("lines:", StringComparison.OrdinalIgnoreCase) >= 0 && input.IndexOf("start_ms:", StringComparison.OrdinalIgnoreCase) >= 0;
		int num = 0;
		int num2 = 0;
		long num3 = -1L;
		bool flag2 = false;
		int result2 = 0;
		Match match = Regex.Match(input, "\\[offset:([^\\]]*)\\]", RegexOptions.IgnoreCase);
		if (match.Success && (!Regex.IsMatch(match.Groups[1].Value, "^[+-]?\\d+$") || !int.TryParse(match.Groups[1].Value, out result2)))
		{
			result.Error = "The LRC offset must be a whole number of milliseconds inside the supported range.";
			return result;
		}
		if (flag)
		{
			Dictionary<int, long> dictionary = new Dictionary<int, long>();
			for (int num4 = 0; num4 < array.Length; num4++)
			{
				string text = array[num4].Trim();
				bool flag3 = text.StartsWith("start_ms:", StringComparison.Ordinal);
				if (flag3 || text.StartsWith("end_ms:", StringComparison.Ordinal))
				{
					if (!long.TryParse(text.Substring(text.IndexOf(':') + 1).Trim(), out var result3) || result3 < 0 || (duration > 0 && (flag3 ? (result3 >= duration) : (result3 > duration))))
					{
						result.Error = "Check the millisecond timestamp on source line " + (num4 + 1) + ". It must be a whole number inside this song.";
						return result;
					}
					int key = array[num4].Length - array[num4].TrimStart().Length;
					if (flag3)
					{
						dictionary[key] = result3;
					}
					else if (dictionary.ContainsKey(key) && result3 <= dictionary[key])
					{
						result.Error = "An end timestamp must follow its start (source line " + (num4 + 1) + ").";
						return result;
					}
				}
			}
		}
		if (!flag)
		{
			for (int num5 = 0; num5 < array.Length; num5++)
			{
				string text2 = array[num5].Trim();
				foreach (Match item in AnyStamp.Matches(text2))
				{
					Match match3 = ExactStamp.Match(item.Value);
					if (!((item.Value[0] == '[') ? item.Value.EndsWith("]", StringComparison.Ordinal) : item.Value.EndsWith(">", StringComparison.Ordinal)) || !match3.Success || !double.TryParse(match3.Groups[2].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var result4) || result4 >= 60.0)
					{
						result.Error = "Check the timestamp on source line " + (num5 + 1) + ". Use [mm:ss.xxx] or <mm:ss.xxx>, with seconds below 60.";
						return result;
					}
				}
				MatchCollection matchCollection = Stamp.Matches(text2);
				num += matchCollection.Count;
				if (num > 6000)
				{
					result.Error = "This draft expands to too many timed lines. Use up to 6,000 line timestamps.";
					return result;
				}
				foreach (Match item2 in matchCollection)
				{
					long num6 = (long)int.Parse(item2.Groups[1].Value, CultureInfo.InvariantCulture) * 60000L + (long)(double.Parse(item2.Groups[2].Value, CultureInfo.InvariantCulture) * 1000.0) + result2;
					if (num6 < 0)
					{
						result.Error = "The offset moves a timestamp before the start of the song (source line " + (num5 + 1) + ").";
						return result;
					}
					if (duration > 0 && num6 >= duration)
					{
						result.Error = "A timestamp falls outside this song on source line " + (num5 + 1) + ". Check the song and its timestamps.";
						return result;
					}
					if (num3 > num6)
					{
						flag2 = true;
					}
					num3 = num6;
				}
				if (matchCollection.Count == 0 && text2.Length > 0 && !Metadata.IsMatch(text2) && !text2.StartsWith("#", StringComparison.Ordinal) && !Plugin.LyricTimeline.IsSectionHeading(text2))
				{
					num2++;
				}
			}
			if (num > 0 && num2 > 0)
			{
				result.Error = "This draft mixes timed and untimed lyric lines. Add [mm:ss.xxx] to each sung line so no text gets dropped.";
				return result;
			}
			if (num == 0 && AnyStamp.Matches(input).Cast<Match>().Any((Match match6) => match6.Value.StartsWith("<", StringComparison.Ordinal)))
			{
				result.Error = "Enhanced LRC also needs a [mm:ss.xxx] line timestamp before its word timestamps.";
				return result;
			}
		}
		try
		{
			Plugin.LyricsDocument lyricsDocument = Plugin.LyricsLoader.ParseAny(input, Math.Max(0, duration), "USER WORKSHOP");
			if (lyricsDocument == null || lyricsDocument.Lines.Count == 0 || lyricsDocument.Lines.Count > 6000)
			{
				result.Error = "No usable lyrics found, or too many parsed lines.";
				return result;
			}
			foreach (Match item3 in Regex.Matches(input, "(?m)^#SGK:EST:(\\d+):(\\d+)\\s*$"))
			{
				if (int.TryParse(item3.Groups[1].Value, out var result5) && int.TryParse(item3.Groups[2].Value, out var result6) && result5 >= 0 && result5 < lyricsDocument.Lines.Count && result6 >= 0 && result6 < lyricsDocument.Lines[result5].Words.Count)
				{
					lyricsDocument.Lines[result5].Words[result6].Estimated = true;
				}
			}
			SignatureSongAudit.Summary summary = SignatureSongAudit.Inspect(lyricsDocument);
			if (summary.SungLines == 0)
			{
				result.Error = "The draft contains headings or metadata, but no sung lyric lines.";
				return result;
			}
			if (summary.InvalidLines > 0 || summary.BackwardsLines > 0)
			{
				result.Error = "Some parsed line intervals are invalid. Check their start and end timestamps.";
				return result;
			}
			if (lyricsDocument.IsSynced && duration > 0 && lyricsDocument.Lines.Any((Plugin.LyricLine line) => line.StartMs >= duration))
			{
				result.Error = "A lyric starts outside this song. Check the song and its timestamps.";
				return result;
			}
			lyricsDocument.HasTrueWordTiming = lyricsDocument.IsSynced && summary.ExactLines == summary.SungLines;
			lyricsDocument.IsEstimatedWordTiming = lyricsDocument.Lines.Any((Plugin.LyricLine line) => line.Words.Any((Plugin.LyricWord word) => word.Estimated));
			lyricsDocument.Quality = 999;
			result.Document = lyricsDocument;
			if (flag2)
			{
				result.Warning = "Source timestamps were out of order. The preview puts them in playback order.";
			}
			result.Report = Describe(lyricsDocument, result.Warning);
		}
		catch (Exception ex)
		{
			result.Error = "The draft could not be read: " + ex.Message;
		}
		return result;
	}

	public static string Describe(Plugin.LyricsDocument document, string warning)
	{
		SignatureSongAudit.Summary summary = SignatureSongAudit.Inspect(document);
		return summary.Mode + "\r\n" + summary.SungLines + " sung lines  ·  " + summary.ExactLines + " exact-word lines  ·  " + summary.EstimatedLines + " estimated-word lines\r\n" + summary.Guidance.Replace("adjust the song offset below", "use Timing & lyrics to adjust the song offset") + (string.IsNullOrWhiteSpace(warning) ? "" : ("\r\n" + warning));
	}

	public static string LineMode(Plugin.LyricLine line, bool synced)
	{
		if (!synced)
		{
			return "Plain text";
		}
		if (Plugin.LyricTimeline.IsSectionHeading(line.Text))
		{
			return "Heading";
		}
		if (SignatureLayout.HasExactWords(line))
		{
			return "Exact words";
		}
		if (line.Words.Any((Plugin.LyricWord word) => word.Estimated))
		{
			return "Line / estimated";
		}
		return "Line timing";
	}
}


