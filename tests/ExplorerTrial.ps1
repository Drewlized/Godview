#Requires -Version 7
# Deletes, copies, moves, renames and undoes real files in a real File Explorer window, through the shipped Popup.
# It checks above all that a refused or unanswered delete leaves every file where it is.
#
# It opens one File Explorer window ON THIS SCREEN, so it only runs with -OnThisScreen. It works in a new folder of
# its own, GodviewTest-..., in Documents, and removes that folder afterwards. Three of its own small test files and
# one test folder stay in the Recycle Bin. No microphone, model, page or saved setting is used.
# What it changes in the test build: the requests come as text, the window in front is always the test folder's,
# undo is switched on for this mode, and nothing can start another program. There is no recording, so both readings of a
# sentence are the same text, and the trial itself says whether another app is playing sound.
param([switch]$OnThisScreen)
$ErrorActionPreference='Stop'
if(!$OnThisScreen){throw 'This opens File Explorer on this screen. Add -OnThisScreen to run it.'}
$project=Split-Path -Parent $PSScriptRoot
$work=Join-Path $project ('artifacts/explorer-'+[guid]::NewGuid().ToString('N').Substring(0,10))
New-Item -ItemType Directory -Path $work | Out-Null
Get-ChildItem (Join-Path $project 'src') -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/ExplorerTrial.cs" $work
Copy-Item "$PSScriptRoot/AcrossTrial.cs" $work
Copy-Item "$PSScriptRoot/SheetTrial.cs" $work
Copy-Item "$PSScriptRoot/made-up-pages/sheet.html" $work
# The sheet is the stand-in of the other tests, because these computers have no Excel.
[IO.File]::WriteAllText("$work/TrialSheets.cs","using System;using System.Collections.Generic;using System.IO;using System.Linq;"+[IO.File]::ReadAllText("$PSScriptRoot/direct-apps/Fakes.cs"))
$code=@{}
function Get-Code($file){if(!$code.ContainsKey($file)){$code[$file]=[IO.File]::ReadAllText("$work/$file")};$code[$file]}
# Every replacement must match exactly once, so a renamed method fails loudly.
function Set-Once($file,$old,$new){
    $s=Get-Code $file;$at=$s.IndexOf($old,[StringComparison]::Ordinal)
    if($at -lt 0 -or $s.IndexOf($old,$at+1,[StringComparison]::Ordinal) -ge 0){throw "Update the trial: '$old' in $file"}
    $code[$file]=$s.Substring(0,$at)+$new+$s.Substring($at+$old.Length)
}
Set-Once 'Popup.cs' 'await TypedPaint();' 'await ExplorerFlow();'
$gate='if(!check && !fieldMode && !conversationOnly && request!=1){'
$break=if((Get-Code 'Popup.cs').Contains("`r`n")){"`r`n"}else{"`n"}
$next="$break                // With its question open, `"undo it`" is the answer."
Set-Once 'Popup.cs' ($gate+$next) ('if(!conversationOnly && request!=1){'+$next)
Set-Once 'Live.cs' 'string streaming=words,decoded="";' 'string streaming=words,decoded=words;'
Set-Once 'VoiceTrust.cs' 'static bool SoundWithin(float[] audio,int late=0)=>' 'static bool SoundWithin(float[] audio,int late=0)=>ExplorerProbe.Sound;static bool RealSoundWithin(float[] audio,int late=0)=>'
Set-Once 'Desktop.cs' 'public static IntPtr Target(IntPtr previous)' 'public static IntPtr Target(IntPtr previous)=>ExplorerProbe.Window; static IntPtr RealTarget(IntPtr previous)'
Set-Once 'Brain.cs' 'public Task Prepare()=>' 'public Task Prepare()=>Task.CompletedTask;Task RealPrepare()=>'
foreach($file in Get-ChildItem $work -File -Filter '*.cs'){
    $s=Get-Code $file.Name
    if($file.Name -notin 'ExplorerTrial.cs','AcrossTrial.cs','SheetTrial.cs','TrialSheets.cs'){
        $s=$s.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','System.IO.Path.GetFullPath("ONLY-FIXTURE")')
        # Opening a folder or a PDF is part of the trial.
        if($file.Name -ne 'WatchForEyes.cs'){$s=[regex]::Replace($s,'(?<![\w.])(?:System\.Diagnostics\.)?Process\.Start\(','ExplorerProbe.NoStart(')}
    }
    [IO.File]::WriteAllText($file.FullName,$s)
}
Push-Location $work
$app=$null
try{
    $build=dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o app
    if($LASTEXITCODE){$build | Select-String 'error' | Select-Object -First 20 | Out-Host;throw 'Build failed'}
    $app=Start-Process ./app/Godview.exe '--verify-typed-paint' -WorkingDirectory $work -PassThru
    if(!$app.WaitForExit(420000)){Get-Content ./verification.txt | Out-Host;throw 'The trial did not finish in seven minutes'}
    $log=@(Get-Content ./verification.txt -Encoding utf8);$log | Write-Output
    if($log[-1] -ne 'END OF EXPLORER TRIAL' -or $log -match '^FAIL'){throw 'Explorer trial failed'}
}finally{
    # Only the program this run started.
    if($app -and !$app.HasExited){Stop-Process -Id $app.Id}
    Pop-Location
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
