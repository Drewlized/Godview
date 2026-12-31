#Requires -Version 7
# One round for every set of displays. "=" switches: contrast, plain, reduce, moving.
param([string[]]$Rounds)
$bad=0;$out="$PWD\pictures";New-Item -ItemType Directory -Force $out | Out-Null
(New-Object -ComObject Shell.Application).MinimizeAll()
$app=Start-Process "$PWD\displays\IddSampleApp.exe" -PassThru -WindowStyle Minimized;Start-Sleep 12
Get-PnpDevice | Where-Object {$_.Class -in 'Display','Monitor' -or $_.InstanceId -like '*Idd*'} | Format-Table Status,Class,FriendlyName,InstanceId -Auto | Out-String -Width 200
foreach($r in $Rounds){
  if($r.StartsWith('=')){& ./tour/Godview.exe "--$($r.Substring(1))";"$r $LASTEXITCODE";continue}
  $name=($r -replace '[;@]','-');"=== $r"
  & ./tour/Godview.exe --arrange $r;if($LASTEXITCODE){"FAIL Windows did not take $r";$bad++;continue}
  if($Rounds -contains '=contrast'){$name+='-contrast'}
  & ./tour/Godview.exe --tour $out $name;if($LASTEXITCODE){"FAIL the tour ended with $LASTEXITCODE";$bad++}
}
Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
exit $bad
