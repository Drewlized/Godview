using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DrewOrbit;

/// <summary>The number Windows gives a file or folder. A new file gets a new one, also under an old name.</summary>
internal static class FileNumber
{
    /// <summary>Null when the drive has no lasting numbers, such as most USB sticks, or when Windows doesn't tell.</summary>
    internal static string? Of(string path)
    {
        // No access is asked for, so a file that is open elsewhere can be read too. A link is itself, not what it points to.
        using var file=CreateFile(path,0,7,0,3,0x02000000|0x00200000,0);
        if(file.IsInvalid || !GetVolumeInformationByHandle(file,0,0,0,0,out uint able,0,0) || (able&OpensByNumber)==0)return null;
        return GetFileInformationByHandleEx(file,18,out var id,Marshal.SizeOf<Number>()) && (id.Low|id.High)!=0?$"n{id.Drive:x}-{id.High:x}-{id.Low:x}":null;
    }
    const uint OpensByNumber=0x01000000;
    [StructLayout(LayoutKind.Sequential)] struct Number{public ulong Drive,Low,High;}
    [DllImport("kernel32.dll",EntryPoint="CreateFileW",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string path,uint access,uint share,nint security,uint how,uint flags,nint template);
    [DllImport("kernel32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)] static extern bool GetFileInformationByHandleEx(SafeFileHandle file,int what,out Number id,int size);
    [DllImport("kernel32.dll",EntryPoint="GetVolumeInformationByHandleW",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)] static extern bool GetVolumeInformationByHandle(SafeFileHandle file,nint name,uint nameSize,nint serial,nint longest,out uint able,nint kind,uint kindSize);
}
