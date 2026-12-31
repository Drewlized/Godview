#Requires -Version 7
# Runs made-up conversations through the shipped Popup on a pretend PC, and counts how many work.
# Nothing on this computer changes: no window, sound, key or AI model is used.
# -Source reads another revision's src folder, -List another list of conversations. -All also shows the ones that work.
param([string]$Source,[string]$List,[switch]$All)
$ErrorActionPreference='Stop'
$extra=@{};if($Source){$extra.Source=$Source}
$env:CONVERSATION_LIST=$List
$rows=@(& "$PSScriptRoot/../spoken-intent/SpokenIntent.ps1" -Flow "$PSScriptRoot/World.cs" -World "$PSScriptRoot/World.ps1" @extra)
$talks=@($rows | Where-Object {$_ -match '^(RIGHT|WRONG)\t'} | ForEach-Object {$x=$_ -split "`t";[pscustomobject]@{Ok=$x[0] -eq 'RIGHT';List=$x[1];Pause=$x[2];Group=$x[3];Number=$x[4];Right=[int]$x[5];Judged=[int]$x[6];Talk=$x[7];Failed=$x[8];Seen=$x[9];Acted=[int]$x[10]}})
if(!$talks){$rows | Out-Host;throw 'No conversations ran'}
foreach($t in $talks){if($All -or !$t.Ok){"$($t.Ok ? 'right' : 'WRONG') $($t.List) $($t.Pause)s [$($t.Group) $($t.Number)] $($t.Talk)";"      at «$($t.Failed)» got: $($t.Seen)"}}
foreach($g in $talks | Group-Object List,Pause,Group){"{0,-32} {1,3} of {2,3}" -f $g.Name,@($g.Group | Where-Object Ok).Count,$g.Count}
foreach($g in $talks | Group-Object List,Pause){$ok=@($g.Group | Where-Object Ok).Count;"{0,-32} {1,3} of {2,3} conversations ({3:P0}), {4} of {5} turns, {6} wrong actions" -f "TOTAL $($g.Name)",$ok,$g.Count,($ok/$g.Count),($g.Group | Measure-Object Right -Sum).Sum,($g.Group | Measure-Object Judged -Sum).Sum,($g.Group | Measure-Object Acted -Sum).Sum}
