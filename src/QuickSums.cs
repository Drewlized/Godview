using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Sums and clock questions in other words, led to the one calculator there is. No AI model. Null for anything not fully understood.</summary>
internal static class QuickSums
{
    const RegexOptions Opt=RegexOptions.CultureInvariant;
    const string Is=@"(?:(?:what|how much)(?:'s| is| are| would be| would)? |calculate |work out |figure out )?";
    const string Heads="two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty|thirty|forty|fifty";
    /// <summary>"How do you convert inches to centimeters" asks what one inch is. Anything else stays as it is.</summary>
    internal static string Reworded(string s)
    {
        s=Regex.Replace(s,@"^(?:(?:i want to|i wanna|i need to) know (?=how|what|the)|(?:i want to|i wanna|i need to|i'd like to|help me(?: to)?) (?=convert|change|turn)|(?:i need|i want) (?=the conversion))","",Opt);
        var m=Regex.Match(s,@"^(?:how (?:do|can|would|should|could) (?:you|i|we) (?:convert|change|turn|get|go from)(?: from)?|how to (?:convert|change|turn)|(?:what's |what is )?(?:the )?conversion (?:rate |factor )?(?:from|for|of|between)|convert|(?:what's |what is )?the difference between) (?:an? |1 |one )?(?<a>[a-z]+(?: [a-z]+)?) (?:to|into|in|and) (?:an? )?(?<b>[a-z]+(?: [a-z]+)?)$",Opt);
        // The steps between degrees are no single number.
        return m.Success && QuickNumbers.IsUnit(m.Groups["a"].Value) && QuickNumbers.IsUnit(m.Groups["b"].Value) && QuickNumbers.Convert("convert 1 "+m.Groups["a"].Value+" to "+m.Groups["b"].Value) is string one && !one.Contains('°')?"convert 1 "+m.Groups["a"].Value+" to "+m.Groups["b"].Value:s;
    }
    /// <param name="s">Already tidied by QuickAnswer.Tidy.</param>
    internal static string? Read(string s)
    {
        s=Regex.Replace(s,@"(?<=\d)\s*%"," percent",Opt);
        Match m;
        // A tip or a tax goes on top, a discount comes off. Both parts are said, because people want to know both.
        if((m=Regex.Match(s,"^"+Is+@"(?:add |put |plus |with |a |an |the )*(?<p>[a-z\d. ]+?) percent (?<w>tip|tax|sales tax|vat|service charge|gratuity)(?: is)? (?:to|on|onto|for|of|added to) (?:a |the )?(?<a>.+?)(?: (?:bill|check|meal|dinner))?$",Opt)).Success ||
           (m=Regex.Match(s,"^"+Is+@"(?:a |the )?(?<a>.+?)(?: (?:bill|check|meal|dinner))? (?:plus|with|and) (?:a |an )?(?<p>[a-z\d. ]+?) percent (?<w>tip|tax|sales tax|vat|service charge|gratuity)$",Opt)).Success){
            if(QuickNumbers.Value(m.Groups["p"].Value) is not {} p || QuickNumbers.Value(m.Groups["a"].Value) is not {} a || p.N is <0 or >1000)return null;
            decimal part=a.N*p.N/100;
            return $"The {m.Groups["w"].Value} is {Said(part,a.Coin)}, so {Said(a.N+part,a.Coin)} in total.";
        }
        if((m=Regex.Match(s,"^"+Is+@"(?<a>.+?) (?:with|after|minus|less) (?:a |an )?(?<p>[a-z\d. ]+?) percent (?:discount|off|reduction)$",Opt)).Success)
            return QuickNumbers.Calculate("what's "+m.Groups["p"].Value+"% off "+m.Groups["a"].Value);
        if((m=Regex.Match(s,@"^(?:what (?:percent|percentage) is |what's |what is )?(?<a>.+?) out of (?<b>.+?)(?<as> as a percent(?:age)?| in percent)?$",Opt)).Success && (m.Groups["as"].Success || s.StartsWith("what percent",StringComparison.Ordinal)))
            return QuickNumbers.Calculate(m.Groups["a"].Value+" is what percent of "+m.Groups["b"].Value);
        // "Split 86 dollars four ways": the last number is how many people, never money.
        s=Regex.Replace(s,@"\b(?:a |an |the |our |my )?(?<n>[\w.,$€£-]+(?: hundred)?)[ -](?<c>dollar|euro|pound) (?:bill|check|tab|dinner|lunch|meal|rent|ticket|order|cost)\b","${n} ${c}s",Opt);
        if((m=Regex.Match(s,@"^(?:"+Is+@")(?:split |divide |share )?(?<a>.+?)(?: (?:split|divided|shared))? (?:between |among |amongst |by |into )?(?:the )?(?<n>(?:"+Heads+@")(?:[ -](?:one|two|three|four|five|six|seven|eight|nine))?|\d+)(?: of us| people| persons| friends| ways)$",Opt)).Success && Regex.IsMatch(s,@"\b(?:split|divided?|shared?)\b",Opt)){
            if(QuickNumbers.Value(m.Groups["a"].Value) is not {} a || QuickNumbers.Value(m.Groups["n"].Value) is not {} n || n.Coin!="" || n.N<1 || n.N!=Math.Truncate(n.N))return null;
            return $"{Said(a.N,a.Coin)} split {Said(n.N,"")} ways is {About(a.N/n.N,a.Coin)} each.";
        }
        if((m=Regex.Match(s,@"^(?:"+Is+@")(?:round )?(?<a>.+?) (?:rounded )?(?:up |down |off )?to (?:the )?(?:nearest |closest )?(?<to>.+)$",Opt)).Success && Regex.IsMatch(s,@"\b(?:round|rounded)\b",Opt)){
            if(Places(m.Groups["to"].Value) is not {} step || QuickNumbers.Value(m.Groups["a"].Value) is not {} a)return null;
            decimal n=a.N/step;
            n=Regex.IsMatch(s,@"\bup to\b",Opt)?Math.Ceiling(n):Regex.IsMatch(s,@"\bdown to\b",Opt)?Math.Floor(n):Math.Round(n,MidpointRounding.AwayFromZero);
            // Nearest cent and dollar keep the sign that was said.
            return (a.Said==""?Said(a.N,a.Coin,true):a.Said)+(a.Said==""?" rounded is ":", rounded, is ")+(n*step).ToString(step>=1?"#,0":"#,0."+new string('0',step==.1m?1:step==.01m?2:3),CultureInfo.InvariantCulture).Insert(n<0?1:0,a.Coin)+".";
        }
        // "How many times does 8 go into 2000?"
        if((m=Regex.Match(s,@"^how (?:many times|often) (?:can|does|do|will|would) (?<a>.+?) (?:go|goes|fit) (?:in|into) (?<b>.+)$",Opt)).Success){
            if(QuickNumbers.Value(m.Groups["a"].Value) is not {Said:""} a || QuickNumbers.Value(m.Groups["b"].Value) is not {Said:""} b || a.N<=0 || b.N<0)return null;
            decimal times=Math.Floor(b.N/a.N),over=b.N-times*a.N;
            return $"{Said(a.N,a.Coin)} goes into {Said(b.N,b.Coin)} {Said(times,"")} {(times==1?"time":"times")}{(over==0?"":", with "+Said(over,b.Coin)+" left over")}.";
        }
        if((m=Regex.Match(s,@"^(?:what's |what is |how big is )?(?:the )?(?:area of )?(?:a |an |the |my )?(?<a>[a-z\d. -]+?)(?: feet| foot| meters?| inch(?:es)?)? (?:by|x|times) (?<b>[a-z\d. -]+?)(?<u> feet| foot| meters?| inch(?:es)?)? (?:room|rectangle|area|space|garden|wall|floor|yard|square|field|box|table)$",Opt)).Success && QuickNumbers.Value(m.Groups["a"].Value) is {Said:"",Coin:""} wide && QuickNumbers.Value(m.Groups["b"].Value) is {Said:"",Coin:""} deep)
            return $"{Said(wide.N,"")} by {Said(deep.N,"")} is an area of {Said(wide.N*deep.N,"")}{(m.Groups["u"].Value.Trim() switch{"feet" or "foot"=>" square feet","meter" or "meters"=>" square meters","inch" or "inches"=>" square inches",_=>""})}.";
        // "Is 7 times 8 54?"
        if((m=Regex.Match(s,@"^(?:is|does|are) (?<a>.+?) (?:equal to |equals? |the same as |make )?(?<b>[\d.,$€£]+|(?:[a-z]+ ){0,2}[a-z]+)$",Opt)).Success && QuickNumbers.Value(m.Groups["a"].Value) is {Said:not ""} sum && QuickNumbers.Value(m.Groups["b"].Value) is {Said:""} claim)
            return Math.Abs(sum.N-claim.N)<.0000001m?$"Yes, {Low(sum.Said)} is {Said(sum.N,sum.Coin)}.":$"No, {Low(sum.Said)} is {About(sum.N,sum.Coin)}.";
        return null;
    }
    static string Low(string s)=>char.ToLowerInvariant(s[0])+s[1..];
    static decimal? Places(string to)=>Regex.Replace(to,@"^(?:a |an |the )","",Opt) switch{
        "whole number" or "integer" or "dollar" or "euro" or "pound" or "one" or "whole" or "number" or "zero decimals" or "no decimals"=>1m,"tenth" or "one decimal" or "one decimal place" or "1 decimal" or "1 decimal place"=>.1m,
        "hundredth" or "cent" or "penny" or "two decimals" or "two decimal places" or "2 decimals" or "2 decimal places"=>.01m,"thousandth" or "three decimals" or "three decimal places" or "3 decimals" or "3 decimal places"=>.001m,
        "ten" or "10"=>10m,"hundred" or "100"=>100m,"thousand" or "1000"=>1000m,"million"=>1000000m,"five" or "5"=>5m,_=>null};
    static string Said(decimal n,string coin,bool whole=false)=>(coin==""?"":coin)+(whole?n.ToString("#,0.############",CultureInfo.InvariantCulture):QuickNumbers.Show(n,coin!="").Text);
    static string About(decimal n,string coin)=>(QuickNumbers.Show(n,coin!="").Exact?"":"about ")+Said(n,coin);
}

/// <summary>
/// "What's 15 percent of that", "convert this to euros". The number comes from the last answer, the selected text or the text under
/// the mouse, and its place in the sentence is filled in. The ordinary rules then have to understand the whole sentence.
/// </summary>
internal static class ThatNumber
{
    const RegexOptions Opt=RegexOptions.CultureInvariant;
    static readonly Regex Ref=new(@"(?<!\b(?:like|before|after) )\b(?:(?:that|this|the) (?:number|amount|price|total|result|sum|figure|value|answer|one)|(?:the|my) (?:total|result|answer)|that|this|it)\b(?!')",Opt);
    static readonly Regex Follows=new(@"^(?:and |then |now )*(?<op>plus|minus|times|multiplied by|divided by|add|subtract|take away|take off)(?<n> .+)$",Opt);
    static readonly Regex Twice=new(@"^(?<w>double|triple|quadruple|halve|square) (?<r>.+)$",Opt);

    /// <summary>The sentence with the number in it, in every way that it can be meant. The first that a rule understands counts.</summary>
    static IEnumerable<string> Forms(string cmd,string number)
    {
        string s=QuickAnswer.Tidy(cmd);
        s=Regex.Replace(s,@"^(?:and|then|now|okay|so) ","",Opt);
        s=Regex.Replace(s,@"'s that (?=in |as |plus |minus |times |divided )"," is that ",Opt);
        s=Regex.Replace(s,@"^(?:what|how much)'s (?=that|this|it)",x=>x.Value.Replace("'s"," is"),Opt);
        if(Follows.Match(s) is {Success:true} more && !Ref.IsMatch(s)){
            string op=more.Groups["op"].Value switch{"add"=>"plus","subtract" or "take away" or "take off"=>"minus","multiplied by"=>"times",var o=>o};
            yield return "what's "+number+" "+op+more.Groups["n"].Value;yield break;
        }
        s=Regex.Replace(s,@"^(?:multiply |what's |what is )?(?<r>.+?) (?:by|times|multiplied by) itself$","square ${r}",Opt);
        if(Ref.Matches(s).Count!=1)yield break;
        if(Twice.Match(s) is {Success:true} twice && Ref.Match(twice.Groups["r"].Value) is {Success:true,Index:0} all && all.Length==twice.Groups["r"].Length){
            yield return "what's "+number+twice.Groups["w"].Value switch{"double"=>" times 2","triple"=>" times 3","quadruple"=>" times 4","halve"=>" divided by 2",_=>" squared"};yield break;
        }
        // "Take 5 off that", "add 10 percent to that".
        if(Regex.Match(s,@"^(?:take|knock) (?<n>.+?) off (?:of )?(?<r>.+)$",Opt) is {Success:true} off)s=(off.Groups["n"].Value.EndsWith("percent") || off.Groups["n"].Value.EndsWith('%')?"what's "+off.Groups["n"].Value+" off ":"subtract "+off.Groups["n"].Value+" from ")+off.Groups["r"].Value;
        if(Regex.Match(s,@"^add (?<n>.+?)(?: percent|%) to (?<r>.+)$",Opt) is {Success:true} on)s="what's "+on.Groups["r"].Value+" plus "+on.Groups["n"].Value+"%";
        string filled=Ref.Replace(s,number.Replace("$","$$"),1);
        yield return filled;
        // "How much is that in euros", "make that kilometers".
        if(Regex.Match(s,@"^(?:"+Ref+@"|(?:make|turn|change|put) "+Ref+@"|how much is "+Ref+@"|what is "+Ref+@"|what would "+Ref+@" be) (?:in |to |into )?(?<u>[a-z ]+)$",Opt) is {Success:true} unit)yield return "convert "+number+" to "+unit.Groups["u"].Value;
    }
    static string? Known(string s)=>QuickNumbers.Convert(s)??QuickSums.Read(QuickAnswer.Tidy(s))??QuickNumbers.Calculate(s);
    static readonly string[] Samples=["12","$12","€12","12 miles","12 kilograms","12 liters","12°c","12 hours","12 square feet","12 mph","12 gb"];

    /// <summary>A sum or a conversion about a number that isn't in the words.</summary>
    internal static bool Asks(string cmd)=>cmd.Length is >0 and <=110 && Maybe(QuickAnswer.Tidy(cmd)) && QuickAnswer.Read(cmd,DateTime.UtcNow,TimeZoneInfo.Utc,CultureInfo.InvariantCulture)==null &&
        Samples.Any(x=>Forms(cmd,x).Any(f=>Known(f)!=null || QuickNumbers.MoneyExchange(f)!=null));
    // Quick, because it is asked for everything that is said.
    static bool Maybe(string s)=>Ref.IsMatch(s) || Follows.IsMatch(Regex.Replace(s,@"^(?:and|then|now|okay|so) ","",Opt));
    /// <summary>"This" is what the person points at. "That" is the last answer first.</summary>
    internal static bool Points(string cmd)=>Regex.IsMatch(QuickAnswer.Tidy(cmd),@"\bthis\b",Opt);

    /// <summary>"Double this", "make it centimeters": in a sheet or a picture program that is an order. It is a sum only right after an answer with a number.</summary>
    internal static bool Orders(string cmd)=>Regex.IsMatch(QuickAnswer.Tidy(cmd),@"^(?:(?:and|then|now|okay|so) )*(?:change|make|turn|put|add|plus|minus|times|square|double|triple|quadruple|halve|round|multiply|divide|subtract|take|knock|split|share)\b",Opt);

    /// <summary>The answer, or the search that has today's rate. Both null when this number doesn't fit, and Missing says what is needed.</summary>
    internal static (string? Answer,PageAnswer? Page,string? Missing) Work(string cmd,string number)
    {
        foreach(string f in Forms(cmd,number)){
            if(Known(f) is string answer)return (answer,null,null);
            if(QuickNumbers.MoneyExchange(f)!=null && PageAnswer.Read(f) is {} page)return (null,page,null);
        }
        // 12 kilometers times 2 is 24 kilometers.
        if(Regex.Match(number,@"^(?<n>[-−]?[\d,.]+) ?(?<u>[°a-z][a-z ]*|°[CF])$",Opt|RegexOptions.IgnoreCase) is {Success:true} m)
            foreach(string f in Forms(cmd,m.Groups["n"].Value))
                if(Known(f) is string bare && !bare.EndsWith("%.") && !bare.Contains("quare"))return (Regex.Replace(bare,@"(?<=\d)(?<e> each| in total)?\.$",(m.Groups["u"].Value[0]=='°'?"":" ")+m.Groups["u"].Value+"${e}.",Opt),null,null);
        return (null,null,Regex.IsMatch(number,@"^[-−]?[\d,.]+$",Opt)?$"{number} of what? Say it with the unit or the currency.":$"I can’t work that out with {number}.");
    }
    const string Coin=@"[$€£]",Digits=@"(?:\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?)";
    /// <summary>The number that an answer of GODVIEW ended with: "15% of 80 is 12." gives 12, "5 miles is 8.05 kilometers." gives 8.05 kilometers.</summary>
    internal static string? Of(string answer)
    {
        var m=Regex.Match(answer,@"(?:\bis|\bare|=|, so) (?:about )?(?<v>[-−]?"+Coin+"?"+Digits+@"(?:°[CF]| (?!in total|each)[A-Za-z][A-Za-z ]{0,30}?)?)(?:,? (?:in total|each|right now|the way Windows counts))?\.$",Opt);
        return m.Success?m.Groups["v"].Value.Replace('−','-'):null;
    }
    /// <summary>The only number in a short piece of text from the screen, with its currency or unit. Null for none, several, a date, a time or a phone number.</summary>
    internal static string? In(string text)
    {
        text=Regex.Replace(text.Trim().Replace('\u00a0',' ').Replace('\u202f',' '),@"\s+"," ");
        if(text.Length is 0 or >160 || Regex.IsMatch(text,@"\d\s?[-/:]\s?\d|\d\.\d+\.|\d{10,}|\+\d|\(\d{3}\)|\d ?%",Opt))return null;
        // "1.234,56" and "12,50" are written so in much of Europe. "1.234" alone could be either, so with a currency nothing is guessed.
        string eu=Regex.Replace(text,@"(?<![\d.,])(?<a>\d{1,3}(?:\.\d{3})+|\d+),(?<b>\d{1,2})(?![\d,.])",x=>x.Groups["a"].Value.Replace(".","")+"."+x.Groups["b"].Value,Opt);
        if(eu==text && Regex.IsMatch(text,@"(?<![\d.,])\d{1,3}\.\d{3}(?![\d])",Opt) && Regex.IsMatch(text,"[$€£]|EUR|USD|GBP",Opt))return null;
        var all=Regex.Matches(eu,@"(?<![\w.,])(?<s>[-−])?(?<c>[$€£]|USD |EUR |GBP |US\$)?\s?(?<n>"+Digits+@")(?![\d])(?<u> ?(?:[$€£]|°[CF]|[A-Za-z]+(?: per hour| an hour| feet| meters)?))?",Opt);
        if(all.Count!=1 || Regex.Matches(eu,@"\d+").Count>Regex.Matches(all[0].Groups["n"].Value,@"\d+").Count)return null;
        // "$1.5M" and "2 billion" are written out. "5k" and "3B" without a currency can be anything.
        if(Regex.Match(eu[(all[0].Groups["n"].Index+all[0].Groups["n"].Length)..],@"^[ -]?(?<k>[kKMmBbT]|bn|mn|mm|mio|mrd|tn|hundred|thousand|million|billion|trillion|lakh|crore)s?(?![\p{L}\p{N}])",Opt|RegexOptions.IgnoreCase) is {Success:true} much){
            string k=much.Groups["k"].Value.ToLowerInvariant(),before=all[0].Groups["c"].Value,rest=eu[(all[0].Groups["n"].Index+all[0].Groups["n"].Length+much.Length)..];
            bool money=before!="" || Regex.IsMatch(rest,@"^\s?(?:[$€£]|(?:EUR|USD|GBP|dollars?|euros?|pounds?)\b)",Opt|RegexOptions.IgnoreCase),meters=!money && much.Groups["k"].Value is "m" or "mm";
            decimal times=k switch{"hundred"=>100,"k" or "thousand"=>1000,"lakh"=>100000,"m" or "mn" or "mm" or "mio" or "million"=>1000000,"crore"=>10000000,"b" or "bn" or "mrd" or "billion"=>1000000000,_=>1000000000000};
            if(!meters){
                if(!money && k.Length<3 || !decimal.TryParse(all[0].Groups["n"].Value,NumberStyles.Number,CultureInfo.InvariantCulture,out decimal small) || small>1000000)return null;
                return In(eu[..all[0].Groups["n"].Index]+(small*times).ToString("#,0.####",CultureInfo.InvariantCulture)+rest);
            }
        }
        var m=all[0];string n=(m.Groups["s"].Success?"-":"")+m.Groups["n"].Value,u=m.Groups["u"].Value.Trim(),c=m.Groups["c"].Value.Trim();
        string coin=(c+"|"+u) switch{"$|" or "US$|" or "USD|"=>"$","€|" or "EUR|"=>"€","£|" or "GBP|"=>"£",_=>c!=""?(c is "$" or "US$" or "USD"?"$":c is "€" or "EUR"?"€":"£"):u is "$" or "USD" or "usd" or "dollars" or "dollar"?"$":u is "€" or "EUR" or "euro" or "euros"?"€":u is "£" or "GBP"?"£":""};
        if(coin!="")return coin+n;
        return u!="" && QuickNumbers.IsUnit(u.ToLowerInvariant())?n+" "+u.ToLowerInvariant():n;
    }
}
