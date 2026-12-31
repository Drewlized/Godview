using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>What is true about Godview at this moment. Answers about itself come from here, never from the model.</summary>
internal readonly record struct MeNow(bool Listening,bool Standby,bool KeepsListening,bool Online,bool NeedsAi,bool History,bool OnlineSees=false);

/// <summary>The questions a new person asks about Godview itself: does it listen, what does it cost, how do I stop it.
/// They are answered at once, also before the AI model is there. It only reads words and starts nothing. The whole sentence must be such a question.</summary>
internal static class AboutMe
{
    internal enum Topic{None,Hello,Name,Real,Press,Listens,Records,Sees,Offline,Stop,Quiet,Free,Setup,Questions,Typing}

    const RegexOptions Opt=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase;
    const string Listen="(?:listen(?:ing)?|hear(?:ing)?)(?: (?:to|in on))?(?: (?:me|us|everything|anything|my voice|everybody|people))?(?: (?:i|we) say)?";
    const string Always="(?:(?:always|still|actually|even|really|just|secretly|constantly) )*";
    const string When="(?: (?:now|right now|all the time|always|all day|to me|when i(?: am|m) not (?:talking|using (?:you|it))|if i want(?: to)?|when i want(?: to)?|at all|too|already|yet))*";
    // "You" is Godview. "It" and "this" are only while the person is new, because later they are what is on the screen.
    const string You="(?:you|god ?view)",New="(?:you|god ?view|it|this|this thing|this (?:app|program|assistant)|the (?:app|program|assistant))";
    const string Said="(?:me|us|everything|anything|my voice|what i (?:say|said)|my words|(?:the |my )?(?:recordings?|conversations?))(?: (?:that )?(?:i|we) say)?";
    static Regex R(string form)=>new("^(?:"+form+")$",Opt);

    static (Regex Form,Topic Topic)[] Forms(string me,string it)=>[
        (R($"(?:are|is|does|do) {me} {Always}(?:(?:recording|record|taping|tape)(?! my (?:screen|desktop|game))(?: {Said})?|(?:storing|store|saving|save|keeping|keep|sending|send) {Said})(?: (?:to (?:the )?(?:cloud|internet|somebody|someone|anyone|anybody)|anywhere|online))?{When}"),Topic.Records),
        (R($"(?:where (?:does|do|is|are)|who (?:hears|gets|can hear)) (?:my (?:voice|words)|what i say)(?: (?:go|sent|kept|saved|stored))?(?: to)?|is (?:my (?:voice|privacy)|what i say) (?:being )?(?:private|safe|recorded|saved|stored|sent anywhere|kept)(?: with {You})?|(?:is|are) my data (?:private|safe) with {You}|how (?:do|does|can|is|are) {me} (?:hear|hearing|know|understand|listen to) (?:me|my voice|what i(?: am|m)? say(?:ing)?)|(?:are|is) {You} (?:private|safe|safe to use|spyware)|(?:are|is) {me} (?:spying on|tracking) me|(?:do|does) {me} (?:spy on|track|spy) me|(?:i hope )?{me} (?:dont|doesnt|do not|does not|wont|will not) (?:spy on|track|record) me|i (?:dont|do not) want to be (?:recorded|tracked|spied on)"),Topic.Records),
        (R($"(?:do|does|can|will) {You} (?:still )?(?:(?:need|use|require|work without|run without|work with no) (?:the |an |any )?(?:internet|wifi|wi fi)(?: connection)?|(?:work|run) (?:offline|online|locally|on this pc))(?: (?:to work|too|at all))*|(?:are|is) {You} (?:working |running )?(?:online|offline|local|in the cloud|on the internet|connected to the internet)(?: or .{{1,30}})?|what (?:if|happens (?:if|when|without)) (?:i (?:have no|dont have|lose)|there is no|the) internet(?: goes out| is down)?"),Topic.Offline),
        (R($"(?:(?:are|is|does|do) )?{me} {Always}{Listen}{When}|(?:are|is|does|do) {me} {Always}(?:on|awake|active|turned on|switched on){When}(?: or .{{0,40}})?|when (?:are|do|is|does) {me} {Listen}"),Topic.Listens),
        (R($"(?:can|do|does|are|is|will) {me} {Always}(?:see|seeing|watch|watching|look at|looking at) (?:me|my (?:screen|desktop|pc|computer|face)|what i(?: am|m)? do(?:ing)?|everything(?: i do)?)(?: (?:on (?:my|the) screen|through (?:my|the) (?:camera|webcam)))?{When}|(?:are|is|do|does) {me} (?:using|use) my (?:camera|webcam){When}"),Topic.Sees),
        (R($"(?:(?:can you )?(?:tell|show) me )?(?:how (?:do|can|would|could|should) (?:i|we|you)(?: get to| make)?|how to|(?:is there|isnt there) (?:a|any|some) (?:way|button|key) (?:to|i can)|what (?:do|can|should) i (?:say|do|press) to|can i(?: just| also)?|am i able to|where (?:do|can) i) (?:turn|switch|shut|stop|make|get|quit|close|exit|disable|pause|deactivate|kill|interrupt) (?:off )?{it}(?: (?:off|stop|go away))?(?: (?:from )?(?:listen|record)(?:ing)?(?: to)?(?: me| to me)?)?(?: (?:or|and) (?:turn|switch|shut|stop|quit|close|mute|pause) {it}(?: off| down| listening)?)?{When}"
            +$"|(?:can|could|will|would) {it} (?:be (?:turned off|switched off|stopped|disabled)|stop(?: listening| talking)? (?:if|when|whenever) (?:i|we) (?:want|ask|say|say so|tell you)(?: (?:to|it|so|you to|me to))?)|what (?:if|happens (?:if|when)) i (?:say|tell you(?: to)?) (?:stop|quit|cancel|shut up)|(?:where(?:s| is) (?:the|your) off (?:button|switch))|how (?:do|can) (?:i|you) (?:stop|end|turn off) (?:listening|the (?:mic|microphone))|(?:do|does) {me} have an off (?:button|switch)"),Topic.Stop),
        (R($"(?:how (?:do|can|could) i|how to|can i|is there (?:a|any) way to|(?:tell|show) me how to) (?:(?:mute|silence|hush) {You}|(?:stop|keep) {You} (?:from )?(?:talking|speaking|reading (?:out loud|aloud|to me|everything))|make {You} (?:quiet|silent|shut up|stop talking)|get {You} to (?:be quiet|shut up|stop talking)|shut {You} up)|can {You} (?:be (?:quiet|silent)|stop talking) (?:if|when|whenever) i .{{2,30}}"),Topic.Quiet),
        (R($"(?:are|is|was) {me} (?:really |actually |completely |totally |all )?(?:free|paid|expensive)(?: (?:to use|of charge|for me|forever|or not|or paid))*(?: or (?:do|must|does|is|will) .{{0,30}})?|(?:how much|what) (?:do|does|is|are|will|would|did) {me}(?: going to)? (?:cost|charge)(?: me)?(?: (?:to use|a month|per month|monthly))*|how much (?:is|are) {me}|(?:do|does|will|is) {me} (?:cost|require|need|have|want|charge)(?: me)? (?:(?:a|any|some) )?(?:cost|price|money|anything|something|subscription|payment|credit card|card|monthly fee|fee)s?(?: (?:to use|a month))*"
            +$"|(?:is there|are there) (?:a|any) (?:cost|price|charge|fee|subscription|payment|catch|hidden costs?|fees)s?(?: (?:to|for) (?:use|using) {me})?|(?:do|must|will) i (?:have to|need to|get to)? ?(?:pay|buy|subscribe)(?: (?:for|to)(?: use)? {me}| (?:anything|something|money))*(?: to use {me})?"),Topic.Free),
        (R($"(?:do|does|will) {me} (?:need|require|want|use|have) (?:(?:a|an|any|some|my) )?(?:password|account|login|log in|sign in|sign up|email|e mail|registration|setup|set up|setting up|key)(?: (?:or|and|or a|or an) (?:password|account|login|setup|set up|email))*(?: (?:to work|to start|first|from me|for that))*|(?:do|must|should) i (?:have to |need to )?(?:need |make |create |have )?(?:sign up|sign in|log in|register|(?:an?|any) (?:account|password|login))(?: (?:first|to use {me}|for {me}|with {me}))*|(?:are|is) {You} (?:ready|set up|installed)(?: (?:now|yet|already|to use|to go))*|what (?:do|does) {me} need"),Topic.Setup),
        (R($"(?:do|must|should|why do|why must|why should) (?:i|you)(?: always| still| even)? ?(?:have to |need to |need me to )?(?:press|push|click|tap|hold|touch|activate|say)(?: (?:down )?(?:on )?(?:anything|something|a button|a key|the (?:mic|microphone|button|orb)|mic|{You}|your name|god ?view))?(?: (?:again|first|every time|each time|to talk|to start|to use {me}|all the time))*"
            +$"|(?:do|does) {me} need (?:me to (?:press|click|do|say|push|touch|activate) .{{1,20}}|to be (?:activated|turned on|started|woken up))(?: first)?|where(?:s| is) your (?:on )?(?:button|switch|mic|microphone|mic button|microphone button)|how (?:do|can|should) (?:i|you) (?:start|talk to|speak to|activate|wake|wake up|turn on|begin with|speak with|talk with|get started with) {me}(?: up| on)?(?: talking)?|(?:what|which) (?:button|key) do i (?:press|push|click)(?: to talk(?: to {me})?)?|why (?:do|does|are) {me} (?:keep |keep on )?(?:say|saying|ask|asking|telling|tell)(?: me)? (?:to )?(?:press|push|talk|speak|click)(?: to {me})?(?: (?:the )?(?:mic|microphone|button))?(?: again)?"
            +$"|(?:is there|do you have) a (?:wake word|special word|magic word)(?: .{{0,20}})?|how (?:do|does) {You} (?:really |actually )?work(?: (?:on|with) (?:windows|(?:my|this|a) (?:pc|computer|laptop)))?"),Topic.Press),
        (R($"(?:whats|what is|what was) (?:your|its) name(?: again)?|(?:do|does) {You} have a name|who (?:are|is) {You}(?: again| exactly)?|who am i (?:talking|speaking) to|what (?:are|is) {You}(?: exactly| called| about)?|whats god ?view(?: exactly)?|(?:are|is) {me} (?:a|an|the|my) (?:new )?(?:voice |ai |digital |desktop |windows |virtual )*(?:assistant|ai|app|program|helper)(?: (?:for|on) (?:windows|(?:my|the|this) (?:pc|computer)))?|what should i call you|introduce yourself"),Topic.Name),
        (R($"(?:are|is) {You} (?:a |an )?(?:real|human|person|robot|bot|machine|alive|computer|pretend)(?: (?:person|human|voice))?(?: or .{{1,30}})?"),Topic.Real),
        (R($"(?:can|could|may|should|am i allowed to) i (?:just )?(?:ask|talk to|speak to|speak with|talk with) {me}(?: (?:a |any |some )?(?:questions?|anything|something|stuff|things))?|(?:can|do|does|will|could) {me} (?:answer|take|understand) (?:my |any )?questions?|i (?:want|would like|need) to ask you (?:a question|something)|i(?:d| would) like to ask you (?:a question|something)|i have a question(?: for you)?|(?:can|may) i ask (?:you )?(?:a question|something)"),Topic.Questions),
        (R($"(?:(?:what|how) (?:if|about when)|and if) i (?:dont|do not|cant|cannot|can not) (?:want to |like to )?(?:speak|talk|use my voice|say (?:it|anything))(?: (?:out loud|aloud|to {me}))?|(?:can|could|may) i (?:also |just |rather )?(?:type|write)(?: (?:to {me}|instead|it|things|too|my (?:question|request)s?|to you instead))*|(?:where|how) (?:do|can) i (?:type|write)(?: (?:to {me}|instead|it))*|(?:do|must) i (?:have to |need to )?(?:talk|speak)(?: (?:to {me}|out loud|aloud))*|i (?:dont|do not) (?:want|like) to (?:talk|speak)(?: (?:out loud|aloud|to {me}))?|(?:do|does) {me} work without (?:a (?:mic|microphone)|my voice|talking|speaking)"),Topic.Typing)
    ];
    static readonly (Regex Form,Topic Topic)[] later=Forms(You,You),early=[..Forms(New,"(?:"+You+"|this thing|it|this(?= (?:(?:from )?listen|from record|record(?:ing)? (?:me|us|everything))))"),..Beginner()];
    // Right after the start these can only be about the start. Later they are about whatever is going on.
    static (Regex Form,Topic Topic)[] Beginner()=>[(R("(?:what (?:do|should|can) i (?:do|say) (?:now|first|next)|(?:so |and )?now what|what now|how (?:do|can|should) i (?:begin|start|get started|start talking)|where(?:s| is) the (?:mic|microphone|on)(?: button| switch)?)"),Topic.Press),
        (R("(?:is|was) (?:the |your )(?:mic|microphone) "+Always+"(?:on|off|open|live)"+When+"|why (?:does|is) (?:the |my |your )?(?:mic|microphone) (?:say )?(?:still )?on(?: .{0,40})?"),Topic.Listens),
        (R("(?:is|are) (?:this|it) (?:real|alive|a (?:real )?(?:person|human)|a robot)(?: or .{1,30})?"),Topic.Real)];

    const string Greet="(?:hello|hi|hiya|hey|hey there|hi there|hello there|good (?:morning|afternoon|evening|day)|greetings|yo|howdy)";
    static readonly Regex hello=R(Greet+"(?: "+You+")?"),meet=R("(?:"+Greet+" )?(?:"+You+" )?(?:nice|good|pleased|great) to meet you(?: "+You+")?"),
        // Something about the person that asks for nothing. Beside a hello, or when it is about beginning.
        about=R("i ?(?:m|am) (?:(?:just|a|bit|little|so|very|really|kind of|kinda|glad|your|ready|to|use|try|you|this|new|here|nervous|excited|cautious|happy|curious|user|owner|now|not sure (?:about|of) this|for this|re|are|about) ?)+"),
        begins=R("(?:i ?(?:m|am) (?:(?:just|very|so|really) )?(?:ready|new)(?: (?:now|here|to this|to use you|to go|for you|for this))?|lets (?:start|begin|get started|try this|do this)|i just (?:installed|got) you)"),
        // What people put before the real question. "Hey" and the name are already gone.
        before=new("^(?:(?:so|well|ok|okay|hey|hi|hello|hi there|hello there|um+|uh+|please|sorry|wait|and|but|just|excuse me|god ?view|orbit|quick question|tell me|can you tell me|could you tell me|i want to know|i wonder|first|oh|also)(?: if)? )+",Opt),
        after=new("(?: (?:please|god ?view|orbit|exactly|or what|or something|then|though|by the way|for me|really|anyway|or just pretending|again))+$",Opt);
    // "Turn yourself off" and "stop listening" are requests. They have their own ways and never come here.

    /// <param name="fresh">The person is new here and nothing else was asked yet.</param>
    internal static Topic Read(string text,bool fresh=false)
    {
        if(text.Length is 0 or >140 || text.IndexOfAny(['\n','"','“','”'])>=0 && !Regex.IsMatch(text,"[\"“](?:stop|on|off|press (?:the )?mic(?:rophone)?|quit|cancel)[.,]?[\"”]",Opt))return Topic.None;
        // Every sentence has to be about Godview. One that asks for something else makes the whole a request.
        var parts=Regex.Split(text.Trim(),@"(?<=[.!?])\s+");
        if(parts.Length>4)return Topic.None;
        var found=Topic.None;
        for(int i=0;i<parts.Length;i++){
            string q=Plain(parts[i]);
            if(q.Length==0)continue;
            var one=!fresh && !hello.IsMatch(q) && !meet.IsMatch(q) && !Names(q,parts[i])?Topic.None:Sentence(q,fresh,found==Topic.Hello);
            if(one==Topic.None){
                // "Is this listening? I don't want to be recorded." A remark beside the question changes nothing.
                if(found!=Topic.None && (Remark.IsMatch(q) || q=="godview" || q.StartsWith("i ") && Known(q)))continue;
                return Topic.None;
            }
            // The question counts, not the hello before it. Whether it records is the bigger worry than whether it is on.
            if(found is Topic.None or Topic.Hello || one==Topic.Records && found==Topic.Listens)found=one;
            else if(one!=Topic.Hello && one!=found && !(one==Topic.Listens && found==Topic.Records))return Topic.None; // Two questions at once are for the model.
        }
        return found;
    }
    // Later a shop or a form can be in front. "Do I have to pay?" is about that, so the sentence has to name Godview or the microphone.
    // In "is there a fee, Godview?" it is only spoken to.
    static bool Names(string q,string raw){
        string p=before.Replace(q,"");
        if(Regex.IsMatch(raw,@",\s*(?:god ?view|orbit)\W*$",Opt))p=Regex.Replace(p," (?:god ?view|orbit)$","");
        return Regex.IsMatch(p,@"\b(?:you|your|god ?view|mic|microphone)\b",Opt);
    }
    static readonly Regex Remark=R("i(?:m| am) (?:(?:a|bit|little|just|very|so|not|really|quite|on|budget|conscious|nervous|curious|careful|worried|cautious|new|asking|old|confused|sure|ready) ?)+|i (?:dont|do not) (?:want|like|need) (?:any |the |to pay |a )?(?:noise|subscriptions?|surprises|bills?|that|anything|money)?|or (?:just |only )?(?:pretending|not)|just (?:asking|checking|curious|wondering)|(?:thanks|thank you|please|okay|ok)|i want to be sure");
    static Topic Sentence(string q,bool fresh,bool greeted){
        if(hello.IsMatch(q) || meet.IsMatch(q))return Topic.Hello;
        string p=after.Replace(before.Replace(q,""),"");
        greeted|=Regex.IsMatch(q,"^"+Greet+@"\b",Opt);
        if(fresh && greeted && Regex.IsMatch(p,@"^i ?(?:m|am) (?:the|a|an|your|one of) (?!.*\b(?:and|but|who|can|need|want|looking)\b)\w+(?: \w+){0,4}$",Opt))return Topic.Hello;
        if(fresh && (begins.IsMatch(p) || about.IsMatch(p) && greeted))return Topic.Hello;
        // "Godview" at the end can be the one spoken to, or part of the question.
        foreach(var (form,topic) in fresh?early:later)if(form.IsMatch(p) || form.IsMatch(before.Replace(q,"")))return topic;
        // "What's your name and what do you do?" Both halves have to be such a question.
        if(Regex.Match(p,"^(.+?) and (?=(?:what|how|are|do|does|is|can|who|why)\\b)(.+)$") is {Success:true} two && Sentence(two.Groups[1].Value,fresh,false) is var one and not (Topic.None or Topic.Hello)){
            var other=Sentence(two.Groups[2].Value,fresh,false);
            if(other==one && one!=Topic.None || one==Topic.Name && (other==Topic.Real || AbilityQuestion.Read(two.Groups[2].Value,false)!=null))return one;
        }
        return Loosely(before.Replace(q,""),fresh);
    }

    // ---- The same questions in any other words. Every word has to be a small one or one of the subject, so nothing else can be meant.
    const string Small="i|you|we|me|us|my|your|it|its|this|that|thing|god|view|godview|a|an|the|is|are|am|do|does|can|could|will|would|should|must|have|has|need|needs|get|to|for|of|in|on|off|with|by|from|at|when|while|if|or|and|any|some|no|not|dont|there|here|how|what|which|why|who|where|whether|all|always|ever|still|really|actually|just|only|also|too|now|right|today|every|everything|anything|something|time|say|talk|talking|speak|speaking|use|using|work|works|done|finished|new|be|being|been|version|service|voice|activation|program|app|assistant|ai|pc|computer|windows|know|want|like|way|much|many|first|later|month|year|people|before|after|please|sure|main|as|well|out|about|understand";
    static readonly (Regex Word,Topic Topic)[] subjects=[
        (R("free|costs?|pay|paying|paid|price|prices|subscription|charges?|fees?|trial|expensive|buy|credit|card"),Topic.Free),
        (R("password|account|login|log|sign|email|register|registration"),Topic.Setup),
        (R("records?|recording|saves?|saving|stores?|storing|keeps?|keeping|sends?|sending|cloud|spy|spying|tracks?|tracking|private|privacy|data|conversations?|words|sound|audio|microphone|mic"),Topic.Records),
        (R("internet|offline|online"),Topic.Offline),
        (R("listens?|listening|hears?|hearing"),Topic.Listens),
        (R("stop|disable|quit|shut|deactivate|close|turn|switch"),Topic.Stop),
        (R("press|click|push|button|key|activate|start|wake|begin"),Topic.Press),
        (R("ask|asking|questions?"),Topic.Questions)];
    static readonly Regex small=R(Small);
    static bool Known(string q)=>q.Split(' ').All(w=>small.IsMatch(w) || subjects.Any(s=>s.Word.IsMatch(w)));
    static Topic Loosely(string q,bool fresh){
        q=Regex.Replace(q,@"^(?:(?:can|could|would) you )?(?:please )?(?:tell me|explain(?: to me)?) (?=how |what |why |if |whether |when |where )(?:if |whether )?","");
        // "Do you listen when I'm gaming?" What the person does then changes nothing.
        if(Regex.Match(q,"^(.{8,}?) (?:when|while|if) i (?!.*\\b(?:and|then)\\b).{1,40}$") is {Success:true} then && !q.StartsWith("what"))q=then.Groups[1].Value;
        // "Can you stop recording?" asks for it. "Did you save it?" is about what was done.
        if(!Regex.IsMatch(q,"^(?:how|what|which|why|who|where|when|is|are|do|does|can i|could i|should i|must i|will i|you|god ?view|it|this) ") || Regex.IsMatch(q,"^(?:you|god ?view|it|this) (?!(?:is|are|do|does|dont|doesnt)\\b)") || !Known(q))return Topic.None;
        bool named=Regex.IsMatch(q,@"\b(?:you|your|god ?view)\b"),near=fresh && Regex.IsMatch(q,@"\b(?:it|this)\b|^(?:is|are) there\b|^how much\b");
        if(!named && !near)return Topic.None;
        var words=q.Split(' ');
        var about=subjects.Where(s=>words.Any(w=>s.Word.IsMatch(w))).Select(s=>s.Topic).ToHashSet();
        bool how=Regex.IsMatch(q,"^(?:how (?:do|can|could|should) (?:i|we)|how to|where (?:do|can) i|is there (?:a|any) (?:way|button|key)|can i|could i|what do i|which)\\b");
        // Who does it: "do you save my words", not "how do I save this".
        bool mine=Regex.IsMatch(q,@"\b(?:do|does|are|is|when|if|what|that|you) (?:always |ever |really |still |just |only )?(?:you|god ?view|it|this (?:thing|app|program|assistant))\b") || Regex.IsMatch(q,@"\bmy (?:voice|words|conversations?|data|privacy)\b") && named;
        bool off=how && Regex.IsMatch(q,@"\b(?:stop|disable|quit|shut|deactivate|close)\b|\b(?:turn|switch)\b.*\boff\b");
        if(about.Contains(Topic.Stop)){
            if(!off || !named && !Regex.IsMatch(q,@"\b(?:turn|switch|shut|disable|deactivate)\b") || about.Overlaps([Topic.Free,Topic.Setup,Topic.Questions]) || Regex.IsMatch(q,@"\b(?:sound|audio|internet|my (?!voice))|\b(?:the|my|a) (?:computer|pc|windows|program|app)\b"))return Topic.None;
            return Topic.Stop;
        }
        if(about.Contains(Topic.Records) && about.Contains(Topic.Listens))about.Remove(Topic.Listens);
        if(about.Contains(Topic.Press) && about.Contains(Topic.Questions))about.Remove(Topic.Questions);
        if(about.Count==0)return named && Regex.IsMatch(q,"^how (?:do |does )?(?:you|god ?view) (?:really |actually )?works?\\b")?Topic.Press:Topic.None;
        if(about.Count>1)return Topic.None; // Two different things are for the AI model.
        return about.First() switch{
            Topic.Free=>how && !q.StartsWith("is ") || q.StartsWith("why")?Topic.None:Topic.Free,
            Topic.Setup=>Regex.IsMatch(q,@"\bmy (?:password|account|login|email)\b") || how?Topic.None:Topic.Setup,
            Topic.Records=>mine && !how?Topic.Records:Topic.None,
            Topic.Offline=>mine && named && !how?Topic.Offline:Topic.None,
            Topic.Listens=>mine && !how?Topic.Listens:Topic.None,
            Topic.Press=>named && Regex.IsMatch(q,@"\b(?:i|to talk|to start)\b")?Topic.Press:Topic.None,
            Topic.Questions=>!named || !Regex.IsMatch(q,@"\bi\b.*\bask\b.*\byou")?Topic.None:how && q.StartsWith("how")?Topic.Press:Topic.Questions,
            _=>Topic.None
        };
    }
    static string Plain(string s)=>Regex.Replace(Regex.Replace(Regex.Replace(s.ToLowerInvariant().Replace("’","").Replace("'",""),@"[^\p{L}\p{N}]+"," ")," +"," ").Trim(),@"\bim\b","i am");

    /// <summary>How to write instead of talking. Said wherever the microphone can't be used.</summary>
    internal const string Type="To type, click my icon near the clock.";
    const string Off="Say “stop listening” to turn the microphone off.";
    internal static string Answer(Topic about,MeNow me)=>about switch{
        Topic.Hello=>"Hello! Tell me what to do, like “open Chrome” or “set a timer for five minutes”. “What can you do?” shows more.",
        Topic.Name=>"I’m Godview, an assistant for this PC. You say what you want, and I open, click, type or answer it.",
        Topic.Real=>"I’m a program, not a person. I run on this PC and do what you say.",
        Topic.Questions=>me.NeedsAi?"Yes, once my AI model is set up. Simple things work now, like “what’s 15% of 80”.":"Yes. Just ask.",
        Topic.Press=>(me.Listening?"The microphone is on, so just talk. ":me.KeepsListening?"Press the microphone once, then just talk. ":"Press the microphone each time you want to talk. ")+(me.KeepsListening || me.Listening?"It stays on until you say “stop listening”.":"It turns off after your request."),
        Topic.Listens=>On(me),
        Topic.Records=>On(me)+" I turn your voice into words on this PC and don’t keep the sound. Of what you say, I keep only what you ask me to remember."+(me.History?" Your task history is on, so I also keep your requests on this PC.":"")+(me.Online?" You turned on an online AI, so what you ask can go to that service"+(me.OnlineSees?", and so can the window you ask about.":"."):""),
        Topic.Offline=>"I work on this PC without the internet. I need it only to look things up and to download my files."+(me.Online?" The online AI you turned on needs it too.":""),
        Topic.Sees=>"I look at your screen when you ask for something and while the microphone is on. I save no pictures. The camera waits until you ask."+(me.OnlineSees?" The online AI you turned on can get a picture of the window you ask about.":""),
        Topic.Stop=>"“Stop” ends what I’m doing. “Stop listening” turns the microphone off. “Quit Godview” closes me.",
        Topic.Quiet=>"Say “mute yourself” and I only write my answers. “Stop” ends what I’m saying now.",
        Topic.Free=>"You pay nothing to use me, and I need no account."+(me.Online?" The online AI you turned on may charge you.":""),
        Topic.Setup=>me.NeedsAi?"No password and no account. I only need my AI model, which I download once.":"No password and no account. I’m ready.",
        Topic.Typing=>"You can type to me too. Click my icon near the clock and write there.",
        _=>""
    };
    static string On(MeNow me)=>me.Standby?"The microphone is on, but I only wait for “Godview, wake up”. "+Off:me.Listening?"The microphone is on right now. "+Off:"No. The microphone is off until you turn it on.";
}
