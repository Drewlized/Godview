using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Networking.Connectivity;

namespace DrewOrbit;

/// <summary>Changes one Windows setting directly and reads it back. Settings opens only where Windows offers no other way.</summary>
internal static class SystemJobs
{
    static bool Seen(Func<bool> look,int most,CancellationToken ct)
    {
        for(long end=Environment.TickCount64+most;;){
            if(look())return true;
            if(Environment.TickCount64>=end)return false;
            if(ct.WaitHandle.WaitOne(40))ct.ThrowIfCancellationRequested();
        }
    }
    static void Open(string fixedAddress){using var p=Process.Start(new ProcessStartInfo(fixedAddress){UseShellExecute=true});}
    static string Short(string s)=>WindowsHardware.Plain(s);

    // ---- Sound output and microphone ----
    static readonly Guid Policy=new("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");
    internal static string Sound(SystemJob job,CancellationToken ct)
    {
        bool mic=job.Kind==SystemJob.Do.Mic;int flow=mic?1:0;
        string what=mic?"microphone":"sound output";
        var all=Devices(flow);string? now=Current(flow);
        if(all.Length==0 || now==null)return mic?"I can’t find a microphone.":"I can’t find speakers or headphones.";
        string Name(string? id)=>all.FirstOrDefault(d=>d.Id==id)?.Name is {} n?Short(n):"another device";
        switch(job.Action){
            case "read":return mic?"The microphone is "+Name(now)+(Muted(now)?", and it’s muted.":"."):"The sound comes out of "+Name(now)+".";
            case "list":return (mic?"Microphones: ":"Sound outputs: ")+SystemPick.Names(all.Select(d=>Short(d.Name)+(d.Id==now?" (in use)":"")))+".";
            case "mute" or "unmute":
                bool mute=job.Action=="mute";
                Volume(now,v=>v.SetMute(mute?1:0,0));
                return Seen(()=>Muted(now)==mute,600,ct)?mute?"The microphone is muted for every app. Type “unmute my microphone” to turn it back on.":"The microphone is on.":"The microphone didn’t change.";
            case "level" or "change":
                float level=0;Volume(now,v=>v.GetMasterVolumeLevelScalar(out level));
                float want=job.Action=="level"?job.Amount/100f:Math.Clamp(level+job.Amount/100f,Math.Min(level,.1f),1);
                Volume(now,v=>v.SetMasterVolumeLevelScalar(want,0));
                Seen(()=>{Volume(now,v=>v.GetMasterVolumeLevelScalar(out level));return Math.Abs(level-want)<.02f;},600,ct);
                return Math.Abs(level-want)<.02f?$"The microphone is at {Math.Round(level*100)}%.":"The microphone level didn’t change.";
        }
        SystemPick.Device pick;
        if(job.Action=="next"){
            if(all.Length<2)return "There isn’t another one, only "+Name(now)+".";
            if(all.Length>2)return "Which one? "+SystemPick.Names(all.Where(d=>d.Id!=now).Select(d=>Short(d.Name)))+". Say “switch the sound to” and its name.";
            pick=all.First(d=>d.Id!=now);
        }else{
            var hits=SystemPick.Find(job.What,all);
            if(hits.Length==0)return $"I don’t see “{job.What}” now. There is "+SystemPick.Names(all.Select(d=>Short(d.Name)))+".";
            if(hits.Any(d=>d.Id==now) && hits.Length==1)return (mic?"The microphone is already ":"The sound already comes out of ")+Name(now)+".";
            if(hits.Length>1)return "Which one do you mean? "+SystemPick.Names(hits.Select(d=>Short(d.Name)))+".";
            pick=hits[0];
        }
        ct.ThrowIfCancellationRequested();
        var policy=(IPolicyConfig)Activator.CreateInstance(Type.GetTypeFromCLSID(Policy)!)!;
        // For music, for sounds, and for calls.
        try{for(int role=0;role<3;role++)policy.SetDefaultEndpoint(pick.Id,role);}finally{Marshal.ReleaseComObject(policy);}
        return Seen(()=>Current(flow)==pick.Id,1500,ct)?(mic?"The microphone is now ":"The sound now comes out of ")+Short(pick.Name)+".":"Windows didn’t change the "+what+".";
    }
    internal static bool Knows(string name)=>SystemPick.Find(name,Devices(0)).Length>0;
    static SystemPick.Device[] Devices(int flow)
    {
        var found=new List<SystemPick.Device>();
        var list=(IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
        try{
            if(list.EnumAudioEndpoints(flow,1,out var items)!=0)return [];
            items.GetCount(out int count);
            for(int i=0;i<count;i++){
                if(items.Item(i,out var device)!=0)continue;
                try{
                    device.GetId(out string id);
                    if(device.OpenPropertyStore(0,out var store)!=0)continue;
                    try{found.Add(new(id,Text(store,NameKey)??"Unknown device",Number(store,FormKey)));}finally{Marshal.ReleaseComObject(store);}
                }finally{Marshal.ReleaseComObject(device);}
            }
            Marshal.ReleaseComObject(items);
        }finally{Marshal.ReleaseComObject(list);}
        return found.ToArray();
    }
    static string? Current(int flow)
    {
        var list=(IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
        try{
            if(list.GetDefaultAudioEndpoint(flow,1,out var device)!=0)return null;
            try{device.GetId(out string id);return id;}finally{Marshal.ReleaseComObject(device);}
        }finally{Marshal.ReleaseComObject(list);}
    }
    static bool Muted(string id){int muted=0;Volume(id,v=>v.GetMute(out muted));return muted!=0;}
    static void Volume(string id,Action<IVolume> use)
    {
        var list=(IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
        try{
            Marshal.ThrowExceptionForHR(list.GetDevice(id,out var device));
            try{
                var iid=typeof(IVolume).GUID;
                Marshal.ThrowExceptionForHR(device.Activate(ref iid,23,0,out object found));
                try{use((IVolume)found);}finally{Marshal.ReleaseComObject(found);}
            }finally{Marshal.ReleaseComObject(device);}
        }finally{Marshal.ReleaseComObject(list);}
    }
    static PropertyKey NameKey=new(){Format=new("a45c254e-df1c-4efd-8020-67d146a850e0"),Id=14},FormKey=new(){Format=new("1da5d803-d492-4edd-8c23-e0c0ffee7f0e"),Id=0};
    static string? Text(IStore store,PropertyKey key){if(store.GetValue(ref key,out var v)!=0)return null;try{return v.Type==31?Marshal.PtrToStringUni(v.Value):null;}finally{PropVariantClear(ref v);}}
    static int Number(IStore store,PropertyKey key){if(store.GetValue(ref key,out var v)!=0)return -1;try{return v.Type==19?(int)v.Value:-1;}finally{PropVariantClear(ref v);}}
    [StructLayout(LayoutKind.Sequential)] struct PropertyKey{public Guid Format;public int Id;}
    [StructLayout(LayoutKind.Sequential)] struct Variant{public ushort Type,A,B,C;public nint Value,More;}
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant v);
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevices
    {
        [PreserveSig] int EnumAudioEndpoints(int flow,int states,out IDeviceList items);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id,out IDevice device);
    }
    [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDeviceList
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index,out IDevice device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice
    {
        [PreserveSig] int Activate(ref Guid iid,int context,nint args,[MarshalAs(UnmanagedType.IUnknown)] out object found);
        [PreserveSig] int OpenPropertyStore(int access,out IStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport,Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index,out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key,out Variant value);
    }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolume
    {
        void A();void B();void C();void D();
        void SetMasterVolumeLevelScalar(float level,nint context);
        void E();
        void GetMasterVolumeLevelScalar(out float level);
        void F();void G();void H();void I();
        void SetMute(int mute,nint context);
        void GetMute(out int muted);
    }
    // Windows has no public call for the default device. Its own sound page uses this one.
    [ComImport,Guid("f8679f50-850a-41cf-9c72-430f290290c8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IPolicyConfig
    {
        void A();void B();void C();void D();void E();void F();void G();void H();void I();void J();
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id,int role);
    }

    // ---- Night light ----
    const string NightKey=@"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\default$windows.data.bluelightreduction.bluelightreductionstate\windows.data.bluelightreduction.bluelightreductionstate";
    static byte[]? NightBytes(){using var key=Registry.CurrentUser.OpenSubKey(NightKey);return key?.GetValue("Data") as byte[];}
    static NightBlock? ReadNight()=>NightBlock.Read(NightBytes());
    internal static string Night(string action,CancellationToken ct)
    {
        var now=ReadNight();
        if(action=="read")return now==null?NightBlock.Unused(NightBytes())?"Night light is off. It was never used on this PC.":"I can’t read night light on this PC.":now.On?"Night light is on.":"Night light is off.";
        bool on=action=="on";
        if(now==null && NightBlock.Unused(NightBytes())){
            if(!on)return "Night light is off already.";
            Open("ms-settings:nightlight");return "Night light was never used on this PC, so I can’t switch it yet. I opened its page: press “Turn on now” there once. After that I can do it.";
        }
        if(now==null){Open("ms-settings:nightlight");return "I can’t switch night light directly on this PC, so I opened its page. The switch is at the top.";}
        if(now.On==on)return on?"Night light is on already.":"Night light is off already.";
        var next=now.Switch(on,DateTimeOffset.UtcNow);
        byte[] bytes=next.Write();
        if(NightBlock.Read(bytes)?.On!=on)return "I can’t switch night light safely on this PC.";
        using(var key=Registry.CurrentUser.OpenSubKey(NightKey,true))key?.SetValue("Data",bytes,RegistryValueKind.Binary);
        return Seen(()=>ReadNight()?.On==on,700,ct)?on?"Night light is on.":"Night light is off.":"Night light didn’t change.";
    }

    // ---- Do Not Disturb ----
    const string Loud="Microsoft.QuietHoursProfile.Unrestricted",Hush="Microsoft.QuietHoursProfile.PriorityOnly";
    // Windows has no public call for this. Its own quick settings use this one.
    [ComImport,Guid("6bff4732-81ec-4ffb-ae67-b6c1bc29631f"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IQuiet
    {
        [PreserveSig] int GetProfile([MarshalAs(UnmanagedType.LPWStr)] out string? id);
        [PreserveSig] int SetProfile([MarshalAs(UnmanagedType.LPWStr)] string id);
    }
    static T? Ask<T>(Func<IQuiet,T?> use)
    {
        object? made=null;
        try{
            made=Activator.CreateInstance(Type.GetTypeFromCLSID(new("f53321fa-34f8-4b7f-b9a3-361877cb94cf"))!);
            return made is IQuiet quiet?use(quiet):default;
        }catch(Exception e)when(e is COMException or InvalidCastException or NotSupportedException or UnauthorizedAccessException or TypeLoadException or FileNotFoundException){return default;}
        finally{if(made!=null)Marshal.ReleaseComObject(made);}
    }
    static string? Profile()=>Ask(q=>q.GetProfile(out var id)==0?id:null);
    internal static string Quiet(string action,CancellationToken ct)
    {
        string? now=Profile();
        if(now==null){
            if(action=="read")return "I can’t read Do Not Disturb on this PC.";
            Open("ms-settings:notifications");return "I can’t switch Do Not Disturb directly on this PC, so I opened its page. The switch is at the top.";
        }
        bool quiet=now!=Loud,on=action=="on";
        if(action=="read")return quiet?"Do Not Disturb is on.":"Do Not Disturb is off.";
        if(quiet==on)return on?"Do Not Disturb is on already.":"Do Not Disturb is off already.";
        Ask(q=>q.SetProfile(on?Hush:Loud)==0?"":null);
        return Seen(()=>Profile() is {} after && after!=Loud==on,900,ct)?on?"Do Not Disturb is on. Notifications wait quietly until you turn it off.":"Do Not Disturb is off. Notifications show again.":"Do Not Disturb didn’t change.";
    }

    // ---- Dark mode, transparency, files, taskbar ----
    static int? Dword(string path,string name){using var key=Registry.CurrentUser.OpenSubKey(path);return key?.GetValue(name) as int?;}
    static void Dword(string path,string name,int value){using var key=Registry.CurrentUser.CreateSubKey(path);key.SetValue(name,value,RegistryValueKind.DWord);}
    static void Tell(string area)=>SendMessageTimeout(0xFFFF,0x1A,0,area,2,700,out _);
    const string Theme=@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",Explorer=@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    internal static string Look(string action,CancellationToken ct)
    {
        bool dark=Dword(Theme,"AppsUseLightTheme")==0,clear=Dword(Theme,"EnableTransparency")!=0;
        switch(action){
            case "read":return dark?"Dark mode is on.":"Light mode is on.";
            case "solid" or "clear":
                if(clear==(action=="clear"))return clear?"Transparency is on already.":"Transparency is off already.";
                Dword(Theme,"EnableTransparency",action=="clear"?1:0);Tell("ImmersiveColorSet");
                return Seen(()=>Dword(Theme,"EnableTransparency")!=0==(action=="clear"),500,ct)?clear?"Transparency is off.":"Transparency is on.":"Transparency didn’t change.";
        }
        int light=action=="light"?1:0;
        if(Dword(Theme,"AppsUseLightTheme")==light && Dword(Theme,"SystemUsesLightTheme")==light)return light==1?"Light mode is on already.":"Dark mode is on already.";
        Dword(Theme,"AppsUseLightTheme",light);Dword(Theme,"SystemUsesLightTheme",light);Tell("ImmersiveColorSet");
        return Seen(()=>Dword(Theme,"AppsUseLightTheme")==light && Dword(Theme,"SystemUsesLightTheme")==light,500,ct)?light==1?"Light mode is on.":"Dark mode is on.":"The colors didn’t change.";
    }
    internal static string Files(string action,CancellationToken ct)
    {
        bool show=action.StartsWith("show",StringComparison.Ordinal),hidden=action.EndsWith("hidden",StringComparison.Ordinal);
        string name=hidden?"Hidden":"HideFileExt";int want=hidden?show?1:2:show?0:1;
        string said=hidden?"Hidden files are ":"File extensions are ";
        if(Dword(Explorer,name)==want)return said+(show?"shown already.":"hidden already.");
        Dword(Explorer,name,want);
        SHChangeNotify(0x08000000,0x1000,0,0);Tell("Environment");
        // Windows that are open already need to be told.
        foreach(nint h in Desktop.FolderWindows())PostMessage(h,0x111,41504,0);
        return Seen(()=>Dword(Explorer,name)==want,500,ct)?said+(show?"shown now.":"hidden now."):"That didn’t change.";
    }
    internal static string Taskbar(string action,CancellationToken ct)
    {
        bool hide=action=="hide";
        var data=new AppBar{Size=Marshal.SizeOf<AppBar>(),Window=FindWindow("Shell_TrayWnd",null)};
        if(data.Window==0)return "I can’t find the taskbar.";
        bool Hides(){var d=data;return (SHAppBarMessage(4,ref d)&1)!=0;}
        if(Hides()==hide)return hide?"The taskbar hides by itself already. Move the mouse to that edge to see it.":"The taskbar always shows already.";
        var set=data;set.State=hide?1:2;SHAppBarMessage(10,ref set);
        return Seen(()=>Hides()==hide,900,ct)?hide?"The taskbar hides by itself now. Move the mouse to that edge to see it.":"The taskbar always shows now.":"The taskbar didn’t change.";
    }
    /// <summary>Belongs to the thread that asks, so only the app's own thread may call it.</summary>
    internal static string Awake(bool on)=>SetThreadExecutionState(on?0x80000003:0x80000000)==0?"Windows didn’t accept that.":
        on?"The screen stays on while I’m running. Say “let the screen sleep” to end it.":"The screen can turn off by itself again.";

    // ---- Displays ----
    internal static string Displays(string action,CancellationToken ct)
    {
        uint want=action switch{"extend"=>4u,"duplicate"=>2,"second"=>8,_=>1};
        if(Topology()==want)return action switch{"extend"=>"Your screens are extended already.","duplicate"=>"The screens show the same picture already.","second"=>"Only the other screen is on already.",_=>"Only the main screen is on already."};
        int error=SetDisplayConfig(0,0,0,0,0x80|want);
        bool seen=error==0 && Seen(()=>Topology()==want,5000,ct);
        return seen?action switch{"extend"=>"The screens are extended.","duplicate"=>"All screens show the same picture. Say “extend my screens” to go back.","second"=>"Only the other screen is on. Say “extend my screens” to go back.",_=>"Only the main screen is on. Say “extend my screens” to go back."}:
            System.Windows.Forms.Screen.AllScreens.Length<2?"Windows didn’t change that. It sees only one screen.":"Windows didn’t change the screens.";
    }
    /// <summary>One screen went dark. Null when it didn't, or the way back.</summary>
    internal static (string Said,Action? Undo) OnlyOther(CancellationToken ct)
    {
        uint before=Topology();string said="";bool done=false;
        void Undo()=>SetDisplayConfig(0,0,0,0,0x80|(before is 1 or 2 or 4 or 8?before:4u));
        try{said=Displays("second",ct);done=Topology()==8 && before!=8;}
        // "Stop" can come while the screens still change.
        catch(OperationCanceledException){if(before!=8)Undo();throw;}
        return (said,done?Undo:null);
    }
    /// <summary>The words fit, but nothing here has that name, so it is somebody else's request.</summary>
    internal static bool Fits(SystemJob job,string q)=>(job.Kind,job.Action) switch{
        (SystemJob.Do.Sound,"use")=>SystemPick.NamesDevice(job.What) || SystemPick.SaysOutput(q) || Knows(job.What),
        (SystemJob.Do.Wifi,"join")=>SystemPick.SaysWifi(q) || KnowsNetwork(job.What),
        (SystemJob.Do.Pair,"named")=>SystemPick.SaysWindow(q) || job.What.Split('|').Any(Desktop.IsOpen),
        // "A picture of my cat" is none of the screen, unless a program has that name.
        (SystemJob.Do.Shot,"named") when job.Amount==1=>Desktop.WindowCards().Any(c=>c.App.Equals(job.What,StringComparison.OrdinalIgnoreCase)),
        (SystemJob.Do.Snap,_) when job.What!=""=>SystemPick.SaysWindow(q) || Desktop.IsOpen(job.What),
        _=>true};
    static bool KnowsNetwork(string name)=>WithWifi((handle,id)=>SystemPick.Network(name,Saved(handle,id))!=null,false);
    static uint Topology()
    {
        if(GetDisplayConfigBufferSizes(4,out int paths,out int modes)!=0)return 0;
        nint a=Marshal.AllocHGlobal(Math.Max(1,paths)*72),b=Marshal.AllocHGlobal(Math.Max(1,modes)*64);
        try{return QueryDisplayConfig(4,ref paths,a,ref modes,b,out uint now)==0?now:0;}finally{Marshal.FreeHGlobal(a);Marshal.FreeHGlobal(b);}
    }
    internal sealed record Size(int Width,int Height,int Rate);
    static DevMode Empty()=>new(){Size=(ushort)Marshal.SizeOf<DevMode>()};
    internal static Size? Now(string device){var m=Empty();return EnumDisplaySettings(device,-1,ref m)?new(m.Width,m.Height,m.Rate):null;}
    /// <summary>Changed: it is only on trial. Keep makes it last, and Back takes it away.</summary>
    internal static (bool Changed,string Said) Mode(SystemJob job,string device,CancellationToken ct)
    {
        if(Now(device) is not {} now)return (false,"I can’t read this screen’s size.");
        if(job.Action=="read")return (false,$"This screen runs at {now.Width} by {now.Height}, {now.Rate} hertz.");
        var all=new List<DevMode>();
        for(int i=0;i<2000;i++){var m=Empty();if(!EnumDisplaySettings(device,i,ref m))break;if(m.Bits==32)all.Add(m);}
        var fits=(job.Action=="size"?all.Where(m=>m.Width==job.Amount && m.Height==job.Second).OrderBy(m=>Math.Abs(m.Rate-now.Rate)):
            // 59 and 60, or 143 and 144, are the same thing to a person.
            all.Where(m=>m.Width==now.Width && m.Height==now.Height && Math.Abs(m.Rate-job.Amount)<=1).OrderBy(m=>Math.Abs(m.Rate-job.Amount))).ToArray();
        if(fits.Length==0){
            string offer=job.Action=="size"?SystemPick.Names(all.Select(m=>(m.Width,m.Height)).Distinct().OrderByDescending(s=>s.Width*s.Height).Take(4).Select(s=>$"{s.Width} by {s.Height}")):
                SystemPick.Names(all.Where(m=>m.Width==now.Width && m.Height==now.Height).Select(m=>m.Rate).Distinct().OrderDescending().Take(5).Select(r=>r.ToString()))+" hertz";
            return (false,"This screen doesn’t offer that. It offers "+offer+".");
        }
        var want=fits[0];
        if(want.Width==now.Width && want.Height==now.Height && want.Rate==now.Rate)return (false,"This screen is set to that already.");
        // Four: only for as long as this app runs, so the old size also comes back when it ends in between.
        if(ChangeDisplaySettingsEx(device,ref want,0,2,0)!=0 || ChangeDisplaySettingsEx(device,ref want,0,4,0)!=0)return (false,"Windows didn’t accept that size.");
        bool seen=false;
        // "Stop" can come while the screen still changes. Then nothing would take it back later.
        try{seen=Seen(()=>Now(device) is {} s && s.Width==want.Width && s.Height==want.Height && Math.Abs(s.Rate-want.Rate)<=1,3000,ct);}
        finally{if(!seen)Back(device);}
        return seen?(true,$"This screen runs at {want.Width} by {want.Height}, {want.Rate} hertz."):(false,"I asked for it, but the screen didn’t change.");
    }
    internal static bool Keep(string device){var m=Empty();return EnumDisplaySettings(device,-1,ref m) && ChangeDisplaySettingsEx(device,ref m,0,1,0)==0;}
    internal static void Back(string device)=>ChangeDisplaySettingsBack(device,0,0,0,0);

    // ---- Size of everything, screen off ----
    static readonly int[] Steps=[100,125,150,175,200,225,250,300,350,400,450,500];
    /// <summary>Windows has no public call for this. Its own display page uses this one: steps up and down from the size it recommends.</summary>
    internal static string Scale(SystemJob job,string device,CancellationToken ct)
    {
        if(Source(device) is not {} from || ReadScale(from) is not {} now)return "I can’t read how big things are on this screen.";
        if(job.Action=="read")return $"Everything on this screen is at {Steps[now.At]}%.";
        int want=job.Action switch{"up"=>now.At+1,"down"=>now.At-1,_=>Array.IndexOf(Steps,job.Amount)};
        if(job.Action=="set" && (want<now.Least || want>now.Most))return $"This screen can’t do {job.Amount}%. It can do "+SystemPick.Names(Steps[now.Least..(now.Most+1)].Select(s=>s.ToString()))+"%.";
        if(want>now.Most)return $"Everything can’t get bigger on this screen. It’s at {Steps[now.At]}%.";
        if(want<now.Least)return $"Everything can’t get smaller on this screen. It’s at {Steps[now.At]}%.";
        if(want==now.At)return $"Everything is at {Steps[want]}% already.";
        int[] ask=[-4,24,from.Low,from.High,from.Id,want-now.Usual];
        if(DisplayConfigSetDeviceInfo(ask)!=0)return "Windows didn’t accept that size.";
        return Seen(()=>ReadScale(from)?.At==want,2500,ct)?$"Everything on this screen is at {Steps[want]}% now. It was {Steps[now.At]}%.":"The size didn’t change.";
    }
    static (int At,int Usual,int Least,int Most)? ReadScale((int Low,int High,int Id) from)
    {
        int[] ask=[-3,32,from.Low,from.High,from.Id,0,0,0];
        if(DisplayConfigGetDeviceInfo(ask)!=0)return null;
        int usual=-ask[5],at=usual+ask[6],most=usual+ask[7];
        return usual<0 || most>=Steps.Length || at<0 || at>most?null:(at,usual,0,most);
    }
    static (int Low,int High,int Id)? Source(string device)
    {
        if(GetDisplayConfigBufferSizes(2,out int paths,out int modes)!=0)return null;
        nint a=Marshal.AllocHGlobal(Math.Max(1,paths)*72),b=Marshal.AllocHGlobal(Math.Max(1,modes)*64);
        try{
            if(QueryDisplayConfigAll(2,ref paths,a,ref modes,b,0)!=0)return null;
            for(int i=0;i<paths;i++){
                nint p=a+i*72;
                (int Low,int High,int Id) from=(Marshal.ReadInt32(p),Marshal.ReadInt32(p+4),Marshal.ReadInt32(p+8));
                // The answer is a header of twenty bytes and a name of 32 letters.
                int[] ask=new int[21];ask[0]=1;ask[1]=84;ask[2]=from.Low;ask[3]=from.High;ask[4]=from.Id;
                if(DisplayConfigGetDeviceInfo(ask)==0 && MemoryMarshal.Cast<int,char>(ask.AsSpan(5)).ToString().TrimEnd('\0')==device)return from;
            }
            return null;
        }finally{Marshal.FreeHGlobal(a);Marshal.FreeHGlobal(b);}
    }
    [DllImport("powrprof.dll")] static extern bool GetPwrCapabilities(byte[] answer);
    /// <summary>A PC with Modern Standby may begin to sleep as soon as its screen is dark.</summary>
    internal static bool RestsWhenDark()
    {
        // SYSTEM_POWER_CAPABILITIES is 76 bytes, and AoAc is the 21st.
        var answer=new byte[128];
        try{return GetPwrCapabilities(answer) && answer[20]!=0;}catch(Exception e)when(e is DllNotFoundException or EntryPointNotFoundException){return false;}
    }
    internal static string ScreenOff(CancellationToken ct)
    {
        int state=-1;
        ScreenNews news=(_,type,data)=>{if(type==0x8013 && data!=0)Volatile.Write(ref state,Marshal.ReadInt32(data+20));return 0;};
        var ask=new ScreenAsk{Call=Marshal.GetFunctionPointerForDelegate(news)};
        var id=new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
        bool told=PowerSettingRegisterNotification(ref id,2,ref ask,out nint registered)==0;
        try{
            // The hand is often still on the mouse, and that would wake it again.
            if(ct.WaitHandle.WaitOne(700))ct.ThrowIfCancellationRequested();
            nint shell=FindWindow("Shell_TrayWnd",null);
            if(shell==0 || !PostMessage(shell,0x112,0xF170,2))return "Windows didn’t turn the screen off.";
            if(!told)return "I asked Windows to turn the screen off. Move the mouse to wake it.";
            return Seen(()=>Volatile.Read(ref state)==0,4000,ct)?"The screen is off. Move the mouse to wake it.":"The screen didn’t turn off.";
        }finally{if(told)PowerSettingUnregisterNotification(registered);GC.KeepAlive(news);}
    }
    // ---- Default apps ----
    internal static string Default(SystemJob job)
    {
        string[] parts=job.What.Split('|');string kind=parts[^1];
        string label=kind switch{"pdf"=>"PDFs","video"=>"videos","music"=>"music","picture"=>"pictures","mail"=>"mail",_=>"links"};
        string? now=Opens(kind);
        if(job.Action=="read")return now==null?"Windows has no default app for "+label+".":Short(now)+" opens "+label+".";
        string app=parts[0];
        if(now!=null && now.Contains(app,StringComparison.OrdinalIgnoreCase))return Short(now)+" opens "+label+" already.";
        foreach(var (root,word) in new[]{(Registry.LocalMachine,"registeredAppMachine"),(Registry.CurrentUser,"registeredAppUser")}){
            using var key=root.OpenSubKey(@"SOFTWARE\RegisteredApplications");
            if(key?.GetValueNames().FirstOrDefault(n=>n.Equals(app,StringComparison.OrdinalIgnoreCase) || n.StartsWith(app,StringComparison.OrdinalIgnoreCase)) is not {} name)continue;
            Open("ms-settings:defaultapps?"+word+"="+Uri.EscapeDataString(name));
            return kind=="browser"?$"I can’t do the last press, Windows leaves it to you. I opened {Short(name)}’s page: press “Set default” at the top.":
                $"I can’t do the last press, Windows leaves it to you. I opened {Short(name)}’s page: choose what it opens there.";
        }
        Open("ms-settings:defaultapps");
        return $"I couldn’t find “{Short(app)}” among the apps that can be a default, so I opened the list.";
    }
    static string? Opens(string kind)
    {
        string about=kind switch{"pdf"=>".pdf","video"=>".mp4","music"=>".mp3","picture"=>".jpg","mail"=>"mailto",_=>"https"};
        uint size=300;var name=new StringBuilder(300);
        return AssocQueryString(0,4,about,"open",name,ref size)==0 && name.Length>0?name.ToString():null;
    }

    // ---- Wi-Fi and Bluetooth ----
    internal static string Internet()
    {
        var now=NetworkInformation.GetInternetConnectionProfile();
        if(now==null)return "This PC isn’t connected to a network.";
        string net=now.IsWlanConnectionProfile?"the Wi-Fi “"+Short(now.ProfileName)+"”":(now.NetworkAdapter?.IanaInterfaceType==6?"a cable":"the network")+" “"+Short(now.ProfileName)+"”";
        return now.GetNetworkConnectivityLevel()==NetworkConnectivityLevel.InternetAccess?"You’re online through "+net+".":"You’re connected to "+net+", but the internet doesn’t answer.";
    }
    static T WithWifi<T>(Func<nint,Guid,T> use,T without)
    {
        nint handle=0,list=0;
        try{
            if(WlanOpenHandle(2,0,out _,out handle)!=0 || WlanEnumInterfaces(handle,0,out list)!=0 || Marshal.ReadInt32(list)==0)return without;
            return use(handle,Marshal.PtrToStructure<Guid>(list+8));
        }catch(DllNotFoundException){return without;}
        finally{if(list!=0)WlanFreeMemory(list);if(handle!=0)WlanCloseHandle(handle,0);}
    }
    static List<string> Saved(nint handle,Guid id)
    {
        var saved=new List<string>();
        if(WlanGetProfileList(handle,ref id,0,out nint list)==0)
            try{for(int i=0,n=Marshal.ReadInt32(list);i<n;i++)saved.Add(Marshal.PtrToStringUni(list+8+i*516)??"");}finally{WlanFreeMemory(list);}
        return saved;
    }
    internal static string Wifi(SystemJob job,CancellationToken ct)
    {
        const string none="This PC has no Wi-Fi, or it’s turned off.";
        static bool On(string? name)=>NetworkInformation.GetConnectionProfiles().Any(p=>p.IsWlanConnectionProfile && p.GetNetworkConnectivityLevel()!=NetworkConnectivityLevel.None && (name==null || p.ProfileName==name));
        if(job.Action=="leave")return WithWifi((handle,id)=>{
            if(!On(null))return "Wi-Fi isn’t connected.";
            WlanDisconnect(handle,ref id,0);
            return Seen(()=>!On(null),5000,ct)?"Disconnected from Wi-Fi.":"Wi-Fi is still connected.";
        },none);
        return WithWifi((handle,id)=>{
            if(SystemPick.Network(job.What,Saved(handle,id)) is not {} name){
                Open("ms-availablenetworks:");
                return $"“{job.What}” isn’t a network this PC knows. I opened the list: choose it there and type the password yourself.";
            }
            if(On(name))return "You’re on “"+Short(name)+"” already.";
            var ask=new WlanAsk{Profile=name,Kind=3};
            if(WlanConnect(handle,ref id,ref ask,0)!=0)return "Windows didn’t start the connection to “"+Short(name)+"”.";
            return Seen(()=>On(name),12000,ct)?"Connected to “"+Short(name)+"”.":"I asked for “"+Short(name)+"”, but it didn’t connect. It may be out of reach.";
        },none);
    }
    internal static async Task<string> Bluetooth(CancellationToken ct)
    {
        var names=new List<string>();
        foreach(string filter in new[]{BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected),BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected)})
            names.AddRange((await DeviceInformation.FindAllAsync(filter).AsTask(ct)).Select(d=>Short(d.Name)).Where(n=>n.Length>0));
        return names.Distinct().ToArray() is {Length:>0} found?"Connected over Bluetooth: "+SystemPick.Names(found)+".":"No Bluetooth device is connected.";
    }

    delegate int ScreenNews(nint context,int type,nint data);
    [StructLayout(LayoutKind.Sequential)] struct ScreenAsk{public nint Call,Context;}
    [DllImport("powrprof.dll")] static extern int PowerSettingRegisterNotification(ref Guid setting,int flags,ref ScreenAsk ask,out nint registered);
    [DllImport("powrprof.dll")] static extern int PowerSettingUnregisterNotification(nint registered);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo([In,Out] int[] ask);
    [DllImport("user32.dll")] static extern int DisplayConfigSetDeviceInfo([In] int[] ask);
    [DllImport("user32.dll",EntryPoint="QueryDisplayConfig")] static extern int QueryDisplayConfigAll(uint flags,ref int paths,nint path,ref int modes,nint mode,nint topology);
    [StructLayout(LayoutKind.Sequential)] struct AppBar{public int Size;public nint Window;public int Message,Edge,Left,Top,Right,Bottom;public nint State;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct WlanAsk{public int Mode;public string Profile;public nint Ssid,Bssids;public int Kind,Flags;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Device;
        public ushort Spec,Driver,Size,Extra;public int Fields,X,Y,Orientation,Fixed;public short Color,Duplex,YRes,TT,Collate;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Form;
        public ushort Log;public int Bits,Width,Height,Flags,Rate,A,B,C,D,E,F,G,H;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")] static extern nint SendMessageTimeout(nint h,int message,nint w,string l,int flags,int timeout,out nint result);
    [DllImport("user32.dll",EntryPoint="PostMessageW")] static extern bool PostMessage(nint h,int message,nint w,nint l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="FindWindowW")] static extern nint FindWindow(string type,string? name);
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int what,int flags,nint a,nint b);
    [DllImport("shell32.dll")] static extern nint SHAppBarMessage(int message,ref AppBar data);
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
    [DllImport("user32.dll")] static extern int SetDisplayConfig(int a,nint b,int c,nint d,uint flags);
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags,out int paths,out int modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags,ref int paths,nint path,ref int modes,nint mode,out uint topology);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="EnumDisplaySettingsW")] static extern bool EnumDisplaySettings(string device,int index,ref DevMode mode);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="ChangeDisplaySettingsExW")] static extern int ChangeDisplaySettingsEx(string device,ref DevMode mode,nint h,int flags,nint l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="ChangeDisplaySettingsExW")] static extern int ChangeDisplaySettingsBack(string device,nint mode,nint h,int flags,nint l);
    [DllImport("shlwapi.dll",CharSet=CharSet.Unicode,EntryPoint="AssocQueryStringW")] static extern int AssocQueryString(int flags,int kind,string about,string? extra,StringBuilder? found,ref uint size);
    [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int version,nint reserved,out int negotiated,out nint handle);
    [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(nint handle,nint reserved);
    [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(nint handle,nint reserved,out nint list);
    [DllImport("wlanapi.dll")] static extern int WlanGetProfileList(nint handle,ref Guid id,nint reserved,out nint list);
    [DllImport("wlanapi.dll")] static extern int WlanConnect(nint handle,ref Guid id,ref WlanAsk ask,nint reserved);
    [DllImport("wlanapi.dll")] static extern int WlanDisconnect(nint handle,ref Guid id,nint reserved);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(nint memory);
}
