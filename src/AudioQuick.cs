using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DrewOrbit;

// The two audio settings on the small panel. They live in the same file as the audio window
// and leave everything else in it as it was.
public sealed partial class AudioSetup
{
    internal static string SavedMicrophone=>ReadConfig(out string? error).Mic is string id && error==null?id:"";
    internal static Task<ListItem[]> Microphones()=>Task.Run(()=>{
        var found=ListEndpoints(true).Select(e=>new ListItem(e.Id,e.Name)).ToList();
        string saved=SavedMicrophone;
        // An unplugged microphone stays the choice until the person picks another.
        if(saved!="" && found.All(e=>e.Id!=saved))found.Insert(1,new(saved,"Saved microphone (unplugged)"));
        return found.ToArray();
    });
    internal static bool ChooseMicrophone(Voice voice,string id)=>Change(voice,c=>c with{Mic=id});
    internal static bool ChooseCue(Voice voice,bool on)=>Change(voice,c=>c with{Cue=on});
    internal static bool ChooseGain(Voice voice,float gain)=>Change(voice,c=>c with{Gain=gain});
    static bool Change(Voice voice,Func<Config,Config> edit)
    {
        var now=ReadConfig(out string? error);
        // A file that can't be read is only replaced from the audio window, which keeps a copy.
        if(error!=null)return false;
        var next=edit(now);
        try{AtomicWriteSettings(next);}
        catch(Exception failure) when(failure is IOException or UnauthorizedAccessException or System.Security.SecurityException){return false;}
        Apply(voice,next);
        return true;
    }
}
