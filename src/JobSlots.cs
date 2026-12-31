using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// What a job did with a file, not which buttons it took. Item is which file of the job, from 1.
// At is the folder it was in, To the folder it went to. From and New are the shape of a new name:
// "scan {1}" to "{1^} invoice". Both are empty when nothing in the new name came from the old one.
internal sealed record FileStep(string How,int Item,string At="",string To="",string From="",string New="");

// How a new name follows from the old one. Only a shape that fits in exactly one way is used.
internal static class NameShape{
    static readonly Regex word=new(@"[\p{L}\p{M}\p{N}]+",RegexOptions.CultureInvariant);
    internal static readonly Regex Part=new(@"\{(\d)(\^?)\}",RegexOptions.CultureInvariant);
    static bool Same(string a,string b)=>a.Equals(b,StringComparison.OrdinalIgnoreCase);
    static bool Number(string s)=>s.All(char.IsDigit);

    internal static (string From,string New)? Learn(string before,string after){
        if((before+after).AsSpan().ContainsAny('{','}'))return null;
        var old=word.Matches(before).ToArray();var next=word.Matches(after).ToArray();
        // A word that comes twice could be either one.
        if(old.Length is 0 or >12 || old.GroupBy(m=>m.Value.ToLowerInvariant()).Any(g=>g.Count()>1) || next.Length>20)return null;
        var from=new List<string>();var spots=new List<(int At,int Length,string Text)>();
        for(int i=0,n=0;i<old.Length;){
            var at=Enumerable.Range(0,next.Length).Where(k=>Same(next[k].Value,old[i].Value)).ToArray();
            if(at.Length==0){from.Add(old[i].Value);i++;continue;}
            if(at.Length>1 || ++n>9)return null;
            int run=1;
            while(i+run<old.Length && at[0]+run<next.Length && Same(next[at[0]+run].Value,old[i+run].Value))run++;
            bool upper=Enumerable.Range(0,run).All(k=>char.IsUpper(next[at[0]+k].Value[0]) || char.IsDigit(next[at[0]+k].Value[0])) && Enumerable.Range(0,run).Any(k=>char.IsLower(old[i+k].Value[0]));
            int start=next[at[0]].Index,end=next[at[0]+run-1].Index+next[at[0]+run-1].Length;
            spots.Add((start,end-start,"{"+n+(upper?"^":"")+"}"));from.Add("{"+n+"}");i+=run;
        }
        if(spots.Count==0)return null;
        foreach(var s in spots.OrderByDescending(s=>s.At))after=after[..s.At]+s.Text+after[(s.At+s.Length)..];
        // Two parts side by side can be divided in more than one way.
        for(int i=1;i<from.Count;i++)if(from[i][0]=='{' && from[i-1][0]=='{' && old.Length!=from.Count)return null;
        return (string.Join(' ',from),after);
    }
    internal static string? Apply(string shape,string next,string name){
        var parts=shape.Split(' ',StringSplitOptions.RemoveEmptyEntries);var words=word.Matches(name).ToArray();
        if(parts.Length==0 || words.Length==0)return null;
        // Where the job was shown with single words side by side, each stays one word.
        bool single=parts.Zip(parts.Skip(1)).Any(p=>p.First[0]=='{' && p.Second[0]=='{');
        var found=new List<string>();
        void Fit(int p,int w,Dictionary<string,string> got){
            if(found.Count>1)return;
            if(p==parts.Length){if(w==words.Length)found.Add(Part.Replace(next,m=>got.TryGetValue(m.Groups[1].Value,out var v)?m.Groups[2].Length>0?word.Replace(v,x=>char.ToUpperInvariant(x.Value[0])+x.Value[1..]):v:"\0"));return;}
            if(parts[p][0]!='{'){if(w<words.Length && (Same(words[w].Value,parts[p]) || Number(words[w].Value) && Number(parts[p])))Fit(p+1,w+1,got);return;}
            for(int n=1;w+n<=words.Length && (n==1 || !single);n++)
                Fit(p+1,w+n,new(got){[parts[p][1].ToString()]=name[words[w].Index..(words[w+n-1].Index+words[w+n-1].Length)]});
        }
        Fit(0,0,new());
        return found.Count==1 && !found[0].Contains('\0')?found[0]:null;
    }
}

// Path: the file is chosen in the box where an app opens files.
internal enum JobVaries{None,File,Text,Row,Several,Path}
// Which parts of a job change from one time to the next, and how the rest follows from them.
// A part that follows is written "{customer}", the same way as in the steps of skills.
internal static class JobSlots{
    static readonly Regex slot=new(@"\{([a-z][a-z0-9_]{0,23})\}",RegexOptions.CultureInvariant);
    static string Whole(string value)=>@"(?<![\p{L}\p{M}\p{N}])"+Regex.Escape(value)+@"(?![\p{L}\p{M}\p{N}])";
    static string Named(string field,HashSet<string> taken){
        string name=Regex.Replace(field.ToLowerInvariant(),@"[^a-z0-9]+","_").Trim('_');
        if(name.Length==0 || !char.IsAsciiLetterLower(name[0]))name="text";
        if(name.Length>20)name=name[..20].TrimEnd('_');
        for(int i=2;!taken.Add(name);i++)name=Regex.Replace(name,@"_\d+$","")+"_"+i;
        return name;
    }
    // Called once, when the job was shown. "Show Miller" after typing "Miller" becomes "Show {customer}".
    internal static List<ShownStep> Link(IReadOnlyList<ShownStep> steps,IReadOnlyDictionary<int,string> words){
        var done=steps.ToList();var taken=new HashSet<string>(StringComparer.Ordinal);
        for(int i=0;i<done.Count;i++){
            if(done[i].Do!=JobDo.Fill || !words.TryGetValue(i,out var said))continue;
            string value=said.Trim();
            if(value.Length is <3 or >80 || value.Contains('{') || !value.Any(char.IsLetter))continue;
            string? name=null;
            for(int j=i+1;j<done.Count;j++){
                var s=done[j];
                string Put(string text){
                    string put=Regex.Replace(text,Whole(value),_=>"{"+(name??=Named(done[i].Name,taken))+"}",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
                    return put;
                }
                if(s.File is {How:"rename"} file && file.New.Length>0){done[j]=s with{File=file with{New=Put(file.New)}};continue;}
                if(s.Do is not (JobDo.Press or JobDo.Open or JobDo.Set) || s.Name.Contains('{'))continue;
                string next=Put(s.Name);
                // "Mil" typed and "Miller, Anna" chosen: the row that begins with the words.
                if(next==s.Name && s.Role is "ListItem" or "DataItem" or "TreeItem" && s.Name.StartsWith(value,StringComparison.OrdinalIgnoreCase))done[j]=s with{Name="{"+(name??=Named(done[i].Name,taken))+"}",Starts=true,Id=""};
                else if(next!=s.Name)done[j]=s with{Name=next,Id=""};
            }
            if(name!=null)done[i]=done[i] with{Slot=name};
        }
        // A shape that uses nothing of the old name or of the job is one person's words, not a rule. A number in it counts or dates something.
        return done.Select(s=>s.File is {How:"rename",New.Length:>0} f && (!(NameShape.Part.IsMatch(f.New) || slot.IsMatch(f.New)) || Regex.IsMatch(slot.Replace(NameShape.Part.Replace(f.New,""),""),@"\d"))?s with{File=f with{From="",New=""}}:s).ToList();
    }
    // Null when a value is not known.
    internal static string? Put(string text,IReadOnlyDictionary<string,string> values){
        bool missing=false;
        string done=slot.Replace(text,m=>{if(values.TryGetValue(m.Groups[1].Value,out var v))return v;missing=true;return "";});
        return missing?null:done;
    }
    internal static bool Uses(string text)=>slot.IsMatch(text);
    // The name for the next file, or null when the person has to say it.
    internal static string? NewName(FileStep step,string path,IReadOnlyDictionary<string,string> values){
        if(step.New.Length==0)return null;
        string stem=Directory.Exists(path)?Path.GetFileName(path):Path.GetFileNameWithoutExtension(path);
        // Words first: a file name must not be read as a part.
        if(Put(step.New,values) is not {} next)return null;
        return step.From.Length==0?NameShape.Part.IsMatch(next)?null:next:NameShape.Apply(step.From,next,stem);
    }

    static bool Row(ShownStep s)=>s.Do is JobDo.Press or JobDo.Open && s.Role is "ListItem" or "DataItem" or "TreeItem" && !Uses(s.Name);
    internal static int[] Files(ShownJob job)=>job.Steps.Where(s=>s.File!=null).Select(s=>s.File!.Item).Distinct().Order().ToArray();
    static int[] Texts(ShownJob job){
        var open=Enumerable.Range(0,job.Steps.Count).Where(i=>job.Steps[i] is {Do:JobDo.Fill,Words:null}).ToArray();
        return open.Length>0?open:Enumerable.Range(0,job.Steps.Count).Where(i=>job.Steps[i].Do==JobDo.Fill).ToArray();
    }
    static int[] Rows(ShownJob job)=>Enumerable.Range(0,job.Steps.Count).Where(i=>Row(job.Steps[i])).ToArray();
    // The one step that says which file to open, in a box with the button "Open" after it. Never where a file is saved.
    static readonly Regex fileField=new(@"^(?:file ?name|bestandsnaam|dateiname|nombre de archivo|nom du fichier|nome file)$",RegexOptions.CultureInvariant);
    static readonly Regex fileRow=new(@"\.[A-Za-z0-9]{2,5}$",RegexOptions.CultureInvariant);
    static int? Opened(ShownJob job){
        var at=Enumerable.Range(0,job.Steps.Count-1).Where(i=>job.Steps[i] is {Box.Length:8} s && (s.Do==JobDo.Fill && fileField.IsMatch(JobRules.Plain(s.Name)) || s is {Do:JobDo.Press,Role:"ListItem" or "DataItem"} && fileRow.IsMatch(s.Name.Trim())) &&
            job.Steps.Skip(i+1).TakeWhile(n=>n.Box==s.Box).FirstOrDefault(n=>n.Do==JobDo.Press && n.Role is "Button" or "SplitButton") is {} press && JobRules.Plain(press.Name) is "open" or "openen" or "öffnen" or "abrir" or "ouvrir" or "apri").ToArray();
        return at.Length==1?at[0]:null;
    }
    // What "do it with …" can mean for this job. File is said when the words were "the … file" or "these".
    internal static (JobVaries Part,int At,string Why) Changing(ShownJob job,bool file){
        var files=Files(job);var texts=Texts(job);
        string Fields()=>string.Join(" and ",texts.Take(3).Select(i=>JobRules.Field(job.Steps[i])));
        if(file){
            if(files.Length==1)return (JobVaries.File,files[0],"");
            if(files.Length==0 && Opened(job) is {} open)return (JobVaries.Path,open,"");
            return (JobVaries.None,0,files.Length>1?"“"+job.Name+"” uses "+files.Length+" different files, so I can’t tell which one to change.":
                texts.Length>0?"“"+job.Name+"” doesn’t use a file. It uses words in "+Fields()+".":"“"+job.Name+"” doesn’t use a file.");
        }
        if(files.Length==1 && texts.Length==0)return (JobVaries.File,files[0],"");
        if(files.Length>0)return (JobVaries.Several,0,"“"+job.Name+"” uses a file and words in "+Fields()+". For the file, say “with the … file”.");
        if(texts.Length==1)return (JobVaries.Text,texts[0],"");
        if(texts.Length>1)return (JobVaries.Several,0,"“"+job.Name+"” has "+texts.Length+" parts that change: "+Fields()+". Say “do my "+job.Name+" job” and I’ll ask for each.");
        var rows=Rows(job);
        if(rows.Length==1)return (JobVaries.Row,rows[0],"");
        return (JobVaries.None,0,"Nothing in “"+job.Name+"” changes, so I can’t use it for something else.");
    }
    internal static ShownJob WithPath(ShownJob job,int at,string path)=>job with{Steps=job.Steps.Select((s,i)=>i!=at?s:s.Do==JobDo.Fill?s with{Words=path}:
        // The row of the old file isn't there for another folder. The field under it takes any file. 1148 is its number in every Windows language.
        new ShownStep(JobDo.Fill,s.App,s.AppName,"Edit","File name:","1148",Words:path,Box:s.Box)).ToList()};
    // Null asks for the words.
    internal static ShownJob With(ShownJob job,int at,string? value)=>job with{Steps=job.Steps.Select((s,i)=>i!=at?s:s.Do==JobDo.Fill?s with{Words=value}:s with{Name=value!,Id=""}).ToList()};
}

// "Do the same for these five", "do that with the Smith file", "do my order job for Smith, Jones and Lee".
// Other: "this other file", so not the one from before. "Another customer" has no name yet: then Names is empty.
// Job is empty for the last one. Count is 0 when no number was said.
internal sealed record JobWant(string Job,bool Selected,int Count,string[] Names,bool File,bool Unclear=false,bool Other=false);
internal static class JobWith{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly string[] numbers=["one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve","thirteen","fourteen","fifteen","sixteen","seventeen","eighteen","nineteen","twenty"];
    static readonly string count=@"(?<n>\d{1,3}|"+string.Join('|',numbers)+")";
    const string Thing=@"(?:files?|ones?|items?|documents?|docs?|pdfs?|pictures?|photos?|images?|invoices?|scans?|folders?|sheets?|reports?)";
    static readonly Regex lead=new(@"^(?:(?:please|okay|ok|so|now|then|and|godview|(?:can|could|would|will) you|i want you to|go ahead and)[, ]+)+",Options);
    static readonly Regex ask=new(@"^(?:(?:do|repeat|redo|run)\s+(?:(?<same>(?:exactly )?the same(?: (?:thing|job|steps))?|that|this|it|that job|this job)(?: again)?|(?:my |the )(?<job>.+?) (?:job|routine)(?: again)?|(?<job>.+?) job(?: again)?)|(?<same>(?:and )?the same|same)(?: thing)?)\s+(?:for|with|to|on|using)\s+(?<what>.+)$",Options);

    static readonly Regex again=new(@"^(?:(?:please|okay|ok|so|and|then|godview|(?:can|could|would|will) you)[, ]+)*(?:(?:(?:do|try|repeat|run) (?:(?:it|that|this|the same(?: thing| job)?) )?)?(?:again|once more|one more time)(?: now)?|now(?: again)?|(?:do|try|repeat|run) (?:it|that|this|the same(?: thing| job)?)(?= ?,? but))[, ]+(?:but |only |just |now )?(?:with|for|on|using) (?<what>.+)$",Options);
    internal static JobWant? Read(string text,IReadOnlyList<string> names){
        string q=Regex.Replace(Regex.Replace(text.Trim(),@"\s+"," "),@"[.!?]+$","");
        if(q.Length is 0 or >200)return null;
        // "Now with this other file" leaves out what to do. Without a word for "again" it is about something else.
        if(ask.Match(lead.Replace(q,"")) is not {Success:true} m){
            if(again.Match(q) is not {Success:true} short1 || Read("do the same for "+short1.Groups["what"].Value,names) is not {File:true} meant)return null;
            return meant;
        }
        string job="";
        if(m.Groups["job"].Success){
            string key=JobRules.Plain(JobPhrases.Name(m.Groups["job"].Value)??m.Groups["job"].Value);
            if(names.FirstOrDefault(n=>JobRules.Plain(n)==key) is not {} known)return null;
            job=known;
        }
        string what=Regex.Replace(m.Groups["what"].Value,@"(?:,? (?:please|too|as well|also|now|again|thanks|thank you))+$","",Options).Trim();
        if(what.Length==0 || Regex.IsMatch(what,@"^(?:me|us|now|today|once|that|it|everything|anything|something|someone)$",Options))return null;
        if(Regex.Match(what,@"^(?:(?:all|each|every one)(?: of)? )?(?:(?<one>this)|these|those|them|(?:the|my|these|those)(?: other)?(?: "+count+@")? (?:selected|highlighted|marked))(?: other)?(?: "+count+@")?(?: (?:selected|highlighted|marked))?(?: "+Thing+")?$",Options) is {Success:true} these){
            string n=these.Groups["n"].Value.ToLowerInvariant();
            return new(job,true,these.Groups["one"].Success?1:n==""?0:int.TryParse(n,out int k)?k:Array.IndexOf(numbers,n)+1,[],true,Other:Regex.IsMatch(what,@"\bother\b",Options));
        }
        if(Regex.IsMatch(what,@"^(?:another|a different|the (?:other|next)) "+Thing+"$",Options))return new(job,true,1,[],true,Other:true);
        if(Regex.IsMatch(what,@"^(?:another|a different|some other|the next)(?: \S+){1,3}$|^(?:someone|something|somebody) else$",Options))return new(job,false,0,[],false,Other:true);
        bool file=false;
        if(Regex.Match(what,@"^(?:the )?(?:file|files|document|documents) (?:called |named )?(?<w>.+)$|^the (?<w>.+?) (?:files?|documents?|pdfs?|pictures?|photos?|folders?|one|ones)$|^(?<w>.+?) (?:files?|documents?|pdfs?)$",Options) is {Success:true} f){file=true;what=f.Groups["w"].Value;}
        else if(Regex.IsMatch(what,@"^[^,]+\.[a-z0-9]{2,5}$",Options))file=true;
        // Quotation marks keep a name whole.
        if(Regex.Match(what,"^[\"“](?<w>[^\"“”]+)[\"”]$") is {Success:true} whole)return new(job,false,0,[whole.Groups["w"].Value.Trim()],file);
        bool commas=what.Contains(',');
        var parts=Regex.Split(what,commas?@"\s*,\s*(?:and\s+)?|\s+and\s+":@"\s+(?:and|then)\s+",Options).Select(p=>Regex.Replace(p.Trim(),@"^the (?=.)","",Options)).Where(p=>p.Length>0).ToArray();
        if(parts.Length==0 || parts.Any(p=>p.Length>120))return null;
        // "Smith and Sons" is one name, "Smith and Jones" two. Only a real file can tell.
        return new(job,false,0,parts,file,parts.Length==2 && !commas);
    }
}
