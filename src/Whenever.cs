using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// "Every time I open Spotify, set the volume to 30", "whenever a download finishes, open the folder".
// Pure code: what was asked, and when it happened. Nothing is looked at, kept or done here.
internal enum WheneverKind{Opens,Closes,Download}

/// <summary>App is "" for a download. Acts are the person's own words, one for each thing to do.</summary>
internal sealed record WheneverRule(Guid Id,WheneverKind Kind,string App,string[] Acts){
    internal const string Tell="tell me";
    internal string When=>Kind switch{WheneverKind.Opens=>$"{App} opens",WheneverKind.Closes=>$"{App} closes",_=>"a download is done"};
    internal string Happened=>Kind switch{WheneverKind.Opens=>$"{App} opened",WheneverKind.Closes=>$"{App} closed",_=>"The download is done"};
    internal string Does=>string.Join(" and ",Acts.Select(a=>a==Tell?"tell you":a));
    internal string Title=>$"every time {When}, {Does}";
    internal bool Same(WheneverRule other)=>Kind==other.Kind && App.Equals(other.App,StringComparison.OrdinalIgnoreCase);
}
/// <summary>The sentence in two halves. Kind is null when what should set it off isn't something GODVIEW can notice.</summary>
internal sealed record WheneverAsk(WheneverKind? Kind,string App,string Act){
    internal const string OnlyThese="I can notice an app that opens or closes, and a download that finishes. I can’t notice that, so I set nothing up.";
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Lead=@"^(?:(?:hey|ok|okay|please|just|now|so|also|and|um+|uh+|from now on|(?:can|could|would|will) you|i (?:want|need|would like|'d like) you to)[, ]+)*";
    const string Every=@"(?:every ?time(?: that)?|each time(?: that)?|any ?time(?: that)?|whenever|always when)";
    const string AppName=@"(?<app>[\p{L}\p{N}][\p{L}\p{N} .+&'-]{0,40}?)(?: (?:app|program))?";
    static readonly Regex
        first=new(Lead+Every+" (?<rest>.+)$",Options),
        // "From now on, when I open Spotify, …" and "when I open Spotify, always …" say the same.
        later=new(@"^(?:(?:please|ok|okay)[, ]+)*(?:from now on,? (?:when|if)|(?:when|if)(?= .+?,? always )) (?<rest>.+)$",Options),
        last=new(Lead+"(?:always )?(?<act>.+?),? "+Every+" (?<event>.+)$",Options),
        cut=new(@"(?:, *(?:then |please |always |just |automatically )*| then | always | )(?=(?<act>(?:automatically |i (?:want|need) you to )?"+Verb+@"\b.*)$)",Options),
        opens=new("^(?:i|we) (?:open(?: up)?|start(?: up)?|launch|run|fire up|boot up) (?:the |my )?"+AppName+"$|^(?:the |my )?"+AppName+" (?:opens(?: up)?|starts(?: up)?|launches|(?:is|gets) (?:opened|started|launched)|comes? up)$",Options),
        closes=new("^(?:i|we) (?:close|quit|exit|leave|shut(?: down)?) (?:the |my )?"+AppName+"$|^(?:the |my )?"+AppName+" (?:closes|quits|exits|(?:is|gets) closed)$",Options);
    // Where an order can begin.
    // Orders that are never done every time. They still have to be known here, or the rest of the sentence would be done at once.
    // Something has to follow them: "Photo Scan" and "Take Two" are names.
    const string More=@"(?:attach|take|read|remember|circle|draw|record|scroll|join|remind|give|check|fill|find|look|print|drag|zoom|go|log|sign|say|use|change|refresh|capture|film|screenshot)(?= \S)";
    const string Verb="(?:"+More+"|tell|let me know|notify|alert|show|open|launch|start|go to|bring|pull|play|pause|resume|stop|skip|mute|unmute|turn|set|make|raise|lower|increase|decrease|put|switch|minimi[sz]e|maximi[sz]e|hide|close|quit|send|reply|answer|type|write|click|press|delete|remove|move|copy|rename|run|install|buy|pay|order|post|upload|download|share|save|lock|restart|shut|dim|brighten|enable|disable|search|call|email|message|text)";
    /// <summary>An order, also when it can't be done by itself. "Dance around" is none.</summary>
    internal static bool Orders(string act)=>Regex.IsMatch(act,"^"+Verb+@"\b",Options);
    // An app is a name, and these are other things.
    static readonly Regex noApp=new(@"^(?:it|that|this|them|one|something|anything|everything|an? .*|new .*|any .*|some .*|(?:a |the )?(?:file|folder|door|window|tab|page|link|site|website|computer|pc|laptop|machine|windows|image|picture|photo|video|email|mail|message|chat|document|fridge|game|app|program)s?)$",Options);

    static string Clean(string text)=>Regex.Replace(text.Trim().Replace('’','\''),@"\s+"," ").TrimEnd(' ','.','!','?',',');
    internal static WheneverAsk? Read(string text){
        string q=Clean(text);
        if(q.Length is <12 or >240 || q.Contains('\n'))return null;
        q=Regex.Replace(q,@"(?:,? (?:please|thanks|thank you|for me|from now on|automatically))+$","",Options);
        foreach(var form in new[]{first,later})if(form.Match(q) is {Success:true} m){
            string rest=m.Groups["rest"].Value;
            var cuts=cut.Matches(rest);
            // The first place where the front half is something to notice. "Every time I start Paint, open Spotify" has two verbs.
            foreach(Match c in cuts)if(Event(rest[..c.Index]) is {} e)return new(e.Kind,e.App,Order(c.Groups["act"].Value));
            var comma=cuts.FirstOrDefault(c=>rest[c.Index]==',');
            return comma==null || form==later?null:new(null,"",Order(comma.Groups["act"].Value));
        }
        if(last.Match(q) is {Success:true} l && Regex.IsMatch(l.Groups["act"].Value,"^"+Verb+@"\b(?!.*\b(?:called|named|titled|says?|word|words|for|to|about|with)$)",Options))
            return Event(l.Groups["event"].Value) is {} e?new(e.Kind,e.App,Order(l.Groups["act"].Value)):
                // "Play Every Time You Go Away" is a song.
                Regex.IsMatch(l.Groups["event"].Value,"^(?:i|we|my|the|an?|someone|somebody|there|it) ",Options) && l.Groups["act"].Value.Contains(' ')?new(null,"",Order(l.Groups["act"].Value)):null;
        return null;
    }
    static string Order(string act)=>Regex.Replace(Clean(act),@"^(?:automatically |i (?:want|need) you to )","",Options);
    static (WheneverKind Kind,string App)? Event(string happens){
        happens=Clean(happens);
        if(WatchAsk.Event(happens) is {Kind:WatchKind.Download,What:""} || Regex.IsMatch(happens,"^(?:i (?:finish|complete) (?:a |any )?download(?:ing)?(?: something| a file)?|i download (?:something|a file|anything)|(?:a|any|some) (?:new )?(?:file|download|thing) (?:is |has |gets |finishes |finished )?(?:done |been )?(?:download(?:ed|ing)?|finishes|finished|done|completes?|completed))$",Options))
            return (WheneverKind.Download,"");
        foreach(var (kind,form) in new[]{(WheneverKind.Opens,opens),(WheneverKind.Closes,closes)})
            if(form.Match(happens) is {Success:true} m && m.Groups["app"].Value.Trim() is var app && app.Length>1 && !noApp.IsMatch(app) && !Regex.IsMatch(app,@"\b(?:and|or|then|when|if)\b|. (?:it|that|is|the|i|we|you|he|she|they|people|everyone|everybody|someone)\b",Options))return (kind,app);
        return null;
    }
    /// <summary>The act as one thing, or cut at each "and" that begins another one. "Open Discord and Slack" gives the verb to both.</summary>
    internal static string[] Parts(string act){
        var parts=new List<string>();
        foreach(string raw in Regex.Split(act,@",? and (?:then )?|, (?:then )?|,? then ",Options)){
            string p=Clean(raw);if(p.Length==0)continue;
            if(parts.Count>0 && !Regex.IsMatch(p,"^"+Verb+@"\b",Options) && Regex.Match(parts[^1],"^(?:open|launch|start)(?= )",Options) is {Success:true} v)p=v.Value+" "+p;
            parts.Add(p);
        }
        return parts.ToArray();
    }
    internal static bool IsTell(string act)=>Regex.IsMatch(act,"^(?:tell me|let me know|notify me|alert me|show me|tell me (?:about it|so))$",Options);
}

/// <summary>"Stop doing that every time I open Spotify", "what do you do every time?".</summary>
internal sealed record WheneverCommand(string Action,string Name=""){
    const RegexOptions Options=RegexOptions.CultureInvariant;
    internal static WheneverCommand? Read(string text){
        string q=Regex.Replace(Regex.Replace(text.ToLowerInvariant().Replace("’","'"),@"[^\p{L}\p{N}'+]+"," ").Trim(),"^(?:(?:please|ok|okay|now|hey|can you|could you|you can) )+| (?:please|for me)$","");
        if(q.Length>90)return null;
        const string every="(?:every ?time|each time|any ?time|whenever|automatically|automatic|by yourself|on your own)";
        if(Regex.IsMatch(q,$"^(?:what (?:do|will|are) you (?:do|doing) {every}|(?:show|list|tell)(?: me)? (?:(?:the|my|your|all|every) )*(?:every ?time|whenever|automatic) (?:rules?|things|ones)|what (?:every ?time|whenever|automatic) rules? do (?:i|you) have|what happens {every})$",Options))return new("list");
        if(Regex.IsMatch(q,$"^(?:stop|end|cancel|delete|forget|remove|turn off) (?:(?:all|the|my|your|every|of) )*(?:(?:every ?time|whenever|automatic) (?:rules?|things|ones)|doing (?:things|anything|everything|all of that) {every})$",Options))return new("stop");
        if(Regex.IsMatch(q,$"^(?:(?:stop|quit) doing (?:that|this|it)|(?:don't|do not) do (?:that|this|it)(?: any ?more)?)(?: {every})?$",Options))return new("last",Regex.IsMatch(q,every+"$")?"sure":"");
        var m=Regex.Match(q,$"^(?:(?:stop|quit) doing (?:that|this|it|anything|things)|(?:don't|do not) do (?:that|this|it|anything)(?: any ?more)?) (?:{every}|when) (?:i )?(?:open|start|launch|close|quit|exit)? ?(?:the |my )?(?<name>.+?)(?: (?:opens|starts|closes|finishes|is done|is finished))?$",Options);
        if(!m.Success)m=Regex.Match(q,"^(?:stop|end|cancel|delete|forget|remove) (?:the |my )?(?:every ?time |whenever |automatic )?(?<name>.+?) rule$",Options);
        return m.Success?new("stop",m.Groups["name"].Value):null;
    }
    internal bool Means(WheneverRule rule)=>Name=="" || (rule.Kind==WheneverKind.Download?Regex.IsMatch(Name,@"\bdownloads?\b"):
        AppNames.SameProgram(Name,rule.App) || rule.App.Contains(Name,StringComparison.OrdinalIgnoreCase));
}

/// <summary>Whether an app came or went. The first look only learns how things are. An app that flickers while it starts didn't close.</summary>
internal sealed class WheneverApp{
    internal const int Looks=3;
    bool? there;
    int gone;
    internal WheneverKind? Look(bool now){
        if(now){gone=0;var was=there;there=true;return was==false?WheneverKind.Opens:null;}
        if(there!=true){there=false;return null;}
        if(++gone<Looks)return null;
        there=false;return WheneverKind.Closes;
    }
}

/// <summary>Kept only while timers and reminders are kept too, and encrypted the same way.</summary>
internal sealed class WheneverStore(string path,Func<byte[],byte[]> protect,Func<byte[],byte[]> unprotect){
    sealed record Saved(int Version,WheneverRule[] Rules);
    /// <summary>A rule with a password or a code in it counts until Godview closes and is never written down.</summary>
    internal static bool Kept(WheneverRule rule)=>rule.Acts.All(SecretRule.MayKeep);
    internal void Save(IReadOnlyCollection<WheneverRule> all,bool keep){
        var rules=all.Where(Kept).ToArray();
        if(!keep || rules.Length==0){File.Delete(path);return;}
        string temp=path+".tmp";
        try{File.WriteAllBytes(temp,protect(JsonSerializer.SerializeToUtf8Bytes(new Saved(1,rules))));File.Move(temp,path,true);}
        finally{File.Delete(temp);}
    }
    internal WheneverRule[] Load(){
        if(!File.Exists(path))return [];
        if(new FileInfo(path).Length>256*1024)throw new InvalidDataException("The list is too large.");
        var saved=JsonSerializer.Deserialize<Saved>(unprotect(File.ReadAllBytes(path)));
        if(saved?.Version!=1 || saved.Rules==null || saved.Rules.Length>Popup.WheneverMost || saved.Rules.Any(r=>r==null || !Enum.IsDefined(r.Kind) || r.App==null || r.App.Length>60 ||
            r.Acts is not {Length:>0 and <=Popup.WheneverActs} || r.Acts.Any(a=>a is not {Length:>0 and <=240})))throw new InvalidDataException("The list is not readable.");
        return saved.Rules.Where(Kept).ToArray();
    }
}
