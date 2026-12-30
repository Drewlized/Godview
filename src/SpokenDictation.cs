using System;
using System.Text.RegularExpressions;
namespace DrewOrbit;

// What a person says around dictated text. Each rule needs the whole request to fit, and leaves
// the words alone when they could also be the text. Typed requests never come here.
internal static partial class SpokenRepair{
    const string Direct="^(?<lead>"+Polite+@"(?:type|dictate|insert)(?: this text| the following| here)?)[: ,]+(?<text>\S.*)$";
    // The text ends where another step or a place to type begins. Leave such a request whole.
    const string Beyond=@"\b(?:in|into|on|onto|to) (?:the|this|that|my) (?:[\w-]+ ){0,3}(?:field|editor|box|document|notepad|browser|bar|page|window|chat|note|file|form|search)\b|\b(?:and|then) (?:then |hit |press |click |send|submit|enter|save|open|go|search|type|scroll|close)";

    // "Quote never mind unquote" is the same as quotation marks around it.
    static string SpokenQuotes(string words){
        var m=Regex.Match(words.Trim(),"^(?<lead>"+Polite+@"(?:type|dictate|insert)(?: the (?:words?|phrase|text|sentence))?)[: ,]+quote[,.:;]*\s+(?<text>\S.*?)[,.;:]*\s+(?:unquote|un-?quote|end quote)(?:,? please)?[.!?]?$",Opt);
        string text=m.Groups["text"].Value;
        if(!m.Success || Is(text,@"\b(?:un|un-)?quotes?\b|\bunquote\b") || Literal(text) is not {} literal)return words;
        return m.Groups["lead"].Value+" "+literal;
    }
    static string? Literal(string text)=>text.Length==0 || text.IndexOfAny(['\u201c','\u201d'])>=0?null:text.Contains('"')?"\u201c"+text+"\u201d":"\""+text+"\"";

    static string DictationEnding(string words){
        var m=Regex.Match(words.Trim(),Direct,Opt);
        if(!m.Success)return words;
        string lead=m.Groups["lead"].Value,text=m.Groups["text"].Value.Trim();
        if(Is(text,Beyond))return words;
        // "The words matter" is a sentence, so "the words" names the text only when nothing else fits:
        // quotation marks, a pause, one word after "the word", or a clause such as "I mean it".
        var named=Regex.Match(text,@"^the (?<kind>words?|phrase)(?<pause>[:,])?\s+(?<rest>\S.*)$",Opt);
        if(named.Success){
            string rest=named.Groups["rest"].Value,plain=Unfinished(rest);
            if(Unquote(rest) is var inside && inside!=rest)return lead+" "+rest;
            bool one=named.Groups["kind"].Value.Equals("word",StringComparison.OrdinalIgnoreCase) && Is(plain,@"^(?!(?:count|limit|processor|document|doc|file|problem|game|list|order|art|cloud|search|for|by|of|is|was|again|here|there|below|above|it|this|that|please|now)$)[\p{L}\p{N}'-]+$");
            bool clause=Is(plain,@"^(?:i|you|we|they) (?:(?:do|don't|really|still) )?[a-z]+ (?:it|you|him|her|them|me|us)$");
            if((one || clause || named.Groups["pause"].Success) && Literal(plain) is {} literal)return lead+" "+literal;
        }
        if(text.IndexOfAny(['"','\u201c'])>=0)return words;
        // "Came to a full stop" is text. "Hello, full stop" ends it.
        var stop=Regex.Match(text,@"^(?:(?<said>.*?\S)[,.;:]*\s+)?full[ -]stop[.!]?$",Opt);
        if(stop.Success){
            string said=stop.Groups["said"].Value;
            if(said.Length==0)return lead+" .";
            if(Is(said,@"\b(?:a|an|the|this|that|its?|his|her|my|our|your|their|no|not|without|with|and|or|of|by|word|words|called|say|says|saying|said|add|put|use|complete|total|sudden|abrupt|near|final|dead|every|each|one|two|full stop)$|\bfull stop\b|^the word \S+$"))return words;
            return lead+" "+said+(Is(said,@"[?!]$")?"":".");
        }
        // One word is not a sentence. The recognizer added that full stop.
        return Is(text,@"^[\p{L}\p{N}'-]+\.$") && Unfinished(text) is var word && word!=text?lead+" "+word:words;
    }
    // Removes the recognizer's own final full stop, not one that belongs to an abbreviation.
    static string Unfinished(string text)=>
        Is(text,@"^[^.]+\.$") && !Is(text,@"\b(?:mr|mrs|ms|dr|prof|etc|vs|inc|ltd|co|corp|st|jr|sr|approx|dept|est|fig|no|vol|ed|jan|feb|mar|apr|jun|jul|aug|sept?|oct|nov|dec|\p{L})\.$")?text[..^1]:text;
}
