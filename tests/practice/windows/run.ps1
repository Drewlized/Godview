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
    $flags = @("--user-data-dir=$env:PRACTICE_PROFILE",'--no-first-run','--no-default-browser-check',
        '--force-renderer-accessibility','--disable-background-networking','--disable-extensions',
        '--remote-debugging-port=0','--start-maximized','"--host-resolver-rules=MAP * ~NOTFOUND"','about:blank')
    $browser = Start-Process $env:CHROME -Credential $cred -LoadUserProfile -WorkingDirectory $env:PRACTICE_DIR -ArgumentList $flags -PassThru
    $env:BROWSER_PID = $browser.Id
    node tests/practice/windows/run.mjs
    if ($LASTEXITCODE) { throw "Practice runner returned $LASTEXITCODE" }
} finally {
    if ($browser -and !$browser.HasExited) { $browser.Kill($true) }
    Remove-LocalUser -SID $account.SID
}
