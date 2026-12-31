param([string]$Mode,[string]$Part)
$ErrorActionPreference='Continue'
if($Mode -eq 'godview'){
  # The AI and its engine are put where Godview would download them to.
  $to=[Environment]::GetFolderPath('LocalApplicationData');if(Test-Path data/Godview){Copy-Item data/Godview $to -Recurse -Force}
}
$god=(Resolve-Path 'app/Godview.exe' -ErrorAction SilentlyContinue).Path
python tests/fair-clicks/windows/fair.py $Mode tests/fair-clicks/open.json $Part $god
exit $LASTEXITCODE
