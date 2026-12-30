#Requires -Version 7
# Installs four free programs from their makers and only reads their windows. For a throwaway computer.
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a throwaway hosted computer.'}
$ErrorActionPreference='Continue'
dotnet publish "$PSScriptRoot/ReadSpeed.csproj" -c Release -o "$env:RUNNER_TEMP/speed"; if($LASTEXITCODE){throw 'Build failed'}
foreach($id in 'TheDocumentFoundation.LibreOffice','Notepad++.Notepad++','VideoLAN.VLC','7zip.7zip'){winget install --id $id --exact --source winget --scope machine --silent --accept-package-agreements --accept-source-agreements --disable-interactivity | Out-Null;"INSTALL $id $LASTEXITCODE"}
$pf=$env:ProgramFiles
$apps=@(@('soffice.bin',"$pf/LibreOffice/program/swriter.exe",'--norestore --nologo --nofirststartwizard'),@('notepad++',"$pf/Notepad++/notepad++.exe",''),@('vlc',"$pf/VideoLAN/VLC/vlc.exe",'--no-qt-privacy-ask'),@('7zfm',"$pf/7-Zip/7zFM.exe",''),@('charmap','charmap.exe',''),@('mspaint','mspaint.exe',''),@('notepad','notepad.exe',''),@('explorer','explorer.exe',"$env:PUBLIC"),@('msedge','msedge.exe','--no-first-run https://example.com'))
foreach($app in $apps){
  $null=if($app[2]){Start-Process $app[1] -ArgumentList $app[2]}else{Start-Process $app[1]}
  Start-Sleep 12
  # Twice in another order, because the first reader can also wake the program up.
  foreach($mode in 'new','old','null','empty','old','null','empty'){& "$env:RUNNER_TEMP/speed/ReadSpeed.exe" $mode $app[0]}
}
'END read speed'
