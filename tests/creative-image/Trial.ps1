#Requires -Version 7
# Runs every picture job in the real GIMP 3, Inkscape and Krita. ONLY for a disposable GitHub computer: it installs programs.
param([switch]$DisposableSession)
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable GitHub computer'}
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$out=(New-Item -ItemType Directory -Force "$root/artifacts/creative-image").FullName
foreach($id in 'GIMP.GIMP.3','Inkscape.Inkscape','KDE.Krita'){
    "Installing $id"
    winget install --id $id --exact --source winget --silent --accept-package-agreements --accept-source-agreements --disable-interactivity 2>&1 | Select-Object -Last 2
    if($LASTEXITCODE){"winget ended with $LASTEXITCODE for $id"}
}
foreach($p in "$env:ProgramFiles/GIMP 3/bin/gimp-console*.exe","$env:LOCALAPPDATA/Programs/GIMP 3/bin/gimp-console*.exe","$env:ProgramFiles/Inkscape/bin/inkscape.*","$env:ProgramFiles/Krita (x64)/bin/krita.*"){
    Get-Item $p -ErrorAction Ignore | ForEach-Object{"$($_.FullName) $($_.VersionInfo.ProductVersion)"}
}
$work=Join-Path $out ('run-'+[guid]::NewGuid().ToString('N').Substring(0,10))
dotnet build "$PSScriptRoot/CreativeImage.csproj" -c Release -o "$out/app" | Select-String 'error|warning|->'
if($LASTEXITCODE){throw 'Build failed'}
& "$out/app/CreativeImage.exe"
if($LASTEXITCODE){'RESULT	words and refusals	WRONG	see above'}else{'RESULT	words and refusals	PROVEN	all checks'}
$log="$out/results-log.txt"
$p=Start-Process "$out/app/CreativeImage.exe" -ArgumentList '--real',"`"$work`"" -PassThru -NoNewWindow -RedirectStandardOutput $log
if(!$p.WaitForExit(1500000)){$p.Kill($true);'The trial took more than 25 minutes'}
$lines=Get-Content -Encoding utf8 $log
$lines
if($lines[-1] -ne 'END creative'){throw 'The trial did not finish'}
if($lines -match '\tWRONG\t'){exit 1}
