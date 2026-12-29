param([Parameter(Mandatory)][string]$PublishedAppDir)
$ErrorActionPreference = 'Stop'
$repo = (git -C $PSScriptRoot rev-parse --show-toplevel).Trim()
$work = Join-Path $env:RUNNER_TEMP "p018-preferences-ui-$env:GITHUB_RUN_ID"
New-Item -ItemType Directory -Force $work, (Join-Path $repo 'artifacts') | Out-Null
$project = Join-Path $PSScriptRoot 'preferences-ui-acceptance/PreferencesUiAcceptance.csproj'
dotnet publish $project -c Release -r win-x64 --self-contained false -o $work
if ($LASTEXITCODE -ne 0) { throw "Published-assembly UIA harness build failed: $LASTEXITCODE" }
$exe = Join-Path $work 'PreferencesUiAcceptance.exe'
& $exe (Resolve-Path $PublishedAppDir).Path 2>&1 | Tee-Object -FilePath (Join-Path $repo 'artifacts/preferences-ui-acceptance.log')
if ($LASTEXITCODE -ne 0) { throw "Published WPF settings UI acceptance failed: $LASTEXITCODE" }
