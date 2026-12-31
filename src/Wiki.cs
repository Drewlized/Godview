using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    internal static string? WikiTerm(string text,bool active){
        string q=Actions.CommandText(text);
        q=Regex.Replace(q,@"(?i)^could you (?=search wikipedia for )","");
        q=Regex.Replace(q,@"(?i)^busca en wikipedia (.+)$","search Wikipedia for $1");
        if(!active && !Regex.IsMatch(q,@"(?i)^(?:(?:on|in|using|inside|within) (?:the )?wikipedia\b|(?:search|look up|find|look for|search up) (?:on |in )?wikipedia\b)| (?:on|in|using) wikipedia$"))return null;
        var m=Regex.Match(q,@"(?i)^(?:(?:on|in|using|inside|within) (?:the )?wikipedia(?: tab| page)?[, ]+)?(?:search(?: for)?|look up|find|look for|search up)(?: (?:on |in )?wikipedia(?: for)?)?[, :]+(.+?)(?: (?:on|in|using) wikipedia)?$");
        if(!m.Success)return null;
        string term=m.Groups[1].Value.Trim();
        if(Regex.IsMatch(text,@"(?i)^\s*(?:in wikipedia,|could you search wikipedia for )"))
            term=term.TrimEnd('!','.','?');
        if(term.Length is 0 or >150 || term.Any(char.IsControl))return null;
        if((term.StartsWith('“') && term.EndsWith('”') && term.Count(c=>c=='“'||c=='”')==2) ||
           (term.StartsWith('"') && term.EndsWith('"') && term.Count(c=>c=='"')==2))return term;
        if(Regex.IsMatch(term,@"(?i)^(?:the web|google|youtube|github|bing)(?: for |$)"))return null;
        if(Regex.IsMatch(term,@"(?i)^(?:wikipedia|the web|google|youtube)$|\b(?:on|in|using) (?:google|youtube|github|the web|bing|my screen|my desktop)|\b(?:and then|then click|then open|and open|actually|in the .{1,48} tab|address bar|new tab|instead of)\b"))return null;
        return term;
    }
    static bool WikiUrl(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var u) &&
        u.Scheme=="https" && u.IsDefaultPort && u.UserInfo=="" &&
        (u.Host=="wikipedia.org" || u.Host.EndsWith(".wikipedia.org",StringComparison.OrdinalIgnoreCase));
    static AutomationElement? WikiDoc(IntPtr h){
        if(h==0 || !Candidate(h) || ProcessName(Check(h)) is not ("chrome" or "firefox" or "msedge" or "brave" or "opera" or "vivaldi"))return null;
        var docs=Controls(AutomationElement.FromHandle(h),ControlType.Document)
            .Where(d=>!d.Current.IsOffscreen).Take(2).ToArray();
        return docs.Length==1 && WikiUrl(Val(docs[0]))?docs[0]:null;
    }
    internal static bool WikiResult(string original,string url,string term){
        if(!WikiUrl(url) || !WikiUrl(original) || url==original || string.IsNullOrWhiteSpace(term))return false;
        var uri=new Uri(url);
        if(uri.Host!=new Uri(original).Host)return false;
        var searches=uri.Query.TrimStart('?').Split('&').Select(p=>p.Split('=',2))
            .Where(p=>System.Net.WebUtility.UrlDecode(p[0])=="search").ToArray();
        if(searches.Length>0)return (uri.AbsolutePath=="/w/index.php" || uri.AbsolutePath=="/wiki/Special:Search") &&
            searches.Length==1 && searches[0].Length==2 && System.Net.WebUtility.UrlDecode(searches[0][1])==term;
        return uri.AbsolutePath.StartsWith("/wiki/",StringComparison.Ordinal) &&
            string.Equals(Uri.UnescapeDataString(uri.AbsolutePath[6..]).Replace('_',' '),term.Replace('_',' '),StringComparison.OrdinalIgnoreCase);
    }
    internal static string SearchWiki(IntPtr h,string term,CancellationToken ct,bool fixture=false){
        ct.ThrowIfCancellationRequested();
        var doc=WikiDoc(h);
        if(doc==null && !fixture){
            var matches=Windows().Where(w=>Name(w).Contains("Wikipedia",StringComparison.OrdinalIgnoreCase) && WikiDoc(w)!=null).Take(2).ToArray();
            if(matches.Length>1)return "Which Wikipedia window should I use?";
            if(matches.Length==1){h=matches[0];doc=WikiDoc(h);}
            else{
                var status=FocusNamedTab("Wikipedia",ct,"browser tab");
                if(!status.StartsWith("Showing"))return "I couldn’t find one open Wikipedia tab.";
                h=Target(0);SpinWait.SpinUntil(()=>ct.IsCancellationRequested || (doc=WikiDoc(h))!=null,1500);
            }
        }
        ct.ThrowIfCancellationRequested();
        if(doc==null)return "I couldn’t verify a Wikipedia page. I left this tab alone.";
        string original=Val(doc), key=CurrentTabKey(h,doc);
        if(string.IsNullOrEmpty(key))return "I couldn't verify the Wikipedia tab.";
        var id=doc.GetRuntimeId();
        string[] Strip(AutomationElement page){
            return StripTabs(Controls(AutomationElement.FromHandle(h),ControlType.TabItem),
                    BoxOf,BoxOf(page))
                .Select(t=>string.Join(".",t.GetRuntimeId())).ToArray();
        }
        var tabs=Strip(doc);
        if(tabs.Count(k=>k==key)!=1)return "I couldn't verify the Wikipedia tab strip.";
        ct.ThrowIfCancellationRequested();
        if(!fixture)Focus(h);
        void CheckIdentity(AutomationElement live){
            ct.ThrowIfCancellationRequested();
            if(!fixture)RequireFocus(h);
            if(CurrentTabKey(h,live)!=key || !Strip(live).SequenceEqual(tabs))
                throw Error("The Wikipedia tab changed. I stopped.");
        }
        (AutomationElement Box,AutomationElement Submit) Discover(){
            var live=WikiDoc(h)??throw Error("Wikipedia document lost.");
            CheckIdentity(live);
            if(Val(live)!=original || !id.SequenceEqual(live.GetRuntimeId()))throw Error("Wikipedia document changed.");
            var boxes=Controls(live,ControlType.Edit,ControlType.ComboBox).Where(e=>!e.Current.IsPassword &&
                !e.Current.IsOffscreen && e.Current.IsEnabled && Regex.IsMatch(e.Current.Name??"",@"(?i)\b(?:search|find)\b") &&
                e.TryGetCurrentPattern(ValuePattern.Pattern,out var p)&&!((ValuePattern)p).Current.IsReadOnly).Take(2).ToArray();
            var buttons=Controls(live,ControlType.Button).Where(e=>!e.Current.IsOffscreen && e.Current.IsEnabled &&
                Regex.IsMatch(e.Current.Name??"",@"(?i)^search(?: wikipedia)?$")).Take(2).ToArray();
            if(boxes.Length!=1 || buttons.Length!=1)throw Error("I need one Wikipedia search field and button.");
            return (boxes[0],buttons[0]);
        }
        try{
            // A narrow window keeps the field behind a button, and some pages show two. The general way knows both.
            if(!fixture && Controls(doc,ControlType.Edit,ControlType.ComboBox).Count(e=>!e.Current.IsOffscreen && Regex.IsMatch(e.Current.Name??"",@"(?i)\b(?:search|find)\b"))!=1 |
               Controls(doc,ControlType.Button).Count(e=>!e.Current.IsOffscreen && e.Current.IsEnabled && Regex.IsMatch(e.Current.Name??"",@"(?i)^search(?: wikipedia)?$"))!=1)
                return InPage(h,term,ct);
            var initial=Discover();
            var field=initial.Box.GetRuntimeId();
            var button=initial.Submit.GetRuntimeId();
            var previous=Val(initial.Box);
            (AutomationElement Box,AutomationElement Submit) Recheck(string expected){
                var current=Discover();
                if(!field.SequenceEqual(current.Box.GetRuntimeId()) || !button.SequenceEqual(current.Submit.GetRuntimeId()) ||
                   Val(current.Box)!=expected)throw Error("The Wikipedia search controls changed.");
                CheckIdentity(doc);
                ct.ThrowIfCancellationRequested();
                return current;
            }
            var value=(ValuePattern)Recheck(previous).Box.GetCurrentPattern(ValuePattern.Pattern);
            ct.ThrowIfCancellationRequested();
            value.SetValue(term);
            ShortPause.Wait(()=>Val(initial.Box)==term,120,ct);
            var submit=Recheck(term).Submit;
            ct.ThrowIfCancellationRequested();
            Press(submit);
        }catch(ElementNotAvailableException){return "Wikipedia changed. I stopped without retrying.";}
        for(int i=0;i<55;i++){
            if(ct.WaitHandle.WaitOne(160))ct.ThrowIfCancellationRequested();
            try{
                var page=WikiDoc(h);if(page==null)continue;
                CheckIdentity(page);
                string url=Val(page);
                if(url==original)continue;
                // "black holes" opens the page "Black hole". Same site, same tab: that is the answer.
                if(!WikiResult(original,url,term))
                    return WikiUrl(url) && new Uri(url).Host==new Uri(original).Host && new Uri(url).AbsolutePath.StartsWith("/wiki/",StringComparison.Ordinal)?"Opened what Wikipedia has for “"+term+"”.":"I could not verify a Wikipedia search result.";
                if(ct.WaitHandle.WaitOne(160))ct.ThrowIfCancellationRequested();
                var settled=WikiDoc(h);
                if(settled==null || !Automation.Compare(page,settled) || Val(settled)!=url)break;
                CheckIdentity(settled);
                ct.ThrowIfCancellationRequested();
                return "Found "+term+" in the same Wikipedia tab.";
            }catch(ElementNotAvailableException){}
        }
        return "I could not verify a Wikipedia search result.";
    }
}
