#Requires -Version 7
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
    $source=Get-Content ../../src/FocusRequest.cs -Raw
    $begin=$source.IndexOf('    sealed record FocusCommand(', [StringComparison]::Ordinal)
    $end=$source.IndexOf('    static string FocusName(', [StringComparison]::Ordinal)
    if($begin -lt 0 -or $end -le $begin){throw 'FocusCommand boundaries changed'}
    New-Item -ItemType Directory -Force obj | Out-Null
    "#nullable enable`nusing System.Text.RegularExpressions;`nnamespace DrewOrbit;`npublic static partial class Desktop {`n"+$source.Substring($begin,$end-$begin)+"`n}" | Set-Content obj/FocusCommand.g.cs
    dotnet run --project FocusCommand.csproj -c Release -p:NuGetAudit=false
    if($LASTEXITCODE){throw 'Focus command regression'}
}finally{Pop-Location}
