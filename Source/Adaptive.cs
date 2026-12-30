using System;
using System.Drawing;
using System.Collections.Generic;
using System.Diagnostics;

namespace MusicBeePlugin;
public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        // Use a rolling paint budget and hysteresis to avoid jumping between rates.
        private double frameBudget;
        private int budgetSamples,adaptiveCap=120;
        private void TrackPaintTime(long start)
        {
            if(!Directing || !LiveStyle.Adaptive)return;
            double ms=Math.Min(90,(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency);
            frameBudget=frameBudget*.92+ms*.08;
            if(++budgetSamples<28)return;
            budgetSamples=0;
            if(frameBudget>27)adaptiveCap=24;
            else if(frameBudget>17)adaptiveCap=30;
            else if(frameBudget>12)adaptiveCap=45;
            else if(frameBudget<9)adaptiveCap=120;
        }
        private int EffectiveFps(int requested)=>!Directing || !LiveStyle.Adaptive?requested:Math.Min(adaptiveCap,requested);
        private readonly Dictionary<string,Bitmap> albumBank=new Dictionary<string,Bitmap>();
        private readonly Queue<string> albumOrder=new Queue<string>();
        private bool warming;
        private void RememberCover(Bitmap image)
        {
            if(parentPanel!=null || warming || image==null || albumName.Length==0 || !Directing)return;
            var key=WorldScope(2);
            if(string.IsNullOrWhiteSpace(key))return;
            try
            {
                var thumb=new Bitmap(image,300,300);
                if(albumBank.TryGetValue(key,out var prior))prior.Dispose();else albumOrder.Enqueue(key);
                albumBank[key]=thumb;
                while(albumOrder.Count>4)
                {
                    var oldest=albumOrder.Dequeue();
                    albumBank[oldest].Dispose();albumBank.Remove(oldest);
                }
            }catch{}
        }
        private void WarmAlbum()
        {
            if(parentPanel!=null || albumName.Length==0 || !Directing || !albumBank.TryGetValue(WorldScope(2),out var image))return;
            try{warming=true;SetAlbumArtwork(image);}
            finally{warming=false;}
        }
        private void ReleaseAlbumBank()
        {
            foreach(var image in albumBank.Values)image.Dispose();
            albumBank.Clear();albumOrder.Clear();
        }
    }
}
