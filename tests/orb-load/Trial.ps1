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
$never=0;$lines=0;$drawn=$true;$ends=$true;$longest=0
foreach($part in 1..5){
  Go "part$part" @('--no-card','--seconds','3.5','--three','--part',"$part") 180
  $ends=$ends -and $code -eq 0 -and $text -match 'DONE in';$never+=$seen;$longest=[Math]::Max($longest,$took)
  $drawn=$drawn -and $text -cnotmatch 'NOTHING DRAWN|FAILED';$lines+=([regex]::Matches($text,'pictures/s')).Count
}
$seen=$never
Check $ends 'all five parts run to the end by themselves'
Check ($longest -lt 175) "each part takes less than three minutes, the longest $([int]$longest) s"
Check ($drawn -and $lines -eq 57) "every orb, opening and menu was drawn on the hidden desktop ($lines lines)"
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
# A game in a window: any program from a shop's folder counts.
$folder="$env:TEMP\steamapps\common\Demo";New-Item -ItemType Directory -Force $folder | Out-Null;Copy-Item "$env:SystemRoot\System32\PING.EXE" "$folder\demo.exe"
$demo=$null
Go 'window-game' @('--no-card') 90 {param($t) if($t -gt 12 -and !$script:demo){$script:demo=Start-Process "$folder\demo.exe" -ArgumentList '-n','60','127.0.0.1' -PassThru -WindowStyle Minimized;$script:demoAt=$t}}
if($demo){Stop-Process -Id $demo.Id -Force -ErrorAction SilentlyContinue}
Check ($code -eq 1 -and $text -match 'a game opened \(demo\)') "a game in a window ends it, $([int]($took-$demoAt)) s after it was started"
# On a PC the order and the breaks count. Here the heat can't be read, so nothing starts either way.
Remove-Item "$Folder/result-*.txt","$Folder/not-started.txt" -ErrorAction SilentlyContinue
$p=Start-Process $exe -ArgumentList '--part','2' -PassThru -Wait
Check ($p.ExitCode -eq 2 -and (Get-Content "$Folder/not-started.txt" -Raw) -match "part 1 hasn't ended well") 'the second part waits for the first'
"$bad failed";exit $bad
