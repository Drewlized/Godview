using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum EditAct{Select,Style,Replace,Delete,Move,Spell,Add}
/// <summary>A part of a text. Nth counts from 1, or from the end when it is negative. 0 is the one at the cursor.</summary>
internal sealed record EditPart(string Unit,int Nth=0,string Words="",EditPart? In=null);

/// <summary>
/// "Select the second paragraph", "make the title bold", "replace Monday with Tuesday". Pure code that only reads the person's words.
/// Null means they are not about editing text.
/// </summary>
internal sealed record EditRequest(EditAct Act,EditPart Part,string From="",string To="",bool Every=false,string Style="",bool Off=false,bool Top=false,
    EditPart? Within=null,bool Exact=false,bool Sure=true)
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly string[] Counted=["first","second","third","fourth","fifth","sixth","seventh","eighth","ninth","tenth","eleventh","twelfth"];
    const string Order=@"(?<order>first|1st|opening|second[- ](?:to|from the)[- ]last|next[- ]to[- ]last|second|2nd|third|3rd|fourth|fifth|sixth|seventh|eighth|ninth|tenth|eleventh|twelfth|\d{1,3}(?:th|st|nd|rd)|last|final)";
    const string Unit=@"(?<unit>word|sentence|line|paragraph)";
    /// <summary>The words mean the text the person selected, or something nearby that only the screen can tell.</summary>
    internal bool Selection=>Part.Unit=="this";

    internal static EditRequest? Read(string cmd){
        if(cmd.Length is 0 or >600 || cmd.IndexOfAny(['\n','\r'])>=0)return null;
        string q=Regex.Replace(cmd.Trim().Replace('’','\''),@"\s+"," ");
        bool polite=Regex.IsMatch(q,@"^(?:please |and |now |okay |ok )?(?:can|could|would|will) you\b",Options);
        q=Regex.Replace(q,@"^(?:(?:please|now|then|and|okay|ok|just|actually|go ahead and|(?:can|could|would|will) you(?: please)?|i want you to|i need you to)[, ]+)+","",Options);
        q=Regex.Replace(q,@"(?:[, ]+(?:please|for me|now|thanks|thank you))+[.!?]*$","",Options);
        // The words of "replace … with …" may say anything. In every other request these words mean something else is wanted.
        if(!Regex.IsMatch(q,@"^(?:replace|change|swap|correct) .+? (?:with|to|for|into|by) ",Options) && Regex.IsMatch(q,@"\b(?:don't|do not|never|without|how|why|when|if|unless|should i|what)\b",Options))return null;
        q=q.TrimEnd(' ');
        string bare=q.TrimEnd('.','!','?');

        // Spelling.
        var spell=Regex.Match(bare,@"^(?:fix|correct|check(?: and fix)?|clean up|repair) (?:(?:the|my|any|all(?: the)?|these|those|this) )?(?:spelling(?: mistakes?| errors?)?|typos?|misspell(?:ed words|ings?))(?: (?:here|there|(?:in|of|for) (?<where>.+)))?$",Options);
        if(spell.Success){
            string where=spell.Groups["where"].Value;
            if(Regex.IsMatch(where,@"^(?:here|this|it|that)$",Options) || where=="" && Regex.IsMatch(bare,@" (?:here|there)$",Options))return new(EditAct.Spell,new("this"));
            if(where=="" )return new(EditAct.Spell,new("all"));
            return ReadPart(where) is {} place?new(EditAct.Spell,place):null;
        }

        // Replace. Quotes make both sides exact.
        var change=Regex.Match(q,@"^(?<verb>replace|change|swap|correct)(?<every> (?:every|each|all(?: of)?(?: the)?))? (?:the (?:word|words|phrase|name) )?(?<from>[""“][^""“”]+[""”]|.+?)(?<every> everywhere)? (?<by>with|by|to|for|into) (?:the (?:word|words|phrase|name) )?(?<to>[""“][^""“”]+[""”]|.+?)(?<every>,? (?:everywhere|every time|throughout|in the whole (?:text|document|page)))?(?<here>,? (?:in (?:the |this |my )?(?:text|document|note|message|email|letter)|here))?$",Options);
        // "Everywhere but not in the last paragraph" is more than one place. Half of that would be wrong.
        if(change.Success && !change.Groups["to"].Value.StartsWith('"') && !change.Groups["to"].Value.StartsWith('“') &&
            Regex.IsMatch(change.Groups["to"].Value,@",? (?:but|except|besides|apart from|other than|excluding|leaving out|unless)\b|,? not (?:in|on|the)\b|,? (?:at|on|to) (?:the )?(?:very )?(?:top|bottom|start|beginning|end)[.!?]*$",Options))return null;
        if(change.Success){
            string verb=change.Groups["verb"].Value.ToLowerInvariant(),by=change.Groups["by"].Value.ToLowerInvariant(),raw=change.Groups["to"].Value;
            raw=Regex.Replace(raw,@"(?<=.),? instead[.!?]*$","",Options);
            bool quoted=change.Groups["from"].Value[0] is '"' or '“',exact=raw[0] is '"' or '“' && raw[^1] is '"' or '”';
            string from=Unquote(change.Groups["from"].Value);
            // "… in the last paragraph" is where to look, not a part of the new words.
            EditPart? within=null;
            var place=Regex.Match(raw,@"^(?<to>[""“][^""“”]+[""”]|.+?),? (?:only |just )?(?:in|of|from|on) (?<place>(?:the|this|that|my|line|paragraph|sentence)\b.+?)$",Options);
            if(!(raw[0] is '"' or '“' && exact && raw.IndexOfAny(['"','”'],1)==raw.Length-1) && place.Success && ReadPart(place.Groups["place"].Value.TrimEnd('.','!','?')) is {Unit:not ("words" or "all")} area){
                within=area;raw=place.Groups["to"].Value;exact=raw[0] is '"' or '“';
            }
            string to=Unquote(raw);
            if(!exact){
                to=Regex.Replace(to,polite?@"[?.]+$":@"(?<=\p{L})\.$","");
                // More than one request in a sentence. A half that is typed as text would be worse than none.
                if(Regex.IsMatch(to,@",? (?:and|then|and then) (?:(?:also|please) )?(?:send|save|close|print|delete|remove|erase|make|replace|change|move|put|select|copy|open|undo|read|fix|say|type|press|click|bold|italici[sz]e|underline|highlight|capitali[sz]e)\b|,? and .+ (?:with|by|to) ",Options))return null;
                if(Regex.IsMatch(to,@"^(?:nothing|an? empty (?:space|string|word)|blank)$",Options))to="";
            }
            // "Change the volume to 30" and "swap to the other window" are not about text, unless the words are quoted.
            bool sure=quoted || exact || verb=="replace" && by is "with" or "by" || change.Groups["here"].Success || within!=null;
            if(!sure && !(verb is "change" or "correct" && by=="to"))return null;
            if(from.Length is 0 or >200 || to.Length>400)return null;
            // "Replace word towel with hat". The word itself is meant.
            if(!quoted && Regex.Match(from,@"^(?:the )?(?:words?|phrase|name) (?<words>.+)$",Options) is {Success:true} called)from=Unquote(called.Groups["words"].Value);
            var whole=quoted?null:ReadPart(from);
            if(whole!=null){
                if(whole.Unit=="all" || within!=null && whole.In!=null)return null;
                if(within!=null)whole=whole with{In=within};
                if(!exact){
                    if(verb=="change" || verb=="correct"){
                        var look=Regex.Match(to,@"^(?:be )?(?:in )?(?<style>bold|italics?|underlined?)(?: (?:text|letters))?$",Options);
                        if(look.Success)return new(EditAct.Style,whole,Style:StyleName(look.Groups["style"].Value));
                        if(CaseName(to) is {} letters)return new(EditAct.Replace,whole,Style:letters);
                    }
                    var literal=Regex.Match(to,@"^(?:say|read) (?<words>.+)$",Options);
                    if(literal.Success)to=Unquote(literal.Groups["words"].Value);
                    // "To a shorter version", "to Spanish": how it should become, not the words to type.
                    else if(Describes(to) && !(whole.Unit=="title" && Regex.IsMatch(to,@"^(?:summary|list|table|poem|joke|question|questions|photos?|pictures?|images?|language|voice|style|words)$",Options)) || verb!="replace" && whole.Unit is not ("title" or "word" or "words"))return null;
                    if(to=="")return new(EditAct.Delete,whole);
                }
                return new(EditAct.Replace,whole,"",to,Exact:exact);
            }
            if(!quoted && Regex.IsMatch(from,@"\b(?:volume|brightness|wallpaper|background|theme|settings?|monitor|display|screen|window|tab|speed|colou?r|font|size|style|mode|microphone|speaker|language|password|file|folder|icon)\b",Options))return null;
            // "Change red to blue" is about two words of one kind. "Change it to blue" is about a look.
            if(!exact && !quoted && verb!="replace" && Describes(to) && !Describes(from))return null;
            return new(EditAct.Replace,new("words",0,from),from,to,change.Groups["every"].Success,Within:within,Exact:exact,Sure:sure);
        }

        // "Make the title uppercase".
        var cases=Regex.Match(bare,@"^(?:make|put|turn|write|set) (?<part>.+?) (?:in |into |to |all )?(?<case>(?:upper ?case|lower ?case|all caps|capitals?|capital letters|caps|small letters|title case)(?: letters)?)$|^(?<case>capitali[sz]e|uppercase|lowercase) (?<part>.+)$",Options);
        if(cases.Success && ReadPart(cases.Groups["part"].Value) is {Unit:not "all"} lettered && CaseName(cases.Groups["case"].Value) is {} which)return new(EditAct.Replace,lettered,Style:which);

        // Bold, italic, underline.
        const string looks=@"(?<style>bold|italics?|underlined?)";
        var style=Regex.Match(bare,$@"^(?:make|set|turn|put) (?<part>.+?) (?<off>not |no longer |un-?)?(?:in |into |to )?{looks}$|^(?<style>bold|italici[sz]e|underline) (?<part>.+)$|^(?<off>un-?)(?<style>bold|italici[sz]e|underline) (?<part>.+)$|^(?:remove|take off|turn off) (?:the )?(?<style>bold|italics?|underline|underlining) (?:from|on|in) (?<part>.+)$",Options);
        if(style.Success && ReadPart(style.Groups["part"].Value) is {} styled){
            return new(EditAct.Style,styled,Style:StyleName(style.Groups["style"].Value),
                Off:style.Groups["off"].Success || Regex.IsMatch(bare,@"^(?:remove|take off|turn off)\b",Options));
        }

        // "Add a last line that says Saturday 14 June".
        const string edge=@"(?:at|to) the (?:very )?(?<edge>top|start|beginning|bottom|end)(?: of (?:the |this |my )?(?:text|document|note|page|message|email|letter|list|file))?";
        var add=Regex.Match(bare,@"^(?:add|write|insert|put) (?:an? |one |another |the )?(?<nth>new |last |final |first |extra |closing )?line(?: "+edge+@")?(?: that says| that reads| which says| saying| with(?: the words?| the text)?|:) (?<words>.+)$",Options);
        if(!add.Success)add=Regex.Match(bare,@"^(?:(?:add|write|insert) (?<words>.+?)|put (?<words>[""“].+[""”])) (?:"+edge+@"|as (?:the|a) (?<nth>new |last |final |first |closing )line|on a new line)$",Options);
        if(add.Success){
            string line=add.Groups["words"].Value;
            if(line[0] is not ('"' or '“')){
                if(!add.Groups["edge"].Success && Regex.Match(line,"^(?<words>.+?) "+edge+"$",Options) is {Success:true} tail){add=tail;line=tail.Groups["words"].Value;}
                if(Regex.IsMatch(line,@",? (?:and|then|and then) (?:(?:also|please|then) )?(?:send|save|close|print|delete|remove|erase|make|replace|change|move|put|select|copy|open|undo|fix|press|click)\b|^(?:it|this|that|them|these|those|the .+|my .+|an? .+)$",Options) && !Regex.IsMatch(bare," line\\b.* (?:says|reads|saying|with) |:",Options))return null;
                if(Regex.IsMatch(line,@",? (?:and|then|and then) (?:(?:also|please|then) )?(?:send|save|close|print|delete|remove|erase|replace|copy|undo)\b",Options))return null;
            }
            line=Unquote(line);
            string first=add.Groups["edge"].Value.ToLowerInvariant();
            return line.Length is 0 or >400?null:new(EditAct.Add,new("line"),To:line,Top:first is "top" or "start" or "beginning" || Regex.IsMatch(bare,@"^\w+ (?:the |a )?first line\b",Options));
        }

        var move=Regex.Match(bare,@"^(?:put|move|bring|take) (?<part>.+?) (?:up |down |over )?(?:to|at|on|in) (?:the )?(?:very )?(?<where>top|start|beginning|bottom|end)(?: of (?:the |this |my )?(?:text|document|note|page|message|email|letter|list))?$",Options);
        if(move.Success && ReadPart(move.Groups["part"].Value) is {} moved && moved.Unit!="all")
            return new(EditAct.Move,moved,Top:move.Groups["where"].Value.ToLowerInvariant() is "top" or "start" or "beginning");

        var simple=Regex.Match(bare,@"^(?:(?<select>select|highlight|mark)|(?<delete>delete|remove|erase|get rid of|take out|cut out)) (?<part>.+)$",Options);
        if(simple.Success && ReadPart(simple.Groups["part"].Value) is {} part){
            bool delete=simple.Groups["delete"].Success;
            // "Select all" and "delete this" already have their own ways, which also know files and pictures.
            if(part.Unit is "this" || part.Unit=="all" && !delete)return null;
            return new(delete?EditAct.Delete:EditAct.Select,part);
        }
        return null;
    }
    static string StyleName(string said)=>said.ToLowerInvariant() is var s && s.StartsWith("bold")?"bold":s.StartsWith("ital")?"italic":"underline";
    static string? CaseName(string said)=>
        Regex.IsMatch(said,@"^(?:all )?(?:upper ?case|caps|capitals|capital letters)(?: letters)?$",Options)?"upper":
        Regex.IsMatch(said,@"^(?:all )?(?:lower ?case|small letters)(?: letters)?$",Options)?"lower":
        Regex.IsMatch(said,@"^(?:title case|capitali[sz]e|capital)$",Options)?"title":null;
    // What something should become, in words that nobody wants to see typed.
    static bool Describes(string to)=>Regex.IsMatch(to,@"^(?:be )?(?:(?:an?|the|some|one|its|more|less|much|something|sounding|a bit|a little) )*(?:(?:\w+(?:er|al|ly|ed)|short|long|better|nice|simple|friendly|polite|funny|new|different|good|clear|plain|bullet|numbered|past|present|future|passive|active|first|third) )*(?:version|summary|list|table|tense|voice|person|tone|style|format|form|language|words|picture|photo|image|image of .+|picture of .+|photo of .+|poem|joke|rhyme|sentence|paragraph|question|shorter|longer|better|simpler|nicer|clearer|friendlier|funnier|formal|informal|casual|polite|professional|bullets?|bullet points?|different|else|dark mode|light mode|trail|ink)(?: (?:of|that|which|for|about) .+)?$|"+
        @"^(?:in(?:to)? )?(?:english|spanish|german|french|italian|dutch|portuguese|russian|chinese|japanese|korean|arabic|hindi|turkish|polish|swedish|greek|latin|ukrainian|czech|danish|norwegian|finnish|hebrew|vietnamese|thai|indonesian)$|"+
        @"^(?:(?:dark|light|bright|pale) )?(?:red|blue|green|yellow|orange|purple|pink|white|black|gr[ae]y|brown|cyan|teal|gold|silver)$",Options);
    static string Unquote(string text)=>Regex.Replace(text.Trim(),@"^[""“]|[""”]$","").Trim();

    internal static EditPart? ReadPart(string words){
        string q=words.Trim();
        if(Regex.IsMatch(q,@"^(?:this|that|it|these|those|this (?:part|text|bit|selection)|(?:the|my) (?:selection|selected (?:text|words|part)))$",Options))return new("this");
        if(Regex.IsMatch(q,@"^(?:everything|all(?: of (?:it|this))?|all (?:of )?(?:the |my )?text|the (?:whole|entire) (?:text|document|note|message|page|thing)|(?:the|this|my) (?:text|document|note|message|email|letter))$",Options))return new("all");
        if(Regex.IsMatch(q,@"^(?:the |this |my )?(?:title|heading|headline)$",Options))return new("title");
        // "The last sentence of the second paragraph".
        var inside=Regex.Match(q,@"^(?<part>.+?) (?:of|in|from) (?<outer>.+)$",Options);
        if(inside.Success && ReadPart(inside.Groups["part"].Value) is {Unit:"word" or "sentence" or "line",In:null} small && small.Words=="" && ReadPart(inside.Groups["outer"].Value) is {In:null} outer){
            if(outer.Unit=="all")return small;
            if(outer.Unit is "paragraph" or "sentence" or "line" or "title" && outer.Unit!=small.Unit)return small with{In=outer};
        }
        var at=Regex.Match(q,$@"^(?:this|that|the current) {Unit}$",Options);
        if(at.Success)return new(at.Groups["unit"].Value.ToLowerInvariant());
        var nth=Regex.Match(q,$@"^(?:the |my )?(?:very )?{Order} {Unit}$",Options);
        if(nth.Success)return new(nth.Groups["unit"].Value.ToLowerInvariant(),Number(nth.Groups["order"].Value.ToLowerInvariant()));
        var number=Regex.Match(q,@"^(?:the )?(?<unit>line|paragraph|sentence) (?:number )?(?<n>\d{1,3}|one|two|three|four|five|six|seven|eight|nine|ten)$",Options);
        if(number.Success){
            string n=number.Groups["n"].Value.ToLowerInvariant();
            int value=int.TryParse(n,out int d)?d:Array.IndexOf(["zero","one","two","three","four","five","six","seven","eight","nine","ten"],n);
            return value>0?new(number.Groups["unit"].Value.ToLowerInvariant(),value):null;
        }
        // "The word very", and any words in quotes.
        var said=Regex.Match(q,@"^(?:the )?(?:words?|phrase|name) (?<words>.{1,200})$|^[""“](?<words>[^""“”]{1,200})[""”]$",Options);
        if(said.Success && !Regex.IsMatch(q,@"[""”]$") && Regex.Match(said.Groups["words"].Value,@"^(?<words>.+?),? (?:in|of|from) (?<place>(?:the|this|that)\b.+)$",Options) is {Success:true} there &&
            ReadPart(there.Groups["place"].Value) is {In:null,Unit:not ("words" or "all" or "this" or "word")} area)return new("words",0,Unquote(there.Groups["words"].Value),area);
        if(said.Success && Unquote(said.Groups["words"].Value) is {Length:>0} exact)return new("words",0,exact);
        // "The sentence about the beach".
        var about=Regex.Match(q,@"^the (?<unit>sentence|paragraph|line) (?:about|with|that (?:says|has|mentions|starts with|begins with)|starting with|containing) (?<words>.{2,120})$",Options);
        return about.Success?new(about.Groups["unit"].Value.ToLowerInvariant(),0,Unquote(about.Groups["words"].Value)):null;
    }
    static int Number(string order)=>order switch{
        "last" or "final"=>-1,"opening" or "1st"=>1,"2nd"=>2,"3rd"=>3,
        _ when order.EndsWith("last")=>-2,
        _=>Array.IndexOf(Counted,order) is >=0 and var i?i+1:int.Parse(Regex.Match(order,@"\d+").Value)};
}

/// <summary>One change: these characters become that text. Places count in the text as it was before all changes.</summary>
internal sealed record TextChange(int Start,int Length,string New);
/// <summary>What will happen. Refuse is a reply that changes nothing. Question waits for a yes. Point: a click in the text can still answer it.</summary>
internal sealed record EditPlan(string Before,TextChange[] Changes,int Start=0,int Length=0,string Done="",string Say="",string? Question=null,string? Refuse=null,bool Point=false)
{
    internal string After{get{
        string text=Before;
        foreach(var c in Changes.OrderByDescending(c=>c.Start))text=text[..c.Start]+c.New+text[(c.Start+c.Length)..];
        return text;
    }}
}
/// <summary>A word that a dictionary doesn't know, and what it would put there. Empty when it isn't sure.</summary>
internal sealed record Misspelling(int Start,int Length,string Better);

/// <summary>Finds words, sentences and paragraphs, and works out the exact text after a change. Pure code. Lines end with \n here.</summary>
internal static class TextEdit
{
    /// <summary>Off unless ORBIT_EDIT_TEXT is 1.</summary>
    internal static bool On {get;set;}=Environment.GetEnvironmentVariable("ORBIT_EDIT_TEXT")=="1";
    /// <summary>The same length for every app: a line ends with one character, and special spaces are spaces.</summary>
    internal static string Flat(string text)=>text.Replace("\r\n","\n").Replace('\r','\n').Replace('\v','\n').Replace('\u00A0',' ');

    internal readonly record struct Piece(int Start,int Length){internal int End=>Start+Length;}
    // Never the end of a sentence.
    static readonly HashSet<string> Leads=new("mr mrs ms dr prof vs e.g i.e".Split(' '),StringComparer.OrdinalIgnoreCase);
    // Only with a number after it: "No. 5", "Jan. 3".
    static readonly HashSet<string> Counts=new("no nr fig est approx dept sec p pp vol ch jan feb mar apr jun jul aug sep sept oct nov dec".Split(' '),StringComparer.OrdinalIgnoreCase);
    static bool Starts(string text,int at)=>Regex.IsMatch(text.Substring(at,Math.Min(12,text.Length-at)),@"^(?:The|It|He|She|They|We|You|I|This|That|These|Those|There|But|And|So|In|On|A|An|If|My|Our|His|Her|Their|Then|When|What|However)\b");
    // Whether a full stop after this word may still be inside the sentence that goes on at next.
    static bool Shortened(string text,string word,int before,int next){
        if(Leads.Contains(word))return true;
        if(char.IsDigit(text[next]))return Counts.Contains(word);
        if(word.Equals("st",StringComparison.OrdinalIgnoreCase)){
            // "St. Peter", but "5 Main St. She left."
            int w=before;while(w>0 && text[w-1]==' ')w--;int from=w;while(from>0 && !char.IsWhiteSpace(text[from-1]))from--;
            return !(from<w && char.IsUpper(text[from]) && Starts(text,next));
        }
        // An initial, or letters such as U.S.
        return Regex.IsMatch(word,@"^(?:\p{Lu}\.)*\p{Lu}$") && !(word!="I" && Starts(text,next)) && word!="I";
    }
    // "iPhones" starts a sentence as it is.
    static bool Small(string text,int at)=>char.IsLower(text[at]) && !(at+1<text.Length && char.IsUpper(text[at+1]));

    internal static List<Piece> Lines(string text){
        var found=new List<Piece>();
        for(int at=0;at<=text.Length;){
            int end=text.IndexOf('\n',at);if(end<0)end=text.Length;
            if(Trim(text,at,end) is {Length:>0} line)found.Add(line);
            at=end+1;
        }
        return found;
    }
    static Piece Trim(string text,int from,int to){
        while(from<to && char.IsWhiteSpace(text[from]))from++;
        while(to>from && char.IsWhiteSpace(text[to-1]))to--;
        return new(from,to-from);
    }
    /// <summary>With empty lines between them, those divide the text. Otherwise every line is a paragraph.</summary>
    static bool Blocks(string text)=>Regex.IsMatch(text.Trim(),@"\n[ \t]*\n");
    static List<Piece> AllParagraphs(string text){
        if(!Blocks(text))return Lines(text);
        var found=new List<Piece>();int at=0;
        foreach(Match gap in Regex.Matches(text,@"\n[ \t]*(?:\n[ \t]*)+")){
            if(Trim(text,at,gap.Index) is {Length:>0} p)found.Add(p);
            at=gap.Index+gap.Length;
        }
        if(Trim(text,at,text.Length) is {Length:>0} last)found.Add(last);
        return found;
    }
    /// <summary>The first line, when it is short, doesn't end like a sentence and has text under it.</summary>
    internal static Piece? Title(string text){
        var all=AllParagraphs(text);
        if(all.Count<2)return null;
        string first=text.Substring(all[0].Start,all[0].Length),second=text.Substring(all[1].Start,all[1].Length);
        return first.Length<=90 && !first.Contains('\n') && !Regex.IsMatch(first,@"[.!?…:;,]$|^[-*•]|^\d+[.)]") && (Regex.IsMatch(second,@"[.!?…]") || second.Length>first.Length*2)?all[0]:null;
    }
    // "The second paragraph" doesn't count the title.
    internal static List<Piece> Paragraphs(string text){
        var all=AllParagraphs(text);
        if(Title(text)!=null)all.RemoveAt(0);
        return all;
    }
    internal static List<Piece> Sentences(string text,Piece within){
        var found=new List<Piece>();int from=within.Start;
        // Someone who writes everything small still ends a sentence with a full stop.
        bool quiet=!Regex.IsMatch(text.Substring(within.Start,within.Length),@"(?:^|[.!?]\s+|\n)[\W\d_]*\p{Lu}");
        for(int i=within.Start;i<within.End;i++){
            char c=text[i];
            bool cut=c=='\n';
            if(c is '。' or '！' or '？'){
                int stop=i+1;while(stop<within.End && text[stop] is '。' or '！' or '？' or '」' or '』' or '”' or '）')stop++;
                if(Trim(text,from,stop) is {Length:>0} s)found.Add(s);from=stop;i=stop-1;continue;
            }
            if(c is '.' or '!' or '?' or '…'){
                int end=i+1;
                while(end<within.End && text[end] is '.' or '!' or '?' or '…' or '"' or '”' or '’' or '\'' or ')')end++;
                bool gap=end>=within.End || char.IsWhiteSpace(text[end]);
                int next=end;while(next<within.End && char.IsWhiteSpace(text[next]))next++;
                bool small=next<within.End && !quiet && Small(text,next) && !text[end..next].Contains('\n');
                if(gap && c=='.' && end==i+1){
                    int w=i;while(w>from && !char.IsWhiteSpace(text[w-1]))w--;
                    string word=text[w..i].TrimStart('(','"','“');
                    if(next<within.End && word!="" && Shortened(text,word,w,next))gap=false;
                }
                if(gap && !small){if(Trim(text,from,end) is {Length:>0} s)found.Add(s);from=end;i=end-1;continue;}
                i=end-1;continue;
            }
            if(cut){
                // A line that goes on inside one paragraph is one sentence only when the next one starts small.
                int next=i+1;while(next<within.End && char.IsWhiteSpace(text[next]))next++;
                if(next<within.End && char.IsLower(text[next]) && text[(i+1)..next].All(x=>x!='\n'))continue;
                if(Trim(text,from,i) is {Length:>0} s)found.Add(s);from=i+1;
            }
        }
        if(from<within.End && Trim(text,from,within.End) is {Length:>0} rest)found.Add(rest);
        return found;
    }
    internal static List<Piece> Words(string text,Piece within)=>
        Regex.Matches(text.Substring(within.Start,within.Length),@"[\p{L}\p{N}][\p{L}\p{M}\p{N}\u200C\u200D]*(?:['’\-.,:@/_][\p{L}\p{N}][\p{L}\p{M}\p{N}\u200C\u200D]*)*").Select(m=>new Piece(within.Start+m.Index,m.Length)).ToList();

    // Japanese, Chinese and Thai have no spaces between words, so there the letters around it say nothing.
    const string Unspaced=@"\u0E00-\u0E7F\u3040-\u30FF\u3400-\u9FFF\uF900-\uFAFF",Letters=@"\p{L}\p{M}\p{N}_-["+Unspaced+"]";
    static bool Spaced(char c)=>char.IsLetterOrDigit(c) && !Regex.IsMatch(c.ToString(),"["+Unspaced+"]");
    /// <summary>Every place where exactly these words stand, not inside a longer word. "Can" is not in "can’t", but "Sam" is in "Sam’s".</summary>
    internal static List<Piece> Find(string text,string words)=>Regex.Matches(text,(Spaced(words[0])?@"(?<!["+Letters+@"]|\p{L}['’])":"")+
        string.Join(@"\s+",words.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(w=>Regex.Replace(Regex.Escape(w),"['’]","['’]")))+
        (Spaced(words[^1])?@"(?!["+Letters+@"]|['’](?!s\b)\p{L})":""),RegexOptions.IgnoreCase|RegexOptions.CultureInvariant).Select(m=>new Piece(m.Index,m.Length)).ToList();

    static string Name(EditPart p)=>p.Unit switch{
        "title"=>"the title","all"=>"the whole text","this"=>"the selected text","words"=>$"“{Clip(p.Words)}”",
        _ when p.Words!=""=>$"the {p.Unit} with “{Clip(p.Words)}”",
        _ when p.Nth==0=>"this "+p.Unit,
        _ when p.Nth==-1=>"the last "+p.Unit,
        _ when p.Nth==-2=>"the second to last "+p.Unit,
        _ when p.Nth is >0 and <=12=>"the "+(new[]{"first","second","third","fourth","fifth","sixth","seventh","eighth","ninth","tenth","eleventh","twelfth"})[p.Nth-1]+" "+p.Unit,
        _=>$"{p.Unit} {p.Nth}"}+(p.In is {} outer?" of "+Name(outer):"");
    internal static string Clip(string text){
        text=Regex.Replace(text,@"\s+"," ").Trim();
        return text.Length<=48?text:text[..45].TrimEnd()+"…";
    }

    /// <summary>The one place that is meant, or why there is none.</summary>
    internal static (Piece? At,string? Why) Locate(string text,EditPart part,int cursor,int selected){
        if(part is {Unit:"words",In:{} area}){
            var (place,why)=Locate(text,area,cursor,selected);
            if(place is not {} inside)return (null,why);
            var there=Find(text,part.Words).Where(f=>f.Start>=inside.Start && f.End<=inside.End).ToArray();
            if(there.Length>1 && there.Where(f=>selected>0?f.Start>=cursor && f.End<=cursor+selected:cursor>=f.Start && cursor<=f.End).ToArray() is [var clicked])return (clicked,null);
            return there.Length==1?(there[0],null):(null,there.Length==0?$"I can’t find “{Clip(part.Words)}” in {Name(area)}.":$"“{Clip(part.Words)}” is there {there.Length} times. Click on the one you mean.");
        }
        var whole=Trim(text,0,text.Length);
        if(part.Unit=="this")return selected>0?(new Piece(cursor,selected),null):(null,"Select the text first, or say which sentence or paragraph.");
        if(whole.Length==0)return (null,"There is no text here yet.");
        if(part.Unit=="all")return (whole,null);
        if(part.Unit=="title")return Title(text) is {} title?(title,null):Lines(text) is {Count:>1} lines && lines[0].Length<=90?(lines[0],null):(null,"I can’t tell which line is the title. Click on it.");
        if(part.Unit=="words"){
            var found=Find(text,part.Words);
            if(found.Count==0)return (null,$"I can’t find “{Clip(part.Words)}” in this text.");
            if(found.Count==1)return (found[0],null);
            var near=found.Where(f=>selected>0?f.Start>=cursor && f.End<=cursor+selected:cursor>=f.Start && cursor<=f.End).ToArray();
            return near.Length==1?(near[0],null):(null,$"“{Clip(part.Words)}” is in this text {found.Count} times. Click on the one you mean.");
        }
        var within=whole;
        if(part.In is {} outer){
            var (place,why)=Locate(text,outer,cursor,selected);
            if(place is not {} inside)return (null,why);
            within=inside;
        }
        var all=part.Unit switch{
            "paragraph"=>Paragraphs(text),"line"=>part.In==null?Lines(text):Lines(text).Where(l=>l.Start>=within.Start && l.End<=within.End).ToList(),
            "word"=>Words(text,within),
            // Without another place, sentences don't count the title either.
            _=>part.In==null && Title(text) is {} head?Sentences(text,new(head.End,whole.End-head.End)):Sentences(text,within)};
        if(part.Nth==0){
            if(part.Words!=""){
                var with=all.Where(p=>Find(text.Substring(p.Start,p.Length),part.Words).Count>0).ToArray();
                return with.Length==1?(with[0],null):(null,with.Length==0?$"No {part.Unit} here has “{Clip(part.Words)}”.":$"“{Clip(part.Words)}” is in {with.Length} {part.Unit}s. Say which one.");
            }
            // The title is a paragraph too when the cursor is in it.
            if(part.Unit is "paragraph" or "sentence" && Title(text) is {} t)all.Insert(0,t);
            var at=all.Where(p=>cursor>=p.Start && cursor<=p.End).ToArray();
            return at.Length>0?(at[^1],null):(null,$"The cursor isn’t in a {part.Unit}. Say which one, such as “the last {part.Unit}”.");
        }
        int i=part.Nth>0?part.Nth-1:all.Count+part.Nth;
        return i>=0 && i<all.Count?(all[i],null):(null,all.Count switch{0=>$"I see no {part.Unit} here.",1=>$"There is only one {part.Unit} here.",_=>$"There are only {all.Count} {part.Unit}s here."});
    }

    /// <summary>What to take away so that no double space or empty line stays behind.</summary>
    internal static Piece Cut(string text,Piece p){
        int start=p.Start,end=p.End;
        bool lineStart=start==0 || text[start-1]=='\n',lineEnd=end==text.Length || text[end]=='\n';
        if(lineStart && lineEnd){
            // A whole paragraph goes together with what divides it from the next one, or from the one before when it is the last.
            int after=end;while(after<text.Length && char.IsWhiteSpace(text[after]))after++;
            if(after<text.Length){
                int keep=after;while(keep>end && text[keep-1]!='\n')keep--; // Leaves the indent of the next line alone.
                return new(start,keep-start);
            }
            int before=start;while(before>0 && char.IsWhiteSpace(text[before-1]))before--;
            return new(before,end-before);
        }
        if(end<text.Length && text[end]==' '){while(end<text.Length && text[end]==' ')end++;if(lineStart || text[start-1] is ' ' or '(')return new(start,end-start);end=p.End;}
        // At the end of a line, or before a comma, the space in front goes.
        while(start>0 && text[start-1]==' ')start--;
        return new(start,end-start);
    }
    static string LikeOld(string old,string said){
        if(!old.Any(char.IsLetter) || said.Length==0)return said;
        // A short one, such as US, can be a name instead of loud writing.
        if(old.Count(char.IsLetter)>3 && old.Where(char.IsLetter).All(char.IsUpper))return said.ToUpperInvariant();
        if(old.Count(char.IsLetter)>1 && old.Where(char.IsLetter).All(char.IsUpper))return said;
        if(old=="I")return said;
        return char.IsUpper(old[0]) && char.IsLower(said[0])?char.ToUpperInvariant(said[0])+said[1..]:said;
    }

    /// <summary>
    /// The whole change, worked out before anything is touched. Null when the words don't fit what is there, so another meaning can be tried.
    /// </summary>
    internal static EditPlan? Plan(EditRequest ask,string text,int cursor,int selected,Func<string,IReadOnlyList<Misspelling>?>? spelling=null){
        EditPlan No(string why)=>new(text,[],Refuse:why,Point:why.EndsWith("Click on the one you mean.") || why.EndsWith("Click on it.") || why.StartsWith("The cursor isn’t in"));
        if(ask.Act==EditAct.Replace && ask.Part.Unit=="words"){
            var found=Find(text,ask.From);
            // "Change the alarm to 7" may be about something else on the PC.
            if(found.Count==0 && !ask.Sure)return null;
            if(ask.Within is {} area){
                var (at,why)=Locate(text,area,cursor,selected);
                if(at is not {} place)return No(why!);
                found=found.Where(f=>f.Start>=place.Start && f.End<=place.End).ToList();
                if(found.Count==0)return No($"I can’t find “{Clip(ask.From)}” in {Name(area)}.");
            }
            if(selected>0 && found.Where(f=>f.Start>=cursor && f.End<=cursor+selected).ToList() is {Count:>0} chosen && !ask.Every)found=chosen;
            if(found.Count==0)return No($"I can’t find “{Clip(ask.From)}” in this text.");
            if(ask.Exact && found.Where(f=>text.Substring(f.Start,f.Length)==ask.From).ToList() is {Count:>0} same)found=same;
            var changes=found.Select(f=>{
                if(ask.To=="" && Cut(text,f) is var gone)return new TextChange(gone.Start,gone.Length,"");
                return new TextChange(f.Start,f.Length,ask.Exact?ask.To:LikeOld(text.Substring(f.Start,f.Length),ask.To));
            }).ToArray();
            if(ask.To=="" && changes.Zip(changes.Skip(1)).Any(c=>c.First.Start+c.First.Length>c.Second.Start))return No("Those stand too close together for me to take out safely.");
            if(changes.All(c=>text.Substring(c.Start,c.Length)==c.New))return No($"It already says “{Clip(ask.To)}”.");
            string many=found.Count>1?$" in {found.Count} places":"";
            if(ask.To=="")return new(text,changes,found[0].Start,found[0].Length,$"I deleted “{Clip(ask.From)}”{many}.",$"Delete “{Clip(ask.From)}”{many}?",
                found.Count>1 && !ask.Every?$"“{Clip(ask.From)}” is there {found.Count} times. Should I delete all of them?":null);
            string done=$"“{Clip(ask.From)}” with “{Clip(ask.To)}”"+many;
            return new(text,changes,found[0].Start,found[0].Length,$"I replaced {done}.",$"Replace {done}?",
                found.Count>1 && !ask.Every?$"“{Clip(ask.From)}” is there {found.Count} times. Should I replace all of them?":null);
        }
        if(ask.Act==EditAct.Spell){
            var area=ask.Part.Unit=="this"?selected>0?new Piece(cursor,selected):Locate(text,new("paragraph"),cursor,0).At:null;
            if(area==null){
                var (at,why)=Locate(text,ask.Part.Unit=="this"?new("all"):ask.Part,cursor,selected);
                if(at==null)return No(why!);
                area=at;
            }
            var wrong=spelling?.Invoke(text.Substring(area.Value.Start,area.Value.Length));
            if(wrong==null)return No("Windows has no spelling dictionary for this language, so I changed nothing.");
            var better=wrong.Where(w=>w.Better!="").ToArray();
            string[] unsure=wrong.Where(w=>w.Better=="").Select(w=>text.Substring(area.Value.Start+w.Start,w.Length)).Distinct().ToArray();
            string left=unsure.Length==0?"":" I wasn’t sure about "+string.Join(", ",unsure.Take(4).Select(w=>$"“{w}”"))+(unsure.Length>4?$" and {unsure.Length-4} more":"")+", so I left "+(unsure.Length==1?"it.":"them.");
            if(better.Length==0)return No(unsure.Length==0?"I found no spelling mistakes there.":"I fixed nothing."+left);
            var fixes=better.Select(w=>new TextChange(area.Value.Start+w.Start,w.Length,w.Better)).ToArray();
            string list=string.Join(", ",fixes.Take(4).Select(c=>$"{text.Substring(c.Start,c.Length)} → {c.New}"))+(fixes.Length>4?$" and {fixes.Length-4} more":"");
            return new(text,fixes,area.Value.Start,area.Value.Length,$"I fixed {(fixes.Length==1?"one word":fixes.Length+" words")}: {list}.{left}",$"Fix {list}?");
        }
        if(ask.Act==EditAct.Add){
            var all=Trim(text,0,text.Length);var lines=Lines(text);
            if(all.Length==0 || lines.Count==0)return No("There is no text here yet to add a line to.");
            // It looks like the line beside it.
            var beside=ask.Top?lines[0]:lines[^1];
            return new(text,[ask.Top?new(all.Start,0,ask.To+"\n"):new(all.End,0,"\n"+ask.To)],beside.Start,beside.Length,$"I added “{Clip(ask.To)}” at the {(ask.Top?"top":"end")}.",$"Add “{Clip(ask.To)}” at the {(ask.Top?"top":"end")}?");
        }
        var (spot,reason)=Locate(text,ask.Part,cursor,selected);
        if(spot is not {} p)return ask.Selection?null:No(reason!);
        string name=Name(ask.Part),words=text.Substring(p.Start,p.Length);
        string shown=ask.Part.Unit is "words" or "all"?"":$", “{Clip(words)}”";
        switch(ask.Act){
            case EditAct.Select:return new(text,[],p.Start,p.Length,$"I selected {name}{shown}.");
            case EditAct.Style:
                return new(text,[],p.Start,p.Length,$"I made {name} {(ask.Off?"not ":"")}{(ask.Style=="underline"?"underlined":ask.Style)}.",$"Make {name} {(ask.Off?"not ":"")}{(ask.Style=="underline"?"underlined":ask.Style)}?");
            case EditAct.Replace when ask.Style!="":{
                string made=ask.Style=="upper"?words.ToUpper(CultureInfo.CurrentCulture):ask.Style=="lower"?words.ToLower(CultureInfo.CurrentCulture):
                    Regex.Replace(words,@"(?<![\p{L}\p{M}\p{N}'’])\p{Ll}",m=>m.Value.ToUpper(CultureInfo.CurrentCulture));
                string how=ask.Style switch{"upper"=>"uppercase","lower"=>"lowercase",_=>"title case"};
                return made==words?No($"It’s already {how}."):new(text,[new(p.Start,p.Length,made)],p.Start,p.Length,$"I made {name} {how}.",$"Make {name} {how}?");
            }
            case EditAct.Replace:
                return words==ask.To?No("It already says that."):new(text,[new(p.Start,p.Length,ask.To)],p.Start,p.Length,$"I replaced {name} with “{Clip(ask.To)}”.",$"Replace {name} with “{Clip(ask.To)}”?");
            case EditAct.Delete:{
                var cut=ask.Part.Unit=="all"?new Piece(0,text.Length):Cut(text,p);
                return new(text,[new(cut.Start,cut.Length,"")],p.Start,p.Length,$"I deleted {name}{shown}.",$"Delete {name}{shown}?",ask.Part.Unit=="all"?"That deletes all the text here. Should I?":null);
            }
            default:{
                var whole=Trim(text,0,text.Length);
                p=Trim(text,p.Start,p.End);
                if(p.Length==0)return null;
                words=text.Substring(p.Start,p.Length);
                if(p.Length>=whole.Length)return No("That is the whole text, so it’s already there.");
                if(ask.Top?p.Start==whole.Start:p.End==whole.End)return No($"{char.ToUpperInvariant(name[0])+name[1..]} is already at the {(ask.Top?"top":"end")}.");
                bool lines=(p.Start==0 || text[..p.Start].TrimEnd(' ','\t').EndsWith('\n')) && (p.End==text.Length || text[p.End..].TrimStart(' ','\t') is "" or ['\n',..]);
                string between=lines || ask.Top && Title(text)!=null || !ask.Top && text[..whole.End].Split('\n')[^1].Length<=90 && Lines(text).Count>1 && !Regex.IsMatch(text[..whole.End],@"[.!?…]$")?Blocks(text)?"\n\n":"\n":" ";
                var cut=Cut(text,p);
                var put=ask.Top?new TextChange(whole.Start,0,words+between):new TextChange(whole.End,0,between+words);
                return new(text,[new(cut.Start,cut.Length,""),put],p.Start,p.Length,$"I moved {name} to the {(ask.Top?"top":"end")}.",$"Move {name} to the {(ask.Top?"top":"end")}?");
            }
        }
    }

    /// <summary>The text with only our own change taken back. Null when it can't be told apart from what came later.</summary>
    internal static string? PutBack(string before,string after,string now){
        if(Shift(before,after,now) is not {} shift)return null;
        var ours=Difference(before,after);int at=ours.Start+shift;
        return now[..at]+before.Substring(ours.Start,ours.Length)+now[(at+ours.New.Length)..];
    }
    /// <summary>
    /// How far our change has moved since, because words were added before it. Null when it isn't surely the same text: the words
    /// around the change must still be there, since the same box can show another document by now.
    /// </summary>
    internal static int? Shift(string before,string after,string now){
        if(now==after)return 0;
        const int Near=20,Enough=10;
        var ours=Difference(before,after);
        string left=after[..ours.Start],right=after[(ours.Start+ours.New.Length)..];
        if(left.Trim().Length+Math.Min(Near,right.Trim().Length)>=Enough && now.StartsWith(left+ours.New+right[..Math.Min(Near,right.Length)],StringComparison.Ordinal))return 0;
        if(right.Trim().Length+Math.Min(Near,left.Trim().Length)>=Enough && now.EndsWith(left[^Math.Min(Near,left.Length)..]+ours.New+right,StringComparison.Ordinal))return now.Length-after.Length;
        return null;
    }
    /// <summary>The smallest single change between two texts.</summary>
    internal static TextChange Difference(string from,string to){
        int same=0;while(same<from.Length && same<to.Length && from[same]==to[same])same++;
        int tail=0;while(tail<from.Length-same && tail<to.Length-same && from[^(tail+1)]==to[^(tail+1)])tail++;
        return new(same,from.Length-same-tail,to[same..(to.Length-tail)]);
    }

    /// <summary>A dictionary's first suggestion is used only when it is close to what was written. Names, codes and capitals are left alone.</summary>
    internal static string Better(string word,IReadOnlyList<string> suggestions,bool sentenceStart){
        if(word.Any(char.IsDigit) || word.Length<2 || word.Skip(1).Any(char.IsUpper) || !sentenceStart && char.IsUpper(word[0]))return "";
        var close=suggestions.Take(3).Select(s=>(Text:s,Far:Distance(word.ToLowerInvariant(),s.ToLowerInvariant()))).ToArray();
        if(close.Length==0)return "";
        int most=word.Length<=4?1:2;
        var first=close[0];
        // At the start of a sentence every word has a capital. The dictionary, asked in small letters, still answers with one for a name.
        if(char.IsUpper(word[0]) && char.IsUpper(first.Text[0]))return "";
        // "Teh" has exactly the letters of "the".
        bool Turned(string s)=>s.ToLowerInvariant().Order().SequenceEqual(word.ToLowerInvariant().Order());
        // Two equally close words, such as "form" and "from", are a choice for the person. The dictionary's order decides only when it is clearly nearer.
        if(first.Far>most || close.Skip(1).Any(c=>c.Far<first.Far) || word.Length<=4 && !(word.Length>2 && Turned(first.Text)) && close.Skip(1).Any(c=>c.Far==first.Far))return "";
        return char.IsUpper(word[0])?char.ToUpperInvariant(first.Text[0])+first.Text[1..]:first.Text;
    }
    // Two letters in the wrong order count as one mistake.
    internal static int Distance(string a,string b){
        var d=new int[a.Length+1,b.Length+1];
        for(int i=0;i<=a.Length;i++)d[i,0]=i;
        for(int j=0;j<=b.Length;j++)d[0,j]=j;
        for(int i=1;i<=a.Length;i++)for(int j=1;j<=b.Length;j++){
            d[i,j]=Math.Min(Math.Min(d[i-1,j],d[i,j-1])+1,d[i-1,j-1]+(a[i-1]==b[j-1]?0:1));
            if(i>1 && j>1 && a[i-1]==b[j-2] && a[i-2]==b[j-1])d[i,j]=Math.Min(d[i,j],d[i-2,j-2]+1);
        }
        return d[a.Length,b.Length];
    }
}
