#Requires -Version 7
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$test=Join-Path $project ('artifacts/check-'+[guid]::NewGuid().ToString('N').Substring(0,10))
New-Item -ItemType Directory -Path $test | Out-Null
Get-ChildItem -LiteralPath (Join-Path $project 'src') -File | Copy-Item -Destination $test
Copy-Item "$PSScriptRoot/PrivateDesktop.ps1" $test
Copy-Item "$PSScriptRoot/PrintedDurationChecks.cs" $test
Push-Location $test
try {
    foreach($file in Get-ChildItem -File -Filter '*.cs'){
        $s=Get-Content -Raw -LiteralPath $file
        $s=$s.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','System.IO.Path.GetFullPath("ONLY-FIXTURE")')
        # The parser test needs an installed Paint entry even on Windows Server.
        # Supply only that catalog entry in the disposable copy. Keep the real
        # resolver, aliases, negation handling and all assertions intact.
        if($file.Name -eq 'Apps.cs'){
            $cache='new(() => Task.Run(Discover));'
            if(!$s.Contains($cache)){throw 'Update the offline app catalog fixture.'}
            $s=$s.Replace($cache,'new(() => Task.Run(() => Discover().Concat(Known.Where(a => a.Name == "Paint")).DistinctBy(a => a.Name).ToArray()));')
        }
        if($file.Name -eq 'Popup.cs'){
            if(!$s.Contains('fieldMode=true;var trial') -or !$s.Contains('await TypedPaint();')){throw 'Update the isolated test entry point first.'}
            $s=$s.Replace('fieldMode=true;var trial','fieldMode=true;check=true;var trial').Replace('await TypedPaint();','await Verify();')
        }
        if($file.Name -eq 'Verify.cs'){
            $cut=$s.IndexOf('            var free=new Remote(')
            $end=$s.LastIndexOf('        catch(Exception e){Log("FAIL')
            if($cut -lt 1 -or $end -lt $cut){throw 'Missing offline test boundary.'}
            $s=$s.Substring(0,$cut)+'            await PrintedDurationChecks.Run(Assert,Log);'+[Environment]::NewLine+'            Log("END OF OFFLINE SUBSET");'+[Environment]::NewLine+'        }'+[Environment]::NewLine+$s.Substring($end)
        }
        Set-Content -LiteralPath $file -Value $s -Encoding utf8
    }
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o app
    if($LASTEXITCODE){throw 'Build failed'}
    powershell.exe -NoProfile -File ./PrivateDesktop.ps1
    if($LASTEXITCODE){throw 'Private test desktop failed'}
    $log=Get-Content ./run-*/verification.txt
    if($log -match '^FAIL' -or $log[-1] -ne 'END OF OFFLINE SUBSET'){throw 'Test incomplete or failed'}
    Write-Output ('Verified {0} offline checks.' -f @($log -match '^PASS').Count)
}finally{Pop-Location}
