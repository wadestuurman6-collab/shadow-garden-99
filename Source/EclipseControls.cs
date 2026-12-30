using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MusicBeePlugin;
public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private bool eclipseEnabled=true, eclipseStars=true, recordMode;
        private bool CanSpin => UseEclipse && !RootView.memoryMode && !UseSongMap &&
            ClientSize.Height-LyricsTop-LyricsBottom>=200;

        private void UpdateEclipseViews()
        {
            var root=RootView;
            foreach(var view in new[]{root,root.immersiveControl})
            {
                if(view==null || view.IsDisposed) continue;
                view.ResetFlowBrowse();
                view.hits.Clear();
                view.studioHits.Clear();
                view.lastRenderedPosition=-1;
                view.Invalidate();
            }
            root.SavePreferences();
        }

        private void ToggleVinyl()
        {
            if (!CanSpin && !RootView.recordMode)
            {
                Flash("Vinyl needs a taller Flow panel with the song map and memory practice off.");
                return;
            }
            RootView.recordMode=!RootView.recordMode;
            RootView.sleeveMode=false;
            UpdateEclipseViews();
        }
        private bool EclipseShortcut(KeyEventArgs e)
        {
            if (e.Handled || !e.Control || !e.Alt || e.Shift || controlStopped) return false;
            switch (e.KeyCode)
            {
                case Keys.R: ToggleVinyl(); break;
                case Keys.D: ToggleDirector(); break;
                case Keys.U: RootView.OpenWorldStudio();break;
                case Keys.G: RootView.OpenInfinity(false);break;
                case Keys.F2: RootView.Forever35(1);break;
                case Keys.F3: RootView.Forever35(2);break;
                case Keys.F4: RootView.Forever35(3);break;
                case Keys.D9: RootView.OpenVault();break;
                case Keys.E: RootView.StartEternity();break;
                case Keys.J: RootView.OpenInfinity(true);break;
                case Keys.I: RootView.OpenInfinityHub();break;
                case Keys.K: RootView.OpenCoach();break;
                case Keys.W: RootView.ToggleWidget(); break;
                case Keys.F: RootView.SaveFavouriteLyric(); break;
                case Keys.A: ToggleSleeve(); break;
                case Keys.C: NextChorus(); break;
                case Keys.L: LoopChorus(); break;
                case Keys.V: RootView.WatchInSync(); break;
                default: return false;
            }
            e.Handled=e.SuppressKeyPress=true;
            return true;
        }

        private void AddEclipseEntries(ContextMenuStrip menu)
        {
            var root=RootView;
            string id=root.trackIdentity;
            var lyrics=root.document;
            ToolStripMenuItem Entry(string name, Action run, bool check=false, bool track=false)
            {
                var item=new ToolStripMenuItem(name) { Checked=check };
                item.Click+=delegate { RunMenuAction(menu,delegate {
                    if (root.controlStopped || controlStopped || IsDisposed) return;
                    if (track && (id!=root.trackIdentity || lyrics!=root.document))
                    { root.Flash("The track changed. Open the menu again.");return; }
                    run();
                });};
                return item;
            }
            var scene = new ToolStripMenuItem("Afterglow display");
            scene.DropDownItems.Add(Entry("Director     Ctrl+Alt+D",ToggleDirector,root.directorOn));
            scene.DropDownItems.Add(Entry("Floating cover     Ctrl+Alt+A",ToggleSleeve,root.sleeveMode && root.recordMode));
            scene.DropDownItems.Add(Entry("Artist worlds",delegate {root.landscapeOn=!root.landscapeOn;UpdateEclipseViews();},root.landscapeOn));
            scene.DropDownItems.Add(Entry("Mini player expands on hover",delegate{root.vision.Compact35=!root.vision.Compact35;root.Save33();},root.vision.Compact35));
            scene.DropDownItems.Add(Entry("Cinema pointer trails",delegate{root.vision.Trails35=!root.vision.Trails35;root.Save33();},root.vision.Trails35));
            scene.DropDownItems.Add(Entry("Artist portraits",delegate {
                root.vision.Portraits=!root.vision.Portraits;root.Save33();
                foreach(var v in new[]{root,root.immersiveControl,root.miniControl})
                    if(v!=null&&!v.IsDisposed){v.Forget34();if(root.vision.Portraits)v.Load34();v.Invalidate();}
                UpdateEclipseViews();
            },root.vision.Portraits));
            scene.DropDownItems.Add(Entry("Artist colours",delegate {root.artistTint=!root.artistTint;RefreshDirector();},root.artistTint));
            scene.DropDownItems.Add(Entry("Duet parts && backing vocals",delegate {root.vocalParts=!root.vocalParts;RefreshDirector();},root.vocalParts));
            scene.DropDownItems.Add(new ToolStripSeparator());
            scene.DropDownItems.Add(Entry("Eclipse theme",delegate {
                root.eclipseEnabled=!root.eclipseEnabled;
                if(!root.eclipseEnabled) root.recordMode=false;
                UpdateEclipseViews();
            },root.eclipseEnabled));
            scene.DropDownItems.Add(Entry("Starlight",delegate {
                root.eclipseStars=!root.eclipseStars; UpdateEclipseViews();
            },root.eclipseStars));
            var vinyl=Entry("Vinyl view     Ctrl+Alt+R",ToggleVinyl,root.recordMode && !root.sleeveMode);
            vinyl.Enabled=CanSpin || root.recordMode;
            scene.DropDownItems.Add(vinyl);
            var chorus=new ToolStripMenuItem("Chorus");
            var ranges=ChorusRanges(root.AudioDuration());
            bool guess=ranges.Length>0 && ranges[0].Inferred;
            var next=Entry((guess?"Next repeated passage":"Next chorus")+"     Ctrl+Alt+C",NextChorus,false,true);
            var loop=Entry((guess?"Loop repeated passage":"Loop chorus")+"     Ctrl+Alt+L",LoopChorus,false,true);
            next.Enabled=loop.Enabled=ranges.Length>0;
            chorus.DropDownItems.Add(next);
            chorus.DropDownItems.Add(loop);
            if (root.practiceEnabled)
                chorus.DropDownItems.Add(Entry("Stop loop",()=>root.StopPractice("Practice loop off"),false,true));
            if (ranges.Length==0)
                chorus.DropDownItems.Add(new ToolStripMenuItem("No chorus in these lyrics"){ Enabled=false });
            else
            {
                chorus.DropDownItems.Add(new ToolStripSeparator());
                for (int i=0; i<Math.Min(12,ranges.Length);i++)
                {
                    int index=i;
                    var target=ranges[index];
                    chorus.DropDownItems.Add(Entry((guess?"Passage ":"Chorus ")+(index+1)+"     "+
                        StudioTools.Clock(target.StartMs),delegate {
                        if(ranges==ChorusRanges(root.AudioDuration()) && root.SeekAudio(target.StartMs))
                            root.FollowAfterJump();
                    },false,true));
                }
            }
            menu.Items.Insert(0,Entry("Watch in sync     Ctrl+Alt+V",root.WatchInSync,false,true));
            menu.Items.Insert(0,chorus);
            menu.Items.Insert(0,scene);
            menu.Items.Insert(3,Entry("Auto video + artwork",root.WatchAuto,false,true));
            menu.Items.Insert(4,Entry("Vocal alignment && drift",root.OpenAlignment,false,true));
            menu.Items.Insert(5,Entry("Personal studio",root.OpenPersonalStudio));
            menu.Items.Insert(6,Entry("Save favourite lyric     Ctrl+Alt+F",root.SaveFavouriteLyric,false,true));
            menu.Items.Insert(7,Entry("Desktop widget     Ctrl+Alt+W",root.ToggleWidget,root.widget!=null));
            menu.Items.Insert(8,new ToolStripSeparator());
            var display=new ToolStripMenuItem("Stages && phone");
            display.DropDownItems.Add(Entry("Classic GPU cinema",root.OpenGpuStage));
            display.DropDownItems.Add(Entry("Desktop stage",root.OpenDesktopStage));
            display.DropDownItems.Add(Entry("Phone remote",root.OpenRemote));
            var language=new ToolStripMenuItem("Offline translation");
            language.DropDownItems.Add(Entry("Japanese → English",()=>root.StartLanguage("ja_en"),false,true));
            language.DropDownItems.Add(Entry("Korean → English",()=>root.StartLanguage("ko_en"),false,true));
            language.DropDownItems.Add(Entry("Spanish → English",()=>root.StartLanguage("es_en"),false,true));
            language.DropDownItems.Add(Entry("English → Spanish",()=>root.StartLanguage("en_es"),false,true));
            language.DropDownItems.Add(Entry("French → English",()=>root.StartLanguage("fr_en"),false,true));
            language.DropDownItems.Add(Entry("Italian → English",()=>root.StartLanguage("it_en"),false,true));
            language.DropDownItems.Add(Entry("German → English",()=>root.StartLanguage("de_en"),false,true));
            language.DropDownItems.Add(Entry("English → French",()=>root.StartLanguage("en_fr"),false,true));
            language.DropDownItems.Add(Entry("Stop and restore subtitles",()=>root.StopLanguage(true)));
            menu.Items.Insert(0,language);
            menu.Items.Insert(0,Entry("Singing coach     Ctrl+Alt+K",root.OpenCoach,false,true));
            menu.Items.Insert(0,display);
            menu.Items.Insert(0,Entry("Theme studio     Ctrl+Alt+U",root.OpenWorldStudio));
            menu.Items.Insert(0,Entry("GPU Cinema 3.0     Ctrl+Alt+G",()=>root.OpenInfinity(false)));
            menu.Items.Insert(0,Entry("Live Concert     Ctrl+Alt+J",()=>root.OpenInfinity(true)));
            menu.Items.Insert(0,Entry("Eternity Mode     Ctrl+Alt+E",root.StartEternity));
            var foreverMenu=new ToolStripMenuItem("999 Forever");
            foreverMenu.DropDownItems.Add(Entry("Bedroom     Ctrl+Alt+F2",()=>root.Forever35(1)));
            foreverMenu.DropDownItems.Add(Entry("Night Drive     Ctrl+Alt+F3",()=>root.Forever35(2)));
            foreverMenu.DropDownItems.Add(Entry("Album worlds     Ctrl+Alt+F4",()=>root.Forever35(3)));
            menu.Items.Insert(0,foreverMenu);
            menu.Items.Insert(0,Entry("Control Center     Ctrl+Alt+I",root.OpenInfinityHub));
            menu.Items.Insert(0,Entry("Juice WRLD   /   999 Vault     Ctrl+Alt+9",root.OpenVault));
        }

        private void EclipseHeader(Graphics g)
        {
            float w=ClientSize.Width;
            bool slim=w<350;
            int pad=slim?12:19;
            var sleeve=new RectangleF(pad,14,60,60);
            using(var mask=RoundedRect(sleeve,13))
            {
                var old=g.Save();
                g.SetClip(mask,CombineMode.Intersect);
                DrawChangingCover(g,sleeve);
                DrawStartup(g,sleeve);
                g.Restore(old);
                using var outline=new Pen(Color.FromArgb(sleeve.Contains(mousePosition)?245:84,lavender),1);
                g.DrawPath(outline,mask);
            }
            if(CanSpin && document!=null && document.Lines.Count>0) studioHits["vinylArt"]=sleeve;
            float x=sleeve.Right+13;
            float free=w-x-pad;
            Color brand=FlowWordBlend(Aurora,text,.49f);
            using var bars=new SolidBrush(brand);
            bool animate=Drift && IsPlaybackActive();
            for (int i=0;i<5;i++)
            {
                double wave=animate ? Math.Sin(eclipseClock*.006+i*2.16)*.5+.5:0;
                float height=(i==2?11:i==0||i==4?4:7)+(float)(wave*4);
                g.FillRectangle(bars,x+i*3.6f,21-height/2,2.1f,height);
            }
            float end=w-pad;
            if(w>=310){DrawSovereignButton(g,"songtools","Sync",new RectangleF(end-50,10,50,22));end-=56;}
            if(w>=390){DrawSovereignButton(g,"cinema32","Cinema",new RectangleF(end-62,10,62,22));end-=68;}
            if(w>=310){
                var badge=new RectangleF(end-45,10,45,22);
                studioHits["vault999"]=badge;bool hot=badge.Contains(mousePosition);
                Panel34(g,badge,11,hot?Ice34:Color.FromArgb(39,Ice34),Color.FromArgb(125,Ice34));
                Mark34(g,badge.Left+10,badge.Top+5,12,hot?Night34:Ice34);
                end-=51;
            }
            float brandArea=end-x-22;
            if(brandArea>48)
                DrawHeaderText(g,brandArea>185?"S H A D O W   G A R D E N":brandArea>=103?"SHADOW GARDEN":"ECLIPSE",
                    GardenFont(8,true),brand,new RectangleF(x+22,11,brandArea,20));
            DrawChangingTitle(g,slim,x,free);
        }

        private void EclipseBar(Graphics g, string[] keys, string[] labels)
        {
            float pad=ClientSize.Width<350?9:18;
            var bounds=new RectangleF(pad,84,ClientSize.Width-2*pad,31);
            Panel34(g,bounds,14,Color.FromArgb(155,23,25,42),Color.FromArgb(39,White34));
            float stride=bounds.Width/keys.Length;
            for(int i=0;i<keys.Length;i++)
            {
                var hit=new RectangleF(pad+stride*i,84,stride,31);
                bool active=keys[i]=="endloop", hover=hit.Contains(mousePosition);
                studioHits[keys[i]]=hit;
                if(active || hover)Panel34(g,RectangleF.Inflate(hit,-1,-1),13,active?gold:Color.FromArgb(85,Aurora));
                string symbol=keys[i] switch{"practice"=>"loop","endloop"=>"close","fullscreen"=>"full","watchsong"=>"screen","videos"=>"disc","overlay"=>"float",_=>"more"};
                var font=GardenFont(stride<72?8:9,active);
                Color ink=active?bg:hover?Color.White:White34;
                float label=g.MeasureString(labels[i],font).Width;
                if(stride<45){
                    Icon34(g,symbol,hit.Left+stride*.5f,99.5f,16,ink);continue;
                }
                bool withIcon=stride>=label+23;
                if(withIcon)Icon34(g,symbol,hit.Left+(stride-label-19)/2+7,99.5f,15,active?ink:FlowWordBlend(Aurora,White34,.64f));
                float inset=withIcon?19:0;
                DrawHeaderText(g,labels[i],font,ink,new RectangleF(hit.Left+inset,hit.Top,stride-inset,hit.Height),true);
            }
        }

        private void EclipseTrack(Graphics g,int duration,float fraction,float cy)
        {
            float left=studioSeek.Left, right=studioSeek.Right, span=studioSeek.Width;
            float thumb=left+span*fraction;
            Color tint=FlowWordBlend(Aurora,Color.White,.32f);
            using var basePen=new Pen(Color.FromArgb(64,lavender),4){StartCap=LineCap.Round,EndCap=LineCap.Round};
            using var wash=new LinearGradientBrush(studioSeek,FlowWordBlend(tint,Ice34,.57f),tint,0f);
            var env=RootView.bassPass?.Envelope;
            if(env!=null&&env.Length>2&&duration>0&&span>95){
                using var peak=new Pen(Color.FromArgb(104,tint),2){StartCap=LineCap.Round,EndCap=LineCap.Round};
                for(float at=2;at<span;at+=4){
                    int j=(int)(at/span*duration/50);
                    if(j>=env.Length)break;
                    float h=1.2f+Math.Min(1f,(float)env[j])*6f;
                    peak.Color=Color.FromArgb(at<=span*fraction?152:63,tint);
                    g.DrawLine(peak,left+at,cy-h,left+at,cy+h);
                }
            }
            using var progress=new Pen(wash,4){StartCap=LineCap.Round,EndCap=LineCap.Round};
            g.DrawLine(basePen,left,cy,right,cy);
            if(fraction>0) g.DrawLine(progress,left,cy,thumb,cy);
            if(timelineMarkers && duration>0)
            {
                using var section=new Pen(gold,2f) { StartCap=LineCap.Round,EndCap=LineCap.Round };
                foreach(var part in ChorusRanges(duration))
                {
                    float x=left+span*part.StartMs/duration, end=left+span*part.EndMs/duration;
                    g.DrawLine(section,x,cy-7,Math.Max(x+.5f,end),cy-7);
                }
            }
            using var halo=new SolidBrush(Color.FromArgb(55,tint));
            using var dot=new SolidBrush(text);
            g.FillEllipse(halo,thumb-8,cy-8,16,16);
            g.FillEllipse(dot,thumb-4,cy-4,8,8);
        }

        private void EclipsePlayback(Graphics g,float x,float top,int duration,int pos)
        {
            float w=ClientSize.Width, cy=top+50;
            bool compact=w<368;
            float step=compact?43:57;
            var pale=Color.FromArgb(213,204,230);
            var timeFont=GardenFont(8.5f,true);
            DrawHeaderText(g,StudioTools.Clock(pos),timeFont,pale,new RectangleF(9,cy-10,58,20),true);
            DrawHeaderText(g,duration>0?StudioTools.Clock(duration):"LIVE",timeFont,pale,new RectangleF(w-67,cy-10,58,20),true);
            for(int i=-1;i<=1;i++)
            {
                float mid=x+i*step, size=i==0?46:34;
                var r=new RectangleF(mid-size/2,cy-size/2,size,size);
                string id=i==0?"play":i<0?"previous":"next";
                bool hover=r.Contains(mousePosition);
                studioHits[id]=r;
                if(i==0)
                {
                    using var bright=new LinearGradientBrush(r,Color.FromArgb(248,239,254),
                        FlowWordBlend(Aurora,Color.White,hover?.81f:.56f),67);
                    using var glow=new SolidBrush(Color.FromArgb(45,Aurora));
                    g.FillEllipse(glow,RectangleF.Inflate(r,4,4));
                    g.FillEllipse(bright,r);
                }
                else if(hover)
                {
                    using var button=new SolidBrush(Color.FromArgb(60,Aurora));
                    g.FillEllipse(button,r);
                }
                DrawPlaybackIcon(g,id,r,i==0?bg:text);
            }
            if(!compact)
            {
                float delta=w>=780?101:Math.Min(112,x-84);
                if(CanSpin && document!=null && document.Lines.Count>0) EclipseIcon(g,x-delta,cy,true,ShowRecord);
                if(ChorusRanges(duration).Length>0) EclipseIcon(g,x+delta,cy,false,false);
                else EclipseIcon(g,x+delta,cy,false,false,true);
            }
        }

        private void EclipseIcon(Graphics g,float cx,float cy,bool vinyl,bool active,bool find=false)
        {
            RectangleF hit=new RectangleF(cx-17,cy-17,34,34);
            studioHits[vinyl?"vinyl":find?"search":"nextChorus"]=hit;
            bool hover=hit.Contains(mousePosition);
            Color ink=active || hover ? gold : lavender;
            using var pen=new Pen(ink,1.65f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
            using var fill=new SolidBrush(ink);
            if(vinyl)
            {
                g.DrawEllipse(pen,cx-9,cy-9,18,18);
                g.DrawArc(pen,cx-6,cy-6,12,12,195,67);
                g.DrawArc(pen,cx-6,cy-6,12,12,15,67);
                g.FillEllipse(fill,cx-2,cy-2,4,4);
            }
            else if(find)
            {
                g.DrawEllipse(pen,cx-8,cy-8,12,12);
                g.DrawLine(pen,cx+3,cy+3,cx+9,cy+9);
            }
            else
            {
                g.DrawArc(pen,cx-9,cy-7,18,14,8,258);
                g.DrawLines(pen,new[]{new PointF(cx-2,cy-11),new PointF(cx+3,cy-7),new PointF(cx-2,cy-3)});
                g.FillPolygon(fill,new[]{new PointF(cx-2,cy-2),new PointF(cx+3,cy+1),new PointF(cx-2,cy+4)});
            }
        }
    }
}
