#Requires -Version 7
# Builds the reader with the app's own source and shows it every made-up screen. Needs Chrome or Edge, Node 22 and a desktop.
# It opens a browser window with a throwaway profile. It never touches a personal one.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$work=New-Item -ItemType Directory (Join-Path $root ('artifacts/screens-'+[guid]::NewGuid().ToString('N')))
Get-ChildItem "$root/src" -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/OnWindows.cs" $work
# Everything on a hosted computer runs as administrator, which GODVIEW refuses to look at. Only this throwaway copy looks all the same.
if($env:SCREENS_HOSTED -eq '1'){
    $from='static bool StandardUser(uint pid)';$desk=Get-Content -Raw "$work/Desktop.cs"
    if(($desk -split [regex]::Escape($from)).Count -ne 2){throw 'The administrator check was not found once.'}
    $desk.Replace($from,"static bool StandardUser(uint pid)=>true;`n    static bool RealStandardUser(uint pid)")|Set-Content -NoNewline "$work/Desktop.cs"
}
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.ScreensOnWindows -p:OutputType=Exe -v q -o "$work/app"
if($LASTEXITCODE){throw 'Build failed'}
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
node "$PSScriptRoot/windows.cjs" "$work/app/Godview.exe"
if($LASTEXITCODE){throw 'The screens could not be read'}
