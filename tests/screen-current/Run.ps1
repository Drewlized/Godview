#Requires -Version 7
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $source=Get-Content ../../src/ScreenAnswer.cs -Raw
    function Get-ScreenSection([string]$first,[string]$after) {
        $start=$source.IndexOf($first,[StringComparison]::Ordinal)
        $end=$source.IndexOf($after,[StringComparison]::Ordinal)
        if($start -lt 0 -or $end -le $start){throw "ScreenAnswer.cs boundaries changed near $first"}
        $source.Substring($start,$end-$start)
    }
    $topic=Get-ScreenSection 'internal sealed record ScreenTopic(' 'ScreenReading? screenReading;'
    $early=Get-ScreenSection 'sealed class EarlyAnswer(' 'void KeepEarlyAnswer('
    $answer=Get-ScreenSection 'async Task<string?> ScreenAnswer(' 'async Task<ScreenResult?> AnswerFrom('
    New-Item -ItemType Directory -Force obj | Out-Null
    @"
#nullable enable
using System.Drawing;
namespace DrewOrbit;
public partial class Popup {
$topic
$early
$answer
}
"@ | Set-Content obj/ScreenAnswer.g.cs
    dotnet run --project ScreenCurrent.csproj -c Release -p:NuGetAudit=false
    if($LASTEXITCODE){throw 'Screen answer regression'}
} finally {Pop-Location}
