// Isolated experiment. All calls serialized by this gate; native operations outside lock.
internal sealed class CaptureRetirement
{
    internal enum Phase { Idle, Initializing, Recording, Requested, Stopping, Cleaning, Quarantined, Retired, Completed }
    internal enum End { Duration, Cancel, Stop, DeviceFault, Dispose, InitFault }
    internal readonly record struct Ticket(long Generation, Guid Resource);
    internal readonly record struct Outcome(End Requested, bool Success, bool Fault, bool Retired, long Frames);
    readonly object gate=new();
    Phase phase;
    Ticket ticket;
    End requested;
    long frames,expected,tolerance;
    int rate;
    bool fault,disposed;
    internal Ticket Begin(int sampleRate,long expectedFrames,long toleranceFrames)
    {
        lock(gate){
            if(disposed || (phase!=Phase.Idle && phase!=Phase.Completed))throw new InvalidOperationException("Resource not retired");
            if(sampleRate<=0 || expectedFrames<=0 || toleranceFrames<0 || toleranceFrames>=expectedFrames)throw new ArgumentException("Capture format/duration");
            ticket=new(checked(ticket.Generation+1),Guid.NewGuid());
            rate=sampleRate;expected=expectedFrames;tolerance=toleranceFrames;frames=0;fault=false;phase=Phase.Initializing;
            return ticket;
        }
    }
    internal bool Started(Ticket t){lock(gate){if(t!=ticket || phase!=Phase.Initializing)return false;phase=Phase.Recording;return true;}}
    internal bool Packet(Ticket t,int count,int sampleRate,bool contiguous){
        lock(gate){
            if(t!=ticket || phase!=Phase.Recording)return false;
            if(count<=0 || sampleRate!=rate || !contiguous || frames>long.MaxValue-count){fault=true;return false;}
            frames+=count;return true;
        }
    }
    internal bool Request(Ticket t,End reason){
        lock(gate){
            if(t!=ticket || phase==Phase.Idle || phase==Phase.Completed || phase==Phase.Retired)return false;
            if(reason==End.DeviceFault || reason==End.InitFault)fault=true;
            if(phase!=Phase.Initializing && phase!=Phase.Recording)return false;
            if(reason==End.Duration && phase!=Phase.Recording)return false;
            requested=reason;phase=Phase.Requested;return true;
        }
    }
    internal bool OwnStop(Ticket t){lock(gate){if(t!=ticket || phase!=Phase.Requested)return false;phase=Phase.Stopping;return true;}}
    internal bool OwnCleanup(Ticket t){lock(gate){if(t!=ticket || phase!=Phase.Stopping)return false;phase=Phase.Cleaning;return true;}}
    internal Outcome Finish(Ticket t,bool retirementProven,bool cleanupSucceeded){
        lock(gate){
            if(t!=ticket || phase!=Phase.Cleaning)throw new InvalidOperationException("Cleanup owner required");
            fault|=!cleanupSucceeded;
            if(!retirementProven){fault=true;phase=Phase.Quarantined;return new(requested,false,fault,false,frames);}
            phase=Phase.Retired;
            return Complete();
        }
    }
    internal Outcome ConfirmRetirement(Ticket t){
        lock(gate){
            if(t!=ticket || phase!=Phase.Quarantined)throw new InvalidOperationException("No quarantined resource");
            phase=Phase.Retired;return Complete();
        }
    }
    Outcome Complete(){
        bool success=requested==End.Duration && !fault && frames>=expected-tolerance && frames-expected<=tolerance;
        phase=Phase.Completed;return new(requested,success,fault,true,frames);
    }
    internal void DisposeRequest(){lock(gate){disposed=true;Request(ticket,End.Dispose);}}
}
