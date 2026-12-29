param([switch]$Pointer,[switch]$Wpf,[switch]$Frames,[switch]$Browser,[switch]$Conversation,[switch]$Mood,[switch]$Address,[switch]$Interrupt,[switch]$Timing,[switch]$Race,[switch]$Art,[switch]$Enroll,[switch]$Noise,[switch]$Compare,[switch]$Heldout)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.ComponentModel;
public static class OrbitFixtureLauncher {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Startup {
        public int size;
        public string reserved,desktop,title;
        public int x,y,width,height,cols,rows,fill,flags;
        public short show,bytes;
        public IntPtr extra,stdin,stdout,stderr;
    }
    [StructLayout(LayoutKind.Sequential)]struct Proc{
        public IntPtr process,thread;public int pid,tid;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CreateDesktop(string name,IntPtr dev,IntPtr mode,uint flags,uint access,IntPtr sa);
    [DllImport("user32.dll")]static extern bool CloseDesktop(IntPtr h);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateProcess(string exe,System.Text.StringBuilder command,IntPtr proc,IntPtr thread,bool inherit,uint flags,IntPtr env,string dir,ref Startup info,out Proc process);
    [DllImport("kernel32.dll")]static extern uint WaitForSingleObject(IntPtr h,uint ms);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")]static extern bool GetExitCodeProcess(IntPtr h,out int code);
    public static int Run(string exe,string dir){
        string name="OrbitFixture"+Guid.NewGuid().ToString("N");
        IntPtr z=IntPtr.Zero;
        IntPtr desktop=CreateDesktop(name,z,z,0,0x00cf,z);
        if(desktop==z)throw new Win32Exception();
        try{
            var startup=new Startup{size=Marshal.SizeOf(typeof(Startup)),desktop=name,flags=1,show=0};
            Proc p;
            if(!CreateProcess(exe,new System.Text.StringBuilder("\""+exe+"\" --verify-offline"),z,z,false,0x08000000,z,dir,ref startup,out p))throw new Win32Exception();
            try{
                if(WaitForSingleObject(p.process,150000)!=0)throw new Exception("Fixture timeout PID "+p.pid);
                int code;GetExitCodeProcess(p.process,out code);return code;
            }finally{CloseHandle(p.thread);CloseHandle(p.process);}
        }finally{CloseDesktop(desktop);}
    }
}
'@
$d=New-Item -ItemType Directory ("run-"+[guid]::NewGuid().ToString('N').Substring(0,8))
$d.Name
$code=[OrbitFixtureLauncher]::Run((Resolve-Path app/DrewOrbit.exe).Path,$d.FullName)
Get-Content "$d/verification.txt"
exit $code


