using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Opens a named app while the person is still talking. The person chose this on 2026-12-30.
// Opening an app is the only early step. Clicks, typing, closing and everything else wait
// for the complete sentence.
internal static class EarlyLaunch
{
    // How long the words must stay the same before a bare "open X" counts as said.
    internal const int Settle=650;
    static readonly Regex Request=new(@"^(?:open(?: up)?|launch|start(?: up)?|bring up|pull up) (?:my |the )?(?<name>.+?)(?: please)?(?<more>,? (?:and|then)\b.*)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex Doubt=new(@"\b(?:not|don.?t|do not|never|no|nope|without|except|unless|instead|actually|wait|hold on|sorry|oops|rather|i mean|i meant|scratch that|or|if|when|whenever|after|before|until|once|later|tomorrow|tonight|every|at \w+|in (?:a|an|one|two|three|five|ten|\d+))\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    /// <param name="exact">The installed app with exactly this name, or null.</param>
    /// <param name="longer">Another app's name starts with these words.</param>
    internal static (string App,string Said)? App(string words,bool settled,Func<string,string?> exact,Func<string,bool> longer)
    {
        string text=Actions.CommandText(words).Trim().TrimEnd('.','!','?',',',' ');
        if(text.Length>160 || Intent.IsDiscussion(words) || Doubt.IsMatch(text))return null;
        var match=Request.Match(text);
        if(!match.Success)return null;
        string name=match.Groups["name"].Value.Trim(' ',',');
        if(!match.Groups["more"].Success && (!settled || longer(name)))return null;
        return exact(name) is string app?(app,name):null;
    }
    // Live words arrive as "NOTE PAD" or "NOTE PAD PLUS PLUS". Spaces and marks do not make another name.
    internal static string Letters(string s)=>
        Regex.Replace(Regex.Replace(s.ToLowerInvariant().Replace("+"," plus ").Replace("#"," sharp ").Replace("."," dot "),@"\bdot\s*$",""),@"[^\p{L}\p{N}]+","");
    // The finished sentence still asks for the app that was opened, and nothing longer such as Paint.NET.
    internal static bool Kept(string finished,string app,string said)
    {
        string text=Actions.CommandText(finished).Trim().TrimEnd('.','!','?',',',' ');
        if(Intent.IsDiscussion(finished) || !Request.IsMatch(text))return false;
        foreach(string sentence in Regex.Split(text,@"(?<=[.!?;])\s+"))
            // Several requests in one sentence: each may name the app.
            foreach(string part in Regex.Split(sentence,@"(?<=,)\s+|\s+(?=(?:and|then|if it (?:isn.?t|is not))\b)",RegexOptions.IgnoreCase))
            {
                var match=Request.Match(part.Trim().TrimEnd('.','!','?',',',' '));
                if(match.Success && Letters(match.Groups["name"].Value) is {Length:>0} name && (name==Letters(app) || name==Letters(said)) && !Later.IsMatch(sentence))
                    return true;
            }
        return false;
    }
    // Asking for later is not asking for now. "And then" is.
    static readonly Regex Later=new(@"\b(?:when|whenever|after|before|until|once|later|tomorrow|tonight|every|unless|or)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
}
