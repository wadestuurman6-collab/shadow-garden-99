using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace MusicBeePlugin;
public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        public sealed class UniverseBook
        {
            public Dictionary<string,WorldStyle> Presets=new Dictionary<string,WorldStyle>();
            public Dictionary<string,string> Bindings=new Dictionary<string,string>();
        }
        private UniverseBook universe;
        private WorldStyle selectedStyle=new WorldStyle();
        private string albumName="";
        private bool universeLocked;
        private string UniversePath=>Path.Combine(settingsFolder,"afterglow-presets.json");
        private WorldStyle LiveStyle=>RootView.selectedStyle;
        internal void SetUniverseAlbum(string name){albumName=name??"";SelectScene();WarmAlbum();}
        private string WorldScope(int n)
        {
            if(n==0)return "*";
            if(n==3)return string.IsNullOrEmpty(trackIdentity)?"":"t/"+Digest(trackIdentity);
            string a=artist.Trim().ToLowerInvariant();
            if(a.Length==0)return "";
            if(n==1)return "a/"+a;
            return string.IsNullOrWhiteSpace(albumName)?"":"b/"+a+"\u001f"+albumName.Trim().ToLowerInvariant();
        }
        private static void Validate(WorldStyle s)
        {
            int Bound(int i,int end=100)=>Math.Min(end,Math.Max(0,i));
            s.Scene=Bound(s.Scene,32);s.Light=Bound(s.Light);s.Speed=Bound(s.Speed);s.Blur=Bound(s.Blur);
            s.Bloom=Bound(s.Bloom);s.Gravity=Bound(s.Gravity);s.Count=Bound(s.Count);s.Motion=Bound(s.Motion);
            s.Lyrics=Bound(s.Lyrics,3);s.Photo??="";s.Name??="My world";
            if(s.Photo.Length>0 && (s.Photo.Length<3 || s.Photo[1]!=':' || s.Photo[2]!='\\'))s.Photo="";
        }
        private void SelectScene()
        {
            if(parentPanel!=null)return;
            if(universe==null && !string.IsNullOrWhiteSpace(settingsFolder))
            {
                universe=new UniverseBook();
                try
                {
                    if(File.Exists(UniversePath))
                    {
                        if(new FileInfo(UniversePath).Length>16777216)throw new InvalidDataException();
                        var file=new JavaScriptSerializer{MaxJsonLength=16777216}.Deserialize<UniverseBook>(File.ReadAllText(UniversePath));
                        if(file?.Presets==null || file.Bindings==null || file.Bindings.Values.Any(a=>a==null))throw new InvalidDataException();
                        foreach(var s in file.Presets.Values)Validate(s);
                        universe=file;
                    }
                }
                catch{universeLocked=true;}
            }
            selectedStyle=new WorldStyle();
            if(universe==null)return;
            for(int n=3;n>=0;n--)
                if(universe.Bindings.TryGetValue(WorldScope(n),out var name) && universe.Presets.TryGetValue(name,out var style))
                {selectedStyle=style;break;}
        }
        private bool AssignScene(WorldStyle preset,int scope,bool unlink)
        {
            if(universeLocked || universe==null || string.IsNullOrWhiteSpace(settingsFolder))return false;
            string target=WorldScope(scope);
            if(target.Length==0)return false;
            var next=new UniverseBook{Presets=new Dictionary<string,WorldStyle>(universe.Presets),Bindings=new Dictionary<string,string>(universe.Bindings)};
            if(!unlink)
            {
                Validate(preset);
                if(string.IsNullOrWhiteSpace(preset.Name))return false;
                next.Presets[preset.Name]=preset.Copy();
                next.Bindings[target]=preset.Name;
            }
            else next.Bindings.Remove(target);
            try
            {
                string json=new JavaScriptSerializer{MaxJsonLength=16777216}.Serialize(next);
                if(System.Text.Encoding.UTF8.GetByteCount(json)>16777216)return false;
                SingingTools.WriteAtomic(UniversePath,json);
            }
            catch{return false;}
            universe=next; SelectScene();
            foreach(var v in new[]{this,immersiveControl})v?.DropWorlds();
            RefreshDirector();
            return true;
        }
        private WorldStudio themeEditor;
        private void OpenWorldStudio()
        {
            if(themeEditor!=null && !themeEditor.IsDisposed){themeEditor.Activate();return;}
            SelectScene();
            themeEditor=new WorldStudio(this);
            themeEditor.FormClosed+=delegate{themeEditor=null;};
            themeEditor.Show(FindForm());
        }
        private sealed class WorldStudio:Form
        {
            private readonly KaraokeLyricsControl owner;
            private readonly Panel monitor=new BufferedScene();
            private readonly ComboBox bank=new ComboBox(),world=new ComboBox(),scope=new ComboBox(),words=new ComboBox();
            private readonly CheckBox adapt=new CheckBox();
            private readonly Label status=new Label(),head=new Label();
            private readonly Button colour=new Button();
            private readonly TrackBar[] sliders=new TrackBar[7];
            private readonly Label[] values=new Label[7];
            private readonly Timer refresh=new Timer{Interval=42};
            private readonly string track;
            private WorldLayer image;
            private WorldStyle draft;
            private bool loading;
            private int lastChange;
            private bool dirty=true;
            private readonly Color bright=Color.FromArgb(244,239,255),dim=Color.FromArgb(188,176,217),ink=Color.FromArgb(15,11,26),
                surface=Color.FromArgb(39,29,59),accent=Color.FromArgb(199,171,255);
            private sealed class BufferedScene:Panel{public BufferedScene(){DoubleBuffered=true;}}
            public WorldStudio(KaraokeLyricsControl player)
            {
                owner=player;track=owner.trackIdentity;
                Text="Shadow Garden    /    Theme studio";
                Font=new Font("Segoe UI",9.5f);
                BackColor=ink;ForeColor=bright;StartPosition=FormStartPosition.CenterParent;
                FormBorderStyle=FormBorderStyle.FixedDialog;ShowInTaskbar=false;MaximizeBox=false;
                AutoScaleMode=AutoScaleMode.None;AutoScroll=true;AutoScrollMinSize=new Size(874,608);
                var work=Screen.FromControl(player).WorkingArea;
                ClientSize=new Size(Math.Min(874,Math.Max(350,work.Width-45)),Math.Min(608,Math.Max(310,work.Height-70)));
                T Add<T>(T c,int x,int y,int w,int h) where T:Control{c.Bounds=new Rectangle(x,y,w,h);Controls.Add(c);return c;}
                Label TextAt(string label,int x,int y,int w,int h,Color c,Font f=null)=>Add(new Label{Text=label,TextAlign=ContentAlignment.MiddleLeft,ForeColor=c,Font=f??Font,UseMnemonic=false,AutoEllipsis=true},x,y,w,h);
                void List(ComboBox c,int x,int y,int w,string[] items,bool edit=false)
                {
                    c.DropDownStyle=edit?ComboBoxStyle.DropDown:ComboBoxStyle.DropDownList;c.FlatStyle=FlatStyle.Flat;
                    c.BackColor=surface;c.ForeColor=bright;c.Items.AddRange(items);
                    Add(c,x,y,w,28);
                }
                void Press(Button b,string label,int x,int y,int w,Action run,bool strong=false)
                {
                    b.Text=label;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=strong?accent:surface;b.ForeColor=strong?ink:bright;
                    b.Click+=delegate{run();};Add(b,x,y,w,34);
                }
                TextAt("S H A D O W   G A R D E N      /      3 1",24,10,390,24,accent,owner.GardenFont(8,true));
                TextAt("Theme studio",22,33,404,42,bright,owner.GardenFont(23,true));
                TextAt("PRESET    /    type a new name to save a copy",460,13,386,23,dim);
                List(bank,460,39,388,Array.Empty<string>(),true);bank.MaxLength=64;
                bank.SelectedIndexChanged+=delegate{if(!loading && bank.SelectedItem is string key && owner.universe.Presets.TryGetValue(key,out var saved))LoadDraft(saved);};
                Add(monitor,24,87,402,388);monitor.Paint+=PaintPreview;
                head.ForeColor=bright;head.TextAlign=ContentAlignment.MiddleLeft;head.AutoEllipsis=true;head.UseMnemonic=false;Add(head,24,477,410,29);
                head.Text=player.title.Length>0?player.artist+"   /   "+player.title:"Live scene preview";
                List(world,460,87,228,WorldNames);
                world.SelectedIndexChanged+=delegate{if(!loading){draft.Scene=world.SelectedIndex;InvalidateScene();}};
                Press(new Button(),"Import picture",700,83,148,delegate{
                    using var pick=new OpenFileDialog{Filter="Local image|*.jpg;*.png;*.jpeg;*.bmp",CheckFileExists=true,Multiselect=false};
                    if(pick.ShowDialog(this)!=DialogResult.OK)return;
                    if(pick.FileName.Length<3 || pick.FileName[1]!=':' || !File.Exists(pick.FileName)){status.Text="Choose an available local picture.";return;}
                    draft.Photo=pick.FileName;world.SelectedIndex=6;InvalidateScene();
                });
                Press(colour,"Particle colour",460,125,152,delegate{
                    using var picker=new ColorDialog{FullOpen=true,Color=draft.Accent(draft.Kind(player.artist),player.skyAccent)};
                    if(picker.ShowDialog(this)==DialogResult.OK){draft.Colour=picker.Color.ToArgb();InvalidateScene();}
                });
                Press(new Button(),"Auto",620,125,74,()=>{draft.Colour=0;InvalidateScene();});
                adapt.Text="Adaptive FPS";adapt.FlatStyle=FlatStyle.Flat;adapt.ForeColor=dim;Add(adapt,710,124,144,34);
                adapt.CheckedChanged+=delegate{if(!loading)draft.Adaptive=adapt.Checked;};
                string[] captions={"Lighting","Bloom","Blur","Particles","Speed","Gravity","Camera"};
                for(int j=0;j<7;j++)
                {
                    int i=j,y=169+i*39;
                    TextAt(captions[i],460,y,92,29,dim);
                    sliders[i]=Add(new TrackBar{Minimum=0,Maximum=100,TickStyle=TickStyle.None,AutoSize=false,LargeChange=10,BackColor=ink,AccessibleName=captions[i]},550,y,256,31);
                    values[i]=TextAt("",812,y,41,25,bright);
                    sliders[i].ValueChanged+=delegate{
                        int v=sliders[i].Value;values[i].Text=v.ToString();
                        if(loading)return;
                        switch(i){case 0:draft.Light=v;break;case 1:draft.Bloom=v;break;case 2:draft.Blur=v;break;
                            case 3:draft.Count=v;break;case 4:draft.Speed=v;break;case 5:draft.Gravity=v;break;case 6:draft.Motion=v;break;}
                        if(i<3)InvalidateScene();
                    };
                }
                TextAt("Lyrics",460,449,86,24,dim);
                List(words,554,448,294,new[]{"Classic","Liquid gold","Comet trail","Aurora sweep"});
                words.SelectedIndexChanged+=delegate{if(!loading)draft.Lyrics=words.SelectedIndex;};
                TextAt("APPLY TO",24,511,105,34,dim);
                List(scope,120,516,183,new[]{"Whole library","This artist","This album","This song"});scope.SelectedIndex=track.Length==0?0:3;
                Press(new Button(),"Unlink",315,511,111,()=>Commit(true));
                Press(new Button(),"Reset draft",460,511,123,()=>LoadDraft(new WorldStyle()));
                Press(new Button(),"Save and apply",596,511,252,()=>Commit(false),true);
                status.ForeColor=Color.FromArgb(240,207,152);status.AutoEllipsis=true;status.UseMnemonic=false;
                Add(status,24,559,821,40);
                status.Text=player.universeLocked?"Preset file is unavailable. Existing data kept.":"Song overrides album, artist and library. Saving an existing name updates every assignment that uses it.";
                LoadDraft(player.LiveStyle);
                refresh.Tick+=delegate{if(!player.controlStopped && WindowState!=FormWindowState.Minimized)monitor.Invalidate();};
                refresh.Start();
            }
            private void LoadDraft(WorldStyle s)
            {
                loading=true;draft=s.Copy();bank.Items.Clear();
                if(owner.universe!=null)bank.Items.AddRange(owner.universe.Presets.Keys.OrderBy(x=>x).ToArray());
                bank.Text=s.Name;world.SelectedIndex=s.Scene;words.SelectedIndex=s.Lyrics;adapt.Checked=s.Adaptive;
                int[] numbers={s.Light,s.Bloom,s.Blur,s.Count,s.Speed,s.Gravity,s.Motion};
                for(int i=0;i<7;i++){sliders[i].Value=numbers[i];values[i].Text=numbers[i].ToString();}
                loading=false;InvalidateScene();
            }
            private void InvalidateScene()
            {
                dirty=true;lastChange=Environment.TickCount;
                colour.BackColor=draft.Accent(draft.Kind(owner.artist),owner.skyAccent);
                colour.ForeColor=colour.BackColor.GetBrightness()>.6?Color.Black:Color.White;
            }
            private void Commit(bool unlink)
            {
                if(scope.SelectedIndex!=0 && track!=owner.trackIdentity){status.Text="Song changed. Reopen the studio to assign this track.";return;}
                if(!unlink && draft.Scene==6 && (draft.Photo.Length==0 || !File.Exists(draft.Photo) || dirty || image?.Missing==true)){status.Text="Choose a readable local photo up to 24 MP and wait for the preview.";return;}
                draft.Name=bank.Text.Trim();
                if(!owner.AssignScene(draft,scope.SelectedIndex,unlink)){status.Text="Choose a preset name and an available scope. Check the settings folder.";return;}
                status.Text=(unlink?"Unlinked. ":"Saved. ")+(owner.Directing && owner.landscapeOn?"Active preset   ·   "+owner.LiveStyle.Name:"Use Sovereign Flow with Eclipse, Director and Artist worlds enabled.");
                if(!unlink)LoadDraft(draft);
            }
            private void PaintPreview(object sender,PaintEventArgs e)
            {
                try
                {
                    if(owner.controlStopped || draft==null)return;
                    if(image==null || dirty && unchecked(Environment.TickCount-lastChange)>135)
                    {
                        image?.Dispose();image=new WorldLayer(draft,draft.Kind(owner.artist),owner.skyAccent,false);dirty=false;
                        if(image.Missing)status.Text="Picture unavailable. Choose a local image up to 24 MP.";
                    }
                    int t=owner.Drift?(Environment.TickCount & 0x1fffffff):0;
                    var g=e.Graphics;
                    owner.PaintWorld(g,image,draft,monitor.Width,monitor.Height,t,owner.DirectorPulse(owner.AudioPosition()),true);
                    var bottom=new RectangleF(0,211,402,179);
                    using var shade=new LinearGradientBrush(bottom,Color.FromArgb(0,ink),Color.FromArgb(247,9,6,20),90);
                    g.FillRectangle(shade,0,212,402,176);
                    DrawHeaderText(g,"LIVE PREVIEW",owner.GardenFont(8,true),bright,new RectangleF(19,17,208,23));
                    DrawHeaderText(g,WorldNames[image.Kind],owner.GardenFont(21,true),bright,new RectangleF(19,303,365,46));
                    DrawHeaderText(g,owner.artist.Length>0?owner.artist:"SHADOW GARDEN",owner.GardenFont(10,true),dim,new RectangleF(20,348,358,26));
                }
                catch{dirty=false;e.Graphics.Clear(ink);status.Text="Preview paused. Try another scene.";}
            }
            protected override void Dispose(bool disposing){if(disposing){refresh.Dispose();image?.Dispose();}base.Dispose(disposing);}
        }
    }
}
