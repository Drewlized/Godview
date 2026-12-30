#Requires -Version 7
# "trial" runs the real windows against the build without and with the changes. "tests" runs the test programs and scripts.
param([Parameter(Mandatory)][ValidateSet('trial','tests','rest')][string]$Part)
$ErrorActionPreference='Continue'
if($env:GITHUB_ACTIONS -ne 'true'){throw 'Only for a disposable GitHub runner.'}
$bad=0
function Step($name,[scriptblock]$run,[int]$show=25,[switch]$live){
  $w=[Diagnostics.Stopwatch]::StartNew();$lines=@(& $run 2>&1 | ForEach-Object {if($live){Write-Host "  $_"};"$_"});$code=$LASTEXITCODE
  $word=if($code -eq 0){'PASS'}else{'FAIL'};if($code){$script:bad++}
  Write-Host "@ $name $word $([int]$w.Elapsed.TotalSeconds)s"
  $wrong=@($lines | Where-Object {$_ -cmatch 'FAIL|Exception|error '} | Select-Object -First 30);if($code){$wrong | ForEach-Object {Write-Host "! $_"}}
  if($show){$lines | Select-Object -Last $show | ForEach-Object {Write-Host "  $_"}}
}
if($Part -eq 'trial'){
  $trial='artifacts/trial/Trial.dll';$window='artifacts/window/notepad.exe'
  Step 'real windows, before the changes' {dotnet $trial artifacts/before/DrewOrbit.dll $window measure} 0 -live
  Step 'real windows, with the changes' {dotnet $trial artifacts/program/DrewOrbit.dll $window require} 0 -live
}elseif($Part -eq 'rest'){
  Step 'display-words' {dotnet run -c Release --project tests/display-words -- artifacts/program} 4
  # Three Bluetooth checks failed in the first run. The build without the changes shows whether they are new.
  Step 'WindowsFlow, before the changes' {pwsh -NoProfile -File artifacts/base/tests/windows-flow/WindowsFlow.ps1} 12
  Step 'WindowsFlow, with the changes' {pwsh -NoProfile -File tests/windows-flow/WindowsFlow.ps1} 12
}else{
  foreach($n in 'last-check','planner-steps','live-capture','voice-trust'){Step $n {dotnet run -c Release --project "tests/$n"} 4}
  foreach($n in 'Obstruction','HitTest','TabStep','StalledControls'){Step $n {pwsh -NoProfile -File "tests/$n.ps1"} 12}
  Step 'WindowsFlow' {pwsh -NoProfile -File tests/windows-flow/WindowsFlow.ps1} 12
  Step 'Offline' {pwsh -NoProfile -File tests/Offline.ps1} 20
}
exit ([Math]::Min($bad,1))
