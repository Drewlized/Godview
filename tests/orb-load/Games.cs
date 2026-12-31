using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace OrbLoad;

// Whether a game is open, also one in a window: a program in a folder where the shops put their games, or one that Windows'
// own game bar has on its list. Only the path of a running program is read. A game from elsewhere is noticed by its load.
internal sealed class Games{
    [DllImport("kernel32.dll")] static extern nint OpenProcess(uint access,bool inherit,int id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(nint process,int flags,char[] name,ref int size);
    static readonly string[] shops=[@"\steamapps\common\",@"\XboxGames\",@"\Epic Games\",@"\Riot Games\",@"\GOG Galaxy\Games\",@"\GOG Games\",@"\Ubisoft Game Launcher\games\",@"\EA Games\",@"\Rockstar Games\",@"\Origin Games\"];
    // They live in the same folders and are open all day.
    static readonly string[] others=[@"\Launcher\",@"\Riot Client\",@"\wallpaper_engine\",@"\Epic Online Services\",@"\Social Club\",@"\SteamVR\",@"\Steamworks Shared\"];
    readonly HashSet<string> known=new(StringComparer.OrdinalIgnoreCase);
    Dictionary<int,string?> seen=new();long next;string? now;
    internal Games(){
        try{
            using var list=Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children");
            foreach(string name in list?.GetSubKeyNames()??[]){using var one=list!.OpenSubKey(name);if(one?.GetValue("MatchedExeFullPath") is string path && path.Length>0)known.Add(path);}
        }catch(Exception e) when(e is System.Security.SecurityException or UnauthorizedAccessException or IOException){}
    }
    internal static string? NameOf(string path,IReadOnlySet<string> known){
        if(path=="" || others.Any(o=>path.Contains(o,StringComparison.OrdinalIgnoreCase)))return null;
        return known.Contains(path) || shops.Any(s=>path.Contains(s,StringComparison.OrdinalIgnoreCase))?Path.GetFileNameWithoutExtension(path[(path.LastIndexOf('\\')+1)..]):null;
    }
    // Once a second. A program that was looked at before isn't opened again.
    internal string? Open(){
        if(Environment.TickCount64<next)return now;
        next=Environment.TickCount64+1000;var still=new Dictionary<int,string?>();now=null;
        foreach(var p in Process.GetProcesses())using(p){
            if(!seen.TryGetValue(p.Id,out var name))name=NameOf(PathOf(p.Id),known);
            still[p.Id]=name;now??=name;
        }
        seen=still;return now;
    }
    static string PathOf(int id){
        nint p=OpenProcess(0x1000,false,id);if(p==0)return "";
        try{var name=new char[1024];int size=name.Length;return QueryFullProcessImageNameW(p,0,name,ref size)?new(name,0,size):"";}finally{CloseHandle(p);}
    }
}
