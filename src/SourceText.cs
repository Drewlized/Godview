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
        async(card,token)=>await sources.TryRead(stop=>SourceText(card.Handle,WindowChoice.IsMail(card),stop),TimeSpan.FromMilliseconds(2500),token)??new(""),
        async(h,token)=>{
            string image=await Task.Run(()=>Operator.Capture(h,true),token).WaitAsync(TimeSpan.FromSeconds(3),token);
            return (await ScreenText.Read(image,"",token).WaitAsync(TimeSpan.FromSeconds(6),token)).text;
        },(card,token)=>PrivateCheck(card.Handle,card.Process,card.Class,card.Title,token));
    // In the order it is read: a label comes right before its value.
    static SourceReader.Seen SourceText(IntPtr h,bool mail,CancellationToken token){
        Check(h,true);
        const int Most=40000;
        var lines=new List<string>();var side=new List<string>();int size=0;
        void Add(List<string> to,string? text){
            if(string.IsNullOrWhiteSpace(text) || size>=Most)return;
            text=text.Length>Most-size?text[..(Most-size)]:text;
            to.Add(text);size+=text.Length;
        }
        var cache=new CacheRequest();
        foreach(var property in new[]{AutomationElement.NameProperty,AutomationElement.IsOffscreenProperty,AutomationElement.IsPasswordProperty,AutomationElement.ControlTypeProperty,
            AutomationElement.IsSelectionPatternAvailableProperty})cache.Add(property);
        var timer=Stopwatch.StartNew();int seen=0;
        bool More()=>seen<2500 && size<Most && timer.ElapsedMilliseconds<2000;
        void Walk(AutomationElement parent,bool beside,int depth){
            try{
                using(cache.Activate())
                    for(var a=TreeWalker.ControlViewWalker.GetFirstChild(parent,cache);a!=null && More();a=TreeWalker.ControlViewWalker.GetNextSibling(a,cache)){
                        token.ThrowIfCancellationRequested();
                        seen++;
                        var c=a.Cached;
                        // Password boxes are never read, nor is anything inside them.
                        if(c.IsPassword || c.IsOffscreen)continue;
                        // A list where one message can be selected. A list inside a message can't.
                        bool list=beside || mail && (c.ControlType==ControlType.List || c.ControlType==ControlType.DataGrid || c.ControlType==ControlType.Table || c.ControlType==ControlType.Tree) &&
                            a.GetCachedPropertyValue(AutomationElement.IsSelectionPatternAvailableProperty) is true;
                        var to=list?side:lines;
                        if(c.ControlType==ControlType.Text){Add(to,c.Name);continue;}
                        if(c.ControlType==ControlType.Document || c.ControlType==ControlType.Edit){
                            if(a.TryGetCurrentPattern(TextPattern.Pattern,out var pattern))
                                foreach(var range in ((TextPattern)pattern).GetVisibleRanges().Take(400)){token.ThrowIfCancellationRequested();Add(to,range.GetText(8000));}
                            else if(a.TryGetCurrentPattern(ValuePattern.Pattern,out var value) && c.ControlType==ControlType.Edit)Add(to,((ValuePattern)value).Current.Value);
                        }
                        if(depth<60)Walk(a,list,depth+1);
                    }
            }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException){}
        }
        Walk(AutomationElement.FromHandle(h),false,0);
        // A page hands over all of its text at once, with the list in it.
        return new(SourceReader.Without(string.Join("\n",lines),side),string.Join("\n",side));
    }
}
