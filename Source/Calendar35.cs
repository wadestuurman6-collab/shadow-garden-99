using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using System.Threading.Tasks;
namespace MusicBeePlugin;
public partial class Plugin {
 public sealed partial class KaraokeLyricsControl {
    Form calendar35;
    void Calendar35(){
        if(calendar35!=null&&!calendar35.IsDisposed){calendar35.Activate();return;}
        LoadPersonal();
        var f=calendar35=Desk32("Listening calendar",807,674);f.BackColor=Night34;
        DateTime today=DateTime.Today,last=new DateTime(today.Year,today.Month,1),month=last;
        var wall=new PictureBox{Bounds=new Rectangle(21,84,765,485),BackColor=Night34};
        f.Controls.Add(wall);var covers=new Bitmap[5];var portraits=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase);
        var top=Type34(27,2);var face=Type34(14,1);var micro=Type34(12,1);
        var caption=Label32(f,"",26,18,467,54);caption.Font=top;caption.ForeColor=White34;
        var detail=Label32(f,"",27,569,755,44);detail.ForeColor=White34;detail.AutoEllipsis=true;
        var note=Label32(f,"",27,612,587,40);note.ForeColor=Mist34;
        Flat34 back=null,forward=null;
        string Key(DateTime day)=>day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        long Total(DateTime day)=>personal!=null&&personal.Days.TryGetValue(Key(day),out var ms)?ms:0;
        string Span(long ms)=>ms==0?"":ms<60000?"< 1 min":ms<3600000?ms/60000+" min":ms/3600000+"h "+ms%3600000/60000+"m";
        int Start()=>((int)month.DayOfWeek+6)%7;
        PersonalItem Sample(DateTime day)=>personal?.Listening?.FirstOrDefault(x=>x.LastDay==Key(day));
        void UpdateMonth(int delta){
            month=month.AddMonths(delta);caption.Text=month.ToString("MMMM yyyy");
            back.Enabled=month>last.AddMonths(-11);forward.Enabled=month<last;
            var times=Enumerable.Range(0,DateTime.DaysInMonth(month.Year,month.Month)).Select(i=>Total(month.AddDays(i))).Where(t=>t>0).ToArray();
            detail.Text=times.Length==0?"No recorded listening for this month.":times.Length+" listening days    /    "+Span(times.Sum());
            note.Text=personal?.TrackListening==true?"Select a day for its recorded time and a matching recent track.":"Listening history is off. Use Wrapped to change it.";
            wall.Invalidate();
        }
        back=Act34(f,"","left",4,face,()=>UpdateMonth(-1));back.Bounds=new Rectangle(548,26,49,41);
        forward=Act34(f,"","right",4,face,()=>UpdateMonth(1));forward.Bounds=new Rectangle(733,26,49,41);
        Act34(f,"This month",null,4,face,()=>{month=last;UpdateMonth(0);}).Bounds=new Rectangle(606,26,116,41);
        Act34(f,"Wrapped","disc",1,face,()=>{OpenPersonalStudio();personalWindow?.Wrapped33();}).Bounds=new Rectangle(639,610,142,44);
        wall.Paint+=(s,e)=>{
            var g=e.Graphics;Prep34(g);
            for(int j=0;j<7;j++)Write34(g,month.AddDays(j-Start()).ToString("ddd").ToUpperInvariant(),micro,Mist34,j*109+5,0,94,27,1);
            for(int i=0;i<DateTime.DaysInMonth(month.Year,month.Month);i++){
                var day=month.AddDays(i);var ix=i+Start();
                var box=new RectangleF(ix%7*109+4,ix/7*75+30,101,67);var ms=Total(day);
                var person=ms>0?Sample(day):null;
                Bitmap art=null;
                if(person!=null){
                    int album=Juice(person.Artist,person.File)?Album35("",person.File):-1;
                    if(album>=0)art=covers[album];else portraits.TryGetValue(Artist999(person.Artist),out art);
                }
                if(art!=null)Cover34(g,art,box,10);
                Panel34(g,box,10,art!=null?Color.FromArgb(133,Night34):ms>0?Color.FromArgb(22,62,87):Slate34,today==day?Ice34:Color.FromArgb(26,White34));
                Write34(g,day.Day.ToString(),face,day>today?Mist34:White34,box.X+7,box.Y+3,65,25);
                Write34(g,Span(ms),micro,Ice34,box.X+7,box.Y+34,91,25);
            }
        };
        wall.MouseClick+=(s,e)=>{
            int i=e.X/109+7*((e.Y-30)/75)-Start();
            if(e.Y<30||i<0||i>=DateTime.DaysInMonth(month.Year,month.Month))return;
            var day=month.AddDays(i);var item=Sample(day);long elapsed=Total(day);
            detail.Text=day.ToString("ddd, d MMM")+"    /    "+(elapsed>0?Span(elapsed):"No time recorded")+(item==null?"":"    /    "+item.Artist+"  –  "+item.Title);
        };
        f.FormClosed+=delegate{calendar35=null;foreach(var p in covers)p?.Dispose();foreach(var p in portraits.Values)p?.Dispose();top.Dispose();face.Dispose();micro.Dispose();};
        f.Shown+=async delegate{
            if(personal==null||personal.Days.Count==0)return;
            var artists=personal.Listening.Where(x=>!string.IsNullOrEmpty(x.LastDay)).OrderByDescending(x=>x.LastDay)
                .Select(x=>Artist999(x.Artist)).Distinct(StringComparer.OrdinalIgnoreCase).Take(42).ToList();
            var data=await Task.Run(Jackets35);
            if(f.IsDisposed)return;
            for(int i=0;i<data.Length;i++)if(data[i]!=null){
                using var stream=new MemoryStream(Convert.FromBase64String(data[i].Split(',')[1]));using var img=new Bitmap(stream);covers[i]=new Bitmap(img,180,180);
            }
            wall.Invalidate();
            foreach(var artist in artists){
                var bmp=await Task.Run(()=>Still999(PortraitPath(artist),145));if(f.IsDisposed){bmp?.Dispose();return;}
                portraits[artist]=bmp;
            }
            wall.Invalidate();
        };
        UpdateMonth(0);f.Show();
    }
 }
}
