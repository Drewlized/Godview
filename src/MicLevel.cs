using System;
using System.Runtime.InteropServices;

namespace DrewOrbit;

/// <summary>Finds a microphone that is too loud, from sound that is being listened to anyway. It keeps counts only, never sound.</summary>
internal sealed class MicLevel
{
    internal enum Cause{None,Microphone,Gain}
    internal static readonly MicLevel Mine=new();
    // This many samples in a row at the very end of the scale. A clean voice held at full level only touches it, peak by peak.
    // Windows converts the sound of some microphones, which puts small waves on the flat tops or flattens them a little below
    // the end. CutOff finds those.
    const int Flat=4,Top=32700,Often=5;
    // About three seconds of talking, distorted at three moments a second apart. One shout is not a loud microphone.
    const int Enough=100,Apart=40,Moments=3;
    const int Voice=1600; // Quieter packets are the room, not a person.
    readonly object gate=new();
    int heard,flat,over,moments;
    long seen,lastMoment=-Apart;
    internal event Action<Cause>? TooLoud;
    bool told;
    internal void Reset(){lock(gate){heard=flat=over=moments=0;lastMoment=seen-Apart;told=false;}}
    internal Cause Now{get{lock(gate)return Judge();}}
    Cause Judge()=>heard<Enough || moments<Moments?Cause.None:flat*Often>=heard?Cause.Microphone:over*Often>=heard?Cause.Gain:Cause.None;

    // A flat top: near the end of the scale, many samples as high as the highest, and few just below it. A round top has as many there.
    static bool CutOff(ReadOnlySpan<short> samples,int peak){
        if(peak<29000)return false;
        int high=0,below=0;
        foreach(short s in samples){
            int size=Math.Abs((int)s);
            if(size>=peak*.99)high++;else if(size>=peak*.97)below++;
        }
        return high*25>=samples.Length && high>=2*below;
    }

    /// <summary>One packet of 16-bit sound, before Godview's own gain. Called from the microphone thread.</summary>
    internal void Offer(ReadOnlySpan<short> samples,float gain){
        int peak=0,run=0,longest=0;
        foreach(short s in samples){
            int size=Math.Abs((int)s);
            if(size>peak)peak=size;
            run=size>=Top?run+1:0;
            if(run>longest)longest=run;
        }
        if(peak<Voice)return;
        Cause cause;
        lock(gate){
            // Old packets fade, so a change of the level shows within some seconds of talking.
            if(heard>=200){heard/=2;flat/=2;over/=2;moments=(moments+1)/2;}
            heard++;seen++;
            bool hard=longest>=Flat || CutOff(samples,peak),amplified=!hard && peak*(double)gain>32767*1.05;
            if(hard)flat++;
            if(amplified)over++;
            if((hard || amplified) && seen-lastMoment>=Apart){moments++;lastMoment=seen;}
            cause=told?Cause.None:Judge();
            told|=cause!=Cause.None;
        }
        if(cause!=Cause.None)TooLoud?.Invoke(cause);
    }
    internal void Offer(byte[] packet,int count,float gain)=>Offer(MemoryMarshal.Cast<byte,short>(packet.AsSpan(0,count&~1)),gain);

    // A step that is easy to hear and to put back. Below this Windows' own boost is the likely cause.
    internal const int Lowest=15;
    internal static int Down(int percent)=>Math.Max(Lowest,(int)Math.Round(percent*.65));
    internal static int Up(int percent)=>Math.Min(100,percent+20);
    internal static float LessGain(float gain)=>(float)Math.Clamp(Math.Round(gain*.65*20)/20,.25,4);
}

/// <summary>The level of one microphone in Windows. Other apps use the same level.</summary>
internal static class WindowsMicrophone
{
    /// <summary>From 0 to 1, exactly as Windows has it, or null when Windows doesn't say. An empty id is the Windows default.</summary>
    internal static float? Exact(string id){
        try{return Use<float?>(id,e=>{Check(e.GetMasterVolumeLevelScalar(out float level));return level;});}
        catch(Exception e) when(Expected(e)){return null;}
    }
    internal static int Percent(float level)=>(int)Math.Round(level*100);
    /// <summary>True only when Windows has the new level afterwards.</summary>
    internal static bool Write(string id,float level){
        try{Use(id,e=>{Check(e.SetMasterVolumeLevelScalar(Math.Clamp(level,0,1),IntPtr.Zero));return true;});}
        catch(Exception e) when(Expected(e)){return false;}
        return Exact(id) is float now && Near(now,level);
    }
    // Some devices only have a few steps.
    internal static bool Near(float a,float b)=>Math.Abs(a-b)<=.03f;
    internal static string? DefaultId(){
        IDevices? all=null;IDevice? one=null;
        try{
            all=(IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
            Check(all.GetDefaultAudioEndpoint(1,0,out one));Check(one.GetId(out string id));return id;
        }catch(Exception e) when(Expected(e)){return null;}
        finally{Drop(one);Drop(all);}
    }
    static T Use<T>(string id,Func<IEndpoint,T> run){
        IDevices? all=null;IDevice? one=null;IEndpoint? end=null;
        try{
            all=(IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
            Check(id==""?all.GetDefaultAudioEndpoint(1,0,out one):all.GetDevice(id,out one));
            var iid=typeof(IEndpoint).GUID;
            Check(one.Activate(ref iid,23,IntPtr.Zero,out end));
            return run(end);
        }finally{Drop(end);Drop(one);Drop(all);}
    }
    static bool Expected(Exception e)=>e is COMException or InvalidCastException or NotImplementedException or ArgumentException or UnauthorizedAccessException or System.IO.IOException;
    static void Check(int result)=>Marshal.ThrowExceptionForHR(result);
    static void Drop(object? o){if(o!=null && Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}

    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices{
        [PreserveSig] int EnumAudioEndpoints(int flow,int states,out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id,out IDevice device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice{
        [PreserveSig] int Activate(ref Guid iid,int context,IntPtr args,out IEndpoint endpoint);
        [PreserveSig] int OpenPropertyStore(int access,out IntPtr store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEndpoint{
        [PreserveSig] int RegisterControlChangeNotify(IntPtr callback);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr callback);
        [PreserveSig] int GetChannelCount(out int count);
        [PreserveSig] int SetMasterVolumeLevel(float level,IntPtr context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level,IntPtr context);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
    }
}
