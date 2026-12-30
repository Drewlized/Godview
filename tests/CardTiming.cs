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
    static async Task Grid(Action<string> log)
    {
        // All cells are synthetic. Offset both axes and leave gutters between cards.
        using var frame=new Bitmap(644,248);
        string[] fonts=["Segoe UI","Arial","Calibri"];
        string[] times=["3:15","7:42","8:35"];
        int[] seconds=[195,462,515];
        Rect[] boxes=new Rect[6];
        var area=new Rectangle(-800,-320,frame.Width,frame.Height);
        using(var g=Graphics.FromImage(frame)){
            g.Clear(Color.DimGray);
            for(int n=0;n<boxes.Length;n++){
                int col=n%3,row=n/3,x=10+210*col,y=10+118*row;
                boxes[n]=new Rect(area.Left+x,area.Top+y,200,108);
                using var face=new Font(fonts[col],row==0?14:20,FontStyle.Bold,GraphicsUnit.Pixel);
                g.FillRectangle(Brushes.SteelBlue,x,y,200,108);
                g.FillRectangle(Brushes.Black,x+138,y+74,58,30);
                g.DrawString(times[(col+row)%3],face,Brushes.White,x+141,y+76);
            }
        }
        using var bytes=new MemoryStream();
        frame.Save(bytes,ImageFormat.Png);
        string png=Convert.ToBase64String(bytes.ToArray());
        int hits=0,misses=0,wrong=0;
        for(int row=0;row<2;row++){
            var cells=boxes.Skip(3*row).Take(3).ToArray();
            int[] unknown=[-1,-1,-1];
            var expected=Enumerable.Range(0,3).Select(i=>seconds[(i+row)%3]).ToArray();
            var watch=Stopwatch.StartNew();
            var read=await Desktop.PrintedDuration(png,area,cells,unknown,195,default);
            watch.Stop();
            for(int i=0;i<3;i++){
                int pick=CardDurationEvidence.Select(unknown,read,expected[i],default);
                if(pick<0)misses++;
                else if(pick==i && read.SequenceEqual(expected))hits++;
                else wrong++;
            }
            log($"GRID size={14+row*6} expected={string.Join(",",expected)} actual={string.Join(",",read)} ms={watch.ElapsedMilliseconds}");
            if(!read.SequenceEqual(expected)){
                for(int i=0;i<3;i++){
                    var single=await Desktop.PrintedDuration(png,area,[cells[i]],[-1],expected[i],default);
                    log($"GRID cell={row*3+i} font={fonts[i]} seconds={string.Join(",",single)}");
                }
            }
        }
        var all=Enumerable.Repeat(-1,6).ToArray();
        var full=await Desktop.PrintedDuration(png,area,boxes,all,195,default);
        int duplicate=CardDurationEvidence.Select(all,full,195,default);
        log($"GRID hits={hits} abstentions={misses} wrong={wrong} duplicate={duplicate} cells={full.Length}");
        if(duplicate>=0 || wrong!=0)throw new Exception("Unsafe grid duration evidence");
    }

    static async Task ProgressLabels(Action<string> log){
        string[] progress=["3:15 / --:--","--:-- / 3:15","3:15 /","/ 3:15","3:15／…","…⁄3:15","- 3:15","3:15 of ??:??","3:15 of 12","-3:15","−3:15","− 3:15","Remaining: 3:15","elapsed time 3:15","3:15 left","3:15 REMAINING","3:15 elapsed"];
        string[] totals=["Field / Lake 3:15","3:15 official preview","3:15","Lake - 3:15","Duration: 3:15","3 : 15"];
        foreach(string text in progress){
            int value=CardDurationEvidence.Read(text);
            if(value!=CardDurationEvidence.Conflict ||
                CardDurationEvidence.Select([-1,-1],[462,value],462,default)>=0)
                throw new Exception("Progress overlay treated as length: "+text);
        }
        foreach(string text in totals)
            if(CardDurationEvidence.Read(text)!=195)throw new Exception("Lost valid length: "+text);
        using var frame=new Bitmap(240,100);
        using var font=new Font("Arial",26,FontStyle.Bold,GraphicsUnit.Pixel);
        foreach(string badge in new[]{"3:15","3:15 left","3:15","3:15 / --:--","3:15"}){
            using(var g=Graphics.FromImage(frame)){
                g.Clear(Color.Black);
                g.DrawString(badge,font,Brushes.White,35,30);
            }
            using var png=new MemoryStream();
            frame.Save(png,ImageFormat.Png);
            var values=await Desktop.PrintedDuration(Convert.ToBase64String(png.ToArray()),
                new Rectangle(-240,0,240,100),[new(-240,0,240,100)],[-1],195,default);
            log($"PROGRESS badge={badge} values={string.Join(",",values)}");
            if(badge=="3:15" ? !values.SequenceEqual(new[]{195}) : values.Length!=0)
                throw new Exception("Unexpected changing progress decision");
        }
        log($"PROGRESS rejected={progress.Length} valid={totals.Length} transitions=5");
    }

    static async Task MixedScale(Action<string> log)
    {
        // Synthetic physical pixels only. A portrait display ends at x=0
        // beside a landscape display. Never rescale UIA rectangles a second time.
        int exact=0;
        foreach(int pct in new[]{125,150,175,200}){
            int w=240*pct/100,h=120*pct/100;
            var area=new Rectangle(-w,-h,w+240,h);
            using var frame=new Bitmap(area.Width,area.Height);
            using(var g=Graphics.FromImage(frame)){
                g.Clear(Color.Black);
                using var face=new Font("Arial",16*pct/100f,FontStyle.Bold,GraphicsUnit.Pixel);
                using var normal=new Font("Arial",16,FontStyle.Bold,GraphicsUnit.Pixel);
                g.DrawString("3:15",face,Brushes.White,w/3,h/3);
                g.DrawString("7:42",normal,Brushes.White,w+80,h-80);
            }
            using var stream=new MemoryStream();
            frame.Save(stream,ImageFormat.Png);
            string png=Convert.ToBase64String(stream.ToArray());
            Rect[] boxes=[new(-w+.25,-h+.25,w-.25,h-.25),new(0,-120,239.75,119.75)];
            int[] labels=[-1,-1];
            var values=await Desktop.PrintedDuration(png,area,boxes,labels,195,default);
            int pick=CardDurationEvidence.Select(labels,values,195,default);
            log($"DPI synthetic={pct}/100 bounds={area} values={string.Join(",",values)} pick={pick}");
            if(pick==0 && values.SequenceEqual(new[]{195,462}))exact++;
            else if(pick>=0)throw new Exception("Wrong mixed-scale decision");
            var first=new Desktop.WebLink(null!,"Lake","https://example.org/videos/a",boxes[0],"thumbnail");
            var second=first with{Title="Trail",Url="https://example.org/videos/b",Box=boxes[1]};
            var moved=first with{Box=new(-240,-120,240,120)};
            if(!Desktop.SameCardLayout([first,second],[first,second],["lake","trail"],boxes,boxes) ||
               Desktop.SameCardLayout([moved,second],[moved,second],["lake","trail"],boxes,boxes))
                throw new Exception("Stale display geometry accepted or stable layout lost");
            boxes[0]=new(-w-.25,-h,w,h);
            if((await Desktop.PrintedDuration("invalid",area,boxes,labels,195,default)).Length!=0)
                throw new Exception("Clipped mixed-scale competitor accepted");
        }
        if(exact!=4)throw new Exception($"Exact mixed-scale results {exact}/4");
    }

    static async Task Motion(Action<string> log)
    {
        // Moving bars and a changing luminance ramp make every card crop unique.
        // Alternate the requested duration so a stale answer selects the wrong card.
        using var frame=new Bitmap(480,100);
        using var font=new Font("Arial",26,FontStyle.Bold,GraphicsUnit.Pixel);
        string Render(int n){
            using(var g=Graphics.FromImage(frame)){
                g.Clear(Color.Black);
                for(int i=0;i<2;i++){
                    using var color=new SolidBrush(Color.FromArgb(30+n*3,55+i*30,100+n));
                    g.FillRectangle(color,i*240,0,48,100);
                    g.FillRectangle(Brushes.SteelBlue,i*240+(n*7+i*5)%36,0,10,100);
                    g.DrawString(((n+i)&1)==0?"3:15":"7:42",font,Brushes.White,i*240+95,28);
                }
            }
            using var stream=new MemoryStream();
            frame.Save(stream,ImageFormat.Png);
            return Convert.ToBase64String(stream.ToArray());
        }
        int[] labels=[-1,-1];
        var frames=Enumerable.Range(0,26).Select(Render).ToArray();
        int block=0;
        foreach(bool overlap in new[]{false,true,true,false}){
            block++;
            PanelReader.Clear();
            var ms=new double[24];
            int exact=0,wrong=0,miss=0;
            var area=new Rectangle(-240,-100,480,100);
            Rect[] boxes=[new(-240,-100,240,100),new(0,-100,240,100)];
            Task<int[]> ReadFrame(string png)=>overlap
                ? Desktop.PrintedDuration(png,area,boxes,labels,195,default)
                : Desktop.ReadDurationBatch(png,area,boxes,labels,195,default,overlap:false);
            await ReadFrame(frames[25]);
            int hits=PanelReader.Hits, bitmaps=PanelReader.BitmapAllocations;
            long allocated=GC.GetTotalAllocatedBytes(true);
            using var process=Process.GetCurrentProcess();
            var cpu=process.TotalProcessorTime;
            for(int n=0;n<ms.Length;n++){
                string png=frames[n];
                long start=Stopwatch.GetTimestamp();
                var read=await ReadFrame(png);
                int pick=CardDurationEvidence.Select(labels,read,195,default);
                ms[n]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if(pick<0)miss++;
                else if(pick==(n&1) && read[pick]==195 && read[1-pick]==462)exact++;
                else wrong++;
            }
            double cpuMs=(process.TotalProcessorTime-cpu).TotalMilliseconds;
            long bytes=GC.GetTotalAllocatedBytes(true)-allocated;
            Array.Sort(ms);
            log(FormattableString.Invariant($"MOTION block={block} overlap={overlap} n=24 exact={exact} abstain={miss} wrong={wrong} hits={PanelReader.Hits-hits} bitmaps={PanelReader.BitmapAllocations-bitmaps} median_ms={(ms[11]+ms[12])/2:F3} p95_ms={ms[22]:F3} cpu_ms={cpuMs:F1} allocated={bytes}"));
            if(exact!=ms.Length || wrong>0 || PanelReader.Hits!=hits)throw new Exception("Unsafe motion selection or repeated crop");
        }
    }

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
            await Motion(log);
            await MixedScale(log);
            await ProgressLabels(log);
            await Grid(log);
        }finally{PanelReader.Clear();}
    }
}
