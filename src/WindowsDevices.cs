using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Radios;
using Windows.Media.Control;
using PlaybackStatus=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace DrewOrbit;

/// <summary>Direct Windows controls. Every reply reports what Windows says afterwards, not what was sent.</summary>
internal static class WindowsDevices
{
    // Call from the UI thread: Windows can show a permission question for radio access.
    internal static async Task<string> SetRadio(bool wifi,bool on,CancellationToken token)
    {
        string name=wifi?"Wi-Fi":"Bluetooth",state=on?"on":"off";
        if(await Radio.RequestAccessAsync().AsTask(token)!=RadioAccessStatus.Allowed)
            return "Windows didn’t allow me to control "+name+". You can allow it in Settings under Privacy & security, Radios.";
        var radios=await Find(wifi,token);
        if(radios.Length==0)return "Windows doesn’t report a "+name+" radio on this PC.";
        if(radios.Length>1)return $"This PC has {radios.Length} {name} radios, so I left them alone. Open {name} settings to choose one.";
        var radio=radios[0];
        if(radio.State==RadioState.Disabled)return name+" is disabled by a hardware switch, its driver or a policy.";
        var wanted=on?RadioState.On:RadioState.Off;
        if(radio.State==wanted)return name+" is already "+state+".";
        token.ThrowIfCancellationRequested();
        // Once sent, always wait for the result. A cancelled wait would hide a real change.
        var access=await radio.SetStateAsync(wanted);
        if(access!=RadioAccessStatus.Allowed)return "Windows refused to turn "+name+" "+state+".";
        for(int i=0;i<30 && radio.State!=wanted;i++)await Task.Delay(100);
        return radio.State==wanted?name+" is "+state+".":"I asked Windows to turn "+name+" "+state+", but it still reports "+Say(radio.State)+".";
    }
    internal static async Task<string> RestartRadio(bool wifi,CancellationToken token)
    {
        string name=wifi?"Wi-Fi":"Bluetooth";
        string off=await SetRadio(wifi,false,token);
        if(off!=name+" is off." && off!=name+" is already off.")return off;
        // Never leave the radio off because the person started talking.
        await Task.Delay(1500);
        string on=await SetRadio(wifi,true,CancellationToken.None);
        return on==name+" is on."?"I turned "+name+" off and on. It is on again.":on;
    }
    internal static async Task<string> ReadRadio(bool wifi,CancellationToken token)
    {
        string name=wifi?"Wi-Fi":"Bluetooth";
        var radios=await Find(wifi,token);
        return radios.Length==0?"Windows doesn’t report a "+name+" radio on this PC.":name+" is "+string.Join(" and ",radios.Select(r=>Say(r.State)))+".";
    }
    static async Task<Radio[]> Find(bool wifi,CancellationToken token)=>
        (await Radio.GetRadiosAsync().AsTask(token)).Where(r=>r.Kind==(wifi?RadioKind.WiFi:RadioKind.Bluetooth)).ToArray();
    static string Say(RadioState state)=>state switch{RadioState.On=>"on",RadioState.Off=>"off",RadioState.Disabled=>"disabled",_=>"in an unknown state"};

    /// <summary>
    /// "" uses the display that holds the window, and the built-in panel when that display cannot be controlled.
    /// Runs off the UI thread because monitors answer slowly.
    /// </summary>
    internal static string Brightness(WindowsControl request,IntPtr window,CancellationToken token)
    {
        int Target(int now)=>request.Action=="set"?request.Amount:Math.Clamp(now+request.Amount,request.Amount<0?Math.Min(now,10):0,100);
        bool read=request.Action=="read";
        var results=new List<int>();
        if(request.Scope!="laptop"){
            var handles=new List<IntPtr>();
            if(request.Scope is "all" or "external")EnumDisplayMonitors(0,0,(IntPtr m,IntPtr _,IntPtr _,IntPtr _)=>{handles.Add(m);return true;},0);
            else handles.Add(MonitorFromWindow(window,2));
            foreach(var handle in handles){token.ThrowIfCancellationRequested();External(handle,read?null:Target,results,token);}
        }
        int external=results.Count;
        if(request.Scope is "all" or "laptop" || request.Scope=="" && external==0)Panel(read?null:Target,results,token);
        if(results.Count==0)return request.Scope=="laptop"?"This PC has no built-in screen that accepts brightness changes.":
            "I couldn’t reach a brightness control. On an external monitor, turn on DDC/CI in the monitor’s own menu, or use its buttons.";
        string levels=string.Join(", ",results.Distinct().Select(x=>x+"%"));
        return read?"Brightness is "+levels+".":results.Count==1?"Brightness now reads "+levels+".":$"Brightness on {results.Count} screens now reads {levels}.";
    }
    static void Panel(Func<int,int>? target,List<int> results,CancellationToken token)
    {
        try{
            int? now=Read();
            if(now==null)return;
            if(target!=null){
                token.ThrowIfCancellationRequested();
                using var methods=new ManagementObjectSearcher(@"root\wmi","SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE");
                using var found=methods.Get();
                foreach(ManagementObject panel in found)using(panel)panel.InvokeMethod("WmiSetBrightness",new object[]{1u,(byte)target(now.Value)});
                Thread.Sleep(120);
                now=Read()??now;
            }
            results.Add(now.Value);
        }catch(Exception ex) when(ex is ManagementException or COMException or UnauthorizedAccessException){}
        static int? Read(){
            using var search=new ManagementObjectSearcher(@"root\wmi","SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE");
            using var found=search.Get();
            foreach(ManagementObject panel in found)using(panel)return Convert.ToInt32(panel["CurrentBrightness"]);
            return null;
        }
    }
    static void External(IntPtr monitor,Func<int,int>? target,List<int> results,CancellationToken token)
    {
        if(monitor==0 || !GetNumberOfPhysicalMonitorsFromHMONITOR(monitor,out uint count) || count==0)return;
        var screens=new PhysicalMonitor[count];
        if(!GetPhysicalMonitorsFromHMONITOR(monitor,count,screens))return;
        try{
            foreach(var screen in screens){
                if(!GetMonitorBrightness(screen.Handle,out uint min,out uint now,out uint max) || max<=min)continue;
                int Percent(uint value)=>(int)Math.Round((value-(double)min)*100/(max-min));
                if(target!=null){
                    token.ThrowIfCancellationRequested();
                    if(!SetMonitorBrightness(screen.Handle,min+(uint)Math.Round((max-min)*target(Percent(now))/100.0)))continue;
                    Thread.Sleep(80); // Monitors apply a DDC/CI change after they acknowledge it.
                    if(!GetMonitorBrightness(screen.Handle,out _,out now,out _))continue;
                }
                results.Add(Percent(now));
            }
        }finally{DestroyPhysicalMonitors(count,screens);}
    }

    /// <summary>Null means no app offers a media session for this request, so the existing button route can try.</summary>
    internal static async Task<string?> Media(WindowsControl request,CancellationToken token)
    {
        var manager=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask(token);
        var sessions=manager.GetSessions().Where(s=>request.Scope=="" || App(s).Contains(request.Scope,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(sessions.Length==0)return null;
        PlaybackStatus Status(GlobalSystemMediaTransportControlsSession s)=>s.GetPlaybackInfo().PlaybackStatus;
        var playing=sessions.Where(s=>Status(s)==PlaybackStatus.Playing).ToArray();
        if(playing.Length>1 && request.Action is ("pause" or "next" or "previous"))
            return "More than one app is playing: "+string.Join(" and ",playing.Select(App).Distinct())+". Say which one, for example “pause "+App(playing[0])+"”.";
        var current=manager.GetCurrentSession();
        var session=playing.FirstOrDefault()??sessions.FirstOrDefault(s=>s.SourceAppUserModelId==current?.SourceAppUserModelId)??sessions[0];
        if(request.Action=="read"){
            string title=await Title(session,token);
            return title==""?App(session)+" doesn’t say what is playing.":title+(Status(session)==PlaybackStatus.Playing?" is playing in ":" is paused in ")+App(session)+".";
        }
        if(request.Action is "pause" or "play"){
            var wanted=request.Action=="play"?PlaybackStatus.Playing:PlaybackStatus.Paused;
            if(Status(session)==wanted)return App(session)+" is already "+(request.Action=="play"?"playing.":"paused.");
            if(request.Action=="pause" && playing.Length==0)return "Nothing is playing.";
            bool sent=request.Action=="play"?await session.TryPlayAsync():await session.TryPauseAsync();
            for(int i=0;sent && i<30;i++){
                if(Status(session)==wanted)return (request.Action=="play"?"Playing in ":"Paused ")+App(session)+".";
                await Task.Delay(50);
            }
            return App(session)+" didn’t confirm that it "+(request.Action=="play"?"started.":"paused.");
        }
        string before=await Title(session,token);
        if(!(request.Action=="next"?await session.TrySkipNextAsync():await session.TrySkipPreviousAsync()))
            return App(session)+" didn’t accept a track change.";
        for(int i=0;i<20;i++){
            await Task.Delay(100,token);
            string after=await Title(session,token);
            if(after!="" && after!=before)return "Now "+after+".";
        }
        return "I asked "+App(session)+" for the "+request.Action+" track. The title hasn’t changed yet.";
    }
    static async Task<string> Title(GlobalSystemMediaTransportControlsSession session,CancellationToken token)
    {
        var media=await session.TryGetMediaPropertiesAsync().AsTask(token);
        string title=Plain(media?.Title),artist=Plain(media?.Artist);
        return title==""?"":artist==""?title:title+" by "+artist;
    }
    // Titles come from web pages and files. Show them as short, plain text only.
    internal static string Plain(string? text)
    {
        text=Regex.Replace(Regex.Replace(text??"",@"[\p{Cc}\p{Cf}]"," "),@"\s+"," ").Trim();
        return text.Length>80?text[..79]+"…":text;
    }
    static string App(GlobalSystemMediaTransportControlsSession session)=>AppName(session.SourceAppUserModelId);
    internal static string AppName(string id)
    {
        foreach(var (part,name) in new[]{("spotify","Spotify"),("chrome","Chrome"),("msedge","Edge"),("firefox","Firefox"),("brave","Brave"),("vlc","VLC"),
            ("zunemusic","Media Player"),("applemusic","Apple Music"),("itunes","iTunes"),("tidal","Tidal"),("deezer","Deezer"),("amazonmusic","Amazon Music")})
            if(id.Replace(" ","").Contains(part,StringComparison.OrdinalIgnoreCase))return name;
        string last=Plain(Regex.Replace(id.Split('!')[0].Split('\\')[^1],@"(?i)\.exe$|_[a-z0-9]{13}$",""));
        return last==""?"The player":last;
    }

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct PhysicalMonitor{public IntPtr Handle;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Description;}
    delegate bool MonitorProc(IntPtr monitor,IntPtr dc,IntPtr area,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,MonitorProc each,IntPtr data);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
    [DllImport("dxva2.dll",SetLastError=true)] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor,out uint count);
    [DllImport("dxva2.dll",SetLastError=true)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor,uint count,[Out] PhysicalMonitor[] monitors);
    [DllImport("dxva2.dll",SetLastError=true)] static extern bool DestroyPhysicalMonitors(uint count,PhysicalMonitor[] monitors);
    [DllImport("dxva2.dll",SetLastError=true)] static extern bool GetMonitorBrightness(IntPtr monitor,out uint min,out uint now,out uint max);
    [DllImport("dxva2.dll",SetLastError=true)] static extern bool SetMonitorBrightness(IntPtr monitor,uint value);
}
