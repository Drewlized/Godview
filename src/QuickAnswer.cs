using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Short everyday questions with one certain answer. No AI model, no internet. A question that isn't fully
/// understood gives null and keeps its existing route.
/// </summary>
internal static class QuickAnswer
{
    const RegexOptions Opt=RegexOptions.CultureInvariant;
    internal static string? Read(string cmd,DateTime utc,TimeZoneInfo here,CultureInfo shown)
    {
        if(cmd.Length is 0 or >160 || cmd.IndexOfAny(['\n','\r'])>=0)return null;
        cmd=Tidy(cmd);
        return QuickDates.Read(cmd,utc,here,shown)??QuickNumbers.Convert(QuickSums.Reworded(cmd))??QuickSums.Read(cmd)??QuickNumbers.Calculate(cmd)??WordMeanings.Spell(cmd)??WordMeanings.Read(cmd);
    }
    /// <summary>The question without the words around it: "hey, could you please tell me what's 5 plus 5" is "what's 5 plus 5".</summary>
    internal static string Tidy(string cmd)
    {
        string s=Regex.Replace(cmd.Trim().ToLowerInvariant().Replace('’','\''),@"\s+"," ");
        // "U. S. D." and "g.m.t." as they are sometimes written down.
        s=Regex.Replace(s,@"\b(?:[a-z]\. ?){2,4}(?=\W|$)",m=>Regex.IsMatch(m.Value,@"^[ap]\. ?m\.",Opt)?m.Value:m.Value.Replace(".","").Replace(" ","")+" ",Opt).Replace("  "," ").Trim();
        s=Regex.Replace(s,@"[?!.\s]+$","",Opt);
        s=Regex.Replace(s,@"\b(what|how|when|who|where)s\b","$1's",Opt);
        // Another rule may have taken the apostrophe out: "today s date".
        s=Regex.Replace(s,@"(?<=[a-z]{2}) s\b","'s",Opt);
        for(int i=0;i<6;i++){
            string next=Regex.Replace(s,@"^(?:hey|hi|okay|ok|so|well|um+|uh+|please|quick question|(?:can|could|would|will) you(?: please)?(?: help me)?|tell me|let me know|do you know|show me|give me|get me|get|display|find out|find|look up|i(?:'d| would) like to know|i (?:want|need) to know|i'm wondering|i wonder)[, ]+(?=\S)","",Opt);
            next=Regex.Replace(next,@"(?:,? (?:please|thanks|thank you|for me|real quick|if you can))$","",Opt);
            if(next==s)break;
            s=next;
        }
        return s;
    }
    /// <summary>What this PC must be asked: "battery", "charging", "space" or "space D", or null.</summary>
    internal static string? Machine(string cmd)
    {
        string s=Tidy(cmd);
        if(s.Length>90)return null;
        const string own="(?:the |my |this )?(?:laptop|computer|pc|machine)(?:'s)?";
        if(Regex.IsMatch(s,@"^(?:(?:can you )?(?:tell me |check |show me |read )?(?:how much (?:battery|charge|power)(?: life| power)?(?: is left| do i have(?: left)?| have i got(?: left)?| is there| left| does "+own+@" have(?: left)?| do i still have)?(?: (?:on|in) "+own+@")?|(?:what's |what is |how's |how is )?(?:the |my |"+own+@" )?battery(?: level| percentage| percent| life| status| charge| at)*(?: (?:on|of) "+own+@")?(?: left)?|how (?:full|charged) is (?:the |my |"+own+@" )?(?:battery|"+own+@")|how long (?:will|does) (?:the |my |"+own+@" )?battery last|(?:is )?(?:the |my |"+own+@" )?battery (?:low|full|okay|ok|dying)))$",Opt))
            return s is "battery" or "my battery" or "the battery" or "power"?(s.Contains("battery")?"battery":null):"battery";
        if(Regex.IsMatch(s,@"^(?:am i|is (?:it|"+own+@"|the battery|my battery)) (?:still )?(?:charging|plugged in|charged)$",Opt))return "charging";
        var m=Regex.Match(s,@"^(?:(?:can you )?(?:tell me |check |show me )?(?:how much (?:free |available |empty )?(?:disk |storage |hard drive |drive |ssd |hard disk )?(?:space|storage|room)(?: (?:is|do i have|have i got|is there|does "+own+@" have|do i still have))?(?: (?:left|free|available|remaining))?|how full is (?=\S)|(?:what's |what is )?(?:my |the )?(?:free|available|remaining) (?:disk |storage |hard drive |drive )?(?:space|storage)|(?:my |the )?(?:disk|storage|hard drive) space(?: left)?|(?:am i|is "+own+@") (?:running )?(?:low on|out of) (?:disk |storage |hard drive )?(?:space|storage)))(?: ?(?:on |in )?(?:"+own+@"|(?:the |my )?(?:(?:hard |main |disk )?(?:drive|disk)|ssd|storage)|(?:the |my )?(?<d>[a-z])(?:[ :-]*(?:drive|disk))?|(?:the |my )?(?:drive|disk) (?<d>[a-z])))?$",Opt);
        if(!m.Success || s is "disk space" or "how much space" or "how much room")return s=="disk space"?"space":null;
        return m.Groups["d"].Success?"space "+m.Groups["d"].Value.ToUpperInvariant():"space";
    }
    /// <summary>All that can be answered without a model, so nothing is prepared for it while the person still talks.</summary>
    internal static bool Knows(string cmd)=>Read(cmd,DateTime.UtcNow,TimeZoneInfo.Utc,CultureInfo.InvariantCulture)!=null || Machine(cmd)!=null || ThatNumber.Asks(cmd) || PageAnswer.Read(cmd)!=null || CalendarAnswer.Read(cmd)!=null || ListAsk.Read(cmd)!=null || QuickPc.Read(cmd)!=null || QuickPage.Read(cmd,DateTime.Now)!=null;

    internal static string Battery(string asked,bool present,float level,bool plugged,int secondsLeft)
    {
        if(!present)return "This PC has no battery.";
        string at=$"The battery is at {Math.Round(level*100):0}%";
        if(asked=="charging")return plugged?level>=.995?"Yes, and the battery is full.":$"Yes, it’s plugged in. {at}.":$"No, it isn’t plugged in. {at}.";
        if(plugged)return at+(level>=.995?".":" and plugged in.");
        if(secondsLeft<=0)return at+".";
        int h=secondsLeft/3600,m=secondsLeft%3600/60;
        return $"{at}, about {(h>0?h+(h==1?" hour":" hours")+(m>4?$" and {m} minutes":""):m+" minutes")} left.";
    }
    internal static string Space(string drive,long free,long total)
    {
        string Size(double b)=>b>=1099511627776?(b/1099511627776).ToString("0.#",CultureInfo.InvariantCulture)+" TB":b>=10737418240?(b/1073741824).ToString("0",CultureInfo.InvariantCulture)+" GB":b>=1073741824?(b/1073741824).ToString("0.#",CultureInfo.InvariantCulture)+" GB":(b/1048576).ToString("0",CultureInfo.InvariantCulture)+" MB";
        return $"Drive {drive} has {Size(free)} free of {Size(total)}"+(free<total*.1?", so it’s nearly full.":".");
    }
}
