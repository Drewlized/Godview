using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Everything here is pure: words, rules and numbers. It needs no window and no other file, so it is tested anywhere.

/// <summary>The pace of a way of editing: pauses longer than Quiet seconds go, and Keep seconds stay on each side of them. Titles, zooms and music are in EditLook.</summary>
internal sealed record CutStyle(string Id,double Quiet,double Keep);

internal static class CutStyles
{
    internal static readonly CutStyle[] All=[new("plain",.7,.15),new("punchy",.35,.08),new("hype",.25,.05),new("calm",1.5,.4),new("lesson",.8,.2)];
    internal static CutStyle Find(string id)=>All.First(s=>s.Id==id);
}

/// <summary>Reads a wish about the pace of a video: "cut the silences", "make it punchier".</summary>
internal static class CutWords
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string It="(?:it|this|that|(?:the|this|that|my) (?:whole |entire )?(?:video|clip|edit|cut|footage|timeline|recording|project|thing))";
    const string Pause="(?:silences?|silent (?:parts?|bits?|moments?)|pauses?|dead air|dead space|quiet (?:parts?|bits?|moments?)|empty (?:parts?|bits?)|awkward (?:pauses?|silences?)|(?:gaps?|parts?|bits?) where (?:nobody|no one|no body|noone) (?:talks|speaks|is talking|is speaking|says anything))";
    const string More="(?:(?:a (?:little|bit|lot|little bit)|much|way|far|even|some|more) )*";
    static readonly Regex Lead=new(@"^(?:(?:hey|ok|okay|so|um+|uh+|please|just|now|then|and|godview|orbit|can you|could you|would you|will you|i want you to|i need you to|i want to|i'd like you to|let's|go ahead and)[,\s]+)+",Opt);
    static readonly Regex Tail=new(@"(?:[,\s]+(?:please|for me|thanks|thank you|now|right now|automatically|again))+$",Opt);
    static readonly Regex Cut=new($"^(?:cut(?: out)?|remove|delete|take out|trim(?: out)?|get rid of|clear(?: out)?|strip(?: out)?|lose|drop|edit out|chop out) (?:all )?(?:of )?(?:the |those |these |my |any |every |its )?(?:(?:long|longer|boring|big) )?{Pause}(?: (?:out )?(?:of|from|in) {It})?$",Opt);
    static readonly Regex Tight=new($"^(?:tighten {It}(?: up)?|tighten up {It}|(?:make|get) {It} tighter)$",Opt);
    static readonly (string Id,Regex Say)[] looks=new (string,string)[]{
        ("punchy","punch(?:y|ier)|snapp(?:y|ier)|tighter and punchier|less boring|more engaging|fast(?:er)?[- ]paced"),
        ("hype","hyped?|more hype|energetic|high[- ]energy|(?:more )?intense|crazier"),
        ("calm","calm(?:er)?|relax(?:ed|ing)|chill(?:er)?|slow(?:er)?[- ]paced|cinematic"),
        ("lesson","like a (?:tutorial|lesson|how[- ]to)|clearer for (?:beginners|learning)|easier to follow"),
    }.Select(l=>(l.Item1,new Regex($"^(?:make|get|edit|cut|turn) {It} (?:to be |look |feel |so it's )?{More}(?:{l.Item2})$",Opt))).ToArray();

    /// <summary>Null for anything else, also for two jobs in one sentence and for talk. The caller has to know which video is meant.</summary>
    internal static CutStyle? Read(string request)
    {
        if(string.IsNullOrWhiteSpace(request) || request.Length>200)return null;
        string q=request.Replace('’','\'').Trim();
        if(q.EndsWith('?') && !Regex.IsMatch(q,@"^(?:\W*(?:hey|ok|okay|please|godview)\W+)*(?:can|could|would|will) you\b",Opt))return null;
        q=q.TrimEnd('.','!','?',' ');
        q=Tail.Replace(Lead.Replace(q,""),"");
        q=Regex.Replace(q,@"\s+"," ");
        if(Cut.IsMatch(q) || Tight.IsMatch(q))return CutStyles.Find("plain");
        foreach(var (id,say) in looks)if(say.IsMatch(q))return CutStyles.Find(id);
        return null;
    }
}

/// <summary>Finds where nobody talks. The level is measured from the recording itself, so a quiet microphone works too.</summary>
internal static class CutPauses
{
    internal const int Rate=16000,Step=Rate/50;
    /// <summary>Seconds in the sound. Null when speech and background can't be told apart, such as under loud music.</summary>
    internal static List<(double From,double To)>? Find(ReadOnlySpan<float> sound,double quiet)
    {
        int n=sound.Length/Step;
        var found=new List<(double,double)>();
        if(n<25)return found;
        var level=new double[n];
        for(int i=0;i<n;i++){
            double sum=0;
            foreach(float s in sound.Slice(i*Step,Step))sum+=s*s;
            level[i]=Math.Max(-70,10*Math.Log10(sum/Step+1e-12));
        }
        var sorted=level.Order().ToArray();
        double floor=sorted[n/50],speech=sorted[n*9/10];
        // Soft words lie up to about 20 dB under loud ones. What is louder than that may be a word.
        double line=Math.Min(floor+.4*(speech-floor),speech-20);
        if(speech<-60 || line<floor+3)return null;
        for(int i=0;i<n;){
            if(level[i]>=line){i++;continue;}
            int from=i;while(i<n && level[i]<line)i++;
            if((i-from)*.02>=quiet)found.Add((from*.02,i==n?sound.Length/(double)Rate:i*.02));
        }
        return found;
    }
}

/// <summary>One clip, in seconds. From and To are in its file.</summary>
internal sealed record CutClip(string File,double Start,double End,double From,double To,bool Sound)
{
    internal double Speed=>(To-From)/(End-Start);
}
/// <summary>One part to take out, in frames of the timeline. Left: it is the beginning of its clip. Right: it is the end of it.</summary>
internal sealed record CutPart(int From,int To,bool Left,bool Right){internal int Length=>To-From;}

internal static class CutPlan
{
    /// <summary>
    /// The parts to take out, first one first. A clip without any speech pauses stays, and so does one that is silent from end
    /// to end: it is there for its picture.
    /// </summary>
    internal static List<CutPart> Cuts(IEnumerable<CutClip> clips,Func<string,IReadOnlyList<(double From,double To)>?> pauses,CutStyle style,double fps)
    {
        var cuts=new List<CutPart>();
        foreach(var c in clips){
            if(!c.Sound || pauses(c.File) is not {} quiet)continue;
            int start=(int)Math.Round(c.Start*fps),end=(int)Math.Round(c.End*fps);
            foreach(var (f,t) in quiet){
                double from=Math.Max(f,c.From),to=Math.Min(t,c.To);
                bool left=from<=c.From+.001,right=to>=c.To-.001;
                if(left && right)continue;
                // A pause that began before the clip did is only as long as what is heard of it.
                if((to-from)/c.Speed<style.Quiet)continue;
                int a=left?start:(int)Math.Ceiling((c.Start+(from-c.From)/c.Speed+style.Keep)*fps-.001);
                int b=right?end:(int)Math.Floor((c.Start+(to-c.From)/c.Speed-style.Keep)*fps+.001);
                // Fewer than three frames can't be seen or heard.
                if(b-a>=3 && a>=start && b<=end)cuts.Add(new(a,b,left,right));
            }
        }
        return cuts.OrderBy(c=>c.From).ToList();
    }
}
