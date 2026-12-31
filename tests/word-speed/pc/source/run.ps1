# Measures how soon spoken words would show in GODVIEW's bar on this computer. It plays no sound, opens no window and no
# microphone, and changes nothing outside this folder. About 10 minutes. Start it hidden:
#   powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File run.ps1 [-Data <folder that holds "Drew Orbit\Models\voice">]
# Without -Data it reads the speech models of the installed app. The result is result.txt beside this file.
param([string]$Data='',[switch]$Twice)
$ErrorActionPreference='Stop'
$here=Split-Path -Parent $MyInvocation.MyCommand.Path;$out=Join-Path $here 'result.txt'
if(!$Data){$Data=[Environment]::GetFolderPath('LocalApplicationData')}
if(!(Test-Path (Join-Path $Data 'Drew Orbit\Models\voice\parakeet\encoder.int8.onnx'))){'FAILED: no speech models under the data folder' | Out-File $out -Encoding utf8;exit 1}
$env:GODVIEW_DATA=$Data
function Say($text){$text | Out-File $out -Append -Encoding utf8}
function Measure-It($name,$rest){
  $s=New-Object Diagnostics.ProcessStartInfo (Join-Path $here 'app\word-speed.exe')
  $s.Arguments='"'+(Join-Path $here 'sounds')+'" '+$rest;$s.UseShellExecute=$false;$s.CreateNoWindow=$true;$s.RedirectStandardOutput=$true
  $s.EnvironmentVariables['PARTS']='1';$s.EnvironmentVariables['PART']='0'
  $p=[Diagnostics.Process]::Start($s);$read=$p.StandardOutput.ReadToEndAsync()
  if(!$p.WaitForExit(300000)){$p.Kill();Say "$name FAILED: over 5 minutes";return}
  Say "$name (exit $($p.ExitCode)):";Say $read.Result.Trim()
}
'GODVIEW word speed' | Out-File $out -Encoding utf8
$cpu=Get-CimInstance Win32_Processor | Select-Object -First 1
Say ("Processor: "+$cpu.Name.Trim()+", "+$cpu.NumberOfCores+" cores, "+$cpu.NumberOfLogicalProcessors+" threads, busy "+$cpu.LoadPercentage+"% at the start")
Say ("Graphics: "+((Get-CimInstance Win32_VideoController | ForEach-Object {$_.Name+' '+$_.DriverVersion}) -join '; '))
Say ("AI chip: "+((Get-CimInstance Win32_PnPEntity -Filter "PNPClass='ComputeAccelerator'" | ForEach-Object Name) -join '; '))
# With -Twice everything runs again in the opposite order, because a small computer's times swing.
$order=@('before','after','after-careful','first-words');if($Twice){$order+='first-words','after-careful','after','before'}
foreach($v in $order){
  Copy-Item (Join-Path $here "versions\$v\DrewOrbit.dll") (Join-Path $here 'app\DrewOrbit.dll') -Force
  Measure-It $v ('"'+(Join-Path $here "$v.tsv")+'"')
}
Measure-It 'reading time by threads' 'threads'
Say 'DONE'
