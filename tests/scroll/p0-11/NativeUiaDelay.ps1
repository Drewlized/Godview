#Requires -Version 7
#Requires -RunAsAdministrator
param([Parameter(Mandatory)][switch]$DisposableSession)
$ErrorActionPreference='Stop'
if(!$DisposableSession -or ![Environment]::UserInteractive){throw 'Use only an isolated interactive Windows runner.'}
$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$install=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$install){throw 'Windows SDK build tools unavailable'}
$vcvars=Join-Path $install 'VC\Auxiliary\Build\vcvars64.bat'
$source=Join-Path $PSScriptRoot 'uia2_delay_probe.cpp'
$work=Join-Path $env:ProgramData ('p011-delay-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$batch=Join-Path $work 'build.cmd'
@(
  '@echo off'
  "call `"$vcvars`""
  'if errorlevel 1 exit /b 1'
  "cd /d `"$work`""
  "cl.exe /nologo /W4 /we4477 /EHsc /std:c++17 `"$source`" /Fe:uia2_delay_probe.exe /link ole32.lib oleaut32.lib uiautomationcore.lib user32.lib psapi.lib"
  'exit /b %errorlevel%'
) | Set-Content -LiteralPath $batch -Encoding ascii
& cmd.exe /d /c $batch
if($LASTEXITCODE){throw 'Native delayed provider build failed'}
$name='gv'+[guid]::NewGuid().ToString('N').Substring(0,12)
$secret=ConvertTo-SecureString ([Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))+'Aa9!') -AsPlainText -Force
$account=New-LocalUser -Name $name -Password $secret
$process=$null
try{
  Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
  $credential=[pscredential]::new("$env:COMPUTERNAME\$name",$secret)
  $stdout=Join-Path $work 'probe.txt';$stderr=Join-Path $work 'error.txt'
  $process=Start-Process -FilePath (Join-Path $work 'uia2_delay_probe.exe') -WorkingDirectory $work -Credential $credential -LoadUserProfile -RedirectStandardOutput $stdout -RedirectStandardError $stderr -PassThru
  if(!$process.WaitForExit(180000)){throw 'Owned native delay probe exceeded diagnostic deadline'}
  Get-Content -LiteralPath $stdout
  if((Get-Item $stderr).Length){Get-Content -LiteralPath $stderr}
  if($process.ExitCode){throw "Native delayed provider fixture failed: $($process.ExitCode)"}
}finally{
  if($process){
    if(!$process.HasExited){$process.Kill();$process.WaitForExit(5000) | Out-Null}
    $process.Dispose()
  }
  Remove-LocalUser -SID $account.SID
  $profile=Get-CimInstance Win32_UserProfile -Filter "SID='$($account.SID.Value)'"
  if($profile -and !$profile.Loaded){try{$profile | Remove-CimInstance -ErrorAction Stop}catch{Write-Warning 'Temporary profile cleanup deferred to VM'}}
  Remove-Item -Recurse -Force -LiteralPath $work
}
