using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using MusicBeePlugin;
internal static class StudioWorkflowChecks
{
    private static int checks, position = 9000, seeks;
    private static readonly BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static object Get(object obj, string name) { return obj.GetType().GetField(name, Hidden).GetValue(obj); }
    private static void Set(object obj, string name, object value) { obj.GetType().GetField(name, Hidden).SetValue(obj, value); }
    private static object Call(object obj, string name, params object[] args) { return obj.GetType().GetMethod(name, Hidden).Invoke(obj, args); }
    private static void Verify(bool value, string label) { checks++; if (!value) throw new Exception("FAILED: " + label); Console.WriteLine("PASS " + label); }
    private static IEnumerable<Control> All(Control parent) { foreach(Control child in parent.Controls) { yield return child; foreach(var item in All(child)) yield return item; } }
    private static T Find<T>(Control window, string name) where T:Control { return All(window).OfType<T>().First(c => c.Text == name || c.AccessibleName == name); }
    private static void Click(Control window, string name) { Find<Button>(window, name).PerformClick(); Application.DoEvents(); }
    [STAThread]
    private static int Main(string[] args)
    {
        string folder = Path.Combine(Path.GetTempPath(), "sg17-workflow-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        Form host = null; Plugin.KaraokeLyricsControl root = null;
        try {
            Application.EnableVisualStyles();
            var doc = Plugin.LyricsLoader.ParseLrc("[00:01.00]Café in the moonlight\n[00:08.00]Carry the quiet home\n[00:15.00]Café in the morning", 30000, "ORIGINAL DEMO");
            Verify(StudioTools.FindLines(doc, "CAFE").SequenceEqual(new[] {0,2}), "Lyric search ignores accents and case without rewriting displayed lyrics");
            Verify(StudioTools.FindLines(doc, "quiet home").SequenceEqual(new[] {1}), "Phrase search preserves adjacent words");
            Verify(StudioTools.FindLines(doc, "").Count == 3, "An empty query restores the complete song");
            var api = new Plugin.MusicBeeApiInterface { Player_GetPosition = () => position, NowPlaying_GetDuration = () => 30000,
                Player_GetPlayState = () => Plugin.PlayState.Paused, Player_SetPosition = target => { seeks++; position = target; return true; } };
            root = new Plugin.KaraokeLyricsControl(api) { CacheFolder = folder, Dock = DockStyle.Fill };Set(root,"signatureStyle",false);
            host = new Form { ClientSize = new Size(1100,800), StartPosition = FormStartPosition.Manual, Location = new Point(0,0) }; host.Controls.Add(root); host.Show(); Application.DoEvents();
            ((System.Windows.Forms.Timer)Get(root,"timer")).Stop(); root.SetTrackIdentity("workflow-original"); root.SetLyrics(doc);
            Set(root,"lyricOffsetMs",250); Call(root,"OpenLyricSearch"); Application.DoEvents();
            var window = (Form)Get(root,"lyricSearch"); var input = Find<TextBox>(window,"Search current song lyrics");
            input.Text = "cafe";
            Verify(Find<ListBox>(window,"Matching lyric lines").Items.Count == 2, "Find window filters accent-insensitive results immediately");
            Find<CheckBox>(window,"Search vocal lead-in").Checked = true;
            Click(window,"Jump to line"); Verify(position == 0 && Get(root,"lyricSearch") == null, "Search lead-in respects lyric offset and clamps the start at zero");
            Call(root,"OpenLyricSearch"); Application.DoEvents(); window = (Form)Get(root,"lyricSearch"); input = Find<TextBox>(window,"Search current song lyrics");
            input.Text = "moonlight carry";
            var paired=Find<ListBox>(window,"Matching lyric lines");
            Verify(paired.Items.Count==1 && paired.Items[0].ToString().Contains("moonlight  /  Carry"), "Both lyrics appear for a phrase crossing a line break");
            Click(window,"Loop line");
            Verify((int)Get(root,"practiceStart")==750 && (int)Get(root,"practiceEnd")==14750, "Cross-line result loops the entire pair with the saved offset");
            input.Text = "quiet"; Click(window,"Loop line");
            Verify((bool)Get(root,"practiceEnabled"), "Loop selected search result starts real A/B practice");
            Verify((int)Get(root,"practiceStart") == 7750 && (int)Get(root,"practiceEnd") <= 14750, "Search loop translates lyric timestamps into audio time");
            int before = seeks; root.SetTrackIdentity("workflow-new"); Click(window,"Jump to line");
            Verify(seeks == before, "A search from another track cannot seek the new song");
            var replacement = Plugin.LyricsLoader.ParseLrc("[00:03.00]New quiet line\n[00:10.00]New ending",30000,"ORIGINAL DEMO");
            root.SetLyrics(replacement); Set(root,"lyricOffsetMs",0); Click(window,"Refresh lyrics");
            Verify(Find<ListBox>(window,"Matching lyric lines").Items.Count == 1, "Explicit refresh adopts the new song while retaining the query");
            int beforeButtonEnter = seeks;
            Find<Button>(window,"Refresh lyrics").Focus(); Call(window,"OnKeyDown",new KeyEventArgs(Keys.Enter));
            Verify(seeks == beforeButtonEnter && !window.IsDisposed, "Enter on a focused search action never hijacks focus to jump or close");
            Click(window,"Jump to line"); Verify(position == 3000, "Refreshed search seeks the new song's matching line");
            position = Int32.MaxValue; Set(root,"lyricOffsetMs",3000);
            Verify((int)Call(root,"ReadPosition") == Int32.MaxValue, "Large host playback positions cannot overflow the lyric clock");
            Call(root,"AdjustLyricOffset",Int32.MaxValue); Verify((int)Get(root,"lyricOffsetMs") == 3000, "Extreme sync adjustments clamp without overflow");
            Call(root,"AdjustLyricOffset",Int32.MinValue); Verify((int)Get(root,"lyricOffsetMs") == -3000, "Negative extreme sync adjustments remain bounded");
            Set(root,"readingSpacing",135); Call(root,"SavePreferences");
            string prefs = Path.Combine(folder,"v4-display.ini"); Verify(File.ReadAllText(prefs).Contains("readingSpacing=135"), "Atomic display preferences retain the current reading layout");
            string saved = File.ReadAllText(prefs);
            using(var hold = new FileStream(prefs,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) { Set(root,"readingSpacing",160); Call(root,"SavePreferences"); }
            Verify(File.ReadAllText(prefs) == saved, "A locked preferences file preserves the previously complete settings");
            Verify(Directory.GetFiles(folder,"*.tmp").Length == 0, "Failed preference replacement removes its uncommitted temporary file");
            Call(root,"LoadPreferences"); Verify((int)Get(root,"readingSpacing") == 135, "The previous complete preferences reload after a failed save");
            Console.WriteLine("ALL STUDIO WORKFLOW CHECKS PASSED ("+checks+")"); return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { if(root!=null) root.Stop(); if(host!=null)host.Dispose(); try { Directory.Delete(folder,true); } catch {} }
    }
}

