#Requires -Version 7
# Requests that do not name the control, through the real request loop with a made-up AI. Everything happens on a private desktop.
param([string]$Source)
$ErrorActionPreference="Stop"
$root=Split-Path -Parent $PSScriptRoot
if(!$Source){$Source=Join-Path $root "src"}
$work=New-Item -ItemType Directory -Path (Join-Path $root ("artifacts/asked-"+[guid]::NewGuid().ToString("N").Substring(0,10)))
Get-ChildItem $Source -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/PrivateDesktop.ps1","$PSScriptRoot/AskedClickTrial.cs" $work
function Update-Source($file,$old,$new){
    $path=Join-Path $work $file;$s=Get-Content -Raw -LiteralPath $path
    if($s.Split($old).Count -ne 2){throw "Update the trial boundary in $file"}
    Set-Content -LiteralPath $path -Value $s.Replace($old,$new) -Encoding utf8 -NoNewline
}
Push-Location $work
try{
    Get-ChildItem -Filter "*.cs" | ForEach-Object {
        $s=Get-Content -Raw -LiteralPath $_
        $n=$s.Replace("Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)","System.IO.Path.GetFullPath(`"ONLY-FIXTURE`")")
        # A private desktop never has a foreground window. Use the trial window.
        if($_.Name -ne "AskedClickTrial.cs"){$n=[regex]::Replace($n,"(?<!extern (?:IntPtr|nint) )\bGetForegroundWindow\(\)","Popup.TrialForeground()")}
        if($n -ne $s){Set-Content -LiteralPath $_ -Value $n -Encoding utf8 -NoNewline}
    }
    Update-Source Popup.cs '    if(args.Contains("--virtual-pointer-target"))' '    if(args.Contains("--asked-click-target")){AskedClickTarget.Run();return;}
    if(args.Contains("--virtual-pointer-target"))'
    Update-Source Popup.cs "fieldMode=true;var trial" "fieldMode=true;check=true;var trial"
    Update-Source Popup.cs "await TypedPaint();" "await RunAskedTrial();"
    # The person can answer in this check, as in the real app.
    Update-Source Popup.cs "var picked=check || conversationOnly" "var picked=conversationOnly"
    Update-Source Presence.cs ('internal static Activity Measure()
    {'.Replace("`r","")) 'internal static Activity Measure()
    {
        if(true)return new(1,new Point(5,5),Popup.TrialForeground());'
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o app
    if($LASTEXITCODE){throw "Build failed"}
    powershell.exe -NoProfile -File ./PrivateDesktop.ps1
    Get-Content ./run-*/verification.txt
    if((Get-Content ./run-*/verification.txt)[-1] -notmatch "^PASS asked-click"){throw "Asked click trial failed"}
}finally{Pop-Location}
