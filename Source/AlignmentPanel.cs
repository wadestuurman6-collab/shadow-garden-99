using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.IO;

namespace MusicBeePlugin;

public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private LyricsDocument alignmentOriginal;
        private VocalAlignment alignment;
        private Form alignmentWindow;
        private CancellationTokenSource alignmentAnalysis;
        private bool AlignmentHighlightsActive => alignment != null && ReferenceEquals(document, alignment.Preview)
            && (alignment.Highlights.Count > 0 || alignment.Events.Length > 0);

        private void StopAlignment()
        {
            alignmentAnalysis?.Cancel();
            alignmentWindow?.Close();
            alignmentWindow = null;
            alignment = null;
            alignmentOriginal = null;recipe=null;
        }

        private bool DrawAlignmentSyllable(Graphics g, LyricWord word, Font font, RectangleF bounds,
            StringFormat sf, PointF origin, long position, Color baseInk)
        {
            if (!RootView.AlignmentHighlightsActive || !RootView.alignment.Highlights.TryGetValue(word, out var parts)) return false;
            VocalAlignment.Syllable part = null;
            foreach (var candidate in parts)
                if (position >= candidate.Start && position < candidate.End) { part = candidate; break; }
            if (part == null) return false;

            float left = MeasureWord(g, part.Prefix, font, sf);
            float right = MeasureWord(g, part.Through, font, sf);
            if (right <= left) return false;
            // Draw the whole shaped word through two clips. Kerning and wrapping
            // are identical on both sides of a syllable boundary.
            using (var pending = new SolidBrush(FlowWordBlend(baseInk, lavender, .60f)))
                g.DrawString(word.Text, font, pending, origin, sf);
            void Reveal(float begin, float end, Color ink)
            {
                if (end<=begin) return;
                var state = g.Save();
                try
                {
                    g.SetClip(new RectangleF(origin.X+begin,origin.Y-3,end-begin,bounds.Height+6), CombineMode.Intersect);
                    using (var brush = new SolidBrush(ink)) g.DrawString(word.Text, font, brush, origin, sf);
                }
                finally { g.Restore(state); }
            }
            Reveal(0,left,FlowWordBlend(text, purple, .30f));
            Reveal(left,right+((part==parts[parts.Length-1]) ? 2 : 0),gold);
            if (RootView.wordUnderline)
            {
                float baseline = Math.Min(bounds.Bottom-2,origin.Y+font.GetHeight(g)+1);
                float progress = reduceMotion ? 1 : (float)(position-part.Start)/(part.End-part.Start);
                using (var pen = new Pen(gold, Math.Max(1f, font.SizeInPoints*.06f)))
                    g.DrawLine(pen,origin.X+left,baseline,origin.X+left+(right-left)*progress,baseline);
            }
            return true;
        }

        private void OpenAlignment()
        {
            if (parentPanel != null) { RootView.OpenAlignment(); return; }
            if (controlStopped || IsDisposed) return;
            if (alignmentWindow != null && !alignmentWindow.IsDisposed) { alignmentWindow.Activate(); return; }
            if (timingPreviewActive) { Flash("Finish the Quick Sync preview first."); return; }
            if (alignment == null || !ReferenceEquals(alignment.Preview, document))
            {
                alignment = null;
                alignmentOriginal = document;
            }
            var original = alignmentOriginal;
            if (original == null || !original.IsSynced) { Flash("Load timed lyrics to align vocals."); return; }
            var timed = original.Lines.Where(l => SignatureLayout.IsSeekable(original,l) && l.EndMs>l.StartMs).ToList();
            if (timed.Count == 0) { Flash("No timed vocal lines found."); return; }

            var song = trackIdentity;
            var window = RequiemWindow("Vocal alignment", new Size(730,555));
            alignmentWindow = window;
            window.MinimumSize = new Size(635,475);
            var scroll = new Panel { Dock=DockStyle.Fill, AutoScroll=true, BackColor=bg };
            var area = new TableLayoutPanel { Dock=DockStyle.Top, BackColor=bg, AutoSize=true, ColumnCount=1,
                MinimumSize=new Size(560,0), Padding=new Padding(2) };
            area.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            scroll.Controls.Add(area);
            window.Controls.Add(scroll);
            Label Caption(string s, Color ink, int height)
            {
                var label = new Label { AutoEllipsis=true, UseMnemonic=false, Dock=DockStyle.Top,
                    Height=height, Text=s, ForeColor=ink, TextAlign=ContentAlignment.MiddleLeft, Margin=new Padding(4,1,4,1) };
                area.Controls.Add(label);
                return label;
            }
            FlowLayoutPanel Row()
            {
                var row = new FlowLayoutPanel { Dock=DockStyle.Top, AutoSize=true, WrapContents=true, Margin=new Padding(0) };
                area.Controls.Add(row);
                return row;
            }
            Caption("VOCAL ALIGNMENT     /     " + title, gold, 28);
            Caption("Analyse local vocals to refine line and estimated word starts. Exact word cues stay fixed unless you set drift marks.", lavender, 43);
            var options = Row();
            var parts = new CheckBox { Text="Highlight estimated syllables", Checked=true, AutoSize=true, ForeColor=text,
                Margin=new Padding(4,8,18,9) };
            int[] events = alignment?.Events;
            var useAudio = new CheckBox { Text="Use detected entrances", Enabled=events != null && events.Length>0,
                Checked=events != null && events.Length>0, AutoSize=true, ForeColor=text, Margin=parts.Margin };
            options.Controls.AddRange(new Control[] { parts, useAudio });
            Caption("DRIFT CORRECTION     /     optional", gold, 27);
            Caption("Choose an early and a late line. Mark each when the vocal starts, or enter a shift in ms. Positive values move lyrics later. Timing changes gradually between marks.", lavender, 47);
            var boxes = new ComboBox[2];
            var shifts = new NumericUpDown[2];
            Label status = null;
            bool Current() => !controlStopped && !window.IsDisposed && alignmentWindow == window && trackIdentity == song
                && !timingPreviewActive && ReferenceEquals(document,alignment?.Preview ?? original);
            for (int j=0; j<2; j++)
            {
                int index=j;
                string mark = j == 0 ? "A" : "B";
                var row = Row();
                var box = boxes[j] = new ComboBox { Width=307, DropDownStyle=ComboBoxStyle.DropDownList,
                    FlatStyle=FlatStyle.Flat, ForeColor=text, BackColor=panelBright,
                    Margin=new Padding(4,9,7,4), AccessibleName="Line at mark " + mark };
                box.BeginUpdate();
                int number=0;
                foreach (var l in timed)
                {
                    string sample = memoryMode ? "" : (l.Text ?? "").Replace('\n',' ').Replace('\r',' ').Trim();
                    box.Items.Add((++number) + "    " + StudioTools.Clock((int)LyricTimeline.VocalStart(l)) + "    "
                        + sample.Substring(0,Math.Min(45,sample.Length)));
                }
                box.EndUpdate();
                box.SelectedIndex = index == 0 ? 0 : timed.Count-1;
                var shift = shifts[j] = EncoreNumber("Shift " + mark + " in milliseconds", -5000, 5000, 0, 84);
                shift.Increment=10;
                box.SelectedIndexChanged += delegate { shift.Value=0; };
                var capture = RequiemButton("Mark " + mark, () => {
                    if (!Current() || api.Player_GetPosition == null) { status.Text="Open this panel again with the current track."; return; }
                    long delta = AudioPosition() + lyricOffsetMs - LyricTimeline.VocalStart(timed[box.SelectedIndex]);
                    if (Math.Abs(delta)>5000) { status.Text="Mark within 5 seconds of the selected line."; return; }
                    shift.Value=delta;
                    status.Text="Mark " + mark + " captured. Choose Preview to apply.";
                });
                row.Controls.AddRange(new Control[] {box, shift, capture});
            }
            Caption("PREVIEW     /     save to reuse on this song", gold, 27);
            status = Caption(alignment == null ? "Lyrics and media files stay untouched. Close to keep the preview until the song changes."
                : "Preview active. Restore the original here, or make a fresh preview from the original timing.", lavender, 50);
            status.BackColor=panelBright;
            status.Padding=new Padding(8,0,8,0);
            var actions=Row();
            Button analyse=null, preview=null, restore=null;
            var autoSave=new CheckBox{Text="Auto-save previews",AutoSize=true,ForeColor=text};
            void Apply()
            {
                if (!Current()) { status.Text="Lyrics changed. Close and reopen this panel."; return; }
                try
                {
                    int a=(int)shifts[0].Value, b=(int)shifts[1].Value;
                    var result = new VocalAlignment(original, lyricOffsetMs, useAudio.Checked ? events : null, parts.Checked,
                        LyricTimeline.VocalStart(timed[boxes[0].SelectedIndex]), a,
                        LyricTimeline.VocalStart(timed[boxes[1].SelectedIndex]), b);
                    recipe=new TimingRecipe{Fingerprint=LyricFingerprint(original),Offset=lyricOffsetMs,Hits=result.Events,Parts=parts.Checked,
                        A=LyricTimeline.VocalStart(timed[boxes[0].SelectedIndex]),B=LyricTimeline.VocalStart(timed[boxes[1].SelectedIndex]),ShiftA=a,ShiftB=b};
                    alignment=result;
                    SetLyrics(result.Preview);
                    if(autoSave.Checked)WriteTiming(false);
                    restore.Enabled=true;
                    status.Text = "Preview active   ·   " + result.AdjustedLines + " lines moved   ·   " + result.AdjustedWords
                        + " word starts refined   ·   " + result.Parts + " estimated syllable highlights."
                        + (lyricsFlow ? "" : " Choose Flow to see syllables.");
                }
                catch (ArgumentException error) { status.Text=error.Message; }
            }
            async void Analyse()
            {
                if (alignmentAnalysis != null) { alignmentAnalysis.Cancel(); return; }
                if (!Current()) { status.Text="Lyrics changed. Close and reopen this panel."; return; }
                string path = SingingSource();
                int duration = AudioDuration();
                int startOffset = lyricOffsetMs;
                if (path.Length==0 || duration <= 0 || duration>1200000)
                { status.Text="Choose a local song up to 20 minutes long."; return; }
                if (!SingingEngineFiles.Installed)
                { status.Text="Set up the local AI engine in Singing Room first. Manual marks and syllables work without it."; return; }
                if (singingPreparation != null || coachWindow?.IsAnalysing==true) { status.Text="Wait for the other vocal analysis to finish."; return; }
                var pending = new CancellationTokenSource();
                alignmentAnalysis = pending;
                try
                {
                    analyse.Text="Cancel";
                    preview.Enabled=restore.Enabled=false;
                    status.Text="Checking for saved vocal stems…";
                    string input=path;
                    foreach (string profile in new[] {"studio","fast"})
                    {
                        var folder=Path.Combine(SingingEngineFiles.Shared,"stems",SingingTools.CacheKey(path, profile));
                        var backing=SingingTools.ReadBacking(folder,duration);
                        if (backing != null && backing.HasVocals && File.Exists(backing.VocalsPath)) { input=backing.VocalsPath; break; }
                    }
                    var progress=new Progress<string>(s => {
                        if (Current() && pending == alignmentAnalysis) status.Text=s;
                    });
                    var hits = await Task.Run(() => AlignmentWorker.Detect(input,input!=path,duration,progress,pending.Token));
                    if (pending.IsCancellationRequested || !Current() || startOffset!=lyricOffsetMs || duration!=AudioDuration() || path!=SingingSource())
                    { if (!window.IsDisposed) status.Text="Song or timing changed. Results discarded."; return; }
                    events=hits;
                    useAudio.Enabled=useAudio.Checked=true;
                    Apply();
                }
                catch (Exception ex)
                {
                    if (!window.IsDisposed) status.Text = pending.IsCancellationRequested ? "Analysis cancelled."
                        : ex is InvalidOperationException ? ex.Message : "Could not analyse the local source. Check the Singing Room engine.";
                }
                finally
                {
                    if (alignmentAnalysis==pending) alignmentAnalysis=null;
                    pending.Dispose();
                    if (!window.IsDisposed) { analyse.Text="Analyse vocals"; preview.Enabled=true; restore.Enabled=alignment!=null; }
                }
            }
            analyse=RequiemButton("Analyse vocals", Analyse);
            preview=RequiemButton("Preview", Apply);
            preview.BackColor=purpleDeep;
            restore=RequiemButton("Restore original", () => {
                if (!Current()) { status.Text="Lyrics changed. Close and reopen this panel."; return; }
                alignment=null;
                SetLyrics(original);
                shifts[0].Value=shifts[1].Value=0;
                restore.Enabled=false;
                status.Text="Original lyrics and timing restored.";
            });
            restore.Enabled=alignment!=null;
            actions.Controls.AddRange(new Control[] {analyse,preview,restore,RequiemButton("Close",window.Close)});
            var saveRow=Row();saveRow.Controls.Add(autoSave);
            saveRow.Controls.Add(RequiemButton("Save timing",()=>{
                status.Text=Current() && WriteTiming(false)?"Timing saved for the next time this exact lyric source loads.":"Preview a correction first, then save it for this song.";
            }));
            saveRow.Controls.Add(RequiemButton("Forget saved",()=>{
                if(!Current())return;
                status.Text=WriteTiming(true)?"Saved timing cleared. Restore original to end this preview.":"Could not clear the saved timing.";
            }));
            window.FormClosed += delegate {
                if (alignmentWindow!=window) return;
                alignmentAnalysis?.Cancel();
                alignmentAnalysis=null;
                alignmentWindow=null;
            };
            window.Show(FindForm());
        }
    }
}
