using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum TaskOutcome{Interrupted,Ended,Complete}

// Changed stays true once any step could have altered something, even after
// older step descriptions are trimmed.
internal sealed record PastTask(Guid Id,string Request,DateTimeOffset Started,DateTimeOffset Updated,
    TaskOutcome Outcome,bool Traced,bool Changed,List<string> Steps);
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

    // Keep what kind of step ran, never typed text, page titles or window names.
    internal static PastStep Step(string description,Func<string,bool> sensitive){
        var click=Regex.Match(description,@"^Click (?<kind>\w+) “(?<label>.*?)” in ",RegexOptions.Singleline);
        if(click.Success){
            string kind=click.Groups["kind"].Value,label=click.Groups["label"].Value;
            bool guarded=sensitive(label);
            bool named=!guarded && label.Length is >0 and <=40 && (kind is "Button" or "MenuItem" or "CheckBox" or "RadioButton");
            return new(named?$"Clicked {kind} “{label}”":$"Clicked a {kind}",!guarded && (kind is "TabItem" or "Hyperlink"));
        }
        if(description.StartsWith("Click ",StringComparison.Ordinal))return new("Clicked a point",false);
        if(description.StartsWith("Type ",StringComparison.Ordinal))return new("Typed text",false);
        if(description.StartsWith("Open ",StringComparison.Ordinal))
            return new("Opened "+Regex.Replace(description[5..],@" \(may .*\)$",""),true);
        if(description.StartsWith("Switch to ",StringComparison.Ordinal))return new("Switched windows",true);
        if(description.StartsWith("Scroll ",StringComparison.Ordinal))return new("Scrolled",true);
        var key=Regex.Match(description,@"^Press (?<key>\S+) in ");
        if(key.Success)return new("Pressed "+key.Groups["key"].Value,
            Regex.IsMatch(key.Groups["key"].Value,@"^(?:tab|shift\+tab|home|end|pageup|pagedown|left|right|up|down|ctrl\+f)$",Options));
        // An action this file does not know may have changed something.
        return new("Did another step",false);
    }

    internal static PastTask? Unfinished(IEnumerable<PastTask> items)=>
        items.Where(t=>t.Outcome!=TaskOutcome.Complete && (t.Traced || t.Outcome==TaskOutcome.Interrupted))
             .OrderByDescending(t=>t.Updated).FirstOrDefault();

    // Start again from the current screen only when every recorded step is safe
    // to repeat. Otherwise the person decides what is left.
    internal static (string? Request,string Reply) Resume(PastTask? task,DateTimeOffset now){
        if(task==null)return (null,"There is no unfinished task to resume.");
        if(now-task.Updated>TimeSpan.FromHours(12))return (null,$"The last unfinished task is from {task.Updated.LocalDateTime:g}: “{task.Request}” Ask for it again if you still want it.");
        if(!task.Traced)return (null,$"“{task.Request}” was interrupted and I didn’t record its steps. Check the result, then ask again if you still want it.");
        if(task.Changed)return (null,$"“{task.Request}” stopped after steps I shouldn’t repeat:\n{string.Join("\n",task.Steps.TakeLast(6))}\nCheck the result, then tell me what is left.");
        return (task.Request,"");
    }

    internal static string Describe(IReadOnlyList<PastTask> items,DateTimeOffset now){
        if(items.Count==0)return "Task history is on. Nothing is saved yet.";
        static string Age(TimeSpan t)=>t.TotalMinutes<1?"just now":t.TotalHours<1?$"{(int)t.TotalMinutes} min ago":t.TotalDays<1?$"{(int)t.TotalHours} h ago":$"{(int)t.TotalDays} d ago";
        return string.Join("\n",items.OrderByDescending(t=>t.Updated).Take(8).Select(t=>
            $"{t.Outcome switch{TaskOutcome.Complete=>"Reported complete",TaskOutcome.Ended=>"Ended",_=>"Interrupted"}} · {Age(now-t.Updated)} · {t.Request}"+
            (t.Steps.Count>0?$" · {t.Steps.Count} step{(t.Steps.Count==1?"":"s")}":"")))+
            "\nSay “resume my last task” or “clear task history”.";
    }
}

// The file itself is the setting. No file means nothing is recorded, and turning
// history off deletes everything that was saved.
internal sealed class TaskHistory(string path,Func<byte[],byte[]> protect,Func<byte[],byte[]> unprotect,Func<DateTimeOffset>? clock=null){
    internal const int Capacity=30,StepCapacity=40,MaxBytes=1024*1024;
    internal static readonly TimeSpan Retention=TimeSpan.FromDays(7);
    readonly string path=Path.GetFullPath(path);
    DateTimeOffset Time=>clock?.Invoke()??DateTimeOffset.UtcNow;

    internal bool Enabled=>File.Exists(path);

    FileStream Lease(){
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    }

    List<PastTask> Load(){
        byte[] data;
        using(var stream=File.OpenRead(path)){
            if(stream.Length>MaxBytes)throw new InvalidDataException("Task history is too large.");
            data=new byte[stream.Length];
            stream.ReadExactly(data);
        }
        var file=JsonSerializer.Deserialize<PastTasks>(unprotect(data));
        if(file?.Version!=1 || file.Items==null || file.Items.Any(t=>t==null || t.Id==Guid.Empty || string.IsNullOrWhiteSpace(t.Request) || t.Steps==null))
            throw new InvalidDataException("Task history is not readable.");
        var oldest=Time-Retention;
        return file.Items.Where(t=>t.Updated>=oldest).ToList();
    }

    void Save(List<PastTask> items){
        items=items.OrderByDescending(t=>t.Updated).Take(Capacity).ToList();
        var data=protect(JsonSerializer.SerializeToUtf8Bytes(new PastTasks(1,items)));
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllBytes(temp,data);
            File.Move(temp,path,true);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }

    internal void TurnOn(){
        using var lease=Lease();
        if(!File.Exists(path))Save([]);
    }
    internal void TurnOff(){
        using var lease=Lease();
        File.Delete(path);
    }
    // Clearing also recovers from a file that can no longer be read.
    internal void Clear(){
        using var lease=Lease();
        if(File.Exists(path))Save([]);
    }
    internal IReadOnlyList<PastTask> List(){
        using var lease=Lease();
        return File.Exists(path)?Load():[];
    }

    internal Guid? Begin(string request){
        using var lease=Lease();
        if(!File.Exists(path))return null;
        var items=Load();
        var now=Time;
        var task=new PastTask(Guid.NewGuid(),request.Length>300?request[..300]:request,now,now,TaskOutcome.Interrupted,false,request.Length>300,[]);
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
