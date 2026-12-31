using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// The quick requests as parts of a longer sentence: "add milk to my shopping list and open YouTube", "what time is it
// in Tokyo and what's 20 percent of 90". Each part still runs as a turn of its own, with its own route and checks.
internal static partial class SeveralThings
{
    // Name says what follows from it. "page": another window comes to the front, and nobody knows which.
    // "title": a page for words of the person's own, which may go on. "own": the person's own text up to the end.
    static SentencePart? Quick(string text)
    {
        if(text.Length is <4 or >160)return null;
        string cmd=Actions.CommandText(text).TrimEnd('.','?','!',' ');
        // "When the timer goes off, pause the music" is a condition for the rest.
        if(Regex.IsMatch(cmd,@"^(?:when(?!'?s| is| are| do| does| will| am| can)|once|after|before|if|until|till|while|as soon as|unless)\b",Loose))return null;
        SentencePart Is(string name="",PartKind kind=PartKind.Quick)=>new(text,kind,name);
        if(ListAsk.Read(cmd) is {} list)return list.Kind switch{
            // Such a list may be one on the screen. Only the whole route can look whether it exists.
            _ when !list.Mine && list.Name!="notes"=>null,
            // Whether the list is cleared is asked first, and that answer has to stand alone.
            ListAsk.Do.Clear=>null,
            ListAsk.Do.Add when list.Name=="notes"=>Is("own"),
            _=>Is()};
        // Whose trash it is depends on the window in front at that moment, so it is a request of its own.
        if(QuickPc.Read(cmd) is {Trash:true})return null;
        if(QuickPc.Read(cmd) is {} pc)return pc.Kind switch{
            "half"=>Is("",PartKind.Front),"look" when Regex.IsMatch(cmd,@"^(?:dark|light) (?:mode|theme)$",Loose)=>null,"look" when pc.Value!="read"=>Is("",PartKind.Control),"tool" or "speed"=>Is("page"),_=>Is()};
        if(Answers(cmd))return Is();
        if(CalendarAnswer.Read(cmd)!=null)return Is();
        if(PageAnswer.Read(cmd)!=null)return Is("page");
        if(QuickPage.Read(cmd,DateTime.Now) is {} page)return Is(page.Name is "Gmail" || Fixed.IsMatch(cmd)?"page":"title");
        if(DelayCommand.Read(cmd)!=null)return Is();
        // "What's playing", "is Bluetooth on": an answer, and nothing changes.
        if(WindowsControl.Parse(cmd.ToLowerInvariant(),Actions.SpokenNumber) is {Action:"read"})return Is();
        return null;
    }
    // Answered from this PC's own knowledge, without a page. QuickAnswer.Knows also counts pages and lists.
    static bool Answers(string cmd)=>QuickAnswer.Read(cmd,DateTime.UtcNow,TimeZoneInfo.Utc,System.Globalization.CultureInfo.InvariantCulture)!=null || QuickAnswer.Machine(cmd)!=null;
    /// <summary>A question or a joke. Whatever the answer is, nothing was left undone.</summary>
    static bool Asked(string text)
    {
        string cmd=Actions.CommandText(text).TrimEnd('.','?','!',' ');
        if(QuickFree.Usual(cmd,DateTime.Now)!=null)return true;
        if(ListAsk.Read(cmd)!=null)return false;
        if(QuickPc.Read(cmd) is {} pc)return pc.Kind is "fact" or "chance";
        return Answers(cmd) || CalendarAnswer.Read(cmd)!=null || PageAnswer.Read(cmd)!=null || WindowsControl.Parse(cmd.ToLowerInvariant(),Actions.SpokenNumber) is {Action:"read"};
    }
    // Pages that hold no words of the person's own.
    static readonly Regex Fixed=new(@"^(?:(?:show|tell|give|read|check|get|open|bring|what)\b.{0,12} )?(?:the |my |today's |latest )*(?:news|headlines|traffic|calendar)(?: (?:today|now))?$",Loose);
    static bool Opening(SentencePart part)=>part.Kind==PartKind.Quick && part.Name is "page" or "title";

    /// <summary>A second part that leans on the words of the first: "add eggs to my shopping list and bread to my to-do list".</summary>
    static SentencePart? Leaning(string words,SentencePart before,Func<string,SentencePart?> know)
    {
        string said=tail.Replace(words,"");
        if(before.Kind==PartKind.Quick && Regex.IsMatch(before.Text,@"^(?:please )?(?:add|put)\b",Loose) && Regex.IsMatch(said,@"^\S.* (?:to|on) my \S.*(?:list|to-?dos?)$",Loose) && !verb.IsMatch(said) && !Regex.IsMatch(said,@"^(?:the |all the )?(?:rest|others?|remaining|remainder|everything else|same|it|them|that|this|those|these)\b",Loose))
            return Quick("add "+said) is {Name:""} list?list:null;
        if(Regex.IsMatch(before.Text,@"\btimer\b",Loose) && Regex.Match(said,@"^(?:set|start) (?:a new one|another one|a new timer|another|a different one) (?<how>(?:for|to) .+)$",Loose) is {Success:true} timer)
            return know("set a timer "+timer.Groups["how"].Value) is {Kind:PartKind.Wait} set?set:null;
        return null;
    }
    /// <summary>
    /// "What is 5 times 5 and copy it": after an answer from GODVIEW "it" is that answer. The parts only know the window in front, and
    /// would copy or change something else there. Only "what's playing and pause it" means the player.
    /// </summary>
    static bool OnAnswer(IReadOnlyList<SentencePart> parts)
    {
        string? answer=null;
        foreach(var part in parts){
            if(answer!=null && Points.IsMatch(part.Text) && !(part.Kind is PartKind.Sound or PartKind.Video or PartKind.Key && Regex.IsMatch(answer,@"\b(?:playing|song|track|tune|music|singing|sings|listening)\b",Loose)))return true;
            // "Check my email and search for pancakes" may mean the mail.
            if(part.Kind==PartKind.Search && parts[0]!=part && parts.TakeWhile(p=>p!=part).Last() is {Kind:PartKind.Quick,Name:"page"} mail && Regex.IsMatch(mail.Text,@"\b(?:e-?mails?|mails?|inbox|gmail)\b",Loose))return true;
            if(part.Kind==PartKind.Quick)answer=part.Text;
            else if(part.Opens)answer=null;
        }
        return false;
    }
    static readonly Regex Points=new(@"\b(?:it|them|the rest|the others?|the other ones?|the remaining ones?)\b|\b(?:this|that|these|those)(?=$| (?:to|into|in|on|onto|for|from|with|up|down|off|bigger|smaller|louder|quieter|again|too|as|please|now|and|back)\b)",Loose);
    /// <summary>
    /// After a page or a Windows tool opened, nobody knows which window is in front. So nothing that acts on the window in
    /// front may follow, unless something else was opened in between.
    /// </summary>
    static bool Unplaced(IEnumerable<SentencePart> parts)
    {
        bool page=false;
        foreach(var part in parts){
            if(part.Opens)page=false;
            else if(Opening(part))page=true;
            else if(page && part.NeedsFront)return true;
        }
        return false;
    }
}
