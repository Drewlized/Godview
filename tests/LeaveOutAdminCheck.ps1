#Requires -Version 7
param([Parameter(Mandatory)][string]$Copy)
# For a throwaway copy of the source on a disposable GitHub computer, and nothing else.
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $Copy -notmatch '[\\/]artifacts[\\/]'){throw 'Only for a throwaway copy on a GitHub computer'}
foreach($change in @(@('Desktop.cs','out _) && elevated==0; }','out _); }'),@('WindowReason.cs','elevated!=0?Refusal.Administrator:null','null'))){
    $file=Join-Path $Copy $change[0];$text=Get-Content -Raw $file
    if(($text.Split($change[1]).Count-1) -ne 1){throw "The administrator check in $($change[0]) has moved"}
    Set-Content -NoNewline -Encoding utf8 $file $text.Replace($change[1],$change[2])
}
'Left out in this copy: the administrator check.'
