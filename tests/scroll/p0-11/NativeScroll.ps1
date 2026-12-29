#Requires -Version 7
#Requires -RunAsAdministrator
param([Parameter(Mandatory)][switch]$DisposableSession,
    [string]$Chrome = "$env:ProgramFiles\Google\Chrome\Application\chrome.exe",
    [ValidateSet(0,100,500,1000)][int]$SustainedCommands=100,
    [ValidateSet('baseline-first','candidate-first')][string]$ComparisonOrder='baseline-first',
    [switch]$CaptureAllocationTrace)
$ErrorActionPreference='Stop'
if ($CaptureAllocationTrace -and $SustainedCommands -ne 0){throw 'EventPipe profile is a separate short diagnostic run; set SustainedCommands=0.'}
if (!$DisposableSession -or ![Environment]::UserInteractive) { throw 'Use an isolated interactive Windows test session.' }
if (!(Test-Path -LiteralPath $Chrome -PathType Leaf)) { throw 'Chrome not found.' }
$session=(Get-Process -Id $PID).SessionId
if (Get-Process chrome,DrewOrbit -ErrorAction SilentlyContinue | Where-Object SessionId -eq $session) {
    throw 'Close browsers and Godview in the disposable session; no processes were terminated.'
}
$root=(Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$work=Join-Path $root ('artifacts/p011-native-'+[guid]::NewGuid().ToString('N'))
function Build-Fixture([string]$variant) {
    $src=New-Item -ItemType Directory -Path (Join-Path $work "$variant-src") -Force
    Get-ChildItem -LiteralPath (Join-Path $root 'src') -File | Copy-Item -Destination $src
    Copy-Item "$PSScriptRoot/ScrollIntegration.cs" $src
    if ($variant -eq 'baseline') {
        $original=git -C $root show '962daa39d1ac85cd18763d6d0f076a784b9ac8e0:src/Scroll.cs'
        if ($LASTEXITCODE) {throw 'Cannot fetch verified comparison source'}
        $original | Set-Content -LiteralPath (Join-Path $src 'Scroll.cs') -Encoding utf8NoBOM
    }
    # Inject equal, assertion-preserving timing marks into both source copies.
    # Each mark measures the interval since the previous mark, not wall time
    # since the test began. No timing probes are included in production builds.
    $scrollPath=Join-Path $src 'Scroll.cs'
    $code=Get-Content -Raw -LiteralPath $scrollPath
    # The item-reveal prototype also measures input. Anchor the focus probe
    # specifically to NavigateScroll's immediately following target discovery.
    $focusSeam='var idle=Measure\(\);(?=\s+var \(owner,p\)=VisibleScroll\()'
    if(([regex]::Matches($code,$focusSeam)).Count -ne 1){throw 'NavigateScroll focus seam changed'}
    $code=[regex]::Replace($code,$focusSeam,'var idle=Measure(); ScrollIntegration.Mark("focus");')
    $marks=@(
        @('Guard(false);','ScrollIntegration.Mark("target"); Guard(false);'),
        @('if(wheel){','ScrollIntegration.Mark("pre_dispatch"); if(wheel){'),
        @('double last=start;int stable=0;','ScrollIntegration.Mark("dispatch"); double last=start;int stable=0;'),
        @('if(confirmed==after)return (confirmed,size);','if(confirmed==after){ScrollIntegration.Mark("settle");return (confirmed,size);}'),
        @('return up?"Scrolled up.":"Scrolled down.";','ScrollIntegration.Mark("final"); return up?"Scrolled up.":"Scrolled down.";')
    )
    foreach($pair in $marks){
        if(([regex]::Matches($code,[regex]::Escape($pair[0]))).Count -ne 1){throw "Stage timing seam changed: $($pair[0])"}
        $code=$code.Replace($pair[0],$pair[1])
    }
    # Instrument only ApplyScroll's 30ms wait, not item reveal. The wait
    # itself is identical to production, with timestamps in the test copy.
    if($variant -eq 'candidate'){
        $beforeLedger='RequireCurrent();'+[Environment]::NewLine+'            RequireScrollLease(token);'+[Environment]::NewLine+'            grant!.RequireCancellation();'
        $beforeLedgerPattern='RequireCurrent\(\);\s+RequireScrollLease\(token\);\s+grant!\.RequireCancellation\(\);'
        if(([regex]::Matches($code,$beforeLedgerPattern)).Count -ne 1){throw 'Final authority cancellation seam changed'}
        $code=[regex]::Replace($code,$beforeLedgerPattern,{
            param($m)
            return $m.Value.Replace('RequireScrollLease(token);','ScrollIntegration.FenceBarrier(false); RequireScrollLease(token);')
        })
        $afterLedger='Attempted++;'
        if(([regex]::Matches($code,[regex]::Escape($afterLedger))).Count -ne 1){throw 'Attempted record seam changed'}
        $code=$code.Replace($afterLedger,'Attempted++; ScrollIntegration.FenceBarrier(true);')
    }
    $applyStart=$code.IndexOf('static (double Position,double ViewSize) ApplyScroll(')
    if($applyStart -lt 0){throw 'ApplyScroll seam changed'}
    $prefix=$code.Substring(0,$applyStart)
    $suffix=$code.Substring($applyStart)
    # Separate actual external-call entry/return from the older stage
    # marker, which also includes argument setup and the post-call guard.
    $wheelSeam='(?m)^([ \t]*)if\((ButtonMessage\([^\r\n]+\))==0\)'
    $percentSeam='(?m)^([ \t]*)(scroll\.SetScrollPercent\([^\r\n]+\);)'
    $scrollSeam='(?m)^([ \t]*)(\}else )?(scroll\.Scroll\([^;]+\);)'
    foreach($seam in @($wheelSeam,$percentSeam,$scrollSeam)){
        if(([regex]::Matches($suffix,$seam)).Count -ne 1){throw "Native boundary timing seam changed: $seam"}
    }
    $suffix=[regex]::Replace($suffix,$wheelSeam,{
        param($m)
        $i=$m.Groups[1].Value
        $nl=[Environment]::NewLine
        return $i+'ScrollIntegration.NativeEntered();'+$nl+$i+'var p011Ack='+$m.Groups[2].Value+';'+$nl+$i+'ScrollIntegration.NativeReturned();'+$nl+$i+'if(p011Ack==0)'
    })
    $suffix=[regex]::Replace($suffix,$percentSeam,{
        param($m)
        $i=$m.Groups[1].Value
        $nl=[Environment]::NewLine
        return $i+'ScrollIntegration.NativeEntered();'+$nl+$i+$m.Groups[2].Value+$nl+$i+'ScrollIntegration.NativeReturned();'
    })
    $suffix=[regex]::Replace($suffix,$scrollSeam,{
        param($m)
        $i=$m.Groups[1].Value
        $nl=[Environment]::NewLine
        $body=$i+'ScrollIntegration.NativeEntered();'+$nl+$i+$m.Groups[3].Value+$nl+$i+'ScrollIntegration.NativeReturned();'
        if($m.Groups[2].Success){return $i+'}else{'+$nl+$body+$nl+$i+'}'}
        return $body
    })
    $wait='token.WaitHandle.WaitOne(30);'
    if(([regex]::Matches($suffix,[regex]::Escape($wait))).Count -ne 1){throw 'ApplyScroll wait seam changed'}
    $code=$prefix+$suffix.Replace($wait,'ScrollIntegration.WaitSample(token);')
    Set-Content -LiteralPath $scrollPath -Value $code -Encoding utf8NoBOM
    $app=Join-Path $work "$variant-app"
    dotnet publish (Join-Path $src 'DrewOrbit.csproj') -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.ScrollIntegration -p:OutputType=Exe -o $app | Out-Host
    if ($LASTEXITCODE) { throw "$variant native scroll harness build failed" }
    return (Join-Path $app 'DrewOrbit.exe')
}
$baseline=Build-Fixture 'baseline'
$candidate=Build-Fixture 'candidate'
$name='gv'+[guid]::NewGuid().ToString('N').Substring(0,12)
$password=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))+'Aa9!'
$account=New-LocalUser -Name $name -Password (ConvertTo-SecureString $password -AsPlainText -Force)
try {
    Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
    $variants=if($ComparisonOrder -eq 'baseline-first'){@('baseline','candidate')}else{@('candidate','baseline')}
    Write-Host "COMPARISON_ORDER $ComparisonOrder sustained=$SustainedCommands"
    foreach($variant in $variants) {
        $exe=if($variant -eq 'baseline'){$baseline}else{$candidate}
        $oldEnv=@{}
        try {
            if($CaptureAllocationTrace){
                $traceEnv=@{
                    DOTNET_EnableEventPipe='1'
                    DOTNET_EventPipeOutputPath=(Join-Path $work "$variant-{pid}.nettrace")
                    DOTNET_EventPipeConfig='Microsoft-Windows-DotNETRuntime:1:5'
                    DOTNET_EventPipeCircularMB='40'
                    DOTNET_EventPipeOutputStreaming='1'
                }
                foreach($key in $traceEnv.Keys){
                    $oldEnv[$key]=[Environment]::GetEnvironmentVariable($key,'Process')
                    [Environment]::SetEnvironmentVariable($key,$traceEnv[$key],'Process')
                }
                Write-Host "PROFILE_ONLY ${variant}: EventPipe GC allocation sampling; timings not clean."
            }
            $password | & $exe $Chrome $name (Join-Path $PSScriptRoot 'fixture.html') $variant $SustainedCommands | Tee-Object -FilePath (Join-Path $work "$variant.txt")
            if ($LASTEXITCODE) { throw "$variant native scroll regression failed" }
        } finally {
            foreach($key in $oldEnv.Keys){[Environment]::SetEnvironmentVariable($key,$oldEnv[$key],'Process')}
        }
        if($CaptureAllocationTrace -and !(Get-ChildItem -LiteralPath $work -Filter "$variant-*.nettrace" | Where-Object Length -gt 0)){
            throw "Missing $variant EventPipe trace"
        }
    }
} finally {
    Remove-LocalUser -SID $account.SID
    $profile=Get-CimInstance Win32_UserProfile -Filter "SID='$($account.SID.Value)'"
    if ($profile -and !$profile.Loaded) {
        try {$profile | Remove-CimInstance -ErrorAction Stop}
        catch {Write-Warning 'Temporary profile cleanup deferred to disposable VM cleanup'}
    } elseif ($profile) {Write-Warning 'Temporary profile still loaded; deferred cleanup'}
}
