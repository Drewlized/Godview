using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Is this a request, or is someone just telling something? One answer for every part of the program that acts on words.
/// It looks at the form of the sentence, not at what the program can do. Pure code that needs no other file.
/// </summary>
internal static class Asked
{
    internal enum Kind{
        /// <summary>Neither: "louder", "the next song", "word count in the menus". The caller's own words decide.</summary>
        Open,
        /// <summary>It asks for something to be done, also in its last part: "I already bought milk, take it off the list".</summary>
        Order,
        /// <summary>It wants to know something: "how far is the zoo", "why did you close that". Look it up or answer, but change nothing.</summary>
        Question,
        /// <summary>Words for somebody, for a box or for later: "tell Anna to close the shop", "write that …", "remind me to …". What they hold is no request.</summary>
        Passed,
        /// <summary>A fact, a story, a habit, an opinion, a no, or somebody else's order: "the volume is up", "she added eggs yesterday". Do nothing.</summary>
        Told}

    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static bool Is(string text,string pattern)=>Regex.IsMatch(text,pattern,Opt);

    const string Filler=@"(?:(?:hi|hey|hello|hey you) (?:there|again)|please|just|um+|uh+|er+|hm+|mm+|oh|ah|well|so|ok|okay|alright|all right|right|hey|hi|hello|yo|now|then|and|also|but|or|yes|yeah|yep|yup|no(?! need)|nope|sorry|actually|maybe|perhaps|quickly|quick|kindly|instead|again|anyway|first|next|finally|thanks|thank you|great|good|nice|cool|perfect|wait|hold on|never ?mind(?: that| it)?|scratch that|orbit|god ?view|computer|go ahead(?: and)?|do me a favou?r(?: and)?|be a dear and|be so kind and|real quick|on second thought|you know what|like|after (?:that|this)|by the way|one more thing)";
    static readonly Regex Lead=new("^(?:"+Filler+@"(?:[\s,.!:;\u2026-]+|$))+",Opt);
    static readonly Regex Tail=new(@"(?:[\s,]+(?:please|thanks|thank you|for me|now|okay|ok|then|will you|would you|could you|can you))+$",Opt);

    // What people do with a program, a page, a file or a list. Verbs that aren't here are known by their shape.
    const string Verb=@"(?:open|reopen|close|shut|launch|start|run|begin|show|hide|display|view|see|switch|change|jump|move|skip|head|navigate|return|visit|enter|leave|exit|quit|end|pull|bring|take|get|fetch|give|press|click|double[- ]click|right[- ]click|left[- ]click|tap|hit|push|select|pick|choose|check|uncheck|tick|untick|toggle|turn|enable|disable|activate|deactivate|set|put|make|fit|zoom|scroll|flip|swipe|slide|expand|collapse|maximi[sz]e|minimi[sz]e|refresh|reload|update|upgrade|install|uninstall|load|search|google|look|find|sort|order|filter|group|arrange|play|pause|stop|resume|shuffle|repeat|replay|continue|keep|go|mute|unmute|silence|add|create|remove|delete|erase|clear|empty|wipe|cross|scratch|strike|reset|undo|redo|save|download|upload|print|share|send|forward|archive|mark|star|follow|subscribe|unsubscribe|copy|paste|cut|rename|edit|fill|use|apply|submit|sign|log|join|track|compare|read|speak|translate|describe|explain|summari[sz]e|drag|drop|crop|rotate|resize|highlight|underline|bold|insert|increase|decrease|raise|lower|boost|crank|adjust|dim|brighten|lock|unlock|restart|reboot|sleep|wake|connect|disconnect|pair|record|capture|screenshot|draw|paint|convert|calculate|count|cancel|decline|accept|reject|answer|hang|dial|book|buy|schedule|plan|attach|replace|fix|clean|try|do (?=(?:it|that|this|the|a|an|my|some|another|all|me)\b)|finish|time (?=(?:me|\d|a |an |one|two|three|four|five|ten|for))|snooze|roll|toss|throw (?=(?:a|some|the|two|\d) (?:dice|die|coin))|swap|merge|split|rewind|fast[- ]forward|fire up|move on to|watch|listen|put|get rid|tell (?:me|us)|have a (?:quick |good )?look|let me (?:see|hear|know|have|look))";
    static readonly Regex Starts=new("^"+Verb+@"\b",Opt);
    // "Play is important", "copy and paste is a great invention", "open source software is great". "Show me what is in it" is an order.
    static readonly Regex Noun=new("^"+Verb+@"(?: (?!(?:what|who|when|where|which|why|how|if|whether|that|because|before|after|until|while|once|it|this|these|those|me|us|the|a|an|my|our|your|his|her|their|and(?! \w+ is an? )|can|could)\b)[\w'-]+){0,4}? (?:is|are|was|were|isn't|aren't|wasn't|has|had|takes|sucks|seems|looks|feels|makes|costs|gets|always|never)\b",Opt);
    // "Swap these two pictures", "flip this photo": the thing follows the verb with "the", "my" or "this".
    static readonly Regex Shape=new(@"^(?!(?:in|on|at|with|without|after|before|for|from|by|about|during|under|over|into|onto|through|between|behind|beside|near|against|until|till|since|except|besides|despite|above|below|across|along|around|inside|outside|off|per|via|within|like|love|hate|enjoy|miss|want|need|prefer|wish|hope|know|think|believe|guess|remember|forget|imagine|suppose|say|tell|thank|thanks|blame|screw|damn|bless|"+
        @"is|are|was|were|am|be|been|has|have|had|do|does|did|can|could|will|would|should|shall|may|might|must|when|while|where|if|because|but|or|nor|not|no|never|what|which|who|whose|whom|how|why|that|as|than|though|although|whenever|once|unless|"+
        @"all|both|half|even|only|maybe|perhaps|twice|again|also|too|very|quite|almost|exactly|i|you|he|she|we|they|it|this|these|those|the|my|our|your|his|her|their|its|there|here|wow|haha|lol|aww|yes|yeah|well|same|such|to|of|everyone|everybody|someone|somebody|nobody|nothing|people|mom|dad|today|yesterday|tomorrow|last)\b|\w+(?:ing|ed|ly|s)\b)[a-z]{3,} (?:the|my|our|this|that|these|those|both|all|every|it|them)\b(?!')",Opt);

    // Ways to ask. What follows is looked at on its own.
    static readonly Regex Asks=new("^(?:"+Filler+@"[\s,]+)*(?:"+
        @"(?:can|could|will|would) you (?:(?:please|just|maybe|quickly|possibly|like|uh|um|also|be able to|be so kind (?:as )?to|be an? \w+ and),? )*(?!ever\b|believe\b|imagine\b|mind\b|be\b|have\b|say\b)|(?:i|we) (?:really |just |only |also |still |now )*(?:want|need|would like|'d like|would love|'d love|wanna) (?:you )?to (?!tell you|give you|be\b|know (?:how|why)|go to (?:sleep|bed)|become|learn)|(?:i'd|we'd) (?:really |just )?(?:like|love) (?:you )?to (?!tell you|give you|be\b)|i(?:'m| am)? ?gonna need you to |i(?:'m| was| am)? (?:wondering|wonder|hoping|hope) (?:if |whether )?(?:you |we )(?:could |can |would |might )|i(?:'d| would) (?:really )?(?:appreciate it|be (?:happy|glad|grateful)|love it) if you (?:could |would )?|i (?:think|guess|suppose) (?:you|we|it's time) (?:should |can |could |to )|(?:i|we) (?:already |just )?(?:said|told you|asked you)(?: to)? (?!no\b|that\b|i\b)|(?:what|all) (?:i|we) (?:really )?(?:want|need) (?:you to do )?(?:right now |now )?is (?:for you )?(?:to )?(?="+Verb+@"\b)|if you (?:wouldn'?t|don'?t) mind |what if (?:you|we) |any (?:way|chance) (?:you|we) (?:can|could) |i(?:'d| would) rather (?:you )?|"+
        @"let'?s |let us |would you mind |do you mind |mind |how about (?:you |we )?|what about |help me (?:to )?|are you able to |you (?:can|may|could|should|might want to|have to|need to|must) (?:just |please |also |now |probably |maybe )*)",Opt);
    // Those that people also say about anything else. Then it has to be a thing on a computer.
    static readonly Regex Softly=new("^(?:"+Filler+@"[\s,]+)*(?:"+
        @"why (?:don'?t|not|do not|won'?t)(?: (?:you|we))?(?: just)? |(?:don'?t|do not|never) forget to |(?:do|did) you (?:think|suppose|reckon) (?:you|we) (?:could|can|might|should) (?:maybe |please |just )?|(?:is|would) it (?:be )?(?:at all )?(?:possible|okay|ok|all right|alright)(?: for you)? (?:to|if you|that you) (?:could |would |please |just )?|"+
        @"(?:is|would) there (?:be )?(?:a|any|some) (?:way|chance|possibility)(?: (?:for you to|to|that you (?:can|could)|you (?:can|could|might)|of you|we (?:can|could)))? (?:please |just )?|(?:(?:can|could|may|might|shall) (?:i|we)|should we) (?:please |just |maybe )?|it(?:'d| would) help if (?:you |we )?|time to |i(?:'m| am) (?:just )?(?:looking for|trying to (?:find|see|get|open|reach|close|\w+)|gonna need) |it(?:'d| would) (?:be |really be )(?:great|nice|good|lovely|helpful|cool|awesome|amazing|perfect) if (?:you|we) (?:could |would |can )?|"+
        @"we (?:should|could|can) (?:maybe |just |probably )?|i (?:really )?(?:must|have to|gotta|have got to|'ve got to) |we (?:have to|must|gotta) |(?:be|make) sure (?:to |you |that )?|(?:when(?:ever)?|once|as soon as|if) (?:you(?:'re| are)? (?:can|could|ready|have (?:a |the )?(?:second|sec|minute|moment|time|chance)|get (?:a |the )?(?:second|minute|moment|chance)|don'?t mind|done|finished)|possible|it'?s (?:possible|okay|ok|alright|not too much trouble))[\s,]+(?:please )?)",Opt);

    // A thing or a move on a computer. "Why don't we open a bakery" and "can I have the last slice" name neither.
    static readonly Regex Screen=new(@"\b(?:windows?|tabs?|pages?|(?:web ?)?sites?|browser|apps?|programs?|games?|files?|folders?|documents?|docs?|reports?|downloads?|desktop|screens?|displays?|monitors?|settings?|options?|menu|sidebar|taskbar|toolbar|icons?|buttons?|links?|box|bar|volume|sound|audio|music|songs?|tracks?|playlists?|albums?|podcasts?|videos?|movies?|films?|clips?|shows?|episodes?|captions|subtitles|"+
        @"full ?screen|do not disturb|pictures?|photos?|images?|screenshots?|slides?|slideshow|presentation|chart|table|sheet|spreadsheet|columns?|rows?|cells?|pop ?ups?|text|words?(?! with)|letters|font|aloud|out loud|lists?|results?|articles?|comments?|cart|form|e?mails?|inbox|messages?|chats?|(?:the|this|that|my|video) calls?|meetings?|appointments?|calendar|contacts?|notes?|notepad|calculator|paint|word(?! with)|google|search|look up|excel|powerpoint|outlook|chrome|edge|firefox|explorer|spotify|youtube|netflix|discord|steam|teams|zoom|clock|timers?|alarms?|reminders?|camera|mic(?:rophone)?|wi-? ?fi|bluetooth|printer|"+
        @"(?:night|dark|light|airplane|focus) (?:light|mode)|brightness|computer|pc|laptop|recording|attachment|map|search|player|bookmarks?|history|recycle bin|trash|recipe|book)\b|"+
        @"^(?:(?:[\w-]+(?: [\w-]+){0,2}) (?:it|this|that|these|those|them|everything|another one)(?: (?:one|all))?(?: (?:up|down|off|on|out|back|again|over|away|now|please|then|for (?:me|us)|a (?:bit|little|notch)|louder|quieter|bigger|smaller|and .+|to .+|in .+|with .+|by .+))*$|(?:scroll|go|page|zoom|move)(?:ed|ing)? (?:up|down|in|out|back|forward|left|right|further|to the (?:top|bottom|end|start|next|previous|last))\b|(?:(?:press|hit|click|tap) \w+|pause|play|resume|stop|mute|unmute|undo|redo|refresh|reload|copy|paste|save|next|back|enter|hang up|keep (?:going|scrolling|reading|playing))(?:d|ed)?(?: (?:please|now|again|one|then|here|for me))*$)",Opt);
    static readonly Regex Program=new(@"\b(?i:open|opened|launch|launched|start|started|close|closed|switch to|switched to|go to|pull up|bring up|show me|get|use) (?i:up |the |my )?\p{Lu}\w+",RegexOptions.CultureInvariant);
    static readonly Regex Life=new(@"\bor\b|\b(?:every (?:day|night|week|year)|sometimes?|someday|some day|one day|always|at (?:home|school|night|my age)|without (?:money|help|a key)|in (?:winter|summer|spring|autumn|the rain|real life)|on (?:earth|mars))\b|^(?:leave|let|help) (?:me|us|him|her|them) (?:alone|be)\b|^call (?:him|her|them|it)\b|^\w+(?: \w+)? your\b|^(?:keep it up|move on|cheer up|calm down|hurry up|come on|grow up|sit down|shut up)$",Opt);
    // What only somebody in the room can do.
    static readonly Regex Room=new(@"^(?:open|close|shut|lock|unlock|clean|wash|knock on|turn (?:on|off)|switch (?:on|off)) (?:the |your |that |my |our |a )?(?:front |back |car |garage |kitchen )?(?:door|gate|oven|stove|fridge|curtains?|blinds?|shop|store|bakery|restaurant|school|car|kettle|tap|dishes|trunk)s?\b(?! (?:app|page|site|tab|window|file|folder))|^open up$|^turn (?:(?:on|off) )?(?:the |your )?tv\b|^(?:go|get) (?:to )?(?:bed|sleep|hell|home|out of here)$",Opt);
    static bool Onscreen(string act)=>!Life.IsMatch(act) && !Room.IsMatch(act) && (Screen.IsMatch(act) || Program.IsMatch(act));

    // What can't be taken back, or ends something for good. It needs a plain request: "is it okay to delete this file" wants
    // advice, and "did you finish the report? Send it to Dave" speaks to somebody else.
    const string Lasts=@"\b(?:delet(?:e|es|ed|ing)|eras(?:e|ed|ing)|wip(?:e|ed|ing)|get(?:ting)? rid of|empty|emptied|discard|uninstall|format(?! (?:menu|tab|painter))|reset|send|sent|submit|post|publish|tweet|forward (?:it|this|that|the|my|these|those)|reply|answer|decline|reject|buy|order(?! by)|pay|book (?:it|this|that|a|the)|subscribe|unsubscribe|block|share|leave (?:the|this|that|my) (?:call|meeting|chat|group|channel|server|room|class)|hang(?:ing)? up|end (?:the|this|that|my) (?:call|meeting|chat|stream)|shut (?:it |this |the \w+ |my \w+ )?down|shutdown|power off|restart|reboot|sign (?:me )?out|log (?:me )?(?:out|off))\b";
    static readonly Regex NoWayBack=new(Lasts,Opt);
    // Said to somebody in the room: "who left the window open, close it", "were you cold, close the window".
    static readonly Regex Around=new(@"^(?:(?:so|hey|and|but)[, ]+)*(?:who (?:left|are|opened|closed|took)|(?:are|were) (?:you|they|the (?:kids|children)))\b|\b(?:doors?|lights|lamps?|oven|stove|kitchen|fridge|cold|chilly|freezing|rain(?:s|ing)|snow(?:s|ing)|crying)\b",Opt);

    // "Why are you crying, stop it", "is this your phone, unlock it": about a person, and what follows is for that person.
    static readonly Regex Person=new(@"^(?:have you (?:seen|read|tried|been|eaten|met)|(?:are|were) (?:the|your|my) (?:kids|children|boys|girls|parents|guests|neighbou?rs)|why are you \w+ing|(?:is|was) (?:this|that|it) your|(?:what|why|where|when) (?:did|does|is|was) (?:he|she|they)|(?:shall|should) we (?:sell|watch (?:a|some)|eat|drink|paint (?:the|our)|build|visit|meet|invite|cook))\b|\b(?:yesterday|last (?:night|week|month|year)|years ago)$",Opt);

    // Somebody else's words, a story or an example. Whatever comes after it is theirs.
    static readonly Regex Quotes=new(@"\b(?:says?|said|saying|told|asked(?! for)|asks(?! for)|goes(?= *$)|went like|yell(?:s|ed)?|shout(?:s|ed)?|wrote|whisper(?:s|ed)?|scream(?:s|ed)?|the sign read|texted|if i|if he|if she|suppose|imagine|for example|for instance|when people|like when|in the (?:game|movie|film|book|story|series)|(?:recipe|instructions?|manual|tutorial|lyrics|line|words) (?:is|are|was|were|goes?)|i love that line|is called|was called|titled|common mistake|everybody does)\b",Opt);
    static readonly Regex Family=new(@"^(?:hey |ok |okay |please |come on |wait (?:a (?:second|minute) )?|(?:thanks|sorry) )*(?:mom|mum|mama|dad|papa|daddy|mommy|guys|kids|children|everyone|everybody|honey|hon|sweetie|sweetheart|babe|baby|darling|dear|buddy|bro|dude|man|son|grandma|grandpa|boys|girls|ladies|alexa|siri|cortana|hey google)\b[\s,!]+(?=\w)|(?:^|\s)(?:honey|sweetie|babe|darling),|^(?!(?i:"+Filler+@"|"+Verb+@")\b)\p{Lu}\p{Ll}+, (?i:can you|could you|will you|would you)\b",RegexOptions.CultureInvariant);
    // Words for somebody or for a box. "Ask Google" and "tell me" are for this program.
    static readonly Regex Passes=new(@"^remind me\b|^(?:tell|ask|text|message|e-?mail|warn|inform|remind|invite|thank|congratulate) (?!me (?!to\b|that\b|about\b|when\b|in\b|at\b|on\b|tomorrow\b)|us (?!to\b)|for\b|(?:the )?(?:google|web|internet|bing)\b|(?:the |my |this |that |these |those |all )?(?:e?mails?|messages?|text)\b)|^let (?!me\b|us\b)(?:\w+ ){1,3}know\b|^(?:write|type|say|dictate|reply|respond|answer|note|jot down|post|tweet|comment)(?: back| down)? (?!(?:it|this|that|the (?:call|phone))$|(?:something|it|this|that) down)",Opt);

    const string Be=@"(?:is|are|was|were|isn't|aren't|wasn't|weren't|'s|'re|has|have|had|hasn't|haven't|does|doesn't|did|didn't|do|don't|won't|can't|cannot|couldn't|will|would|can|could|might|may|must|should)";
    // What a thing or a person does: "costs", "hurts", "rings". A plural name such as "downloads" isn't here.
    const string Does=@"(?:needs|wants|asks|says|goes|costs?|looks|feels|sounds|works|plays|prints|takes?|hurts|closes|opens|moves|keeps|gets|makes|leaves|arrives|lands|departs|seems|rings|ends|starts|stops|crashes|freezes|shows|saves|helps|sucks|sells|serves|runs|comes|gives|puts|tells|likes|loves|hates|knows|thinks|sits|stands|lives|means|says|reads|writes|sings|barks|cries|sleeps|eats|drinks|reminds|bought|went|came|got|made|took|put(?= (?:the|my|a|some|two|three|four|five|ten|\w+ on))|left|lost|won|broke|fell|rang|woke|gave|sent|wrote|saw|heard|found|forgot|kept|told|said|sold|ran|sat|stood|cost|hurt|let|set|began|grew|knew|thought|felt|met|paid|spent|slept|spoke|taught|threw|wore)";
    // "The browser crashed again", "my brother put cheese on the list". Not "the recently closed tabs".
    static readonly Regex Subject=new(@"^(?:(?:the|my|our|his|her|their|your|this|that|these|those|a|an|some|every|each|all|most|many|no|\w+'s) )(?:[\w'-]+ ){1,4}?(?:(?:always|never|usually|often|really|just|already|still|only|all|also) )?(?:"+Be+"|"+Does+@"|(?<!\b(?:recently|last|first|second|just|most|newly|already|the|a|an|my|and|or) )(?!speed|feed|need|red|bed|seed|embed|led|unread)\w{2,}ed)\b(?! ?-)|"+
        @"^(?:my|the|our|your|this|that|these|those|it|here|there|he|she|we|they|you)(?:'s|'re)? ?(?:"+Be+"|"+Does+@"|\w{2,}ed)\b|^(?:it|he|she|they|we|there|that|this|you)(?:'s|'re|'ve|'ll|'d)\b",Opt);
    const string Ask="what|when|where|which|who|whose|whom|how|why|is|are|am|was|were|do|does|did|has|have|had|can|could|will|would|should|shall|may|might|any";
    static readonly Regex Somebody=new(@"^(?!(?:"+Verb+@"|"+Ask+@")\b)[a-z]+ (?:to|from|in|on|about) (?:(?:the|my|our) )?\w+(?: \w+)? (?:is|are|was|were) \w+|^(?:she|he|they|we|you|it|nobody|no one|nothing|everybody|everyone|everything|someone|somebody|something|people|there)\b|^(?!(?:"+Verb+@"|"+Ask+@")\b)[a-z]+ (?:(?:always|never|usually|often|really|just|already|still) )?(?:is|are|was|were|has|had|isn't|aren't|"+Does+@"|[a-z]{2,}ed) (?:the|a|an|my|his|her|their|our|me|us|him|them|to|for|in|on|at|every|too|so|very|again|up|down|off|out|away|good|bad|hard|fun|better|great|expensive|funny|busy|weird|addictive)\b|^[a-z]+ing\b.*\b(?:is|are|was|were|"+Does+@")\b|^(?:got|had|received|went|been|saw|heard) (?!any\b)|^(?!(?:"+Verb+@"|"+Ask+@")\b)[a-z]+(?: [a-z]+){0,2} (?:is|are|was|were|isn't|aren't|takes?|costs?|sucks?|has|have)\b",Opt);
    // "I" with anything that is no wish.
    static readonly Regex Myself=new(@"^i(?:'m|'ve|'ll|'d)?\b(?! (?:really |just |only |also |still |now )*(?:need|want|wanna|would like|'d like|would love|gotta|have to|wonder|wish|have got to|no longer need|meant|asked for)\b|'d (?:really |just )?(?:like|love|rather|prefer)|'ll (?:have|take|go with)\b)",Opt);
    static readonly Regex Wish=new(@"^(?:i|we)(?:'d| would)? (?:really |just |only |also |still |now )*(?:need|want|wanna|like|love|prefer)\b|^i'll (?:have|take|go with)\b|^i (?:gotta|have to|have got to|no longer need|asked for)\b|^(?:what|all) (?:i|we) (?:really |just )?(?:want|need)(?: now)? is\b",Opt);
    // "I love clearing my list" and "I like Italian restaurants" are no wishes, "I'd like" is.
    static readonly Regex Taste=new(@"^(?:i|we) (?:really |just |also |still )*(?:like|love|enjoy|hate|prefer)\b(?! (?:it|this|that) (?:a (?:bit|little) )?\w+er$)|^(?:i|we)(?:'d| would)? (?:really |just )*(?:want|need|like|love) to (?:tell|give) you\b",Opt);
    // "It's too loud", "the text is too small", "the volume needs to go up", "pears should be on my list": said to have it changed.
    static readonly Regex Wrong=new(@"^(?:(?:it|this|that)(?:'s| is)|you(?:'re| are)|(?:the|my|this|that|these|those) (?:[\w-]+ ){0,2}?(?:volume|sound|music|audio|speakers?|video|song|text|font|letters|words|page|screen|picture|image|window|brightness|mouse|pointer|cursor|movie) (?:is|are)) (?:way |much |a (?:bit|little) |still |far )*too (?:loud|quiet|soft|low|high|small|big|tiny|large|dark|bright|slow|fast)\b(?! in (?:this|that|the) (?!video|app|song|game|call|tab|movie|clip)\w+$)|"+
        @"^(?:(?:the|my|this|that|these|those) )?(?:[\w-]+ ){1,7}?(?:should (?:be|have|go|get|stay|ring|start|show|play|say|open)|(?:needs?|has|have|ought) to (?:be|go|get|come|stay|move)|(?:could|can) (?:be|go|use|come)|belongs?|wants to be)\b|^(?:it|that|this|they|those) (?:belongs?|goes?) (?:on|in|to|into) (?:the|my)\b|\bwould be (?:\w+ )?(?:nice|great|good|ideal|perfect|best|fine|lovely|helpful|cool|awesome)$|^(?:she|he|we|they)(?:'d like| needs?| wants?)\b.*\b(?:lists?|song|video|movie|window|page|tab|file|screen|settings)\b|^some(?:body|one) (?:needs|has) to \w+ (?:the|this|that)\b|^i(?:'m| am) (?:done|finished) with (?:this|that|the|it)\b|^i can'?t (?:hear|see|read)\b",Opt);
    static readonly Regex Question=new(@"^(?:what|when|where|which|who|whose|whom|how|why|is|are|am|was|were|do|does|did|has|have|had|can|could|will|would|should|shall|may|might|isn't|aren't|don't you|doesn't|didn't|won't|wouldn't|couldn't|can't you|any idea|do you)(?:'s|'re|'ve|'d|s)?\b(?! (?:a|the|to) \w+$)",Opt);
    static readonly Regex No=new(@"^(?:(?:please|just|no) )*(?:don'?t(?! disturb)|do not(?! disturb)|never|not|no need|stop (?:asking|telling|saying)|without|instead of|rather than|forget (?:it|that|about))\b(?!.*\bforget to\b)|^(?!"+Verb+@"\b).*\b(?:i|we) (?:don'?t|do not|didn'?t|won'?t|wouldn'?t|never|'m not|am not)(?: \w+)? (?:want|think|need|going|like)\b",Opt);
    static readonly Regex If=new(@"^(?:if|when(?!'s\b| (?:is|are|was|were|does|do|did|will|can|could|should|would)\b)|whenever|once|unless|until|while|as soon as|every time|each time|the moment|because|since)\b|^(?:after|before)\b(?! (?:that|this)\b [a-z]+ )",Opt);
    // Spoken without a pause: "it is too loud in here turn the volume down", "my sister is calling can you pause the music".
    static readonly Regex Middle=new(@"(?<=\s)(?:(?:can|could|would|will) you (?!ever\b|believe\b|imagine\b|be\b)(?:(?:please|just|like|uh|um|also|maybe) )*(?:mind )?|(?<!\b(?:i|you|he|she|we|they|who|which|to|or|can|could|will|would|should|must|may|might|don't|doesn't|didn't|not|never|always|usually|often|sometimes|people|everybody|everyone|nobody|kids|the|a|an|my|our|his|her|their|your|this|that|these|those|of|for|with|no|is|are|was|were|be|that's|it's|i'm|quick|easy|hard|best|first|next|last|good|bad|nice|new|old|us|let|make|makes|made|help|if|when|once|before|after|while|until|as|than|how|in|at|by|from|open|close|"+"play"+@"),? )(?:(?:please|just|quick|now|then|honestly|also) )*)(?<do>"+Verb+@" (?:the|it|that|this|these|those|them|my|a|an|up|down|back|to|in|on|off|out|me|all|everything|what|whatever|for|another|[\w-]+)\b.*)$",Opt);
    static readonly Regex Finite=new(@"\b(?:"+Be+"|"+Does+@"|\w{2,}ed)\b|\bi (?:think|guess|keep|need|want|have|get|know)\b|'(?:s|m|re|ve|ll|d)\b",Opt);
    static bool RunOn(string q,bool condition=false)
    {
        if(Is(q,@"\b(?:always|usually|every (?:day|morning|night|time|evening|week)|used to|people)\b") || Quotes.IsMatch(q))return false;
        for(var m=Middle.Match(q);m.Success;m=Middle.Match(q,m.Index+1)){
            string before=q[..m.Index].Trim(),act=m.Groups["do"].Value;
            bool ask=Is(m.Value,@"^(?:can|could|would|will) you ");
            // "And" joins two orders, or two parts of a story. In a long sentence it is an order when a thing here follows.
            if(!ask && (!condition && !Finite.IsMatch(before) || before.Split(' ').Length<3 || Is(before,@"\band$") && before.Split(' ').Length<7))continue;
            // "After you mute it go ahead and open obs", "before you close notepad save what I have".
            if(condition && Is(act,@"^(?:open|save|launch|mute|unmute|pause|scroll|zoom|maximi[sz]e|minimi[sz]e)\b") && !Life.IsMatch(act) && !Room.IsMatch(act) && (Is(before,@"\bgo ahead and$") || Is(act,"^save (?:what|my|the|it|this|everything)\\b")))return true;
            if(ask?Does_(act):Onscreen(act) && !Noun.IsMatch(act) && !Is(act,"^"+Verb+@"\b (?:is|are|was|were|of|at|for (?!me|it|the|up))\b"))return true;
        }
        return false;
    }

    // "The reminders I have", "the movies that are playing": what comes behind the thing only says which one.
    static readonly Regex Which=new(@"(?<=^(?:(?:the|my|all|any|those|these) )?(?!(?:"+Ask+@"|"+Verb+@")\b)(?:\w+ ){0,2}\w{3,}) (?:(?:that|which|who) (?:i|we|you|is|are|was|were)|i|we)(?:'ve|'m|'re)?(?: (?:have|had|made|need|want|was|were|just|got|added|opened|saved|set|closed))\b.*$|(?<=^(?:(?:the|my|all|any|those|these) )?(?!(?:"+Ask+@"|"+Verb+@")\b)(?:\w+ ){0,2}\w{3,}) (?:that|which|who) (?:is|are|was|were|has|have)\b.*$",Opt);

    /// <summary>What kind of sentence this is.</summary>
    internal static Kind Of(string? said)
    {
        string text=Regex.Replace((said??"").Replace('\u2019','\''),@"\s+"," ").Trim();
        // Speech without its apostrophe: "dont", "don t", "i m".
        text=Regex.Replace(Regex.Replace(text,@"\b(do|does|did|is|are|was|were|wo|ca|could|would|should|has|have)n ?t\b(?<!\b(?:want))","$1n't",Opt),@"\b(i|you|we|they|he|she|it|that|what|who) (m|re|ve|ll|s|d)\b","$1'$2",Opt);
        // Said twice while thinking: "can you can you", "op open".
        text=Regex.Replace(Regex.Replace(text,@"\b((?:can|could|will|would) you) \1\b","$1",Opt),@"^([a-z]{2,3}) (?=\1[a-z])","",Opt);
        if(text.Length is 0 or >400)return Kind.Open;
        // Quoted words are a name or a text. Only what stands around them counts.
        text=Regex.Replace(text,"\"[^\"]*\"|\u201c[^\u201d]*\u201d","it");
        bool polite=Is(text,@"^(?:\W*(?:please)\b)|\bplease\W*$");
        if(Family.IsMatch(Trim(text)))return Kind.Told;
        var parts=Regex.Split(text,@"[,;:!?\u2026\u2014]+(?:\s+|$)|\s+(?:so|but) (?=\w+ \w)(?!(?:kind|much|many|far|good|loud|quiet|that)\b)|(?<!\b(?:mr|mrs|ms|dr|st|no))\.(?:\s+|$)|\s+-+\s+",Opt).Select(Trim).Where(p=>p.Length>0).ToArray();
        // "Never mind that, open the calendar": what only leads on doesn't count.
        if(parts.Any(p=>Lead.Replace(p,"").Length>0))parts=parts.Where(p=>Lead.Replace(p,"").Length>0 || Is(p,"^(?:next|again|back)$")).ToArray();
        // "Close this, no no, leave it", "open Chrome, never mind".
        if(Is(text,@"[\s,.](?:never ?mind|forget it|no\b[\s,.]+(?:(?:no|stop|wait|you know what)[\s,.]*)*(?:stop|it'?s (?:fine|ok|okay)|leave it|don'?t))\W*$"))return Kind.Told;
        // "Send it today, he wrote".
        if(Is(Trim(text),@"(?:[,.]\s*|\b(?:today|now|tomorrow) )(?:he|she|they|my \w+|the \w+) (?:wrote|said|says|yelled|told (?:me|us))$"))return Kind.Told;
        var kinds=new List<Kind>();
        bool plain=false,talk=false;
        for(int i=0;i<parts.Length;i++){
            // "He yelled, turn it off", "the recipe is easy, mix the eggs".
            if(i<parts.Length-1 && !kinds.Contains(Kind.Order) && Quotes.IsMatch(parts[i]) && !(Is(parts[i],@"^if (?:i|he|she) (?!say|said|tell)") && Question.IsMatch(parts[^1])) && !Is(parts[i],@"^(?:i|you) (?:already |just )?(?:said|told you|asked)|^like i said|\bi (?:said|asked for)\b") && !Starts.IsMatch(Bare(parts[i])))return Kind.Told;
            var kind=Part(parts[i]);
            // Words for somebody go on to the end: "text Bob I'm late, start without me".
            if(kind==Kind.Passed && !kinds.Contains(Kind.Order))return Kind.Passed;
            // "If you can, open the map", "when it's done, close it". The condition alone says nothing.
            if(kind==Kind.Told && If.IsMatch(Bare(parts[i])) && i<parts.Length-1){talk=!Is(Bare(parts[i]),@"^(?:if|when|once|whenever|as soon as) (?:possible|it'?s (?:possible|okay|ok|alright)|you(?:'re| are)? (?:can|could|ready|have|get|don'?t mind|want))\b");continue;}
            // A roundabout way, or talk in front, isn't enough for what can't be taken back.
            if(kind==Kind.Order && !plain){
                bool lasting=NoWayBack.IsMatch(parts[i]);
                if(lasting && (talk || Roundabout(Bare(parts[i]))))return kinds.Contains(Kind.Question) || Question.IsMatch(Bare(parts[i]))?Kind.Question:Kind.Open;
                if(talk && Around.IsMatch(parts[0]) && Is(parts[i],@"\b(?:open|close|shut|turn|switch)\b(?: (?:on|off|up|down))? (?:it|that|this|them|(?:the|a|that|this|your) (?:windows?|lights?|doors?|lamps?|heating|heater))\b(?! \w*(?:tab|page|app))"))return kinds.Contains(Kind.Question)?Kind.Question:Kind.Told;
                if(talk && Person.IsMatch(Bare(parts[0])) && !Program.IsMatch(parts[i]) && Is(Bare(parts[i]),@"^\w+(?: \w+)? (?:it|that|this|them)$|^click the link$"))return kinds.Contains(Kind.Question)?Kind.Question:Kind.Told;
                if(Is(Bare(parts[i]),@"^(?:shall|should) we ") && Person.IsMatch(Bare(parts[i])))return Kind.Question;
                plain=true;
            }
            else if(kind is Kind.Told or Kind.Question)talk=true;
            kinds.Add(kind);
        }
        if(kinds.Count==0)return Kind.Open;
        // "Open it, no, don't": the last word counts.
        if(kinds.Count>1 && kinds[^1]==Kind.Told && Is(Bare(parts[^1]),@"^(?:please |just )*(?:don'?t|do not|stop)\b(?! (?:want|need|like|care|have))"))return Kind.Told;
        // "What does it mean, end task" and "is this good, delete or keep" ask about the words.
        if(kinds[0]==Kind.Question && kinds.Count>1 && kinds[^1]==Kind.Order)
            return Is(parts[0],@"^(?:what|why|how come) (?:would|does (?:it|this|that) (?:mean|say|ask)|do (?:you|they) mean)\b") || Life.IsMatch(Bare(parts[^1])) || Room.IsMatch(Bare(parts[^1])) || !Onscreen(Bare(parts[^1])) && !Is(parts[^1],@"\b(?:make (?:it|this|that|the|my)|turn|put|bring|show|scroll|play|open)\b")?Kind.Question:Kind.Order;
        if(kinds.Contains(Kind.Order)){
            // "I'm fine, go to bed": after a remark, an order has to be about something here.
            int at=kinds.LastIndexOf(Kind.Order);
            string act=Bare(parts[at]);
            if(kinds[0]==Kind.Told && kinds.Count==parts.Length && (Life.IsMatch(act) || Room.IsMatch(act) || !Onscreen(act) && Is(act,@"^(?:go(?! back)|take(?! me)|bring(?! (?:it|that|up|back))|call|make(?! (?:it|this|that|them) )|buy|give(?! me)|help|clean|visit|share|enter|finish|leave|run|find (?:him|her)|end|join|move(?! (?:it|this|that|on|up|down)))\b")))return Kind.Told;
            return Kind.Order;
        }
        if(kinds.Contains(Kind.Question))return Kind.Question;
        // "Not this tab, the other one", "I'm tired of this song, next".
        if(kinds.Count>1 && kinds[^1]==Kind.Open && kinds[0]==Kind.Told && (Named.IsMatch(parts[^1]) || Is(Bare(parts[0]),"^not (?:this|that|the|it)\\b") && Is(parts[^1],"^(?:the|that|this|my)\\b")))return Kind.Order;
        if(kinds.Count>1 && kinds[^1]==Kind.Open && kinds[0]!=Kind.Question && (Is(Bare(parts[^1]),"^(?:some(?:where|thing) )") || Wrong.IsMatch(Bare(parts[0]))))return Kind.Order;
        if(kinds.Count>1 && kinds[^1]==Kind.Open && Wrong.IsMatch(Bare(parts[^1])))return Kind.Order;
        if(polite && kinds.Contains(Kind.Open))return Kind.Order;
        return kinds.Contains(Kind.Told)?Kind.Told:Kind.Open;
    }
    // "Can we", "it would be nice if you could", "don't forget to", or an order that only comes after something else in the same breath.
    static bool Roundabout(string q)=>Softly.Match(q) is {Success:true} soft?!Is(soft.Value,@"^(?:(?:when(?:ever)?|once|as soon as|if) (?:you|possible|it)|i (?:really )?(?:must|have to|gotta|have got|'ve got)|(?:be|make) sure)"):
        !Asks.IsMatch(q) && !Wish.IsMatch(q) && !Starts.IsMatch(q) && !Shape.IsMatch(q) && !Wrong.IsMatch(q);
    static readonly Regex Named=new(@"^(?:the |that )?(?:next|previous|other|last|first|second|left|right|back|louder|quieter|bigger|smaller|faster|slower)(?: (?:one|page|tab|song|video|slide|track|episode|window|file))?$",Opt);
    static string Trim(string text)=>text.Trim(' ',',','.','!','?',';',':','\u2026','\u2014','\u2013','-');
    static string Bare(string part){string left=Lead.Replace(part,"");left=left.Length==0?part:left;string cut=Tail.Replace(left,"");return cut.Length==0?left:cut;}

    static Kind Part(string part)
    {
        string q=Bare(part);
        if(Is(q,@"^in the (?:movie|film|book|game|story|series|song)\b|^(?:imagine|suppose|pretend) (?:that |you |we |i |he |she |they )"))return Kind.Told;
        q=Which.Replace(q,"");
        // "Yesterday I closed it": when it was doesn't matter.
        q=Regex.Replace(q,@"^(?:yesterday|today|tonight|earlier|last (?:night|week|month|year)|this (?:morning|afternoon|evening)|sometimes|usually|once)[\s,]+(?=(?:i|we|he|she|they|my|the|our)\b)","",Opt);
        if(Is(q,@"^(?:the|that|this) (?:\w+ )?one(?: (?:on|in|at|with|above|below|next|under|beside) .+)?$"))return Kind.Open;
        // "I no longer need milk on the list", "I don't need batteries on my shopping list anymore".
        if(Is(q,@"^(?:i|we) don't (?:need|want) .+ (?:on|in) (?:my|the|our) (?:[\w-]+ )?list\b"))return Kind.Order;
        if(Is(q,@"^(?:i(?:'m| am) (?:curious|unsure|not sure)(?: about)?|(?:about|roughly|exactly)) (?:what|which|how|when|where|who|why|if)\b|\b(?:is|are|shows?|says|on|in|at) (?:what|which)(?: \w+){0,2}$"))return Kind.Question;
        if(Is(q,@"\bis (?:what|the one) (?:i|we) (?:want|need|meant)$"))return Kind.Order;
        if(Is(q,@"^(?:everything|all of (?:it|them)|(?:somewhere|something) (?:with|near|to|for|that) .+)$"))return Kind.Open;
        // "Not so loud", "don't let the screen turn off": said to have it changed.
        if(Is(q,@"^not (?:so|that|too) \w+$") || Is(q,"^don't let (?:the|my|this|it) ") && Screen.IsMatch(q))return Kind.Open;
        if(No.IsMatch(q) && !Softly.IsMatch(q))return Kind.Told;
        if(Passes.IsMatch(q))return Kind.Passed;
        if(Softly.Match(q) is {Success:true} soft){
            string act=q[soft.Length..];
            if(Passes.IsMatch(act))return Kind.Passed;
            if(Onscreen(act) && (Does_(act) || Is(act,@"\b(?:is|are|stays?|gets?) (?:on|off|running|open|closed|muted|saved|added|put on .+|added .+)$") || Is(act,@"^(?:have|get|see|hear|use)\b")))return Kind.Order;
            if(Is(act,@"^be (?:woken|awake|up) (?:up )?(?:by|at|before)\b"))return Kind.Order;
            if(Is(q,@"^(?:i'?m|i am) |^it(?:'d| would) help") && !Is(act,"^(?:lose|become|be|learn|sleep|understand|remember|think)\\b"))return Kind.Open;
            return Is(q,@"^(?:we|i|don|do not|never|when|once|as soon|if|it|be|make|time)\b") && !Question.IsMatch(q)?Kind.Told:Kind.Question;
        }
        if(Asks.Match(q) is {Success:true} ask){
            string act=Lead.Replace(q[ask.Length..],"");
            if(Passes.IsMatch(act))return Kind.Passed;
            if(Does_(act) && !Room.IsMatch(act) && !Is(act,@"^(?:leave|let|help) (?:me|us|him|her|them) (?:alone|be)\b"))return Kind.Order;
            if(Is(q,"^you ")) return Kind.Told;
            if(Is(ask.Value,"^(?:how|what) about") && Screen.IsMatch(act))return Kind.Open;
            return Question.IsMatch(q)?Kind.Question:Wish.IsMatch(q)?Kind.Open:Kind.Open;
        }
        if(If.IsMatch(q))return After(q);
        // "It would be great if the sidebar was gone".
        if(Is(q,@"^it(?:'d| would) (?:really )?(?:be (?:great|nice|good|lovely|helpful|cool|awesome|amazing|perfect|better)|help) if (?:the|this|that|my) ") && Screen.IsMatch(q))return Kind.Open;
        if(Taste.IsMatch(q))return Kind.Told;
        if(Wish.IsMatch(q))return Kind.Order;
        if(Is(q,"^(?:could|can) (?!(?:i|you|we|he|she|they|it|anyone|someone|cats|dogs)\\b)(?:the |my |some |a |an )?\\w+ (?:go|be (?:put|added|taken)|get (?:put|added)) (?:on|onto|off|from) (?:the|my)\\b"))return Kind.Order;
        if(Wrong.IsMatch(q))return RunOn(q)?Kind.Order:Kind.Open;
        if(Starts.IsMatch(q))return Noun.IsMatch(q) || Room.IsMatch(q) || Life.IsMatch(q) && !Screen.IsMatch(q)?Kind.Told:Kind.Order;
        if(Myself.IsMatch(q) || Subject.IsMatch(q) || Somebody.IsMatch(q))return RunOn(q)?Kind.Order:Kind.Told;
        if(Question.IsMatch(q))return !Is(q,"^(?:how|why|if|when|do|does|did)\\b") && RunOn(q)?Kind.Order:Kind.Question;
        // "Volume to ten and dim the screen".
        if(Regex.Match(q,@"^\w+(?: \w+){1,5} and (?:then )?("+Verb+@"\b.+)$",Opt) is {Success:true} two && Onscreen(two.Groups[1].Value) && !Noun.IsMatch(two.Groups[1].Value) && !Finite.IsMatch(q))return Kind.Order;
        return Shape.IsMatch(q) && !Is(q,@"^(?:\w+ ){1,5}(?:is|are|was|were|isn't|looks?|seems?|feels?|sucks?|broke)\b")?Kind.Order:Kind.Open;
    }
    // A verb of this program at the start, also as "skipped", "closing" and "going back".
    static bool Does_(string act)=>(Starts.IsMatch(act) || Shape.IsMatch(act) || Is(act,"^(?:"+Verb[3..^1]+@")(?:e?d|ing)\b") || Is(act,@"^(?:\w+)(?:ed|ing) (?:the|this|that|these|those|it|my|back|up|down|all)\b")) && !Noun.IsMatch(act);
    // "Once this is done close the window", "if the alarm rings I get up": an order behind the condition, without anybody before it.
    static Kind After(string q)=>RunOn(q,true) || Is(q,@"\b(?:just|please|go ahead and) "+Verb+@"(?: (?:it|that|this))?$") && !Life.IsMatch(q) || Regex.IsMatch(q,@"(?<!\b(?:i|you|he|she|we|they|it|who|to|and|or|can|could|will|would|should|must|don't|not|never|always|usually|people|everybody|everyone|nobody|the|a|an|my|this|that|your|kids|if|when|once|before|after|while) )\b"+Verb+@" (?:the|it|that|this|these|those|them|my|a|an|up|down|back|to|in|out|me|all|everything)\b",Opt)?Kind.Order:Kind.Told;
}
