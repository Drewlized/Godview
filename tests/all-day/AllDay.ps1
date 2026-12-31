#Requires -Version 7
# Runs a made-up day through the real app, over and over, and judges whether it grew or got slower.
# Patch makes a copy in which the microphone, the models and everything that would act on the computer are stand-ins.
# Only for a disposable GitHub computer: it opens windows, clicks in them and loads the processor for a long time.
param([double]$Minutes=40,[int]$Seed=1,[ValidateSet(0,1,2)][int]$Part=0,[switch]$Shown,[switch]$Idle)
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable GitHub runner.'}
$project=(Resolve-Path "$PSScriptRoot/../..").Path
$work=Join-Path $project ('artifacts/all-day-'+[guid]::NewGuid().ToString('N').Substring(0,10))
$code=1
function Invoke-Dotnet{
    $said=& dotnet @args 2>&1
    if($LASTEXITCODE){$said | Out-String | Write-Output;throw "dotnet $($args[0]) failed"}
}
try{
    Invoke-Dotnet run -c Release --project "$PSScriptRoot/patch" '--' $work
    Invoke-Dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -o "$work/app"
    Invoke-Dotnet publish "$PSScriptRoot/stand-in" -c Release -r win-x64 --self-contained false -o "$work/app/engine"
    New-Item -ItemType Directory "$work/run" | Out-Null
    Push-Location "$work/run"
    # The pipe makes PowerShell wait for a program with windows, and shows its lines as they come.
    try{& "$work/app/Godview.exe" --all-day-control ($Minutes.ToString([cultureinfo]::InvariantCulture)) $Seed ($Idle ? 9 : $Part) ($Shown ? 'shown' : 'hidden') | ForEach-Object{$_};$code=$LASTEXITCODE}
    finally{Pop-Location}
}catch{$_ | Out-String | Write-Output}
finally{Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue}
exit $code
