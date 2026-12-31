using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public partial class Popup
{
    // What a fixed command may say afterwards. Copying, inserting and the volume fail by themselves when they don't work.
    static async Task<string> LocalDone(Reply local,IntPtr target,CancellationToken token)
    {
        if(local.Button is "Minimize" or "Maximize" or "Restore"){
            string name=local.Text[(local.Button.Length+1)..].TrimEnd('?');
            for(int i=0;i<40;i++){
                if(Desktop.Stands(target,local.Button))return local.Button.TrimEnd('e')+"ed "+name+".";
                await Task.Delay(15,token);
            }
            return "I asked Windows to "+local.Button.ToLowerInvariant()+" "+name+", but nothing changed.";
        }
        return local.Button switch{
            "Copy"=>"Copied.","Insert"=>"Inserted.","Show running app"=>"Showing G-Helper.","Search"=>"Searching Google.","Set volume"=>Actions.Volume.Read().Text,
            _=>local.Text.StartsWith("Open ",StringComparison.Ordinal)?"Opening "+local.Text[5..].Split('?')[0]+".":"I sent that to Windows."};
    }
}
public static partial class Desktop
{
    internal static bool Stands(IntPtr h,string how)=>how=="Minimize"?IsIconic(h):!IsIconic(h) && (how=="Maximize")==IsZoomed(h);
}
