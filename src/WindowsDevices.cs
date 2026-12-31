using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Decides what to change and reports what Windows says afterwards, not what was sent.</summary>
internal sealed class WindowsDevices(IWindowsHardware hardware)
{
    internal int Tick=100; // Milliseconds between readings. Tests shorten it.
    // One radio change at a time, so a restart can't turn a radio back on after a newer request.
    static readonly SemaphoreSlim radioTurn=new(1,1);

    static string Name(bool wifi)=>wifi?"Wi-Fi":"Bluetooth";
    static string Say(RadioPower state)=>state switch{RadioPower.On=>"on",RadioPower.Off=>"off",RadioPower.Disabled=>"disabled",_=>"in an unknown state"};

    /// <summary>A reason to stop, or null when exactly one usable radio was found.</summary>
    async Task<(string? Stop,RadioPower State)> Ready(bool wifi,CancellationToken token)
    {
        string name=Name(wifi);
        if(!await hardware.AllowRadios(token))
            return("Windows didn’t allow me to control "+name+". You can allow it in Settings under Privacy & security, Radios.",default);
        var radios=await hardware.Radios(wifi,token);
        if(radios.Length==0)return("Windows doesn’t report a "+name+" radio on this PC.",default);
        if(radios.Length>1)return($"This PC has {radios.Length} {name} radios, so I left them alone. Open {name} settings to choose one.",default);
        if(radios[0]==RadioPower.Disabled)return(name+" is disabled by a hardware switch, its driver or a policy.",default);
        return(null,radios[0]);
    }
    async Task<RadioPower> State(bool wifi)
    {
        try{return await hardware.Radios(wifi,CancellationToken.None).ConfigureAwait(false) is [var only]?only:RadioPower.Unknown;}
        catch(Exception){return RadioPower.Unknown;}
    }
    /// <summary>Sends once and waits for the result. A cancelled wait would hide a real change.</summary>
    async Task<(bool Accepted,RadioPower State)> Send(bool wifi,bool on)
    {
        bool accepted;
        // An error after sending doesn't prove that nothing changed, so read the radio either way.
        try{accepted=await hardware.SetRadio(wifi,on).ConfigureAwait(false);}catch(Exception){accepted=false;}
        var wanted=on?RadioPower.On:RadioPower.Off;
        var now=await State(wifi).ConfigureAwait(false);
        for(int i=0;i<(accepted?30:5) && now!=wanted;i++){await Task.Delay(Tick).ConfigureAwait(false);now=await State(wifi).ConfigureAwait(false);}
        return(accepted,now);
    }
    internal async Task<string> SetRadio(bool wifi,bool on,CancellationToken token)
    {
        await radioTurn.WaitAsync(token);
        try{
            string name=Name(wifi),state=on?"on":"off";
            var (stop,before)=await Ready(wifi,token);
            if(stop!=null)return stop;
            if(before==(on?RadioPower.On:RadioPower.Off))return name+" is already "+state+".";
            token.ThrowIfCancellationRequested();
            var (accepted,now)=await Send(wifi,on);
            return now==(on?RadioPower.On:RadioPower.Off)?name+" is "+state+".":
                (accepted?"I asked Windows to turn "+name+" "+state+", but it still reports "+Say(now)+".":"Windows didn’t turn "+name+" "+state+". It reports "+Say(now)+".");
        }finally{radioTurn.Release();}
    }
    internal async Task<string> RestartRadio(bool wifi,CancellationToken token)
    {
        await radioTurn.WaitAsync(token);
        try{
            var (stop,before)=await Ready(wifi,token);
            if(stop!=null)return stop;
            token.ThrowIfCancellationRequested();
            // From here on nothing may stop it: a new request, Stop, or closing Godview. A foreground
            // thread keeps the program running until the radio is back.
            var done=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            new Thread(()=>{
                try{done.SetResult(Restart(wifi,before).GetAwaiter().GetResult());}
                catch(Exception ex){done.SetException(ex);}
            }){IsBackground=false,Name="Radio restart"}.Start();
            return await done.Task;
        }finally{radioTurn.Release();}
    }
    async Task<string> Restart(bool wifi,RadioPower before)
    {
        string name=Name(wifi);
        bool wentOff=before==RadioPower.Off;
        if(!wentOff){
            wentOff=(await Send(wifi,false).ConfigureAwait(false)).State==RadioPower.Off;
            await Task.Delay(Tick*15).ConfigureAwait(false);
        }
        // Turning on is safe to repeat. A late "off" can still arrive, so it must stay on for a moment.
        var now=RadioPower.Unknown;
        for(int attempt=0;attempt<5;attempt++){
            now=(await Send(wifi,true).ConfigureAwait(false)).State;
            if(now==RadioPower.On){
                await Task.Delay(Tick*(wentOff?5:20)).ConfigureAwait(false);
                now=await State(wifi).ConfigureAwait(false);
                if(now==RadioPower.On)break;
            }
            await Task.Delay(Tick*10).ConfigureAwait(false);
        }
        return now!=RadioPower.On?name+" reports "+Say(now)+", and I couldn’t turn it back on. Press Windows+A and select "+name+" to turn it on.":
            wentOff?"I turned "+name+" off and on. It is on again.":name+" never reported that it was off, so it may not have restarted. It is on now.";
    }
    internal async Task<string> ReadRadio(bool wifi,CancellationToken token)
    {
        var radios=await hardware.Radios(wifi,token);
        return radios.Length==0?"Windows doesn’t report a "+Name(wifi)+" radio on this PC.":Name(wifi)+" is "+string.Join(" and ",radios.Select(Say))+".";
    }

    internal string Brightness(WindowsControl request,IntPtr window,CancellationToken token)
    {
        bool read=request.Action=="read";
        var levels=new List<int>();var problems=new List<string>();
        var screens=hardware.Screens(request.Scope,window,token);
        try{
            foreach(var screen in screens){
                token.ThrowIfCancellationRequested();
                if(screen.Read() is not int now)continue;
                if(read){levels.Add(now);continue;}
                // A step never makes the screen too dark to read. Only a named level can, and that asks first.
                int step=request.Action=="share"?now*request.Amount/100-now:request.Amount;
                int wanted=request.Action=="set"?request.Amount:Math.Clamp(now+step,step<0?Math.Min(now,10):0,100);
                bool sent;
                try{sent=screen.Write(wanted);}catch(Exception ex) when(ex is not OperationCanceledException){sent=false;}
                // Monitors apply a change after they acknowledge it.
                int? after=null;
                for(int i=0;i<5;i++){
                    Thread.Sleep(Tick);
                    after=screen.Read()??after;
                    if(after is int level && Math.Abs(level-wanted)<=5)break;
                }
                if(after==null)problems.Add($"I asked for {wanted}%, but couldn’t read the brightness afterwards.");
                else if(Math.Abs(after.Value-wanted)>5)problems.Add((sent?$"I asked for {wanted}%, but ":"The change wasn’t accepted, and ")+$"a screen still reads {after}%.");
                else levels.Add(after.Value);
            }
        }finally{foreach(var screen in screens)screen.Dispose();}
        if(levels.Count==0 && problems.Count==0)return request.Scope=="laptop"?"This PC has no built-in screen that accepts brightness changes.":
            "I couldn’t reach a brightness control for that screen. On an external monitor, turn on DDC/CI in the monitor’s own menu, or use its buttons.";
        string all=string.Join(", ",levels.Distinct().Select(x=>x+"%"));
        string said=levels.Count==0?"":read?"Brightness is "+all+".":levels.Count==1?"Brightness now reads "+all+".":$"Brightness on {levels.Count} screens now reads {all}.";
        return string.Join(" ",problems.Prepend(said).Where(x=>x!=""));
    }

    /// <summary>Null means no app offers a media session for this request, so the existing button route can try.</summary>
    internal async Task<string?> Media(WindowsControl request,CancellationToken token)
    {
        string action=request.Action;
        var players=(await hardware.Players(token)).Where(p=>request.Scope=="" || p.App.Equals(request.Scope,StringComparison.OrdinalIgnoreCase))
            .Select(p=>(Player:p,p.State)).ToArray();
        if(request.Title!=""){
            var match=new List<(IWindowsPlayer Player,PlayerState State)>();
            foreach(var p in players)if(WindowsControl.Fits(request.Title,await p.Player.Title(token)))match.Add(p);
            players=match.ToArray();
        }
        if(players.Length==0)return null;
        var playing=players.Where(p=>p.State==PlayerState.Playing).Select(p=>p.Player).ToArray();
        if(action=="read"){
            var lines=new List<string>();
            foreach(var p in playing.Length>0?playing:players.Take(1).Select(x=>x.Player)){
                string title=await p.Title(token);
                lines.Add(title==""?p.App+" doesn’t say what is playing.":title+(playing.Length>0?" is playing in ":" is paused in ")+p.App+".");
            }
            return string.Join(" ",lines);
        }
        if(action=="play" && playing.Length>0)return playing[0].App+" is already playing.";
        if(action=="pause" && playing.Length==0)return "Nothing is playing"+(request.Scope==""?".":" in "+players[0].Player.App+".");
        var choices=playing.Length>0?playing:players.Select(p=>p.Player).ToArray();
        // "Pause" with two apps playing means silence. Anything else goes to the one Windows lists first, the last one used.
        if(choices.Length>1 && action=="pause"){
            var said=new List<string>();
            foreach(var each in choices)said.Add(await Send(each,action,token));
            return string.Join(" ",said);
        }
        return await Send(choices.FirstOrDefault(p=>p.Can(action))??choices[0],action,token);
    }
    internal static bool Shows(string window,string media)
    {
        static string Plain(string s)=>System.Text.RegularExpressions.Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
        string title=Plain(media.EndsWith('…')?media[..^1]:media),shown=Plain(window);
        if(title.Length<2)return false;
        // The artist can stand behind the title: "Red Mountain by Anna".
        return shown.Contains(title) || title.LastIndexOf(" by ",StringComparison.Ordinal) is >1 and var by && shown.Contains(title[..by]);
    }
    internal async Task<bool> Plays(string app,CancellationToken token)
    {
        try{return (await hardware.Players(token)).Any(p=>p.App==app && p.State==PlayerState.Playing);}catch(Exception)when(!token.IsCancellationRequested){return false;}
    }
    /// <summary>Nothing that this could change: no player at all, or nothing to pause.</summary>
    internal async Task<bool> Silent(string action,CancellationToken token)
    {
        try{var all=await hardware.Players(token);return all.Count==0 || action=="pause" && all.All(p=>p.State!=PlayerState.Playing);}catch(Exception)when(!token.IsCancellationRequested){return true;}
    }
    /// <summary>Plays or pauses what the window in front shows. Windows knows a browser's tab only by its title, and an older tab can have the same one,
    /// so the page itself comes first when it shows how its video stands.</summary>
    /// <param name="page">Presses the page's own button if that is clear, and tells which button it showed.</param>
    internal async Task<(string? Done,string Shows)> InFront(string app,string title,string action,Func<(string? Done,string Shows)> page,CancellationToken token)
    {
        var (done,shows)=await Task.Run(page,token);
        // It plays already. Another tab that stands still isn't meant.
        if(done==null && action=="play" && shows=="pause")done=Desktop.AlreadyPlaying;
        if(done==null && app!="")done=Elsewhere(await Loaded(app,action,token,title),app,shows);
        return (done,shows);
    }
    /// <summary>The video in front stood still already, so what Windows paused was another one.</summary>
    internal static string? Elsewhere(string? done,string app,string shows)=>shows=="play" && done=="Paused "+app+"."?"Paused another tab in "+app+".":done;
    /// <summary>Plays or pauses what this one app has loaded. Null when it has nothing, so the page's own button can be tried.</summary>
    internal async Task<string?> Loaded(string app,string action,CancellationToken token,string? window=null)
    {
        IWindowsPlayer[] players;
        try{players=(await hardware.Players(token)).Where(p=>p.App==app).ToArray();}catch(Exception)when(!token.IsCancellationRequested){return null;}
        // A browser lists the tab that made sound last. With a window title, only what that window shows counts.
        if(window!=null){
            var shown=new List<IWindowsPlayer>();
            foreach(var p in players)try{if(Shows(window,await p.Title(token)))shown.Add(p);}catch(Exception)when(!token.IsCancellationRequested){}
            players=shown.ToArray();
        }
        if(players.Length==0)return null;
        bool playing=players.Any(p=>p.State==PlayerState.Playing);
        if(action=="play" && playing)return "It’s already playing.";
        if(action=="pause" && !playing)return null; // Another app can be the one that is heard.
        var one=players.FirstOrDefault(p=>(p.State==PlayerState.Playing)==(action=="pause") && p.Can(action));
        return one==null?null:await Send(one,action,token);
    }
    /// <summary>Everything that Windows knows as a player, and which one the window in front shows.</summary>
    internal async Task<(IWindowsPlayer[] Players,PlayerPick.Seen[] Seen)> Listed(string app,string title,CancellationToken token)
    {
        IWindowsPlayer[] players;
        try{players=(await hardware.Players(token)).ToArray();}catch(Exception)when(!token.IsCancellationRequested){return ([],[]);}
        var seen=new List<PlayerPick.Seen>();var kept=new List<IWindowsPlayer>();
        foreach(var p in players)try{
            seen.Add(new(p.App,await p.Kind(token),p.State==PlayerState.Playing,p.App==app && (PlayerPick.Music(app) || Shows(title,await p.Title(token)))));
            kept.Add(p);
        }catch(Exception)when(!token.IsCancellationRequested){}
        return (kept.ToArray(),seen.ToArray());
    }
    /// <summary>Jumps and looks whether it arrived. Null when the player doesn't let Windows do it.</summary>
    internal async Task<string?> Skip(IWindowsPlayer player,PlayerJob job,CancellationToken token)
    {
        if(player.Times is not {} was || !player.Can("replay"))return null;
        if(job.Do==PlayerDo.GoTo && job.Amount>was.End+1)return $"It is only {PlayerJob.Clock(was.End)} long.";
        // Not onto the very end: the next video would start.
        double to=Math.Clamp(job.Do==PlayerDo.GoTo?job.Amount:was.At+job.Amount,0,Math.Max(0,was.End-1));
        token.ThrowIfCancellationRequested();
        // Sent once. A second try could jump twice.
        if(!await player.Seek(to))return null;
        for(int i=0;i<15;i++){
            await Task.Delay(120,token);
            if(player.Times is {} now && Math.Abs(now.At-to)<3 && (Math.Abs(to-was.At)<3 || Math.Abs(now.At-was.At)>Math.Abs(to-was.At)/2))return $"Now at {PlayerJob.Clock(now.At)}.";
        }
        return $"I told {player.App} to go to {PlayerJob.Clock(to)}, but I can’t see that it did.";
    }
    /// <summary>Null when the player doesn't let Windows change its speed.</summary>
    internal async Task<string?> Speed(IWindowsPlayer player,PlayerJob job,CancellationToken token)
    {
        double[] steps=[0.5,0.75,1,1.25,1.5,1.75,2];
        double now=player.Times?.Rate is >0 and var r?r:1,to=job.Amount;
        if(job.Step){
            int pick=PlayerJob.PickSpeed(steps.Select(x=>(double?)x).ToArray(),job,now);
            if(pick<0)return null;
            to=steps[pick];
        }
        token.ThrowIfCancellationRequested();
        if(!await player.Speed(to))return null;
        return await Reached(player,to,token)?(to==1?"Playing at normal speed.":$"Playing at {PlayerJob.Times(to)}."):$"I told {player.App} to play at {PlayerJob.Times(to)}, but I can’t see that it does.";
    }
    static async Task<bool> Reached(IWindowsPlayer player,double rate,CancellationToken token)
    {
        for(int i=0;i<12;i++){if(player.Times?.Rate is {} r && Math.Abs(r-rate)<0.011)return true;await Task.Delay(120,token);}
        return false;
    }
    internal Task<string> Step(IWindowsPlayer player,string action,CancellationToken token)=>Send(player,action,token);
    async Task<string> Send(IWindowsPlayer player,string action,CancellationToken token)
    {
        string app=player.App;
        if(!player.Can(action))return app+" doesn’t offer that right now.";
        string before=action is "next" or "previous"?await player.Title(token):"";
        token.ThrowIfCancellationRequested();
        // Send once. If the result is unknown, say so and let the person look before trying again.
        bool? sent;
        try{sent=await player.Send(action);}catch(Exception){sent=null;}
        if(sent==false)return app+" didn’t accept that. I didn’t try again.";
        if(action=="replay"){
            if(sent==null)return "I asked "+app+" to start again from the beginning once, but couldn’t confirm it.";
            // Paused, it would only stand at the beginning.
            if(player.State!=PlayerState.Playing){
                token.ThrowIfCancellationRequested();
                if(!player.Can("play"))return "I went back to the beginning, but "+app+" can’t be started from here.";
                try{
                    if(!await player.Send("play"))return "I went back to the beginning, but "+app+" didn’t start playing.";
                }catch(Exception) when(!token.IsCancellationRequested){
                    return "I went back to the beginning in "+app+", but I can’t tell whether it plays.";
                }
            }
            return "From the beginning"+(await player.Title(CancellationToken.None) is {Length:>0} title?": "+title+".":", in "+app+".");
        }
        for(int i=0;i<20;i++){
            try{
                if(action is "pause" or "play"){
                    var now=player.State;
                    if(action=="play"?now==PlayerState.Playing:now is PlayerState.Paused or PlayerState.Stopped)return (action=="play"?"Playing in ":"Paused ")+app+".";
                }else if(before!="" && await player.Title(CancellationToken.None) is {Length:>0} after && after!=before)return "Now "+after+".";
            }catch(Exception){} // The player can close while it changes.
            await Task.Delay(Tick);
        }
        return action is "pause" or "play"?app+" didn’t confirm that it "+(action=="play"?"started":"paused")+". I asked once. Please check it before asking again.":
            "I asked "+app+" for the "+action+" track once, but couldn’t confirm that it changed. Please check it before asking again.";
    }
}
