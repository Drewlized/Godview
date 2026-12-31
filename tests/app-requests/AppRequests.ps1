#Requires -Version 7
param([string]$Source,[string]$List="$PSScriptRoot/open.txt",[string]$Screens,[switch]$All)
$ErrorActionPreference='Stop'
$extra=@{};if($Source){$extra.Source=$Source}
$none=[IO.Path]::GetTempFileName();$env:CONVERSATION_LIST=$none;$env:APP_REQUESTS=(Resolve-Path $List).Path
$env:APP_SCREENS=$Screens ? (Resolve-Path $Screens).Path : ''
try{$rows=@(& "$PSScriptRoot/../spoken-intent/SpokenIntent.ps1" -Flow "$PSScriptRoot/../conversation/World.cs" -World "$PSScriptRoot/AppScreen.ps1" @extra)}
finally{$env:APP_SCREENS='';Remove-Item $none;$env:CONVERSATION_LIST='';$env:APP_REQUESTS=''}
$seen=@($rows | Where-Object {$_ -match "^(RIGHT|ASKED|NOT DONE|MODEL|WRONG)`t"})
if(!$seen){$rows | Out-Host;throw 'Nothing ran'}
$seen | Where-Object {$All -or $_ -notmatch '^(RIGHT|ASKED)'} | Write-Output
foreach($g in $seen | Group-Object {($_ -split "`t")[1]}){"{0,-9} {1,3} requests: {2}" -f $g.Name,$g.Count,(($g.Group | Group-Object {($_ -split "`t")[0]} | Sort-Object Name | ForEach-Object {"$($_.Count) $($_.Name)"}) -join ', ')}
"TOTAL     {0,3} requests: {1}" -f $seen.Count,(($seen | Group-Object {($_ -split "`t")[0]} | Sort-Object Name | ForEach-Object {"$($_.Count) $($_.Name)"}) -join ', ')
