using System;
using System.IO;
using System.Linq;

namespace DrewOrbit;

// New abilities that are off until the person turns them on, in Settings under More.
// One small file with a line for each one that is on. A missing or damaged file means off.
internal static class NewParts{
    internal static bool Jobs,Routines,Watch;
    static string file="";
    internal static void Load(string folder){
        file=Path.Combine(folder,"new-parts.txt");
        string[] on=[];
        try{on=File.ReadAllLines(file);}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        Jobs=on.Contains("jobs");Routines=on.Contains("routines");Watch=on.Contains("watch");
    }
    // False when it could not be kept. It then counts only until Godview closes.
    internal static bool Save(){
        try{
            File.WriteAllLines(file,new[]{(Jobs,"jobs"),(Routines,"routines"),(Watch,"watch")}.Where(p=>p.Item1).Select(p=>p.Item2));
            return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){return false;}
    }
}
public partial class Popup{
    SettingRow[] NewPartRows(){
        void Kept(){panelTrouble=NewParts.Save()?"":"That could not be saved. It counts until Godview closes.";}
        return [
            new SwitchRow("Learn jobs you show once",()=>NewParts.Jobs,v=>{NewParts.Jobs=v;if(!v)ForgetJobs();Kept();},"New. Say “watch me do this”"),
            new SwitchRow("Routines with a name",()=>NewParts.Routines,v=>{NewParts.Routines=v;Kept();},"New. Say “when I say streaming time, open …”"),
            new SwitchRow("Watch for something",()=>NewParts.Watch,v=>{NewParts.Watch=v;if(!v)StopWatchFor();Kept();},"New. Say “tell me when the download is done”")];
    }
}
