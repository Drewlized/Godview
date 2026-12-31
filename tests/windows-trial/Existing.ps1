#Requires -Version 7
# Runs the repository's own Windows tests one by one on a disposable runner and keeps going after a failure.
# Results: out/existing-<group>.tsv (test, result, seconds, last line) and out/logs/<test>.log
param([Parameter(Mandatory)][string]$Group,[string]$App='artifacts/program')
$ErrorActionPreference='Continue'
if($env:GITHUB_ACTIONS -ne 'true'){throw 'Only for a disposable GitHub runner.'}
$root=(Resolve-Path "$PSScriptRoot/../..").Path;Set-Location $root
New-Item -ItemType Directory -Force out/logs | Out-Null
$appDir=(Resolve-Path $App).Path;$dll=Join-Path $appDir 'Godview.dll'
$scripts=@{
  Offline=@('tests/Offline.ps1');WindowsFlow=@('tests/windows-flow/WindowsFlow.ps1');SpokenIntent=@('tests/spoken-intent/SpokenIntent.ps1','-Set','All')
  FeatureTrial=@('tests/history-watch-hold/FeatureTrial.ps1');Takeover=@('tests/TakeoverTrial.ps1');Obstruction=@('tests/Obstruction.ps1')
  HitTest=@('tests/HitTest.ps1');StalledControls=@('tests/StalledControls.ps1');WindowReasons=@('tests/window-reasons/WindowReasons.ps1')
  VerticalTabs=@('tests/vertical-tabs/VerticalTabs.ps1');TabStep=@('tests/TabStep.ps1');WindowsFaults=@('tests/WindowsFaults.ps1','-Part','quick')
  Setup=@('tests/setup-reliability/Run.ps1');FastHelper=@('tests/FastHelper.ps1');Grounding=@('tests/Grounding.ps1');Conversation=@('tests/conversation/Conversation.ps1');ConversationFresh=@('tests/conversation/Conversation.ps1','-List','tests/conversation/fresh.txt');ConversationPointing=@('tests/conversation/Conversation.ps1','-List','tests/conversation/pointing.txt');DialogButton=@('tests/dialog-button/DialogButton.ps1')
}
# The spoken phrase list five times in a row, to see which phrases change between runs.
1..5 | ForEach-Object {$scripts["SpokenIntent-$_"]=$scripts.SpokenIntent}
$groups=@{
  intent=@(1..5 | ForEach-Object {"SpokenIntent-$_"})
  around=@('Takeover','Grounding');conversation=@('Conversation','ConversationFresh','ConversationPointing')
  'flow-switches-on'=@('WindowsFlow','SpokenIntent')
  moved=@('Grounding','Takeover','Obstruction','FeatureTrial')
  grounding=@('Grounding')
  trial=@('FeatureTrial')
  flow=@('Offline','WindowsFlow','SpokenIntent');windows=@('Obstruction','HitTest','StalledControls','TabStep','WindowReasons','VerticalTabs','DialogButton')
  features=@('FeatureTrial','Takeover','WindowsFaults','Setup','FastHelper')
}
# Projects that need the built app. Everything else runs without arguments.
$folderArg='everyday-requests','heard-replies','private-text','request-rules','what-can-you-do','audio-hardware-cli','preferences-ui-acceptance','skydive-behaviors','fixed-phrases','no-numbers','two-things','risky-names','odd-input','own-words','quick-route','bookmark-page','unsaved-tab','quick-actions','quick-windows','own-settings','risky-press','page-says-turn'
$dllArg='explorer-tabs','spoken-apps','display-sheet-integration','window-placement','clipboard-mark','desktop'
# Need models, recordings or a second account. Listed as skipped, never as passed.
$skip='explorer-tabs','busy-listening','personal-apps','reply-pictures','stream-compare','paced','wasapi','tab-identity','inference-load','two-things-unseen','real-session','spoken-path','quick-voice','engine-rest','windows-intent','near-voice-alone','bookmark-page','unsaved-tab'
$rows=@()
function Invoke-Test($name,$file,$argList,$minutes=12){
  $log="out/logs/$name.log";$watch=[Diagnostics.Stopwatch]::StartNew()
  $p=Start-Process $file -ArgumentList $argList -RedirectStandardOutput $log -RedirectStandardError "$log.err" -PassThru -NoNewWindow
  $null=$p.Handle
  if(!$p.WaitForExit($minutes*60000)){$p.Kill($true);$result='TIMEOUT'}else{$result=if($p.ExitCode -eq 0){'PASS'}else{'FAIL'}}
  if(Test-Path "$log.err"){Get-Content "$log.err" | Add-Content $log;Remove-Item "$log.err"}
  $lines=@(Get-Content $log -ErrorAction SilentlyContinue | Where-Object {$_.Trim()})
  $last=if($result -eq 'PASS'){$lines[-1]}else{(@($lines | Where-Object {$_ -match 'FAIL|error|Exception|throw|incomplete'}|Select-Object -First 1)+@($lines[-1]))[0]}
  $last=("$last" -replace '\x1b\[[0-9;]*m','' -replace '\t',' ');if($last.Length -gt 220){$last=$last.Substring(0,220)}
  $script:rows+="$name`t$result`t$([int]$watch.Elapsed.TotalSeconds)`t$last";Write-Host $script:rows[-1]
  if($name -like 'SpokenIntent*'){$lines | Where-Object {$_ -cmatch '^(WRONG|MISS|MISSED|MODEL)\b'} | ForEach-Object {Write-Host "@I $name $_"}}
  if($name -like 'Conversation*'){$lines | Where-Object {$_ -cmatch '^(TOTAL|WRONG|      at)'} | ForEach-Object {Write-Host "@C $_"}}
  if($result -ne 'PASS'){
    Write-Host "::group::$name in full"
    $bad=@($lines | Where-Object {$_ -cmatch 'FAIL|WRONG|MISSED|Exception|error '} | Select-Object -First 60);$bad | ForEach-Object {Write-Host "! $_"}
    Write-Host '--- end of the log';$lines | Select-Object -Last 150 | ForEach-Object {Write-Host $_};Write-Host '::endgroup::'
  }
}
if($groups.ContainsKey($Group)){
  foreach($n in $groups[$Group]){
    if(!(Test-Path $scripts[$n][0])){$rows+="$n`tABSENT`t0`tnot in this version";continue}
    Invoke-Test $n 'pwsh' (@('-NoProfile','-File')+$scripts[$n])
  }
}else{
  if($Group -notmatch '^projects'){throw "No group $Group"}
  $script:at=0
  $env:P010_RUNNER='github-hosted'
  $env:WINDOWS_DESKTOP_DLLS=(Get-ChildItem "$env:ProgramFiles\dotnet\shared\Microsoft.WindowsDesktop.App\10.*" -Directory | Sort-Object Name | Select-Object -Last 1).FullName
  foreach($p in Get-ChildItem tests -Recurse -Filter *.csproj | Where-Object FullName -notmatch '\\(bin|obj)\\' | Sort-Object FullName){
    $n=$p.Directory.Name
    if($Group -match '^projects-(\d)-of-(\d)$' -and ($script:at++ % [int]$Matches[2]) -ne [int]$Matches[1]){continue}
    if($Group -eq 'projects-words' -and $n -notin 'voice-trust','spoken-repair','stop-phrases','truncated-replies','speech-completion','task-history','task-recall','in-front-again','pointer-glide','risky-names','speech-turns','steering','fixed-phrases','main-voice','room-stop','meant-for-me','near-voice','mic-health','asked','two-things','odd-input','voice-level','speech-draft','quick-route','quick-actions','windows-settings','ways-to-begin','close-name','echo-guard','echo-correlation','everyday-requests','request-rules'){continue}
    if($Group -eq 'projects-screen' -and $n -notin 'odd-input','page-says-turn','screen-answers','second-check','second-check-turn','early-answer','private-text','everyday-requests','due-action','voice-trust','own-words','spoken-repair'){continue}
    if($skip -contains $n){$rows+="$n`tSKIPPED`t0`tneeds models, recordings or a second account";continue}
    $a=@('run','-c','Release','--project',"`"$($p.FullName)`"")
    if($folderArg -contains $n){$a+='--',"`"$appDir`""}elseif($dllArg -contains $n){$a+='--',"`"$dll`""}elseif($n -eq 'hidden-cover'){$a+='--','src'}
    Invoke-Test $n 'dotnet' $a 6
  }
}
Get-ChildItem artifacts -Recurse -Filter verification.txt -ErrorAction SilentlyContinue | ForEach-Object {Copy-Item $_ ("out/logs/"+($_.FullName.Substring($root.Length+1) -replace '[\\/]','_'))}
$rows | Set-Content "out/existing-$Group.tsv"
if($env:GITHUB_STEP_SUMMARY){
"### $Group`n`n| Test | Result | Seconds | Last line |`n|---|---|---|---|" | Add-Content $env:GITHUB_STEP_SUMMARY
$rows | ForEach-Object {'| '+(($_ -replace '\|','/') -split "`t" -join ' | ')+' |'} | Add-Content $env:GITHUB_STEP_SUMMARY}
if($rows -match "`t(FAIL|TIMEOUT)`t"){exit 1}
