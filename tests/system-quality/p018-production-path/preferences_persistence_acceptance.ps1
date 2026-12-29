$ErrorActionPreference = 'Stop'
$repo = (git -C $PSScriptRoot rev-parse --show-toplevel).Trim()
$work = Join-Path $repo "artifacts/preferences-persistence-$env:GITHUB_RUN_ID"
$source = Join-Path $work 'source'
$app = Join-Path $work 'app'
New-Item -ItemType Directory -Force $source,$app | Out-Null
Get-ChildItem (Join-Path $repo 'src') -File | Copy-Item -Destination $source
Copy-Item (Join-Path $PSScriptRoot 'preferences_persistence_acceptance.cs') (Join-Path $source 'PreferencesPersistenceAcceptance.cs')
dotnet publish (Join-Path $source 'DrewOrbit.csproj') -c Release -r win-x64 --self-contained false -o $app -p:StartupObject=DrewOrbit.PreferencesPersistenceAcceptance -p:OutputType=Exe
if ($LASTEXITCODE -ne 0) { throw "Preferences acceptance harness build failed: $LASTEXITCODE" }
$exe = Join-Path $app 'DrewOrbit.exe'
& $exe
if ($LASTEXITCODE -ne 0) { throw "Preferences persistence acceptance failed: $LASTEXITCODE" }
