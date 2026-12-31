#Requires -Version 7
# Silent checks for a real PC: no mouse, no keyboard, no sound, no AI model, no window in front, no change in Windows.
# Phrases and talks run on a private desktop with imitation windows, the word lists are plain programs in the background.
# Every part has a time limit and writes its result at once to out\silent.tsv. Low priority, one after another. Usage: Silent.ps1 -Part words
param([ValidateSet('stop','words','phrases','flow','offline','talks')][string]$Part='stop',[string]$Only='')
$ErrorActionPreference='Stop';Set-Location (Resolve-Path "$PSScriptRoot/../..").Path
[Diagnostics.Process]::GetCurrentProcess().PriorityClass='BelowNormal' # What it starts gets the same.
New-Item -ItemType Directory -Force out/logs | Out-Null
$stop='stop-phrases','spoken-repair','steering','speech-turns','risky-names','risky-press','room-stop','close-name'
$words='everyday-requests','meant-form','waiting','request-rules','two-things','fixed-phrases','ways-to-begin','meant-for-me','near-voice','voice-level','mic-health','speech-completion','truncated-replies','task-history','in-front-again','quick-route','quick-actions','quick-questions','windows-settings','own-settings','what-can-you-do','plain-names','voice-trust'
$needApp='said-literally','answer-page','everyday-requests','request-rules','two-things','fixed-phrases','risky-names','what-can-you-do','own-words','quick-route','plain-names','meant-form','risky-press','quick-actions','own-settings'
$bad=0
function Run($name,$file,$list,$minutes){
  $log="out/logs/silent-$name.log";$w=[Diagnostics.Stopwatch]::StartNew()
  $p=Start-Process $file -ArgumentList $list -RedirectStandardOutput $log -RedirectStandardError "$log.err" -PassThru -NoNewWindow;$null=$p.Handle
  if($p.WaitForExit([int]($minutes*60000))){$r=if($p.ExitCode){'FAIL'}else{'PASS'}}else{$p.Kill($true);$r='TIME LIMIT'}
  $l=@(Get-Content $log,"$log.err" -ErrorAction SilentlyContinue | Where-Object {$_.Trim()});if($r -ne 'PASS'){$script:bad++}
  $say=if($r -eq 'PASS'){$l[-1]}else{@($l | Where-Object {$_ -cmatch 'FAIL|WRONG|error|Exception'} | Select-Object -First 3)+$l[-1] -join ' / '}
  "$name`t$r`t$([int]$w.Elapsed.TotalSeconds) s`t$say" | Tee-Object -Append out/silent.tsv
}
$projects=if($Part -eq 'stop'){$stop}elseif($Part -eq 'words'){$words}else{@()}
if($Only){$projects=$Only -split ','}
if(($projects | Where-Object {$needApp -contains $_}) -and !(Test-Path out/app/*.dll)){
  dotnet build src/DrewOrbit.csproj -c Release -o out/app -v q -nologo | Out-Null;if($LASTEXITCODE){throw 'Build failed'}
}
$app=Join-Path (Get-Location) 'out/app'
$env:WINDOWS_DESKTOP_DLLS=(Get-ChildItem "$env:ProgramFiles\dotnet\shared\Microsoft.WindowsDesktop.App\10.*" -Directory | Sort-Object Name | Select-Object -Last 1).FullName
foreach($n in $projects){
  $f=Get-ChildItem "tests/$n" -Filter *.csproj -ErrorAction SilentlyContinue | Select-Object -First 1;if(!$f){continue}
  $a=@('run','-c','Release','--project',"`"$($f.FullName)`"");if($needApp -contains $n){$a+='--',"`"$app`""}
  Run $n 'dotnet' $a $(if($n -eq 'voice-trust'){8}else{3})
}
if($Part -eq 'phrases'){Run 'phrases' 'pwsh' @('-NoProfile','-File','tests/spoken-intent/SpokenIntent.ps1','-Set','All') 5}
if($Part -eq 'flow'){Run 'flow' 'pwsh' @('-NoProfile','-File','tests/windows-flow/WindowsFlow.ps1') 5}
if($Part -eq 'offline'){Run 'offline' 'pwsh' @('-NoProfile','-File','tests/Offline.ps1') 5}
if($Part -eq 'talks'){
  Run 'talks-pointing' 'pwsh' @('-NoProfile','-File','tests/conversation/Conversation.ps1','-List','tests/conversation/pointing.txt') 3
  Run 'talks-fresh' 'pwsh' @('-NoProfile','-File','tests/conversation/Conversation.ps1','-List','tests/conversation/fresh.txt') 3
  Run 'talks' 'pwsh' @('-NoProfile','-File','tests/conversation/Conversation.ps1') 9
}
"$bad failed";exit [int]($bad -gt 0)
