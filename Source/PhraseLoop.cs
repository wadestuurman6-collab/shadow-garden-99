using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace MusicBeePlugin;

// A gesture holds a snapshot of the song, lyric document, time base and rail.
// The audio clock is never changed by a hover or an unfinished drag.
public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private bool phraseDrag;
        private int phraseAnchor, gestureOffset, gestureDuration;
        private RectangleF gestureRail;
        private LyricsDocument gestureDocument;
        private readonly List<int> phraseRows = new List<int>();

        private bool CanPreviewWords => document != null && document.IsSynced &&
            !RootView.memoryMode && document.Lines.Count != 0;

        private bool GestureCurrent(int duration) => !controlStopped && UseStudioChrome &&
            seekIdentity == trackIdentity && gestureRail == studioSeek && duration > 0 &&
            (!phraseDrag || (CanPreviewWords && gestureDocument == document &&
            gestureOffset == lyricOffsetMs && duration == gestureDuration));

        private int PointerTime(int x, int duration) =>
            StudioTools.SeekPosition((x - studioSeek.Left) / studioSeek.Width, duration);

        private void BeginRailGesture(int x, bool shift)
        {
            int duration = AudioDuration();
            if (duration <= 0 || studioSeek.Width <= 0 || controlStopped) return;
            skipSeekClick = false;
            phraseDrag = shift;
            seekIdentity = trackIdentity;
            gestureDocument = document;
            gestureOffset = lyricOffsetMs;
            gestureRail = studioSeek;
            gestureDuration = duration;
            seekPreview = phraseAnchor = PointerTime(x, duration);
            phraseRows.Clear();
            if (shift && CanPreviewWords)
            {
                for (int i = 0; i < document.Lines.Count; ++i)
                {
                    LyricLine line = document.Lines[i];
                    if (!SignatureLayout.IsSeekable(document, line)) continue;
                    int start = RequiemTools.AudioTime(line.StartMs, gestureOffset, duration);
                    if (start >= duration) continue;
                    if (phraseRows.Count == 0 || start > RowTime(phraseRows.Count - 1))
                        phraseRows.Add(i);
                }
            }
            seekDragging = true;
            Capture = true;
            Invalidate();
        }

        private int RowTime(int slot) =>
            RequiemTools.AudioTime(gestureDocument.Lines[phraseRows[slot]].StartMs, gestureOffset, gestureDuration);

        private int RowAt(int time)
        {
            int lo = 0, hi = phraseRows.Count;
            while (lo < hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (RowTime(mid) <= time) lo = mid + 1;
                else hi = mid;
            }
            return Math.Max(0, lo - 1);
        }

        private bool PhraseBounds(out int start, out int end, out int first, out int last)
        {
            start = end = first = last = -1;
            if (!phraseDrag || phraseRows.Count == 0 || !GestureCurrent(AudioDuration())) return false;
            first = RowAt(Math.Min(phraseAnchor, seekPreview));
            last = RowAt(Math.Max(phraseAnchor, seekPreview));
            start = RowTime(first);
            LyricLine final = document.Lines[phraseRows[last]];
            end = last + 1 < phraseRows.Count ? RowTime(last + 1) : gestureDuration;
            if (LyricTimeline.HasConfirmedEnd(final))
            {
                int stop = RequiemTools.AudioTime(LyricTimeline.VocalEnd(final), gestureOffset, gestureDuration);
                if (stop >= start + 500L && stop > RowTime(last)) end = Math.Min(end, stop);
            }
            return RequiemTools.ValidRange(start, end, gestureDuration);
        }

        private void ClearRailGesture()
        {
            seekDragging = phraseDrag = false;
            gestureDocument = null;
            phraseRows.Clear();
            skipSeekClick = true;
            if (Capture) Capture = false;
            Invalidate();
        }

        private bool CancelRailGesture(KeyEventArgs e)
        {
            if (!seekDragging || e.KeyCode != Keys.Escape) return false;
            ClearRailGesture();
            e.Handled = e.SuppressKeyPress = true;
            return true;
        }

        private void FollowAfterJump()
        {
            if (flowBrowsing) FlowResumeFollow();
            if (signatureBrowsing) SignatureResumeFollow();
            if (parentPanel == null && immersiveControl != null && !immersiveControl.IsDisposed)
                immersiveControl.FollowAfterJump();
        }

        private void CommitRailGesture(int x)
        {
            int duration = AudioDuration();
            if (!GestureCurrent(duration)) { ClearRailGesture(); return; }
            seekPreview = PointerTime(x, duration);
            bool loop = phraseDrag;
            bool valid = PhraseBounds(out int a, out int b, out _, out _);
            ClearRailGesture();
            if (loop && !valid)
            {
                Flash("Choose at least half a second of synced lyrics.");
                return;
            }
            if (loop ? StartPractice(a, b) : SeekAudio(seekPreview))
                RootView.FollowAfterJump();
        }

        private void DrawPhrasePreview(Graphics g, bool signature)
        {
            int duration = AudioDuration();
            if (duration <= 0 || studioSeek.Width <= 0 ||
                (!seekDragging && !studioSeek.Contains(mousePosition)) ||
                (seekDragging && !GestureCurrent(duration))) return;
            int time = seekDragging ? seekPreview : PointerTime(mousePosition.X, duration);
            int index = CanPreviewWords ? FlowSungFocus((long)time + lyricOffsetMs) : -1;
            bool sung = index >= 0 && index < document.Lines.Count &&
                SignatureLayout.IsSeekable(document, document.Lines[index]);
            string lyric = sung ? document.Lines[index].Text : "Seek to this moment";
            string label = StudioTools.Clock(time);
            string hint = seekDragging ? "Release to seek" : sung ? "Shift + drag to loop" : "Drag to seek";
            float px = studioSeek.Left + studioSeek.Width * time / duration;
            Color accent = signature ? SignatureInk : purple;
            Color ink = signature ? SignatureInk : text;
            float cy = studioSeek.Top + studioSeek.Height * .5f;
            if (phraseDrag)
            {
                if (PhraseBounds(out int a, out int b, out int first, out int last))
                {
                    int count = last - first + 1;
                    label = StudioTools.Clock(a) + " – " + StudioTools.Clock(b);
                    hint = count == 1 ? "Loop 1 line" : "Loop " + count + " lines";
                    lyric = document.Lines[phraseRows[first]].Text;
                    if (count > 1) lyric += "\n" + document.Lines[phraseRows[last]].Text;
                    float l = studioSeek.Left + studioSeek.Width * a / duration;
                    float r = studioSeek.Left + studioSeek.Width * b / duration;
                    px = (l + r) / 2f;
                    using var wash = new SolidBrush(Color.FromArgb(65, gold));
                    using var pen = new Pen(gold, 3f);
                    using var cap = new SolidBrush(gold);
                    g.FillRectangle(wash, l, cy - 8, r - l, 16);
                    g.DrawLine(pen, l, cy, r, cy);
                    g.FillEllipse(cap, l - 4, cy - 4, 8, 8);
                    g.FillEllipse(cap, r - 4, cy - 4, 8, 8);
                    accent = gold;
                }
                else
                {
                    hint = "No loop";
                    lyric = sung ? "Extend the selection" : "Synced lyrics needed";
                }
            }
            else
            {
                using var dot = new SolidBrush(gold);
                g.FillEllipse(dot, px - 3.5f, cy - 3.5f, 7, 7);
            }
            float w = Math.Min(470f, ClientSize.Width - 28f);
            float h = Math.Min(84f, studioSeek.Top - LyricsTop - 12f);
            if (w < 125 || h < 46) return;
            float left = Math.Max(14, Math.Min(ClientSize.Width - w - 14, px - w / 2));
            var box = new RectangleF(left, studioSeek.Top - h - 8, w, h);
            if (signature)
            {
                signatureSeekPreviewBounds = box;
                signatureSeekPreviewPosition = time;
                signatureSeekPreviewLyric = lyric;
            }
            Color surface = signature ? SignatureShade(SignatureSurfaceColor, .65f) : panelBright;
            using var shape = RoundedRect(box, 12);
            using var fill = new LinearGradientBrush(box, surface,
                Color.FromArgb(255, FlowWordBlend(surface, Color.Black, .28f)), 90f);
            using var edge = new Pen(Color.FromArgb(130, accent));
            g.FillPath(fill, shape);
            g.DrawPath(edge, shape);
            Font small = GardenFont(8.8f, true);
            float labelWidth = g.MeasureString(label, small).Width + 4;
            DrawHeaderText(g, label, small, accent, new RectangleF(left + 13, box.Y + 6, w - 26, 19));
            using var sub = new SolidBrush(signature ? SignatureMutedInk : lavender);
            using var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
            if (w > labelWidth + g.MeasureString(hint, small).Width + 32)
                g.DrawString(hint, small, sub, new RectangleF(left + 12, box.Y + 6, w - 25, 19), right);
            using var brush = new SolidBrush(ink);
            using var format = new StringFormat { Trimming = StringTrimming.EllipsisWord, FormatFlags = StringFormatFlags.LineLimit };
            var body = new RectangleF(left + 12, box.Y + 28, w - 24, h - 31);
            Font font = GardenFont(11, true);
            if (body.Height < font.GetHeight(g) * 2) format.FormatFlags = StringFormatFlags.NoWrap;
            if (phraseDrag && lyric.Contains("\n") && body.Height >= font.GetHeight(g) * 2)
            {
                string[] lines = lyric.Split('\n');
                body.Height /= 2;
                format.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(lines[0], font, brush, body, format);
                body.Y += body.Height;
                g.DrawString(lines[lines.Length - 1], font, sub, body, format);
            }
            else g.DrawString(lyric, font, brush, body, format);
        }

        private void DrawEclipse(Graphics g, RectangleF r)
        {
            using var wash = new LinearGradientBrush(r, purpleDeep, panel, 55f);
            g.FillRectangle(wash, r);
            using var rim = new LinearGradientBrush(r, lavender, purple, 50f);
            using var dark = new SolidBrush(bg);
            using var spark = new SolidBrush(gold);
            using var orbit = new Pen(Color.FromArgb(110, lavender), .9f);
            g.DrawEllipse(orbit, r.X + 5, r.Y + 5, 44, 44);
            g.FillEllipse(rim, r.X + 12, r.Y + 12, 30, 30);
            g.FillEllipse(dark, r.X + 16, r.Y + 9, 28, 28);
            float x = r.X + 36, y = r.Y + 18;
            g.FillPolygon(spark, new[] { new PointF(x,y-7), new PointF(x+1.5f,y-1.5f),
                new PointF(x+6,y), new PointF(x+1.5f,y+1.5f), new PointF(x,y+7),
                new PointF(x-1.5f,y+1.5f), new PointF(x-6,y), new PointF(x-1.5f,y-1.5f) });
        }
    }
}
