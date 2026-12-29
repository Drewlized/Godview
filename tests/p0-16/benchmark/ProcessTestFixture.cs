using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

internal static class ProcessTestFixture
{
    internal static bool TryHandle(string[] args)
    {
        if(args.Contains("--self-test-child-hold",StringComparer.Ordinal))
        {
            Console.WriteLine("descendant-ready");Console.Out.Flush();Thread.Sleep(TimeSpan.FromSeconds(30));return true;
        }
        if(args.Contains("--self-test-child-short",StringComparer.Ordinal)){Thread.Sleep(TimeSpan.FromMilliseconds(250));return true;}
        if(args.Contains("--self-test-child-parent-exits",StringComparer.Ordinal))
        {
            int child=StartInheritedChild("--self-test-child-hold");Console.WriteLine($"childPid={child}");Console.Out.Flush();Thread.Sleep(TimeSpan.FromMilliseconds(350));return true;
        }
        if(args.Contains("--self-test-child-parent-two",StringComparer.Ordinal))
        {
            int longChild=StartInheritedChild("--self-test-child-hold");int shortChild=StartInheritedChild("--self-test-child-short");
            Console.WriteLine($"longChildPid={longChild};shortChildPid={shortChild}");Console.Out.Flush();Thread.Sleep(TimeSpan.FromMilliseconds(700));return true;
        }
        if(args.Contains("--self-test-child-parent-waits",StringComparer.Ordinal))
        {
            int child=StartInheritedChild("--self-test-child-hold");Console.WriteLine($"childPid={child}");Console.Out.Flush();Thread.Sleep(TimeSpan.FromSeconds(30));return true;
        }
        return false;
    }

    internal static ProcessStartInfo Start(string mode)
    {
        var info=new ProcessStartInfo("dotnet"){UseShellExecute=false,CreateNoWindow=true};info.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);info.ArgumentList.Add(mode);return info;
    }

    static int StartInheritedChild(string mode)
    {
        var startup=new StartupInfo{Size=Marshal.SizeOf<StartupInfo>(),Flags=0x00000100,StdInput=GetStdHandle(-10),StdOutput=GetStdHandle(-11),StdError=GetStdHandle(-12)};
        if(startup.StdOutput==IntPtr.Zero||startup.StdError==IntPtr.Zero)throw new IOException("The parent has no redirected output handles to inherit.");
        string command=Quote("dotnet")+" "+Quote(Assembly.GetExecutingAssembly().Location)+" "+Quote(mode);
        if(!CreateProcessW(null,new StringBuilder(command),IntPtr.Zero,IntPtr.Zero,true,0x08000000,IntPtr.Zero,Environment.CurrentDirectory,ref startup,out var child))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Could not start the inherited-pipe descendant fixture.");
        using var processHandle=new SafeFileHandle(child.Process,true);using var threadHandle=new SafeFileHandle(child.Thread,true);return checked((int)child.ProcessId);
    }

    static string Quote(string value)=>"\""+value.Replace("\\","\\\\",StringComparison.Ordinal).Replace("\"","\\\"",StringComparison.Ordinal)+"\"";
    [StructLayout(LayoutKind.Sequential)]struct StartupInfo{internal int Size;internal IntPtr Reserved,Desktop,Title;internal uint X,Y,XSize,YSize,XCountChars,YCountChars,FillAttribute,Flags;internal ushort ShowWindow,Reserved2;internal IntPtr Reserved2Ptr,StdInput,StdOutput,StdError;}
    [StructLayout(LayoutKind.Sequential)]struct ProcessInformation{internal IntPtr Process,Thread;internal uint ProcessId,ThreadId;}
    [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr GetStdHandle(int standardHandle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CreateProcessW(string? applicationName,StringBuilder commandLine,IntPtr processAttributes,IntPtr threadAttributes,bool inheritHandles,uint flags,IntPtr environment,string? currentDirectory,ref StartupInfo startup,out ProcessInformation processInformation);
}
