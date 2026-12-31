# Builds the finished test folder from this repository: "after" is the app as it is here, "before" is the same app
# without "ready sooner" (before.patch). Needs git and the .NET 10 SDK. Works on Linux too. -Work must be a new folder.
param([Parameter(Mandatory)][string]$Work)
$ErrorActionPreference='Stop'
if(Test-Path $Work){throw 'Choose a folder that does not exist yet'}
New-Item -ItemType Directory $Work | Out-Null;$Work=(Resolve-Path $Work).Path
$repo=(Resolve-Path "$PSScriptRoot/../..").Path
function Must($what){if($LASTEXITCODE){throw "$what failed"}}
foreach($v in 'after','before'){
  $copy="$Work/$v-code";New-Item -ItemType Directory $copy | Out-Null
  Copy-Item "$repo/src" "$copy/src" -Recurse
  foreach($old in 'bin','obj'){if(Test-Path "$copy/src/$old"){Remove-Item "$copy/src/$old" -Recurse -Force}}
  if($v -eq 'before'){Push-Location $copy;git init -q .;git -c core.autocrlf=false apply --ignore-whitespace --whitespace=nowarn "$PSScriptRoot/before.patch";Must 'before.patch';Pop-Location}
  # Lets the test reach the app's own parts. It is not part of GODVIEW.
  '[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("first-request")]' | Set-Content "$copy/src/Friend.g.cs"
  dotnet build "$copy/src/DrewOrbit.csproj" -c Release -p:DebugType=none -o "$Work/$v-app" -v q -nologo -p:EnableWindowsTargeting=true;Must "build $v"
  $test="$Work/$v-test";New-Item -ItemType Directory $test | Out-Null
  Copy-Item "$PSScriptRoot/*.cs","$PSScriptRoot/*.csproj" $test
  dotnet publish "$test/first-request.csproj" -c Release "-p:App=$Work/$v-app" -o "$Work/pack/$v" -v q -nologo -p:EnableWindowsTargeting=true;Must "test program $v"
}
Copy-Item "$PSScriptRoot/run.ps1","$PSScriptRoot/README.md" "$Work/pack"
"Ready: $Work/pack/run.ps1"
