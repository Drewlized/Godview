#Requires -Version 5.1
<#
.SYNOPSIS
Runs the published Godview streaming recognizer on a local synthetic phrase.
.EXAMPLE
powershell.exe -NoProfile -File tests/speech-smoke/Run.ps1 -App C:\Release\Godview.exe
.DESCRIPTION
Requires Windows desktop speech synthesis (or -WavePath pointing to a short
mono 16000 Hz PCM16 WAV), the installed streaming model and Silero VAD.
No downloads, device playback, microphone capture, UI or action dispatch.
The default checks normal installed and executable-local model lookup together.
-ProfileRoot redirects the managed root to a separate prepared directory with
Godview\Models\voice underneath. The executable-local fallback is unchanged.
#>
param(
    [Parameter(Mandatory=$true)][string]$App,
    [string]$WavePath,
    [string]$ProfileRoot
)
$ErrorActionPreference='Stop'
$exe=(Resolve-Path -LiteralPath $App).Path
# An old build ignores unknown flags and would open the main window.
$dll=Join-Path (Split-Path -Parent $exe) 'Godview.dll'
if(!(Test-Path -LiteralPath $dll) -or
    ![Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($dll)).Contains('RunSpeechSmoke')){
    throw 'Expected a published Godview build with --speech-smoke support.'
}
$work=New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('godview-speech-'+[guid]::NewGuid().ToString('N')))
try{
    if($WavePath){$wave=(Resolve-Path -LiteralPath $WavePath).Path}
    else{
        $wave=Join-Path $work.FullName 'phrase.wav'
        # Use the desktop .NET speech synthesizer even under PowerShell 7.
        $synthesize={
            param($target)
            $ErrorActionPreference='Stop'
            $ProgressPreference='SilentlyContinue'
            Add-Type -AssemblyName System.Speech
            $voice=New-Object System.Speech.Synthesis.SpeechSynthesizer
            try{
                $format=New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,16,1)
                $voice.SetOutputToWaveFile($target,$format)
                $voice.Speak('Please show me the weather tomorrow morning.')
            }finally{$voice.Dispose()}
        }
        if($PSVersionTable.PSEdition -eq 'Desktop'){& $synthesize $wave}
        else{
            powershell.exe -NoProfile -NonInteractive -Command $synthesize -Args $wave
            if($LASTEXITCODE -ne 0){throw 'Local speech synthesis failed.'}
        }
    }
    $start=New-Object Diagnostics.ProcessStartInfo
    $start.FileName=$exe
    $start.WorkingDirectory=$work.FullName
    $start.Arguments='--speech-smoke "'+$wave+'"'
    if($ProfileRoot){$start.Arguments+=' --smoke-root "'+(Resolve-Path -LiteralPath $ProfileRoot).Path+'"'}
    $start.UseShellExecute=$false
    $start.CreateNoWindow=$true
    $start.RedirectStandardOutput=$true
    $start.RedirectStandardError=$true
    $process=[Diagnostics.Process]::Start($start)
    try{
        $output=$process.StandardOutput.ReadToEndAsync()
        $errors=$process.StandardError.ReadToEndAsync()
        if(!$process.WaitForExit(60000)){
            $process.Kill()
            $process.WaitForExit()
            throw 'Speech smoke timed out.'
        }
        if($process.ExitCode -ne 0 -or $output.Result -notmatch '(?m)^speech-smoke finals=[1-9]\d* characters=[1-9]\d*\s*$'){
            throw "Speech smoke failed (exit $($process.ExitCode)). $($output.Result) $($errors.Result)"
        }
        Write-Output "PASS $($Matches[0].Trim())"
    }finally{$process.Dispose()}
}finally{
    Remove-Item -LiteralPath $work.FullName -Recurse -Force
}
