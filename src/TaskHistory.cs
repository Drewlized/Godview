using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Interrupted means the app ended while the task was running. Values are saved, so only append.
internal enum TaskOutcome{Interrupted,Ended,Complete,Stopped,Failed}

// Changed stays true once any step could have altered something, even after
// older step descriptions are trimmed. Whole is false when words were left out
// of the saved request, so it can be shown but never run again. Said is how the person put it, when that is longer.
// Empty means that it was longer but holds words that are not saved.
internal sealed record PastTask(Guid Id,string Request,DateTimeOffset Started,DateTimeOffset Updated,
    TaskOutcome Outcome,bool Traced,bool Changed,bool Whole,List<string> Steps,string? Said=null){
    internal string Shown=>Said switch{null=>Request,""=>Request+" (shortened)",_=>Said};
}
internal sealed record PastTasks(int Version,List<PastTask> Items);
internal sealed record PastStep(string Text,bool Repeatable);

internal static class TaskHistoryRules{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;

    // Complete commands only. "Resume" alone still belongs to a paused task or a player.
    internal static string? Command(string text){
        string q=Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
        q=Regex.Replace(q,@"^(?:please |can you |could you |would you )+|(?: please)$","");
        if(Regex.IsMatch(q,@"^(?:turn on|enable|start) (?:my |the )?task history$|^turn (?:my |the )?task history on$",Options))return "on";
        if(Regex.IsMatch(q,@"^(?:turn off|disable) (?:my |the )?task history$|^turn (?:my |the )?task history off$",Options))return "off";
        if(Regex.IsMatch(q,@"^(?:clear|delete|erase) (?:all )?(?:my |the )?task history$",Options))return "clear";
        if(Regex.IsMatch(q,@"^(?:show|show me|open|read) (?:my |the )?task history$|^what were you working on$",Options))return "show";
        if(Regex.IsMatch(q,@"^(?:resume|continue|finish) (?:my |the )?(?:last|previous|unfinished|interrupted) (?:task|request)$|^pick up where (?:i|we|you) left off$",Options))return "resume";
        return null;
    }

    // Writing requests carry the person's own words. Keep only what comes before them.
    static readonly Regex Writing=new(@"\b(?:type|dictate|insert|paste|write|reply|rename|draft|compose|saying|says|called|named|titled)\b"+
        @"|(?:^|\b(?:and|then|to|please|you)\s+|[,;:]\s*)(?:enter|send|post|submit|comment|say|message|email|text|tell|copy|fill|put|add|note|share)\b",Options);
    // A search can say more about someone than anything else they ask for. Keep
    // where they searched, never what for. Cutting too much only means the
    // request can't start again by itself.
    const string Place=@"(?: (?:on |in |the |my |this |our )*(?:web|internet|online|google|bing|youtube|you tube|amazon|reddit|wikipedia|maps|page|site|tab|files|folder|computer|pc))?";
    static readonly Regex Looking=new(@"\bsearch(?:es|ing)?\b(?! (?:box|bar|field|button|icon|results?|tab|settings)\b)"+Place+@"(?: (?:for|about)\b)?"+
        @"|(?<!\b(?:open|launch|start|close|go to|on|in|the) )\bgoogl(?:e|ing)\b(?! (?:search|chrome|maps|drive|docs|sheets|slides|photos|calendar|earth|play)\b)(?: for\b)?|\bgoogle for\b"+
        @"|\blook(?:ing)?\b(?: (?:up|for|into)\b)?|\b(?:find|show) me\b|\b(?:find|browse|research|play|watch|listen to|shop for|buy|order|book)\b"+
        @"|\b(?:pictures?|images?|photos?|videos?|songs?|articles?|pages?|websites?|sites?|info|information|news|results|directions|reviews?) (?:of|for|about|on|to|by)\b|\babout\b",Options);
    internal static (string Text,bool Whole) Keep(string request){
        string text=Regex.Replace(request,"[\"“”][^\"“”]*(?:[\"“”]|$)","“…”");
        // Whichever comes first, so nothing after it is kept.
        int cut=new[]{Writing.Match(text),Looking.Match(text)}.Where(m=>m.Success && m.Index+m.Length<text.Length)
            .Select(m=>m.Index+m.Length).DefaultIfEmpty(-1).Min();
        if(cut>=0)text=text[..cut]+" …";
        if(text.Length>300)text=text[..300]+"…";
        return (text,text==request);
    }

    // A label can hold a name or a message, such as a notification. Only these
    // ordinary ones are ever saved, in this spelling.
    static readonly Dictionary<string,string> Labels=new[]{
        "OK","Cancel","Yes","No","Save","Save as","Open","Close","New","New tab","Next","Back","Previous","Forward","Continue","Done","Finish","Apply",
        "Play","Pause","Stop","Mute","Unmute","Search","Send","Submit","Reply","Delete","Remove","Copy","Paste","Cut","Undo","Redo","Select all","Print",
        "Refresh","Reload","Settings","Menu","More","More options","Home","File","Edit","View","Help","Minimize","Maximize","Restore","Download","Upload",
        "Share","Sign in","Sign out","Accept","Decline","Allow","Skip","Retry","Zoom in","Zoom out","Full screen","Sort","Filter","Expand","Collapse",
        "Show more","Show less"}.ToDictionary(x=>x,StringComparer.OrdinalIgnoreCase);
    static string? Known(string label)=>Labels.GetValueOrDefault(Regex.Replace(label.Trim(),@"\s*(?:\((?:Ctrl|Alt|Shift|F\d)[^)]*\)|…|\.\.\.)$",""));

    // Entries saved by an earlier version get today's rules too.
    internal static PastTask Tidy(PastTask t){
        var (text,whole)=Keep(t.Request);
        var steps=t.Steps.Select(s=>Regex.Match(s,@"^Clicked (?<kind>\w+) “(?<label>.*)”$",RegexOptions.Singleline) is {Success:true} m?
            Clicked(m.Groups["kind"].Value,m.Groups["label"].Value):s).ToList();
        string? said=Own(t.Said,t.Request);
        return whole && said==t.Said && steps.SequenceEqual(t.Steps)?t:t with{Request=text,Whole=t.Whole && whole,Steps=steps,Said=said};
    }
    // Their own words are kept whole or not at all. What people say around a request can be about their health, a person or a PIN,
    // and no list of words can catch that. So only the request itself and these small words are kept.
    static readonly HashSet<string> Around=[..("hey hi hello um uh er ah oh hmm so well ok okay alright right now then please can could would will you i im id was am just thinking want wanna wanted need like to the a an "+
        "my this that it for me us and go ahead do quick quickly real really maybe actually thanks thank godview orbit man bro buddy again let lets up").Split(' ')];
    internal static string? Own(string? said,string request){
        if(said is not {Length:>0})return said;
        static IEnumerable<string> Each(string s)=>Regex.Matches(s.ToLowerInvariant().Replace("'","").Replace("’",""),@"[\p{L}\p{N}]+").Select(m=>m.Value);
        var own=Each(request).ToHashSet();
        return Keep(said).Whole && Each(said).All(w=>Around.Contains(w) || own.Contains(w))?said:"";
    }
    static string Clicked(string kind,string label)=>
        kind is "Button" or "MenuItem" or "CheckBox" or "RadioButton" && Known(label) is {} name?$"Clicked {kind} “{name}”":$"Clicked a {kind}";

    // Keep what kind of step ran, never typed text, page titles or window names.
    internal static PastStep Step(string description,Func<string,bool> sensitive){
        var click=Regex.Match(description,@"^Click (?<kind>\w+) “(?<label>.*?)” in ",RegexOptions.Singleline);
        if(click.Success){
            string kind=click.Groups["kind"].Value,label=click.Groups["label"].Value;
            return new(Clicked(kind,label),kind=="TabItem" && !sensitive(label));
        }
        // Opening or dropping something twice is never safe to repeat.
        if(Regex.Match(description,@"^(?<what>Double-click|Right-click|Drag|Draw)\b") is {Success:true} mouse)
            return new(mouse.Groups["what"].Value switch{"Drag"=>"Dragged an item","Draw"=>"Drew in Paint",var click2=>click2+"ed an item"},false);
        if(description.StartsWith("Click ",StringComparison.Ordinal))return new("Clicked a point",false);
        if(description.StartsWith("Type ",StringComparison.Ordinal))return new("Typed text",false);
        if(description.StartsWith("Open ",StringComparison.Ordinal))
            return new("Opened "+Regex.Replace(description[5..],@" \(may .*\)$",""),true);
        if(description.StartsWith("Switch to ",StringComparison.Ordinal))return new("Switched windows",true);
        if(description.StartsWith("Scroll ",StringComparison.Ordinal))return new("Scrolled",true);
        var key=Regex.Match(description,@"^Press (?<key>\S+) in ");
        // Even an arrow key can change a value, and a link can add or remove something.
        if(key.Success)return new("Pressed "+key.Groups["key"].Value,false);
        // An action this file does not know may have changed something.
        return new("Did another step",false);
    }

    static bool Settled(PastTask t)=>t.Outcome==TaskOutcome.Complete || t.Outcome==TaskOutcome.Ended && !t.Traced;
    internal static PastTask? Unfinished(IReadOnlyCollection<PastTask> items)=>
        items.Where(t=>!Settled(t) && !items.Any(later=>later.Whole && later.Request==t.Request && later.Started>t.Started && Settled(later)))
             .OrderByDescending(t=>t.Updated).FirstOrDefault();

    // Start again from the current screen only when every recorded step is safe
    // to repeat. Otherwise the person decides what is left.
    internal static (string? Request,string Reply) Resume(PastTask? task,DateTimeOffset now){
        if(task==null)return (null,"There is no unfinished task to resume.");
        if(now-task.Updated>TimeSpan.FromHours(12))return (null,$"The last unfinished task is from {task.Updated.LocalDateTime:g}: “{task.Shown}” Ask for it again if you still want it.");
        if(!task.Traced)return (null,$"“{task.Shown}” stopped early and I didn’t record its steps. Check the result, then ask again if you still want it.");
        if(task.Changed)return (null,$"“{task.Shown}” stopped after steps I shouldn’t repeat:\n{string.Join("\n",task.Steps.TakeLast(6))}\nCheck the result, then tell me what is left.");
        if(!task.Whole)return (null,$"“{task.Shown}” stopped early. I don’t save the words you search for or ask me to write, so please ask for it again.");
        return (task.Request,"");
    }

    internal static string Describe(IReadOnlyList<PastTask> items,DateTimeOffset now){
        if(items.Count==0)return "Task history is on. Nothing is saved yet.";
        static string Age(TimeSpan t)=>t.TotalMinutes<1?"just now":t.TotalHours<1?$"{(int)t.TotalMinutes} min ago":t.TotalDays<1?$"{(int)t.TotalHours} h ago":$"{(int)t.TotalDays} d ago";
        return string.Join("\n",items.OrderByDescending(t=>t.Updated).Take(8).Select(t=>
            $"{t.Outcome switch{TaskOutcome.Complete=>"Reported complete",TaskOutcome.Ended=>"Ended",TaskOutcome.Stopped=>"Stopped by you",TaskOutcome.Failed=>"Stopped by a problem",_=>"Interrupted"}} · {Age(now-t.Updated)} · {t.Shown}"+
            (t.Steps.Count>0?$" · {t.Steps.Count} step{(t.Steps.Count==1?"":"s")}":"")))+
            "\nSay “resume my last task” or “clear task history”.";
    }
}

// The file itself is the setting. No file means nothing is recorded, and turning
// history off deletes everything that was saved.
internal sealed class TaskHistory(string path,Func<byte[],byte[]> protect,Func<byte[],byte[]> unprotect,Func<DateTimeOffset>? clock=null){
    internal static event Action<string>? StorageProblem;
    internal const int Capacity=30,StepCapacity=40,MaxBytes=1024*1024;
    internal static readonly TimeSpan Retention=TimeSpan.FromDays(7);
    readonly string path=Path.GetFullPath(path);
    DateTimeOffset Time=>clock?.Invoke()??DateTimeOffset.UtcNow;

    internal bool Enabled=>File.Exists(path);

    FileStream Lease(){
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
    }
    // An abrupt end can leave a partly written copy. Only call this while holding the lease.
    void DropCopies(){
        foreach(string copy in Directory.GetFiles(Path.GetDirectoryName(path)!,Path.GetFileName(path)+".*.tmp"))File.Delete(copy);
    }

    List<PastTask> Load()=>Load(out _);
    // Stale means the file still holds something that should no longer be kept.
    List<PastTask> Load(out bool stale){
        byte[] data;
        using(var stream=File.OpenRead(path)){
            if(stream.Length>MaxBytes)throw new InvalidDataException("Task history is too large.");
            data=new byte[stream.Length];
            stream.ReadExactly(data);
        }
        var file=JsonSerializer.Deserialize<PastTasks>(unprotect(data));
        if(file?.Version!=1 || file.Items==null || file.Items.Any(t=>t==null || t.Id==Guid.Empty || string.IsNullOrWhiteSpace(t.Request) || t.Steps==null || t.Steps.Any(s=>s==null) || !Enum.IsDefined(t.Outcome)))
            throw new InvalidDataException("Task history is not readable.");
        var oldest=Time-Retention;
        var kept=file.Items.Where(t=>t.Updated>=oldest).Select(TaskHistoryRules.Tidy).ToList();
        stale=!kept.SequenceEqual(file.Items);
        return kept;
    }

    void Save(List<PastTask> items){
        items=items.OrderByDescending(t=>t.Updated).Take(Capacity).ToList();
        var data=protect(JsonSerializer.SerializeToUtf8Bytes(new PastTasks(1,items)));
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllBytes(temp,data);
            // A rollback copy must obey the same expiry and erasure rules as history.
            if(File.Exists(path))File.Replace(temp,path,temp+".rollback.tmp");
            else File.Move(temp,path);
        }finally{DropCopies();}
    }

    internal void TurnOn(){
        using var lease=Lease();
        if(!File.Exists(path))Save([]);
    }
    internal void TurnOff(){
        using var lease=Lease();
        File.Delete(path);DropCopies();
    }
    // Clearing also recovers from a file that can no longer be read.
    internal void Clear(){
        using var lease=Lease();
        if(File.Exists(path))Save([]);
    }
    internal IReadOnlyList<PastTask> List(){
        using var lease=Lease();
        if(!File.Exists(path))return [];
        var items=Load(out bool stale);
        if(stale)Save(items);
        return items;
    }
    // Run at startup, so entries also leave the disk when history is never opened.
    // A file that can't be read is left alone.
    internal void Prune(){
        try{PruneCore();}
        catch(Exception e)when(e is IOException or InvalidDataException or JsonException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException){
            StorageProblem?.Invoke("Task history could not be updated on this device.");
        }
    }
    void PruneCore(){
        if(!File.Exists(path))return;
        using var lease=Lease();
        if(!File.Exists(path))return;
        var items=Load(out bool stale);
        if(stale)Save(items);else DropCopies();
    }

    internal Guid? Begin(string request,string? said=null){
        using var lease=Lease();
        if(!File.Exists(path))return null;
        var items=Load();
        var now=Time;
        var (text,whole)=TaskHistoryRules.Keep(request);
        var task=new PastTask(Guid.NewGuid(),text,now,now,TaskOutcome.Interrupted,false,false,whole,[],TaskHistoryRules.Own(said,request));
        items.Add(task);
        Save(items);
        return task.Id;
    }
    void Change(Guid id,Func<PastTask,PastTask> change){
        using var lease=Lease();
        // Turning history off during a task must not bring the file back.
        if(!File.Exists(path))return;
        var items=Load();
        int i=items.FindIndex(t=>t.Id==id);
        if(i<0)return;
        items[i]=change(items[i]) with {Updated=Time};
        Save(items);
    }
    internal void Trace(Guid id)=>Change(id,t=>t with {Traced=true});
    internal void Add(Guid id,PastStep step)=>Change(id,t=>t with {
        Changed=t.Changed || !step.Repeatable,Steps=[..t.Steps.TakeLast(StepCapacity-1),step.Text]});
    internal void Finish(Guid id,TaskOutcome outcome)=>Change(id,t=>t.Outcome==TaskOutcome.Complete?t:t with {Outcome=outcome});
    internal void Remove(Guid id){
        using var lease=Lease();
        if(!File.Exists(path))return;
        var items=Load();
        if(items.RemoveAll(t=>t.Id==id)>0)Save(items);
    }
}
