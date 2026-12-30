using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using MusicBeePlugin;

internal static class WatchChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private sealed class TestVideoWindow : Form
    {
        internal string Opened;
        public bool OpenLocalVideo(string filename)
        {
            Opened = filename;
            return true;
        }
    }

    [STAThread]
    private static int Main()
    {
        var scratch = Path.Combine(Path.GetTempPath(), "shadow-watch-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try
        {
            File.WriteAllText(Path.Combine(scratch, "video-library-folder.txt"), scratch);
            string video = Path.Combine(scratch,"Example Artist - Satellite (Official Video).webm"); File.WriteAllBytes(video,new byte[]{1}); var api = new Plugin.MusicBeeApiInterface
            {
                Player_GetPosition = () => 0,
                Player_GetPlayState = () => Plugin.PlayState.Paused,
                NowPlaying_GetDuration = () => 180000,
            };
            using (var host = new Form { ClientSize = new Size(600, 660), ShowInTaskbar = false, Opacity = 0 })
            using (var view = new Plugin.KaraokeLyricsControl(api) { CacheFolder = scratch, Dock = DockStyle.Fill })
            using (var player = new TestVideoWindow())
            {
                var type = view.GetType();
                foreach (var name in new[] { "studioChrome", "cinematicMode", "sovereignDisplay", "lyricsFlow", "animatedWordFlow" })
                    type.GetField(name, Flags).SetValue(view, true);
                type.GetField("signatureStyle", Flags).SetValue(view, false);
                type.GetField("musicVideoWindow", Flags).SetValue(view, player);
                host.Controls.Add(view);
                host.Show();
                ((System.Windows.Forms.Timer)type.GetField("timer", Flags).GetValue(view)).Stop();

                view.SetTrackIdentity("smile");
                view.SetTrackHeader("Example Artist", "Satellite");
                ClickWatch(view);
                AwaitLookup(view);
                if (player.Opened == null || Path.GetFileName(player.Opened) != "Example Artist - Satellite (Official Video).webm")
                    throw new InvalidOperationException("The Watch button did not open the expected local video: " + player.Opened);
                Console.WriteLine("PASS Watch sent the matching fixture to the player.");

                player.Opened = null;
                ClickWatch(view);
                view.SetTrackIdentity("next-song");
                view.SetTrackHeader("Other artist", "A song with no video");
                AwaitLookup(view);
                if (player.Opened != null) throw new InvalidOperationException("Old track's video opened after switching songs.");
                ClickWatch(view);
                AwaitLookup(view);
                if (player.Opened != null) throw new InvalidOperationException("Unmatched track opened a video.");
                Console.WriteLine("PASS Missing and stale matches did not open a video.");
            }
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally { File.Delete(Path.Combine(scratch,"Example Artist - Satellite (Official Video).webm")); if (Directory.GetFileSystemEntries(scratch).Length == 1) File.Delete(Path.Combine(scratch, "video-library-folder.txt")); if (Directory.GetFileSystemEntries(scratch).Length == 0) Directory.Delete(scratch); }
    }

    private static void ClickWatch(Plugin.KaraokeLyricsControl view)
    {
        using (var image = new Bitmap(view.Width, view.Height)) view.DrawToBitmap(image, view.ClientRectangle);
        var type = view.GetType();
        var hits = (Dictionary<string, RectangleF>)type.GetField("studioHits", Flags).GetValue(view);
        var watch = hits["watchsong"];
        var click = new MouseEventArgs(MouseButtons.Left, 1, (int)(watch.X + watch.Width / 2), (int)(watch.Y + watch.Height / 2), 0);
        if (!(bool)type.GetMethod("HandleStudioClick", Flags).Invoke(view, new object[] { click }))
            throw new InvalidOperationException("Watch rejected its button click.");
    }

    private static void AwaitLookup(Plugin.KaraokeLyricsControl view)
    {
        var busy = view.GetType().GetField("findingCurrentVideo", Flags);
        var clock = Stopwatch.StartNew();
        while ((bool)busy.GetValue(view) && clock.ElapsedMilliseconds < 4000)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
        if ((bool)busy.GetValue(view)) throw new TimeoutException("Watch did not complete.");
    }
}
