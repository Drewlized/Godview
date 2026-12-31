# Puts the engine and the 4B model where GODVIEW keeps them, under -Data. For a GitHub computer. On a PC that has
# GODVIEW this is not needed, and nothing there is downloaded.
param([Parameter(Mandatory)][string]$Data)
$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue'
$engine="$Data\Drew Orbit\Models\engine";$runtime="$engine\runtime-b13805";$src="$PSScriptRoot\..\..\src"
New-Item -ItemType Directory -Force $runtime | Out-Null
function Get-Checked($url,$file,$sha){
  if(!(Test-Path $file)){curl.exe -sSL --fail --retry 4 -o $file $url;if($LASTEXITCODE){throw "Could not fetch $url"}}
  if((Get-FileHash $file).Hash -ne $sha){Remove-Item $file;throw "Wrong content: $url"}
}
$sha,$null,$null,$null,$url=(Select-String -Path "$src\speech-models.txt" -Pattern ' llama-runtime-vulkan ').Line -split '\s+'
Get-Checked $url "$Data\runtime.zip" $sha
Expand-Archive "$Data\runtime.zip" $runtime -Force
Set-Content "$runtime\.godview-model" $sha
foreach($line in Get-Content "$src\strong-models.txt"){$sha,$name,$url=$line -split '\s+';if($name -in 'model-4B.gguf','vision-4B.gguf'){Get-Checked $url "$engine\$name" $sha}}
