#Requires -Version 7
# Gives a throwaway GitHub computer three more displays, up to 3840x2160, with Microsoft's own sample of a display without a screen.
# It is built from their source at one fixed commit and trusted only on this computer. Never for a PC that somebody uses.
param([string]$Work="$env:RUNNER_TEMP\displays")
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable GitHub runner.'}
$commit='bc620750290b6bd463a8168ade5e54255ab9cac7'
git clone -q --filter=blob:none --no-checkout https://github.com/microsoft/Windows-driver-samples $Work
git -C $Work sparse-checkout set --no-cone '/video/IndirectDisplay/';git -C $Work checkout -q $commit
$sln="$Work\video\IndirectDisplay\IddSampleDriver.sln"
$vs=& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -find 'MSBuild\**\Bin\amd64\MSBuild.exe' | Select-Object -First 1
& $vs $sln /p:Configuration=Release /p:Platform=x64 /m /v:m /nologo
if($LASTEXITCODE){throw 'The display driver was not built'}
Get-ChildItem $Work -Recurse -Include *.cer,*.cat,*.inf,*.exe,*.dll | ForEach-Object FullName
$inf=Get-ChildItem $Work -Recurse -Filter IddSampleDriver.inf | Where-Object {Test-Path "$($_.DirectoryName)\iddsampledriver.cat"} | Select-Object -First 1
$signer=(Get-AuthenticodeSignature "$($inf.DirectoryName)\iddsampledriver.cat").SignerCertificate
if(!$signer){throw 'The driver is not signed'}
foreach($name in 'Root','TrustedPublisher'){$s=[Security.Cryptography.X509Certificates.X509Store]::new($name,'LocalMachine');$s.Open('ReadWrite');$s.Add($signer);$s.Close()}
pnputil.exe /add-driver $inf.FullName /install
$app=Get-ChildItem $Work -Recurse -Filter IddSampleApp.exe | Select-Object -First 1
$app.FullName | Set-Content "$Work\app.txt"
