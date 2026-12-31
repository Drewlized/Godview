$ErrorActionPreference='Stop';
$p=Start-Process "$PWD\displays\IddSampleApp.exe" -PassThru -WindowStyle Minimized
Start-Sleep 12
"app ended: $($p.HasExited)";Get-PnpDevice | Where-Object {$_.Class -in "Display","Monitor" -or $_.InstanceId -like "*Idd*" -or $_.Status -eq "Error"} | Format-Table Status,Class,FriendlyName,InstanceId -Auto | Out-String -Width 200;pnputil /enum-devices /problem
Add-Type -AssemblyName System.Windows.Forms;[Windows.Forms.Screen]::AllScreens | ForEach-Object {"$($_.DeviceName) $($_.Bounds) primary $($_.Primary)"}
Add-Type @'
using System;using System.Runtime.InteropServices;public static class D{[StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]public struct V{public int Size;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string Name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Text;public uint State;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Id;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Key;}
[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool EnumDisplayDevicesW(string n,uint i,ref V d,uint f);
public static string All(){string s="";var d=new V();d.Size=Marshal.SizeOf(typeof(V));for(uint i=0;EnumDisplayDevicesW(null,i,ref d,0);i++)s+=d.Name+" "+d.Text+" state "+d.State+"\n";return s;}}
'@
[D]::All()
