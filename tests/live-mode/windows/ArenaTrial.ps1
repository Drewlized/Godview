#Requires -Version 7
# Live mode plays published Skydive-Arena tasks in a real browser. Moves the real mouse and presses keys. Only for a disposable computer.
# Runs as a temporary ordinary user, like LiveTrial.ps1. It downloads the test's files and the speech model and checks both.
param([switch]$DisposableSession,[switch]$BuildOnly,[string]$Tasks='cups,that,stop,duet,courier',[string]$Sets='official')
$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue'
if(!$BuildOnly -and (!$DisposableSession -or ![Environment]::UserInteractive)){throw 'Use only an isolated interactive Windows runner.'}
$root=(Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$id='gv'+[guid]::NewGuid().ToString('N').Substring(0,12)
$base=if($env:PUBLIC){$env:PUBLIC}else{[IO.Path]::GetTempPath()}
$work=(New-Item -ItemType Directory (Join-Path $base $id)).FullName
$code=(New-Item -ItemType Directory "$work/code").FullName
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $code
Copy-Item "$PSScriptRoot/ArenaTrial.cs" $code
Copy-Item "$PSScriptRoot/arena" "$work/runner" -Recurse
Push-Location $code
try{
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -p:EnableWindowsTargeting=true -p:StartupObject=DrewOrbit.ArenaTrial -o "$work/app"
    if($LASTEXITCODE){throw 'Build failed'}
    if($BuildOnly){Write-Output 'Built only';return}

    # The test, one file at a time from its published commit. The runner refuses any file that isn't the reviewed one.
    $list=Get-Content "$work/runner/arena-files.json" -Raw | ConvertFrom-Json -AsHashtable
    foreach($name in $list.files.Keys){
        $to="$work/arena/$name";New-Item -ItemType Directory (Split-Path $to) -Force | Out-Null
        Invoke-WebRequest "https://raw.githubusercontent.com/MiG-NJU/MiniSkydive/$($list.commit)/skydive-arena/$name" -OutFile $to -MaximumRetryCount 4 -RetryIntervalSec 3
        if((Get-FileHash $to).Hash -ne $list.files[$name]){throw "The test's file $name is not the reviewed one"}
    }
    # The speech model and its check sum come from the app's own list.
    $entry=(Get-Content (Join-Path $root 'src/speech-models.txt') | Where-Object {($_ -split ' ')[2] -eq 'zipformer-en'}) -split ' '
    Invoke-WebRequest $entry[-1] -OutFile "$work/speech.tar.bz2" -MaximumRetryCount 4 -RetryIntervalSec 5
    if((Get-FileHash "$work/speech.tar.bz2").Hash -ne $entry[0]){throw 'The speech model is not the one the app would accept'}
    New-Item -ItemType Directory "$work/unpacked","$work/speech" | Out-Null
    & "$env:SystemRoot/System32/tar.exe" -xf "$work/speech.tar.bz2" -C "$work/unpacked"
    if($LASTEXITCODE){throw 'The speech model could not be unpacked'}
    $from=(Get-ChildItem "$work/unpacked" -Directory | Select-Object -First 1).FullName
    foreach($pair in @(('encoder-epoch-99-avg-1-chunk-16-left-128.int8.onnx','encoder.int8.onnx'),('decoder-epoch-99-avg-1-chunk-16-left-128.int8.onnx','decoder.int8.onnx'),('joiner-epoch-99-avg-1-chunk-16-left-128.onnx','joiner.onnx'),('tokens.txt','tokens.txt'))){Copy-Item "$from/$($pair[0])" "$work/speech/$($pair[1])"}
    Remove-Item "$work/unpacked","$work/speech.tar.bz2" -Recurse -Force

    try{Set-DisplayResolution -Width 1920 -Height 1080 -Force -ErrorAction Stop | Out-Null;Start-Sleep 2}catch{Write-Output 'NOTE The display size could not be changed from the script'}
    $node=(Get-Command node -CommandType Application | Select-Object -First 1).Source
    Write-Output "NOTE node $(& $node --version)"
    $out=(New-Item -ItemType Directory "$work/result").FullName
    $password=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))+'Aa9!'
    $account=New-LocalUser -Name $id -Password (ConvertTo-SecureString $password -AsPlainText -Force)
    try{
        Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
        icacls.exe $out /grant "*$($account.SID.Value):(OI)(CI)M" | Out-Null
        if($LASTEXITCODE){throw 'Cannot prepare the result folder'}
        (New-Object -ComObject Shell.Application).MinimizeAll();Start-Sleep 1
        $start=[Diagnostics.ProcessStartInfo]::new("$work/app/DrewOrbit.exe")
        foreach($a in $node,"$work/runner/play.cjs","$work/arena","$work/speech",$Tasks,$Sets){$start.ArgumentList.Add($a)}
        $start.UseShellExecute=$false;$start.LoadUserProfile=$true;$start.UserName=$id;$start.Domain=[Environment]::MachineName
        $start.PasswordInClearText=$password;$start.WorkingDirectory=$out
        $p=[Diagnostics.Process]::Start($start)
        # What it writes appears here at once, so that a run that is cut off still tells something.
        $shown=0;$until=(Get-Date).AddMinutes(5+5*($Tasks -split ',').Count*($Sets -split ',').Count);$lines=@()
        do{
            $ended=$p.WaitForExit(3000)
            if(Test-Path "$out/verification.txt"){
                try{$lines=@(Get-Content "$out/verification.txt" -ErrorAction Stop)}catch{continue}
                for(;$shown -lt $lines.Count;$shown++){$lines[$shown].Replace($id,'TEST-USER')}
            }
        }while(!$ended -and (Get-Date) -lt $until)
        if(!$ended){$p.Kill($true);Write-Warning 'The trial timed out'}
        if(!$lines -or $lines[-1] -notlike 'DONE arena trial*'){throw 'Not every run has a valid score'}
    }finally{
        Get-Process -IncludeUserName | Where-Object UserName -like "*\$id" | Stop-Process -Force -ErrorAction Continue
        Remove-LocalUser -SID $account.SID
    }
}finally{Pop-Location;Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction Continue}
