#Requires -Version 7
# Moves the real mouse and presses it, so it runs only on a throwaway computer.
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a throwaway hosted computer.'}
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$work=(New-Item -ItemType Directory (Join-Path $env:RUNNER_TEMP ('icons-'+[guid]::NewGuid().ToString('N')))).FullName
Copy-Item "$root/src" "$work/src" -Recurse
Copy-Item "$PSScriptRoot/*.cs" "$work/src"
# Two parts are switched off, in this throwaway copy only: everything on a hosted computer runs as administrator,
# which GODVIEW refuses, and there is no AI model there.
function Swap($file,$from,$to){$t=Get-Content -Raw $file;if(($t -split [regex]::Escape($from)).Count -ne 2){throw "Not found once: $from"};$t.Replace($from,$to)|Set-Content -NoNewline $file}
Swap "$work/src/Popup.cs" 'await TypedPaint();' 'await IconRequests();'
Swap "$work/src/Desktop.cs" 'static bool StandardUser(uint pid)' "static bool StandardUser(uint pid)=>true;`n    static bool RealStandardUser(uint pid)"
Swap "$work/src/Brain.cs" '=> Generate(question,picture,_=>{},token,rules,offlineOnly:true,shape:new(tokens,grammar));' '=> MadeUpModel.Answer(question,picture,grammar);'
# A hosted computer has no display wider than 1920. Smaller parts make its window count as a wide one.
if($env:ICON_PRESS_WIDE -eq '1'){Swap "$work/src/SpotParts.cs" 'MostPixels=2_400_000,LongestSide=2100' 'MostPixels=700_000,LongestSide=1100'}
dotnet publish "$work/src/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.IconPress -p:OutputType=Exe -v q -o "$work/app"
if($LASTEXITCODE){throw 'Build failed'}
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
if($env:REAL_PROGRAMS){
    $found=@($env:REAL_PROGRAMS -split ';'|ForEach-Object{Get-ChildItem $_ -ErrorAction SilentlyContinue|Select-Object -First 1 -ExpandProperty FullName})
    Write-Output "Programs here: $(($found|Split-Path -Leaf) -join ', ')"
    $env:ICON_PRESS_OUT=(New-Item -ItemType Directory "$work/real").FullName
    Push-Location $work;try{& "$work/app/Godview.exe" hints @found}finally{Pop-Location};return
}
Push-Location $work
# The time measurement needs only the whole requests.
try{foreach($way in $(if($env:ICON_SPEED -eq '1'){@('--verify-typed-paint')}else{@('','--verify-typed-paint')})){
    $env:ICON_PRESS_OUT=(New-Item -ItemType Directory "$work/out$way").FullName
    if($way){& "$work/app/Godview.exe" $way}else{& "$work/app/Godview.exe"}
    if($LASTEXITCODE){$failed=$true;Get-Content "$env:ICON_PRESS_OUT/heard.txt" -Tail 30 -ErrorAction SilentlyContinue}
}}finally{Pop-Location}
if($failed){throw 'Icon press failed'}
