using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace MusicBeePlugin;

public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private SyncedVideoWindow syncedVideo;
        private int syncRequest;
        private bool syncLookup;

        private void OnSyncTrackChanged()
        {
            if (syncedVideo != null && !syncedVideo.IsDisposed && syncedVideo.Follow)
                syncedVideo.TrackChanged();
            else StopSyncedVideo();
        }

        private void StopSyncedVideo()
        {
            ++syncRequest;
            syncLookup = false;
            var window = syncedVideo;
            syncedVideo = null;
            if (window == null || window.IsDisposed) return;
            try { window.Close(); } catch (Exception) { window.Dispose(); }
        }

        private static bool IsLocalSyncPath(string file)
        {
            if (string.IsNullOrWhiteSpace(file) || file.Length < 3 || file[1] != ':' ||
                (file[2] != '\\' && file[2] != '/') || file.IndexOf(':', 2) != -1) return false;
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(file));
                return drive.DriveType == DriveType.Fixed || drive.DriveType == DriveType.Removable ||
                    drive.DriveType == DriveType.CDRom || drive.DriveType == DriveType.Ram;
            }
            catch (Exception) { return false; }
        }

        private static bool IsLocalSyncVideo(string file)
        {
            if (!IsLocalSyncPath(file)) return false;
            string ext = Path.GetExtension(file).ToLowerInvariant();
            return (ext == ".mp4" || ext == ".webm" || ext == ".m4v" || ext == ".mov") &&
                File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0;
        }

        private static string FindSyncVideo(string storage, string performer, string song)
        {
            string folder = ReadVideoFolder(storage);
            string match = IsLocalSyncPath(folder) ? VideoMatch.Find(folder, performer, song) : null;
            if(!IsLocalSyncVideo(match)&&Juice(performer)&&Directory.Exists(Video999))match=VideoMatch.Find(Video999,"Juice WRLD",song);
            return IsLocalSyncVideo(match) ? Path.GetFullPath(match) : null;
        }

        private void WatchInSync() => OpenSync(false);
        private void WatchAuto() => OpenSync(true);

        private async void OpenSync(bool follow)
        {
            if (parentPanel != null) { RootView.OpenSync(follow); return; }
            if (controlStopped || syncLookup) return;
            if (syncedVideo != null && !syncedVideo.IsDisposed)
            {
                if (follow && !syncedVideo.Follow) syncedVideo.ToggleAuto();
                if (syncedVideo.WindowState == FormWindowState.Minimized) syncedVideo.WindowState = FormWindowState.Normal;
                syncedVideo.Activate();
                return;
            }
            string song = title, performer = artist, track = trackIdentity, storage = settingsFolder;
            if (string.IsNullOrWhiteSpace(song) || api.Player_GetPosition == null || api.Player_GetPlayState == null)
            { Flash("Select a track in MusicBee first."); return; }
            int request = ++syncRequest;
            bool SessionOpen() => !controlStopped && !IsDisposed && request == syncRequest;
            bool Current() => SessionOpen() && trackIdentity == track && song == title && performer == artist;
            syncLookup = true;
            try
            {
                string match = null;
                if (!follow)
                {
                    Flash("Looking for a local video…");
                    match = await Task.Run(() => FindSyncVideo(storage, performer, song));
                    if (!Current()) return;
                    TrackCheckRequested?.Invoke(this, EventArgs.Empty);
                    if (!Current()) return;
                    if (match == null)
                    {
                        using var picker = new OpenFileDialog { Title = "Choose a local video for this song",
                            Filter = "Local videos|*.mp4;*.m4v;*.webm;*.mov", CheckFileExists = true,
                            RestoreDirectory = true, Multiselect = false };
                        if (picker.ShowDialog(FindForm()) != DialogResult.OK || !Current()) return;
                        match = picker.FileName;
                        TrackCheckRequested?.Invoke(this, EventArgs.Empty);
                        if (!Current()) return;
                    }
                    if (!IsLocalSyncVideo(match)) { Flash("Choose a local MP4, WebM, M4V or MOV file."); return; }
                    match = Path.GetFullPath(match);
                }
                var window = new SyncedVideoWindow(this, match, SessionOpen);
                if (follow) window.ToggleAuto();
                syncedVideo = window;
                window.FormClosed += delegate { if (syncedVideo == window) syncedVideo = null; };
                var host = FindForm();
                if (host == null || host.IsDisposed) window.Show(); else window.Show(host);
            }
            catch (Exception)
            {
                if (SessionOpen()) { StopSyncedVideo(); Flash("The synced video could not open."); }
            }
            finally { if (request == syncRequest) syncLookup = false; }
        }

        private string SyncCaption(int audioMs)
        {
            if (RootView.memoryMode || document == null || !document.IsSynced) return "";
            long t = (long)audioMs + lyricOffsetMs;
            int row = LyricTimeline.ActiveLine(document, t);
            if (row < 0 || row >= document.Lines.Count) return "";
            var line = document.Lines[row];
            if (!SignatureLayout.IsSeekable(document, line) || t < LyricTimeline.VocalStart(line)) return "";
            long end = LyricTimeline.VocalEnd(line);
            return end > line.StartMs && t >= end ? "" : line.Text;
        }

        // Loaded only on demand. A missing video companion cannot prevent MusicBee from loading lyrics.
        private sealed class SyncedVideoWindow : Form
        {
            private readonly KaraokeLyricsControl owner;
            private string file, offsetPath, mappedFolder, clipUrl;
            private readonly Func<bool> current;
            private readonly Timer timer = new Timer { Interval = 120 };
            private readonly Label status;
            private readonly Panel bar;
            private readonly Button back, reset, forward, captions, expand, play, auto;
            private readonly JavaScriptSerializer json = new JavaScriptSerializer();
            private object core;
            private MethodInfo execute;
            private bool busy, closed, full, showCaptions = true;
            private int offset, generation, artworkGeneration = -1;
            private Bitmap lastArtwork;
            private DateTime findAfter, lastActivity;
            private Point pointer;
            private bool findPending, finding;
            public bool Follow { get; private set; }
            private Rectangle priorBounds;
            private FormWindowState priorState;
            private DateTime started;
            private const string MediaHost = "video.shadowgarden.invalid";

            public SyncedVideoWindow(KaraokeLyricsControl owner, string file, Func<bool> current)
            {
                this.owner = owner; this.current = current;
                Text = "Shadow Garden   /   " + owner.title + "   ·   " + owner.artist;
                StartPosition = FormStartPosition.CenterParent;
                BackColor = Color.Black;
                Font = new Font("Segoe UI", 10f);
                KeyPreview = true;
                var area = Screen.FromControl(owner).WorkingArea;
                MinimumSize = new Size(640, 360);
                ClientSize = new Size(Math.Min(1056, area.Width - 48), Math.Min(658, area.Height - 70));
                bar = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = Color.FromArgb(19,15,29) };
                var actions = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 508, Padding = new Padding(0,9,0,0), WrapContents = false };
                Button ActionButton(string label, int width, string name, Action action)
                {
                    var b = new Button { Text = label, Width = width, Height = 34, FlatStyle = FlatStyle.Flat,
                        BackColor = Color.FromArgb(44,34,62), ForeColor = Color.FromArgb(241,229,255), AccessibleName = name };
                    b.FlatAppearance.BorderSize = 0;
                    b.Click += delegate { RevealControls(); action(); };
                    actions.Controls.Add(b);
                    return b;
                }
                play = ActionButton("Play", 64, "Play or pause MusicBee", () => { if (current()) owner.PlaybackAction("play"); });
                back = ActionButton("−", 35, "Move video back 250 ms, Shift for 1 second", () => Nudge(-1));
                reset = ActionButton("0.00 s", 89, "Reset video offset", () => Adjust(0));
                forward = ActionButton("+", 35, "Advance video 250 ms, Shift for 1 second", () => Nudge(1));
                captions = ActionButton("CC on", 69, "Toggle lyric captions", ToggleCaptions);
                auto = ActionButton("Auto off", 83, "Follow songs with local videos or artwork (A)", ToggleAuto);
                expand = ActionButton("Full", 72, "Toggle fullscreen (F11)", ToggleFull);
                status = new Label { Text = "Opening local video…", Dock = DockStyle.Fill, ForeColor = Color.FromArgb(214,193,252),
                    TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(14,0,0,0), AutoEllipsis = true };
                bar.Controls.Add(status); bar.Controls.Add(actions); Controls.Add(bar);
                SetFile(file);
                timer.Tick += UpdateVideo;
                Shown += StartBrowser;
            }

            public void ToggleAuto()
            {
                Follow = !Follow;
                auto.Text = Follow ? "Auto on" : "Auto off";
                auto.BackColor = Follow ? Color.FromArgb(101,63,153) : Color.FromArgb(44,34,62);
                if (file == null) TrackChanged();
            }

            public void TrackChanged()
            {
                // The host updates metadata and artwork after notifying us. Read both on a later tick.
                ++generation;
                SetFile(null);
                findPending = Follow;
                findAfter = DateTime.UtcNow.AddMilliseconds(350);
            }

            private async void FindNext()
            {
                findPending = false;
                int request = generation;
                string song = owner.title, artist = owner.artist, key = owner.trackIdentity, storage = owner.settingsFolder;
                if (string.IsNullOrWhiteSpace(song) || string.IsNullOrEmpty(key)) return;
                finding = true;
                try
                {
                    string match = await Task.Run(() => FindSyncVideo(storage, artist, song));
                    if (closed || !current() || request != generation || !Follow) return;
                    if (key != owner.trackIdentity || artist != owner.artist || song != owner.title)
                    { TrackChanged(); return; }
                    if (match != null) SetFile(match);
                }
                catch (Exception) { /* An inaccessible folder is equivalent to no local match. */ }
                finally { finding = false; }
            }

            private void SetFile(string path)
            {
                file = path;
                offset = 0;
                offsetPath = clipUrl = null;
                if (file != null && !string.IsNullOrWhiteSpace(owner.settingsFolder))
                {
                    try
                    {
                        using var sha = SHA256.Create();
                        string key = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(
                            Path.GetFullPath(file).ToUpperInvariant()))).Replace("-", "");
                        offsetPath = Path.Combine(owner.settingsFolder, "video-offsets", key + ".txt");
                        var saved = new FileInfo(offsetPath);
                        if (saved.Exists && saved.Length < 64 &&
                            int.TryParse(File.ReadAllText(offsetPath), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                            && value >= -60000 && value <= 60000) offset = value;
                    }
                    catch (Exception) { /* Video playback is independent of the preferences cache. */ }
                }
                back.Enabled = reset.Enabled = forward.Enabled = file != null;
                UpdateOffsetText();
            }

            private void UpdateOffsetText() =>
                reset.Text = (offset / 1000.0).ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture) + " s";

            private void ToggleCaptions()
            {
                showCaptions = !showCaptions;
                captions.Text = showCaptions ? "CC on" : "CC off";
            }

            private void Nudge(int direction) => Adjust(direction * ((ModifierKeys & Keys.Shift) == 0 ? 1 : 4));

            private void Adjust(int steps)
            {
                if (file == null) return;
                offset = steps == 0 ? 0 : Math.Max(-60000, Math.Min(60000, offset + steps * 250));
                UpdateOffsetText();
                if (offsetPath == null) return;
                try { SingingTools.WriteAtomic(offsetPath, offset.ToString(CultureInfo.InvariantCulture)); }
                catch (Exception) { owner.Flash("Video offset applied for this session only."); }
            }

            private void RevealControls()
            {
                pointer = MousePosition;
                lastActivity = DateTime.UtcNow;
                bar.Visible = true;
            }

            private void UpdateControls()
            {
                if (!full) return;
                Point position = MousePosition;
                if (!owner.fullscreenAutoHide || (position != pointer && Bounds.Contains(position))) RevealControls();
                else if ((DateTime.UtcNow - lastActivity).TotalSeconds >= 2.5) bar.Visible = false;
            }

            private void ToggleFull()
            {
                if (!full)
                {
                    var screen = Screen.FromControl(this);
                    priorState = WindowState;
                    priorBounds = priorState == FormWindowState.Normal ? Bounds : RestoreBounds;
                    WindowState = FormWindowState.Normal;
                    FormBorderStyle = FormBorderStyle.None;
                    Bounds = screen.Bounds;
                }
                else
                {
                    FormBorderStyle = FormBorderStyle.Sizable;
                    Bounds = priorBounds;
                    WindowState = priorState;
                }
                full = !full; expand.Text = full ? "Exit" : "Full";
                RevealControls();
            }

            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                if (full) RevealControls();
                if (keyData == Keys.A) { ToggleAuto(); return true; }
                if (keyData == Keys.C) { ToggleCaptions(); return true; }
                if (keyData == Keys.F11 || (keyData == Keys.Escape && full)) { ToggleFull(); return true; }
                if (keyData == Keys.Escape) { Close(); return true; }
                return base.ProcessCmdKey(ref msg, keyData);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && !closed)
                {
                    closed = true;
                    timer.Dispose();
                    core = null;
                }
                base.Dispose(disposing);
            }

            private static void Set(object target, string name, object value) =>
                target.GetType().GetProperty(name).SetValue(target, value, null);

            private async void StartBrowser(object sender, EventArgs args)
            {
                try
                {
                    var dir = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "ShadowGardenVideo");
                    var sdk = Assembly.LoadFrom(Path.Combine(dir, "Microsoft.Web.WebView2.Core.dll"));
                    var forms = Assembly.LoadFrom(Path.Combine(dir, "Microsoft.Web.WebView2.WinForms.dll"));
                    var companion = Assembly.LoadFrom(Path.Combine(dir, "ShadowGardenVideo.dll"));
                    var envType = sdk.GetType("Microsoft.Web.WebView2.Core.CoreWebView2Environment", true);
                    var browserType = forms.GetType("Microsoft.Web.WebView2.WinForms.WebView2", true);
                    Control browser;
                    // .NET Framework can report a null requesting assembly during reflection calls.
                    int uiThread = Environment.CurrentManagedThreadId;
                    ResolveEventHandler bind = (s, e) => e.Name == sdk.FullName &&
                        Environment.CurrentManagedThreadId == uiThread ? sdk : null;
                    AppDomain.CurrentDomain.AssemblyResolve += bind;
                    try
                    {
                        var host = companion.GetType("ShadowGarden.Video.VideoHost", true);
                        host.GetMethod("ConfigureLoader", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
                        browser = (Control)Activator.CreateInstance(browserType);
                    }
                    finally { AppDomain.CurrentDomain.AssemblyResolve -= bind; }
                    browser.Dock = DockStyle.Fill;
                    browser.TabStop = false;
                    Set(browser, "AllowExternalDrop", false);
                    Set(browser, "DefaultBackgroundColor", Color.Black);
                    Controls.Add(browser);
                    browser.BringToFront();
                    var storage = string.IsNullOrWhiteSpace(owner.settingsFolder)
                        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShadowGarden")
                        : owner.settingsFolder;
                    var create = (Task)envType.GetMethod("CreateAsync").Invoke(null, new object[] { null, Path.Combine(storage, "video-browser"), null });
                    await create;
                    if (closed || !current()) return;
                    var environment = create.GetType().GetProperty("Result").GetValue(create, null);
                    await (Task)browserType.GetMethod("EnsureCoreWebView2Async", new[] { envType }).Invoke(browser, new[] { environment });
                    if (closed || !current()) return;
                    core = browserType.GetProperty("CoreWebView2").GetValue(browser, null);
                    Set(core, "IsMuted", true);
                    var coreType = core.GetType();
                    var settings = coreType.GetProperty("Settings").GetValue(core, null);
                    foreach (var name in new[] { "AreDevToolsEnabled","AreDefaultContextMenusEnabled","AreBrowserAcceleratorKeysEnabled","IsWebMessageEnabled" })
                        Set(settings, name, false);
                    execute = coreType.GetMethod("ExecuteScriptAsync");
                    LoadPlayer();
                    timer.Start();
                }
                catch (Exception) { Failed("Couldn’t start the local video. Check WebView2 and the video companion."); }
            }

            private void Failed(string message)
            {
                if (closed || IsDisposed) return;
                timer.Stop();
                status.Text = message;
                var error = new Label { Text = message, BackColor = Color.Black, ForeColor = Color.White,
                    TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill };
                Controls.Add(error);
                error.BringToFront();
            }

            private static string MediaUrl(string name, int generation) => "https://" + MediaHost + "/" +
                string.Join("/", Array.ConvertAll(name.Split('\\'), part => Uri.EscapeDataString(part).Replace("'", "%27"))) +
                "?clip=" + generation.ToString(CultureInfo.InvariantCulture);

            private void LoadPlayer()
            {
                // WebView2 snapshots virtual host mappings on navigation. Map the configured
                // library once so moving between album subfolders leaves the animation intact.
                string folder = null;
                try
                {
                    string root = ReadVideoFolder(owner.settingsFolder);
                    if (IsLocalSyncPath(root) && Directory.Exists(root) &&
                        (File.GetAttributes(root) & FileAttributes.ReparsePoint) == 0)
                        folder = Path.GetFullPath(root).TrimEnd('\\') + "\\";
                }
                catch (Exception) { }
                if (file != null && (folder == null || !file.StartsWith(folder, StringComparison.OrdinalIgnoreCase)))
                    folder = Path.GetDirectoryName(file).TrimEnd('\\') + "\\";
                var type = core.GetType();
                if (mappedFolder != null)
                    type.GetMethod("ClearVirtualHostNameToFolderMapping").Invoke(core, new object[] { MediaHost });
                if (folder != null)
                {
                    var map = type.GetMethod("SetVirtualHostNameToFolderMapping");
                    var kind = Enum.Parse(map.GetParameters()[2].ParameterType, "DenyCors");
                    map.Invoke(core, new object[] { MediaHost, folder, kind });
                }
                mappedFolder = folder;
                artworkGeneration = -1;
                type.GetMethod("NavigateToString").Invoke(core, new object[] { Page });
                started = DateTime.UtcNow;
            }

            private void PrepareClip()
            {
                if (file == null || clipUrl != null) return;
                try
                {
                    if (mappedFolder == null || !file.StartsWith(mappedFolder, StringComparison.OrdinalIgnoreCase))
                        LoadPlayer();
                    clipUrl = MediaUrl(file.Substring(mappedFolder.Length), generation);
                    started = DateTime.UtcNow;
                }
                catch (Exception) { SetFile(null); }
            }

            private static string Cover(Bitmap art)
            {
                if (art == null) return "";
                try
                {
                    double scale = Math.Min(1, 480.0 / Math.Max(art.Width, art.Height));
                    using var image = new Bitmap(art, Math.Max(1, (int)(art.Width * scale)), Math.Max(1, (int)(art.Height * scale)));
                    using var buffer = new MemoryStream();
                    image.Save(buffer, System.Drawing.Imaging.ImageFormat.Jpeg);
                    return "data:image/jpeg;base64," + Convert.ToBase64String(buffer.ToArray());
                }
                catch (Exception) { return ""; }
            }

            private async void UpdateVideo(object sender, EventArgs args)
            {
                if (closed) return;
                if (!current()) { Close(); return; }
                UpdateControls();
                if (findPending && !finding && DateTime.UtcNow >= findAfter) FindNext();
                if (busy) return;
                busy = true;
                try
                {
                    PrepareClip();
                    int request = generation;
                    string video = clipUrl;
                    int time = owner.AudioPosition();
                    bool playing = owner.IsPlaybackActive();
                    string line = showCaptions ? owner.SyncCaption(time) : "";
                    Bitmap art = owner.albumArtwork;
                    bool refresh = artworkGeneration != request || lastArtwork != art;
                    bool still = owner.safeMode || owner.reduceMotion;
                    string heading = "Shadow Garden   /   " + owner.title + "   ·   " + owner.artist;
                    if (Text != heading) Text = heading;
                    string script = "window.syncFrame && window.syncFrame(" +
                        ((long)time + offset).ToString(CultureInfo.InvariantCulture) + "," +
                        (playing ? "true" : "false") + "," + json.Serialize(line) + "," +
                        request.ToString(CultureInfo.InvariantCulture) + "," + json.Serialize(video ?? "") + "," +
                        json.Serialize(owner.title ?? "") + "," + json.Serialize(owner.artist ?? "") + "," +
                        (refresh ? json.Serialize(Cover(art)) : "null") + "," + (still ? "true" : "false") + ")";
                    var result = await (Task<string>)execute.Invoke(core, new object[] { script });
                    if (closed || !current() || request != generation || video != clipUrl) return;
                    if (result == "null")
                    {
                        if ((DateTime.UtcNow - started).TotalSeconds > 20) Failed("Couldn’t open the local video window.");
                        return;
                    }
                    artworkGeneration = request;
                    lastArtwork = art;
                    if (result == "\"loading\"" && (DateTime.UtcNow - started).TotalSeconds > 20)
                    { clipUrl = ""; result = "\"error\""; }
                    play.Text = playing ? "Pause" : "Play";
                    status.Text = StudioTools.Clock(time) + "   ·   " + (result == "\"end\"" ? "Video ended" :
                        result == "\"error\"" || clipUrl == "" ? "Video unavailable · artwork" :
                        result == "\"loading\"" ? "Loading video…" :
                        result == "\"art\"" ? (findPending || finding ? "Finding video…" : "Artwork") :
                        result == "\"wait\"" ? "Waiting for video" : playing ? "Synced to MusicBee" : "Paused");
                }
                catch (Exception) { Failed("Video sync stopped. Reopen Watch in sync to reconnect."); }
                finally { busy = false; }
            }

            // Keep one document alive between songs. All metadata is sent as JSON and displayed
            // as plain text. The only media origin is served in-process by the local folder map.
            private const string Page =
                @"<!doctype html><meta charset=utf-8><meta http-equiv=""Content-Security-Policy"" content=""default-src 'none'; media-src https://video.shadowgarden.invalid; img-src data:; script-src 'unsafe-inline'; style-src 'unsafe-inline'"">
<style>
*{box-sizing:border-box}html,body{margin:0;background:#090712;color:#f9f2ff;overflow:hidden;font-family:'Segoe UI',sans-serif}
#stage,video{position:fixed;inset:0;width:100%;height:100%;pointer-events:none}
#stage{overflow:hidden;display:flex;flex-direction:column;align-items:center;justify-content:center;padding-bottom:9vh;
background:radial-gradient(ellipse at 76% 10%,#473166,transparent 63%),radial-gradient(ellipse at 2% 70%,#243f4d,transparent 56%)}
#sky{position:absolute;inset:-16%;width:132%;height:132%;object-fit:cover;filter:blur(8vmin) saturate(1.6);opacity:.37;animation:drift 18s ease-in-out infinite alternate}
#stage:after{content:'';position:absolute;inset:0;background:linear-gradient(180deg,#07051620,#09081530 48%,#090616ed)}
#record{position:relative;z-index:1;width:44vmin;height:44vmin;margin-bottom:4vmin;animation:float 6s ease-in-out infinite alternate}
#disc{position:absolute;inset:1%;border-radius:50%;border:1px solid #ffffff36;
background:radial-gradient(circle,#080915 2%,#d1a4ed 2.3%,#523b70 27%,#161327 28%,transparent 29%),
repeating-radial-gradient(#0000 0 1.6px,#ffffff18 2.2px 2.7px),conic-gradient(#08080a,#46485b,#08080a 25%,#08080a 50%,#46485b,#08080a 75%,#08080a);
box-shadow:0 0 7vmin #cfb1ff45,0 2vmin 8vmin #0009;animation:spin 27s linear infinite}
#cover{position:absolute;width:100%;height:100%;object-fit:cover;border-radius:1.3vmin;box-shadow:0 2vmin 7vmin #0009,0 0 0 1px #ffffff26}
img:not([src]){display:none}.sleeve #record{left:-6vmin}.sleeve #disc{left:30%;right:-28%}
#song,#artist{position:relative;z-index:1;max-width:85vw;text-overflow:ellipsis;white-space:nowrap;overflow:hidden;text-shadow:0 .5vmin 2vmin #0008}
#song{font-size:clamp(18px,4.8vmin,68px);font-weight:600;letter-spacing:-.03em}
#artist{font-size:clamp(14px,3vmin,48px);color:#e3d6f9;margin-top:1vmin}
@keyframes drift{to{transform:translateX(-4%) scale(1.17)}}
@keyframes float{to{transform:translateY(-1.2vmin)}}
@keyframes spin{to{transform:rotate(360deg)}}
video{background:#000;object-fit:contain;opacity:0;transition:opacity .34s ease}
video.show{opacity:1}.still video{transition:none}.still #stage *,.paused #stage *,.covered #stage *{animation-play-state:paused}
#frame{position:fixed;bottom:6%;width:100%;text-align:center}
#cc{display:inline-block;max-width:82%;background:#0a0715cd;color:#fff6e9;padding:.25em .7em .35em;border-radius:.45em;
font:600 clamp(19px,3.1vw,54px)/1.25 'Segoe UI',sans-serif;text-shadow:0 2px 5px #000;overflow-wrap:anywhere}
#cc:empty{display:none}
</style>
<div id=stage><img id=sky><div id=record><div id=disc></div><img id=cover></div><div id=song></div><div id=artist></div></div>
<video muted playsinline preload=auto disablepictureinpicture></video>
<div id=frame><div id=cc></div></div>
<script>
const v=document.querySelector('video'),cc=document.getElementById('cc'),body=document.body;
let pending=false,failed=false,revision=-1,source='',switching=false;
function show(on){
 v.classList.toggle('show',on);body.classList.toggle('covered',on);
}
function change(url,still){
 const old=v.hasAttribute('src');
 show(false);v.pause();source=url;pending=failed=false;switching=true;
 const track=revision;
 const swap=()=>{
   if(track!==revision||source!==url)return;
   if(url)v.src=url;else v.removeAttribute('src');
   if(old||url)v.load();
   switching=false;
 };
 if(old&&!still)setTimeout(swap,360);else swap();
}
window.syncFrame=(time,playing,line,track,url,title,artist,art,still)=>{
 body.classList.toggle('still',still);body.classList.toggle('paused',!playing);
 if(cc.textContent!==line)cc.textContent=line;
 const label=document.getElementById('song'),by=document.getElementById('artist');
 if(label.textContent!==title)label.textContent=title;
 if(by.textContent!==artist)by.textContent=artist;
 if(art!==null){
   for(const id of ['cover','sky']){
     const img=document.getElementById(id);
     if(art)img.src=art;else img.removeAttribute('src');
   }
   body.classList.toggle('sleeve',!!art);
 }
 v.muted=true;
 if(track!==revision||source!==url){revision=track;change(url,still)}
 if(!url)return 'art';
 if(switching)return 'loading';
 if(v.error||failed){show(false);v.pause();return 'error'}
 if(v.readyState<1||!Number.isFinite(v.duration))return 'loading';
 const t=time/1000,inRange=t>=0&&t<v.duration,run=playing&&inRange,target=Math.max(0,Math.min(v.duration,t));
 if(!run&&!v.paused)v.pause();
 const d=target-v.currentTime;
 if(!v.seeking&&Math.abs(d)>(run&&!v.paused?.24:.035))v.currentTime=target;
 v.playbackRate=run&&Math.abs(d)>.055&&Math.abs(d)<.24?1+Math.sign(d)*.045:1;
 if(run&&v.paused&&!pending){
   pending=true;
   v.play().catch(e=>{if(track===revision&&source===url&&e.name!=='AbortError')failed=true})
     .finally(()=>{if(track===revision&&source===url)pending=false});
 }
 if(!inRange)show(false);
 else if(v.readyState>=2&&!v.seeking)show(true);
 return t<0?'wait':t>=v.duration?'end':'ok';
};</script>";
        }
    }
}
