#Requires -Version 7
# Builds the reader with the app's own source and shows it every made-up screen. Needs Chrome or Edge, Node 22 and a desktop.
# It opens a browser window with a throwaway profile. It never touches a personal one.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$work=New-Item -ItemType Directory (Join-Path $root ('artifacts/screens-'+[guid]::NewGuid().ToString('N')))
Get-ChildItem "$root/src" -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/OnWindows.cs" $work
# Hosted computers run every window as an administrator window. Only that one check is off, in this copy.
$d=[IO.File]::ReadAllText("$work/Desktop.cs");$c='out int elevated,4,out _) && elevated==0';if(!$d.Contains($c)){throw 'Update the elevation check'};[IO.File]::WriteAllText("$work/Desktop.cs",$d.Replace($c,'out int elevated,4,out _) && elevated>=0'))
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.ScreensOnWindows -p:OutputType=Exe -v q -o "$work/app"
if($LASTEXITCODE){throw 'Build failed'}
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
node "$PSScriptRoot/windows.cjs" "$work/app/DrewOrbit.exe"
if($LASTEXITCODE){throw 'The screens could not be read'}
