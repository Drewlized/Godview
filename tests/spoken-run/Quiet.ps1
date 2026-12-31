#Requires -Version 7
# Silent. Says the same requests into two versions of GODVIEW as if the microphone were turned down further and further.
# The recordings are turned down, together with the sound of the room. Windows' own microphone setting is neither read for this
# nor changed. Nothing is carried out: no microphone, loudspeaker, program or AI model is used.
#   pwsh tests/spoken-run/Quiet.ps1 -Part 1 -Models <GODVIEW's voice model folder> -Before <src folder of the version before>
# Part 1 is a microphone at 10%, 2 at 1%, 3 at 3% and 4 at 100%. Each takes about 6 minutes and never more than -Minutes (8).
# Without -Part all four run, one after another.
# Then, or with Ctrl+C, it ends what it started itself and removes its own temporary folder. Without -Before only this version
# runs, in half the time. The details are in artifacts/quiet.
param([Parameter(Mandatory)][string]$Models,[string]$Before,[string]$After,[ValidateRange(1,4)][int]$Part,[double[]]$Levels=@(10,1,3,100),[double]$Minutes=8,[string]$List='quiet',[string]$Out)
$ErrorActionPreference='Stop'
if($Part){$Levels=@(@(10,1,3,100)[$Part-1])}
if($Before){$Before=(Resolve-Path $Before).Path}
$Models=(Resolve-Path $Models).Path
if(!$After){$After=(Resolve-Path "$PSScriptRoot/../../src").Path}
$artifacts=Join-Path (Resolve-Path "$PSScriptRoot/../..").Path 'artifacts'
if(!$Out){$Out=Join-Path $artifacts 'quiet'}
New-Item -ItemType Directory -Force $Out | Out-Null
$Out=(Resolve-Path $Out).Path
$there=@(Get-ChildItem $artifacts -Directory -Filter 'spoken-*').FullName
$shell=(Get-Process -Id $PID).Path
# Only programs that run from a temporary folder of this very test, and only those folders.
function Clear-Own{
    foreach($folder in @(Get-ChildItem $artifacts -Directory -Filter 'spoken-*' | Where-Object FullName -notin $there)){
        Get-Process | Where-Object {$_.Path -and $_.Path.StartsWith($folder.FullName+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)} | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 300;Remove-Item -LiteralPath $folder.FullName -Recurse -Force -ErrorAction SilentlyContinue
    }
}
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
$run=$null
try{$table=foreach($level in $Levels){$limit=[DateTime]::UtcNow.AddMinutes($Minutes);foreach($version in $versions){
    $gain=$level/100;$log=Join-Path $Out "$level-$version.txt";Remove-Item $log -ErrorAction SilentlyContinue
    $left=[int]($limit-[DateTime]::UtcNow).TotalMilliseconds;$done=$false
    if($left -gt 0){
        $ask=[Diagnostics.ProcessStartInfo]::new($shell);$ask.WorkingDirectory=$artifacts;$ask.UseShellExecute=$false
        # It writes into a file by itself, and the compiler leaves no helper of its own running.
        $ask.Environment['QUIET_ASK']=@{Script="$PSScriptRoot/SpokenRun.ps1";Log=$log;Ask=@{Models=$Models;Set=$List;WordsOnly=$true;Trace=$true;Gain=$gain;Noise=.0006*$gain;Source=$(if($version -eq 'before'){$Before}else{$After})}} | ConvertTo-Json -Compress
        $ask.Environment['MSBUILDDISABLENODEREUSE']='1';$ask.Environment['DOTNET_CLI_USE_MSBUILD_SERVER']='0';$ask.Environment['UseSharedCompilation']='false'
        foreach($x in '-NoProfile','-Command','$q=$env:QUIET_ASK | ConvertFrom-Json -AsHashtable;$ask=$q.Ask;& $q.Script @ask *> $q.Log'){$ask.ArgumentList.Add($x)}
        $run=[Diagnostics.Process]::Start($ask);try{$run.PriorityClass='BelowNormal'}catch{}
        # Short waits, so that Ctrl+C is noticed at once.
        while(!$run.WaitForExit(200)){if([DateTime]::UtcNow -gt $limit){break}}
        $done=$run.HasExited;if(!$done){$run.Kill($true);[void]$run.WaitForExit(5000)}
        $run=$null;Clear-Own
    }
    $rows=@(if(Test-Path $log){Get-Content $log -Encoding utf8})
    $said=@($rows | ForEach-Object {if($_ -match 'SAID\|([01])\|([^|]*)\|(.*)$'){[pscustomobject]@{Ok=[int]$Matches[1];Line=$Matches[2];Taken=$Matches[3]}}})
    $words=0;$wrong=0;foreach($s in $said){$want=Words $s.Line;$words+=$want.Count;$wrong+=Wrong $want (Words $s.Taken)}
    [pscustomobject][ordered]@{Microphone="$level%";Version=$version;Whole="$(@($said | Where-Object Ok).Count) of $($said.Count)";WrongWords=$(if($words){"$([Math]::Round(100*$wrong/$words))%"}else{'-'})
        Nothing=@($said | Where-Object {!$_.Taken}).Count;SaidTooLow=@($rows | Where-Object {$_ -match 'microphone too soft'}).Count;Finished=$done -and [bool]($rows -match '^Passed \d+, failed')}
}}}finally{if($run -and !$run.HasExited){$run.Kill($true)};Clear-Own}
$table | Format-Table -AutoSize | Out-String -Width 200 | Tee-Object (Join-Path $Out 'result.txt')
exit 0 # Lost requests are a result here and no error.
