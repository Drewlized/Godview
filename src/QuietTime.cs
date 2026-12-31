using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// One rule for a game or film that fills the screen and for a call: what may show, speak and come to the front then.
/// What lies on the full screen itself is decided in FullScreen, and room on the graphics card in CardRoom.
/// </summary>
internal static class QuietTime
{
    /// <summary>Full: a game or film fills the display the person works on. The two wishes are settings. Aloud: this request asks for sound.</summary>
    internal readonly record struct State(bool Full=false,bool Call=false,bool TextInFull=false,bool TextInCalls=true,bool Aloud=false);

    /// <summary>An answer is only written.</summary>
    internal static bool Written(State s)=>!s.Aloud && (s.Call && s.TextInCalls || s.Full && s.TextInFull);
    /// <summary>A line nobody asked for, such as "still working on it".</summary>
    internal static bool Fills(State s)=>!s.Full && !Written(s with{Aloud=false});
    /// <summary>GODVIEW's own window takes the keyboard. In a full-screen game that would put the game away, so only somebody who opens the menu gets it.</summary>
    internal static bool Focus(State s,bool menu)=>menu || !s.Full;
    /// <summary>Something that was planned for later opens a window now. In a full-screen game it waits.</summary>
    internal static bool Opens(State s,bool front)=>!front || !s.Full;

    internal readonly record struct Wish(bool Quiet,bool Calls,bool Full);
    const RegexOptions Plain=RegexOptions.CultureInvariant;
    const string Call="(?:(?!(?:game|movie|film)\\b)(?:[\\p{L}]+ )?(?:calls?|meetings?)|the phone)",
        Full="(?:(?:video ?|computer |pc |full ?screen )?games?|gaming|gameplay|game ?play|match(?:es)?|presenting|(?:a )?presentations?|slide ?shows?|(?:movies?|films?|shows?|videos?|full ?screen)(?: time)?|"+
            "(?:playing|play|streaming|stream)(?! (?:.* )?(?:music|songs?|guitar|piano|drums|sounds?)\\b)(?: [\\p{L}']+){0,4}|(?:watching|watch)(?: [\\p{L}']+){0,4}|(?:movies?|films?|games?|shows?|videos?) (?:are |is )?(?:in )?(?:full ?screen|on|running|playing))";
    const string Me="(?:(?:i ?'?m|i am|im|i|we ?'?re|we are|were|we|there ?'?s|there is) )?(?:still |busy |currently |having |have |on |in )*(?:(?:a|an|the|my|any|some|all|every|one of my) )*";
    const string When="(?:even )?(?:during|in|on|while|when|whenever|if|as long as|every time|for|over) ";
    const string Quiet="(?:(?:please )?(?:you should |i want you to |you have to |you must |can you )?(?:(?:stay|be|keep|remain|go) (?:quiet|silent|muted)|quiet|silence|shut up|hush|mute yourself|keep it down|(?:just |only )?(?:answer|reply|respond|write|talk)(?: to)?(?: me)?(?: back)?(?: only| just)? (?:in|with|by|as) (?:text|writing|written)(?: only)?|(?:just |only )?(?:show|write)(?: me)? (?:the |your )?(?:answers?|repl(?:y|ies))(?: in text)?)|"+
        "(?:(?:you )?(?:don't|dont|do not|never|shouldn't|should not|stop|quit|no|no more|i don't want you to|i dont want you to) (?:ever )?(?:talk|speak|talking|speaking|say|saying|read|reading|answer|answering|voice|spoken|make|making|interrupt|interrupting)(?: (?:to me|at me|me|things|anything|a word|sounds?|noises?|answers?|repl(?:y|ies)|out loud|aloud|over it))*))";
    const string Loud="(?:(?:(?:you )?(?:don't|dont|do not) (?:have|need) to (?:be|stay|keep) (?:quiet|silent)|no need to (?:be|stay|keep) (?:quiet|silent)|(?:stop|quit) (?:being|staying) (?:quiet|silent)|let me hear (?:you|your voice)(?: again)?)|(?:please )?(?:you (?:can|may|should)(?: still| always)? |feel free to |it's (?:ok|okay|fine) to |its (?:ok|okay|fine) to |it's (?:ok|okay|fine) if you |i want you to |i still want you to )?(?:still |always |just )?(?:(?:talk|speak)(?: up)?(?: to me)?(?: again)?|use your voice|(?:answer|reply)(?: me)? (?:out loud|aloud|with (?:your |a )?voice)|(?:read|say) (?:the |your )?(?:answers?|repl(?:y|ies)) (?:out loud|aloud))(?: again)?)";
    static readonly Regex tail=new("^"+When+Me+"(?<a>"+Call+"|"+Full+")(?:(?:,| and| or| and in| or in| and during| or during| and on)? (?:(?:in|on|during|while|a|my|the|i'm|i am) )*(?<b>"+Call+"|"+Full+"))?$",Plain);
    static readonly Regex call=new("^"+Call+"$",Plain),quiet=new("^"+Quiet+"$",Plain),loud=new("^"+Loud+"$",Plain);

    /// <summary>"Stay quiet during calls", "don't talk while I'm gaming", "when I'm watching a movie, answer in text", "you can talk in games".</summary>
    internal static Wish? Change(string words)
    {
        if(words.Length>160 || words.TrimEnd().EndsWith('?'))return null;
        string s=Regex.Replace(words.ToLowerInvariant().Replace('’','\''),@"[^\p{L}']+"," ",Plain).Trim();
        s=Regex.Replace(s,"^(?:(?:hey|okay|ok|please|godview|orbit|actually|just|so|and|from now on|also) )+|(?: (?:please|again|from now on|anymore|any more|too|okay|ok|thanks|thank you))+$","",Plain);
        s=Regex.Replace(s," please(?= )","",Plain);
        foreach(Match m in Regex.Matches(s,"\\b"+When,Plain)){
            // The occasion at the end, or at the beginning.
            if(m.Index>0 && Read(s[..(m.Index-1)],s[m.Index..]) is {} last)return last;
        }
        if(Regex.IsMatch(s,"^"+When,Plain))
            for(int at=s.IndexOf(' ');at>0;at=s.IndexOf(' ',at+1))if(Read(s[(at+1)..],s[..at]) is {} first)return first;
        return null;
        static Wish? Read(string what,string when)
        {
            bool? still=quiet.IsMatch(what)?true:loud.IsMatch(what)?false:null;
            if(still is not {} on || tail.Match(when) is not {Success:true} t)return null;
            string a=t.Groups["a"].Value,b=t.Groups["b"].Value;
            bool calls=call.IsMatch(a) || b!="" && call.IsMatch(b);
            return new(on,calls,!call.IsMatch(a) || b!="" && !call.IsMatch(b));
        }
    }
    /// <summary>What is said about a change.</summary>
    internal static string Says(Wish w)=>w switch{
        {Quiet:true,Full:false}=>"Okay. During a call I’ll answer in text.",
        {Quiet:true,Calls:false}=>"Okay. While a game or film fills the screen, I’ll answer in text. Some games hide it until you leave them.",
        {Quiet:true}=>"Okay. During a call, and while a game or film fills the screen, I’ll answer in text.",
        {Full:false}=>"Okay. I’ll talk during calls too.",
        {Calls:false}=>"Okay. I’ll talk during games and films too.",
        _=>"Okay. I’ll talk during calls, games and films too."};
}
