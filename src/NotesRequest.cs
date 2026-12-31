using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>One Windows notification as it was when somebody asked. It lives as long as the answer and is saved nowhere.</summary>
internal sealed record Note(uint Id,string App,string Title,string Body,DateTimeOffset At,string AppId="");

/// <summary>"What was that notification?", "clear them", "open the last one", "don't disturb me until six". Pure code: it reads words and changes nothing.</summary>
/// <param name="App">The program the person named, or "".</param>
internal sealed record NotesRequest(NotesRequest.Do Kind,string App="",DateTimeOffset? Until=null)
{
    internal enum Do{Last,List,Open,ClearLast,Clear,Quiet}
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Notes="(?:notifications|alerts|toasts|notification messages)",One="(?:notification|alert|toast|notification message)";
    const string Which="(?:(?:the|that|this|my|a) )?(?:(?:very )?(?:last|latest|newest|most recent|new|recent) )?";
    const string Just="(?: (?:just now|right now|just|a (?:moment|second|minute) ago|there|here|about|again|today|in the corner|at the bottom|on the right|on my screen))*";
    const string From="(?: (?:from|by|in|on|of) (?:the |my )?(?<app>[a-z0-9][a-z0-9 .+]{1,30}?))?";
    static readonly Regex Start=new("^(?:(?:hey|ok|okay|so|um|uh|please|now|just|wait|god ?view|orbit|(?:can|could|would|will) you|i want you to|go ahead and|tell me|do you know)(?: |$))+",Loose),
        Lasts=Form($"(?:what|which)(?:s| is| was| did| does| do)? {Which}(?:(?<app>[a-z0-9][a-z0-9.+]{{1,20}}(?: [a-z0-9.+]{{2,20}})??) )?{One}(?: (?:say|said|was|is|about|i got|that (?:came(?: in| up)?|popped up)))*{Just}"+
            $"|(?:what|who) (?:was|is|made) (?:that|the) (?:ping|ding|pop ?up sound|notification sound|little pop ?up){Just}|what(?: was it that)? (?:just )?popped up (?:in|at|on) (?:the|my) (?:corner|bottom|right|side){Just}"+
            $"|(?:who|what) (?:just )?(?:messaged|texted|pinged|notified) me{Just}|(?:read|show|give|say|repeat)(?: me| out| to me| aloud)*(?: again)? (?:the|that|this|my|(?:the|my) (?:last|latest|newest|most recent)) (?:(?<app>[a-z0-9][a-z0-9.+]{{1,20}}) )?{One}{From}(?: (?:out|aloud|again|out loud|to me))*"),
        Lists=Form($"(?:(?:do i have|have i got|did i get|are there|is there|got)(?: any| some)?|any|anything|what|which|how many|what are|whats in|what is in)(?: (?:new|unread|other|more|recent|my|the|all))* (?:(?<app>[a-z0-9][a-z0-9.+]{{1,20}}) )?(?:{Notes}|{One})(?: (?:do i have|have i got|did i (?:get|miss)|are there|came in|waiting))?{From}{Just}"+
            $"|(?:read|give me|go through|summarize|sum up)(?: me| out| to me)*(?: (?:all|new|unread|recent|of|my|the))* {Notes}{From}(?: (?:out|aloud|out loud|to me))*"+
            $"|(?:what(?:s| is)? (?:did i miss|came in)|show me what (?:i missed|came in)|did i miss (?:anything|something)|what have i missed)(?: (?:while i was (?:gone|away|out|afk|playing|sleeping)|today|just now))?|(?:is there |did i get |have i got |got )?anything (?:new )?from (?:the |my )?(?<app>[a-z0-9][a-z0-9 .+]{{1,30}}?)"),
        Opens=Form($"(?:open|show|go to|take me to|click(?: on)?|bring up|jump to) {Which}(?:(?<app>[a-z0-9][a-z0-9.+]{{1,20}}) )?{One}{From}{Just}"),
        ClearsLast=Form($"(?:clear|dismiss|close|hide|remove|get rid of|swipe away|delete) (?:that|this|the last|the latest|the newest) {One}{Just}"),
        Clears=Form($"(?:clear|dismiss|close|remove|get rid of|wipe|delete|empty|clean up|swipe away)(?: (?:all|away|out|of|every|my|the|those|these))* (?:(?<app>[a-z0-9][a-z0-9.+]{{1,20}}) )?{Notes}{From}"),
        Them=Form("(?:clear|dismiss|close|remove|get rid of|wipe|delete|swipe away)(?: (?:all|away))*(?: of)? (?:them|those|these)(?: (?:all|away|now))*"),
        It=Form("(?:clear|dismiss|close|remove|get rid of|wipe|delete|swipe away) (?:that one|this one|the last one|the first one)(?: away)?"),
        OpenIt=Form("(?:open|show me|go to|take me to|bring up) (?:it|that|that one|this one|the (?:last|latest|newest|first) one)"),
        Hush=Form("(?:do ?n[o']? ?t disturb(?: me)?|do not disturb(?: me)?|no(?: more)? "+Notes+"|dont (?:show|give|send)(?: me)?(?: any)? "+Notes+"|dont let (?:anything|anyone|anybody) (?:disturb|bother|interrupt) me|leave me alone|dont bother me|dont interrupt me"+
            "|(?:turn|switch|put)(?: on)? (?:dnd|do not disturb|focus)(?: mode)?(?: on)?|(?:silence|mute|pause|stop|hide|block|snooze|hold)(?: (?:all|my|the|of))* "+Notes+"|(?:turn|switch) off(?: (?:all|my|the))* "+Notes+"|(?:turn|switch)(?: (?:all|my|the))* "+Notes+" off|keep (?:it|things|everything) quiet|dnd)"),
        Never=new(@"\b(?:if|when|unless|why|how (?:do|can|does|to|should)|settings?|sound for|email|code)\b",Loose);
    static Regex Form(string pattern)=>new("^(?:"+pattern+")$",Loose);
    static string Words(string text)=>Regex.Replace(Regex.Replace(text.ToLowerInvariant().Replace("’","'").Replace("'",""),@"[^\p{L}\p{N}.+:]+"," "),@"[.:]+(?= |$)","").Trim();

    /// <summary>The words themselves say that it is about notifications.</summary>
    internal static bool Names(string text)=>Regex.IsMatch(text,@"\b(?:notification|alert|toast)",Loose);
    /// <param name="recent">Notifications were read or shown within the last two minutes, so "them" and "it" mean those.</param>
    /// <param name="due">Reads a time: "until six", "for an hour".</param>
    internal static NotesRequest? Read(string text,bool recent,Func<string,DateTimeOffset?> due)
    {
        if(text.Length>100 || text.IndexOfAny(['"','“','”','\n','\r'])>=0)return null;
        string q=Regex.Replace(Start.Replace(Words(text),""),"(?: (?:please|thanks|thank you|for me))+$","");
        if(q.Length==0)return null;
        // A time belongs only to "don't disturb me".
        var time=Regex.Match(q,"^(?<a>.+?) (?<b>(?:for|until|till|til) .+)$");
        if(time.Success && Hush.IsMatch(time.Groups["a"].Value))
            return due(Regex.Replace(time.Groups["b"].Value,"^(?:till|til) ","until ")) is {} at?new(Do.Quiet,Until:at):null;
        if(Never.IsMatch(q))return null;
        string? app=null;
        bool Is(Regex form){
            if(form.Match(q) is not {Success:true} m)return false;
            app=Regex.Replace(m.Groups["app"].Value.Trim(),"^(?:the|my|that|this|last|new|latest|just|windows|any|other)$|(?: app)$","");return true;
        }
        if(recent){
            if(Them.IsMatch(q))return new(Do.Clear);
            if(It.IsMatch(q))return new(Do.ClearLast);
            if(OpenIt.IsMatch(q))return new(Do.Open);
        }
        // An alert is also a box on a page or in a program.
        if(!recent && Regex.IsMatch(q,@"\b(?:alert|toast)s?\b") && !q.Contains("notification",StringComparison.Ordinal))return null;
        if(Is(ClearsLast))return new(Do.ClearLast,app!);
        if(Is(Clears))return new(Do.Clear,app!);
        // "Show my notifications" opens the panel, as before.
        if(Is(Opens))return new(Do.Open,app!);
        if(Is(Lasts))return new(Do.Last,app!);
        if(Is(Lists))return new(Do.List,app!);
        return null;
    }
}

/// <summary>What is said about notifications. Codes and passwords never get into a sentence.</summary>
internal static class NotesSay
{
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // Words that stand beside a password, also in a few other languages. With one of them nothing is said, whatever else is there.
    static readonly Regex Password=new(@"pass ?(?:word|code|phrase|key)|\b(?:pwd?|pin|pins|otp|totp|tan|cvv|cvc)\b|passwor?t|kennwort|contraseña|mot de passe|senha|пароль|парол|密码|パスワード|비밀번호|\b[2m]fa\b|one.?time|recovery|security (?:code|key)|network key|secret|\btokens?\b|"+
            @"\b(?:wi.?fi|wlan|router|hotspot|log.?in|sign.?in|user ?name|credentials?|access)\b.{0,40}?(?:\bis\b|\bare\b|:|=)",Loose),
        Code=new(@"\p{L}*(?:code|kode|código|codice)s?\b|\bкод|验证码|認証|인증|verif|authenticat|log.?in|sign.?in|\bget in\b|confirm(?:ation)? (?:number|key)|bestätig|anmeld|unlock|activat",Loose),
        // One word that somebody made: letters with digits, or five or more capitals in a row.
        Made=new(@"(?<![\p{L}\p{N}])(?=[\p{L}\p{N}-]*\p{N})(?=[\p{L}\p{N}-]*\p{L})[\p{L}\p{N}-]{4,}|\d(?:[ .-]?\d){2,}|(?<![\p{L}\p{N}])[A-Z][A-Z-]{3,}[A-Z](?![\p{L}\p{N}])"),
        Is=new(@"code\w*(?:\s+is\b|\s*[:=])|\bis (?:your|the|a)\b.{0,30}code",Loose),
        Link=new(@"(?:https?://|www\.)\S+|(?<!\S)[\w-]+(?:\.[\w-]+)+/\S+",Loose),
        // Letters may stand before the digits: "FB482913".
        Digits=new(@"(?<![\p{L}\d])(?:\p{L}{1,4}-?)?\d(?:[ .-]?\d){3,}(?!\d)"),
        Harmless=new(@"^(?:19|20)\d\d$");
    /// <summary>The words of a notification without what must stay unspoken, or null when nothing of it may be said.</summary>
    internal static string? Safe(string title,string body)
    {
        string all=Regex.Replace((title+" "+body).Trim(),@"\s+"," ");
        if(Password.IsMatch(all) || SecretRule.Found(all))return null;
        if(Code.IsMatch(all) && (Is.IsMatch(all) || Made.IsMatch(all) || Link.IsMatch(all) || Regex.IsMatch(title.Trim(),@"\bcode$|\bкод$",Loose)))return null;
        string text=title.Trim()+(body.Trim()==""?"":": "+Regex.Replace(body.Trim(),@"\s+"," "));
        text=Digits.Replace(Link.Replace(text,"(a link)"),m=>Harmless.IsMatch(m.Value)?m.Value:"(number left out)");
        return text.Length>220?text[..text.LastIndexOf(' ',200)]+" …":text;
    }
    /// <summary>These pieces of text on the screen are this notification and no longer one that begins the same way.</summary>
    internal static bool Shows(Note note,IReadOnlyList<string> pieces)
    {
        var all=pieces.Select(p=>Regex.Replace(p.Trim(),@"\s+"," ")).Where(p=>p!="").ToArray();
        string title=Regex.Replace(note.Title.Trim(),@"\s+"," "),body=Regex.Replace(note.Body.Trim(),@"\s+"," ");
        int at=Array.IndexOf(all,title);if(at<0)return false;
        if(body=="")return true;
        // Windows can show one text in several pieces.
        for(int i=at+1;i<all.Length;i++){string joined="";for(int j=i;j<all.Length && joined.Length<body.Length;j++){joined=joined==""?all[j]:joined+" "+all[j];if(joined==body)return true;}}
        return false;
    }
    internal static string Ago(TimeSpan t)=>t.TotalSeconds<50?"just now":t.TotalMinutes<1.5?"a minute ago":t.TotalMinutes<60?$"{t.TotalMinutes:0} minutes ago":t.TotalMinutes<90?"an hour ago":t.TotalHours<24?$"{t.TotalHours:0} hours ago":t.TotalHours<48?"yesterday":$"{t.TotalDays:0} days ago";
    static string Of(Note n)=>Safe(n.Title,n.Body) is {} words?words.TrimEnd('.'):"it has a code or a password in it, so I don’t read it out";
    static string End(string s)=>s[^1] is '?' or '!' or '…'?s:s+".";
    internal static string Last(Note? n,DateTimeOffset now,string app)=>n==null?None(app):$"{n.App}, {Ago(now-n.At)}: {End(Of(n))}";
    internal static string None(string app)=>app==""?"There are no notifications.":$"There is no notification from {app}.";
    internal static string List(IReadOnlyList<Note> notes,DateTimeOffset now,string app)
    {
        if(notes.Count==0)return None(app);
        if(notes.Count==1)return "One notification. "+Last(notes[0],now,app);
        var first=notes.Take(4).Select(n=>$"{n.App}: {End(Of(n))}");
        var rest=notes.Skip(4).GroupBy(n=>n.App).Select(g=>g.Count()==1?g.Key:$"{g.Count()} from {g.Key}").ToArray();
        return $"{notes.Count} notifications.\n"+string.Join("\n",first)+(rest.Length==0?"":"\nAnd "+string.Join(", ",rest)+".");
    }
    static string Key(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]","");
    /// <summary>The notifications of the program that was named. A sender counts too: "anything from Anna".</summary>
    internal static Note[] From(IEnumerable<Note> notes,string app)
    {
        var all=notes.OrderByDescending(n=>n.At).ToArray();string key=Key(app);
        if(key=="")return all;
        var own=all.Where(n=>Key(n.App) is var a && (a==key || key.Length>3 && a.Contains(key) || a.Length>3 && key.Contains(a))).ToArray();
        return own.Length>0?own:all.Where(n=>Regex.IsMatch(n.Title,@"(?<!\p{L})"+Regex.Escape(app)+@"(?!\p{L})",Loose)).ToArray();
    }
}
