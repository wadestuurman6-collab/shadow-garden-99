using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using MusicBeePlugin;

internal static class QuickSyncChecks
{
    private const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const string FirstTrack = "quick-sync-fixture-a";
    private const string SecondTrack = "quick-sync-fixture-b";
    private static int checks;
    private static int position = 7600;
    private static int seeks;

    private static object Read(object target, string member)
    {
        return target.GetType().GetField(member, Instance).GetValue(target);
    }

    private static object Invoke(object target, string method, params object[] args)
    {
        return target.GetType().GetMethod(method, Instance).Invoke(target, args);
    }

    private static void Verify(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException(description);
        Console.WriteLine("PASS " + description);
        checks++;
    }

    private static IEnumerable<Control> ControlsOf(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (Control descendant in ControlsOf(child)) yield return descendant;
        }
    }

    private static Button ButtonWith(Form dialog, string text)
    {
        return ControlsOf(dialog).OfType<Button>().Single(button => button.Text == text);
    }

    private static void InDialog(Action open, Action<Form> interact)
    {
        Exception failure = null;
        bool opened = false;
        using (var timer = new System.Windows.Forms.Timer { Interval = 15 })
        {
            timer.Tick += delegate
            {
                Form dialog = Application.OpenForms.Cast<Form>().FirstOrDefault(form =>
                    form.GetType().FullName == "MusicBeePlugin.QuickSyncDialog" && form.Visible);
                if (dialog == null) return;
                timer.Stop();
                opened = true;
                try
                {
                    dialog.Opacity = 0;
                    interact(dialog);
                }
                catch (Exception error) { failure = error; }
                finally { if (!dialog.IsDisposed && dialog.Visible) dialog.Close(); }
            };
            timer.Start();
            open();
            // Also accepts a menu which schedules its callback after the drop-down closes.
            DateTime deadline = DateTime.UtcNow.AddSeconds(1);
            while (!opened && DateTime.UtcNow < deadline)
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
        }
        if (failure != null) throw new InvalidOperationException("Quick sync interaction failed.", failure);
        if (!opened) throw new InvalidOperationException("The requested Quick sync entry point did not open its dialog.");
    }

    private static void Hotkey(Plugin.KaraokeLyricsControl view)
    {
        var key = new KeyEventArgs(Keys.Control | Keys.Alt | Keys.T);
        Invoke(view, "OnKeyDown", key);
        Verify(key.Handled && key.SuppressKeyPress, "Ctrl+Alt+T is handled by the real lyrics control");
    }

    private static ToolStripMenuItem OpenMenu(Plugin.KaraokeLyricsControl view)
    {
        Invoke(view, "OnLyricsMouseClick", view, new MouseEventArgs(MouseButtons.Right, 1, 20, 110, 0));
        var menus = (IEnumerable<ContextMenuStrip>)Read(view, "ownedContextMenus");
        ContextMenuStrip menu = menus.Last();
        var items = menu.Items.OfType<ToolStripMenuItem>().ToList();
        ToolStripMenuItem quick = items.Single(item => item.Name == "ShadowGardenQuickSync");
        Verify(items.IndexOf(quick) + 1 == items.FindIndex(item => item.Text == "Fix lyric sync"),
            "Quick sync is immediately above the existing Fix lyric sync command in the real context menu");
        return quick;
    }

    private static Plugin.LyricsDocument Song()
    {
        return Plugin.LyricsLoader.ParseLrc("[00:01.000]Light on the avenue\n[00:06.000]Turn the corner slowly\n[00:11.000]Find another light", 30000, "Original fixture");
    }

    private static int Offset(Plugin.KaraokeLyricsControl view)
    {
        return (int)Read(view, "lyricOffsetMs");
    }

    private static void Snapshot(Form dialog, string path)
    {
        using (var image = new Bitmap(dialog.Width, dialog.Height))
        {
            dialog.DrawToBitmap(image, new Rectangle(Point.Empty, dialog.Size));
            image.Save(path, ImageFormat.Png);
        }
    }

    [STAThread]
    private static int Main(string[] args)
    {
        string folder = Path.Combine(Path.GetTempPath(), "ShadowGarden-QuickSync-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string preferences = Path.Combine(folder, "v4-display.ini");
        File.WriteAllText(preferences, "perSongTiming=True\noffset=0\n");
        try
        {
            Application.EnableVisualStyles();
            var api = new Plugin.MusicBeeApiInterface
            {
                NowPlaying_GetDuration = delegate { return 30000; },
                Player_GetPosition = delegate { return position; },
                Player_SetPosition = delegate(int value) { position = value; seeks++; return true; },
                Player_GetPlayState = delegate { return Plugin.PlayState.Paused; }
            };
            using (var host = new Form { ClientSize = new Size(520, 650), ShowInTaskbar = false, Opacity = 0,
                StartPosition = FormStartPosition.Manual, Location = new Point(-12000, -12000) })
            using (var view = new Plugin.KaraokeLyricsControl(api) { Dock = DockStyle.Fill, CacheFolder = folder })
            {
                host.Controls.Add(view);
                host.Show();
                ((System.Windows.Forms.Timer)Read(view, "timer")).Stop();
                view.SetTrackIdentity(FirstTrack);
                view.SetTrackHeader("Original fixture", "Light on the avenue");
                view.SetLyrics(Song());
                string firstTiming = (string)Invoke(view, "OffsetFile", FirstTrack);
                string secondTiming = (string)Invoke(view, "OffsetFile", SecondTrack);
                Directory.CreateDirectory(Path.GetDirectoryName(secondTiming));
                File.WriteAllText(secondTiming, "-40");
                string committedPreferences = File.ReadAllText(preferences);
                ToolStripMenuItem menuItem = OpenMenu(view);
                InDialog(menuItem.PerformClick, delegate(Form dialog)
                {
                    Verify(Offset(view) == 0 && !ButtonWith(dialog, "Save for this song").Enabled,
                        "A fresh dialog starts with the current timing and requires an adjustment before saving");
                    ButtonWith(dialog, "Lyrics earlier 100 ms").PerformClick();
                    Verify(Offset(view) == 100 && (bool)Read(view, "timingPreviewActive"),
                        "Earlier 100 ms previews exactly a 100 ms advance");
                    ButtonWith(dialog, "Later 25 ms").PerformClick();
                    Verify(Offset(view) == 75, "The fine nudge previews a 25 ms delay relative to the adjustment");
                    Verify(File.ReadAllText(preferences) == committedPreferences && !File.Exists(firstTiming),
                        "Previewing timing does not write settings or song timing");
                    ButtonWith(dialog, "Preview original").PerformClick();
                    Verify(Offset(view) == 0, "Original comparison returns to the prior timing");
                    ButtonWith(dialog, "Preview adjustment").PerformClick();
                    Verify(Offset(view) == 75, "The comparison restores the proposed adjustment");
                    Verify(ControlsOf(dialog).OfType<Button>().All(button => button.Parent.ClientRectangle.Contains(button.Bounds)),
                        "Every timing and playback button fits inside the dialog");
                    if (args.Length > 0) Snapshot(dialog, Path.GetFullPath(args[0]));
                    ButtonWith(dialog, "Replay current line").PerformClick();
                    Verify(seeks == 1 && position == 3925, "Replay starts two seconds before the active lyric with the preview offset applied");
                    ButtonWith(dialog, "Cancel").PerformClick();
                });
                Verify(Offset(view) == 0 && !(bool)Read(view, "timingPreviewActive") && !File.Exists(firstTiming) &&
                    File.ReadAllText(preferences) == committedPreferences, "Cancel restores the original timing and leaves disk unchanged");

                InDialog(delegate { Hotkey(view); }, delegate(Form dialog)
                {
                    ButtonWith(dialog, "Lyrics earlier 100 ms").PerformClick();
                    ButtonWith(dialog, "Preview original").PerformClick();
                    ButtonWith(dialog, "Save for this song").PerformClick();
                    Verify(dialog.DialogResult == DialogResult.OK, "Saving accepts the dialog with its adjustment");
                });
                Verify(Offset(view) == 100 && File.ReadAllText(firstTiming) == "100" && File.ReadAllText(secondTiming) == "-40" &&
                    (bool)Read(view, "perSongTiming"), "Saving commits the proposed timing for this song while preserving another song's adjustment");

                InDialog(delegate { Hotkey(view); }, delegate(Form dialog)
                {
                    ButtonWith(dialog, "Lyrics earlier 100 ms").PerformClick();
                    EventHandler advanceTrack = delegate { view.SetTrackIdentity(SecondTrack); view.SetLyrics(Song()); };
                    view.TrackCheckRequested += advanceTrack;
                    try { ButtonWith(dialog, "Save for this song").PerformClick(); }
                    finally { view.TrackCheckRequested -= advanceTrack; }
                    Verify(File.ReadAllText(firstTiming) == "100" && File.ReadAllText(secondTiming) == "-40" && Offset(view) == -40,
                        "A track change detected during Save rejects the stale adjustment");
                    ButtonWith(dialog, "Cancel").PerformClick();
                });
                Verify(Offset(view) == -40 && !(bool)Read(view, "timingPreviewActive"),
                    "Closing the stale dialog leaves the new song's committed timing in place");
                view.SetTrackIdentity(FirstTrack);
                Verify(Offset(view) == 100, "The saved adjustment reloads when returning to the first song");

                InDialog(delegate { Hotkey(view); }, delegate(Form dialog)
                {
                    ButtonWith(dialog, "Later 25 ms").PerformClick();
                    Invoke(view, "PreviewLyricOffset", 480);
                    ButtonWith(dialog, "Cancel").PerformClick();
                });
                Verify(Offset(view) == 480 && (bool)Read(view, "timingPreviewActive"),
                    "Cancel leaves a newer timing preview owned by another action alone");
                Invoke(view, "CancelTimingPreview");
                view.Stop();
            }

            string globalFolder = Path.Combine(folder, "global-mode");
            Directory.CreateDirectory(globalFolder);
            string globalPreferences = Path.Combine(globalFolder, "v4-display.ini");
            File.WriteAllText(globalPreferences, "perSongTiming=False\noffset=60\n");
            string globalOriginal = File.ReadAllText(globalPreferences);
            using (var host = new Form { ClientSize = new Size(520, 650), ShowInTaskbar = false, Opacity = 0,
                StartPosition = FormStartPosition.Manual, Location = new Point(-12000, -12000) })
            using (var view = new Plugin.KaraokeLyricsControl(api) { Dock = DockStyle.Fill, CacheFolder = globalFolder })
            {
                host.Controls.Add(view);
                host.Show();
                ((System.Windows.Forms.Timer)Read(view, "timer")).Stop();
                view.SetTrackIdentity(FirstTrack);
                view.SetTrackHeader("Original fixture", "Global calibration fixture");
                view.SetLyrics(Song());
                InDialog(delegate { Hotkey(view); }, delegate(Form dialog)
                {
                    ButtonWith(dialog, "Lyrics earlier 100 ms").PerformClick();
                    Verify(Offset(view) == 160 && !ButtonWith(dialog, "Save for this song").Enabled,
                        "With global timing active, Quick sync allows previews and disables per-song Save");
                    ButtonWith(dialog, "Cancel").PerformClick();
                });
                Verify(Offset(view) == 60 && !(bool)Read(view, "perSongTiming") && File.ReadAllText(globalPreferences) == globalOriginal,
                    "Closing a global timing preview preserves the committed offset and timing scope");
                view.Stop();
            }
            Console.WriteLine("Quick sync checks passed: " + checks);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            // Delete only the unique test directory created above.
            string temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (Path.GetFullPath(folder).StartsWith(temp + "ShadowGarden-QuickSync-", StringComparison.OrdinalIgnoreCase))
                Directory.Delete(folder, true);
        }
    }
}
