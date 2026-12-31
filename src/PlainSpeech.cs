using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace DrewOrbit;

// People talk around a request: "I'm bored, so, uh, go to, go to YouTube, man". The fixed rules only know the
// request itself. This finds it, and only when what is left is a complete, harmless request that they know.
// Everything else stays as it was said. Dictated and quoted text is never touched, and neither is a sentence
// that says not to, reports someone else's words, asks something, or puts it off until later.
internal static class PlainSpeech{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static bool Is(string s,string p)=>Regex.IsMatch(s,p,Opt);
    static string Swap(string s,string p,string to)=>Regex.Replace(s,p,to,Opt);
    static string Ends(string s)=>s.Trim(' ',',','.','!','?',';',':','\u2026','\u2014','\u2013','-');
    static string[] Words(string s)=>Swap(s.ToLowerInvariant(),@"[^\p{L}\p{N}'%]+"," ").Split(' ',StringSplitOptions.RemoveEmptyEntries);

    /// <param name="name">The exact name of an app or website the rules can open, or null.</param>
    /// <returns>The requests to run, in order, or null to leave the words as they are.</returns>
    internal static string[]? Read(string said,Func<string,string?> name){
        string text=said.Trim().Replace('\u2019','\'');
        if(text.Length is 0 or >300 || text.IndexOfAny(['"','\u201c','\u201d','\r','\n','\0'])>=0)return null;
        if(Content(text))return null;
        text=Restart(text,name);
        if(Whole(text,name) is {} whole){
            // "A lot" is more than the ordinary step. HowMuch knows by how much.
            if(whole is "turn the volume up" or "turn the volume down" && Regex.IsMatch(text,@"\b(?:lots?|bunch|much|way|loads|tons)\b(?! too\b)",Opt) && !Regex.IsMatch(text,@"\btoo\b",Opt))whole+=" a lot";
            return Changed(whole,said);
        }
        if(Chain(text,name) is {} chain)return chain;
        if(Around(text,name) is {} inside)return [inside];
        return Changed(null,said,text);
    }
    // Talk that asks nothing of the computer. It still gets an answer, but no model may turn it into an action.
    const string Thing=@"(?:front |back |car |bathroom |bedroom |garage )?(?:door|doors|oven|stove|fridge|freezer|garage|gate|curtains?|blinds|faucet|sink|remote|dishes|trash|ketchup|salt|eyes|mouth|book|hand|hands|jacket|shoes)";
    static readonly Regex Remarks=new("^(?:"+Filler+@"[\s,.!?]+)*(?:"+
        @"(?:(?:can|could|would|will) you )?(?:please )?(?:open|close|shut|lock|turn (?:on|off)|pass(?: me)?|hand(?: me)?|grab|bring me|give me|hold) (?:the|your|my|that|this|his|her) "+Thing+@"\b(?: (?:for me|please|now|real quick))*(?:[,.!?].*| and say .*)?$|"+
        @"(?:tell|ask) (?:him|her|them|mom|dad|everyone)\b.*$|go (?:back )?to (?:your|his|her) (?:room|bed)\b.*$|hey \w+, (?:come|look|check this|guess)\b.*$|"+
        @"i (?:really |just |kind of )?(?:love|hate|like) (?:how|it when|when|that)\b.*$|(?:i|we|he|she|they) might\b.*$|you already (?:opened|closed|did|said|told|muted|played|searched)\b.*$|"+
        @"(?:that|this) was (?:a |an |so |really )?(?:nice|good|great|funny|cool|weird|fast|slow|crazy|awesome)\b.*$|in the (?:video|song|movie|show|game|tutorial|book),? (?:he|she|they|it)\b.*$|"+
        @"(?:no[, ]+)*i(?:'m not| wasn't| was not| am not| was| am|'m) (?:talking|speaking) (?:to|with)\b.*$|not now\b.*$|(?:thank you|thanks|perfect|great)[,. ]+that's (?:all|it|everything)$|"+
        @"the (?:volume|sound|brightness|screen) is (?:perfect|fine|good|great|okay|ok|just right)\b.*$|(?!(?:the |my )?(?:mouse|pointer|cursor|video|text|screen|sound|volume)\b)(?:my |the )?\w+ is (?:so|really|pretty|super) (?:slow|fast|annoying|cool|good|nice|weird|funny|crazy)(?: (?:today|lately|now|right now))?$|"+
        @"the (?:word|phrase|line) (?:is|was)\b.*$|(?=\S+[,. ]+\S)(?:(?:uh[- ]huh|mm[- ]?hmm|yeah|yep|yes|okay|ok|right|sure|haha+|cool|nice)[,. ]*)+$)",Opt);
    // A stop inside a remark is still a stop: "I hate that, no, stop".
    internal static bool Remark(string text)=>text.Length<300 && !Is(text,@"\b(?:stop|cancel|never ?mind|forget (?:it|that)|hold on|hang on|scratch that|no,? wait|wait,? no|quit it|abort)\b") && text.IndexOfAny(['"','\u201c'])<0 && Remarks.IsMatch(Ends(text.Replace('\u2019','\''))) && !Followed(text.Replace('\u2019','\''));
    // "Not now, open Chrome" and "this was nice, no, forget about it" go on after the remark. What someone else says does not.
    const string Act=@"(?:(?:(?:left|right|double)[- ]?)?click|press|tap|hit|copy|cut|paste|sort|filter|delete|remove|erase|scroll|undo|redo|save|submit|send|print|close|minimi[sz]e|maximi[sz]e|open|launch|select|highlight|drag|move|rename|type|fix|correct (?:it|that|this|the)|switch|go (?:back|ahead|to|forward|on)|next(?= (?:page|tab|one|slide|song|video|track|window)\b|$)|do (?:it|that|this)|try|refresh|reload|download|install|zoom|turn|(?:un)?mute|pause|play|resume|search|google|start|put|add|change|replace|make (?:it|that|this)|write(?=.* (?:in|into|on|here)\b))\b";
    static readonly Regex Later=new(@"[,.!?;:]\s*(?:(?:"+Filler+@"|no|and|but)[\s,]+)*"+Act,Opt);
    static readonly Regex Reported=new(@"^(?:"+Filler+@"[\s,.!?]+)*(?:(?:tell|ask) |hey |go (?:back )?to |in the |the (?:word|phrase|line) |(?:i|we|he|she|they) might\b|(?:no[, ]+)*i(?:'m| am| was).* (?:talking|speaking) )",Opt);
    static bool Followed(string text)=>Is(text,@"[,.!?;:]\s*(?:no[, ]+)?(?:(?:quit|pause)(?: (?:it|that|this))?|(?<=no[, ]+)not (?:that|this)(?: one)?|forget about (?:it|that|this))[\s.!?]*$") || (Later.IsMatch(text) || Asks(text)) && !Reported.IsMatch(text);

    // Questions about the world, remarks about the last answer and things in the house. A model may answer
    // them. It may not turn them into a click, a page or a key.
    const string Computer=@"\b(?:open|file|files|folder|folders|document|download\w*|app|apps|program|window|windows|tab|tabs|page|pages|screen|monitor|display|desktop|setting|settings|wi-?fi|internet|network|bluetooth|volume|sound|speakers?|microphone|mic|camera|battery|brightness|computer|pc|laptop|keyboard|mouse|printer|browser|chrome|edge|website|site|link|button|video|videos|youtube|google|song|songs|music|playing|spotify|email|emails|inbox|clipboard|screenshot|update|updates|version|installed|running|disk|drive|storage|memory|ram|cpu|password|this|that|these|those|here|it|timer|timers|alarm|alarms|reminder|reminders|godview|undo|show|search|find|messages?|calendar|meetings?|maps|chat|spreadsheet|column|cell|chart|table|paragraph|picture|photo|error|cart)\b";
    static readonly Regex World=new("^(?:"+Filler+@"[\s,.!?]+)*(?:what(?:'s|s| is| are| was| were| day| time| kind| year)|who(?:'s|s| is| was)|how (?:old|many|tall|far|soon|big|long|hot|cold)|do i need|do you (?:know|think|like|have)|are you|can you really|when(?:'s|s| is| was| do| does| will)|is it|will (?:it|i|the)|should i|are there|how expensive|any funny|does (?:the|a)|did (?:the|a)|(?:tell|describe|explain)\b(?! (?:you|him|her|them|mom|dad))|find out|information (?:on|about)|make me (?:laugh|smile)|can (?:i|you) (?:guarantee|tell|say|speak|explain|describe|have the)|do i|did i|i (?:just )?(?:cleaned|bought|went|saw|ate|cooked|made|finished)|would (?:much|you say)|will you check the details|how would you|what (?:movies|do you do))\b",Opt);
    static readonly Regex Money=new(@"^(?!(?:"+Verbs+@")\b)(?:.*\b(?:exchange rates?|forex|currenc(?:y|ies)|usd|gbp|inr)\b.*|(?:.*\b)?(?:dollars?|euros?|pounds?|rupees?|yen|pesos?|bitcoins?) (?:to|in|into|equals?|for|vs|against) .+|(?:convert|exchange|how much|\d+).* (?:to|in|into) (?:\w+ )?(?:dollars?|euros?|pounds?|rupees?|yen|pesos?)|(?:.*\b)?time difference\b.*|(?:if|when) it(?:'s| is) .*\bwhat time\b.*|it(?:'s| is) .*\bwhat time (?:is|will) it\b.*|(?:please )?(?:can|may) i know what\b.*)$",Opt);
    // What someone does to a thing on the screen, whatever it is called.
    const string Verbs="(?:(?:can|could|would|will) you |please |i (?:want|need|would like) (?:you )?to )*(?:type|write|paste|copy|insert|click|press|select|highlight|paint|draw|buy|order|find|search|google|open|show|look|delete|remove|add|move|play|read|crop|resize|replace|create|design|sort|filter|go|scroll|put|enter|fill|send|format|watch|download|save|rename|switch|change|set)";
    const string Topic=@"\b(?:weather|forecast|temperature|rain(?:ing|coat)?|snow(?:ing)?|windy|sunny|humidity|stock price|share price|exchange rate|joke|recipe|horoscope|lottery|traffic)\b";
    static readonly Regex AboutAnswer=new("^(?:(?:"+Filler+@"|sorry|but|ah+|thanks|thank you|appreciated|i (?:really )?(?:think|guess|believe|feel)|that|this)[\s,.!?]+)*(?:"+
        @"(?:it|that|this)(?:'s|s| is| was) (?:(?:so|very|really|a|an|just|not|quite|totally|absolutely) )*(?:amazing|wonderful|excellent|perfect|fantastic|awesome|cool|sweet|neat|lovely|helpful|great|good|nice|right|correct|wrong|incorrect|unimportant|useless|useful|brilliant)\b.*|(?:is |was )?(?:a )?(?:great|good|wonderful|excellent|amazing|nice|fantastic|awesome|brilliant|perfect) (?:job|work|answer|response)\b.*|"+
        @"your (?:answer|response|reply|work|job) (?:is|was)\b.*|(?:dammit|damn|ugh|no|yes|yeah)?[, ]*(?:wrong|right|correct|incorrect|bad|good|great) (?:answer|response|reply|guess)|(?:yes |yeah )?(?:you )?got (?:it|that|your|my)\b.*|you(?: are|'re)? (?:my |a |the )?(?:hero|star|genius|legend|best)\b.*|for your (?:answer|help|response|reply|work)\b.*|you(?:'ve| have|'re| are|'ll)? (?:did|done|do|got|gotten|get|didn't|did not|haven't|messed|made|misunderstood|understood|wrong|right|so|very|the best)\b.*|"+
        @"(?:repeat|confirm|check(?: and confirm)?) (?:(?:the|my|your|that) )?(?:last )?(?:command|question|answer|sentence|thing)?(?: (?:i|you|one)\b.*)?|(?:say|tell me|speak|repeat|check|replay) (?:(?:that|it|this|the details|what you (?:have )?said|the last (?:one|thing|sentence|answer)\b.*?) )?(?:one|once)? ?(?:again|more|more again|once more|once again|please)?|tell me that (?:again|once (?:again|more))|(?:speak|repeat) the last (?:one|thing|sentence|answer)\b.*|(?:shut|hush) (?:up|off)|be quiet|(?:it|that|this)(?:'s|s| is) (?:confirmed|ok|okay|fine|all)\b.*|(?:thanks|thank you)\b(?!.*\b(?:open|close|turn|set|play|go|search)\b).*|good ?(?:night|morning|evening|bye))$",Opt);
    static readonly Regex House=new(@"^(?:the )?lights? (?:on|off)$|^(?:turn|switch|dim|brighten|start|run|set|brew|make|change|increase|decrease|lower|raise|put|initiate|activate|boil|preheat|replace)\b(?!.*\b(?:screen|monitor|display|desktop|page|pc|computer|laptop|keyboard|night light|flashlight|light mode|dark mode|live tv|app|settings|theme|mode|fan control|fan speed (?:in|on|with|using)|g-?helper|playlist|macro|scene|photo|picture|image|chart|show|song|file|folder|timer|report|text|slide|cell|column|layer|with)\b).*\b(?:(?:the|my|all|these|those|kitchen|bedroom|bathroom|yellow|blue|red|white|hall|living room|of) (?:\w+ )?lights?|lights?(?: on| off)?$|lights? in|lamps?|(?:the|my) tv|television|coffee|tea|kettle|oven|dishwasher|washing machine|dryer|fan|lighting|light (?:intensity|colou?r)|colou?r of (?:the )?lights?|color from|thermostat|heating|heater|air conditioning|air ?con|vacuum|roomba|robot cleaner|(?:wemo|smart) (?:plug|socket)|(?:this|the|my) (?:room|kitchen|bedroom|house|plug|socket))\b",Opt);
    // After a thanks or a word of praise, only more talk is talk. "Thanks, now read this page" is a request.
    static readonly Regex Praise=new("^(?:(?:"+Filler+@"|sorry|but|ah+|no|yes|yeah|appreciated|i (?:really )?(?:think|guess|believe|feel))[\s,.!?]+)*(?:thanks|thank you|(?:it|that|this)(?:'s|s| is| was) (?:(?:so|very|really|a|an|just|not|quite|totally|absolutely) )*(?:amazing|wonderful|excellent|perfect|fantastic|awesome|helpful|great|good|nice|right|correct|wrong|incorrect|useless|useful|brilliant|fine|ok|okay|confirmed)|(?:a )?(?:great|good|wonderful|excellent|amazing|nice|fantastic) (?:job|work|answer|morning|evening)|you(?:'re| are) (?:so |very )?(?:right|wrong|great|the best)|you (?:did|got) (?:it|that)(?: (?:right|wrong))?|i (?:just )?(?:cleaned|bought|went|saw|ate|cooked|made|finished)\b[^,.!?]*[,.!?])(?=[\s,.!?]|$|(?<=[,.!?]))[\s,.!?]*",Opt);
    const string Soft=@"^(?:for|so|very|really|a|an|the|and|but|that|that's|it|it's|its|this|i|i'm|i'll|i've|i'd|you|your|you're|my|we|he|she|they|is|was|are|to|of|in|on|at|as|about|because|since|if|when|what|what's|how|who|why|where|god ?view|good|great|nice|wonderful|perfect|awesome|excellent|cool|right|correct|wrong|much|again(?=$)|anyway|today|a lot|buddy|mate|friend|sir|dear|answer|response|reply(?! to)|job|work|idea|thought|one|enough|all|bye|morning|evening|night|no|yes|yeah|not|thanks|thank|google$|alexa|siri|everyone|there|indeed|too|sweet|love|appreciate\w*|well|done|help\w*ful|smart|information|info|question|advice|news)\b";
    static bool Asks(string text){
        for(int i=0;i<4;i++){
            var m=Praise.Match(text);
            if(!m.Success || m.Length==0)return false;
            // "That was a nice scroll down animation": the praise is not over yet.
            if(Is(m.Value,@"\b(?:is|was|'s) (?:\w+ )*?an? .*\w\s+$"))return false;
            if(Is(text[m.Length..],"^(?:now |please )*like (?:this|that|the|my|it)\\b"))return true;
            text=Ends(Swap(text[m.Length..],"^(?:"+Filler+@"(?=[\s,.!?]|$)[\s,.!?]*)+",""));
            if(text.Length==0)return false;
            if(!Is(text,Soft))return true;
        }
        return false;
    }
    // A question that starts like one is answered, whatever a model makes of it. Looking at the screen and searching
    // are answers too. With a word for something on the PC it may still be a request: "where are my downloads".
    static readonly Regex Question=new(@"^(?:(?:what|who|how|where|when|why|which)(?:'?s|'re)?(?! (?:about|if (?:you|we)|don't (?:you|we))\b)|wh?a?ts|whom|whose|is|isn't|are|aren't|was|were|do (?:i|you|we|they|people|all|any|most|\w+s)|does|did|should|shall|has|have (?:i|you|we|they)|am i|will (?!you\b)\w+|(?:i (?:would|'d) like to|i want to|i wanna|let me|do you) know|know (?:who|what|when|where|why|how|which|if|whether)|if you (?:mix|have|had|could|were))\b",Opt);
    // What happened to the person, or how they are. "I need" and "it's too loud" can be requests.
    static readonly Regex Story=new(@"^(?:(?:today|yesterday|tonight) (?:was|is|i|we|has)\b|we (?:had|went|got|saw|ate|won|lost)\b|i(?:'m| am) (?:(?:so|not|very|really|just|too|a bit|a little|kind of|pretty) )*(?:clear|unclear|sure|unsure|tired|exhausted|hungry|thirsty|bored|sad|happy|sick|ill|confused|busy|lonely|sleepy|stressed|excited|glad|sorry|afraid|worried|angry|cold|hot|proud|grateful)\b|i (?:just )?(?:took|had|was|went|got|did|met|heard|lost|forgot|slept|woke|drove|walked|worked|spent|visited|called|love|hate|feel|think|believe|guess|hope|wish|wonder)|my (?!(?:screen|sound|volume|computer|pc|mouse|keyboard)\b)\w+(?: \w+)? (?:was|were|is|are|has|had|should|feels?|hurts?))\b",Opt);
    // Things on the PC that can be gone, small or stuck: "I lost my cursor", "my game has frozen".
    const string Stuck=@"\b(?:cursors?|pointers?|text|fonts?|icons?|games?|taskbar|subtitles|captions|webcam|headphones|headset|controller|audio|copilot|word|excel|powerpoint|outlook|discord|steam|notes?|frozen|froze|crash(?:ed|es)?|zoomed|layers?)\b";
    // Words about the talk itself: "please correct the command", "try the last one you said again".
    static readonly Regex Itself=new(@"^(?!.*\b(?:type|write|copy|paste|send|click|read|open|to (?:the|this|that|his|her|their) (?:email|message|question|post|comment))\b)(?:(?:can|could|would|will) you |please |now )*(?:(?:fix|correct|try|hear|say|repeat|rephrase)\b.*|(?:it|that|this)(?:'s|s| is| was)?(?: not| still| again)*|(?:such |what )?an?|not|hmm+)? ?\b(?:(?:the|your|a) )?(?:the|your|that|my|last|previous|incorrect|wrong) (?:command|response|answer|question|one you (?:just )?said|thing you (?:just )?said|last one again)\b|^(?:(?:can|could|let's|let us) )?(?:start|begin) (?:over|again from the (?:start|beginning))$|\b(?:hear|say|try) the last one(?: \w+)* again$|^(?:replay|repeat) what (?:(?:you|i|was) )?(?:just )?said$|\bappreciated$|^(?:(?:can|could) you )?(?:further |please )*(?:explain|rephrase|clarify|elaborate|reword|say|tell|repeat)(?: (?:me|it|that|this|on|about|your answer|yourself))* (?:further|more|again|differently|in other words|more on your answer)(?: (?:please|about (?:that|it|this)))*$|^(?:would |could )?(?:you )?(?:further|please) (?:explain|clarify)(?: (?:me|it|that|this|about|on))+$|^i (?:want|need|would like) to hear (?:that|it|this) again$|^(?:i )?(?:could not|couldn't|can't|cannot|did not|didn't|don't) (?:get|understand|hear|catch|follow) (?:(?:what|that|it) (?:you|i)\b.*|you|that|it|what)$|\bnot (?:the |a |an? )?(?:right|correct|good|proper) (?:response|answer|reply|command)$|^(?:i )?(?:would not|wouldn't|don't|do not) (?:really )?(?:mind|bother|care)\b|^(?:really )?i (?:really )?(?:would not|wouldn't|don't|do not) (?:really )?mind\b|^(?:it|that|today) (?:was|is|has been) (?:(?:so|very|really|not|just|quite) )*(?:clear|unclear|(?:a |an )?(?:(?:very|really|so) )?(?:tough|long|hard|bad|good|great|rough|busy|lovely|nice|terrible) (?:day|night|week|morning|evening)\b.*)$|^you(?: are|'re) (?:(?:so|very|really|always) )*(?:helpful|kind|smart|funny|sweet|welcome|great|clever)$|^(?:anything|either(?: one)?|any(?: one)?|whatever|both) (?:is|are|works|sounds) ?(?:ok|okay|fine|good|alright)?(?: (?:to|for|with|by) me)?$|^(?:i )?(?:really )?appreciate (?:it|that|you|your)\b|^you(?:'ve| have)? (?:done|did|got|been) (?:it |that )?(?:wrong|right|well|great)\b",Opt);
    // Lamps and machines at home, in any order of words: "color change of lights".
    static readonly Regex Lamps=new(@"^(?!.*\b(?:screen|monitor|display|desktop|page|night light|flashlight|light mode|dark mode|theme|photo|picture|image|text|app|settings|traffic lights?)\b)(?!(?:(?:can|could|would|will) you |please |i (?:want|need|would like) (?:you )?to )*(?:paint|draw|colou?r(?! (?:change|of)\b)|buy|order|find|search|show|look|open|highlight|select|delete|remove|add|move|copy|google|click|play|read|write|type|crop|resize|replace|create|design|get|see|sort|filter|go|scroll)\b)(?!.*\b(?:layers?|on (?:amazon|ebay|google|youtube|this|the (?:page|site))|cart|price|house light)\b)(?=.*\b(?:lights?|lamps?|bulbs?)\b)(?=.*\b(?:on|off|down|dim|dimmed|bright|brighter|brighten|darker|low|lower|less|raised?|kill|shut|power|reduce|adjust|minimi[sz]e|colou?rs?|hue|intensity|home|house|room|kitchen|bedroom|hall|garden|red|blue|green|purple|yellow|white|pink|orange|warm|warmer)\b)|\b(?:vacuum|robot) (?:cleaner|bot)\b|^(?:vacuum|mop|sweep) (?:the|my) |^put on (?:the |some )?lights?$|^(?:(?:turn|switch|start|stop|put|shut)\b.*)?\b(?:geyser|water heater|sprinklers?)(?: on| off)?$|^(?:turn|switch|start|stop|put|shut|activate|deactivate|enable|disable|power|stop powering)\b.*\b(?:smart plugs?|(?:plug |wemo |wall )?sockets?|power outlets?|wemo)(?: \w+)?$|^get me (?:some|a) (?:cup of |glass of )?(?:latte|coffee|tea|water|food|beer|pizza|snacks?|juice)$|\bi?roomba\b|^(?!"+Verbs+@"\b)(?:.*\b)?(?:coffee|cappuccino|latte|espresso|americano)\b.*(?<!\b(?:shop|shops|table|mug|page|file)\b.*)$|^(?!"+Verbs+@"\b(?! (?:the |my |on )?vac))(?:.*\b)?(?:vacc?uum(?:ing)?|vaccum|hoover)\b.*$|\b(?:lock|unlock|locked) (?:all |every |the |my )*(?:front |back )?doors?\b|\bdoors? (?:are |is |to )?(?:un)?locked\b|^(?:turn|switch|start|on|off)\b.*\b(?:furnace|heater|laundry|air ?con|my car)\b.*$",Opt);

    // Coffee, vacuums and sockets on a page or in an app: "start the coffee timer", "pull up the coffee website".
    const string OnScreen=@"\b(?:websites?|sites?|tabs?|windows?|menu|tutorial|timer|videos?|playlist|list|manual|prices?|pictures|insurance|servers?|web ?sockets?|database|columns?|cells?|blender|light (?:blue|green|red|yellow|pink|purple|orange))\b";
    static readonly Regex GoesOn=new(@"^(?!.*\b(?:lights?|lamps?|heating|heater|heat|fan|oven|kettle|coffee|tv)\b)(?:i'm|i am|(?:it|that|this|today|yesterday)(?:'s| is| was| has been)|i (?:don't|do not|wouldn't|would not) (?:really )?(?:mind|bother|care))\b.*(?<!\b(?:if|to|you|we|they|he|she|i|that|who|don't|not|never|say|said|says|saying|him|her|them|the|a|an|my|your|of|for|in|on|is|was|and|or|when|how))[\s,]+(?:just |please |so |now )*(?:open|close|delete|mute|play|put on|turn (?:it|the|on|off|up|down)|pause|scroll|show)\s+\S",Opt);

    internal static bool Talk(string said){
        if(said.Length>200 || said.IndexOfAny(['"','\u201c'])>=0)return false;
        string text=Ends(said.Replace('\u2019','\'')),core=Swap(Core(text),"^godview[, ]+","");
        if(core.Length==0)return false;
        // "Click on the recipe", "thanks, now click Save", "that's wrong go back": a request, whatever else is said.
        if(Asks(text))return false;
        // "Today is a busy day open my calendar", "I don't bother reading, just delete it".
        if(GoesOn.IsMatch(text))return false;
        if(Itself.IsMatch(core) || Itself.IsMatch(text) || AboutTalk(text))return true;
        string plain=Swap(core,"^(?:(?:shit|damn|yes|yeah|no|oh|well)[ ,.!]+)+","");
        // "These days" and "a lake that dried up" name nothing on the screen.
        plain=Swap(Swap(plain,@"\b(?:these|this|those|that) (?=(?:days?|years?|weeks?|months?|morning|evening|season|time of)\b)",""),@"(?<=\b(?:a|an|the) \w+) that (?=(?:has|have|had|is|was|can|could|lives?|won|made)\b)"," which ");
        plain=Swap(plain,@"^(?=(?:how|what) (?:far|long|many|much|time)\b)(?<x>.*) (?:from|to) here$","${x}");
        bool house=House.IsMatch(core) || Lamps.IsMatch(core) && !Is(core,OnScreen);
        if(Later.IsMatch(text) || !house && Is(core,"^"+Act) || Is(text,@"\b(?:now|then|and) "+Act) && !house && !World.IsMatch(core))return false;
        if(Is(core,"^do you (?:think|know if) (?:you|we) (?:can|could)\b"))return false;
        if((AboutAnswer.IsMatch(core) || AboutAnswer.IsMatch(text)) && Is(text,@"(?<!\b(?:the|a|an|my|your|to|for) )\b"+Act))return false;
        if((Question.IsMatch(plain) || Story.IsMatch(plain) && !Is(plain,Stuck)) && !Is(Swap(plain,@"^how (?:long|much|far|big) is (?:this|that|it)$|\bis it\b",""),Computer))return true;
        if(plain!=core && AboutAnswer.IsMatch(plain))return true;
        // "Post a status about the weather" and "transfer sixty dollars to Dad" are things to do.
        if(!house && Is(core,"^(?:help me )?(?:to )?(?:write|type|copy|note|post|tweet|share|send|transfer|pay|book|set|start|add|reply|email|call|text|message|order|reserve|schedule|cancel|update|upload|attach|submit|create|make(?! me)|put|tell (?!me|us))\\b"))return false;
        if(Money.IsMatch(core) && !Is(core,@"\b(?:columns?|cells?|rows?|prices|selected|selection|settings?|format)\b"))return true;
        return (World.IsMatch(core) || World.IsMatch(text)) && !Is(Swap(core,@"\bis it\b","is"),Computer) || Is(core,Topic) && !Is(Swap(core,@"\b(?:it|this|that)\b",""),Computer) || AboutAnswer.IsMatch(core) || AboutAnswer.IsMatch(text) || house || Is(core,"^(?:here's|this is) (?:an? |my )?(?:email address|phone number)$");
    }

    static string[]? Changed(string? found,string said,string text="")=>found!=null?
        Ends(found).Equals(Ends(said),StringComparison.OrdinalIgnoreCase)?null:[found]:null;
    static bool Content(string text)=>Is(Core(text),@"^(?:type|dictate|insert|write(?! (?:something|stuff|some things)\b)|copy|rename|say|send|reply|text|message|email|note)\b");
    static bool Dictates(string text)=>Is(text,@"^(?:type|dictate|insert|write|copy|rename|say|send|reply|answer|remind|tell|message|text|email|note)\b");

    // ---- Words around a request ----------------------------------------------------------
    const string Filler=@"(?:um+|uh+|er+m*|hmm+|mm+|(?:hey )?god ?view|okay|ok|alright|all right|right|so|like|well|yeah|yep|yo|hey|hi|dude|bro|man|bruh|girl|guys|basically|literally|honestly|anyway|anyways|now|then|please|just|maybe|cool|you know what|you know|come on|look(?=,)|listen(?=,)|let's see|let me see(?=,)|oh|i mean|i guess|go ahead and|for real|real quick)";
    const string Ask=@"(?:(?:can|could|would|will) (?:you|we|u)(?: guys)?(?: maybe)?|i(?:'m| am) (?:gonna|going to) need you to|i (?:just |really )?(?:want|need|would like|wanna have|have to have) you to|i(?:'d| would) (?:really )?(?:like|love|appreciate it if) you (?:to|could|would)|i(?:'d| would) (?:really )?(?:like|love) to|(?:it would|it'd) be (?:great|nice|good|cool|awesome) if you (?:could|would)|(?:what|the thing|all) i (?:want|need)(?: (?:you to do|from you))?(?: right now)? is(?: for you to)?|(?:i think |maybe )?(?:you|we) (?:should|can|could|may)(?: (?:probably|maybe|now))?|let's|let us|help me(?: to)?|do me a favou?r and|if you (?:can|could|don't mind)|(?:when|whenever) you(?:'re| are) (?:ready|done|free)|(?:when|whenever|if) you (?:get|have) (?:a|the) (?:chance|second|sec|minute|moment|time)|i (?:want|need|have) to|i wanna|i gotta|time to)";
    const string Tail=@"(?:please|thanks?(?: (?:you|a lot|so much))*(?: very much)?|and thank you|real quick|really quick|quickly|immediately|right away|right now|now|already|for me|for a (?:second|sec|minute|bit)|man|bro|dude|bruh|buddy|i guess|i think|if you can|if you could|if that's (?:okay|ok|fine|possible)|or (?:something|whatever)|you know|okay|ok|yeah|again|too|then|will you|would you|could you|can you)";
    static string Core(string text){
        string s=Ends(text);
        for(int i=0;i<12;i++){
            string next=Ends(Swap(Swap(s,"^(?:"+Filler+@")(?=[\s,.!?;:\u2026-]|$)[\s,.!?;:\u2026-]*(?=\S)",""),"^"+Ask+@"(?=[\s,])[\s,]+(?=\S)",""));
            if(next==s)break;s=next;
        }
        for(int i=0;i<6;i++){
            // "Google how to say please" and "search for thank you" end with what is looked for.
            string next=Ends(Swap(s,@"(?<=\S)(?<!\b(?:for|say|says|saying|mean|means|spell|called|word|about))[\s,]+"+Tail+"$",""));
            if(next==s || next.Length==0)break;s=next;
        }
        // Hesitations inside the request.
        s=Swap(s,@"(?<=\w)\s*,?\s+(?:um+|uh+|erm+|hmm+)\b[,.]?(?=\s)","");
        s=Swap(s,@"(?<=\b(?:to|at|for|a|the|on|from|in)),? like,?(?= )(?! an? \w+$)","");
        // "Remove the the alarm".
        s=Swap(s,@"\b(?<w>the|a|my|to|of) \k<w>\b","${w}");
        return Swap(s,@"\s+"," ");
    }

    // ---- What a search is about ------------------------------------------------------------
    // "Find red shoes" uses the search box of the page in front. The weather, a definition or a train is never
    // on that page by chance, and someone's own mail, calendar and playlists are not on the web either.
    static readonly Regex OnTheWeb=new(@"\b(?:definitions?|meaning|etymology|synonyms?|weather|forecast|temperature|news|headlines|(?:exchange|interest|mortgage) rates?|(?:stock|share) prices?|prices? of|nearest|closest|near(?:by| me| here| my (?:home|house|place))|close (?:by|to (?:me|here))|downtown|in (?:the|my) (?:area|neighbou?rhood|city|town)|(?:recipes?|directions|lyrics|instructions|train|bus|plane|flight|concert|movie) (?:for|to|of|from|times?|tickets?|that|with|using)|(?:\w+ ){1,4}recipes?$|tickets? (?:to|for|from)|taxis?|uber|hotels? (?:in|with|near)|(?:\w+,? ){1,3}hotels?\b|restaurants?|trivia|jokes?|(?:sum|square root|mass|height|population|capital|distance|size|age|details) (?:of|about|between|to)|(?:phone|service) number)\b",Opt);
    // "News about my divorce", "the chat about train tickets", "the price of this" and "the weather app" are not for Google.
    static readonly Regex Personal=new(@"\b(?<!\b(?:near|close to|around|in) )(?:my|our|mine|ours)\b|\bin (?:my|our) (?!(?:area|neighbou?rhood|city|town|region|country)\b)|\b(?:(?:mom|mum|dad|mother|father|wife|husband|son|daughter|sister|brother|grandma|grandpa|boss)'s|his|her|their)\b|\b(?:conversations?|chats?|notes?|(?:text|message|email)s?|receipts?|invoices?|bookings?|reservations?|contracts?|salary|salaries|medical|meetings?|appointments?)\b|^that\b|\b(?:of|for|about|to) (?:this|that|these|those|it)\b|\bon (?:the|my) (?:screen|left|right)\b|\b(?:app|widget|icon|settings?|section|sheet)$|\b(?:cpu|gpu|processor|graphics card) temperature\b|\band (?:open|print|close|copy|share|click|forward|show|put|type)\b",Opt);
    internal static bool ForTheWeb(string term)=>OnTheWeb.IsMatch(term) && !Own(term) && (!Personal.IsMatch(term) || Is(term,"^lyrics\\b")) && !Is(term,@"\btransactions?\b|\b(?:my|our) (?:\w+ ){0,3}(?:accounts?|bills?|cards?|credit|salary|reservations?)\b") && !Is(term,@"\b(?:on|in) (?:this|the) (?:page|site|website|tab|list|table|document)\b|\b(?:files?|folders?|pdf|spreadsheet|document|screenshot|tab|button|link)\b");
    static readonly Regex Owned=new(@"^(?:me|us|for me)$|^(?:the |that |an? )(?:e-?mail|message|meeting|appointment|conversation|chat) (?:\w+ )*?(?:for|from|about|with|on|at)\b|^(?:for )?(?:e-?mails?|mail|messages?|events?|appointments?|meetings?|reminders?|contacts?|calendar) (?:\w+ )*?(?:for|from|about|with|on|in|at|to|today|tomorrow|this|next|between|near)\b|\b(?:my|our) (?:\w+ ){0,3}(?:calendar|phone|keys|wallet|playlists?|library|contacts?|e-?mails?|mail|inbox|friends?|boss|lists?|reminders?|appointments?|meetings?|schedule|notes|alarms?|songs?|music|podcasts?)\b|\bon (?:this|my|the) (?:playlist|calendar|phone)\b|^(?:the )?(?:next|previous|last|current) (?:song|track|episode|podcast|video)\b|^that (?:song|tune|movie|film|book|show)\b|\b(?:podcast|radio(?: station| show| channel)?|music station)\b|\band (?:play|queue|delete|remove|erase|save|send|reply|email|call|text|tell|read|navigate|take|add|buy|order|book|download) ?|\b(?:currently|now) playing\b",Opt);
    /// <summary>What only this person's own things or an app can hold, or a search that goes on with something to do.</summary>
    internal static bool Own(string term)=>Owned.IsMatch(term);

    // ---- The requests that the fixed rules know --------------------------------------------
    const string Ordinal=@"first|second|third|fourth|forth|fifth|sixth|seventh|eighth|ninth|tenth|last|next|previous|\d{1,2}(?:st|nd|rd|th)";
    const string Count=@"one|two|three|four|five|six|seven|eight|nine|ten|\d{1,2}";
    const string Number=@"\d{1,3}|zero|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|(?:twenty|thirty|forty|fourty|for tea|fifty|sixty|seventy|eighty|ninety)(?:[ -](?:one|two|three|four|five|six|seven|eight|nine))?|(?:a |one )?hundred";
    const string Little=@"(?: (?:a (?:little|tiny|bit|lot)(?: (?:bit|more))?|some more|some|more|slightly|a couple of times))?";
    const string Site=@"(?<site>you ?tube|google|the (?:web|internet)|wikipedia)";
    const string Search=@"(?:search|searched|such|serge|surge)";

    // The whole request in the rules' own words, or null when it is anything else.
    // "We should close this tab" and "you could press enter" think aloud. Opening something then is harmless. These are not.
    static readonly Regex Musing=new(@"\b(?:we (?:should|could|can|may|might|ought to|have to|need to)|(?<!\bif )you (?:should|could|might)|i (?:have|need|ought) to|i gotta|i should|time to|(?:now|then|so|and),? you can|you can (?:now|just|then|simply))\b",Opt);
    internal static string? Whole(string text,Func<string,string?> name)=>Request(text,name) is {} found && !(Careful.IsMatch(found) && Musing.IsMatch(text))?found:null;
    static string? Request(string text,Func<string,string?> name){
        string raw=Swap(Core(text),@"\b(?:no|know) pad$","notepad"),s=Ends(raw).ToLowerInvariant();
        if(s.Length==0 || Is(s,@"\b(?:don't|do not|never|not|no|didn't|won't|without|instead)\b") && !Lookup(s))return null;
        if(text.TrimEnd().EndsWith('?') && !Is(text,@"\b(?:can|could|would|will) (?:you|we|u)\b|\bplease\b"))return null;
        // "Ok Google, raise your volume" is a request with another assistant's name, not a search for these words.
        if(Regex.Match(raw,@"^(?:(?:hey|hello|hi) )?google[,.!]? (?<x>.+)$",Opt) is {Success:true} other && !Is(other.Groups["x"].Value,"^(?:search|find|look|google)\\b") && Request(other.Groups["x"].Value,name) is {} meant)return meant;
        if(Is(s,"^google chrome$") && name("google chrome") is {} chrome)return "open "+chrome;
        if(Find(raw) is {} find)return find;
        // "Find a recipe for chicken alfredo", "look up news articles about Rome".
        if(Regex.Match(raw,@"^(?:find|look up|look for|search(?: up)?(?! (?:up|for)\b)|show me|check for|get me)(?: me| for me)? (?:(?:a|an|the|some|any) )?(?<x>\S.*)$",Opt) is {Success:true} seek && !Is(s,@"^find out\b") && ForTheWeb(seek.Groups["x"].Value) && Words(seek.Groups["x"].Value).Length is >1 and <16)
            return "search Google for "+Payload(seek.Groups["x"].Value);
        if(Regex.Match(raw,@"^(?:find|look for|look up|get)(?: me)? (?:the |a )?(?:song|track) (?:called |named )?(?<x>(?!that\b|from\b|on\b)\S.*?),? and play(?: it| that)?$",Opt) is {Success:true} known)return "play "+known.Groups["x"].Value+" on YouTube";
        if(Lookup(s))return null;
        // "May I suggest we go to the next song".
        s=Regex.Replace(s,"^(?:(?:may|can) i suggest|i suggest|how about)(?: that)? (?:we|you) (?=go to|play|skip|pause|resume)","",Opt);
        Match m;
        Match Try(string p)=>m=Regex.Match(s,"^(?:"+p+")$",Opt);
        if(Try(@"(?:go|switch|jump|move|skip|change|get|take me|bring me)(?: (?:back|over))? (?:to|too) (?:the )?(?<n>"+Ordinal+@") (?:tab|tap|top|tabs)").Success)return "go to the "+m.Groups["n"].Value.Replace("forth","fourth")+" tab";
        if(Try(@"(?:go|switch|jump|move|get|take me) (?:to|too) (?:tab|tap)(?: number)? (?<n>"+Count+")").Success)return "go to tab "+m.Groups["n"].Value;
        if(Try(@"(?:open|opened|opening|make|create|give me|start|get me)(?: up)? (?:a |another )?(?:new|knew) (?:tab|tap)").Success)return "open a new tab";
        if(Try(@"(?:close|clothes) (?:this|these|the) (?:tab|tap)").Success)return "close this tab";
        if(Try(@"(?:scroll|scrolled|stroll|scrawl|school) (?<all>all the way )?(?:back )?(?<way>down|dawn|town|up|op)(?: (?:the|this) page)?"+Little).Success){
            string way=m.Groups["way"].Value is "up" or "op"?"up":"down";
            if(m.Groups["all"].Success)return "scroll all the way "+way;
            return "scroll "+way+(Is(s," (?:a (?:little|tiny|bit)|slightly)")?" a little":"");
        }
        const string sound=@"(?:it|that|this|the (?:volume|volumes|sound|audio|music)|volume)";
        // "Bring it back" and "bring it up again" are about a window.
        if(Is(s,"^bring (?:it|that|this)\\b"))return null;
        if(Try("(?:turn|turned|crank|bring|put) "+sound+@" (?:back )?(?<way>up|app|down|dawn)"+Little+@"|(?:turn|turned|crank|bring) (?<way>up|down) (?:the )?(?:volume|sound|audio|music)"+Little+@"|(?:the )?volume (?<way>up|down)").Success)
            return "turn the volume "+(m.Groups["way"].Value is "up" or "app"?"up":"down");
        if(Try(@"(?:make|play) (?:it|that|the (?:music|sound)) (?:a (?:little|bit) (?:bit )?)?(?<way>louder|quieter|softer)").Success)return "turn the volume "+(m.Groups["way"].Value=="louder"?"up":"down");
        // "Turn the volume down 20 percent" is a step, not a level.
        if(Try(@"(?:turn|bring|put|set|crank) (?:(?<way>up)|down) (?:the |my )?(?:volume|sound) (?:by )?(?:about |around |maybe )?(?<n>"+Number+@")(?: ?%| percent)|(?:turn|bring|put|set|crank) (?:the |my )?(?:volume|sound) (?:(?<way>up)|down) (?:by )?(?:about |around |maybe )?(?<n>"+Number+@")(?: ?%| percent)|(?:(?<way>raise|increase)|lower|decrease|reduce) (?:the |my )?(?:volume|sound) (?:by )?(?<n>"+Number+@")(?: ?%| percent)").Success)return "turn the volume "+(m.Groups["way"].Success?"up":"down")+" by "+Spelled(m.Groups["n"].Value);
        if(Try(@"(?:set|said|put|turn|change|make|bring|keep)(?: (?:up|down))? (?:the |my )?(?<what>volume|sound|brightness|brightest|bright)(?: (?:up|down))?(?: (?:to|at|two|too|on))?(?: (?:about|around|like|maybe))? (?<n>"+Number+@")(?: ?%| percent)?").Success)
            return "set the "+(m.Groups["what"].Value.StartsWith("bright")?"brightness":"volume")+" to "+Spelled(m.Groups["n"].Value);
        if(Try(@"(?<un>un ?)?(?:mute|mewt)(?: (?:it|everything|the (?:sound|volume|computer|pc|audio)|my (?:computer|pc)))?").Success)return m.Groups["un"].Success?"unmute":"mute the computer";
        // Other people's words for the sound: "raise the speaker volume", "mute sound from speakers".
        const string speakers=@"(?:(?:the |my |your |this |that |some )?(?:(?:music|audio|sound|speakers?|system|computer|pc|laptop|media) )?(?:volumes?|sounds?|audio|speakers?|music system)(?: level)?(?: control)?(?: (?:of|on|from|for|in) (?:the |my |your |this )?(?:music|audio|sound|speakers?|system|computer|pc|laptop|song|itunes|spotify|(?:music |media )?player))?)";
        const string much=Little+@"(?: by (?:a |one |two |three |a few |a couple of )?(?:levels?|steps?|notch(?:es)?|bars?))?";
        if(Try("(?:(?<way>increase|raise|rise|boost|up|amplify)|lower|reduce|decrease|drop) "+speakers+@"(?: (?:up|down))?"+much+"|(?:(?:get|be|make it|a (?:little|bit)) )?(?:(?<way>louder)|quieter)").Success)return "turn the volume "+(m.Groups["way"].Success?"up":"down");
        if(Try("(?:turn|bring|put|move|crank|pump|adjust) "+speakers+" (?:back )?(?:(?<way>up)|down)"+much+"(?: (?:on|in) (?:the |my )?(?:(?:music |media )?player|spotify|itunes|computer|pc|laptop))?|"+speakers+" (?:(?<way>up|louder)|down|quieter)|(?:turn|bring|move|crank|pump) (?:(?<way>up)|down) "+speakers+much).Success)return "turn the volume "+(m.Groups["way"].Success?"up":"down");
        if(Try("(?:(?:turn|set|put|bring|lower|raise|increase|decrease|reduce|change) "+speakers+"(?: (?:up|down))?|"+speakers+@" (?:should|must|needs to) (?:be|go|increase|decrease)(?: (?:up|down))?) (?:to|at) (?<n>"+Number+@")(?: ?%| percent)?").Success)return "set the volume to "+Spelled(m.Groups["n"].Value);
        if(Try("(?:sound|audio|volume|speakers?) off|(?:shut |switch |turn )?off the speakers?|(?:turn|switch|shut) off? "+speakers+"|(?:turn|switch) "+speakers+" off|(?:set|go|switch)(?: (?:it|this))? (?:to|on) mute|go silent").Success)return "mute the computer";
        if(Try("(?:speak|talk|be) (?:(?:a (?:little|bit)|much|more) )?(?:(?<way>louder|loudly|up)|softer|softly|quieter|quietly|lower)").Success)return "turn the volume "+(m.Groups["way"].Success?"up":"down");
        // "The sound is too low", "slow down my speaker", "I want the volume at 40", "turn the volume up to the max".
        if(Try("(?<way>up) "+speakers+"(?:,? .* too (?:low|quiet|soft))?|(?:i (?:want|need|would like) )?(?:have |get )?"+speakers+"(?: to be)? (?:(?<way>increased|raised|louder|higher|turned up)|decreased|lowered|reduced|quieter|softer|lower|turned down)|(?:slow|low)(?: down)? "+speakers+"|(?:"+speakers+"|the music)(?:'s| is) (?:(?:way|much|a (?:bit|little)) )?too (?:(?<way>low|quiet|soft)|high|loud)|i (?:need|want|would like) (?:a |the )?(?:(?<way>higher|high|louder)|lower|low|quieter) (?:volume|sound)|turn down (?:the |that )?noise|(?:adjust|set|change|turn|put) "+speakers+@" to (?:a |the )?(?:(?<way>higher|louder)|lower|quieter)\b(?: [a-z]+){0,3}").Success)return "turn the volume "+(m.Groups["way"].Success?"up":"down");
        if(Try("(?:i (?:want|need|would like) |get |have )?"+speakers+"(?: (?:to be|bumped up|turned (?:up|down)|raised|lowered|set))*(?: (?:to|at|on))(?: level)? (?<n>"+Number+@")(?: ?%| percent)?|(?:adjust|bring|put|set|turn)(?: (?:up|down))? "+speakers+"(?: (?:up|down))? (?:to|at|on) level (?<n>"+Number+")|(?:turn (?:up|down)) "+speakers+" (?:to|at) (?<n>"+Number+@")(?: ?%| percent)?").Success)return "set the volume to "+Spelled(m.Groups["n"].Value);
        if(Try("(?:increase|raise|turn(?: up)?|crank(?: up)?|put|set|bring) "+speakers+"(?: up)? (?:to|at) (?:the |its |full )?(?:max|maximum|highest|top|full|loudest)(?: level| volume)?|(?:speak|talk|be) as loud(?:ly)? as (?:you can|possible)").Success)return "set the volume to 100";
        if(Try("(?:turn|switch|put) (?:"+speakers+" (?:back )?on(?: again)?|(?:back )?on "+speakers+")").Success)return "unmute";
        // Quiet for a while. The sound comes back by itself.
        if(Try(@"(?:(?:(?:be|stay|keep|remain|go) )?(?:quiet|silent|silence|muted?)|(?:mute|silence) yourself|(?:silent|quiet) mode(?: on)?|(?:turn|switch|put) on (?:silent|quiet) mode|stop making (?:sounds?|noises?|any noise)|no sounds?) (?<time>(?:for|until|till) (?!i\b|said|told|further).+|(?:"+Count+@"|thirty|forty|fifty|sixty) (?:minutes?|hours?))").Success)return "mute "+Swap(Swap(m.Groups["time"].Value,"^till","until"),"^(?!for|until)","for ");
        if(Try("silen(?:t|ce) mode(?: on)?|(?:enter|activate|turn on|switch on|start|go (?:in)?to|switch to|put on)(?: the)? (?:silen(?:t|ce)|mute)(?: mode)?|(?:mute yourself|get yourself muted)|(?:set |keep )?mute until (?:i|said|told|further) .*|(?:cut|kill)(?: off)? (?:the )?(?:noise|sound|audio)|stop making (?:sounds?|noises?|any noise)").Success)return "mute the computer";
        if(Try("(?:set |turn on )?mute(?: mode)? (?<time>(?:for|until) (?!i\\b).+)").Success && !Is(s,"^mute (?:for|until)"))return "mute "+m.Groups["time"].Value;
        if(Try("mute (?:the |this |my )?music|be mute|shut ?down (?:the )?(?:sound|audio)").Success)return "mute the computer";
        if(Try("unmute "+speakers+"(?: now)?").Success)return "unmute";
        if(Try("(?:see |view )?(?:the |my )?(?:audio|sound|volume) (?:settings?|controls?)").Success)return "open sound settings";
        if(Try("(?:change|open|go to|show me|get me to) (?:the |my )?(?:audio|sound|volume) settings?").Success)return "open sound settings";
        if(Try("(?:open|go to|show me|take me to|get me to) (?:the |my )?settings?").Success)return "open settings";
        if(Try("(?:mute|silence|quiet) "+speakers+"|(?:turn|set|change|put|switch) "+speakers+" (?:(?:to|on|onto) )?(?:mute|silent|silence)").Success)return "mute the computer";
        // Alarms in other words: "show me my alarms", "read my list of reminders to me", "I want an alarm set up".
        if(Try(@"(?:show(?: me)?|see|view|review|confirm|report|open|go over|let me know about|hear(?: you read)?|i (?:want|need) to see|read(?: out)?(?: me)?|list|check|tell me|give me|say|speak)(?: back)?(?: to me)?(?: what'?s? ?(?:is )?on)? (?:(?:all|the|my|of|any|set|active|list|current|existing) )*(?<n>alarm|reminder)s?(?: list| settings?)?(?:,? (?:to me|for me|back|(?:that |which )?(?:i have|i've|i|are)(?: set)?|set|today))*|(?:what(?:'s|s| is) )?on (?:my|the) (?:(?<n>alarm|reminder)s? list|list of (?<n>alarm|reminder)s)\b.{0,20}|(?:the )?lists? of (?:my )?(?<n>alarm|reminder)s(?: is what)?|(?:tell me )?when (?:are |is )?(?:the |my )?next (?<n>alarm|reminder)s?(?: (?:are|is))?(?: (?:for|set|due|set for))?|(?:is|are) there any (?<n>alarm|reminder)s?(?: (?:set|(?:after|before|at|for|on|in)\b.*))*").Success)return "show my "+m.Groups["n"].Value+"s";
        if(Try("(?:i (?:want|need|would like) )?(?:an? )?(?:new )?alarm(?: to be)? set(?: up)?").Success)return "set an alarm";
        if(Try("(?:(?:delete|remove|cancel|turn off|clear) )(?:the |my )?alarm (?:which|that) (?:i|you) (?:have )?set(?: up)?").Success)return "cancel the alarm";
        if(Regex.Match(raw,@"^(?:i )?(?:need|want|have) to (?:be|get) reminded (?<x>(?:to|about|that|of) .+)$|^(?:to )?(?:be|get) reminded (?<x>(?:to|about|that|of) .+)$",Opt) is {Success:true} remind)return "remind me "+remind.Groups["x"].Value;
        if(Regex.Match(raw,@"^(?:give|set|make|create)(?: me)? (?:a |the )?reminder for (?<x>\w+ing\b.+)$",Opt) is {Success:true} about)return "remind me about "+about.Groups["x"].Value;
        // Any other question about them only needs the list: "is there an alarm at four", "what time are my alarms".
        if(Regex.Match(s,@"^(?:(?:just |today )?(?:what(?:'s|s)?|which|when|how many|is there|are there|check(?:out)?|list|tell me|let me know|read|give me|recall|walk me through|i (?:want|need|would like) to (?:hear|know|see)|confirm|do i have|did i|have i|next|my|see|see for me)\b).*\b(?<n>alarm|reminder)s?\b",Opt) is {Success:true} asks && !Is(s,@"\b(?:how (?:do|can|to)|apps?|sounds?|tones?|music|ringtone|clock app|create|add|delete|remove|cancel|turn|snooze|change|make|to remind me|and|system|car|fire|smoke|house|security|best|website|video|mean|means|story|article|clock|building|wall|woke|reasons)\b|\bset (?:an?|the|my|up|me)\b|^give me an?\b|^what (?:is )?an? "))return "show my "+asks.Groups["n"].Value+"s";
        if(Try("(?:unset|take off|cancel|remove|delete|stop|clear|turn off) (?:all )?(?:(?:the|my) )?(?:alarms?|wake[- ]up calls)(?: (?:if any|which (?:is|are) set|that (?:is|are) set))").Success)return "cancel all alarms";
        if(Try("(?:turn|switch|shut) (?:the |my )?alarm off").Success)return "cancel the alarm";
        if(Loose(s) is {} plainly)return plainly;
        // The music that is playing: "start the next song", "skip to next podcast", "resume audiobook".
        const string piece=@"(?:song|track|tune|podcast(?: episode)?|episode)",of=@"(?: (?:of|in|on) (?:the |this |my )?(?:podcast|playlist|album|show|series))?";
        if(Try(@"(?:(?:(?:go|move|skip|jump|switch|change|continue|advance)(?: ahead| on| over| forward)?(?: (?:to|onto))?|play|start|put on|hit|give me|let me hear|get|skip (?:past|over) this (?:song|track|one) and (?:just )?play) )?(?:(?:the|my) )?next "+piece+@"(?: on (?:the )?(?:track|list))?"+of+"|skip(?: past| over)? (?:this |the |that )?"+piece+"|(?:go|move|skip) (?:forward|ahead) (?:one|a) "+piece).Success)return "next song";
        if(Try(@"(?:(?:go|move|skip|jump|switch)(?: back)?(?: (?:to|onto))?|play|put on|hit|give me) (?:(?:the|my) )?(?:previous|last) "+piece+of+"|(?:repeat )?(?:the )?previous "+piece+of+"|(?:go|skip) back (?:one|a) "+piece).Success)return "previous song";
        if(Try("stop (?:playing|(?:the |this )?(?:audio|music|song|track))(?: (?:music|audio))?|(?:pause|stop) the player").Success)return "pause the music";
        if(Try(@"(?:play|start|resume) (?:the |my )?(?:music|song|audio ?book|podcast)? ?(?:from )?where (?:you|i|we|it) (?:last )?(?:left off|stopped)").Success)return "resume the music";
        if(Try("skip (?:this|the|that) (?:song|track|one) and (?:just )?(?:play|go to) (?:the )?next(?: (?:song|track|one))?").Success)return "next song";
        if(Try(@"(?:pause|stop) (?:(?:the|my|this|that) )?(?:audio ?book|podcast|episode|playback|playlist|album)").Success)return "pause the music";
        if(Try(@"(?:resume|continue|unpause|keep playing|continue playing)(?: playing| with| reading| listening to)? (?:(?:the|my|this|that) )?(?:last (?:played )?)?(?:music|song|track|podcast|audio ?book|playback|story|playlist|album)(?: (?:playback|in (?:the |my )?audio ?book))?|start (?:(?:the|my) )?audio ?book(?: again)?|(?:i (?:want|would like) to )?(?:resume|continue|pick up)(?: from)? where (?:i|we) (?:last )?left off (?:in|on|with) (?:the |my )?(?:music|song|podcast|audio ?book|playlist|album)").Success)return "resume the music";
        if(Try(@"(?:(?:play|start|open|read(?: me)?) (?:the |my |this )?audio ?book|(?:play|read(?: me)?) (?:the |my |this )book)(?: file)?(?: (?:for |from )?where (?:i|we|you) left off(?: in .+)?)?").Success)return "resume the music";
        if(Try("(?:play|start|proceed to|go to|move to|jump to|skip to)? ?(?:the |my )?next episode(?: (?:of|in|on) (?:the |a |this |my )(?:podcast|show|series|playlist))?|(?:podcast|playlist) next(?: episode| song)?|next podcast play").Success)return "next song";
        // "Play old fashioned Christmas music". "Play my playlist", "play it" and "play the next one" mean something that is there.
        const string play=@"(?:play|put on|start playing|let me hear|(?:i (?:want to|wanna) )?(?:hear|listen(?: to)?))(?: (?:me|us|for me|for us))?";
        if(Try(play+@" (?:music|some (?:music|songs|tunes))|(?:turn|switch) on (?:the |some |my )?music|(?:activate|start) (?:the |some |my )?music|(?:get|give) me some music").Success)return "resume the music";
        // "Play only sad songs in the music player", "play me the song called Hello", "play a Nine Inch Nails album".
        string tuned=Swap(s,@" (?:in|on|with|using) (?:the |my )?(?:(?:music|media|audio) )?player$","");
        // "Stream Yellow by Coldplay", "let's hear the Daily podcast", "find the song Yellow and play it".
        tuned=Swap(tuned,@"^(?:stream|hear|(?:get|give) me)(?: me| to)? (?=.*(?:\bby \S|\b(?:podcast|radio(?: station)?|music)$))(?!.*\bmy\b)","play ");
        tuned=Swap(tuned,@"^(?:find|fetch|get|look for|look up)(?: me)? (?=(?:the |a )?(?:song|track) |.*\b(?:music|songs?) by )(?<x>.+?),? and play(?: it| them| that)?$","play ${x}");
        tuned=Swap(tuned,@"^(?:can|may|could) i (?:hear|listen to) (?=.*\b(?:music|songs?|by)\b)(?!.*\bmy\b)|^(?:i need|give me|find(?: me)?|get me) (?=some (?:\w+ )?(?:rap|rock|jazz|pop|blues|soul|funk|metal|punk|reggae|techno|country music|classical music|hip[ -]?hop|lo-?fi|music)$)","play ");
        tuned=Swap(tuned,@"^put (?<x>(?!(?:the|my|this|that|it)\b).+ by .+|some .+) on$","play ${x}");
        tuned=Swap(tuned,@"^(?:turn on|switch on|start|begin|put on) (?=(?:the )?song \S|(?!(?:the|my|this|that)\b)(?:\w+ )+(?:by \S.*|podcast|radio(?: one| two| three| \d)?)$)","play ");
        tuned=Swap(tuned,@"^(?<p>(?:play|hear|listen to)) the (?=(?:songs?|music|hits) (?:of|by|from) \S)","play ");
        tuned=Swap(tuned,@"^play any (?=.*\bmusic\b)","play ");
        tuned=Swap(tuned,@"^play the (?=(?!(?:next|last|previous|same|first|second|third|other|current|whole|best|\w+st|\w+nd|\w+th)\b)(?:\w+ ){1,4}song$)","play ");
        tuned=Swap(tuned,"^(?<p>(?:please )?(?:play|put on|start playing|begin playing|shuffle|turn on)(?: and play)?(?: me| for me| us)?) (?:only |just |nothing but )","${p} ");
        tuned=Swap(tuned,"^(?:begin playing|shuffle(?: and play)?(?= (?:music|songs|all songs|some)\\b)|(?:turn|switch) on(?= .*\\bmusic$))","play");
        tuned=Swap(tuned,@"^(?<p>play(?: me| for me)?) (?:the |that |a )?(?:song|track|tune) (?:called |named |titled )?(?=\S)(?!(?:from|in|on|by|of|that|which|i|again|next|sung)\b)","${p} ");
        tuned=Swap(tuned,@"^(?<p>play(?: me| for me)?) (?:an?|the(?= (?:new|latest|newest|most popular|best|greatest|top) )) (?=(?:\S+ ){1,6}(?:albums?|songs?|tracks?|hits|records?|music)$)(?!.*\b(?:my|this|that|playlist|favou?rite)\b)","${p} ");
        tuned=Swap(tuned,@"^(?<p>play(?: me| for me)?) the (?=(?:new|latest|newest) (?:album|song|record|single|music) (?:of|by|from) )","${p} ");
        tuned=Swap(tuned,@"^(?<p>play(?: me| for me)?) (?:the |an? )?(?=(?!(?:next|last|previous|latest|new|my|this|that|same|first)\b)(?:\S+ ){1,5}(?:podcast|radio(?: station| channel)?)$)(?!.*\b(?:my|this|that)\b)","${p} ");
        if(tuned=="play music")return "resume the music";
        if(tuned!=s){raw=tuned;s=tuned;}
        // "Put on headphones", "listen to me" and "hear me out" are about music only when they say so.
        const string tune=@"\b(?:music|songs?|tunes?|albums?|jazz|rock|pop|hip[ -]?hop|rap|classical|country|blues|metal|reggae|techno|lo-?fi|soul|punk|disco|folk|beats|piano|guitar|violin|soundtrack|hits|symphony|concerto|orchestra)\b|\S by \S";
        // What is on the screen can be played too: "play voice message", "play slides", "play faster".
        const string shown=@"^(?:both|everything|nicely|pretend|dirty|safe|hard|rough|demo|tutorial|attached\b.*|(?:lesson|part|level|chapter|step|section|page) \S+|.*'s videos?|here|there|faster|slower|louder|quieter|backwards?|reverse|nice|fair|selected\b.*|steam|netflix|hulu|vlc|twitch|disney(?: plus)?|(?:golf|tennis|football|soccer|basketball|baseball|hockey|volleyball|catch|tag|ball|house|dolls|dress up|hide and seek|doctor|outside|inside)(?: (?:with|at|in|outside|today|later)\b.*)?)$|\bwith (?:me|him|her|them|us|dad|mom|mum|(?:the|my|your|his|her|our) \w+)$|\b(?:slides?|presentations?|recordings?|voice ?(?:messages?|mails?|notes?|memos?)|clips?|animations?|attachments?|gifs?)\b|\b(?:messages?|trailers?|previews?|files?)$";
        if(!Is(s," next$") && Try(play+@" (?<x>(?!(?!all (?:the |of the )?(?:songs|music) (?:by|of|from) |the best (?:\w+ )*(?:songs|music|hits)\b|an? (?:playlist|album|song|mix) (?:of|by) )(?:the|my|our|your|this|that|these|those|it|its|them|more|another|next|previous|last|first|second|third|all|any|again|with|number|video|videos|track|me|you|him|her|what|dead|along|dumb|around|to|about|a|an|one|two|three|in|on|at|from|back)\b)\S.*)").Success &&
           Words(m.Groups["x"].Value).Length<=9 && !Is(m.Groups["x"].Value,shown) && (Is(s,"^(?:start )?play") || Is(m.Groups["x"].Value,tune)) &&
           !Is(m.Groups["x"].Value,@"\b(?:games?|rummy|flappy|angry birds?|candy crush|chess|solitaire|checkers|minesweeper|poker|cards|tetris|sudoku|roblox|minecraft|fortnite|audio ?books?|(?<!^a )playlists?|favou?rites?|lights?|movie|film|episode|full ?screen|slideshow|sound|volume)\b|\b(?:on|in|from|with|using|at) (?:spotify|you ?tube|netflix|apple|amazon|vlc|full|my|the|this|slow|double|half)\b|\b(?:and|then|for|to|instead)$|\b(?:after|before|when|while|until|once|later|tomorrow|tonight|minutes?|hours?)\b|,") &&
           name(m.Groups["x"].Value)==null){
            string title=Ends(Swap(raw,"^"+play+@" (?:some (?=\S+ \S))?","")).Trim('\'');
            // A title that reads like a question would be answered instead of played.
            return Is(title,@"^(?:why|what|who|how|when|where|is|are|do|does|did|can|could|should|would|will)\b")?"search YouTube for "+title:"play "+title+" on YouTube";
        }
        if(Try(@"(?:go|take me|bring me) (?:back|bag)(?: (?:one|a) page| to (?:the|that) (?:last|previous) page)?").Success)return "go back";
        if(Try(@"(?:go|take me|move) forwards?(?: (?:one|a) page)?").Success)return "go forward";
        if(Try(@"(?:minimi[sz]e|hide) (?:everything|all|it all|all (?:of )?(?:the|my|these) windows|all windows)|show me (?:the|my) desktop|show (?:the|my) desktop").Success)return "show the desktop";
        if(Try(@"(?:press|hit|push) (?:the )?(?<key>escape|enter|space|spacebar)(?: key| button)?").Success)return "press "+m.Groups["key"].Value;
        if(Try("(?<do>undo|redo)(?: (?:that|it|this))?").Success)return m.Groups["do"].Value+" that";
        if(Try("select (?:all|everything|all of (?:it|this|that))").Success)return "select all";
        if(Try(@"(?<do>pause|resume)(?: (?:it|this|that|the (?:video|music|song)))?").Success)return s;
        if(Try(@"(?:open|opened|opening|launch|start|pull|bring|fire|load|show me|show|go to|take me to|get me to|let me see|bring me to)(?: up)? (?:the |my )?(?<n>\w+(?: \w+)?) settings").Success)return "open "+m.Groups["n"].Value+" settings";
        if(Try(@"(?<do>minimi[sz]e|maximi[sz]e) (?:the |my )?(?<n>.+?)(?: window| app)?").Success && Named(m.Groups["n"].Value,name) is {} window)return m.Groups["do"].Value.Replace("ise","ize")+" "+window;
        if(Try(@"(?:open|opened|opening|hoping|upon|launch|start|load|pull|bring|fire|boot|get|go to|go too|go on|get on|get me to|take me to|bring me to|let me (?:see|use|open)|show me)(?: up)? (?:the |my |a |that )?(?<n>.+?)(?: (?:app|application|browser|program|website|site|folder))?(?: (?:open|up|going|running))?").Success ||
           Try(@"(?:i (?:just |really )?need|get|give me|have) (?:the |my |a )?(?<n>.+?)(?: (?:open|opened|opened up|up))?").Success)
            // "Upon" and "hoping" are only ever "open" in front of a name. "Go too" and "start" need one as well.
            return Named(m.Groups["n"].Value,name) is {} app?"open "+app:null;
        return null;
    }
    // Requests of nothing but everyday words: "I want the next song played", "can my volume be increased". Every word
    // has to be known, so a sentence that names anything else is never read this way.
    const string Small="i|i'd|i'm|we|you|u|me|it|need|needs|want|would|like|please|the|your|my|this|that|of|on|in|to|for|a|an|is|be|can|could|should|must|will|have|get|go|now|just|and|so|very|bit|little|again|instead|really|let's|over|all|some";
    static readonly Regex Skips=new("^(?:(?:"+Small+"|don't|song|songs|track|tune|hit|number|musical|one|next|skip|change|stop|forget|current|playlist|play|played|playing|move|hop|jump|past|passed|take|hear|using|particular|music|start|switch|forward|ahead) ?)+$",Opt);
    static readonly Regex Sounds=new("^(?:(?:"+Small+@"|volumes?|sounds?|music|audio|speakers?|media|player|computer|pc|laptop|system|level|setting|set|make|made|put|turn|turned|bring|keep|change|adjust|give|more|up|down|louder|loud|loudly|higher|high|raised?|raising|increased?|increasing|boost|greater|lower|lowered|low|quieter|softer|soft|reduced?|decreased?|less|cut|beef|amplify|number|ideal|at|overall|too|\d{1,3}%?|percent) ?)+$",Opt);
    static string? Loose(string s){
        string w=Swap(s,@"[,.!?]+"," ");w=Swap(w,@"\s+"," ").Trim();
        int many=Words(w).Length;
        if(many is <2 or >16 || Is(w,@"^(?:what|which|who|how|is|are|does|did|why|when)\b"))return null;
        // "I turned the volume up", "I like the next song" and "it is the next song" tell something. "Stop the next song" is no skip.
        if(Is(w,@"^(?:(?:so|and|now|just) )*(?:i'm|(?:i|you|we) (?!(?:(?:just|really|now) )*(?:want|need|would|can(?! hear)|could|should|must|will|have to|go)\b))\b|^i (?:will|can|could|would(?! like\b)) ") || Is(w,@"\b(?:stop|forget)\b(?: (?:playing|take|hear|start|going|go|to|on|in|over|the|this|that|my|a|one))* next\b"))return null;
        bool told=Is(w,@"\bis\b(?! to be\b)") && !Is(w,@"\btoo\b|^(?:a|the) (?:volume|sound|level) (?:level )?of\b");
        if(told)return null;
        if(Skips.IsMatch(w) && Is(w,@"\bnext\b") && Is(w,@"\b(?:song|track|tune|hit|musical)\b") && !Is(w,@"\bnext$|\b(?:last|previous)\b.*\bsong") || Is(w,"^(?:"+Ask+" )?(?:please )?(?:skip|change) (?:this|the) song(?: now)?$"))return "next song";
        if(!Sounds.IsMatch(w) || !Is(w,@"\b(?:volumes?|sounds?|audio|speakers?|louder|quieter|softer)\b"))return null;
        if(Regex.Match(w,@"\b(?:to|at|on|of|level|number)(?: the)?(?: level| number)? (?<n>\d{1,3})\b",Opt) is {Success:true} level && Regex.Count(w,@"\d+")==1)return "set the volume to "+level.Groups["n"].Value;
        if(Is(w,@"\d"))return null;
        bool too=Is(w,@"\btoo\b"),up=Is(w,@"\b(?:up|louder|loud|loudly|higher|high|raise\w*|increas\w+|boost|greater|more|beef|amplify)\b"),down=Is(w,@"\b(?:down|lower|lowered|low|quieter|softer|soft|reduc\w+|decreas\w+|less|cut)\b");
        return up==down?null:"turn the volume "+(up!=too?"up":"down");
    }
    // Sentences of nothing but words about the talk: "I don't think you got that right", "could you confirm the details".
    static readonly Regex TalkWords=new(@"^(?:(?:"+Small+@"|s1|s2|not|no|nope|oh|uh+|uhh|oops|sorry|hmm+|shit|damn|dammit|pardon|excuse|yeah|yeap|yep|yes|but|think|thought|believe|am|was|wasn't|isn't|aren't|were|weren't|it's|that's|what's|you're|you've|i've|i'll|what|had|has|did|didn't|don't|doesn't|does|done|do|got|gotten|give|gave|given|said|saying|say|says|spoke|spoken|told|tell|asked|asking|ask|mean|meant|means|requested|request|looking|searching|hear|heard|repeat|check|confirm|confirmed|detail|details|instructions?|commands?|statement|sentence|question|questions|words?|utterance|response|responses|answers?|reply|information|understand|understood|understanding|misunderstood|catch|follow|explain|elaborate|clarify|rephrase|reword|restate|further|more|once|one|time|times|last|thing|things|about|by|from|with|clear|unclear|correct|correctly|correcly|incorrect|incorrectly|right|wrong|wrongly|mistake|mistakes|perfect|perfectly|excellent|great|good|fine|ok|okay|wonderful|fantastic|amazing|awesome|helpful|exactly|well|quite|matter|matters|mind|care|idea|importance|important|know|sure|which|choose|anything|whatever|any|either|both|thanks|thank|much|musch|appreciated?|helped|helping|help|lot|rock|best|bad|job|work|myself|yourself|can't|cannot|couldn't|wouldn't|won't|there|make|made|some|other|than|if|they|these|those|own|bit) ?)+$",Opt);
    const string TalkCore=@"\b(?:said|saying|say|spoke|spoken|told|tell|asked|mean|meant|requested|confirm|confirmed|details?|instructions?|commands?|statement|sentence|utterance|response|answers?|reply|understand\w*|understood|misunderstood|catch|explain|elaborate|clarify|rephrase|reword|restate|unclear|clear|correct\w*|correcly|incorrect\w*|wrong\w*|mistakes?|perfect\w*|excellent|wonderful|fantastic|amazing|awesome|helpful|matters?|idea|importance|know|whatever|anything|any one|thanks|thank|appreciated?|helped|rock|pardon|right)\b";
    static bool AboutTalk(string text){
        string w=Swap(Swap(Ends(text).ToLowerInvariant(),@"[,.!?;:]+"," "),@"\s+"," ").Trim();
        return Words(w).Length is >1 and <22 && TalkWords.IsMatch(w) && Is(w,TalkCore) &&
            // "Do it again", "make it right", "to the right", "the last one" and "get the answer" may ask for something.
            !Is(w,@"^(?:please |now |just )*(?:do|make|ask|reply|answer|follow|choose|work|help|know|spoke)\b|\b(?:to|on) the right$|^(?:the )?(?:last|right|other) one$|^(?:the )?right (?:one|thing|word)$|\b(?:make|do) (?:it|that|this)\b|\bgo\b|\bhelp (?:me|with)\b");
    }

    static string Spelled(string number)=>number.Replace("for tea","forty").Replace("fourty","forty").Replace("one hundred","100").Replace("a hundred","100");
    static bool Lookup(string s)=>Is(s,@"^(?:"+Search+@"|google|goggle|look|find|find me|do a)\b|\bon (?:you ?tube|google)\b|\bto (?:you ?tube|google)\b.*\b(?:search|look|find|play|put|pull)\b|^you ?tube search\b");

    // "Search on YouTube for X", "look up X on YouTube", "go on YouTube and find X". Where the site is named
    // first, everything after it is the search, also when it names a site again.
    static string? Find(string s){
        s=Swap(s,@"\byou (?:tube|too|two)\b(?=.)","YouTube");
        const string look=@"(?:search(?:ed)?|such|serge|surge|look|find|check|pull|show)";
        string[] forms=[
            "^"+Search+" "+Site+@"(?:,? (?:for|four))? (?<x>.+)$",
            "^"+look+@"(?: (?:up|me|for))*,? (?:on|in|through) "+Site+@"(?:,? (?:for|four|up))?,? (?<x>.+)$",
            @"^(?:(?:go|get|hop|head|take me)(?: back)? (?:on|to|onto|into|in)|(?:open(?: up)?|launch|visit|pull up|bring up|start)(?=.*\b(?:search|look|find)\b)(?!.*\b(?:and|then|to|,) (?:play|put on|pull)\b)) "+Site+@",?(?: and(?: then)?| then| to)? (?:search|look|find|play|put on|pull)(?: (?:up|for|me|some))* (?<x>.+)$",
            "^(?:on|in) "+Site+",? (?:search|look|find|pull)(?: (?:up|for|me|some))* (?<x>.+)$",
            "^(?:do|make|run) (?:a|an) (?:quick )?"+Site+" search (?:for|on|about) (?<x>.+)$",
            "^"+Site+" search(?: for)? (?<x>.+)$",
            "^"+look+@"(?: (?:up|me|for|some))* (?<x>.+?),? (?:on|in) "+Site+"$"];
        foreach(var form in forms){
            var m=Regex.Match(s,form,Opt);
            if(!m.Success)continue;
            string x=Payload(m.Groups["x"].Value),site=m.Groups["site"].Value.ToLowerInvariant();
            // "Search YouTube history" and "look on Google Maps" name something else.
            if(x.Length<2 || Is(x,@"^(?:(?:it|this|that|them|these|those)(?: up)?|and\b.*|something|chrome|maps|docs|drive|photos|play|calendar|music|(?:my |the )?(?:history|settings|studio|playlists?|subscriptions|liked videos|watch later|channel))$|^(?:chrome|maps|docs|drive|photos|calendar)\b"))return null;
            return "search "+(site.StartsWith("you")?"YouTube":site.StartsWith("wiki")?"Wikipedia":"Google")+" for "+x;
        }
        var g=Regex.Match(s,@"^(?:google|goggle)(?:,? (?:google|goggle))*,? (?<x>.+)$",Opt);
        if(!g.Success || Is(g.Groups["x"].Value,@"^(?:chrome|maps|docs|drive|photos|play|calendar|earth|translate|crom\w*)\b"))return null;
        // "Google find the new address". "Find My Device" is a name.
        // "Google, is my appointment on Thursday?" and "Google my name" are about this person. A search can't know.
        if(Private(g.Groups["x"].Value))return null;
        string words=Payload(Swap(Swap(g.Groups["x"].Value,@"^search(?: for)?,? (?=\S+ \S)",""),@"^(?:find(?: me)?|look up|look for|search(?: for)?) (?!my\b)(?=\S+ \S)",""));
        return words.Length<2?null:"google "+words;
    }
    internal static bool Private(string x)=>Is(Payload(x),@"^(?:(?:search )?(?:for )?my (?:own )?name|me|myself)$|^(?:please|can you|could you|will you|would you|i (?:want|wanted|need|would like))\b.* \S+ \S|^(?:this|that|my|you|i'm)\b.* (?:is|are|was|too|sounds)\b|^(?:is|are|do|does|did|when|what|where|will|have|has)\b.*\bmy (?!(?:pc|computer|laptop|phone|screen|cat|dog|baby|car|windows|browser)\b)");
    static string Payload(string x){
        x=Ends(x);
        // The reason for a search is not part of it. "Why ... because" is a question about one.
        if(!Is(x,@"^(?:why|what|is|does)\b"))x=Swap(x,@"^(?<x>\S+ \S.*?),? (?:because|cause|'cause|so (?:that )?(?:i|we)) (?:i|we|my|it|he|she|they|the)\b.*$","${x}");
        // "Some nights" and "like a virgin" are titles. Of "some lofi beats" two words are left.
        x=Swap(x,@"(?<=\S) and (?:see|tell me|show me|check) what\b.*$","");
        for(int i=0;i<3;i++)x=Ends(Swap(Swap(x,@"^(?:(?:some|something like|like(?! an?\b)|for)[ ,]+(?=\S+ \S)|(?:um+|uh+)[ ,]+(?=\S))",""),@"(?<=\S)(?<!\b(?:for|say|says|saying|mean|means|spell|called|word|about|please)),? (?:please|real quick|for me|thank you|thanks)$",""));
        return x;
    }

    // ---- Names that were heard almost right --------------------------------------------------
    static readonly Dictionary<string,string> Heard=new(){
        ["crome"]="Google Chrome",["grome"]="Google Chrome",["crom"]="Google Chrome",["chrom"]="Google Chrome",["krome"]="Google Chrome",["googlecrom"]="Google Chrome",["googlegrome"]="Google Chrome",["googlechrom"]="Google Chrome",
        ["youtoo"]="YouTube",["youtwo"]="YouTube",["utube"]="YouTube",["youtub"]="YouTube",["yourtube"]="YouTube",
        ["nopad"]="Notepad",["knowpad"]="Notepad",["notepat"]="Notepad",["notebad"]="Notepad",["calc"]="Calculator",["pain"]="Paint",["mspaint"]="Paint",
        ["spotafly"]="Spotify",["spotifly"]="Spotify",["spotfy"]="Spotify",["spottyfi"]="Spotify",["spotted"]="Spotify",["microsofted"]="Microsoft Edge",["microsoftedgebrowser"]="Microsoft Edge"};
    static readonly string[] Common=["Google Chrome","Microsoft Edge","Notepad","Calculator","Spotify","File Explorer","YouTube","Wikipedia","Discord","Downloads","Documents","Pictures","Instagram","Facebook","Snipping Tool","CapCut"];
    static string? Named(string said,Func<string,string?> name){
        said=Swap(said.Trim(),@"'s$","");
        if(name(said) is {} exact)return exact;
        string letters=Swap(said.ToLowerInvariant(),@"[^\p{L}\p{N}]+","");
        if(Heard.TryGetValue(letters,out var known))return name(known);
        if(letters.Length<6)return null;
        var near=Common.Where(c=>Distance(letters,c.Replace(" ","").ToLowerInvariant())<=(letters.Length>9?2:1)).ToArray();
        return near.Length==1?name(near[0]):null;
    }
    static int Distance(string a,string b){
        if(Math.Abs(a.Length-b.Length)>2)return 9;
        var d=new int[a.Length+1,b.Length+1];
        for(int i=0;i<=a.Length;i++)d[i,0]=i;for(int j=0;j<=b.Length;j++)d[0,j]=j;
        for(int i=1;i<=a.Length;i++)for(int j=1;j<=b.Length;j++)d[i,j]=Math.Min(Math.Min(d[i-1,j],d[i,j-1])+1,d[i-1,j-1]+(a[i-1]==b[j-1]?0:1));
        return d[a.Length,b.Length];
    }

    // ---- Started again: "go to, go to the third tab" --------------------------------------------
    internal static string Restart(string text,Func<string,string?> name){
        if(text.Length>300 || text.IndexOfAny(['"','\u201c'])>=0 || Content(text))return text;
        // A recognizer often drops the comma of "No, Edge" and "No, open Edge".
        var bare=Regex.Match(text,@"^\s*(?<no>no|nope|wait|sorry|actually|oops) (?<x>(?:(?:the|i (?:said|meant|mean)|make (?:it|that)) )?(?<n>[^,.!?]+?)(?: instead| please)?)[.!]*\s*$",Opt);
        if(bare.Success && (Named(bare.Groups["n"].Value,name)!=null || Is(bare.Groups["n"].Value,@"^(?:open|turn|scroll|play|mute|set|search|go) \S") && Whole(bare.Groups["n"].Value,name)!=null))text=bare.Groups["no"].Value+", "+bare.Groups["x"].Value;
        text=Corrections(text,name);
        var parts=Regex.Split(text.Trim(),@"\s*(?:[,.\u2026]+|\s[-\u2014\u2013]+)(?:\s+|$)").Where(p=>p.Length>0).ToList();
        parts.RemoveAll(p=>parts.Count>1 && Is(p,@"^(?:um+|uh+|erm+|hmm+)$"));
        bool changed=false;
        // "No, down, down".
        for(int i=parts.Count-1;i>1;i--)if(parts[i].Length<16 && parts[i].Equals(parts[i-1],StringComparison.OrdinalIgnoreCase)){parts.RemoveAt(i);changed=true;}
        for(int i=0;i+1<parts.Count;i++){
            if(Join(parts[i],parts[i+1],name) is not {} joined)continue;
            parts[i]=joined;parts.RemoveAt(i+1);changed=true;i=-1;
        }
        // "Google, google" loses its comma to some recognizers.
        string whole=changed?string.Join(", ",parts)+(text.EndsWith('?')?"?":""):text;
        return Swap(whole,@"^(?<w>open|close|go|scroll|search|google|turn|set|mute|press) \k<w>\b","${w}");
    }
    // People explain a correction while they make it. The rule for corrections needs only its two halves.
    static string Corrections(string text,Func<string,string?> name){
        const string no=@"(?<no>,? (?:no+|nope|wait|no wait|actually|sorry|hold on)[,.]*)";
        text=Swap(text,no+@" (?:i'm sorry|my bad|not that(?: one)?|that's (?:way )?too (?:much|loud|quiet|low|high|bright|dark)|what's it called|what is it called|what's the name)[,.]+ (?=\S)","${no} ");
        text=Swap(text,@"(?<=\S), that's (?:way )?too (?:much|loud|quiet|low|high|bright|dark)[,.]+ (?=\S)",", no, ");
        text=Swap(text,no+@" (?:let's (?:say|do|try|go with)|let me (?:use|try|do)|i(?:'d| would) rather have) (?=\S)","${no} ");
        text=Swap(text,@",? (?:or )?(?:on second thoughts?|(?:or )(?:actually )?you know what)[,.]+ (?=\S)",", no wait, ");
        // "Search and play workout music": the search is how to find it.
        text=Swap(text,@"^(?<lead>(?:please |can you |could you )*)search(?: (?:the (?:web|internet)|online|you ?tube))? and (?=(?:play|put on|show|display|find|open)\b)","${lead}");
        text=Swap(text,@"(?<=\btab\b.*\b(?:open|make) a new )one\b","tab");
        text=Swap(text,@"(?<=\bit )(?:louder|quieter|softer)"+no+@" (?=(?:louder|quieter|softer)\b)","");
        // "Turn it down. Sorry, I was talking to my computer."
        text=Swap(text,@"(?<=\S[.!?]) (?:no|sorry|oh)[,.]* (?:sorry[,.]* )?i(?:'m| was) (?:just )?(?:talking|speaking) to [^.!?]+[.!?]*$","");
        var moved=Regex.Match(text,@"^(?<x>.*\bsearch )(?:google|you ?tube)(?<for> for .+?)"+no+@" (?:on )?(?<site>google|you ?tube)[.!?]*$",Opt);
        if(moved.Success)text=moved.Groups["x"].Value+moved.Groups["site"].Value+moved.Groups["for"].Value;
        var rather=Regex.Match(text,@"^(?<do>.+?) (?:instead of|rather than) (?<not>[^,.]+)[.!?]*$",Opt);
        return rather.Success && Whole(rather.Groups["do"].Value,name) is {} wanted && Is(wanted,"^(?:open|go to)\\b")?wanted:text;
    }
    static string? Join(string first,string then,Func<string,string?> name){
        string[] a=Words(first),b=Words(then);
        if(a.Length is 0 or >6 || b.Length==0)return null;
        // Said twice, or the start of what follows.
        if(b.Length>=a.Length && Starts(a,b) && (b.Length>a.Length || Whole(then,name)!=null))return then;
        // "I need to, can you open the calculator?"
        if(Is(string.Join(' ',a),@"^(?:so |okay |and )?(?:i|we)(?:'m| am| are)? (?:just )?(?:need to|was gonna|was going to|want to|wanna|have to|gotta|need|want|gonna|going to|was)$"))return then;
        // "Chrome. Open Chrome."
        if(a.Length<=2 && b.Length>a.Length && a.All(b.Contains) && Whole(then,name)!=null)return then;
        if(Is(string.Join(' ',a),"^(?:the )?(?:volume|sound|music)$") && Is(string.Join(' ',b),"^turn it (?:up|down)"))return then;
        // "Turn the bright, turn the brightness to sixty". Two complete requests are not a restart.
        int same=0;while(same<a.Length && same<b.Length && a[same]==b[same])same++;
        if(same>0 && a.Length<=4 && a.Length-same<=1 && Whole(first,name)==null && !Is(first,@"\b(?:don't|not|never)\b"))return then;
        // "Set the volume to, to twenty five", "open the calc, the calculator".
        for(int k=Math.Min(3,Math.Min(a.Length-1,b.Length));k>0;k--)
            if(Starts(a[^k..],b) && (a[^k..].Length>1 || a[^1].Length>1) && (k==b.Length?a[^1]!=b[k-1]||Whole(first,name)==null:true)){
                var kept=first.Split(' ',StringSplitOptions.RemoveEmptyEntries);
                return kept.Length==a.Length?string.Join(' ',kept[..^k])+" "+then:null;
            }
        return null;
    }
    static bool Starts(string[] a,string[] b){
        if(a.Length>b.Length)return false;
        for(int i=0;i<a.Length-1;i++)if(a[i]!=b[i])return false;
        return a[^1]==b[a.Length-1] || a[^1].Length>=3 && b[a.Length-1].StartsWith(a[^1],StringComparison.Ordinal);
    }

    // ---- Several requests: "turn it down and then open Spotify" ------------------------------------
    static string[]? Chain(string text,Func<string,string?> name){
        string s=Swap(Core(text),@"^first(?: of all)?,? ","");
        // "Create alarms for 8 pm and 9 pm" are two.
        if(Regex.Match(s,@"^(?:i (?:need|want) |set |create |make |add |start )(?:up )?(?:me )?(?:an? |one |the |my |two )?alarms?(?: set)? (?:for|at) (?<a>[\w:. ]{1,16}?)(?<am> ?[ap]\.?m\.?| in the (?:morning|afternoon|evening)| at night)? and (?:(?:another|one|a second|an alarm)(?: one)?(?: set)? )?(?:for |at )?(?<b>[\w:. ]{1,16}?)(?<pm> ?[ap]\.?m\.?| in the (?:morning|afternoon|evening)| at night)?$",Opt) is {Success:true} two && OnClock(two.Groups["a"].Value) && OnClock(two.Groups["b"].Value) &&
            // "11 and 1 pm" are not both in the evening.
            (two.Groups["am"].Success || !two.Groups["pm"].Success || HourOf(two.Groups["a"].Value) is var first && HourOf(two.Groups["b"].Value) is var second && first<=second))
            return ["set an alarm for "+two.Groups["a"].Value+(two.Groups["am"].Success?two.Groups["am"].Value:two.Groups["pm"].Value),"set an alarm for "+two.Groups["b"].Value+(two.Groups["pm"].Value)];
        var parts=Regex.Split(s,@",?\s+(?:and (?:then )?(?:after that,? )?(?:also )?|then |after that,? )",Opt);
        if(parts.Length is <2 or >3)return null;
        var found=parts.Select(p=>Whole(p,name)).ToArray();
        if(found.Any(f=>f==null))return null;
        // Closing, typing and keys act on what is in front. After another step that may be something else.
        if(found.Skip(1).Any(f=>Is(f!,"^(?:close|press|undo|redo|select|minimize|maximize)\\b")))return null;
        return found!;
    }

    static int HourOf(string s){
        string w=Regex.Match(s,@"^(?:\d{1,2}?(?=[:.]?\d\d$|$)|[a-z]+)",Opt).Value.ToLowerInvariant();
        int n=int.TryParse(w,out int d)?d:Array.IndexOf(["","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve"],w);
        return n==12?0:n;
    }
    static bool OnClock(string s)=>Is(s,@"^(?:(?:\d{1,2}(?:[:.]?\d\d)?|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve)(?: (?:thirty|fifteen|forty[ -]five))?|noon|midnight|midday)$");

    // ---- A request with a reason or a remark to someone else ------------------------------------------
    const string Told=@"\b(?:said|says|say|saying|told|tells|tell (?:him|them|you)|asked|asks|typed|types|wrote|reads|called|means?|word|words|phrase|command|example|lyrics?|video|if|when|whenever|after|before|until|till|once|unless|tomorrow|yesterday|later|tonight|next week|remember|remind|forget|imagine|suppose|pretend|should|would|might|maybe|wonder|how|why|joke|joking|kidding|goes|went|yells?|yelled|yelling|shouts?|shouted|shouting|screams?|screamed|screaming|sang|sings?|singing|the line|(?:he|she|they|people|everyone) go|keeps?|kept|repeats?|repeating|telling|label(?:l?ed)?|labels|instructions?|steps?|rules?|quot(?:e|es|ing))\b|\b(?:is|are|was|were|he's|she's|it's|they're|all|i'm) like\b";
    const string TakesBack=@"^(?:no|nope|nah|don't|do not|never ?mind|wait|stop|cancel|not (?:yet|now|that|this|it|really)|actually|my (?:bad|mistake)|oops|whoops|rather|or|and|but|then|also|instead|except|unless|if|when|after|before|i mean|i meant|sorry|scratch|forget|undo)\b(?!,? i was (?:talking|speaking))|\b(?:changed my mind|never ?mind|forget (?:it|that|about)|(?:it's|that's|we're|i'm) (?:fine|good|okay|ok|enough|wrong)\b|don't (?:do|need (?:you|it to))|(?:don't|do not) think so|(?:guess|hope|think|believe) not\b|hope you|you wish|take (?:that|it) back|still (?:need|want|using|reading|have)|not (?:done|finished|ready|sure|what)|bad idea|stupid|dumb|a mistake|too early|joking|quoting|got you|oh no|hold on|hang on|my ass|be the day|that's (?:the|my|what)\b|crazy|yeah,? right|as if|no way|in your dreams|but (?:keep|leave|don't|not|do not)|(?:didn't|don't|did not|do not) (?:want|mean|say|ask)|i'd rather|not yet|just kidding|i said)";
    const string Doing=@"^(?:compose|draft|tweet|post|schedule|upload|attach|record|translate|open|close|type|write|click|press|play|pause|scroll|go|turn|set|put|make|search|find|google|move|copy|paste|send|call|read|show|delete|save|select|drag|reply|email|create|add|remove|start|resume|mute|unmute|minimi[sz]e|maximi[sz]e|download|install|book|buy|order|switch|change|use|try|do|keep|leave)\b";
    static string? Around(string text,Func<string,string?> name){
        // Whole sentences: one request, and the rest is for someone else.
        var lines=Regex.Split(text,@"(?<=[.!?])\s+").Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
        if(lines.Length is >1 and <5){
            string? only=null;int at=-1;
            for(int i=0;i<lines.Length;i++){
                var found=Whole(lines[i],name) ?? Clause(lines[i],name);
                if(found==null)continue;
                if(only!=null)return null;
                only=found;at=i;
            }
            if(only==null || Careful.IsMatch(only) && lines.Where((_,i)=>i!=at).Any(l=>!Harmless(l)))return null;
            for(int i=0;i<lines.Length;i++){
                if(i==at)continue;
                string other=Core(lines[i]);
                if(Is(other,Doing) || Dictates(other) && !Is(other,"^tell (?:her|him|them|mom|dad)\\b"))return null;
                if(i>at && Is(other,TakesBack))return null;
                if(i<at && (Is(other,@"\b(?:said|says|say|like|told me|typed|reads|wrote|step is|word is|goes|went|yells?|yelled|yelling|shouted|shouting|screamed|telling me)$") || Is(lines[i],@"^(?:if|when|before|after|unless|don't|do not|never|remember|remind)\b")))return null;
            }
            return only;
        }
        return lines.Length==1?Clause(text,name):null;
    }
    // Closing, keys, undo and select can lose work. Around those only politeness or a clear reason may be left out.
    static readonly Regex Careful=new(@"^(?:close|press|undo|redo|select)\b",Opt);
    static bool Harmless(string rest)=>Core(rest) is var s && (s.Length==0 || Is(s,"^(?:"+Filler+"|"+Tail+")$") ||
        !Is(s,TakesBack) && !Is(s,Told) && !Is(s,@"\b(?:don't(?! need)|do not|not|never|wait|but|you)\b") && Is(s,@"^(?:(?:i|we) (?:already|don't need (?:it|this|that)(?: anymore| any more)?$)|(?:i|we)(?:'m| am|'re| are|'ve| have) (?:already |all )?(?:done|finished|through|read|seen|bored)\b|(?:since|because) (?:i|we)(?:'m| am|'re| are) (?:done|finished)\b|(?:yeah|yes|no|okay|ok)?,? ?i'll be (?:right )?(?:there|back)\b)"));
    static string? Clause(string text,Func<string,string?> name){
        string? found=Inside(text,name,out string around);
        return found!=null && Careful.IsMatch(found) && !Harmless(around)?null:found;
    }
    static string? Inside(string text,Func<string,string?> name,out string around){
        around="";
        // "Scroll down because I want to read the rest".
        var m=Regex.Match(text,@"^(?<do>.+?),? (?:because|cause|'cause|since|so (?:that )?(?=(?:i|we|he|she|they|it|my|the)\b))\b(?<why>.+)$",Opt);
        if(m.Success)around=text[m.Groups["do"].Length..].Trim(' ',',');
        if(m.Success && Whole(m.Groups["do"].Value,name) is {} reasoned && !Is(m.Groups["why"].Value,@"\b(?:never ?mind|forget it|changed my mind|stupid|dumb|crazy|bad)\b") && !Is(m.Groups["why"].Value,TakesBack) && !Is(m.Groups["why"].Value,Told))return reasoned;
        // "My eyes hurt so set the brightness to twenty", "I'm bored, so open YouTube".
        foreach(Match so in Regex.Matches(text,@",?\s+(?:and |but )?(?:so|anyway|anyways)\b,?\s+",Opt).Reverse())
            if(Whole(text[(so.Index+so.Length)..],name) is {} after){around=text[..so.Index];return Lead(around)?after:null;}
        for(int comma=text.LastIndexOf(", ",StringComparison.Ordinal);comma>0;comma=text.LastIndexOf(", ",comma-1,StringComparison.Ordinal)){
            string before=text[..comma],after=text[(comma+2)..];
            if(Whole(after,name) is {} last){around=before;return Lead(before)?last:null;}
            // "You can close this tab, I already read it".
            if(Whole(before,name) is {} first){
                around=after;
                return Is(after,@"^(?:i|i'm|i've|you|it|it's|she|she's|he|he's|we|we're|they|they're|my|this|that|that's|there|there's)\b") && !Is(after,TakesBack) && !Is(after,Told)?first:null;
            }
        }
        return null;
    }
    // A statement or a call for attention. It may not limit, report or question the request.
    // "I need to write something down" gives a reason. It is not a request to write.
    static bool Lead(string before)=>(Is(before,@"^(?:"+Filler+@"[\s,]+)*i(?:'m| am)? (?:need to|have to|gotta|want to|wanna|gonna|going to)\b")?Swap(before,"^(?:"+Filler+@"[\s,]+)*",""):Core(before)) is var said && !Is(said,Told) && !Is(said,Doing) && !Dictates(said) && !Is(before,@"\?|\b(?:don't|do not|never) (?!know|like|have|see|feel|understand)\w+|^(?:no|wait|not)\b") &&
        !Is(said,@"\b(?:to|like|can't|cannot|won't|refuse|if|that|is|let me)$") &&
        Is(said,@"^(?:i|i'm|i've|i'll|my|it|it's|the|this|that|that's|we|we're|he|she|they|there|there's|since|watch|hold|one|give me|mom|dad|look|check|see|"+Filler+@")\b");
}
