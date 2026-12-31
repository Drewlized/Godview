#Requires -Version 7
# Gives a throwaway GitHub computer three more displays, up to 3840x2160, with Microsoft's own sample of a display without a screen.
# It is built from their source at one fixed commit and trusted only on this computer. Never for a PC that somebody uses.
param([switch]$Build,[string]$Folder="$PWD\displays")
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable GitHub runner.'}
if($Build){
    $work="$env:RUNNER_TEMP\driver-source";$commit='bc620750290b6bd463a8168ade5e54255ab9cac7'
    git clone -q --filter=blob:none --no-checkout https://github.com/microsoft/Windows-driver-samples $work
    git -C $work sparse-checkout set --no-cone '/video/IndirectDisplay/';git -C $work checkout -q $commit
    $src="$work\video\IndirectDisplay"
    # The sample asks for Windows 11. The displays work from Windows 10 on.
    $inf="$src\IddSampleDriver\IddSampleDriver.inf";(Get-Content $inf -Raw).Replace('10.0...22000','10.0...17763') | Set-Content $inf -Encoding unicode
    $ms=& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -find 'MSBuild\**\Bin\amd64\MSBuild.exe' | Select-Object -First 1
    & $ms "$src\IddSampleDriver.sln" /p:Configuration=Release /p:Platform=x64 /m /v:m /nologo
    if($LASTEXITCODE){throw 'The display driver was not built'}
    New-Item -ItemType Directory -Force $Folder | Out-Null
    Copy-Item "$src\x64\Release\IddSampleDriver\*","$src\x64\Release\IddSampleApp.exe" $Folder
    Get-ChildItem $Folder | ForEach-Object Name;exit 0
}
$signer=(Get-AuthenticodeSignature "$Folder\iddsampledriver.cat").SignerCertificate
if(!$signer){throw 'The driver is not signed'}
foreach($name in 'Root','TrustedPublisher'){$s=[Security.Cryptography.X509Certificates.X509Store]::new($name,'LocalMachine');$s.Open('ReadWrite');$s.Add($signer);$s.Close()}
pnputil.exe /add-driver "$Folder\IddSampleDriver.inf" /install
