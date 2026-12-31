# Puts one update together: Make.ps1 -Program <published app folder, self-contained> -To <new folder>
param([Parameter(Mandatory)][string]$Program,[Parameter(Mandatory)][string]$To)
$ErrorActionPreference='Stop'
if(Test-Path $To){throw 'That folder is already there.'}
$Program=(Resolve-Path $Program).Path
if(!(Test-Path "$Program/Godview.exe")){throw 'No Godview.exe in that folder.'}
if(Test-Path "$Program/LocalProfile"){throw 'This is a used test copy. Publish a fresh one.'}
New-Item -ItemType Directory $To|Out-Null
Copy-Item $Program "$To/package" -Recurse
Copy-Item "$PSScriptRoot/Update.ps1","$PSScriptRoot/Update Godview.cmd" $To
$root=(Resolve-Path "$To/package").Path
$lines=Get-ChildItem $root -Recurse -File -Force|ForEach-Object{(Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$_.FullName.Substring($root.Length+1)}
[IO.File]::WriteAllLines((Join-Path (Resolve-Path $To).Path 'files.sha256'),$lines)
"$($lines.Count) files"
