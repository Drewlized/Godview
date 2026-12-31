using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

internal static class EntryRequest
{
    // What the browsers' makers list in their own help. Key, and whether Shift belongs to it.
    static readonly (string Name,string Browsers,char Key,bool Shift)[] Browser=[("history","chrome msedge brave firefox",'H',false),("browsing history","chrome msedge brave firefox",'H',false),("downloads","chrome msedge brave firefox",'J',false),
        ("bookmarks","chrome msedge brave firefox",'O',true),("bookmark manager","chrome msedge brave firefox",'O',true),("bookmarks bar","chrome msedge brave firefox",'B',true),("bookmark toolbar","chrome msedge brave firefox",'B',true),
        ("new window","chrome msedge brave firefox",'N',false),("save as","chrome msedge brave firefox",'S',false),("page source","chrome msedge brave firefox",'U',false),("source code","chrome msedge brave firefox",'U',false),
        ("mute tab","msedge firefox",'M',false),("duplicate tab","msedge",'K',true),("read aloud","msedge",'U',true),("add ons","firefox",'A',true),("extensions","firefox",'A',true),("page info","firefox",'I',false)];
    /// <summary>The browser's own shortcut for this, or null. A switch only toggles, so "off" and "hide" are left to who can see its state.</summary>
    internal static KeyRequest? InBrowser(string said,string process)=>
        Browser.Where(b=>b.Browsers.Split(' ').Contains(process) && EntryWords.Same(said,b.Name)).Select(b=>new KeyRequest("Ctrl+"+(b.Shift?"Shift+":"")+b.Key,b.Key,true,b.Shift)).FirstOrDefault();

    /// <summary>The words of a request that can only ask for one command, without on and off. Null for talk, questions, and what names something to write or look for.</summary>
    internal static (string Said,bool? On)? Read(string text)
    {
        if(text.Length>90 || text.IndexOfAny(['"','“','”','\n','@','/','\\',':'])>=0 || Intent.IsDiscussion(text) || Intent.MicCheck(text) || PrivateText.Mentions(text))return null;
        string q=Regex.Replace(Actions.CommandText(text).Trim(' ','.','!',',','?').ToLowerInvariant().Replace('’','\''),@"(?:[,. ]+(?:please|for me|now|right now|real quick|thanks|thank you))+$","");
        if(q.Split(' ').Length>11 || Regex.IsMatch(q,@"\b(?:don't|do not|not|never|without|instead|except|unless|if|when|because|or|then|why|who|where|should|did|was|were|said|says|called|named|saying)\b") ||
            Regex.IsMatch(q,@"^(?:type|write|say|tell|send(?!.* print)|reply|ask|remind|explain|read|call|email|message|text|order|buy|play (?!it|this|that|the)|what|which|is|are|how(?! many words))\b"))return null;
        // Telling something is no order: "that is bold", "I quit", "here is the link". "I need to crop it" is one.
        if(Regex.IsMatch(q,@"^(?:(?:ok|okay|so|and|well|oh|yeah|yes|no|now|also|but) )*(?:i|we|he|she|they|you|it|that|this|these|those|here|there|my \w+|the \w+)(?:'(?:s|m|re|ll|ve|d)\b| (?:is|are|was|were|am|will|would|have|has|had|got|made|need|needs|want|wants|can|could|should|might|must|just|always|never|quit|like|love|hate|looks?|seems?|sounds?)\b)") &&
            !Regex.IsMatch(q,@"^(?:(?:ok|okay|so|and|well|oh|yeah|yes|now) )*(?:i want|i need|i would like|i'd like)(?: you)? to \w+"))return null;
        // "I need to slow down" is about the person. What plays has to be said.
        if(Regex.IsMatch(q,@"\b(?:faster|slower|quicker|slow (?:\w+ )?down|speed (?:\w+ )?up)\b") && !Regex.IsMatch(q,@"\b(?:play|playback|it|this|that|video|movie|film|clip|song|music|track)\b"))return null;
        // GODVIEW's own bar and orb have their own words, and going live is never a guess.
        if(Regex.IsMatch(q,@"\b(?:godview|orb|your|the (?:small |listening )?bar(?! at)|(?:go(?:ing)?|be) live|stream(?:ing|s)?|broadcast\w*)\b"))return null;
        // "Paste it into Word" names another program.
        if(Regex.IsMatch(q,@"\b(?:in|into|to|onto|with|from|using) (?:my )?(?:word|paint|photos|excel|notepad|edge|chrome)\b"))return null;
        var state=Regex.Match(q,@"^(?:(?:turn|switch) (?<w>on|off) (?<n>.+)|(?:turn|switch) (?<n>.+?) (?:back )?(?<w>on|off)|(?<w>enable|disable|hide) (?<n>.+)|(?<w>get rid of|remove) (?<n>(?:the |my )?(?:\w+ ?bar|rulers?|grid(?: ?lines)?|line numbers|side ?panel)))$");
        bool? on=state.Success?state.Groups["w"].Value is "on" or "enable":null;
        string said=state.Success?state.Groups["n"].Value:q;
        var it=EntryWords.Of(said);
        // The entry Comment writes one. "Show the comments" only wants to see them.
        if(Regex.IsMatch(q,@"^(?:show|see|view|open|hide|find|check|go to|take me|bring|get rid|jump|highlight|select|copy|move|change|edit|fix|update)\b") && it.Ideas.Any(EntryWords.Put))return null;
        // A few plain ideas. More than that is a sentence for somebody who thinks.
        return it.Ideas.Length is >0 and <=4 && !(it.Ideas is ["_new" or "_add" or "open" or "close" or "back" or "forward" or "start" or "end"]) && (it.Known || it.Ideas.Length<=3 && said.Split(' ').Length<=5)?(said,on):null;
    }
}

public partial class Popup
{
    /// <summary>
    /// The last try before the AI model: a command in the person's own words that is exactly one entry or button of the program in front.
    /// Null when none or several fit. Then nothing was pressed and the model takes over.
    /// </summary>
    async Task<string?> EntryTurn(string q,nint target,CancellationToken token,int traceId)
    {
        if(target==0 || Navigate.IsChecked!=true || EntryRequest.Read(q) is not (string said,var on))return null;
        if(on==null && EntryWords.Usual(said) is string usual && usual!=q && await EverydayTurn(usual,target,token) is string done){Flow(traceId,"own words: a usual command");return done;}
        // On a web page the words belong to the page as often as to the browser.
        if(Desktop.Browser(target)){
            if(on!=null || EntryRequest.InBrowser(said,Desktop.RunsAs(target)) is not {} key)return null;
            Flow(traceId,"own words: the browser's shortcut");return await KeyTurn(q,key,target,token);
        }
        bool page=Desktop.PageApp(target);
        async Task<string?> Choose(params string[] steps){
            try{return await MenuTurn(q,new MenuRequest(steps,On:on),target,token);}
            // A program that can't be read here is the model's to look at. A stop by the person stays a stop.
            catch(Exception e)when(e is not InputTakeoverException && e is InvalidOperationException or ElementNotAvailableException or COMException or ArgumentException){return null;}
        }
        // The entry's real name is always said, and how to take it back.
        static string Back(string text)=>Regex.Match(text,"^Chose “(?<name>.+?)”") is {Success:true} m && EntryWords.Undoes(m.Groups["name"].Value)?text+" Say “undo” to take it back.":text;
        string own=MenuRequest.Own+said;
        if(!page && await Choose(own) is string chosen){Flow(traceId,"own words: a menu entry");return Back(chosen);}
        if(await PressNamed(q,target,token,traceId,new NamedPress([said],on,"",said)) is string pressed){Flow(traceId,"own words: a button");return pressed;}
        foreach(string menu in page?[]:EntryWords.Menus(said))
            if(await Choose(menu,own) is string inside){Flow(traceId,"own words: in the "+menu+" menu");return Back(inside);}
        return null;
    }
}
