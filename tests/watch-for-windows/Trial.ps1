#Requires -Version 7
# Builds the real app with the trial in it. It changes nothing in src.
#   Trial.ps1 -Out <folder>                       only build, into <folder>/app
#   Trial.ps1 -Out <folder> -OwnSession           a temporary ordinary account signs in on this computer and runs it
#   Trial.ps1 -Out <folder> -ThisAccount          runs it here, with the check for administrator programs switched off
# The last two move the real mouse. Only for a disposable computer.
param([Parameter(Mandatory)][string]$Out,[switch]$OwnSession,[switch]$ThisAccount)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$Out=(New-Item -ItemType Directory -Force $Out).FullName
$work=(New-Item -ItemType Directory -Force (Join-Path $Out 'source')).FullName
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
# A person at the mouse and keyboard, with a few more things to do.
Copy-Item "$PSScriptRoot/Person.cs","$PSScriptRoot/Practice.cs","$PSScriptRoot/Trial.cs" $work
function Update-Source($file,$old,$new){
    $path=Join-Path $work $file;$s=Get-Content -Raw -LiteralPath $path
    if($s.Split($old).Count -ne 2){throw "Update the trial boundary in $file"}
    Set-Content -LiteralPath $path -Value $s.Replace($old,$new) -Encoding utf8 -NoNewline
}
Update-Source Popup.cs '    if(args.Contains("--virtual-pointer-target"))' '    if(args.Contains("--watch-for-person")){TrialPerson.Run();return;}
    if(args.Contains("--virtual-pointer-target"))'
# The end of a normal start, so everything before it is what the person gets too.
Update-Source Popup.cs '        clock.Start();
' '        clock.Start();
        if(Environment.GetCommandLineArgs().Contains("--watch-for-trial"))_=RunWatchTrial();
'
Update-Source Person.cs '    static IntPtr Window(string title)' '    internal static IntPtr Window(string title)'
Update-Source Person.cs '    static string Title(IntPtr h)' '    internal static string Title(IntPtr h)'
Update-Source Person.cs 'throw new Exception("unknown "+a[0]);' 'return TrialPractice.Act(a);'
Update-Source DelayTurn.cs '        if(IsVisible && session==null && !modal)Caption(message);' '        told.Add(message);
        if(IsVisible && session==null && !modal)Caption(message);'
# What a step really answered, so that a step the routine couldn't confirm can be understood.
Update-Source RoutineTurn.cs '            var (how,why)=RoutineRun.Read(routineSaid??Answer.Text);' '            System.IO.File.AppendAllText("verification.txt","  step · "+step+" · "+Regex.Replace(routineSaid??Answer.Text,"[\r\n]+"," / ")+"\n");
            var (how,why)=RoutineRun.Read(routineSaid??Answer.Text);'
if($ThisAccount){
    # Without User Account Control every program of this account counts as an administrator's.
    Update-Source Desktop.cs '    static bool StandardUser(uint pid)' '    static bool StandardUser(uint pid)=>true;
    static bool StandardUserReal(uint pid)'
}
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:EnableWindowsTargeting=true -o "$Out/app"
if($LASTEXITCODE){throw 'Build failed'}
if(!$OwnSession -and !$ThisAccount){return}
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable hosted computer'}

$result=(New-Item -ItemType Directory -Force (Join-Path $Out 'result')).FullName
$text=Join-Path $result 'verification.txt'
# Empty, or the numbers of the parts to run. After a full run only what failed needs another one.
Copy-Item "$PSScriptRoot/parts.txt" $result
function Wait-Trial([int]$minutes,[int]$first,[scriptblock]$alive){
    $begin=Get-Date
    while(((Get-Date)-$begin).TotalMinutes -lt $minutes){
        Start-Sleep 3
        if(Test-Path $text){if((Get-Content -LiteralPath $text -Tail 1) -match 'watch for · passed='){return}}
        elseif(((Get-Date)-$begin).TotalMinutes -gt $first){throw 'The trial did not begin'}
        if(!(& $alive)){throw 'The trial ended early'}
    }
    throw 'The trial timed out'
}
if($ThisAccount){
    $p=Start-Process "$Out/app/DrewOrbit.exe" -ArgumentList '--watch-for-trial' -WorkingDirectory $result -PassThru
    try{Wait-Trial 20 3 {!$p.HasExited -or (Get-Content -LiteralPath $text -Tail 1) -match 'watch for · passed='}}
    finally{if(!$p.HasExited){$p.Kill($true)};if(Test-Path $text){Get-Content -LiteralPath $text}}
}else{
    # A real sign-in of its own gives the account its own desktop, File Explorer and Settings.
    # The connection stays inside this computer.
    $id='gv'+[guid]::NewGuid().ToString('N').Substring(0,10)
    $password='Aa9!'+[Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(16))
    $account=New-LocalUser -Name $id -Password (ConvertTo-SecureString $password -AsPlainText -Force)
    $task=$null;$client=$null
    try{
        Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
        Add-LocalGroupMember -SID 'S-1-5-32-555' -Member $account
        icacls.exe $Out /grant "*$($account.SID.Value):(OI)(CI)RX" /q | Out-Null
        icacls.exe $result /grant "*$($account.SID.Value):(OI)(CI)M" /q | Out-Null
        function Set-Value($key,$name,$value){if(!(Test-Path $key)){New-Item -Path $key -Force | Out-Null};Set-ItemProperty -Path $key -Name $name -Value $value -Type DWord}
        Set-Value 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server' 'fDenyTSConnections' 0
        Set-Value 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\OOBE' 'DisablePrivacyExperience' 1
        Set-Value 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System' 'EnableFirstLogonAnimation' 0
        Set-Value 'HKCU:\SOFTWARE\Microsoft\Terminal Server Client' 'AuthenticationLevelOverride' 0
        Start-Service TermService
        $task=Register-ScheduledTask -TaskName $id -Trigger (New-ScheduledTaskTrigger -AtLogOn -User "$env:COMPUTERNAME\$id") -Principal (New-ScheduledTaskPrincipal -UserId "$env:COMPUTERNAME\$id" -LogonType Interactive -RunLevel Limited) `
            -Action (New-ScheduledTaskAction -Execute "$Out\app\DrewOrbit.exe" -Argument '--watch-for-trial' -WorkingDirectory $result) -Settings (New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 23))
        cmdkey.exe /generic:TERMSRV/127.0.0.2 "/user:$env:COMPUTERNAME\$id" "/pass:$password" | Out-Null
        $client=Start-Process mstsc.exe -ArgumentList '/v:127.0.0.2','/w:1600','/h:900' -PassThru
        Wait-Trial 20 5 {!$client.HasExited}
    }catch{
        # Why a sign-in failed. The account's random name is the only name in it.
        & { "NOT RUN $_";qwinsta.exe;Get-Process | Where-Object MainWindowTitle | ForEach-Object {"$($_.ProcessName): $($_.MainWindowTitle)"}
            Get-WinEvent -LogName 'Microsoft-Windows-TerminalServices-LocalSessionManager/Operational' -MaxEvents 15 -ErrorAction SilentlyContinue | ForEach-Object {"$($_.Id) $($_.Message -replace '\s+',' ')"}
            if($task){"task "+(Get-ScheduledTaskInfo -TaskName $id).LastTaskResult} } 2>&1 | Out-File (Join-Path $result 'sign-in.txt') -Encoding utf8
        Get-Content (Join-Path $result 'sign-in.txt')
        throw
    }finally{
        if(Test-Path $text){Get-Content -LiteralPath $text}
        if($client -and !$client.HasExited){$client.Kill()}
        cmdkey.exe /delete:TERMSRV/127.0.0.2 | Out-Null
        if($task){Unregister-ScheduledTask -TaskName $id -Confirm:$false -ErrorAction Continue}
        foreach($line in (qwinsta.exe $id 2>$null)){if($line -match "$id\s+(\d+)"){logoff.exe $Matches[1]}}
        Remove-LocalUser -SID $account.SID -ErrorAction Continue
    }
}
if((Get-Content -LiteralPath $text -Tail 1) -notmatch '^PASS watch for'){throw 'Some checks failed'}
