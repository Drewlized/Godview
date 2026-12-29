internal static class CaptureRetirementRegression
{
    static void Check(bool ok){if(!ok)throw new InvalidOperationException("Capture retirement regression");}
    internal static void Run(){
        var c=new CaptureRetirement();
        var t=c.Begin(48000,48000,480);
        Check(c.Started(t));Check(c.Packet(t,1,48000,true));
        Check(c.Request(t,CaptureRetirement.End.Duration));Check(c.OwnStop(t));Check(!c.OwnStop(t));
        Check(c.OwnCleanup(t));Check(!c.OwnCleanup(t));Check(!c.Finish(t,true,true).Success);
        var old=t;t=c.Begin(48000,48000,480);
        Check(!c.Started(old));Check(c.Started(t));Check(c.Packet(t,48000,48000,true));
        Check(c.Request(t,CaptureRetirement.End.Duration));
        Check(!c.Request(t,CaptureRetirement.End.DeviceFault));
        Check(c.OwnStop(t));Check(c.OwnCleanup(t));Check(!c.Finish(t,true,true).Success);
        t=c.Begin(48000,48000,480);
        Check(c.Request(t,CaptureRetirement.End.Cancel));Check(!c.Started(t));
        Check(c.OwnStop(t));Check(c.OwnCleanup(t));Check(!c.Finish(t,false,false).Retired);
        bool blocked=false;try{c.Begin(48000,48000,480);}catch(InvalidOperationException){blocked=true;}Check(blocked);
        Check(!c.ConfirmRetirement(t).Success);
        t=c.Begin(48000,48000,480);Check(c.Started(t));Check(c.Packet(t,48000,48000,true));
        Check(c.Request(t,CaptureRetirement.End.Duration));Check(c.OwnStop(t));Check(c.OwnCleanup(t));Check(c.Finish(t,true,true).Success);
        t=c.Begin(48000,48000,480);c.DisposeRequest();Check(!c.Started(t));Check(c.OwnStop(t));Check(c.OwnCleanup(t));Check(!c.Finish(t,true,true).Success);
        blocked=false;try{c.Begin(48000,48000,480);}catch(InvalidOperationException){blocked=true;}Check(blocked);
    }
}
