# Tries every reason to stop, on a Windows computer without a graphics card. The card's readings are made up here,
# but they go the same way as real ones. The driver error is a made-up entry in the list of Windows, so this runs
# only on a computer that is thrown away afterwards, as an administrator.
param([Parameter(Mandatory)][string]$Pack,[Parameter(Mandatory)][string]$Data)
$ErrorActionPreference='Stop'
if(!$env:GITHUB_ACTIONS){throw 'Only on a GitHub computer'}
$script:bad=0
function Check($ok,$name){if($ok){"PASS $name"}else{"FAIL $name";$script:bad++}}
function Start-Part($cards,$cool=2){
  $s=New-Object Diagnostics.ProcessStartInfo "$Pack\after\first-request.exe"
  $s.Arguments="lost after --processor --data `"$Data`" --cool $cool"+$(if($cards){" --pretend $cards"})
  $s.UseShellExecute=$false;$s.CreateNoWindow=$true;$s.RedirectStandardOutput=$true
  $p=[Diagnostics.Process]::Start($s);$p | Add-Member Text $p.StandardOutput.ReadToEndAsync() -PassThru
}
function Wait-Engine{foreach($i in 1..240){if(Get-Process llama-server -ErrorAction Ignore){return $true};Start-Sleep -Milliseconds 250};$false}
function End-Part($p,$code,$words,$name){
  if(!$p.WaitForExit(90000)){$p.Kill();Check $false "$name (it went on)";return}
  $text=$p.Text.Result.Trim();Check ($p.ExitCode -eq $code -and $text.Contains($words)) "$name | exit $($p.ExitCode) $($text -replace '\s+',' ')"
  Start-Sleep 1;Check (!(Get-Process llama-server -ErrorAction Ignore | Where-Object Path -notlike '*pretend*')) "  and no engine is left"
}
End-Part (Start-Part '85*60') 2 "doesn't cool down" 'a hot card: it does not start'
End-Part (Start-Part '40*24,79*200') 3 'at 79 degrees' 'a card that gets hot'
End-Part (Start-Part '40*24') 3 'no readings any more' 'readings that end'

# Another AI engine. Only its name counts, so ping plays it.
$fake=New-Item -ItemType Directory "$env:TEMP\pretend" -Force;Copy-Item "$env:SystemRoot\System32\PING.EXE" "$fake\llama-server.exe"
$other=Start-Process "$fake\llama-server.exe" '-n 200 127.0.0.1' -PassThru -WindowStyle Hidden
End-Part (Start-Part '40*400') 2 'already running' 'another AI engine is open: it does not start'
$other.Kill();$other.WaitForExit()
$p=Start-Part '40*400';$null=Wait-Engine;$other=Start-Process "$fake\llama-server.exe" '-n 200 127.0.0.1' -PassThru -WindowStyle Hidden
End-Part $p 3 'another AI engine' 'another AI engine starts'
Check (!$other.HasExited) '  and that one was left alone';$other.Kill();$other.WaitForExit()

# A window over the whole screen, like a game.
# The first look of a program that was started hidden stays hidden, so it is shown twice.
$game=@'
Add-Type -AssemblyName System.Windows.Forms
$f=New-Object Windows.Forms.Form;$f.Text='Made-up game';$f.FormBorderStyle='None';$f.StartPosition='Manual'
$f.Bounds=[Windows.Forms.Screen]::PrimaryScreen.Bounds;$f.TopMost=$true
$f.Add_Shown({$f.Hide();$f.Show();$f.Activate()})
[Windows.Forms.Application]::Run($f)
'@
Set-Content "$env:TEMP\game.ps1" $game
(New-Object -ComObject Shell.Application).MinimizeAll();Start-Sleep 1
$p=Start-Part '40*400';$null=Wait-Engine
$g=Start-Process powershell "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$env:TEMP\game.ps1`"" -PassThru
End-Part $p 3 'fills a screen' 'a game fills the screen'
End-Part (Start-Part '40*400') 2 'fills a screen' 'a game is open: it does not start'
$g.Kill();$g.WaitForExit()

# The entry that Windows writes when a graphics driver stopped and came back.
if(![Diagnostics.EventLog]::SourceExists('Display')){[Diagnostics.EventLog]::CreateEventSource('Display','System')}
$p=Start-Part '40*400';$null=Wait-Engine
[Diagnostics.EventLog]::WriteEntry('Display','Made-up test entry','Warning',4101)
End-Part $p 3 'driver reported a problem' 'the graphics driver fails'
"$script:bad failed";exit [int]($script:bad -gt 0)
