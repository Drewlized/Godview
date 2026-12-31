using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// The AI model fills in a small form for an everyday request in words that no rule knows: what to do, and with what.
/// It can't act. Every word it writes has to come from the person, the kind of request needs its own words in the sentence,
/// and the result is a request that the older rules read, with their own questions. Anything else keeps its usual route.
/// </summary>
internal static class MeantForm
{
    const RegexOptions Opt=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase;
    /// <param name="Said">A request in words the older rules know.</param>
    /// <param name="Page">Or a page to open.</param>
    /// <param name="Answer">Or a sentence that says what is missing.</param>
    /// <param name="Then">A second request of the same kind from the same sentence, such as one thing off a list and another one on.</param>
    internal sealed record Result(string? Said,QuickPage? Page,string? Answer=null,string? Then=null);

    const string Coins=@"dollars?|euros?|pounds?|yens?|pesos?|rubles?|rupees?|francs?|yuan|riyals?|krugerrands?";
    // The kinds, what the model is told about them, and what the person must have said for each. One line each.
    static readonly (string Do,string Tell,string Needs)[] Kinds=[
        ("alarm","ring at a clock time. what = the time",@"alarms?|wake|woken|get me up"),
        ("timer","ring after a length of time. what = the length",@"timers?|countdown"),
        ("add shopping","put something on the shopping list. what = the thing","LIST_BUY"),
        ("remove shopping","take something off the shopping list. what = the thing","LIST_BUY"),
        ("check shopping","is one named thing on the shopping list? what = the thing","LIST_BUY"),
        ("read shopping","tell what is on the shopping list","LIST_BUY"),
        ("clear shopping","empty the whole shopping list","LIST_BUY"),
        ("add todo","put a task on the to-do list. what = the task","LIST_DO"),
        ("remove todo","take a task off the to-do list. what = the task","LIST_DO"),
        ("check todo","is one named task on the to-do list? what = the task","LIST_DO"),
        ("read todo","tell what is on the to-do list","LIST_DO"),
        ("clear todo","empty the whole to-do list","LIST_DO"),
        ("reminders","tell which reminders are waiting",@"reminders?"),
        ("calendar day","show the user's own calendar or meetings of a day. what = the day",@"calendar|schedule|agenda|meetings?|conferences?|appointments?|scheduled|have to do|do i have"),
        ("find meeting","when is a meeting or appointment with a named person or of a named kind? what = the name",@"meetings?|meet|appointments?|calendar|schedule"),
        ("new meeting","put a new meeting with a person or time in the calendar. what = with whom and when",@"meetings?|appointments?"),
        ("weather","weather, rain, snow or temperature. what = the place and day",@"weather|rain\w*|snow\w*|forecast|temperatures?|humid\w*|wind\w*|storms?|tornado\w*|hot|cold|sunny|warm|chilly|climate|atmospheric"),
        ("flight","is a flight on time, when does it land? what = the airline or flight number",@"flights?|plane"),
        ("route","how to get to a place, how far it is, how long it takes. what = only the destination",@"directions?|get to|way to|far|distance|how long|route|take me to|direct me|drive|bus|miles|time frame|travel|leave to|time to"),
        ("nearby","find restaurants, shops or other places. what = the kind of place or food, and the town if said",@"restaurants?|eat|food|hungry|starving|craving|somewhere|anywhere|nearest|closest|nearby|near|places?|dinner|lunch|breakfast|shops?|stores?|station"),
        ("reviews","is a restaurant, shop or dish good, what do people say about it? what = its name",@"reviews?|reviewed|ratings?|rated|good|like|how(?:'s| is| are)|stars"),
        ("traffic","how busy the roads are. what = the road or place",@"traffic|streets?|roads?|congest\w*|commute|clogged|highway"),
        ("money","exchange rate or changing money. what = the amount and the currencies",Coins+"|currency|currencies|exchange rates?"),
        ("city time","the clock time in another place. what = the place",@"time"),
        ("holiday","the next public holiday",@"holidays?|days? off|free day|off again"),
        ("coin","flip a coin",@"coins?|heads|tails"),
        ("die","roll a die. what = the number of sides",@"dice|die|dices"),
        ("volume","how loud the sound is. what = up, down, or a number",@"volume|louder|quieter|loud|sound|softer|audio")];
    const string Buy=@"shopping|grocery|groceries|buy|purchases?",Chores=@"to-?\s?do(?:'?s)?|tasks|task lists?|chores?|housework|things i (?:have|need) to do|things to do";
    static bool Needs(string need,string s)=>need switch{
        "LIST_BUY"=>Has(s,Buy) && !Has(s,Chores) && Has(s,"lists?|(?:on|to|from|off|in) (?:my |the |our )?(?:shopping|grocery|groceries)(?! (?:stores?|shops?|malls?|centers?|trips?))") && !Has(s,"order"),
        "LIST_DO"=>Has(s,Chores+"|reminders?") && !Has(s,Buy),
        _=>Has(s,need)};
    static bool Has(string s,string words)=>Regex.IsMatch(s,@"(?<![\p{L}\d'])(?:"+words+@")(?![\p{L}\d])",Opt);

    // What others did, what is done always or was done before. "She added eggs to the grocery list yesterday" asks for nothing.
    static readonly Regex Past=new(@"^(?:(?:and|so|well|oh|yeah|but|then|because) )*(?:(?:she|he|they|we|nothing|nobody|no one|everybody|everyone|someone|somebody)(?:'\w+)? (?!no longer\b|needs?\b|should|wants?\b|have to|could use|are\b|'re)|i (?:always|usually|often|sometimes|already|never|just (?!want|need)|told|asked|said|heard|did|used to|had|added|cleared|took|removed|have an? (?:\w+ )?(?:alarms?|timers?|meetings?|appointments?))\b|all i (?:did|do)\b|the (?:timer|alarm) (?:says?|said|rang|rings|went|goes|woke|was|is)\b)|\b(?:last time|yesterday|last (?:night|week|month|year))\b",Opt);
    // "I already bought milk, take it off the list" asks for it all the same.
    static readonly Regex Then=new(@"(?:[,;.]|\b(?:so|and|then|now))\s+(?:(?:so|and|then|now|please|can you|could you) )*(?:take|put|add|remove|cross|scratch|delete|erase|clear|empty|wipe|set|turn|make|get|wake|start)\b",Opt);
    static bool OnlyTold(string s)=>Told.Only(s) || Past.IsMatch(s) && !Then.IsMatch(s);
    // "No milk on the shopping list", "stop adding milk", "my wife cleared the list": refused, over already, or somebody else's doing.
    // The model can miss it, so nothing changes with one of these. "I no longer need milk" and "I don't need milk" take it off.
    const string Refused=@"no(?! longer| more .+ needed)|not|\p{L}+n't|never|nothing|nobody|no one|none|neither|nor|rather|stop|avoid|avoiding|hold off|refrain|skip|forget|keep|leave|without|gone|needless|unnecessary|pointless|like i|reason to|used to|instead of|except|but not|too early|too late";
    static bool Refuses(string act,string s)
    {
        string t=Regex.Replace(s,"\\b(?:why not|if (?:it|they)(?:'s| is|'re| are)? (?:not|isn't|aren't)[^,]*|(?:unless|if) .*(?:not|n't) .*|can't hear|cannot hear|don't forget (?:to|the)|not loud enough|isn't loud enough|(?:can't|won't|wouldn't|couldn't) you)\\b","",Opt);
        if(act.StartsWith("remove ",StringComparison.Ordinal))t=Regex.Replace(t,"\\b(?:don't|do not|doesn't|does not) (?:need|want|have to|belong)\\b|\\bnot need(?:ed)?\\b|\\bforget\\b(?= .+ (?:on|from) )","",Opt);
        // "Is milk off the list" only asks, and "milk can come off later" is for later.
        if(!act.StartsWith("add ",StringComparison.Ordinal) && Regex.IsMatch(t,"^(?:is|are|was|were) ",Opt) || Regex.IsMatch(t,"\\b(?:can|could|may|might) .+ later$",Opt) && !Regex.IsMatch(t,"^(?:can|could) you\\b",Opt))return true;
        if(act=="alarm" && Has(t,"already|alarm needed"))return true;
        // "She put milk on the list", "the baby erased the list". "I put", "I took" say that it is done.
        if(!Then.IsMatch(t) && !Regex.IsMatch(t,"^(?:please|can|could|would|will|let|have|i (?:need|want|would)|i'd)\\b",Opt) &&
            Regex.IsMatch(t,@"^(?:(?:my|the|our|a|his|her) )?(?:[\p{L}'-]+ ){1,2}(?<!\b(?:lets|gotta|to|please|now) )(?:put|added|adds|took|takes|removed|removes|cleared|clears|erased|erases|deleted|deletes|emptied|wiped|crossed|set|sets|turned|turns) ",Opt) && !Regex.IsMatch(t,"^(?:just |now |then |also |go ahead and |so )*(?:put|set) ",Opt))return true;
        if(Has(t,"already") && !Has(t,"unless") && !Then.IsMatch(t))return true;
        return Has(t,Refused);
    }
    static readonly Regex Self=new("^(?:(?:and|so|well|oh|okay|ok|yes|yeah|sure|great|fine|good|right|all right|alright|then|now|maybe|perhaps)[, ]+)*(?:(?:i'll|i will|we'll|we will|i'm (?:going to|gonna)|i am going to|we're (?:going to|gonna)) (?!need\\b|want\\b|have to\\b|take (?:heads|tails)\\b|be\\b)|let me (?:just |go )?check and\\b)",Opt);
    // A message to somebody holds words about a meeting or a flight, and is no question about them.
    static readonly Regex ToSomebody=new("^(?:(?:please|now|hey|can you|could you|would you) )*(?:tell|text|message|ask|reply|answer|let) (?!(?:me|us|what|when|where|how|which)\\b)",Opt);

    /// <summary>Only then is the model asked. The words of the kinds, and nothing that is told, quoted or refused.</summary>
    internal static bool Might(string said)
    {
        string s=Plain(said);
        return s.Length is >5 and <=160 && said.IndexOfAny(['\n','\r','"','“','”'])<0 && Kinds.Any(k=>Needs(k.Needs,s)) &&
            !Has(s,@"don't|do not|never|instead of|when i say|if i say|how do you|how do i (?!get|go)|how to (?!get|go)|how does|how can i (?!take|get|go)|why|email|e-mail|website|webpage|this page|on (?:the|my|this) screen|button|click|press|file|folder|spreadsheet|columns?|rows?|cells?|sheet|slide|chart|icon|tab|link|search ?bar|query|document|in this|on this|this (?:app|window|site|video|game|movie|book|story)") && !PlainSpeech.Remark(said) && !ToSomebody.IsMatch(s) &&
            // "Select", "filter" and "switch to" are said about the window in front.
            !Regex.IsMatch(s,"^(?:please |can you |could you |now )*(?:select|choose|tap|filter|sort|switch|input|enter|scroll|launch|display|expand|collapse|zoom|drag|hover)\\b",Opt) &&
            // Something to write is a text about traffic or a review, not a question about it.
            !(Regex.IsMatch(s,"^(?:please |can you |could you )?(?:i (?:need|want) to )?(?:write|draft|compose|post|tweet|share) ",Opt) && !Has(s,"lists?|with me"));
    }

    internal static readonly string Rules="""
You fill in a form for a Windows voice assistant. Read what the user said and return one JSON object {"do":"...","what":"..."}.
"do" is one of these:

"""+string.Join("\n",Kinds.Select(k=>k.Do+": "+k.Tell))+"""

none: everything else. Facts, advice, stories, remarks, things that already happened, jokes, other people's things, booking or buying, meeting rooms, bills, two different requests at once, or when you are not sure.
"what" uses only words that the user said, in the same order, without the verb and without the name of the list. If the user named nothing, "what" is empty. Never add a word.
Examples:
'would you mind sticking oat milk on the grocery list' -> {"do":"add shopping","what":"oat milk"}
'is oat milk on there already, my grocery list i mean' -> {"do":"check shopping","what":"oat milk"}
'everything on my chores list can go' -> {"do":"clear todo","what":""}
'have me up by quarter past 6, use an alarm' -> {"do":"alarm","what":"quarter past 6"}
'am i in any meetings on tuesday' -> {"do":"calendar day","what":"tuesday"}
'when do priya and i have our meeting' -> {"do":"find meeting","what":"priya"}
'will i need boots for snow in denver on friday' -> {"do":"weather","what":"denver on friday"}
'i am starving, somewhere with good ramen in boston' -> {"do":"nearby","what":"ramen in boston"}
'about how long is it to the airport by bus' -> {"do":"route","what":"the airport by bus"}
'did people like the pasta at rosa's' -> {"do":"reviews","what":"pasta at rosa's"}
'the traffic made me late again' -> {"do":"none","what":""}
'can you book a table at rosa's' -> {"do":"none","what":""}
'what is a snow leopard' -> {"do":"none","what":""}
""";
    internal static readonly string Grammar="root ::= \"{\\\"do\\\":\\\"\" do \"\\\",\\\"what\\\":\\\"\" what \"\\\"}\"\ndo ::= "+
        string.Join(" | ",Kinds.Select(k=>"\""+k.Do+"\"").Append("\"none\""))+"\nwhat ::= [^\"\\\\\\n]{0,80}\n";

    static string Plain(string s)=>Regex.Replace(s.Replace('’','\'').ToLowerInvariant(),@"\s+"," ").Trim(' ','.','!','?',',');
    static readonly string[] Free=["the","a","an","my","at","in","on","for","of","to","with","and","or","by","from","is","are","up","down","near"];
    static string[] Words(string s)=>Regex.Matches(s.ToLowerInvariant(),@"[\p{L}\d][\p{L}\d'’:.]*").Select(m=>m.Value.TrimEnd('.',':')).ToArray();

    /// <summary>Turns the filled form into a request. Null: it doesn't hold against the person's own words.</summary>
    internal static Result? Read(string reply,string said,DateTime now)
    {
        string act,what;
        try{
            using var form=JsonDocument.Parse(reply);
            act=form.RootElement.GetProperty("do").GetString()??"";what=Plain(form.RootElement.GetProperty("what").GetString()??"");
        }catch(Exception e) when(e is JsonException or KeyNotFoundException or InvalidOperationException){return null;}
        string s=Plain(said);
        if(Kinds.FirstOrDefault(k=>k.Do==act) is not {Do:not null} kind || !Needs(kind.Needs,s))return null;
        // "I am starving, where could we eat": the model names what the person only meant.
        if(act=="nearby" && what is ("food" or "restaurant" or "restaurants") && !Has(s,what) && Has(s,"hungry|starving") && Has(s,"where|what|any|find|show|somewhere|anywhere"))what="";
        // A fact, a habit or a no fills in no form: "my list has eggs", "I set an alarm yesterday".
        if(DrewOrbit.Asked.Of(said)==DrewOrbit.Asked.Kind.Told)return null;
        var heard=Words(s).SelectMany(w=>w.EndsWith("'s",StringComparison.Ordinal)?new[]{w,w[..^2]}:[w]).ToHashSet();
        if(Words(what).Any(w=>!heard.Contains(w) && !Free.Contains(w)) || what.Length>0 && act is not "volume" && Words(what).All(w=>Free.Contains(w)))return null;
        // What changes something is asked for, never only talked about. A question may look something up.
        bool acts=act is "alarm" or "timer" or "new meeting" or "volume" || act.StartsWith("add ",StringComparison.Ordinal) || act.StartsWith("remove ",StringComparison.Ordinal) || act.StartsWith("clear ",StringComparison.Ordinal);
        if(acts && (OnlyTold(s) || Refuses(act,s) || Intent.IsDiscussion(said) || SpokenRepair.IsConversation(said) || PlainSpeech.Talk(said)))return null;
        if(!acts && Told.Only(said))return null;
        // "I'll set the timer and start baking": the person does it.
        if(Self.IsMatch(s))return null;
        if(!acts && (PlainSpeech.Talk(said) || Regex.IsMatch(s,@"^(?:i (?:really |just |always )?(?:love|like|hate|enjoy|had|have|was|went|saw|got|heard|thought)|we|he|she|they|the|my|our|that|it|it's|this) ",Opt)) && !Has(s,"what|whats|what's|when|when's|where|which|how|how's|tell me|show me|i need|i want|i'd like|exchange|rate|directions|somewhere|anywhere|craving|hungry|starving|find|recommend|suggest|current|today|tomorrow|now|contains?"))
            if(!Regex.IsMatch(s,"^(?:(?:and|so|hey|ok|okay|well|also|please) )*(?:is|are|am|do|does|did|can|could|will|would|has|have) ",Opt))return null;
        // The model may leave a small word out of the middle. The person's own words are put back.
        if(acts || act.StartsWith("check ",StringComparison.Ordinal) || act=="find meeting")what=Whole(what,s);
        if(Pair(act,reply,s,now) is {} two)return two;
        // Two requests in one sentence are more than one form.
        if(act.StartsWith("add ",StringComparison.Ordinal) && Has(s,"(?:create|make|start|new) (?:a |an |me |my |the )*(?:new )?(?:shopping |grocery |to-?do |task )*lists?"))return null;
        if(act is not ("nearby" or "reviews" or "route" or "weather" or "money") && Has(s,@"(?:and|then) (?:also )?(?:delete|remove|add|put|another|open|play|set|erase|take|send|call)"))return null;
        string bare=Regex.Replace(what,"^(?:the|a|an|my|some|to|for|at|in|on|by) (?=\\S)","",Opt);
        string list=act.EndsWith("shopping",StringComparison.Ordinal)?"my shopping list":"my to-do list",verb=act.Split(' ')[0];
        if(act.EndsWith(" shopping",StringComparison.Ordinal) || act.EndsWith(" todo",StringComparison.Ordinal))switch(verb){
            // What changes a list needs its own word too. A list that is emptied asks first, as always.
            case "add":return !Has(s,"reminders?") && bare!="" && Item(bare) && (!Has(s,"remove|delete|erase|cross|off|no longer|don't need") && !Regex.IsMatch(s,"^(?:is|are|does|did|do|have i|what|which|when|how|why) ",Opt) || Has(s,"unless|if not|if it|if they"))?Say($"add {bare} to {list}"):null;
            case "remove":return !Has(s,"reminders?") && bare!="" && Has(s,"off|remove|delete|erase|cross|scratch|strike|no longer|don't need|done|bought|get rid|take") && Item(bare)?Say($"remove {bare} from {list}"):null;
            case "check":if(act=="check todo" && Has(s,"reminders?"))return Has(s,"set|add|create|make|new|delete|cancel|remove|remind me")?null:Say("what reminders do I have");return bare!="" && Item(bare)?Say($"is {bare} on {list}"):null;
            case "clear":return Has(s,"my|our|lists?|to-?\\s?do'?s?|chores?|shopping|grocer\\w*") && !Has(s,"mark|done|assigned|feels?") && !Has(s,"reminders?|today'?s?|tomorrow'?s?|this|next|week|weekend|month|(?:mon|tues|wednes|thurs|fri|satur|sun)day") && what=="" && Has(s,@"clear|clear out|cleared|empty|emptied|blank|wipe|wiped|erase|erased|delete|deleted|start over|start fresh|reset|clean out|get rid of|can go|take everything off|remove (?:all|everything)|everything (?:off|must go)") && !Has(s,"print|copy|read|show|back up|sort|expensive|save|email|cleared up|half|most|some")?Say("clear "+list):null;
            default:if(Has(s,"assigned"))return null;return Has(s,"reminders?")?Has(s,"set|add|create|make|new|delete|cancel|remove|remind me")?null:Say("what reminders do I have"):Has(s,"add|put|remove|delete|erase|clear|blank|empty")?null:Say("what's on "+list);
        }
        // "View next month's calendar" may be the one on the open page. A person's own calendar is asked about, or called "my".
        // "What about the meeting tomorrow" is said to somebody. It asks for the own calendar only with "my" or "I".
        if(act is ("calendar day" or "find meeting") && Regex.IsMatch(s,@"\b(?:what|how) about\b",Opt) && !Has(s,"my|our|i|i've|i'm|we"))return null;
        if(act is ("calendar day" or "find meeting") && !Has(s,"my|our|i|i've|i'm|me|we|what|what's|what've|when|which|any|do|does|is|are|how|who"))return null;
        // "I can get you an appointment with her": somebody offers it to somebody else.
        if(act is "new meeting" or "find meeting" && Regex.IsMatch(s,@"\b(?:get|give|make|set|book|find|offer|schedule) you\b",Opt))return null;
        switch(act){
            case "alarm":
                if(what=="" && Regex.IsMatch(s,@"\b(?:start|begin) with\b|\byour alarm\b",Opt))return null;
                if(Regex.Matches(s,@"\b\d{1,2}(?::\d\d| ?(?:am|pm|a\.m|p\.m)|(?= o'clock))",Opt).Count>1 || Has(s,"another|both|two alarms|cancel|delete|remove|(?<!\\bgo |\\bgoes |\\bgoing )off|stop|snooze|disable|change|move|edit|which|what|what's|when|(?<!\\bmake sure (?:my |the |an |that )*alarm )is|are|did|description|every|each|daily|weekdays|weekends|this week|next week|repeat\\w*") ||
                    !Has(s,"set|setting|make|put|create|add|have|go off|need|want|like|wake|woken|get me up|schedule|start|new|give|turn on"))return null;
                // The day and the half of the day decide when it rings, so they never get lost.
                foreach(string part in Regex.Matches(s,@"\b(?:tomorrow|today|tonight|(?:in the |this )?(?:morning|afternoon|evening)|(?:on )?(?:mon|tues|wednes|thurs|fri|satur|sun)days?|every ?day|weekdays|weekends|[ap]\.?m)\b",Opt).Select(m=>m.Value).Distinct())
                    if(what!="" && !Has(bare,Regex.Escape(part)))bare+=" "+part;
                return what==""?Say("set an alarm"):Regex.IsMatch(what,@"\d|noon|midnight|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve",Opt)?Say("set an alarm for "+bare):null;
            case "timer":
                if(what=="" && Has(s,"the timer|hold|resume") || Has(s,"when|view|show|check|left|stop|cancel|pause|delete|which|what|ends?") || what!="" && !Regex.IsMatch(what,@"\d|half|quarter|an? (?:minute|hour)|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|fifteen|twenty|thirty|forty|fifty|sixty|ninety",Opt))return null;
                return what==""?Say("set a timer"):Say("set a timer for "+Regex.Replace(bare,@"(?<=\d )(minute|second|hour)$","$1s",Opt));
            case "reminders":s=Regex.Replace(s,@"\b(?:i have|i've|have i|are) set(?: up)?\b","i have",Opt);return !Has(s,"reminders|my|our|list") || !Has(s,"what|what's|which|list|show me|read|tell me|have|any|go through|hear|see|check") || Has(s,"set|add|create|make|new|delete|cancel|remove")?null:Say("what reminders do I have");
            case "calendar day" or "find meeting" when Regex.IsMatch(s,"\\byour (?:\\w+ )?(?:calendar|schedule)\\b|(?<!\\b(?:do|can|could|if|would) )\\byou(?:'ve| have) ",Opt):return null; // Said to somebody else.
            case "calendar day":return Day(what,s);
            case "find meeting":
                // A time isn't a name. The day shows it.
                if(Has(bare,@"\d{1,2}(?::\d\d)?|noon|between|\d{1,2}(?:am|pm)"))return Has(s,"today")?Day("today",s):Has(s,"tomorrow")?Day("tomorrow",s):null;
                return bare=="" || Has(bare,"my|our|your|his|her|their|its|him|them|it|this|that|meetings?|appointments?|next|today|tomorrow|calendar|schedule|room|rooms")?null:new(null,QuickPage.OnCalendar(bare));
            case "new meeting":
                // Google Calendar shows the new entry, and only the person saves it.
                if(Has(s,"rooms?|cancel|move|reschedule|did|have i|how (?:do|can|to)") || Has(bare,"calendar|schedule|event"))return null;
                bool visit=Has(s,"appointments?") && !Has(s,"meetings?");
                string about=Regex.Replace(Regex.Replace(what,@"\bfor (?=\d)","at ",Opt),"^(?!with |at |on |for |tomorrow|today|$)",visit?"":"with ",Opt);
                return QuickPage.Read(about==""?"add a meeting to my calendar":visit?$"add {bare} to my calendar":$"add a meeting {about} to my calendar",now) is {} entry?new(null,entry):null;
            case "weather":return Has(s,"ac|a\\/c|air con\\w*|oven|room|cpu|gpu|pc|computer|laptop|body|fridge|freezer|thermostat|inside|house|water|was|were|did|yesterday|last")?null:new(null,QuickPage.Find(("weather "+Place(bare,"weather|forecast|temperature")).Trim()+(Has(s,"rain\\w*") && !bare.Contains("rain")?" rain":Has(s,"snow\\w*") && !bare.Contains("snow")?" snow":"")));
            // Whose own flight it is, nobody here knows.
            case "flight":
                if(!Has(s,@"status|on time|land\w*|arriv\w*|late|delay\w*|when|what time|update|word|get in|track|where|how is|how's|check"))return null;
                if(!Regex.IsMatch(bare,@"\d") && Words(Place(bare,"my|this|that|our|here|flight|board|boarding|leave|leaves|reach|getting|people|letting|land|lands|landing|status|time|arrive|arrives|get in|scheduled|the|to|going|destination|when|what|is|will")).Length==0)
                    return new(null,null,"I don’t know which flight is yours. I need the airline and the flight number.");
                return bare=="" || Has(s,"book|buy|cheap\\w*|tickets?|cancel")?null:new(null,QuickPage.Find((Has(bare,"flight")?bare:bare+" flight")+" status"));
            // Where somebody is going, nobody here knows.
            case "route" when Regex.IsMatch(bare,"^(?:destination|there)$",Opt) && Has(s,"my destination|get there|be there"):return new(null,null,"I don’t know where you’re going. I need the place.");
            case "route":return bare=="" || Regex.IsMatch(bare,"^(?:this|that|these|those)\\b|^(?:bus|train|plane|car|taxi)$",Opt) || Has(s,"from (?!here|my|our|the current)\\w+") && !Has(bare,"from") || Has(bare,"work|home|destination|here|there|it") || Has(s,"download\\w*|install\\w*|finish\\w*|cook\\w*|flight|moon|sun|sleep")?null:new(null,QuickPage.RouteTo(bare));
            case "nearby":return Regex.IsMatch(s,"^(?:please |can you |could you |olly |go ahead and )*(?:call|phone|order|book|reserve) ",Opt)?null: bare=="" && !Has(s,"restaurants?|eat|hungry|starving")?null:Has(s,"book|reservation|reserve|table for|recipe|cook|calories|healthy")?null:new(null,QuickPage.Nearby(Regex.IsMatch(bare,"^(?:|(?:eat|eating)(?: out)?|(?:good |local |nice )*restaurants?|food|dinner|lunch|breakfast|suggestion)$",Opt)?"restaurants":bare));
            case "reviews":return Has(bare,"stars?|too|more") || Regex.IsMatch(bare,"^(?:restaurant|movie|film|book|place|food|hotel|show|game|store)$",Opt) || Has(s,"mention|write|post|leave|give|reply")?null: bare=="" || Has(bare,"i|me|you|it|this|that|he|she|they|we")?null:new(null,QuickPage.Find(bare+" reviews"));
            case "traffic":return Has(s,"write|draft|dashboard|website|site|network|bots?|visitors?|page")?null: new(null,QuickPage.Find(("traffic "+Place(bare,"traffic|between")).Trim()));
            case "money":
                if(Regex.IsMatch(s,"^(?:(?:please|now|can you|could you) )*(?:pay|bid|send|transfer|donate|tip|deposit|withdraw|enter|offer|invest|request) ",Opt) || Has(s,"spend|spent|left|if i have|save|saved|owe|cost|costs|salary|budget"))return null;
                // "Ten dollars each" is a price, not a question about two kinds of money.
                if(Regex.Matches(s,$@"\b(?:{Coins}|won|real|lira|crowns?|krona|krone|kroner|franks)\b",Opt).Count<2 && !Has(s,"exchange\\w*|rates?|convert\\w*|conversion|currency|worth|equals?|equivalent|value|how (?:much|many)") && !Regex.IsMatch(s,$@"\b(?:{Coins}) (?:to|into|in) \p{{L}}",Opt))return null;
                if(!Has(s,Coins+"|won|real|lira|kroner|krona|krone|crowns?|franks|exchange rates?"))return null;
                // The model left a currency out: the person's own sentence is the better search.
                string all=Coins+"|won|real|crowns?|krona|krone";
                if(Regex.Matches(s,$@"\b(?:{all})\b",Opt).Count>Regex.Matches(bare,$@"\b(?:{all})\b",Opt).Count)return new(null,QuickPage.Find(s));
                return Words(bare).Length<2 || !Has(bare,"exchange rates?") && !Regex.IsMatch(bare,@"\d") && Words(bare).All(w=>w is "new" or "current" or "today")?null:new(null,QuickPage.Find(bare+(Has(bare,"to|in|into|between|and|exchange rates?")?"":" exchange rate")));
            case "city time":if(Has(s,"difference|when|if|convert|between|relative|what time ?zone|which time ?zone|time ?zone (?:is|am|are)"))return null;bare=Regex.Replace(bare," ?time ?zone$","",Opt);return bare=="" || Has(bare,"time|now|zone|here")?null:Say("what time is it in "+bare);
            case "holiday":return Has(s,"next|coming|upcoming|soon|until|till|again")?Say("what is the next holiday"):null;
            case "coin":return Say("flip a coin");
            case "die":return bare is "" or "dice" or "die"?Say("roll a dice"):Regex.Match(bare,@"^\d{1,3}|^(?:four|six|eight|ten|twelve|twenty)",Opt) is {Success:true} n?Say($"roll a {n.Value} sided dice"):null;
            case "volume":
                if(Has(s,"when|if|while|until|after|before|recordings?|tracks?|clips?|layers?|mic|microphone|neighbou?rs?|brightness|bass|treble|my voice|movie|film|was|were|offer|kids|dog|street|traffic|outside|people|fan"))return null;
                if(Has(s,@"volume of (?!(?:the |my |this )?(?:music|sound|video|song|speakers?|pc|computer|audio|voice|tv))\w+"))return null;
                // A level in words. Without it "up to ninety" would only be a little louder.
                var level=Regex.Match(s,@"\b(?:to|at)(?: the)?(?: number| level)? (?<n>\d{1,3}|(?:zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thir|four|fif|six|seven|eigh|nine|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|a hundred|one hundred)(?:teen)?(?:[ -](?:one|two|three|four|five|six|seven|eight|nine)\b)?)(?<p> ?(?:%|percent))?(?![\w.])",Opt);
                if(level.Success){
                    // "To four" may be four of ten. That isn't guessed.
                    if(!level.Groups["p"].Success && Actions.SpokenNumber(level.Groups["n"].Value) is not >10)return new(null,null,"I need the volume in percent, such as 40 percent.");
                    return Say("turn the volume to "+level.Groups["n"].Value.Replace('-',' '));
                }
                if(Has(s,@"\d+|percent|half|max|maximum|full|mute\w*|minutes?"))return null;
                // "It's too loud" may be the sound. "It is too loud and I can't concentrate" is about the room.
                if(Has(s,"too (?:loud|quiet|low|high|soft)") && !Has(s,"volume|sound|audio|music|song|video|speakers?|you|you're|your|turn|make") && !Regex.IsMatch(s,"^(?:it's|it is|that's|that is|this is)(?: (?:way|much|far|a bit|a little|still|just))* too (?:loud|quiet|low|high|soft)(?: for me| now)?$",Opt))return null;
                bool up=Has(s,"up|louder|increase|raise|rise|higher|too (?:low|quiet|soft)"),down=Has(s,"down|quieter|softer|decrease|lower|reduce|too (?:loud|high)");
                return up==down?null:Say("turn the volume "+(up?"up":"down"));
        }
        return null;
    }
    static string Whole(string what,string s)
    {
        var w=Words(what);
        if(w.Length<2 || s.Contains(what,StringComparison.Ordinal))return what;
        int from=s.IndexOf(w[0],StringComparison.Ordinal),to=s.LastIndexOf(w[^1],StringComparison.Ordinal);
        if(from<0 || to<=from)return what;
        string part=s[from..(to+w[^1].Length)];
        return Words(part).Length<=w.Length+2?part:what;
    }
    // One thing off the list and another one on it, or two alarms. Each half has to hold by itself, and the second one is short and plain.
    static Result? Pair(string act,string reply,string s,DateTime now)
    {
        bool list=act is "add shopping" or "remove shopping" or "add todo" or "remove todo";
        if(!list && act!="alarm")return null;
        var m=Regex.Match(s,list?@"^(?<a>.+?),? (?:and|then|but)(?: then| also| instead| please)* (?<do>add|put|include|remove|delete|erase|take off|cross off|take|cross) (?<x>[\p{L}\d][\p{L}\d' -]{0,40}?)(?: (?:to|on|onto|from|off|in)(?: (?:it|there|that|(?:the|my|that|this|same) (?:same )?(?:(?:shopping|grocery|to-?do|task) )?list))?)?(?: instead| too| as well| please)*$"
            :@"^(?<a>.+?),? and (?:then )?(?:also )?(?:another|a second|one more|one)(?: one| alarm)?(?: set)?(?: for| at) (?<x>[\p{L}\d :.]{1,30})$",Opt);
        if(!m.Success || Regex.IsMatch(m.Groups["a"].Value+" "+m.Groups["x"].Value,@"\b(?:and|then|or)\b",Opt))return null;
        string x=Regex.Replace(m.Groups["x"].Value,"^(?:the|a|an|my|some) (?=\\S)","",Opt);
        if(list){
            bool adds=Regex.IsMatch(m.Groups["do"].Value,"^(?:add|put|include)$",Opt);
            if(adds==act.StartsWith("add",StringComparison.Ordinal) || !Item(x) || Has(x,"list|lists|reminders?|alarm|timer"))return null;
            if(Read(reply,m.Groups["a"].Value,now) is not {Said:string first})return null;
            string name=act.EndsWith("shopping",StringComparison.Ordinal)?"my shopping list":"my to-do list";
            return new(first,null,null,adds?$"add {x} to {name}":$"remove {x} from {name}");
        }
        // Only when nothing has to be asked: two open questions at once would get mixed up.
        const string sure=@"\b(?:[ap]\.?m\.?|noon|midnight|morning|afternoon|evening|tonight)(?!\p{L})|\d(?:am|pm)\b";
        if(!Regex.IsMatch(x,sure,Opt) || Read(reply,m.Groups["a"].Value,now) is not {Said:string one} || !Regex.IsMatch(one,sure,Opt))return null;
        string day=Regex.Match(one,@"\b(?:tomorrow|today|tonight|(?:on )?(?:mon|tues|wednes|thurs|fri|satur|sun)day)\b",Opt).Value;
        if(day!="" && !Has(x,"today|tomorrow|tonight|(?:mon|tues|wednes|thurs|fri|satur|sun)day"))x+=" "+day;
        return new(one,null,null,"set an alarm for "+x);
    }
    static Result Say(string request)=>new(request,null);
    static bool Item(string x)=>x.Length<=80 && !Regex.IsMatch(x,@"^(?:(?:on|for|at|next|this|the) )*(?:(?:mon|tues|wednes|thurs|fri|satur|sun)day|today|tomorrow|tonight|\d{1,2}(?:st|nd|rd|th)?(?: of)? \p{L}+|\p{L}+ \d{1,2}(?:st|nd|rd|th)?)(?: (?:morning|afternoon|evening|night))?$",Opt) && !Has(x,"it|item|items|thing|things|stuff|them|that|this|these|those|everything|all|something|anything|not|or|nothing|none|instead|except|the rest|the others|list|lists|and (?:add|remove|put|delete)");
    static string Place(string what,string idea)=>Regex.Replace(Regex.Replace(what,@"\b(?:"+idea+@")\b","",Opt),@"\s+"," ").Trim();
    static Result? Day(string day,string s)
    {
        if(Has(s,"rooms?|add|put|create|cancel|move|book") || Has(s,"events?") && Has(s,"area|near|nearby|town|city|around"))return null;
        string d=Regex.Replace(day,"^(?:for |on )|^(?:the day|day|now)$|(?: only| please)$","",Opt).Trim();
        if(d is "" or "today" or "to day" or "this afternoon" or "this morning" or "tonight" or "this evening")return Say("what's on my calendar today");
        if(d.StartsWith("today",StringComparison.Ordinal))return Say("what's on my calendar today");
        d=Regex.Replace(d,@"^(?:the )?(?<n>\d{1,2}(?:st|nd|rd|th)?) of (?<m>\p{L}+)$","${m} ${n}",Opt);
        if(!Regex.IsMatch(d,@"\d|tomorrow|week|month|(?:mon|tues|wednes|thurs|fri|satur|sun)day",Opt))return null;
        return Say(d is "tomorrow"?"what's on my calendar tomorrow":"what's on my calendar for "+d);
    }
}
