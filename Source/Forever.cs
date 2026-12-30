using System;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Drawing;
using System.Drawing.Imaging;
namespace MusicBeePlugin;
public partial class Plugin {
 public sealed partial class KaraokeLyricsControl {
    static readonly int[] Records35={7,11,12,14,22};
    static readonly string[] Names35={"Goodbye & Good Riddance","Death Race For Love","Legends Never Die","Fighting Demons","The Party Never Ends"};
    static string AlbumKey35(string s)=>Regex.Replace((s??"").ToLowerInvariant().Replace("&","and"),"[^a-z0-9]","");
    static readonly string[] Keys35=Names35.Select(AlbumKey35).ToArray();
    static int Album35(string name,string path){
        string tag=AlbumKey35(name);
        for(int i=0;i<Keys35.Length;i++)if(tag.StartsWith(Keys35[i],StringComparison.Ordinal))return i;
        if(String.IsNullOrWhiteSpace(path))return -1;
        try{
            string dir=Path.GetDirectoryName(path);
            foreach(var part in dir.Split('\\','/').Reverse()){
                var t=AlbumKey35(Strip999(part));for(int i=0;i<Keys35.Length;i++)if(t.StartsWith(Keys35[i],StringComparison.Ordinal))return i;
            }
        }catch{}
        return -1;
    }
    static string[] Jackets35(){
        var list=new string[5];
        for(int i=0;i<list.Length;i++){
            try{
                string f=Records35[i]+". "+Names35[i],path=Path.Combine(Home999,"4. Cover Art",Buckets999[0],f);
                var file=Files999(path,"*.png").OrderByDescending(x=>AlbumKey35(Path.GetFileNameWithoutExtension(x))==Keys35[i]).FirstOrDefault();
                using var img=Still999(file,384);if(img==null)continue;
                using var stream=new MemoryStream();img.Save(stream,ImageFormat.Jpeg);
                list[i]="data:image/jpeg;base64,"+Convert.ToBase64String(stream.ToArray());
            }catch{}
        }return list;
    }
    void Forever35(int mode){
        OpenInfinity(false);
        if(cinema!=null)cinema.view35=mode;
    }
    void Browse35(int index){
        if(index<0||index>=5)return;
        OpenVault();vault?.Go35(index);
    }
 }
}
