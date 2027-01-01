using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal static class CredentialText{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Digit=@"(?:zero|oh|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|\d+)";
    const string Label=@"(?:pass[ -]?(?:word|code|phrase)|pin code|otp|one[ -]?time[ -](?:password|passcode|code|pin)|(?:security|verification|authentication|confirmation|recovery|login|sign[ -]?in|access|backup|auth|2fa|mfa|two[ -]factor)[ _-]code|api[ _-]?key|secret[ _-]?key|(?:access|refresh|auth) token)";
    const string Lead=@"(?:type|enter|paste|copy|dictate|write|insert|put)";
    const string Number=Digit+@"(?:[ \t,.-]+"+Digit+@")*(?!\w|[-.]\w)";
    const string Status=@"(?:broken|wrong|incorrect|invalid|expired|weak|strong|required|hidden|missing|not working)";
    const string Assign=@"(?:[""”']?\s*(?::|=|→|[-–—]|\bis\b|\bwas\b|\breads\b)\s*|[\s,]+(?!(?:box|field|input|button|entry|manager|settings|reset|strength|requirements|is|was|has|must|should|can|to|for|and|or|in|on|please|now)\b))";
    const string Value=@"(?:""[^""\n]+""|“[^”\n]+”|'[^'\n]+'|"+Number+@"|[^\s,;!?]+(?<!\.))";
    static readonly Regex Labeled=new(@"\b"+Label+@"\b"+Assign+@"(?!\[private\]|"+Status+@"\b)(?<secret>"+Value+@")",Opt);
    static readonly Regex Code=new(@"\b(?:pin(?!\s+\d{1,2}\s+(?:tabs?|notes?|items?)\b)|code)\b"+Assign+@"(?<secret>(?:(?=[a-z\d-]*\d)(?=[a-z\d-]*[a-z])[a-z\d-]+|"+Number+@"))\b",Opt);
    static readonly Regex Phrase=new(@"\bpass[ -]?(?:phrase|word)\b"+Assign+@"(?!\[private\]|"+Status+@"\b)(?<secret>\S[^\n,;!?]*?)(?=[.](?:\s|$)|[,;!?\n]|$|\s+(?:and|then|but|for|to|so|please)\s)",Opt);
    static readonly Regex Keys=new(@"(?<secret>(?<![\w-])(?:sk[-_]|pk[-_]|rk[-_]|gh[pousr]_|github_pat_|glpat-|xox[abprs]-|AKIA|AIza|hf_|eyJ)[\w.-]{10,}(?<!\.)|-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?(?:-----END [A-Z ]*PRIVATE KEY-----|\z))|\bBearer\s+(?<secret>[\w./+=-]{8,}(?<!\.))",Opt);
    static readonly Regex Dictation=new(@"\b"+Lead+@"\s+(?<secret>.{1,160}?)\s+(?:into|in|as|for)\s+(?:(?:the|my|your|a)\s+)?(?:"+Label+@"|pin|code)\b",Opt);
    static readonly Regex Bare=new(@"\A\s*(?:"+Lead+@"\s+)?(?<secret>(?:\d[ -]?){3,7}\d|(?:"+Digit+@"[ ,.-]+){2,7}"+Digit+@")[.!?]?\s*\z",Opt);
    static readonly Regex[] Patterns=[Dictation,Phrase,Labeled,Code,Keys];

    internal static bool Contains(string? text)=>Contains(text,false);
    internal static bool Contains(string? text,bool codeFieldFocused){
        if(string.IsNullOrWhiteSpace(text))return false;
        foreach(var pattern in Patterns)if(pattern.IsMatch(text))return true;
        return codeFieldFocused && Bare.IsMatch(text);
    }
    internal static string Redact(string text)=>Redact(text,false);
    internal static string Redact(string text,bool codeFieldFocused){
        if(codeFieldFocused && Bare.IsMatch(text))return Bare.Replace(text,Hide);
        foreach(var pattern in Patterns)text=pattern.Replace(text,Hide);
        return text;
        static string Hide(Match m){
            var part=m.Groups["secret"];
            int offset=part.Index-m.Index;
            return m.Value[..offset]+"[private]"+m.Value[(offset+part.Length)..];
        }
    }
    // Callbacks contain cumulative text. Never publish an unfinished word, or
    // anything from a potential label or dictation until the final check.
    static readonly Regex Hint=new(@"\b(?:"+Label+@"|pin|code|secret|token|bearer|pass|key|api|"+Lead+@"|otp)\b|-----BEGIN\b",Opt);
    internal static string Preview(string partial){
        int end=partial.Length;
        while(end>0 && !char.IsWhiteSpace(partial[end-1]))end--;
        if(end==0)return "";
        string complete=partial[..end].TrimEnd();
        var hint=Hint.Match(complete);
        if(hint.Success)complete=complete[..hint.Index].TrimEnd();
        var key=Keys.Match(complete);
        if(key.Success)complete=complete[..key.Index].TrimEnd();
        return complete;
    }
}
