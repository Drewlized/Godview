# Runs the final reader with the real models on a clean Windows computer. Downloads about 1.5 GB.
$ErrorActionPreference='Stop'
$here=$PSScriptRoot;$repo=Resolve-Path "$here/../.."
$failed=@()
# The joined model isn't in this public branch. It is made here from the author's file, and the app checks its SHA-256.
$hush=Join-Path ([IO.Path]::GetTempPath()) "hush-$PID"
New-Item -ItemType Directory $hush|Out-Null
Invoke-WebRequest 'https://huggingface.co/weya-ai/hush/resolve/a55d932cbf6344d284ac985f21e7f6e5bc4d38a5/onnx/advanced_dfnet16k_model_best_onnx.tar.gz' -OutFile "$hush/hush.tar.gz"
if((Get-FileHash "$hush/hush.tar.gz").Hash -ne '45632CCAA82B71BB743D6CAA7C78E983FE2F2790A3AF7F6EC48E6ED7BA085DF6'){throw 'The downloaded model is not the expected one.'}
tar -xzf "$hush/hush.tar.gz" -C $hush
python -m pip install -q onnx==1.24.0 protobuf==7.37.1
python "$repo/tools/join-hush.py" $hush "$repo/src/hush-voice.onnx"
if($LASTEXITCODE){throw 'Joining the model failed.'}
"The joined model: $((Get-FileHash "$repo/src/hush-voice.onnx").Hash)"
foreach($test in 'final-words','main-voice','room-stop','voice-onset','speech-turns','close-name'){
    $out=dotnet run --project "$repo/tests/$test" 2>&1
    if($LASTEXITCODE){$failed+=$test;$out|Select-Object -Last 15}
    if($test -eq 'main-voice'){$out|Select-String 'block of'}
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
