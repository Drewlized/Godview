using System;
using System.Runtime.InteropServices;

namespace DrewOrbit;

/// <summary>
/// Asks Windows' own sound scheduler to run this thread before ordinary work, as players and recorders do.
/// It holds until the thread ends or this is disposed, and changes no setting of Windows.
/// </summary>
internal sealed class AudioFirst:IDisposable
{
    [DllImport("avrt.dll",EntryPoint="AvSetMmThreadCharacteristicsW",CharSet=CharSet.Unicode,SetLastError=true)] static extern nint Set(string task,ref uint index);
    [DllImport("avrt.dll",EntryPoint="AvRevertMmThreadCharacteristics")] static extern bool Revert(nint handle);
    [ThreadStatic] static bool asked;
    nint handle;
    internal bool Granted=>handle!=0;
    AudioFirst(nint handle)=>this.handle=handle;
    // Must be given back on the same thread. Without it the thread works as before.
    internal static AudioFirst Here(string task="Audio"){
        try{uint index=0;return new(Set(task,ref index));}
        catch(Exception e)when(e is DllNotFoundException or EntryPointNotFoundException){return new(0);}
    }
    // For a thread that belongs to somebody else and is used again. Cheap to call for every packet.
    internal static void Keep(){if(asked)return;asked=true;Here();}
    public void Dispose(){if(handle!=0){Revert(handle);handle=0;}}
}
