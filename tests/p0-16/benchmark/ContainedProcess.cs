using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

internal sealed record CapturedText(string Text,bool Truncated);

internal sealed class ProcessTreeCleanupException(int processId,bool terminationConfirmed,string message,Exception? inner=null,CapturedText? stdout=null,CapturedText? stderr=null):IOException(message,inner)
{
    internal int ProcessId{get;}=processId;
    internal bool TerminationConfirmed{get;}=terminationConfirmed;
    internal CapturedText? CapturedStdout{get;}=stdout;
    internal CapturedText? CapturedStderr{get;}=stderr;
}

// Creates the root suspended, assigns it to a kill-on-close job, then resumes
// it. Child processes therefore enter the same job from their first instruction.
internal sealed class ContainedProcess:IDisposable
{
    const uint CreateSuspended=0x00000004,CreateNoWindow=0x08000000,CreateUnicodeEnvironment=0x00000400,ExtendedStartupInfoPresent=0x00080000;
    const uint StartfUseStdHandles=0x00000100,HandleFlagInherit=0x00000001,JobObjectLimitKillOnJobClose=0x00002000;
    const int JobObjectExtendedLimitInformation=9,JobObjectBasicAccountingInformation=1;
    static readonly IntPtr ProcThreadAttributeHandleList=(IntPtr)0x00020002;
    readonly SafeJobHandle job;
    bool jobClosed;
    internal Process Process{get;}
    internal Task<CapturedText> Stdout{get;}
    internal Task<CapturedText> Stderr{get;}

    ContainedProcess(SafeJobHandle job,Process process,Stream stdout,Stream stderr,int captureLimit)
    {
        this.job=job;Process=process;
        Stdout=Drain(stdout,captureLimit);Stderr=Drain(stderr,captureLimit);
    }

    internal static ContainedProcess Start(ProcessStartInfo startInfo,int captureLimit=262_144)
    {
        if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException("Owned process-tree containment currently requires Windows Job Objects.");
        if(captureLimit<0)throw new ArgumentOutOfRangeException(nameof(captureLimit));
        if(string.IsNullOrWhiteSpace(startInfo.FileName))throw new ArgumentException("A subprocess executable is required.",nameof(startInfo));
        if(startInfo.UseShellExecute)throw new ArgumentException("Contained subprocesses cannot use the shell.",nameof(startInfo));
        SafeJobHandle job=CreateConfiguredJob();SafeFileHandle? stdoutRead=null,stdoutWrite=null,stderrRead=null,stderrWrite=null,stdin=null;IntPtr attributeList=IntPtr.Zero,handleList=IntPtr.Zero,environment=IntPtr.Zero;
        SafeFileHandle? processHandle=null,threadHandle=null;Process? process=null;bool assigned=false;
        try
        {
            var security=new SecurityAttributes{Length=Marshal.SizeOf<SecurityAttributes>(),InheritHandle=1};
            if(!CreatePipe(out stdoutRead,out stdoutWrite,ref security,0))throw LastError("Could not create stdout pipe.");
            if(!CreatePipe(out stderrRead,out stderrWrite,ref security,0))throw LastError("Could not create stderr pipe.");
            if(!SetHandleInformation(stdoutRead,HandleFlagInherit,0)||!SetHandleInformation(stderrRead,HandleFlagInherit,0))throw LastError("Could not protect parent pipe handles.");
            stdin=CreateFileW("NUL",0x80000000,3,ref security,3,0x00000080,IntPtr.Zero);
            if(stdin.IsInvalid)throw LastError("Could not open the child stdin sink.");

            nuint attributeBytes=0;InitializeProcThreadAttributeList(IntPtr.Zero,1,0,ref attributeBytes);int size=checked((int)attributeBytes);if(size<=0)throw LastError("Could not size the child handle-list attribute.");
            attributeList=Marshal.AllocHGlobal(size);if(!InitializeProcThreadAttributeList(attributeList,1,0,ref attributeBytes))throw LastError("Could not initialize child handle-list attributes.");
            handleList=Marshal.AllocHGlobal(IntPtr.Size*3);Marshal.WriteIntPtr(handleList,0,stdin.DangerousGetHandle());Marshal.WriteIntPtr(handleList,IntPtr.Size,stdoutWrite.DangerousGetHandle());Marshal.WriteIntPtr(handleList,IntPtr.Size*2,stderrWrite.DangerousGetHandle());
            if(!UpdateProcThreadAttribute(attributeList,0,ProcThreadAttributeHandleList,handleList,(nuint)(IntPtr.Size*3),IntPtr.Zero,IntPtr.Zero))throw LastError("Could not restrict inherited child handles.");

            var startup=new StartupInfoEx();startup.StartupInfo.Size=Marshal.SizeOf<StartupInfoEx>();startup.StartupInfo.Flags=StartfUseStdHandles;startup.StartupInfo.StdInput=stdin.DangerousGetHandle();startup.StartupInfo.StdOutput=stdoutWrite.DangerousGetHandle();startup.StartupInfo.StdError=stderrWrite.DangerousGetHandle();startup.AttributeList=attributeList;
            string command=BuildCommandLine(startInfo);environment=Marshal.StringToHGlobalUni(BuildEnvironmentBlock(startInfo));
            string? appName=Path.IsPathRooted(startInfo.FileName)||startInfo.FileName.Contains(Path.DirectorySeparatorChar)||startInfo.FileName.Contains(Path.AltDirectorySeparatorChar)?startInfo.FileName:null;
            string? workingDirectory=string.IsNullOrWhiteSpace(startInfo.WorkingDirectory)?Environment.CurrentDirectory:startInfo.WorkingDirectory;
            uint flags=CreateSuspended|CreateUnicodeEnvironment|ExtendedStartupInfoPresent|(startInfo.CreateNoWindow?CreateNoWindow:0);
            if(!CreateProcessW(appName,new StringBuilder(command),IntPtr.Zero,IntPtr.Zero,true,flags,environment,workingDirectory,ref startup,out var info))throw LastError($"Could not start subprocess '{startInfo.FileName}'.");
            processHandle=new SafeFileHandle(info.Process,true);threadHandle=new SafeFileHandle(info.Thread,true);
            int processId=checked((int)info.ProcessId);process=Process.GetProcessById(processId);
            if(!AssignProcessToJobObject(job,processHandle))throw LastError("Could not assign the suspended subprocess to its owned job.");assigned=true;
            uint resume=ResumeThread(threadHandle);if(resume==uint.MaxValue)throw LastError("Could not resume the contained subprocess.");
            threadHandle.Dispose();threadHandle=null;processHandle.Dispose();processHandle=null;
            stdoutWrite.Dispose();stdoutWrite=null;stderrWrite.Dispose();stderrWrite=null;stdin.Dispose();stdin=null;
            var outStream=new FileStream(stdoutRead,FileAccess.Read,4096,false);stdoutRead=null;var errStream=new FileStream(stderrRead,FileAccess.Read,4096,false);stderrRead=null;
            var contained=new ContainedProcess(job,process,outStream,errStream,captureLimit);job=null!;process=null;return contained;
        }
        catch
        {
            if(assigned){try{TerminateJobObject(job,1);}catch{}}
            else if(processHandle is not null&&!processHandle.IsInvalid){try{TerminateProcess(processHandle,1);}catch{}}
            try{process?.WaitForExit(3000);}catch{}
            process?.Dispose();processHandle?.Dispose();threadHandle?.Dispose();job.Dispose();
            throw;
        }
        finally
        {
            stdoutRead?.Dispose();stdoutWrite?.Dispose();stderrRead?.Dispose();stderrWrite?.Dispose();stdin?.Dispose();
            if(attributeList!=IntPtr.Zero){DeleteProcThreadAttributeList(attributeList);Marshal.FreeHGlobal(attributeList);}if(handleList!=IntPtr.Zero)Marshal.FreeHGlobal(handleList);if(environment!=IntPtr.Zero)Marshal.FreeHGlobal(environment);
        }
    }

    internal uint? ActiveProcessCount
    {
        get{if(jobClosed)return null;if(!QueryInformationJobObject(job,JobObjectBasicAccountingInformation,out JobAccounting accounting,(uint)Marshal.SizeOf<JobAccounting>(),out _))throw LastError("Could not query owned process-tree activity.");return accounting.ActiveProcesses;}
    }

    internal async Task<bool> TerminateTreeAsync(TimeSpan deadline,Func<IntPtr,bool>? terminateOverride=null)
    {
        if(deadline<=TimeSpan.Zero)throw new ArgumentOutOfRangeException(nameof(deadline));if(jobClosed)return false;
        uint? active=ActiveProcessCount;if(active is null)return false;
        if(active==0){try{await Process.WaitForExitAsync().WaitAsync(deadline);}catch(TimeoutException){return false;}return true;}
        bool requested;
        try{requested=terminateOverride is null?TerminateJobObject(job,1):terminateOverride(job.DangerousGetHandle());}catch{requested=false;}
        if(!requested)
        {
            // Closing the last job handle is a containment fallback. The result
            // is deliberately reported as unconfirmed because accounting can no
            // longer be queried after the kill-on-close handle is released.
            job.Dispose();jobClosed=true;
            try{await Process.WaitForExitAsync().WaitAsync(deadline);}catch{}
            await DrainBounded(Stdout,deadline);await DrainBounded(Stderr,deadline);
            return false;
        }
        var clock=Stopwatch.StartNew();
        while(clock.Elapsed<deadline)
        {
            if(ActiveProcessCount==0)
            {
                try{await Process.WaitForExitAsync().WaitAsync(deadline-clock.Elapsed);await Task.WhenAll(Stdout,Stderr).WaitAsync(deadline-clock.Elapsed);return true;}catch{return false;}
            }
            await Task.Delay(TimeSpan.FromMilliseconds(20));
        }
        DisposeJob();return false;
    }

    internal async Task<(CapturedText Stdout,CapturedText Stderr)> CapturesAsync(TimeSpan deadline)
    {
        try{return(await Stdout.WaitAsync(deadline),await Stderr.WaitAsync(deadline));}
        catch(Exception error){throw new ProcessTreeCleanupException(Process.Id,ActiveProcessCount==0,"The owned process tree exited but its redirected output pipes did not close before the capture deadline.",error);}
    }

    internal void DisposeJob(){if(!jobClosed){job.Dispose();jobClosed=true;}}
    public void Dispose(){DisposeJob();Process.Dispose();}

    static SafeJobHandle CreateConfiguredJob()
    {
        SafeJobHandle job=CreateJobObjectW(IntPtr.Zero,null);if(job.IsInvalid)throw LastError("Could not create a Windows job object.");
        var limits=new ExtendedLimitInformation();limits.Basic.LimitFlags=JobObjectLimitKillOnJobClose;
        if(!SetInformationJobObject(job,JobObjectExtendedLimitInformation,ref limits,(uint)Marshal.SizeOf<ExtendedLimitInformation>())){var error=LastError("Could not configure kill-on-close process containment.");job.Dispose();throw error;}return job;
    }

    static string BuildCommandLine(ProcessStartInfo info)
    {
        var args=new List<string>{info.FileName};if(info.ArgumentList.Count>0)args.AddRange(info.ArgumentList);else if(!string.IsNullOrEmpty(info.Arguments))return Quote(info.FileName)+" "+info.Arguments;
        return string.Join(" ",args.Select(Quote));
    }
    static string Quote(string value)
    {
        if(value.Length>0&&!value.Any(char.IsWhiteSpace)&&!value.Contains('"'))return value;
        var result=new StringBuilder("\"");int slashes=0;foreach(char ch in value){if(ch=='\\'){slashes++;continue;}if(ch=='"'){result.Append('\\',slashes*2+1).Append('"');slashes=0;continue;}result.Append('\\',slashes).Append(ch);slashes=0;}result.Append('\\',slashes*2).Append('"');return result.ToString();
    }
    static string BuildEnvironmentBlock(ProcessStartInfo info)
    {
        var values=new SortedDictionary<string,string>(StringComparer.OrdinalIgnoreCase);foreach(System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())if(entry.Key is string key&&entry.Value is string value)values[key]=value;
        foreach(var entry in info.Environment){if(entry.Value is null)values.Remove(entry.Key);else values[entry.Key]=entry.Value;}
        var block=new StringBuilder();foreach(var item in values)block.Append(item.Key).Append('=').Append(item.Value).Append('\0');block.Append('\0');return block.ToString();
    }
    static async Task<CapturedText> Drain(Stream stream,int limit)
    {
        await using(stream){char[] buffer=new char[4096];var text=new StringBuilder(Math.Min(limit,4096));bool truncated=false;using var reader=new StreamReader(stream,Encoding.UTF8,true,4096,true);while(true){int read=await reader.ReadAsync(buffer.AsMemory());if(read==0)break;int keep=Math.Min(read,Math.Max(0,limit-text.Length));if(keep>0)text.Append(buffer,0,keep);if(keep<read)truncated=true;}return new(text.ToString(),truncated);}
    }
    static async Task DrainBounded(Task<CapturedText> task,TimeSpan timeout){try{await task.WaitAsync(timeout);}catch{}}
    static Win32Exception LastError(string message)=>new(Marshal.GetLastWin32Error(),message);

    [StructLayout(LayoutKind.Sequential)]struct SecurityAttributes{internal int Length;internal IntPtr SecurityDescriptor;internal int InheritHandle;}
    [StructLayout(LayoutKind.Sequential)]struct StartupInfo{internal int Size;internal IntPtr Reserved,Desktop,Title;internal uint X,Y,XSize,YSize,XCountChars,YCountChars,FillAttribute,Flags;internal ushort ShowWindow,Reserved2;internal IntPtr Reserved2Ptr,StdInput,StdOutput,StdError;}
    [StructLayout(LayoutKind.Sequential)]struct StartupInfoEx{internal StartupInfo StartupInfo;internal IntPtr AttributeList;}
    [StructLayout(LayoutKind.Sequential)]struct ProcessInformation{internal IntPtr Process,Thread;internal uint ProcessId,ThreadId;}
    [StructLayout(LayoutKind.Sequential)]struct BasicLimitInformation{internal long PerProcessUserTimeLimit,PerJobUserTimeLimit;internal uint LimitFlags;internal UIntPtr MinimumWorkingSetSize,MaximumWorkingSetSize;internal uint ActiveProcessLimit;internal UIntPtr Affinity;internal uint PriorityClass,SchedulingClass;}
    [StructLayout(LayoutKind.Sequential)]struct IoCounters{internal ulong ReadOperationCount,WriteOperationCount,OtherOperationCount,ReadTransferCount,WriteTransferCount,OtherTransferCount;}
    [StructLayout(LayoutKind.Sequential)]struct ExtendedLimitInformation{internal BasicLimitInformation Basic;internal IoCounters Io;internal UIntPtr ProcessMemoryLimit,JobMemoryLimit,PeakProcessMemoryUsed,PeakJobMemoryUsed;}
    [StructLayout(LayoutKind.Sequential)]struct JobAccounting{internal long TotalUserTime,TotalKernelTime,ThisPeriodTotalUserTime,ThisPeriodTotalKernelTime;internal uint TotalPageFaultCount,TotalProcesses,ActiveProcesses,TotalTerminatedProcesses;}
    sealed class SafeJobHandle:SafeHandleZeroOrMinusOneIsInvalid{internal SafeJobHandle():base(true){}protected override bool ReleaseHandle()=>CloseHandle(handle);}

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeJobHandle CreateJobObjectW(IntPtr attributes,string? name);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetInformationJobObject(SafeJobHandle job,int infoClass,ref ExtendedLimitInformation info,uint length);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool QueryInformationJobObject(SafeJobHandle job,int infoClass,out JobAccounting info,uint length,out uint returned);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool AssignProcessToJobObject(SafeJobHandle job,SafeFileHandle process);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool TerminateJobObject(SafeJobHandle job,uint exitCode);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool TerminateProcess(SafeFileHandle process,uint exitCode);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool CreatePipe(out SafeFileHandle read,out SafeFileHandle write,ref SecurityAttributes attributes,uint size);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetHandleInformation(SafeFileHandle handle,uint mask,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFileW(string name,uint access,uint share,ref SecurityAttributes attributes,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool InitializeProcThreadAttributeList(IntPtr list,int count,uint flags,ref nuint size);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool UpdateProcThreadAttribute(IntPtr list,uint flags,IntPtr attribute,IntPtr value,nuint size,IntPtr previous,IntPtr returned);
    [DllImport("kernel32.dll")]static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CreateProcessW(string? appName,StringBuilder commandLine,IntPtr processAttributes,IntPtr threadAttributes,bool inheritHandles,uint flags,IntPtr environment,string? currentDirectory,ref StartupInfoEx startup,out ProcessInformation information);
    [DllImport("kernel32.dll",SetLastError=true)]static extern uint ResumeThread(SafeFileHandle thread);
}
