using System;
using System.Collections;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using MusicBeePlugin;

internal static class FlowBrowseChecks
{
    private const BindingFlags Hidden = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static int checks, position, seeks, lastSeek;
    private static object Get(object value, string name) { return value.GetType().GetField(name, Hidden).GetValue(value); }
    private static void Set(object value, string name, object item) { value.GetType().GetField(name, Hidden).SetValue(value, item); }
    private static object Call(object value, string name, params object[] args) { return value.GetType().GetMethod(name, Hidden).Invoke(value, args); }
    private static bool Browsing(object value) { return (bool)value.GetType().GetProperty("FlowIsBrowsing", Hidden).GetValue(value, null); }
    private static void Check(bool okay, string message) { if (!okay) throw new Exception("FAILED: " + message); checks++; Console.WriteLine("PASS " + message); }
    private static void Frame(Plugin.KaraokeLyricsControl view)
    {
        using (var bitmap = new Bitmap(view.Width, view.Height)) using (var graphics = Graphics.FromImage(bitmap))
            Call(view, "DrawBeautifulFlow", graphics, (long)(position + (int)Get(view, "lyricOffsetMs")));
    }
    private static MouseEventArgs Wheel(int delta) { return new MouseEventArgs(MouseButtons.None, 0, 100, 350, delta); }
    private static Plugin.LyricsDocument Document()
    {
        var raw = new StringBuilder();
        for (int row = 0; row < 40; row++)
            raw.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "[{0:00}:{1:00}.000]{2}\n", row * 2 / 60, row * 2 % 60,
                row == 2 ? "[Chorus]" : "Original phrase number " + row);
        return Plugin.LyricsLoader.ParseLrc(raw.ToString(), 82000, "ORIGINAL BROWSE CHECK");
    }
    [STAThread]
    private static int Main()
    {
        string scratch = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "temp", "FlowBrowse_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try
        {
            Application.EnableVisualStyles();
            var api = new Plugin.MusicBeeApiInterface { Player_GetPosition = delegate { return position; },
                Player_GetPlayState = delegate { return Plugin.PlayState.Playing; }, NowPlaying_GetDuration = delegate { return 82000; },
                Player_SetPosition = delegate(int value) { position = lastSeek = value; seeks++; return true; } };
            using (var host = new Form { ClientSize = new Size(430, 720), ShowInTaskbar = false, Opacity = 0,
                StartPosition = FormStartPosition.Manual, Location = new Point(-12000, -12000) })
            using (var view = new Plugin.KaraokeLyricsControl(api) { Dock = DockStyle.Fill, CacheFolder = scratch })
            {
                host.Controls.Add(view); host.Show(); Application.DoEvents(); ((Timer)Get(view, "timer")).Stop();
                Set(view, "signatureStyle", false); Set(view, "animatedWordFlow", true); Set(view, "lyricsFlow", true);
                Set(view, "sovereignDisplay", true); Set(view, "studioChrome", true); Set(view, "songMapEnabled", false);
                Set(view, "perSongTiming", false); Set(view, "lyricOffsetMs", 0); Set(view, "reduceMotion", false);
                view.SetTrackIdentity("browse-test"); view.SetLyrics(Document()); position = 1000; Frame(view);
                Check(!Browsing(view), "Animated Flow starts by following the actual song");
                Check(!(bool)Call(view, "HandleFlowBrowseWheel", new MouseEventArgs(MouseButtons.None, 0, 20, 20, -120)),
                    "Scrolling outside the lyric canvas does not enter browse mode");
                Check((bool)Call(view, "HandleFlowBrowseWheel", Wheel(-60)) && !Browsing(view), "A partial wheel notch accumulates without jumping a whole lyric");
                Call(view, "HandleFlowBrowseWheel", Wheel(-60)); Frame(view);
                Check(Browsing(view) && (int)Get(view, "flowBrowseIndex") == 1 && seeks == 0 && position == 1000,
                    "A complete wheel notch browses one line without changing the music");
                RectangleF pill = (RectangleF)Get(view, "flowBrowseResumeBounds");
                Check(pill.Width > 100 && pill.Left >= 6 && pill.Right < view.Width && pill.Top > 0 && pill.Bottom < view.Height,
                    "Back to live has a bounded visible target inside the lyric canvas");
                position = 6500; Frame(view);
                Check((int)Get(view, "flowSceneActive") == 1 && (int)Get(view, "lastActiveLine") == 3,
                    "The browsed row stays in place while the actual singing row advances independently");
                var ctrlHome = new KeyEventArgs(Keys.Control | Keys.Home);
                Check(!(bool)Call(view, "HandleFlowBrowseKey", ctrlHome) && Browsing(view), "Modified Home shortcuts are not stolen by the browse control");
                var home = new KeyEventArgs(Keys.Home); Call(view, "HandleFlowBrowseKey", home); Frame(view);
                Check(!Browsing(view) && home.Handled && home.SuppressKeyPress && (int)Get(view, "flowSceneActive") == 3 && seeks == 0,
                    "Home returns to the current live lyric without seeking or typing into MusicBee");
                Call(view, "HandleFlowBrowseWheel", Wheel(-120)); Frame(view);
                var escape = new KeyEventArgs(Keys.Escape); Call(view, "HandleFlowBrowseKey", escape);
                Check(!Browsing(view) && escape.Handled && seeks == 0, "Escape also resumes live following without affecting audio");
                Call(view, "HandleFlowBrowseWheel", Wheel(-120)); Frame(view); pill = (RectangleF)Get(view, "flowBrowseResumeBounds");
                Check((bool)Call(view, "FlowBrowseHover", Point.Round(new PointF(pill.X + 8, pill.Y + 8))), "The live-return button advertises its clickable target");
                Call(view, "HandleFlowBrowseClick", new MouseEventArgs(MouseButtons.Left, 1, (int)pill.X + 8, (int)pill.Y + 8, 0));
                Check(!Browsing(view) && seeks == 0, "Clicking Back to live resumes following without a playback jump");
                position = 1000; Frame(view); Call(view, "HandleFlowBrowseWheel", Wheel(-240)); Frame(view);
                Check((int)Get(view, "flowBrowseIndex") == 2 && !((IEnumerable)Get(view, "hits")).Cast<object>().Any(hit => (long)Get(hit, "StartMs") == 4000),
                    "Section headings can be browsed but cannot become seek targets");
                Call(view, "HandleFlowBrowseWheel", Wheel(-120)); Frame(view); Call(view, "TickFlowChoreography", 500); Frame(view);
                Set(view, "lyricOffsetMs", 200); Frame(view);
                object phraseHit = ((IEnumerable)Get(view, "hits")).Cast<object>().First(hit => (long)Get(hit, "StartMs") == 6000);
                RectangleF hitBounds = (RectangleF)Get(phraseHit, "Bounds");
                Call(view, "HandleFlowBrowseClick", new MouseEventArgs(MouseButtons.Left, 1, (int)(hitBounds.X + hitBounds.Width / 2), (int)(hitBounds.Y + hitBounds.Height / 2), 0));
                Check(!Browsing(view) && seeks == 1 && lastSeek == 5800, "Clicking a browsed lyric seeks with the saved timing offset and resumes live following");
                Set(view, "lyricOffsetMs", 0); position = 1000; Frame(view); Call(view, "HandleFlowBrowseWheel", Wheel(-120)); Frame(view);
                int beforeResize = (int)Get(view, "flowBrowseIndex"); host.ClientSize = new Size(320, 650); Application.DoEvents(); Frame(view);
                Check(Browsing(view) && (int)Get(view, "flowBrowseIndex") == beforeResize, "Resizing the lyric panel preserves the row being browsed");
                for (int n = 0; n < 15; n++) { Call(view, "HandleFlowBrowseWheel", Wheel(-720)); Frame(view); }
                Check((int)Get(view, "flowBrowseIndex") == 39 && ((IDictionary)Get(view, "flowBlocks")).Count <= 20,
                    "Repeated fast scrolling stops at the last row and keeps a bounded layout cache");
                for (int n = 0; n < 15; n++) { Call(view, "HandleFlowBrowseWheel", Wheel(720)); Frame(view); }
                Check((int)Get(view, "flowBrowseIndex") == 0 && ((IDictionary)Get(view, "flowBlocks")).Count <= 20,
                    "Scrolling back stops at the first row without retaining the entire lyric layout");
                Set(view, "memoryMode", true); Frame(view);
                Check(!Browsing(view) && !(bool)Call(view, "HandleFlowBrowseWheel", Wheel(-120)), "Memory practice cannot reveal hidden lyrics through browsing");
                Set(view, "memoryMode", false); Call(view, "HandleFlowBrowseWheel", Wheel(-120)); Frame(view);
                view.SetTrackIdentity("new-browse-test");
                Check(!Browsing(view), "Changing tracks clears the previous browsing session");
                view.SetLyrics(Document()); Frame(view); Call(view, "HandleFlowBrowseWheel", Wheel(-120)); Frame(view); view.SetLyrics(Document());
                Check(!Browsing(view), "Replacing lyrics clears browsing and stale click targets");
                Frame(view); Call(view, "HandleFlowBrowseWheel", Wheel(-120)); Frame(view); view.Stop();
                Check(!Browsing(view), "Stopping the control clears browsing state");
            }
            Console.WriteLine("ALL FLOW BROWSE CHECKS PASSED (" + checks + ")"); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}

