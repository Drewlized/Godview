using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// "Okay my sister just got here so can you print this page and um bring up my calendar". One short question to the model on
/// this PC cuts a rambling sentence into requests. The model only proposes. The code here decides: it asks only about a
/// sentence that can't be a story, a question or a condition, and it takes only the person's own words, in their own order.
/// When anything is off, the answer is null and the whole sentence takes the same way as before.
/// </summary>
internal static class CutThings
{
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    internal const int Tokens=90;
    internal const string Grammar="root ::= \"-\" | line (\"\\n\" line){0,4}\nline ::= [^\\n-] [^\\n]{2,90}";
    internal const string Rules="""
        You cut one spoken sentence into the separate things the person asks the computer to do.
        Write each request on its own line, in the order they should be done, using only the person's own words. Leave out small talk, fillers and polite words. When one verb counts for several things, repeat it: "open word and excel" is "open word" and "open excel".
        Write only - when there are not two or more separate requests to do now. That is so for: one request, a question, a story, something another person said or wrote, a plan or habit, a condition (if, when, unless), a choice (or), a correction, a "don't", text to type or search for that itself holds "and", and names with "and".

        Sentence: um okay my sister just got here so can you pause the music and bring up my calendar
        pause the music
        bring up my calendar

        Sentence: my teacher told us to open word and close excel
        -

        Sentence: search for how to close a tab and open it again
        -

        Sentence: print this page it's for my mum then shut the browser and um maybe make it quieter
        print this page
        shut the browser
        make it quieter

        Sentence: if the download is finished close the browser and turn off wifi
        -

        Sentence: launch steam and discord the boys are waiting
        launch steam
        launch discord
        """;

    // A condition, a choice, a correction, a negation, a later time, or words that belong to somebody else.
    static readonly Regex never=new(@"\b(?:not|\w+n[’']t|dont|cannot|never|nope|without|unless|except|if|when|whenever|until|till|or|once|as (?:soon|long|far) as|the (?:moment|minute|second|instant)(?! (?:one|tab|video|link))|by the time|in case|before|after (?!that\b|you[’']?(?:ve)? )|during|while (?!you[’']?re at it|that)|myself|themselves|himself|herself|yourself|by hand|instead of|rather|actually|wait|hold on|i mean|i meant|scratch that|forget|later|soon|next (?:week|month|year|time)|in (?:a|an|\w+) (?:second|sec|minute|moment|hour|bit)s?|according|reckons?|makes|made|apart|besides|excluding|save for|tomorrow|tonight|yesterday|same time|"+
        @"said|says|saying|told|asked|asks|asking|wrote|writes|written|reads|goes|named|titled|called|lyrics|quote|supposed|used to|was going to|going to ask|would have|could have|should|always|usually|sometimes|every|everyone|remember|imagine|pretend|explain|translat\w*|spell|teach|tutorial|step|steps|example|as in|"+
        @"why|how|who|whose|whether|allowed|possible|difference|which|hate|joke|dream\w*|story|poem|password)\b|[?""“”]",Loose);
    // "I just hit undo and then save": what somebody did or does is a story. "Can you open" is a request.
    static readonly Regex did=new(@"\b(?:i|we|he|she|they|(?<!\b(?:can|could|would|will|do|if) )you) (?:just |already |accidentally |then |also )?(?:hit|press\w*|click\w*|open\w*|clos\w+|shut|sav\w+|turn\w*|undo|undid|delet\w+|mut\w+|paus\w+|play\w*|launch\w*|put|print\w*|typ\w+|switch\w*|mov\w+|think|thought)\b",Loose);
    // Said to a person in the room: "turn your music down and open the window".
    static readonly Regex room=new(@"\b(?:your|yours|yourself)\b|^(?:get (?:off|out|up|down|in|away)|come|sit|stand)\b|\b(?:lights?|lamps?|heating|heater|oven|stove|kettle|fridge|telly|tv|fan|taps?|doors?|curtains|blinds|car|dishwasher|washing)\b|^(?:open|close|shut) the windows?$",Loose);
    // These hold such a word and change nothing: a setting's name, politeness, and why the person asks.
    const string harmless=@"\bdo not disturb\b|\bif you (?:could|can|would|don[’']t mind)\b|\bno (?:other changes|rush|hurry|worries)\b|\b(?:i|we|you|he|she|they) (?:can[’']?t|cannot|can not|couldn[’']t) (?:see|hear|sleep|focus|concentrate|think|stand|find)\b";
    static readonly Regex question=new(@"^(?:is|are|was|were|am|do|does|did|has|have|had|should|may|might|what|where|(?:can|could|would|will) (?:i|we|it|he|she|they|anyone|somebody|someone|the|my|this|that))\b",Loose);
    // The person's own text runs to the end of the sentence. Nobody can tell where it stops.
    static readonly Regex text=new(@"^(?:type|write|dictate|insert|note|jot|say|send|message|text|reply|tell|add|put (?:a |up )(?!bit)|make a note|stick a|remind|(?:set|add|make|create) (?:a |the |my )?(?:reminder|alarm for|title|name|note)|rename|name)\b",Loose);
    static readonly Regex search=new(@"^(?:search|google|look up|look for|find|play|watch|put on|show me (?!the desktop))",Loose);
    static readonly Regex starts=new(@"^(?:open|launch|start|fire up|boot up|run|load|close|shut|quit|exit|kill|end|get|give|bring|pull|fetch|grab|go|head|pop|jump|hop|swap|switch|flip|take|make|turn|set|put|bump|crank|stick|throw|chuck|drop|lower|raise|reduce|increase|decrease|dim|brighten|mute|unmute|silence|pause|play|resume|continue|carry on|stop|skip|rewind|shuffle|repeat|"+
        @"minimi[sz]e|maximi[sz]e|hide|shrink|enlarge|restore|move|drag|snap|pin|scroll|zoom|copy|cut|paste|save|undo|redo|select|highlight|bold|underline|cent(?:er|re)|delete|remove|clear|empty|print|bookmark|refresh|reload|reopen|lock|restart|check|connect|disconnect|join|search|google|look|find|show|see|read|tell me|"+
        @"type|write|add|create|new|remind|cancel|wake|sign|log|download|update|record|snooze|let me see|full screen|(?:the )?(?:volume|brightness|sound|bluetooth|wi-?fi)|press|hit|click|choose|pick|email|send|attach|share)\b",Loose);
    static readonly Regex does=new(starts.ToString().Replace("^",@"\b"),Loose);
    static readonly Regex lasting=new(@"\b(?:shut\b.*\bdown|restart|reboot|power off|turn off (?:the |my |this )?(?:computer|pc|laptop)|log (?:off|out)|sign out|delete|erase|wipe|format|uninstall|empty|send|e-?mail|post|reply|buy|order|pay|book)\b",Loose);
    static readonly HashSet<string> small=new("um umm uh uhh uhm er erm ah hmm mm like please just kindly you know basically maybe quickly quick the a an my me for some that this up now then also too well so okay ok oh".Split(' '));

    /// <summary>May the model be asked about this sentence at all?</summary>
    internal static bool May(string sentence)
    {
        string s=Bare(Regex.Replace(sentence,harmless,m=>new string(' ',m.Length),Loose));
        return s.Length is >=16 and <=300 && Words(s).Length>=5 && !s.Any(char.IsControl) && !never.IsMatch(s) && !did.IsMatch(s) && !question.IsMatch(s) &&
            // One verb and nothing that joins is one request. The model isn't needed for that.
            (Regex.IsMatch(s,@"\b(?:and|then|also|plus|after|as well)\b",Loose)?1:2)<=does.Count(s);
    }
    static string Bare(string s)=>SeveralThings.Bare(Regex.Replace(s,@"\s+"," ").Trim());
    static Match[] Words(string s)=>[..Enumerable.Cast<Match>(Regex.Matches(s,@"[\p{L}\p{N}%]+(?:[’'.-][\p{L}\p{N}]+)*"))];
    static string Key(string word)=>word.ToLowerInvariant().Replace('’','\'');

    /// <summary>The parts, when every one of them stands in the sentence and the rest is only talk around them.</summary>
    internal static SentencePart[]? Read(string sentence,string answer,Func<string,string?> app)
    {
        if(!May(sentence))return null;
        string[] lines=[..answer.Split('\n').Select(l=>l.Trim().TrimEnd('.',',','!',';').Trim()).Where(l=>l.Length>0)];
        if(lines.Length is <2 or >SeveralThings.Most || lines.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=lines.Length)return null;
        var words=Words(sentence);string[] all=[..words.Select(w=>Key(w.Value))];
        var taken=new bool[all.Length];
        var parts=new List<SentencePart>();
        int at=0;string[] before=[];
        foreach(string line in lines){
            string[] want=[..Words(line).Select(w=>Key(w.Value))];
            if(want.Length==0 || !starts.IsMatch(line) || room.IsMatch(line))return null;
            if((Place(all,want,0,at) ?? Borrow(all,want,before,at)) is not {} found)return null;
            foreach(int i in found)taken[i]=true;
            // Nothing the person said in the middle of a request may be lost.
            for(int i=found[0];i<=found[^1];i++)if(!taken[i] && !small.Contains(all[i]))return null;
            at=found[^1]+1;before=want;
            // "Mute the mic": the model may not leave out what is muted.
            if(want.Length==1 && at<all.Length && all[at] is "the" or "a" or "an" or "this" or "that" or "it" or "all")return null;
            var known=SeveralThings.Know(line,app);
            if(text.IsMatch(line)){
                // All that follows belongs to the text.
                if(at<all.Length || line!=lines[^1] || found[^1]-found[0]+1!=found.Count)return null;
            }
            // "Search for salt and vinegar": what follows must be a request by itself.
            if(parts.Count>0 && search.IsMatch(parts[^1].Text) && known==null && !Regex.IsMatch(string.Join(' ',all[Math.Max(0,found[0]-4)..found[0]]),@"\b(?:then|can you|could you)\b"))return null;
            // Shutting down, deleting, sending and paying stay with the route that knows how to ask. Writing in an app that was just opened is one job.
            if(known==null && (lasting.IsMatch(line) || parts.Count>0 && Regex.IsMatch(line,@"^(?:write|draft|compose|create|make (?:me )?an?)\b",Loose)))return null;
            // "Find the photos from Cornwall and put them on as a slideshow" is one job for the model. Alone, "them" says nothing.
            if(parts.Count>0 && known==null && Regex.IsMatch(line,@"\b(?:it|this|that|these|those|them|there|one|same)\b",Loose))return null;
            parts.Add(known ?? new(line,PartKind.Other));
        }
        // What stays over has to be talk.
        for(int i=0;i<all.Length;i++){
            if(taken[i])continue;
            int end=i;while(end<all.Length && !taken[end])end++;
            string rest=sentence[words[i].Index..(words[end-1].Index+words[end-1].Length)];
            if(i>0 && !After.IsMatch(rest) || i==0 && someone.IsMatch(rest))return null;
            if(!Talk(rest,end<all.Length) || i>0 && Regex.IsMatch(rest,@"\b(?:them|those)\b",Loose))return null;
            i=end;
        }
        // One of today's routes may do the whole sentence, with one question.
        return SeveralThings.OtherWindow(parts) || SeveralThings.Know(sentence,app)!=null || SeveralThings.AlreadyOne(Bare(sentence),sentence,parts,app)?null:[..parts];
    }
    // "Launch Steam and Discord": the verb is said once and counts twice.
    static List<int>? Borrow(string[] all,string[] want,string[] before,int at)
    {
        int own=0;
        while(own<3 && own<want.Length-1 && own<before.Length && want[own]==before[own])own++;
        for(;own>0;own--)if(Place(all,want,own,at) is {} found)return found;
        return null;
    }
    // The words of one request in the sentence, from a place on. Only small words may stand between them.
    static List<int>? Place(string[] all,string[] want,int skip,int from)
    {
        if(skip>=want.Length)return null;
        for(int start=from;start<all.Length;start++){
            if(all[start]!=want[skip])continue;
            var found=new List<int>{start};int i=start+1,w=skip+1;
            while(w<want.Length && i<all.Length){
                if(all[i]==want[w]){found.Add(i);w++;i++;}
                else if(small.Contains(all[i]) && i-found[^1]<=3)i++;
                else break;
            }
            if(w==want.Length)return found;
        }
        return null;
    }
    // "Close everything apart from Chrome": what follows a request directly belongs to it, unless it begins as something new.
    static readonly Regex After=new(@"^(?:and|then|also|plus|so|because|cause|cos|coz|since|as well|too|i|i[’']\w+|it[’']?s|it is|he|she|he[’']s|she[’']s|they[’']re|there[’']s|my|the \w+(?: \w+)? (?:is|are|has|have)|we|we[’']re|thanks|thank|please|okay|ok|um+|uh+|er+m?|like|yeah|cheers|now|real|right now|oh|no (?:other changes|rush|hurry|worries)|if you (?:could|can|would|don[’']t mind)|\w+[’']s (?:on|at|in|coming|waiting|here|calling)|for (?:me|my|a sec|a second|a minute|a bit|now)|you know|while)\b",Loose);
    // "Sarah can you pull up the report": said to Sarah.
    static readonly Regex someone=new(@"^(?:(?:um+|uh+|so|okay|ok|oh|and|well|hey|hi|yo) )*(?!(?:um+|uh+|er+m?|so|okay|ok|oh|and|well|hey|hi|yo|now|then|also|please|right|alright|yeah|yes|yep|hello|god ?view|computer|orbit|buddy|man|mate|dude|bro|maybe|actually|anyway|first|quick|quickly|just|there|here|but|because|cause|cos|thanks|great|cool|good|perfect|nice|fine|sorry|hmm+|mm+|like|plus|today|tired|bored)\b)[a-z]+,? (?:can|could|would|will) you\b",Loose);
    // "And answer Sam" in between is a request that the model left out, whatever its verb is.
    static readonly Regex left=new(@"^(?:(?:and|then|plus|also|um+|uh+) )+(?!(?:i|you|we|he|she|they|it|there|here|this|that|these|those|because|cause|cos|coz|so|since|as|while|is|are|was|all|both|for|with|at|in|on|of|to|and|but|like|then|than|thanks|thank|love|bye|hey|hi|well|what|damn|god|oh|not|see|my|the|a|an|our|your|his|her|their|please|just|maybe|um+|uh+|er+m?|okay|ok|yeah|now|also|plus|too|right|real|really|quickly|quick|some|someone|somebody|people|everything|nothing|today|can|could|would|will|let|lets|let[’']s|\w+[’'](?:s|re|m|ll|ve|d))\b)[a-z]+ [\w’']+",Loose);
    static bool Talk(string rest,bool more)
    {
        if(left.IsMatch(rest))return false;
        string said=Regex.Replace(rest,harmless," so ",Loose);
        said=SeveralThings.Around(Regex.Replace(said.Trim(),@"^first\b|\bfirst(?: of all)?$|\b(?:honestly|seriously|finally|obviously|anyway)$|\byou can(?: now)?$|^let me$|\bfor a (?:sec|second|minute|moment|bit)\b","",Loose));
        if(said.Length==0)return true;
        if(Words(said).Length>14 || Regex.IsMatch(said,@"\b(?:only|just the|(?<!a )second|first|last|(?:the )?other (?:one|tab|window|app|screen)|another|(?:the|on|my) (?:left|right)(?! on)|monitor)\b|^(?:i|you|we|he|she|they) (?:just |already )?(?:minimi[sz]ed|shut|closed|opened|had|saved|made|wrote|used|found|downloaded|took|like[ds]?|want(?:ed)?|sent|got)(?: (?:before|earlier|there|just now|last \w+))?$|^(?:over |right )?there$|^(?:(?:that|which) (?:i|you|we|he|she|they|says?|has|starts?)\b|with|from|in|on|to|for|by|at) ",Loose) && !Regex.IsMatch(said,@"^for (?:my|a|the) \w+$",Loose))return false;
        // A request that the model left out must not get lost.
        if(SeveralThings.Asks(said) || starts.IsMatch(said))return false;
        // "Crop the photo" is one too, with a verb that isn't on any list here.
        if(Regex.IsMatch(said,@"^(?!(?:i|you|we|he|she|they|it|there|here|this|that|these|those|because|cause|cos|so|since|as|while|is|are|was|all|both|for|with|at|in|on|of|to|and|but|like|then|than|thanks|love|bye|hey|hi|well|what|damn|god|oh|not|see)\b)[a-z]+ (?:the|my|a|an|this|that|it|them|all|up|down|off|out|everything)\b",Loose))return false;
        // "I'll open the spreadsheet", "I'm gonna go make tea": the person does it.
        if(more && Regex.IsMatch(said,@"(?:\w[’'](?:ll|d|m|re|ve)|\b(?:go|goes|going|gonna|come|help|let|lets|make|makes|made|had|have|having|start|started|try|tried|trying|about|could|should|must|will|would|can))$",Loose))return false;
        return !more || !SeveralThings.Unfinished(said);
    }
}
