#Requires -Version 7
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$work=New-Item -ItemType Directory -Path (Join-Path $root ('artifacts/obstruction-'+[guid]::NewGuid().ToString('N')))
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/PrivateDesktop.ps1","$PSScriptRoot/Obstruction.cs","$PSScriptRoot/ObstructionPartial.cs","$PSScriptRoot/ObstructionInFront.cs" $work
# One check needs a window that gives no picture at all.
$path=Join-Path $work 'Operator.cs';$s=[IO.File]::ReadAllText($path);$old='captured=PrintWindow(h,dc,2);'
if($s.Split($old).Count -ne 2){throw "Update the test: $old"}
[IO.File]::WriteAllText($path,$s.Replace($old,'captured=!Obstruction.NoPicture && PrintWindow(h,dc,2);'))
Push-Location $work
try {
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.Obstruction -o app
    if($LASTEXITCODE){throw 'Fixture build failed'}
    powershell.exe -NoProfile -File ./PrivateDesktop.ps1
    if($LASTEXITCODE -or (Get-Content ./run-*/verification.txt)[-1] -ne 'PASS obstruction'){throw 'Obstruction test failed'}
}finally{Pop-Location}
