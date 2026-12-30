param([switch]$CompareThreads)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$work=Join-Path ([IO.Path]::GetTempPath()) ('gv-blank-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
Push-Location $work
try {
    Get-ChildItem "$root/src" -File | Copy-Item -Destination .
    Copy-Item "$PSScriptRoot/Replay.cs","$root/tests/PrivateDesktop.ps1" .
    foreach($file in Get-ChildItem -Filter '*.cs'){
        $s=Get-Content -Raw -LiteralPath $file
        $s=$s.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','System.IO.Path.GetFullPath("ONLY-FIXTURE")')
        if($CompareThreads -and $file.Name -eq 'Voice.cs'){
            # Test copy only. Run the actual policy twice, with a single-thread alternative and five-thread references.
            $setting='cfg.ModelConfig.NumThreads=FinalDecoderThreads(Environment.ProcessorCount);'
            if(!$s.Contains($setting)){throw 'Revisit the production thread baseline'}
            $s=$s.Replace($setting,'cfg.ModelConfig.NumThreads=Environment.GetEnvironmentVariable("GV_REPLAY_THREADS") switch { "5"=>5,"1"=>1,_=>FinalDecoderThreads(Environment.ProcessorCount) };')
        }
        if($file.Name -eq 'Popup.cs'){
            if(!$s.Contains('fieldMode=true;var trial') -or !$s.Contains('await TypedPaint();')){throw 'Missing test entry'}
            $s=$s.Replace('fieldMode=true;var trial','fieldMode=true;check=true;var trial').Replace('await TypedPaint();','await ReplayBlankEndpoints();')
        }
        Set-Content -LiteralPath $file -Value $s -Encoding utf8
    }
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o app
    if($LASTEXITCODE){throw 'Publish failed'}
    $out=New-Item -ItemType Directory app/clips
    powershell.exe -NoProfile -File "$PSScriptRoot/Clips.ps1" -OutDir $out.FullName
    if($LASTEXITCODE){throw 'Clip synthesis failed'}
    $row=(Get-Content speech-models.txt | Where-Object { ($_ -split ' ')[2] -eq 'parakeet' }) -split ' '
    curl.exe -fsSL --retry 3 $row[4] -o final.tar.bz2
    if($LASTEXITCODE -or (Get-FileHash final.tar.bz2).Hash -ne $row[0]){throw 'Model integrity'}
    New-Item -ItemType Directory -Force app/voice/parakeet | Out-Null
    tar.exe -xjf final.tar.bz2 -C app/voice/parakeet --strip-components 1
    if($LASTEXITCODE){throw 'Model extraction'}
    $prior=$env:GV_REPLAY_THREADS
    try {
        $passes=if($CompareThreads){5,'production',1,'production',5}else{'production'}
        foreach($threads in $passes){
            Write-Host "REPLAY_THREADS $threads"
            $env:GV_REPLAY_THREADS=[string]$threads
            powershell.exe -NoProfile -File ./PrivateDesktop.ps1 | Tee-Object -Variable replayOutput
            if($LASTEXITCODE -or $replayOutput[-1] -ne 'END REPLAY'){throw 'Replay incomplete'}
        }
    }finally{$env:GV_REPLAY_THREADS=$prior}
}finally{Pop-Location;Remove-Item -Recurse -Force -LiteralPath $work}
