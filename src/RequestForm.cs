using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
namespace DrewOrbit;
public partial class Popup{
    void RecentActivity(object sender,RoutedEventArgs e){
        string[] rows;
        lock(turnLog) rows=turnLog.TakeLast(80).ToArray();
        var lines=rows.Select(line=>{
            var pieces=line.Split(' ',3);
            if(pieces.Length!=3 || !long.TryParse(pieces[0].Replace("ms",""),out long at))return "";
            string description=pieces[2] switch{
                "request"=>"Request started",
                "speech dispatched"=>"Voice request reached task handler",
                "speaker rejected"=>"Voice did not match the speaker filter",
                "echo skipped"=>"Audio resembled my own reply",
                "route"=>"Choosing what to do",
                "verified page"=>"Verified the browser destination",
                "toolbar reload"=>"Checking the current tab for a refresh",
                "toolbar forward"=>"Checking forward navigation",
                "toolbar invoked"=>"Activated the browser toolbar control",
                "toolbar shortcut"=>"Sent the browser shortcut",
                "toolbar verified"=>"Verified navigation in the same tab",
                "tab selection"=>"Switching to the requested tab",
                "tab verified"=>"Matched the selected tab and its page",
                "page follow-up"=>"Checking your reply against the visible choices",
                "thumbnail observation"=>"Read the current video links and thumbnails",
                "matched visible duration"=>"Matched one video by its accessible duration",
                "matched printed duration"=>"Read the duration from one visible video card",
                "uncertain repetition"=>"Held a repeated phrase with an unclear ending",
                "collapsed repeats"=>"Recognized one repeated browser request",
                "copy response"=>"Finished the copy request",
                "link response"=>"Finished checking the link",
                "dictated copy"=>"Copying dictated words",
                var s when s.StartsWith("page ")=>"Reading the active page",
                "response"=>"Reply produced",
                "launch dispatch"=>"Asking Windows to open the target",
                "launch returned"=>"Windows call returned",
                "cancelled"=>"Interrupted",
                "negative instruction held"=>"Held a possible negative instruction",
                "end"=>"Turn ended",
                var s when s.StartsWith("endpoint samples=")=>"Speech segment received",
                var s when s.StartsWith("refined characters=")=>"Transcript ready",
                var s when s.StartsWith("intent ")||s.StartsWith("error ")||s.StartsWith("local decode ")=>s,
                _=>""
            };
            return description==""?"":$"{Math.Max(0,Environment.TickCount64-at)/1000}s ago   {description}";
        }).Where(x=>x!="").TakeLast(16).Reverse().ToArray();
        CloseOptions();
        Thread("Recent activity · newest first",lines.Length==0?"No recent requests in this session.":string.Join("\n",lines));
    }
}
internal static class RequestForm{
    const RegexOptions opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static string Imperative(string text){
        return Regex.Replace(text,@"^(opening|clicking|switching|selecting|pressing|bringing|pulling|trying|tapping|going|taking) ",m=>m.Groups[1].Value.ToLowerInvariant() switch{
            "opening"=>"open ","clicking"=>"click ","switching"=>"switch ","selecting"=>"select ","pressing"=>"press ","bringing"=>"bring ","pulling"=>"pull ","trying"=>"try ","tapping"=>"tap ","going"=>"go ",_=>"take "},opt);
    }
    internal static string Normalize(string text){
        if(text.Length>180 || Intent.IsDiscussion(text))return text;
        // Remove hesitation only in the lead-in. Never edit a target or payload.
        var prefix=Regex.Match(text,@"^(?:(?:um+|uh+|please|(?:could|would|can|will) you|(?<mind>(?:do you )?mind)),? )+",opt);
        if(prefix.Success){
            string action=text[prefix.Length..];
            if(prefix.Groups["mind"].Success)action=Imperative(action);
            action=Regex.Replace(action,@"^(?:bring|pull) ((?:this|that)(?: one)?) up$","open $1",opt);
            if(Regex.IsMatch(action,@"^(?:open|click|tap|select|press|take|have) [a-z ]+$",opt) &&
               Desktop.AtPointer(action))return action;
        }
        if(Regex.IsMatch(text,@"\b(no|not|never|avoid|without|instead|or|and|then|if|why|example|say|type|search|write|copy|send|delete|buy|pay|cancel|stop)\b|[^\p{L}\p{N} '’]",opt))return text;
        string q=Regex.Replace(text,@"^(?:mind|do you mind|can we|could we|would it be possible to|i['’]d (?:like|love) to|i would (?:love|like) to) (?:please )?","",opt);
        if(q!=text)q=Imperative(q);
        q=Regex.Replace(q,@"^(?:see|try) (?=(?:the )?(?:first|second|third|fourth|fifth|last|\d+)(?: tab| link| result)$)","open ",opt);
        q=Regex.Replace(q,@"^(?:bring|pull) (.+) up$|^get (.+) open$",m=>"open "+m.Groups[1].Value+m.Groups[2].Value,opt);
        if(q==text)return text;
        if(Regex.IsMatch(q,@"^(?:open|click|tap|select|press) (?:on )?(?:right )?(?:here|there|this|that|this one|that one|this link|that link|this button|that button)$",opt) ||
           Regex.IsMatch(q,@"^(?:switch to|open|click on|click|select|go to) (?:the )?(?:(?:first|second|third|fourth|fifth|last|\d+) (?:tab|link|result)|tab (?:one|two|three|four|five|\d+))$",opt))return q;
        foreach(string name in Intent.Sites.Keys)
            if(Regex.IsMatch(q,@"^(?:open|pull up|bring up|take me to|go to|visit) "+Regex.Escape(name)+"$",opt))return "open "+name;
        return text;
    }
}
