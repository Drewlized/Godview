using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    internal static string? WikiTerm(string text,bool active){
        string q=Actions.CommandText(text).TrimEnd('!','.','?');
        if(!Regex.IsMatch(q,@"(?i)\bwikipedia\b") && !active)return null;
        var m=Regex.Match(q,@"(?i)^(?:(?:on|in|using|inside|within) (?:the )?wikipedia(?: tab| page)?[, ]+)?(?:search(?: for)?|look up|find|look for|search up)(?: (?:on |in )?wikipedia(?: for)?)?[, :]+(.+?)(?: (?:on|in|using) wikipedia)?$");
        if(!m.Success)return null;
        string term=m.Groups[1].Value.Trim();
        if(Regex.IsMatch(term,@"(?i)^(?:wikipedia|the web|google|youtube)$|\b(?:on|in|using) (?:google|youtube|github|the web|bing|my screen|my desktop)|\b(?:and then|then click|then open|new tab|instead of)\b"))return null;
        return term.Length is >0 and <=150 && !term.Any(char.IsControl)?term:null;
    }
    static bool WikiUrl(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var u) && u.Scheme=="https" && (u.Host=="wikipedia.org" || u.Host.EndsWith(".wikipedia.org",StringComparison.OrdinalIgnoreCase));
    static AutomationElement? WikiDoc(IntPtr h){
        if(h==0 || !Candidate(h) || ProcessName(Check(h)) is not ("chrome" or "firefox" or "msedge" or "brave" or "opera" or "vivaldi"))return null;
        return Controls(AutomationElement.FromHandle(h),ControlType.Document).FirstOrDefault(d=>!d.Current.IsOffscreen && WikiUrl(Val(d)));
    }
    internal static string SearchWiki(IntPtr h,string term,CancellationToken ct,bool fixture=false){
        ct.ThrowIfCancellationRequested();
        var doc=WikiDoc(h);
        if(doc==null && !fixture){
            var other=Windows().FirstOrDefault(w=>Name(w).Contains("Wikipedia",StringComparison.OrdinalIgnoreCase) && WikiDoc(w)!=null);
            if(other!=0){h=other;doc=WikiDoc(h);}
            else{
                var status=FocusNamedTab("Wikipedia",ct,"browser tab");
                if(!status.StartsWith("Showing"))return "I couldn’t find one open Wikipedia tab. I left the browser unchanged.";
                h=Target(0);SpinWait.SpinUntil(()=>ct.IsCancellationRequested || (doc=WikiDoc(h))!=null,1500);
            }
        }
        if(doc==null)return "I couldn’t verify a Wikipedia page. I left this tab alone.";
        ct.ThrowIfCancellationRequested();
        if(!fixture)Focus(h);
        string original=Val(doc);
        for(int attempt=0;attempt<4;attempt++)try{
        ct.ThrowIfCancellationRequested();doc=WikiDoc(h)??throw Error("Wikipedia tab lost.");
        if(Val(doc)!=original)break;
        var boxes=Controls(doc,ControlType.Edit,ControlType.ComboBox).Where(e=>!e.Current.IsPassword && !e.Current.IsOffscreen && e.Current.IsEnabled && Regex.IsMatch(e.Current.Name??"",@"(?i)search|find") && e.TryGetCurrentPattern(ValuePattern.Pattern,out var p)&&!((ValuePattern)p).Current.IsReadOnly).ToArray();
        var buttons=Controls(doc,ControlType.Button).Where(e=>!e.Current.IsOffscreen && e.Current.IsEnabled && Regex.IsMatch(e.Current.Name??"",@"(?i)^search(?: wikipedia)?$")).ToArray();
        if(boxes.Length==0 || buttons.Length==0)return "I couldn’t see the Wikipedia search field and button. I kept this tab open.";
        var box=boxes[0];var rect=box.Current.BoundingRectangle;
        var submit=buttons.OrderBy(e=>Math.Abs(e.Current.BoundingRectangle.Top-rect.Top)+Math.Abs(e.Current.BoundingRectangle.Left-rect.Right)).First();
        if(!fixture)RequireFocus(h);
        ct.ThrowIfCancellationRequested();
        if(Val(doc)!=original)throw Error("Wikipedia moved to another page.");
        ((ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern)).SetValue(term);
        ct.WaitHandle.WaitOne(120);ct.ThrowIfCancellationRequested();
        if(fixture)Console.WriteLine($"Document stable {Val(doc)==original}, field={box.Current.Name} value={Val(box)}, expected={term}, submit={submit.Current.Name}, visible={!submit.Current.IsOffscreen}");
        if(Val(doc)!=original || Val(box)!=term || submit.Current.IsOffscreen){ct.WaitHandle.WaitOne(250);continue;}
        if(!fixture)RequireFocus(h);
        Press(submit);break;
        }catch(ElementNotAvailableException){ct.WaitHandle.WaitOne(300);}
        for(int i=0;i<55;i++){
            ct.WaitHandle.WaitOne(160);ct.ThrowIfCancellationRequested();
            try{
                var page=WikiDoc(h);if(page==null)continue;
                string url=Val(page);
                if(url!=original && (Words(Uri.UnescapeDataString(url)).Contains(Words(term)) || Words(page.Current.Name).Contains(Words(term))))return "Found "+term+" in the same Wikipedia tab.";
            }catch(ElementNotAvailableException){}
        }
        return "Wikipedia received the search, but I couldn’t verify the result.";
    }
}
