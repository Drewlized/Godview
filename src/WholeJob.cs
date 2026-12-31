using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// A sentence that asks for a whole job: "Open Notepad, write a packing list and save it". The AI model that sorts requests has one answer
/// for a sentence, so it kept only "open Notepad". Such a sentence goes to the planner as it was said. Pure code.
/// It approves nothing. Every step still passes the same checks and questions.
/// </summary>
internal static class WholeJob
{
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Polite=@"(?:(?:hey|so|ok|okay|well|now|just|please|also|orbit|god ?view|go ahead and|(?:can|could|would|will) you(?: please)?|i(?:'d| would) like you to|i (?:want|need) you to|i want to|let's|help me(?: to)?)[,\s]+)*";
    const string Verb=@"(?:open|launch|start|make|create|move|put|copy|paste|name|rename|call it|draw|paint|sketch|write|type|save|fill|add|find|look (?:up|for|at)|search|go to|go into|head to|switch to|turn (?:on|off|it)|set|change|replace|select|choose|pick|click|press|check|uncheck|sort|zip|compress|extract|unzip|download|export|insert|attach|close|remove|delete|play|show|scroll|take|crop|resize|rotate|enter|complete|update|collect|gather|combine|merge|send|email|reply|tell me|read|note|list|summari[sz]e|translate|print|work out|calculate|tick|untick)";
    static readonly Regex starts=new("^"+Polite+Verb+@"\b",Loose);
    static readonly Regex cut=new(@"(?:\s*[,;]\s*(?:and\s+)?(?:then\s+|after that,?\s+|afterwards,?\s+|finally,?\s+)?|\s*[.!]\s+(?:and\s+)?(?:then,?\s+|after that,?\s+|next,?\s+|finally,?\s+)?|\s+and\s+(?:then\s+|also\s+)?|\s+then\s+)(?=(?:please\s+)?"+Verb+@"\b)",Loose);
    // "…, but don't send it": what must stay undone. The rest is still a request.
    static readonly Regex limit=new(@"^(?<do>.+?)(?:\s*[,;.]\s*(?:(?:but|and|just|only)\s+)?|\s+(?:but|and)\s+(?:just\s+)?)(?:please\s+)?(?:don't|do not|dont|never)\s+(?:actually\s+|yet\s+)?(?<not>(?:send|submit|post|publish|share|check ?out|buy|order|pay|book|save|delete|remove|close|move|change|touch|overwrite|replace|rename|print|email|reply|press|click|open|start|install|sign|log|confirm)\b[^.!?;]*)[.!\s]*$",Loose);

    // What is looked for is how something is done, by anybody. What stands behind it is mostly a part of that question and no order.
    static readonly Regex topic=new("^"+Polite+@"(?:look (?:it )?up|google|bing|find out|(?:search|look)\b(?: (?:up|on|in|online|the|web|internet|net|google|youtube|bing|wikipedia))*(?: for| about)?)(?: (?:(?:the|a|an|some|good) )?(?:\w+ ){1,3}(?:on|about|of|for|showing|explaining))?\s+(?:exactly )?(?:(?<how>how (?:to|do|does|did|can|could|should|would|not)\b|(?:what|when|where|who|which|whether|if|why) to\b|why\b|whether\b|(?:how|what|when|where|which|who|whose)\b.*\b(?:i|you|we|they|he|she|people|someone|somebody|one|happens)\b))",Loose);
    // Then what is found is written down or opened, or a program is named. "Copy a table and paste it into Word" is still the question.
    static readonly Regex step=new(@"^(?:please )?(?:(?:open|launch|start)(?: up)? (?:the |my )?(?:note ?pad|paint|word|excel|powerpoint|outlook|onenote|chrome|edge|firefox|browser|maps|google maps|calculator|calendar|settings|file explorer|spotify|youtube|gmail|mail)\b|"+
        @"(?:write|type|put|note|add|enter|insert|list|save|email|send|read)\b.*? (?:here$|(?:in|into|on|to) (?:(?:my|the|a|an|this|that) )?(?:(?:new|empty|blank|open) )?(?:note ?pad|notes?|word|excel|document|calendar|(?:shopping |to-?do )?list|spreadsheet|e-?mail|(?-i:\p{Lu}\p{Ll}+))\b)|"+
        @".*\b(?:first|second|third|fourth|fifth|last|top|best|next) (?:\w+ )?(?:results?|videos?|links?|ones?|pages?|pictures?|images?|sites?|articles?|hits?)\b)",Loose);

    static string Plain(string text)=>Regex.Replace(text.Trim().Replace('’','\''),@"\s+"," ");

    /// <summary>The request without its last "but don't …", or the text itself.</summary>
    internal static string WithoutLimit(string text){
        string q=Plain(text);
        return q.Length<=600 && limit.Match(q) is {Success:true} m && starts.IsMatch(m.Groups["do"].Value) && !(topic.Match(q) is {Success:true} asked && asked.Groups["how"].Success && q[m.Groups["do"].Length] is not (',' or ';' or '.'))?m.Groups["do"].Value.Trim():text;
    }
    internal static bool Limited(string text)=>!ReferenceEquals(WithoutLimit(text),text);

    // The time of the whole request stands at one of its ends. In "write that I come tomorrow" it belongs to the words.
    const string Moment=@"(?:later(?: on| today)?|(?:tomorrow|tonight|this (?:evening|afternoon)|(?:next|on) (?:week|month|monday|tuesday|wednesday|thursday|friday|saturday|sunday))(?: (?:morning|afternoon|evening|night))?|every (?:day|week|month|morning|evening|night|hour|monday|tuesday|wednesday|thursday|friday|saturday|sunday)|(?:when|once|as soon as) (?:i'?m|i am|i|the \w+(?: \w+)?) (?:say(?: so)?|tell you|(?:is )?(?:done|finished|back|ready|gone|home)|(?:get|come|go|leave|am) ?\w*(?: \w+)?|finish(?:es)?|is over|ends)|after (?:lunch|dinner|breakfast|work|school|the (?:call|meeting|game|movie|stream))|before i (?:go|leave)(?: \w+)?)";
    static readonly Regex ends=new(@"[,\s]"+Moment+@"(?: please)?$",Loose),begins=new("^"+Polite+Moment+@"[,\s]",Loose),
        words=new(@"\b(?:says?|saying|write|type|list|notes?|called|named|remind|reminder|need|for|from|due|with|about|title)\b",Loose);
    /// <summary>"Put my photos in one folder tomorrow". Doing it now would be too soon.</summary>
    internal static bool ForLater(string text){
        string q=Regex.Replace(Plain(text).TrimEnd('.','!','?',' '),"\"[^\"]*\"|“[^”]*”","x");
        if(begins.IsMatch(q))return true;
        if(ends.Match(q) is not {Success:true} m)return false;
        string last=q[..m.Index];last=last[(cut.Matches(last).Select(c=>c.Index+c.Length).LastOrDefault())..];
        return !words.IsMatch(last);
    }

    /// <summary>The things asked for, in order. Text in quotation marks stays whole.</summary>
    internal static string[] Parts(string text){
        string q=Plain(WithoutLimit(text)).TrimEnd('.','!','?',' ');
        if(q.Length is 0 or >600 || !starts.IsMatch(q))return [];
        // Commas and "and" between quotation marks belong to the person's own words.
        string masked=Regex.Replace(q,"\"[^\"]*\"|“[^”]*”",m=>new string('x',m.Length));
        var parts=new List<string>();int from=0;
        foreach(Match m in cut.Matches(masked)){
            if(m.Index<=from)continue;
            // "Search for how to write a letter and send it" is one search up to the end of the sentence, unless the next part is clearly a new step.
            if(!Regex.IsMatch(m.Value,@"[.!;]|\b(?:then|after that|afterwards|next|finally)\b",Loose) && topic.Match(q[from..m.Index]) is {Success:true} asked && asked.Groups["how"].Success){
                string next=q[(m.Index+m.Length)..];if(cut.Match(next) is {Success:true} more)next=next[..more.Index];
                if(!step.IsMatch(next))continue;
            }
            parts.Add(q[from..m.Index]);from=m.Index+m.Length;
        }
        parts.Add(q[from..]);
        return [..parts.Select(p=>p.Trim()).Where(p=>p.Length>0)];
    }

    const string Places="desktop|documents|pictures|downloads";
    static readonly Regex save=new("^"+Polite+@"save(?: (?:it|this|that|them|(?:the|my|this) (?:file|picture|drawing|image|document|doc|note|list|letter|text|sheet)))?(?<rest>(?: .+)?)$",Loose);
    static readonly Regex saveAs=new(@" (?:as|named|called|with the name|under the name)(?: of)? (?<name>.+)$",Loose);
    static readonly Regex savePlace=new(@" (?:in|on|to|into|onto)(?: (?:my|the))? (?<place>"+Places+@")(?: folder)?(?= |$)",Loose);
    /// <summary>"With the details from my note": the words come from another window.</summary>
    internal static readonly Regex Note=new(@"\b(?:from|with|using) (?:my|the|this|that) (?:(?:\w+ ){0,2}?)(?<what>notes?|note ?pad|document|word)\b|\bfrom (?<what>notepad|word)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool FromNote(string goal)=>Note.IsMatch(goal);
    internal sealed record Saving(string Name,string Place,bool Last);
    /// <summary>"Save it on my desktop as Packing list". Null when the request doesn't ask to save, or names a place that isn't known here.</summary>
    internal static Saving? Save(string text){
        var parts=Parts(text);
        for(int i=0;i<parts.Length;i++){
            if(save.Match(parts[i]) is not {Success:true} m)continue;
            string rest=m.Groups["rest"].Value.TrimEnd(),place="",name="";
            // The last place counts: "as Notes on Pictures in Documents".
            if(Regex.Matches(rest,savePlace.ToString(),Loose).LastOrDefault() is {} at && (at.Index==0 || at.Index+at.Length==rest.Length)){place=at.Groups["place"].Value.ToLowerInvariant();rest=rest.Remove(at.Index,at.Length);}
            if(saveAs.Match(rest) is {Success:true} called){name=called.Groups["name"].Value.Trim().Trim('"','“','”','\'').Trim();rest=rest[..called.Index];}
            // "…as Trip in the Holiday folder": a folder that isn't known here is not a part of the name.
            if(rest.Trim().Length>0 || Regex.IsMatch(name,@" (?:in|on|to|into) (?:the |my |a |this )?.+ folder$",Loose))return null;
            return new(name,place,i==parts.Length-1);
        }
        return null;
    }
    /// <summary>More than one thing to do, or a limit such as "but don't send it".</summary>
    internal static bool Several(string text)=>Parts(text).Length>1 || Limited(text);

    /// <summary>"Open Paint, draw a red house with a yellow sun and save it as My House". Null when anything else is asked for too.</summary>
    internal static PaintSketch[]? Painting(string text,bool inPaint){
        var parts=Parts(text);
        if(parts.Length<2 || Limited(text) || !Regex.IsMatch(text,@"\bpaint\b",Loose) && !inPaint)return null;
        var all=new List<PaintSketch>();bool saves=false;
        for(int i=0;i<parts.Length;i++){
            string part=Regex.Replace(parts[i],"^"+Polite,"",Loose);
            if(i==0 && Regex.IsMatch(part,@"^(?:open|launch|start|go to)(?: up)?(?: (?:microsoft|ms))? paint$",Loose))continue;
            if(i==parts.Length-1 && all.Count>0 && Save(text) is {Last:true}){saves=true;continue;}
            // Each thing can have a color of its own.
            string app=Regex.Match(part,@"(?: in| using| with)(?: (?:microsoft|ms))? paint$",Loose).Value;
            if(app!="")part=part[..^app.Length];
            var verb=Regex.Match(part,@"^(?:draw|sketch|doodle|paint|make|create|add|put)(?: me)? ",Loose);
            if(!verb.Success)return null;
            foreach(string thing in Regex.Split(part[verb.Length..],@",? (?:and|with|plus) (?=(?:an?|the|some|one) )|, (?=(?:an?|the|some) )",Loose)){
                if(PaintSketch.Read("draw "+thing,true) is not {Here:false} sketch || sketch.Ink=="several")return null;
                all.Add(sketch);
            }
        }
        return all.Count is >0 and <=6 && (saves || all.Count>1)?[..all]:null;
    }

    /// <summary>"Change the title to Summer plan, add a last line that says Saturday, and save it". Null when anything else is asked for too.</summary>
    internal static string[]? Editing(string text){
        var parts=Parts(text);
        if(parts.Length<2 || Limited(text))return null;
        if(Save(text) is {Last:true})parts=parts[..^1];
        return parts.All(p=>EditRequest.Read(Regex.Replace(p,"^"+Polite,"",Loose)) is {Act:not EditAct.Select,Selection:false})?parts:null;
    }

    /// <summary>"Open Settings, go to System, then Clipboard and …": the page at the end of the path.</summary>
    internal static string? SettingsPath(string text){
        var parts=Parts(text);
        if(parts.Length<2 || !Regex.IsMatch(parts[0],"^"+Polite+@"(?:open|go to|launch|start)(?: up)?(?: the| my)?(?: windows)? settings$",Loose))return null;
        var path=Regex.Match(parts[1],@"^(?:go|head|switch) (?:in)?to (?<path>.+)$|^(?:open|click|select|choose) (?<path>.+)$",Loose);
        return path.Success?Regex.Split(path.Groups["path"].Value,@"\s*(?:,|>|\bthen\b|\band\b)\s*",Loose).LastOrDefault(p=>p.Trim().Length>0)?.Trim():null;
    }
    /// <summary>"Look up how high Mount Everest is on Wikipedia and write it in Notepad": what to search for first. Null when the first part means something in front.</summary>
    internal static string? LooksUp(string text){
        if(Parts(text) is not {Length:>1} parts)return null;
        var look=Regex.Match(parts[0],"^"+Polite+@"(?:look up|google|search (?:google |the web |the internet |online |wikipedia )?for)\s+(?<what>.+?)(?<where> (?:on|in|with|using) (?:google|wikipedia|the (?:web|internet)|bing)| online)?$",Loose);
        if(!look.Success || Regex.IsMatch(look.Groups["what"].Value,@"\b(?:this|here|my|our|these|that)\b| (?:on|in|from) [\w.]+$",Loose))return null;
        string what=look.Groups["what"].Value.Trim().Trim('"','“','”');
        return what.Length is <2 or >150?null:what+(parts[0].Contains("wikipedia",StringComparison.OrdinalIgnoreCase) && !what.Contains("wikipedia",StringComparison.OrdinalIgnoreCase)?" Wikipedia":"");
    }
    /// <summary>"… and write it in Notepad": the app, when writing there is all that is left after the search.</summary>
    internal static string? WritesIn(string text)=>Parts(text) is {Length:>=2 and <=3} parts && (parts.Length==2 || Save(text) is {Last:true}) &&
        Regex.Match(parts[1],@"^(?:please )?(?:write|type|put|note|add|enter|insert) (?:it|that|this|them|the .+?)(?: down)? (?:in|into|to) (?:a |a new |my |the )?(?<app>notepad)(?: file| window| document)?$",Loose) is {Success:true} m?OwnApp("open "+m.Groups["app"].Value):null;
    /// <summary>"Work out 24 times 37": the answer, so that nobody has to trust a small model with a sum. Null when it isn't plain numbers.</summary>
    internal static string? Sum(string part){
        var m=Regex.Match(Plain(part).TrimEnd('.','!','?'),"^"+Polite+@"(?:work out|calculate|compute|figure out)(?: (?:what|how much))?(?: is)? (?<sum>\d.*?)(?: is)?$",Loose);
        if(!m.Success)return null;
        string asked=m.Groups["sum"].Value;
        var bits=Regex.Split(asked,@"\s*(\btimes\b|\bmultiplied by\b|\bdivided by\b|\bplus\b|\bminus\b|\bpercent of\b|% of\b|\bx\b|[-+*/×÷−])\s*",Loose);
        if(bits.Length is <3 or >21 || bits.Length%2==0)return null;
        decimal Number(string s)=>Regex.IsMatch(s,@"^(?:\d{1,15}|\d{1,3}(?:,\d{3}){1,4})(?:\.\d{1,8})?$")?decimal.Parse(s.Replace(",",""),System.Globalization.CultureInfo.InvariantCulture):throw new FormatException();
        try{
            // Times and divided by go before plus and minus.
            decimal total=0,term=Number(bits[0]);int sign=1;
            for(int i=1;i<bits.Length;i+=2){
                decimal next=Number(bits[i+1]);
                switch(bits[i].ToLowerInvariant()){
                    case "times" or "multiplied by" or "x" or "*" or "×":term*=next;break;
                    case "divided by" or "/" or "÷":term/=next;break;
                    case "percent of" or "% of":if(bits.Length!=3)return null;term=term*next/100;break;
                    case var way:total+=sign*term;sign=way is "plus" or "+"?1:-1;term=next;break;
                }
            }
            return asked+" = "+Math.Round(total+sign*term,8).ToString("0.########",System.Globalization.CultureInfo.InvariantCulture);
        }catch(Exception e)when(e is FormatException or OverflowException or DivideByZeroException){return null;}
    }
    /// <summary>"Write a reply that says I can come on Friday, but don't send it": the words for the box. Only with the limit, or it could mean a talk about it.</summary>
    internal static string? Reply(string text)=>Limited(text) && Parts(text).Length==1 && Regex.Match(Plain(WithoutLimit(text)),"^"+Polite+
        @"(?:write|type|draft|leave|put|enter)(?: (?:him|her|them))? (?:a |an |the |my |this )?(?:(?:short|quick|polite) )?(?:reply|answer|response|message|comment)(?: (?:here|to this|to (?:him|her|them)|in (?:the|this)(?: \w+)? box))?(?:,? (?:that says|that reads|saying|with the text)|:) (?<text>.{2,600})$",Loose) is {Success:true} m &&
        m.Groups["text"].Value.Trim().Trim('"','“','”').Trim() is {Length:>1} said && !Regex.IsMatch(said,@"[\p{Cc}\p{Cf}]")?said:null;
    /// <summary>A box for a reply by its name, such as "Type a message to Anna". Not the ones around it, such as To, Name or Subject.</summary>
    internal static bool AnswerName(string label)=>Regex.IsMatch(label,@"\b(?:reply|replies|answer|response|respond|message|comment|write|body|chat)\b",Loose) &&
        !Regex.IsMatch(label,@"\b(?:search|find|address|url|cc|bcc|subject|recipients?)\b|^\W*(?:to|name|e-?mail)\W*$",Loose);
    static readonly Regex price=new(@"^(?<name>.*?)[\s:–-]*(?<price>(?:[$€£¥]|USD|EUR|GBP)\s?(?<n>\d{1,3}(?:[ ,.]\d{3})*(?:[.,]\d{2})?|\d+(?:[.,]\d{2})?)|(?<n>\d{1,3}(?:[ ,.]\d{3})*[.,]\d{2}|\d+(?:[.,]\d{2})?)\s?(?:[€£$]|USD|EUR|GBP|kr))$",Loose);
    /// <summary>
    /// "The cheapest one": worked out from the lines of the page, because a small model compares badly. Null when a price has no name of its own,
    /// for example an old price beside a new one, or when two are the same.
    /// </summary>
    internal static string? Cheapest(string goal,string lines){
        var asks=Regex.Match(goal,@"\b(?:(?<low>cheapest|lowest[- ]priced?|least expensive)|most expensive|priciest|highest[- ]priced?)\b",Loose);
        if(!asks.Success)return null;
        var found=new List<(string Name,string Price,decimal Value)>();string before="";string sign="";
        foreach(string line in lines.Split('\n').Select(l=>Regex.Replace(l.Trim(),"^Text: ",""))){
            if(price.Match(line) is not {Success:true} m){before=line;continue;}
            string name=m.Groups["name"].Value.Trim(),of=Regex.Match(m.Groups["price"].Value,@"[^\d\s.,]+").Value;
            if(name=="")name=before;
            before="";
            if(name=="" || name.Length>80 || found.Any(f=>f.Name==name) || sign!="" && sign!=of)return null;
            sign=of;
            string n=m.Groups["n"].Value.Replace(" ","");
            // The last mark is the decimal one when two digits follow it.
            n=Regex.IsMatch(n,@"[.,]\d{2}$")?Regex.Replace(n[..^3],"[.,]","")+"."+n[^2..]:Regex.Replace(n,"[.,]","");
            found.Add((name,m.Groups["price"].Value,decimal.Parse(n,System.Globalization.CultureInfo.InvariantCulture)));
        }
        if(found.Count<2)return null;
        bool low=asks.Groups["low"].Success;
        decimal best=low?found.Min(f=>f.Value):found.Max(f=>f.Value);
        return found.Count(f=>f.Value==best)==1 && found.First(f=>f.Value==best) is var one?$"{(low?"the cheapest":"the most expensive")} of {found.Count} is {one.Name}, {one.Price}":null;
    }
    /// <summary>Whether a page is about what was searched for: at least half of the longer words are on it. A login or a notice isn't.</summary>
    internal static bool Answers(string page,string words){
        var asked=Regex.Matches(words,@"\p{L}{4,}").Select(m=>m.Value).Where(w=>!w.Equals("wikipedia",StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return asked.Length>0 && asked.Count(w=>page.Contains(w,StringComparison.OrdinalIgnoreCase))*2>=asked.Length;
    }
    /// <summary>"Open Settings, go to System, then Clipboard and turn on clipboard history": the switch, when it is all that is left on that page.</summary>
    internal static (string Name,bool On)? Turns(string text)=>SettingsPath(text)!=null && !Limited(text) && Parts(text) is {Length:3} parts &&
        Regex.Match(parts[2],@"^(?:turn|switch) (?<way>on|off) (?:the |my )?(?<name>.+)$|^(?:turn|switch) (?:the |my )?(?<name>.+) (?<way>on|off)$",Loose) is {Success:true} m && !Regex.IsMatch(m.Groups["name"].Value,"^(?:it|this|that|them)$",Loose)?
        (m.Groups["name"].Value,m.Groups["way"].Value.Equals("on",StringComparison.OrdinalIgnoreCase)):null;
    /// <summary>The frame of a window and of a browser is not part of a job. A small model likes to press the first button it sees.</summary>
    internal static string WithoutFrame(string tree,string goal,bool browser)=>Regex.Replace(tree,@"(?m)^\d+ (?:Button|MenuItem|SplitButton|TabItem) (?<name>Minimize|Maximize|Restore|(?<=MenuItem )System(?= \[row 1/)|(?<=Button )Close(?= \[row 1/)"+
        (browser?@"|New Tab|File|View site information|Extensions|Bookmark this tab|You|Chrome|Google Chrome|Search tabs|Tab search|Side panel|Customize and control Google Chrome|Settings and more|Not secure":"")+@")\b(?=\s*(?:\[|\r?$)).*\r?\n?",
        // "Go to System" means the page in Settings, never the menu of the window itself.
        m=>m.Groups["name"].Value!="System" && Regex.IsMatch(goal,@"\b"+Regex.Escape(m.Groups["name"].Value)+@"\b",Loose)?m.Value:"");

    /// <summary>"Find Maria's number on this page, then open Notepad …": the first part is only reading what is in front. Gives the part that opens something.</summary>
    internal static string? OpensAfterReading(string text)=>Parts(text) is {Length:>2} parts &&
        Regex.IsMatch(parts[0],"^"+Polite+@"(?:find|look (?:at|for|up)|read|check|get|note|see)\b.*(?:\b(?:on|in|from) (?:this|the|that) (?:page|window|site|website|web ?page|document|screen|file|list|table)|\bhere)$",Loose) &&
        Regex.IsMatch(parts[1],@"^(?:open(?: up)?|launch|start)\s",Loose)?parts[1]:null;

    /// <summary>"Hat, towel, water" for a list becomes three lines. A sentence, or anything that has lines already, stays as it is.</summary>
    internal static string ListLines(string goal,string text)=>
        text.Contains('\n') || !Regex.IsMatch(goal,@"\blists?\b",Loose) || Regex.IsMatch(text,@"[.!?](?:\s|$)") || Regex.IsMatch(goal,@"\b(?:comma|one line|single line)\b",Loose) || goal.Contains(text,StringComparison.OrdinalIgnoreCase) ||
        text.Split(',') is not {Length:>2} items || items.Any(i=>i.Trim().Length is 0 or >60)?text:
        string.Join("\n",items.Select(i=>Regex.Replace(i.Trim(),"^and ","",Loose)));

    /// <summary>Buttons that change something for other people, on a website or on the PC, and have no word of their own in the general rules.</summary>
    internal static bool Acts(string label)=>Regex.IsMatch(label.Trim(),@"^(?:like|love|dislike|react|rate|tweet|retweet|repost|report|flag|print|enter|go|go live|update|upgrade|connect|poke|wave|invite|add friend|add (?:.+ )?to (?:the |my |your )?(?:cart|basket|bag|wish ?list|favou?rites))\b",Loose);

    /// <summary>A step that sends, buys, deletes or changes something for good, by the name of what was pressed. It is never tried a second way.</summary>
    internal static bool Lasts(string act,string desc){
        if(act=="key")return Regex.IsMatch(desc,@"\b(?:enter|delete|backspace|return)\b",Loose);
        if(act!="click")return false;
        string label=Regex.Match(desc,"“(.*?)”").Groups[1].Value;
        return label=="" || Desktop.LastingEffect(label) || Desktop.UnclearCommand(Regex.Match(desc,@"^Click (\w+)").Groups[1].Value,label) || Acts(label);
    }

    static string Key(string text)=>" "+Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim()+" ";
    static bool Named(string goal,string kind,string label){
        string key=Key(label).Trim(),all=Key(WithoutLimit(goal));
        // "Open" or "Add" is mostly a verb of the sentence, so one word counts only for a choice or right after "press".
        // "Green, not black" and "anything but black" speak of black and don't ask for it.
        return key.Length>2 && Regex.IsMatch(all,@"(?<! (?:not|but|no|except|than|instead of)(?: the| a)?) "+Regex.Escape(key)+" ",Loose) && (kind is "CheckBox" or "RadioButton" || key.Contains(' ') || Regex.IsMatch(all,@" (?:press|click|tap|hit|push|tick|choose|select|pick)(?: on)?(?: the)? "+Regex.Escape(key)+" ",Loose));
    }
    /// <summary>What the request names, this window offers and nobody pressed yet. A small model often starts over instead of going on with it.</summary>
    internal static string[] StillNamed(string goal,IEnumerable<(string Kind,string Label)> shown,IEnumerable<string> pressed){
        if(Regex.IsMatch(Plain(WithoutLimit(goal)),@"\b(?:don't|do not|doesn't|not|never|without|except|instead of|unless|if|but|no|or|rather than|other than|anything else)\b",Loose))return [];
        var done=pressed.Select(p=>Key(p)).ToHashSet();
        return shown.Where(s=>s.Kind is "Button" or "CheckBox" or "RadioButton" && Named(goal,s.Kind,s.Label) && !done.Contains(Key(s.Label))).Select(s=>s.Label.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToArray();
    }
    /// <summary>"Black" when the person said green: another choice of the same group was named, and this one was not. Also when the named one is chosen already, because this would replace it. Null when it is fine.</summary>
    internal static string? OtherOption(string goal,string kind,string label,IEnumerable<(string Kind,string Label,string Group)> shown){
        if(kind!="RadioButton" || Named(goal,kind,label))return null;
        var all=shown.Where(s=>s.Kind=="RadioButton").ToArray();
        var groups=all.Where(s=>Key(s.Label)==Key(label)).Select(s=>s.Group).ToHashSet();
        // A size after the color is no other color.
        return all.Where(s=>groups.Contains(s.Group) && Named(goal,s.Kind,s.Label)).Select(s=>s.Label.Trim()).FirstOrDefault();
    }
    internal sealed record Choice(string Id,string Kind,string Label,bool On);
    static readonly Regex pick=new("^"+Polite+@"(?<verb>choose|select|pick|tick|check|press|click|tap|hit|push)(?: on)? (?<what>.+)$",Loose);
    /// <summary>
    /// "Choose size large and color blue, tick gift wrap": the next thing by its own name, in the order of the request, without asking the model, which needs a minute for each.
    /// Null when the next part is anything else, or fits none or several. An empty Id means that every part is done, and Label says it.
    /// </summary>
    internal static Choice? NextNamed(string goal,IReadOnlyCollection<Choice> shown,IEnumerable<string> pressed){
        var parts=Parts(goal);
        if(parts.Length==0)return null;
        static string Bare(string s)=>Key(Regex.Replace(s,@" (?:on|in|from|of) (?:this|the|that) (?:page|window|site|website|form|screen|list|menu)$| here$","",Loose)).Trim();
        static IEnumerable<string> Ways(string s){
            string a=Regex.Replace(s,"^(?:the|a|an) ",""),b=Regex.Replace(a,"^(?:size|colou?r|option|button|box) ",""),c=Regex.Replace(b," (?:button|box|checkbox|check box|option|size|colou?r)$","");
            return new[]{s,a,b,c}.Where(w=>w.Length>0).Distinct();
        }
        var done=pressed.Select(p=>Key(p).Trim()).ToHashSet();var taken=new HashSet<string>();var said=new List<string>();var before=new List<string>();
        foreach(string part in parts){
            if(pick.Match(part) is not {Success:true} m)return null;
            // "Press Ctrl and S" is keys. No control has that name, so it falls out below.
            string whole=Bare(m.Groups["what"].Value);bool looks=m.Groups["verb"].Value.Equals("check",StringComparison.OrdinalIgnoreCase),turns=m.Groups["verb"].Value.ToLowerInvariant() is not ("press" or "click" or "tap" or "hit" or "push");
            (Choice? One,string Name,bool Done) Find(string words){
                foreach(string way in Ways(words)){
                    // A link or an entry of the same name counts, too. Then only the model can tell which one is meant.
                    var fits=shown.Where(s=>s.Kind is not ("Text" or "Image" or "Group" or "Pane") && Key(s.Label).Trim()==way).ToArray();
                    if(fits.Length>1 || fits.Length==1 && fits[0].Kind is not ("Button" or "CheckBox" or "RadioButton"))return (null,"",false);
                    // "Check the price" is looking. Only a box is checked.
                    if(looks && fits.Length==1 && fits[0].Kind!="CheckBox")return (null,"",false);
                    if(done.Contains(way))return (fits.FirstOrDefault(),fits.Length==1?fits[0].Label.Trim():way,true);
                    if(fits.Length==1)return (fits[0],fits[0].Label.Trim(),false);
                }
                return (null,"",false);
            }
            var names=Find(whole) is {Name:not ""}?[whole]:Regex.Split(whole," and ").Select(n=>n.Trim()).ToArray();
            foreach(string name in names){
                var (one,label,over)=Find(name);
                if(label=="" || !taken.Add(Key(label)))return null; // The same name twice is a count, not a name.
                if(over){said.Add("“"+label+"”");continue;}
                // Pressing a ticked box would take the tick away.
                if(one!.On && one.Kind!="Button"){if(!turns)return null;before.Add("“"+label+"”");continue;}
                return one;
            }
        }
        return new("","",(said.Count>0?$"I pressed {string.Join(", ",said)}.":"")+(before.Count>0?$" {string.Join(", ",before)} {(before.Count==1?"was":"were")} chosen already.":"")+(Limited(goal)?" I left out what you said not to do.":"") is var text?text.Trim():"",false);
    }
    static readonly Regex writes=new("^"+Polite+@"(?:write|type|note|jot|put|enter|add)\b(?! (?:it |that |this |them )?(?:in|into|to) (?:the |a )?(?:cart|basket|folder|bin))",Loose);
    /// <summary>"Find …, open Notepad and write … there": nothing comes after the writing, except saving. What was written has the number or the lines that were asked for.</summary>
    internal static bool EndsWithWriting(string goal,string written){
        if(Limited(goal))return false;
        var parts=Parts(goal).Select(p=>Regex.Replace(p,@"\s+and save\b.*$","",Loose)).Where(p=>!Regex.IsMatch(p,"^"+Polite+@"(?:save|name|call)\b",Loose)).ToArray();
        if(parts.Length==0 || !writes.IsMatch(parts[^1]) || parts[..^1].Any(p=>!Regex.IsMatch(p,"^"+Polite+@"(?:open|start|launch|find|look|read|check|get|see|work out|calculate|figure out|go to)\b",Loose)))return false;
        string all=Plain(goal);
        // "… in bold", "… and maximize it": the words alone are not all of it. And "the price is not shown" is no price.
        if(Regex.IsMatch(all,@"\b(?:bold|italics?|underlin\w*|highlight\w*|colou?r\w*|font|cent(?:er|re)\w*|middle|headings?|bigger|smaller|larger|(?:maxi|mini)mi[sz]e|full ?screen|print|read (?:it|that|this)|while|translate)\b",Loose))return false;
        if(Regex.IsMatch(written,@"\b(?:not (?:shown|found|given|available|visible|known|listed|specified)|unknown|unavailable|n/a|(?:can|could)(?:['’]t|not| not) (?:find|see|read|tell))\b",Loose))return false;
        if(Regex.IsMatch(all,@"\b(?:numbers?|prices?|how (?:much|many|high|old|long|far)|date|total|sum|answer|times|plus|minus)\b",Loose) && !written.Any(char.IsDigit))return false;
        // "Five things": as many lines, or as many parts in one line.
        if(Regex.Match(all,@"\b(?<n>[2-9]|two|three|four|five|six|seven|eight|nine|ten) (?:things|items|lines|names|ideas|points|reasons)\b",Loose) is {Success:true} m){
            int n=int.TryParse(m.Groups["n"].Value,out int d)?d:Array.IndexOf("two three four five six seven eight nine ten".Split(' '),m.Groups["n"].Value.ToLowerInvariant())+2;
            return written.Split('\n').Count(l=>l.Trim()!="")==n;
        }
        return written.Trim().Length>0;
    }
    /// <summary>Whether these words are in the text now, however the program breaks its lines.</summary>
    internal static bool Stands(string? page,string written)=>page!=null && Regex.Replace(page,@"\s+"," ").Contains(Regex.Replace(written,@"\s+"," ").Trim(),StringComparison.Ordinal);
    internal static string Missing(string[] names)=>names.Length==0?"":" The request names these, and they were not pressed yet: "+string.Join(", ",names.Select(n=>"“"+n+"”"))+".";

    /// <summary>"The details from my note" and a form: the person named both ends.</summary>
    internal static bool FillsForm(string goal)=>Regex.IsMatch(goal,@"\b(?:form|fields|boxes)\b|\bfill (?:in|out)\b",Loose);
    /// <summary>Whether the request names this app, such as Word for winword.</summary>
    internal static bool NamesApp(string goal,string app)=>Regex.IsMatch(goal,@"\b(?:"+app.ToLowerInvariant() switch{
        "winword"=>"word","powerpnt"=>"power ?point","mspaint"=>"paint","msedge"=>"edge|browser","chrome" or "firefox" or "brave" or "opera" or "vivaldi"=>Regex.Escape(app)+"|browser",
        "explorer"=>"explorer|folders?|downloads|files",
        "code"=>"vs ?code|visual studio code",
        var other when other.Length>2=>Regex.Escape(other),
        _=>"(?!)"}+@")\b",Loose);

    static bool Asks(string text)=>!WindowsControl.OnlyAsks(text) && !SpokenRepair.IsConversation(text) && !Intent.IsDiscussion(text);

    /// <summary>One answer for the whole sentence is not enough.</summary>
    /// <param name="kind">What the sorting model made of it, or nothing when it wasn't asked.</param>
    internal static bool Is(string text,string kind=""){
        var parts=Parts(text);
        if(parts.Length==0 || !Asks(text))return false;
        // "Work out 24 times 37 and write the answer in Notepad" leaves nothing to sort.
        if(parts.Length>1 && Sum(parts[0])!=null && WritesIn(text)!=null)return true;
        // "Write a reply that says …, but don't send it" is for the box in front, not for a talk.
        if(Reply(text)!=null)return true;
        if(parts.Length==1)return Limited(text) && kind is "app" or "site" or "view" or "link" or "system" or "navigation";
        // "Go to YouTube and play jazz" and "open Google and look up the weather" are one search.
        if(parts.Length==2 && Regex.IsMatch(parts[1],@"^(?:please )?(?:search|look up|look for|find|play|show)\b",Loose) && kind is "youtube" or "search" or "site" or "")return false;
        // Two parts can still be one thing, so ask the model first. Three can't.
        return kind==""?parts.Length>2:kind is "app" or "site" or "search" or "view" or "link" or "system" or "navigation" or "art";
    }

    /// <summary>Windows' own apps are not always in the list of installed ones, and they open all the same.</summary>
    internal static string? OwnApp(string part)=>Regex.Match(part,"^"+Polite+@"(?:open(?: up)?|launch|start) (?:the |my |a |a new )?(?<app>notepad|paint|calculator|file explorer|settings)(?: app| window)?$",Loose) is {Success:true} m?Intent.CanonicalApp(m.Groups["app"].Value):null;

    /// <summary>The first part, when all it does is open something. It needs no model.</summary>
    internal static string? Opens(string text)=>Parts(text) is {Length:>1} parts && Regex.IsMatch(parts[0],"^"+Polite+@"(?:open(?: up)?|launch|start)\s",Loose)?parts[0]:null;
}
