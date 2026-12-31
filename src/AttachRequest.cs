using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// "Attach the PDF I downloaded yesterday to this email." File: the description. Null when the last found file is meant ("attach it").
/// Field: words that name the place in a form, such as "resume" in "to the resume field".
/// </summary>
internal sealed record AttachRequest(FileRequest? File,string Field,bool Send)
{
    const string Lead=@"^(?:(?:hey|ok|okay|so|um+|uh+|please|just|now|can you|could you|would you|will you|can we|help me|i want to|i want you to|i need to|i need you to|i would like to|id like to|lets|orbit|godview) )*";
    // What a file can be attached to. A folder, an album or a cloud drive is another job.
    const string Things=@"(?:new |open |current )?(?:e ?mail|mail|message|reply|draft|chat|conversation|post|comment|form|page|site|website|web ?page|application|assignment|submission|ticket|window|event|invite|request)";
    static readonly Regex place=new(@" (?:(?:in|on|to|into|onto|with) (?:this|that|the|my) "+Things+@"(?: (?:here|now|please))?|(?:to|on|in|into) (?:it|this)(?: here)?|(?:right |over |in |up )?here|(?:in|to|on|for|into|under|as) (?:the |my )?(?<field>[a-z][a-z ]{1,40}?) (?:field|box|section|part|upload|slot|question))$",RegexOptions.CultureInvariant);
    static readonly Regex extra=new(@" (?:please|for me|thanks|thank you|now|right now)$",RegexOptions.CultureInvariant);
    static readonly Regex sends=new(@" and (?:then )?(?:send|submit|post) (?:it|that|them|the (?:e ?mail|message|form))?(?: off)?$| and (?:then )?(?:send|submit)$",RegexOptions.CultureInvariant);

    /// <summary>"…, but don't send it": nothing is ever sent here, so these words change nothing.</summary>
    internal static string Unsent(string words)=>Regex.Replace(words,@"(?<=\w)(?: (?:but|and|just))* (?:dont|don t|do not) (?:actually )?(?:send|submit|post) (?:it|that|them|anything|the (?:e ?mail|message|reply|form))(?: off)?(?: yet| now)?$","",RegexOptions.CultureInvariant);
    internal static AttachRequest? Read(string text,DateTime now,bool fileWindow=false)
    {
        if(text.Length>240 || Regex.IsMatch(text,"^\\s*[\"“]"))return null;
        string q=WindowsSettings.Words(text);
        for(string was="";was!=q;){was=q;q=extra.Replace(q,"");}
        q=Unsent(q);
        bool send=sends.IsMatch(q);
        if(send)q=sends.Replace(q,"");
        var lead=Regex.Match(q,Lead+@"(?<verb>attach|upload|add|insert|include|put|choose|select|pick|use) (?<what>.+)$");
        if(!lead.Success)return null;
        string verb=lead.Groups["verb"].Value,what=" "+lead.Groups["what"].Value,field="";
        var at=place.Match(what);
        if(at.Success){field=at.Groups["field"].Value;what=what[..at.Index];}
        // "Add the photo" can mean an album, a slide or a document. Only a clear place makes it a file for this window.
        bool clear=verb is "attach" or "upload" || at.Success && verb is ("add" or "include" or "put" or "insert");
        // With the window for choosing a file open, choosing one can only mean that window.
        if(!clear && !(fileWindow && verb is ("choose" or "select" or "pick" or "use" or "add")))return null;
        what=what.Trim();
        if(what is "it" or "that" or "this" or "that one" or "this one" or "that file" or "this file" or "the file")return new(null,field,send);
        // Whatever still names a place, another job or a condition is not understood, so nothing is guessed.
        if(Regex.IsMatch(" "+what+" ",@" (?:to|into|onto|and|then|or|every|each|all|both|these|those|two|three|four|five|six|seven|eight|nine|ten|link|links|folder|signature|people|person) "))return null;
        // "My resume", "my CV": the paper itself is the name.
        if(FileRequest.Read("find "+what,false,now) is {} file)return new(file with{Open=false},field,send);
        return null;
    }
    /// <summary>"Attach it" and "upload that one", as an answer about a file that was found.</summary>
    internal static bool Yes(string cmd)=>Regex.IsMatch(WindowsSettings.Words(cmd),"^(?:(?:yes|yeah|yep|sure|ok|okay|please|right) )*(?:attach|upload|add|use|choose) (?:it|that|that one|this one|the file|that file)(?: (?:here|now|please|there))*$");
    /// <summary>"Yes, and send it" says yes to attaching. True: only "send it", which would go out without the file. Null: something else.</summary>
    internal static bool? SendsToo(string cmd)
    {
        string q=WindowsSettings.Words(cmd);
        for(string was="";was!=q;){was=q;q=extra.Replace(q,"");}
        if(Regex.IsMatch(q,"^(?:(?:and|then|just|please|now) )*(?:send|submit|post)(?: (?:it|that|the (?:e ?mail|message|reply|form)))?(?: off)?$",RegexOptions.CultureInvariant))return true;
        string first=sends.IsMatch(q)?sends.Replace(q,""):Regex.Replace(q,"^((?:(?:yes|yeah|yep|sure|ok|okay|please) )*(?:yes|yeah|yep|sure)) (?:send|submit|post) (?:it|that)(?: off)?$","$1",RegexOptions.CultureInvariant);
        return first!=q && (Yes(first) || WindowsControl.YesNo(first)==true || WindowsControl.Heard(first))?false:null;
    }
}

/// <summary>Which button of a window opens the choice of a file. Names only, so it knows no app and no website.</summary>
internal static class AttachButton
{
    internal readonly record struct Seen(string Kind,string Label);
    const string Noun=@"(?:files?|documents?|photos?|pictures?|images?|videos?|media|attachments?|resume|cv|cover letter|pdf|screenshots?|receipts?|invoices?|logo|id|artwork|proof|transcript|portfolio)";
    static readonly Regex never=new(@"\b(?:remove|delete|cancel|clear|discard|drive|dropbox|onedrive|cloud|link|url|camera|signature|folder|send|submit|save|publish|post|pay|buy|download|failed|retry|help|learn|about|how)\b",RegexOptions.CultureInvariant);
    static readonly Regex empty=new(@"\bno (?:file|files|file s) (?:chosen|selected)\b",RegexOptions.CultureInvariant);
    static readonly Regex sure=new(@"^(?:attach|(?:attach|upload|choose|select|browse|pick|add|insert)(?: (?:a|an|your|the|new|or|and|more|for|from|my))*(?: "+Noun+@"(?: (?:and|or))?)+(?: from (?:this |your |the |my )?(?:computer|device|pc))?|upload from (?:this |your |the |my )?(?:computer|device|pc)|browse(?: (?:this|your|my) (?:computer|device|pc))?)(?: (?:button|required|optional|ctrl.*|alt.*|shift.*))?$",RegexOptions.CultureInvariant);
    // These only open a short menu, where the real one is.
    static readonly Regex opens=new(@"^(?:add (?:attachments?|files?|photos?|content|media|images?).*|more (?:attachment )?options|open upload menu|add to (?:message|chat|prompt|your post)|attachments?|upload|add|insert|add content|plus|composer plus button)$",RegexOptions.CultureInvariant);
    // The entries of such a menu.
    static readonly Regex picture=new(@"^(?:photos?|pictures?|images?|media)(?: (?:and|or))?(?: (?:videos?|library|files?))*$",RegexOptions.CultureInvariant);
    static readonly Regex paper=new(@"^(?:documents?|files?|(?:from )?(?:this |my |your )?(?:computer|device|pc)|this pc)$",RegexOptions.CultureInvariant);

    // Too short to know what they do. "Upload" can send a file that was chosen earlier, and "Add" can add anything.
    static readonly Regex bare=new(@"^(?:upload|add|insert|plus)$",RegexOptions.CultureInvariant);
    /// <summary>True when the person is asked before this press, by the button's own name. One that says it opens a menu does nothing yet.</summary>
    internal static bool NeedsAsking(string label,bool opensMenu)=>!opensMenu && bare.IsMatch(Plain(label));

    static string Plain(string label)=>FileRequest.Fold(label);
    /// <summary>3 opens the choice of a file, 1 may open a menu for it, 0 is something else.</summary>
    internal static int Rank(Seen b,bool menu,string kindOfFile)
    {
        if(b.Kind is not ("Button" or "SplitButton" or "MenuItem" or "ListItem" or "Hyperlink" or "Custom"))return 0;
        string s=Plain(b.Label);
        if(s.Length is 0 or >90)return 0;
        if(empty.IsMatch(s))return 3;
        if(s=="upload a file or send invites")return menu?0:1; // Discord's button with the plus.
        if(never.IsMatch(s))return 0;
        bool image=kindOfFile is "picture" or "video";
        if(menu){
            if(picture.IsMatch(s))return image?4:0;
            if(paper.IsMatch(s))return image?2:4;
        }
        if(sure.IsMatch(s))return b.Kind=="ListItem"?menu?3:0:Fits(s,kindOfFile)?3:2;
        return !menu && b.Kind is "Button" or "SplitButton" && opens.IsMatch(s)?1:0;
    }
    // "Insert photo" next to "Attach files" is not the one for a PDF.
    static bool Fits(string s,string kind)=>kind is "picture" or "video"?!Regex.IsMatch(s,@"\b(?:documents?|resume|cv|pdf|cover letter|transcript)\b") || Regex.IsMatch(s,@"\b(?:files?|photos?|pictures?|images?|videos?)\b"):
        !Regex.IsMatch(s,@"\b(?:photos?|pictures?|images?|videos?|media|logo|artwork)\b") || Regex.IsMatch(s,@"\b(?:files?|documents?)\b");

    /// <summary>The button to use, or the ones that fit equally well. The person's own words about the place or the file decide between fields.</summary>
    internal static (int Pick,int[] Same) Choose(IReadOnlyList<Seen> all,bool menu,string kindOfFile,string field,string[] terms)
    {
        var ranked=all.Select((b,i)=>(At:i,Rank:Rank(b,menu,kindOfFile),Label:Plain(b.Label))).Where(b=>b.Rank>0).ToArray();
        if(field!=""){
            string[] words=field.Split(' ').Where(w=>w.Length>2).ToArray();
            ranked=ranked.Where(b=>words.All(w=>FileRequest.Has(b.Label,w))).ToArray();
        }
        if(ranked.Length==0)return (-1,[]);
        int top=ranked.Max(b=>b.Rank);
        var best=ranked.Where(b=>b.Rank==top).ToArray();
        // "Resume: no file chosen" and "Cover letter: no file chosen", and the file is "my resume".
        if(best.Length>1 && terms.Length>0){
            int most=best.Max(b=>terms.Count(t=>FileRequest.Has(b.Label,t)));
            if(most>0)best=best.Where(b=>terms.Count(t=>FileRequest.Has(b.Label,t))==most).ToArray();
        }
        return best.Length==1?(best[0].At,[]):(-1,best.Select(b=>b.At).ToArray());
    }
}

internal static class AttachWords
{
    // The name as other programs show it. Long names are often cut in the middle or lose their ending.
    internal static bool Shows(string text,string file)
    {
        string t=text.Replace("\u200b","").Trim();
        if(t.Contains(file,StringComparison.OrdinalIgnoreCase))return true;
        int dot=file.LastIndexOf('.');string stem=dot>0?file[..dot]:file;
        if(stem.Length>=4 && t.Equals(stem,StringComparison.OrdinalIgnoreCase))return true;
        var cut=Regex.Match(t,@"^(?<a>.{4,}?)\s?(?:…|\.\.\.)\s?(?<b>.*)$");
        return cut.Success && file.StartsWith(cut.Groups["a"].Value,StringComparison.OrdinalIgnoreCase) && (cut.Groups["b"].Length==0 || file.EndsWith(cut.Groups["b"].Value,StringComparison.OrdinalIgnoreCase));
    }
    internal static string Place(string title)
    {
        string s=Regex.Replace(Regex.Replace(title,@"[\p{C}“”""]+"," "),@"\s+"," ").Trim();
        s=Regex.Replace(s,@"(?: and \d+ more pages?)?(?: [-–—] (?:Personal|Work|Profile \d+))?(?: [-–—] (?:Google Chrome|Microsoft\W*Edge|Mozilla Firefox|Brave|Opera|Vivaldi))+$","");
        return s.Length>60?s[..59].TrimEnd()+"…":s;
    }
}
