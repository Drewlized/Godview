# Runs the final reader with the real models on a clean Windows computer. Downloads about 1.5 GB.
$ErrorActionPreference='Stop'
$here=$PSScriptRoot;$repo=Resolve-Path "$here/../.."
$failed=@()
foreach($test in 'final-words','voice-onset','speech-turns','close-name'){
    $out=dotnet run --project "$repo/tests/$test" 2>&1
    if($LASTEXITCODE){$failed+=$test;$out|Select-Object -Last 15}
    "$(if($LASTEXITCODE){'FAIL'}else{'PASS'}) tests/$test"
}
dotnet build -c Release -v q --nologo "$here/windows-final-words.csproj"
if($LASTEXITCODE){throw 'The build failed.'}
$exe=Get-ChildItem "$here/bin/Release" -Recurse -Filter windows-final-words.exe|Select-Object -First 1
$root=Join-Path ([IO.Path]::GetTempPath()) "final-words-$PID"
New-Item -ItemType Directory $root|Out-Null
foreach($step in 'fresh','damaged','missing','repaired'){
    & $exe.FullName $step $root "$here/clips"
    if($LASTEXITCODE){$failed+=$step;"FAIL step $step exit $LASTEXITCODE"}
}
Remove-Item $root -Recurse -Force
if($failed){"FAIL final words: $($failed -join ', ')";exit 1}
'PASS final words on Windows'
