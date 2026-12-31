#Requires -Version 7
# Moves the real mouse, presses Esc and plays quiet tones. Only for a disposable computer. Godview refuses programs that run as
# administrator, so the trial runs as a temporary ordinary user, which is removed at the end. The app's source is used unchanged.
# -Glide tries slow scrolling, zooming and sliders in Edge and in a window of its own.
# -Slide lets another button slide in at the worst moment, in a window of its own and in Edge. About three minutes.
# -React tries quick reactions (press when it appears, skip ads, a color, a game, scroll until) in Edge. About eight minutes.
# -Capture compares two ways of taking the picture instead. Windows starts its capture service only for the person who is signed in, so
# this one runs as the runner's own account. That one is an administrator, so the copy used for it, and only that copy, skips this one rule.
param([switch]$DisposableSession,[switch]$BuildOnly,[switch]$Capture,[switch]$Glide,[switch]$Slide,[switch]$React)
$last=if($Capture){'PASS capture trial'}elseif($Glide){'PASS glide trial'}elseif($Slide){'PASS slide trial'}elseif($React){'PASS react trial'}else{'PASS live trial'}
$ErrorActionPreference='Stop'
if(!$BuildOnly -and (!$DisposableSession -or ![Environment]::UserInteractive)){throw 'Use only an isolated interactive Windows runner.'}
$root=(Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$id='gv'+[guid]::NewGuid().ToString('N').Substring(0,12)
$base=if($env:PUBLIC){$env:PUBLIC}else{[IO.Path]::GetTempPath()}
$work=(New-Item -ItemType Directory (Join-Path $base $id)).FullName
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/*.cs" $work
if($Capture){
    $rule='elevated==0';$text=[IO.File]::ReadAllText("$work/Desktop.cs")
    if([regex]::Matches($text,[regex]::Escape($rule)).Count -ne 1){throw 'The rule about administrators has changed'}
    [IO.File]::WriteAllText("$work/Desktop.cs",$text.Replace($rule,'elevated>=0'))
}
Push-Location $work
try{
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -p:EnableWindowsTargeting=true -p:StartupObject=DrewOrbit.LiveTrial -o app
    if($LASTEXITCODE){throw 'Build failed'}
    if($BuildOnly){Write-Output 'Built only';return}
    $out=(New-Item -ItemType Directory "$work/result").FullName
    if($Capture){
        Get-Service CaptureService* | ForEach-Object { "NOTE service $($_.Name -replace '_.*','_*') $($_.Status)" }
        (New-Object -ComObject Shell.Application).MinimizeAll();Start-Sleep 1
        $p=Start-Process "$work/app/DrewOrbit.exe" -ArgumentList capture -WorkingDirectory $out -PassThru
        if(!$p.WaitForExit(420000)){$p.Kill($true);Write-Warning 'The trial timed out'}
        if(!(Test-Path "$out/verification.txt")){throw "The trial wrote nothing (exit code $($p.ExitCode))"}
        $lines=Get-Content "$out/verification.txt";$lines
        if($lines[-1] -ne $last){throw 'The trial did not pass'}
        return
    }
    $password=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))+'Aa9!'
    $account=New-LocalUser -Name $id -Password (ConvertTo-SecureString $password -AsPlainText -Force)
    try{
        Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
        icacls.exe $out /grant "*$($account.SID.Value):(OI)(CI)M" | Out-Null
        if($LASTEXITCODE){throw 'Cannot prepare the result folder'}
        (New-Object -ComObject Shell.Application).MinimizeAll();Start-Sleep 1
        $start=[Diagnostics.ProcessStartInfo]::new("$work/app/DrewOrbit.exe")
        if($Glide){$start.ArgumentList.Add('glide')}
        if($Slide){$start.ArgumentList.Add('slide')}
        if($React){$start.ArgumentList.Add('react');Copy-Item "$PSScriptRoot/../practice.html" $out}
        $start.UseShellExecute=$false;$start.LoadUserProfile=$true;$start.UserName=$id;$start.Domain=[Environment]::MachineName
        $start.PasswordInClearText=$password;$start.WorkingDirectory=$out
        $p=[Diagnostics.Process]::Start($start)
        if(!$p.WaitForExit($(if($React){900000}else{420000}))){$p.Kill($true);Write-Warning 'The trial timed out'}
        if(!(Test-Path "$out/verification.txt")){throw "The trial wrote nothing (exit code $($p.ExitCode))"}
        $lines=Get-Content "$out/verification.txt" | ForEach-Object { $_.Replace($id,'TEST-USER') }
        $lines
        if($lines[-1] -ne $last){throw 'The trial did not pass'}
    }finally{
        Get-Process -IncludeUserName | Where-Object UserName -like "*\$id" | Stop-Process -Force -ErrorAction Continue
        Remove-LocalUser -SID $account.SID
    }
}finally{Pop-Location;Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction Continue}
