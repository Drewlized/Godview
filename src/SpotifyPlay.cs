using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>"Play Imagine Dragons" while Spotify is in front, or "on Spotify": it belongs there and not on YouTube.</summary>
internal static class SpotifyPlay
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex Play=new(@"^(?:(?:hey|ok|okay|so|now|please|just|(?:can|could|would|will) you|i(?: want| need|'d like| would like)(?: you)? to|let me|let's)[, ]+)*(?:play|put on|listen to|hear)(?: me)? (?<x>\S.*?)(?<on> (?:on|in|with|from) (?:the )?spotify(?: app)?)?(?:[, ]+(?:please|now|for me|thanks|thank you))*[.!]?$",Opt),
        // What plays already, a place in a list, a film, a game, or something that Spotify has under the person's own name.
        Else=new(@"^(?:it|this|that|these|those|them|the (?:song|music|track|video|playlist|album)(?! (?:called|named|by|from)\b)|the (?:next|previous|last|first|second|third)|next|previous|music|something|anything|some music|a (?:song|video|game|movie|film|sound|round)|my)\b|\bmy\b|\b(?:youtube|you tube|video|videos|movie|film|trailer|episode|netflix|twitch|soundcloud|game|games|again|on repeat|on shuffle|on loop|louder|quieter|faster|slower|full ?screen|and then|then)\b|[?\n""“”/\\]",Opt),
        Filler=new(@"^(?:the |a |some )?(?:(?:song|songs|music|track|tracks|album|artist|band|playlist)(?: (?:called|named|by|from))? )?|^some ",Opt);
    /// <summary>What to play, or null when it isn't music for Spotify.</summary>
    internal static string? Read(string text,bool front)
    {
        if(text.Length>120 || Intent.IsDiscussion(text) || Play.Match(text.Replace('\u2019','\'').Trim()) is not {Success:true} m || !front && !m.Groups["on"].Success)return null;
        string x=m.Groups["x"].Value.Trim(' ',',','.');
        if(Else.IsMatch(x) || SkillFinder.Private(x))return null;
        x=Filler.Replace(x,"").Trim();
        return x.Length is >=2 and <=80?x:null;
    }
    /// <summary>Music is asked for while Spotify is in front, so the words stay as they are and don't become "on YouTube".</summary>
    internal static bool Here(string text,IntPtr window)=>window!=0 && Read(text,true)!=null && Desktop.ProcessOf(window)=="spotify";
    internal static string Address(string what)=>"spotify:search:"+Uri.EscapeDataString(what);
}

public partial class Popup
{
    /// <summary>
    /// A button that plays exactly this is pressed. Otherwise Spotify's own search opens with those words, and when it then shows one
    /// such button, that one. Which of several songs was meant is the person's choice.
    /// </summary>
    async Task<string?> SpotifyTurn(string q,IntPtr target,CancellationToken token,int traceId)
    {
        bool front=target!=0 && await Task.Run(()=>Desktop.ProcessOf(target),token)=="spotify";
        if(SpotifyPlay.Read(q,front) is not {} what || !front && !await Task.Run(()=>Apps.Has("Spotify"),token))return null;
        async Task<string?> Press(IntPtr window)=>await PressNamed(q,window,token,traceId,new NamedPress(["play "+what],null,""),!Desktop.LastingEffect("play "+what));
        if(front && await Press(target) is {} played)return played;
        Flow(traceId,"spotify search");
        if(Navigate.IsChecked!=true)await Review(q,"Search Spotify for “"+what+"”?","Search",token);
        await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Acting");
        using(Process.Start(new ProcessStartInfo(SpotifyPlay.Address(what)){UseShellExecute=true})){}
        var window=await SkillWindow("spotify",12000,token);
        if(window==0)return "I asked Spotify for “"+what+"”, but its window isn’t in front yet.";
        previous=window;
        // The results come from the internet. A button that was there before the search would have been pressed above.
        for(var clock=Stopwatch.StartNew();clock.ElapsedMilliseconds<5000;await Task.Delay(400,token))
            if(await Press(window) is {} now)return now;
        return "Spotify shows what it found for “"+what+"”. Say “play” and the exact name, or press the one you want.";
    }
}
