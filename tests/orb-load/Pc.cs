using System.Runtime.InteropServices;

namespace OrbLoad;

// Only reads. Nothing here changes a setting of the PC or of the card.
internal sealed unsafe class Pc:IDisposable{
    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlShutdown();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint index,out nint device);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(nint device,int sensor,out uint value);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockInfo(nint device,int kind,out uint value);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMaxClockInfo(nint device,int kind,out uint value);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(nint device,out uint value);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(nint device,out Room room);
    [StructLayout(LayoutKind.Sequential)] struct Room{public ulong Total,Free,Used;}
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhOpenQueryW(string? source,nint user,out nint query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(nint query,string path,nint user,out nint counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterArrayW(nint counter,uint format,ref uint size,out uint count,nint items);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(nint query);
    [StructLayout(LayoutKind.Sequential)] struct Item{public nint Name;public uint Status;public double Value;}
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Power power);
    [StructLayout(LayoutKind.Sequential)] struct Power{public byte Line,Flag,Percent,Saver;public int Life,Full;}

    nint card,query,engines,memory;
    readonly int own;
    // Own: the program that draws.
    internal Pc(int own){
        this.own=own;
        try{if(nvmlInit_v2()!=0 || nvmlDeviceGetHandleByIndex_v2(0,out card)!=0)card=0;}
        catch(Exception e) when(e is DllNotFoundException or EntryPointNotFoundException){}
        if(PdhOpenQueryW(null,0,out query)!=0){query=0;return;}
        if(PdhAddEnglishCounterW(query,@"\GPU Engine(*)\Utilization Percentage",0,out engines)!=0)engines=0;
        if(PdhAddEnglishCounterW(query,@"\GPU Process Memory(*)\Dedicated Usage",0,out memory)!=0)memory=0;
        PdhCollectQueryData(query);
    }
    internal bool Card=>card!=0;
    internal int? Heat=>card!=0 && nvmlDeviceGetTemperature(card,0,out uint v)==0?(int)v:null;
    internal double? Watts=>card!=0 && nvmlDeviceGetPowerUsage(card,out uint v)==0?v/1000d:null;
    internal double? RoomGb=>card!=0 && nvmlDeviceGetMemoryInfo(card,out var r)==0?r.Free/1073741824d:null;
    // How fast the card runs now, as a part of its highest speed. At rest that is little, so a small load looks large.
    internal double? Speed=>card!=0 && nvmlDeviceGetClockInfo(card,0,out uint now)==0 && nvmlDeviceGetMaxClockInfo(card,0,out uint most)==0 && most>0?now/(double)most:null;
    // 2 is a full-screen program, 3 a full-screen game.
    // In its quiet hour after a new account Windows answers something else, so the window in front is looked at as well.
    internal static bool FullScreen=>SHQueryUserNotificationState(out int s)==0 && s is 2 or 3 || FrontFillsDisplay();
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint window,out Box box);
    [DllImport("user32.dll")] static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")] static extern int GetWindowLongW(nint window,int what);
    [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint window,int how);
    [DllImport("user32.dll")] static extern bool GetMonitorInfoW(nint display,ref Screen screen);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassNameW(nint window,char[] name,int size);
    [StructLayout(LayoutKind.Sequential)] struct Box{public int L,T,R,B;}
    [StructLayout(LayoutKind.Sequential)] struct Screen{public int Size;public Box All,Work;public int Flags;}
    static string ClassOf(nint window,char[] name){int n=GetClassNameW(window,name,name.Length);return new(name,0,n);}
    static bool FrontFillsDisplay(){
        nint front=GetForegroundWindow();var name=new char[64];
        if(front==0 || !GetWindowRect(front,out var w))return false;
        // An ordinary maximized window fills a display that has no taskbar. It has a title bar, a game hasn't.
        if(IsZoomed(front) && (GetWindowLongW(front,-16)&0xC00000)==0xC00000)return false;
        // The desktop itself fills the display too, and so can the Start menu.
        if(ClassOf(front,name) is "Progman" or "WorkerW" or "#32769" or "Windows.UI.Core.CoreWindow" or "Shell_TrayWnd" or "XamlExplorerHostIslandWindow")return false;
        var s=new Screen{Size=sizeof(Screen)};if(!GetMonitorInfoW(MonitorFromWindow(front,2),ref s))return false;
        return w.L<=s.All.L && w.T<=s.All.T && w.R>=s.All.R && w.B>=s.All.B;
    }
    internal static bool OnBattery=>GetSystemPowerStatus(out var p) && p.Line==0;

    List<(string Name,double Value)> Read(nint counter){
        var all=new List<(string,double)>();uint size=0;
        if(counter==0 || PdhGetFormattedCounterArrayW(counter,0x200|0x8000,ref size,out _,0)!=0x800007D2 || size==0)return all;
        size+=8192;nint room=Marshal.AllocHGlobal((int)size);
        try{
            if(PdhGetFormattedCounterArrayW(counter,0x200|0x8000,ref size,out uint count,room)!=0)return all;
            var items=(Item*)room;for(uint i=0;i<count;i++)if(items[i].Status<=1)all.Add((Marshal.PtrToStringUni(items[i].Name)??"",items[i].Value));
        }finally{Marshal.FreeHGlobal(room);}
        return all;
    }
    // The program that took most of the card at the last look, for the line that says why the test stopped.
    internal string Busiest="";
    readonly Dictionary<int,string> names=new();
    string Name(string counter){
        var parts=counter.Split('_');if(parts.Length<2 || !int.TryParse(parts[1],out int id))return "unknown";
        if(names.TryGetValue(id,out var known))return known;
        try{using var p=System.Diagnostics.Process.GetProcessById(id);return names[id]=p.ProcessName;}catch(Exception){return "a program that has ended";}
    }
    // Since the last call: this test's part of each kind of engine, what all others take, and this test's graphics memory in MB.
    internal (Dictionary<string,double> Own,double? Others,double Mb) Use(){
        var mine=new Dictionary<string,double>();var rest=new Dictionary<string,double>();
        if(query==0 || PdhCollectQueryData(query)!=0)return(mine,null,0);
        var read=Read(engines);double most=0;Busiest="";
        foreach(var (name,value) in read){
            int at=name.IndexOf("engtype_",StringComparison.OrdinalIgnoreCase),luid=name.IndexOf("luid_",StringComparison.OrdinalIgnoreCase);if(at<0 || luid<0)continue;
            string kind=name[(at+8)..];
            if(name.StartsWith($"pid_{own}_",StringComparison.OrdinalIgnoreCase))mine[kind]=mine.GetValueOrDefault(kind)+value;
            else if(!kind.Contains("video",StringComparison.OrdinalIgnoreCase) && !kind.Contains("copy",StringComparison.OrdinalIgnoreCase)){
                // Windows' own drawing of the desktop is no game.
                string who=value>=1?Name(name):"";if(who.Equals("dwm",StringComparison.OrdinalIgnoreCase))continue;
                if(value>most){most=value;Busiest=$"{who}, {value:0} %";}
                rest[name[luid..]]=rest.GetValueOrDefault(name[luid..])+value/100;
            }
        }
        return(mine,read.Count==0?null:rest.Count==0?0:rest.Values.Max(),Read(memory).Where(m=>m.Name.StartsWith($"pid_{own}_",StringComparison.OrdinalIgnoreCase)).Sum(m=>m.Value)/1048576);
    }
    public void Dispose(){if(query!=0)PdhCloseQuery(query);query=0;if(card!=0)nvmlShutdown();card=0;}
}
