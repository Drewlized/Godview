using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Decides from program names whether somebody is in a call. Windows has no "in a call"
// sign, so this is a careful guess. It is wrong in these cases:
//  Says call, but it isn't: a game with its voice chat switched on, a browser that takes
//  dictation while it plays a video, or an unknown recorder that plays its own sound back.
//  Misses a call: an unknown call program that plays its sound from a program with another
//  name, a call on a phone or in the room, or a call taken inside a recorder on the list.
internal static class CallRule
{
    // These open the microphone only for a call, a voice message or a test of it. Their
    // sound can come from a helper with another name, so the microphone alone is enough.
    static readonly HashSet<string> callers=[.."discord|discordptb|discordcanary|zoom|ms-teams|teams|slack|skype|webex|ciscocollabhost|atmgr|whatsapp|whatsapp.root|telegram|signal|viber|line|ts3client_win64|teamspeak|mumble|goto|ringcentral|phoneexperiencehost".Split('|')];
    // Recorders, streaming, dictation, voice changers and driver helpers can hold the microphone all day.
    static readonly Regex others=new(@"^(?:drew ?orbit.*|godview.*|obs(?:32|64|-.*| .*)?|streamlabs.*|xsplit.*|twitch ?studio|prism.*|vmix.*|wirecast|camtasia.*|camrec.*|bandicam.*|bdcam.*|sharex|medal.*|outplayed|overwolf.*|gamebar.*|bcastdvr.*|action|mirillis.*|loom|screenrec|audacity|reaper|ableton.*|fl64|fl|cubase.*|soundrec.*|soundrecorder|voicerecorder|"+
        @"nvidia.*|nvcontainer|nvsphelper64|nvbroadcast.*|radeonsoftware|amdrsserv|amdnoise.*|krisp.*|voicemeeter.*|vb-?audio.*|voicemod.*|wavelink.*|elgato.*|streamdeck|goxlr.*|steelseries.*|razer.*|synapse.*|lghub.*|logi.*|corsair.*|icue.*|nahimic.*|rtk.*|realtek.*|waves.*|dolby.*|asus.*|armoury.*|sonic.*|equalizerapo|fxsound|clownfish.*|"+
        @"wispr.*|superwhisper|whisper.*|macwhisper|aqua ?voice|talon|natspeak|dragon.*|dgn.*|voiceaccess|voicetyping.*|textinputhost|speechruntime|sapisvr|speechux.*|cortana|searchhost|copilot|narrator|audiodg|svchost|taskhostw|explorer|systemsettings)$",
        RegexOptions.CultureInvariant);
    static string Plain(string program){
        string name=program.Trim().ToLowerInvariant();
        return name.EndsWith(".exe",StringComparison.Ordinal)?name[..^4]:name;
    }
    /// <summary>Programs with a running microphone, and those with a running output. The second list is
    /// only read when the first one leaves a question.</summary>
    internal static bool InCall(IEnumerable<string> microphone,Func<IEnumerable<string>> output){
        var left=microphone.Select(Plain).Where(n=>n.Length>0 && !others.IsMatch(n)).ToHashSet();
        if(left.Count==0)return false;
        return left.Overlaps(callers) || output().Select(Plain).Any(left.Contains);
    }

    // The sentence itself asks for sound, so it is spoken in a call too.
    static readonly Regex aloud=new(@"(?:^|[,.;:!?]\s*|\b(?:and|then|please|just|you|but|also|godview|orbit)\s+)(?:say|read|speak|tell|answer|reply)\b[^.?!]{0,60}?\b(?:out loud|aloud)\b",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool Aloud(string words)=>aloud.IsMatch(words);

    /// <summary>"Stay quiet during calls" gives true, "you can talk during calls" gives false.</summary>
    internal static bool? Change(string words){
        if(words.TrimEnd().EndsWith('?'))return null;
        string said=Regex.Replace(words.ToLowerInvariant().Replace('’','\''),@"[^\p{L}']+"," ").Trim();
        said=Regex.Replace(said,@"^(?:(?:hey|okay|ok|please|godview|orbit|actually|just) )+| (?:please|again|from now on)$","");
        const string calls=@" (?:during|in|on|while i'?m (?:in|on)|when i'?m (?:in|on)) (?:a |my |the |all )?calls?";
        if(Regex.IsMatch(said,"^(?:you (?:can|may|should) |feel free to |it's (?:ok|okay|fine) to )?(?:talk|speak|speak up)"+calls+"$"))return false;
        if(Regex.IsMatch(said,"^(?:you should )?(?:(?:stay|be|keep) (?:quiet|silent)|(?:don't|do not|never) (?:talk|speak)|(?:only )?answer in text)"+calls+"$"))return true;
        return null;
    }
}

// Remembers when a call was last seen. Without a new sighting it runs out by itself, so a
// short gap doesn't flicker, and readings that keep failing end in speaking as usual.
internal sealed class CallWatch
{
    internal const long Hold=6000;
    long? seen;
    bool told;
    readonly object gate=new();
    bool Within(long now)=>seen is {} at && now-at<Hold;
    internal bool In(long now){lock(gate)return Within(now);}
    /// <summary>Null when Windows gave no answer. True when a call has just begun.</summary>
    internal bool Add(bool? call,long now){
        lock(gate){
            bool before=Within(now);
            if(call==true){seen=now;return !before;}
            // Only a reading ends a call. Time without readings can be the same call.
            if(!before){seen=null;told=false;}
            return false;
        }
    }
    /// <summary>True once in each call.</summary>
    internal bool Tell(){lock(gate){if(told)return false;return told=true;}}
}
