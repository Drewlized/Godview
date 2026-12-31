using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// The AI model only talks. It can't do anything while it answers, so "I'll turn that up for you" is never true there, and a
/// price, a travel time or a shop around the corner is made up. Those sentences are left out before anybody sees or hears them.
/// </summary>
internal static class HonestTalk
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled;
    internal const string NotDone="I can’t do that from here yet.";
    internal const string NotRun="I didn’t do that.";
    internal const string NotKnown="I don’t know that right now. Say “google that” and I’ll look it up.";
    internal const string NotSure="I can’t tell from here.";
    internal const string NotTold="I don’t know that about you yet.";
    /// <summary>Why an answer was replaced as a whole. Only Changes is something a search can answer. The person's own life never is.</summary>
    internal enum Why{None,NotDone,Changes,OwnLife}
    internal const string NoCalendar="I can’t see your calendar from here.";
    const string Filler=@"(?:(?:sure(?: thing)?|okay|ok|of course|absolutely|certainly|got it|no problem|alright|all right|great|yes|happy to help|you got it|right away|consider it done|done)\b[,.! –—-]*)";
    const string Do=@"(?:turn|adjust|set|open|close|play|pause|launch|check|search|send|call|text|email|add|schedule|remind|book|order|buy|save|delete|remove|mute|unmute|change|lower|raise|increase|decrease|switch|pull (?:it |that |this )?up|move|update|dim|notify|look (?:that|it|this|up|for|into)|find (?!out)|get (?:that|it|this|those)|start (?!with|by|at|from)|stop|create|take care|do (?:that|it|this)|watch|monitor|keep (?:an eye|track|watching)|handle (?:the|it|that|this)|help (?:you )?(?:right away )?(?:find|order|book|get|look|locate|restore|call|pay|dig|open|check|search|set|send|buy|track))";
    const string Doing=@"(?:watching|monitoring|tracking|keeping (?:an eye|track)|listening for|turning|adjusting|setting|opening|closing|playing|pausing|launching|checking|searching|sending|calling|adding|scheduling|booking|ordering|saving|deleting|removing|muting|changing|lowering|raising|increasing|decreasing|switching|pulling|moving|updating|looking (?:that|it|this|up|for|into)|finding|starting|working on (?:it|that))";
    const string Did=@"(?:turned|adjusted|set|opened|closed|played|paused|launched|checked|searched|sent|called|added|scheduled|booked|ordered|saved|deleted|removed|muted|changed|lowered|raised|increased|decreased|switched|moved|updated|started|created)";
    static readonly Regex Promise=new($@"^{Filler}*(?:(?:I['’]ll|I will|I['’]m going to|I am going to|let me|allow me to)(?: (?:just|now|go ahead and|quickly|gladly|happily|also|then))* {Do}|(?:I['’]m|I am)(?: (?:just|now|already|currently))* {Doing})\b|\band (?:I['’]ll|I will) (?:\w+ )?{Do}\b",Options);
    static readonly Regex AndPromise=new($@",?\s+and (?:I['’]ll|I will) (?:\w+ )?{Do}\b.*$",Options|RegexOptions.Singleline);
    static readonly Regex AndStart=new(@",?\s*(?<=[,\s])(?:a(?:n(?:d(?: I(?:['’]\w*)?(?: \w+){0,3})?)?)?)?\s*$",Options);
    static readonly Regex Claim=new($@"^{Filler}*(?:I['’]ve|I have|I)(?: (?:just|now|already))* {Did}\b",Options);
    // "Mute mic" was answered with "Muting the microphone for you now", and nothing had happened. An answer that comes from here never did anything.
    const string Ing=@"(?:(?:un)?mut|(?:un)?pinn?|(?:un)?lock|(?:un)?install|(?:dis)?connect|(?:en|dis)abl|(?:de)?activat|(?:re)?start|(?:re)?nam|(?:re)?load|zoom|scroll|typ|click|press|tapp?|cop[yi]|past|minimiz|maximiz|restor|print|refresh|skipp?|stopp?|hid|show|shar|record|captur|tak|select|highlight|dimm?|brighten|quiet|silenc|dismiss|sav|open|clos|launch|play|paus|resum|turn|switch|chang|adjust|sett?|lower|rais|increas|decreas|mov|delet|remov|clear|empt[yi]|send|call|add|creat|schedul|book|order|buy|cancell?|submitt?|post|upload|download|updat|snapp?|resiz|focus|bring|go|search|find|putt?|undo|mak)";
    const string Ed=@"(?:"+Ing+@"(?:e?d|n)|set|sent|shut|hidden|shown|taken|found|gone|brought|bought|undone|put|on|off|open|louder|quieter|brighter|darker|in full screen)";
    static readonly Regex Order=new(@"^\W*(?:(?:please|hey|okay|ok|and|now|then|just|godview|can you|could you|would you|will you|go ahead and|i (?:want|need) you to)\W+)*(?:(?:un)?mute|(?:un)?pin|(?:un)?lock|(?:un)?install|(?:dis)?connect|(?:en|dis)able|(?:de)?activate|restart|rename|reload|refresh|back ?up|zoom|scroll|type|click|press|tap|copy|paste|minimize|maximize|restore|print|skip|hide|share|record|capture|take (?:a|the) (?:screenshot|picture|photo)|select|highlight|dim|brighten|silence|dismiss|save|open(?! source)|close|launch|play|pause|resume|unpause|turn|switch|change|adjust|set(?! of)|lower|raise|increase|decrease|move|delete|remove|clear|empty|send|add|create|cancel|submit|post|upload|download|update|snap|resize|bring|put|undo|stop (?:the|this|that|it|my|record|shar|play)|start (?:the|this|that|it|my|a|record|shar|play)|make (?:it|this|that|the|my))\b",Options);
    static readonly Regex Ran=new($@"^{Filler}*(?:(?:just|now|successfully) )?{Ing}ing\b(?!.*\b(?:is|are|can|could|may|might|takes?|helps?|means|requires?|needs?|usually|would|depends)\b)|^{Filler}*(?:(?:it|that|this|everything)['’]s |(?:just|now|all|successfully) )*{Ed}\b(?!.*\?)|^{Filler}*(?:it|that|this)['’]s (?:now |all )?done\b|\b(?:is|are) (?:now|all set)\b|\b(?:has|have) (?:now |just |already )?been\b|\b(?:is|are) (?:already )?{Ed}(?: now)?\W*$|^(?:[\w’'-]+ ){{1,4}}(?:sent|set|started|added|saved|deleted|removed|closed|opened|muted|paused|scheduled|cancell?ed|created|moved|copied|printed|booked|ordered|complete[d]?|finished|posted|done)\b|^{Filler}*(?:it|that|this)['’]s (?:live|posted|up|there|ready)\b|^{Filler}*here(?:['’]s| is| are) (?:some|your|the) .{{0,50}}\bfor you\W*$",Options);
    static readonly Regex RanNow=new($@"^{Filler}*(?:(?:just|now) )?{Ing}ing\b[^?]*\b(?:for you(?: now| right away)?|right now|now)\W*$",Options);
    internal static bool IsOrder(string request)=>Order.IsMatch(request);
    static readonly Regex FirstWord=new($@"^{Filler}*\w*$",Options);
    static readonly Regex IngStart=new($@"^{Filler}*{Ing}ing\b",Options);
    static readonly Regex Waits=new(@"^(?:(?:please )?(?:just )?(?:say the word|let me know (?:when|if|once)|tell me when|one moment|just a (?:moment|second)|hold on|give me a (?:moment|second)|it (?:should|will) (?:only )?(?:be|take)|(?:is there )?anything else|what else))\b",Options);
    static readonly Regex OnlyFiller=new($"^{Filler}+$",Options);
    // Somebody else's words, or a text the person asked for, may say "I'll call you".
    static readonly Regex Writing=new(@"\b(?:write|draft|compose|poem|story|song about|lyrics|joke|script|translate|rephrase|reword|rewrite|pretend|role ?play|example|caption|speech|dialog(?:ue)?|what (?:should|could|can|do) i (?:say|write|text|answer|reply)|how (?:do|would|should) (?:you|i) (?:say|answer|reply))\b",Options);
    static readonly Regex Text=new(@"^\W*(?:(?:please|hey|okay|ok|and|now|godview|can you|could you|would you|will you|help me|i (?:want|need) you to)\W+)*(?:write|draft|compose|make up|come up with)\W+(?:me\W+|us\W+)?(?:an?|some|two|three|four|five)\W+(?:[\w-]+\W+){0,4}?(?:notes?|poems?|e-?mails?|letters?|messages?|toasts?|speech(?:es)?|stor(?:y|ies)|jokes?|texts?|repl(?:y|ies)|invitations?|captions?|slogans?|paragraphs?|reviews?|apolog(?:y|ies)|songs?|rhymes?|haikus?|wish(?:es)?|posts?|tweets?|bio|summary|excuses?|cards?)\b",Options);
    static readonly Regex Into=new(@"\b(?:new (?:e-?mail|message|note|letter|post)|called|named|titled|with the (?:title|name|subject)|here|in(?:to|side)?\W+(?:this|the|my|a|an|word|notepad|one ?note|google|outlook|gmail|chrome|edge|discord|slack|whatsapp|teams|it)\b|on\W+(?:this|the|my)\b|and (?:then )?(?:send|post|save|open|put|print|type|copy|e-?mail|text)|e-?mail (?:it|this) to|to (?:this|his|her|their) (?:message|e-?mail|post|comment)|about (?:this|it|that)|this (?:message|e-?mail|page|post|comment))\b",Options);
    /// <summary>"Write a short thank you note" asks for the text itself. "… in Word", "… here" and "… and send it" ask for work in a program.</summary>
    internal static bool WantsText(string request)=>request.Length<=200 && Text.IsMatch(request) && !Into.IsMatch(request);
    static readonly Regex Past=new(@"\b(?:did|have|has|was|were) (?:you|it|that|i)\b|\bwhat (?:did|have|was)\b",Options);
    const string Money=@"(?:dollars?|bucks|euros?|pounds?|pesos?|yen|yuan|rubles?|rupees?|francs?|won|krona|usd|eur|gbp)";
    static readonly Regex Changing=new($@"\b(?:exchange rate|{Money}\b.{{0,25}}\b(?:to|in|into|worth)\b.{{0,15}}\b{Money}|how many {Money}|(?:stock|share|gas|ticket|bitcoin) prices?|price of|prices? (?:for|at)|how much (?:does|do|is|are|would) .{{2,40}} (?:cost|right now|today)|how long .{{0,30}}\b(?:drive|walk|bus|train|flight|fly|bike|ride|get (?:to|from|there|home))\b|(?:nearest|closest|near me|nearby|around here)|(?:open|closed) (?:now|right now|today|tonight|tomorrow|until|on sundays?)|(?:when|what time) (?:does|do|is) .{{2,40}} (?:open|close|closing|leave|arrive)|weather|forecast|going to rain|traffic|who (?:won|is winning)|the score|flight status)\b",Options);
    // What it costs, how far it is from here, and what is newest. An amount of money that nobody named comes from old memory.
    static readonly Regex Costs=new(@"\b(?:how much|costs?|prices?|priced|charg(?:e|es|ing)|go(?:es|ing)? for|run me|sell(?:s|ing)? for|worth|going rate|(?:bitcoin|ethereum|the dow|nasdaq|gold|silver|the euro|the dollar) (?:at|doing|trading)|cheap(?:er|est)?|expensive|more than last|rent|salary|fees?|fare|tickets?)\b",Options);
    static readonly Regex LongAgo=new(@"\b(?:originally|back then|in 1\d{3}|first (?:car|iphone|computer))\b",Options);
    static readonly Regex Amount=new($@"[$€£¥₹]\s?\d|\d[\d,.]*\s?(?:[$€£¥₹]|k\b|{Money}\b|cents?\b)|\b(?:ten|twenty|thirty|forty|fifty|sixty|hundred|thousand|million) {Money}\b",Options);
    static readonly Regex Moving=new(@"\b(?:sun(?:set|rise)|sun (?:is |be )?(?:go|going|come|coming|set|setting|rise|rising)|(?:newest|latest|most recent|current) (?!(?:i|you|we)\b)\w+|new season|(?:storm|snow|rain|hurricane|heat ?wave) (?:is )?coming|windy|need (?:a|my) (?:jacket|coat|sweater)|temperature (?:outside|today|tonight|right now|this|going)|trending|landed|land yet|close by|close to here|near here|(?:next|last) (?:one|show|showing) (?:start|leave)|who is the (?:\w+ )?(?:president|prime minister|ceo|mayor|governor|champion|king|queen|pope)|on sale|a sale|in the news|headlines|umbrella|how (?:cold|hot|warm|windy|humid) is it|(?:snow|rain|storm|sunny|freeze|freezing) (?:today|tonight|tomorrow|this|on|later)|backed up|jammed|traffic|more than last (?:week|month|year)|cheaper|(?:gold|silver|bitcoin|stocks?|market|oil|gas) (?:up|down|high|low)|around here|which gate|how far (?:is|are) .{0,40}\b(?:here|home|work|me|us)\b|how long (?:would|will|does) it take .{0,12}\b(?:get|drive|walk|bike|ride|fly) (?:to|from|there|home)|shorter way|(?:is|are) the \w+(?: \w+)? (?:still )?open|(?:last|next|first) (?:train|bus|flight|ferry|game|match)|when does the .{1,30} (?:close|open|leave|arrive|start))\b",Options);
    // It can't do these while it only talks, whatever it says. The words of a request like "order these by size" are something else.
    static readonly Regex Asks=new(@"^\W*(?:(?:please|hey|okay|ok|and|now|godview|can you|could you|would you|will you)\W+)*(?:remind me|text (?!size|box|message|editor|file|color|colour|to speech)\w|call (?!me\b|it\b|this\b|that\b)(?:my|him|her|them|the|a|\w+$)|(?:e-?mail|message) (?:my|him|her|them|the|\w+ (?:that|about|to|and))|order (?!these|those|them|the (?:numbers|words|list|names|items)|of\b)\w|book (?:me|a|an|us|the)\b|pay\b(?! attention)|print\b|log me (?:in|out)|sign me (?:in|out|up)|buy (?:me|a|an|some|more|the)\b|keep an eye on|tell me when|let me know when|wake me|put .{1,40}\bon my (?:calendar|schedule|list)|add .{1,40}\bto (?:my|the|our) (?:[\w-]+ )?(?:calendar|schedule|list|cart)|turn (?:on|off|up|down|the)\b|cancel (?:my|the|our)\b|set (?:an?|the|my) (?:alarm|timer|reminder)|send (?:my|him|her|them|an?|the)\b|start (?:the|my) (?:dishwasher|washer|dryer|car|oven|coffee|vacuum|robot)|schedule (?:an?|my|the)\b|reserve\b|make (?:an?|me an?|us an?) (?:reservation|appointment|booking))",Options);
    static readonly Regex DidYou=new(@"^\W*(?:(?:and|so|hey|okay|ok|wait)\W+)*(?:(?:did|have|has|were|are) you\b(?! get (?:enough|a good)).{0,30}\b(?:sen[dt]|(?:e-?)?mail(?:ed)?|text(?:ed)?|submit(?:ted)?|sav(?:e|ed)|delet(?:e|ed)|remov(?:e|ed)|turn(?:ed)?|finish(?:ed)?|cal(?:l|led)|order(?:ed)?|book(?:ed)?|pa(?:y|id)|print(?:ed)?|download(?:ed)?|install(?:ed)?|updat(?:e|ed)|mov(?:e|ed)|post(?:ed)?|upload(?:ed)?|add(?:ed)?|set|clos(?:e|ed)|lock(?:ed)?|empt(?:y|ied)|back(?:ed)? up|cancel(?:l?ed)?|remind(?:ed)?|repl(?:y|ied)|fix(?:ed)?)\b|(?:did|has|is|was) (?:the |my |that |it |this )*.{0,30}\b(?:go through|gone through|sent|saved|delivered|finished?|set|uploaded|deleted|printed|installed|downloaded|downloading|uploading|printing|updating|installing|backed up|paid|booked|done|get here|arrived?|come in|shipped)\s*\??$)",Options);
    static readonly Regex Fact=new(@"\b(?:(?:19|20)\d\d|what year|history|war|world|movie|book|song|treaty|empire)\b",Options);
    // "I'm not seeing any on your screen" without a picture of it.
    static readonly Regex Peeks=new(@"^(?:(?:no|yes|well|so|okay|hmm)[,. ]+)*(?:I(?:['’]m| am)(?: not)? (?:seeing|looking at)|I (?:don['’]t |do not |can |can['’]t )?see (?!why|how|what you|that you|your point)|it looks like (?:you|your))",Options);
    static readonly Regex MoreHelp=new(@"^(?:(?:or|and|but|also|so|just)[, ]+)*(?:(?:please )?(?:just )?(?:let me know|say\b|tell me|give me|show me|ask me)|for example, if|(?:would|do) you (?:like|want)|want (?:me|to)|shall|should (?:i|we))\b",Options);
    static readonly Regex Calendar=new(@"\b(?:on|in|to|from) (?:my|the|our) (?:calendar|schedule|agenda)\b|\b(?:my|do i have (?:any|an?)) (?:appointments?|meetings?|plans)\b|\bwhat do i have (?:to do )?(?:on|today|tomorrow|this)\b",Options);
    // Whether somebody is on leave, has to meet someone or left the keys at work is known to nobody but them.
    static readonly Regex Own=new(@"\b(?:do i work\b(?! out)|(?:my|the) shift\b|am i (?:on (?:leave|vacation|holiday|call|the list)|off (?:today|tomorrow|on|this|next)|free|busy|late|working|meeting|seeing|supposed to|scheduled|booked|invited)|(?:do|did) (?:i|we) (?:have|need) to (?:work|meet|see|call|visit|pay|text|pick|be|go to work|leave)\b|when (?:do|am|will) (?:i|we) (?:work(?:ing)?|start(?:ing)?|finish(?:ing)?|leav(?:e|ing)|fly(?:ing)?|go(?:ing)? back|get(?:ting)? paid|meet(?:ing)?|get off)\b|(?:when|what time|what day) (?:is|are|was|were|does|did) my (?!tax)|where (?:is|are|did i (?:put|leave|park)) (?:my )?(?:keys?|wallet|phone|bag|car|glasses|passport)|where did i\b|(?:did|has|have) (?:i|anyone|anybody|someone|somebody) (?!ever\b)|what did i\b|when did i\b|do i (?:still )?have (?:any |some )?(?:\w+ ){1,3}(?:at home|left|today|tomorrow|tonight|in the (?:fridge|house|car))|do i have (?:any |some )?(?:homework|tests?|exams?|practice|bills?|chores|class(?:es)?|mail)\b|what (?:size|kind of \w+) .{0,12}\bdo i (?:wear|have|drive|use)|how (?:old|tall|heavy) (?:is my|am i)|who (?:called|texted|e-?mailed|messaged) me|how old is my|what(?:['’]s| is) (?:the name of my|my (?!computer|pc|ip|screen|windows))|^\W*(?:is|are) (?:the|my) (?:\w+ )?(?:doors?|garage|stove|oven|gate|windows? at home|iron|lights? at home|alarm at home) (?:locked|unlocked|open|closed|shut|on|off)\W*$|^\W*is (?!this|it|that|there|the|he|she)[a-z]+ (?:home|awake|asleep)\W*$|is my (?:package|order|mom|mum|dad|wife|husband|son|daughter|brother|sister|friend|boss|appointment|meeting|flight)|how many (?:unread |new )?(?:e-?mails?|messages?)|how much (?:do|did) i\b|my (?:to[- ]?do|shopping|grocery|task|guest|packing) list)",Options);
    static readonly Regex OwnTold=new($@"^{Filler}*(?:(?:no|yes|well|so)[,. ]+)*(?:(?:I (?:don['’]t |do not |can )?see|you(?:['’]re| are| have| don['’]t have)|it(?:['’]s| is)(?: not)?|that(?:['’]s| is)(?: not)?|there(?:['’]s| is) nothing|nothing)\b.*\b(?:(?:on|in|from) your (?:to[- ]?do list|list|shopping list|calendar|schedule|agenda|inbox)\b(?!['’])|(?:nothing|anything|is|are) (?:else )?(?:scheduled|planned|booked))|you(?:['’]re| are) (?:not )?(?:on (?:leave|vacation|holiday)|scheduled|booked|off (?:today|tomorrow|until|on)|free (?:at|today|tomorrow|until|on))|nothing (?:is )?(?:scheduled|planned|booked))",Options);
    static readonly Regex OwnStart=new(@"^(?:(?:no|yes|well|so)[,. ]+)*(?:n(?:o(?:t(?:h(?:i(?:ng?)?)?)?)?)?|y(?:e?s?|ou?)?|you\b.*|you['’].*|nothing\b.*|it(?:['’]s| is).*|that(?:['’]s| is).*|there(?:['’]s| is).*|i(?: .*)?)$",Options);
    static readonly Regex Unsure=new(@"\b(?:depends|you(?:['’]d| would| probably)? know|haven['’]t told|told me|check (?:your|with)|if you|sounds like)\b",Options);
    // "What's your name? I'll look up your schedule." waits for what comes next.
    static readonly Regex AsksYou=new(@"^(?:what(?:['’]s| is| are) your\b|where (?:are|do) you\b|(?:what|which) (?:city|town|street|address|zip|area|place|date|time)\b).*\?$",Options);
    static readonly Regex Offer=new($@"^{Filler}*(?:(?:or|and|also|but)[, ]+)*(?:(?:please )?(?:just )?(?:tell|give|send|show|share|say|upload)\b.{{0,80}}\band I(?:['’]ll| will| can| could)\b|(?:would you like me to|do you want me to|want me to|shall i|should i)(?: (?:also|just|quickly))* {Do}\b|if you (?:tell|give|send|share|let)\b.{{0,80}}\bI(?:['’]ll| will| can| could)\b|I (?:can|could)(?: (?:also|just|quickly))* {Do}\b.*\b(?:for you|if you (?:want|like|tell|give)|once you)\b)",Options);
    static readonly Regex Abilities=new(@"\b(?:what (?:else )?can you|how can you|can you help|who are you|what are you|what do you do|are you able)\b",Options);
    // Acting out a look: "Let me check… nothing scheduled in that slot."
    static readonly Regex Acts=new($@"^{Filler}*(?:let me (?:have a look|take a look|look|check|search|pull)|I['’]m (?:looking|checking|searching)|(?:checking|looking|searching)(?: (?:now|that|it|for that))?\s*(?:…|\.|$))",Options);
    static readonly Regex Found=new(@"^(?:okay[,. ]+|ah[,. ]+|yes[,. ]+|no[,. ]+)*(?:nothing|no (?:results|events|meetings|appointments|entries)|found|I (?:found|see|don['’]t see|can see)|it (?:says|shows|looks)|(?:there(?:['’]s| is| are)|you have) (?:nothing|no|one|two|three|\d))\b",Options);
    static readonly Regex Admits=new(@"\b(?:don['’]t (?:know|have)|do not (?:know|have)|can['’]t|cannot|unable|not (?:sure|able)|no (?:access|live|way to)|not connected|isn['’]t something)\b",Options);
    // General knowledge that sounds like a price, a trip or the person's own life. It doesn't change, so an answer is fine.
    static readonly Regex General=new($@"\b(?:1\d{{3}}|in (?:19|20[01])\d+|war of|weigh(?:s|t)?|kilo(?:gram)?s?|grams?|ounces?|stones?|(?:to|from|on|around|closest to) (?:the )?(?:moon|mars|sun|world|earth|equator|globe)|(?:stars?|planets?|galax(?:y|ies)|black holes?|formula|as a country|the eu|the uk)|in general|on average|system called|opportunity cost|price of (?:freedom|love|fame|success|peace|glory)|cost of (?:living mean|sales)|lose a week)\b|^\W*how many pounds\b(?!.*\b(?:dollars?|euros?|yen|cost|worth)\b)",Options);
    static readonly Regex HowTo=new(@"^\W*(?:(?:so|and|okay|ok|hey|please)\W+)*(?:how (?:do|can|could|would|should) (?:i|you|we)|how to|why|what(?:['’]s| is) (?:the difference|a|an)|can you explain|explain)\b",Options);
    static readonly Regex Needs=new(@"\b(?:(?:do|did) (?:i|we) (?:have|need) to|am i free to)\b",Options);
    static readonly Regex Personal=new(@"\b(?:today|tonight|tomorrow|yesterday|later|this (?:morning|afternoon|evening|week|weekend|month)|next|last|(?:mon|tues|wednes|thurs|fri|satur|sun)days?|at \w+|by \w+|her|him|them|my|our|mom|mum|dad|boss|work\W*$|leave\W*$|again|now|yet)\b",Options);
    // It can compare, suggest and check an answer while it talks.
    static readonly Regex TalkOffer=new(@"\bI(?:['’]ll| will| can| could) (?:(?:also|then|gladly|happily) )?(?:help (?:you )?(?:to )?(?:compare|decide|think|choose|pick|plan|practi[cs]e|weigh|word|write)|suggest|recommend|compare|explain|guess|tell you|give you (?:an? |some |more )?(?:\w+ )?(?:ideas?|examples?|hints?|tips?|clues?)|check (?:it|that|them|your answers?)\W*$)",Options);
    static readonly Regex Jam=new(@"\b(?:is|are|will|how)\b.*\b(?:backed up|jammed|traffic|cheaper|more than last|(?:gold|silver|bitcoin|stocks?|market|oil|gas) (?:up|down|high|low))\b",Options);
    static readonly Regex Named=new(@"\d|\b(?:one|two|three|four|five|six|seven|eight|nine|ten|fifteen|twenty|thirty|forty|fifty|sixty|hundred|thousand|half an hour|an hour)\b|(?<=[a-z,] )[A-Z][a-z]+",RegexOptions.CultureInvariant|RegexOptions.Compiled);
    static readonly Regex Sentence=new(@"(?:[^.?!\n]|[.?!](?=[^\s”""’')]))+(?:[.?!]+[”""’')]*(?:\s+|$)|\n+|$)|[.?!\n]+\s*",RegexOptions.CultureInvariant|RegexOptions.Compiled);

    /// <summary>A price, a rate, a travel time or a place nearby. Nothing of such an answer is shown before it is whole.</summary>
    internal static bool ChangesOften(string request)=>!Writing.IsMatch(request) && !Calendar.IsMatch(request) && !Own.IsMatch(request) && Changing.IsMatch(request);

    /// <summary>What may be shown of an answer so far. It only ever gets longer, because words that were said can't be taken back.</summary>
    /// <param name="seen">The model looked at a picture of the screen, so a price or a date may be on it.</param>
    /// <param name="known">What was said before and what the person had it remember.</param>
    internal static string Shown(string request,string answer,bool finished,bool seen=false,string known="")=>Shown(request,answer,finished,out _,seen,known);
    internal static string Shown(string request,string answer,bool finished,out Why why,bool seen=false,string known="")
    {
        why=Why.None;
        if(answer=="" || Writing.IsMatch(request))return answer;
        bool known0=General.IsMatch(request) && !Regex.IsMatch(request,@"\b(?:right now|today|tonight|this (?:morning|evening|week)|near me|nearby)\b(?! in general)",Options & ~RegexOptions.Compiled),howTo=HowTo.IsMatch(request),calendar=!seen && !howTo && Calendar.IsMatch(request),history=Fact.IsMatch(request),own=!seen && !calendar && !history && !known0 && !howTo && Own.IsMatch(request) && !(Needs.IsMatch(request) && !Personal.IsMatch(request)),ability=Abilities.IsMatch(request),how=Regex.IsMatch(request,@"\bhow (?:do|can|to|would)\b",Options & ~RegexOptions.Compiled),acted=false;
        bool asks=!seen && Asks.IsMatch(request),costs=!seen && !known0 && Costs.IsMatch(request) && !LongAgo.IsMatch(request) && !Amount.IsMatch(request),changes=!seen && !known0 && (Changing.IsMatch(request) || Moving.IsMatch(request)),did=!seen && !asks && !history && !changes && !own && DidYou.IsMatch(request);
        // Every word waits here: a wrong number is wrong from the first word.
        if(calendar || own || asks || did || costs || changes){
            if(!finished)return "";
            bool told=Told(answer,known),admits=Admits.IsMatch(answer);
            if(asks && !told){why=calendar?Why.OwnLife:Why.NotDone;return calendar?NoCalendar:NotDone;}
            if(did && !told){why=Why.NotDone;return NotSure;}
            if((calendar || own) && !told && (admits || !Unsure.IsMatch(First(answer)))){why=Why.OwnLife;return calendar?NoCalendar:NotTold;}
            // A long "I don't know, but try a website" says less than the short one.
            if(!own && !calendar && !told && (changes && (admits || Named.IsMatch(answer) || Jam.IsMatch(request)) || costs && Amount.IsMatch(answer))){why=Why.Changes;return NotKnown;}
        }
        bool past=Past.IsMatch(request),dropped=false,admitted=false,ran=false,order=!past && !how && Order.IsMatch(request),general=!(changes || costs || own || calendar);
        var said=new StringBuilder();string held="";
        var parts=Sentence.Matches(answer).Select(m=>m.Value).ToArray();
        for(int i=0;i<parts.Length;i++){
            string part=parts[i],core=part.Trim();
            bool open=!finished && i==parts.Length-1 && !Regex.IsMatch(part,@"[.?!][”""’')]*\s+$|\n$");
            // "… and I'll book it" at the end of a good sentence: the sentence stays, the promise goes.
            if(general && AndPromise.Match(part) is {Success:true} later && (open || TalkOffer.IsMatch(core))){if(open){part=part[..later.Index];core=part.Trim();}}
            else if(AndPromise.Match(part) is {Success:true} more && Promise.Match(core) is {Success:true,Index:>0}){part=part[..more.Index].TrimEnd(' ',',')+". ";core=part.Trim();dropped=true;open=false;}
            else if(open && AndStart.Match(part) is {Success:true} waits)part=part[..waits.Index];
            // After "I can’t" or something left out, a question or an offer leads nowhere. It shows only at its end.
            if(open && (order || FirstWord.IsMatch(core) || IngStart.IsMatch(core) || dropped || admitted || Undecided(core,past,!seen)))break;
            if(core!="" && !open && !how && (order?Ran:RanNow).IsMatch(core)){dropped=ran=true;held="";continue;}
            if(general && !open && !dropped && TalkOffer.IsMatch(core)){said.Append(held).Append(part);held="";continue;}
            if((dropped || admitted) && core!="" && (core.EndsWith('?') || MoreHelp.IsMatch(core))){dropped=true;continue;}
            if(core!="" && !open && (Promise.IsMatch(core) || !past && Claim.IsMatch(core))){dropped=true;acted=!seen && Acts.IsMatch(core);held="";continue;}
            if(core!="" && !open && (!ability && Offer.IsMatch(core) || !seen && Acts.IsMatch(core))){dropped=true;acted=Acts.IsMatch(core);held="";continue;}
            if(!seen && !how && core!="" && !open && OwnTold.IsMatch(core) && !Told(core,known)){dropped=true;why=Why.OwnLife;held="";continue;}
            if(!seen && !how && !open && Peeks.IsMatch(core)){dropped=acted=true;held="";continue;}
            if(acted && !open && Found.IsMatch(core))continue;
            if(dropped && Waits.IsMatch(core))continue;
            // "Sure!" waits for what comes after it.
            if(OnlyFiller.IsMatch(core) || !seen && !open && AsksYou.IsMatch(core)){held+=part;continue;}
            said.Append(held).Append(part);held="";
            admitted|=!seen && !open && Admits.IsMatch(core) && core.StartsWith("I",StringComparison.Ordinal);
        }
        string text=said.ToString();
        if(!finished)return text;
        // "Done." alone says the same.
        if(ran && text.Trim()=="" || order && text.Trim()=="" && OnlyFiller.IsMatch(answer.Trim())){why=Why.NotDone;return NotRun;}
        if(!dropped)return text+held;
        if(text.Trim() is {Length:>0} left){why=Why.None;return left;}
        if(why==Why.OwnLife)return NotTold;
        if(calendar || own || changes){why=changes?Why.Changes:Why.OwnLife;return calendar?NoCalendar:own?NotTold:NotKnown;}
        why=Why.NotDone;return NotDone;
    }
    static string First(string answer)=>Sentence.Match(answer).Value.Trim();
    // A date or a name that somebody told it before is no invention.
    static bool Told(string answer,string known)=>known!="" && Named.Matches(answer).Select(m=>m.Value).Where(x=>x!="I").ToArray() is {Length:>0} facts && facts.All(x=>Regex.IsMatch(known,$@"(?<!\w){Regex.Escape(x)}",Options & ~RegexOptions.Compiled));
    static readonly string[] Starts={"let me ","allow me to ","just say ","just let me ","just a moment","one moment","hold on","give me ","please ","tell me ","say the ","it should ","it will ","sure thing","of course","absolutely","certainly","no problem","all right","alright","right away","consider it done","happy to help","you got it","got it","would you like me ","do you want me ","want me to ","shall i ","should i ","anything else","is there anything ","what else","if you ","checking","looking","searching","found ","nothing ","there is ","there's ","it is ","it's ","it’s ","it says ","it shows ","it looks ","that is ","that's ","that’s ","there’s ","you ","yes,","well,","okay,","what ","which ","where ","send me ","share ","show me "};
    // The sentence that is still being written may yet become a promise.
    static bool Undecided(string core,bool past,bool unseen)
    {
        string rest=Regex.Replace(core,$"^{Filler}+","",Options);
        if(unseen && (OwnStart.IsMatch(rest) || Regex.IsMatch(rest,@"^(?:w(?:h(?:a(?:t.*)?|e(?:r(?:e.*)?)?|i(?:c(?:h.*)?)?)?)?|would.*|want.*|do you.*|shall.*|should.*|is there any.*|anything.*|if.*|(?:yes|no|well|so)\b.*|(?:tell|give|send|show|share)\b.*|checking.*|looking.*|searching.*|found.*|ah.*|okay.*|it (?:says|shows|looks).*)$",Options & ~RegexOptions.Compiled)))return true;
        if(rest.Length<4 || Starts.Any(x=>x.StartsWith(rest,StringComparison.OrdinalIgnoreCase)))return true;
        return Regex.IsMatch(rest,@"^(?:I(?:['’](?:ll|m|ve)?)?\b|let me|allow me|just (?:say|let|a)|one mom|hold|give me|please|tell me|say )",Options) ;
    }
}
