using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup
{
    /// <summary>What goes back at its time: "darker for an hour". In memory only. After a restart the kept sentence does it.</summary>
    sealed record Held(string Kind,WaitingItem Item,Func<CancellationToken,Task<bool>> Same,Func<CancellationToken,Task<string>> Back);
    readonly System.Collections.Generic.List<Held> held=new();
    static readonly DelayedAct LeftAlone=new(null,null);

    Func<Task<DelayedAct?>>? GoingBack(WaitingItem item)=>held.Find(h=>h.Item==item) is not {} mine?null:async()=>
        await mine.Same(CancellationToken.None)?new(null,(_,_,ct)=>{held.Remove(mine);return mine.Back(ct);}):LeftAlone;

    /// <summary>The level that these words ask for, or null when they are about something else.</summary>
    static (int Level,string? Question)? SoundLevel(string what,int now)
    {
        if(VolumeRequest.Read(what) is {} volume)return (volume.Target(now),volume.Question(now));
        string? plain=SoundRequest.Resolve(what);
        if(plain is "volume up" or "volume down")return (Math.Clamp(now+(plain=="volume up"?HowMuch.Bit:-HowMuch.Bit),0,100),null);
        if(plain!=null && Regex.Match(plain,"^set volume to (\\d+)%$") is {Success:true} exactly)return int.Parse(exactly.Groups[1].Value) is <VolumeRequest.Loud and int exact?(exact,null):null;
        return (Actions.Volume.DirectLevel(Actions.CommandText(what).ToLowerInvariant()) is <VolumeRequest.Loud and int level?level:(int?)null) is {} set?(set,null):null;
    }
    /// <summary>"Volume 20 for an hour", "darker until nine", "night light for two hours". Null when the words are about something else.</summary>
    async Task<string?> HoldTurn(string q,string what,DateTimeOffset due,IntPtr target,CancellationToken token)
    {
        if(Intent.IsDiscussion(q) || Intent.MicCheck(q) || WindowsControl.OnlyAsks(q) || Told.Only(q))return null;
        string cmd=Actions.CommandText(what).TrimEnd('.','?','!');
        string? question=null;string kind,summary,back;
        Func<CancellationToken,Task<string>> run;Func<CancellationToken,Task<bool>> same;Func<CancellationToken,Task<string>> undo;
        if(SystemJob.NightLight(what) is {} night){
            string other=night.Action=="on"?"off":"on";
            kind="night light";summary=night.Summary;back="turn "+other+" night light";
            if(await Task.Run(()=>SystemJobs.Night("read",token),token)==$"Night light is {night.Action}.")return $"Night light is {night.Action} already, so I set up nothing.";
            run=ct=>Task.Run(()=>SystemJobs.Night(night.Action,ct),ct);
            same=async ct=>await Task.Run(()=>SystemJobs.Night("read",ct),ct)==$"Night light is {night.Action}.";
            undo=ct=>Task.Run(()=>SystemJobs.Night(other,ct),ct);
        }
        else if(SoundLevel(what,0)!=null && Actions.Volume.Current() is var now && SoundLevel(what,now) is {} sound){
            if(sound.Level==now)return $"The volume is {now}% already, so I set up nothing.";
            kind="volume";question=sound.Question;summary=$"Set the volume to {sound.Level}%?";back="set the volume to "+now;
            run=_=>{Actions.Volume.Apply(null,sound.Level);return Task.FromResult(Actions.Volume.Read().Text);};
            same=_=>Task.FromResult(Math.Abs(Actions.Volume.Current()-sound.Level)<=1);
            undo=_=>{Actions.Volume.Apply(null,now);return Task.FromResult(Actions.Volume.Read().Text);};
        }
        else if(WindowsControl.Parse(cmd,Actions.SpokenNumber) is {Kind:"brightness",Action:not "read"} light && !(WindowsControl.Bare(cmd) && Desktop.MakesTitles(target))){
            async Task<int?> Level(CancellationToken ct)=>Regex.Match(await Task.Run(()=>WindowsWork.Brightness(new("brightness","read",0,light.Scope),target,ct),ct),@"^Brightness is (\d+)%\.$") is {Success:true} m?int.Parse(m.Groups[1].Value):null;
            if(await Level(token) is not {} before)return "I can’t read one brightness for that, so I couldn’t put it back later. I changed nothing. Name one screen, such as “the laptop screen”.";
            kind="brightness "+light.Scope;question=light.Warning;summary=light.Summary;back=$"set the brightness to {before}";
            int? reached=null;
            run=async ct=>{string said=await Task.Run(()=>WindowsWork.Brightness(light,target,ct),ct);reached=await Level(ct);return said;};
            same=async ct=>reached is {} there && await Level(ct) is {} seen && Math.Abs(seen-there)<=2;
            undo=ct=>Task.Run(()=>WindowsWork.Brightness(new("brightness","set",before,light.Scope),target,ct),ct);
        }
        else return null;
        if(waiting.Full)return $"{WaitingList.Most} things are already waiting. Cancel one first.";
        return await Everyday(q,question,summary,"Continue",async ct=>{
            await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Acting");
            // Twice in a row, "darker for an hour" goes back to how it was before the first one.
            var first=held.Find(h=>h.Kind==kind && waiting.Has(h.Item));
            if(first!=null && !await first.Same(ct))first=null;
            string said=await run(ct);
            // Nothing changed, so nothing has to go back.
            if(!await same(ct))return said;
            foreach(var old in held.FindAll(h=>h.Kind==kind))waiting.Remove(old.Item);
            held.RemoveAll(h=>h.Kind==kind || !waiting.Has(h.Item));
            var item=waiting.Add(new(DelayKind.Action,first?.Item.Text??back,due),DateTimeOffset.UtcNow);
            held.Add(new(kind,item,same,first?.Back??undo));WaitingChanged();
            return $"{said} It goes back {Clock(due)}, unless you change it before then.";
        },token);
    }
}
