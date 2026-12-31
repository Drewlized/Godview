using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;
// Real programs on a throwaway computer: are their small icons found, and what do their own tooltips call them?
// Prints only those names. Nothing is pressed.
static class RealHints{
    internal static int Run(string[] programs){
        foreach(string path in programs){
            Console.WriteLine("== "+Path.GetFileNameWithoutExtension(path));
            try{Task.Run(()=>One(path)).GetAwaiter().GetResult();}catch(Exception e){Console.WriteLine("could not: "+e.GetType().Name+": "+e.Message);}
        }
        return 0;
    }
    static async Task One(string path){
        string name=Path.GetFileNameWithoutExtension(path);
        var started=Process.Start(new ProcessStartInfo(path,name=="vlc"?"--no-qt-privacy-ask --no-qt-updates-notif":name=="swriter"?"--norestore --nologo --nofirststartwizard":""){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(path)!});
        nint h=0;var clock=Stopwatch.StartNew();Size last=default;int steady=0;
        // A start picture comes first in some of them. The window counts once its size stays.
        while(clock.ElapsedMilliseconds<90_000 && steady<8){
            await Task.Delay(1000);
            h=Process.GetProcesses().Where(p=>{try{return p.ProcessName.StartsWith(name=="swriter"?"soffice":name[..3],StringComparison.OrdinalIgnoreCase);}catch{return false;}}).Select(p=>p.MainWindowHandle).FirstOrDefault(w=>w!=0);
            if(h==0)continue;
            try{Desktop.FrontForTest(h);using var picture=new Bitmap(new MemoryStream(Convert.FromBase64String(Operator.Capture(h,true))));steady=picture.Size==last && picture.Width>(name.StartsWith("gimp")?900:500)?steady+1:0;last=picture.Size;}catch(Exception e){steady=0;if(clock.ElapsedMilliseconds>80_000)Console.WriteLine(e.Message);}
        }
        if(h==0 || steady==0){Console.WriteLine("no window came");return;}
        List<Rectangle> icons;Size size;
        using(var picture=new Bitmap(new MemoryStream(Convert.FromBase64String(Operator.Capture(h,true))))){size=picture.Size;icons=SmallIcon.Icons(SmallIcon.Points(picture));}
        Console.WriteLine($"window {size.Width} by {size.Height}, {icons.Count} small drawings, in front {Desktop.Target(0)==h}, front is {Process.GetProcesses().Where(p=>p.MainWindowHandle==Desktop.Target(0)).Select(p=>p.ProcessName).FirstOrDefault()}");
        int named=0,n=0,failed=0;var times=new List<long>();
        foreach(var icon in icons.Take(60)){
            var t=Stopwatch.StartNew();n++;string says;
            try{Desktop.FrontForTest(h);Desktop.InspectFor(h,"",out _);says=await Desktop.Hint(h,(int)Math.Round((icon.X+icon.Width/2d)*1000/(size.Width-1)),(int)Math.Round((icon.Y+icon.Height/2d)*1000/(size.Height-1)),default);}catch(Exception e){says="";if(failed++<3)Console.WriteLine(e.GetType().Name+": "+e.Message);}
            if(says=="")continue;
            named++;times.Add(t.ElapsedMilliseconds);Console.WriteLine($"  {icon.Width}x{icon.Height} at {icon.X},{icon.Y}: {says}");
        }
        // The next one needs the front for itself.
        try{started?.Kill(true);}catch(Exception){}
        Console.WriteLine($"{named} of {n} answered with a name, middle {(times.Count==0?0:times.Order().ElementAt(times.Count/2))} ms");
    }
}
