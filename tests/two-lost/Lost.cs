using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;

// Test only. Says why a button wasn't found and why a control counted as covered.
static class Lost
{
    [ModuleInitializer] internal static void Hook(){
        RealTrial.Extra=(h,words)=>Desktop.Diagnose(h,words);
        if(Environment.GetEnvironmentVariable("REAL_BUSY")=="1")
            for(int i=0;i<Environment.ProcessorCount;i++)new Thread(()=>{while(true)Thread.SpinWait(1000);}){IsBackground=true}.Start();
    }
}
public static partial class Desktop
{
    static string Id(AutomationElement a){try{var c=a.Current;return c.ControlType.ProgrammaticName.Replace("ControlType.","")+" “"+RealTrial.Cut(c.Name??"",24)+"” "+string.Join(".",a.GetRuntimeId())+" "+c.BoundingRectangle;}catch(Exception e){return e.GetType().Name;}}
    static string Trial(nint h,Item item,Point p){
        for(int n=0;n<6;n++){
            var line=new List<string>();var clock=Stopwatch.StartNew();
            try{
                var c=item.Element.Current;
                line.Add($"unchanged {Unchanged(item)} owns {OwnsPoint(h,item,p)} receives {ReceivesNow(item.Element,p)} at {p}");
                line.Add($"item {Id(item.Element)} was {item.Label} {item.Rect} enabled {c.IsEnabled} hidden {c.IsOffscreen}");
                for(var hit=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));hit!=null && line.Count<9;hit=TreeWalker.RawViewWalker.GetParent(hit))line.Add("hit "+Id(hit));
                line.Add("parent "+(TreeWalker.ControlViewWalker.GetParent(item.Element) is {} up?Id(up):"none"));
            }catch(Exception e){line.Add(e.GetType().Name+" "+e.Message);}
            RealTrial.Log($"  COVER {n} ({clock.ElapsedMilliseconds} ms) "+string.Join(" | ",line));
            Thread.Sleep(250);
        }
        return "";
    }
    internal static void Diagnose(nint h,string words){
        if(!words.Contains("PDF",StringComparison.OrdinalIgnoreCase) && !words.Contains("bold"))return;
        var clock=Stopwatch.StartNew();string how;
        try{InspectFor(h,words,out _);var v=RequireView(h);
            how=$"{v.Items.Count} controls, last ones {string.Join(", ",v.Items.TakeLast(3).Select(i=>i.Label))}; has the button {v.Items.Any(i=>ProgramCommand.Label(Named(i))=="export directly as pdf")}, has Bold {v.Items.Any(i=>Named(i)=="Bold")}";}
        catch(Exception e){how=e.GetType().Name+" "+e.Message;}
        RealTrial.Log($"  READ {clock.ElapsedMilliseconds} ms: {how}");
    }
}
