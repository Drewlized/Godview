using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Where the steps come from and when that page was read.</summary>
internal sealed record SkillSource(string Url,string Read);

/// <summary>How to do one real task in one app.</summary>
/// <param name="Do">The task in a few words. It is shown to the person.</param>
/// <param name="Say">Ways to ask for it, see SkillPhrase.</param>
/// <param name="Go">A page to open first: a Windows settings page or a listed web address.</param>
/// <param name="Needs">What has to be there already, such as "an open email".</param>
/// <param name="How">The steps in one or two sentences, for "how do I".</param>
/// <param name="Asks">Why today's question will appear on the way. Only information: the app decides that by itself.</param>
/// <param name="Source">A name from the file's list of sources.</param>
/// <param name="Checked">"page": the maker's page names these keys or controls. "part": it confirms the feature, and a name or address comes from elsewhere. "other": only a page of someone else could be read.</param>
/// <param name="Tested">none, github or pc: where the steps really ran.</param>
/// <param name="Off">Written, but not switched on: the steps wait for a first run in the real program. Nothing of it is used, and no request is held back for it, unless ORBIT_SKILLS=1.</param>
/// <param name="Mouse">A menu in a menu that only the real mouse keeps open. It then depends on the setting for using the mouse.</param>
internal sealed record Skill(string Id,string Do,string[] Say,KnownStep[] Steps,string How,string Source,string Checked,
    string Go="",string Needs="",string Wrong="",string Undo="",string Asks="",bool Anywhere=false,string Tested="none",bool Mouse=false,bool Off=false)
{
    [JsonIgnore] internal string[] Apps{get;init;}=[];
    [JsonIgnore] internal SkillSource? From{get;init;}
    // Ran in the real program, or leaves every step to the person.
    [JsonIgnore] internal bool Proven=>Tested!="none" || Steps.All(s=>s.Do==KnownDo.Yours);
    [JsonIgnore] internal bool UsesMouse=>Mouse || Steps.Any(s=>s.Do is KnownDo.Double or KnownDo.Right);
    [JsonIgnore] internal string AppName=>SkillApps.Find(Apps[0])!.Name;
}
internal sealed record SkillFile(int Format,string[] Apps,string Version,string Language,Dictionary<string,SkillSource> Sources,Skill[] Skills);

/// <summary>
/// Reads skill files. A skill is data: it has no place for a permission, a program or a screen position.
/// One wrong skill is left out and named, and the others still work.
/// </summary>
internal static class SkillBook
{
    static readonly JsonSerializerOptions reading=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        Converters={new JsonStringEnumConverter(JsonNamingPolicy.CamelCase,false)}};
    internal static readonly List<string> Left=new();
    /// <summary>
    /// Also skills that never ran in the real program, guesses at what was meant, and skills as hints for the model.
    /// Without it only a skill with a clear request and proven steps is used. The rest goes the way it went before.
    /// </summary>
    internal static readonly bool Everything=Environment.GetEnvironmentVariable("ORBIT_SKILLS")=="1";
    internal static bool Ready(Skill skill,SkillMode mode)=>Everything || skill.Tested!="none" && mode!=SkillMode.Maybe;
    static readonly Lazy<Skill[]> written=new(()=>{
        var assembly=typeof(SkillBook).Assembly;
        var skills=new List<Skill>();
        foreach(string name in assembly.GetManifestResourceNames().Where(n=>n.StartsWith("skills/",StringComparison.Ordinal)).Order(StringComparer.Ordinal)){
            using var stream=assembly.GetManifestResourceStream(name)!;
            using var text=new StreamReader(stream);
            skills.AddRange(Load(text.ReadToEnd(),name,Left));
        }
        return skills.ToArray();
    });
    static readonly Lazy<Skill[]> all=new(()=>Everything?Written:Written.Where(s=>!s.Off).ToArray());
    /// <summary>Every skill in the files, also those that are off. For tests and trials.</summary>
    internal static Skill[] Written=>written.Value;
    /// <summary>What a request can find. A skill that is off is not there at all, so everything else goes as if it had not been written.</summary>
    internal static Skill[] All=>all.Value;

    internal static Skill[] Load(string json,string name,List<string> problems)
    {
        SkillFile file;
        try{file=JsonSerializer.Deserialize<SkillFile>(json,reading)??throw new JsonException("Empty file.");}
        catch(JsonException e){problems.Add(name+": "+e.Message);return [];}
        if(file.Format!=1 || file.Apps is not {Length:>0} || file.Apps.Any(a=>SkillApps.Find(a)==null) || file.Skills==null || file.Sources==null){
            problems.Add(name+": it needs format 1, known apps, sources and skills.");return [];
        }
        var good=new List<Skill>();
        foreach(var raw in file.Skills){
            var skill=raw with{Apps=file.Apps,From=raw.Source!=null?file.Sources.GetValueOrDefault(raw.Source):null};
            var wrong=Problems(skill);
            if(good.Any(g=>g.Id==skill.Id))wrong.Add("the id is used twice.");
            if(wrong.Count==0)good.Add(skill);
            else problems.AddRange(wrong.Select(w=>$"{name}: {skill.Id}: {w}"));
        }
        return good.ToArray();
    }

    /// <summary>Everything that is wrong with a skill, in words for the one who wrote it.</summary>
    internal static List<string> Problems(Skill s)
    {
        var found=new List<string>();
        if(s.Id==null || !Regex.IsMatch(s.Id,@"^[a-z]+\.[a-z0-9]+(?:-[a-z0-9]+)*$"))found.Add("the id looks like app.what-it-does.");
        if(string.IsNullOrWhiteSpace(s.Do) || s.Do.Length>80)found.Add("“do” says the task in at most 80 characters.");
        if(string.IsNullOrWhiteSpace(s.How) || s.How.Length>400)found.Add("“how” explains it in at most 400 characters.");
        if(s.From==null || !Uri.TryCreate(s.From.Url,UriKind.Absolute,out var u) || u.Scheme!="https" || !DateOnly.TryParseExact(s.From.Read,"yyyy-MM-dd",out _))found.Add("it needs a source with an https address and a date.");
        if(s.Checked is not ("page" or "part" or "other"))found.Add("“checked” is page, part or other.");
        if(s.Tested is not ("none" or "github" or "pc"))found.Add("“tested” is none, github or pc.");
        if(s.Off && s.Tested!="none")found.Add("a skill that ran in the real program is not off. Take “off” away.");
        if(s.Steps==null || s.Say is not {Length:>0}){found.Add("it needs steps and ways to say it.");return found;}
        if(s.Steps.Length==0 && s.Go=="")found.Add("it has neither a page nor steps.");
        if(s.Steps.Length>0)found.AddRange(KnownSteps.Problems(s.Steps));
        if(s.Anywhere && !(s.Go.Length>0 && s.Apps.Contains("settings")))found.Add("only a Windows settings page can be asked for from anywhere.");
        var given=new HashSet<string>();
        foreach(string say in s.Say)
            try{
                var phrase=SkillPhrase.Read(say);
                given=given.Count==0 && say==s.Say[0]?phrase.Slots.ToHashSet():given.Intersect(phrase.Slots).ToHashSet();
                if(phrase.Least<2 && phrase.Slots.Length==0 && !s.Say.Contains("!"+say) && !say.StartsWith('!'))found.Add($"“{say}” can be a single word. Start it with ! if that is really meant.");
            }catch(FormatException e){found.Add($"“{say}”: {e.Message}");}
        // Every way to ask has to give what the steps need.
        var needed=KnownSteps.Slots(s.Steps).Concat(Regex.Matches(s.Go,@"\{([^{}]*)\}").Select(m=>m.Groups[1].Value)).Distinct();
        foreach(string slot in needed.Where(n=>!given.Contains(n)))found.Add($"not every way to ask gives {{{slot}}}.");
        if(s.Go!="" && !SkillApps.Allowed(Regex.Replace(s.Go,@"\{[a-z0-9_]+\}","x"),WindowsPage))found.Add($"“{s.Go}” is not a page that a skill may open.");
        return found;
    }
    static bool WindowsPage(string uri)=>WindowsSettings.Pages.Value.Any(p=>p.Uri==uri);
}
