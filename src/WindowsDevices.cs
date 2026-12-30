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
            if(now==(on?RadioPower.On:RadioPower.Off))UndoLog.Add(new("setting","turned "+name+" "+state,To:wifi?"wifi":"bluetooth",Before:on?"off":"on",After:state,
                Why:on?"turns "+name+" off, which can disconnect what uses it":null){Asks=on});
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
        var levels=new List<int>();var problems=new List<string>();int at=-1;
        var screens=hardware.Screens(request.Scope,window,token);
        try{
            foreach(var screen in screens){
                at++;token.ThrowIfCancellationRequested();
                if(screen.Read() is not int now)continue;
                if(read){levels.Add(now);continue;}
                // A step never makes the screen too dark to read. Only a named level can, and that asks first.
                int wanted=request.Action=="set"?request.Amount:Math.Clamp(now+request.Amount,request.Amount<0?Math.Min(now,10):0,100);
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
                else{
                    levels.Add(after.Value);
                    if(after!=now)UndoLog.Add(new("setting",$"changed the brightness from {now}% to {after}%",To:$"{request.Scope}|{window}|{at}|{screens.Count}",Before:now.ToString(),After:after.ToString()));
                }
            }
        }finally{foreach(var screen in screens)screen.Dispose();}
        if(levels.Count==0 && problems.Count==0)return request.Scope=="laptop"?"This PC has no built-in screen that accepts brightness changes.":
            "I couldn’t reach a brightness control for that screen. On an external monitor, turn on DDC/CI in the monitor’s own menu, or use its buttons.";
        string all=string.Join(", ",levels.Distinct().Select(x=>x+"%"));
        string said=levels.Count==0?"":read?"Brightness is "+all+".":levels.Count==1?"Brightness now reads "+all+".":$"Brightness on {levels.Count} screens now reads {all}.";
        return string.Join(" ",problems.Prepend(said).Where(x=>x!=""));
    }

    /// <summary>Null when it was put back. Anything the person changed since is left alone.</summary>
    internal async Task<string?> RadioBack(UndoStep step,CancellationToken token)
    {
        bool wifi=step.To=="wifi";
        if(await State(wifi)!=(step.After=="on"?RadioPower.On:RadioPower.Off))return "it changed since";
        await SetRadio(wifi,step.Before=="on",token);
        return await State(wifi)==(step.Before=="on"?RadioPower.On:RadioPower.Off)?null:"Windows didn’t change it";
    }
    internal string? BrightnessBack(UndoStep step,CancellationToken token)
    {
        var place=step.To!.Split('|');int at=int.Parse(place[2]),wanted=int.Parse(step.Before!);
        var screens=hardware.Screens(place[0],(IntPtr)long.Parse(place[1]),token);
        try{
            if(screens.Count!=int.Parse(place[3]))return "the screens changed since";
            if(screens[at].Read() is not int now || Math.Abs(now-int.Parse(step.After!))>1)return "it changed since";
            screens[at].Write(wanted);
            for(int i=0;i<5;i++){Thread.Sleep(Tick);if(screens[at].Read() is int level && Math.Abs(level-wanted)<=5)return null;}
            return "the screen didn’t change";
        }finally{foreach(var screen in screens)screen.Dispose();}
    }

    /// <summary>Null means no app offers a media session for this request, so the existing button route can try.</summary>
    internal async Task<string?> Media(WindowsControl request,CancellationToken token)
    {
        string action=request.Action;
        var players=(await hardware.Players(token)).Where(p=>request.Scope=="" || p.App.Equals(request.Scope,StringComparison.OrdinalIgnoreCase))
            .Select(p=>(Player:p,p.State)).ToArray();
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
        if(choices.Length>1)return Which(action,choices,playing.Length>0);
        var player=choices[0];string app=player.App;
        if(!player.Can(action))return app+" doesn’t offer that right now.";
        string before=action is "next" or "previous"?await player.Title(token):"";
        token.ThrowIfCancellationRequested();
        // Send once. If the result is unknown, say so and let the person look before trying again.
        bool? sent;
        try{sent=await player.Send(action);}catch(Exception){sent=null;}
        if(sent==false)return app+" didn’t accept that. I didn’t try again.";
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
    static string Which(string action,IWindowsPlayer[] choices,bool playing)
    {
        string say=playing?" playing":" paused";
        var apps=choices.Select(p=>p.App).Distinct().ToArray();
        if(apps.Length==1)return $"{apps[0]} has {choices.Length} players{say}. Please choose the one you mean in its own window.";
        string example=apps.Select(a=>action switch{"pause"=>"pause "+a,"play"=>"resume "+a,_=>action+" song on "+a})
            .FirstOrDefault(x=>WindowsControl.Parse(x,_=>null)!=null)??"";
        return "More than one app is"+say+": "+string.Join(" and ",apps)+"."+(example==""?" Please choose the one you mean in its own window.":" Say which one, for example “"+example+"”.");
    }
}
