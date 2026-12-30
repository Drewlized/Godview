#Requires -Version 7
# Runs whole conversations about Wi-Fi, brightness, music and Windows problems through the shipped
# Popup on a private desktop. Recorders stand in for the hardware, so nothing on this PC changes.
param([string]$Source,[switch]$Trace)
$ErrorActionPreference='Stop'
$extra=@{Trace=$Trace};if($Source){$extra.Source=$Source}
& "$PSScriptRoot/../spoken-intent/SpokenIntent.ps1" -Flow "$PSScriptRoot/WindowsFlow.cs" @extra
