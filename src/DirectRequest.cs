using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Up to four steps from one sentence. All of them are for one program.</summary>
internal sealed record DirectRequest(FileJob[] Files,SheetJob[] Sheets,OfficeJob[] Office)
{
    /// <summary>
    /// A name that ends in a later time or a condition, such as "Taxes tomorrow". It may be the name, or the person may
    /// want to wait, so it needs a question. A name in quotes is what it says.
    /// </summary>
    internal string? Doubt{get;init;}
    /// <summary>The words of each step, so that a yes is compared with the step that was asked about.</summary>
    internal string[] Parts{get;init;}=[];
    static readonly Regex Later=new(@"(?<=\S),? (?:tomorrow|tonight|later(?: on)?|afterwards?|soon|eventually|next (?:week|month|year|time)|(?:this|tomorrow) (?:evening|afternoon|morning|weekend)|(?:on |next )?(?:mon|tues|wednes|thurs|fri|satur|sun)day|(?:at|around|by) (?:\d.*|noon|midnight)|in (?:an?|\d+|a few|\w+) (?:seconds?|minutes?|hours?|days?|weeks?)|(?:but )?not (?:yet|now)|(?:but |and )?(?:only )?(?:if|unless|until|till|once|when|whenever|while|after|before|as soon as) .+)$",RegexOptions.IgnoreCase);
    DirectRequest Doubted(string cmd)
    {
        var names=Files.SelectMany(f=>f.Names.Append(f.Dest.Replace("@new:",""))).Concat(Sheets.Where(s=>s.Verb==SheetVerb.AddColumn).Select(s=>s.Text)).Concat(Office.Select(o=>o.Name));
        return this with{Doubt=names.FirstOrDefault(n=>Later.IsMatch(n) && !Regex.IsMatch(cmd,"[\"“]\\s*"+Regex.Escape(n)+"\\s*[.,]?[\"”]",RegexOptions.IgnoreCase))};
    }
    internal int Count=>Files.Length+Sheets.Length+Office.Length;
    internal static DirectRequest? Read(string cmd,FrontApp front,DateTime now,bool across=true)
    {
        // What was downloaded last is one of these files, whatever its kind.
        if(DownloadRequest.Read(cmd,DownloadTalk.On,front) is {} got)return new DirectRequest(got,[],[]).Doubted(cmd);
        // Requests from one program to another come first, because a part of one can look like a job in a single program.
        if(across && DrewOrbit.Office.On && AcrossRequest.Read(cmd,front,now) is {} steps)return new DirectRequest([],[],steps){Parts=steps.Select(a=>a.Said).ToArray()}.Doubted(cmd);
        // "Sort by date and then select the first three". Every part has to be clear, or none is taken.
        foreach(var parts in Splits(cmd)){
            // After "make a folder in Downloads" the next parts are about files too, whatever is in front.
            bool made=false;string[] named=[];
            if(parts.Select(p=>{
                var job=made && named.Length==1 && Regex.IsMatch(p,"^open (?:it|(?:the|that)(?: new)? folder)$",RegexOptions.IgnoreCase)?new FileJob(FileVerb.Open){Dest="@made",Sure=true}:
                    ExplorerRequest.Read(Into(p,named),made?FrontApp.Explorer:front,now);
                if(job is {Verb:FileVerb.Create,Sure:true}){made=true;named=job.Names;}
                return job;}).ToArray() is {} files && files.All(f=>f!=null))return new DirectRequest(files!,[],[]){Parts=parts}.Doubted(cmd);
            if(parts.Select(p=>ExcelRequest.Read(p,front)).ToArray() is {} sheets && sheets.All(s=>s!=null))return new DirectRequest([],sheets!,[]){Parts=parts}.Doubted(cmd);
            // One's own text may hold anything, also "and save it", so it can only come last.
            if(parts.Select(p=>DrewOrbit.Office.Read(p,front)).ToArray() is {} office && office.All(o=>o!=null && o.App==office[0]!.App) && !office.SkipLast(1).Any(o=>o!.EndsInText))return new DirectRequest([],[],office!){Parts=parts}.Doubted(cmd);
        }
        return null;
    }
    /// <summary>"Photos" is the folder that this sentence just made, not the main Pictures folder.</summary>
    static string Into(string part,string[] named)
    {
        foreach(string name in named)if(Regex.Match(part,@" (?<to>in|into|to) (?:the )?"+Regex.Escape(name)+"(?: folder)?[.!]?$",RegexOptions.IgnoreCase) is {Success:true} m)return part[..m.Index]+$" {m.Groups["to"].Value} the folder called \"{name}\"";
        return part;
    }
    // "Put the pictures in Photos and the PDFs in Papers" is two moves with one verb.
    static readonly Regex Pair=new(@"^(?<verb>put|move|copy|place|drag) (?<a>.+?) (?<to>in|into|to) (?<b>.+?),? and (?<c>(?:the|all|my|any) .+?) (?<too>in|into|to) (?<d>.+)$",RegexOptions.IgnoreCase);
    static string[] Pairs(string part)=>Pair.Match(part) is {Success:true} m?[$"{m.Groups["verb"].Value} {m.Groups["a"].Value} {m.Groups["to"].Value} {m.Groups["b"].Value}",..Pairs($"{m.Groups["verb"].Value} {m.Groups["c"].Value} {m.Groups["too"].Value} {m.Groups["d"].Value}")]:[part];
    static readonly Regex Joint=new(@"(?:,? and then|,? then|,? and|,) (?=(?:move|copy|put|drag|delete|recycle|sort|order|select|deselect|rename|show|make|create|add|fill|set|write|enter|clear|filter|save|go to|turn|convert|call|name|replace|insert|change|accept|reject|duplicate|export|reply|forward|send|mark|flag|apply|resolve|start|stop|track|open)\b)",RegexOptions.IgnoreCase);
    static IEnumerable<string[]> Splits(string cmd)
    {
        var parts=Joint.Split(cmd).Select(p=>p.Trim()).ToArray();
        // A name such as "Copy and Move" could look like two requests, so quotes keep a sentence whole.
        bool plain=cmd.IndexOfAny(['"','“','”'])<0;
        if(plain && parts.SelectMany(Pairs).ToArray() is var pairs && pairs.Length>parts.Length && pairs.Length<=6)yield return pairs;
        if(parts.Length is >1 and <=4 && cmd.IndexOfAny(['"','“','”'])<0)yield return parts;
        yield return [cmd];
    }
}
