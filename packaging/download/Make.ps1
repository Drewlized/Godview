# The download for a new person: Make.ps1 -Program <published app folder, self-contained> -To <Godview.zip>
# Unpacked it shows one program, Godview, and one folder, app, instead of about 300 files with five called Godview.
# The program file only holds the name of the file it starts. That name gets the folder in front, and nothing else is changed.
param([Parameter(Mandatory)][string]$Program,[Parameter(Mandatory)][string]$To)
$ErrorActionPreference='Stop'
if(Test-Path $To){throw 'That file is already there.'}
$Program=(Resolve-Path $Program).Path
if(!(Test-Path "$Program/Godview.exe") -or !(Test-Path "$Program/hostfxr.dll")){throw 'That is not a self-contained Godview.'}
if(Test-Path "$Program/LocalProfile"){throw 'This is a used test copy. Publish a fresh one.'}
$work=Join-Path ([IO.Path]::GetTempPath()) ('godview-download-'+[guid]::NewGuid().ToString('N'))
try{
    New-Item -ItemType Directory $work|Out-Null
    Copy-Item $Program "$work/app" -Recurse
    $exe=[IO.File]::ReadAllBytes("$work/app/Godview.exe")
    $latin=[Text.Encoding]::GetEncoding(28591);$text=$latin.GetString($exe)
    $old="Godview.dll`0";$new="app\Godview.dll`0"
    $at=$text.IndexOf($old,[StringComparison]::Ordinal)
    if($at -lt 0 -or $text.IndexOf($old,$at+1,[StringComparison]::Ordinal) -ge 0){throw 'The name in Godview.exe was not found exactly once.'}
    # .NET keeps 1,024 bytes free for this name.
    if($text.Substring($at+$old.Length,$new.Length).Trim([char]0) -ne ''){throw 'There is no room for the longer name.'}
    $latin.GetBytes($new).CopyTo($exe,$at)
    [IO.File]::WriteAllBytes("$work/Godview.exe",$exe)
    Remove-Item "$work/app/Godview.exe"
    Get-ChildItem "$work/app" -Filter *.pdb|Remove-Item
    Compress-Archive "$work/*" $To
    "$To, $([math]::Round((Get-Item $To).Length/1MB)) MB"
}finally{if(Test-Path $work){Remove-Item $work -Recurse -Force}}
