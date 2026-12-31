using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>What was asked about one setting. On for a switch, Value for a choice, a look or a number, Step for up and down.</summary>
internal sealed record OwnAsk(SettingRow Row,bool? On=null,string? Value=null,double? Number=null,int Step=0,bool Play=false,bool Next=false);

/// <summary>Reads "turn off the moving glow", "set the talking speed to 1.2" or "change the opening to the rings" from the
/// rows of the settings panel, so everything on it also works in words. It only reads, and the whole request must match.</summary>
internal static class OwnWords
{
    const string The="(?:(?:the|your|my|godviews?|a|an) )*";
    internal static string Plain(string text)=>Regex.Replace(Regex.Replace(text.ToLowerInvariant().Replace("’","").Replace("'","").Replace("×","").Replace("ö","o"),@"[^\p{L}\p{N}. ]+"," "),@"\s+"," ").Trim(' ','.');
    internal static string Names(string name,string words)=>"(?:"+(words==""?"":words+"|")+Regex.Escape(Plain(name)).Replace(@"\ "," ")+")";
    static bool Is(string q,string form,out Match m){m=Regex.Match(q,"^(?:"+form+")$",RegexOptions.CultureInvariant);return m.Success;}

    internal static OwnAsk? Read(string text,IEnumerable<SettingRow> rows){
        if(text.Length>110 || text.IndexOfAny(['"','“','”'])>=0 || Regex.IsMatch(text,@"[-−]\s*\d"))return null;
        string q=Regex.Replace(Plain(text),"^(?:(?:hey|ok|okay|now|so|and|but|well|godview|orbit|can you|could you|would you|will you|i want you to|i need you to|id like you to|id like to|i want to|try to|go ahead and|please|just) )+","");
        q=Regex.Replace(q,"(?: (?:please|for me|now|again|from now on))+$","");
        foreach(var words in rows.OfType<WordsRow>()){
            // What is written there keeps its capitals, so this one reads the text itself.
            string field="(?:"+Names(words.Name,words.Words)+"|answer instructions?)";
            if(Regex.Match(text.Trim(),$@"^(?:please )?(?:set|change) {The}{field} to:? (?<v>.+)$",RegexOptions.IgnoreCase) is {Success:true} said && said.Groups["v"].Value.Trim() is {Length:>2} v && v.Length<=words.Longest)return new(words,Value:v);
            if(Is(q,$"(?:clear|empty|reset) {The}{field}",out _))return new(words,Value:"");
        }
        if(SettingWays.Elsewhere(q))return null;
        var found=SettingWays.About(q)?[]:rows.Select(r=>One(q,r)).OfType<OwnAsk>().ToArray();
        return found.Length==1?found[0]:found.Length==0?SettingWays.Read(q,rows as IReadOnlyList<SettingRow>??rows.ToArray()):null; // Two settings that fit are not guessed at.
    }
    static OwnAsk? One(string q,SettingRow row){
        if(row is PicksRow p)return p.Picks.OwnVoice?null:Pick(q,p);
        string name=The+Names(row.Name,row.Words);
        Match m;
        switch(row){
            case SwitchRow:
                if(Is(q,$"(?:turn|switch) on {name}|(?:turn|switch) {name}(?: back)? on|(?:enable|activate|allow) {name}",out m))return new(row,true);
                if(Is(q,$"(?:turn|switch) off {name}|(?:turn|switch) {name}(?: back)? off|(?:disable|deactivate) {name}",out m))return new(row,false);
                return null;
            case ButtonRow b:
                // Names such as "Hide Godview" are already what people say.
                if(Regex.IsMatch(b.Name,"^(?:Hear|Test|Hide|Quit) ") && Is(q,Regex.Escape(Plain(b.Name)).Replace(@"\ "," "),out m))return new(row);
                return Is(q,$"(?:open|show|show me|start|run|play|check|check for|let me hear|hear|look for|take me to) {name}",out m)?new(row):null;
            case ChoiceRow c:{
                string options="(?<v>"+string.Join("|",c.Options.Select(o=>Regex.Escape(Plain(o))))+")";
                if(!Is(q,$"(?:set|change|switch|make|put|turn) {name}(?: to)? {options}|use {options} {name}",out m))return null;
                return new(row,Value:c.Options.First(o=>Plain(o)==m.Groups["v"].Value));
            }
            case SliderRow s:{
                if(Is(q,$"(?:turn|bring|move) up {name}|(?:turn|bring|move) {name} up|(?:raise|increase) {name}|make {name} (?:higher|bigger|faster|larger|louder)",out m))return new(row,Step:1);
                if(Is(q,$"(?:turn|bring|move) down {name}|(?:turn|bring|move) {name} down|(?:lower|reduce|decrease) {name}|make {name} (?:lower|smaller|slower|quieter)",out m))return new(row,Step:-1);
                if(!Is(q,$"(?:set|change|turn|put|make) {name} (?:up |down )?(?:to |at )?(?<v>[a-z0-9. ]+?)(?: percent| times)?",out m))return null;
                string said=m.Groups["v"].Value;
                // The words on the panel itself, such as "Big".
                for(double v=s.Least;v<=s.Most+s.Step/2;v+=s.Step)if(Plain(s.Say(v))==said && !double.TryParse(said,out _))return new(row,Number:v);
                double? n=double.TryParse(said,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double d)?d:said is "normal"?1:Actions.SpokenNumber(said);
                return n>=s.Least-1e-6 && n<=s.Most+1e-6?new(row,Number:n):null;
            }
        }
        return null;
    }
    static OwnAsk? Pick(string q,PicksRow row){
        var picks=row.Picks;
        string kind=The+Names(picks.Name,picks.Words);
        if(Is(q,$"(?:(?:use|show|show me|try|give me) )?(?:the )?(?:next|another|a different|different|other|the other|a new) {kind}|(?:change|switch) (?:{(picks.Name=="Orb"?"(?:the|your|my|godviews?) ":"(?:your|godviews?) ")})+{Names(picks.Name,picks.Words)}",out _))return new(row,Next:true);
        if(picks.Play!=null && Is(q,$"(?:play|show|show me|preview) {kind}",out _))return new(row,Play:true);
        foreach(var one in picks.All().OrderByDescending(o=>o.Name.Length)){
            string name="(?:the )?"+Names(Regex.Replace(one.Name,"^[Tt]he ",""),one.Words);
            if(Is(q,$"(?:set|change|switch|make|put) {kind} (?:to |into )?{name}(?: one)?|(?:use|choose|pick|take|give me|switch to|change to) {name} {kind}|(?:use|choose|pick|take) {name} (?:as|for) {kind}",out _))return new(row,Value:one.Id);
            if(picks.Play!=null && Is(q,$"(?:play|show|show me|preview) {name} {kind}",out _))return new(row,Value:one.Id,Play:true);
        }
        return null;
    }

    /// <summary>Where a slider goes. Up and down are a fifth of its way.</summary>
    internal static double To(OwnAsk ask,SliderRow row,double now){
        double goal=ask.Number??now+ask.Step*Math.Max(row.Step,(row.Most-row.Least)/5);
        return SettingsWords.Snap(goal,row);
    }
}
