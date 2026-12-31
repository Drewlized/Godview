#Requires -Version 7
# Tries OrbLoad.exe on a disposable runner. There is no graphics card there, so its numbers mean nothing.
param([string]$Folder='out')
if($env:GITHUB_ACTIONS -ne 'true'){throw 'Only for a disposable GitHub runner.'}
Add-Type -ReferencedAssemblies System.Windows.Forms,System.Drawing,System.Drawing.Common,System.Drawing.Primitives,System.ComponentModel.Primitives,System.Windows.Forms.Primitives @'
using System;using System.Runtime.InteropServices;
public static class Seen{
  delegate bool Each(IntPtr h,IntPtr p);
  [DllImport("user32.dll")] static extern bool EnumWindows(Each f,IntPtr p);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);
  public static int Of(int id){int n=0;EnumWindows((h,p)=>{GetWindowThreadProcessId(h,out int o);if(o==id && IsWindowVisible(h))n++;return true;},IntPtr.Zero);return n;}
}
'@
$exe=(Resolve-Path "$Folder/OrbLoad.exe").Path;$bad=0
function Check($ok,$name){if($ok){"PASS $name"}else{$script:bad++;"FAIL $name"}}
function Go($name,$list,$seconds,[scriptblock]$during){
  $file="$PWD/$name.txt";$p=Start-Process $exe -ArgumentList (@($list)+'--out',"`"$file`"") -PassThru;$null=$p.Handle
  $clock=[Diagnostics.Stopwatch]::StartNew();$script:seen=0;$script:copies=0
  while(!$p.WaitForExit(500) -and $clock.Elapsed.TotalSeconds -lt $seconds){
    $all=@(Get-Process OrbLoad -ErrorAction SilentlyContinue);$script:copies=[Math]::Max($script:copies,$all.Count)
    foreach($one in $all){$script:seen+=[Seen]::Of($one.Id)}
    if($during){& $during $clock.Elapsed.TotalSeconds}
  }
  $script:took=$clock.Elapsed.TotalSeconds;$script:ended=$p.HasExited;if(!$p.HasExited){$p.Kill($true)}
  $script:code=$p.ExitCode;$script:text=(Get-Content $file -Raw -ErrorAction SilentlyContinue)
  Write-Host "== $name, exit $($script:code), $([int]$script:took) s";Write-Host $script:text
}
$state=0;[void][Seen]::SHQueryUserNotificationState([ref]$state);"Windows says state $state"
Go 'rules' '--rules' 60;Check ($code -eq 0 -and $text -match 'PASS') 'the rules'
Go 'as-shipped' @() 60;Check ($code -eq 2 -and $text -match "heat of the graphics card can't be read") 'without a readable card it does not start'
$front=[Seen]::GetForegroundWindow()
Go 'whole' @('--no-card','--seconds','2','--three') 470
Check ($code -eq 0 -and $text -match 'DONE') 'it runs to the end by itself'
Check ($text -match 'Display 3' -and $text -match 'Most of the drawing engine') 'all displays and the summary'
Check ($text -cnotmatch 'NOTHING DRAWN|FAILED' -and ([regex]::Matches($text,'pictures/s')).Count -eq 53) 'every orb, opening and menu was drawn on the hidden desktop'
Check ($seen -eq 0) 'no window was ever on the screen'
Check ($front -eq [Seen]::GetForegroundWindow()) 'the window in front stayed the same'
Go 'stopped' @('--no-card','--stop-after','15') 60
Check ($code -eq 1 -and $text -match 'STOPPED EARLY' -and $took -lt 22) 'it stops early'
Start-Sleep 1;Check (@(Get-Process OrbLoad -ErrorAction SilentlyContinue).Count -eq 0) 'nothing is left running'
# A full-screen window, as a game would open it.
$game=$null
Go 'game' @('--no-card') 90 {param($t) if($t -gt 12 -and !$script:game){
  $script:game=Start-Process pwsh -PassThru -WindowStyle Hidden -ArgumentList '-NoProfile','-Command','Add-Type -AssemblyName System.Windows.Forms;$f=[Windows.Forms.Form]::new();$f.FormBorderStyle=0;$f.TopMost=$true;$f.Bounds=[Windows.Forms.Screen]::PrimaryScreen.Bounds;$f.StartPosition=0;$f.Add_Shown({$f.Activate()});[Windows.Forms.Application]::Run($f)'
  $script:gameAt=$t}
  if($script:game){$s=0;[void][Seen]::SHQueryUserNotificationState([ref]$s);if($s -ne $script:last){$script:last=$s;Write-Host "state $s at $([int]$t) s"}}}
if($game){Stop-Process -Id $game.Id -Force -ErrorAction SilentlyContinue}
Check ($code -eq 1 -and $text -match 'full-screen program opened') "a full-screen program ends it, $([int]($took-$gameAt)) s after it was started"
"$bad failed";exit $bad
