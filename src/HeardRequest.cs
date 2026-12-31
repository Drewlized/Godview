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
        string t=AssistantAddress.Body(text).ToLowerInvariant().Replace("'","").Replace("\u2019","");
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
    internal static bool Negative(string text)=>Regex.IsMatch(text,
        @"^(?:\W*(?:hey|orbit|godview|please|um|uh|no|actually|just|okay)\b)*\W*(?:i\s+)?(?:do\s+not|don\s*['’]?\s*t|do\s+n['’]?t|never|not)\b",RegexOptions.IgnoreCase);
    // "No no, don't close it", "I said do not delete that". A question ("why don't you close it") and a
    // reminder ("don't forget to close it") ask for the opposite.
    static readonly Regex refusal=new(@"^\W*(?:(?:no+|nope|wait|hold on|hang on|stop|hey|oh|whoa|well|but|um+|uh+|please|just|actually|sorry|okay|ok|now|come on|i said|i told you|i (?:want|need) you to|orbit|godview)\b\W*)*(?:i\s+|you\s+)?"+
        @"(?:do\s+not|don\s*['’]?\s*t|do\s+n['’]?t|never|not)(?:\s+(?!forget\b)[\p{L}'’]+){0,4}?\s+(?:to\s+)?(?:clos(?:e|ed|ing)|delet(?:e|ed|ing)|remov(?:e|ed|ing)|eras(?:e|ed|ing)|discard(?:ed|ing)?|uninstall(?:ed|ing)?|empty(?:ing)?|exit(?:ing)?|quit(?:ting)?|dismiss(?:ing)?|shut(?:ting)?(?!\s+up\b)|clear(?:ing)?(?=\s+(?:it|this|that|the|my|all|task|history)\b))\b",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool Refuses(string text)=>refusal.IsMatch(text);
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
        if(said==null)return false;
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
    sealed record HeardOpen(string Words,Desktop.Pointing? Point,long Asked,int Turn);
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
        Notice(question,"I wasn’t sure I heard that right. Say yes or no.","Yes",()=>{
            if(ReferenceEquals(heardOpen,open) && Now-open.Asked<=HeardMs)AcceptHeard();
        });
        heardOpen=open; // After the card, because a new card ends the question of the old one.
        Caption(question);
        Flow(id,"asked what was heard");
    }
    void AcceptHeard(){
        if(heardOpen is not {} open)return;
        heardOpen=null;negativeUntil=0;ClearCard();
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
        if(current && clickTurns.Contains(id) && WindowsControl.YesNo(words)==true){
            Caption(ClickHint);Flow(id,"heard request needs a click");return true;
        }
        if(current && Approves(open,words) && !clickTurns.Contains(id)){
            Flow(id,"heard request confirmed");AcceptHeard();return true;
        }
        heardOpen=null;ClearCard();
        if(!current || WindowsControl.YesNo(words)!=false)return false;
        Flow(id,"heard request declined");priorSpeech="";Caption("Okay. Nothing was changed.");return true;
    }
}
