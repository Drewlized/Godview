using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// What a message typed during a running task means. Stop words are checked first,
// by the same rule as speech. No answer here ever approves a waiting step.
internal static class Steering{
    internal enum Say{Request,Back,Pause,Resume,Ignore,UseButton,Skip}
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static string Plain(string words)=>Regex.Replace(Regex.Replace(words.Trim().Replace('\u2019','\''),@"[.,!?\u2026]+"," "),@"\s+"," ").Trim();
    static bool Is(string text,string pattern)=>Regex.IsMatch(text,"^(?:please )?(?:"+pattern+")(?: please)?$",Options);

    internal static Say Read(string words,bool review,bool paused){
        string text=Plain(words);
        if(review){
            if(Is(text,@"(?:yes|yeah|yep|allow|approve|confirm|continue|ok|okay|go ahead|do it|sure)(?: (?:it|this|that|the))?(?: (?:step|task))?(?: now)?"))return Say.UseButton;
            if(Is(text,@"no|nope|hold on|wait|skip|skip (?:it|this|that)(?: step)?"))return Say.Skip;
        }
        if(paused && Is(text,@"resume|resume (?:the )?task|continue|keep going|go on|carry on"))return Say.Resume;
        if(Is(text,@"pause|pause (?:the |this )?task|hold the task|pause work"))return Say.Pause;
        if(Is(text,@"(?:(?:no|actually) )?(?:wait|hold on|that's wrong|wrong one)"))return Say.Back;
        if(Is(text,@"yes|yeah|yep|ok|okay|sure|mhm|thanks|thank you|all right|got it|great|nice|resume|continue|keep going|go on|carry on"))return Say.Ignore;
        return Say.Request;
    }
    // "Stop the task", "abort", "cancel everything". Every word must be about the
    // task itself, so "stop the music" and "cancel my order" stay requests.
    const string Ends="stop|cancel|abort|quit|halt|end";
    static readonly Regex Whole=new(@"^(?:(?:no|ok|okay|please|just|hey|wait|now|oh|god|can you|could you|would you|will you|i said|i want you to|you need to) )*(?:(?:"+Ends+@") )*(?:"+Ends+@")(?: (?:it|this|that|these|those|the|my|your|all|of|everything|every|a|an|task|tasks|job|jobs|work|action|actions|step|steps|request|requests|whole|thing|things|current|running|what|whatever|you're|youre|you|are|re|doing|working|on|clicking|typing|moving|scrolling|acting|going|using|controlling|mouse|pointer|cursor|keyboard|computer|pc|now|right|there|here|away|immediately|already|at|once|and|please|"+Ends+@"))*$",Options);
    static readonly Regex Enough=new(@"^(?:(?:no|ok|okay|please) )*(?:that's enough|thats enough|enough|don't do (?:it|that|this|anything)(?: else)?|do nothing(?: else)?)(?: (?:now|please))*$",Options);
    // "Stop opening Chrome": something GODVIEW itself does. Stopping is the safe reading.
    static readonly Regex Doing=new(@"^(?:(?:no|ok|okay|please|just|wait) )*(?:stop|quit) (?:opening|closing|clicking|typing|writing|moving|dragging|scrolling|searching|looking|pressing|sending|deleting|filling|trying)\b(?!.*\b(?:and|then|instead)\b)(?!.*\b(?:so|that|too) (?:fast|quick|quickly|slow|slowly)$)",Options);
    internal static bool EndsTask(string words){
        string text=Plain(words);
        return text.Length<=90 && (Whole.IsMatch(text) || Doing.IsMatch(text) || Enough.IsMatch(text));
    }
    // "Stop that and open Notepad" ends the task, and the rest is a new request.
    internal static bool EndsTaskFirst(string words){
        var m=Regex.Match(words.Trim(),@"^(?<stop>(?:(?!\b(?:and|then)\b)[^.,;!])+?)(?:\s*[.,;!]\s*(?:and\s+)?(?:then\s+)?|\s+and(?:\s+then)?\s+|\s+then\s+)(?<rest>\S.*)$",Options);
        return m.Success && EndsTask(m.Groups["stop"].Value) && Regex.IsMatch(m.Groups["stop"].Value,@"\b(?:"+Ends+@")\b",Options);
    }
    internal static System.Collections.Generic.IEnumerable<char> FreeKeys(char[] keys,Func<char,bool> writes)=>System.Linq.Enumerable.Where(keys,k=>!writes(k));
    // Spoken while the microphone is on. "Stop listening" still ends everything.
    internal static bool MicrophoneOff(string words)=>
        Is(Plain(words),@"(?:turn|switch) (?:off )?(?:the |your |my )?(?:mic|microphone)(?: off)?|(?:mic|microphone) off") &&
        Regex.IsMatch(words,@"\boff\b",Options);
}
