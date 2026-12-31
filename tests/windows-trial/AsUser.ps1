#Requires -Version 7
# Runs a script as a temporary ordinary user on a disposable runner. The runner's own account has administrator
# rights with UAC off, and GODVIEW rightly refuses to control administrator windows.
param([Parameter(Mandatory)][string]$Script,[string[]]$ScriptArgs=@(),[int]$Minutes=50)
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable GitHub runner.'}
$root=(Get-Location).Path;$id='gv'+[guid]::NewGuid().ToString('N').Substring(0,12)
$password=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))+'Aa9!'
$account=New-LocalUser -Name $id -Password (ConvertTo-SecureString $password -AsPlainText -Force)
Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
$home2=(New-Item -ItemType Directory (Join-Path $env:PUBLIC $id)).FullName
foreach($d in 'tmp','local','roaming','nuget'){New-Item -ItemType Directory "$home2/$d" | Out-Null}
foreach($p in $home2,$root){icacls.exe $p /grant "*$($account.SID.Value):(OI)(CI)F" /T /Q | Out-Null}
git config --system --add safe.directory '*'
$s=[Diagnostics.ProcessStartInfo]::new((Get-Command pwsh).Source)
$s.UseShellExecute=$false;$s.LoadUserProfile=$true;$s.UserName=$id;$s.Domain=[Environment]::MachineName;$s.PasswordInClearText=$password;$s.WorkingDirectory=$root
$s.Environment['TEMP']=$s.Environment['TMP']="$home2/tmp";$s.Environment['USERPROFILE']=$home2;$s.Environment['LOCALAPPDATA']="$home2/local";$s.Environment['APPDATA']="$home2/roaming"
$s.Environment['NUGET_PACKAGES']="$home2/nuget";$s.Environment['DOTNET_CLI_HOME']=$home2;$s.Environment['USERNAME']=$id
foreach($k in 'GITHUB_TOKEN','GITHUB_STEP_SUMMARY','GITHUB_ENV','GITHUB_PATH','GITHUB_OUTPUT'){[void]$s.Environment.Remove($k)}
$log="$root/out/as-user.log";New-Item -ItemType Directory -Force "$root/out" | Out-Null
$inner="& '$root/$Script' $($ScriptArgs -join ' ') *>&1 | Out-File -Encoding utf8 '$log'; exit `$LASTEXITCODE"
foreach($a in '-NoProfile','-Command',$inner){$s.ArgumentList.Add($a)}
$p=[Diagnostics.Process]::Start($s)
$ok=$p.WaitForExit($Minutes*60000);if(!$ok){$p.Kill($true)}
if(Test-Path $log){Get-Content $log}
if(!$ok){throw 'Timed out'};exit $p.ExitCode
