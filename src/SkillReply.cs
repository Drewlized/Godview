using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>What the person reads about a skill.</summary>
internal static class SkillReply
{
    internal static string Suggest(Skill s,string app)=>$"Do you want me to {Lower(s.Do)} in {app}?";
    /// <summary>The short question about a task that the model picked: "Keep the top row in view in Excel?"</summary>
    internal static string Offer(Skill s,string app)=>$"{s.Do} in {app}?";
    internal static string Explain(Skill s,string app)
    {
        string text=$"In {app}: {s.How}";
        if(s.Needs!="")text+=$" You need {s.Needs} first.";
        if(s.Wrong!="")text+=" "+s.Wrong;
        if(s.Checked!="page")text+=" Some names may differ a little in your version.";
        return text+$"\nI can do it too. Say “{Example(s)}”.";
    }
    /// <summary>The first way to ask, with its slots left open.</summary>
    internal static string Example(Skill s)=>Regex.Replace(SkillPhrase.Read(s.Say[0]).Texts(1)[0],@"\{\w+\}","…");
    internal static string Opened(Skill s)=>"Opened: "+Lower(Regex.Replace(s.Do,"^(?:Open|See|Show|Go to) (?=.)",""))+".";
    static string Lower(string s)=>s.Length>1 && char.IsLower(s[1])?char.ToLowerInvariant(s[0])+s[1..]:s;
}
