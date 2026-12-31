using System;
using System.Collections.Generic;
using System.Diagnostics;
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

internal enum RadioPower{Unknown,On,Off,Disabled}
internal enum PlayerState{Other,Playing,Paused,Stopped}
internal interface IWindowsScreen:IDisposable
{
    int? Read();
    bool Write(int percent);
}
internal interface IWindowsPlayer
{
    string App{get;}
    PlayerState State{get;}
    bool Can(string action);
    Task<string> Title(CancellationToken token);
    Task<bool> Send(string action);
    /// <summary>Where it stands now, how long it is and how fast it runs, in seconds. Null when the player doesn't say. Rate 0: it stands still.</summary>
    (double At,double End,double Rate)? Times=>null;
    /// <summary>"music", "video" or "".</summary>
    Task<string> Kind(CancellationToken token)=>Task.FromResult("");
    Task<bool> Seek(double seconds)=>Task.FromResult(false);
    /// <summary>False when the player doesn't let Windows change its speed.</summary>
    Task<bool> Speed(double rate)=>Task.FromResult(false);
}
/// <summary>
/// The only place that changes Windows for these requests. Tests replace all of it with a recorder,
/// so no check can switch off a radio, dim a screen, touch a player or open Settings.
/// </summary>
internal interface IWindowsHardware
{
    Task<bool> AllowRadios(CancellationToken token);
    Task<RadioPower[]> Radios(bool wifi,CancellationToken token);
    Task<bool> SetRadio(bool wifi,bool on);
    IReadOnlyList<IWindowsScreen> Screens(string scope,IntPtr window,CancellationToken token);
    Task<IReadOnlyList<IWindowsPlayer>> Players(CancellationToken token);
    void OpenPage(string uri);
    string Sound();
    void Unmute();
    /// <summary>Minimizes every window, or puts those windows back. Closes nothing.</summary>
    /// <summary>What was seen afterwards.</summary>
    Task<string> ShowDesktop(bool show,CancellationToken token);
}

internal sealed class WindowsHardware:IWindowsHardware
{
    // Call from the UI thread: Windows can show a permission question for radio access.
    public async Task<bool> AllowRadios(CancellationToken token)=>await Radio.RequestAccessAsync().AsTask(token)==RadioAccessStatus.Allowed;
    static async Task<Radio[]> Find(bool wifi,CancellationToken token)=>
        (await Radio.GetRadiosAsync().AsTask(token).ConfigureAwait(false)).Where(r=>r.Kind==(wifi?RadioKind.WiFi:RadioKind.Bluetooth)).ToArray();
    public async Task<RadioPower[]> Radios(bool wifi,CancellationToken token)=>(await Find(wifi,token).ConfigureAwait(false)).Select(r=>r.State switch{
        RadioState.On=>RadioPower.On,RadioState.Off=>RadioPower.Off,RadioState.Disabled=>RadioPower.Disabled,_=>RadioPower.Unknown}).ToArray();
    public async Task<bool> SetRadio(bool wifi,bool on)
    {
        var found=await Find(wifi,CancellationToken.None).ConfigureAwait(false);
        return found.Length==1 && await found[0].SetStateAsync(on?RadioState.On:RadioState.Off).AsTask().ConfigureAwait(false)==RadioAccessStatus.Allowed;
    }
    public void OpenPage(string uri)
    {
        // Only addresses from the built-in list reach the shell.
        if(!Array.Exists(WindowsSettings.Pages.Value,p=>p.Uri==uri))throw new InvalidOperationException("That is not a known Settings page.");
        using var process=Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});
    }
    public string Sound()=>Actions.Volume.Read().Text;
    public void Unmute()=>Actions.Volume.Apply("unmute",0);
    public Task<string> ShowDesktop(bool show,CancellationToken token)=>Desktop.DesktopSeen(show,()=>MinimizeAll(show),token);
    static void MinimizeAll(bool show)
    {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true)!)!;
        try{if(show)shell.MinimizeAll();else shell.UndoMinimizeALL();}
        finally{Marshal.FinalReleaseComObject(shell);}
    }

    /// <summary>
    /// "" is the display that holds the window, and only that one. The built-in panel is used when
    /// it is that display. Runs off the UI thread because monitors answer slowly.
    /// </summary>
    public IReadOnlyList<IWindowsScreen> Screens(string scope,IntPtr window,CancellationToken token)
    {
        var found=new List<IWindowsScreen>();
        try{
            var panels=Panel.Find();
            bool panelAdded=false;
            void AddPanels(string? model){
                foreach(var p in panels)if(model==null || p.Model.Equals(model,StringComparison.OrdinalIgnoreCase)){found.Add(p);panelAdded=true;}
            }
            if(scope=="laptop"){AddPanels(null);return found;}
            var handles=new List<IntPtr>();
            if(scope is "all" or "external")EnumDisplayMonitors(0,0,(IntPtr m,IntPtr _,IntPtr _,IntPtr _)=>{handles.Add(m);return true;},0);
            else handles.Add(MonitorFromWindow(window,2));
            foreach(var handle in handles){
                token.ThrowIfCancellationRequested();
                string model=Model(handle);
                if(model!="" && panels.Any(p=>p.Model.Equals(model,StringComparison.OrdinalIgnoreCase))){
                    if(scope!="external")AddPanels(model);
                    continue;
                }
                found.AddRange(External.Find(handle));
            }
            if(scope=="all" && !panelAdded)AddPanels(null);
            return found;
        }catch{foreach(var screen in found)screen.Dispose();throw;}
    }
    sealed class Panel(string instance):IWindowsScreen
    {
        // "DISPLAY\MODEL\..." here and "MONITOR\MODEL\..." from the display list name the same screen.
        internal string Model=>instance.Split('\\') is {Length:>1} parts?parts[1]:"";
        static ManagementObjectSearcher Search(string type)=>new(@"root\wmi","SELECT * FROM "+type+" WHERE Active=TRUE");
        static bool Expected(Exception ex)=>ex is ManagementException or COMException or UnauthorizedAccessException;
        internal static List<Panel> Find(){
            var panels=new List<Panel>();
            try{
                using var search=Search("WmiMonitorBrightness");using var all=search.Get();
                foreach(ManagementObject p in all)using(p)panels.Add(new(p["InstanceName"] as string??""));
            }catch(Exception ex) when(Expected(ex)){}
            return panels;
        }
        public int? Read(){
            try{
                using var search=Search("WmiMonitorBrightness");using var all=search.Get();
                foreach(ManagementObject p in all)using(p)if(p["InstanceName"] as string==instance)return Convert.ToInt32(p["CurrentBrightness"]);
            }catch(Exception ex) when(Expected(ex)){}
            return null;
        }
        public bool Write(int percent){
            using var search=Search("WmiMonitorBrightnessMethods");using var all=search.Get();
            foreach(ManagementObject p in all)using(p)if(p["InstanceName"] as string==instance){
                p.InvokeMethod("WmiSetBrightness",new object[]{1u,(byte)percent});return true;
            }
            return false;
        }
        public void Dispose(){}
    }
    sealed class External(IntPtr handle):IWindowsScreen
    {
        internal static IEnumerable<External> Find(IntPtr monitor){
            if(monitor==0 || !GetNumberOfPhysicalMonitorsFromHMONITOR(monitor,out uint count) || count==0)return [];
            var screens=new PhysicalMonitor[count];
            return GetPhysicalMonitorsFromHMONITOR(monitor,count,screens)?screens.Select(s=>new External(s.Handle)).ToArray():[];
        }
        public int? Read()=>GetMonitorBrightness(handle,out uint min,out uint now,out uint max) && max>min?(int)Math.Round((now-(double)min)*100/(max-min)):null;
        public bool Write(int percent)=>GetMonitorBrightness(handle,out uint min,out _,out uint max) && max>min &&
            SetMonitorBrightness(handle,min+(uint)Math.Round((max-min)*percent/100.0));
        public void Dispose()=>DestroyPhysicalMonitor(handle);
    }
    static string Model(IntPtr monitor)
    {
        var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
        var device=new DisplayDevice{Size=Marshal.SizeOf<DisplayDevice>()};
        return GetMonitorInfo(monitor,ref info) && EnumDisplayDevices(info.Device,0,ref device,0) && device.Id.Split('\\') is {Length:>1} parts?parts[1]:"";
    }

    public async Task<IReadOnlyList<IWindowsPlayer>> Players(CancellationToken token)
    {
        var manager=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask(token);
        // The one that the media keys would reach comes first.
        string? now=null;
        try{now=manager.GetCurrentSession()?.SourceAppUserModelId;}catch(Exception e)when(e is COMException or InvalidOperationException){}
        return manager.GetSessions().OrderByDescending(s=>now!=null && s.SourceAppUserModelId==now).Select(s=>new Player(s)).ToArray();
    }
    sealed class Player(GlobalSystemMediaTransportControlsSession session):IWindowsPlayer
    {
        public string App=>AppName(session.SourceAppUserModelId);
        public PlayerState State=>session.GetPlaybackInfo()?.PlaybackStatus switch{
            PlaybackStatus.Playing=>PlayerState.Playing,PlaybackStatus.Paused=>PlayerState.Paused,
            PlaybackStatus.Stopped or PlaybackStatus.Closed=>PlayerState.Stopped,_=>PlayerState.Other};
        public bool Can(string action)=>session.GetPlaybackInfo()?.Controls is {} c && action switch{
            "play"=>c.IsPlayEnabled,"pause"=>c.IsPauseEnabled,"next"=>c.IsNextEnabled,"replay"=>c.IsPlaybackPositionEnabled,_=>c.IsPreviousEnabled};
        public async Task<string> Title(CancellationToken token){
            var media=await session.TryGetMediaPropertiesAsync().AsTask(token);
            string title=Plain(media?.Title),artist=Plain(media?.Artist);
            return title==""?"":artist==""?title:title+" by "+artist;
        }
        public (double At,double End,double Rate)? Times{get{
            var line=session.GetTimelineProperties();var info=session.GetPlaybackInfo();
            if(line==null || line.EndTime<=line.StartTime)return null;
            double rate=info?.PlaybackStatus==PlaybackStatus.Playing?info.PlaybackRate is >0 and var r?r:1:0;
            // The player says where it stood a while ago. It went on since then.
            double since=Math.Clamp((DateTimeOffset.UtcNow-line.LastUpdatedTime).TotalSeconds,0,86400);
            double end=(line.EndTime-line.StartTime).TotalSeconds;
            return (Math.Clamp((line.Position-line.StartTime).TotalSeconds+since*rate,0,end),end,rate);
        }}
        public async Task<string> Kind(CancellationToken token)=>(await session.TryGetMediaPropertiesAsync().AsTask(token))?.PlaybackType switch{
            Windows.Media.MediaPlaybackType.Music=>"music",Windows.Media.MediaPlaybackType.Video=>"video",_=>""};
        public async Task<bool> Seek(double seconds)=>session.GetPlaybackInfo()?.Controls?.IsPlaybackPositionEnabled==true &&
            await session.TryChangePlaybackPositionAsync((session.GetTimelineProperties()?.StartTime.Ticks??0)+(long)(seconds*TimeSpan.TicksPerSecond)).AsTask();
        public async Task<bool> Speed(double rate)=>session.GetPlaybackInfo()?.Controls?.IsPlaybackRateEnabled==true && await session.TryChangePlaybackRateAsync(rate).AsTask();
        public Task<bool> Send(string action)=>(action switch{
            "play"=>session.TryPlayAsync(),"pause"=>session.TryPauseAsync(),"next"=>session.TrySkipNextAsync(),
            "replay"=>session.TryChangePlaybackPositionAsync(session.GetTimelineProperties()?.StartTime.Ticks??0),_=>session.TrySkipPreviousAsync()}).AsTask();
    }
    // Titles come from web pages and files. Show them as short, plain text only.
    internal static string Plain(string? text)
    {
        text=Regex.Replace(Regex.Replace(text??"",@"[\p{Cc}\p{Cf}]"," "),@"\s+"," ").Trim();
        return text.Length>80?text[..79]+"…":text;
    }
    internal static string AppName(string id)
    {
        foreach(var (part,name) in new[]{("spotify","Spotify"),("chrome","Chrome"),("msedge","Edge"),("firefox","Firefox"),("308046b0af4a39cb","Firefox"),("brave","Brave"),("vlc","VLC"),
            ("zunemusic","Media Player"),("applemusic","Apple Music"),("itunes","iTunes"),("tidal","Tidal"),("deezer","Deezer"),("amazonmusic","Amazon Music")})
            if(id.Replace(" ","").Contains(part,StringComparison.OrdinalIgnoreCase))return name;
        string last=Plain(Regex.Replace(id.Split('!')[0].Split('\\')[^1],@"(?i)\.exe$|_[a-z0-9]{13}$",""));
        return last=="" || Regex.IsMatch(last,@"^[0-9A-Fa-f]{12,}$")?"The player":last;
    }

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct PhysicalMonitor{public IntPtr Handle;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Description;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct MonitorInfo{public int Size,Left,Top,Right,Bottom,WorkLeft,WorkTop,WorkRight,WorkBottom,Flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Device;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct DisplayDevice{public int Size;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Description;
        public int Flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Id;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Key;}
    delegate bool MonitorProc(IntPtr monitor,IntPtr dc,IntPtr area,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,MonitorProc each,IntPtr data);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplayDevices(string device,uint index,ref DisplayDevice found,uint flags);
    [DllImport("dxva2.dll",SetLastError=true)] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor,out uint count);
    [DllImport("dxva2.dll",SetLastError=true)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor,uint count,[Out] PhysicalMonitor[] monitors);
    [DllImport("dxva2.dll",SetLastError=true)] static extern bool DestroyPhysicalMonitor(IntPtr monitor);
    [DllImport("dxva2.dll",SetLastError=true)] static extern bool GetMonitorBrightness(IntPtr monitor,out uint min,out uint now,out uint max);
    [DllImport("dxva2.dll",SetLastError=true)] static extern bool SetMonitorBrightness(IntPtr monitor,uint value);
}
