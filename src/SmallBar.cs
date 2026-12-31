using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Decides what the small bar shows beside itself. The caption holds two short
// lines, so a question, a list or a long reply gets a small card instead.
internal static class SmallBar
{
    /// <summary>The person went elsewhere: with a press outside, or with the keyboard to another program than the one Windows left in front.</summary>
    internal static bool LeftMenu(uint first,uint front,bool pressed,uint under,uint own)=>pressed && under!=0 && under!=own || front!=0 && front!=own && front!=first;
    internal const int Caption=98;
    internal static bool Progress(string text)=>text.TrimEnd().EndsWith('…') || text.Contains("…\n");
    // A question near the end is waiting for the person. One early in a long reply is not.
    internal static bool Asks(string text){
        var m=Regex.Match(text.TrimEnd(),@"\?(?=[\s”""')]|$)",RegexOptions.RightToLeft);
        return m.Success && text.TrimEnd().Length-m.Index<=160;
    }
    internal static bool NeedsCard(string text,bool spoken){
        text=text.Trim();
        if(text.Length==0 || Progress(text))return false;
        return text.Contains('\n') || Asks(text) || !spoken && text.Length>Caption;
    }
    internal static int Lifetime(string text,bool spoken){
        text=text.Trim();
        bool brief=text.Length<=Caption && !text.Contains('\n');
        if(Asks(text))return spoken && brief?15000:45000;
        return Math.Clamp(4000+55*text.Length,6000,30000);
    }
}
