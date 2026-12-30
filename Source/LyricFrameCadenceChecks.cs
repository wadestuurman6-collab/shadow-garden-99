using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using MusicBeePlugin;

internal static class LyricFrameCadenceChecks
{
    private static int checks;
    private static void Check(bool okay, string message)
    {
        if (!okay) throw new Exception("FAILED: " + message);
        checks++; Console.WriteLine("PASS " + message);
    }
    private static int At(int fps, bool playing, bool visible, bool moving)
    { return LyricFrameCadence.Interval(fps, playing, visible, moving); }

    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static void Set(object target, string field, object value)
    { target.GetType().GetField(field, Hidden).SetValue(target, value); }
    private static object Get(object target, string field)
    { return target.GetType().GetField(field, Hidden).GetValue(target); }
    private static void ControlIntegration()
    {
        string scratch = Path.Combine(Path.GetTempPath(), "SG_FrameCadence_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        Application.EnableVisualStyles();
        var api = new Plugin.MusicBeeApiInterface {
            Player_GetPosition = delegate { return 1000; },
            Player_GetPlayState = delegate { return Plugin.PlayState.Paused; },
            NowPlaying_GetDuration = delegate { return 60000; } };
        using (var host = new Form { ClientSize = new Size(430, 720), ShowInTaskbar = false,
            Opacity = 0, StartPosition = FormStartPosition.Manual, Location = new Point(-12000, -12000) })
        using (var view = new Plugin.KaraokeLyricsControl(api) { CacheFolder = scratch, Dock = DockStyle.Fill })
        {
            var timer = (Timer)Get(view, "timer"); timer.Stop();
            host.Controls.Add(view); host.Show(); Application.DoEvents(); timer.Stop();
            Set(view, "signatureStyle", false); Set(view, "frameRate", 60);
            Set(view, "transition", 1f); Set(view, "flowTravel", 0f);
            var motion = (FlowChoreography)Get(view, "flowChoreography"); motion.Reset();
            MethodInfo refresh = view.GetType().GetMethod("RefreshLyricFrameCadence", Hidden);
            Action<bool> update = delegate(bool playing) { refresh.Invoke(view, new object[] { playing }); };
            try
            {
                update(true); Check(timer.Interval == 16, "The real visible lyric control keeps full cadence during playback");
                update(false); Check(timer.Interval == 100, "The real settled paused control reduces its timer polling");
                motion.SetTarget(new[] { new FlowChoreography.RowPose { Index = 0, Top = 10, Scale = 1, Ink = Color.White } }, false);
                motion.SetTarget(new[] { new FlowChoreography.RowPose { Index = 0, Top = 100, Scale = 1, Ink = Color.White } }, true);
                update(false); Check(timer.Interval == 16, "Actual pending lyric motion keeps a paused control animating smoothly");
                motion.Advance(1000, false); update(false);
                Check(timer.Interval == 100, "The real control idles as soon as that lyric motion has settled");
                Set(view, "animatedWordFlow", true); Set(view, "lyricsFlow", true); Set(view, "reduceMotion", false);
                view.SetLyrics(Plugin.LyricsLoader.ParseLrc("[00:00.000]Quiet city\n[00:03.000]Find the light\n[00:06.000]Let it shine", 9000, "ORIGINAL CADENCE FIXTURE"));
                using (var image = new Bitmap(view.Width, view.Height))
                using (Graphics graphics = Graphics.FromImage(image))
                {
                    MethodInfo draw = view.GetType().GetMethod("DrawBeautifulFlow", Hidden);
                    draw.Invoke(view, new object[] { graphics, (long)1000 }); update(false);
                    view.GetType().GetMethod("HandleFlowBrowseWheel", Hidden).Invoke(view,
                        new object[] { new MouseEventArgs(MouseButtons.None, 0, 40, 300, -120) });
                    draw.Invoke(view, new object[] { graphics, (long)1000 });
                    Check(timer.Interval == 16, "Browsing a paused idle panel wakes smooth animation before its first motion tick");
                }
                view.GetType().GetMethod("ResetFlowChoreography", Hidden).Invoke(view, null);
                host.WindowState = FormWindowState.Minimized; update(true);
                Check(timer.Interval == 200, "A minimized MusicBee-style host reduces the actual control polling rate");
                host.WindowState = FormWindowState.Normal; host.Show(); update(true);
                Check(timer.Interval == 16, "Restoring a playing host restores full cadence without rewriting its frame preference");
                view.Hide(); update(true);
                Check(timer.Interval == 200, "Hiding only the lyric panel also enables bounded background polling");
                view.Show(); Set(view, "frameRate", 30); update(true);
                Check(timer.Interval == 33 && (int)Get(view, "frameRate") == 30,
                    "The actual control respects a balanced 30 FPS setting after becoming visible");
                update(false); update(true);
                Check(timer.Interval == 33 && (int)Get(view, "frameRate") == 30,
                    "A pause/resume cycle preserves the real user's chosen animation frame rate");
            }
            finally { view.Stop(); host.Close(); }
        }
    }

    [STAThread]
    private static int Main()
    {
        try
        {
            Check(At(60, true, true, false) == 16, "Visible playback retains the selected 60 FPS cadence");
            Check(At(30, true, true, false) == 33, "Balanced playback retains its selected 30 FPS cadence");
            Check(At(20, true, true, false) == 50, "Energy-saver playback retains its selected 20 FPS cadence");
            Check(At(60, false, true, true) == 16, "Pausing during a lyric transition lets that motion finish smoothly");
            Check(At(30, false, true, true) == 33 && At(20, false, true, true) == 50,
                "Paused transitions preserve balanced and energy-saver frame preferences too");
            Check(At(60, false, true, false) == 100, "A settled paused panel reduces repeated polls to ten per second");
            Check(At(20, false, true, false) == 100, "Idle cadence is independent of the saved playback frame rate");
            Check(At(60, true, false, false) == 200, "Hidden playback avoids drawing-rate polling");
            Check(At(60, true, false, true) == 200, "Off-screen decorative motion does not force foreground frame rates");
            Check(At(60, false, false, false) == 200 && At(60, false, false, true) == 200,
                "Hidden paused panels use the same bounded track-poll cadence");
            Check(At(Int32.MinValue, true, true, false) == 50 && At(0, true, true, true) == 50,
                "Invalid low frame rates cannot divide by zero or overflow the timer");
            Check(At(Int32.MaxValue, true, true, false) == 16,
                "Invalid high frame rates cannot create a zero-interval timer");

            int interval = At(60, true, true, false);
            interval = At(60, false, true, true);
            Check(interval == 16, "A playing-to-paused transition keeps full cadence while the row is travelling");
            interval = At(60, false, true, false);
            Check(interval <= 100, "After the row settles, playback-state detection remains within one tenth of a second");
            interval = At(60, true, true, false);
            Check(interval == 16, "Detected playback resumes full animation cadence immediately without hysteresis");
            interval = At(30, true, false, false);
            Check(interval <= 250, "A minimized panel retains bounded track-change detection");
            interval = At(30, true, true, false);
            Check(interval == 33, "Restoring the panel immediately recovers the selected frame rate");

            bool bounded = true;
            foreach (int fps in new[] { Int32.MinValue, -1, 0, 1, 19, 20, 21, 30, 59, 60, 61, Int32.MaxValue })
                foreach (bool playing in new[] { false, true })
                    foreach (bool visible in new[] { false, true })
                        foreach (bool moving in new[] { false, true })
                        {
                            int value = At(fps, playing, visible, moving);
                            if (value < 16 || value > 200) bounded = false;
                        }
            Check(bounded, "All playback, visibility and motion combinations have a safe bounded timer interval");
            ControlIntegration();
            Console.WriteLine("ALL LYRIC FRAME CADENCE CHECKS PASSED (" + checks + ")");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}

