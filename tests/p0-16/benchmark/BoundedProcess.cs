using System.Diagnostics;

internal sealed record ProcessCapture(int ProcessId,int ExitCode,string Stdout,string Stderr,bool StdoutTruncated,bool StderrTruncated,bool ProcessTreeTerminationConfirmed);

internal static class BoundedProcess
{
    internal static async Task<ProcessCapture> RunAsync(ProcessStartInfo startInfo,TimeSpan timeout,CancellationToken cancellationToken=default,int maxCaptureChars=262_144,Func<IntPtr,bool>? terminateOverride=null,TimeSpan? cleanupTimeout=null)
    {
        if(timeout<=TimeSpan.Zero)throw new ArgumentOutOfRangeException(nameof(timeout));if(maxCaptureChars<0)throw new ArgumentOutOfRangeException(nameof(maxCaptureChars));if(cleanupTimeout is TimeSpan bound&&bound<=TimeSpan.Zero)throw new ArgumentOutOfRangeException(nameof(cleanupTimeout));cancellationToken.ThrowIfCancellationRequested();TimeSpan cleanup=cleanupTimeout??TimeSpan.FromSeconds(5);
        startInfo.UseShellExecute=false;startInfo.CreateNoWindow=true;
        using var contained=ContainedProcess.Start(startInfo,maxCaptureChars);int pid=contained.Process.Id;
        try{await contained.Process.WaitForExitAsync(cancellationToken).WaitAsync(timeout,cancellationToken);}
        catch(OperationCanceledException error)when(cancellationToken.IsCancellationRequested)
        {
            bool confirmed=await contained.TerminateTreeAsync(cleanup,terminateOverride);var captures=await CollectAfterStop(contained,cleanup);
            if(!confirmed)throw new ProcessTreeCleanupException(pid,false,$"Cancellation was requested for subprocess {pid}, but termination of its owned process tree could not be confirmed.",error,captures.Stdout,captures.Stderr);
            var canceled=new OperationCanceledException($"Subprocess {pid} was canceled and its owned process tree termination was confirmed.",error,cancellationToken);canceled.Data["ProcessId"]=pid;canceled.Data["ProcessTreeTerminationConfirmed"]=true;canceled.Data["CapturedStdout"]=captures.Stdout;canceled.Data["CapturedStderr"]=captures.Stderr;throw canceled;
        }
        catch(TimeoutException error)
        {
            bool confirmed=await contained.TerminateTreeAsync(cleanup,terminateOverride);var captures=await CollectAfterStop(contained,cleanup);
            if(!confirmed)throw new ProcessTreeCleanupException(pid,false,$"Subprocess {pid} exceeded its {timeout} deadline; owned process-tree termination could not be confirmed.",error,captures.Stdout,captures.Stderr);
            var timedOut=new TimeoutException($"Subprocess {pid} exceeded its {timeout} deadline; owned process-tree termination was confirmed.",error);timedOut.Data["ProcessId"]=pid;timedOut.Data["ProcessTreeTerminationConfirmed"]=true;throw timedOut;
        }

        uint? active=contained.ActiveProcessCount;
        if(active is null)throw new ProcessTreeCleanupException(pid,false,"The owned process job closed before its active process count could be verified.");
        if(active>0)
        {
            bool confirmed=await contained.TerminateTreeAsync(cleanup,terminateOverride);var captures=await CollectAfterStop(contained,cleanup);
            throw new ProcessTreeCleanupException(pid,confirmed,$"Root subprocess {pid} exited while {active} owned descendant process(es) remained; the capture was rejected and descendants were {(confirmed?"terminated with job accounting confirmation":"not confirmed terminated")}.",null,captures.Stdout,captures.Stderr);
        }
        try
        {
            var captures=await contained.CapturesAsync(TimeSpan.FromSeconds(3));
            return new(pid,contained.Process.ExitCode,captures.Stdout.Text,captures.Stderr.Text,captures.Stdout.Truncated,captures.Stderr.Truncated,true);
        }
        catch(TimeoutException error)
        {
            bool confirmed=await contained.TerminateTreeAsync(cleanup,terminateOverride);var captures=await CollectAfterStop(contained,cleanup);
            throw new ProcessTreeCleanupException(pid,confirmed,"Subprocess output draining exceeded its deadline; process-tree cleanup status is recorded separately.",error,captures.Stdout,captures.Stderr);
        }
    }

    static async Task<(CapturedText Stdout,CapturedText Stderr)> CollectAfterStop(ContainedProcess process,TimeSpan cleanup)
    {
        try{return await process.CapturesAsync(cleanup);}
        catch(ProcessTreeCleanupException error){return(error.CapturedStdout??new("",false),error.CapturedStderr??new("",false));}
    }
}
