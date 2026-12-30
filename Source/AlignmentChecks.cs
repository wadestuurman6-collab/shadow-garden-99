using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using MusicBeePlugin;
using Document=MusicBeePlugin.Plugin.LyricsDocument;
using Line=MusicBeePlugin.Plugin.LyricLine;
using Word=MusicBeePlugin.Plugin.LyricWord;

internal static class AlignmentChecks
{
    private const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Instance;
    private static int count;
    private static void Check(bool okay,string label)
    {
        if (!okay) throw new Exception(label);
        Console.WriteLine("PASS "+label);
        count++;
    }
    private static void Invalid(Action action,string label)
    {
        try { action(); }
        catch (ArgumentException) { Check(true,label); return; }
        throw new Exception(label);
    }
    private static Document Fixture()
    {
        var d=new Document { Raw="test input", Source="fixture", IsSynced=true, HasTrueWordTiming=true, Quality=91 };
        d.Lines.Add(new Line { Text="[Chorus]", StartMs=0, EndMs=1000 });
        d.Lines.Add(new Line { Text="sample fixture", StartMs=1000, EndMs=3500 });
        d.Lines.Add(new Line { Text="paper", StartMs=5000, EndMs=7000,
            Words={ new Word { Text="paper", StartMs=5000, EndMs=7000 } } });
        d.Lines.Add(new Line { Text="test", StartMs=9000, EndMs=10000 });
        return d;
    }
    [STAThread]
    private static int Main()
    {
        try
        {
            var d=Fixture();
            var a=new VocalAlignment(d,50,new[] { 5930,1150,5100,8500,1150,-1 },true);
            var row=a.Preview.Lines[1];
            Check(a.Events.SequenceEqual(new[] {1150,5100,5930,8500}) && row.StartMs==1200, "Vocal entrances use the current display offset and deduplicate");
            Check(d.Lines[1].StartMs==1000 && d.Lines[1].Words.Count==0 && d.Lines[2].Words[0]!=a.Preview.Lines[2].Words[0],
                "Original timeline and word objects remain isolated");
            Check(a.Preview.Raw==d.Raw && a.Preview.Source==d.Source && a.Preview.Quality==d.Quality &&
                a.Preview.Lines.Select(l=>l.Text).SequenceEqual(d.Lines.Select(l=>l.Text)), "Raw source and visible text survive alignment");
            Check(a.Preview.Lines[0].Words.Count==0 && a.Preview.Lines[3].StartMs==9000,
                "Section labels and distant entrances are ignored");
            var exact=a.Preview.Lines[2];
            Check(SignatureLayout.HasExactWords(exact) && exact.StartMs==5000 && exact.EndMs==7000 && exact.Words.Count==1,
                "AI refinement keeps exact timed words intact");
            var spans=a.Highlights[exact.Words[0]];
            Check(spans.Length==2 && spans[0].Start==5000 && spans[0].End==5980 && spans[1].Start==5980 && spans[1].End==7000,
                "Detected internal attacks move syllable boundaries without splitting a source word");
            Check(row.Words.All(w=>w.Estimated && w.StartMs>=row.StartMs && w.EndMs<=row.EndMs && w.StartMs<w.EndMs),
                "Generated word cues remain estimated and bounded");
            var drift=new VocalAlignment(d,0,null,false,1000,100,9000,500);
            Check(drift.Preview.Lines[1].StartMs==1100 && drift.Preview.Lines[2].StartMs==5300 &&
                drift.Preview.Lines[3].StartMs==9500 && drift.Preview.Lines[3].EndMs==10500,
                "Two marks interpolate drift, holding the outer corrections constant");
            Check(drift.Preview.Lines[2].Words[0].EndMs==7400 && drift.Preview.Lines[2].Words[0].StartMs==5300,
                "Explicit drift corrections move the exact word clock along with its line");
            Invalid(()=>new VocalAlignment(d,0,null,false,9000,-200,1000,200), "Reversed drift marks are rejected");
            Invalid(()=>new VocalAlignment(d,0,null,false,1000,4000,9000,-4000), "Extreme drift slopes are rejected");
            Invalid(()=>new VocalAlignment(new Document(),0,null,true), "Untimed lyrics cannot be silently converted");
            Check(VocalAlignment.Breaks("한글").Length==1 && VocalAlignment.Breaks("make").Length==0 &&
                VocalAlignment.Breaks("👋🏽").Length==0 && VocalAlignment.Breaks("  Paper! ")[0]==4,
                "Syllable estimates respect Hangul blocks, punctuation, silent e and unrecognised scripts");
            var scratch=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"temp","Alignment_"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratch);
            using (var view=new Plugin.KaraokeLyricsControl(new Plugin.MusicBeeApiInterface()) { CacheFolder=scratch })
            using (var canvas=new Bitmap(400,100))
            using (var graphics=Graphics.FromImage(canvas))
            using (var font=new Font("Segoe UI",20))
            using (var format=StringFormat.GenericTypographic)
            {
                var type=view.GetType();
                type.GetField("alignment",Hidden).SetValue(view,a);
                type.GetField("animatedWordFlow",Hidden).SetValue(view,false);
                view.SetLyrics(a.Preview);
                Check((bool)type.GetMethod("UseAnimatedWordFlow",Hidden).Invoke(view,new object[]{row}),
                    "Preview enables timed estimated rendering without changing preferences");
                bool Draw(long t) => (bool)type.GetMethod("DrawAlignmentSyllable",Hidden).Invoke(view,new object[] {
                    graphics,exact.Words[0],font,new RectangleF(0,0,200,50),format,new PointF(0,0),t,Color.Silver });
                Check(Draw(5200) && Draw(5990) && !Draw(7000),"Rendering clips only active syllables");
                view.SetLyrics(d);
                Check(!Draw(5200),"Changing lyrics immediately disables stale overlays");
                view.Stop();
            }
            using (var resource=typeof(Plugin).Assembly.GetManifestResourceStream("ShadowGarden.Alignment.py"))
                Check(resource!=null && resource.Length>1000,"Offline analyser ships with the plugin");
            Console.WriteLine("Alignment checks passed: "+count);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
