#Requires -Version 7
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
$reasons=[System.Collections.Generic.List[string]]::new()
Add-Type -AssemblyName System.Windows.Forms
Add-Type @'
using System.Runtime.InteropServices;
public static class P018Dpi { [DllImport("user32.dll")] public static extern uint GetDpiForSystem(); }
'@
$screens=@([System.Windows.Forms.Screen]::AllScreens | ForEach-Object { [ordered]@{device=$_.DeviceName;primary=$_.Primary;bounds=@{x=$_.Bounds.X;y=$_.Bounds.Y;width=$_.Bounds.Width;height=$_.Bounds.Height};workingArea=@{x=$_.WorkingArea.X;y=$_.WorkingArea.Y;width=$_.WorkingArea.Width;height=$_.WorkingArea.Height}} })
try{$systemDpi=[P018Dpi]::GetDpiForSystem()}catch{$systemDpi=$null}
$session=(Get-Process -Id $PID).SessionId
$interactive=[Environment]::UserInteractive
$explorer=@(Get-Process explorer -ErrorAction SilentlyContinue | Where-Object SessionId -eq $session)
$busy=@(Get-Process chrome,DrewOrbit -ErrorAction SilentlyContinue | Where-Object SessionId -eq $session)
$chrome="$env:ProgramFiles\Google\Chrome\Application\chrome.exe"
$desktopOpen=$false
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class P018Desktop {
 [DllImport("user32.dll",SetLastError=true)] public static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
 [DllImport("user32.dll",SetLastError=true)] public static extern bool CloseDesktop(IntPtr h);
}
'@
$h=[P018Desktop]::OpenInputDesktop(0,$false,0x0100)
if($h -ne [IntPtr]::Zero){$desktopOpen=$true;[void][P018Desktop]::CloseDesktop($h)}
$assets=@('catalog.tsv','symbols.dat','wespeaker_en_voxceleb_resnet34.onnx','smart-turn-v3.2-cpu.onnx')
$missing=@($assets | Where-Object {!(Test-Path (Join-Path (Split-Path -Parent $App) $_) -PathType Leaf)})
$modelReady=$env:GODVIEW_TEST_MODEL_READY -eq '1';$modelDir=$env:GODVIEW_MODEL_ASSET_DIR
$modelDirReady=[bool]($modelDir -and (Test-Path $modelDir -PathType Container) -and (@(Get-ChildItem $modelDir -File -ErrorAction SilentlyContinue).Count -gt 0))
if(!$interactive -or $session -eq 0){$reasons.Add('No interactive user session (UserInteractive=false or session 0).')}
if(!$explorer.Count){$reasons.Add('No Explorer shell in this runner session.')}
if(!$desktopOpen){$reasons.Add('OpenInputDesktop failed; session locked, disconnected, or inaccessible.')}
if($busy.Count){$reasons.Add('Existing Chrome or DrewOrbit process in this session; no process was touched.')}
if(!(Test-Path $App -PathType Leaf)){$reasons.Add("Published app missing: $App")}
if(!(Test-Path $chrome -PathType Leaf)){$reasons.Add("Chrome missing: $chrome")}
if($missing.Count){$reasons.Add('Published runtime assets missing: '+($missing -join ', '))}
if(!$modelReady){$reasons.Add('GODVIEW_TEST_MODEL_READY is not 1; model/provider readiness not attested.')}
if(!$modelDirReady){$reasons.Add('GODVIEW_MODEL_ASSET_DIR unset, empty, or invalid.')}
$result=[ordered]@{utc=[DateTime]::UtcNow.ToString('o');session=$session;interactive=$interactive;explorer=$explorer.Count;inputDesktopOpen=$desktopOpen;existingProcesses=@($busy | ForEach-Object {$_.ProcessName});screens=$screens;systemDpi=$systemDpi;chromeInstalled=(Test-Path $chrome);appExists=(Test-Path $App);missingRuntimeAssets=$missing;modelReady=$modelReady;modelAssetDirectoryReady=$modelDirReady;blockedReasons=@($reasons)}
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Output) | Out-Null
$result | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $Output -Encoding utf8
$result | ConvertTo-Json -Depth 5 | Write-Output
if($reasons.Count){Write-Output 'P018_PREFLIGHT=BLOCKED';exit 2}
Write-Output 'P018_PREFLIGHT=READY';exit 0
