using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace DrewOrbit;

/// <summary>Shortcuts that open the old program file get the new name and open this one. The old ones are kept beside the settings, for going back.</summary>
internal static class OldShortcuts
{
    internal const string Program="DrewOrbit.exe",Kept="Old shortcuts";
    /// <summary>Not for a build that only runs for a moment somewhere: this copy must be installed, or have replaced the old file in its own folder.</summary>
    internal static void Replace(){
        if(Environment.ProcessPath is not {} exe)return;
        string programs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs"),here=Path.GetDirectoryName(exe)!;
        // Only the two folders an installed copy is in. A build that somebody tries elsewhere never takes over its shortcuts.
        bool installed=!Edition.Test && new[]{"Godview","Drew Orbit"}.Any(f=>here.Equals(Path.Combine(programs,f),StringComparison.OrdinalIgnoreCase));
        string[] from=installed?[here,Path.Combine(programs,"Drew Orbit")]:[here];
        string[] places=[Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.Programs),Environment.GetFolderPath(Environment.SpecialFolder.Startup)];
        string keep=AppPaths.Data(Kept);
        // Windows reads shortcuts slowly, and nobody waits for this.
        var run=new Thread(()=>{try{Replace(places,from,exe,keep);}catch(Exception e) when(Expected(e)){}}){IsBackground=true};
        run.SetApartmentState(ApartmentState.STA);run.Start();
    }
    static bool Expected(Exception e)=>e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or ArgumentException;
    internal static string Named(string name)=>name.Replace("Drew Orbit","Godview").Replace("DrewOrbit","Godview").Replace("Orbit","Godview");

    internal static int Replace(string[] places,string[] from,string exe,string keep){
        int count=0;
        dynamic? shell=null;
        foreach(string place in places.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase)){
            foreach(string file in Directory.GetFiles(place,"*.lnk").Where(f=>Path.GetFileName(f) is var n && (n.Contains("Orbit",StringComparison.OrdinalIgnoreCase) || n.Contains("Godview",StringComparison.OrdinalIgnoreCase)))){
                shell??=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true)!)!;
                dynamic old=shell.CreateShortcut(file);
                string target=old.TargetPath,arguments=old.Arguments,hint=old.Description;
                if(!Path.GetFileName(target).Equals(Program,StringComparison.OrdinalIgnoreCase) || !from.Contains(Path.GetDirectoryName(target),StringComparer.OrdinalIgnoreCase))continue;
                string named=Path.Combine(place,Named(Path.GetFileName(file))),fresh=Path.Combine(place,"Godview "+Guid.NewGuid().ToString("N")[..8]+".lnk");
                // Two places can have the same name, so each keeps its own folder.
                string home=Path.Combine(keep,Path.GetFileName(place)),kept=Path.Combine(home,Path.GetFileName(file));
                Directory.CreateDirectory(home);
                if(File.Exists(kept))kept=Path.Combine(home,Path.GetFileNameWithoutExtension(file)+" "+Guid.NewGuid().ToString("N")[..8]+".lnk");
                dynamic link=shell.CreateShortcut(fresh);
                link.TargetPath=exe;link.Arguments=arguments;link.WorkingDirectory=Path.GetDirectoryName(exe);link.IconLocation=exe+",0";link.Description=Named(hint);
                link.Save();
                try{
                    File.Move(file,kept);
                    try{if(!File.Exists(named))File.Move(fresh,named);}
                    catch(Exception e) when(Expected(e)){File.Move(kept,file);throw;}
                    count++;
                }finally{if(File.Exists(fresh))File.Delete(fresh);} // Ours, when that name was already there.
            }
        }
        return count;
    }
}
