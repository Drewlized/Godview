#Requires -Version 7
#Requires -RunAsAdministrator
# Dictates made-up sentences in a test program, Notepad and a web page of its own.
# Only for a disposable computer. Godview refuses programs that run as administrator, so the test
# runs as a temporary ordinary user, which is removed at the end.
param([Parameter(Mandatory)][switch]$DisposableSession,[switch]$BuildOnly,[switch]$OnlyNotepad,[switch]$OnlyBoxes,[switch]$OnlyWriter)
$ErrorActionPreference='Stop'
if(!$BuildOnly -and (!$DisposableSession -or ![Environment]::UserInteractive)){throw 'Use only an isolated interactive Windows runner.'}
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$id='gv'+[guid]::NewGuid().ToString('N').Substring(0,12)
$base=if($env:PUBLIC){$env:PUBLIC}else{[IO.Path]::GetTempPath()}
$work=(New-Item -ItemType Directory (Join-Path $base $id)).FullName
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/DictationTrial.cs" $work
function Update-Source($file,$old,$new){
    $path=Join-Path $work $file;$s=Get-Content -Raw -LiteralPath $path
    if($s.Split($old).Count -ne 2){throw "Update the trial boundary in $file"}
    Set-Content -LiteralPath $path -Value $s.Replace($old,$new) -Encoding utf8 -NoNewline
}
Get-ChildItem $work -Filter '*.cs' | ForEach-Object {
    $s=Get-Content -Raw -LiteralPath $_
    if($_.Name -ne 'DictationTrial.cs' -and $s.Contains('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)')){
        $s.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','System.IO.Path.GetFullPath("ONLY-FIXTURE")') | Set-Content -LiteralPath $_ -Encoding utf8 -NoNewline
    }
}
Update-Source Popup.cs '    if(args.Contains("--virtual-pointer-target"))' '    if(args.Contains("--dictation-trial-target")){DictationTarget.Run();return;}
    if(args.Contains("--virtual-pointer-target"))'
Update-Source Popup.cs 'fieldMode=true;var trial' 'fieldMode=true;check=true;var trial'
Update-Source Popup.cs 'await TypedPaint();' 'await RunDictationTrial();'
# A made-up reader gives the words. The sound reader has its own test.
Update-Source DictationTurn.cs 'voice.Dictated,' 'TrialReader,'
# Windows 11's own Notepad belongs to the signed-in user, who is an administrator on these computers.
# Only for that trial the check for administrator windows is off.
if($OnlyNotepad){
    Update-Source Desktop.cs 'out int elevated,4,out _) && elevated==0' 'out int elevated,4,out _) && elevated>=0'
    Update-Source WindowReason.cs 'elevated!=0?Refusal.Administrator' 'elevated<0?Refusal.Administrator'
}
Push-Location $work
try{
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained $($OnlyNotepad.ToString().ToLower()) -p:EnableWindowsTargeting=true -o app
    if($LASTEXITCODE){throw 'Build failed'}
    if($BuildOnly){Write-Output 'Built only';return}
    $out=(New-Item -ItemType Directory "$work/result").FullName
    if($OnlyNotepad){
        New-Item -ItemType File "$out/only-notepad" | Out-Null
        # The name notepad.exe can still open the old one there.
        $own=Get-AppxPackage Microsoft.WindowsNotepad;if(!$own){throw 'No new Notepad here'}
        Write-Output "Notepad $($own.Version)"
        (New-Object -ComObject Shell.Application).MinimizeAll();Start-Sleep 1
        Start-Process "shell:AppsFolder\$($own.PackageFamilyName)!App";Start-Sleep 8
        $p=Start-Process "$work/app/DrewOrbit.exe" '--verify-typed-paint' -WorkingDirectory $out -PassThru
        if(!$p.WaitForExit(700000)){$p.Kill($true);Write-Warning 'The trial timed out'}
        $lines=Get-Content "$out/verification.txt" | ForEach-Object { $_.Replace($id,'TEST-USER') };$lines
        if($lines[-1] -ne 'PASS dictation trial'){throw 'The dictation trial did not pass'}
        return
    }
    if($OnlyBoxes){
        # Copies of the boxes of Gmail, WhatsApp Web, Discord and Google Docs.
        $boxes=(New-Item -ItemType Directory "$work/boxes").FullName;Copy-Item "$PSScriptRoot/boxes/*" $boxes
        Push-Location $boxes
        try{npm install --no-audit --no-fund --loglevel=error;if($LASTEXITCODE){throw 'npm failed'};node build.mjs;if($LASTEXITCODE){throw 'The page did not build'}}finally{Pop-Location}
        New-Item -ItemType Directory "$out/only-boxes" | Out-Null;Copy-Item "$boxes/page.html","$boxes/boxes.js" "$out/only-boxes"
    }
    if($OnlyWriter){
        # LibreOffice Writer is the closest thing to Word that may run here. It comes from its maker, checked by winget.
        winget install --id TheDocumentFoundation.LibreOffice --exact --source winget --scope machine --silent --accept-package-agreements --accept-source-agreements --disable-interactivity | Select-Object -Last 2
        if(!(Test-Path "$env:ProgramFiles/LibreOffice/program/swriter.exe")){throw 'LibreOffice is not there'}
        $lo=(New-Item -ItemType Directory "$out/only-writer/user").FullName
        Set-Content "$lo/registrymodifications.xcu" '<?xml version="1.0" encoding="UTF-8"?><oor:items xmlns:oor="http://openoffice.org/2001/registry"><item oor:path="/org.openoffice.Office.Common/Misc"><prop oor:name="FirstRun" oor:op="fuse"><value>false</value></prop></item><item oor:path="/org.openoffice.Office.Common/Misc"><prop oor:name="ShowTipOfTheDay" oor:op="fuse"><value>false</value></prop></item><item oor:path="/org.openoffice.Setup/Product"><prop oor:name="ooSetupLastVersion" oor:op="fuse"><value>99.0</value></prop></item></oor:items>'
    }
    $password=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))+'Aa9!'
    $account=New-LocalUser -Name $id -Password (ConvertTo-SecureString $password -AsPlainText -Force)
    try{
        Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
        icacls.exe $out /grant "*$($account.SID.Value):(OI)(CI)M" | Out-Null
        if($LASTEXITCODE){throw 'Cannot prepare the result folder'}
        (New-Object -ComObject Shell.Application).MinimizeAll();Start-Sleep 1
        $start=[Diagnostics.ProcessStartInfo]::new("$work/app/DrewOrbit.exe")
        $start.UseShellExecute=$false;$start.LoadUserProfile=$true;$start.UserName=$id;$start.Domain=[Environment]::MachineName
        $start.PasswordInClearText=$password;$start.WorkingDirectory=$out;$start.ArgumentList.Add('--verify-typed-paint')
        $p=[Diagnostics.Process]::Start($start)
        if(!$p.WaitForExit(2100000)){$p.Kill($true);Write-Warning 'The trial timed out'}
        $keep=New-Item -ItemType Directory -Force (Join-Path $root "artifacts/dictation-windows")
        function Show-Result($from,$name){
            $lines=Get-Content "$from/verification.txt" | ForEach-Object { $_.Replace($id,'TEST-USER') }
            $lines | Set-Content "$keep/$name.txt" -Encoding utf8
            Write-Output "===== $name";$lines
            Get-ChildItem $from -Filter 'shot-*.jpg' | ForEach-Object {
                Copy-Item $_ "$keep/$name-$($_.Name)"
                Write-Output "IMAGE $name-$($_.Name)"
                $b=[Convert]::ToBase64String([IO.File]::ReadAllBytes($_.FullName))
                for($i=0;$i -lt $b.Length;$i+=4000){Write-Output $b.Substring($i,[Math]::Min(4000,$b.Length-$i))}
                Write-Output 'IMAGE-END'
            }
            if($lines[-1] -ne 'PASS dictation trial'){$script:bad=$true}
        }
        $bad=$false
        Show-Result $out $($OnlyWriter ? 'writer' : $OnlyBoxes ? 'boxes' : 'ordinary-user')
        if($bad){throw 'The dictation trial did not pass'}
    }finally{
        Get-Process -IncludeUserName | Where-Object UserName -like "*\$id" | Stop-Process -Force -ErrorAction Continue
        Remove-LocalUser -SID $account.SID
    }
}finally{Pop-Location;Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction Continue}
