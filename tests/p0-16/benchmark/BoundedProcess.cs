using System.Diagnostics;
using System.Text;

internal sealed record ProcessCapture(int ProcessId,int ExitCode,string Stdout,string Stderr,bool StdoutTruncated,bool StderrTruncated);

internal static class BoundedProcess
{
    internal static async Task<ProcessCapture> RunAsync(ProcessStartInfo startInfo,TimeSpan timeout,CancellationToken cancellationToken=default,int maxCaptureChars=262_144)
    {
        if(timeout<=TimeSpan.Zero)throw new ArgumentOutOfRangeException(nameof(timeout));
        if(maxCaptureChars<0)throw new ArgumentOutOfRangeException(nameof(maxCaptureChars));
        cancellationToken.ThrowIfCancellationRequested();
        startInfo.UseShellExecute=false;startInfo.CreateNoWindow=true;startInfo.RedirectStandardOutput=true;startInfo.RedirectStandardError=true;
        using var process=Process.Start(startInfo)??throw new IOException("Could not start subprocess.");
        int processId=process.Id;
        Task<CapturedText> stdout=Drain(process.StandardOutput,maxCaptureChars);
        Task<CapturedText> stderr=Drain(process.StandardError,maxCaptureChars);
        try
        {
            await process.WaitForExitAsync(cancellationToken).WaitAsync(timeout,cancellationToken);
        }
        catch(OperationCanceledException error) when(cancellationToken.IsCancellationRequested)
        {
            await StopAndDrain(process,stdout,stderr);
            var canceled=new OperationCanceledException("Subprocess was canceled and its process tree was stopped.",error,cancellationToken);canceled.Data["ProcessId"]=processId;throw canceled;
        }
        catch(TimeoutException error)
        {
            await StopAndDrain(process,stdout,stderr);
            var timedOut=new TimeoutException($"Subprocess {processId} exceeded its {timeout} deadline; its process tree was stopped.",error);timedOut.Data["ProcessId"]=processId;throw timedOut;
        }
        CapturedText outText,errText;
        try{outText=await stdout.WaitAsync(TimeSpan.FromSeconds(3));errText=await stderr.WaitAsync(TimeSpan.FromSeconds(3));}
        catch(TimeoutException error){await StopAndDrain(process,stdout,stderr);throw new TimeoutException($"Subprocess {processId} exited but its output pipes did not close.",error);}
        return new(processId,process.ExitCode,outText.Text,errText.Text,outText.Truncated,errText.Truncated);
    }

    static async Task StopAndDrain(Process process,Task<CapturedText> stdout,Task<CapturedText> stderr)
    {
        try{if(!process.HasExited)process.Kill(entireProcessTree:true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        try{await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));}
        catch(Exception error){throw new IOException($"Could not confirm termination of subprocess {process.Id}.",error);}
        try{await Task.WhenAll(stdout,stderr).WaitAsync(TimeSpan.FromSeconds(5));}catch{}
    }

    static async Task<CapturedText> Drain(StreamReader reader,int limit)
    {
        char[] buffer=new char[4096];var text=new StringBuilder(Math.Min(limit,4096));bool truncated=false;
        while(true){int read=await reader.ReadAsync(buffer.AsMemory());if(read==0)break;int keep=Math.Min(read,Math.Max(0,limit-text.Length));if(keep>0)text.Append(buffer,0,keep);if(keep<read)truncated=true;}
        return new(text.ToString(),truncated);
    }

    sealed record CapturedText(string Text,bool Truncated);
}