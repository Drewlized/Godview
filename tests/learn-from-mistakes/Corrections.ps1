#Requires -Version 7
# Corrections through the shipped app on a pretend PC. Nothing on this computer changes. -All also shows the ones that work.
param([switch]$All)
$ErrorActionPreference='Stop'
$env:CONVERSATION_LIST="$PSScriptRoot/corrections.txt"
$rows=@(& "$PSScriptRoot/../spoken-intent/SpokenIntent.ps1" -Flow "$PSScriptRoot/../conversation/World.cs" -World "$PSScriptRoot/World.ps1")
$bad=0;$n=0
foreach($r in $rows | Where-Object {$_ -match '^(RIGHT|WRONG)\t'}){$x=$r -split "`t";$n++;if($x[0] -ne 'RIGHT'){$bad++};if($All -or $x[0] -ne 'RIGHT'){"$($x[0]) $($x[2])s [$($x[3])] $($x[7])`n   at «$($x[8])» got: $($x[9])"}}
if(!$n){$rows | Out-Host;throw 'Nothing ran'}
"$($n-$bad) of $n conversations right"
if($bad){exit 1}
