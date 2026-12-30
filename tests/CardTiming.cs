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
        using var font=new Font("Arial",32,FontStyle.Bold,GraphicsUnit.Pixel);
        using(var g=Graphics.FromImage(frame)){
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
            if(initial.Length==0){
                bool light=false;
                int size=32;
                string label="7:12";
                foreach(double zoom in new[]{1.0,1.25,1.5,2.0,2.25,2.5,2.75,3.0})
                foreach(var interpolation in new[]{System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic,System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor}){
                    using var probe=new Bitmap(240,100);
                    using(var canvas=Graphics.FromImage(probe))
                    using(var face=new Font("Arial",size,FontStyle.Bold,GraphicsUnit.Pixel)){
                        canvas.Clear(light?Color.White:Color.Black);
                        canvas.DrawString(label,face,light?Brushes.Black:Brushes.White,65,28);
                    }
                    using var scaled=new Bitmap((int)(240*zoom),(int)(100*zoom));
                    using(var canvas=Graphics.FromImage(scaled)){
                        canvas.InterpolationMode=interpolation;
                        canvas.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                        canvas.DrawImage(probe,new Rectangle(0,0,scaled.Width,scaled.Height),new Rectangle(0,0,240,100),GraphicsUnit.Pixel);
                    }
                    var raw=await PanelReader.Read(scaled,default);
                    log($"CARD probe zoom={zoom} mode={interpolation} label={label} text=[{raw}] parsed={CardDurationEvidence.Read(raw)}");
                }
                throw new Exception("Initial duration decision failed");
            }
            int wrong=0, correct=0;
            foreach(bool cached in new[]{false,true}){
                var times=new double[30];
                int hits=PanelReader.Hits, ok=0;
                int beforeBitmaps=PanelReader.BitmapAllocations;
                for(int i=0;i<times.Length;i++){
                    if(!cached)PanelReader.Clear();
                    long start=Stopwatch.GetTimestamp();
                    var values=await Read();
                    int selected=CardDurationEvidence.Select(labels,values,432,default);
                    times[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    if(selected==0 && values.SequenceEqual(new[]{432,515}))ok++;
                    else if(selected>=0)wrong++;
                }
                int bitmaps=PanelReader.BitmapAllocations-beforeBitmaps;
                if(!cached && bitmaps==0)throw new Exception("No OCR bitmap allocations observed");
                if(cached && PanelReader.Hits==hits)throw new Exception("Cache was never exercised");
                log($"CARD native_bitmaps={bitmaps} cached={cached}");
                correct+=ok;
                Array.Sort(times);
                log(FormattableString.Invariant($"CARD cached={cached} n=30 exact={ok} hits={PanelReader.Hits-hits} median_ms={(times[14]+times[15])/2:F3} p95_ms={times[28]:F3} max_ms={times[29]:F3}"));
            }
            if(wrong!=0 || correct!=60)throw new Exception($"Card OCR exact={correct}/60 wrong={wrong}");
            // Change only synthetic pixels while retaining the same bounds and cache.
            async Task Expect(string left,string right,int expected){
                using(var g=Graphics.FromImage(frame)){
                    g.Clear(Color.Black);
                    g.DrawString(left,font,Brushes.White,65,28);
                    g.DrawString(right,font,Brushes.White,305,28);
                }
                using var updated=new MemoryStream();
                frame.Save(updated,ImageFormat.Png);
                png=Convert.ToBase64String(updated.ToArray());
                var values=await Read();
                int actual=CardDurationEvidence.Select(labels,values,432,default);
                log($"CARD mutation [{left},{right}] selected={actual} values={string.Join(",",values)}");
                if(actual!=expected || (right=="" && values.Length!=0) ||
                    (right!="" && !values.SequenceEqual(left==right?new[]{432,432}:new[]{515,432})))
                    throw new Exception("Unexpected decision after crop mutation");
            }
            await Expect("8:35","7:12",1);
            await Expect("7:12","7:12",CardDurationEvidence.Conflict);
            await Expect("7:12","",CardDurationEvidence.Conflict);
        }finally{PanelReader.Clear();}
    }
}
