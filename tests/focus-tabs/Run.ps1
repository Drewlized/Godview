#Requires -Version 7
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
    function Get-TabSection([string]$file,[string]$head,[string]$tail){
        $text=Get-Content "../../src/$file" -Raw
        $start=$text.IndexOf($head,[StringComparison]::Ordinal)
        $end=$text.IndexOf($tail,[StringComparison]::Ordinal)
        if($start -lt 0 -or $end -le $start){throw "Tab helper boundaries changed in $file"}
        $text.Substring($start,$end-$start)
    }
    $geometry=Get-TabSection Recovery.cs 'internal static T[] StripTabs<T>' 'static string CurrentTabKey('
    $name=Get-TabSection TabFocus.cs 'internal static string TabName(' 'internal static string FocusNamedTab('
    New-Item -ItemType Directory -Force obj | Out-Null
    @"
using System.Text.RegularExpressions;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop {
$geometry
$name
}
"@ | Set-Content obj/TabHelpers.g.cs
    dotnet run -c Release --project FocusTabs.csproj -p:NuGetAudit=false
    if($LASTEXITCODE){throw 'Tab regression'}
}finally{Pop-Location}
