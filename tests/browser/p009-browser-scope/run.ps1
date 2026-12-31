#Requires -Version 7
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:GV_RUNNER_ENVIRONMENT -ne 'github-hosted') {
    throw 'This test needs a disposable hosted Windows runner.'
}
if (Get-Process -Name chrome,DrewOrbit -ErrorAction SilentlyContinue) { throw 'Occupied desktop' }
$exe = "$env:ProgramFiles\Google\Chrome\Application\chrome.exe"
Write-Host (Get-Item $exe).VersionInfo.ProductVersion
$name = 'gv' + [guid]::NewGuid().ToString('N').Substring(0,12)
$password = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)) + 'Aa9!'
$account = New-LocalUser -Name $name -Password (ConvertTo-SecureString $password -AsPlainText -Force)
try {
    Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
    $password | & ./artifacts/browser-app/DrewOrbit.exe $exe $name
    if ($LASTEXITCODE) { throw 'Browser scope assertion failed. See preceding case records.' }
} finally {
    Remove-LocalUser -SID $account.SID
}
