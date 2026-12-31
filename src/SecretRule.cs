using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// What is never kept for the person: passwords, codes, keys and payment details, by word or by shape. These are the
/// words of the rule for remembered facts (PersonalMemory.Secret). With both in the program, one of them calls the other.
/// </summary>
internal static class SecretRule
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    internal const string Refused="I don’t keep passwords, codes, keys or payment details. Nothing was saved.";
    static bool Is(string text,string rule)=>Regex.IsMatch(text,rule,Opt);
    const string Digit=@"(?:zero|oh|one|two|three|four|five|six|seven|eight|nine|\d)";
    static readonly Regex SecretWords=new(@"\b(?:pass(?:word|code|phrase|wd)s?(?! managers?\b)|pin(?: ?(?:code|number))?(?= (?:is|was|for|to|number|code)\b|:|=)|secrets?(?= (?:is|key|code|token)\b)|(?:api|access|private|secret|encryption|recovery|security|licen[cs]e|product|activation|bitlocker|wi-?fi|ssh|wallet|master) (?:key|code|phrase|token|answer)s?|(?:my|the) key is|(?:auth\w*|bearer|login|refresh|session) tokens?|tokens? is|(?:seed|back-?up|recovery|wallet) (?:phrase|word)s?|maiden name|(?:backup|verification|one[- ]time|two[- ]factor|2fa|otp|door|gate|alarm|safe|lock|entry) (?:code|combination)s?|otp|cvv|cvc|(?:credit|debit|bank|payment|gift) cards?|card (?:number|ending|ends|details)|expir(?:y|ation) date|bank (?:account|details|login)|account number|routing number|sort code|iban|swift code|social security|ssn|passport number|driver'?s? licen[cs]e number|tax id|login (?:is|details)|contrase[nñ]a|clave|mot de passe|passwort|kennwort)\b",Opt);
    static readonly Regex Name=new(@"^my (?<name>[\p{L}\p{N}][\p{L}\p{N}' -]{0,50}?)(?:'s| is| are)(?: (?:called|named|at|in|located (?:at|in)))? (?<value>\S.*)$",Opt);
    internal static string Key(string text)=>Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
    internal static (string Name,string Value)? Named(string text){
        var m=Name.Match(text.Trim().Replace('\u2019','\''));
        return m.Success?(Key(m.Groups["name"].Value),m.Groups["value"].Value.Trim().Trim('"','\u201c','\u201d')):null;
    }
    internal static bool Found(string text){
        text=text.Replace('\u2019','\'');
        if(SecretWords.IsMatch(text) || Is(text,@"-----BEGIN|\b(?:sk|pk|rk|ghp|gho|ghs|github_pat|xox[a-z]|glpat|hf|AKIA|AIza|eyJ)[-_]?[A-Za-z0-9_-]{12,}"))return true;
        if(Is(text,@"\b\d{3}-\d{2}-\d{4}\b|\b[A-Z]{2}\d{2}(?: ?[A-Z0-9]{4}){3,7}(?: ?[A-Z0-9]{1,4})?\b"))return true;
        foreach(Match m in Regex.Matches(text,@"\d(?:[ .-]?\d){12,18}"))
            if(Card(m.Value))return true;
        // "My wifi is hunter2": the word password is often left out.
        if(Is(text,@"\b(?:my|our|the) (?:wi-?fi|router|hotspot) is \S|\b(?:unlock|lock ?screen|screen ?lock|swipe) pattern\b"))return true;
        if(Is(text,@"\b(?:my|our|the) (?:[\p{L}'-]+ ){0,2}(?:alarm|safe|gate|door|garage|lock|padlock|locker|vault|keypad|lockbox|combination|sim|social|two[- ]factor|2fa|mfa|authenticator|voicemail)\b[^:]*?\b\d[\d -]{2,}\d?\b(?!:|\s*(?:am|pm|a\.m|p\.m|euros?|dollars?|pounds?|cm|mm|kg|metres|meters|feet)\b)"))return true;
        if(Named(text) is {} named){
            // One word that mixes letters and digits, for a thing that has no such name of its own.
            if(Regex.IsMatch(named.Value,@"^(?=\S*\d)(?=\S*\p{L})[^\s\\/:@.]{6,}$") && !Is(named.Name,@"\b(?:project|folder|file|repo|branch|version|model|flight|train|booking|car|plate|pc|computer|laptop|phone|tablet|monitor|keyboard|room|desk|seat|post ?code|zip|postal|team|app|workspace|username|user name|handle|gamer ?tag|nickname|game|school|class|course|channel|group|band|editor|site|website|character|size)\b"))return true;
            // A bare number, unless it says what it counts.
            if(Regex.IsMatch(named.Value,@"^\d{4,9}\.?$") && !Is(named.Name,@"\b(?:year|birth\w*|born|phone|mobile|number|zip|postal|post ?code|extension|house|room|street|address|budget|graduation|port|apartment|flat|score|goal|weight|height|steps|salary|rent|mileage|target|limit|resolution|size)\b"))return true;
        }
        // Eight or more digits said one by one: "four two four two ...".
        if(Is(text,@"\b"+Digit+@"(?:[ ,.-]+"+Digit+@"\b){7,}"))return true;
        // One long run that mixes letters and digits is a key, not a name or a path.
        return Regex.Matches(text,@"[^\s\\/:.]{20,}").Any(m=>m.Value.Count(char.IsDigit)>=4 && m.Value.Any(char.IsLetter) && m.Value.Count(c=>c is '-' or '_' or ' ')<3);
    }
    static bool Card(string value){
        int sum=0,n=0;
        foreach(char c in value.Where(char.IsAsciiDigit).Reverse()){
            int d=c-'0';
            if(n++%2==1 && (d*=2)>9)d-=9;
            sum+=d;
        }
        return sum%10==0;
    }
}
