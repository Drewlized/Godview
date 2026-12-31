using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>A volume amount: "turn it up to 50", "volume down by 20", "max volume". Plain up, down and mute stay with SoundRequest.</summary>
/// <param name="Share">Percent of what it is now: 50 for "half as loud".</param>
/// <param name="Word">A level said as a word, such as half or max. Without a number it asks before a big step up.</param>
internal sealed record VolumeRequest(int? Level,int Change,int Share=0,bool Word=false)
{
    internal const int Loud=80;
    internal const string Noun="(?:the |my )?(?:(?:computer|windows|system|pc|speaker|master) )?(?:volume|sound|audio)";
    internal static VolumeRequest? Read(string text)
    {
        if(text.Length>90 || text.IndexOfAny(['"','“','”'])>=0 || WindowsControl.OnlyAsks(text))return null;
        // "%" is dropped with the other signs, so 50% reads as 50. "-20" and "2.5" are not guessed at.
        if(Regex.IsMatch(text,@"[-−]\s*\d|\d[.,/]\d"))return null;
        string q=Regex.Replace(WindowsSettings.RequestWords(text),"^(?:(?:can|could|would|will) you|go ahead and|ok|okay|now|orbit|godview) (?:please |just )?","");
        q=Regex.Replace(q," percent(?= |$)","");
        const string noun=Noun;
        const string thing="(?:"+noun+"|it|this|that)";
        const string number="(?<n>[a-z0-9]+(?: [a-z]+)?)";
        int? Number(Match m)=>m.Success?Actions.SpokenNumber(m.Groups["n"].Value) is int n && n<=100?n:-1:null;

        string whole=Regex.Replace(q,"^(?:turn|bring|put|set|make|change|crank|raise|lower|drop|take) ","");
        if(Regex.IsMatch(whole,$"^(?:{noun} )?(?:to |at |on )?(?:the )?(?:max(?:imum)?|full)(?: {noun})?$|^{thing} (?:up )?(?:to |at )?(?:the )?(?:max(?:imum)?|full)(?: volume| blast)?$|^(?:up )?{thing} all the way up$|^(?:{thing} )?up all the way$|^up {thing} all the way$") && Regex.IsMatch(q,"volume|sound|audio|^(?:turn|crank)"))return new(100,0,0,true);
        if(Regex.IsMatch(whole,$"^half(?:way)? {noun}$|^{noun} (?:up |down )?(?:to |at )?(?:half(?:way)?|the middle|50 50)$|^{thing} (?:up |down )(?:to )?half(?:way)?$"))return new(50,0,0,true);
        if(Regex.IsMatch(whole,$"^(?:{noun} )?(?:to |at )?(?:the )?(?:minimum|min|lowest)(?: {noun})?$|^{thing} all the way down$|^down {thing} all the way$|^{thing} down all the way$") && Regex.IsMatch(q,"volume|sound|audio|^turn"))return new(0,0);

        // "To" is a level. "By" is a step.
        var level=Regex.Match(q,$"^(?:(?:turn|bring|crank|put|raise|lower|drop|take) )(?:up |down )?{thing}(?: up| down)? to {number}$|^{noun} (?:up|down) to {number}$");
        if(level.Success)return Number(level) is >=0 and int n?new(n,0):null;
        var step=Regex.Match(q,$"^(?:(?<verb>turn|bring|crank|raise|increase|lower|decrease|reduce|drop) )?(?:(?<way>up|down) )?{thing}(?: (?<way>up|down))? by {number}$");
        if(step.Success && Number(step) is >0 and int by && (step.Groups["way"].Success || step.Groups["verb"].Success)){
            string way=step.Groups["way"].Success?step.Groups["way"].Value:step.Groups["verb"].Value is "raise" or "increase"?"up":step.Groups["verb"].Value is "lower" or "decrease" or "reduce" or "drop"?"down":"";
            return way==""?null:new(null,way=="up"?by:-by);
        }
        var lots=Regex.Match(q,$"^(?:turn|crank) (?:{thing} (?<way>up|down)|(?<way>up|down) {thing}) (?:a lot|way more|much more)$|^{noun} (?<way>up|down) a lot$");
        if(lots.Success)return new(null,lots.Groups["way"].Value=="up"?HowMuch.Lot:-HowMuch.Lot);
        // "A lot louder", "way quieter", "half as loud". A bit is the ordinary step, so it stays with SoundRequest.
        if(HowMuch.Share(q,noun,"loud") is >0 and int share)return new(null,0,share);
        var (rest,size)=HowMuch.Take(q);
        if(size==HowMuch.Size.Lot && HowMuch.Way(rest,noun,"louder","quieter|softer",true) is not 0 and int far)return new(null,far*HowMuch.Lot);
        // Loud levels have a fixed phrase already, but it had no way to ask.
        if(SoundRequest.Resolve(text) is {} known && Regex.Match(known,"^set volume to (\\d+)%$") is {Success:true} set && int.Parse(set.Groups[1].Value) is >=Loud and <=100 and int high)return new(high,0);
        return null;
    }
    internal int Target(int now)=>Level??(Share>0?Math.Clamp(now*Share/100,0,Math.Min(100,now+HowMuch.Lot)):Math.Clamp(now+Change,0,100));
    /// <summary>A step up to a loud level asks, and so does a big step up that was said without a number.</summary>
    internal string? Question(int now)=>Target(now)>=Loud && Target(now)>now?$"The volume is {now}%. Set it to {Target(now)}%? That can be loud.":
        Word && Target(now)>now+HowMuch.Lot?$"The volume is {now}%. Set it to {Target(now)}%?":null;
}
