#Requires -Version 7
# Silent. Says requests with a pause in the middle into two versions of GODVIEW, in quiet and over a video, at this PC's own
# speed and with its own voice models. Counts the requests that stayed whole and how long whole ones take. Nothing is carried
# out: no microphone, loudspeaker, program or AI model is used. About 25 minutes.
#   pwsh tests/spoken-run/Pauses.ps1 -Models <GODVIEW's voice model folder> -Before <src folder of the version before>
# -List rooms has "um", restarts and a second person. -Places quiet runs only that half. The details are in artifacts/pauses.
# Without -Before only the new version runs, which takes half the time.
param([Parameter(Mandatory)][string]$Models,[string]$Before,[string]$After,[string]$List='pauses',[string]$Out,[string[]]$Places=@('quiet','video'))
$ErrorActionPreference='Stop'
if(!$After){$After=(Resolve-Path "$PSScriptRoot/../../src").Path}
if(!$Out){$Out=Join-Path (Resolve-Path "$PSScriptRoot/../..").Path 'artifacts/pauses'}
New-Item -ItemType Directory -Force $Out | Out-Null
$table=foreach($place in $Places){foreach($version in @(if($Before){'before'})+'after'){
    $more=@{};if($place -eq 'video'){$more.Behind=.18;$more.Learn=$true}
    $rows=@()
    # A failed line is a result here, not a reason to stop.
    try{& "$PSScriptRoot/SpokenRun.ps1" -Models $Models -Set $List -WordsOnly -Trace -Source $(if($version -eq 'before'){$Before}else{$After}) @more | ForEach-Object {$rows+="$_"}}catch{$rows+="STOPPED: $_"}
    $rows | Set-Content (Join-Path $Out "$place-$version.txt") -Encoding utf8
    $said=@($rows | ForEach-Object {if($_ -match 'SAID\|([01])\|([^|]*)\|(.*)$'){[pscustomobject]@{Ok=[int]$Matches[1];Line=$Matches[2];Taken=$Matches[3]}}})
    $time=@{};foreach($r in $rows){if($r -match 'TIME\|(-?\d+)\|(.*)$'){$time[$Matches[2]]=[int]$Matches[1]}}
    $ms={param($these) $t=@($these | Where-Object Ok | ForEach-Object {$time[$_.Line]} | Where-Object {$_ -ne -1} | Sort-Object);if($t.Count){$t[[int][Math]::Floor(($t.Count-1)/2)]}else{'-'}}
    $kind={param($line) if($line -match '\{'){'OtherPerson'}elseif($line -match '\[500\]'){'HalfSecond'}elseif($line -match '\[1000\]'){'Second'}elseif($line -match '\b(um|uh)\b'){'Um'}elseif($line -match '^(\w+)( \w+)?, \1\b'){'Restart'}else{'Whole'}}
    $row=[ordered]@{Where=$place;Version=$version}
    foreach($k in 'HalfSecond','Second','Um','Restart','OtherPerson','Whole'){$these=@($said | Where-Object {(& $kind $_.Line) -eq $k});if($these.Count){$row[$k]="$(@($these | Where-Object Ok).Count) of $($these.Count)"}}
    $row.WholeMs=& $ms @($said | Where-Object {(& $kind $_.Line) -eq 'Whole'});$row.OtherMs=& $ms @($said | Where-Object {(& $kind $_.Line) -ne 'Whole'})
    $row.VideoTaken=@($rows | Where-Object {$_ -match 'ALONE\|.*\w'}).Count;$row.Finished=!($rows -match '^STOPPED: (?!.*exit)')
    [pscustomobject]$row
}}
$table | Format-Table -AutoSize | Out-String -Width 200 | Tee-Object (Join-Path $Out 'result.txt')
exit 0 # Lost requests are the result.
