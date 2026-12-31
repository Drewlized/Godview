#Requires -Version 7
# Silent. Says the same requests into two versions of GODVIEW as if the microphone were turned down further and further.
# The recordings are turned down, together with the sound of the room. Windows' own microphone setting is neither read for this
# nor changed. Nothing is carried out: no microphone, loudspeaker, program or AI model is used. About 20 minutes.
#   pwsh tests/spoken-run/Quiet.ps1 -Models <GODVIEW's voice model folder> -Before <src folder of the version before>
# -Levels 10 runs one level only. Without -Before only this version runs. The details are in artifacts/quiet.
param([Parameter(Mandatory)][string]$Models,[string]$Before,[string]$After,[double[]]$Levels=@(100,10,3,1),[string]$List='quiet',[string]$Out)
$ErrorActionPreference='Stop'
if(!$After){$After=(Resolve-Path "$PSScriptRoot/../../src").Path}
if(!$Out){$Out=Join-Path (Resolve-Path "$PSScriptRoot/../..").Path 'artifacts/quiet'}
New-Item -ItemType Directory -Force $Out | Out-Null
$digits=@{one='1';two='2';three='3';four='4';five='5';six='6';seven='7';eight='8';nine='9';ten='10'}
function Words([string]$text){,@([regex]::Matches($text.ToLowerInvariant(),"[a-z0-9']+") | ForEach-Object {if($digits[$_.Value]){$digits[$_.Value]}else{$_.Value}})}
# Words that are missing, wrong or too many.
function Wrong([string[]]$want,[string[]]$got){
    $row=[int[]](0..$got.Count)
    for($i=1;$i -le $want.Count;$i++){
        $last=$row[0];$row[0]=$i
        for($j=1;$j -le $got.Count;$j++){$keep=$row[$j];$row[$j]=[Math]::Min([Math]::Min($row[$j],$row[$j-1])+1,$last+[int]($want[$i-1] -cne $got[$j-1]));$last=$keep}
    }
    $row[$got.Count]
}
$versions=@(if($Before){'before'};'after')
$table=foreach($level in $Levels){foreach($version in $versions){
    $gain=$level/100;$rows=@()
    # A failed line is a result here, not a reason to stop.
    try{& "$PSScriptRoot/SpokenRun.ps1" -Models $Models -Set $List -WordsOnly -Trace -Gain $gain -Noise (.0006*$gain) -Source $(if($version -eq 'before'){$Before}else{$After}) | ForEach-Object {$rows+="$_"}}catch{$rows+="STOPPED: $_"}
    $rows | Set-Content (Join-Path $Out "$level-$version.txt") -Encoding utf8
    $said=@($rows | ForEach-Object {if($_ -match 'SAID\|([01])\|([^|]*)\|(.*)$'){[pscustomobject]@{Ok=[int]$Matches[1];Line=$Matches[2];Taken=$Matches[3]}}})
    $words=0;$wrong=0;foreach($s in $said){$want=Words $s.Line;$words+=$want.Count;$wrong+=Wrong $want (Words $s.Taken)}
    [pscustomobject][ordered]@{Microphone="$level%";Version=$version;Whole="$(@($said | Where-Object Ok).Count) of $($said.Count)";WrongWords=$(if($words){"$([Math]::Round(100*$wrong/$words))%"}else{'-'})
        Nothing=@($said | Where-Object {!$_.Taken}).Count;SaidTooLow=@($rows | Where-Object {$_ -match 'microphone too soft'}).Count;Finished=!($rows -match '^STOPPED: (?!.*exit)')}
}}
$table | Format-Table -AutoSize | Out-String -Width 200 | Tee-Object (Join-Path $Out 'result.txt')
