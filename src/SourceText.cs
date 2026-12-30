using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// The two ways to look into a window that is not in front. Neither gives it the
// focus, sends input or stores anything.
public static partial class Desktop
{
    static readonly BoundedReader sources=new();
    internal static readonly SourceReader.Eyes SourceEyes=new(h=>WindowCardOf(h),
        async(h,token)=>await sources.TryRead(stop=>SourceText(h,stop),TimeSpan.FromMilliseconds(2500),token)??"",
        async(h,token)=>{
            string image=await Task.Run(()=>Operator.Capture(h,true),token).WaitAsync(TimeSpan.FromSeconds(3),token);
            return (await ScreenText.Read(image,"",token).WaitAsync(TimeSpan.FromSeconds(6),token)).text;
        },(card,token)=>PrivateCheck(card.Handle,card.Process,card.Class,card.Title,token));
    static string SourceText(IntPtr h,CancellationToken token){
        Check(h,true);
        const int Most=40000;
        var lines=new List<string>();int size=0;
        void Add(string? text){
            if(string.IsNullOrWhiteSpace(text) || size>=Most)return;
            text=text.Length>Most-size?text[..(Most-size)]:text;
            lines.Add(text);size+=text.Length;
        }
        var cache=new CacheRequest();
        foreach(var property in new[]{AutomationElement.NameProperty,AutomationElement.IsOffscreenProperty,AutomationElement.IsPasswordProperty,AutomationElement.ControlTypeProperty})cache.Add(property);
        var pending=new Queue<AutomationElement>();
        pending.Enqueue(AutomationElement.FromHandle(h));
        var timer=Stopwatch.StartNew();
        for(int seen=0;pending.Count>0 && seen<2500 && size<Most && timer.ElapsedMilliseconds<2000;){
            var parent=pending.Dequeue();
            try{
                using(cache.Activate())
                    for(var a=TreeWalker.ControlViewWalker.GetFirstChild(parent,cache);a!=null && seen<2500 && timer.ElapsedMilliseconds<2000;a=TreeWalker.ControlViewWalker.GetNextSibling(a,cache)){
                        token.ThrowIfCancellationRequested();
                        seen++;
                        var c=a.Cached;
                        // Password boxes are never read, nor is anything inside them.
                        if(c.IsPassword || c.IsOffscreen)continue;
                        if(c.ControlType==ControlType.Text)Add(c.Name);
                        else if(c.ControlType==ControlType.Document || c.ControlType==ControlType.Edit){
                            if(a.TryGetCurrentPattern(TextPattern.Pattern,out var pattern))
                                foreach(var range in ((TextPattern)pattern).GetVisibleRanges().Take(400)){token.ThrowIfCancellationRequested();Add(range.GetText(8000));}
                            else if(a.TryGetCurrentPattern(ValuePattern.Pattern,out var value) && c.ControlType==ControlType.Edit)Add(((ValuePattern)value).Current.Value);
                            pending.Enqueue(a);
                        }else pending.Enqueue(a);
                    }
            }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException){}
        }
        return string.Join("\n",lines);
    }
}
