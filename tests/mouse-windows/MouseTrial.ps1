#Requires -Version 7
#Requires -RunAsAdministrator
# Moves the real mouse, opens File Explorer and Paint, and swaps the mouse buttons for a moment.
# Only for a disposable computer. Godview refuses programs that run as administrator, so the test
# runs as a temporary ordinary user, which is removed at the end.
param([Parameter(Mandatory)][switch]$DisposableSession,[switch]$BuildOnly)
$ErrorActionPreference='Stop'
if(!$BuildOnly -and (!$DisposableSession -or ![Environment]::UserInteractive)){throw 'Use only an isolated interactive Windows runner.'}
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$id='gv'+[guid]::NewGuid().ToString('N').Substring(0,12)
$base=if($env:PUBLIC){$env:PUBLIC}else{[IO.Path]::GetTempPath()}
$work=(New-Item -ItemType Directory (Join-Path $base $id)).FullName
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/MouseTrial.cs" $work
function Update-Source($file,$old,$new){
    $path=Join-Path $work $file;$s=Get-Content -Raw -LiteralPath $path
    if($s.Split($old).Count -ne 2){throw "Update the trial boundary in $file"}
    Set-Content -LiteralPath $path -Value $s.Replace($old,$new) -Encoding utf8 -NoNewline
}
Get-ChildItem $work -Filter '*.cs' | ForEach-Object {
    $s=Get-Content -Raw -LiteralPath $_
    if($_.Name -ne 'MouseTrial.cs' -and $s.Contains('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)')){
        $s.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','System.IO.Path.GetFullPath("ONLY-FIXTURE")') | Set-Content -LiteralPath $_ -Encoding utf8 -NoNewline
    }
}
Update-Source Popup.cs '    if(args.Contains("--virtual-pointer-target"))' '    if(args.Contains("--mouse-trial-target")){MouseTarget.Run();return;}
    if(args.Contains("--mouse-trial-die")){DieHolding(nint.Parse(args[1]),args[2]);return;}
    if(args.Contains("--virtual-pointer-target"))'
Update-Source Popup.cs 'fieldMode=true;var trial' 'fieldMode=true;check=true;var trial'
Update-Source Popup.cs 'await TypedPaint();' 'await RunMouseTrial();'
# The runner's own File Explorer runs as administrator. A second pass may use it, in this test build only.
Update-Source Desktop.cs '    static bool StandardUser(uint pid)' '    static bool StandardUser(uint pid)=>Environment.GetEnvironmentVariable("GODVIEW_TRIAL_ADMIN")=="1" || ReallyStandard(pid);
    static bool ReallyStandard(uint pid)'
# The model is made up. Everything after its answer is the real code.
Update-Source Brain.cs '=> Generate(prompt,picture,_=>{},token,instructions,goal:goal);' '=> Popup.TrialPlan is {} made ? Task.FromResult(made(instructions,prompt)) : Generate(prompt,picture,_=>{},token,instructions,goal:goal);'
Push-Location $work
try{
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -p:EnableWindowsTargeting=true -o app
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
        $start.UseShellExecute=$false;$start.LoadUserProfile=$true;$start.UserName=$id;$start.Domain=[Environment]::MachineName
        $start.PasswordInClearText=$password;$start.WorkingDirectory=$out;$start.ArgumentList.Add('--verify-typed-paint')
        $p=[Diagnostics.Process]::Start($start)
        if(!$p.WaitForExit(480000)){$p.Kill($true);Write-Warning 'The trial timed out'}
        $keep=New-Item -ItemType Directory -Force (Join-Path $root "artifacts/mouse-windows")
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
            if($lines[-1] -ne 'PASS mouse trial'){$script:bad=$true}
        }
        $bad=$false
        Show-Result $out 'ordinary-user'
        $second=(New-Item -ItemType Directory "$work/second").FullName
        $env:GODVIEW_TRIAL_ADMIN='1'
        try{
            $q=Start-Process "$work/app/DrewOrbit.exe" '--verify-typed-paint' -WorkingDirectory $second -PassThru
            if(!$q.WaitForExit(300000)){$q.Kill($true);Write-Warning 'The second pass timed out'}
        }finally{$env:GODVIEW_TRIAL_ADMIN=$null}
        Show-Result $second 'file-explorer-as-runner'
        if($bad){throw 'The mouse trial did not pass'}
    }finally{
        Get-Process -IncludeUserName | Where-Object UserName -like "*\$id" | Stop-Process -Force -ErrorAction Continue
        Remove-LocalUser -SID $account.SID
    }
}finally{Pop-Location;Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction Continue}
