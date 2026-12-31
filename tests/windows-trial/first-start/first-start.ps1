# How long the default browser needs for its first window, and for the next one. Only public addresses.
param([string]$First,[string]$Second)
Add-Type @'
using System;using System.Text;using System.Runtime.InteropServices;using System.Collections.Generic;
public static class Win{
  delegate bool F(IntPtr h,IntPtr l);[DllImport("user32.dll")]static extern bool EnumWindows(F f,IntPtr l);
  [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder b,int n);
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
  public static string[] Of(HashSet<uint> ids){var r=new List<string>();EnumWindows((h,l)=>{GetWindowThreadProcessId(h,out var p);if(ids.Contains(p)&&IsWindowVisible(h)){var b=new StringBuilder(300);GetWindowText(h,b,300);r.Add(b.ToString());}return true;},IntPtr.Zero);return r.ToArray();}
}
'@
$choice=(Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice' -ErrorAction SilentlyContinue).ProgId
Write-Output "FIRST default=$choice edge-running=$(@(Get-Process msedge -ErrorAction SilentlyContinue).Count)"
$round=0
foreach($url in $First,$Second){
  $round++;$t=[Diagnostics.Stopwatch]::StartNew();$seen=@{};$last=''
  $i=New-Object Diagnostics.ProcessStartInfo $url;$i.UseShellExecute=$true;[void][Diagnostics.Process]::Start($i)
  Write-Output "FIRST round=$round started returned=$($t.ElapsedMilliseconds)"
  while($t.ElapsedMilliseconds -lt 70000){
    $all=@(Get-Process msedge,chrome,firefox -ErrorAction SilentlyContinue)
    if($all.Count -and -not $seen.process){$seen.process=1;Write-Output "FIRST round=$round process=$($t.ElapsedMilliseconds) name=$($all[0].Name)"}
    $ids=New-Object 'Collections.Generic.HashSet[uint32]';foreach($p in $all){[void]$ids.Add([uint32]$p.Id)}
    $now=([Win]::Of($ids)|Where-Object{$_}) -join ' | '
    if($now -ne $last){$last=$now;Write-Output "FIRST round=$round at=$($t.ElapsedMilliseconds) windows=$now"}
    if($now -match 'YouTube' -and -not $seen.tube){$seen.tube=$t.ElapsedMilliseconds;Write-Output "FIRST round=$round YOUTUBE=$($t.ElapsedMilliseconds)"}
    if($seen.tube -and $t.ElapsedMilliseconds -gt $seen.tube+3000){break}
    Start-Sleep -Milliseconds 250
  }
  if(-not $seen.tube){Write-Output "FIRST round=$round YOUTUBE=never"}
}
