using System;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Leaves only the nearest voice in the sound, for as long as something moves. Loads in the background and gives nothing until
/// then. Without its small model everything works as before, only "stop" over music is heard less often.</summary>
internal sealed class NearestVoice:IDisposable
{
    readonly Task<MainVoice?> load=Task.Run(()=>Voice.MakeMainVoice());bool failed;
    /// <summary>The voice in this sound, MainVoice.Delay samples late, or null. One caller at a time.</summary>
    internal float[]? Clean(float[] sound){
        if(failed || !load.IsCompletedSuccessfully || load.Result is not {} voice)return null;
        try{return voice.Clean(sound);}catch(Exception){failed=true;return null;}
    }
    public void Dispose(){failed=true;load.ContinueWith(t=>{if(t.IsCompletedSuccessfully)t.Result?.Dispose();else _=t.Exception;},TaskScheduler.Default);}
}
