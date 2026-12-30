using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using MusicBeePlugin;

internal static class AuthoritativeLyricClockChecks
{
    private static int checks;

    private static void Check(bool okay, string message)
    {
        if (!okay) throw new Exception("FAILED: " + message);
        checks++; Console.WriteLine("PASS " + message);
    }

    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static void ControlIntegration()
    {
        string scratch = Path.Combine(Path.GetTempPath(), "SG_ClockIntegration_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        int raw = 10500; bool unavailable = false;
        var api = new Plugin.MusicBeeApiInterface
        {
            Player_GetPosition = delegate
            {
                if (unavailable) throw new InvalidOperationException("Temporary MusicBee failure");
                return raw;
            },
            Player_GetPlayState = delegate { return Plugin.PlayState.Paused; },
            NowPlaying_GetDuration = delegate { return 60000; }
        };
        using (var view = new Plugin.KaraokeLyricsControl(api) { CacheFolder = scratch })
        {
            Type type = view.GetType();
            ((Timer)type.GetField("timer", Hidden).GetValue(view)).Stop();
            type.GetField("perSongTiming", Hidden).SetValue(view, false);
            Action<int> offset = delegate(int value) { type.GetField("lyricOffsetMs", Hidden).SetValue(view, value); };
            Func<int> read = delegate { return (int)type.GetMethod("ReadPosition", Hidden).Invoke(view, null); };
            try
            {
                view.SetTrackIdentity("clock-integration-first"); offset(0);
                Check(read() == 10500,
                    "The actual lyric control samples its MusicBee position provider");
                unavailable = true;
                Check(read() == 10500,
                    "An actual control host-read failure cannot jump a playing song to the intro");
                offset(250);
                Check(read() == 10750,
                    "The control applies a changed positive calibration while host reads fail");
                offset(-250);
                Check(read() == 10250,
                    "The control replaces calibration during failure without accumulating prior offsets");
                view.SetTrackIdentity("clock-integration-first");
                Check(read() == 10250,
                    "Refreshing the same track identity retains the control's last good playback sample");
                view.SetTrackIdentity("clock-integration-second");
                Check(read() == -250,
                    "A changed track identity clears the previous song's cached position");
                unavailable = false; raw = 9200;
                Check(read() == 8950,
                    "The control recovers immediately to the next real host position");
                raw = 1200;
                Check(read() == 950,
                    "A successful backward seek reaches the control immediately without interpolation");
                unavailable = true; view.SetLoading("Loading another track");
                Check(read() == -250,
                    "Clearing lyrics for loading also clears stale cached playback position");
                unavailable = false; raw = 5000;
                Check(read() == 4750,
                    "A loading reset accepts the next host sample normally");
                unavailable = true; view.Stop();
                Check(read() == -250,
                    "Stopping the lyric control clears its cached host position");
            }
            finally { view.Stop(); }
        }
    }

    [STAThread]
    private static int Main()
    {
        try
        {
            var clock = new AuthoritativeLyricClock();
            Func<int> unavailable = delegate { throw new InvalidOperationException("Temporary host read failure"); };
            int value;
            Check(!clock.TryRead(null, 0, out value) && value == 0,
                "An absent initial position source has a zero raw fallback");
            Check(!clock.TryRead(unavailable, -750, out value) && value == -750,
                "A failed initial poll preserves delayed negative preroll");

            int polls = 0, raw = 12500;
            Func<int> source = delegate { polls++; return raw; };
            Check(clock.TryRead(source, 275, out value) && value == 12775 && polls == 1,
                "A successful sample applies calibration and reads the host exactly once");
            Check(!clock.TryRead(unavailable, 275, out value) && value == 12775,
                "A transient host exception holds the last real playback position");
            Check(clock.Read(unavailable, -400) == 12100,
                "Calibration changes apply to the cached raw sample without accumulating offsets");
            Check(clock.Read(null, 0) == 12500,
                "Removing the source temporarily does not jump lyrics to the intro");
            for (int i = 0; i < 250; i++) value = clock.Read(unavailable, 0);
            Check(value == 12500 && polls == 1,
                "Repeated frames cannot extrapolate playback or move lyrics during a failed poll");

            raw = 13000;
            Check(clock.TryRead(source, 0, out value) && value == 13000 && polls == 2,
                "Recovery immediately resumes the authoritative host position");
            raw = 300;
            Check(clock.Read(source, -700) == -400,
                "A backward seek takes effect immediately and retains negative adjusted time");
            Check(clock.Read(source, -700) == -400,
                "A paused unchanged host sample does not creep forward");
            raw = 0;
            Check(clock.TryRead(source, 120, out value) && value == 120,
                "An actual zero host position is a valid successful sample");
            Check(clock.Read(unavailable, 0) == 0,
                "A valid zero sample replaces the previous track position");

            raw = Int32.MaxValue;
            Check(clock.Read(source, Int32.MaxValue) == Int32.MaxValue,
                "Large positive calibration saturates rather than overflowing");
            Check(clock.Read(unavailable, Int32.MinValue) == -1,
                "A saturated presentation never contaminates its cached raw sample");
            raw = Int32.MinValue;
            Check(clock.Read(source, Int32.MinValue) == Int32.MinValue,
                "Large negative calibration saturates rather than overflowing");
            Check(clock.Read(unavailable, Int32.MaxValue) == -1,
                "Negative saturation also leaves the cached raw sample unchanged");

            clock.Reset();
            Check(clock.Read(unavailable, 0) == 0,
                "Track reset cannot reuse the previous track's playback position");
            Check(clock.Read(null, -250) == -250,
                "A reset clock still applies the current delayed preroll calibration");
            raw = 8200;
            Check(clock.TryRead(source, 0, out value) && value == 8200,
                "The next track accepts its first valid host sample after reset");
            clock.Reset(); clock.Reset();
            Check(clock.Read(null, 0) == 0,
                "Repeated clear/reset operations are safe and deterministic");
            ControlIntegration();
            Console.WriteLine("ALL AUTHORITATIVE LYRIC CLOCK CHECKS PASSED (" + checks + ")");
            return 0;
        }
        catch (Exception error)
        { Console.Error.WriteLine(error); return 1; }
    }
}

