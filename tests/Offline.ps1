#Requires -Version 7
param([string]$StagedApp)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
if($StagedApp){
    $StagedApp=(Resolve-Path -LiteralPath $StagedApp).Path
    if(!(Test-Path "$StagedApp/DrewOrbit.exe") -or (Test-Path "$StagedApp/LocalProfile") -or (Test-Path "$StagedApp/engine")){
        throw "Use an application-only staging folder without profiles or models."
    }
}
$test=Join-Path $project ('artifacts/check-'+[guid]::NewGuid().ToString('N').Substring(0,10))
New-Item -ItemType Directory -Path $test | Out-Null
Copy-Item "$PSScriptRoot/PrivateDesktop.ps1" $test
Push-Location $test
try {
    if($StagedApp){
        Copy-Item -LiteralPath $StagedApp -Destination app -Recurse
    }else{
        # Only redirect storage. Compile the whole verifier so errors outside the subset still fail CI.
        Get-ChildItem -LiteralPath (Join-Path $project 'src') -File | Copy-Item -Destination $test
        foreach($file in Get-ChildItem -File -Filter '*.cs'){
            $s=Get-Content -Raw -LiteralPath $file
            $s=$s.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','System.IO.Path.GetFullPath("ONLY-FIXTURE")')
            Set-Content -LiteralPath $file -Value $s -Encoding utf8
        }
        dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o app
        if($LASTEXITCODE){throw 'Build failed'}
    }
    powershell.exe -NoProfile -File ./PrivateDesktop.ps1
    if($LASTEXITCODE){throw 'Private test desktop failed'}
    $log=Get-Content ./run-*/verification.txt
    if($log -match '^FAIL' -or $log[-1] -ne 'END OF OFFLINE SUBSET'){throw 'Test incomplete or failed'}
    Write-Output ('Verified {0} offline checks.' -f @($log -match '^PASS').Count)
}finally{Pop-Location}
