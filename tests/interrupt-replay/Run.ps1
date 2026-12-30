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
    powershell.exe -NoProfile -File ./PrivateDesktop.ps1
    if($LASTEXITCODE -or (Get-Content ./run-*/verification.txt)[-1] -ne 'END REPLAY'){throw 'Replay incomplete'}
}finally{Pop-Location;Remove-Item -Recurse -Force -LiteralPath $work}
