# Test only. How soon the bar shows that it took a request, and how soon a press shows its mark, before and after.
$ErrorActionPreference='Stop'
$out=(New-Item -ItemType Directory -Force speed-out).FullName;$bad=0
function Build($to){dotnet publish src/DrewOrbit.csproj -c Release -r win-x64 --self-contained -p:GodviewLocal=true -o $to -v q;if($LASTEXITCODE){throw 'Build failed'}}
Build speed-after
foreach($f in 'Popup','OrbitPointer','ListeningBar','Live','ExactWords','BarStory'){Copy-Item "tests/speed/before/$f.cs.txt" "src/$f.cs" -Force;(Get-Item "src/$f.cs").LastWriteTime=Get-Date}
Build speed-before
$a,$b='after','before'|%{(Get-FileHash "speed-$_/DrewOrbit.dll").Hash};if($a -eq $b){throw 'Both versions are the same'}
foreach($v in 'after','before','before','after'){
  $env:SPEEDDEMO=Join-Path $out "$v.txt"
  $app=Start-Process "speed-$v/DrewOrbit.exe" -ArgumentList '--open' -PassThru
  if(!$app.WaitForExit(240000)){$app.Kill();"FAILED: still running";$bad=1}
  "===== $v";$text=Get-Content $env:SPEEDDEMO -Encoding utf8;$text;if(!($text -contains 'DONE')){$bad=1}
}
exit $bad
