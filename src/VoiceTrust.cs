using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace DrewOrbit;

public partial class Popup
{
    /// <summary>
    /// May these words approve something, or open an app before the sentence ends?
    /// Yes when no other app was playing sound, or when the voice matched the trained profile.
    /// "matched" needs SpeakerFilter.Matches on this audio. SpeakerFilter.Allow is also true without a profile.
    /// Pass everything heard since the sentence began. Never ask this before a stop.
    /// </summary>
    bool TrustsVoice(float[] audio,bool matched)=>matched || !OtherSoundDuring(audio);

    // A final carries the answer from the moment it arrived, because decoding can outlast the sound.
    bool OtherSoundDuring(float[] audio)=>
        !check && (earlierSound || (receipts.TryGetValue(audio,out var receipt)?receipt.OtherSound:SoundWithin(audio)));
    static bool SoundWithin(float[] audio,int late=0)=>OtherSound.Within(audio.Length/16+2000+late);
    // Set while a translated final is delivered without its audio.
    bool earlierSound;
    // Spoken turns that may ask for something, but only a click can approve for them.
    readonly HashSet<int> clickTurns=new();
    /// <summary>Keeps when the sentence was said, for "move this over there".</summary>
    partial void NotePhrase(int id,float[] samples);
    partial void SoundCame(float[] samples,long at);
    void StampTurn(int id,float[] audio)
    {
        clickTurns.RemoveWhere(x=>x<id-32);
        // With a profile, every final that gets this far has matched it.
        if(!TrustsVoice(audio,SpeakerFilter.Enabled))clickTurns.Add(id);
        NoteSpeaker(id,audio);
    }
    // Push to talk. The answer is kept when the microphone closes, because readings stop
    // while the words are decoded.
    long micOpened;
    volatile bool micSound;
    void OpenSpokenTurn(){micOpened=Now;micSound=true;}
    void EndSpokenTurn()=>micSound=OtherSound.Within(Now-micOpened);
    bool SpokenTurnNeedsClick=>!check && !SpeakerFilter.Enabled && micSound;

    // Refusing is always safe, so these count from any voice and over any sound.
    const string No=@"(?:no+|nope|nah|no (?:way|thanks|thank you)|(?:absolutely|certainly|definitely|of course|please|not|rather|better|let'?s) not|not (?:now|yet|that|this|today|really)|"+
        @"(?:please )?(?:don'?t|do not|never)(?: (?:you )?(?:do|approve|allow|continue|open|run|confirm|click|press|accept|proceed|want|bother|need|like)(?: (?:it|that|this|to|anything|(?:this|that) step))*)?|"+
        @"i (?:don'?t|do not) (?:want|need|like|approve|agree)(?: (?:it|that|this|to))*|i(?:'d| would) rather not|i (?:changed|have changed|'ve changed) my mind|i said no|"+
        @"stop(?: (?:it|that|this|now))?|cancel(?: (?:it|that|this))?|forget (?:about )?(?:it|that|this)|never ?mind(?: (?:it|that))?|leave (?:it|that|this)(?: alone)?|"+
        @"skip(?: (?:it|that|this))?|abort|refuse|reject(?: (?:it|that|this))?|decline(?: (?:it|that|this))?|deny(?: (?:it|that|this))?|dismiss(?: (?:it|that|this))?|"+
        @"drop it|scratch that|close (?:it|that|this)|take (?:it|that) back|go back|wait|hold on|hang on)";
    const string Filler=@"(?:please|thanks|thank you|oh|um+|uh+|well|actually|sorry|okay|ok|hey|just|godview|at all|for now|now|and|then|yet)";
    static string Said(string words)=>Regex.Replace(words.ToLowerInvariant().Replace('\u2019','\''),@"[^\p{L}\d']+"," ").Trim();
    /// <summary>The words only refuse, so nothing is left to do.</summary>
    internal static bool OnlyRefuses(string words)=>StopRequest.Enough(words) ||
        Regex.IsMatch(Said(words),"^(?:"+Filler+" )*"+No+"(?: (?:"+No+"|"+Filler+"))*$");
    /// <summary>A refusal with other words around it, as when a video talks at the same time.</summary>
    internal static bool Refuses(string words)
    {
        string said=Said(words);
        return StopRequest.Enough(words) || Regex.IsMatch(said,"^(?:"+Filler+" )*"+No+@"(?!\S)|(?<!\S)"+No+"(?: "+Filler+")*$") ||
            said.Split(' ').Length<=8 && Regex.IsMatch(said,@"(?<!\S)(?:"+No+@"|not)(?!\S)");
    }
    void Refused(){EndTurn();State(1,"Listening");Caption("Skipped");}

    Timer? soundTimer;
    void WatchOtherSound()
    {
        soundTimer=new(_=>{
            ReadOtherSound(OtherSound.Playing);
            // It only matters while Godview listens. HearSoon starts it again.
            lock(soundGate)if(!Hears){OtherSound.Rest();soundTimer?.Change(Timeout.Infinite,Timeout.Infinite);} // It can have stopped since the reading.
        },null,0,200);
        Closed+=(_,_)=>soundTimer.Dispose();
    }
    readonly object soundGate=new();
    bool Hears=>live!=null || mode is 1 or 4;
    // After live or mode is set, so the timer either sees that or is started again here.
    void HearSoon(){if(Hears)lock(soundGate)try{soundTimer?.Change(0,200);}catch(ObjectDisposedException){}}
    void ReadOtherSound(Func<bool> playing)
    {
        if(Hears)OtherSound.Check(playing);
        else OtherSound.Rest();
    }
}

/// <summary>Remembers when another program last played sound on any output of this PC.</summary>
internal static class OtherSound
{
    const long Never=long.MinValue/2;
    static long heard=Never,read=Never;
    static int busy;
    // A reading that failed or stopped coming counts as sound.
    internal static bool Within(long ms)
    {
        long now=Environment.TickCount64;
        return now-Interlocked.Read(ref read)>1500 || now-Interlocked.Read(ref heard)<=ms;
    }
    internal static void Check(Func<bool> playing)
    {
        if(Interlocked.Exchange(ref busy,1)!=0)return;
        try{
            bool sound;
            try{sound=playing();}
            // This runs on a timer thread, where any escaped exception would close the app.
            catch(Exception){sound=true;}
            long now=Environment.TickCount64;
            long last=Interlocked.Read(ref read);
            // Nothing is known about a gap between two readings.
            if(sound || last!=Never && now-last>1500)Interlocked.Exchange(ref heard,now);
            Interlocked.Exchange(ref read,now);
        }finally{Volatile.Write(ref busy,0);}
    }

    // The microphone is closed, so a later gap means nothing.
    internal static void Rest()=>Interlocked.Exchange(ref read,Never);

    internal static bool Playing()
    {
        bool sound=false;
        Sessions(0,(owner,item)=>{
            // Skip GODVIEW itself.
            if(owner==(uint)Environment.ProcessId)return false;
            ((IMeter)item).GetPeakValue(out float peak);
            return sound=peak>.002f;
        });
        return sound;
    }
    /// <summary>Names of the other programs with a running sound session. Flow 0 is output, 1 is microphones.</summary>
    internal static IReadOnlyCollection<string> Programs(int flow)
    {
        var owners=new HashSet<uint>();
        Sessions(flow,(owner,_)=>{if(owner!=0 && owner!=(uint)Environment.ProcessId)owners.Add(owner);return false;});
        var names=new HashSet<string>();
        foreach(uint id in owners)
            // It can end while this reads.
            try{using var program=System.Diagnostics.Process.GetProcessById((int)id);names.Add(program.ProcessName);}
            catch(Exception e) when(e is ArgumentException or InvalidOperationException){}
        return names;
    }
    /// <summary>The volume of one program, as the Windows volume mixer has it: 0 to 1 and whether it is muted. Null when it has no sound.</summary>
    /// <param name="change">Gets what is there and says what it should be. Null only reads.</param>
    internal static (float Level,bool Muted)? Mixer(Func<string,bool> program,Func<float,bool,(float Level,bool Muted)>? change=null)
    {
        (float,bool)? result=null;
        var names=new Dictionary<uint,bool>();
        Sessions(0,(owner,item)=>{
            if(owner==0 || owner==(uint)Environment.ProcessId)return false;
            if(!names.TryGetValue(owner,out bool fits)){
                try{using var one=System.Diagnostics.Process.GetProcessById((int)owner);fits=program(one.ProcessName);}
                catch(Exception e) when(e is ArgumentException or InvalidOperationException){}
                names[owner]=fits;
            }
            if(!fits)return false;
            var volume=(IVolume)item;
            volume.GetMasterVolume(out float level);volume.GetMute(out bool muted);
            if(change!=null){
                var to=change(level,muted);var no=Guid.Empty;
                if(Math.Abs(to.Level-level)>0.001f)volume.SetMasterVolume(Math.Clamp(to.Level,0,1),ref no);
                if(to.Muted!=muted)volume.SetMute(to.Muted,ref no);
                volume.GetMasterVolume(out level);volume.GetMute(out muted);
            }
            result??=(level,muted);
            return false;
        },true);
        return result;
    }
    // Goes through the running sessions of every active device until one is enough.
    // Resting: also those of a program that makes no sound at this moment.
    static void Sessions(int flow,Func<uint,object,bool> enough,bool resting=false)
    {
        var used=new List<object>();
        T Keep<T>(T item){if(item!=null)used.Add(item);return item;}
        try{
            var devices=Keep((IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!);
            // Every active output: a call often uses another one than music.
            devices.EnumAudioEndpoints(flow,1,out var outputs);Keep(outputs);
            outputs.GetCount(out int count);
            for(int i=0;i<count;i++){
                outputs.Item(i,out var device);Keep(device);
                var iid=typeof(ISessions).GUID;
                device.Activate(ref iid,23,IntPtr.Zero,out object opened);Keep(opened);
                ((ISessions)opened).GetSessionEnumerator(out var list);Keep(list);
                list.GetCount(out int sessions);
                for(int j=0;j<sessions;j++){
                    list.GetSession(j,out object item);Keep(item);
                    var session=(ISession)item;
                    session.GetState(out int state);
                    // Skip silent programs and Windows' own notification sounds.
                    if(state!=1 && !(resting && state==0) || session.IsSystemSoundsSession()==0)continue;
                    if(session.GetProcessId(out uint owner)<0)owner=0;
                    if(enough(owner,item))return;
                }
            }
        }finally{
            for(int i=used.Count-1;i>=0;i--)Marshal.ReleaseComObject(used[i]);
        }
    }

    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices{void EnumAudioEndpoints(int flow,int states,out IOutputs outputs);}
    [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IOutputs{void GetCount(out int count);void Item(int index,out IOutput device);}
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IOutput{void Activate(ref Guid iid,int context,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)] out object item);}
    [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessions{void GetAudioSessionControl();void GetSimpleAudioVolume();void GetSessionEnumerator(out ISessionList list);}
    [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessionList{void GetCount(out int count);void GetSession(int index,[MarshalAs(UnmanagedType.IUnknown)] out object session);}
    // IAudioSessionControl2. The methods in between are only here to keep the order.
    [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISession
    {
        void GetState(out int state);
        void GetDisplayName();void SetDisplayName();void GetIconPath();void SetIconPath();void GetGroupingParam();void SetGroupingParam();
        void RegisterAudioSessionNotification();void UnregisterAudioSessionNotification();
        void GetSessionIdentifier();void GetSessionInstanceIdentifier();
        [PreserveSig] int GetProcessId(out uint id);
        [PreserveSig] int IsSystemSoundsSession();
    }
    [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume
    {
        void SetMasterVolume(float level,ref Guid context);void GetMasterVolume(out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute,ref Guid context);void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
    [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMeter{void GetPeakValue(out float peak);}
}
