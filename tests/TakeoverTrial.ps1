#Requires -Version 7
# Default: rehearse with synthetic input on a private desktop.
# -Person: a consenting person uses the real mouse and keyboard. Opens one
# window on their desktop and does nothing until they press Start.
# -Revision: rehearse an earlier commit to confirm the trial can fail.
param([switch]$Person,[string]$Revision)
$ErrorActionPreference='Stop'
if($Person -and $Revision){throw 'Use the current source with a person.'}
$root=Split-Path -Parent $PSScriptRoot
$work=New-Item -ItemType Directory -Path (Join-Path $root ('artifacts/takeover-'+[guid]::NewGuid().ToString('N').Substring(0,10)))
if($Revision){
    git -C $root archive --format=zip -o "$work/source.zip" $Revision src
    if($LASTEXITCODE){throw 'Unknown revision'}
    Expand-Archive "$work/source.zip" "$work/source"
    Get-ChildItem "$work/source/src" -File | Copy-Item -Destination $work
    Remove-Item -Recurse -LiteralPath "$work/source"
}else{Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work}
Copy-Item "$PSScriptRoot/PrivateDesktop.ps1","$PSScriptRoot/TakeoverTrial.cs" $work
function Update-Source($file,$old,$new){
    $path=Join-Path $work $file;$s=Get-Content -Raw -LiteralPath $path
    if($s.Split($old).Count -ne 2){throw "Update the trial boundary in $file"}
    Set-Content -LiteralPath $path -Value $s.Replace($old,$new) -Encoding utf8 -NoNewline
}
Push-Location $work
try{
    $rehearse=if($Person){'false'}else{'true'}
    Get-ChildItem -Filter '*.cs' | ForEach-Object {
        $s=Get-Content -Raw -LiteralPath $_
        if($s.Contains('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)')){
            $s.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','System.IO.Path.GetFullPath("ONLY-FIXTURE")') | Set-Content -LiteralPath $_ -Encoding utf8 -NoNewline
        }
    }
    Update-Source Popup.cs '    if(args.Contains("--virtual-pointer-target"))' '    if(args.Contains("--takeover-target")){TakeoverTarget.Run(args.Contains("--rehearse"));return;}
    if(args.Contains("--virtual-pointer-target"))'
    Update-Source Popup.cs 'fieldMode=true;var trial' 'fieldMode=true;check=true;var trial'
    Update-Source Popup.cs 'await TypedPaint();' "await RunTakeoverTrial($rehearse);"
    if(!$Person){
        Update-Source Presence.cs 'internal static Activity Measure()
    {'.Replace("`r",'') 'internal static Activity Measure()
    {
        if(true)return new(Popup.TrialInput,new Point(5,5),GetForegroundWindow());'
    }
    if(!$Person){
        # A private desktop never has a foreground window. Use the trial window.
        Get-ChildItem -Filter '*.cs' | Where-Object Name -ne 'TakeoverTrial.cs' | ForEach-Object {
            $s=Get-Content -Raw -LiteralPath $_
            $n=[regex]::Replace($s,'(?<!extern (?:IntPtr|nint) )\bGetForegroundWindow\(\)','Popup.TrialForeground()')
            if($n -ne $s){Set-Content -LiteralPath $_ -Value $n -Encoding utf8 -NoNewline}
        }
        Update-Source TakeoverTrial.cs 'if(GetForegroundWindow()!=window)' 'if(TrialForeground()!=window)'
    }
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o app
    if($LASTEXITCODE){throw 'Build failed'}
    if($Person){
        $run=New-Item -ItemType Directory 'run-person'
        $p=Start-Process (Resolve-Path app/DrewOrbit.exe) -ArgumentList '--verify-typed-paint' -WorkingDirectory $run -PassThru
        Write-Output "Trial process $($p.Id) in $run"
        if(!$p.WaitForExit(4500000)){$p.Kill($true);throw 'Trial timed out'}
        Get-Content "$run/verification.txt"
    }else{
        powershell.exe -NoProfile -File ./PrivateDesktop.ps1
        if($LASTEXITCODE){throw 'Private desktop failed'}
    }
    if((Get-Content ./run-*/verification.txt)[-1] -notmatch '^PASS takeover'){throw 'Takeover trial incomplete or failed'}
}finally{Pop-Location}
