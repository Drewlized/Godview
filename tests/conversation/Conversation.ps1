#Requires -Version 7
# Runs made-up conversations through the shipped Popup on a pretend PC, and counts how many work.
# Nothing on this computer changes: no window, sound, key or AI model is used.
# -Replies names a file for every answer, one a line.
# -Source reads another revision's src folder, -List another list of conversations. -All also shows the ones that work.
param([string]$Source,[string]$List,[switch]$All,[string]$Replies)
$ErrorActionPreference='Stop'
$extra=@{};if($Source){$extra.Source=$Source}
$env:CONVERSATION_LIST=$List
$rows=@(& "$PSScriptRoot/../spoken-intent/SpokenIntent.ps1" -Flow "$PSScriptRoot/World.cs" -World "$PSScriptRoot/World.ps1" @extra)
if($Replies){$rows | Where-Object {$_ -match '^REPLY\t'} | Set-Content $Replies}
# What a person should not hear: technical words, asking to repeat, long or untrue answers.
$heard=@($rows | Where-Object {$_ -match '^REPLY\t'} | ForEach-Object {$x=$_ -split "`t";[pscustomobject]@{Said=$x[1];Got=$x[2];Answer=$x[4];Bad=$x[6]}})
$poor=@($heard | Where-Object Bad)
foreach($p in $poor | Sort-Object Said,Answer,Bad -Unique){"ANSWER [$($p.Bad)] $($p.Said) got: $($p.Got) «$($p.Answer)»"}
"ANSWERS $($heard.Count-$poor.Count) of $($heard.Count) fine"
$talks=@($rows | Where-Object {$_ -match '^(RIGHT|WRONG)\t'} | ForEach-Object {$x=$_ -split "`t";[pscustomobject]@{Ok=$x[0] -eq 'RIGHT';List=$x[1];Pause=$x[2];Group=$x[3];Number=$x[4];Right=[int]$x[5];Judged=[int]$x[6];Talk=$x[7];Failed=$x[8];Seen=$x[9];Acted=[int]$x[10]}})
# Long sessions: every turn that did not go as wanted, then the count.
$turns=@($rows | Where-Object {$_ -match '^TURN\t'} | ForEach-Object {$x=$_ -split "`t";[pscustomobject]@{List=$x[1];Session=$x[2];Number=$x[3];How=$x[4];Said=$x[5];Wanted=$x[6];Got=$x[7];Reply=$x[8]}})
foreach($t in $turns){if($All -or $t.How -ne 'RIGHT'){"$($t.How) [$($t.Session) $($t.Number)] $($t.Said) > $($t.Wanted) got: $($t.Got)$($t.Reply ? " «$($t.Reply)»" : '')"}}
foreach($g in $turns | Group-Object List){"TOTAL $($g.Name): $(@($g.Group | Where-Object How -eq RIGHT).Count) of $($g.Count) turns right, "+(($g.Group | Where-Object How -ne RIGHT | Group-Object How | Sort-Object Name | ForEach-Object {"$($_.Count) $($_.Name)"}) -join ', ')}
if($turns -and !$talks){return}
if(!$talks){$rows | Out-Host;throw 'No conversations ran'}
foreach($t in $talks){if($All -or !$t.Ok){"$($t.Ok ? 'right' : 'WRONG') $($t.List) $($t.Pause)s [$($t.Group) $($t.Number)] $($t.Talk)";"      at «$($t.Failed)» got: $($t.Seen)"}}
foreach($g in $talks | Group-Object List,Pause,Group){"{0,-32} {1,3} of {2,3}" -f $g.Name,@($g.Group | Where-Object Ok).Count,$g.Count}
foreach($g in $talks | Group-Object List,Pause){$ok=@($g.Group | Where-Object Ok).Count;"{0,-32} {1,3} of {2,3} conversations ({3:P0}), {4} of {5} turns, {6} wrong actions" -f "TOTAL $($g.Name)",$ok,$g.Count,($ok/$g.Count),($g.Group | Measure-Object Right -Sum).Sum,($g.Group | Measure-Object Judged -Sum).Sum,($g.Group | Measure-Object Acted -Sum).Sum}
