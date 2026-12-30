using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace MusicBeePlugin;

public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        public sealed class PersonalItem
        {
            public string Artist = "", Title = "", File = "", Lyric = "", Month = "";
            public int Position, Plays, EarlyChanges;
            public string LastDay = "";
            public long Milliseconds;
            internal int Affinity,Bpm;
            public string Mood="";
            internal string Reason;
            [ScriptIgnore] public string Key => (File ?? "") + "\u001f" + Artist + "\u001f" + Title;
        }

        public sealed class PersonalHistory
        {
            public bool TrackListening;
            public long LifetimeMs,LifetimePlays;
            public Dictionary<string,long> Days = new Dictionary<string,long>();
            public List<PersonalItem> Favourites = new List<PersonalItem>();
            public List<PersonalItem> Listening = new List<PersonalItem>();
        }

        private sealed class SleepFade
        {
            public DateTime Start, End;
            public float Original, Written;
            public bool OwnsVolume;
            public SingingGetVolumeDelegate Read;
            public SingingSetVolumeDelegate Write;
            public double Dim;
        }

        private PersonalHistory personal;
        private PersonalItem personalCurrent;
        private string personalTrack = "", personalNotice = "";
        private DateTime personalLastSave;
        private bool personalChanged, personalLocked, personalCounted, personalJumped;
        private long personalTime;
        private int personalPosition, personalHeard, lastDuration;
        private string activeDay="";
        private SleepFade personalSleep;
        private PersonalWindow personalWindow;
        private string PersonalPath => Path.Combine(settingsFolder, "personal-v31.json");
        private string PersonalSource => File.Exists(PersonalPath) ? PersonalPath : Path.Combine(settingsFolder, "personal-v30.json");
        private static JavaScriptSerializer PersonalSerializer() => new JavaScriptSerializer { MaxJsonLength = 16777216 };

        private void LoadPersonal()
        {
            if (personal != null || string.IsNullOrWhiteSpace(settingsFolder)) return;
            personal = new PersonalHistory();
            try
            {
                string input = PersonalSource;
                if (File.Exists(input))
                {
                    var file = new FileInfo(input);
                    if (file.Length > 16777216) throw new InvalidDataException();
                    var loaded = PersonalSerializer().Deserialize<PersonalHistory>(File.ReadAllText(input));
                    if (loaded?.Listening == null || loaded.Favourites == null || loaded.Days == null ||
                        loaded.Days.Any(p=>!DateTime.TryParseExact(p.Key, "yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _) ||
                            p.Value<0 || p.Value>172800000L) ||
                        loaded.Listening.Concat(loaded.Favourites).Any(t => t == null || t.Month == null || t.File == null ||
                        t.Artist == null || t.Title == null || t.Lyric == null || t.LastDay == null || t.Milliseconds < 0 || t.Milliseconds > 5356800000L || t.EarlyChanges<0 || t.Plays<0))
                        throw new InvalidDataException();
                    personal = loaded;
                    TrimHistory(DateTime.Today);
                }
            }
            catch
            {
                personalLocked = true;
                personalNotice = "Couldn’t read local history. The original file has been preserved.";
            }
            personalLastSave = DateTime.UtcNow;
        }

        private bool SavePersonal()
        {
            if (personal == null || personalLocked) return false;
            personalLastSave = DateTime.UtcNow;
            try
            {
                string json = PersonalSerializer().Serialize(personal);
                if (System.Text.Encoding.UTF8.GetByteCount(json) > 16777216) throw new InvalidDataException();
                SingingTools.WriteAtomic(PersonalPath, json);
                personalChanged = false;
                return true;
            }
            catch
            {
                personalChanged = true;
                PersonalMessage("Couldn’t save personal-v31.json. Check the cache folder and free space.");
                return false;
            }
        }

        private void PersonalMessage(string message)
        {
            personalNotice = message;
            if (personalWindow != null && !personalWindow.IsDisposed) personalWindow.Notify(message);
            else if (!controlStopped) Flash(message);
        }

        private static string MonthOf(DateTime day) => day.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        // Keep only local paths. A stream URL may contain a private access token.
        private static string LocalFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            if (Uri.TryCreate(path, UriKind.Absolute, out var uri) && uri.IsFile) return uri.LocalPath;
            return "";
        }
        private PersonalItem PersonalSong() => new PersonalItem
        {
            File = LocalFile(singingFileUrl), Title = title ?? "", Artist = artist ?? ""
        };

        private void ResetListening()
        {
            personalTime = 0;
            personalCurrent = null;
            personalTrack = "";
            personalCounted = false;
            personalHeard = 0;
            personalJumped = false;
        }

        private void TrimHistory(DateTime today)
        {
            var oldest = MonthOf(today.AddMonths(-11));
            personalChanged |= personal.Listening.RemoveAll(t=>string.CompareOrdinal(t.Month,oldest)<0)>0;
            foreach(string key in personal.Days.Keys.Where(n=>string.CompareOrdinal(n,oldest)<0).ToArray())
            {
                personal.Days.Remove(key);
                personalChanged = true;
            }
        }

        // Count real elapsed listening, excluding pauses, jumps, long stalls and time asleep.
        private void ListenPersonal(DateTime date, long now, int position, bool playing)
        {
            if (personal == null || !personal.TrackListening || personalLocked || string.IsNullOrEmpty(trackIdentity))
            {
                ResetListening();
                return;
            }
            int duration = AudioDuration();
            bool replay = duration > 0 && personalPosition > duration - 1500 && position < 1200 &&
                          personalPosition - position > 1500;
            if (personalTrack != trackIdentity || replay)
            {
                // Treat only a short, contiguous listen followed immediately by another
                // track as an early change. Silence, pauses, restarts and seeks are excluded.
                if(personalTrack != trackIdentity && personalCurrent != null && !personalCounted &&
                   lastDuration >= 60000 && playing && personalTime != 0 && now-personalTime >= 0 &&
                   now-personalTime <= 2000 && personalPosition > 0 && personalPosition < 30000 &&
                   personalHeard>=2500 && !practiceEnabled && !personalJumped)
                {
                    personalCurrent.EarlyChanges++;
                    personalChanged=true;
                }
                ResetListening();
                personalTrack = trackIdentity;
            }
            lastDuration = duration;
            long delta = personalTime == 0 ? 0 : now - personalTime;
            int advance = position - personalPosition;
            if(playing && (personalTime==0 ? position>5000 : advance < -1500 || advance>delta+750))personalJumped=true;
            // Some hosts only update playback position once per second. Retain
            // the last real movement as the baseline, but discard a long stall.
            if (playing && advance == 0 && delta > 0 && delta <= 2000) return;
            personalTime = playing ? now : 0;
            personalPosition = position;
            if (!playing || delta <= 0 || delta > 2000 || advance <= 0 || advance > delta + 750) return;
            string month = MonthOf(date);
            if (personalCurrent == null || personalCurrent.Month != month)
            {
                var song = PersonalSong();
                string key = song.Key;
                personalCurrent = personal.Listening.FirstOrDefault(t => t.Month == month && t.Key == key);
                if (personalCurrent == null)
                {
                    personalCurrent = song;
                    song.Month = month;
                    TrimHistory(date);
                    try{
                        var get=HostApiDelegates.Get<LibraryTag>(api.Library_GetFileTag);
                        string tag=get?.Invoke(song.File,(MetaDataType)64)??"";
                        if(tag.Length>0)song.Mood=tag.Split(';')[0].Trim().Substring(0,Math.Min(22,tag.Split(';')[0].Trim().Length));
                        else if(int.TryParse(get?.Invoke(song.File,(MetaDataType)41),out int pace)&&pace>=45&&pace<=220)song.Mood=pace<90?"Slow":pace<125?"Midtempo":"Fast";
                    }catch{}
                    personal.Listening.Add(song);
                }
            }
            var day = date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            if(day!=activeDay) { activeDay=day; TrimHistory(date); }
            personal.Days.TryGetValue(day,out long elapsed);
            if(personal.LifetimeMs==0){personal.LifetimeMs=personal.Days.Values.Sum();personal.LifetimePlays=personal.Listening.Sum(t=>(long)t.Plays);}
            personal.LifetimeMs+=delta;personal.Days[day]=elapsed+delta;
            personalCurrent.LastDay=day;
            personalCurrent.Milliseconds += delta;
            personalHeard = Math.Min(30000, personalHeard + (int)delta);
            if (!personalCounted && personalHeard >= (duration > 0 ? Math.Min(30000, duration / 2) : 30000))
            {
                personalCounted = true;
                personalCurrent.Plays++;personal.LifetimePlays++;
            }
            personalChanged = true;
        }

        private void TickPersonal()
        {
            if (parentPanel != null || controlStopped) return;
            LoadPersonal();
            DateTime now = DateTime.UtcNow;
            if (personalSleep != null) StepSleep(now);
            if (personal?.TrackListening == true)
                ListenPersonal(now.ToLocalTime(), (long)(Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency),
                    AudioPosition(), IsPlaybackActive());
            if (personalChanged && (now - personalLastSave).TotalSeconds >= 90) SavePersonal();
        }

        private void StopPersonal()
        {
            if (parentPanel != null) return;
            EndSleep(false);
            personalWindow?.Close();
            if (personalChanged) SavePersonal();
        }

        private void SaveFavouriteLyric()
        {
            if (parentPanel != null) { RootView.SaveFavouriteLyric(); return; }
            LoadPersonal();
            if (personalLocked || personal == null) { PersonalMessage("The local gallery is unavailable."); return; }
            int position = ReadPosition();
            int index = document == null ? -1 : FindActiveLine(position);
            if (string.IsNullOrEmpty(trackIdentity) || index < 0 || index >= document.Lines.Count ||
                !SignatureLayout.IsSeekable(document, document.Lines[index]) || position < document.Lines[index].StartMs)
            {
                PersonalMessage("Play a timed lyric line to save it here.");
                return;
            }
            var line = document.Lines[index];
            var item = PersonalSong();
            item.Position = (int)Math.Min(int.MaxValue, line.StartMs);
            item.Lyric = line.Text.Trim();
            item.LastDay = DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            if (personal.Favourites.Any(t => t.Key == item.Key && t.Position == item.Position && t.Lyric == item.Lyric))
            {
                PersonalMessage("This line is already in Favourites.");
                return;
            }
            personal.Favourites.Insert(0, item);
            if (SavePersonal()) PersonalMessage("Saved to Favourites  ·  " + item.Title);
            personalWindow?.RefreshFavourites();
        }

        private void OpenPersonalStudio()
        {
            if (parentPanel != null) { RootView.OpenPersonalStudio(); return; }
            if (controlStopped) return;
            LoadPersonal();
            if (personal == null) { Flash("Waiting for the MusicBee storage folder."); return; }
            if (personalWindow == null || personalWindow.IsDisposed)
            {
                personalWindow = new PersonalWindow(this);
                personalWindow.FormClosed += (s, e) => personalWindow = null;
                personalWindow.Show(FindForm());
            }
            else
            {
                personalWindow.WindowState = FormWindowState.Normal;
                personalWindow.Activate();
            }
        }

        private void StartSleep(int minutes)
        {
            if (singingVolume != null || singingPlayer != null || api.Player_GetPlayState == null ||
                api.Player_PlayPause == IntPtr.Zero)
            {
                PersonalMessage("Sleep needs MusicBee playback controls with instrumental mode off.");
                return;
            }
            if (personalSleep != null) EndSleep(false);
            DateTime now = DateTime.UtcNow;
            var fade = new SleepFade { Start = now, End = now.AddMinutes(minutes) };
            try
            {
                fade.Read = HostApiDelegates.Get<SingingGetVolumeDelegate>(api.Player_GetVolume);
                fade.Write = HostApiDelegates.Get<SingingSetVolumeDelegate>(api.Player_SetVolume);
            }
            catch { fade.Read = null; fade.Write = null; }
            personalSleep = fade;
            PersonalMessage(fade.Read == null ? "Only dimming and pausing are available in this session." :
                "Sleep starts now. Changing MusicBee volume during the fade cancels the timer.");
        }

        private void RedrawSleep()
        {
            Invalidate();
            if (immersiveControl != null && !immersiveControl.IsDisposed) immersiveControl.Invalidate();
            if (miniControl != null && !miniControl.IsDisposed) miniControl.Invalidate();
        }

        private void StepSleep(DateTime now)
        {
            SleepFade fade = personalSleep;
            if (fade == null) return;
            double seconds = (fade.End - now).TotalSeconds;
            double dim = Math.Max(0, Math.Min(1, 1 - seconds / Math.Max(1, (fade.End - fade.Start).TotalSeconds * .40)));
            if ((int)(dim * 212) != (int)(fade.Dim * 212)) { fade.Dim = dim; RedrawSleep(); }
            try
            {
                if (fade.OwnsVolume && Math.Abs(fade.Read() - fade.Written) > .002f)
                {
                    fade.OwnsVolume = false;
                    EndSleep(false);
                    PersonalMessage("Sleep cancelled. Your new MusicBee volume has been kept.");
                    return;
                }
                if (seconds <= 0) { EndSleep(true); return; }
                if (seconds > 60 || fade.Read == null || !IsPlaybackActive()) return;
                if (!fade.OwnsVolume)
                {
                    fade.Original = fade.Read();
                    if (!(fade.Original > 0 && fade.Original <= 1)) return;
                    fade.Written = fade.Original;
                }
                float next = (float)(fade.Original * seconds / 60.0);
                if (next >= fade.Written - .003f) return;
                if (!fade.Write(next)) throw new InvalidOperationException();
                fade.OwnsVolume = true;
                fade.Written = next;
                fade.Written = fade.Read(); // Hosts may round to integer percentage steps.
            }
            catch
            {
                EndSleep(false);
                PersonalMessage("Sleep cancelled. Check the MusicBee volume control.");
            }
        }

        private void EndSleep(bool pause)
        {
            SleepFade fade = personalSleep;
            if (fade == null) return;
            personalSleep = null;
            bool ok = true;
            try
            {
                if (pause && IsPlaybackActive())
                    ok = HostApiDelegates.Get<PlayerActionDelegate>(api.Player_PlayPause)();
            }
            catch { ok = false; }
            bool restored = true;
            try
            {
                if (fade.OwnsVolume && Math.Abs(fade.Read() - fade.Written) <= .002f)
                    restored = fade.Write(fade.Original);
            }
            catch { restored = false; }
            RedrawSleep();
            PersonalMessage(!restored ? "Sleep ended. Check your MusicBee volume." :
                !ok ? "MusicBee couldn’t pause." : pause ? "Sleep timer finished." : "Sleep timer cancelled.");
        }

        private void DrawSleepDim(Graphics graphics)
        {
            double dim = RootView.personalSleep?.Dim ?? 0;
            if (dim <= 0) return;
            using var shade = new SolidBrush(Color.FromArgb((int)(dim * 212), 3, 2, 9));
            graphics.FillRectangle(shade, ClientRectangle);
        }

        // MusicBee API v1 library and queue callbacks. Keep calls on the host UI
        // thread. The library cursor is consumed in short chunks by the form timer.
        private delegate bool LibraryAction(string value);
        private delegate string LibraryNext();
        private delegate string LibraryTag(string path, MetaDataType tag);

        private sealed class RadioSession
        {
            private readonly IntPtr queueLast;
            private readonly Random random = new Random();
            private readonly LibraryNext next;
            private readonly LibraryTag tag;
            private readonly Dictionary<string, PersonalItem> known;
            private readonly List<string> sample = new List<string>(), familiar = new List<string>();
            private readonly List<PersonalItem> pool = new List<PersonalItem>();
            private readonly string current, seedArtist, seedGenre;
            private readonly Dictionary<string, int> weights;
            public readonly List<PersonalItem> Picks = new List<PersonalItem>();
            private readonly HashSet<string> saved;
            private readonly RadioTaste taste;
            private readonly int mood,seedTempo;
            private static int Tempo(string value)=>double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out double bpm)&&bpm>=45&&bpm<=220?(int)Math.Round(bpm):0;
            internal static int Transition(int start,int end)=>start==0||end==0?0:Math.Max(-12,18-Math.Abs(start-end));
            internal static string Blend(int start,int end)=>start==0||end==0?"":Math.Abs(start-end)<=7?"7 s fade":Math.Abs(start-end)<=19?"4 s fade":"2 s fade";
            private int count, tagged;
            private bool reading = true;
            public int Scanned { get; private set; }
            public bool Done { get; private set; }
            public RadioSession(KaraokeLyricsControl owner,int selection)
            {
                var api = owner.api;
                queueLast = api.NowPlayingList_QueueLast;
                next = HostApiDelegates.Get<LibraryNext>(api.Library_QueryGetNextFile);
                try { tag = HostApiDelegates.Get<LibraryTag>(api.Library_GetFileTag); } catch { tag = null; }
                var data = owner.personal;
                taste = new RadioTaste(data,DateTime.Today);
                mood = selection;
                if(mood==11)random=new Random(DateTime.Today.DayOfYear+DateTime.Today.Year*400);
                saved = new HashSet<string>(data.Favourites.Select(t => t.File), StringComparer.OrdinalIgnoreCase);
                known = data.Listening.Concat(data.Favourites).Where(t => t.File.Length > 0)
                    .GroupBy(t => t.File, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);
                weights = data.Listening.Concat(data.Favourites).Where(t => t.Artist.Length != 0)
                    .GroupBy(t => t.Artist, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => (int)Math.Min(5, g.Sum(t => t.Lyric.Length > 0 ? 2L : t.Plays)), StringComparer.OrdinalIgnoreCase);
                current = LocalFile(owner.singingFileUrl);
                seedArtist = owner.artist ?? "";
                seedTempo=current==""?0:Tempo(Tag(current,(MetaDataType)41));
                seedGenre = current == "" ? "" : Tag(current, (MetaDataType)59);
                if (!HostApiDelegates.Get<LibraryAction>(api.Library_QueryFiles)("domain=Library")) throw new InvalidOperationException();
            }
            private string Tag(string file, MetaDataType field)
            {
                try { return tag?.Invoke(file, field)?.Trim() ?? ""; } catch { return ""; }
            }
            private void Sample(List<string> list, string file, int index, int limit)
            {
                if (list.Count < limit) list.Add(file);
                else { int slot = random.Next(index); if (slot < limit) list[slot] = file; }
            }
            public void Step()
            {
                if(Done)return;
                var time = Stopwatch.StartNew();
                while (reading && time.ElapsedMilliseconds < 7)
                {
                    string raw = next();
                    if (string.IsNullOrEmpty(raw) || ++Scanned > 250000) { reading = false; break; }
                    string file = LocalFile(raw);
                    if (file.Length == 0 || file.Equals(current, StringComparison.OrdinalIgnoreCase)) continue;
                    if(mood==5)
                    {
                        if(taste.Forgotten.Contains(file)) Sample(familiar,file,++count,160);
                    }
                    else if (known.ContainsKey(file)) Sample(familiar, file, ++count, 100);
                    else Sample(sample, file, Scanned, 320);
                }
                if (reading) return;
                while (tagged < familiar.Count + sample.Count && time.ElapsedMilliseconds < 7)
                {
                    string file = tagged < familiar.Count ? familiar[tagged] : sample[tagged - familiar.Count];
                    tagged++;
                    string title = Tag(file, MetaDataType.TrackTitle);
                    string artist = Tag(file, MetaDataType.Artist);
                    if (known.TryGetValue(file, out var history))
                    {
                        if (title.Length == 0) title = history.Title;
                        if (artist.Length == 0) artist = history.Artist;
                    }
                    if (title.Length == 0) title = Path.GetFileNameWithoutExtension(file);
                    if (artist.Length == 0) artist = Path.GetFileName(Path.GetDirectoryName(file)) ?? "";
                    string genre = Tag(file, (MetaDataType)59);
                    int score = weights.TryGetValue(artist, out var rank) ? rank : 0;
                    if (artist.Length > 0 && artist.Equals(seedArtist, StringComparison.OrdinalIgnoreCase)) score += 7;
                    if (genre.Length > 0 && genre.Equals(seedGenre, StringComparison.OrdinalIgnoreCase)) score += 5;
                    if (saved.Contains(file)) score += 4;
                    string reason = saved.Contains(file) ? "Saved lyric" : known.ContainsKey(file) ? "Familiar" : "Discovery";
                    int affinity=taste.Adjust(file);
                    string tempoTag=Tag(file,(MetaDataType)41);int bpm=Tempo(tempoTag);
                    if(mood==5) reason="Rediscovered";
                    else if(mood==10){
                        if(saved.Contains(file)||history?.Plays>1)continue;
                        score+=rank*2;reason="Deep cut";
                    }
                    else if(mood==11){score+=rank*2;reason="Daily mix";}
                    else if(mood>=6){
                        string tags=Tag(file,(MetaDataType)64);
                        int basis=mood==6?3:mood==7?2:mood==8?3:mood==14?2:4;
                        int match=RadioTaste.MoodMatch(basis,tags,genre,tempoTag,out string cue);
                        if(mood==13 && System.Text.RegularExpressions.Regex.IsMatch(tags,"sad|grief|heartbreak|melanchol",System.Text.RegularExpressions.RegexOptions.IgnoreCase))match+=42;
                        int target=mood==6?102:mood==7?151:mood==8?128:mood==12?110:mood==13?79:mood==14?136:75;
                        int tempoScore=bpm>0?Math.Max(0,30-Math.Abs(target-bpm)):0;
                        if(match+tempoScore==0)continue;
                        score+=match/2+tempoScore;reason=tempoScore>0?bpm+" BPM":cue;
                    }
                    else if(mood>0)
                    {
                        int match=RadioTaste.MoodMatch(mood,Tag(file,(MetaDataType)64),genre,tempoTag,out string cue);
                        // Mood playlists must contain a positive metadata match.
                        if(match==0) continue;
                        score+=match;
                        reason=cue;
                    }
                    pool.Add(new PersonalItem { Artist = artist, Title = title, File = file, Affinity = score+affinity,Reason=reason,Bpm=bpm });
                }
                if (tagged < familiar.Count + sample.Count) return;
                var choices = pool.GroupBy(t => t.File, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
                while (choices.Count > 0 && Picks.Count < 12)
                {
                    bool discover = (mood==0||mood==11) && Picks.Count % 3 == 2;
                    int previous=Picks.LastOrDefault()?.Bpm??seedTempo;
                    var pick = choices.OrderByDescending(t => t.Affinity + Transition(previous,t.Bpm) + random.NextDouble() * 4 +
                        (discover && !known.ContainsKey(t.File) ? 12 : 0) -
                        (Picks.LastOrDefault()?.Artist == t.Artist ? 30 : 0) -
                        4 * Picks.Count(p => p.Artist == t.Artist)).First();
                    string fade=Blend(previous,pick.Bpm);
                    if(fade!="")pick.Reason=pick.Bpm+" BPM · "+fade;
                    Picks.Add(pick);
                    choices.Remove(pick);
                }
                Done = true;
            }
            public int Append()
            {
                int added = 0;
                try
                {
                    var queue = HostApiDelegates.Get<LibraryAction>(queueLast);
                    while (Picks.Count > 0 && queue(Picks[0].File)) { added++; Picks.RemoveAt(0); }
                }
                catch { }
                return added;
            }
        }

        private sealed partial class PersonalWindow : Form
        {
            private readonly KaraokeLyricsControl view;
            private readonly Panel body;
            private readonly Label status;
            private readonly Timer pulse = new Timer { Interval = 30 };
            private readonly Button[] tabs = new Button[4];
            private readonly string[] names = { "Radio", "Wrapped", "Favourites", "Sleep" };
            private readonly string[] titles = { "Shadow Garden Radio", "Your month in music", "Favourite lyrics", "Sleep timer" };
            private readonly Color ink, paper, surface, accent, quiet, gold;
            private readonly Font heading, emph, small, large;
            private readonly float scale;
            private int page, seconds = -1;
            private DateTime month = DateTime.Today;
            private RadioSession radio;
            private ListBox rows;
            private Button mix, queue, jump, export;
            private ComboBox mode;
            private int mood;
            private TextBox search;
            private Label timerLabel, stats;
            private readonly int[] times = { 5, 15, 30, 45, 60, 90 };
            private int U(int n) => (int)Math.Round(n * scale);
            private Rectangle Box(int x, int y, int w, int h) => new Rectangle(U(x), U(y), U(w), U(h));
            private T Add<T>(Control parent, T c, int x, int y, int w, int h) where T : Control
            {
                c.Bounds = Box(x, y, w, h);
                parent.Controls.Add(c);
                return c;
            }
            private Label LabelAt(string text, int x, int y, int width, int h = 26, Font font = null, Color? color = null)
            {
                return Add(body, new Label { Text = text, UseMnemonic = false, ForeColor = color ?? quiet,
                    AutoEllipsis = true, Font = font ?? Font, TextAlign = ContentAlignment.MiddleLeft }, x, y, width, h);
            }
            private Button ActionAt(string text, int x, int y, int width, Action action, bool primary = false, Control parent = null)
            {
                var b = Add(parent ?? body, new Button { Text = text, UseMnemonic = false, FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand, Font = emph, BackColor = primary ? accent : surface,
                    ForeColor = primary ? ink : paper }, x, y, width, 36);
                b.FlatAppearance.BorderSize = 0;
                b.Click += (s, e) => action();
                return b;
            }
            public PersonalWindow(KaraokeLyricsControl owner)
            {
                view = owner;
                ink = Color.FromArgb(13, 10, 22);
                paper = Color.FromArgb(248, 244, 255);
                surface = Color.FromArgb(38, 29, 57);
                accent = Color.FromArgb(203, 167, 255);
                quiet = Color.FromArgb(196, 183, 217);
                gold = Color.FromArgb(247, 215, 162);
                Text = "Personal studio  ·  Shadow Garden";
                StartPosition = FormStartPosition.CenterParent;
                AutoScaleMode = AutoScaleMode.None;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                ShowInTaskbar = false;
                MinimizeBox = MaximizeBox = false;
                DoubleBuffered = true;
                BackColor = ink;
                ForeColor = paper;
                using (var g = CreateGraphics()) scale = Math.Max(1, g.DpiX / 96f);
                Font = new Font("Segoe UI", 10f);
                heading = new Font("Segoe UI Semibold", 22f);
                emph = new Font("Segoe UI Semibold", 10f);
                small = new Font("Segoe UI Semibold", 9f);
                large = new Font("Segoe UI Light", 42f);
                var screen = Screen.FromControl(owner).WorkingArea;
                AutoScroll = true;
                AutoScrollMinSize = new Size(U(682),U(528));
                ClientSize = new Size(Math.Min(U(682),Math.Max(260,screen.Width-42)), Math.Min(U(528),Math.Max(228,screen.Height-70)));
                for (int i = 0; i < names.Length; ++i)
                {
                    int selected = i;
                    tabs[i] = ActionAt(names[i], 26 + i * 159, 98, 153, () => ShowPage(selected), false, this);
                }
                body = Add(this, new Panel(), 26, 151, 630, 331);
                status = Add(this, new Label { Text = owner.personalNotice, UseMnemonic = false, Font = small,
                    ForeColor = gold, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft }, 26, 486, 630, 28);
                KeyPreview = true;
                KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
                ShowPage(0);
                pulse.Tick += (s, e) => UpdatePage();
                pulse.Start();
            }
            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    pulse.Dispose();
                    heading?.Dispose(); emph?.Dispose(); small?.Dispose(); large?.Dispose();
                    Font?.Dispose();
                }
                base.Dispose(disposing);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                var g = e.Graphics;
                g.TranslateTransform(AutoScrollPosition.X,AutoScrollPosition.Y);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var wash = new LinearGradientBrush(Box(0,0,682,91), ink, Color.FromArgb(46,25,74), 0f))
                    g.FillRectangle(wash, Box(0,0,682,91));
                using var sheen = new SolidBrush(gold);
                using var shade = new SolidBrush(Color.FromArgb(44,25,72));
                using var white = new SolidBrush(paper);
                g.DrawString("S H A D O W    G A R D E N     /     P E R S O N A L", small, sheen, U(24), U(15));
                g.DrawString(titles[page], heading, white, U(21), U(34));
                var state = g.Save();
                g.SetClip(Box(418, 0, 264, 91));
                g.TranslateTransform(U(570), U(44));
                g.RotateTransform(-17);
                for (int i = 0; i < 10; i++)
                {
                    using var orbit = new Pen(Color.FromArgb(125 - 10*i, accent), scale);
                    int a = 55 + i * 12, b = 17 + i * 5;
                    g.DrawEllipse(orbit, Box(-a,-b,2*a,2*b));
                }
                g.FillEllipse(sheen, Box(-24,-24,48,48));
                g.FillEllipse(shade, Box(-12,-29,46,46));
                g.FillEllipse(sheen, Box(-85,9,6,6));
                g.FillEllipse(white, Box(63,-14,4,4));
                g.Restore(state);
            }
            public void Notify(string value) => status.Text = value;
            private void ShowPage(int which)
            {
                page = which;
                body.SuspendLayout();
                while (body.Controls.Count != 0) body.Controls[0].Dispose();
                for (int i = 0; i < 4; i++)
                {
                    tabs[i].BackColor = i == page ? accent : surface;
                    tabs[i].ForeColor = i == page ? ink : paper;
                }
                status.Text = view.personalLocked ? view.personalNotice : "";
                if (page == 0) RadioPage();
                if (page == 1) WrappedPage();
                if (page == 2) FavouritePage();
                if (page == 3) SleepPage();
                body.ResumeLayout();
                Invalidate();
            }

            private ListBox ListAt(int y, int height, string empty)
            {
                var list = Add(body, new ListBox { BorderStyle = BorderStyle.None,
                    DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = U(53), IntegralHeight = false,
                    BackColor = Color.FromArgb(23,17,36), ForeColor = paper, AccessibleName = titles[page] }, 0,y,630,height);
                list.DrawItem += (s,e) =>
                {
                    if (e.Index < 0 || e.Index >= list.Items.Count) return;
                    var item = list.Items[e.Index] as PersonalItem;
                    bool selected = (e.State & DrawItemState.Selected) != 0;
                    using var bg = new SolidBrush(selected ? Color.FromArgb(64,41,93) : list.BackColor);
                    e.Graphics.FillRectangle(bg,e.Bounds);
                    int w = e.Bounds.Width, y0 = e.Bounds.Y;
                    void Draw(string value, int x, int dy, int width, Color c, Font font)
                    {
                        TextRenderer.DrawText(e.Graphics, value, font, new Rectangle(U(x), y0+U(dy), width,U(23)), c,
                            TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter);
                    }
                    if (item == null) { Draw(empty,13,13,w-U(26),quiet,Font); return; }
                    Draw(page == 2 ? StudioTools.Clock(item.Position) : (e.Index+1).ToString("00"), 11,13,U(55),gold,small);
                    string name = item.Title.Length > 0 ? item.Title : "Untitled";
                    int lineWidth = w-U(page == 1 ? 219 : page==0?205:85);
                    Draw(page == 2 ? item.Lyric : name, 68,4,lineWidth,paper,emph);
                    string by = item.Artist.Length > 0 ? item.Artist : "Unknown artist";
                    string info = page == 2 ? name + "   ·   " + by : by;
                    if(page==1 && !string.IsNullOrWhiteSpace(item.Mood))info+="   ·   "+item.Mood;
                    if (page == 1) info += "   ·   " + StudioTools.Clock(item.Milliseconds) + " listened   ·   " + item.Plays + (item.Plays == 1 ? " play" : " plays");
                    Draw(info,68,26,lineWidth,quiet,small);
                    if(page==0) Draw(item.Reason??"",454,13,U(139),accent,small);
                    if (page == 1 && list.Items[0] is PersonalItem top && top.Milliseconds > 0)
                    {
                        double fraction = Math.Min(1, (double)item.Milliseconds / top.Milliseconds);
                        using var rail = new SolidBrush(surface);
                        using var fill = new SolidBrush(e.Index == 0 ? gold : accent);
                        e.Graphics.FillRectangle(rail, w-U(137), y0+U(24), U(116), U(5));
                        e.Graphics.FillRectangle(fill, w-U(137), y0+U(24), Math.Max(1,(int)(U(116)*fraction)), U(5));
                    }
                };
                return list;
            }
            private void Fill(IEnumerable<PersonalItem> source)
            {
                rows.BeginUpdate();
                rows.Items.Clear();
                foreach (var item in source) rows.Items.Add(item);
                if (rows.Items.Count == 0) rows.Items.Add("");
                else rows.SelectedIndex = 0;
                rows.EndUpdate();
            }
            public void Wrapped33()=>ShowPage(1);
            public string QueuePreview()=>radio?.Done==true?string.Join("\n",radio.Picks.Take(4).Select(t=>t.Title+"   ·   "+t.Artist)):"";
            public void PhoneMix(string command){
                if(command=="mix"){
                    if(radio!=null&&!radio.Done)return;
                    if(page!=0)ShowPage(0);
                    mix.PerformClick();return;
                }
                if(radio?.Done!=true||radio.Picks.Count==0)return;
                if(command=="rotate"){var t=radio.Picks[0];radio.Picks.RemoveAt(0);radio.Picks.Add(t);}
                if(command=="skipmix")radio.Picks.RemoveAt(0);
                if(command=="append")radio.Append();
                if(page==0)ShowMix();
            }
            private void RadioPage()
            {
                mode=Add(body,new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,
                    AccessibleName="Radio style",ForeColor=paper,BackColor=surface,Font=emph },0,4,174,31);
                mode.Items.AddRange(new[]{"For you","Chill","Energy","Focus","After dark","Rediscover","Morning","Gym","Gaming","Night","Deep cuts","Daily mix","Night drive","Heartbreak","Party"});
                mode.SelectedIndex=mood;
                Label prompt=LabelAt(MixPrompt(mood),189,0,284,37,small);
                ActionAt("Key + BPM",486,0,144,Match33);
                mode.SelectedIndexChanged+=delegate {
                    mood=mode.SelectedIndex;
                    prompt.Text=MixPrompt(mood);
                    radio=null; Notify(""); ShowMix();
                };
                rows = ListAt(43,212,"Build a mix to preview the track list. Nothing plays automatically.");
                mix = ActionAt("Build a mix",0,285,145, () =>
                {
                    try
                    {
                        radio = new RadioSession(view,mood);
                        ShowMix();
                    }
                    catch { Notify("MusicBee’s library query isn’t available. Check that your library has local tracks."); }
                },true);
                ActionAt("Remove track",158,285,150, () =>
                {
                    if (radio?.Done == true && rows.SelectedItem is PersonalItem song) { radio.Picks.Remove(song); ShowMix(); }
                });
                export = ActionAt("Save playlist",321,285,128,SavePlaylist);
                queue = ActionAt("Add to queue",461,285,169, () =>
                {
                    if (radio?.Done != true) return;
                    int added = radio.Append();
                    ShowMix();
                    Notify(added + " added to the end of Now Playing." + (radio.Picks.Count > 0 ? " Remaining tracks weren’t queued." : ""));
                });
                ShowMix();
            }
            private void ShowMix()
            {
                var api = view.api;
                queue.Enabled = radio?.Done == true && radio.Picks.Count > 0 && api.NowPlayingList_QueueLast != IntPtr.Zero;
                mode.Enabled=mix.Enabled = radio == null || radio.Done;
                export.Enabled=radio?.Done == true && radio.Picks.Count>0;
                mix.Text = mix.Enabled ? (radio == null ? "Build a mix" : "New mix") : "Building…";
                Fill(radio?.Picks ?? new List<PersonalItem>());
                if(radio?.Done==true && radio.Picks.Count==0)
                    Notify(mood==5?"No older favourites found. Rediscover looks back at least 45 days." :
                        mood==0?"No local tracks found.":"No matches in this sample. Try another mix or check your music tags.");
                else if (radio?.Done == true)
                    Notify(api.NowPlayingList_QueueLast == IntPtr.Zero ? "Mix ready. Save a playlist to use it with this player." :
                        radio.Picks.Count + (radio.Picks.Count == 1 ? " track" : " tracks") + " ready   ·   " + radio.Scanned.ToString("N0") + " library entries scanned.");
            }
            private void WrappedPage()
            {
                ActionAt("Previous",0,0,98, () => { month = month.AddMonths(-1); ShowPage(1); }).Visible =
                    string.CompareOrdinal(MonthOf(month), MonthOf(DateTime.Today.AddMonths(-11))) > 0;
                LabelAt(month.ToString("MMMM yyyy"),111,4,170,28,emph,paper);
                ActionAt("Next",270,0,85, () => { month = month.AddMonths(1); ShowPage(1); }).Visible = MonthOf(month) != MonthOf(DateTime.Today);
                ActionAt(view.personal.TrackListening ? "Pause tracking" : "Enable local tracking",415,0,215, () =>
                {
                    view.personal.TrackListening = !view.personal.TrackListening;
                    view.ResetListening();
                    bool ok = view.SavePersonal();
                    ShowPage(1);
                    if (!ok) Notify(view.personalNotice);
                }, !view.personal.TrackListening).Enabled = !view.personalLocked;
                stats = LabelAt("",0,46,630,58,emph,gold);
                rows = ListAt(114,160,"Play music with local tracking enabled to see this month’s top songs.");
                ActionAt("Year in music",0,284,145,()=>OpenYear(0),true);
                ActionAt("Heatmap",155,284,108,()=>OpenYear(2));
                ActionAt("Achievements",273,284,145,()=>OpenYear(3));
                LabelAt("Local only   ·   12 months\r\nIncludes early track changes",432,278,198,47,small);
                if(!view.personalLocked) Notify("Plays count after 30 seconds or half the song. Pausing tracking stops all new listening stats.");
                RefreshStats();
            }
            private void RefreshStats()
            {
                string id = MonthOf(month);
                var songs = view.personal.Listening.Where(t => t.Month == id).OrderByDescending(t => t.Milliseconds).ToList();
                TimeSpan time = TimeSpan.FromMilliseconds(songs.Sum(t => t.Milliseconds));
                var top = songs.Where(t => t.Artist.Length > 0).GroupBy(t => t.Artist,StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(g => g.Sum(t => t.Milliseconds)).FirstOrDefault();
                long plays = songs.Sum(t => (long)t.Plays);
                stats.Text = (int)time.TotalHours + " h  " + time.Minutes + " min  " + time.Seconds + " s     /     " +
                    plays + (plays == 1 ? " play" : " plays") + "     /     " + songs.Count + (songs.Count == 1 ? " track\r\n" : " tracks\r\n") +
                    (top == null ? "Top artist will appear here" : "Top artist   ·   " + top.Key);
                int index = rows.SelectedIndex, first = rows.TopIndex;
                Fill(songs);
                if (index >= 0 && index < rows.Items.Count) rows.SelectedIndex = index;
                if (first >= 0 && first < rows.Items.Count) rows.TopIndex = first;
            }
            internal void Favourites35(){ShowPage(2);}
            private void FavouritePage()
            {
                LabelAt("Search",0,0,65,32,emph);
                search = Add(body,new TextBox { BackColor = surface, ForeColor = paper, AccessibleName = "Search lyrics, artist or song",
                    BorderStyle = BorderStyle.FixedSingle, Font = Font },70,4,560,34);
                search.TextChanged += (s,e) => RefreshFavourites();
                rows = ListAt(45,224,"No matching lyrics. Save a timed line or try another song, artist or phrase.");
                ActionAt("Save current line",0,284,165,view.SaveFavouriteLyric,true);
                jump = ActionAt("Jump to line",178,284,128,Jump);
                ActionAt("Remove",523,284,107,() =>
                {
                    if (rows.SelectedItem is PersonalItem item)
                    {
                        view.personal.Favourites.Remove(item);
                        if (view.SavePersonal()) Notify("Removed this line from Favourites.");
                        RefreshFavourites();
                    }
                });
                rows.SelectedIndexChanged += (s,e) => jump.Enabled = rows.SelectedItem is PersonalItem;
                rows.DoubleClick += (s,e) => Jump();
                RefreshFavourites();
                if (!view.personalLocked) Notify("Search lyrics, artist or title. Jump to a saved line when its track is loaded.");
            }
            private void Jump()
            {
                if (!(rows.SelectedItem is PersonalItem song)) return;
                if (song.Key != view.PersonalSong().Key || view.trackIdentity.Length == 0) { Notify("Load " + song.Title + " in MusicBee to jump to this line."); return; }
                if (view.SeekAudio(Math.Max(0, song.Position - view.lyricOffsetMs)))
                {
                    view.FollowAfterJump();
                    Notify("Jumped to " + StudioTools.Clock(song.Position) + "   ·   " + song.Title);
                }
                else Notify("MusicBee couldn’t seek to this line.");
            }
            public void RefreshFavourites()
            {
                if (page != 2 || IsDisposed) return;
                string query = search.Text.Trim();
                var comparer = CultureInfo.CurrentCulture.CompareInfo;
                Fill(view.personal.Favourites.Where(t => query == "" ||
                    comparer.IndexOf(t.Lyric + " " + t.Title + " " + t.Artist,query, CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace) >= 0));
                jump.Enabled = rows.SelectedItem is PersonalItem;
            }
            private void SleepPage()
            {
                LabelAt("PAUSE AFTER",0,0,630,25,small,gold);
                for (int i = 0; i < times.Length; i++)
                {
                    int minutes = times[i];
                    ActionAt(minutes + " min",i*106,36,100,() => { view.StartSleep(minutes); RefreshSleep(); });
                }
                timerLabel = LabelAt("",0,80,630,94,large,paper);
                LabelAt("The lyrics gradually dim, then MusicBee fades over the last minute.\r\nWhen playback pauses, your original MusicBee volume is restored.\r\nKeep the Shadow Garden panel loaded. You can close this window.",0,175,630,89);
                ActionAt("Cancel timer",0,284,150,() => { view.EndSleep(false); RefreshSleep(); },true);
                RefreshSleep();
            }
            private void RefreshSleep()
            {
                var fade = view.personalSleep;
                timerLabel.Text = fade == null ? "Timer off" : StudioTools.Clock((long)(fade.End - DateTime.UtcNow).TotalMilliseconds + 999);
            }
            private void UpdatePage()
            {
                if (radio != null && !radio.Done)
                {
                    try
                    {
                        radio.Step();
                        if (page == 0)
                        {
                            if (radio.Done) ShowMix();
                            else Notify("Building your session   ·   " + radio.Scanned.ToString("N0") + " entries scanned");
                        }
                    }
                    catch
                    {
                        radio = null;
                        if (page == 0) { ShowMix(); Notify("MusicBee couldn’t finish reading the library."); }
                    }
                }
                int now = Environment.TickCount / 1000;
                if (seconds != now)
                {
                    seconds = now;
                    if (page == 1 && view.personal.TrackListening && now%5==0) RefreshStats();
                    if (page == 3) RefreshSleep();
                }
            }
        }
    }
}

