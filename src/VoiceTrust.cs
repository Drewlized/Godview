using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace DrewOrbit;

public partial class Popup
{
    /// <summary>
    /// Approval requires quiet even for a trained voice. Speaker recognition
    /// identifies the speaker, not which person or recording supplied a yes.
    /// Never ask this before a stop.
    /// </summary>
    bool TrustsVoice(float[] audio,bool matched)=>!OtherSoundDuring(audio) && (check || !OtherSound.Unsettled && !OtherSound.UncertainDuring(audio.Length/16));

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
        // Keep the original approval requirement through delayed decoding.
        if(OtherSoundDuring(audio) || AnswerExpected && !TrustsVoice(audio,SpeakerFilter.Enabled))clickTurns.Add(id);
    }
    // Push to talk. The answer is kept when the microphone closes, because readings stop
    // while the words are decoded.
    long micOpened;
    volatile bool micSound,micUncertain;
    void OpenSpokenTurn(Func<bool>? firstReading=null){
        micOpened=Now;micSound=false;micUncertain=true;
        OtherSound.Check(firstReading??OtherSound.Playing);
    }
    void EndSpokenTurn(){
        long elapsed=Now-micOpened;
        micSound=OtherSound.Within(elapsed);
        micUncertain=OtherSound.Unsettled || OtherSound.UncertainDuring(elapsed);
    }
    bool SpokenTurnClick(bool approval)=>!check && (micSound || approval && (micUncertain || OtherSound.Unsettled));
    bool SpokenTurnNeedsClick=>SpokenTurnClick(true);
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
        soundTimer=new(_=>ReadOtherSound(OtherSound.Playing),null,0,200);
        Closed+=(_,_)=>soundTimer.Dispose();
    }
    void ReadOtherSound(Func<bool> playing)
    {
        if(live!=null || mode is 1 or 4)OtherSound.Check(playing);
        else OtherSound.Rest();
    }
}

/// <summary>Remembers when another program last played sound on any output of this PC.</summary>
internal static class OtherSound
{
    const long Never=long.MinValue/2;
    static long heard=Never,read=Never;
    static int busy;
    // One observation per timer tick, never one per device or audio session.
    // Two sounds within the same enumeration cannot confirm each other.
    internal sealed class PeakWindow{
        long first=Never,last=Never;
        internal bool Pending{get;private set;}
        internal bool Observe(float peak,long now){
            if(!float.IsFinite(peak) || peak<0 || peak>1)throw new InvalidOperationException("Invalid audio meter reading.");
            if(peak<.01f){Reset();return false;}
            if(now<last || now-last>450)first=now;
            last=now;
            Pending=now-first<100;
            return !Pending;
        }
        internal void Reset(){first=last=Never;Pending=false;}
    }
    static readonly PeakWindow peaks=new();
    static readonly PeakWindow approvalPeaks=new();
    static readonly PlaybackRelay relay=new();
    static long unsafeAt=Never;
    // A single tick does not classify a sentence as background sound, but
    // cannot be used to approve an action or launch an app speculatively.
    internal static bool Unsettled{get{lock(peaks)return peaks.Pending;}}
    static long fault=Never;
    static bool failed;
    static int generation;
    static string source="app";
    internal static bool Within(long ms){
        lock(peaks)return heard!=Never && Environment.TickCount64-heard<=ms;
    }
    internal static bool Uncertain=>UncertainDuring(0);
    internal static bool UncertainDuring(long ms){
        lock(peaks){
            long now=Environment.TickCount64;
            return read==Never || now-read>1500 || failed || fault!=Never && now-fault<=ms ||
                unsafeAt!=Never && now-unsafeAt<=ms+2000;
        }
    }
    internal static string Reason(long ms){
        lock(peaks){
            if(Within(ms))return "audio playing "+source;
            if(read==Never || Environment.TickCount64-read>1500)return "audio no reading yet";
            return failed?"audio failed reading":"audio quiet";
        }
    }
    // Collect all sessions into one observation. A broken endpoint must not
    // hide a working one, or turn an incomplete scan into permission to approve.
    internal sealed class Scan{
        internal bool Failed;
        internal readonly Dictionary<uint,float> Observed=new();
        internal readonly Dictionary<uint,int> Outputs=new();
        internal float Peak;
        internal uint Owner;
        internal void Each(int count,Action<int> inspect){
            for(int i=0;i<count;i++){
                try{inspect(i);}catch(Exception){Failed=true;}
            }
        }
        internal void Add(float value,uint pid,int output=-1){
            if(!float.IsFinite(value) || value<0 || value>1){Failed=true;return;}
            if(!Observed.TryGetValue(pid,out float previous) || value>previous){
                Observed[pid]=value;Outputs[pid]=output;
            }
        }
    }
    [ThreadStatic] static Scan? sample;
    internal static bool Observe(Scan scan){
        sample=scan;
        foreach(var (pid,value) in scan.Observed)
            if(pid!=(uint)Environment.ProcessId && value>=.01f)return true;
        return false;
    }
    static string SafeName(uint pid){
        if(pid==0)return "app";
        try{
            using var process=System.Diagnostics.Process.GetProcessById(checked((int)pid));
            string name=process.ProcessName;
            if(Regex.IsMatch(name,@"\A[a-zA-Z0-9_ .-]{1,40}\z"))return name;
        }catch(Exception){}
        return "app";
    }
    internal static void Check(Func<bool> playing)
    {
        if(Interlocked.Exchange(ref busy,1)!=0)return;
        try{
            int started;
            lock(peaks)started=generation;
            sample=null;
            bool sound=false,error=false;
            try{sound=playing();}catch(Exception){error=true;}
            var scan=sample;
            lock(peaks){
                if(started!=generation)return;
                long now=Environment.TickCount64;
                failed=error || scan?.Failed==true;
                if(failed || read!=Never && now-read>1500)fault=now;
                if(scan!=null){
                    // Keep the unfiltered evidence for approvals. Even an excellent
                    // playback match must never make a recorded "yes" trustworthy.
                    if(approvalPeaks.Observe(sound?1f:0f,now))unsafeAt=now;
                    var self=(uint)Environment.ProcessId;
                    bool observedPrior=lastOwner!=0 && scan.Observed.ContainsKey(lastOwner);
                    relay.Filter(scan.Observed,self,now,scan.Outputs);
                    foreach(var (pid,value) in scan.Observed)
                        if(pid!=self && value>scan.Peak){scan.Peak=value;scan.Owner=pid;}
                    if(observedPrior && !scan.Observed.ContainsKey(lastOwner) && scan.Peak<.01f)heard=Never;
                    sound=peaks.Observe(scan.Peak,now);
                }else{peaks.Reset();approvalPeaks.Reset();relay.Reset();}
                if(sound){heard=now;lastOwner=scan?.Owner??0;source=SafeName(lastOwner);}
                read=now;
            }
        }finally{sample=null;Volatile.Write(ref busy,0);}
    }

    static uint lastOwner;
    internal static void Rest(){
        lock(peaks){
            approvalPeaks.Reset();unsafeAt=Never;relay.Reset();lastOwner=0;
            generation++;peaks.Reset();heard=read=fault=Never;failed=false;source="app";
        }
    }
    internal static bool Playing()
    {
        var used=new List<object>();
        var scan=new Scan();
        T Keep<T>(T item){if(item!=null)used.Add(item);return item;}
        try{
            var devices=Keep((IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!);
            // Every active output: a call often uses another one than music.
            devices.EnumAudioEndpoints(0,1,out var outputs);Keep(outputs);
            outputs.GetCount(out int count);
            if(count==0)scan.Failed=true;
            scan.Each(count,i=>{
                outputs.Item(i,out var device);Keep(device);
                var iid=typeof(ISessions).GUID;
                device.Activate(ref iid,23,IntPtr.Zero,out object opened);Keep(opened);
                ((ISessions)opened).GetSessionEnumerator(out var list);Keep(list);
                list.GetCount(out int sessions);
                scan.Each(sessions,j=>{
                    list.GetSession(j,out object item);Keep(item);
                    var session=(ISession)item;
                    session.GetState(out int state);
                    // Skip inactive programs and Windows notification sounds.
                    if(state!=1 || session.IsSystemSoundsSession()==0)return;
                    if(session.GetProcessId(out uint owner)<0){scan.Failed=true;owner=0;}
                    ((IMeter)item).GetPeakValue(out float peak);
                    scan.Add(peak,owner,i);
                });
            });
            return Observe(scan);
        }finally{
            for(int i=used.Count-1;i>=0;i--){
                try{Marshal.ReleaseComObject(used[i]);}catch(Exception){scan.Failed=true;}
            }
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
    [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMeter{void GetPeakValue(out float peak);}
}
