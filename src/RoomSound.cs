using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace DrewOrbit;

// The last four seconds that left this PC's loudspeakers, by the moment they were played.
// Only used to take that sound out of the microphone. Never saved, sent or read as words
// of its own, and gone when the microphone closes. 16 kHz mono.
internal sealed class RoomSound
{
    internal const int Rate=16000,Length=65536;
    internal static long Moment=>At(Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency);
    internal static long At(double seconds)=>(long)(seconds*Rate);
    readonly float[] ring=new float[Length];
    readonly object gate=new();
    long front=long.MinValue/2,loud=long.MinValue/2; // Behind the newest sample, and behind the last one that can be heard.
    // Several outputs add up. A late part goes to its own place.
    internal void Add(long at,ReadOnlySpan<float> sound)
    {
        lock(gate){
            long end=at+sound.Length;
            if(end>front){
                long from=Math.Max(front,end-Length);
                for(long i=from;i<end;i++)ring[i&(Length-1)]=0;
                front=end;
            }
            for(int i=0;i<sound.Length;i++){
                if(at+i<=front-Length-1)continue;
                ring[(at+i)&(Length-1)]+=sound[i];
                if(Math.Abs(sound[i])>.0004f)loud=Math.Max(loud,at+i+1);
            }
        }
    }
    // Up to when the sound is known.
    internal long Known{get{lock(gate)return front;}}
    // Something could be heard during the last ms before this moment.
    internal bool Heard(long at,int ms){lock(gate)return at-loud<=ms*(Rate/1000);}
    // Between two samples when the clocks of microphone and loudspeaker differ a little.
    internal void Read(double from,double step,Span<float> sound)
    {
        lock(gate)
            for(int i=0;i<sound.Length;i++){
                double place=from+i*step;long n=(long)Math.Floor(place);float u=(float)(place-n);
                if(n+2>=front || n-1<=front-Length){sound[i]=0;continue;}
                float a=ring[(n-1)&(Length-1)],b=ring[n&(Length-1)],c=ring[(n+1)&(Length-1)],d=ring[(n+2)&(Length-1)];
                sound[i]=b+.5f*u*(c-a+u*(2*a-5*b+4*c-d+u*(3*(b-c)+d-a)));
            }
    }
}

// Any rate and number of channels to 16 kHz mono, one packet after the other. Follows the
// moments that Windows gives, without a jump for a small difference of the clocks.
internal sealed class RoomWriter
{
    const int Reach=12; // Samples of the result on each side.
    readonly RoomSound room;readonly int rate;
    readonly List<float> input=new();
    readonly double cut;readonly int side;
    double next;long first,place=long.MinValue;
    internal RoomWriter(RoomSound room,int rate)
    {
        this.room=room;this.rate=rate;
        side=(int)Math.Ceiling(Reach*Math.Max(1,rate/16000d));cut=Math.Min(1,16000d/rate)*.94;
    }
    // seconds: when the first sample was played.
    internal void Add(ReadOnlySpan<float> mono,double seconds)
    {
        long wanted=RoomSound.At(seconds);
        double here=place+(first+input.Count-next)*16000d/rate; // Where this packet would go without looking.
        double step=rate/16000d;
        if(place==long.MinValue || Math.Abs(wanted-here)>640){ // 40 ms: a pause, not a clock.
            input.Clear();first=0;next=side;for(int i=0;i<side;i++)input.Add(0);
            next=side;place=wanted;
        }
        else step*=1+Math.Clamp((here-wanted)/16000d*.2,-.001,.001);
        foreach(float s in mono)input.Add(s);
        var made=new List<float>();
        while(next+side<first+input.Count){
            long middle=(long)Math.Floor(next);double sum=0;
            for(long i=middle-side+1;i<=middle+side;i++){
                int q=(int)(i-first);if(q<0)continue;
                double x=i-next,y=x*cut,w=Math.Cos(Math.PI*x/(2*side));
                sum+=input[q]*(Math.Abs(y)<1e-6?1:Math.Sin(Math.PI*y)/(Math.PI*y))*w*w*cut;
            }
            made.Add((float)sum);next+=step;
        }
        if(made.Count>0){room.Add(place,CollectionsMarshal.AsSpan(made));place+=made.Count;}
        int drop=(int)Math.Min(input.Count,(long)next-side-first);
        if(drop>0){input.RemoveRange(0,drop);first+=drop;}
    }
}

// Listens to what Windows sends to the loudspeakers, for as long as the live microphone is
// open. Needs no permission and shows nothing, because nothing leaves this class but RoomSound.
internal sealed class Loudspeakers:IDisposable
{
    readonly RoomSound room;
    readonly Thread thread;
    readonly ManualResetEventSlim stop=new();
    volatile int open;
    // False when Windows gives no sound. The microphone then knows only Godview's own voice.
    internal bool Working=>open>0;
    volatile int turns;string heard="";long heardAt;
    // Grows when the sound moves from one output to another.
    internal int Turns=>turns;
    void Sounds(string id){
        long now=Environment.TickCount64;
        if(id!=heard){
            if(heard!="" && now-heardAt<300)return; // Both play. Neither is new.
            if(heard!="")turns++;
            heard=id;
        }
        heardAt=now;
    }
    internal Loudspeakers(RoomSound room)
    {
        this.room=room;
        thread=new(Run){IsBackground=true,Name="Loudspeaker sound",Priority=ThreadPriority.AboveNormal};
        thread.SetApartmentState(ApartmentState.MTA);thread.Start();
    }
    sealed class Output:IDisposable
    {
        internal string Id="";internal IClient? Client;internal ICapture? Capture;internal RoomWriter? Writer;internal IMeter? Meter;internal IDevice? Device;
        internal int Channels,Bits;internal bool Float;internal long Again;
        public void Dispose()
        {
            try{Client?.Stop();}catch(Exception e) when(Lost(e)){}
            foreach(object? o in new object?[]{Capture,Client,Meter,Device})if(o!=null)Marshal.ReleaseComObject(o);
            Capture=null;Client=null;Meter=null;Device=null;
        }
    }
    static bool Lost(Exception e)=>e is COMException or InvalidCastException or ArgumentException or UnauthorizedAccessException or NotSupportedException or OutOfMemoryException or InvalidComObjectException;
    void Run()
    {
        var outputs=new Dictionary<string,Output>();long look=0;
        try{
            while(!stop.Wait(10)){
                try{
                    long now=Environment.TickCount64;
                    if(now>=look){look=now+(Look(outputs)?150:1500);}
                    foreach(var o in outputs.Values)if(o.Capture!=null)
                        try{Drain(o);}
                        catch(Exception e) when(Lost(e)){o.Dispose();o.Again=now+1000;Count(outputs);}
                }catch(Exception e) when(Lost(e)){open=0;foreach(var o in outputs.Values)o.Dispose();outputs.Clear();look=Environment.TickCount64+2000;}
            }
        }catch(Exception e){
            // Nothing that a sound driver does may close the app. The microphone goes on without this.
            Trace.WriteLine("Loudspeaker sound ended: "+e.GetType().Name);
        }finally{
            open=0;
            foreach(var o in outputs.Values)try{o.Dispose();}catch(Exception e){Trace.WriteLine("Loudspeaker: "+e.GetType().Name);}
        }
    }
    void Count(Dictionary<string,Output> outputs){int n=0;foreach(var o in outputs.Values)if(o.Capture!=null)n++;open=n;}
    int round;string main="";
    // Follows the usual output at once, and any other as soon as something plays there.
    bool Look(Dictionary<string,Output> outputs)
    {
        var devices=(IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
        try{
            // The list of outputs changes rarely, their sound often.
            string usual="";
            if(devices.GetDefaultAudioEndpoint(0,0,out var first)>=0 && first!=null){first.GetId(out usual);Marshal.ReleaseComObject(first);}
            // Another output was chosen or plugged in: look at once.
            if(usual!=main){main=usual;round=0;}
            if(round++%10==0 || outputs.Count==0){
                devices.EnumAudioEndpoints(0,1,out var list);var there=new HashSet<string>();
                list.GetCount(out int count);
                for(int i=0;i<count;i++){
                    list.Item(i,out var device);device.GetId(out string id);there.Add(id);
                    if(outputs.TryGetValue(id,out var known) && known.Device!=null)Marshal.ReleaseComObject(device);
                    else if(known==null || Environment.TickCount64>=known.Again){
                        var o=new Output{Id=id,Device=device};outputs[id]=o;
                        try{o.Meter=(IMeter)Get(device,typeof(IMeter).GUID);}catch(Exception e) when(Lost(e)){}
                    }
                    else Marshal.ReleaseComObject(device);
                    if(id==usual && outputs[id].Device!=null)Open(outputs[id]);
                }
                Marshal.ReleaseComObject(list);
                foreach(string gone in new List<string>(outputs.Keys))if(!there.Contains(gone)){outputs[gone].Dispose();outputs.Remove(gone);}
            }
            foreach(var o in outputs.Values)if(o.Capture==null && o.Meter!=null && o.Meter.GetPeakValue(out float peak)>=0 && peak>.0005f)Open(o);
            Count(outputs);
            return outputs.Count>0;
        }finally{Marshal.ReleaseComObject(devices);}
    }
    static object Get(IDevice device,Guid id){device.Activate(ref id,23,IntPtr.Zero,out object got);return got;}
    void Open(Output o)
    {
        if(o.Capture!=null || Environment.TickCount64<o.Again)return;
        IntPtr format=IntPtr.Zero;
        try{
            var client=o.Client=(IClient)Get(o.Device!,typeof(IClient).GUID);
            client.GetMixFormat(out format);
            int tag=(ushort)Marshal.ReadInt16(format);o.Channels=Marshal.ReadInt16(format,2);int rate=Marshal.ReadInt32(format,4);o.Bits=Marshal.ReadInt16(format,14);
            // Extensible: the kind is the first number of the format's own id.
            o.Float=tag==3 || tag==0xFFFE && Marshal.ReadInt32(format,24)==3;
            if(o.Channels is <1 or >16 || rate is <16000 or >384000 || !(o.Float && o.Bits==32 || !o.Float && o.Bits is 16 or 24 or 32))throw new NotSupportedException();
            const int Loopback=0x20000;
            client.Initialize(0,Loopback,2000000,0,format,IntPtr.Zero);
            var id=typeof(ICapture).GUID;client.GetService(ref id,out object service);
            o.Capture=(ICapture)service;o.Writer=new(room,rate);client.Start();
        }catch(Exception e) when(Lost(e)){
            if(o.Capture!=null)Marshal.ReleaseComObject(o.Capture);if(o.Client!=null)Marshal.ReleaseComObject(o.Client);
            o.Capture=null;o.Client=null;o.Again=Environment.TickCount64+5000;
        }finally{if(format!=IntPtr.Zero)Marshal.FreeCoTaskMem(format);}
    }
    unsafe void Drain(Output o)
    {
        for(int packets=0;packets<40;packets++){
            Marshal.ThrowExceptionForHR(o.Capture!.GetNextPacketSize(out uint waiting));if(waiting==0)return;
            Marshal.ThrowExceptionForHR(o.Capture.GetBuffer(out byte* data,out uint frames,out uint flags,out _,out ulong moment));
            var mono=new float[frames];
            if((flags&2)==0)for(int i=0;i<frames;i++){ // 2: silent.
                float sum=0;
                for(int c=0;c<o.Channels;c++){
                    int n=i*o.Channels+c;
                    sum+=o.Float?((float*)data)[n]:o.Bits==16?((short*)data)[n]/32768f:o.Bits==32?((int*)data)[n]/2147483648f:((data[n*3]<<8|data[n*3+1]<<16|data[n*3+2]<<24)>>8)/8388608f;
                }
                mono[i]=float.IsFinite(sum)?sum/o.Channels:0;
            }
            Marshal.ThrowExceptionForHR(o.Capture.ReleaseBuffer(frames));
            // 4: Windows is unsure about the moment. Now is close enough.
            double seconds=(flags&4)!=0 || moment==0?Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency:moment/1e7;
            foreach(float v in mono)if(Math.Abs(v)>.0004f){Sounds(o.Id);break;}
            o.Writer!.Add(mono,seconds);
        }
    }
    public void Dispose()
    {
        stop.Set();
        // Windows can hold a call for a moment when a device goes away.
        if(thread.Join(500))stop.Dispose();
    }

    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices{void EnumAudioEndpoints(int flow,int states,out IList outputs);[PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out IDevice? device);}
    [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IList{void GetCount(out int count);void Item(int index,out IDevice device);}
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevice{void Activate(ref Guid iid,int context,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)] out object item);void OpenPropertyStore();void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);}
    [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMeter{[PreserveSig] int GetPeakValue(out float peak);}
    // The methods in between are only here to keep the order.
    [ComImport,Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IClient
    {
        void Initialize(int mode,int flags,long duration,long period,IntPtr format,IntPtr session);
        void GetBufferSize();void GetStreamLatency();void GetCurrentPadding();void IsFormatSupported();
        void GetMixFormat(out IntPtr format);
        void GetDevicePeriod();
        void Start();void Stop();void Reset();void SetEventHandle();
        void GetService(ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)] out object service);
    }
    [ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal unsafe interface ICapture
    {
        [PreserveSig] int GetBuffer(out byte* data,out uint frames,out uint flags,out ulong position,out ulong moment);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }
}
