using System.Text.RegularExpressions;

namespace DrewOrbit;

internal static class PlaybackRisk
{
    // A window can contain unsaved work even if its title has no marker.
    internal static bool Closes(string words){
        var cmd=Regex.Replace(Actions.CommandText(words),@"[\p{Cf}\uFE00-\uFE0F]","");
        if(PersonalIntent.Parse(cmd) is {Question:not null})return false;
        return Regex.IsMatch(cmd,@"(?i)(?:^|\b(?:and|then|click|press|tap|choose|select|hit) (?:the )?)(?:close|quit|exit|shut|dismiss|discard|don['’]?t save|end task|force quit|(?:alt|ctrl|control)[ +\-]+(?:f4|w))\b") ||
            PhraseGuard.Lasting(cmd);
    }
}
