#Requires -Version 7
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
    $brain=Get-Content ../../src/Brain.cs -Raw
    $start=$brain.IndexOf('    internal sealed class IncompleteReplyException')
    $end=$brain.IndexOf('    // Private to one StreamReader.')
    if($start -lt 0 -or $end -le $start){throw 'Brain settlement or transport boundaries changed.'}
    New-Item -ItemType Directory -Force obj | Out-Null
    "#nullable enable`nusing System.IO;`nusing System.Diagnostics;`nnamespace DrewOrbit;`nstatic partial class Brain {`n"+$brain.Substring($start,$end-$start)+"`n}" | Set-Content obj/Brain.g.cs
    dotnet run --project Wait.csproj -c Release -p:NuGetAudit=false
    if($LASTEXITCODE){throw 'Provider regression'}
}finally{Pop-Location}
