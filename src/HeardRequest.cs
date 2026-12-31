using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Speech is read twice: live while the person talks, and again at the end. When the two
// readings of a close or delete request disagree, one short question names what was heard.
internal static class HeardRequest
{
    static readonly Dictionary<string,string> numbers="one two three four five six seven eight nine ten".Split(' ').Select((w,i)=>(w,i)).ToDictionary(p=>p.w,p=>(p.i+1).ToString());
    static readonly HashSet<string> filler=[..("please the a an um uh er okay ok hey godview orbit just now"+" ").Split(' ')];
    // Punctuation, politeness, articles, spacing and number words never matter. Any other word does, and so do
    // a sign or a point in a number, and "my".
    static readonly HashSet<string> small=[.."the an um uh er".Split(' ')];
    static string Key(string text){
        string t=SpokenRepair.Restarted(AssistantAddress.Body(text)).ToLowerInvariant().Replace("'","").Replace("\u2019","");
        t=Regex.Replace(t,@"(?<=\w)\+\+"," plus plus ");t=Regex.Replace(t,@"(?<=\p{L})#"," sharp ");t=Regex.Replace(t,@"(?<=\d)\.(?=\d)"," point ");t=Regex.Replace(t,@"(?<!\S)-(?=\d)"," minus ");
        t=Regex.Replace(t,@"\bgod view\b","godview");
        t=Regex.Replace(t,@"[^\p{L}\p{N}]+"," ").Trim();
        t=Regex.Replace(t,@"^(?:(?:please|just|um|uh|er|okay|ok|hey|godview|orbit|(?:can|could|would|will) you) )+","");
        t=Regex.Replace(t,@"(?: (?:please|now|for me|okay|ok|thanks|thank you))+$","");
        var words=t.Split(' ');
        // "Close a tab" and "close the tab" agree. The A at the end of "project A" is a name.
        words=words.Where((w,i)=>!(small.Contains(w) && i<words.Length-1 || w=="a" && i<words.Length-1)).Select(w=>numbers.GetValueOrDefault(w,w)).ToArray();
        // Spaces don't matter ("note pad"), except between two numbers ("tab 1 2" is not "tab 12").
        return string.Concat(words.Select((w,i)=>i>0 && char.IsDigit(w[0]) && char.IsDigit(words[i-1][^1])?"/"+w:w));
    }
    internal static bool Same(string first,string final)=>Key(first) is {Length:>0} key && key==Key(final);
    static string[] EachWord(string text)=>Regex.Replace(text.ToLowerInvariant().Replace("'","").Replace("\u2019",""),@"[^\p{L}\p{N}]+"," ").Split(' ',StringSplitOptions.RemoveEmptyEntries);
    /// <summary>One to three words more in front, and otherwise the same. A no or a correction there counts.</summary>
    internal static bool OnlyInFront(string all,string own){
        string[] a=EachWord(all),o=EachWord(own);int more=a.Length-o.Length;
        return o.Length>1 && more is >0 and <=3 && a.AsSpan(more).SequenceEqual(o) &&
            !a.Take(more).Any(w=>w is "godview" or "orbit");
    }
    /// <summary>One to three words more behind it: "scroll down. Yes."</summary>
    internal static bool OnlyBehind(string all,string own){
        string[] a=EachWord(all),o=EachWord(own);
        return o.Length>1 && a.Length-o.Length is >0 and <=3 && a.AsSpan(0,o.Length).SequenceEqual(o);
    }
    // "Close window settings" and "close windows settings": both readings name the same window, so nothing is open.
    internal static bool SameClose(string words,string streaming,string decoded){
        static string Plain(string t)=>Actions.CommandText(t).TrimEnd('.','!','?',' ').ToLowerInvariant();
        static string? Window(string t)=>Negative(t) || Refuses(t)?null:Desktop.CloseGoal(Plain(t))??(Desktop.NamedWindowGoal(t) is {Kind:"close"} n?n.App:null);
        return Window(streaming) is {} one && one!="tab" && !one.EndsWith(" tab") && one==Window(decoded) && one==Window(words) && !LosesNo(streaming,decoded) && !LosesNo(decoded,streaming);
    }
    internal static bool SameEnd(string sure,string live)=>EachWord(sure) is {Length:>0} a && EachWord(live) is {Length:>0} b && a[^1]==b[^1];
    /// <summary>"Turn the volume on" is nearly always a misheard "up". It stays when the live reader heard "on" too.</summary>
    internal static string VolumeUp(string careful,string live)=>
        Regex.IsMatch(live,@"\bon\b",RegexOptions.IgnoreCase)?careful:Regex.Replace(careful,@"(?<=\bturn (?:the |my )?volume )on(?=\W*$)","up",RegexOptions.IgnoreCase);
    /// <summary>"And then God View, then open Notepad": only small words of a video are in front of the name, so the request begins after it.</summary>
    internal static string AfterName(string text)=>Regex.Replace(text,@"^\W*(?:(?:and|then|so|yes|the|you|it'?s|okay)\b\W*){1,3}god(?:'?s)? ?view\b\W*(?:then\b\W*)?(?=\w)","Godview ",RegexOptions.IgnoreCase);
    /// <summary>"Minimize crow." Nothing else that sounds like this has a window.</summary>
    internal static string Chrome(string text)=>Regex.Replace(text,@"(?<=^\W*(?:minimi[sz]e|maximi[sz]e|restore|open|launch|switch to|go to) (?:google )?)(?:crow|crome|krome|chrom|crone)(?=\W*$)","Chrome",RegexOptions.IgnoreCase);
    /// <summary>A no, a stop or a correction in the first reading that the second one lost. It always counts.</summary>
    internal static bool LosesNo(string first,string again){
        static int Count(string text)=>EachWord(text).Count(w=>w is "no" or "nah" or "nope" or "not" or "dont" or "don" or "never" or "nevermind" or "wait" or "stop" or "stopped" or "stob" or "cancel" or "halt" or "hang" or "hold" or
            "quit" or "abort" or "undo" or "oops" or "whoops" or "wrong" or "leave" or "enough" or "quiet" or "hush" or "without" or "actually" or "sorry" or "instead" or "rather" or "meant" or "mean");
        return Count(first)>Count(again);
    }
    // A condition, a time, an exception, a question, somebody else's words. Without them it is another sentence.
    static readonly HashSet<string> sense=[..("if when whenever once unless until till while after before later tomorrow tonight today then hour hours minute minutes second seconds am pm "+
        "cant cannot wont wouldnt shouldnt couldnt didnt doesnt isnt arent wasnt havent hasnt forget scrap scratch strike changed ignore disregard except but only or maybe "+
        "did do does how why was were he she they said says say told tell ask asked hate would could should").Split(' ')];
    /// <summary>
    /// The second reading, from the first clear word to the last, left out something that was said. Soft words of the person are cut
    /// away with those of the video. What both first readings heard at the end, or in more than three places, was no leftover.
    /// </summary>
    internal static bool LosesSense(string first,string live,string again){
        string[] a=EachWord(first),l=EachWord(live),o=EachWord(again);
        if(a.Concat(l).Where(sense.Contains).Distinct().Any(w=>Math.Max(a.Count(x=>x==w),l.Count(x=>x==w))>o.Count(x=>x==w)))return true;
        if(a.Length>0 && l.Length>0 && o.Length>0 && a[^1]==l[^1] && !o.Contains(a[^1]) && a.Length>o.Length)return true;
        return a.Distinct().Count(w=>l.Contains(w) && !o.Contains(w))>3;
    }
    /// <summary>The live words from where the request begins in them, or all of them.</summary>
    internal static string WithoutFront(string live,string own){
        var words=live.Split(' ',StringSplitOptions.RemoveEmptyEntries);string first=EachWord(own).FirstOrDefault()??"";
        int at=Array.FindIndex(words,w=>w.Equals(first,StringComparison.OrdinalIgnoreCase));
        return at is >0 and <=3?string.Join(' ',words[at..]):live;
    }
    // The live reader writes "um" as a word: "close this arm window". Everything else has to be the same.
    static readonly HashSet<string> hesitation=[.."um uh erm hum arm am on an em er ah".Split(' ')];
    internal static bool SameButHesitation(string live,string final){
        // "Close the, close this window" is "closely close this window" there. The request itself is the same, and only its broken start differs.
        string whole=SpokenRepair.Restarted(final);
        if(whole!=final && Regex.Match(live,@"^(?:[\w']+ ){1,3}(?="+Regex.Escape(whole.Split(' ')[0])+@" )",RegexOptions.IgnoreCase) is {Success:true} start &&
           !Regex.IsMatch(start.Value,@"\b(?:no|not|never|don'?t|do|dont|without)\b",RegexOptions.IgnoreCase) && Same(live[start.Length..],whole))return true;
        var words=live.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        for(int i=2;i<words.Length-1;i++)
            if(hesitation.Contains(words[i].Trim(',','.').ToLowerInvariant()) && Same(string.Join(' ',words.Where((_,k)=>k!=i)),final))return true;
        return false;
    }
    // "Never mind, close it" asks to close. "Never mind closing it", "never mind, please don't close it" and
    // "never mind, I'll close it" don't. Only words that begin as a request lift the "never".
    const string Never=@"never(?!\s+mind\s*[,.;:!\u2026]\W*(?:(?:please|just|instead|then|and|but|now|(?:can|could|would) you)\W+)*(?:close|quit|exit|shut|delete|remove|erase|discard|uninstall|empty|clear|dismiss|open|launch|start|go|switch|show|hide|play|pause|mute|unmute|minimi[sz]e|maximi[sz]e|move|put|turn|set|scroll|search|save|undo|click|press|type|make|bring|get|give|take|restore|resize|find|google|add|copy|paste|rename|zoom)\b)";
    // "No, don't, just minimize Spotify" asks for the second thing. Never for one that closes or deletes.
    const string Rather=@"(?!\s*[,.;:!\u2026]\s*(?:just|instead)[\s,]+"+TakenBack.RatherVerbs+")";
    // "Close this tub" is "close this tab" with one letter misheard. Only for the tab or window in front, and only when every
    // other word is the same. "Tabs" is another request.
    internal static bool SameButOneLetter(string live,string final){
        string a=Key(live),b=Key(final);
        if(a.Length!=b.Length || Regex.Match(b,@"^close(?:this|that)?(?=(?:tab|window)$)") is not {Success:true} same || !a.StartsWith(same.Value,System.StringComparison.Ordinal))return false;
        return a.Where((c,i)=>c!=b[i]).Count()==1;
    }
    internal static bool Negative(string text)=>Regex.IsMatch(text,
        @"^(?:\W*(?:hey|orbit|godview|please|um|uh|no|actually|just|okay)\b)*\W*(?:i\s+)?(?:do\s+not|don\s*['’]?\s*t|do\s+n['’]?t|"+Never+@"|not)\b"+Rather,RegexOptions.IgnoreCase);
    // "No no, don't close it", "I said do not delete that". A question ("why don't you close it") and a
    // reminder ("don't forget to close it") ask for the opposite.
    static readonly Regex refusal=new(@"^\W*(?:(?:no+|nope|wait|hold on|hang on|stop|hey|oh|whoa|well|but|um+|uh+|please|just|actually|sorry|okay|ok|now|come on|i said|i told you|i (?:want|need) you to|orbit|godview)\b\W*)*(?:i\s+|you\s+)?"+
        @"(?:do\s+not|don\s*['’]?\s*t|do\s+n['’]?t|"+Never+@"|not)(?:\s+(?!forget\b)[\p{L}'’]+){0,4}?\s+(?:to\s+)?(?:clos(?:e|ed|ing)|delet(?:e|ed|ing)|remov(?:e|ed|ing)|eras(?:e|ed|ing)|discard(?:ed|ing)?|uninstall(?:ed|ing)?|empty(?:ing)?|exit(?:ing)?|quit(?:ting)?|dismiss(?:ing)?|shut(?:ting)?(?!\s+up\b)|clear(?:ing)?(?=\s+(?:it|this|that|the|my|all|task|history)\b))\b",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool Refuses(string text)=>refusal.IsMatch(text);
    // The same for a click, a key, sending and the sound.
    static readonly Regex inputRefusal=new(@"^\W*(?:(?:no+|nope|wait|hold on|hang on|oh|well|please|just|actually|sorry|okay|ok|i said|hey|never\s*mind|orbit|god\s*view)\b\W*)*(?:do\s+not|don\s*['\u2019]?\s*t|do\s+n['\u2019]?t|never)\s+(?:unmute|mute|click|tap|press|send)\b(?<rest>.*)$",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Singleline);
    internal static bool RefusesInput(string text)=>inputRefusal.IsMatch(text);
    // "Don't click that, it's wrong" and "don't click, don't click": the reason and the second time add nothing.
    internal static string Bare(string text){
        const RegexOptions flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        string cut=Regex.Replace(text,@"(?:[,.;!?\u2014]\s*(?:please\s+)?(?:do\s+not|don\s*['\u2019]?\s*t)(?:\s+(?:click|tap|press|send|do))?(?:\s+(?:it|that|this))?)+\W*$","",flags);
        cut=Regex.Replace(cut,@"[,.;!?\u2014]\s*(?:because\b|(?:it|that|this|he|she|they|we|i)(?:['\u2019](?:s|m|re|ve|d|ll)|\s+(?:is|was|has|am|are|have|haven['\u2019]?t|didn['\u2019]?t|don['\u2019]?t|need\s+to|still|might|must|will|should|said|changed|made))\b)[^,.;!?\u2014]*\W*$","",flags);
        return RefusesInput(cut)?cut:text;
    }
    /// <summary>Asks for nothing else. "Don't click that, click Save" does, and so does a rule: "never send anything without asking me".</summary>
    internal static bool OnlyRefusesInput(string text)=>inputRefusal.Match(Regex.Replace(Bare(text),@"(?:[\s,]+(?:please|okay|ok|thanks|thank you|godview|orbit|yet|now))+\W*$","",RegexOptions.IgnoreCase)) is {Success:true} m &&
        !Regex.IsMatch(m.Groups["rest"].Value,@"[,;:.!?\u2014]\s*[\p{L}\p{N}]|\b(?:but|instead|rather|and|then|just|without|unless|until|when|while|if)\b|\w\s+(?:click|tap|press|open|scroll|type|send|close|play)\s+\w",RegexOptions.IgnoreCase);
    static readonly HashSet<string> inputWords=[..("click press mute unmute button tab link icon one yet").Split(' ')];
    /// <summary>"Don't click Save" names "click Save", not "click the red button". "Don't send it" and "don't click" mean whatever is happening now.</summary>
    internal static bool NamesInput(string said,string request)=>
        Plain(said).Where(w=>!filler.Contains(w) && !unnamed.Contains(w) && !inputWords.Contains(w)).Intersect(Plain(request)).Any();
    internal static bool RefusesInputNow(string said)=>RefusesThis(said) || inputRefusal.Match(said) is {Success:true} m && Regex.IsMatch(m.Groups["rest"].Value,@"^\W*(?:on\s+)?(?:the\s+)?(?:button|link|icon|there|here)?\s*(?:please|yet|now)?\W*$",RegexOptions.IgnoreCase);
    /// <summary>Takes back what is under way and names something else to do. "Don't mute it, turn it down" beside another task only waits its turn.</summary>
    internal static bool CorrectsInput(string said,string working){
        if(!RefusesInput(said) || OnlyRefusesInput(said) || Regex.IsMatch(said,@"\b(?:without|unless|until|when|while|if)\b",RegexOptions.IgnoreCase))return false;
        string first=Regex.Match(said,@"\b(?:don\s*['\u2019]?\s*t|do\s+n?['\u2019]?o?t|never)\b.*?(?=[,;.!?\u2014]|\b(?:but|instead|just)\b|$)",RegexOptions.IgnoreCase|RegexOptions.Singleline).Value;
        return NamesInput(first,working) || RefusesInputNow(first) && !Regex.IsMatch(first,@"\b(?:un)?mute\b",RegexOptions.IgnoreCase);
    }
    // The readers lose the N of "never", and write "no, the blue button" as "know the blue button". Nobody says it that way.
    internal static string WithLostNo(string live,string full){
        const RegexOptions flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        full=Regex.Replace(full,@"^\W*(?:(?:and|please|just)\s+)*ever(?=\s+(?:close|delete|remove|discard|erase|uninstall|empty)\b)","Never",flags);
        return Regex.IsMatch(live,@"^\W*(?:know|no)\b",flags)?
            Regex.Replace(full,@"^\W*know[,\s]+(?=(?:the|that|this)\s+(?:[\p{L}\p{N}-]+\s+){0,5}(?:button|tab|link|icon|window|option|one|item|file|folder|menu)\W*$)","No, ",flags):full;
    }
    /// <summary>The careful reading breaks off ("the folder with the") and the live one says something else. A shared word settles nothing.
    /// "Open the folder with the" waits for the rest instead, and a question or dictated text goes on as it is.</summary>
    internal static bool OnlyAPart(string live,string full)=>Regex.IsMatch(full,@"\b(?:with|from|to|at|in|on|for)\s+(?:the|a|an)\W*$",RegexOptions.IgnoreCase) &&
        !SpokenRepair.Dangling(full) && !Regex.IsMatch(full,@"^\W*(?:type|write|dictate|search|find|say|send|what|where|who|when|why|how|which|is|are|do|does|did|can|could)\b",RegexOptions.IgnoreCase) && !Same(live,full);
    const string NoWords=@"^\W*(?:(?:um+|uh+|oh|well|please|actually|sorry|wait|i said|hey|orbit|god\s*view|okay|ok)\b\W*)*(?:no+|nope|nah|not (?:now|yet|right now|that|this|it)|never(?:\s*mind)?|don\s*['\u2019]?\s*t|do\s+not|leave (?:it|that|them|this)|keep (?:it|that|them|this)|skip)\b";
    /// <summary>Starts as a no to an open question.</summary>
    internal static bool Declines(string text)=>Regex.IsMatch(text,NoWords,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    /// <summary>Is nothing but a no.</summary>
    internal static bool OnlyDeclines(string text)=>Regex.IsMatch(text,NoWords+@"(?:\W+(?:no+|please|don\s*['\u2019]?\s*t|do(?: it| that)?|it|that|this|open|alone|there|thanks|thank you|now|yet|on|running))*\W*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // Nothing is named, so it means whatever is happening now.
    internal static bool RefusesThis(string text)=>Regex.IsMatch(text,@"\b(?:it|this|that|them|anything|everything)\b|\b(?:close|delete|remove|erase|discard|uninstall|empty|exit|quit|dismiss|shut)\W*$",RegexOptions.IgnoreCase);
    /// <summary>The refusal names this request: "don't delete the note" and "delete the note".</summary>
    internal static bool RefusesNamed(string said,string request)=>
        Plain(said).Where(w=>!filler.Contains(w) && !unnamed.Contains(w)).Intersect(Plain(request)).Any();
    static readonly HashSet<string> unnamed=[.."do dont not never no i my me for can could would will you to it this that them anything everything any said want need wait hold on hang stop oh well but actually sorry come down out off close closed closing delete deleted deleting discard uninstall empty dismiss clear window app file tab".Split(' ')];
    static string[] Plain(string text)=>Regex.Replace(Regex.Replace(text.ToLowerInvariant().Replace("'","").Replace("’",""),@"[^\p{L}\p{N}]+"," ").Trim(),@"\b(?:wi fi|why fi)\b","wifi")
        .Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(w=>w switch{"quit" or "exit" or "shut"=>"close","erase" or "remove"=>"delete","switch"=>"turn","hit" or "tap" or "push"=>"press",_=>w}).ToArray();
    const string YesWords="yes|yeah|yep|yup|sure|correct|absolutely|definitely|go ahead(?: and)?";
    // A reply that agrees by repeating the question: "Yeah, close it", "yes, turn it off", "sure, go ahead".
    // Every word must belong to the question. Anything else is a request of its own.
    internal static bool Agrees(string reply,params string[] asked){
        if(reply.Length>90 || WindowsControl.OnlyAsks(reply))return false;
        string said=string.Join(' ',Plain(reply));
        if(Regex.IsMatch(said,@"\b(?:no|nope|nah|not|dont|never|wait|hold|instead|actually|but|also|and then|or|stop|cancel)\b"))return false;
        string lead=Regex.Match(said,@"^(?:(?:"+YesWords+@"|ok|okay|alright|all right|right|please|just|come on|now|can you|could you|you can|i said|orbit|godview)(?: |$))*").Value.Trim();
        bool yes=Regex.IsMatch(lead,@"\b(?:"+YesWords+@")\b");
        string rest=Regex.Replace(" "+said[lead.Length..].Trim()+" ",@"(?: (?:please|now|then|already|for me|thanks|thank you|yes|yeah))+ $"," ").Trim();
        if(rest.Length==0)return Regex.IsMatch(lead,@"\b(?:yes|go ahead)\b");
        if(rest is "do it" or "do that")return true;
        var words=rest.Split(' ');
        bool pointed=words.Any(w=>w is "it" or "that" or "them" or "both");
        var named=words.Where(w=>w is not ("it" or "that" or "them" or "both" or "the" or "a" or "my") && !(w=="down" && words.Contains("close"))).ToArray();
        if(!yes && !pointed)return false; // The same request again, not an answer.
        foreach(var question in asked.Select(Plain).Where(q=>q.Length>0)){
            if(named.Any(w=>!question.Contains(w)))continue;
            // One of two things was named, so it is not a yes to both.
            if(!pointed && question.Contains("and") && question.Any(w=>w is not ("the" or "a" or "my" or "please" or "and") && !named.Contains(w)))continue;
            if(named.Length==0?yes:yes || named[0]==question.FirstOrDefault(w=>w is not ("please" or "can" or "could" or "you" or "just" or "hey" or "okay" or "ok" or "so")))return true;
        }
        return false;
    }
    /// <summary>"Yes, keep it", said to a change that goes back by itself. Elsewhere "keep it" can mean no.</summary>
    internal static bool Keeps(string cmd)=>Regex.IsMatch(WindowsSettings.Words(cmd),"^(?:(?:yes|yeah|yep|ok|okay|sure|please|i want to|lets) )*keep (?:it|this|that)(?: (?:like this|like that|this way|that way|please|thanks))?$");
    internal static string Question(string text){
        string cmd=Regex.Replace(Actions.CommandText(text).Trim(),@"^(?:(?:please|just|okay|(?:can|could|would|will) you)[\s,]+)+","",RegexOptions.IgnoreCase);
        cmd=Regex.Replace(cmd.TrimEnd('.','!','?',',',' '),@"[\s,]+please$","",RegexOptions.IgnoreCase);
        if(cmd.Length==0)cmd=text.Trim();
        if(cmd.Length>120)cmd=cmd[..119].TrimEnd()+"…";
        return char.ToUpperInvariant(cmd[0])+cmd[1..]+"?";
    }
}

public partial class Popup
{
    partial void TakePartBack(string said,int id,ref bool removed);
    partial void PartsDeclined(ref string message);
    // "Don't close it" in either reading ends an open question and a close that is still under way. It never starts anything.
    bool TakenBack(string words,string streaming,string decoded,int id){
        string? said=new[]{words,decoded,streaming}.FirstOrDefault(HeardRequest.Refuses);
        if(said==null)return InputTakenBack(words,streaming,decoded,id);
        // A request that still waits behind another task is taken off the list, with what follows it. The task goes on.
        var queued=pendingTurns.ToArray();
        int at=Array.FindIndex(queued,t=>NeedsCompleteSpeech(t.words) && HeardRequest.RefusesNamed(said,t.words));
        if(at>=0 && session!=null && !HeardRequest.RefusesNamed(said,workingText)){
            pendingTurns.Clear();
            foreach(var keep in queued.Take(at))pendingTurns.Enqueue(keep);
            lastLive="";issuedAt=0;priorSpeech=at>0?queued[at-1].words:workingText;
            ReleaseStopHold();HoldNegatedSpeech(said,true);
            predictions.Reset();Flow(id,"negative instruction removed a queued request");
            Caption("Okay. I won’t do that.");
            return true;
        }
        // The same for a later part of the sentence that is under way.
        bool removed=false;TakePartBack(said,id,ref removed);
        if(removed)return true;
        bool asked=AnswerExpected;
        // Another task goes on when a different app or file was named.
        bool running=session!=null && (mode==2 || mode==4) && (priorSpeech.Length==0 || NeedsCompleteSpeech(priorSpeech) || HeardRequest.RefusesThis(said) || NeedsCompleteSpeech(workingText) && HeardRequest.RefusesNamed(said,workingText));
        if(!asked && !running)return false; // Nothing to end. The rules below keep it from starting anything.
        if(heardOpen!=null)ClearCard();
        string declined="Okay. Nothing was changed.";PartsDeclined(ref declined);
        DropWindowsQuestion();
        if(running){TakeBackSpeech();if(Live)State(1,"Listening");}
        else ReleaseStopHold();
        HoldNegatedSpeech(said,true);
        predictions.Reset();Flow(id,running?"negative instruction stopped the task":"question declined");
        Caption(running?"Stopped. I won’t do that.":declined);
        return true;
    }
    partial void CorrectsRunning(string words,ref bool corrects)=>corrects=HeardRequest.CorrectsInput(words,workingText);
    // "Don't send it" and "don't click" end what is under way. "Don't click Save" ends only a click on Save, or takes it off the list.
    bool InputTakenBack(string words,string streaming,string decoded,int id){
        string[] heard=[decoded,words,streaming]; // The full reading has the commas.
        string? said=heard.FirstOrDefault(HeardRequest.OnlyRefusesInput);
        // "Don't send it, delete it": the second half needs a sentence of its own, but the first one counts at once.
        if(said==null && session!=null && (mode==2 || mode==4))said=heard.FirstOrDefault(t=>NeedsCompleteSpeech(t) && HeardRequest.CorrectsInput(t,workingText));
        // Typed text has its own rules. A second request in the same sentence is a correction.
        if(said==null || id<0 || AnswerExpected || heard.Any(t=>HeardRequest.RefusesInput(t) && !HeardRequest.OnlyRefusesInput(t) && !(NeedsCompleteSpeech(t) && HeardRequest.CorrectsInput(t,workingText))))return false;
        said=HeardRequest.Bare(said);
        bool now=HeardRequest.RefusesInputNow(said);
        bool running=session!=null && (mode==2 || mode==4) && (now || HeardRequest.NamesInput(said,workingText) || pendingTurns.Count==0 && HeardRequest.NamesInput(said,priorSpeech));
        var queued=pendingTurns.ToArray();
        int at=running?-1:Array.FindIndex(queued,t=>HeardRequest.NamesInput(said,t.words));
        // Heard by both readers, and nothing to end: the rules for any other "don't" decide.
        if(!running && at<0 && HeardRequest.RefusesInput(decoded.Length>0?decoded:words))return false;
        if(running){TakeBackSpeech();if(Live)State(1,"Listening");}
        else{
            if(at>=0){
                pendingTurns.Clear();foreach(var keep in queued.Take(at))pendingTurns.Enqueue(keep);
                lastLive="";issuedAt=0;priorSpeech=at>0?queued[at-1].words:workingText;
            }
            ReleaseStopHold();
        }
        HoldNegatedSpeech(said,true);
        predictions.Reset();Flow(id,running?"negative instruction stopped the task":"negative instruction held");
        Caption(running?"Stopped. I won’t do that.":at>=0?"Okay. I won’t do that.":"No action taken.");
        return true;
    }
    // Any question that waits for a spoken answer: a close heard two ways, one about Windows, or "The “Save” in the toolbar?".
    bool AnswerExpected=>heardOpen!=null || WindowsQuestionOpen || PickOpen;
    // A no in either reading ends an open question. It never becomes a yes, and nobody has to say it again.
    bool LostNo(string live,string full,int id){
        if(!AnswerExpected || StopWords(full))return false;
        bool approves=WindowsControl.YesNo(Actions.CommandText(full))==true || Regex.IsMatch(full,@"(?i)^\W*(?:yes|yeah|yep|sure)\b") ||
            HeardRequest.Agrees(full,heardOpen?.Words??"") || heardOpen is {} open && HeardRequest.Same(full,open.Words);
        bool lost=HeardRequest.Declines(live) && !HeardRequest.Declines(full) && (approves || !full.Trim().Contains(' '));
        if(!lost && (heardOpen==null || !HeardRequest.OnlyDeclines(full)))return false;
        if(heardOpen!=null)ClearCard();
        DropWindowsQuestion();priorSpeech="";
        predictions.Reset();Flow(id,lost?"refusal heard in one reading":"question declined");
        Caption("Okay. Nothing was changed.");
        return true;
    }
    // "Yeah" and "yes" are one answer, however little the words resemble each other.
    bool SameYes(string live,string full)=>AnswerExpected && WindowsControl.YesNo(Actions.CommandText(live))==true &&
        (WindowsControl.YesNo(Actions.CommandText(full))==true || heardOpen is {} open && HeardRequest.Same(full,open.Words));
    // Said by the live reading alone, these still end the work. A refusal needs no second reading.
    bool EndsWork(string live)=>StopWords(live) || Steering.EndsTask(live) || HeardRequest.Refuses(live) ||
        SpokenRepair.Resolve(live,priorSpeech,true).Kind==SpokenRepair.Kind.Withdrawn;
    sealed record HeardOpen(string Words,Desktop.Pointing? Point,long Asked,int Turn){internal long Asked{get;set;}=Asked;} // A half heard answer starts the time again.
    const int HeardMs=45000;
    HeardOpen? heardOpen;
    void AskHeard(string words,Desktop.Pointing? point,int id){
        if(mode==4)return; // Another question is already waiting.
        // Only one question can be open. A "yes" after this one must never approve an earlier one, such as a delete.
        DropWindowsQuestion();
        predictions.Reset();
        words=AppKnowledge.SpeechName(words);
        var open=new HeardOpen(words,point,Now,id);
        string question=HeardRequest.Question(words);
        // Never ask for a word that isn't accepted. Over another app's sound a risky request needs the button.
        bool click=clickTurns.Contains(id) || NeedsButton;
        Notice(question,click && !SpokenYes.Harmless(words)?ClickYes:"I wasn’t sure I heard that right."+(ClosesTabs(words)?AllTabs:"")+" Say yes or no.","Yes",()=>{
            if(ReferenceEquals(heardOpen,open) && Now-open.Asked<=HeardMs)AcceptHeard();
        });
        heardOpen=open; // After the card, because a new card ends the question of the old one.
        Caption(question);
        Flow(id,"asked what was heard");
    }
    void AcceptHeard(bool unclear=false){
        if(heardOpen is not {} open)return;
        heardOpen=null;negativeUntil=0;ClearCard();agreedTo=(open.Words,Now,unclear);
        SubmitSpeech(open.Words,open.Point,open.Turn);
    }
    static bool Approves(HeardOpen question,string words)=>
        WindowsControl.YesNo(words)==true || HeardRequest.Agrees(words,question.Words) || HeardRequest.Same(words,question.Words);

    // A reply belongs to the question at arrival, even if a later one has identical text.
    bool StaleApproval(HeardOpen? original,string words)=>heardOpen is {} current &&
        !ReferenceEquals(original,current) && Approves(current,words);

    // Any reply closes the question, so a later "yes" to something else can never approve it.
    bool AnswerHeard(string words,int id){
        if(heardOpen is not {} open)return false;
        bool current=Now-open.Asked<=HeardMs;
        if(HeardRequest.Agrees(words,open.Words))words="yes"; // "Yeah, close it" means what was asked, not the window in front.
        if(current && WindowsControl.Heard(Actions.CommandText(words)) && WindowsControl.YesNo(words)==null){Caption(HeardRequest.Question(open.Words));return true;}
        // Over another app's sound a spoken yes can't close anything. The question stays, and its button works.
        // The whole request said again is a new request. It is checked like any other below.
        // A harmless question, such as closing a window, was settled before this, in SettleYes.
        if(current && clickTurns.Contains(id) && WindowsControl.YesNo(words)==true){
            KeepAsking();AskOnCard(ClickYes);Flow(id,"heard request needs a click");return true;
        }
        if(current && (Approves(open,words) || SpokenYes.Harmless(open.Words) && SameWish(open.Words,words)) && !clickTurns.Contains(id)){
            Flow(id,"heard request confirmed");AcceptHeard(unclearYes==id);return true;
        }
        heardOpen=null;ClearCard();
        if(!current || WindowsControl.YesNo(words)!=false)return false;
        Flow(id,"heard request declined");priorSpeech="";Caption("Okay. Nothing was changed.");return true;
    }
}
