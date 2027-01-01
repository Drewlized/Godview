# Run the disposable program and its test windows as an ordinary desktop user.
# The runner itself has an elevated token, which Godview correctly rejects.
function Invoke-HostedFocus([string]$Program,[string]$Directory,[string]$Argument) {
    if($env:GITHUB_ACTIONS -cne 'true' -or $env:FOCUS_RUNNER -cne 'github-hosted' -or
        $env:RUNNER_OS -cne 'Windows' -or ![Environment]::UserInteractive) {throw 'Disposable Windows runner required'}
    $name='gv'+[guid]::NewGuid().ToString('N').Substring(0,12)
    $secret=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))+'aA7!'
    $password=ConvertTo-SecureString $secret -AsPlainText -Force
    $account=New-LocalUser -Name $name -Password $password
    try{
        Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
        $dir=(Resolve-Path -LiteralPath $Directory).Path
        $exe=(Resolve-Path -LiteralPath $Program).Path
        $sid=$account.SID.Value
        icacls.exe $dir /grant "*$($sid):(OI)(CI)M" | Out-Null
        if($LASTEXITCODE){throw 'Could not grant fixture output access'}
        icacls.exe (Split-Path -Parent $exe) /grant "*$($sid):(OI)(CI)RX" | Out-Null
        if($LASTEXITCODE){throw 'Could not grant fixture read access'}
        $start=[Diagnostics.ProcessStartInfo]::new($exe)
        $start.UseShellExecute=$false
        $start.UserName=$name
        $start.Domain=[Environment]::MachineName
        $start.Password=$password
        $start.LoadUserProfile=$true
        $start.WorkingDirectory=$dir
        $start.ArgumentList.Add($Argument)
        $start.RedirectStandardOutput=$true
        $start.RedirectStandardError=$true
        $start.Environment.Clear()
        foreach($key in @('SYSTEMROOT','WINDIR','SystemDrive','ProgramFiles','ProgramFiles(x86)','ProgramW6432','PATH','DOTNET_ROOT','GITHUB_ACTIONS','FOCUS_RUNNER','RUNNER_OS','ImageOS','COMPUTERNAME','COMSPEC','PUBLIC','ProgramData')){
            $value=[Environment]::GetEnvironmentVariable($key)
            if($value){$start.Environment[$key]=$value}
        }
        $start.Environment['TEMP']=$dir
        $start.Environment['TMP']=$dir
        $process=[Diagnostics.Process]::Start($start)
        try{
            $output=$process.StandardOutput.ReadToEndAsync()
            $errors=$process.StandardError.ReadToEndAsync()
            if(!$process.WaitForExit(360000)){$process.Kill($true);throw 'Hosted focus test timed out'}
            $output.GetAwaiter().GetResult()
            $errors.GetAwaiter().GetResult()
            if($process.ExitCode){throw "Hosted focus test exited $($process.ExitCode)"}
        }finally{$process.Dispose()}
    }finally{
        Remove-LocalUser -SID $account.SID
        $password.Dispose()
    }
}
