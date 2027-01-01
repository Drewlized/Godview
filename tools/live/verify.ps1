#Requires -Version 7
# Run from any directory. Add -Offline to publish and check the private desktop fixture.
param([switch]$Offline,[string]$SpeechApp)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$false
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$directory=Join-Path $root 'artifacts/live'
$path=Join-Path $directory 'results.json'
$suites=@('speech-smoke','spoken-repair','plain-speech','stop-phrases','speech-completion','windows-intent',
          'live-capture','early-answer','task-notes','task-history','stream',
          'queued-bounds','move-there','steering','voice-trust','provider-wait','small-bar','settings-panel',
          'focus-command','focus-tabs','focus-recovery','focus-launch','focused-credential',
          'credential-text','personal-intent','online-turn','online-window','focus-activation','focus-pulse')
if($Offline){$suites+='offline'}

function Test-SpeechBuild([string]$App,[string]$Commit){
    if(!$App -or ![IO.Path]::IsPathFullyQualified($App) -or [IO.Path]::GetFileName($App) -ine 'Godview.exe' -or
       $Commit -notmatch '^[a-f0-9]{40}$'){return $false}
    try{
        foreach($file in @($App,[IO.Path]::ChangeExtension($App,'.dll'))){
            if(![IO.File]::Exists($file)){return $false}
            $version=[Diagnostics.FileVersionInfo]::GetVersionInfo($file).ProductVersion
            if($version -notmatch ('[+.]'+$Commit+'$')){return $false}
        }
        return $true
    }catch{return $false}
}

function Get-CheckCount([string[]]$Lines,[string]$Suite){
    if($Suite -eq 'speech-smoke'){
        if(@($Lines -cmatch '^PASS speech-smoke finals=[1-9]\d* characters=[1-9]\d*$').Count -eq 1){return 1}
        return $null
    }
    # These suites must finish their summary, even if individual checks printed PASS.
    $summary=switch($Suite){
        'provider-wait' {'^Verified (\d+) nonstreaming provider checks\.$'}
        'steering' {'^PASS (\d+) steering checks$'}
        'queued-bounds' {'^(\d+) of \d+ queued bounds checks passed$'}
        'move-there' {'^(\d+) of \d+ checks passed$'}
        'focus-command' {'^(\d+) of \1 checks passed$'}
        'focus-tabs' {'^(\d+) passed$'}
        'focus-pulse' {'^(\d+) passed$'}
        'focus-recovery' {'^(\d+) checks passed\.$'}
        'focused-credential' {'^(\d+) checks passed$'}
        'personal-intent' {'^(\d+) passed, 0 failed$'}
        'online-turn' {'^(\d+) passed, 0 failed$'}
        'online-window' {'^(\d+) passed$'}
        'small-bar' {'^PASS (\d+) small bar checks$'}
        'settings-panel' {'^(\d+) passed, \d+ failed$'}
        'voice-trust' {'^(\d+) passed, \d+ failed$'}
    }
    if($summary){
        foreach($line in $Lines){
            if($line -match $summary){return [int]$Matches[1]}
        }
        return $null
    }
    # Some fixtures print one line per successful assertion. Others print only a summary.
    foreach($line in $Lines){
        if($line -match '^(\d+) of \d+ passed$' -or
           $line -match 'checks: (\d+) passed, \d+ failed\.$' -or
           $line -match '^Verified (\d+) (?:task notes|offline) checks\.$' -or
           $line -match '^PASS (\d+) task history checks$' -or
           $line -match '^(\d+) checks passed\.$'){return [int]$Matches[1]}
    }
    # Stream prints two separate summaries. Every check in both groups also prints PASS.
    $passed=@($Lines -match '^PASS\s').Count
    if($passed){return $passed}
    return $null
}

function Set-SuiteResult($Key,$State,$Count){
    $results[$Key]=[ordered]@{
        state=$State
        count=$Count
        at=[DateTime]::UtcNow.ToString('o')
        revision=$revision
    }
    # Publish the complete snapshot in one rename while the dashboard reads it.
    $temp=Join-Path $directory ([IO.Path]::GetRandomFileName())
    try{
        [IO.File]::WriteAllText($temp,($results | ConvertTo-Json -Depth 4))
        [IO.File]::Move($temp,$path,$true)
    }finally{[IO.File]::Delete($temp)}
}

[IO.Directory]::CreateDirectory($directory) | Out-Null
$lock=[IO.FileStream]::new((Join-Path $directory 'verify.lock'),[IO.FileMode]::OpenOrCreate,
    [IO.FileAccess]::ReadWrite,[IO.FileShare]::None,1,[IO.FileOptions]::DeleteOnClose)
Push-Location -LiteralPath $root
try{
    $commit=git rev-parse HEAD
    if($LASTEXITCODE -ne 0){throw 'Unable to identify the current commit.'}
    $revision=git rev-parse --short $commit
    if($LASTEXITCODE -ne 0){throw 'Unable to identify the current revision.'}
    $results=[ordered]@{}
    # Keep the previous optional run with its original timestamp and revision.
    if(!$Offline -and [IO.File]::Exists($path)){
        try{
            $prior=([IO.File]::ReadAllText($path) | ConvertFrom-Json -AsHashtable).offline
            if($prior.state -in 'passed','failed' -and $prior.revision -match '^[a-f0-9]{4,64}$' -and
               $prior.at -as [datetime] -and ($null -eq $prior.count -or $prior.count -is [long])){
                $results.offline=[ordered]@{state=$prior.state;count=$prior.count;at=$prior.at;revision=$prior.revision}
            }
        }catch{Write-Warning 'Previous optional result could not be read.'}
    }
    $failed=@()
    foreach($suite in $suites){
        if($suite -eq 'speech-smoke' -and !(Test-SpeechBuild $SpeechApp $commit)){
            Set-SuiteResult $suite waiting $null
            Write-Output 'speech-smoke pending (supply -SpeechApp with a matching published build)'
            continue
        }
        Set-SuiteResult $suite running $null
        $state='failed'
        $count=$null
        try{
            # Keep child output in memory only. Publish no transcript, test inputs or paths.
            $lines=switch($suite){
                'speech-smoke' {pwsh -NoProfile -File tests/speech-smoke/Run.ps1 -App $SpeechApp 2>&1}
                'provider-wait' {pwsh -NoProfile -File tests/provider-wait/Run.ps1 2>&1}
                'focus-command' {pwsh -NoProfile -File tests/focus-command/Run.ps1 2>&1}
                'focus-tabs' {pwsh -NoProfile -File tests/focus-tabs/Run.ps1 2>&1}
                stream {pwsh -NoProfile -File tests/inference-load/Run-BrainStream.ps1 2>&1}
                offline {pwsh -NoProfile -File tests/Offline.ps1 2>&1}
                default {dotnet run -c Release --project "tests/$suite" 2>&1}
            }
            $code=$LASTEXITCODE
            $count=Get-CheckCount $lines $suite
            $finished=git rev-parse --short HEAD
            if($LASTEXITCODE -ne 0 -or $finished -ne $revision){
                Write-Warning 'The revision changed during verification. Rerun against a stable checkout.'
                $state='interrupted'
            }elseif($suite -eq 'speech-smoke' -and !(Test-SpeechBuild $SpeechApp $commit)){
                $state='waiting';$count=$null
            }elseif($code -eq 0 -and $count -gt 0){$state='passed'}
        }catch{Write-Warning "Could not complete $suite."}
        finally{Set-SuiteResult $suite $state $count}
        Write-Output "$suite $state $count"
        if($state -notin 'passed','waiting'){$failed+=$suite}
        if($state -eq 'interrupted'){break}
    }
    if($failed.Count){throw "Failed suites: $($failed -join ', ')"}
}finally{
    Pop-Location
    $lock.Dispose()
}
