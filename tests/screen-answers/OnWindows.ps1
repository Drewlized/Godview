#Requires -Version 7
# Builds the reader with the app's own source and shows it every made-up screen. Needs Chrome or Edge, Node 22 and a desktop.
# It opens a browser window with a throwaway profile. It never touches a personal one.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$work=New-Item -ItemType Directory (Join-Path $root ('artifacts/screens-'+[guid]::NewGuid().ToString('N')))
Get-ChildItem "$root/src" -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/OnWindows.cs" $work
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.ScreensOnWindows -p:OutputType=Exe -v q -o "$work/app"
if($LASTEXITCODE){throw 'Build failed'}
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
node "$PSScriptRoot/windows.cjs" "$work/app/DrewOrbit.exe"
if($LASTEXITCODE){throw 'The screens could not be read'}
