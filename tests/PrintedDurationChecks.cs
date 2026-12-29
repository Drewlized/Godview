using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;

namespace DrewOrbit;

internal static class PrintedDurationChecks
{
    // Isolated contract, timestamps in explicitly identified monotonic tick domains.
    internal sealed record Generation(long Stream,long Window,long ProcessLifetime,long Focus,long Movement,long Topology,long Revision,long VisualStream){
        internal bool Valid=>Stream>0 && Window>0 && ProcessLifetime>0 && Focus>0 && Movement>0 && Topology>0 && Revision>0 && VisualStream>0;
    }
    internal sealed record ContextStamp(long Tick,long Completed,long Clock,long Frequency,Generation State,bool Complete,long Sequence,bool TimestampReliable);
    internal sealed record ContextIntent(long Tick,long Clock,long Frequency,Generation State,long Completed,bool Final,bool Complete,bool Discontinuous,bool Superseded,long Utterance,long UtteranceRevision,bool TimestampReliable);
    internal sealed record CurrentContext(long Clock,long Frequency,Generation State,long Sequence,long Utterance,long UtteranceRevision);
    internal static bool ContextFresh(ContextStamp f,ContextIntent i,CurrentContext current,long now,long frameAge,long utteranceAge,long skew,System.Threading.CancellationToken ct=default)=>
        !ct.IsCancellationRequested && current.State.Valid && f.Sequence>0 && f.Sequence==current.Sequence && i.Utterance>0 && i.Utterance==current.Utterance && i.UtteranceRevision>0 && i.UtteranceRevision==current.UtteranceRevision && f.TimestampReliable && i.TimestampReliable && f.Complete && i.Final && i.Complete && !i.Discontinuous && !i.Superseded && i.Completed>=i.Tick && now>=i.Completed &&
        current.Clock>0 && current.Frequency>0 && f.Clock==current.Clock && i.Clock==current.Clock &&
        f.Frequency==current.Frequency && i.Frequency==current.Frequency &&
        f.Tick>=0 && i.Tick>=0 && f.Completed>=f.Tick && now>=f.Completed && now>=i.Tick &&
        frameAge>=0 && utteranceAge>=0 && skew>=0 &&
        now-f.Tick<=frameAge && now-i.Tick<=utteranceAge &&
        Math.Max(f.Tick,i.Tick)-Math.Min(f.Tick,i.Tick)<=skew &&
        f.State==current.State && i.State==current.State;
    internal sealed record MoveRegion(Rectangle Source,Point Destination);
    internal sealed record DirtyRegion(Rectangle Area,byte[] Pixels,int Pitch);
    // Isolated packed output; source and dirty buffers must remain immutable for the call.
    internal static byte[]? Reconstruct(byte[] previous,int width,int height,int pitch,int pixelStride,
        long previousGeneration,long generation,long previousSequence,long sequence,MoveRegion[] moves,DirtyRegion[] dirty){
        if(width<=0 || height<=0 || pixelStride<=0 || pixelStride>16)return null;
        long row=(long)width*pixelStride;
        if(row>64*1024*1024 || height>(64*1024*1024)/row)return null;
        var output=new byte[(int)(row*height)];
        return ReconstructInto(output,previous,width,height,pitch,pixelStride,previousGeneration,generation,previousSequence,sequence,moves,dirty)?output:null;
    }
    internal static bool ReconstructInto(byte[] output,byte[] previous,int width,int height,int pitch,int pixelStride,
        long previousGeneration,long generation,long previousSequence,long sequence,
        MoveRegion[] moves,DirtyRegion[] dirty){
        if(width<=0 || height<=0 || pixelStride<=0 || pixelStride>16 || previousGeneration<=0 ||
            generation!=previousGeneration || previousSequence<=0 || previousSequence==long.MaxValue ||
            sequence!=previousSequence+1)return false;
        long row=(long)width*pixelStride;
        if(row>int.MaxValue || pitch<row || (long)pitch*height>previous.Length ||
            row*height>64*1024*1024)return false;
        bool Fits(Rectangle b)=>b.X>=0 && b.Y>=0 && b.Width>0 && b.Height>0 &&
            (long)b.X+b.Width<=width && (long)b.Y+b.Height<=height;
        foreach(var m in moves)
            if(!Fits(m.Source) || !Fits(new Rectangle(m.Destination,m.Source.Size)))return false;
        foreach(var d in dirty)
            if(!Fits(d.Area) || d.Pitch<(long)d.Area.Width*pixelStride ||
                (long)d.Pitch*d.Area.Height>d.Pixels.Length)return false;
        int packed=(int)row;
        if(output.Length<packed*height || ReferenceEquals(output,previous))return false;
        foreach(var d in dirty)if(ReferenceEquals(output,d.Pixels))return false;
        for(int y=0;y<height;y++)Buffer.BlockCopy(previous,y*pitch,output,y*packed,packed);
        foreach(var m in moves)
            for(int y=0;y<m.Source.Height;y++)
                Buffer.BlockCopy(previous,(m.Source.Y+y)*pitch+m.Source.X*pixelStride,
                    output,(m.Destination.Y+y)*packed+m.Destination.X*pixelStride,m.Source.Width*pixelStride);
        foreach(var d in dirty)
            for(int y=0;y<d.Area.Height;y++)
                Buffer.BlockCopy(d.Pixels,y*d.Pitch,output,(d.Area.Y+y)*packed+d.Area.X*pixelStride,d.Area.Width*pixelStride);
        return true;
    }
    // Single-use internal authorization; external application state is not atomic.
    internal sealed class DispatchPermit {
        readonly CurrentContext bound;
        readonly long task,target,expires;
        int consumed;
        internal DispatchPermit(CurrentContext bound,long task,long target,long expires){
            this.bound=bound;this.task=task;this.target=target;this.expires=expires;
        }
        internal bool TryConsume(CurrentContext current,long task,long target,long now,System.Threading.CancellationToken ct){
            if(ct.IsCancellationRequested || !bound.State.Valid || bound!=current || this.task<=0 ||
                this.target<=0 || task!=this.task || target!=this.target || now<0 || now>expires)return false;
            return System.Threading.Interlocked.CompareExchange(ref consumed,1,0)==0;
        }
    }
    // Isolated exact-content single-flight. Owned input, bounded active work, no result cache.
    internal sealed record RecognitionKey(long Generation,long Window,Rectangle Region,int Width,int Height,int Format,string Language,string Options);
    internal sealed class RecognitionFlights {
        sealed record Flight(RecognitionKey Key,byte[] Bytes,TaskCompletionSource<string> Completion);
        readonly object gate=new();
        readonly System.Collections.Generic.List<Flight> active=new();
        long generation=1;
        internal void Invalidate(long next){lock(gate){if(next<=generation)throw new ArgumentOutOfRangeException(nameof(next));generation=next;}}
        internal async Task<string> Read(RecognitionKey key,byte[] bytes,Func<byte[],Task<string>> recognize,System.Threading.CancellationToken ct){
            ct.ThrowIfCancellationRequested();
            Flight? flight=null;bool producer=false;
            lock(gate){
                if(key.Generation!=generation || bytes.Length==0 || bytes.Length>1024*1024)throw new InvalidOperationException("Invalid recognition input");
                foreach(var f in active)if(f.Key==key && f.Bytes.AsSpan().SequenceEqual(bytes)){flight=f;break;}
                if(flight==null){
                    if(active.Count>=4)throw new InvalidOperationException("Recognition capacity exhausted");
                    flight=new Flight(key,(byte[])bytes.Clone(),new(TaskCreationOptions.RunContinuationsAsynchronously));
                    active.Add(flight);producer=true;
                }
            }
            if(producer)_=Produce(flight,recognize);
            var result=await flight.Completion.Task.WaitAsync(ct);
            lock(gate){ct.ThrowIfCancellationRequested();if(key.Generation!=generation)throw new InvalidOperationException("Obsolete recognition");}
            return result;
        }
        async Task Produce(Flight f,Func<byte[],Task<string>> recognize){
            try{
                var value=await recognize((byte[])f.Bytes.Clone());
                lock(gate){
                    active.Remove(f);
                    if(f.Key.Generation==generation)f.Completion.TrySetResult(value);
                    else f.Completion.TrySetException(new InvalidOperationException("Obsolete recognition"));
                }
            }catch(Exception e){lock(gate){active.Remove(f);f.Completion.TrySetException(e);}}
        }
    }
    // Isolated authorization policy. Stable IDs must come from an authenticated topology provider.
    internal enum MonitorMode { Single, Multiple, All, FollowActive }
    internal sealed class MonitorScope {
        readonly System.Collections.Generic.HashSet<string> selected;
        readonly System.Collections.Generic.HashSet<string> connected;
        readonly MonitorMode mode;
        readonly string? active;
        internal long Generation {get;}
        internal MonitorScope(long generation,MonitorMode mode,string[] selected,string[] connected,string? active){
            if(generation<=0 || !Enum.IsDefined(mode))throw new ArgumentException("Invalid scope");
            this.selected=new(selected,StringComparer.Ordinal);
            this.connected=new(connected,StringComparer.Ordinal);
            if(this.selected.Contains("") || this.connected.Contains("") ||
                (mode==MonitorMode.Single && this.selected.Count!=1) ||
                (mode==MonitorMode.Multiple && this.selected.Count==0) ||
                (mode==MonitorMode.All && this.selected.Count!=0))throw new ArgumentException("Invalid selection");
            Generation=generation;this.mode=mode;this.active=active;
        }
        internal bool Allows(string display,long generation){
            if(generation!=Generation || !connected.Contains(display))return false;
            return mode switch{
                MonitorMode.All=>true,
                MonitorMode.Single or MonitorMode.Multiple=>selected.Contains(display),
                MonitorMode.FollowActive=>display==active && (selected.Count==0 || selected.Contains(display)),
                _=>false
            };
        }
        // Spanning capture/action requires every intersected display to be authorized.
        internal bool AllowsSpan(string[] displays,long generation)=>
            displays.Length>0 && Array.TrueForAll(displays,d=>Allows(d,generation));
    }
    // Fixed capacity, no raw buffer escapes. Publication transfers writer ownership.
    internal delegate bool FillFrame(string display,Span<byte> destination);
    internal sealed class FrameSlots:IDisposable {
        readonly object gate=new();
        readonly byte[][] buffers;
        readonly int[] refs;
        IDisposable? reservation;
        bool retired;
        internal FrameSlots(int count,int bytes,FrameBudget? budget=null){
            if(count<=0 || bytes<=0 || (long)count*bytes>128*1024*1024)throw new ArgumentException("Frame budget");
            reservation=budget?.Reserve((long)count*bytes,0);
            if(budget!=null && reservation==null)throw new InvalidOperationException("Global frame capacity");
            try{
                buffers=new byte[count][];refs=new int[count];
                for(int i=0;i<count;i++)buffers[i]=new byte[bytes];
            }catch{reservation?.Dispose();throw;}
        }
        internal Writer? Acquire(){
            lock(gate){if(retired)return null;for(int i=0;i<refs.Length;i++)if(refs[i]==0){refs[i]=-1;Array.Clear(buffers[i]);return new Writer(this,i);}return null;}
        }
        void RetireIfIdle(){
            if(!retired || Array.Exists(refs,x=>x!=0))return;
            for(int i=0;i<buffers.Length;i++){if(buffers[i]!=null)Array.Clear(buffers[i]);buffers[i]=null!;}
            reservation?.Dispose();reservation=null;
        }
        public void Dispose(){lock(gate){retired=true;RetireIfIdle();}}
        internal sealed class Writer:IDisposable {
            readonly FrameSlots owner;readonly int slot;bool live=true;bool filling;
            internal Writer(FrameSlots owner,int slot){this.owner=owner;this.slot=slot;}
            internal void CopyFrom(byte[] source){lock(owner.gate){if(!live || filling)throw new InvalidOperationException("Writer unavailable");if(source.Length!=owner.buffers[slot].Length)throw new ArgumentException("Frame size");source.CopyTo(owner.buffers[slot],0);}}
            internal bool Fill(string display,FillFrame fill){
                byte[] buffer;
                lock(owner.gate){if(!live || filling)throw new InvalidOperationException("Writer unavailable");filling=true;buffer=owner.buffers[slot];}
                try{return fill(display,buffer.AsSpan());}
                finally{lock(owner.gate){filling=false;}}
            }
            internal Reader Publish(){lock(owner.gate){if(!live)throw new ObjectDisposedException(nameof(Writer));if(filling)throw new InvalidOperationException("Writer still filling");if(owner.retired)throw new ObjectDisposedException(nameof(FrameSlots));live=false;owner.refs[slot]=1;return new Reader(owner,slot);}}
            public void Dispose(){lock(owner.gate){if(filling)throw new InvalidOperationException("Writer filling");if(live){live=false;owner.refs[slot]=0;owner.RetireIfIdle();}}}
        }
        internal sealed class Reader:IDisposable {
            readonly FrameSlots owner;readonly int slot;bool live=true;
            internal Reader(FrameSlots owner,int slot){this.owner=owner;this.slot=slot;}
            internal Reader Retain(){lock(owner.gate){if(!live)throw new ObjectDisposedException(nameof(Reader));checked{owner.refs[slot]++;}return new Reader(owner,slot);}}
            internal byte Read(int offset){lock(owner.gate){if(!live)throw new ObjectDisposedException(nameof(Reader));return owner.buffers[slot][offset];}}
            internal bool CopyRange(int offset,Span<byte> destination){
                lock(owner.gate){
                    if(!live || offset<0 || destination.Length>owner.buffers[slot].Length-offset)return false;
                    owner.buffers[slot].AsSpan(offset,destination.Length).CopyTo(destination);
                    return true;
                }
            }
            internal bool CompareAndRemember(byte[] snapshot,bool initialized){
                lock(owner.gate){
                    if(!live || snapshot.Length!=owner.buffers[slot].Length || snapshot.Length>64*1024)throw new InvalidOperationException("Invalid semantic snapshot");
                    var current=owner.buffers[slot].AsSpan();bool equal=initialized && current.SequenceEqual(snapshot);
                    if(!equal)current.CopyTo(snapshot);return equal;
                }
            }
            public void Dispose(){lock(owner.gate){if(live){live=false;owner.refs[slot]--;owner.RetireIfIdle();}}}
        }
    }
    // One pending observation per authorized display; one consumer at a time.
    internal sealed class LatestFrames:IDisposable {
        readonly object gate=new();
        readonly System.Collections.Generic.Dictionary<string,(long Sequence,FrameSlots.Reader Lease)> pending=new(StringComparer.Ordinal);
        readonly System.Collections.Generic.Dictionary<string,long> last=new(StringComparer.Ordinal);
        readonly int limit;MonitorScope scope;bool closed;long dropped;string? lastServed;
        internal LatestFrames(MonitorScope scope,int limit){if(limit<=0)throw new ArgumentException("Capacity");this.scope=scope;this.limit=limit;}
        internal long Dropped {get{lock(gate)return dropped;}}
        internal bool Offer(string display,long generation,long sequence,FrameSlots.Reader lease){
            lock(gate){
                if(closed || !scope.Allows(display,generation) || sequence<=0 ||
                    (last.TryGetValue(display,out long seen) && sequence<=seen) ||
                    (!pending.ContainsKey(display) && pending.Count>=limit) ||
                    (!last.ContainsKey(display) && last.Count>=limit)){dropped++;return false;}
                var owned=lease.Retain();
                if(pending.Remove(display,out var old)){old.Lease.Dispose();dropped++;}
                pending.Add(display,(sequence,owned));last[display]=sequence;return true;
            }
        }
        internal FrameSlots.Reader? Take(string display,long generation){
            lock(gate){if(closed || !scope.Allows(display,generation) || !pending.Remove(display,out var item))return null;return item.Lease;}
        }
        // Round-robin over pending authorized identities: a busy source cannot monopolize selection.
        internal (string Display,long Sequence,FrameSlots.Reader Lease)? TakeFair(long generation){
            lock(gate){
                if(closed || generation!=scope.Generation)return null;
                string? first=null,next=null;
                foreach(string candidate in pending.Keys){
                    if(!scope.Allows(candidate,generation))continue;
                    if(first==null || StringComparer.Ordinal.Compare(candidate,first)<0)first=candidate;
                    if((lastServed==null || StringComparer.Ordinal.Compare(candidate,lastServed)>0) &&
                        (next==null || StringComparer.Ordinal.Compare(candidate,next)<0))next=candidate;
                }
                string? selected=next??first;
                if(selected==null || !pending.Remove(selected,out var item))return null;
                lastServed=selected;return(selected,item.Sequence,item.Lease);
            }
        }
        internal void ChangeScope(MonitorScope next){
            lock(gate){if(closed || next.Generation<=scope.Generation)throw new InvalidOperationException("Obsolete scope");Clear();lastServed=null;scope=next;}
        }
        void Clear(){foreach(var item in pending.Values){item.Lease.Dispose();dropped++;}pending.Clear();last.Clear();}
        public void Dispose(){lock(gate){if(!closed){closed=true;Clear();}}}
    }
    // Authoritative scope and immutable provenance for isolated capture admission.
    internal sealed class CaptureAuthority {
        readonly object gate=new();
        MonitorScope scope;
        long topology;
        readonly System.Collections.Generic.Dictionary<string,long> sequences=new(StringComparer.Ordinal);
        readonly System.Collections.Generic.Dictionary<string,long> ticks=new(StringComparer.Ordinal);
        readonly System.Collections.Generic.Dictionary<string,long> publishedSequences=new(StringComparer.Ordinal);
        readonly System.Collections.Generic.Dictionary<string,(object Session,long Semantic,long Tick)> publishedSemantic=new(StringComparer.Ordinal);
        readonly System.Collections.Generic.Dictionary<string,object> sessions=new(StringComparer.Ordinal);
        readonly object issuer=new();
        internal sealed class SemanticState {
            internal readonly byte[] Snapshot;
            internal long Generation;
            internal SemanticState(int bytes){Snapshot=new byte[bytes];}
        }
        internal CaptureAuthority(MonitorScope initial,long topology){
            if(topology<=0)throw new ArgumentException("Topology");scope=initial;this.topology=topology;
        }
        internal sealed class Stamp {
            internal readonly string Display;
            internal readonly long Authorization,Topology,Sequence,Tick;
            internal readonly object? Session;
            private readonly object issuer;
            internal bool IssuedBy(object candidate)=>ReferenceEquals(issuer,candidate);
            internal Stamp(object issuer,string display,long authorization,long topology,long sequence,long tick,object? session){
                this.issuer=issuer;Session=session;
                Display=display;Authorization=authorization;Topology=topology;Sequence=sequence;Tick=tick;
            }
        }
        // Enrollment is a separate explicit boundary, not inferred from a successful frame.
        // A replaced producer cannot re-enroll itself; old stamps fail even before a replacement publishes.
        internal bool Enroll(string display,long authorization,long topology,object session){
            lock(gate){
                if(topology!=this.topology || !scope.Allows(display,authorization))return false;
                sessions[display]=session;sequences.Remove(display);ticks.Remove(display);publishedSequences.Remove(display);publishedSemantic.Remove(display);return true;
            }
        }
        internal void Retire(string display,object session){
            lock(gate){if(sessions.TryGetValue(display,out var current) && ReferenceEquals(current,session)){
                // Keep a tombstone until scope changes so unbound stamps cannot take over a retired source.
                sessions[display]=issuer;sequences.Remove(display);ticks.Remove(display);publishedSequences.Remove(display);publishedSemantic.Remove(display);
            }}
        }
        bool SessionLocked(string display,object? session)=>sessions.TryGetValue(display,out var enrolled)?ReferenceEquals(enrolled,session):session==null;
        internal Stamp? Admit(string display,long authorization,long topology,long sequence,long tick,object? session=null){
            lock(gate){
                if(topology!=this.topology || !scope.Allows(display,authorization) || !SessionLocked(display,session) || sequence<=0 || tick<0 ||
                    (sequences.TryGetValue(display,out var seen) && sequence<=seen) ||
                    (ticks.TryGetValue(display,out var priorTick) && tick<priorTick))return null;
                sequences[display]=sequence;ticks[display]=tick;
                return new Stamp(issuer,display,authorization,topology,sequence,tick,session);
            }
        }
        internal bool AllowsSource(string display,long authorization,long topology,object? session=null){
            lock(gate)return topology==this.topology && scope.Allows(display,authorization) && SessionLocked(display,session);
        }
        bool AuthorizedLocked(Stamp stamp)=>stamp.IssuedBy(issuer) && stamp.Topology==topology && scope.Allows(stamp.Display,stamp.Authorization) && SessionLocked(stamp.Display,stamp.Session);
        internal bool Authorized(Stamp stamp){
            lock(gate)return AuthorizedLocked(stamp);
        }
        // Linearize only bounded managed publication/read operations with scope replacement.
        // No provider callback or native acquisition executes under this gate.
        internal FrameSlots.Reader? PublishAuthorized(Stamp stamp,FrameSlots.Writer writer,object? session=null,SemanticState? semantic=null,System.Threading.CancellationToken cancel=default){
            lock(gate){
                if(cancel.IsCancellationRequested || !AuthorizedLocked(stamp) || !ReferenceEquals(stamp.Session,session) || (publishedSequences.TryGetValue(stamp.Display,out var prior) && stamp.Sequence<=prior))return null;
                var reader=writer.Publish();
                try{
                    // The bounded exact comparison and successful-publication metadata share the authority fence.
                    if(session!=null && semantic!=null){
                        if(!reader.CompareAndRemember(semantic.Snapshot,semantic.Generation!=0))semantic.Generation=checked(semantic.Generation+1);
                        publishedSemantic[stamp.Display]=(session,semantic.Generation,stamp.Tick);
                    }else publishedSemantic.Remove(stamp.Display);
                    publishedSequences[stamp.Display]=stamp.Sequence;return reader;
                }catch{publishedSemantic.Remove(stamp.Display);reader.Dispose();throw;}
            }
        }
        internal byte ReadAuthorized(Stamp stamp,FrameSlots.Reader reader,int offset){
            lock(gate){
                if(!AuthorizedLocked(stamp))throw new InvalidOperationException("Revoked observation");
                return reader.Read(offset);
            }
        }
        bool CurrentLocked(Stamp stamp)=>AuthorizedLocked(stamp) &&
            sequences.TryGetValue(stamp.Display,out var seen) && seen==stamp.Sequence;
        internal bool Current(Stamp stamp){lock(gate)return CurrentLocked(stamp);}
        // Synthetic clock domain only: caller must supply ticks from the same authoritative clock.
        bool UsefulLocked(Stamp stamp,long now,long maxAge,System.Threading.CancellationToken cancel)=>
            !cancel.IsCancellationRequested && maxAge>=0 && now>=stamp.Tick && now-stamp.Tick<=maxAge && AuthorizedLocked(stamp) &&
            publishedSequences.TryGetValue(stamp.Display,out var published) && published==stamp.Sequence;
        internal bool SemanticUseful(Stamp stamp,object session,long semantic,long now,long maxAge,System.Threading.CancellationToken cancel){
            lock(gate)return semantic>0 && !cancel.IsCancellationRequested && maxAge>=0 && AuthorizedLocked(stamp) &&
                publishedSemantic.TryGetValue(stamp.Display,out var latest) && ReferenceEquals(session,latest.Session) &&
                latest.Semantic==semantic && now>=latest.Tick && now-latest.Tick<=maxAge;
        }
        internal bool Useful(Stamp stamp,long now,long maxAge,System.Threading.CancellationToken cancel){
            lock(gate)return UsefulLocked(stamp,now,maxAge,cancel);
        }
        internal bool CopyUseful(Stamp stamp,FrameSlots.Reader reader,int offset,Span<byte> destination,long now,long maxAge,System.Threading.CancellationToken cancel){
            // Cap each critical section. No callback or unbounded/native operation executes here.
            if(destination.Length==0 || destination.Length>64*1024)return false;
            lock(gate){
                if(!UsefulLocked(stamp,now,maxAge,cancel))return false;
                return reader.CopyRange(offset,destination);
            }
        }
        internal void Replace(MonitorScope next,long topology){
            lock(gate){
                if(next.Generation<=scope.Generation || topology<this.topology)throw new InvalidOperationException("Obsolete authorization");
                scope=next;this.topology=topology;sequences.Clear();ticks.Clear();publishedSequences.Clear();publishedSemantic.Clear();sessions.Clear();
            }
        }
    }
    // Shared admission budget; reservations survive cancellation until physical ownership ends.
    internal sealed class FrameBudget {
        readonly object gate=new();
        readonly long cpuLimit,gpuLimit;
        long cpu,gpu;
        internal FrameBudget(long cpuLimit,long gpuLimit){
            if(cpuLimit<0 || gpuLimit<0)throw new ArgumentException("Budget");this.cpuLimit=cpuLimit;this.gpuLimit=gpuLimit;
        }
        internal (long Cpu,long Gpu) Used {get{lock(gate)return(cpu,gpu);}}
        internal IDisposable? Reserve(long c,long g){
            lock(gate){
                if(c<0 || g<0 || (c==0 && g==0) || c>cpuLimit-cpu || g>gpuLimit-gpu)return null;
                var lease=new Reservation(this,c,g);cpu+=c;gpu+=g;return lease;
            }
        }
        sealed class Reservation:IDisposable{
            readonly FrameBudget owner;readonly long c,g;bool live=true;
            internal Reservation(FrameBudget owner,long c,long g){this.owner=owner;this.c=c;this.g=g;}
            public void Dispose(){lock(owner.gate){if(!live)return;live=false;owner.cpu-=c;owner.gpu-=g;}}
        }
    }
    // Synthetic source-bound acquisition: callers cannot supply a separate frame stamp.
    internal sealed class AuthorizedSource:IDisposable {
        readonly CaptureAuthority authority;
        readonly string display;
        readonly long authorization,topology;
        FrameSlots? pool;
        readonly FrameBudget budget;
        readonly int bytes;
        readonly bool exactSmallFrames;
        readonly int poolSlots;
        readonly Guid sessionIdentity=Guid.NewGuid();
        CaptureAuthority.SemanticState? semantic;
        IDisposable? semanticLease;
        bool busy;
        readonly object gate=new();
        bool closed;
        readonly bool enrolled;
        long recognitionConfiguration=1;
        internal AuthorizedSource(CaptureAuthority authority,string display,long authorization,long topology,FrameBudget budget,int bytes,bool exactSmallFrames=false,int poolSlots=2){
            if(poolSlots<2 || poolSlots>4 || bytes<=0 || (long)bytes*poolSlots>128L*1024*1024 || (exactSmallFrames && bytes>64*1024))throw new ArgumentException("Invalid source fixture size");
            this.authority=authority;this.display=display;this.authorization=authorization;this.topology=topology;
            this.budget=budget;this.bytes=bytes;this.exactSmallFrames=exactSmallFrames;this.poolSlots=poolSlots;
            enrolled=authority.Enroll(display,authorization,topology,this);
        }
        // A runtime owner must advance this epoch on model, layout, color, preprocessing, ROI or options changes.
        internal void AdvanceRecognitionConfiguration(long revision){
            lock(gate){if(closed || revision<=recognitionConfiguration)throw new InvalidOperationException("Obsolete recognition configuration");recognitionConfiguration=revision;}
        }
        // Descriptive immutable identity only. It never grants authority to dispatch or read.
        internal sealed record ObservationIdentity(Guid Session,string Display,long Authorization,long Topology,long Frame,long Tick,long Semantic,long Configuration);
        internal sealed class Observation:IDisposable {
            readonly AuthorizedSource source;
            readonly CaptureAuthority.Stamp stamp;
            readonly FrameSlots.Reader reader;
            readonly long semanticGeneration,configuration;
            bool disposed;
            internal Observation(AuthorizedSource source,CaptureAuthority.Stamp stamp,FrameSlots.Reader reader,long semanticGeneration,long configuration){
                this.source=source;this.stamp=stamp;this.reader=reader;this.semanticGeneration=semanticGeneration;this.configuration=configuration;
            }
            internal string Display=>stamp.Display;
            internal long Sequence=>stamp.Sequence;
            internal long CaptureTick=>stamp.Tick;
            internal long Authorization=>stamp.Authorization;
            internal ObservationIdentity Identity=>new(source.sessionIdentity,stamp.Display,stamp.Authorization,stamp.Topology,stamp.Sequence,stamp.Tick,semanticGeneration,configuration);
            internal Observation? RetainUseful(long now,long maxAge){
                lock(source.gate){
                    if(disposed || source.closed || configuration!=source.recognitionConfiguration || !source.authority.Useful(stamp,now,maxAge,default))return null;
                    return new Observation(source,stamp,reader.Retain(),semanticGeneration,configuration);
                }
            }
            internal bool Authorized{get{lock(source.gate)return !disposed && !source.closed && source.authority.Authorized(stamp);}}
            internal byte Read(int offset){
                lock(source.gate){
                    if(disposed || source.closed)throw new InvalidOperationException("Retired observation session");
                    return source.authority.ReadAuthorized(stamp,reader,offset);
                }
            }
            // Destination is caller-owned pre-reserved storage. Fail closed and zero on denial.
            internal bool CopyUseful(int offset,Span<byte> destination,long now,long maxAge,System.Threading.CancellationToken cancel){
                if(destination.Length>64*1024)throw new ArgumentOutOfRangeException(nameof(destination));
                lock(source.gate){
                    if(!disposed && !source.closed && source.authority.CopyUseful(stamp,reader,offset,destination,now,maxAge,cancel))return true;
                    destination.Clear();return false;
                }
            }
            // Revalidate late OCR/inference results independently; not an external dispatch permission.
            internal bool AcceptResult(long now,long maxAge,System.Threading.CancellationToken cancel){
                lock(source.gate)return !disposed && !source.closed && configuration==source.recognitionConfiguration && source.authority.Useful(stamp,now,maxAge,cancel);
            }
            // Exact-content semantic reuse is recognition-only. Strict publication freshness remains separate.
            internal bool AcceptSemanticResult(long now,long maxAge,System.Threading.CancellationToken cancel){
                lock(source.gate)return !disposed && !source.closed && configuration==source.recognitionConfiguration && source.authority.SemanticUseful(stamp,source,semanticGeneration,now,maxAge,cancel);
            }
            public void Dispose(){lock(source.gate){if(!disposed){disposed=true;reader.Dispose();}}}
        }
        internal Observation? Capture(long sequence,long tick,FillFrame acquire,System.Threading.CancellationToken cancel=default){
            CaptureAuthority.Stamp? stamp;
            long configuration;
            FrameSlots.Writer? writer;
            lock(gate){
                if(closed || !enrolled || busy || cancel.IsCancellationRequested || !authority.AllowsSource(display,authorization,topology,this))return null;
                configuration=recognitionConfiguration;
                stamp=authority.Admit(display,authorization,topology,sequence,tick,this);
                if(stamp==null)return null;
                if(pool==null){
                    try{
                        if(exactSmallFrames){
                            semanticLease=budget.Reserve(checked(bytes+128L),0)??throw new InvalidOperationException("Semantic admission denied");
                            semantic=new CaptureAuthority.SemanticState(bytes);
                        }
                        pool=new FrameSlots(poolSlots,bytes,budget);
                    }catch{
                        semantic=null;semanticLease?.Dispose();semanticLease=null;throw;
                    }
                }
                writer=pool.Acquire();
                if(writer==null)return null;
                busy=true;
            }
            try{
                using(writer){
                    if(cancel.IsCancellationRequested || !authority.Authorized(stamp))return null;
                    if(!writer.Fill(display,acquire))return null;
                    lock(gate){
                        if(closed || cancel.IsCancellationRequested || configuration!=recognitionConfiguration)return null;
                        var published=authority.PublishAuthorized(stamp,writer,this,semantic,cancel);
                        return published==null?null:new Observation(this,stamp,published,semantic?.Generation??0,configuration);
                    }
                }
            }finally{lock(gate){busy=false;}}
        }
        public void Dispose(){lock(gate){if(!closed){closed=true;if(enrolled)authority.Retire(display,this);pool?.Dispose();if(semantic!=null){Array.Clear(semantic.Snapshot);semantic=null;semanticLease?.Dispose();semanticLease=null;}}}}
    }

    // Isolated consumer scheduler: one active producer and one latest pending observation per display.
    // A canceled/obsolete producer retains its frame until its actual completion notification.
    internal sealed class FairRecognitionScheduler:IDisposable {
        readonly object gate=new();
        MonitorScope scope;readonly int displayLimit,laneLimit;
        readonly System.Collections.Generic.Dictionary<string,AuthorizedSource.Observation> pending=new(StringComparer.Ordinal);
        readonly System.Collections.Generic.Dictionary<string,Work> active=new(StringComparer.Ordinal);
        string? lastServed;bool closed;long dropped,accepted,rejected;
        internal FairRecognitionScheduler(MonitorScope scope,int displayLimit,int laneLimit){
            if(displayLimit<=0 || displayLimit>16 || laneLimit<=0 || laneLimit>displayLimit)throw new ArgumentException("Scheduler capacity");
            this.scope=scope;this.displayLimit=displayLimit;this.laneLimit=laneLimit;
        }
        internal sealed class Work {
            internal readonly AuthorizedSource.Observation Observation;
            internal readonly long Start;
            internal Work(AuthorizedSource.Observation observation,long start){Observation=observation;Start=start;}
            internal string Display=>Observation.Display;
            internal long Sequence=>Observation.Sequence;
            internal long QueueAge=>Start-Observation.CaptureTick;
        }
        internal (int Pending,int Active,long Dropped,long Accepted,long Rejected) Stats {
            get{lock(gate)return(pending.Count,active.Count,dropped,accepted,rejected);}
        }
        internal bool Offer(AuthorizedSource.Observation item,long now,long maxAge){
            lock(gate){
                if(closed || !scope.Allows(item.Display,item.Authorization) ||
                    (!pending.ContainsKey(item.Display) && pending.Count>=displayLimit)){dropped++;return false;}
                // Strict latest publication and current session are independently checked.
                var owned=item.RetainUseful(now,maxAge);
                if(owned==null){dropped++;return false;}
                if(pending.Remove(item.Display,out var prior)){prior.Dispose();dropped++;}
                pending[item.Display]=owned;return true;
            }
        }
        internal Work? TryStart(long now,long maxAge){
            lock(gate){
                if(closed || active.Count>=laneLimit)return null;
                string? first=null,next=null;
                // Purge stale queued items before selecting an idle authorized lane.
                var stale=new System.Collections.Generic.List<string>();
                foreach(var pair in pending){
                    var item=pair.Value;
                    if(!scope.Allows(pair.Key,item.Authorization) || !item.AcceptResult(now,maxAge,default)){stale.Add(pair.Key);continue;}
                    if(active.ContainsKey(pair.Key))continue;
                    if(first==null || StringComparer.Ordinal.Compare(pair.Key,first)<0)first=pair.Key;
                    if((lastServed==null || StringComparer.Ordinal.Compare(pair.Key,lastServed)>0) &&
                        (next==null || StringComparer.Ordinal.Compare(pair.Key,next)<0))next=pair.Key;
                }
                foreach(string id in stale){pending[id].Dispose();pending.Remove(id);dropped++;}
                string? selected=next??first;if(selected==null)return null;
                var observation=pending[selected];
                var work=new Work(observation,now);active.Add(selected,work);
                pending.Remove(selected);lastServed=selected;return work;
            }
        }
        // Called only when provider has physically returned. Never call on consumer timeout.
        // The returned boolean is observation admission, not permission to dispatch an action.
        internal bool Complete(Work work,long now,long maxAge,System.Threading.CancellationToken consumerCancel){
            lock(gate){
                if(!active.TryGetValue(work.Display,out var current) || !ReferenceEquals(current,work))return false;
                active.Remove(work.Display);
                try{
                    bool useful=!closed && scope.Allows(work.Display,work.Observation.Authorization) &&
                        work.Observation.AcceptResult(now,maxAge,consumerCancel);
                    if(useful)accepted++;else rejected++;
                    return useful;
                }finally{work.Observation.Dispose();}
            }
        }
        internal void ChangeScope(MonitorScope next){
            lock(gate){if(closed || next.Generation<=scope.Generation)throw new InvalidOperationException("Obsolete scope");Clear();scope=next;lastServed=null;}
        }
        void Clear(){foreach(var item in pending.Values){item.Dispose();dropped++;}pending.Clear();}
        public void Dispose(){lock(gate){if(!closed){closed=true;Clear();}}}
    }

    internal static void ObservationReaderReplay(Action<bool,string> check){
        var scope=new MonitorScope(1,MonitorMode.Single,["A"],["A"],"A");
        var authority=new CaptureAuthority(scope,1);var budget=new FrameBudget(1024,0);
        using(var source=new AuthorizedSource(authority,"A",1,1,budget,16,true,3)){
            using var original=source.Capture(1,1,(d,dst)=>{dst.Fill(42);return true;})??throw new InvalidOperationException("Reader fixture");
            using var one=original.RetainUseful(1,10)??throw new InvalidOperationException("First reader");
            using var two=original.RetainUseful(1,10)??throw new InvalidOperationException("Second reader");
            check(one.Identity==two.Identity && original.Identity==one.Identity,"Retained readers preserve immutable observation identity");
            using var newer=source.Capture(2,2,(d,dst)=>{dst.Fill(42);return true;})??throw new InvalidOperationException("New observation fixture");
            check(newer.Identity.Semantic==one.Identity.Semantic && newer.Identity.Frame!=one.Identity.Frame &&
                one.AcceptSemanticResult(2,10,default) && !one.AcceptResult(2,10,default) &&
                !two.AcceptResult(2,10,default),"Identical pixels preserve recognition only, not strict publication");
            byte[] denied=new byte[8];Array.Fill(denied,(byte)255);
            check(!two.CopyUseful(0,denied,2,10,default) && Array.TrueForAll(denied,x=>x==0),"Stale reader region rejected and zeroed");
            var replacementScope=new MonitorScope(2,MonitorMode.Single,["A"],["A"],"A");
            authority.Replace(replacementScope,2);
            using var replacement=new AuthorizedSource(authority,"A",2,2,budget,16,true,3);
            using var fresh=replacement.Capture(1,3,(d,dst)=>{dst.Fill(42);return true;})??throw new InvalidOperationException("Replacement fixture");
            check(fresh.Identity.Session!=one.Identity.Session && fresh.Identity.Topology!=one.Identity.Topology &&
                !one.Authorized && !two.AcceptSemanticResult(3,10,default) && fresh.AcceptResult(3,10,default),"Topology replacement cannot reuse old identical observation");
            long held=budget.Used.Cpu;source.Dispose();
            check(budget.Used.Cpu<held && budget.Used.Cpu>0,"Retired source snapshot released while referenced frame storage remains charged");
            original.Dispose();one.Dispose();two.Dispose();newer.Dispose();
            check(budget.Used.Cpu==192,"Old source frame storage retires only after final retained reader");
        }
        check(budget.Used==(0L,0L),"Concurrent observation fixture logical ownership retired");
    }
    internal static void FairRecognitionReplay(Action<bool,string> check,Action<string> log){
        var scope=new MonitorScope(1,MonitorMode.Multiple,["A","B"],["A","B","C"],"A");
        var authority=new CaptureAuthority(scope,1);var budget=new FrameBudget(2048,0);
        using(var a=new AuthorizedSource(authority,"A",1,1,budget,16,true,3))
        using(var b=new AuthorizedSource(authority,"B",1,1,budget,16,true,3))
        using(var scheduler=new FairRecognitionScheduler(scope,2,2)){
            using var cancel=new System.Threading.CancellationTokenSource();
            void Offer(AuthorizedSource source,long sequence,long tick,byte value){
                using var obs=source.Capture(sequence,tick,(d,dst)=>{dst.Fill(value);return true;});
                if(obs==null || !scheduler.Offer(obs,tick,20))throw new InvalidOperationException("Replay scheduler offer");
            }
            Offer(a,1,1,1);var slow=scheduler.TryStart(1,20)??throw new InvalidOperationException("Missing slow lane");
            int bServices=0;long maxBQueueAge=0;
            for(int i=2;i<=101;i++){
                Offer(a,i,i,(byte)i);Offer(b,i,i,(byte)i);
                var work=scheduler.TryStart(i,20)??throw new InvalidOperationException("Hung lane starved B");
                if(work.Display!="B")throw new InvalidOperationException("Per-display lane limit");
                maxBQueueAge=Math.Max(maxBQueueAge,work.QueueAge);
                if(!scheduler.Complete(work,i,20,default))throw new InvalidOperationException("B result rejected");
                bServices++;
            }
            var before=scheduler.Stats;
            check(before.Active==1 && before.Pending==1 && before.Dropped==99 && bServices==100,"Slow display retains one lane while other display progresses");
            // Consumer cancels; physical producer remains active until Complete.
            cancel.Cancel();check(scheduler.Stats.Active==1,"Cancellation does not free active recognition");
            check(!scheduler.Complete(slow,102,20,cancel.Token),"Late canceled recognition rejected");
            var latest=scheduler.TryStart(102,20)??throw new InvalidOperationException("Latest pending missing");
            check(latest.Display=="A" && latest.Sequence==101 && latest.QueueAge==1,"Latest pending coalesced and service age bounded");
            a.AdvanceRecognitionConfiguration(2);
            check(!scheduler.Complete(latest,102,20,default),"Recognition configuration change rejects in-flight result");
            Offer(a,102,103,1);var old=scheduler.TryStart(103,20)??throw new InvalidOperationException("Missing replacement work");
            var nextScope=new MonitorScope(2,MonitorMode.Single,["B"],["A","B"],"B");
            authority.Replace(nextScope,2);scheduler.ChangeScope(nextScope);a.Dispose();
            check(scheduler.Stats.Active==1 && budget.Used.Cpu>0,"Revocation retains active resource ownership");
            check(!scheduler.Complete(old,104,20,default),"Revoked active result rejected after provider returns");
            var stats=scheduler.Stats;
            log($"FAIR_RECOGNITION_REPLAY synthetic=true B_services={bServices} B_max_queue_age_ticks={maxBQueueAge} dropped={stats.Dropped} accepted={stats.Accepted} rejected={stats.Rejected} active={stats.Active} pending={stats.Pending}");
        }
        check(budget.Used==(0L,0L),"Fair recognition replay logical ownership retired");
    }
    // Synthetic transfer planner: no native capture, CUDA loading or driver changes.
    internal enum PerceptionTransfer { CpuRegion, D3DLocal, CudaLocal, CrossAdapter }
    internal static PerceptionTransfer PlanTransfer(bool authorized,long captureAdapter,long inferenceAdapter,
        bool gpuInference,bool cudaInterop,bool sharedAdapterTransfer){
        if(!authorized || captureAdapter==0)throw new InvalidOperationException("Unauthorized or unknown capture source");
        if(!gpuInference || inferenceAdapter==0)return PerceptionTransfer.CpuRegion;
        if(captureAdapter==inferenceAdapter)return cudaInterop?PerceptionTransfer.CudaLocal:PerceptionTransfer.D3DLocal;
        return sharedAdapterTransfer?PerceptionTransfer.CrossAdapter:PerceptionTransfer.CpuRegion;
    }
    internal sealed record TransferCapabilities(long Topology,long CaptureAdapter,long InferenceAdapter,
        bool Authorized,bool DeviceHealthy,bool GpuConsumer,bool FormatSupported,bool LocalDeviceCompatible,
        bool CudaRegistered,bool Shareable,bool SynchronizationVerified,bool CrossAdapterVerified,long BudgetBytes);
    internal static PerceptionTransfer? ChooseTransfer(TransferCapabilities c,long currentTopology,long bytes){
        if(!c.Authorized || !c.DeviceHealthy || c.Topology<=0 || c.Topology!=currentTopology ||
            c.CaptureAdapter==0 || bytes<=0 || bytes>c.BudgetBytes || !c.FormatSupported)return null;
        if(!c.GpuConsumer || c.InferenceAdapter==0)return PerceptionTransfer.CpuRegion;
        if(c.CaptureAdapter==c.InferenceAdapter && c.LocalDeviceCompatible && c.SynchronizationVerified)
            return c.CudaRegistered?PerceptionTransfer.CudaLocal:PerceptionTransfer.D3DLocal;
        if(c.CaptureAdapter!=c.InferenceAdapter && c.Shareable && c.SynchronizationVerified && c.CrossAdapterVerified)
            return PerceptionTransfer.CrossAdapter;
        return PerceptionTransfer.CpuRegion;
    }
    internal static long RegionBytes(int width,int height,int stride,Rectangle region){
        if(width<=0 || height<=0 || stride<=0 || stride>16 || region.X<0 || region.Y<0 ||
            region.Width<=0 || region.Height<=0 || (long)region.X+region.Width>width ||
            (long)region.Y+region.Height>height)throw new ArgumentException("Invalid region");
        return checked((long)region.Width*region.Height*stride);
    }
    // Read-only native DXGI adapter enumeration. No device creation or desktop acquisition.
    [System.Runtime.InteropServices.DllImport("dxgi.dll",ExactSpelling=true)]
    static extern int CreateDXGIFactory1(in Guid iid,out IntPtr factory);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate int EnumAdapter(IntPtr self,uint index,out IntPtr adapter);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate int GetAdapterDesc(IntPtr self,out AdapterDesc desc);
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential,CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    struct AdapterDesc {
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr,SizeConst=128)]
        public string Description;
        public uint Vendor,Device,Subsystem,Revision;
        public UIntPtr DedicatedVideo,DedicatedSystem,SharedSystem;
        public uint LuidLow;
        public int LuidHigh;
        public uint Flags;
    }
    static T ComMethod<T>(IntPtr obj,int slot) where T:Delegate =>
        System.Runtime.InteropServices.Marshal.GetDelegateForFunctionPointer<T>(
            System.Runtime.InteropServices.Marshal.ReadIntPtr(System.Runtime.InteropServices.Marshal.ReadIntPtr(obj),slot*IntPtr.Size));
    internal static bool AdapterAbiValid(){
        int p=IntPtr.Size;
        return (p==4 || p==8) &&
            System.Runtime.InteropServices.Marshal.SizeOf<AdapterDesc>()==(p==8?312:296) &&
            System.Runtime.InteropServices.Marshal.OffsetOf<AdapterDesc>(nameof(AdapterDesc.Vendor)).ToInt32()==256 &&
            System.Runtime.InteropServices.Marshal.OffsetOf<AdapterDesc>(nameof(AdapterDesc.DedicatedVideo)).ToInt32()==272 &&
            System.Runtime.InteropServices.Marshal.OffsetOf<AdapterDesc>(nameof(AdapterDesc.LuidLow)).ToInt32()==272+3*p &&
            System.Runtime.InteropServices.Marshal.OffsetOf<AdapterDesc>(nameof(AdapterDesc.Flags)).ToInt32()==280+3*p;
    }
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate int FactoryIsCurrent(IntPtr self);
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential,CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    struct OutputDesc {
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr,SizeConst=32)]
        public string Name;
        public int Left,Top,Right,Bottom,Attached;
        public uint Rotation;
        public IntPtr Monitor;
    }
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate int GetOutputDesc(IntPtr self,out OutputDesc desc);
    internal sealed record OutputIdentity(long Topology,long Adapter,uint Index,string Name,IntPtr Monitor,int Width,int Height,uint Rotation,bool Attached);
    // Snapshot-scoped identity only; neither ordinal nor HMONITOR is persistent consent.
    internal static bool OutputMatches(OutputIdentity selected,OutputIdentity candidate,long topology,bool authorized)=>
        authorized && topology>0 && candidate.Topology==topology && selected.Topology==topology &&
        candidate.Attached && candidate.Adapter!=0 && candidate.Monitor!=IntPtr.Zero &&
        !string.IsNullOrWhiteSpace(candidate.Name) && candidate.Width>0 && candidate.Height>0 &&
        candidate.Rotation>=1 && candidate.Rotation<=4 && selected==candidate;
    internal static bool OutputAbiValid()=>System.Runtime.InteropServices.Marshal.SizeOf<OutputDesc>()==88+IntPtr.Size &&
        System.Runtime.InteropServices.Marshal.OffsetOf<OutputDesc>(nameof(OutputDesc.Attached)).ToInt32()==80 &&
        System.Runtime.InteropServices.Marshal.OffsetOf<OutputDesc>(nameof(OutputDesc.Monitor)).ToInt32()==88;
    internal static int DiscoverAdapters(Action<string> log){
        if(!AdapterAbiValid() || !OutputAbiValid())throw new InvalidOperationException("DXGI ABI mismatch");
        var iid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        int hr=CreateDXGIFactory1(in iid,out var factory);
        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
        int acquired=1,released=0,count=0,outputs=0;
        void Release(IntPtr pointer){System.Runtime.InteropServices.Marshal.Release(pointer);released++;}
        try{
            for(uint i=0;i<64;i++){
                hr=ComMethod<EnumAdapter>(factory,12)(factory,i,out var adapter);
                if(hr==unchecked((int)0x887A0002)){
                    if(ComMethod<FactoryIsCurrent>(factory,13)(factory)==0)
                        throw new InvalidOperationException("DXGI factory obsolete; retry with new factory");
                    log($"DXGI_FACTORY_CURRENT count={count} outputs={outputs} pointer_bits={IntPtr.Size*8}");
                    return count;
                }
                System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
                acquired++;
                try{
                    hr=ComMethod<GetAdapterDesc>(adapter,10)(adapter,out var desc);
                    System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
                    long luid=((long)desc.LuidHigh<<32)|desc.LuidLow;
                    if(luid==0)throw new InvalidOperationException("Zero adapter LUID");
                    string kind=(desc.Flags&2)!=0?"software":desc.Vendor==0x1414?"microsoft_nonsoftware_unverified":"nonsoftware_unverified";
                    log($"DXGI_ADAPTER index={i} luid={desc.LuidHigh:X8}:{desc.LuidLow:X8} vendor={desc.Vendor:X4} device={desc.Device:X4} flags={desc.Flags} class={kind} dedicated_bytes={desc.DedicatedVideo.ToUInt64()}");
                    bool exhausted=false;
                    for(uint j=0;j<64;j++){
                        hr=ComMethod<EnumAdapter>(adapter,7)(adapter,j,out var output);
                        if(hr==unchecked((int)0x887A0002)){exhausted=true;break;}
                        // Session 0/unsupported topology: never manufacture a mapping.
                        if(hr==unchecked((int)0x887A0022)){log("DXGI_OUTPUT_UNAVAILABLE");exhausted=true;break;}
                        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
                        acquired++;
                        try{
                            hr=ComMethod<GetOutputDesc>(output,7)(output,out var o);
                            System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
                            int width=checked(o.Right-o.Left),height=checked(o.Bottom-o.Top);
                            bool attached=o.Attached!=0;
                            bool usable=attached && o.Monitor!=IntPtr.Zero && !string.IsNullOrWhiteSpace(o.Name) &&
                                width>0 && height>0 && o.Rotation>=1 && o.Rotation<=4;
                            // Do not persist raw HMONITOR, monitor serials, device names, or desktop coordinates.
                            log($"DXGI_OUTPUT adapter={i} output={j} width={width} height={height} rotation={o.Rotation} attached={attached} snapshot_usable={usable} authorized=false");
                            outputs++;
                        }finally{Release(output);}
                    }
                    if(!exhausted)throw new InvalidOperationException("Output enumeration limit");
                    count++;
                }finally{Release(adapter);}
            }
            throw new InvalidOperationException("Adapter enumeration limit");
        }finally{
            Release(factory);
            log($"DXGI_COM_OWNERSHIP acquired={acquired} released={released}");
            if(acquired!=released)throw new InvalidOperationException("COM ownership imbalance");
        }
    }
    // Native synthetic texture experiment; never creates a capture item, duplicator or swap chain.
    [System.Runtime.InteropServices.DllImport("d3d11.dll",ExactSpelling=true)]
    static extern int D3D11CreateDevice(IntPtr adapter,uint driver,IntPtr software,uint flags,IntPtr levels,uint levelCount,
        uint sdk,out IntPtr device,out uint feature,out IntPtr context);
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct TextureDesc {
        public uint Width,Height,Mips,ArraySize,Format,SampleCount,SampleQuality,Usage,Bind,CpuAccess,Misc;
    }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct SubresourceData {public IntPtr Data;public uint RowPitch,SlicePitch;}
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct MappedData {public IntPtr Data;public uint RowPitch,DepthPitch;}
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct TextureBox {public uint Left,Top,Front,Right,Bottom,Back;}
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate int CreateTexture(IntPtr device,in TextureDesc desc,IntPtr initial,out IntPtr texture);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate void CopyTextureRegion(IntPtr context,IntPtr dst,uint dstSub,uint x,uint y,uint z,IntPtr src,uint srcSub,in TextureBox box);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate int MapTexture(IntPtr context,IntPtr resource,uint sub,uint mode,uint flags,out MappedData mapped);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate void UnmapTexture(IntPtr context,IntPtr resource,uint sub);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate int DeviceRemovedReason(IntPtr device);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate int CheckTextureFormat(IntPtr device,uint format,out uint support);
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct QueryDesc {public uint Query,Misc;}
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate int CreateQuery(IntPtr device,in QueryDesc desc,out IntPtr query);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate void EndQuery(IntPtr context,IntPtr query);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate int GetQueryData(IntPtr context,IntPtr query,out int data,uint size,uint flags);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate void UploadTexture(IntPtr context,IntPtr resource,uint sub,IntPtr box,IntPtr data,uint pitch,uint depth);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate void FlushContext(IntPtr context);
    internal enum NativePhase {Initializing,Ready,UploadInFlight,UploadPending,CopyInFlight,CopySubmitted,QueryInFlight,QueryPending,QueryComplete,MapInFlight,Mapped,Unmapped}
    // No application GPU command is submitted until all allocation succeeds.
    // Mark uncertain operations before entering native calls; successful return advances proof.
    internal sealed class NativeOwnership {
        internal IntPtr Factory,Adapter,Output,Device,Context,Source,Staging,Query;
        internal IntPtr ComputeOutput,InputView,OutputView,Shader,CompilerBlob,CompilerErrors,PreviousSource,PreviousView;
        internal NativePhase Phase {get;private set;}
        internal bool Pending=>Phase!=NativePhase.Initializing && Phase!=NativePhase.Ready && Phase!=NativePhase.QueryComplete && Phase!=NativePhase.Unmapped;
        internal bool ReleaseUncertain;
        internal System.Runtime.InteropServices.GCHandle UploadPin;
        internal void Advance(NativePhase expected,NativePhase next){if(Phase!=expected)throw new InvalidOperationException($"Unexpected native phase {Phase}");Phase=next;}
        internal void BeginCopy(){if(Phase!=NativePhase.UploadPending && Phase!=NativePhase.Unmapped)throw new InvalidOperationException("Previous work not retired");Phase=NativePhase.CopyInFlight;}
        internal void BeginMap(){if(Phase!=NativePhase.QueryComplete && Phase!=NativePhase.CopySubmitted)throw new InvalidOperationException("Copy has no completion path");Phase=NativePhase.MapInFlight;}
        internal void BeginQuery(IntPtr query){if(query==IntPtr.Zero || query!=Query)throw new InvalidOperationException("Wrong query identity");Advance(NativePhase.CopySubmitted,NativePhase.QueryInFlight);}
        internal void CompleteQuery(IntPtr query){if(query!=Query || query==IntPtr.Zero)throw new InvalidOperationException("Wrong completion query");Advance(NativePhase.QueryPending,NativePhase.QueryComplete);}
        internal int Released;
        internal void ReleaseOne(ref IntPtr pointer,Func<IntPtr,int> release){
            if(pointer==IntPtr.Zero)return;
            ReleaseUncertain=true;
            release(pointer);
            pointer=IntPtr.Zero;Released++;ReleaseUncertain=false;
        }
        internal bool TryRetire(Func<IntPtr,int> release,out Exception? failure){
            failure=null;
            if(Pending || ReleaseUncertain || UploadPin.IsAllocated)return false;
            try{
                ReleaseOne(ref Query,release);ReleaseOne(ref Shader,release);ReleaseOne(ref OutputView,release);ReleaseOne(ref InputView,release);
                ReleaseOne(ref PreviousView,release);ReleaseOne(ref PreviousSource,release);ReleaseOne(ref ComputeOutput,release);ReleaseOne(ref CompilerErrors,release);ReleaseOne(ref CompilerBlob,release);
                ReleaseOne(ref Staging,release);ReleaseOne(ref Source,release);
                ReleaseOne(ref Context,release);ReleaseOne(ref Device,release);
                ReleaseOne(ref Output,release);ReleaseOne(ref Adapter,release);ReleaseOne(ref Factory,release);
                return true;
            }catch(Exception e){failure=e;return false;}
        }
    }
    // Unresolved native references and their estimated admission survive until process exit.
    static readonly System.Collections.Generic.List<(IDisposable Lease,NativeOwnership Owner)> nativeQuarantine=new();
    // Poll only between native calls; a blocked driver call still needs process containment.
    internal static int AwaitEvent(Func<(int Hr,int Done)> poll,Func<bool> expired,Action delay,System.Threading.CancellationToken cancel){
        int attempts=0;
        while(true){
            cancel.ThrowIfCancellationRequested();
            if(expired())throw new TimeoutException("D3D11 event completion deadline");
            var result=poll();attempts++;
            // A returned completion proof remains true even if cancellation raced with the poll.
            if(result.Hr==0 && result.Done!=0)return attempts;
            cancel.ThrowIfCancellationRequested();
            if(expired())throw new TimeoutException("D3D11 event completion deadline");
            if(result.Hr!=1) {
                System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(result.Hr);
                throw new InvalidOperationException("Unexpected D3D11 event status");
            }
            delay();
        }
    }
    internal static bool TextureAbiValid()=>System.Runtime.InteropServices.Marshal.SizeOf<TextureDesc>()==44 &&
        System.Runtime.InteropServices.Marshal.SizeOf<TextureBox>()==24 &&
        System.Runtime.InteropServices.Marshal.SizeOf<QueryDesc>()==8 &&
        System.Runtime.InteropServices.Marshal.SizeOf<MappedData>()==IntPtr.Size+8 &&
        System.Runtime.InteropServices.Marshal.SizeOf<SubresourceData>()==IntPtr.Size+8;
    // Explicit adapter LUID is required for hardware trials; no automatic fallback or desktop access.
    static uint CreateSyntheticDevice(ulong? selected,uint outputIndex,Action<string> log,NativeOwnership owner){
        if(selected==null){
            System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(
                D3D11CreateDevice(IntPtr.Zero,5,IntPtr.Zero,0,IntPtr.Zero,0,7,out owner.Device,out uint feature,out owner.Context));
            if(owner.Device==IntPtr.Zero || owner.Context==IntPtr.Zero)throw new InvalidOperationException("Missing D3D11 outputs");
            return feature;
        }
        var iid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(CreateDXGIFactory1(in iid,out owner.Factory));
        if(owner.Factory==IntPtr.Zero)throw new InvalidOperationException("Missing DXGI factory");
        for(uint i=0;i<64;i++){
            int hr=ComMethod<EnumAdapter>(owner.Factory,12)(owner.Factory,i,out owner.Adapter);
            if(hr==unchecked((int)0x887A0002))break;
            System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
            if(owner.Adapter==IntPtr.Zero)throw new InvalidOperationException("Missing DXGI adapter");
            System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(ComMethod<GetAdapterDesc>(owner.Adapter,10)(owner.Adapter,out var desc));
            ulong luid=((ulong)(uint)desc.LuidHigh<<32)|desc.LuidLow;
            if(luid!=selected.Value){
                owner.ReleaseOne(ref owner.Adapter,System.Runtime.InteropServices.Marshal.Release);
                continue;
            }
            if((desc.Flags&2)!=0 || desc.Vendor==0x1414)throw new InvalidOperationException("Requested adapter is software or Microsoft basic/virtual");
            if(ComMethod<FactoryIsCurrent>(owner.Factory,13)(owner.Factory)==0)throw new InvalidOperationException("Requested adapter snapshot expired");
            System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(ComMethod<EnumAdapter>(owner.Adapter,7)(owner.Adapter,outputIndex,out owner.Output));
            if(owner.Output==IntPtr.Zero)throw new InvalidOperationException("Missing DXGI output");
            System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(ComMethod<GetOutputDesc>(owner.Output,7)(owner.Output,out var before));
            if(before.Attached==0 || before.Monitor==IntPtr.Zero || string.IsNullOrWhiteSpace(before.Name) ||
                before.Right<=before.Left || before.Bottom<=before.Top || before.Rotation<1 || before.Rotation>4)
                throw new InvalidOperationException("Requested output not attached or identity invalid");
            System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(
                D3D11CreateDevice(owner.Adapter,0,IntPtr.Zero,0,IntPtr.Zero,0,7,out owner.Device,out uint feature,out owner.Context));
            if(owner.Device==IntPtr.Zero || owner.Context==IntPtr.Zero)throw new InvalidOperationException("Missing D3D11 outputs");
            if(ComMethod<FactoryIsCurrent>(owner.Factory,13)(owner.Factory)==0)throw new InvalidOperationException("Adapter topology changed during device creation");
            System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(ComMethod<GetOutputDesc>(owner.Output,7)(owner.Output,out var after));
            if(before.Name!=after.Name || before.Monitor!=after.Monitor || before.Left!=after.Left || before.Top!=after.Top ||
                before.Right!=after.Right || before.Bottom!=after.Bottom || before.Attached!=after.Attached || before.Rotation!=after.Rotation)
                throw new InvalidOperationException("Requested output changed during device creation");
            log($"D3D11_OUTPUT_SNAPSHOT adapter_luid={luid:X16} output_index={outputIndex} width={after.Right-after.Left} height={after.Bottom-after.Top} rotation={after.Rotation} capture_authorized=false");
            log($"D3D11_DEVICE requested_luid={luid:X16} vendor={desc.Vendor:X4} device={desc.Device:X4} flags={desc.Flags} physical_execution_verified=false");
            return feature;
        }
        throw new InvalidOperationException("Requested adapter unavailable");
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll",ExactSpelling=true)]
    static extern IntPtr GetCurrentThread();
    [System.Runtime.InteropServices.DllImport("kernel32.dll",ExactSpelling=true)]
    [return:System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    static extern bool GetThreadTimes(IntPtr thread,out long creation,out long exit,out long kernel,out long user);
    [System.Runtime.InteropServices.DllImport("kernel32.dll",ExactSpelling=true)]
    [return:System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    static extern bool QueryThreadCycleTime(IntPtr thread,out ulong cycles);
    static (long Ticks,ulong? Cycles) CallerCpu(){
        IntPtr thread=GetCurrentThread(); // Pseudo-handle; not owned, do not close.
        long ticks=GetThreadTimes(thread,out _,out _,out long kernel,out long user)?checked(kernel+user):-1;
        return(ticks,QueryThreadCycleTime(thread,out ulong cycles)?cycles:(ulong?)null);
    }
    internal static void SyntheticTextureBenchmark(Action<string> log,System.Threading.CancellationToken cancel){
        if(!TextureAbiValid())throw new InvalidOperationException("D3D11 texture ABI mismatch");
        // WARP exercises real D3D11 API semantics but is software execution, not a physical GPU measurement.
        const int cw=320,ch=180,bpp=4,regionBytes=cw*ch*bpp;
        var configured=Environment.GetEnvironmentVariable("GODVIEW_P007_D3D11_ADAPTER_LUID");
        ulong? selected=null;uint outputIndex=0;
        if(!string.IsNullOrWhiteSpace(configured)){
            if(Environment.GetEnvironmentVariable("GODVIEW_P007_D3D11_HARDWARE_ISOLATED")!="1" ||
                !uint.TryParse(Environment.GetEnvironmentVariable("GODVIEW_P007_D3D11_OUTPUT_INDEX"),out outputIndex) || outputIndex>=64)
                throw new InvalidOperationException("Hardware trial requires isolated-session opt-in and explicit output index");
            if(configured.Length!=16 || !ulong.TryParse(configured,System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture,out ulong parsed) || parsed==0)
                throw new InvalidOperationException("D3D11 adapter LUID must be 16 hexadecimal digits");
            selected=parsed;
        }
        string backend=selected.HasValue?"EXPLICIT_ADAPTER":"WARP";
        var budget=new FrameBudget(192L*1024*1024,192L*1024*1024);
        // Keep estimates charged across all three device/texture replacements: release of COM ownership
        // does not prove that GC or the driver reclaimed memory before the next allocation.
        var retired=new System.Collections.Generic.List<IDisposable>();
        Exception? benchmarkFailure=null;
        try{
        foreach(var dimensions in new[]{(1920,1080),(2560,1440),(3840,2160)}){
            cancel.ThrowIfCancellationRequested();
            int width=dimensions.Item1,height=dimensions.Item2,sourceBytes=checked(width*height*bpp);
            // Conservative admission estimate, not driver allocation telemetry. WARP uses system memory.
            long estimate=checked(3L*sourceBytes+4L*regionBytes+8L*1024*1024);
            long gpuEstimate=selected.HasValue?checked(2L*sourceBytes+2L*regionBytes+8L*1024*1024):0;
            var lease=budget.Reserve(estimate,gpuEstimate)??throw new InvalidOperationException("Synthetic texture budget denied");
            var owner=new NativeOwnership();
            Exception? primary=null;
            try{
                uint feature=CreateSyntheticDevice(selected,outputIndex,log,owner);
                IntPtr device=owner.Device,context=owner.Context;
                System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(ComMethod<CheckTextureFormat>(device,29)(device,28,out uint support));
                if((support&0x20)==0)throw new InvalidOperationException("RGBA8 texture format unsupported");
                int hr;
                var input=new byte[sourceBytes];var expected=new byte[regionBytes];var actual=new byte[regionBytes];
                var random=new Random(707);random.NextBytes(input);
                var td=new TextureDesc{Width=(uint)width,Height=(uint)height,Mips=1,ArraySize=1,Format=28,SampleCount=1};
                var create=ComMethod<CreateTexture>(device,5);
                var watch=System.Diagnostics.Stopwatch.StartNew();
                // Allocate without initial data: failure during pure allocation has no application-submitted GPU work.
                hr=create(device,in td,IntPtr.Zero,out owner.Source);
                System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
                if(owner.Source==IntPtr.Zero)throw new InvalidOperationException("Missing source allocation");
                var stagingDesc=td;stagingDesc.Width=cw;stagingDesc.Height=ch;stagingDesc.Usage=3;stagingDesc.CpuAccess=0x20000;
                hr=create(device,in stagingDesc,IntPtr.Zero,out owner.Staging);
                System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
                if(owner.Source==IntPtr.Zero || owner.Staging==IntPtr.Zero)throw new InvalidOperationException("Missing D3D11 texture");
                var queryDesc=new QueryDesc();
                System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(ComMethod<CreateQuery>(device,24)(device,in queryDesc,out owner.Query));
                if(owner.Query==IntPtr.Zero)throw new InvalidOperationException("Missing D3D11 event query");
                var endQuery=ComMethod<EndQuery>(context,28);
                var getData=ComMethod<GetQueryData>(context,29);
                log($"D3D11_SYNTHETIC_INIT backend={backend} feature=0x{feature:X} width={width} height={height} format=RGBA8 cpu_bytes_estimated={estimate} gpu_bytes_estimated={gpuEstimate} init_ms={watch.Elapsed.TotalMilliseconds:F3}");
                var copy=ComMethod<CopyTextureRegion>(context,46);
                var map=ComMethod<MapTexture>(context,14);
                var unmap=ComMethod<UnmapTexture>(context,15);
                var removed=ComMethod<DeviceRemovedReason>(device,39);
                var upload=ComMethod<UploadTexture>(context,48);
                owner.Advance(NativePhase.Initializing,NativePhase.Ready);
                cancel.ThrowIfCancellationRequested();
                owner.UploadPin=System.Runtime.InteropServices.GCHandle.Alloc(input,System.Runtime.InteropServices.GCHandleType.Pinned);
                var uploadData=owner.UploadPin.AddrOfPinnedObject();
                var uploadClock=System.Diagnostics.Stopwatch.StartNew();
                owner.Advance(NativePhase.Ready,NativePhase.UploadInFlight);
                upload(context,owner.Source,0,IntPtr.Zero,uploadData,(uint)(width*bpp),0);
                owner.Advance(NativePhase.UploadInFlight,NativePhase.UploadPending);
                // UpdateSubresource has snapped CPU source on successful return, not necessarily GPU completion.
                owner.UploadPin.Free();
                log($"D3D11_EXPLICIT_UPLOAD width={width} height={height} submit_ms={uploadClock.Elapsed.TotalMilliseconds:F4} phase={owner.Phase}");
                cancel.ThrowIfCancellationRequested();
                var cpu=new System.Collections.Generic.List<double>();
                var gpuApi=new System.Collections.Generic.List<double>();
                var submit=new System.Collections.Generic.List<double>();
                var wait=new System.Collections.Generic.List<double>();
                var read=new System.Collections.Generic.List<double>();
                var eventTotal=new System.Collections.Generic.List<double>();
                var eventWait=new System.Collections.Generic.List<double>();
                var eventMap=new System.Collections.Generic.List<double>();
                var flushTotal=new System.Collections.Generic.List<double>();
                var flushWait=new System.Collections.Generic.List<double>();
                var flushMap=new System.Collections.Generic.List<double>();
                var flushSubmit=new System.Collections.Generic.List<double>();
                var flush=ComMethod<FlushContext>(context,111);
                var modeCpu=new double[3];var delayMs=new double[3];var pollCounts=new int[3];
                var waitPolicy=new[]{new System.Collections.Generic.List<double>(),new System.Collections.Generic.List<double>(),new System.Collections.Generic.List<double>()};
                using var perfProcess=System.Diagnostics.Process.GetCurrentProcess();
                uint pitch=0;
                void Cpu(int x,int y){
                    for(int row=0;row<ch;row++)
                        Buffer.BlockCopy(input,((y+row)*width+x)*bpp,expected,row*cw*bpp,cw*bpp);
                }
                void Native(int x,int y,bool measured,int mode=0){
                    bool eventMode=mode!=0;
                    var cpuBefore=measured?perfProcess.TotalProcessorTime:TimeSpan.Zero;
                    var box=new TextureBox{Left=(uint)x,Top=(uint)y,Right=(uint)(x+cw),Bottom=(uint)(y+ch),Back=1};
                    var timer=System.Diagnostics.Stopwatch.StartNew();
                    owner.BeginCopy();
                    copy(context,owner.Staging,0,0,0,0,owner.Source,0,in box);
                    owner.Advance(NativePhase.CopyInFlight,NativePhase.CopySubmitted);
                    double submitted=timer.Elapsed.TotalMilliseconds;
                    // Blocking Map on immediate context establishes completion for this staging copy.
                    // It is NOT interruptible; process-level CI timeout is the outer bound.
                    double completedAt=submitted;
                    if(eventMode){
                        owner.BeginQuery(owner.Query);
                        endQuery(context,owner.Query);
                        owner.Advance(NativePhase.QueryInFlight,NativePhase.QueryPending);
                        if(mode==2){
                            var flushClock=System.Diagnostics.Stopwatch.StartNew();flush(context);
                            if(measured)flushSubmit.Add(flushClock.Elapsed.TotalMilliseconds);
                        }
                        var eventTimer=System.Diagnostics.Stopwatch.StartNew();
                        int pollCount=AwaitEvent(()=>{
                            int hr=getData(context,owner.Query,out int done,4,mode==2?1u:0u);
                            return(hr,done);
                        },()=>eventTimer.ElapsedMilliseconds>=2000,()=>{
                            long start=System.Diagnostics.Stopwatch.GetTimestamp();
                            cancel.WaitHandle.WaitOne(1);
                            if(measured){double elapsed=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;delayMs[mode]+=elapsed;waitPolicy[mode].Add(elapsed);}
                        },cancel);
                        if(measured)pollCounts[mode]+=pollCount;
                        owner.CompleteQuery(owner.Query);
                        cancel.ThrowIfCancellationRequested();
                        if(eventTimer.ElapsedMilliseconds>=2000)throw new TimeoutException("D3D11 event completed after deadline");
                        completedAt=timer.Elapsed.TotalMilliseconds;
                    }
                    owner.BeginMap();
                    var callerBefore=measured?CallerCpu():default;
                    long mapStart=System.Diagnostics.Stopwatch.GetTimestamp();
                    int result=map(context,owner.Staging,0,1,eventMode?0x100000u:0u,out var mapped);
                    System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(result);
                    if(result!=0)throw new InvalidOperationException("Unexpected Map status");
                    owner.Advance(NativePhase.MapInFlight,NativePhase.Mapped);
                    long mapEnd=System.Diagnostics.Stopwatch.GetTimestamp();
                    double mappedAt=timer.Elapsed.TotalMilliseconds;
                    Exception? readFailure=null;
                    try{
                        pitch=mapped.RowPitch;
                        if(mapped.Data==IntPtr.Zero || pitch<cw*bpp || pitch>1024*1024)
                            throw new InvalidOperationException("Invalid staging mapping");
                        for(int row=0;row<ch;row++)
                            System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(mapped.Data,checked(row*(int)pitch)),actual,row*cw*bpp,cw*bpp);
                    }catch(Exception e){readFailure=e;throw;}
                    finally{
                        try{unmap(context,owner.Staging,0);owner.Advance(NativePhase.Mapped,NativePhase.Unmapped);}
                        catch(Exception e){if(readFailure==null)throw;readFailure.Data["D3D11_UNMAP_SECONDARY"]=e;}
                    }
                    System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(removed(device));
                    double end=timer.Elapsed.TotalMilliseconds;
                    if(measured){
                        var callerAfter=CallerCpu();
                        modeCpu[mode]+=(perfProcess.TotalProcessorTime-cpuBefore).TotalMilliseconds;
                        double mapWall=(mapEnd-mapStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;
                        // Caller CPU sampled through unmap, so this is an upper interval bound, not Map-only CPU.
                        double callerMs=callerBefore.Ticks>=0 && callerAfter.Ticks>=callerBefore.Ticks?(callerAfter.Ticks-callerBefore.Ticks)/10000.0:-1;
                        ulong? cycles=callerBefore.Cycles.HasValue && callerAfter.Cycles.HasValue && callerAfter.Cycles.Value>=callerBefore.Cycles.Value
                            ?callerAfter.Cycles.Value-callerBefore.Cycles.Value:null;
                        if(mapWall>=2)log($"D3D11_MAP_OUTLIER width={width} height={height} mode={mode} map_wall_ms={mapWall:F4} caller_interval_cpu_ms={callerMs:F4} caller_interval_cycles={cycles} submit_ms={submitted:F4} end_ms={end:F4} cause_unresolved=true");
                        if(mode==2){flushTotal.Add(end);flushWait.Add(completedAt-submitted);flushMap.Add(mappedAt-completedAt);}
                        else if(eventMode){eventTotal.Add(end);eventWait.Add(completedAt-submitted);eventMap.Add(mappedAt-completedAt);}
                        else{gpuApi.Add(end);submit.Add(submitted);wait.Add(mappedAt-submitted);read.Add(end-mappedAt);}
                    }
                }
                Cpu(0,0);Native(0,0,false);
                if(!expected.AsSpan().SequenceEqual(actual))throw new InvalidOperationException("D3D11 initial pixel mismatch");
                // Warm each completion mode separately, then rotate the order across matched regions.
                Native(0,0,false,1);if(!expected.AsSpan().SequenceEqual(actual))throw new InvalidOperationException("Event warmup mismatch");
                Native(0,0,false,2);if(!expected.AsSpan().SequenceEqual(actual))throw new InvalidOperationException("Flush warmup mismatch");
                int[][] orderings=[[0,1,2],[0,2,1],[1,0,2],[1,2,0],[2,0,1],[2,1,0]];
                for(int i=0;i<42;i++){
                    cancel.ThrowIfCancellationRequested();
                    int x=random.Next(width-cw+1),y=random.Next(height-ch+1);
                    var t=System.Diagnostics.Stopwatch.StartNew();Cpu(x,y);cpu.Add(t.Elapsed.TotalMilliseconds);
                    // All six orders occur equally often; same source pixel region for each strategy.
                    foreach(int mode in orderings[i%6]){
                        Native(x,y,true,mode);
                        if(!expected.AsSpan().SequenceEqual(actual))throw new InvalidOperationException($"D3D11 crop mismatch mode={mode}");
                    }
                }
                void Report(string stage,System.Collections.Generic.List<double> list){
                    list.Sort();double Q(double p)=>list[(int)Math.Ceiling(p*list.Count)-1];
                    log($"D3D11_SYNTHETIC backend={backend} width={width} height={height} stage={stage} n={list.Count} p50_ms={Q(.5):F4} p95_ms={Q(.95):F4} p99_ms={Q(.99):F4} region_bytes={regionBytes} row_pitch={pitch}");
                }
                Report("cpu_crop",cpu);Report("native_crop_readback",gpuApi);Report("submit",submit);Report("map_wait",wait);Report("row_read_unmap",read);
                Report("event_crop_readback",eventTotal);Report("event_completion",eventWait);Report("event_map",eventMap);
                Report("flush_event_crop_readback",flushTotal);Report("flush_event_completion",flushWait);Report("flush_event_map",flushMap);Report("flush_submit",flushSubmit);
                if(waitPolicy[1].Count>0)Report("default_wait_policy_actual",waitPolicy[1]);
                if(waitPolicy[2].Count>0)Report("flush_wait_policy_actual",waitPolicy[2]);
                for(int mode=0;mode<3;mode++)log($"D3D11_COMPLETION_RESOURCE width={width} height={height} mode={mode} samples=42 polls={pollCounts[mode]} poll_wait_wall_ms={delayMs[mode]:F4} process_cpu_ms={modeCpu[mode]:F4} process_wide=true");
            }catch(Exception e){primary=e;throw;}
            finally{
                if(owner.TryRetire(System.Runtime.InteropServices.Marshal.Release,out var cleanup)){
                    retired.Add(lease);
                    try{log($"D3D11_SYNTHETIC_RETIRE phase={owner.Phase} released_refs={owner.Released} held_cpu_estimate={budget.Used.Cpu} held_gpu_estimate={budget.Used.Gpu} physical_reclamation_verified=false");}
                    catch(Exception e) when(primary!=null){primary.Data["D3D11_RETIRE_LOG"]=e;}
                }else{
                    nativeQuarantine.Add((lease,owner));
                    try{log($"D3D11_SYNTHETIC_QUARANTINE phase={owner.Phase} pending={owner.Pending} release_uncertain={owner.ReleaseUncertain} released_refs={owner.Released} reserved_cpu={budget.Used.Cpu} reserved_gpu={budget.Used.Gpu} cleanup_error={cleanup?.GetType().Name}");}
                    catch(Exception e) when(primary!=null){primary.Data["D3D11_CLEANUP_LOG"]=e;}
                    if(primary!=null && cleanup!=null)primary.Data["D3D11_CLEANUP"]=cleanup;
                    if(primary==null)throw new InvalidOperationException("COM retirement unresolved",cleanup);
                }
            }
        }
        }catch(Exception e){benchmarkFailure=e;throw;}
        finally{
            foreach(var reservation in retired)reservation.Dispose();
            try{log($"D3D11_SYNTHETIC_END logical_reserved_cpu={budget.Used.Cpu} logical_reserved_gpu={budget.Used.Gpu} physical_reclamation_verified=false");}
            catch(Exception e) when(benchmarkFailure!=null){benchmarkFailure.Data["D3D11_END_LOG"]=e;}
        }
    }

    // Synthetic textures only. No capture, no runtime interoperability claim.
    [System.Runtime.InteropServices.DllImport("d3dcompiler_47.dll",CallingConvention=System.Runtime.InteropServices.CallingConvention.StdCall,ExactSpelling=true)]
    static extern int D3DCompile(byte[] source,UIntPtr size,IntPtr sourceName,IntPtr defines,IntPtr include,
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStr)] string entry,
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStr)] string target,
        uint flags1,uint flags2,out IntPtr code,out IntPtr errors);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate IntPtr BlobPointer(IntPtr blob);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate UIntPtr BlobSize(IntPtr blob);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate int CreateComputeShader(IntPtr device,IntPtr code,UIntPtr length,IntPtr linkage,out IntPtr shader);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate int CreateTextureView(IntPtr device,IntPtr resource,IntPtr desc,out IntPtr view);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate void SetComputeInput(IntPtr context,uint start,uint count,in IntPtr view);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate void SetComputeOutput(IntPtr context,uint start,uint count,in IntPtr view,IntPtr initialCounts);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate void SetComputeShader(IntPtr context,IntPtr shader,IntPtr instances,uint count);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
    delegate void DispatchCompute(IntPtr context,uint x,uint y,uint z);
    static void RequireNative(int hr,IntPtr pointer,string operation){
        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
        if(pointer==IntPtr.Zero)throw new InvalidOperationException(operation+" returned no interface");
    }
    internal static void SyntheticComputeBenchmark(Action<string> log,System.Threading.CancellationToken cancel){
        // WARP validates the shader and ownership on an isolated CI runner. Physical tests use a
        // separate explicit adapter fixture; do not report this as a physical accelerator.
        const string shaderTemplate=@"
Texture2D<uint4> src : register(t0);
RWTexture2D<uint> dst : register(u0);
uint4 readPixel(uint2 q) {
    uint4 c=src.Load(int3(q,0));
    return SWIZZLE;
}
[numthreads(8,8,1)]
void main(uint3 tid : SV_DispatchThreadID) {
    uint2 p=tid.xy;
    if(p.x>=OW || p.y>=OH) return;
    uint2 origin=uint2(CX,CY);
    uint4 rgba;
    FILTER
    dst[p]=PACK;
}";
        // Three comparable central-crop cases plus two edge/odd-pitch correctness cases.
        var cases=new[]{
            (W:1920,H:1080,OW:320,OH:180,X:480,Y:270,CW:960,CH:540,Pad:0,Bgra:false,Bilinear:false,Color:false),
            (W:2560,H:1440,OW:320,OH:180,X:640,Y:360,CW:1280,CH:720,Pad:0,Bgra:false,Bilinear:false,Color:false),
            (W:3840,H:2160,OW:320,OH:180,X:960,Y:540,CW:1920,CH:1080,Pad:0,Bgra:false,Bilinear:false,Color:false),
            (W:321,H:197,OW:37,OH:19,X:283,Y:171,CW:38,CH:26,Pad:12,Bgra:true,Bilinear:false,Color:true),
            (W:121,H:333,OW:43,OH:27,X:1,Y:2,CW:120,CH:331,Pad:20,Bgra:false,Bilinear:true,Color:true)
        };
        var budget=new FrameBudget(320L*1024*1024,0);
        var retired=new System.Collections.Generic.List<IDisposable>();
        Exception? outer=null;
        try{
            foreach(var c in cases){
                cancel.ThrowIfCancellationRequested();
                int width=c.W,height=c.H,ow=c.OW,oh=c.OH;
                if(width<=0 || height<=0 || width>4096 || height>4096 || ow<2 || oh<2 || ow>1024 || oh>1024 ||
                    c.CW<=0 || c.CH<=0 || c.X<0 || c.Y<0 || (long)c.X+c.CW>width || (long)c.Y+c.CH>height ||
                    c.Pad<0 || c.Pad>64)throw new InvalidOperationException("Invalid compute geometry");
                int inputPitch=checked(width*4+c.Pad),bytes=checked(inputPitch*height),outputBytes=checked(ow*oh*4);
                // All substituted constants are bounded numeric values, not external shader input.
                string N(int v)=>v.ToString(System.Globalization.CultureInfo.InvariantCulture);
                string filter=c.Bilinear?@"
                    uint2 f=uint2(p.x*(CW-1)*256/(OW-1),p.y*(CH-1)*256/(OH-1));
                    uint2 lo=f/256,hi=min(lo+1,uint2(CW-1,CH-1)),a=f%256;
                    uint4 top=(readPixel(origin+lo)*(256-a.x)+readPixel(origin+uint2(hi.x,lo.y))*a.x+128)>>8;
                    uint4 bottom=(readPixel(origin+uint2(lo.x,hi.y))*(256-a.x)+readPixel(origin+hi)*a.x+128)>>8;
                    rgba=(top*(256-a.y)+bottom*a.y+128)>>8;"
                    :"rgba=readPixel(origin+uint2(p.x*CW/OW,p.y*CH/OH));";
                string shaderSource=shaderTemplate.Replace("SWIZZLE",c.Bgra?"c.bgra":"c")
                    .Replace("FILTER",filter).Replace("PACK",c.Color?"rgba.r|(rgba.g<<8)|(rgba.b<<16)|(rgba.a<<24)":"(77*rgba.r+150*rgba.g+29*rgba.b+128)>>8")
                    .Replace("OW",N(ow)).Replace("OH",N(oh)).Replace("CX",N(c.X)).Replace("CY",N(c.Y)).Replace("CW",N(c.CW)).Replace("CH",N(c.CH));
                // Admit managed input, texture/upload estimates, output, staging, compiler and driver overhead.
                // Retain charges across device replacements; not actual RAM/VRAM telemetry.
                var lease=budget.Reserve(checked(3L*bytes+6L*outputBytes+16L*1024*1024),0)
                    ??throw new InvalidOperationException("Compute admission denied");
                var owner=new NativeOwnership();Exception? primary=null;
                try{
                    var init=System.Diagnostics.Stopwatch.StartNew();
                    uint feature=CreateSyntheticDevice(null,0,log,owner);
                    if(feature<0xb000)throw new InvalidOperationException("Compute requires D3D11 feature level 11");
                    IntPtr device=owner.Device,ctx=owner.Context;
                    var source=System.Text.Encoding.ASCII.GetBytes(shaderSource);
                    RequireNative(D3DCompile(source,(UIntPtr)(uint)source.Length,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,
                        "main","cs_5_0",0,0,out owner.CompilerBlob,out owner.CompilerErrors),owner.CompilerBlob,"D3DCompile");
                    var blob=ComMethod<BlobPointer>(owner.CompilerBlob,3)(owner.CompilerBlob);
                    var size=ComMethod<BlobSize>(owner.CompilerBlob,4)(owner.CompilerBlob);
                    if(blob==IntPtr.Zero || size.ToUInt64()==0)throw new InvalidOperationException("Empty shader bytecode");
                    RequireNative(ComMethod<CreateComputeShader>(device,18)(device,blob,size,IntPtr.Zero,out owner.Shader),owner.Shader,"CreateComputeShader");
                    var create=ComMethod<CreateTexture>(device,5);
                    var td=new TextureDesc{Width=(uint)width,Height=(uint)height,Mips=1,ArraySize=1,Format=30,SampleCount=1,Bind=8};
                    RequireNative(create(device,in td,IntPtr.Zero,out owner.Source),owner.Source,"Input RGBA8_UINT");
                    var od=new TextureDesc{Width=(uint)ow,Height=(uint)oh,Mips=1,ArraySize=1,Format=42,SampleCount=1,Bind=0x80};
                    RequireNative(create(device,in od,IntPtr.Zero,out owner.ComputeOutput),owner.ComputeOutput,"Output R32_UINT");
                    od.Bind=0;od.Usage=3;od.CpuAccess=0x20000;
                    RequireNative(create(device,in od,IntPtr.Zero,out owner.Staging),owner.Staging,"Staging R32_UINT");
                    RequireNative(ComMethod<CreateTextureView>(device,7)(device,owner.Source,IntPtr.Zero,out owner.InputView),owner.InputView,"SRV");
                    RequireNative(ComMethod<CreateTextureView>(device,8)(device,owner.ComputeOutput,IntPtr.Zero,out owner.OutputView),owner.OutputView,"UAV");
                    var input=new byte[bytes];new Random(707).NextBytes(input);
                    for(int y=0;y<height;y++)if(c.Pad>0)Array.Fill(input,(byte)0xCD,y*inputPitch+width*4,c.Pad);
                    var expected=new int[ow*oh];var actual=new int[ow*oh];
                    var setInput=ComMethod<SetComputeInput>(ctx,67);var setOutput=ComMethod<SetComputeOutput>(ctx,68);
                    var setShader=ComMethod<SetComputeShader>(ctx,69);var dispatch=ComMethod<DispatchCompute>(ctx,41);
                    var copy=ComMethod<CopyTextureRegion>(ctx,46);var map=ComMethod<MapTexture>(ctx,14);var unmap=ComMethod<UnmapTexture>(ctx,15);
                    var upload=ComMethod<UploadTexture>(ctx,48);
                    var removed=ComMethod<DeviceRemovedReason>(device,39);
                    owner.Advance(NativePhase.Initializing,NativePhase.Ready);
                    log($"D3D11_COMPUTE_INIT backend=WARP width={width} height={height} init_ms={init.Elapsed.TotalMilliseconds:F4} estimated_cpu_bytes={budget.Used.Cpu}");
                    cancel.ThrowIfCancellationRequested();
                    owner.UploadPin=System.Runtime.InteropServices.GCHandle.Alloc(input,System.Runtime.InteropServices.GCHandleType.Pinned);
                    owner.Advance(NativePhase.Ready,NativePhase.UploadInFlight);
                    var uploadTimer=System.Diagnostics.Stopwatch.StartNew();
                    upload(ctx,owner.Source,0,IntPtr.Zero,owner.UploadPin.AddrOfPinnedObject(),(uint)inputPitch,0);
                    owner.Advance(NativePhase.UploadInFlight,NativePhase.UploadPending);owner.UploadPin.Free();
                    log($"D3D11_COMPUTE_UPLOAD width={width} height={height} bytes={bytes} submit_ms={uploadTimer.Elapsed.TotalMilliseconds:F4}");
                    // Independent CPU reference uses floor of double coordinates and scalar channel arithmetic.
                    int Channel(int x,int y,int channel){
                        int mapped=c.Bgra && (channel==0 || channel==2)?2-channel:channel;
                        return input[checked((c.Y+y)*inputPitch+(c.X+x)*4+mapped)];
                    }
                    int Interpolated(int x,int y,int channel){
                        if(!c.Bilinear)return Channel((int)Math.Floor((double)x*c.CW/ow),(int)Math.Floor((double)y*c.CH/oh),channel);
                        int fx=(int)Math.Floor((double)x*(c.CW-1)*256/(ow-1)),fy=(int)Math.Floor((double)y*(c.CH-1)*256/(oh-1));
                        int left=fx/256,top=fy/256,right=Math.Min(left+1,c.CW-1),bottom=Math.Min(top+1,c.CH-1);
                        double ax=(fx%256)/256.0,ay=(fy%256)/256.0;
                        int t=(int)Math.Floor(Channel(left,top,channel)*(1-ax)+Channel(right,top,channel)*ax+0.5);
                        int b=(int)Math.Floor(Channel(left,bottom,channel)*(1-ax)+Channel(right,bottom,channel)*ax+0.5);
                        return (int)Math.Floor(t*(1-ay)+b*ay+0.5);
                    }
                    void CpuReference(){
                        for(int y=0;y<oh;y++)for(int x=0;x<ow;x++){
                            int r=Interpolated(x,y,0),g=Interpolated(x,y,1),b=Interpolated(x,y,2);
                            expected[y*ow+x]=c.Color?unchecked(r|(g<<8)|(b<<16)|(Interpolated(x,y,3)<<24)):(77*r+150*g+29*b+128)>>8;
                        }
                    }
                    void Cpu(){
                        if(c.Color || c.Bilinear){CpuReference();return;}
                        for(int y=0;y<oh;y++)for(int x=0;x<ow;x++){
                            int offset=checked((c.Y+y*c.CH/oh)*inputPitch+(c.X+x*c.CW/ow)*4);
                            expected[y*ow+x]=(77*input[offset]+150*input[offset+1]+29*input[offset+2]+128)>>8;
                        }
                    }
                    var cpu=new System.Collections.Generic.List<double>();var native=new System.Collections.Generic.List<double>();
                    var submits=new System.Collections.Generic.List<double>();var waits=new System.Collections.Generic.List<double>();
                    var rows=new System.Collections.Generic.List<double>();uint pitch=0;
                    void Native(bool measured){
                        cancel.ThrowIfCancellationRequested();
                        var t=System.Diagnostics.Stopwatch.StartNew();owner.BeginCopy();
                        setInput(ctx,0,1,in owner.InputView);setOutput(ctx,0,1,in owner.OutputView,IntPtr.Zero);
                        setShader(ctx,owner.Shader,IntPtr.Zero,0);dispatch(ctx,(uint)((ow+7)/8),(uint)((oh+7)/8),1);
                        // Context retains bound views. Unbind before copying and before retiring.
                        IntPtr none=IntPtr.Zero;
                        setOutput(ctx,0,1,in none,IntPtr.Zero);setInput(ctx,0,1,in none);setShader(ctx,none,none,0);
                        var box=new TextureBox{Right=(uint)ow,Bottom=(uint)oh,Back=1};
                        copy(ctx,owner.Staging,0,0,0,0,owner.ComputeOutput,0,in box);
                        owner.Advance(NativePhase.CopyInFlight,NativePhase.CopySubmitted);
                        double submitted=t.Elapsed.TotalMilliseconds;
                        owner.BeginMap();
                        int hr=map(ctx,owner.Staging,0,1,0,out var mapped);
                        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
                        owner.Advance(NativePhase.MapInFlight,NativePhase.Mapped);
                        double mappedAt=t.Elapsed.TotalMilliseconds;
                        try{
                            pitch=mapped.RowPitch;
                            if(mapped.Data==IntPtr.Zero || pitch<ow*4 || pitch>int.MaxValue/oh || pitch%4!=0)
                                throw new InvalidOperationException("Compute staging row pitch");
                            for(int y=0;y<oh;y++)System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(mapped.Data,checked(y*(int)pitch)),actual,y*ow,ow);
                        }finally{
                            unmap(ctx,owner.Staging,0);owner.Advance(NativePhase.Mapped,NativePhase.Unmapped);
                        }
                        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(removed(device));
                        double total=t.Elapsed.TotalMilliseconds;
                        if(measured){native.Add(total);submits.Add(submitted);waits.Add(mappedAt-submitted);rows.Add(total-mappedAt);}
                        cancel.ThrowIfCancellationRequested();
                    }
                    CpuReference();Native(false);
                    if(!expected.AsSpan().SequenceEqual(actual))throw new InvalidOperationException("Independent CPU reference mismatch");
                    Cpu();if(!expected.AsSpan().SequenceEqual(actual))throw new InvalidOperationException("Compute optimized CPU mismatch");
                    using var proc=System.Diagnostics.Process.GetCurrentProcess();double cpuCost=0,nativeCost=0;
                    void TimeCpu(){var p=proc.TotalProcessorTime;var t=System.Diagnostics.Stopwatch.StartNew();Cpu();cpu.Add(t.Elapsed.TotalMilliseconds);cpuCost+=(proc.TotalProcessorTime-p).TotalMilliseconds;}
                    void TimeNative(){var p=proc.TotalProcessorTime;Native(true);nativeCost+=(proc.TotalProcessorTime-p).TotalMilliseconds;}
                    for(int i=0;i<32;i++){
                        if((i&1)==0){TimeCpu();TimeNative();}else{TimeNative();TimeCpu();}
                        if(!expected.AsSpan().SequenceEqual(actual))throw new InvalidOperationException("Compute exact pixel mismatch");
                    }
                    void Report(string stage,System.Collections.Generic.List<double> v){
                        v.Sort();double Q(double p)=>v[(int)Math.Ceiling(p*v.Count)-1];
                        log($"D3D11_COMPUTE backend=WARP width={width} height={height} stage={stage} n={v.Count} p50_ms={Q(.5):F4} p95_ms={Q(.95):F4} p99_ms={Q(.99):F4} readback_bytes={outputBytes} row_pitch={pitch}");
                    }
                    Report("cpu_fused",cpu);Report("shader_and_readback",native);Report("dispatch_copy_submit",submits);Report("map_completion",waits);Report("read_unmap",rows);
                    log($"D3D11_COMPUTE_EXACT width={width} height={height} output={ow}x{oh} input_pitch={inputPitch} crop={c.X},{c.Y},{c.CW},{c.CH} simulated_bgra={c.Bgra} bilinear={c.Bilinear} color={c.Color} trials=32 cpu_process_ms={cpuCost:F4} native_process_ms={nativeCost:F4} resident_input_reused=true physical_gpu=false");
                }catch(Exception e){primary=e;throw;}
                finally{
                    if(owner.TryRetire(System.Runtime.InteropServices.Marshal.Release,out var cleanup)){
                        retired.Add(lease);
                        try{log($"D3D11_COMPUTE_RETIRE released_refs={owner.Released} phase={owner.Phase} held_estimate={budget.Used.Cpu} physical_reclamation_verified=false");}
                        catch(Exception e) when(primary!=null){primary.Data["D3D11_COMPUTE_RETIRE_LOG"]=e;}
                    }else{
                        nativeQuarantine.Add((lease,owner));
                        if(primary!=null){if(cleanup!=null)primary.Data["D3D11_COMPUTE_CLEANUP"]=cleanup;}
                        else throw new InvalidOperationException("Compute retirement unresolved",cleanup);
                    }
                }
            }
        }catch(Exception e){outer=e;throw;}
        finally{
            // Logical admission ends only for proven native ownership. Not physical reclamation.
            foreach(var lease in retired)lease.Dispose();
            try{log($"D3D11_COMPUTE_END logical_reserved_cpu={budget.Used.Cpu} physical_reclamation_verified=false");}
            catch(Exception e) when(outer!=null){outer.Data["D3D11_COMPUTE_LOG"]=e;}
        }
    }

    // No capture: exact tile change mask over two generated resident textures. A changed tile is never
    // treated as unchanged because a hash collided; complete pixel comparison includes alpha.
    internal static void SyntheticChangeBenchmark(Action<string> log,System.Threading.CancellationToken cancel){
        const string shaderText=@"
Texture2D<uint4> beforeFrame : register(t0);
Texture2D<uint4> afterFrame : register(t1);
RWTexture2D<uint> tileMask : register(u0);
groupshared uint changed;
[numthreads(8,8,1)]
void main(uint3 tid : SV_DispatchThreadID,uint3 gid : SV_GroupID,uint index : SV_GroupIndex){
    if(index==0) changed=0;
    GroupMemoryBarrierWithGroupSync();
    uint w,h; beforeFrame.GetDimensions(w,h);
    if(tid.x<w && tid.y<h){
        if(any(beforeFrame.Load(int3(tid.xy,0))!=afterFrame.Load(int3(tid.xy,0)))) InterlockedOr(changed,1);
    }
    GroupMemoryBarrierWithGroupSync();
    if(index==0) tileMask[gid.xy]=changed;
}";
        var budget=new FrameBudget(512L*1024*1024,0);
        var retired=new System.Collections.Generic.List<IDisposable>();
        Exception? outer=null;
        try{
            foreach(var dims in new[]{(1920,1080),(2560,1440),(3840,2160),(321,197)}){
                int width=dims.Item1,height=dims.Item2,bytes=checked(width*height*4),tw=(width+7)/8,th=(height+7)/8,tiles=checked(tw*th);
                var lease=budget.Reserve(checked(6L*bytes+16L*tiles+16L*1024*1024),0)
                    ??throw new InvalidOperationException("Change mask admission denied");
                var owner=new NativeOwnership();Exception? primary=null;
                try{
                    cancel.ThrowIfCancellationRequested();
                    uint feature=CreateSyntheticDevice(null,0,log,owner);
                    if(feature<0xb000)throw new InvalidOperationException("Change mask requires feature level 11");
                    IntPtr device=owner.Device,ctx=owner.Context;
                    var source=System.Text.Encoding.ASCII.GetBytes(shaderText);
                    RequireNative(D3DCompile(source,(UIntPtr)(uint)source.Length,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,
                        "main","cs_5_0",0,0,out owner.CompilerBlob,out owner.CompilerErrors),owner.CompilerBlob,"Change shader compilation");
                    var blob=ComMethod<BlobPointer>(owner.CompilerBlob,3)(owner.CompilerBlob);
                    var size=ComMethod<BlobSize>(owner.CompilerBlob,4)(owner.CompilerBlob);
                    if(blob==IntPtr.Zero || size.ToUInt64()==0)throw new InvalidOperationException("Empty change shader bytecode");
                    RequireNative(ComMethod<CreateComputeShader>(device,18)(device,blob,size,IntPtr.Zero,out owner.Shader),owner.Shader,"Change shader");
                    var create=ComMethod<CreateTexture>(device,5);
                    var td=new TextureDesc{Width=(uint)width,Height=(uint)height,Mips=1,ArraySize=1,Format=30,SampleCount=1,Bind=8};
                    RequireNative(create(device,in td,IntPtr.Zero,out owner.PreviousSource),owner.PreviousSource,"Previous texture");
                    RequireNative(create(device,in td,IntPtr.Zero,out owner.Source),owner.Source,"Current texture");
                    var od=new TextureDesc{Width=(uint)tw,Height=(uint)th,Mips=1,ArraySize=1,Format=42,SampleCount=1,Bind=0x80};
                    RequireNative(create(device,in od,IntPtr.Zero,out owner.ComputeOutput),owner.ComputeOutput,"Tile mask UAV texture");
                    od.Bind=0;od.Usage=3;od.CpuAccess=0x20000;
                    RequireNative(create(device,in od,IntPtr.Zero,out owner.Staging),owner.Staging,"Tile staging");
                    var view=ComMethod<CreateTextureView>(device,7);
                    RequireNative(view(device,owner.PreviousSource,IntPtr.Zero,out owner.PreviousView),owner.PreviousView,"Previous SRV");
                    RequireNative(view(device,owner.Source,IntPtr.Zero,out owner.InputView),owner.InputView,"Current SRV");
                    RequireNative(ComMethod<CreateTextureView>(device,8)(device,owner.ComputeOutput,IntPtr.Zero,out owner.OutputView),owner.OutputView,"Tile UAV");
                    var previous=new byte[bytes];var current=new byte[bytes];new Random(708).NextBytes(previous);
                    var expected=new int[tiles];var actual=new int[tiles];
                    var setInput=ComMethod<SetComputeInput>(ctx,67);var setOutput=ComMethod<SetComputeOutput>(ctx,68);
                    var setShader=ComMethod<SetComputeShader>(ctx,69);var dispatch=ComMethod<DispatchCompute>(ctx,41);
                    var copy=ComMethod<CopyTextureRegion>(ctx,46);var map=ComMethod<MapTexture>(ctx,14);var unmap=ComMethod<UnmapTexture>(ctx,15);
                    var upload=ComMethod<UploadTexture>(ctx,48);var removed=ComMethod<DeviceRemovedReason>(device,39);
                    owner.Advance(NativePhase.Initializing,NativePhase.Ready);
                    void Upload(IntPtr texture,byte[] pixels,NativePhase prior){
                        cancel.ThrowIfCancellationRequested();
                        owner.UploadPin=System.Runtime.InteropServices.GCHandle.Alloc(pixels,System.Runtime.InteropServices.GCHandleType.Pinned);
                        owner.Advance(prior,NativePhase.UploadInFlight);
                        upload(ctx,texture,0,IntPtr.Zero,owner.UploadPin.AddrOfPinnedObject(),(uint)(width*4),0);
                        owner.Advance(NativePhase.UploadInFlight,NativePhase.UploadPending);
                        owner.UploadPin.Free();
                    }
                    Upload(owner.PreviousSource,previous,NativePhase.Ready);
                    void Cpu(){
                        for(int ty=0;ty<th;ty++)for(int tx=0;tx<tw;tx++){
                            int x=tx*8,y=ty*8,count=Math.Min(8,width-x)*4;bool changed=false;
                            for(int row=y;row<Math.Min(y+8,height);row++){
                                int offset=(row*width+x)*4;
                                if(!previous.AsSpan(offset,count).SequenceEqual(current.AsSpan(offset,count))){changed=true;break;}
                            }
                            expected[ty*tw+tx]=changed?1:0;
                        }
                    }
                    uint pitch=0;
                    void Native(){
                        cancel.ThrowIfCancellationRequested();owner.BeginCopy();
                        setInput(ctx,0,1,in owner.PreviousView);setInput(ctx,1,1,in owner.InputView);
                        setOutput(ctx,0,1,in owner.OutputView,IntPtr.Zero);setShader(ctx,owner.Shader,IntPtr.Zero,0);
                        dispatch(ctx,(uint)tw,(uint)th,1);
                        IntPtr none=IntPtr.Zero;
                        setInput(ctx,0,1,in none);setInput(ctx,1,1,in none);setOutput(ctx,0,1,in none,IntPtr.Zero);setShader(ctx,none,none,0);
                        var box=new TextureBox{Right=(uint)tw,Bottom=(uint)th,Back=1};
                        copy(ctx,owner.Staging,0,0,0,0,owner.ComputeOutput,0,in box);
                        owner.Advance(NativePhase.CopyInFlight,NativePhase.CopySubmitted);owner.BeginMap();
                        int hr=map(ctx,owner.Staging,0,1,0,out var mapped);
                        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
                        owner.Advance(NativePhase.MapInFlight,NativePhase.Mapped);
                        try{
                            pitch=mapped.RowPitch;
                            if(mapped.Data==IntPtr.Zero || pitch<tw*4 || pitch>int.MaxValue/th || pitch%4!=0)throw new InvalidOperationException("Tile row pitch");
                            for(int y=0;y<th;y++)System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(mapped.Data,checked(y*(int)pitch)),actual,y*tw,tw);
                        }finally{unmap(ctx,owner.Staging,0);owner.Advance(NativePhase.Mapped,NativePhase.Unmapped);}
                        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(removed(device));
                    }
                    NativePhase phase=NativePhase.UploadPending;
                    foreach(int rate in new[]{0,1,25,100}){
                        Buffer.BlockCopy(previous,0,current,0,bytes);
                        int changes=0;
                        for(int tile=0;tile<tiles;tile++){
                            // Distribute sparse changes, including last pixel in a partial edge tile.
                            if(((long)(tile+1)*rate/100)==((long)tile*rate/100))continue;
                            int x=Math.Min((tile%tw)*8+7,width-1),y=Math.Min((tile/tw)*8+7,height-1);
                            current[(y*width+x)*4+tile%4]^=1;changes++;
                        }
                        var up=System.Diagnostics.Stopwatch.StartNew();Upload(owner.Source,current,phase);
                        double uploadMs=up.Elapsed.TotalMilliseconds;
                        Cpu();Native();phase=NativePhase.Unmapped;
                        int observed=0;foreach(int v in actual)if(v==1)observed++;
                        if(!expected.AsSpan().SequenceEqual(actual) || observed!=changes)throw new InvalidOperationException("Exact change mask mismatch");
                        var cpuTimes=new System.Collections.Generic.List<double>();var nativeTimes=new System.Collections.Generic.List<double>();
                        void Measure(Action a,System.Collections.Generic.List<double> list){var watch=System.Diagnostics.Stopwatch.StartNew();a();list.Add(watch.Elapsed.TotalMilliseconds);}
                        for(int trial=0;trial<12;trial++){
                            if((trial&1)==0){Measure(Cpu,cpuTimes);Measure(Native,nativeTimes);}
                            else{Measure(Native,nativeTimes);Measure(Cpu,cpuTimes);}
                            if(!expected.AsSpan().SequenceEqual(actual))throw new InvalidOperationException("Repeated tile mask mismatch");
                        }
                        void Report(string mode,System.Collections.Generic.List<double> times){
                            times.Sort();double Q(double p)=>times[(int)Math.Ceiling(p*times.Count)-1];
                            log($"D3D11_CHANGE backend=WARP width={width} height={height} changed_percent={rate} changed_tiles={changes} tiles={tiles} mode={mode} n={times.Count} p50_ms={Q(.5):F4} p95_ms={Q(.95):F4} p99_ms={Q(.99):F4} mask_bytes={tiles*4} row_pitch={pitch} upload_submit_ms={uploadMs:F4}");
                        }
                        Report("cpu_exact_tiles",cpuTimes);Report("shader_mask_readback",nativeTimes);
                    }
                }catch(Exception e){primary=e;throw;}
                finally{
                    if(owner.TryRetire(System.Runtime.InteropServices.Marshal.Release,out var cleanup)){
                        retired.Add(lease);
                        try{log($"D3D11_CHANGE_RETIRE refs={owner.Released} phase={owner.Phase} held_estimate={budget.Used.Cpu} physical_reclamation_verified=false");}
                        catch(Exception e) when(primary!=null){primary.Data["D3D11_CHANGE_RETIRE_LOG"]=e;}
                    }else{
                        nativeQuarantine.Add((lease,owner));
                        if(primary!=null){if(cleanup!=null)primary.Data["D3D11_CHANGE_CLEANUP"]=cleanup;}
                        else throw new InvalidOperationException("Change fixture retirement unresolved",cleanup);
                    }
                }
            }
        }catch(Exception e){outer=e;throw;}
        finally{
            foreach(var lease in retired)lease.Dispose();
            try{log($"D3D11_CHANGE_END logical_reserved_cpu={budget.Used.Cpu} physical_reclamation_verified=false");}
            catch(Exception e) when(outer!=null){outer.Data["D3D11_CHANGE_LOG"]=e;}
        }
    }

    // Pure replay of DXGI move/dirty metadata. Always use a separately authorized complete current
    // frame as the oracle; metadata is a hint, not a privacy or recognition authorization boundary.
    internal sealed record ReplayMove(Rectangle Destination,Point Source);
    internal static (bool UsedMetadata,long RegionBytes) ReconstructReplay(byte[] previous,byte[] current,byte[] destination,
        int width,int height,ReplayMove[] moves,Rectangle[] dirty,bool sameSession,bool complete,int accumulatedFrames){
        if(width<=0 || height<=0 || width>4096 || height>4096)throw new ArgumentException("Replay geometry");
        int stride=checked(width*4),bytes=checked(stride*height);
        if(previous.Length!=bytes || current.Length!=bytes || destination.Length!=bytes ||
            ReferenceEquals(previous,destination) || ReferenceEquals(current,destination))throw new ArgumentException("Replay ownership");
        bool Valid(Rectangle r)=>r.X>=0 && r.Y>=0 && r.Width>0 && r.Height>0 &&
            (long)r.X+r.Width<=width && (long)r.Y+r.Height<=height;
        bool usable=sameSession && complete && accumulatedFrames==1 && moves.Length<=256 && dirty.Length<=256;
        long regionBytes=0;
        if(usable){
            for(int i=0;i<moves.Length && usable;i++){
                var m=moves[i];var dst=m.Destination;
                usable=Valid(dst) && Valid(new Rectangle(m.Source.X,m.Source.Y,dst.Width,dst.Height));
                // Conflicting destinations do not have an established ordering in this replay contract.
                for(int j=0;j<i && usable;j++)if(dst.IntersectsWith(moves[j].Destination))usable=false;
            }
            foreach(var r in dirty)if(!Valid(r))usable=false;
        }
        if(usable){
            Buffer.BlockCopy(previous,0,destination,0,bytes);
            // All reads come from immutable previous frame, including overlapping source/destination.
            // Apply moves before dirty rectangles, which override them using complete current data.
            foreach(var m in moves){
                var r=m.Destination;
                for(int y=0;y<r.Height;y++)Buffer.BlockCopy(previous,(m.Source.Y+y)*stride+m.Source.X*4,
                    destination,(r.Y+y)*stride+r.X*4,r.Width*4);
                regionBytes=checked(regionBytes+(long)r.Width*r.Height*4);
            }
            foreach(var r in dirty){
                for(int y=0;y<r.Height;y++){int offset=(r.Y+y)*stride+r.X*4;Buffer.BlockCopy(current,offset,destination,offset,r.Width*4);}
                regionBytes=checked(regionBytes+(long)r.Width*r.Height*4);
            }
            if(destination.AsSpan().SequenceEqual(current))return(true,regionBytes);
        }
        // Incomplete/invalid/gapped metadata or an unexpected pixel: complete fallback, never skip work.
        Buffer.BlockCopy(current,0,destination,0,bytes);
        return(false,regionBytes);
    }
    internal static void MetadataReplayBenchmark(Action<bool,string> check,Action<string> log){
        var budget=new FrameBudget(192L*1024*1024,0);
        var held=new System.Collections.Generic.List<IDisposable>();
        try{
            foreach(var dims in new[]{(1920,1080),(2560,1440),(3840,2160),(321,197)}){
                int width=dims.Item1,height=dims.Item2,bytes=checked(width*height*4);
                held.Add(budget.Reserve(checked(3L*bytes+65536),0)??throw new InvalidOperationException("Metadata fixture admission"));
                var previous=new byte[bytes];var current=new byte[bytes];var reconstructed=new byte[bytes];
                new Random(709).NextBytes(previous);
                int shift=7;
                var scrolling=new ReplayMove(new Rectangle(0,0,width,height-shift),new Point(0,shift));
                var bottom=new Rectangle(0,height-shift,width,shift);
                var tiny=new Rectangle(width-1,height-1,1,1);
                var overlay=new Rectangle(width/4,height/3,Math.Min(11,width/2),Math.Min(7,height/2));
                foreach(string scene in new[]{"static","tiny","scroll","mixed","video","missing","incomplete","gap","topology","overlap","invalid"}){
                    Buffer.BlockCopy(previous,0,current,0,bytes);
                    ReplayMove[] moves=[];Rectangle[] dirty=[];bool same=true,complete=true;int accumulated=1;
                    // Construct oracle independently pixel by pixel for moved areas; not via replay algorithm.
                    if(scene=="scroll" || scene=="mixed" || scene=="missing" || scene=="gap" || scene=="topology" || scene=="overlap"){
                        for(int y=0;y<height-shift;y++)for(int x=0;x<width;x++){
                            int src=((y+shift)*width+x)*4,dst=(y*width+x)*4;
                            for(int ch=0;ch<4;ch++)current[dst+ch]=previous[src+ch];
                        }
                        for(int y=height-shift;y<height;y++)for(int x=0;x<width;x++)current[(y*width+x)*4+1]^=0x55;
                        moves=[scrolling];dirty=[bottom];
                    }
                    if(scene=="tiny" || scene=="mixed" || scene=="missing"){
                        // One alpha-only edge pixel plus a small colored overlay.
                        current[(height*width-1)*4+3]^=1;
                        for(int y=overlay.Y;y<overlay.Bottom;y++)for(int x=overlay.X;x<overlay.Right;x++)current[(y*width+x)*4+2]^=1;
                        if(scene=="tiny")dirty=[tiny,overlay];
                        else if(scene=="mixed")dirty=[bottom,overlay];
                    }
                    if(scene=="video"){for(int i=0;i<current.Length;i+=4)current[i]^=1;dirty=[new Rectangle(0,0,width,height)];}
                    if(scene=="incomplete")complete=false;
                    if(scene=="gap")accumulated=2;
                    if(scene=="topology")same=false;
                    if(scene=="overlap")moves=[scrolling,new ReplayMove(new Rectangle(0,0,1,1),new Point(1,1))];
                    if(scene=="invalid")dirty=[new Rectangle(int.MaxValue,0,2,1)];
                    bool expected=scene is "static" or "tiny" or "scroll" or "mixed" or "video";
                    var cpu=new System.Collections.Generic.List<double>();var meta=new System.Collections.Generic.List<double>();
                    long region=0;
                    void Full(){var t=System.Diagnostics.Stopwatch.StartNew();Buffer.BlockCopy(current,0,reconstructed,0,bytes);cpu.Add(t.Elapsed.TotalMilliseconds);}
                    void Metadata(){
                        var t=System.Diagnostics.Stopwatch.StartNew();
                        var result=ReconstructReplay(previous,current,reconstructed,width,height,moves,dirty,same,complete,accumulated);
                        meta.Add(t.Elapsed.TotalMilliseconds);region=result.RegionBytes;
                        if(result.UsedMetadata!=expected || !current.AsSpan().SequenceEqual(reconstructed))
                            throw new InvalidOperationException("Metadata reconstruction mismatch "+scene);
                    }
                    for(int trial=0;trial<8;trial++){if((trial&1)==0){Full();Metadata();}else{Metadata();Full();}}
                    check(true,"Metadata replay exact "+width+" "+scene);
                    cpu.Sort();meta.Sort();
                    log($"METADATA_REPLAY width={width} height={height} scene={scene} metadata_accepted={expected} n=8 full_p50_ms={cpu[3]:F4} full_max_ms={cpu[7]:F4} hybrid_p50_ms={meta[3]:F4} hybrid_max_ms={meta[7]:F4} frame_bytes={bytes} region_bytes={region} includes_full_oracle=true");
                }
            }
        }finally{foreach(var lease in held)lease.Dispose();}
        check(budget.Used==(0L,0L),"Metadata replay logical admission retired");
    }


    // D3D11 native copy experiment on generated textures only, no desktop access.
    // Policy only: real AcquireNextFrame/ReleaseFrame ownership is not exercised here.
    internal enum DuplicationAdmission { Reject,Retire,Full,Incremental,PointerOnly }
    internal sealed record DuplicationEvidence(bool Authorized,bool Acquired,bool AccessLost,bool SameSession,
        bool SameGeometry,bool SameFormat,bool SameRotation,bool HasPrevious,uint AccumulatedFrames,
        bool MetadataComplete,bool RectanglesValid,bool ProtectedMasked,bool PresentChanged,bool PointerChanged,
        bool PreviousAcquiredImageCommitted=false,bool MetadataBoundToAcquiredImage=false);
    internal static DuplicationAdmission AdmitDuplication(DuplicationEvidence e){
        if(!e.Authorized)return DuplicationAdmission.Reject;
        if(e.AccessLost || !e.SameSession || !e.SameGeometry || !e.SameFormat || !e.SameRotation)return DuplicationAdmission.Retire;
        if(!e.Acquired)return DuplicationAdmission.Reject;
        // Protected-content masking is a degraded observation; never bypass via another backend.
        if(e.ProtectedMasked)return DuplicationAdmission.Reject;
        if(!e.HasPrevious || !e.MetadataComplete || !e.RectanglesValid || (e.AccumulatedFrames>1 && (!e.PreviousAcquiredImageCommitted || !e.MetadataBoundToAcquiredImage)))return DuplicationAdmission.Full;
        if(!e.PresentChanged && e.AccumulatedFrames==0)return e.PointerChanged?DuplicationAdmission.PointerOnly:DuplicationAdmission.Reject;
        if(!e.PresentChanged || e.AccumulatedFrames==0)return DuplicationAdmission.Full;
        return DuplicationAdmission.Incremental;
    }
    internal static void DuplicationAdmissionReplay(Action<bool,string> check){
        var f=new DuplicationEvidence(true,true,false,true,true,true,true,true,1,true,true,false,true,false);
        check(AdmitDuplication(f)==DuplicationAdmission.Incremental,"Complete same-session metadata eligible for reconstruction");
        check(AdmitDuplication(f with{Authorized=false})==DuplicationAdmission.Reject,"Excluded output cannot use metadata or full fallback");
        check(AdmitDuplication(f with{Acquired=false})==DuplicationAdmission.Reject,"Acquire timeout not a new frame");
        check(AdmitDuplication(f with{AccessLost=true})==DuplicationAdmission.Retire,"Access loss invalidates duplication session");
        check(AdmitDuplication(f with{SameSession=false})==DuplicationAdmission.Retire,"Replaced session cannot reuse prior texture");
        check(AdmitDuplication(f with{SameGeometry=false})==DuplicationAdmission.Retire,"Changed dimensions retire prior texture");
        check(AdmitDuplication(f with{SameRotation=false})==DuplicationAdmission.Retire,"Rotation change retires prior texture");
        check(AdmitDuplication(f with{SameFormat=false})==DuplicationAdmission.Retire,"Format transition retires prior texture");
        check(AdmitDuplication(f with{ProtectedMasked=true})==DuplicationAdmission.Reject,"Protected content cannot authorize recognition or fallback");
        check(AdmitDuplication(f with{HasPrevious=false})==DuplicationAdmission.Full,"First frame requires full authorized texture");
        check(AdmitDuplication(f with{AccumulatedFrames=2})==DuplicationAdmission.Full,"Unproven accumulated frame requires full fallback");
        check(AdmitDuplication(f with{AccumulatedFrames=3,PreviousAcquiredImageCommitted=true,MetadataBoundToAcquiredImage=true})==DuplicationAdmission.Incremental,"Bound accumulated metadata can reconstruct from committed prior acquired image");
        check(AdmitDuplication(f with{AccumulatedFrames=3,PreviousAcquiredImageCommitted=true})==DuplicationAdmission.Full,"Missing acquired metadata binding cannot authorize incremental work");
        check(AdmitDuplication(f with{MetadataComplete=false})==DuplicationAdmission.Full,"Missing metadata cannot suppress visual work");
        check(AdmitDuplication(f with{RectanglesValid=false})==DuplicationAdmission.Full,"Invalid boxes never reach native commands");
        check(AdmitDuplication(f with{PresentChanged=false,AccumulatedFrames=0,PointerChanged=true})==DuplicationAdmission.PointerOnly,"Pointer-only evidence separate from image generation");
        check(AdmitDuplication(f with{PresentChanged=false,AccumulatedFrames=0})==DuplicationAdmission.Reject,"No image or pointer update cannot invent freshness");
        check(AdmitDuplication(f with{PresentChanged=true,AccumulatedFrames=0})==DuplicationAdmission.Full,"Contradictory metadata forces full fallback");
    }
    internal static void NativeMetadataReplay(Action<string> log,System.Threading.CancellationToken cancel){
        var budget=new FrameBudget(512L*1024*1024,0);
        var held=new System.Collections.Generic.List<IDisposable>();
        Exception? outer=null;
        try{
            foreach(var dims in new[]{(1920,1080),(2560,1440),(3840,2160),(321,197)}){
                int w=dims.Item1,h=dims.Item2,bytes=checked(w*h*4);
                var lease=budget.Reserve(checked(7L*bytes+16L*1024*1024),0)??throw new InvalidOperationException("Native metadata admission");
                var owner=new NativeOwnership();Exception? primary=null;
                try{
                    uint feature=CreateSyntheticDevice(null,0,log,owner);
                    if(feature<0xb000)throw new InvalidOperationException("Native metadata requires feature 11");
                    IntPtr device=owner.Device,ctx=owner.Context;
                    var td=new TextureDesc{Width=(uint)w,Height=(uint)h,Mips=1,ArraySize=1,Format=28,SampleCount=1};
                    var create=ComMethod<CreateTexture>(device,5);
                    RequireNative(create(device,in td,IntPtr.Zero,out owner.PreviousSource),owner.PreviousSource,"Previous texture");
                    RequireNative(create(device,in td,IntPtr.Zero,out owner.Source),owner.Source,"Current oracle texture");
                    RequireNative(create(device,in td,IntPtr.Zero,out owner.ComputeOutput),owner.ComputeOutput,"Reconstructed texture");
                    td.Usage=3;td.CpuAccess=0x20000;
                    RequireNative(create(device,in td,IntPtr.Zero,out owner.Staging),owner.Staging,"Metadata readback staging");
                    var previous=new byte[bytes];var current=new byte[bytes];var actual=new byte[bytes];
                    new Random(710).NextBytes(previous);
                    var copy=ComMethod<CopyTextureRegion>(ctx,46);var map=ComMethod<MapTexture>(ctx,14);var unmap=ComMethod<UnmapTexture>(ctx,15);
                    var upload=ComMethod<UploadTexture>(ctx,48);var removed=ComMethod<DeviceRemovedReason>(device,39);
                    owner.Advance(NativePhase.Initializing,NativePhase.Ready);
                    void Upload(IntPtr texture,byte[] pixels,NativePhase prior){
                        cancel.ThrowIfCancellationRequested();
                        owner.UploadPin=System.Runtime.InteropServices.GCHandle.Alloc(pixels,System.Runtime.InteropServices.GCHandleType.Pinned);
                        owner.Advance(prior,NativePhase.UploadInFlight);
                        upload(ctx,texture,0,IntPtr.Zero,owner.UploadPin.AddrOfPinnedObject(),(uint)(w*4),0);
                        owner.Advance(NativePhase.UploadInFlight,NativePhase.UploadPending);owner.UploadPin.Free();
                    }
                    Upload(owner.PreviousSource,previous,NativePhase.Ready);
                    var full=new Rectangle(0,0,w,h);
                    void Region(IntPtr from,IntPtr to,Rectangle src,Point dst){
                        if(src.X<0 || src.Y<0 || src.Width<=0 || src.Height<=0 || (long)src.X+src.Width>w ||
                            (long)src.Y+src.Height>h || dst.X<0 || dst.Y<0 || (long)dst.X+src.Width>w || (long)dst.Y+src.Height>h)
                            throw new InvalidOperationException("Invalid native metadata region");
                        var box=new TextureBox{Left=(uint)src.X,Top=(uint)src.Y,Right=(uint)(src.X+src.Width),Bottom=(uint)(src.Y+src.Height),Back=1};
                        copy(ctx,to,0,(uint)dst.X,(uint)dst.Y,0,from,0,in box);
                    }
                    (double Submit,double Completion,double Read,bool Exact) Reconstruct(bool metadata,ReplayMove[] moves,Rectangle[] dirty){
                        cancel.ThrowIfCancellationRequested();
                        var clock=System.Diagnostics.Stopwatch.StartNew();owner.BeginCopy();
                        Region(metadata?owner.PreviousSource:owner.Source,owner.ComputeOutput,full,Point.Empty);
                        if(metadata){
                            foreach(var m in moves){
                                var d=m.Destination;
                                Region(owner.PreviousSource,owner.ComputeOutput,new Rectangle(m.Source,d.Size),d.Location);
                            }
                            foreach(var d in dirty)Region(owner.Source,owner.ComputeOutput,d,d.Location);
                        }
                        Region(owner.ComputeOutput,owner.Staging,full,Point.Empty);
                        owner.Advance(NativePhase.CopyInFlight,NativePhase.CopySubmitted);
                        double submitted=clock.Elapsed.TotalMilliseconds;
                        owner.BeginMap();int hr=map(ctx,owner.Staging,0,1,0,out var mapped);
                        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
                        owner.Advance(NativePhase.MapInFlight,NativePhase.Mapped);
                        double mappedAt=clock.Elapsed.TotalMilliseconds;
                        Exception? readFailure=null;
                        try{
                            if(mapped.Data==IntPtr.Zero || mapped.RowPitch<w*4 || mapped.RowPitch>int.MaxValue/h)
                                throw new InvalidOperationException("Invalid full staging pitch");
                            for(int y=0;y<h;y++)System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(mapped.Data,checked(y*(int)mapped.RowPitch)),actual,y*w*4,w*4);
                        }catch(Exception e){readFailure=e;throw;}
                        finally{
                            try{unmap(ctx,owner.Staging,0);owner.Advance(NativePhase.Mapped,NativePhase.Unmapped);}
                            catch(Exception e){if(readFailure==null)throw;readFailure.Data["UNMAP_SECONDARY"]=e;}
                        }
                        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(removed(device));
                        bool exact=actual.AsSpan().SequenceEqual(current);
                        return(submitted,mappedAt-submitted,clock.Elapsed.TotalMilliseconds-mappedAt,exact);
                    }
                    NativePhase phase=NativePhase.UploadPending;
                    foreach(string scene in new[]{"static","scroll","two_dirty","missing","gap","topology","cross_moves","dirty_over_move","ambiguous_moves","incomplete","accumulated_coalesced","video"}){
                        Buffer.BlockCopy(previous,0,current,0,bytes);
                        ReplayMove[] moves=[];Rectangle[] dirty=[];
                        bool allowed=scene!="gap" && scene!="topology" && scene!="ambiguous_moves" && scene!="incomplete";
                        if(scene=="scroll" || scene=="missing" || scene=="gap" || scene=="topology"){
                            int dy=7;
                            for(int y=0;y<h-dy;y++)for(int x=0;x<w;x++){
                                int from=((y+dy)*w+x)*4,to=(y*w+x)*4;
                                for(int k=0;k<4;k++)current[to+k]=previous[from+k];
                            }
                            for(int y=h-dy;y<h;y++)for(int x=0;x<w;x++)current[(y*w+x)*4+1]^=1;
                            moves=[new ReplayMove(new Rectangle(0,0,w,h-dy),new Point(0,dy))];dirty=[new Rectangle(0,h-dy,w,dy)];
                        }
                        if(scene=="two_dirty" || scene=="missing"){
                            current[3]^=1;current[bytes-2]^=1;
                            if(scene=="two_dirty")dirty=[new Rectangle(0,0,1,1),new Rectangle(w-1,h-1,1,1)];
                        }
                        if(scene=="cross_moves" || scene=="dirty_over_move" || scene=="ambiguous_moves"){
                            // Swap two adjacent rectangles; each source overlaps the other destination.
                            // Independent oracle always samples immutable previous pixels, never output.
                            int block=Math.Min(32,w/3),rows=Math.Min(17,h/2);
                            for(int y=0;y<rows;y++)for(int x=0;x<2*block;x++){
                                int sourceX=x<block?x+block:x-block;
                                for(int ch=0;ch<4;ch++)current[(y*w+x)*4+ch]=previous[(y*w+sourceX)*4+ch];
                            }
                            moves=[new ReplayMove(new Rectangle(0,0,block,rows),new Point(block,0)),
                                   new ReplayMove(new Rectangle(block,0,block,rows),Point.Empty)];
                            if(scene=="dirty_over_move"){
                                current[2]^=0x80;dirty=[new Rectangle(0,0,1,1)];
                            }
                            // Ambiguous overlapping destinations are rejected before native copy.
                            if(scene=="ambiguous_moves")moves=[moves[0],moves[1],new ReplayMove(new Rectangle(0,0,1,1),Point.Empty)];
                        }
                        if(scene=="accumulated_coalesced"){
                            // Two sparse updates represented as one conservative dirty superset.
                            // The oracle is final acquired content, not the intermediate image.
                            current[(w+1)*4]^=1;current[(3*w+5)*4+2]^=1;
                            dirty=[new Rectangle(1,1,5,3)];
                            allowed=AdmitDuplication(new DuplicationEvidence(true,true,false,true,true,true,true,true,2,true,true,false,true,false,true,true))==DuplicationAdmission.Incremental;
                        }
                        if(scene=="video"){for(int i=0;i<bytes;i+=4)current[i]^=1;dirty=[full];}
                        var uploadClock=System.Diagnostics.Stopwatch.StartNew();Upload(owner.Source,current,phase);
                        double uploadMs=uploadClock.Elapsed.TotalMilliseconds;
                        var baseline=new System.Collections.Generic.List<double>();var hybrid=new System.Collections.Generic.List<double>();
                        var submits=new System.Collections.Generic.List<double>();var completions=new System.Collections.Generic.List<double>();var verification=new System.Collections.Generic.List<double>();
                        int fallbacks=0;
                        void Baseline(){var v=Reconstruct(false,[],[]);if(!v.Exact)throw new InvalidOperationException("Full native copy mismatch");baseline.Add(v.Submit+v.Completion+v.Read);}
                        void Hybrid(){
                            var v=Reconstruct(allowed,moves,dirty);
                            double total=v.Submit+v.Completion+v.Read;
                            submits.Add(v.Submit);completions.Add(v.Completion);verification.Add(v.Read);
                            bool fallback=!allowed || !v.Exact;
                            if(!v.Exact){
                                var f=Reconstruct(false,[],[]);total+=f.Submit+f.Completion+f.Read;
                                if(!f.Exact)throw new InvalidOperationException("Native metadata fallback mismatch");
                            }
                            if(fallback)fallbacks++;
                            if(fallback!=(scene=="missing" || scene=="gap" || scene=="topology" || scene=="ambiguous_moves" || scene=="incomplete"))
                                throw new InvalidOperationException("Unexpected native fallback decision");
                            hybrid.Add(total);
                        }
                        for(int i=0;i<6;i++){if((i&1)==0){Baseline();Hybrid();}else{Hybrid();Baseline();}}
                        phase=NativePhase.Unmapped;
                        double Q(System.Collections.Generic.List<double> v,double p){v.Sort();return v[(int)Math.Ceiling(p*v.Count)-1];}
                        log($"NATIVE_METADATA backend=WARP width={w} height={h} scene={scene} n=6 fallbacks={fallbacks} baseline_p50_ms={Q(baseline,.5):F4} baseline_max_ms={Q(baseline,1):F4} hybrid_p50_ms={Q(hybrid,.5):F4} hybrid_max_ms={Q(hybrid,1):F4} submit_p50_ms={Q(submits,.5):F4} map_p50_ms={Q(completions,.5):F4} read_verify_p50_ms={Q(verification,.5):F4} upload_ms={uploadMs:F4} full_readback_bytes={bytes} exact=true");
                    }
                }catch(Exception e){primary=e;throw;}
                finally{
                    if(owner.TryRetire(System.Runtime.InteropServices.Marshal.Release,out var cleanup)){
                        held.Add(lease);
                        try{log($"NATIVE_METADATA_RETIRE refs={owner.Released} phase={owner.Phase} cumulative_estimate={budget.Used.Cpu} physical_reclamation_verified=false");}
                        catch(Exception e)when(primary!=null){primary.Data["NATIVE_METADATA_LOG"]=e;}
                    }else{
                        nativeQuarantine.Add((lease,owner));
                        if(primary!=null){if(cleanup!=null)primary.Data["NATIVE_METADATA_CLEANUP"]=cleanup;}
                        else throw new InvalidOperationException("Native metadata ownership unresolved",cleanup);
                    }
                }
            }
        }catch(Exception e){outer=e;throw;}
        finally{
            foreach(var lease in held)lease.Dispose();
            try{log($"NATIVE_METADATA_END logical_reserved_cpu={budget.Used.Cpu} physical_reclamation_verified=false");}
            catch(Exception e)when(outer!=null){outer.Data["NATIVE_METADATA_LOG"]=e;}
        }
    }
    // Executable scheduler workload: real Windows OCR on generated target images,
    // one deliberately stalled producer. No physical desktop, dispatch or VLM.
    internal static async Task RecognitionWorkloadReplay(Action<bool,string> check,Action<string> log){
        if(Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages()==null){
            log("RECOGNITION_WORKLOAD_SKIP no installed Windows OCR language");return;
        }
        var scope=new MonitorScope(1,MonitorMode.Multiple,["A","B"],["A","B"],"A");
        var authority=new CaptureAuthority(scope,1);
        var budget=new FrameBudget(8*1024*1024,0);
        var clock=System.Diagnostics.Stopwatch.StartNew();
        long Now()=>clock.ElapsedMilliseconds+1;
        const long maxAge=60000;
        using(var a=new AuthorizedSource(authority,"A",1,1,budget,16,true,3))
        using(var b=new AuthorizedSource(authority,"B",1,1,budget,16,true,3))
        using(var scheduler=new FairRecognitionScheduler(scope,2,2)){
            using var cancel=new System.Threading.CancellationTokenSource();
            var release=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Offer(AuthorizedSource source,long seq,byte value){
                long tick=Now();
                using var obs=source.Capture(seq,tick,(d,dst)=>{dst.Fill(value);return true;});
                if(obs==null || !scheduler.Offer(obs,Now(),maxAge))throw new InvalidOperationException("Workload offer");
            }
            Offer(a,1,1);
            var slow=scheduler.TryStart(Now(),maxAge)??throw new InvalidOperationException("Slow producer missing");
            async Task<bool> Stalled(){
                await release.Task;
                // Simulated provider failure, not a successful inference.
                return scheduler.Complete(slow,Now(),maxAge,cancel.Token);
            }
            var producer=Stalled();
            var ages=new System.Collections.Generic.List<double>();
            var recognition=new System.Collections.Generic.List<double>();
            int exact=0,accepted=0;
            double cancelToQuiesce=0,stallMs=0;
            try {
                cancel.Cancel();
                check(!producer.IsCompleted && scheduler.Stats.Active==1,"Canceled consumer retains executing producer");
                for(int i=2;i<=13;i++){
                    Offer(a,i,(byte)i);Offer(b,i,(byte)(i%2));
                    var work=scheduler.TryStart(Now(),maxAge)??throw new InvalidOperationException("Stalled A starved B");
                    if(work.Display!="B")throw new InvalidOperationException("Unexpected display");
                    bool success=false;
                    try {
                        // Conservative fixture allowance, not measured OCR heap or OS memory.
                        using var resources=budget.Reserve(4*1024*1024,0)??throw new InvalidOperationException("OCR fixture budget");
                        byte[] tag=new byte[1];
                        if(!work.Observation.CopyUseful(0,tag,Now(),maxAge,default))throw new InvalidOperationException("Stale recognition input");
                        int expected=tag[0];
                        using var image=new Bitmap(680,190,PixelFormat.Format32bppArgb);
                        using(var g=Graphics.FromImage(image))
                        using(var font=new Font("Arial",32,FontStyle.Bold,GraphicsUnit.Pixel)){
                            g.Clear(Color.White);g.DrawString(expected==0?"3:15":"7:42",font,Brushes.Black,80,65);
                            g.DrawString(expected==1?"3:15":"7:42",font,Brushes.Black,420,65);
                        }
                        using var stream=new MemoryStream();image.Save(stream,ImageFormat.Png);
                        var started=System.Diagnostics.Stopwatch.StartNew();
                        int actual=await Desktop.PrintedDuration(Convert.ToBase64String(stream.ToArray()),new Rectangle(0,0,680,190),
                            [new System.Windows.Rect(0,0,340,190),new System.Windows.Rect(340,0,340,190)],195,default);
                        recognition.Add(started.Elapsed.TotalMilliseconds);
                        if(actual==expected)exact++;
                        ages.Add(Now()-work.Observation.CaptureTick);
                        success=true;
                    }finally{
                        // Failed recognition is never recorded as accepted.
                        if(scheduler.Complete(work,Now(),maxAge,success?default:new System.Threading.CancellationToken(true)))accepted++;
                    }
                }
                stallMs=Now()-slow.Observation.CaptureTick;
                var stats=scheduler.Stats;
                check(stats.Active==1 && stats.Pending==1 && stats.Dropped==11 && accepted==12,
                    "Real OCR on B progresses while A is stalled; pending A coalesces");
            }finally{
                var quiesce=System.Diagnostics.Stopwatch.StartNew();
                release.TrySetResult(true);
                bool late=await producer;
                cancelToQuiesce=quiesce.Elapsed.TotalMilliseconds;
                check(!late && scheduler.Stats.Active==0,"Canceled slow completion cannot publish");
            }
            ages.Sort();recognition.Sort();
            double P(System.Collections.Generic.List<double> x,double q)=>x.Count==0?0:x[Math.Max(0,(int)Math.Ceiling(x.Count*q)-1)];
            log($"RECOGNITION_WORKLOAD real_windows_ocr=true generated_images=true samples={recognition.Count} exact={exact} accepted={accepted} age_p50_ms={P(ages,.5):F3} age_p95_ms={P(ages,.95):F3} age_max_ms={P(ages,1):F3} ocr_p50_ms={P(recognition,.5):F3} ocr_p95_ms={P(recognition,.95):F3} ocr_p99_ms={P(recognition,.99):F3} stall_ms={stallMs:F3} release_to_quiescence_ms={cancelToQuiesce:F3} dropped={scheduler.Stats.Dropped} actual_action=false");
        }
        check(budget.Used==(0L,0L),"Recognition workload logical reservations retired");
    }
    // Isolated PanelReader optimization: hash directly from a locked immutable input,
    // copy only on a cache miss. No production change, bitmap content or OCR text logged.
    internal static unsafe (string Key,long Copied,bool Hit,double Ms,long Allocated) MeasurePanelHash(
        Bitmap image,string prior,bool direct,bool materializeMiss){
        var clock=System.Diagnostics.Stopwatch.StartNew();
        long startAlloc=GC.GetAllocatedBytesForCurrentThread(),copied=0;
        int w=image.Width,h=image.Height,row=checked(w*4),size=checked(row*h);
        string key;
        var bits=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            if(bits.Scan0==IntPtr.Zero || Math.Abs((long)bits.Stride)<row)
                throw new InvalidOperationException("Invalid locked bitmap layout");
            void CopyRows(byte[] destination){
                if(bits.Stride==row)System.Runtime.InteropServices.Marshal.Copy(bits.Scan0,destination,0,size);
                else for(int y=0;y<h;y++)System.Runtime.InteropServices.Marshal.Copy(
                    IntPtr.Add(bits.Scan0,checked(y*bits.Stride)),destination,y*row,row);
                copied+=size;
            }
            string Key(byte[] digest)=>$"{w}:{h}:BGRX:en-test:pad16:v1:"+Convert.ToHexString(digest);
            if(direct){
                if(bits.Stride==row){
                    key=Key(System.Security.Cryptography.SHA256.HashData(new ReadOnlySpan<byte>((void*)bits.Scan0,size)));
                }else{
                    using var hash=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
                    for(int y=0;y<h;y++)hash.AppendData(new ReadOnlySpan<byte>((void*)IntPtr.Add(bits.Scan0,checked(y*bits.Stride)),row));
                    key=Key(hash.GetHashAndReset());
                }
                if(key!=prior && materializeMiss){
                    byte[] pixels=System.Buffers.ArrayPool<byte>.Shared.Rent(size);
                    try{CopyRows(pixels);}
                    finally{System.Buffers.ArrayPool<byte>.Shared.Return(pixels,true);}
                }
            }else{
                byte[] pixels=System.Buffers.ArrayPool<byte>.Shared.Rent(size);
                try{CopyRows(pixels);key=Key(System.Security.Cryptography.SHA256.HashData(pixels.AsSpan(0,size)));}
                finally{System.Buffers.ArrayPool<byte>.Shared.Return(pixels,true);}
            }
        }finally{image.UnlockBits(bits);}
        return(key,copied,key==prior,clock.Elapsed.TotalMilliseconds,GC.GetAllocatedBytesForCurrentThread()-startAlloc);
    }
    // Bounded one-entry exact snapshot candidate. Digest hints are not authority.
    // Caller owns immutable bitmap and generation; this only decides recognition reuse.
    internal sealed record PanelSnapshotIdentity(Guid Session,string Display,long Authorization,long Topology,long Configuration,
        string Language,Rectangle Region,PixelFormat Format,int Rotation);
    internal sealed class PanelExactSnapshot:IDisposable {
        readonly object gate=new();readonly byte[] pixels;readonly IDisposable lease;
        PanelSnapshotIdentity? identity;bool disposed;
        internal PanelExactSnapshot(FrameBudget budget,int capacity){
            if(capacity<=0 || capacity>64*1024*1024)throw new ArgumentException("Snapshot capacity");
            lease=budget.Reserve(checked(capacity+128L),0)??throw new InvalidOperationException("Snapshot admission");
            try{pixels=new byte[capacity];}catch{lease.Dispose();throw;}
        }
        internal unsafe (bool Hit,long Copied) Observe(Bitmap image,PanelSnapshotIdentity key){
            lock(gate){
                if(disposed)throw new ObjectDisposedException(nameof(PanelExactSnapshot));
                var region=key.Region;
                if(key.Session==Guid.Empty || key.Authorization<=0 || key.Topology<=0 || key.Configuration<=0 ||
                    key.Format!=image.PixelFormat || (key.Format!=PixelFormat.Format32bppRgb && key.Format!=PixelFormat.Format32bppArgb) ||
                    region.X<0 || region.Y<0 || region.Width<=0 || region.Height<=0 ||
                    (long)region.X+region.Width>image.Width || (long)region.Y+region.Height>image.Height)
                    throw new InvalidOperationException("Invalid snapshot identity");
                int row=checked(region.Width*4),size=checked(row*region.Height);
                if(size>pixels.Length)throw new InvalidOperationException("Snapshot admission exceeded");
                var data=image.LockBits(region,ImageLockMode.ReadOnly,key.Format);
                try{
                    if(data.Scan0==IntPtr.Zero || Math.Abs((long)data.Stride)<row)
                        throw new InvalidOperationException("Invalid snapshot stride");
                    bool equal=identity==key;
                    if(equal){
                        if(data.Stride==row)equal=new ReadOnlySpan<byte>((void*)data.Scan0,size).SequenceEqual(pixels.AsSpan(0,size));
                        else for(int y=0;y<region.Height && equal;y++)
                            equal=new ReadOnlySpan<byte>((void*)IntPtr.Add(data.Scan0,checked(y*data.Stride)),row).SequenceEqual(pixels.AsSpan(y*row,row));
                    }
                    if(equal)return(true,0);
                    identity=null; // never publish an incomplete copy if an exception occurs
                    if(data.Stride==row)new ReadOnlySpan<byte>((void*)data.Scan0,size).CopyTo(pixels);
                    else for(int y=0;y<region.Height;y++)new ReadOnlySpan<byte>((void*)IntPtr.Add(data.Scan0,checked(y*data.Stride)),row).CopyTo(pixels.AsSpan(y*row,row));
                    identity=key;return(false,size);
                }finally{image.UnlockBits(data);}
            }
        }
        internal void Invalidate(){lock(gate){identity=null;}}
        public void Dispose(){lock(gate){if(!disposed){disposed=true;identity=null;Array.Clear(pixels);lease.Dispose();}}}
    }
    internal static void PanelExactSnapshotReplay(Action<bool,string> check,Action<string> log){
        foreach(var dims in new[]{(1920,1080),(2560,1440),(3840,2160),(321,197)}){
            int w=dims.Item1,h=dims.Item2,size=checked(w*h*4);
            var budget=new FrameBudget(size+128L,0);
            using var image=new Bitmap(w,h,PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(image))g.Clear(Color.FromArgb(255,11,55,99));
            var key=new PanelSnapshotIdentity(Guid.NewGuid(),"A",1,1,1,"en-US",new Rectangle(0,0,w,h),image.PixelFormat,0);
            long cold=GC.GetAllocatedBytesForCurrentThread();
            using(var cache=new PanelExactSnapshot(budget,size)){
                cold=GC.GetAllocatedBytesForCurrentThread()-cold;
                check(!cache.Observe(image,key).Hit,"First exact snapshot is a miss");
                string prior=MeasurePanelHash(image,"",false,true).Key;
                foreach(int percent in new[]{0,1,25,100}){
                    var exact=new System.Collections.Generic.List<double>();var sha=new System.Collections.Generic.List<double>();
                    long copied=0,alloc=0,shaAlloc=0;int hits=0;
                    for(int n=0;n<8;n++){
                        if(percent>0){
                            using var g=Graphics.FromImage(image);using var ink=new SolidBrush(Color.FromArgb(255,80+n,20+percent,113));
                            g.FillRectangle(ink,0,0,w,Math.Max(1,h*percent/100));
                        }
                        (bool Hit,long Copied) result=default;
                        (string Key,long Copied,bool Hit,double Ms,long Allocated) hash=default;
                        void Exact(){
                            long before=GC.GetAllocatedBytesForCurrentThread();var stamp=System.Diagnostics.Stopwatch.StartNew();
                            result=cache.Observe(image,key);exact.Add(stamp.Elapsed.TotalMilliseconds);alloc+=GC.GetAllocatedBytesForCurrentThread()-before;
                        }
                        void Hash(){hash=MeasurePanelHash(image,prior,true,true);sha.Add(hash.Ms);shaAlloc+=hash.Allocated;}
                        if((n&1)==0){Exact();Hash();}else{Hash();Exact();}
                        if(result.Hit!=hash.Hit || result.Hit!=(percent==0))throw new InvalidOperationException("Exact snapshot versus SHA oracle mismatch");
                        if(result.Hit)hits++;copied+=result.Copied;prior=hash.Key;
                    }
                    exact.Sort();sha.Sort();
                    log($"PANEL_EXACT_REPLAY width={w} height={h} region_percent={percent} n=8 hits={hits} exact_p50_ms={exact[3]:F4} exact_max_ms={exact[^1]:F4} sha_p50_ms={sha[3]:F4} sha_max_ms={sha[^1]:F4} exact_copied_bytes={copied} exact_thread_alloc={alloc} sha_thread_alloc={shaAlloc} snapshot_cold_alloc={cold} retained_estimate={budget.Used.Cpu} actual_ocr=false");
                }
            }
            check(budget.Used==(0L,0L),"Exact snapshot reservation retired logically");
        }
        using var pixels=new Bitmap(17,13,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(pixels))g.Clear(Color.FromArgb(255,40,80,110));
        var roi=new Rectangle(2,3,7,5);var identity=new PanelSnapshotIdentity(Guid.NewGuid(),"A",1,1,1,"en-US",roi,pixels.PixelFormat,0);
        var smallBudget=new FrameBudget(roi.Width*roi.Height*4+128,0);
        using(var cache=new PanelExactSnapshot(smallBudget,roi.Width*roi.Height*4)){
            check(!cache.Observe(pixels,identity).Hit && cache.Observe(pixels,identity).Hit,"Partial ARGB region exact reuse");
            pixels.SetPixel(0,0,Color.Red);
            check(cache.Observe(pixels,identity).Hit,"Outside-region changes do not invalidate region OCR");
            pixels.SetPixel(3,4,Color.FromArgb(127,40,80,110));
            check(!cache.Observe(pixels,identity).Hit,"Alpha-only change invalidates exact snapshot without digest authority");
            pixels.SetPixel(3,4,Color.FromArgb(127,41,80,110));
            check(!cache.Observe(pixels,identity).Hit,"Color-only change invalidates exact snapshot");
            foreach(var revised in new[]{identity with{Configuration=2},identity with{Topology=2},
                identity with{Session=Guid.NewGuid()},identity with{Authorization=2},identity with{Language="es-ES"},
                identity with{Rotation=90},identity with{Region=new Rectangle(3,3,7,5)}}){
                check(!cache.Observe(pixels,revised).Hit,"Changed semantic dependency cannot reuse old recognition");
                check(cache.Observe(pixels,revised).Hit,"New dependency may reuse identical pixels only after refresh");
            }
            cache.Invalidate();check(!cache.Observe(pixels,identity).Hit,"Explicit invalidation forces miss");
            var workers=new Task<bool>[4];for(int i=0;i<workers.Length;i++)workers[i]=Task.Run(()=>cache.Observe(pixels,identity).Hit);
            Task.WhenAll(workers).GetAwaiter().GetResult();
            check(Array.TrueForAll(workers,x=>x.Result),"Concurrent readers use serialized exact snapshot");
        }
        check(smallBudget.Used==(0L,0L),"Partial snapshot reservation retired");
    }
    internal static void PanelHashReplay(Action<bool,string> check,Action<string> log){
        foreach(var dims in new[]{(1920,1080),(2560,1440),(3840,2160),(321,197)}){
            int w=dims.Item1,h=dims.Item2;
            using var image=new Bitmap(w,h,PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(image))g.Clear(Color.FromArgb(255,43,67,91));
            string prior=MeasurePanelHash(image,"",false,true).Key;
            check(prior==MeasurePanelHash(image,"",true,true).Key,"Direct SHA matches copied SHA on generated bitmap");
            foreach(int percent in new[]{0,1,25,100}){
                var copyTime=new System.Collections.Generic.List<double>();var directTime=new System.Collections.Generic.List<double>();
                long copyBytes=0,directBytes=0,copyAlloc=0,directAlloc=0;int hits=0;
                for(int n=0;n<8;n++){
                    if(percent>0){
                        // Deterministic changed region with same geometry and non-identical pixels each iteration.
                        int rows=Math.Max(1,h*percent/100);
                        using var g=Graphics.FromImage(image);
                        using var fill=new SolidBrush(Color.FromArgb(255,80+n,10+percent,120));
                        g.FillRectangle(fill,0,0,w,rows);
                    }
                    var a=(Key:"",Copied:0L,Hit:false,Ms:0d,Allocated:0L);
                    var b=a;
                    if((n&1)==0){a=MeasurePanelHash(image,prior,false,true);b=MeasurePanelHash(image,prior,true,true);}
                    else{b=MeasurePanelHash(image,prior,true,true);a=MeasurePanelHash(image,prior,false,true);}
                    if(a.Key!=b.Key || a.Hit!=b.Hit || b.Hit!=(percent==0))
                        throw new InvalidOperationException("Panel hash mismatch or unexpected cache decision");
                    prior=a.Key;copyTime.Add(a.Ms);directTime.Add(b.Ms);
                    copyBytes+=a.Copied;directBytes+=b.Copied;copyAlloc+=a.Allocated;directAlloc+=b.Allocated;
                    if(b.Hit)hits++;
                }
                copyTime.Sort();directTime.Sort();
                log($"PANEL_HASH_REPLAY width={w} height={h} region_percent={percent} n=8 hits={hits} copy_p50_ms={copyTime[3]:F4} copy_max_ms={copyTime[^1]:F4} direct_p50_ms={directTime[3]:F4} direct_max_ms={directTime[^1]:F4} copy_materialized_bytes={copyBytes} direct_materialized_bytes={directBytes} copy_managed_alloc_bytes={copyAlloc} direct_managed_alloc_bytes={directAlloc} includes_ocr=false physical_reclamation_verified=false");
            }
        }
        // Negative and padded row pitch support tested with externally owned pixels.
        const int width=13,height=7,pitch=64;
        IntPtr memory=System.Runtime.InteropServices.Marshal.AllocHGlobal(pitch*height);
        try{
            byte[] raw=new byte[pitch*height];new Random(99).NextBytes(raw);
            System.Runtime.InteropServices.Marshal.Copy(raw,0,memory,raw.Length);
            using var padded=new Bitmap(width,height,pitch,PixelFormat.Format32bppRgb,memory);
            using var reversed=new Bitmap(width,height,-pitch,PixelFormat.Format32bppRgb,IntPtr.Add(memory,pitch*(height-1)));
            foreach(var b in new[]{padded,reversed}){
                var old=MeasurePanelHash(b,"",false,true);var next=MeasurePanelHash(b,old.Key,true,true);
                check(old.Key==next.Key && next.Hit && next.Copied==0,"Padded or reversed pitch direct hash equals copied reference");
            }
        }finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(memory);}
    }
    // Generated screen cards: evaluate accuracy independently from scheduling admission.
    // Half-resolution is preliminary only; every consequential candidate uses full-resolution verification.
    internal static async Task AllLaneStallReplay(Action<bool,string> check,Action<string> log){
        // Account independently for lazy frame pools and semantic snapshots.
        // Neither is a count of native execution slots or measured physical RSS.
        const long framePool=3*16,semantic=16+128,sourceBytes=framePool+semantic;
        for(int round=0;round<3;round++){
            var scope=new MonitorScope(1,MonitorMode.Multiple,["A","B","C"],["A","B","C"],"A");
            var authority=new CaptureAuthority(scope,1);var budget=new FrameBudget(3*sourceBytes,0);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            long Now()=>timer.ElapsedMilliseconds+1;
            const long age=60000;
            using(var a=new AuthorizedSource(authority,"A",1,1,budget,16,true,3))
            using(var b=new AuthorizedSource(authority,"B",1,1,budget,16,true,3))
            using(var c=new AuthorizedSource(authority,"C",1,1,budget,16,true,3))
            using(var scheduler=new FairRecognitionScheduler(scope,3,2)){
                using var consumer=new System.Threading.CancellationTokenSource();
                var enterA=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var enterB=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var exitA=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var exitB=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                void Offer(AuthorizedSource source,long seq){
                    long tick=Now();
                    using var obs=source.Capture(seq,tick,(d,dst)=>{dst.Fill((byte)seq);return true;});
                    if(obs==null || !scheduler.Offer(obs,Now(),age))throw new InvalidOperationException("All-lane offer");
                }
                Offer(a,1);Offer(b,1);
                check(budget.Used.Cpu==2*sourceBytes,"Only captured A/B sources allocate pools");
                var wa=scheduler.TryStart(Now(),age)??throw new InvalidOperationException("First lane");
                var wb=scheduler.TryStart(Now(),age)??throw new InvalidOperationException("Second lane");
                if(wa.Display!="A" || wb.Display!="B")throw new InvalidOperationException("Expected A/B lanes");
                async Task<bool> Producer(FairRecognitionScheduler.Work work,TaskCompletionSource<bool> entered,Task<bool> gate,System.Threading.CancellationToken cancel){
                    entered.TrySetResult(true);
                    await gate; // Controlled provider ownership ends here, not at consumer cancellation.
                    return scheduler.Complete(work,Now(),age,cancel);
                }
                var pa=Producer(wa,enterA,exitA.Task,consumer.Token);
                var pb=Producer(wb,enterB,exitB.Task,default);
                await Task.WhenAll(enterA.Task,enterB.Task);
                double blockedMs=0,releaseMs=0;long queueAge=-1;int coalesced=0;
                try{
                    consumer.Cancel();
                    bool callerCanceled=false;
                    try{await pa.WaitAsync(consumer.Token);}catch(OperationCanceledException){callerCanceled=true;}
                    check(callerCanceled && !pa.IsCompleted && !pb.IsCompleted && scheduler.Stats.Active==2,
                        "All-lane consumer cancellation cannot release active producer ownership");
                    check(budget.Used.Cpu==2*sourceBytes,"Cancellation retains both producer frame pools and snapshots");
                    Offer(c,1);long saturated=budget.Used.Cpu;
                    check(saturated==3*sourceBytes,"First pending C frame admits its own bounded pool and snapshot");
                    for(int i=2;i<=20;i++){
                        Offer(c,i);
                        check(scheduler.TryStart(Now(),age)==null && scheduler.Stats.Active==2 &&
                            scheduler.Stats.Pending==1 && budget.Used.Cpu==saturated && !pa.IsCompleted && !pb.IsCompleted,
                            "Exhausted physical lanes fail closed rather than overcommit");
                    }
                    check(scheduler.Stats.Dropped==19,"Repeated saturation coalesces exactly 19 obsolete C observations");
                    blockedMs=timer.Elapsed.TotalMilliseconds;
                    a.Dispose();
                    long afterRetire=budget.Used.Cpu;
                    check(afterRetire==saturated-semantic && scheduler.Stats.Active==2 && !pa.IsCompleted &&
                        scheduler.TryStart(Now(),age)==null,"Retirement releases only unused semantic snapshot; active frame pool and lane remain");
                    var release=System.Diagnostics.Stopwatch.StartNew();
                    exitA.TrySetResult(true);
                    check(!await pa,"Canceled first producer completion rejected");
                    releaseMs=release.Elapsed.TotalMilliseconds;
                    check(budget.Used.Cpu==afterRetire-framePool && scheduler.Stats.Active==1,
                        "Actual return releases exactly the retired frame pool and one execution lane");
                    var wc=scheduler.TryStart(Now(),age)??throw new InvalidOperationException("C starved after actual lane recovery");
                    queueAge=wc.QueueAge;coalesced=(int)scheduler.Stats.Dropped;
                    check(wc.Display=="C" && wc.Sequence==20,"Latest C observation services after actual lane recovery");
                    Offer(c,21);
                    check(scheduler.TryStart(Now(),age)==null && scheduler.Stats.Active==2,
                        "Newer C publication cannot free outstanding old C recognition");
                    check(!scheduler.Complete(wc,Now(),age,default),"Old C producer result rejected after newer publication");
                    var newest=scheduler.TryStart(Now(),age)??throw new InvalidOperationException("Newest C missing");
                    check(newest.Display=="C" && newest.Sequence==21 && scheduler.Complete(newest,Now(),age,default),
                        "Newest C observation accepted after obsolete producer returns");
                    check(!pb.IsCompleted && scheduler.Stats.Active==1 && budget.Used.Cpu==2*sourceBytes,
                        "Other stalled producer remains owned");
                    b.AdvanceRecognitionConfiguration(2);
                    exitB.TrySetResult(true);
                    check(!await pb,"Uncanceled but obsolete recognition configuration rejects late B result");
                    check(scheduler.Stats.Active==0 && scheduler.Stats.Pending==0 && scheduler.Stats.Accepted==1 && scheduler.Stats.Rejected==3,
                        "All-lane recovery accounts for each accepted and obsolete completion");
                    log($"ALL_LANE_STALL round={round} synthetic=true blocked_ms={blockedMs:F3} release_to_quiescence_ms={releaseMs:F3} recovered_queue_age_ms={queueAge} coalesced={coalesced} reserved_ab={2*sourceBytes} reserved_abc={saturated} after_retire={afterRetire} after_a_return={afterRetire-framePool} active={scheduler.Stats.Active} indefinite_stall_recovery_verified=false");
                }finally{
                    exitA.TrySetResult(true);exitB.TrySetResult(true);
                    await pa;await pb;
                }
            }
            check(budget.Used==(0L,0L),"All-lane logical resource reservations retired");
        }
    }
    internal static async Task ExpandedOcrReplay(Action<string> log){
        var engine=Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
        if(engine==null){log("OCR_EXPANDED_SKIP no installed Windows OCR language");return;}
        var scenes=new[]{
            (Name:"small",Left:"3:15",Right:"3:51",Label:"PLAY",Font:12,Dark:false,Low:false,Hide:false,Expected:0),
            (Name:"dark",Left:"3:51",Right:"3:15",Label:"WATCH",Font:20,Dark:true,Low:false,Hide:false,Expected:1),
            (Name:"low_contrast",Left:"3:15",Right:"3:51",Label:"NEXT",Font:18,Dark:false,Low:true,Hide:false,Expected:0),
            (Name:"spanish",Left:"3:51",Right:"3:15",Label:"Reproducción",Font:24,Dark:false,Low:false,Hide:false,Expected:1),
            (Name:"mixed_scale",Left:"3:15",Right:"3:51",Label:"Zoom 125%",Font:15,Dark:false,Low:false,Hide:false,Expected:0),
            (Name:"browser",Left:"3:51",Right:"3:15",Label:"Browser tab",Font:18,Dark:true,Low:false,Hide:false,Expected:1),
            (Name:"ambiguous",Left:"3:15",Right:"3:15",Label:"PLAY",Font:24,Dark:false,Low:false,Hide:false,Expected:-2),
            (Name:"absent",Left:"3:51",Right:"3:50",Label:"NEXT",Font:24,Dark:false,Low:false,Hide:false,Expected:-1),
            (Name:"occluded",Left:"3:15",Right:"3:51",Label:"Dialog",Font:26,Dark:false,Low:false,Hide:true,Expected:-1),
            (Name:"transient",Left:"3:51",Right:"3:15",Label:"Loading",Font:14,Dark:true,Low:true,Hide:false,Expected:1),
        };
        var fullTimes=new System.Collections.Generic.List<double>();var halfTimes=new System.Collections.Generic.List<double>();
        int fullCorrect=0,halfCorrect=0,fullWrong=0,halfWrong=0,fullMiss=0,halfMiss=0,prelimMismatch=0,fullLabel=0,halfLabel=0;
        int fixture=0;
        foreach(var scene in scenes){
            using var source=new Bitmap(680,190,PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(source))
            using(var font=new Font("Arial",scene.Font,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var labelFont=new Font("Segoe UI",18,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var background=new SolidBrush(scene.Dark?Color.FromArgb(32,34,40):Color.White))
            using(var ink=new SolidBrush(scene.Low?(scene.Dark?Color.FromArgb(76,80,85):Color.FromArgb(185,185,185)):(scene.Dark?Color.White:Color.FromArgb(18,35,75)))){
                g.FillRectangle(background,0,0,680,190);
                g.DrawString(scene.Label,labelFont,ink,30,10);
                g.DrawRectangle(scene.Dark?Pens.Gray:Pens.Silver,20,43,305,135);
                g.DrawRectangle(scene.Dark?Pens.Gray:Pens.Silver,355,43,305,135);
                g.FillPolygon(Brushes.SteelBlue,new[]{new Point(40,105),new Point(40,119),new Point(52,112)});
                g.FillPolygon(Brushes.SteelBlue,new[]{new Point(375,105),new Point(375,119),new Point(387,112)});
                g.DrawString(scene.Left,font,ink,80,65);
                g.DrawString(scene.Right,font,ink,420,65);
                if(scene.Hide)g.FillRectangle(background,65,55,200,65);
            }
            async Task<(int Target,double Ms,bool Label)> Recognize(bool half){
                var timer=System.Diagnostics.Stopwatch.StartNew();
                int w=half?340:680,h=half?95:190;
                using var output=new Bitmap(w,h,PixelFormat.Format32bppRgb);
                using(var g=Graphics.FromImage(output)){
                    if(half){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;g.DrawImage(source,new Rectangle(0,0,w,h));}
                    else g.DrawImageUnscaled(source,0,0);
                }
                using var encoded=new MemoryStream();output.Save(encoded,ImageFormat.Png);
                int result=await Desktop.PrintedDuration(Convert.ToBase64String(encoded.ToArray()),new Rectangle(0,0,w,h),
                    [new System.Windows.Rect(0,0,w/2,h),new System.Windows.Rect(w/2,0,w/2,h)],195,default);
                double elapsed=timer.Elapsed.TotalMilliseconds;
                if(scene.Name=="ambiguous" && !half){
                    for(int card=0;card<2;card++){
                        using var crop=new Bitmap(w/2*3,h*3);
                        using(var cg=Graphics.FromImage(crop)){
                            cg.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            cg.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                            cg.DrawImage(output,new Rectangle(Point.Empty,crop.Size),new Rectangle(card*w/2,0,w/2,h),GraphicsUnit.Pixel);
                        }
                        PanelReader.Clear();
                        string caption=await PanelReader.Read(crop,default);
                        string normalized=System.Text.RegularExpressions.Regex.Replace(caption,@"(?<=\d)\s*:\s*(?=\d)",":");
                        var markers=System.Text.RegularExpressions.Regex.Matches(normalized,@"\b\d{1,2}:\d{2}\b");
                        log($"OCR_DUPLICATE_DIAGNOSTIC card={card} markers={string.Join(",",System.Linq.Enumerable.Select(System.Linq.Enumerable.Cast<System.Text.RegularExpressions.Match>(markers),m=>m.Value))} generated=true actual_action=false");
                    }
                }
                // Exercise actual production PanelReader on private generated input, no cache reuse.
                PanelReader.Clear();string text=await PanelReader.Read(output,default);
                bool label=text.Contains(scene.Label,StringComparison.OrdinalIgnoreCase);
                return(result,elapsed,label);
            }
            (int Target,double Ms,bool Label) full,half;
            if((fixture++&1)==0){full=await Recognize(false);half=await Recognize(true);}
            else{half=await Recognize(true);full=await Recognize(false);}
            fullTimes.Add(full.Ms);halfTimes.Add(half.Ms);
            if(full.Target==scene.Expected)fullCorrect++;if(half.Target==scene.Expected)halfCorrect++;
            if(full.Target>=0 && full.Target!=scene.Expected)fullWrong++;if(half.Target>=0 && half.Target!=scene.Expected)halfWrong++;
            if(full.Target<0 && scene.Expected>=0)fullMiss++;if(half.Target<0 && scene.Expected>=0)halfMiss++;
            if(full.Label)fullLabel++;if(half.Label)halfLabel++;
            if(full.Target!=half.Target)prelimMismatch++;
            log($"OCR_EXPANDED_CASE scene={scene.Name} font_px={scene.Font} expected={scene.Expected} full={full.Target} half_preliminary={half.Target} full_label_exact={full.Label} half_label_exact={half.Label} full_ms={full.Ms:F3} half_ms={half.Ms:F3} actual_action=false generated=true");
        }
        fullTimes.Sort();halfTimes.Sort();
        double P(System.Collections.Generic.List<double> x,double p)=>x[(int)Math.Ceiling(x.Count*p)-1];
        log($"OCR_EXPANDED_SUMMARY language={engine.RecognizerLanguage.LanguageTag} n={scenes.Length} full_correct={fullCorrect} half_correct={halfCorrect} full_wrong_positive={fullWrong} half_wrong_positive={halfWrong} full_missed={fullMiss} half_missed={halfMiss} full_label_exact={fullLabel} half_label_exact={halfLabel} preliminary_disagreement={prelimMismatch} full_p50_ms={P(fullTimes,.5):F3} full_p95_ms={P(fullTimes,.95):F3} half_p50_ms={P(halfTimes,.5):F3} half_p95_ms={P(halfTimes,.95):F3} full_verification_required=true actual_action=false");
    }
    internal static async Task OcrPreprocessingReplay(Action<string> log){
        var engine=Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
        if(engine==null){log("OCR_PREPROCESS_SKIP no installed Windows OCR language");return;}
        string[] modes=["full_color","half_nearest_gray","half_bilinear_gray","half_bilinear_color"];
        var stats=new System.Collections.Generic.Dictionary<string,(int Correct,int Wrong,int TextExact,int Samples,System.Collections.Generic.List<double> Time)>();
        foreach(string mode in modes)stats[mode]=(0,0,0,0,new());
        int fixture=0;
        foreach(int fontSize in new[]{14,32})foreach(var scene in new[]{(Left:"3:15",Right:"7:42",Expected:0),(Left:"7:42",Right:"3:15",Expected:1),(Left:"3:15",Right:"3:15",Expected:-2),(Left:"5:20",Right:"7:42",Expected:-1)}){
            using var source=new Bitmap(680,190);
            using(var g=Graphics.FromImage(source))
            using(var font=new Font("Arial",fontSize,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var ink=new SolidBrush(Color.FromArgb(255,17,50,100))){
                g.Clear(Color.White);g.DrawString(scene.Left,font,ink,80,65);g.DrawString(scene.Right,font,Brushes.DarkRed,420,65);
            }
            for(int order=0;order<modes.Length;order++){
                string mode=modes[(fixture+order)%modes.Length];
                int width=mode=="full_color"?680:340,height=mode=="full_color"?190:95;
                using var output=new Bitmap(width,height,PixelFormat.Format32bppArgb);
                var proc=System.Diagnostics.Stopwatch.StartNew();
                using(var g=Graphics.FromImage(output)){
                    g.InterpolationMode=mode.Contains("nearest")?System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor:System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                    if(mode.Contains("gray")){
                        using var attributes=new ImageAttributes();
                        attributes.SetColorMatrix(new ColorMatrix(new float[][]{
                            new float[]{.299f,.299f,.299f,0,0},new float[]{.587f,.587f,.587f,0,0},
                            new float[]{.114f,.114f,.114f,0,0},new float[]{0,0,0,1,0},new float[]{0,0,0,0,1}}));
                        g.DrawImage(source,new Rectangle(0,0,width,height),0,0,680,190,GraphicsUnit.Pixel,attributes);
                    }else if(mode=="full_color")g.DrawImageUnscaled(source,0,0);
                    else g.DrawImage(source,new Rectangle(0,0,width,height));
                }
                using var memory=new MemoryStream();output.Save(memory,ImageFormat.Png);byte[] encoded=memory.ToArray();
                double preprocessMs=proc.Elapsed.TotalMilliseconds;
                var clock=System.Diagnostics.Stopwatch.StartNew();
                int result=await Desktop.PrintedDuration(Convert.ToBase64String(encoded),new Rectangle(0,0,width,height),
                    [new System.Windows.Rect(0,0,width/2,height),new System.Windows.Rect(width/2,0,width/2,height)],195,default);
                double targetMs=clock.Elapsed.TotalMilliseconds;
                using var stream=new Windows.Storage.Streams.InMemoryRandomAccessStream();
                using(var writer=new Windows.Storage.Streams.DataWriter(stream)){
                    writer.WriteBytes(encoded);await writer.StoreAsync();writer.DetachStream();
                }
                stream.Seek(0);
                var decoder=await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream);
                using var bitmap=await decoder.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied);
                var raw=await engine.RecognizeAsync(bitmap);
                string normalized=string.Concat(raw.Text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
                bool exact=normalized==scene.Left+scene.Right;
                var v=stats[mode];
                v.Samples++;if(result==scene.Expected)v.Correct++;if(result>=0 && result!=scene.Expected)v.Wrong++;if(exact)v.TextExact++;
                v.Time.Add(preprocessMs+targetMs);stats[mode]=v;
                log($"OCR_PREPROCESS_CASE mode={mode} font_px={fontSize} output={width}x{height} expected={scene.Expected} actual={result} raw_exact={exact} preprocess_encode_ms={preprocessMs:F4} target_ms={targetMs:F4} synthetic=true");
            }
            fixture++;
        }
        foreach(var pair in stats){
            var v=pair.Value;v.Time.Sort();
            log($"OCR_PREPROCESS_SUMMARY mode={pair.Key} samples={v.Samples} correct={v.Correct} wrong_positive={v.Wrong} whole_text_exact={v.TextExact} p50_ms={v.Time[(v.Time.Count-1)/2]:F4} max_ms={v.Time[^1]:F4} native_shader_equivalent=false actual_action=false");
        }
    }
    internal static async Task Run(Action<bool,string> check, Action<string> log)
    {
        MetadataReplayBenchmark(check,log);
        PanelHashReplay(check,log);
        PanelExactSnapshotReplay(check,log);
        DuplicationAdmissionReplay(check);
        FairRecognitionReplay(check,log);
        ObservationReaderReplay(check);
        var cache=new Desktop.DurationOcrCache();
        using(var crop=new Bitmap(64,32)){
            int calls=0;
            Task<string> Read(Bitmap b,System.Threading.CancellationToken t){
                calls++;return Task.FromResult("3:15");
            }
            await cache.Read(crop,default,Read);
            await cache.Read(crop,default,Read);
            check(calls==1,"Exact OCR crop cache hit");
            crop.SetPixel(0,0,Color.Red);
            await cache.Read(crop,default,Read);
            check(calls==2,"Single pixel change invalidates OCR");
            await new Desktop.DurationOcrCache().Read(crop,default,Read);
            check(calls==3,"OCR cache isolated to request");
            using var cancelled=new System.Threading.CancellationTokenSource();
            cancelled.Cancel();
            bool stopped=false;
            try{await cache.Read(crop,cancelled.Token,Read);}
            catch(OperationCanceledException){stopped=true;}
            check(stopped && calls==3,"Cancelled cache hit cannot return evidence");
            for(int i=0;i<13;i++){
                crop.SetPixel(0,0,Color.FromArgb(255,i,100,200));
                await cache.Read(crop,default,Read);
            }
            int before=calls;
            crop.SetPixel(0,0,Color.Red);
            await cache.Read(crop,default,Read);
            check(calls==before+1,"Bounded cache evicts oldest crops");
        }
        var geometryCache=new Desktop.DurationOcrCache();
        int geometryCalls=0;
        Task<string> Recognize(Bitmap b,System.Threading.CancellationToken t){
            geometryCalls++;return Task.FromResult("3:15");
        }
        using(var a=new Bitmap(64,32))
        using(var b=new Bitmap(32,64))
        using(var unsupported=new Bitmap(64,32,PixelFormat.Format24bppRgb)){
            await geometryCache.Read(a,default,Recognize);
            await geometryCache.Read(b,default,Recognize);
            check(geometryCalls==2,"Equal byte counts with different dimensions never alias");
            await geometryCache.Read(unsupported,default,Recognize);
            await geometryCache.Read(unsupported,default,Recognize);
            check(geometryCalls==4,"Unsupported pixel format always uses fresh OCR");
        }
        // Exercise signed stride with independently owned unmanaged backing memory.
        const int stride=64*4+16, rows=32;
        var backing=System.Runtime.InteropServices.Marshal.AllocHGlobal(stride*rows);
        try{
            var raw=new byte[stride*rows];
            for(int y=0;y<rows;y++)for(int x=0;x<64;x++){
                int p=y*stride+x*4;
                raw[p]=(byte)y;raw[p+1]=(byte)x;raw[p+3]=255;
            }
            System.Runtime.InteropServices.Marshal.Copy(raw,0,backing,raw.Length);
            using var negative=new Bitmap(64,rows,-stride,PixelFormat.Format32bppArgb,
                IntPtr.Add(backing,stride*(rows-1)));
            using var positive=new Bitmap(64,rows,PixelFormat.Format32bppArgb);
            for(int y=0;y<rows;y++)for(int x=0;x<64;x++)
                positive.SetPixel(x,y,negative.GetPixel(x,y));
            var signedCache=new Desktop.DurationOcrCache();
            int signedCalls=0;
            Task<string> SignedRead(Bitmap b,System.Threading.CancellationToken t){
                signedCalls++;return Task.FromResult("3:15");
            }
            await signedCache.Read(negative,default,SignedRead);
            await signedCache.Read(positive,default,SignedRead);
            check(signedCalls==1,"Negative stride and padded rows match logical pixels");
            positive.SetPixel(0,0,Color.Magenta);
            await signedCache.Read(positive,default,SignedRead);
            check(signedCalls==2,"Changed pixel after signed stride match invalidates");
        }finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(backing);}
        foreach(bool png in new[]{false,true}){
            var shared=new Desktop.DurationOcrCache(png);
            int invoked=0;
            async Task<string> ConcurrentRead(Bitmap b,System.Threading.CancellationToken t){
                System.Threading.Interlocked.Increment(ref invoked);
                await Task.Delay(5,t);return "3:15";
            }
            async Task<string> Work(int i){
                using var b=new Bitmap(64,32);
                b.SetPixel(0,0,Color.FromArgb(255,i,0,0));
                return await shared.Read(b,default,ConcurrentRead);
            }
            var tasks=new Task<string>[32];
            for(int i=0;i<tasks.Length;i++)tasks[i]=Work(i);
            var results=await Task.WhenAll(tasks);
            var m=shared.Metrics;
            check(Array.TrueForAll(results,x=>x=="3:15") && m.Misses==invoked && m.Entries<=12 && m.Bytes<=4*1024*1024 && m.Evictions>0,"Concurrent cache bounded and consistent");
            using var b=new Bitmap(64,32);
            using var cancel=new System.Threading.CancellationTokenSource();
            bool stopped=false;
            try{await shared.Read(b,cancel.Token,(image,t)=>{cancel.Cancel();return Task.FromResult("3:15");});}
            catch(OperationCanceledException){stopped=true;}
            check(stopped,"Cancellation during OCR rejects evidence");
        }
        foreach(int concurrency in new[]{1,2,4,8,16,32}){
            var shared=new Desktop.DurationOcrCache();
            using(var seed=new Bitmap(127,63)){
                seed.SetPixel(126,62,Color.FromArgb(127,20,40,60));
                await shared.Read(seed,default,(b,t)=>Task.FromResult("3:15"));
            }
            int unexpected=0;
            long alloc=GC.GetTotalAllocatedBytes(false);
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var jobs=new Task[concurrency];
            for(int j=0;j<jobs.Length;j++)jobs[j]=Task.Run(async ()=>{
                using var b=new Bitmap(127,63);
                b.SetPixel(126,62,Color.FromArgb(127,20,40,60));
                for(int k=0;k<20;k++){
                    var caption=await shared.Read(b,default,(image,t)=>{
                        System.Threading.Interlocked.Increment(ref unexpected);
                        return Task.FromResult("3:15");
                    });
                    if(caption!="3:15")throw new InvalidOperationException("Unexpected cached text");
                }
            });
            await Task.WhenAll(jobs);
            clock.Stop();
            check(unexpected==0 && shared.Metrics.Hits==concurrency*20,"Concurrent exact hits preserve odd dimensions and alpha");
            log($"OCR_CONCURRENCY workers={concurrency} n={concurrency*20} elapsed_ms={clock.Elapsed.TotalMilliseconds:F3} allocated={GC.GetTotalAllocatedBytes(false)-alloc}");
        }
        // Re-read authoritative state at dispatch; history is never action authority.
        var generation=new Generation(1,2,3,4,5,6,7,1);
        var observation=new ContextStamp(100,115,1,1000,generation,true,1,true);
        var intent=new ContextIntent(110,1,1000,generation,115,true,true,false,false,1,1,true);
        var current=new CurrentContext(1,1000,generation,1,1,1);
        bool Fresh(ContextStamp f,ContextIntent i,CurrentContext c,long now=120,System.Threading.CancellationToken ct=default)=>
            ContextFresh(f,i,c,now,50,30,20,ct);
        check(Fresh(observation,intent,current),"Context matching authoritative generations");
        check(!Fresh(observation,intent,current,151),"Context stale frame rejected");
        check(!Fresh(observation,intent,current,109),"Context future observation rejected");
        check(!Fresh(observation,intent,current with {State=generation with {Revision=8}}),"Context matching obsolete generations rejected");
        check(!Fresh(observation,intent,current with {State=generation with {ProcessLifetime=8}}),"Context reused window identity rejected");
        check(!Fresh(observation,intent,current with {State=generation with {Focus=8}}),"Context focus invalidation");
        check(!Fresh(observation,intent,current with {State=generation with {Movement=8}}),"Context movement invalidation");
        check(!Fresh(observation,intent,current with {State=generation with {Topology=8}}),"Context topology invalidation");
        check(!Fresh(observation,intent,current with {State=generation with {Stream=8}}),"Context stream invalidation");
        check(!Fresh(observation,intent with {Clock=2},current),"Context incompatible clock");
        check(!Fresh(observation,intent with {Frequency=100},current),"Context incompatible units");
        check(!Fresh(observation with {Complete=false},intent,current),"Context incomplete capture");
        check(!Fresh(observation with {Completed=121},intent,current),"Context delayed recognition");
        check(!Fresh(observation,intent with {Tick=75},current),"Context independent utterance age");
        check(!Fresh(observation,intent with {Tick=125},current,125),"Context excessive skew");
        var zero=generation with {Stream=0};
        check(!Fresh(observation with {State=zero},intent with {State=zero},current with {State=zero}),"Context uninitialized generation");
        using(var cancelledContext=new System.Threading.CancellationTokenSource()){
            cancelledContext.Cancel();
            check(!Fresh(observation,intent,current,120,cancelledContext.Token),"Context cancelled dispatch");
        }
        check(!Fresh(observation,intent with {Final=false},current),"Context partial speech rejected");
        check(!Fresh(observation,intent with {Complete=false},current),"Context incomplete speech rejected");
        check(!Fresh(observation,intent with {Discontinuous=true},current),"Context discontinuous speech rejected");
        check(!Fresh(observation,intent with {Superseded=true},current),"Context superseded speech rejected");
        check(!Fresh(observation,intent with {Completed=121},current),"Context pending speech recognition rejected");
        check(!Fresh(observation,intent,current with {State=generation with {VisualStream=2}}),"Context independent visual restart rejected");
        check(!Fresh(observation with {Sequence=0},intent,current),"Context missing observation identity");
        check(!Fresh(observation,intent,current with {Sequence=2}),"Context obsolete observation sequence");
        check(!Fresh(observation,intent with {Utterance=0},current),"Context missing utterance identity");
        check(!Fresh(observation,intent,current with {UtteranceRevision=2}),"Context obsolete utterance revision");
        check(!Fresh(observation with {TimestampReliable=false},intent,current),"Context unreliable visual clock");
        check(!Fresh(observation,intent with {TimestampReliable=false},current),"Context unreliable audio clock");
        // Deterministic simulated dispatch boundary, no native calls.
        foreach(var changed in new[]{generation with {Focus=8},generation with {Movement=8},
            generation with {Topology=8},generation with {Revision=8},generation with {ProcessLifetime=8},
            generation with {VisualStream=2},generation with {Stream=2}}){
            var authoritative=current;
            var accepted=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var resume=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            int dispatches=0;
            var dispatch=Task.Run(async ()=>{
                accepted.SetResult(Fresh(observation,intent,System.Threading.Volatile.Read(ref authoritative)));
                await resume.Task;
                if(Fresh(observation,intent,System.Threading.Volatile.Read(ref authoritative)))dispatches++;
            });
            bool initiallyAccepted=await accepted.Task;
            System.Threading.Volatile.Write(ref authoritative,current with {State=changed});
            resume.SetResult(true);
            await dispatch;
            check(initiallyAccepted && dispatches==0,"Context concurrent invalidation before simulated dispatch");
        }
        // Synthetic incremental reconstruction: moves read from the immutable previous frame.
        int[] previous=[1,2,3,4,5,6,7,8];
        int[] expected=[1,1,2,3,9,6,7,8];
        var reconstructed=(int[])previous.Clone();
        Array.Copy(previous,0,reconstructed,1,3);
        reconstructed[4]=9;
        check(System.Linq.Enumerable.SequenceEqual(reconstructed,expected),"Incremental overlapping move before dirty update");
        // Dirty update overlapping a move destination must win.
        reconstructed[2]=10;
        check(reconstructed[2]==10 && reconstructed[3]==3 && previous[2]==3,"Incremental dirty region wins and source remains immutable");
        var rng=new Random(707);
        var reconstructionClock=System.Diagnostics.Stopwatch.StartNew();
        long reconstructionAlloc=GC.GetTotalAllocatedBytes(false);
        for(int trial=0;trial<200;trial++){
            const int w=17,h=13,bpp=4,pitch=w*bpp+12;
            var source=new byte[pitch*h];rng.NextBytes(source);
            var move=new MoveRegion(new Rectangle(rng.Next(0,10),rng.Next(0,7),7,6),new Point(rng.Next(0,10),rng.Next(0,7)));
            var patch=new DirtyRegion(new Rectangle(rng.Next(0,12),rng.Next(0,9),5,4),new byte[24*4],24);
            rng.NextBytes(patch.Pixels);
            var actual=Reconstruct(source,w,h,pitch,bpp,1,1,1,2,[move],[patch]);
            var reference=new byte[w*h*bpp];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)for(int c=0;c<bpp;c++){
                int value=source[y*pitch+x*bpp+c];
                if(new Rectangle(move.Destination,move.Source.Size).Contains(x,y))
                    value=source[(y-move.Destination.Y+move.Source.Y)*pitch+(x-move.Destination.X+move.Source.X)*bpp+c];
                if(patch.Area.Contains(x,y))value=patch.Pixels[(y-patch.Area.Y)*patch.Pitch+(x-patch.Area.X)*bpp+c];
                reference[(y*w+x)*bpp+c]=(byte)value;
            }
            check(actual!=null && System.Linq.Enumerable.SequenceEqual(actual,reference),"Randomized 2D incremental reference equality");
            check(Reconstruct(source,w,h,pitch,bpp,1,2,1,2,[move],[patch])==null,"Incremental generation change requires full frame");
            check(Reconstruct(source,w,h,pitch,bpp,1,1,1,3,[move],[patch])==null,"Incremental missing update requires full frame");
        }
        log($"RECONSTRUCTION_FIXTURE trials=200 elapsed_ms={reconstructionClock.Elapsed.TotalMilliseconds:F3} allocated={GC.GetTotalAllocatedBytes(false)-reconstructionAlloc}");
        // Caller-owned exclusive destination; never alias any source.
        foreach(var size in new[]{new Size(1920,1080),new Size(2560,1440),new Size(3840,2160)}){
            int pitchBytes=size.Width*4;
            var src=new byte[pitchBytes*size.Height];
            var dst=new byte[src.Length];
            var noMoves=Array.Empty<MoveRegion>();
            var noDirty=Array.Empty<DirtyRegion>();
            for(int warm=0;warm<3;warm++)ReconstructInto(dst,src,size.Width,size.Height,pitchBytes,4,1,1,1,2,noMoves,noDirty);
            foreach(bool reuse in new[]{false,true}){
                var samples=new double[20];
                long allocated=GC.GetAllocatedBytesForCurrentThread();
                for(int k=0;k<samples.Length;k++){
                    long t=System.Diagnostics.Stopwatch.GetTimestamp();
                    bool ok=reuse?ReconstructInto(dst,src,size.Width,size.Height,pitchBytes,4,1,1,1,2,noMoves,noDirty):
                        Reconstruct(src,size.Width,size.Height,pitchBytes,4,1,1,1,2,noMoves,noDirty)!=null;
                    samples[k]=System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                    if(!ok)throw new InvalidOperationException("Reconstruction benchmark failed");
                }
                long delta=GC.GetAllocatedBytesForCurrentThread()-allocated;
                Array.Sort(samples);
                log($"RECONSTRUCT_BENCH width={size.Width} height={size.Height} reuse={reuse} n=20 median={(samples[9]+samples[10])/2:F3} p95={samples[18]:F3} p99={samples[19]:F3} allocated={delta} copied_bytes={(long)src.Length*20}");
            }
            check(!ReconstructInto(src,src,size.Width,size.Height,pitchBytes,4,1,1,1,2,noMoves,noDirty),"Reconstruction rejects aliased destination");
            check(!ReconstructInto(dst,src,size.Width,size.Height,pitchBytes,4,1,1,long.MaxValue,long.MinValue,noMoves,noDirty),"Reconstruction rejects sequence overflow");
        }
        var permit=new DispatchPermit(current,1,2,130);
        int authorized=0;
        var attempts=new Task[32];
        var releaseAttempts=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        for(int j=0;j<attempts.Length;j++)attempts[j]=Task.Run(async ()=>{
            await releaseAttempts.Task;
            if(permit.TryConsume(current,1,2,120,default))System.Threading.Interlocked.Increment(ref authorized);
        });
        releaseAttempts.SetResult(true);
        await Task.WhenAll(attempts);
        check(authorized==1,"Dispatch permit authorizes exactly one concurrent attempt");
        check(!new DispatchPermit(current,1,2,130).TryConsume(current,1,3,120,default),"Dispatch replaced target rejected");
        check(!new DispatchPermit(current,1,2,130).TryConsume(current,1,2,131,default),"Dispatch expired permit rejected");
        check(!new DispatchPermit(current,1,2,130).TryConsume(current with {Sequence=2},1,2,120,default),"Dispatch obsolete observation rejected");
        using(var lateCancel=new System.Threading.CancellationTokenSource()){
            var pending=new DispatchPermit(current,1,2,130);
            lateCancel.Cancel();
            check(!pending.TryConsume(current,1,2,120,lateCancel.Token),"Dispatch late cancellation rejected");
        }
        var flights=new RecognitionFlights();
        var key=new RecognitionKey(1,1,new Rectangle(0,0,2,2),2,2,32,"en","fixture");
        var pixels=new byte[16];
        var recognitionRelease=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        int recognitions=0;
        Task<string> RecognizeOnce(byte[] b){System.Threading.Interlocked.Increment(ref recognitions);return recognitionRelease.Task;}
        using(var oneCancel=new System.Threading.CancellationTokenSource()){
            var first=flights.Read(key,pixels,RecognizeOnce,oneCancel.Token);
            var second=flights.Read(key,pixels,RecognizeOnce,default);
            oneCancel.Cancel();
            bool cancelled=false;
            try{await first;}catch(OperationCanceledException){cancelled=true;}
            recognitionRelease.SetResult("3:15");
            check(cancelled && await second=="3:15" && recognitions==1,"Single-flight independent consumer cancellation and one producer");
        }
        var late=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var obsolete=flights.Read(key,pixels,b=>late.Task,default);
        flights.Invalidate(2);
        late.SetResult("3:15");
        bool rejected=false;
        try{await obsolete;}catch(InvalidOperationException){rejected=true;}
        check(rejected,"Single-flight late generation result rejected");
        var nextKey=key with {Generation=2};
        bool failed=false;
        try{await flights.Read(nextKey,pixels,b=>Task.FromException<string>(new InvalidOperationException("fixture")),default);}
        catch(InvalidOperationException){failed=true;}
        check(failed && await flights.Read(nextKey,pixels,b=>Task.FromResult("3:15"),default)=="3:15","Single-flight failure does not poison retry");
        var single=new MonitorScope(1,MonitorMode.Single,["A"],["A","B"],"B");
        check(single.Allows("A",1) && !single.Allows("B",1),"Monitor single selection excludes active unauthorized display");
        var multi=new MonitorScope(2,MonitorMode.Multiple,["A","B"],["A","B","C"],"C");
        check(multi.AllowsSpan(["A","B"],2) && !multi.AllowsSpan(["A","C"],2),"Monitor spanning authorization");
        var all=new MonitorScope(3,MonitorMode.All,[],["A","B"],"A");
        check(all.AllowsSpan(["A","B"],3) && !all.Allows("C",3),"Monitor all connected only");
        var follow=new MonitorScope(4,MonitorMode.FollowActive,["A"],["A","B"],"B");
        check(!follow.Allows("A",4) && !follow.Allows("B",4),"Monitor follow cannot override restriction");
        var reconnected=new MonitorScope(5,MonitorMode.Single,["A"],["A","B"],"A");
        var removed=new MonitorScope(6,MonitorMode.Single,["A"],["B"],"B");
        check(!removed.Allows("A",6) && !reconnected.Allows("A",1) && reconnected.Allows("A",5),"Monitor topology and authorization generation invalidation");
        var unrestrictedFollow=new MonitorScope(7,MonitorMode.FollowActive,[],["A","B"],"B");
        check(unrestrictedFollow.Allows("B",7) && !unrestrictedFollow.Allows("A",7),"Monitor unrestricted active follow");
        var slots=new FrameSlots(1,16);
        using(var writer=slots.Acquire()!){
            var data=new byte[16];data[0]=42;writer.CopyFrom(data);
            using var reader=writer.Publish();
            using var retained=reader.Retain();
            reader.Dispose();reader.Dispose();
            check(slots.Acquire()==null && retained.Read(0)==42,"Frame retained consumer prevents reuse and double release");
            retained.Dispose();
            using var replacement=slots.Acquire()!;
            using var clean=replacement.Publish();
            check(clean.Read(0)==0,"Frame reused storage clears previous content");
            bool disposed=false;
            try{retained.Read(0);}catch(ObjectDisposedException){disposed=true;}
            check(disposed,"Frame released consumer cannot read reused storage");
        }
        var queuePool=new FrameSlots(3,16);
        using(var queue=new LatestFrames(single,2)){
            using var w1=queuePool.Acquire()!;
            using var f1=w1.Publish();
            using var w2=queuePool.Acquire()!;
            using var f2=w2.Publish();
            check(queue.Offer("A",1,1,f1) && queue.Offer("A",1,2,f2) && queue.Dropped==1,"Latest frame replaces pending older observation");
            check(!queue.Offer("B",1,3,f1) && !queue.Offer("A",1,1,f1),"Latest frame rejects excluded and out of order observations");
            using var latest=queue.Take("A",1);
            check(latest!=null && queue.Take("A",1)==null,"Latest frame queue transfers one pending lease");
            check(queue.Offer("A",1,3,f1),"Latest frame accepts new sequence");
            queue.ChangeScope(removed);
            check(queue.Take("A",1)==null && !queue.Offer("A",6,4,f1),"Latest frame scope change purges pending and rejects removed display");
        }
        using(var fairPool=new FrameSlots(1,16))
        using(var fairWriter=fairPool.Acquire()!){
            using var fairFrame=fairWriter.Publish();
            var fairScope=new MonitorScope(1,MonitorMode.Multiple,["A","B","C"],["A","B","C","D"],"A");
            using var fairQueue=new LatestFrames(fairScope,3);
            check(fairQueue.Offer("A",1,1,fairFrame) && fairQueue.Offer("B",1,1,fairFrame) &&
                fairQueue.Offer("C",1,1,fairFrame) && !fairQueue.Offer("D",1,1,fairFrame),"Fair queue only selected displays");
            var served=new System.Collections.Generic.List<string>();
            for(int turn=0;turn<9;turn++){
                var nextFair=fairQueue.TakeFair(1);
                if(nextFair.HasValue){
                    served.Add(nextFair.Value.Display);nextFair.Value.Lease.Dispose();
                    fairQueue.Offer(nextFair.Value.Display,1,turn+2,fairFrame);
                }
                fairQueue.Offer("A",1,100+turn,fairFrame);
            }
            check(string.Join("",served)=="ABCABCABC","Continuous display offers preserve round-robin service");
        }
        var authority=new CaptureAuthority(new MonitorScope(1,MonitorMode.Single,["A"],["A","B"],"A"),1);
        var admitted=authority.Admit("A",1,1,1,100);
        check(admitted!=null && authority.Current(admitted),"Authoritative capture admission");
        check(authority.Admit("B",1,1,1,100)==null,"Authoritative excluded display rejected");
        authority.Replace(new MonitorScope(2,MonitorMode.Single,["B"],["A","B"],"B"),2);
        check(admitted!=null && !authority.Current(admitted) && authority.Admit("A",1,1,2,101)==null,"Authoritative obsolete scope and stamp rejected");
        var freshStamp=authority.Admit("B",2,2,1,102);
        check(freshStamp!=null && authority.Current(freshStamp) && authority.Admit("B",2,2,1,103)==null,"Authoritative duplicate sequence rejected");
        bool rollback=false;
        try{authority.Replace(new MonitorScope(1,MonitorMode.All,[],["A","B"],"A"),1);}catch(InvalidOperationException){rollback=true;}
        check(rollback,"Authoritative scope rollback rejected");
        var otherAuthority=new CaptureAuthority(new MonitorScope(2,MonitorMode.Single,["B"],["A","B"],"B"),2);
        var otherStamp=otherAuthority.Admit("B",2,2,1,102);
        check(otherStamp!=null && !authority.Current(otherStamp),"Capture cross-authority stamp rejected");
        check(authority.Admit("B",2,2,2,101)==null,"Capture timestamp rollback rejected");
        var publicationAuthority=new CaptureAuthority(new MonitorScope(1,MonitorMode.Single,["A"],["A"],"A"),1);
        using(var publicationPool=new FrameSlots(2,16)){
            var older=publicationAuthority.Admit("A",1,1,1,100)!;
            var newer=publicationAuthority.Admit("A",1,1,2,101)!;
            using var oldWriter=publicationPool.Acquire()!;
            using var newWriter=publicationPool.Acquire()!;
            using var newReader=publicationAuthority.PublishAuthorized(newer,newWriter);
            check(newReader!=null && publicationAuthority.Useful(newer,101,10,default) &&
                publicationAuthority.PublishAuthorized(older,oldWriter)==null &&
                !publicationAuthority.Useful(older,101,10,default),"Late older frame cannot replace current successful publication");
        }
        var globalBudget=new FrameBudget(128L*1024*1024,64L*1024*1024);
        const long frame4k=3840L*2160*4;
        var reservationA=globalBudget.Reserve(frame4k*2,frame4k);
        var reservationB=globalBudget.Reserve(frame4k*2,frame4k);
        check(reservationA!=null && reservationB!=null && globalBudget.Reserve(frame4k,0)==null,"Global frame budget across displays");
        check(globalBudget.Used==(frame4k*4,frame4k*2),"Global frame budget retains active resources");
        if(reservationA!=null)await Task.WhenAll(Task.Run(reservationA.Dispose),Task.Run(reservationA.Dispose));
        check(globalBudget.Used==(frame4k*2,frame4k),"Global frame budget exactly once concurrent release");
        reservationB?.Dispose();
        check(globalBudget.Used==(0L,0L),"Global frame budget fully recovered");
        var newerStamp=authority.Admit("B",2,2,2,104);
        check(freshStamp!=null && newerStamp!=null && authority.Authorized(freshStamp) && !authority.Current(freshStamp),"Capture authorization distinct from latest sequence");
        authority.Replace(new MonitorScope(3,MonitorMode.Single,["A"],["A","B"],"A"),3);
        check(newerStamp!=null && !authority.Authorized(newerStamp),"Capture revocation rejects historical authorization");
        var physicalBudget=new FrameBudget(64,0);
        using(var budgetedPool=new FrameSlots(2,32,physicalBudget)){
            using var writer=budgetedPool.Acquire()!;
            writer.CopyFrom(new byte[32]);
            using var reader=writer.Publish();
            using var retained=reader.Retain();
            budgetedPool.Dispose();
            check(physicalBudget.Used==(64L,0L) && budgetedPool.Acquire()==null,"Retired frame pool retains physical reservation while readers live");
            reader.Dispose();
            check(physicalBudget.Used==(64L,0L),"Retained reader prevents budget release");
            retained.Dispose();
            check(physicalBudget.Used==(0L,0L),"Last reader retires frame buffers and reservation");
        }
        bool exhaustedPool=false;
        try{using var impossible=new FrameSlots(3,32,physicalBudget);}catch(InvalidOperationException){exhaustedPool=true;}
        check(exhaustedPool && physicalBudget.Used==(0L,0L),"Frame pool rejects allocation before exceeding global budget");
        var sourceAuthority=new CaptureAuthority(new MonitorScope(1,MonitorMode.Single,["A"],["A","B"],"A"),1);
        var sourceBudget=new FrameBudget(64,0);
        using(var allowedSource=new AuthorizedSource(sourceAuthority,"A",1,1,sourceBudget,16))
        using(var excludedSource=new AuthorizedSource(sourceAuthority,"B",1,1,sourceBudget,16)){
            int acquisitions=0;
            bool AcquireFixture(string display,Span<byte> destination){acquisitions++;destination.Fill(42);return true;}
            check(excludedSource.Capture(1,100,AcquireFixture)==null && acquisitions==0,"Excluded source never invokes acquisition");
            using var ownedObservation=allowedSource.Capture(1,100,AcquireFixture);
            check(ownedObservation!=null && ownedObservation.Display=="A" && ownedObservation.Read(15)==42 && acquisitions==1,"Source bound observation published");
            var regionFixture=new byte[8];
            check(ownedObservation!=null && ownedObservation.CopyUseful(4,regionFixture,100,10,default) &&
                Array.TrueForAll(regionFixture,x=>x==42),"Authorized bounded region copy");
            check(ownedObservation!=null && !ownedObservation.CopyUseful(12,regionFixture,100,10,default) &&
                Array.TrueForAll(regionFixture,x=>x==0),"Out-of-bounds region fails closed");
            check(ownedObservation!=null && ownedObservation.AcceptResult(100,10,default) && !ownedObservation.AcceptResult(111,10,default),"Recognition result freshness and expiry");
            using var failedNewer=allowedSource.Capture(2,101,(d,dst)=>false);
            check(failedNewer==null && ownedObservation!=null && ownedObservation.AcceptResult(101,10,default),
                "Failed newer capture does not invalidate last published observation");
            using(var regionCancel=new System.Threading.CancellationTokenSource()){
                regionCancel.Cancel();
                check(ownedObservation!=null && !ownedObservation.AcceptResult(101,10,regionCancel.Token),"Cancelled recognition result rejected");
            }
            using var revokedDuringCopy=allowedSource.Capture(3,102,(d,destination)=>{
                sourceAuthority.Replace(new MonitorScope(2,MonitorMode.Single,["B"],["A","B"],"B"),2);
                destination.Fill(17);return true;
            });
            check(revokedDuringCopy==null && ownedObservation!=null && !ownedObservation.Authorized,"Revocation during acquisition prevents publication");
            bool revokedRead=false;
            try{ownedObservation!.Read(0);}catch(InvalidOperationException){revokedRead=true;}
            check(revokedRead,"Revoked observation read is fenced by authority");
            Array.Fill(regionFixture,(byte)255);
            check(ownedObservation!=null && !ownedObservation.CopyUseful(0,regionFixture,101,10,default) &&
                Array.TrueForAll(regionFixture,x=>x==0) && !ownedObservation.AcceptResult(101,10,default),
                "Revoked bulk read clears destination and rejects late result");
            check(allowedSource.Capture(4,103,AcquireFixture)==null && acquisitions==1,"Revoked source cannot acquire again");
        }
        check(sourceBudget.Used==(0L,0L),"Source frame ownership fully retired");
        var sessionAuthority=new CaptureAuthority(new MonitorScope(1,MonitorMode.Single,["A"],["A"],"A"),1);
        var sessionBudget=new FrameBudget(32,0);
        using(var sessionSource=new AuthorizedSource(sessionAuthority,"A",1,1,sessionBudget,16)){
            using var sessionObservation=sessionSource.Capture(1,100,(d,dst)=>{dst.Fill(8);return true;});
            sessionSource.Dispose();
            var sessionRegion=new byte[8];Array.Fill(sessionRegion,(byte)255);
            check(sessionObservation!=null && !sessionObservation.Authorized &&
                !sessionObservation.CopyUseful(0,sessionRegion,100,10,default) && !sessionObservation.AcceptResult(100,10,default) &&
                Array.TrueForAll(sessionRegion,x=>x==0) && sessionBudget.Used==(32L,0L),
                "Retired session denies region and late result while reader owns reservation");
            sessionObservation?.Dispose();
            check(sessionBudget.Used==(0L,0L),"Retired session releases logical reservation after reader");
        }

        // Replay exact, bounded synthetic observations; no pixel similarity or action authority.
        foreach(int rate in new[]{0,1,25,100}){
            var replayAuthority=new CaptureAuthority(new MonitorScope(1,MonitorMode.Single,["A"],["A"],"A"),1);
            var replayBudget=new FrameBudget(1024,0);
            using(var replay=new AuthorizedSource(replayAuthority,"A",1,1,replayBudget,16,true)){
                byte value=0;int recognitionRuns=1,avoided=0;
                var cached=replay.Capture(1,1,(d,dst)=>{dst.Fill(value);return true;});
                if(cached==null)throw new InvalidOperationException("Replay initial publication");
                try{
                    for(int i=1;i<=100;i++){
                        bool changed=(i*rate/100)!=((i-1)*rate/100);
                        if(changed)value++;
                        var incoming=replay.Capture(i+1,i+1,(d,dst)=>{dst.Fill(value);return true;});
                        if(incoming==null)throw new InvalidOperationException("Replay publication");
                        if(cached.AcceptResult(i+1,1000,default))throw new InvalidOperationException("Semantic reuse authorized strict stale publication");
                        bool reused=cached.AcceptSemanticResult(i+1,0,default);
                        if(reused==changed)throw new InvalidOperationException("Exact semantic replay acceptance mismatch");
                        if(reused){avoided++;incoming.Dispose();}
                        else{recognitionRuns++;cached.Dispose();cached=incoming;}
                    }
                    check(recognitionRuns==rate+1 && avoided==100-rate,"Exact semantic replay rate "+rate);
                    log($"SEMANTIC_REPLAY change_percent={rate} publications=101 recognition_admissions={recognitionRuns} exact_reuse={avoided} synthetic=true");
                    check(!cached.AcceptSemanticResult(102,0,default),"Semantic current publication expires");
                    replayAuthority.Replace(new MonitorScope(2,MonitorMode.Single,["A"],["A"],"A"),2);
                    check(!cached.AcceptSemanticResult(101,1000,default),"Semantic reuse rejects revoked topology");
                }finally{cached.Dispose();}
            }
            check(replayBudget.Used==(0L,0L),"Semantic replay logical ownership retired");
        }
        var semanticAuthority=new CaptureAuthority(new MonitorScope(1,MonitorMode.Single,["A"],["A"],"A"),1);
        var semanticBudget=new FrameBudget(1024,0);
        using(var oldSemantic=new AuthorizedSource(semanticAuthority,"A",1,1,semanticBudget,16,true)){
            using var oldContent=oldSemantic.Capture(1,1,(d,dst)=>{dst.Fill(7);return true;});
            using var newSemantic=new AuthorizedSource(semanticAuthority,"A",1,1,semanticBudget,16,true);
            check(oldContent!=null && !oldContent.Authorized && !oldContent.AcceptResult(1,10,default) &&
                !oldContent.AcceptSemanticResult(1,10,default) && oldSemantic.Capture(2,2,(d,dst)=>throw new Exception("Obsolete session called"))==null,
                "Replacement enrollment fences old session before any new publication");
            using var replacement=newSemantic.Capture(2,2,(d,dst)=>{dst.Fill(7);return true;});
            check(oldContent!=null && replacement!=null && !oldContent.AcceptSemanticResult(2,10,default) &&
                replacement.AcceptSemanticResult(2,10,default),"Identical content from a different published session cannot reuse recognition");
        }
        var deniedSemanticBudget=new FrameBudget(160,0);
        using(var deniedSemantic=new AuthorizedSource(semanticAuthority,"A",1,1,deniedSemanticBudget,16,true)){
            bool deniedAllocation=false;
            try{deniedSemantic.Capture(3,3,(d,dst)=>throw new Exception("Admission must precede provider"));}
            catch(InvalidOperationException){deniedAllocation=true;}
            check(deniedAllocation && deniedSemanticBudget.Used==(0L,0L),"Semantic snapshot plus pool admission failure rolls back");
        }

        var generationAuthority=new CaptureAuthority(new MonitorScope(1,MonitorMode.Single,["A"],["A"],"A"),1);
        var generationBudget=new FrameBudget(1024,0);
        using(var generationSource=new AuthorizedSource(generationAuthority,"A",1,1,generationBudget,16,true)){
            using var first=generationSource.Capture(1,1,(d,dst)=>{dst.Fill(7);return true;});
            using(var different=generationSource.Capture(2,2,(d,dst)=>{dst.Fill(8);return true;})){
                check(different!=null && first!=null && !first.AcceptSemanticResult(2,10,default),"Changed content invalidates pending old recognition");
            }
            using(var returned=generationSource.Capture(3,3,(d,dst)=>{dst.Fill(7);return true;})){
                check(returned!=null && first!=null && !first.AcceptSemanticResult(3,10,default) &&
                    returned.AcceptSemanticResult(3,10,default),"ABA content cannot revive obsolete recognition generation");
                generationSource.AdvanceRecognitionConfiguration(2);
                check(returned!=null && !returned.AcceptSemanticResult(3,10,default) && !returned.AcceptResult(3,10,default),
                    "Recognition configuration evolution invalidates old result before publication");
            }
            using(var cts=new System.Threading.CancellationTokenSource()){
                using var cancelledWrite=generationSource.Capture(4,4,(d,dst)=>{cts.Cancel();dst.Fill(9);return true;},cts.Token);
                check(cancelledWrite==null,"Provider write after cancellation cannot publish");
            }
            using(var changedConfig=generationSource.Capture(5,5,(d,dst)=>{generationSource.AdvanceRecognitionConfiguration(3);dst.Fill(10);return true;})){
                check(changedConfig==null,"Configuration change during provider fill prevents publication");
            }
            using var fresh=generationSource.Capture(long.MaxValue,6,(d,dst)=>{dst.Fill(7);return true;});
            check(fresh!=null && fresh.AcceptSemanticResult(6,10,default) &&
                generationSource.Capture(1,7,(d,dst)=>throw new Exception("Sequence rollover admitted"))==null,
                "Sequence exhaustion requires new enrolled session; no rollover");
        }
        check(generationBudget.Used==(0L,0L),"Generation fixtures release logical ownership");
        var replacementAuthority=new CaptureAuthority(new MonitorScope(1,MonitorMode.Single,["A"],["A"],"A"),1);
        var replacementBudget=new FrameBudget(1024,0);
        using(var oldProducer=new AuthorizedSource(replacementAuthority,"A",1,1,replacementBudget,16,true)){
            using var retained=oldProducer.Capture(1,1,(d,dst)=>{dst.Fill(6);return true;});
            var started=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var resumeOld=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var pendingOld=Task.Run(()=>oldProducer.Capture(2,2,(d,dst)=>{
                started.SetResult(true);resumeOld.Task.GetAwaiter().GetResult();dst.Fill(7);return true;
            }));
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            using var newProducer=new AuthorizedSource(replacementAuthority,"A",1,1,replacementBudget,16,true);
            try{
                check(retained!=null && !retained.Authorized && replacementBudget.Used.Cpu>0,
                    "Session replacement revokes old reader while resources remain charged");
                using var latest=newProducer.Capture(1,3,(d,dst)=>{dst.Fill(6);return true;});
                check(latest!=null && latest.AcceptSemanticResult(3,10,default),"New session starts its own sequence");
                oldProducer.Dispose();
                check(latest!=null && latest.AcceptResult(3,10,default),"Old retirement cannot revoke replacement source");
            }finally{resumeOld.TrySetResult(true);}
            using var retiredProviderResult=await pendingOld.WaitAsync(TimeSpan.FromSeconds(5));
            check(retiredProviderResult==null && oldProducer.Capture(3,4,(d,dst)=>throw new Exception("Retired source restarted"))==null,
                "Replaced blocked producer cannot publish or reacquire");
        }
        check(replacementBudget.Used==(0L,0L),"Replacement producer reservations retire after reader and writer return");
        var retirementAuthority=new CaptureAuthority(new MonitorScope(1,MonitorMode.Single,["A"],["A","B"],"A"),1);
        var retirementBudget=new FrameBudget(32,0);
        using(var denied=new AuthorizedSource(retirementAuthority,"B",1,1,retirementBudget,16)){
            check(denied.Capture(1,100,(d,destination)=>throw new Exception("Excluded provider"))==null && retirementBudget.Used==(0L,0L),"Excluded source allocates no frame pool");
        }
        using(var stalledSource=new AuthorizedSource(retirementAuthority,"A",1,1,retirementBudget,16)){
            var entered=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var resumeProvider=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var pendingCapture=Task.Run(()=>stalledSource.Capture(1,100,(d,destination)=>{
                entered.SetResult(true);resumeProvider.Task.GetAwaiter().GetResult();destination.Fill(9);return true;
            }));
            await entered.Task;
            try{
                await Task.Run(stalledSource.Dispose).WaitAsync(TimeSpan.FromSeconds(5));
                check(retirementBudget.Used==(32L,0L),"Stalled provider retirement retains physical reservation");
            }finally{resumeProvider.TrySetResult(true);}
            using var lateObservation=await pendingCapture;
            check(lateObservation==null && retirementBudget.Used==(0L,0L),"Retired provider cannot publish and releases on physical return");
        }
        var directAuthority=new CaptureAuthority(new MonitorScope(1,MonitorMode.Single,["A"],["A"],"A"),1);
        var directBudget=new FrameBudget(32,0);
        using(var directSource=new AuthorizedSource(directAuthority,"A",1,1,directBudget,16)){
            using var rejectedFrame=directSource.Capture(1,100,(d,dst)=>{dst.Fill(255);return false;});
            check(rejectedFrame==null,"Failed direct provider never publishes partial frame");
            bool providerFailed=false;
            try{directSource.Capture(2,101,(d,dst)=>{dst.Fill(99);throw new InvalidOperationException("fixture");});}
            catch(InvalidOperationException){providerFailed=true;}
            using var recovered=directSource.Capture(3,102,(d,dst)=>{dst[0]=7;return true;});
            check(providerFailed && recovered!=null && recovered.Read(0)==7 && recovered.Read(15)==0,"Provider failure recovery clears prior sensitive pixels");
            recovered?.Dispose();
            using var reentrant=directSource.Capture(4,103,(d,dst)=>{directSource.Dispose();dst.Fill(5);return true;});
            check(reentrant==null && directBudget.Used==(0L,0L),"Reentrant source retirement rejects publication and recovers budget");
        }
        check(PlanTransfer(true,1,1,true,true,false)==PerceptionTransfer.CudaLocal,"GPU same adapter CUDA candidate");
        check(PlanTransfer(true,1,1,true,false,false)==PerceptionTransfer.D3DLocal,"GPU vendor-neutral local candidate");
        check(PlanTransfer(true,1,2,true,true,false)==PerceptionTransfer.CpuRegion,"GPU hybrid adapter fallback");
        check(PlanTransfer(true,1,2,true,true,true)==PerceptionTransfer.CrossAdapter,"GPU explicit cross-adapter candidate");
        bool deniedGpu=false;
        try{PlanTransfer(false,1,1,true,true,true);}catch(InvalidOperationException){deniedGpu=true;}
        check(deniedGpu,"GPU unauthorized display cannot select transfer");
        foreach(var size in new[]{new Size(1920,1080),new Size(2560,1440),new Size(3840,2160)}){
            long full=RegionBytes(size.Width,size.Height,4,new Rectangle(0,0,size.Width,size.Height));
            long crop=RegionBytes(size.Width,size.Height,4,new Rectangle(0,0,320,180));
            check(full==(long)size.Width*size.Height*4 && crop==230400,"GPU theoretical region payload");
            log($"GPU_TRANSFER_MODEL width={size.Width} height={size.Height} full_bytes={full} crop_bytes={crop} theoretical_only=true");
        }
        check(AdapterAbiValid(),"DXGI adapter description ABI");
        check(OutputAbiValid(),"DXGI output description ABI");
        var mappedOutput=new OutputIdentity(1,101,0,"DISPLAY-A",new IntPtr(1),1920,1080,1,true);
        check(OutputMatches(mappedOutput,mappedOutput,1,true),"DXGI snapshot output identity matches");
        check(!OutputMatches(mappedOutput,mappedOutput,1,false),"DXGI discovery confers no authorization");
        check(!OutputMatches(mappedOutput,mappedOutput with {Adapter=102},1,true),"DXGI hybrid adapter mismatch");
        check(!OutputMatches(mappedOutput,mappedOutput with {Monitor=new IntPtr(2)},1,true),"DXGI monitor replacement mismatch");
        check(!OutputMatches(mappedOutput,mappedOutput with {Rotation=2},1,true),"DXGI output rotation mismatch");
        check(!OutputMatches(mappedOutput,mappedOutput with {Attached=false},1,true),"DXGI disconnected output mismatch");
        check(!OutputMatches(mappedOutput,mappedOutput,2,true),"DXGI obsolete topology mismatch");
        // Opt-in diagnostic only; topology metadata, never acquire desktop pixels.
        if(Environment.GetEnvironmentVariable("GODVIEW_P007_DXGI_DISCOVERY")=="1")
            check(DiscoverAdapters(log)>0,"Native DXGI adapter discovery");
        check(TextureAbiValid(),"Native D3D11 texture ABI");
        // Deterministic ownership fault model: fake pointers are never passed to native code.
        var partial=new NativeOwnership{Factory=new IntPtr(1),Adapter=new IntPtr(2),Device=new IntPtr(3),Context=new IntPtr(4)};
        var releaseOrder=new System.Collections.Generic.List<long>();
        int ReleaseFixture(IntPtr ptr){releaseOrder.Add(ptr.ToInt64());return 0;}
        check(partial.TryRetire(ReleaseFixture,out _) && releaseOrder.Count==4 &&
            releaseOrder[0]==4 && releaseOrder[3]==1 && partial.Device==IntPtr.Zero,"D3D11 partial device and stale factory ownership retires");
        var unresolved=new NativeOwnership{Device=new IntPtr(1),Source=new IntPtr(2),Query=new IntPtr(3)};
        unresolved.Advance(NativePhase.Initializing,NativePhase.Ready);
        releaseOrder.Clear();
        check(!unresolved.Pending,"D3D11 allocation-ready has no submitted GPU work");
        unresolved.Advance(NativePhase.Ready,NativePhase.UploadInFlight);
        check(!unresolved.TryRetire(ReleaseFixture,out _) && releaseOrder.Count==0,"D3D11 uncertain upload call quarantined");
        unresolved.Advance(NativePhase.UploadInFlight,NativePhase.UploadPending);
        check(!unresolved.TryRetire(ReleaseFixture,out _),"D3D11 returned upload still pending");
        unresolved.BeginCopy();
        check(!unresolved.TryRetire(ReleaseFixture,out _),"D3D11 uncertain copy quarantined");
        unresolved.Advance(NativePhase.CopyInFlight,NativePhase.CopySubmitted);
        check(!unresolved.TryRetire(ReleaseFixture,out _),"D3D11 submitted copy quarantined");
        unresolved.BeginQuery(unresolved.Query);
        check(!unresolved.TryRetire(ReleaseFixture,out _),"D3D11 uncertain query quarantined");
        unresolved.Advance(NativePhase.QueryInFlight,NativePhase.QueryPending);
        bool wrongQuery=false;
        try{unresolved.CompleteQuery(new IntPtr(4));}catch(InvalidOperationException){wrongQuery=true;}
        check(wrongQuery && !unresolved.TryRetire(ReleaseFixture,out _),"D3D11 wrong query cannot establish completion");
        unresolved.CompleteQuery(unresolved.Query);
        check(!unresolved.Pending,"D3D11 event completed before map");
        unresolved.BeginMap();
        check(!unresolved.TryRetire(ReleaseFixture,out _),"D3D11 uncertain map quarantined");
        unresolved.Advance(NativePhase.MapInFlight,NativePhase.Mapped);
        check(!unresolved.TryRetire(ReleaseFixture,out _),"D3D11 mapped resource quarantined until unmap returns");
        unresolved.Advance(NativePhase.Mapped,NativePhase.Unmapped);
        check(unresolved.TryRetire(ReleaseFixture,out _) && releaseOrder.Count==3,"D3D11 completed ownership retires");
        var failureBudget=new FrameBudget(64,0);
        bool repeatSafe=true;
        for(int failedInit=0;failedInit<32;failedInit++){
            var failureLease=failureBudget.Reserve(64,0);
            var failedOwner=new NativeOwnership{Device=new IntPtr(1),Source=new IntPtr(2)};
            repeatSafe &= failureLease!=null && failedOwner.TryRetire(ReleaseFixture,out _);
            failureLease?.Dispose();
            repeatSafe &= failureBudget.Used==(0L,0L);
        }
        check(repeatSafe,"D3D11 repeated safe allocation failure does not exhaust logical reservation");
        var pressureLease=failureBudget.Reserve(64,0);
        var pressureOwner=new NativeOwnership{Device=new IntPtr(1),Source=new IntPtr(2)};
        pressureOwner.Advance(NativePhase.Initializing,NativePhase.Ready);
        pressureOwner.Advance(NativePhase.Ready,NativePhase.UploadInFlight);
        check(pressureLease!=null && !pressureOwner.TryRetire(ReleaseFixture,out _) && failureBudget.Reserve(1,0)==null,
            "D3D11 uncertain upload keeps admission charged under pressure");
        // Fake fixture can explicitly simulate proof; no native work occurred.
        pressureOwner.Advance(NativePhase.UploadInFlight,NativePhase.UploadPending);
        pressureOwner.BeginCopy();pressureOwner.Advance(NativePhase.CopyInFlight,NativePhase.CopySubmitted);
        pressureOwner.BeginMap();pressureOwner.Advance(NativePhase.MapInFlight,NativePhase.Mapped);
        pressureOwner.Advance(NativePhase.Mapped,NativePhase.Unmapped);
        check(pressureOwner.TryRetire(ReleaseFixture,out _),"D3D11 pressure fixture resolved");pressureLease?.Dispose();
        var ambiguous=new NativeOwnership{Device=new IntPtr(1),Context=new IntPtr(2),Query=new IntPtr(3)};
        int releaseCalls=0;
        int FailingRelease(IntPtr ptr){releaseCalls++;if(ptr==new IntPtr(2))throw new InvalidOperationException("fixture");return 0;}
        check(!ambiguous.TryRetire(FailingRelease,out var releaseFailure) && releaseFailure!=null && ambiguous.ReleaseUncertain &&
            ambiguous.Query==IntPtr.Zero && ambiguous.Context!=IntPtr.Zero && ambiguous.Device!=IntPtr.Zero,
            "D3D11 ambiguous release preserves unresolved refs");
        check(!ambiguous.TryRetire(FailingRelease,out _) && releaseCalls==2,"D3D11 ambiguous Release is never retried");
        int queryAttempts=0;
        check(AwaitEvent(()=>++queryAttempts<3?(1,0):(0,1),()=>false,()=>{},default)==3,"D3D11 event S_FALSE then completion");
        bool queryTimeout=false;
        queryAttempts=0;
        try{AwaitEvent(()=>{queryAttempts++;return(1,0);},()=>queryAttempts>=3,()=>{},default);}catch(TimeoutException){queryTimeout=true;}
        check(queryTimeout && queryAttempts==3,"D3D11 event deadline bounds returned polls");
        using(var queryCancel=new System.Threading.CancellationTokenSource()){
            bool queryCancelled=false;
            try{AwaitEvent(()=>{queryCancel.Cancel();return(1,0);},()=>false,()=>{},queryCancel.Token);}
            catch(OperationCanceledException){queryCancelled=true;}
            check(queryCancelled,"D3D11 event cancellation before subsequent poll");
        }
        bool queryDeviceLost=false;
        try{AwaitEvent(()=>(unchecked((int)0x887A0005),0),()=>false,()=>{},default);}
        catch(Exception e) when(e.HResult==unchecked((int)0x887A0005)){queryDeviceLost=true;}
        check(queryDeviceLost,"D3D11 event device removal is not completion");
        if(Environment.GetEnvironmentVariable("GODVIEW_P007_SYNTHETIC_D3D11")=="1"){
            SyntheticTextureBenchmark(log,default);
            check(true,"Native D3D11 synthetic texture crop and staging pixels");
            SyntheticComputeBenchmark(log,default);
            check(true,"Native WARP compute crop resize grayscale and exact staging pixels");
            SyntheticChangeBenchmark(log,default);
            check(true,"Native WARP exact tile change detection and staging map");
            NativeMetadataReplay(log,default);
            check(true,"Native WARP move dirty reconstruction and bounded fallback");
        }
        var gpuCaps=new TransferCapabilities(1,1,1,true,true,true,true,true,false,false,true,false,4096);
        check(ChooseTransfer(gpuCaps,1,4096)==PerceptionTransfer.D3DLocal,"GPU capability local D3D");
        check(ChooseTransfer(gpuCaps with {CudaRegistered=true},1,4096)==PerceptionTransfer.CudaLocal,"GPU verified CUDA registration");
        check(ChooseTransfer(gpuCaps with {LocalDeviceCompatible=false,CudaRegistered=true},1,4096)==PerceptionTransfer.CpuRegion,"GPU equal adapter insufficient");
        check(ChooseTransfer(gpuCaps with {InferenceAdapter=2,Shareable=true,CrossAdapterVerified=true},1,4096)==PerceptionTransfer.CrossAdapter,"GPU verified cross adapter");
        check(ChooseTransfer(gpuCaps with {SynchronizationVerified=false},1,4096)==PerceptionTransfer.CpuRegion,"GPU synchronization fallback");
        check(ChooseTransfer(gpuCaps,2,4096)==null,"GPU obsolete topology denied");
        check(ChooseTransfer(gpuCaps with {DeviceHealthy=false},1,4096)==null,"GPU device loss denied");
        check(ChooseTransfer(gpuCaps with {Authorized=false},1,4096)==null,"GPU unauthorized denied");
        check(ChooseTransfer(gpuCaps,1,4097)==null,"GPU budget denied");
        check(ChooseTransfer(gpuCaps with {FormatSupported=false},1,4096)==null,"GPU unsupported format denied");
        int seconds = Desktop.RequestedLength("Play the 3:15 video");
        check(seconds == 195, "Printed duration fixture reaches the duration route");
        check(Desktop.ReconcileDuration(0,1)==-2, "Cross-method competing cards");
        check(Desktop.ReconcileDuration(0,0)==0, "Cross-method agreement");
        check(Desktop.ReconcileDuration(-1,-1)==-1, "No duration evidence");
        check(Desktop.ReconcileDuration(0,-3)==-3, "Unavailable OCR fails closed");
        check(Desktop.ReconcileDuration(-1,-3)==-3, "Unavailable OCR without accessible evidence");
        check(Desktop.ReconcileDuration(0,-2)==-2, "Printed ambiguity");
        check(Desktop.ReconcileDuration(-2,0)==-2, "Accessible ambiguity");
        check(Desktop.ReconcileDuration(-1,1)==1, "Printed-only evidence");
        check(Desktop.ReconcileDuration(1,-1)==-2, "Accessible match contradicted by completed OCR");
        check(Desktop.ReconcileDuration(-3,1)==1, "Complete OCR resolves missing accessibility evidence");
        check(await Desktop.PrintedDuration("",new Rectangle(),new System.Windows.Rect[13],seconds,default)==-3, "Unsupported crop count is unavailable");
        if (Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages() == null)
        {
            log("SKIP Printed duration OCR: no Windows OCR language installed");
            return;
        }
        await OcrPreprocessingReplay(log);
        await ExpandedOcrReplay(log);
        await RecognitionWorkloadReplay(check,log);
        await AllLaneStallReplay(check,log);
        // Same production crop/OCR path, same immutable synthetic frames.
        using(var stable=new Bitmap(340,190))
        using(var changed=new Bitmap(340,190)){
            using(var g=Graphics.FromImage(stable))
            using(var font=new Font("Arial",32,FontStyle.Bold,GraphicsUnit.Pixel)){
                g.Clear(Color.White);g.DrawString("3:15",font,Brushes.Black,225,120);
            }
            using(var g=Graphics.FromImage(changed))g.DrawImageUnscaled(stable,0,0);
            changed.SetPixel(0,0,Color.Red);
            string Encode(Bitmap b){
                using var m=new MemoryStream();b.Save(m,ImageFormat.Png);
                return Convert.ToBase64String(m.ToArray());
            }
            string first=Encode(stable),second=Encode(changed);
            var area=new Rectangle(0,0,340,190);
            System.Windows.Rect[] boxes=[new(0,0,340,190)];
            var random=new Random(707);
            foreach(bool dynamic in new[]{false,true}){
                var samples=new System.Collections.Generic.Dictionary<string,System.Collections.Generic.List<double>>();
                foreach(string mode in new[]{"none","png","legacy","pixels"})samples[mode]=new();
                for(int block=0;block<5;block++){
                    var modes=new[]{"none","png","legacy","pixels"};
                    random.Shuffle(modes.AsSpan());
                    foreach(string mode in modes){
                        var c=mode=="none"?null:new Desktop.DurationOcrCache(mode=="png",mode=="legacy");
                        await Desktop.PrintedDuration(first,area,boxes,seconds,default,c);
                        using var process=System.Diagnostics.Process.GetCurrentProcess();
                        var cpu=process.TotalProcessorTime;
                        long alloc=GC.GetTotalAllocatedBytes(false);
                        for(int i=0;i<20;i++){
                            var clock=System.Diagnostics.Stopwatch.StartNew();
                            int result=await Desktop.PrintedDuration(dynamic && i%2==1?second:first,area,boxes,seconds,default,c);
                            samples[mode].Add(clock.Elapsed.TotalMilliseconds);
                            check(result==0,"Benchmark preserves duration recognition");
                        }
                        if(c!=null){var m=c.Metrics;log($"OCR_CACHE mode={mode} changing={dynamic} block={block} hits={m.Hits} misses={m.Misses} evictions={m.Evictions} bytes={m.Bytes} entries={m.Entries} includes_warmup=true");}
                        process.Refresh();
                        log($"OCR_BENCH_RESOURCE mode={mode} changing={dynamic} block={block} cpu_ms={(process.TotalProcessorTime-cpu).TotalMilliseconds:F3} allocated={GC.GetTotalAllocatedBytes(false)-alloc} private={process.PrivateMemorySize64} working={process.WorkingSet64} handles={process.HandleCount}");
                    }
                }
                foreach(var pair in samples){
                    pair.Value.Sort();
                    double Q(double p)=>pair.Value[(int)Math.Ceiling(p*pair.Value.Count)-1];
                    log($"OCR_BENCH mode={pair.Key} changing={dynamic} n={pair.Value.Count} median={Q(.5):F3} p95={Q(.95):F3} p99={Q(.99):F3}");
                }
            }
        }
        async Task<int> Match(string left, string right)
        {
            using var image = new Bitmap(680, 190);
            using (var g = Graphics.FromImage(image))
            using (var font = new Font("Arial", 32, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                g.Clear(Color.White);
                g.DrawString(left.Replace("|", "\n"), font, Brushes.Black, left.Contains("|")?40:225, left.Contains("|")?35:120);
                g.DrawString(right.Replace("|", "\n"), font, Brushes.Black, right.Contains("|")?380:565, right.Contains("|")?35:120);
            }
            using var data = new MemoryStream();
            image.Save(data, ImageFormat.Png);
            return await Desktop.PrintedDuration(Convert.ToBase64String(data.ToArray()),
                new Rectangle(-680, 30, 680, 190),
                [new(-680, 30, 340, 190), new(-340, 30, 340, 190)], seconds, default);
        }
        check(Desktop.ReconcileDuration(0,await Match("7:42", "3:15")) == -2, "Actual OCR conflicts with accessible first card");
        check(await Match("3:15", "") == -3, "Unreadable competing card blocks selection");
        check(await Match("", "3:15") == -3, "Unreadable preceding card blocks selection");
        check(await Match("3:15", "7:42") == 0, "Printed duration on first card");
        check(await Match("7:42", "3:15") == 1, "Printed duration moved to second card");
        check(await Match("3:15", "3:15") == -2, "Duplicate printed durations ambiguous");
        check(await Match("5:20", "7:42") == -1, "Missing printed duration");
        var competing=await Match("3:15", "3:15|7:42");
        log($"Conflicting timestamps, competing card: {competing}");
        check(competing == -2, "Conflicting timestamps on competing card must abstain");
        var conflicting=await Match("3:15|7:42", "5:20");
        log($"Conflicting timestamps, single card: {conflicting}");
        check(conflicting == -2, "Requested duration among conflicting timestamps must abstain");
    }
}
