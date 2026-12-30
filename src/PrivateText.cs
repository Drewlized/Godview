using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// The one place that decides what looks private. It works on wording, so it can
// miss an unusual phrase. A wrong guess only costs a question.
internal static class PrivateText{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;

    // Real details, such as a code or an email address. These never go into a
    // search without a review, even when the person asked for the search.
    static readonly Regex Detail=new(
        @"[\w.+-]+@[\w-]+\.\w|\b\w+ at (?:gmail|outlook|hotmail|yahoo|icloud|proton ?mail)\b|\d{6,}|(?<!\d)(?:\d[ -]?){12,18}\d(?!\d)|(?<!\d)\d{3}[ .-]\d{3}[ .-]\d{4}(?!\d)|(?<!\d)\d{3}[ -]\d{2}[ -]\d{4}(?!\d)"+
        @"|\b(?:password|passcode|passphrase|pin(?: code)?|security code|api key|secret key)\b\s*(?:[:=]\s*\S|(?:is\s+)?(?=\S*\d)\S{3,})"+
        @"|\bmy (?:\w+ ){0,3}(?:password|passcode|passphrase|pin(?: code)?|security code) is (?!not\b|wrong\b|incorrect\b|expired\b|weak\b|too\b|being\b)\S",Options);
    // "Password sunshine" is a password. "Password manager" is a subject.
    static readonly Regex Spoken=new(@"(?:\A|\b(?:for|google|search|up|my|the) )(?:password|passcode|passphrase) (?!(?:manag|reset|generat|check|crack|protect|recover|requirement|require|strength|secur|polic|rule|idea|hint|help|tip|example|keep|vault|hash|hygiene|spray|leak|breach|field|book|game|entrop|length|lock|authenticat|storage|safe|not|is|on|for|and|in|from|to|of|with|app|less)\w*)[^\s,.?!]+[\s.?!]*\z",Options);
    // An account word with any number that is not simply a year.
    static readonly Regex Number=new(@"(?<![\w.])(?!(?:19|20)\d\d(?!\d))\d{3,}",Options);
    internal static bool Details(string text)=>Detail.IsMatch(text) || Spoken.IsMatch(text) || Number.IsMatch(text) && Account.IsMatch(text);
    static readonly Regex Account=new(@"\b(?:passwords?|passcodes?|passphrases?|pin(?: code)?|cvv|cvc|(?:credit|debit|bank) cards?|card number|social security|ssn|bank|account|routing|iban|passport|licen[cs]e|insurance|medical|record|patient|member|policy) ?(?:number|no|id)?\b",Options);

    // Words about accounts and secrets. They also keep a request out of task history.
    static readonly Regex Guard=new(@"@|\b(?:passwords?|passcodes?|secrets?|tokens?|(?:credit|debit) cards?|social security|bank|pin code|address|phone number|private|medical)\b",Options);
    internal static bool Mentions(string text)=>Details(text) || Guard.IsMatch(text);

    // Text that should not stay in Windows clipboard history or reach other devices.
    // A key or a code often stands alone, without a word that says what it is.
    static readonly Regex Key=new(@"(?<![\w-])(?:sk|pk|rk|ghp|gho|ghs|github_pat|glpat|xox[abprs]|AKIA|AIza|hf|eyJ)[\w-]{12,}|-----BEGIN [A-Z ]*PRIVATE KEY-----|\A\s*(?=\S*\d)(?=\S*[A-Za-z])(?!\S*(?:://|[\\/]))\S{12,}\s*\z|\A\s*(?!(?:19|20)\d\d\s*\z)(?:\d[ -]?){4,8}\s*\z",RegexOptions.CultureInvariant);
    internal static bool KeepOffClipboardHistory(string text)=>Mentions(text) || Key.IsMatch(text);

    // Subjects that say something about a person: health, law, money and relationships.
    static readonly Regex Topic=new(@"\b(?:"+
        // Health
        @"symptoms?|diagnos\w+|diseases?|disorders?|infections?|cancer|tumou?rs?|hiv|aids|stds|std tests?|stis|herpes|chlamydia|diabet\w+|epilep\w+|lupus|dementia|alzheimer\w*|autis\w+|adhd|bipolar|schizophreni\w+|depress(?:ed|ion)|anxiety|panic attacks?|suicid\w+|self harm|eating disorders?|anorexi\w+|bulimi\w+|therap(?:y|ists?)|psychiatr\w+|counsell?(?:ing|ors?)|"+
        @"medications?|medicines?|antidepressants?|prescriptions?|side effects?|dosages?|overdos\w+|surger(?:y|ies)|clinics?|hospitals?|doctors?|pregnan\w+|abortions?|miscarriages?|fertility|ivf|contracepti\w+|birth control|erectile|menopaus\w+|addict\w*|alcoholi\w+|rehab|withdrawal symptoms?|biops\w+|blood tests?|test results|"+
        // Law
        @"lawyers?|attorneys?|solicitors?|lawsuits?|arrest(?:ed)?|warrants?|bail|probation|criminal records?|expung\w+|immigration|asylum|deport\w+|visa status|restraining orders?|custody|evict\w+|harass\w+|assault\w*|"+
        // Money
        @"bankrupt\w*|debts?|loans?|credit scores?|foreclos\w+|repossess\w+|payday|garnish\w+|salary|salaries|severance|unemploy\w+|food stamps|benefits claim|laid off|"+
        // Relationships and identity
        @"divorc\w+|affairs?|infidelity|cheat(?:ing|ed)? on|(?:cheating|abusive|controlling) (?:husband|wife|partner|boyfriend|girlfriend|spouse)|break ?up with|marriage counsell?\w+|domestic (?:violence|abuse)|abus(?:e|ed|ive)|dating sites?|escorts?|porn\w*|sexual\w*|sex|gay|lesbian|transgender|coming out"+
        @")\b",Options);
    internal static bool Private(string text)=>Mentions(text) || Topic.IsMatch(text);

    // The person asked for a search in so many words.
    static readonly Regex Verb=new(@"(?:^|[,.;:!?]\s*|\b(?:and|then|to|please|you|just|now|so|or|me|also|i|let['’]?s|orbit|maybe|quickly) )(?:search|google|look up|look (?:\S+ ){1,8}?up)\b"+
        @"|\b(?:do|run|try|make) (?:a|an|another|one) (?:\w+ )?search\b|\b(?:on|with|using|use|ask|check|try) google\b",Options);
    static readonly Regex Refused=new(@"\b(?:don['’]?t|do not|never|without|not|stop|instead of|no need to)\b[^,.;!?]{0,30}\b(?:search|google|look)",Options);
    internal static bool AskedToSearch(string request){
        string body=Regex.Replace(Actions.CommandText(request),@"\s+"," ");
        return Verb.IsMatch(body) && !Refused.IsMatch(request);
    }

    // The model chose this search. Ask first when it looks private, unless the
    // person asked for it and the private words are their own, not words the
    // model took from the screen or an earlier turn.
    internal static bool AskFirst(string request,string terms){
        if(!Private(terms))return false;
        return !AskedToSearch(request) || !Guard.Matches(terms).Concat(Topic.Matches(terms)).All(m=>request.Contains(m.Value,StringComparison.OrdinalIgnoreCase));
    }
    internal static string Question(string terms,bool video)=>
        $"“{terms}” looks private, so I haven’t searched for it. Say “search {(video?"YouTube ":"")}for {terms}” if you want me to.";
}
