# How long the first request to GODVIEW takes on this PC, before and after "ready sooner". About 25 minutes, hidden,
# in pieces of less than three minutes with two minutes of break in between:
#   powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File run.ps1
# It uses the model that is already here, and stops by itself on heat, a game, battery or a driver error. See README.md.
# The result is result.txt beside this file. To stop it by hand, make a file named stop.txt beside this file.
param([string]$Data='',[string]$Model='4B',[int]$Rounds=2,[int]$Rest=15,[int]$Break=120,[switch]$Processor,[string[]]$Parts=@('asked-at-once','ready','lost'))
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
$plan=foreach($r in 1..$Rounds){
  # The other order in every second round, so that a warm disk helps both the same.
  $order=if($r%2){'before','after'}else{'after','before'}
  foreach($part in $Parts){foreach($v in $order){,@($r,$part,$v)}}
}
$piece=Get-Date;$longest=0
foreach($one in $plan){
  $r,$part,$v=$one
  # One part ends after two minutes at the latest, so a piece stays below three.
  if(((Get-Date)-$piece).TotalSeconds -gt 50){Say "Break of $Break seconds";foreach($i in 1..$Break){if(Test-Path $stop){break};Start-Sleep 1};$piece=Get-Date}
  if(Test-Path $stop){Say 'STOPPED: by hand';$end=3;break}
  $s=New-Object Diagnostics.ProcessStartInfo (Join-Path $here "$v\first-request.exe")
  $s.Arguments="$part $v --model $Model";if($Data){$s.Arguments+=' --data "'+$Data+'"'};if($Processor){$s.Arguments+=' --processor'}
  $s.UseShellExecute=$false;$s.CreateNoWindow=$true;$s.RedirectStandardOutput=$true
  $p=[Diagnostics.Process]::Start($s);$read=$p.StandardOutput.ReadToEndAsync();$began=Get-Date
  while(!$p.WaitForExit(500)){
    if((Test-Path $stop) -or ((Get-Date)-$began).TotalMinutes -gt 9){$p.Kill();$p.WaitForExit();Say 'STOPPED: by hand, or the part took too long';$end=3;break}
  }
  $longest=[Math]::Max($longest,((Get-Date)-$piece).TotalSeconds)
  $text=$read.Result.Trim()
  Say "Round $r, $part, $v (exit $($p.ExitCode)):";Say $text
  foreach($line in $text -split "`r?`n"){$f=$line -split "`t";if($f[0] -eq 'TIME'){$all+=[pscustomobject]@{Version=$f[1];What=$f[2];Seconds=[double]::Parse($f[3],[Globalization.CultureInfo]::InvariantCulture);Where=$f[4]}}}
  if($end -or $p.ExitCode -in 2,3){$end=[Math]::Max($end,$p.ExitCode);break} # A reason to stop is a reason for the parts after it too.
  if($p.ExitCode){$end=1}
  Start-Sleep $Rest
}
Say ('The longest piece without a break took {0:0} seconds.' -f $longest)
Say '';Say 'Seconds, lowest to highest:'
foreach($g in $all | Group-Object What){
  Say $g.Name
  foreach($h in $g.Group | Group-Object Version,Where){
    $n=$h.Group.Seconds | Sort-Object
    Say ('  {0,-7} {1} to {2}  {3} ({4} times)' -f $h.Group[0].Version,$n[0],$n[-1],$h.Group[0].Where,@($n).Count)
  }
}
Say 'DONE';exit $end
