# How long the first request to GODVIEW takes on this PC, before and after "ready sooner". About 12 minutes, hidden:
#   powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File run.ps1
# It uses the model that is already here, and stops by itself on heat, a game, battery or a driver error. See README.md.
# The result is result.txt beside this file. To stop it by hand, make a file named stop.txt beside this file.
param([string]$Data='',[string]$Model='4B',[int]$Rounds=2,[int]$Rest=15,[switch]$Processor)
$ErrorActionPreference='Stop'
$here=Split-Path -Parent $MyInvocation.MyCommand.Path;$out=Join-Path $here 'result.txt';$stop=Join-Path $here 'stop.txt'
function Say($text){$text | Out-File $out -Append -Encoding utf8}
'GODVIEW first request' | Out-File $out -Encoding utf8
if(Test-Path $stop){Say 'STOPPED: stop.txt is here';Say 'DONE';exit 3}
$cpu=Get-CimInstance Win32_Processor | Select-Object -First 1
Say ("Processor: "+$cpu.Name.Trim()+", "+$cpu.NumberOfLogicalProcessors+" threads")
Say ("Graphics: "+((Get-CimInstance Win32_VideoController | ForEach-Object {$_.Name+' '+$_.DriverVersion}) -join '; '))
Say "Model: $Model"
$all=@();$end=0
$parts=foreach($r in 1..$Rounds){
  # The other order in every second round, so that a warm disk helps both the same.
  $order=if($r%2){'before','after'}else{'after','before'}
  foreach($part in 'asked-at-once','ready','lost'){foreach($v in $order){,@($r,$part,$v)}}
}
foreach($one in $parts){
  $r,$part,$v=$one
  $s=New-Object Diagnostics.ProcessStartInfo (Join-Path $here "$v\first-request.exe")
  $s.Arguments="$part $v --model $Model";if($Data){$s.Arguments+=' --data "'+$Data+'"'};if($Processor){$s.Arguments+=' --processor'}
  $s.UseShellExecute=$false;$s.CreateNoWindow=$true;$s.RedirectStandardOutput=$true
  $p=[Diagnostics.Process]::Start($s);$read=$p.StandardOutput.ReadToEndAsync();$began=Get-Date
  while(!$p.WaitForExit(500)){
    if((Test-Path $stop) -or ((Get-Date)-$began).TotalMinutes -gt 9){$p.Kill();$p.WaitForExit();Say 'STOPPED: by hand, or the part took too long';$end=3;break}
  }
  $text=$read.Result.Trim()
  Say "Round $r, $part, $v (exit $($p.ExitCode)):";Say $text
  foreach($line in $text -split "`r?`n"){$f=$line -split "`t";if($f[0] -eq 'TIME'){$all+=[pscustomobject]@{Version=$f[1];What=$f[2];Seconds=[double]::Parse($f[3],[Globalization.CultureInfo]::InvariantCulture);Where=$f[4]}}}
  if($end -or $p.ExitCode -in 2,3){$end=[Math]::Max($end,$p.ExitCode);break} # A reason to stop is a reason for the parts after it too.
  if($p.ExitCode){$end=1}
  Start-Sleep $Rest
}
Say '';Say 'Seconds, lowest to highest:'
foreach($g in $all | Group-Object What){
  Say $g.Name
  foreach($h in $g.Group | Group-Object Version,Where){
    $n=$h.Group.Seconds | Sort-Object
    Say ('  {0,-7} {1} to {2}  {3} ({4} times)' -f $h.Group[0].Version,$n[0],$n[-1],$h.Group[0].Where,@($n).Count)
  }
}
Say 'DONE';exit $end
