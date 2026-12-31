using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Somebody tells something, or asks for something. The quick rules know a request by its words, and a remark has the same ones:
/// "the volume is up", "I have a two hour timer", "I got an email from Tom". Something is only asked for with a question, an order,
/// or a wish ("I need", "I'd like", "it should be"). A thing alone, such as "weather in Oslo", is a request too. All quick rules ask here first.
/// </summary>
internal static class Told
{
    const RegexOptions Opt=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase;
    const string Ask="what|what's|whats|who|who's|when|when's|where|where's|which|how|how's|why|is|are|am|do|does|did|can|could|will|would|should|shall|may|might|has|any",
        Order="add|put|set|turn|make|remove|delete|erase|take|cross|play|skip|open|show|tell|give|check|find|get|let|change|switch|go|start|stop|pause|raise|lower|increase|decrease|mute|unmute|read|list|look|search|remind|wake|clear|empty|write|note|save|schedule|book|create|cancel|flip|roll|toss|move|jump|bring|use|keep|call|pick|choose|include|convert|spell|google|name|say|speak|help|assist|lets",
        Is="is|are|was|were|has|have|had|got|gets|does|did|went|goes|came|comes|likes?|loves?|hates?|knows?|knew|said|says|told|tells|sent|sends|gave|gives|took|leaves|(?<!\bthe )left|arrived|arrives|starts|started|ended|ends|looks|sounds|seems|feels|felt|became|costs|works|worked|helps|woke|rang|plays|played|makes|made|keeps|kept|sucks|rocks|closed|opened|closes|opens|fell|rose|stopped|stops|i'm|i've|it's|that's|he's|she's|they're|we're|isn't|aren't|wasn't|weren't|hasn't|haven't|doesn't|didn't|won't|can't|(?:would|will) be";
    static readonly Regex Start=new(@"^(?:(?:hey|hi|hello|ok|okay|so|well|um+|uh+|oh|and|but|now|please|just|actually|godview|computer|thanks|thank you|yes|yeah|no|about|roughly|exactly|approximately|sorry|anyway|first of all|by the way|honestly|hmm+|[\p{L}]+(?=, but )|(?:tomorrow|today|tonight)(?=,? (?:i|we)\b))[, ]+)+",Opt);
    static readonly Regex Question=new($@"^(?:{Ask}|have (?:i|we|you)|got any|heard any|tell|anything|something)\b|(?:,|\band|\bbut|\bso) (?:then )?(?:{Ask})\b|\b(?:is|are|was|be|in|on|at|for|has|says) (?:what|which|how)\b|^(?:check|see|find out|know|wondering) ",Opt);
    // "I like the volume at 20" isn't a wish, "I'd like the volume at 20" is.
    static readonly Regex Wish=new(@"^(?:i|we)(?:(?:'d| would|'ll| will|'m| am|'re| are|'ve| have) )?(?: ?(?:really|just|also|still|only|no longer|kind of|kinda|sort of|always|now|badly|desperately|urgently|sure) )* ?(?:need|needs|want|wants|wanna|wish|needing|wanting|looking|trying|wondering|wonder|curious|unsure|not sure|gotta|got to|have to|has to|had better|must|should|shall|forgot|forget|(?:can't|cannot|can not|don't|do not) (?:remember|know|hear|find|recall|see|need)|request|require|demand|insist|could use|choose|pick|in (?:the mood|need of)|dying to|eager to|interested in)\b|^(?:i|we)(?:'d| would) (?:(?:really|just|also|kind of|very much) )*(?:like|love|prefer|appreciate|enjoy|rather|be (?:happy|glad|grateful))\b",Opt);
    static readonly Regex Later=new($@"\b(?:please|kindly|(?:can|could|would|will) (?:you|we)|let's|need to be|needs? (?:to|a|an|the|more|some|\w+ing)|should|must|ought to|has to|have to|had better|is to be|would be (?:\w+ )?(?:nice|great|good|ideal|perfect|best|fine|lovely|helpful|cool|awesome)|belongs?|too (?:loud|quiet|low|high|soft|faint|noisy)|(?:not|isn't) loud enough|is the (?:length|setting|time) for)\b|\b(?:what|who|which one) is it$|\b(?:is|are) (?:when|where|how \w+|who)$|\b(?:and|so) (?:(?:i|we) )?(?:want|need|'d like)\b|\b(?:somewhere|anywhere)\b|(?:,|\band|\bso|\bthen|\bnow|[.;:]) (?:(?:please|just|then|also|now|go ahead and|so) )*(?:{Order})\b",Opt);
    // "The reminders I have", "the movies that are playing": what comes behind the thing only says which one.
    static readonly Regex Which=new(@"(?<=\S )(?:(?:that|which|who) (?:i |we |you )?|i |we )(?:is|are|was|were|has|have|had|got|'ve|put|made|added|need|want|like|wrote|set|did|bought|do|plan|keep|kept|am|'m)\b|(?<=\S )(?:i've|i'm|we've|we're|that's|that're)\b",Opt);
    static readonly Regex Somebody=new(@"^(?:i|i'm|i've|we|we're|we've|you|you're|you've|he|he's|she|she's|they|they're|it|it's|that's|there|there's|here's|got|had|gotten|received|went|been|saw|heard|looking at|somebody|someone|everybody|everyone|nobody|nothing)\b",Opt);
    static readonly Regex Thing=new($@"^(?!(?:{Order}|{Ask}|snap|snooze|dim|grab|take|see|know|guess|suppose|make sure|be sure|ensure|have|display|view|hear|listen|watch|pull|recite|run|repeat|alert|notify|ring|if|whether|everything|all)\b)(?:[\p{{L}}\d'’&.-]+ ){{1,7}}?(?:{Is})\b",Opt);

    /// <summary>True for a remark. Nothing may be started, changed or opened for it by the quick rules.</summary>
    internal static bool Only(string said)
    {
        string s=Regex.Replace(said.Trim().Replace('’','\''),@"\s+"," ").TrimEnd('.','!',' ');
        if(s.Length is 0 or >300 || s.EndsWith('?') && !Wants.IsMatch(s))return false;
        if(Joking.IsMatch(s))return true;
        s=Start.Replace(s,"");
        if(Wants.IsMatch(s))return true;
        if(Others.IsMatch(s))return true;
        if(Knows.IsMatch(s))return !Later.IsMatch(s);
        if(Question.IsMatch(s) || Wish.IsMatch(s) || Later.IsMatch(s))return false;
        return Somebody.IsMatch(s) || Thing.IsMatch(Which.Replace(s,""));
    }
    // "Just a joke" is no wish for one.
    static readonly Regex Joking=new(@"^(?:(?:oh|sorry|relax|hey)[, ]+)*(?:(?:it|that|this)(?:'s| is| was) )?(?:just|only) (?:a|another|some) (?:\w+ )?(?:jokes?|song|movie|game|dream|reminder|copy|video|post)$",Opt);
    // "I know what's on my calendar", "I like what you play": the question isn't asked.
    static readonly Regex Knows=new(@"^(?:i|we|he|she|they|everyone|everybody|you) (?:(?:already|really|just|also|do|did|now|still|always) )*(?:know|knew|knows|saw|see|heard|like|liked|love|loved|hate|hated|remember|found out|told|asked|understand|understood|read|noticed|figured out|get|got)\b",Opt);
    // "You'll have to take the next train", "they must take the train": what somebody else has to do.
    static readonly Regex Others=new(@"^(?:you|he|she|they)(?:'ll| will|'d| would)? (?:have to|has to|must|need to|needs to|had better|ought to) (?:wait|take|go|get|catch|leave|drive|walk|see|learn|think|talk|ask|be|have|pay|buy|watch|work)\b",Opt);
    // The person wants to tell or give something, not to hear it. And "do you like the weather" asks for an opinion.
    static readonly Regex Wants=new(@"\b(?:tell|give|show|read|sing|play|send|teach|offer) you\b|\b(?:tell|show|give|read|sing) (?:him|her|them|my \w+|everyone|everybody|people|the (?:kids|class|team|children|guests)) (?:a|an|the|some|my|about)\b|^(?:do|did|don't|would|does|are|is|were) (?:you|he|she|they|we) (?:(?:really|also|still|even) )*(?:like|love|hate|enjoy|enjoying|liking|prefer)\b(?! to\b)|^i (?:(?:can|could|will|should|might|may|must) )?(?:tell|told|give|gave) (?:a|an|the|some)\b",Opt);
}
