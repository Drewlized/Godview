#Requires -Version 7
$ErrorActionPreference='Stop'
$source=Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '..\..\src\Brain.cs')
$start=$source.IndexOf('    internal readonly record struct CompletionTiming(')
$end=$source.IndexOf("`n    void StopWorker()",$start)
if($start -lt 0 -or $end -lt $start){throw 'Could not find the production Brain.Complete timing boundary.'}
$body=$source.Substring($start,$end-$start)
$root=Join-Path $env:TEMP ('godview-p016-brain-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root | Out-Null
try{
    @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
</Project>
'@ | Set-Content -LiteralPath (Join-Path $root 'BrainStreamChecks.csproj') -Encoding utf8
    @'
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;
internal static class Remote { internal static string Failure(int status)=>$"HTTP {status}"; }
internal static class Brain {
'@ + $body + @'
}
'@ | Set-Content -LiteralPath (Join-Path $root 'Brain.cs') -Encoding utf8
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'BrainStreamProgram.cs') -Destination (Join-Path $root 'Program.cs')
    dotnet run --project (Join-Path $root 'BrainStreamChecks.csproj') -c Release
    if($LASTEXITCODE){throw 'Production Brain.Complete timing checks failed.'}
}finally{
    $base=[IO.Path]::GetFullPath($env:TEMP).TrimEnd('\')+'\'
    $target=[IO.Path]::GetFullPath($root)
    if($target.StartsWith($base,[StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $target)){
        Remove-Item -LiteralPath $target -Recurse -Force
    }
}
