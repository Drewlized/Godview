using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Decides what looks private enough to stay out of Windows' clipboard history.
// It works on wording, so it can miss an unusual phrase. Searches keep their own rules.
internal static class PrivateText{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;

    // Real details, such as a code or an email address.
    static readonly Regex Detail=new(
        @"[\w.+-]+@[\w-]+\.\w|\b\w+ at (?:gmail|outlook|hotmail|yahoo|icloud|proton ?mail)\b|\d{6,}|(?<!\d)(?:\d[ -]?){12,18}\d(?!\d)|(?<!\d)\d{3}[ .-]\d{3}[ .-]\d{4}(?!\d)|(?<!\d)\d{3}[ -]\d{2}[ -]\d{4}(?!\d)"+
        @"|\b(?:password|passcode|passphrase|pin(?: code)?|security code|api key|secret key)\b\s*(?:[:=]\s*\S|(?:is\s+)?(?=\S*\d)\S{3,})"+
        @"|\bmy (?:\w+ ){0,3}(?:password|passcode|passphrase|pin(?: code)?|security code) is (?!not\b|wrong\b|incorrect\b|expired\b|weak\b|too\b|being\b)\S",Options);
    internal static bool Details(string text)=>Detail.IsMatch(text);

    // Words about accounts and secrets.
    static readonly Regex Guard=new(@"@|\b(?:passwords?|passcodes?|secrets?|tokens?|(?:credit|debit) cards?|social security|bank|pin code|address|phone number|private|medical)\b",Options);
    internal static bool Mentions(string text)=>Details(text) || Guard.IsMatch(text);

    // Text that should not stay in Windows clipboard history or reach other devices.
    // A key or a code often stands alone, without a word that says what it is.
    static readonly Regex Key=new(@"(?<![\w-])(?:sk|pk|rk|ghp|gho|ghs|github_pat|glpat|xox[abprs]|AKIA|AIza|hf|eyJ)[\w-]{12,}|-----BEGIN [A-Z ]*PRIVATE KEY-----|\A\s*(?=\S*\d)(?=\S*[A-Za-z])(?!\S*(?:://|[\\/]))\S{12,}\s*\z|\A\s*(?!(?:19|20)\d\d\s*\z)(?:\d[ -]?){4,8}\s*\z",RegexOptions.CultureInvariant);
    internal static bool KeepOffClipboardHistory(string text)=>Mentions(text) || Key.IsMatch(text);
}
