# Builds the whole word test from source: GODVIEW's main 6d7384db plus the patches beside this file, four times, and
# the small test program. Needs git and the .NET 10 SDK. Everything stays inside -Work, which must be a new folder.
#   powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -Work <new folder> -Sounds <the "sounds" folder from pc-word-test.zip>
# Afterwards start <Work>\pack\run.ps1 as the README says.
param([Parameter(Mandatory)][string]$Work,[Parameter(Mandatory)][string]$Sounds)
$ErrorActionPreference='Continue'
$here=Split-Path -Parent $MyInvocation.MyCommand.Path
if(Test-Path $Work){throw 'Choose a folder that does not exist yet'}
New-Item -ItemType Directory $Work | Out-Null;$Work=(Resolve-Path $Work).Path
function Must($what){if($LASTEXITCODE -ne 0){throw "$what failed"}}
$src="$Work\source";$pack="$Work\pack"
git -c core.longpaths=true clone -q --no-checkout https://github.com/Drewlized/Godview.git $src;Must 'clone'
git -C $src config core.autocrlf false
git -C $src checkout -q --detach 6d7384dbea9f838bcd12d615f865de9b36c50d29;Must 'checkout'
# Lets the test program reach the app's own reader. It is not part of GODVIEW.
'[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("word-speed")]' | Set-Content "$src\src\Friend.g.cs" -Encoding ascii
$step=@{'before'='1-before';'after'='2-after';'after-careful'='3-after-careful';'first-words'='4-first-words'}
foreach($v in 'before','after','after-careful','first-words'){
  git -C $src apply --whitespace=nowarn "$here\patches\$($step[$v]).patch";Must "patch $v"
  dotnet build "$src\src\DrewOrbit.csproj" -c Release -o "$Work\built-$v" -v q -nologo;Must "build $v"
  New-Item -ItemType Directory -Force "$pack\versions\$v" | Out-Null
  Copy-Item "$Work\built-$v\DrewOrbit.dll" "$pack\versions\$v"
}
Copy-Item "$here\word-speed" "$Work\word-speed" -Recurse
dotnet publish "$Work\word-speed\word-speed.csproj" -c Release -r win-x64 --self-contained "-p:App=$Work\built-after" -o "$pack\app" -v q -nologo;Must 'test program'
Copy-Item "$here\run.ps1" $pack;Copy-Item $Sounds "$pack\sounds" -Recurse
Get-ChildItem "$pack\versions" -Recurse -File | Get-FileHash | ForEach-Object {"$($_.Hash)  $($_.Path.Substring($pack.Length+1))"}
"Ready: $pack\run.ps1"
