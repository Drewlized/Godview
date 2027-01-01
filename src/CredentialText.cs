using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Whole messages only. Never keep a matched prefix, suffix or a fragment for replay.
internal static class CredentialText{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Digit=@"(?:zero|oh|one|two|three|four|five|six|seven|eight|nine|\d)";
    const string Label=@"(?:pass[\s-]?(?:word|code|phrase)|pin code|otp|one[ -]?time[ -]?pass(?:word|code)|one[ -]?time (?:password|passcode|code|pin)|(?:security|verification|authentication|confirmation|recovery|login|sign[ -]?in|access|backup|auth|2fa|mfa|two[ -]factor)[ _-]code|api[ _-]?key|secret[ _-]?key|(?:access|refresh|auth) token)";
    static readonly Regex Labeled=new(@"\b"+Label+@"\b(?:[""”']?\s*(?::|=|→|[-–—]|\bis\b|\bwas\b|\breads\b)\s*(?!(?:wrong|incorrect|invalid|expired|weak|strong|required|hidden|missing|not working)\b)\S|[\s,]+(?!(?:box|field|input|button|entry|manager|settings|reset|strength|requirements|incorrect|wrong|is|was|has|must|should|can|to|for|and|or|in|on|please|now)\b)\S+)",Opt);
    static readonly Regex Codes=new(@"\b(?:code|pin|otp|passcode|type|enter|dictate|paste|copy|say|repeat|read|write|send|text|insert|put|use|digits?)\b(?:\s+(?:is|out|aloud|me|the|in|back|it|this|my|number|please))?[\s:=,]+(?:"+Digit+@"[\s,.-]*){4,8}(?!\w)",Opt);
    static readonly Regex Standalone=new(@"\A\s*(?:"+Digit+@"[\s,.-]*){4,8}[!?]?\s*\z|\b(?:pin|code|otp)\s*(?:is|:|=)\s*(?:\d|"+Digit+@"\b)|(?<![\w.])\d{6,8}(?!\w|\.\d)|\b(?:pin|otp|code)\s*(?:is|:|=)\s*[a-z\d-]*\d[a-z\d-]*\b",Opt);
    static readonly Regex Keys=new(@"(?<![\w-])(?:sk[-_]|pk[-_]|rk[-_]|gh[pousr]_|github_pat_|glpat-|xox[abprs]-|AKIA|AIza|hf_|eyJ)[\w.-]{10,}|-----BEGIN [A-Z ]*PRIVATE KEY-----|\bBearer\s+[\w./+=-]{8,}",Opt);
    static readonly Regex Dictation=new(@"\b(?:type|enter|paste|copy|dictate|write|insert|put)\b.{1,160}\b(?:into|in|as|for)\s+(?:(?:the|my|your|a)\s+)?"+Label+@"\b",Opt);
    static readonly Regex EmbeddedCode=new(@"\b(?:the|your|my|our) (?:pin|code)\b\s*(?:is|was|:|=)\s*(?!wrong\b|incorrect\b|expired\b|invalid\b|not working\b)\S|(?:\A|[\r\n])\s*(?:"+Digit+@"[ ,.-]*){4,8}\s*(?=$|[\r\n])",Opt);
    internal static bool Contains(string? text){
        if(string.IsNullOrWhiteSpace(text))return false;
        return Standalone.IsMatch(text) || EmbeddedCode.IsMatch(text) || Labeled.IsMatch(text) || Keys.IsMatch(text) || Codes.IsMatch(text) || Dictation.IsMatch(text);
    }
    // Model callbacks supply the entire answer so far. Publish only through a sentence
    // boundary with lookahead. Keep ambiguous labels and digit runs until final review.
    static readonly Regex End=new(@"[.!?。！？](?=\s+\S)",RegexOptions.RightToLeft);
    static readonly Regex Hint=new(@"\b(?:"+Label+@"|pin|code|secret|token|bearer|pass|key|digits?)\b|\d{3}|(?:"+Digit+@"[ ,.-]+){2}",Opt);
    internal static string Preview(string partial){
        var boundary=End.Match(partial);
        if(!boundary.Success)return "";
        string complete=partial[..(boundary.Index+1)];
        return Hint.IsMatch(complete) || Contains(complete)?"":complete;
    }
    internal static string Redact(string text)=>Contains(text)?"[private]":text;
}
