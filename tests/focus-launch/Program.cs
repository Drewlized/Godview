namespace DrewOrbit;
static class Apps{
    public static string? InstalledIcon(string name)=>name switch{
        "Discord" or "Unknown" or "Google Chrome" or "Notepad"=>name,_=>null
    };
    public static bool NeedsReview(string name)=>name is "Discord" or "Unknown";
    public static bool NamedLaunch(string name,string request)=>name==request;
    public static void Open(string name)=>throw new Exception("Launch forbidden in tests");
}
public static partial class Desktop{
    static readonly AsyncLocal<uint> focusScope=new();
    record Activity{internal void RequireUnchanged(){} internal nint Window=>1;}
    static bool OccupiedForeground(nint window,int state)=>false;
    static Activity Measure()=>new();
    static Task ReadyForRequest(CancellationToken token)=>Task.CompletedTask;
    static int SHQueryUserNotificationState(out int state){state=5;return 0;}
    record Monitor(int Bounds);
    static Monitor[] Monitors()=>[new(1)];
    static int[] FullScreens(int[] all)=>[];
    static async Task Main(){
        int count=0;
        void Check(bool valid){if(!valid)throw new Exception($"Check {count+1}");count++;}
        foreach(string installed in new[]{"Discord","discord","Chrome","Notepad"})Check(KnownFocusApp(installed));
        foreach(string unknown in new[]{"Gmail","Zoom","Unknown","Discord.exe","Discord.lnk","Discord --reset","C:\\Discord","https://discord.com","discord:","Discord & Notepad",""}){
            Check(!KnownFocusApp(unknown));
            Check(await OpenFocusApp(unknown,default)==null);
        }
        focusScope.Value=1;
        Check(await OpenFocusApp("Discord",default)==null);
        Console.WriteLine($"{count} checks passed.");
    }
}
