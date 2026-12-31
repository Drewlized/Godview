using System.Text.RegularExpressions;
namespace DrewOrbit;

// Every whole way of saying "stop". The entire utterance must be one, so "stop the music",
// "stop watching" and "how do I stop a download" keep their own meaning.
internal static class StopRequest{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Lead=@"(?:(?:god ?view|no+|nope|wait|hold on|hang on|hey|hi|oh|ah|uh|um|whoa|woah|wow|okay|ok|alright|all right|right|well|so|god|please|just|actually|sorry|now|then|and|i said(?: to)?|i told you to|i (?:want|need) you to|i (?:d|would) like you(?: to)?|that s enough|that is enough|you (?:can|should|need to|have to)|(?:can|could|will|would) you) )*";
    const string Tail=@"(?: (?:now|right now|right away|already|immediately|at once|please|thanks|thank you))*";
    const string Object=@"(?: (?:it|that|this|there|right there|here|right here|everything|anything|all of (?:it|that|this)|(?:what|whatever) (?:you re|youre|you are|it is you re) doing(?: there)?|(?:doing|trying) (?:it|that|this|so|everything|anything|things)|(?:the|this|that|your|my) (?:task|action|request|current task|last request)|current (?:task|action)|(?:working|acting)(?: on (?:it|that|this))?|(?:clicking|scrolling|typing|moving)(?: (?:it|that|this|things|around|the mouse|my mouse|the pointer|the cursor))?))?";
    // "Stop Godview" is also what the tray menu says.
    const string Self=@"(?: (?:it|that|this))? (?:drew )?(?:god ?view|orbit)";
    const string Stop=@"(?:(?<verb>stop|halt|abort|cancel)(?:"+Self+"|"+Object+@")|quit it|quit (?:doing )?that|cut (?:it|that) out|knock (?:it|that) off)";
    static readonly Regex Whole=new("^"+Lead+Stop+Tail+"(?: "+Lead+Stop+Tail+")*$",Opt);
    static readonly Regex Plenty=new("^"+Lead+@"(?:that s (?:quite |more than |about )?enough|that is (?:quite |more than )?enough|that ll do|that will do|that s plenty|enough|no more|whoa|woah)(?: of (?:that|this|it))?"+Tail+"$",Opt);
    // "Kill it" can also mean an app, so these only count while something is running.
    static readonly Regex Ends=new("^"+Lead+@"(?:(?:kill|end|drop|scrap|scratch) (?:it|that|this|(?:the|this|that|your|current|the current) (?:task|action|request|job))|call (?:it|that|this|the task) off|call off (?:it|that|this|the task))"+Tail+"$",Opt);
    static string Words(string text)=>Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
    static bool Asks(string text)=>text.TrimEnd().EndsWith('?') && !Regex.IsMatch(Words(text),@"^(?:(?:please|okay|ok|hey) )*(?:can|could|will|would) you ");

    internal static bool Is(string text)=>text.Length<=120 && !Asks(text) && Whole.IsMatch(Words(text));
    // Only an explicit verb in a whole task interruption can hold pending input
    // through a noisy partial. A mention or a media request is not enough.
    internal static string InterruptVerb(string text)=>text.Length<=120 && !Asks(text)
        ?Whole.Match(Words(text)).Groups["verb"].Value:"";
    // Ends what is running. With nothing running these are only remarks.
    internal static bool Enough(string text)=>text.Length<=80 && !Asks(text) && (Plenty.IsMatch(Words(text)) || Ends.IsMatch(Words(text)));
}
