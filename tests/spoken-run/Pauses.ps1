#Requires -Version 7
# Silent. Says requests with a pause in the middle into two versions of GODVIEW, in quiet and over a video, at this PC's own
# speed and with its own voice models. Counts the requests that stayed whole and how long whole ones take. Nothing is carried
# out: no microphone, loudspeaker, program or AI model is used. About 25 minutes.
#   pwsh tests/spoken-run/Pauses.ps1 -Models <GODVIEW's voice model folder> -Before <src folder of the version before>
# -Places quiet runs only that half. -List runs another list of this folder. The details are in artifacts/pauses.
param([Parameter(Mandatory)][string]$Models,[Parameter(Mandatory)][string]$Before,[string]$After,[string]$List='pauses',[string]$Out,[string[]]$Places=@('quiet','video'))
$ErrorActionPreference='Stop'
if(!$After){$After=(Resolve-Path "$PSScriptRoot/../../src").Path}
if(!$Out){$Out=Join-Path (Resolve-Path "$PSScriptRoot/../..").Path 'artifacts/pauses'}
New-Item -ItemType Directory -Force $Out | Out-Null
$table=foreach($place in $Places){foreach($version in 'before','after'){
    $more=@{};if($place -eq 'video'){$more.Behind=.18;$more.Learn=$true}
    $rows=@()
    # A failed line is a result here, not a reason to stop.
    try{& "$PSScriptRoot/SpokenRun.ps1" -Models $Models -Set $List -WordsOnly -Source $(if($version -eq 'before'){$Before}else{$After}) @more | ForEach-Object {$rows+="$_"}}catch{$rows+="STOPPED: $_"}
    $rows | Set-Content (Join-Path $Out "$place-$version.txt") -Encoding utf8
    $said=@($rows | ForEach-Object {if($_ -match 'SAID\|([01])\|([^|]*)\|(.*)$'){[pscustomobject]@{Ok=[int]$Matches[1];Line=$Matches[2];Taken=$Matches[3]}}})
    $time=@{};foreach($r in $rows){if($r -match 'TIME\|(-?\d+)\|(.*)$'){$time[$Matches[2]]=[int]$Matches[1]}}
    $ms={param($these) $t=@($these | Where-Object Ok | ForEach-Object {$time[$_.Line]} | Where-Object {$_ -ge 0} | Sort-Object);if($t.Count){$t[[int][Math]::Floor(($t.Count-1)/2)]}else{'-'}}
    $half=@($said | Where-Object Line -match '\[500\]');$full=@($said | Where-Object Line -match '\[1000\]');$whole=@($said | Where-Object Line -notmatch '\[\d+\]')
    [pscustomobject]@{Where=$place;Version=$version;HalfSecond="$(@($half | Where-Object Ok).Count) of $($half.Count)";Second="$(@($full | Where-Object Ok).Count) of $($full.Count)";
        NoPause="$(@($whole | Where-Object Ok).Count) of $($whole.Count)";NoPauseMs=& $ms $whole;PausedMs=& $ms ($half+$full);Finished=!($rows -match '^STOPPED: (?!.*exit)')}
}}
$table | Format-Table | Out-String -Width 200 | Tee-Object (Join-Path $Out 'result.txt')
