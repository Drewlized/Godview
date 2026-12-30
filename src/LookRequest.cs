using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>"Make your orb blue", "use the Ember palette", "change your colors". Only about GODVIEW itself, so it needs "your", its circle or the name of a palette. Pure code.</summary>
internal static class LookRequest{
    internal static readonly string[] Names=["Aurora","Glacier","Sunset","Tidal","Prism","Eclipse","Solstice","Iris","Polar","Citrus","Rose","Ember","Jade","Pearl","Cobalt"];
    static readonly (string Word,int Look)[] Colors=[("light blue",1),("ice blue",1),("dark blue",14),("blue",14),("red",11),("orange",2),("green",12),("teal",3),("turquoise",3),("purple",7),("violet",7),("pink",10),("white",13),("yellow",9),("rainbow",4),("colorful",4),("colourful",4),
        ("original",0),("normal",0),("default",0),("usual",0)];
    const string Noun="(?:colou?rs?|colou?r theme|palette|theme|look|appearance)";
    const string Own="(?:your (?:own )?(?:"+Noun+"|orb|ring|circle|glow)|yourself|the orb|(?:god ?view|orbit)(?:'s)? (?:"+Noun+"|orb|ring|circle|glow))";
    static readonly string Which="(?<which>"+string.Join("|",Names.Select(n=>n.ToLowerInvariant()).Concat(Colors.Select(c=>c.Word)))+")";
    static readonly string Name="(?<which>"+string.Join("|",Names.Select(n=>n.ToLowerInvariant()))+")";
    static readonly Regex To=new($"^(?:(?:change|switch|set|turn|make|paint|color|colour) {Own} (?:back )?(?:to |into )?(?:the |your )?{Which}(?: {Noun})?|(?:use|try|show|wear|switch to|change to|go to|put on|go back to) (?:your {Which}|(?:the )?{Name}) {Noun})$",RegexOptions.CultureInvariant);
    static readonly Regex Other=new($"^(?:(?:change|switch) {Own}|(?:use|try|show me|switch to|change to|pick|give yourself) (?:another|a different|a new|the next) (?:{Noun} for (?:you|yourself)|palette)|give yourself (?:another|a different|a new) {Noun})$",RegexOptions.CultureInvariant);

    /// <summary>The palette that is meant, or null when the words are about something else.</summary>
    internal static int? Read(string request,int now){
        string q=Regex.Replace(request.Trim().Replace('\u2019','\'').ToLowerInvariant(),@"[\s,]+"," ").TrimEnd('.','?','!',' ');
        q=Regex.Replace(q,@"^(?:(?:hey|ok|okay|yeah|and|now|please|so|just|godview|god view|orbit) |(?:can|could|would|will) you (?:please |also |just )?|i want (?:you to )?)+","");
        q=Regex.Replace(q,@" (?:please|for me|now)$","");
        if(q.Length is 0 or >70)return null;
        if(To.Match(q) is {Success:true} m){
            string which=m.Groups["which"].Value;int name=Array.FindIndex(Names,n=>n.Equals(which,StringComparison.OrdinalIgnoreCase));
            return name>=0?name:Colors.First(c=>c.Word==which).Look;
        }
        return Other.IsMatch(q)?(now+1)%Names.Length:null;
    }
}
