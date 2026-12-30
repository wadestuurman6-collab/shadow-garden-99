using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace MusicBeePlugin
{
    internal sealed class QuickSyncDialog : Form
    {
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly Control root;
        private readonly object document;
        private readonly string track;
        private readonly int original;
        private readonly Label offset;
        private readonly Label status;
        private readonly Button compare;
        private readonly Button save;
        private int adjusted;
        private bool hearingOriginal;
        private bool ownsPreview;
        private bool committed;
        private long previewSerial;

        public static void AddMenu(Control view, ContextMenuStrip menu)
        {
            if (view == null || menu == null || menu.IsDisposed) return;
            int index = 0;
            for (int i = 0; i < menu.Items.Count; i++)
            {
                if (menu.Items[i].Name == "ShadowGardenQuickSync") return;
                if (menu.Items[i].Text == "Fix lyric sync") index = i;
            }
            var item = new ToolStripMenuItem("Quick sync (Ctrl+Alt+T)");
            item.Name = "ShadowGardenQuickSync";
            item.Tag = view;
            item.Click += new EventHandler(OpenFromMenu);
            menu.Items.Insert(index, item);
        }

        private static void OpenFromMenu(object sender, EventArgs e)
        {
            var item = sender as ToolStripMenuItem;
            if (item != null) Open(item.Tag as Control);
        }

        public static bool HandleKey(Control view, KeyEventArgs e)
        {
            if (e == null || e.KeyData != (Keys.Control | Keys.Alt | Keys.T)) return false;
            e.Handled = true;
            e.SuppressKeyPress = true;
            Open(view);
            return true;
        }

        public static void Open(Control view)
        {
            if (view == null || view.IsDisposed) return;
            try
            {
                var root = Call(view, "get_RootView", null) as Control;
                if (root == null || root.IsDisposed || (bool)Read(root, "controlStopped")) return;
                CheckTrack(root);
                var document = Read(root, "document");
                var track = Read(root, "trackIdentity") as string;
                if (document == null || String.IsNullOrWhiteSpace(track) || !(bool)Read(document, "IsSynced"))
                {
                    MessageBox.Show(view, "Play a song with synced lyrics to use Quick sync.", "Quick sync",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if ((bool)Read(root, "timingPreviewActive"))
                {
                    MessageBox.Show(view, "Save or undo the open timing preview before starting Quick sync.", "Quick sync",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                using (var dialog = new QuickSyncDialog(root, document, track))
                {
                    Form owner = view.FindForm();
                    if (owner == null) owner = root.FindForm();
                    if (owner == null) dialog.ShowDialog();
                    else dialog.ShowDialog(owner);
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(view, ErrorText(error), "Quick sync", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private QuickSyncDialog(Control root, object document, string track)
        {
            this.root = root;
            this.document = document;
            this.track = track;
            original = adjusted = (int)Read(root, "lyricOffsetMs");

            Text = "Shadow Garden · Quick sync";
            AccessibleName = "Quick sync";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(500, 348);
            BackColor = Color.FromArgb(20, 16, 31);
            ForeColor = Color.FromArgb(243, 235, 255);

            string song = Read(root, "title") as string;
            if (String.IsNullOrWhiteSpace(song)) song = "Current song";
            MakeLabel(song, 16, 14, 468, 27, ForeColor);
            offset = MakeLabel("", 16, 45, 468, 29, Color.FromArgb(220, 190, 255));
            MakeLabel("Move the lyric highlight to match what you hear.", 16, 80, 468, 24,
                Color.FromArgb(193, 180, 213));

            MakeButton("Lyrics earlier 100 ms", 16, 109, 228, new EventHandler(Nudge), 100);
            MakeButton("Lyrics later 100 ms", 256, 109, 228, new EventHandler(Nudge), -100);
            MakeButton("Earlier 25 ms", 16, 150, 228, new EventHandler(Nudge), 25);
            MakeButton("Later 25 ms", 256, 150, 228, new EventHandler(Nudge), -25);
            MakeButton("Replay current line", 16, 197, 148, new EventHandler(Replay), null);
            MakeButton("Play / pause", 176, 197, 148, new EventHandler(Playback), null);
            compare = MakeButton("Preview original", 336, 197, 148, new EventHandler(Compare), null);

            string guidance = PerSongEnabled() ? "Replay gives you a two-second lead-in." :
                "In Fix lyric sync, choose This song only and save to enable Quick sync saves.";
            status = MakeLabel(guidance, 16, 242, 468, 49,
                Color.FromArgb(193, 180, 213));
            save = MakeButton("Save for this song", 16, 300, 305, new EventHandler(Save), null);
            save.BackColor = Color.FromArgb(108, 64, 161);
            var cancel = MakeButton("Cancel", 333, 300, 151, null, null);
            cancel.DialogResult = DialogResult.Cancel;
            CancelButton = cancel;
            RefreshReadout();
        }

        private Label MakeLabel(string text, int x, int y, int width, int height, Color color)
        {
            var label = new Label();
            label.Text = text;
            label.SetBounds(x, y, width, height);
            label.ForeColor = color;
            label.AutoEllipsis = true;
            label.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(label);
            return label;
        }

        private Button MakeButton(string text, int x, int y, int width, EventHandler action, object tag)
        {
            var button = new Button();
            button.Text = text;
            button.AccessibleName = text;
            button.Tag = tag;
            button.SetBounds(x, y, width, 34);
            button.BackColor = Color.FromArgb(51, 36, 74);
            button.ForeColor = ForeColor;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Color.FromArgb(102, 72, 137);
            if (action != null) button.Click += action;
            Controls.Add(button);
            return button;
        }

        private static FieldInfo FindField(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name, Members);
            if (field == null) throw new MissingFieldException(target.GetType().FullName, name);
            return field;
        }

        private static object Read(object target, string name)
        {
            return FindField(target, name).GetValue(target);
        }

        private static object Call(object target, string name, object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(name, Members);
            if (method == null) throw new MissingMethodException(target.GetType().FullName, name);
            return method.Invoke(target, args);
        }

        private static void CheckTrack(Control target)
        {
            var handler = Read(target, "TrackCheckRequested") as EventHandler;
            if (handler != null) handler(target, EventArgs.Empty);
        }

        private static string ErrorText(Exception error)
        {
            var invocation = error as TargetInvocationException;
            if (invocation != null && invocation.InnerException != null) return invocation.InnerException.Message;
            return error.Message;
        }

        private bool PerSongEnabled()
        {
            return (bool)Read(root, "perSongTiming");
        }

        private bool SameSong()
        {
            return !root.IsDisposed && !(bool)Read(root, "controlStopped") &&
                Object.ReferenceEquals(Read(root, "document"), document) &&
                String.Equals(Read(root, "trackIdentity") as string, track, StringComparison.Ordinal);
        }

        private bool OwnsCurrentPreview()
        {
            return ownsPreview && (bool)Read(root, "timingPreviewActive") &&
                (long)Read(root, "timingPreviewSerial") == previewSerial &&
                (long)Read(root, "timingChangeSerial") == previewSerial &&
                (int)Read(root, "timingPreviewExpectedOffset") == (int)Read(root, "lyricOffsetMs");
        }

        private bool CheckContext()
        {
            if (!root.IsDisposed) CheckTrack(root);
            if (!SameSong())
            {
                status.Text = "The song or lyrics changed. Close Quick sync and reopen it for this track.";
                return false;
            }
            bool active = (bool)Read(root, "timingPreviewActive");
            if (active != OwnsCurrentPreview() || (ownsPreview && !active) ||
                (!ownsPreview && (int)Read(root, "lyricOffsetMs") != original))
            {
                status.Text = "Timing changed elsewhere. Close Quick sync and open it again.";
                return false;
            }
            return true;
        }

        private void Preview(int value)
        {
            Call(root, "PreviewLyricOffset", new object[] { value });
            ownsPreview = (bool)Read(root, "timingPreviewActive");
            if (!ownsPreview) throw new InvalidOperationException("The timing preview could not be started.");
            previewSerial = (long)Read(root, "timingPreviewSerial");
        }

        private void RefreshReadout()
        {
            int shown = hearingOriginal ? original : adjusted;
            string timing = shown == 0 ? "Original lyric timing (0 ms)" :
                Math.Abs(shown).ToString() + " ms " + (shown > 0 ? "earlier" : "later");
            offset.Text = (hearingOriginal || adjusted == original ? "Saved  ·  " : "Preview  ·  ") + timing;
            compare.Text = hearingOriginal ? "Preview adjustment" : "Preview original";
            compare.AccessibleName = compare.Text;
            compare.Enabled = adjusted != original;
            save.Enabled = adjusted != original && PerSongEnabled();
        }

        private void Nudge(object sender, EventArgs e)
        {
            try
            {
                if (!CheckContext()) return;
                int value = Math.Max(-3000, Math.Min(3000, adjusted + (int)((Button)sender).Tag));
                Preview(value);
                adjusted = value;
                hearingOriginal = false;
                status.Text = PerSongEnabled() ? "Previewing your adjustment. Save it when the words line up." :
                    "Preview only. In Fix lyric sync, choose This song only and save to enable Quick sync saves.";
                RefreshReadout();
            }
            catch (Exception error) { status.Text = ErrorText(error); }
        }

        private void Compare(object sender, EventArgs e)
        {
            try
            {
                if (!CheckContext()) return;
                Preview(hearingOriginal ? adjusted : original);
                hearingOriginal = !hearingOriginal;
                status.Text = hearingOriginal ? "Showing the original timing." : "Showing your timing adjustment.";
                RefreshReadout();
            }
            catch (Exception error) { status.Text = ErrorText(error); }
        }

        private void Replay(object sender, EventArgs e)
        {
            try
            {
                if (CheckContext()) Call(root, "ReplayCurrentLine", null);
            }
            catch (Exception error) { status.Text = ErrorText(error); }
        }

        private void Playback(object sender, EventArgs e)
        {
            try
            {
                if (CheckContext()) Call(root, "PlaybackAction", new object[] { "play" });
            }
            catch (Exception error) { status.Text = ErrorText(error); }
        }

        private void Save(object sender, EventArgs e)
        {
            try
            {
                if (!CheckContext()) return;
                if (!PerSongEnabled())
                {
                    status.Text = "In Fix lyric sync, save a correction for This song only to enable Quick sync saves.";
                    return;
                }
                if (hearingOriginal)
                {
                    Preview(adjusted);
                    hearingOriginal = false;
                    RefreshReadout();
                }
                if (!(bool)Call(root, "TrySaveLyricOffsetScope", new object[] { false }))
                {
                    status.Text = "Couldn't save timing. " + (Read(root, "LastTimingSaveError") as string);
                    return;
                }
                committed = true;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception error) { status.Text = ErrorText(error); }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try
            {
                if (!committed && SameSong() && OwnsCurrentPreview()) Call(root, "CancelTimingPreview", null);
            }
            finally { base.OnFormClosed(e); }
        }
    }
}
