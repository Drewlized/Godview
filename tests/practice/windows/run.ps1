$ErrorActionPreference = 'Stop'
if ($env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or ![Environment]::UserInteractive) { throw 'Disposable hosted desktop required' }
$name = 'Practice' + [guid]::NewGuid().ToString('N').Substring(0,8)
$secret = ConvertTo-SecureString ([Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)) + 'aA7!') -AsPlainText -Force
$account = New-LocalUser -Name $name -Password $secret
try {
    Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
    $env:PRACTICE_DIR = "C:\Users\Public\$name"
    Copy-Item tests/practice $env:PRACTICE_DIR -Recurse
    $env:PRACTICE_PROFILE = "C:\Users\$name\AppData\Local\Practice"
    $cred = [pscredential]::new("$env:COMPUTERNAME\$name",$secret)
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
    $listener.Start()
    $env:PRACTICE_PORT = $listener.LocalEndpoint.Port
    $listener.Stop()
    $driver = Start-Process node -ArgumentList 'tests/practice/windows/run.mjs' -NoNewWindow -PassThru
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while (!(Test-Path ready.txt)) {
        if ($driver.HasExited -or $timer.Elapsed.TotalSeconds -gt 30) { throw 'Local test server unavailable' }
        Start-Sleep -Milliseconds 100
    }
    $flags = @("--user-data-dir=$env:PRACTICE_PROFILE",'--no-first-run','--no-default-browser-check',
        '--force-renderer-accessibility','--disable-background-networking','--disable-extensions',
        '--start-maximized','"--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1"',"http://127.0.0.1:$env:PRACTICE_PORT/")
    $browser = Start-Process $env:CHROME -Credential $cred -LoadUserProfile -WorkingDirectory $env:PRACTICE_DIR -ArgumentList $flags -PassThru
    $browser.Id | Set-Content pid.txt
    $driver.WaitForExit()
    if ($driver.ExitCode) { throw "Practice runner returned $($driver.ExitCode)" }
} finally {
    if ($driver -and !$driver.HasExited) { $driver.Kill($true) }
    if ($browser) { $browser.Refresh(); Write-Output "Browser exited $($browser.HasExited) title $($browser.MainWindowTitle)" }
    if ($browser -and !$browser.HasExited) { $browser.Kill($true) }
    Remove-LocalUser -SID $account.SID
}
