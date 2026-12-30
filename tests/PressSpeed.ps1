#Requires -Version 7
param([switch]$DisposableSession)
# How long a list of presses takes: before, with the shorter way to the first press, and with the shorter pause too. ONLY for a disposable GitHub
# computer. It uses the visible desktop with a small window, a page in Edge and Notepad. No model, microphone or network.
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or ![Environment]::UserInteractive){throw 'Only for a disposable GitHub computer'}
$root=Split-Path -Parent $PSScriptRoot
$apps=foreach($which in 'before','first','after'){
    $work=New-Item -ItemType Directory -Path (Join-Path $root ('artifacts/press-speed-'+$which+'-'+[guid]::NewGuid().ToString('N').Substring(0,10)))
    Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
    Copy-Item "$PSScriptRoot/PressSpeedTrial.cs" $work
    # Everything on GitHub's computers runs as administrator. Only this throwaway copy leaves that check out.
    & "$PSScriptRoot/LeaveOutAdminCheck.ps1" $work | Out-Host
    if($which -eq 'before'){
        # The old loop let the button settle first and began the app's checks after that.
        $old='(step.Do!=KnownDo.Press || inbox.Opened!=opened)';$s=[IO.File]::ReadAllText("$work/FastLoop.cs")
        if($s.Split($old).Count -ne 2){throw 'Update this test: FastLoop.cs changed'}
        [IO.File]::WriteAllText("$work/FastLoop.cs",$s.Replace($old,'true'))
    }
    if($which -ne 'after'){
        # Waits until the window is still, also when the next button is there already.
        $old='world.Also(next).Match==SceneMatch.Missing';$s=[IO.File]::ReadAllText("$work/FastLoop.cs")
        if($s.Split($old).Count -ne 2){throw 'Update this test: FastLoop.cs changed'}
        [IO.File]::WriteAllText("$work/FastLoop.cs",$s.Replace($old,'false'))
    }
    dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.PressSpeedTrial -p:OutputType=Exe -o "$work/app" | Out-Host
    if($LASTEXITCODE){throw 'Build failed'}
    [pscustomobject]@{Which=$which;Work=$work}
}
$apps=@($apps | Where-Object { $_.Which })
if($apps.Count -ne 3){throw "Expected three builds, not $($apps.Count)"}
$bad=$false
# Twice each, in turns, so that a slower minute of the computer does not decide.
foreach($round in 1,2){foreach($app in $apps){
    $env:ORBIT_SPEED_BEFORE=$app.Which -eq 'before' ? '1' : '0'
    $out=New-Item -ItemType Directory -Path "$($app.Work)/round-$round"
    $p=Start-Process "$($app.Work)/app/DrewOrbit.exe" -ArgumentList '--disposable' -WorkingDirectory $out -PassThru -WindowStyle Hidden
    if(!$p.WaitForExit(300000)){$p.Kill();$bad=$true}
    "== $($app.Which), round $round";Get-Content -Encoding utf8 "$out/verification.txt"
    if((Get-Content "$out/verification.txt")[-1] -ne 'PASS press speed'){$bad=$true}
}}
if($bad){throw 'Press speed trial failed'}
