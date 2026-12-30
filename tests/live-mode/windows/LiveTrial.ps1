#Requires -Version 7
# Moves the real mouse, presses Esc and plays quiet tones. Only for a disposable computer. Godview refuses programs that run as
# administrator, so the trial runs as a temporary ordinary user, which is removed at the end. The app's source is used unchanged.
# -Capture compares two ways of taking the picture instead.
param([switch]$DisposableSession,[switch]$BuildOnly,[switch]$Capture)
$last=if($Capture){'PASS capture trial'}else{'PASS live trial'}
$ErrorActionPreference='Stop'
if(!$BuildOnly -and (!$DisposableSession -or ![Environment]::UserInteractive)){throw 'Use only an isolated interactive Windows runner.'}
$root=(Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$id='gv'+[guid]::NewGuid().ToString('N').Substring(0,12)
$base=if($env:PUBLIC){$env:PUBLIC}else{[IO.Path]::GetTempPath()}
$work=(New-Item -ItemType Directory (Join-Path $base $id)).FullName
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/*.cs" $work
Push-Location $work
try{
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -p:EnableWindowsTargeting=true -p:StartupObject=DrewOrbit.LiveTrial -o app
    if($LASTEXITCODE){throw 'Build failed'}
    if($BuildOnly){Write-Output 'Built only';return}
    $out=(New-Item -ItemType Directory "$work/result").FullName
    $password=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))+'Aa9!'
    $account=New-LocalUser -Name $id -Password (ConvertTo-SecureString $password -AsPlainText -Force)
    try{
        Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
        icacls.exe $out /grant "*$($account.SID.Value):(OI)(CI)M" | Out-Null
        if($LASTEXITCODE){throw 'Cannot prepare the result folder'}
        (New-Object -ComObject Shell.Application).MinimizeAll();Start-Sleep 1
        $start=[Diagnostics.ProcessStartInfo]::new("$work/app/DrewOrbit.exe")
        if($Capture){$start.ArgumentList.Add('capture')}
        $start.UseShellExecute=$false;$start.LoadUserProfile=$true;$start.UserName=$id;$start.Domain=[Environment]::MachineName
        $start.PasswordInClearText=$password;$start.WorkingDirectory=$out
        $p=[Diagnostics.Process]::Start($start)
        if(!$p.WaitForExit(420000)){$p.Kill($true);Write-Warning 'The trial timed out'}
        if(!(Test-Path "$out/verification.txt")){throw "The trial wrote nothing (exit code $($p.ExitCode))"}
        $lines=Get-Content "$out/verification.txt" | ForEach-Object { $_.Replace($id,'TEST-USER') }
        $lines
        if($lines[-1] -ne $last){throw 'The trial did not pass'}
    }finally{
        Get-Process -IncludeUserName | Where-Object UserName -like "*\$id" | Stop-Process -Force -ErrorAction Continue
        Remove-LocalUser -SID $account.SID
    }
}finally{Pop-Location;Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction Continue}
