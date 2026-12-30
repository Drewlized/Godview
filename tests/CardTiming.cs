// Compiled only in the offline CI copy. No desktop capture or input.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Rect=System.Windows.Rect;
namespace DrewOrbit;

internal static class CardTiming
{
    internal static async Task Run(Action<string> log)
    {
        using var frame=new Bitmap(480,100);
        using(var g=Graphics.FromImage(frame))
        using(var font=new Font("Arial",32,FontStyle.Bold,GraphicsUnit.Pixel)){
            g.Clear(Color.Black);
            g.DrawString("7:12",font,Brushes.White,65,28);
            g.DrawString("8:35",font,Brushes.White,305,28);
        }
        using var stream=new MemoryStream();
        frame.Save(stream,ImageFormat.Png);
        string png=Convert.ToBase64String(stream.ToArray());
        var area=new Rectangle(-480,0,480,100);
        Rect[] boxes=[new(-480,0,240,100),new(-240,0,240,100)];
        int[] labels=[-1,-1];
        async Task<int[]> Read()=>await Desktop.PrintedDuration(png,area,boxes,labels,432,default);
        PanelReader.Clear();
        try{
            var initial=await Read();
            log("CARD first="+string.Join(",",initial));
            int wrong=0, correct=0;
            foreach(bool cached in new[]{false,true}){
                var times=new double[30];
                int hits=PanelReader.Hits, ok=0;
                for(int i=0;i<times.Length;i++){
                    if(!cached)PanelReader.Clear();
                    long start=Stopwatch.GetTimestamp();
                    var values=await Read();
                    int selected=CardDurationEvidence.Select(labels,values,432,default);
                    times[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    if(selected==0 && values.SequenceEqual(new[]{432,515}))ok++;
                    else if(selected>=0)wrong++;
                }
                correct+=ok;
                Array.Sort(times);
                log(FormattableString.Invariant($"CARD cached={cached} n=30 exact={ok} hits={PanelReader.Hits-hits} median_ms={(times[14]+times[15])/2:F3} p95_ms={times[28]:F3} max_ms={times[29]:F3}"));
            }
            if(wrong!=0 || correct!=60)throw new Exception($"Card OCR exact={correct}/60 wrong={wrong}");
        }finally{PanelReader.Clear();}
    }
}
