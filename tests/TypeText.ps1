#Requires -Version 7
# Types through GODVIEW's own code into Notepad and a web page. Only for a disposable computer: it uses the real keyboard.
# Windows 11's Notepad belongs to the signed-in user, who is an administrator on GitHub's computers. So the one check for
# administrator windows is off in this test build, and nothing else.
param([switch]$BuildOnly)
$ErrorActionPreference='Stop'
if(!$BuildOnly -and $env:GITHUB_ACTIONS -ne 'true'){throw 'Only for a disposable GitHub computer.'}
$root=Split-Path -Parent $PSScriptRoot
$work=(New-Item -ItemType Directory -Path (Join-Path $root ('artifacts/type-text-'+[guid]::NewGuid().ToString('N')))).FullName
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/TypeText.cs" $work
function Update-Source($file,$old,$new){
    $path=Join-Path $work $file;$s=Get-Content -Raw -LiteralPath $path
    if($s.Split($old).Count -ne 2){throw "Update the trial boundary in $file"}
    Set-Content -LiteralPath $path -Value $s.Replace($old,$new) -Encoding utf8 -NoNewline
}
Update-Source Desktop.cs 'out int elevated,4,out _) && elevated==0' 'out int elevated,4,out _) && elevated>=0'
Update-Source WindowReason.cs 'elevated!=0?Refusal.Administrator' 'elevated<0?Refusal.Administrator'
# Lets the test also show what always typing with keys does.
Update-Source DirectInput.cs 'static bool PutInto(IntPtr h,AutomationElement box,string text){' 'static bool PutInto(IntPtr h,AutomationElement box,string text){ if(TypeText.Keys)return false;'
Push-Location $work
try{
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained true -p:EnableWindowsTargeting=true -p:StartupObject=DrewOrbit.TypeText -o app
    if($LASTEXITCODE){throw 'Build failed'}
    if($BuildOnly){return}
    # A new computer shows a first-use page over everything.
    $cover='WWAHost','UserOOBEBroker','CloudExperienceHostBroker','SearchHost','StartMenuExperienceHost','wsl','wslhost'
    Get-Process $cover -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep 3
    Set-Content typing-note.txt '' -NoNewline
    # On GitHub's Windows 11 computer the name notepad.exe can still open the old one.
    $own=Get-AppxPackage Microsoft.WindowsNotepad
    if($own){Write-Output "Windows' own Notepad $($own.Version)";Start-Process "shell:AppsFolder\$($own.PackageFamilyName)!App"}
    else{Start-Process notepad.exe "`"$work\typing-note.txt`""}
    Start-Sleep 8
    Get-Process $cover -ErrorAction SilentlyContinue | Stop-Process -Force
    $p=Start-Process ./app/DrewOrbit.exe -PassThru
    if(!$p.WaitForExit(600000)){$p.Kill($true);Write-Warning 'The trial timed out'}
    $lines=Get-Content verification.txt;$lines
    if($lines[-1] -ne 'PASS type text'){throw 'Typing test failed'}
}finally{Pop-Location}
