using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// What is never kept for the person: passwords, codes, keys and payment details, by word or by shape. The one rule for
/// everything GODVIEW writes to the disk: facts, lists, reminders, rules, history, taught words, the answer style and look-ups.
/// What may go to an online AI is OnlineShare, which is stricter.
/// </summary>
internal static class SecretRule
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    internal const string Refused="I don’t keep passwords, codes, keys or payment details. Nothing was saved.";
    static bool Is(string text,string rule)=>Regex.IsMatch(text,rule,Opt);
    const string Digit=@"(?:zero|oh|one|two|three|four|five|six|seven|eight|nine|\d)";
    static readonly Regex SecretWords=new(@"\b(?:pass(?:word|code|phrase|wd)s?(?! managers?\b)|pin(?: ?(?:code|number))?(?= (?:is|was|for|to|number|code)\b|:|=)|secrets?(?= (?:is|key|code|token)\b)|(?:api|access|private|secret|encryption|recovery|security|licen[cs]e|product|activation|bitlocker|wi-?fi|ssh|wallet|master) (?:key|code|phrase|token|answer)s?|(?:my|the) key is|(?:auth\w*|bearer|login|refresh|session) tokens?|tokens? is|(?:seed|back-?up|recovery|wallet) (?:phrase|word)s?|maiden name|(?:backup|verification|one[- ]time|two[- ]factor|2fa|otp|door|gate|alarm|safe|lock|entry) (?:code|combination)s?|otp|cvv|cvc|(?:credit|debit|bank|payment|gift) cards?|card (?:number|ending|ends|details)|expir(?:y|ation) date|bank (?:account|details|login)|account number|routing number|sort code|iban|swift code|social security|ssn|passport number|driver'?s? licen[cs]e number|tax id|login (?:is|details)|contrase[nñ]a|clave|mot de passe|passwort|kennwort)\b",Opt);
    // The same words in other languages, without their accents. The first ones also count inside a longer word, such as "Bankpasswort".
    static readonly Regex Elsewhere=new(@"passwort|(?<=[\p{L}_])password(?!s? ?managers?)|kennwort|geheimzahl|zugangscode|losungswort|wachtwoord|losenord|passord|adgangskode|contrasen|mots? de passe|palavra[ -]passe|parola d.ordine|codice segreto|salasana|jelszo|mat khau"+
        @"|парол|κωδικ|パスワード|暗証番号|密码|密碼|口令|비밀번호|암호|पासवर्ड|كلمة (?:ال)?(?:مرور|سر)|סיסמ|\b(?:senha|sifre\w*|hasl[oa]|hesl[oa]|pass ?keys?|pwd|pw)\b|\b(?:wi-?fi|router|hotspot|login|account|e-?mail|phone|laptop|computer|pc|netflix|google|bank) pass(?= (?:is|was)\b|:| ?=| \S*\d)",Opt);
    static string Flat(string text)=>string.Concat(text.Normalize(NormalizationForm.FormD).Where(c=>CharUnicodeInfo.GetUnicodeCategory(c) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.Format)))
        .Replace('ł','l').Replace('ı','i').Normalize(NormalizationForm.FormC);
    // A code, a PIN or a card with its number behind it: "the code for the parcel box is 4482", "pin four four eight two".
    // An area code, an error code or a time is none, and neither is what the number counts.
    const string Number=@"(?:(?:\d[ -]?){3,}(?![\d:.,]|\s*(?:am|pm|a\.m|p\.m|o'?clock|lines?|words?|euros?|dollars?|pounds?|times|percent|%)\b)|"+Digit+@"(?:[ ,-]+"+Digit+@"){2,}\b)";
    static readonly Regex Coded=new(@"(?<!\b(?:area|country|dial(?:ling|ing)?|zip|post|postal|error|status|exit|source|dress|colou?r|stock|product|airport|flight|qr|bar|course|building|morse|hex|promo|discount|coupon|voucher) )\b(?:codes?|combination|combo|(?:pin|unlock(?:s|ing)?)(?=[ :=].*\b(?:is|was|are)\b|.*[:=]|[ \d-]+(?:$|[.,;!?]|(?:for|on|at|to|and)\b)|(?: "+Digit+@"){3,}))(?: |: ?|= ?)(?:(?:.{0,40}? )?(?:is|was|are|=|:) ?(?:now |just )?)?"+Number+
        @"|\b(?:visa|master ?card|amex|american express)\b.{0,30}?(?<!\d)(?!(?:19|20)\d\d(?![ -]?\d))(?:\d[ -]?){4,}|\b(?:type|enter|punch|press|dial|put|key)(?: in)? \d[\d -]{2,8} (?:in|into|on|at) (?:the|my|our) (?:\w+ )?(?:gate|door|keypad|alarm|safe|lock|locker|vault|garage)\b|(?<!\d)(?:\d{4}[ -]){3}\d{4}(?!\d)",Opt);
    static readonly Regex Value=new(@"\d|\b(?:is|zero|one|two|three|four|five|six|seven|eight|nine)\b|[:=]",RegexOptions.CultureInvariant);
    /// <summary>Whether something stands there that could be the secret itself, not only its name.</summary>
    internal static bool Valued(string text)=>Value.IsMatch(text);
    // A chore names the thing and stops there: "change my bank password", "renew the credit card". No word is left that could be the secret.
    static readonly Regex Chore=new(@"^(?:to )?(?:change|reset|update|renew|replace|order|get|find|check|look up|look for|write down|set|set up|cancel|activate|pay|pay off|bring|ask (?:for|about)|think of) (?:(?:my|the|our|a|an|new|old|his|her|their) ){1,3}(?:(?:bank|email|mail|work|school|wi-?fi|router|phone|computer|laptop|pc|netflix|google|apple|microsoft|windows|discord|steam|spotify|amazon|paypal|online|main) ){0,2}"+
        @"(?:passwords?|passcodes?|passphrase|pins?|pin code|(?:credit|debit|bank|gift|payment) cards?|(?:recovery|backup|security|door|gate|alarm|entry) codes?|(?:api|recovery|licen[cs]e|product) keys?)[.!]?$",Opt);
    /// <summary>For the person's own notes that are only kept so they survive a restart. A chore about a password holds none.</summary>
    internal static bool MayKeep(string text)=>!Found(text) || Chore.IsMatch(text.Trim().Replace('\u2019','\''));
    static readonly Regex Name=new(@"^my (?<name>[\p{L}\p{N}][\p{L}\p{N}' -]{0,50}?)(?:'s| is| are)(?: (?:called|named|at|in|located (?:at|in)))? (?<value>\S.*)$",Opt);
    internal static string Key(string text)=>Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
    internal static (string Name,string Value)? Named(string text){
        var m=Name.Match(text.Trim().Replace('\u2019','\''));
        return m.Success?(Key(m.Groups["name"].Value),m.Groups["value"].Value.Trim().Trim('"','\u201c','\u201d')):null;
    }
    internal static bool Found(string text){
        text=text.Replace('\u2019','\'');
        if(SecretWords.IsMatch(text) || Elsewhere.IsMatch(text) || Elsewhere.IsMatch(Flat(text)) || Coded.IsMatch(text) || Is(text,@"-----BEGIN|\b(?:sk|pk|rk|ghp|gho|ghs|github_pat|xox[a-z]|glpat|hf|AKIA|AIza|eyJ)[-_]?[A-Za-z0-9_-]{12,}"))return true;
        if(Is(text,@"\b\d{3}-\d{2}-\d{4}\b|\b[A-Z]{2}\d{2}(?: ?[A-Z0-9]{4}){3,7}(?: ?[A-Z0-9]{1,4})?\b"))return true;
        foreach(Match m in Regex.Matches(text,@"\d(?:[ .-]?\d){12,18}"))
            if(Card(m.Value))return true;
        // "My wifi is hunter2": the word password is often left out.
        if(Is(text,@"\b(?:my|our|the) (?:wi-?fi|router|hotspot) is (?!(?:(?:very|so|too|really|always|often|quite) )?(?:slow|down|fast|broken|bad|good|great|off|on|weak|strong|unstable|out|back|terrible|awful|dead|fine|ok|okay)\.?$)\S|\b(?:unlock|lock ?screen|screen ?lock|swipe) pattern\b"))return true;
        if(Is(text,@"\b(?:my|our|the) (?:[\p{L}'-]+ ){0,2}(?:alarm|safe|gate|door|garage|lock|padlock|locker|vault|keypad|lockbox|combination|sim|social|two[- ]factor|2fa|mfa|authenticator|voicemail)\b[^:]*?\b\d[\d -]{2,}\d?\b(?!:|\s*(?:am|pm|a\.m|p\.m|euros?|dollars?|pounds?|cm|mm|kg|metres|meters|feet)\b)"))return true;
        // "Hunter2 opens my laptop", "the wifi thing is bluehorse7": the word password is missing, and what it is for gives it away.
        const string Mixed=@"(?=[\p{L}\d!?$#&*_-]*\d)(?=[\p{L}\d!?$#&*_-]*\p{L})[\p{L}\d!?$#&*_-]{6,}(?=[\s,;.!?]|$)",Thing=@"(?:laptop|computer|pc|phone|tablet|i ?pad|mac(?:book)?|account|screen|router)";
        if(Is(text,@"(?<!\S)(?:"+Mixed+@"|\d{4,9}) (?:\w+ )?(?:opens|unlocks|gets (?:me )?into|gets you into|logs (?:me )?into) (?:up )?(?:my|our|the|your|his|her|their) |(?<!\S)"+Mixed+@" (?:is|works) (?:for|on) (?:my|our|the) (?:\w+ )?"+Thing+@"\b"))return true;
        if(Is(text,@"\b(?:wi-?fi|wireless|hotspot|router)\b") && Is(text,@"(?<!\S)"+Mixed))return true;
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
