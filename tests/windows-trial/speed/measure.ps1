#Requires -Version 7
# Measures the app before and after the speed patches. Run it from a clean copy of the repository
# that has speed.bundle beside this file. Everything it says or shows is made up.
#   pwsh -NoProfile -File measure.ps1 -Out <folder>
param([Parameter(Mandatory)][string]$Out,[int]$Runs=20)
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Force $Out|Out-Null;$Out=(Resolve-Path $Out).Path
git fetch "$PSScriptRoot/speed.bundle" speed-before:speed-before speed-after:speed-after
if($LASTEXITCODE){throw 'Needs main 3b6ded4 or newer.'}
git switch speed-before
# The folder the app itself asks Windows for. An overridden LOCALAPPDATA doesn't change it.
$models=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Drew Orbit\Models'
function Get-Pinned($sha,$url,$to){
    if((Test-Path $to) -and (Get-FileHash $to).Hash -eq $sha){return}
    New-Item -ItemType Directory -Force (Split-Path $to)|Out-Null
    curl.exe -sSL --retry 5 --fail -o $to $url;if($LASTEXITCODE){throw "Download failed: $url"}
    if((Get-FileHash $to).Hash -ne $sha){Remove-Item $to;throw "Wrong checksum: $url"}
}
foreach($line in Get-Content src/speech-models.txt){$p=$line -split ' ';if($p.Count -eq 5 -and $p[2] -in 'vad','tiny.en'){Get-Pinned $p[0] $p[4] "$models\voice\$($p[3])"}}
foreach($line in Get-Content src/strong-models.txt){$p=$line -split '\s+';if($p[1] -in 'model-2B.gguf','vision-2B.gguf'){Get-Pinned $p[0] $p[2] "$models\engine\$($p[1])"}}
dotnet publish src/DrewOrbit.csproj -c Release -r win-x64 --self-contained false -p:GodviewLocal=true -o artifacts/setup
if($LASTEXITCODE){throw 'Build failed'}
$setup=Start-Process artifacts/setup/DrewOrbit.exe '--prepare-local' -PassThru
if(!$setup.WaitForExit(1200000)){$setup.Kill($true);throw 'Setup did not end in 20 minutes'}
"Setup ended with $($setup.ExitCode)"
$own='artifacts/setup/LocalProfile/Drew Orbit';Get-Content "$own/setup.log"
if($setup.ExitCode){throw 'Setup failed'}
# The test build keeps its models beside itself. The measured copy reads the ordinary folder.
Copy-Item "$own/Models/*" (New-Item -ItemType Directory -Force $models) -Recurse -Force
Get-ChildItem $models -Recurse -File|ForEach-Object {"$([Math]::Round($_.Length/1MB)) MB $([IO.Path]::GetRelativePath($models,$_.FullName))"}
# Cases 1 to 3: a labelled button, words in a picture, and a picture only the model understands.
foreach($side in 'before','after'){
    git switch "speed-$side"
    ./tests/request-speed/RequestSpeed.ps1 -Save "$Out/$side.csv" -Model 2B -Runs $Runs -Cases 1,2,3 *>&1|Tee-Object "$Out/$side.txt"
}
./tests/request-speed/RequestSpeed.ps1 -Compare "$Out/before.csv","$Out/after.csv"|Tee-Object "$Out/compare.txt"
