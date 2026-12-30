using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Picks the one window the person means. Titles are only compared with the
// person's words. When more than one fits, the person chooses, never a model.
internal static class WindowChoice
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    internal enum Match{None,One,Several,NotThis}
    internal readonly record struct Result(Match Match,WindowCard[] Cards){
        internal WindowCard? Card=>Match==Match.One?Cards[0]:null;
    }
    // Raised where a title fits several windows. The message lists them.
    internal sealed class NeededException(WindowCard[] cards):InvalidOperationException(Question(cards)){
        internal WindowCard[] Cards{get;}=cards;
    }
    static readonly HashSet<string> filler=new(StringComparer.OrdinalIgnoreCase){"the","my","a","an","that","this","your","in","on","of","from","at",
        "window","windows","app","application","program","open","tab","one","called","named","titled","microsoft","google","behind","it","s","is","please"};
    static readonly HashSet<string> apps=new(StringComparer.OrdinalIgnoreCase){"outlook","word","excel","powerpoint","onenote","chrome","edge","firefox",
        "brave","vivaldi","opera","notepad","acrobat","teams","slack","discord","thunderbird","libreoffice","whatsapp","telegram","signal"};
    static string Kind(string word)=>word.ToLowerInvariant() switch{
        "email" or "emails" or "mail" or "inbox"=>"email","message" or "messages"=>"message","calendar"=>"calendar",
        "document" or "doc" or "docs"=>"document","spreadsheet" or "sheet" or "sheets"=>"sheet",
        "pdf"=>"pdf","browser" or "webpage" or "website" or "site" or "page"=>"browser",_=>""};
    static bool Is(WindowCard card,string kind)=>kind switch{
        // Outlook also shows a calendar and contacts. Those are no email.
        "email"=>!Part(card,"calendar|people|contacts|tasks|to do|notes",true) &&
            (card.App is "Outlook" or "Thunderbird" or "Mail" || card.Browser && (Part(card,@"inbox(?: ?\(\d+\))?",true) || Part(card,@"gmail|outlook|webmail|mail|(?:proton|yahoo|zoho|icloud) mail"))),
        "message"=>Is(card,"email") || chats.Contains(card.App) || card.Browser && Part(card,@"(?:\(\d+\) ?)?(?:whatsapp(?: web)?|telegram(?: web)?|slack|discord|messenger|microsoft teams)"),
        "calendar"=>card.App=="Calendar" || Part(card,"(?:google |outlook )?calendar",true) || Part(card,"(?:google |outlook )?calendar"),
        "document"=>card.App is "Word" or "Acrobat" or "Sumatra PDF" || Part(card,"google docs") || File(card,"docx?|odt|rtf|pdf|txt"),
        "sheet"=>card.App=="Excel" || Part(card,"google sheets") || File(card,"xlsx?|ods|csv"),
        "pdf"=>card.App is "Acrobat" or "Sumatra PDF" || File(card,"pdf"),
        "browser"=>card.Browser,_=>false};
    static readonly HashSet<string> chats=new(StringComparer.OrdinalIgnoreCase){"Teams","Slack","Discord","WhatsApp","Telegram","Signal"};
    // A title is "page - site - browser". A site or a file name fills a whole part
    // of it. "How to clear your inbox fast" only talks about one.
    static string[] Parts(WindowCard card)=>Regex.Split(card.Title,@" [-–—|·] ").Select(p=>Regex.Replace(p," and \\d+ more pages?$","",Options).Trim()).ToArray();
    static bool Part(WindowCard card,string pattern,bool first=false){
        var parts=Parts(card);
        if(first)parts=parts[..1];
        else if(card.Browser && parts.Length>1)parts=parts[1..^1];
        return parts.Any(p=>Regex.IsMatch(p,"^(?:"+pattern+")$",Options));
    }
    static bool File(WindowCard card,string kinds)=>Parts(card).Any(p=>Regex.IsMatch(p,@"\S\.(?:"+kinds+@")\*?(?: [(\[][^)\]]*[)\]])?$",Options));
    internal static bool IsMail(WindowCard card)=>Is(card,"email");
    static string[] Words(string text)=>Regex.Matches(text.Normalize(),@"[\p{L}\p{M}\p{N}]+").Select(m=>m.Value).ToArray();
    static string[] Meaningful(string hint)=>Words(hint).Where(w=>!filler.Contains(w)).ToArray();
    // An app, a kind of window, or the word "window". Without one of these,
    // "in Spain" would be looked up as a title.
    internal static bool Names(string hint)=>Words(hint).Any(w=>apps.Contains(w) || Kind(w)!="" || w.Equals("window",StringComparison.OrdinalIgnoreCase)) || Papers(hint);
    // "The invoice" may be any window, so nothing is claimed when none fits.
    internal static bool Papers(string hint)=>Regex.IsMatch(hint.Trim(),@"^(?:the|my|this|that) (?:[\p{L}\p{N}]+ ){0,2}(?:invoice|receipt|bill|contract|itinerary|bank statement)$",Options);
    internal static bool PointsAtFront(string hint)=>Regex.IsMatch(hint.Trim(),@"^(?:this|the (?:current|active|front))\b",Options);

    internal static Result Find(string hint,IReadOnlyList<WindowCard> cards,int? display=null,nint front=0){
        var words=Meaningful(hint);
        if(PointsAtFront(hint)){
            var active=cards.FirstOrDefault(c=>c.Handle==front && front!=0);
            words=words.Where(w=>w.ToLowerInvariant() is not ("current" or "active" or "front")).ToArray();
            return active!=null && words.All(w=>Fits(active,w))?new(Match.One,[active]):new(Match.NotThis,[]);
        }
        var pool=display is int n?cards.Where(c=>c.Display==n && !c.Minimized).ToArray():cards.ToArray();
        if(words.Length==0)return display==null?new(Match.None,[]):Settle(pool);
        var exact=pool.Where(c=>c.Title.Equals(hint.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
        if(exact.Length>0)return Settle(exact);
        var fits=pool.Where(c=>words.All(w=>Fits(c,w))).ToArray();
        // "Outlook" means the app first. A web page that mentions it comes second.
        foreach(var app in words.Where(apps.Contains)){
            var real=fits.Where(c=>Words(c.App).Contains(app,StringComparer.OrdinalIgnoreCase)).ToArray();
            if(real.Length>0)fits=real;
        }
        // One ordinary word somewhere in the title of a web page is a weak sign.
        return fits.Length==1 && Weak(fits[0],words)?new(Match.Several,fits):Settle(fits);
    }
    static bool Weak(WindowCard card,string[] words){
        var named=words.Where(w=>!apps.Contains(w) && Kind(w)=="").ToArray();
        return card.Browser && named.Length==1 && !Parts(card)[..^1].Any(p=>Words(p) is {Length:<=3} few && few.Contains(named[0],StringComparer.OrdinalIgnoreCase));
    }
    // "Invoice2041.pdf" is found by "invoice".
    static bool Fits(WindowCard card,string word)=>Words(card.App).Contains(word,StringComparer.OrdinalIgnoreCase) || Is(card,Kind(word)) ||
        !(Kind(word) is "email" or "calendar" or "pdf" && (card.Browser || card.App=="Outlook")) &&
        Words(card.Title).Any(t=>t.Equals(word,StringComparison.OrdinalIgnoreCase) || Regex.Replace(t,@"\d+$","").Equals(word,StringComparison.OrdinalIgnoreCase));
    // The person may mean the window in front although its title doesn't show it.
    internal static bool FrontMayFit(string hint,WindowCard? front){
        if(front is not {Browser:true})return false;
        var words=Meaningful(hint);
        return words.All(w=>Kind(w)!="" || Fits(front,w)) && !words.Any(w=>Kind(w) is "email" or "message" or "calendar");
    }
    static Result Settle(WindowCard[] cards)=>cards.Length switch{0=>new(Match.None,[]),1=>new(Match.One,cards),_=>new(Match.Several,cards)};

    internal const int Most=6;
    internal static string Question(IReadOnlyList<WindowCard> cards)=>
        cards.Count==1?"Do you mean this one?\n1. "+cards[0].Label:
        (cards.Count>Most?$"{cards.Count} windows fit. Here are the first {Most}. Which one?":"Which window do you mean?")+
        string.Concat(cards.Take(Most).Select((c,i)=>$"\n{i+1}. {c.Label}"));

    static readonly string[] numbers=["one","two","three","four","five","six"],ordinals=["first","second","third","fourth","fifth","sixth"];
    internal const int Everything=-2;
    // "Two", "number 2", "the second one". A short "to" or "too" is a misheard two.
    internal static bool Number(string q,int count,out int? place){
        place=null;
        if(q is "to" or "too"){place=count>1?1:null;return true;}
        if(q is "won"){place=0;return true;}
        var m=Regex.Match(q,@"^(?:(?:use|read|pick|choose|select|go with|i mean|i meant|it s|switch to) )?(?:the )?(?:(?:number|option|window) )?(?<n>[1-9]|one|two|three|four|five|six|first|second|third|fourth|fifth|sixth|last|top|bottom)(?: (?:one|window))?(?: please)?$");
        if(!m.Success)return false;
        string n=m.Groups["n"].Value;
        int i=n is "last" or "bottom"?count-1:n=="top"?0:int.TryParse(n,out int digit)?digit-1:Math.Max(Array.IndexOf(numbers,n),Array.IndexOf(ordinals,n));
        place=i>=0 && i<count?i:null;
        return true;
    }
    // Null means the words are a new request, not an answer. -1 means none of them,
    // and Everything means more than one.
    internal static int? Answer(string text,IReadOnlyList<WindowCard> cards,int? display=null){
        string q=string.Join(" ",Words(text)).ToLowerInvariant();
        int count=Math.Min(cards.Count,Most);
        if(Regex.IsMatch(q,@"^(?:none|neither|no|none of (?:them|those|these))$"))return -1;
        if(Regex.IsMatch(q,@"^(?:cancel|never mind|nevermind|forget it|skip it)$"))return -1;
        if(Regex.IsMatch(q,@"^(?:both|all|all of them|both of them|either|any|any of them)$"))return count==1?0:Everything;
        if(count==1 && Regex.IsMatch(q,@"^(?:yes|yeah|yep|yes please|that one|this one|correct|right)$"))return 0;
        if(Number(q,count,out int? place))return place;
        var side=Regex.Match(q,@"^(?:(?:i mean|i meant|it s|use|read) )?the (?<side>left|right|middle) (?:one|window)$").Groups["side"].Value;
        if(side!="")return cards.Take(count).Select((c,i)=>(c,i)).Where(x=>Words(x.c.Place).Contains(side,StringComparer.OrdinalIgnoreCase)).ToArray() is [var only]?only.i:null;
        // "The Chrome one" or "the one on display 2". Anything else is a new request.
        if(q.Split(' ').Length>10 || !Regex.IsMatch(q,@"^(?:(?:i mean|i meant|it s|use|read) )?(?:the|my)\b.*(?:\b(?:one|window)\b|\b(?:e ?mail|message|page|document|sheet|pdf|file)$)"))return null;
        q=Regex.Replace(q,@"^(?:i mean|i meant|it s|use|read) ","");
        if(display!=null)q=Regex.Replace(q,@"\bon (?:the |my )?(?:\w+ (?:display|screen|monitor)|(?:display|screen|monitor) \w+)$","").Trim();
        var shown=cards.Take(count).ToArray();
        return Find(q,shown,display).Cards is [var card]?Array.IndexOf(shown,card):null;
    }
}
