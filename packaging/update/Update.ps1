#Requires -Version 5.1
# Replaces the installed Godview with the version in the folder "package" beside this file, and goes back by itself if that
# version doesn't start or doesn't hear. Read README.md in this folder first. ASCII only: Windows PowerShell reads it as such.
#   (nothing)  update            -Check   only look whether it could work; nothing is replaced
#   -Resume    after a power cut (Windows starts it once)          -GoBack  return to the version from before the last update
param([switch]$Check,[switch]$Resume,[switch]$GoBack)
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2
$local=[Environment]::GetFolderPath('LocalApplicationData')
$programs=Join-Path $local 'Programs'
$was=Join-Path $programs 'Drew Orbit'      # the installed copy until the first update
$now=Join-Path $programs 'Godview'         # and from then on
$work=Join-Path $programs 'Godview update' # same drive, so that moving a folder is one step
$oldData=Join-Path $local 'Drew Orbit';$newData=Join-Path $local 'Godview';$oldSound=Join-Path $local 'DrewOrbit'
$journal=Join-Path $work 'state.json'
$once='HKCU:\Software\Microsoft\Windows\CurrentVersion\RunOnce';$onceName='!GodviewUpdate'
$run='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$extras='voice','engine','art','camera'    # older installs keep models beside the program
$big='Models','Updates'                    # in the settings folder: not part of the backup, and never touched
$test=$env:GITHUB_ACTIONS -eq 'true'
class Stop : Exception { Stop([string]$m):base($m){} }

function Say($text){
    Write-Host $text
    if(Test-Path -LiteralPath $work){Add-Content -LiteralPath (Join-Path $work 'update.log') -Encoding UTF8 -Value ("{0:yyyy-MM-dd HH:mm:ss} {1}" -f (Get-Date),$text)}
}
# --- what has happened so far, on the disk before the next step begins
$s=$null
function Save($stage){
    $script:s.stage=$stage
    $bytes=[Text.Encoding]::UTF8.GetBytes(($script:s|ConvertTo-Json -Depth 6));$part="$journal.part"
    $f=[IO.File]::Create($part);try{$f.Write($bytes,0,$bytes.Length);$f.Flush($true)}finally{$f.Dispose()}
    if(Test-Path -LiteralPath $journal){[IO.File]::Replace($part,$journal,[NullString]::Value)}else{[IO.File]::Move($part,$journal)}
    # Only for the tests: the power goes at this point.
    if($test -and $env:GODVIEW_UPDATE_CUT -eq $stage){Write-Host "== cut off at $stage";[Diagnostics.Process]::GetCurrentProcess().Kill();Start-Sleep 30}
}
function Load{if(Test-Path -LiteralPath $journal){Get-Content -Raw -LiteralPath $journal -Encoding UTF8|ConvertFrom-Json}else{$null}}
function Remind([bool]$on){
    if($on){
        if(!(Test-Path $once)){New-Item -Force $once|Out-Null}
        Set-ItemProperty $once $onceName ('powershell.exe -NoProfile -ExecutionPolicy Bypass -File "{0}" -Resume' -f (Join-Path $work 'Update.ps1'))
    }elseif(Test-Path $once){Remove-ItemProperty $once $onceName -ErrorAction SilentlyContinue}
}
# --- files
function Plain($path){ # Never follow a link to another place.
    if((Test-Path -LiteralPath $path) -and ((Get-Item -Force -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw [Stop]"The folder $(Split-Path -Leaf $path) is a link to another place. This step doesn't handle that."}
}
function Move-Folder($from,$to){ # A virus scanner may hold a file for a moment.
    for($i=0;;$i++){
        try{[IO.Directory]::Move($from,$to);return}catch{if($i -ge 40){throw [Stop]"Windows didn't let me move the folder $(Split-Path -Leaf $from). Something still uses it."};Start-Sleep -Milliseconds 500}
    }
}
function Remove-Ours($path){ # Only inside the folder of this step.
    if(!$path.StartsWith("$work\",[StringComparison]::OrdinalIgnoreCase)){throw "Not mine: $path"}
    if(Test-Path -LiteralPath $path){Plain $path;[IO.Directory]::Delete($path,$true)}
}
function Files($root){if(Test-Path -LiteralPath $root){Get-ChildItem -LiteralPath $root -Recurse -Force -File}}
function Below($file,$root){$file.Substring($root.Length).TrimStart('\')}
# Models get a second name on the disk, everything else is copied. What is already there stays.
function Bring($from,$to){
    Plain $from
    foreach($f in Files $from){
        $target=Join-Path $to (Below $f.FullName $from)
        if([IO.File]::Exists($target)){continue}
        [void][IO.Directory]::CreateDirectory((Split-Path -Parent $target))
        if($f.Length -ge 1MB){
            try{New-Item -ItemType HardLink -Path $target -Value $f.FullName|Out-Null;continue}catch{}
        }
        [IO.File]::Copy($f.FullName,$target)
    }
}
# Not Get-FileHash: Windows PowerShell can't find it when a newer PowerShell started it.
function Hash($file){
    $h=[Security.Cryptography.SHA256]::Create();$f=[IO.File]::OpenRead($file)
    try{[BitConverter]::ToString($h.ComputeHash($f)).Replace('-','')}finally{$f.Dispose();$h.Dispose()}
}
function Same-Files($from,$to,$skip){ # Every file of the first folder is in the second, byte for byte.
    foreach($f in Files $from){
        $name=Below $f.FullName $from
        if($skip -contains ($name -split '\\')[0]){continue}
        $other=Join-Path $to $name
        if(![IO.File]::Exists($other) -or (Get-Item -Force -LiteralPath $other).Length -ne $f.Length -or (Hash $f.FullName) -ne (Hash $other)){return $false}
    }
    $true
}
function Copy-Checked($from,$to,$skip){
    Plain $from
    foreach($f in Files $from){
        $name=Below $f.FullName $from
        if($skip -contains ($name -split '\\')[0]){continue}
        $target=Join-Path $to $name;[void][IO.Directory]::CreateDirectory((Split-Path -Parent $target));[IO.File]::Copy($f.FullName,$target,$true)
    }
    if(!(Same-Files $from $to $skip)){throw [Stop]'A backup copy is not the same as the original.'}
}
# --- the program
function Running($exe){@(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($exe)) -ErrorAction SilentlyContinue|Where-Object{try{$_.Path -eq $exe}catch{$false}})}
function Quit($exe,[bool]$force){ # As a person does it, so it saves its settings.
    if(!(Running $exe)){return}
    Start-Process -FilePath $exe -ArgumentList '--quit' -WorkingDirectory (Split-Path -Parent $exe)|Out-Null
    for($i=0;$i -lt 60;$i++){if(!(Running $exe)){Start-Sleep -Milliseconds 700;return};Start-Sleep -Milliseconds 500}
    if(!$force){throw [Stop]'Godview is still open and busy. Quit it from its icon near the clock, then start this again.'}
    Running $exe|Stop-Process -Force -ErrorAction SilentlyContinue;Start-Sleep 1
}
function Report($exe,$option,$seconds,[bool]$stays){
    $file=Join-Path $work ('report-'+[guid]::NewGuid().ToString('N').Substring(0,8)+'.json')
    $why='';$answer=$null
    try{$p=Start-Process -FilePath $exe -ArgumentList $option,('"{0}"' -f $file) -WorkingDirectory (Split-Path -Parent $exe) -PassThru}
    catch{return @{ok=$false;why='start'}}
    [void]$p.Handle;$end=(Get-Date).AddSeconds($seconds)
    while((Get-Date) -lt $end -and !(Test-Path -LiteralPath $file) -and !$p.HasExited){Start-Sleep -Milliseconds 300}
    Start-Sleep -Milliseconds 300
    if(Test-Path -LiteralPath $file){$answer=Get-Content -Raw -LiteralPath $file -Encoding UTF8|ConvertFrom-Json;Remove-Item -LiteralPath $file}
    if($answer -eq $null){$why=if($p.HasExited){'start'}else{'hangs'}}elseif(!$answer.Hears){$why=[string]$answer.Why}
    if(!$stays -and !$p.HasExited){if(!$p.WaitForExit(20000)){$p.Kill()}}
    if($stays -and $why -eq ''){ # It must still be there a while later, and answer.
        for($i=0;$i -lt 20;$i++){Start-Sleep 1;$p.Refresh();if($p.HasExited){$why='stops';break}}
        if($why -eq '' -and !$p.Responding){Start-Sleep 5;$p.Refresh();if(!$p.Responding){$why='hangs'}}
    }
    if($answer -ne $null){Say "  numbers: packets $($answer.Packets), sound $($answer.Sound), words $($answer.Words) of $($answer.Of)"}
    @{ok=($why -eq '');why=$why;quiet=($answer -ne $null -and !$answer.Sound)}
}
function Reason($why){
    switch -Regex ($why){
        '^files'{'It needs speech files that are not on this PC yet.'}
        '^microphone'{'It gets no sound from the microphone. Check that the microphone is plugged in and allowed.'}
        '^silent'{'The microphone sends only silence. It may be switched off. If it is on, say something while I listen.'}
        '^speech'{'It does not understand speech.'}
        '^time|^hangs'{'It did not answer in time.'}
        '^stops'{'It started and then closed by itself.'}
        default{'It did not start.'}
    }
}
# --- shortcuts and what starts with Windows
$shell=New-Object -ComObject WScript.Shell
$pins=Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'Microsoft\Internet Explorer\Quick Launch\User Pinned'
$places=@('DesktopDirectory','Programs','Startup'|ForEach-Object{[Environment]::GetFolderPath($_)}|Where-Object{$_})
$pinned=@((Join-Path $pins 'TaskBar'),(Join-Path $pins 'StartMenu'))
function Links($dirs,$exes){
    foreach($d in $dirs){if(Test-Path -LiteralPath $d){foreach($f in Get-ChildItem -LiteralPath $d -Filter *.lnk -File){
        $t=try{$shell.CreateShortcut($f.FullName).TargetPath}catch{''}
        if($exes -contains $t){$f.FullName}
    }}}
}
function Keep-Links{ # The very files, so that going back brings the same ones.
    $all=@();$dir=Join-Path $s.backup 'shortcuts';[void][IO.Directory]::CreateDirectory($dir)
    foreach($f in Links ($places+$pinned) @($s.oldExe)){
        $copy=Join-Path $dir ("$($all.Count) "+(Split-Path -Leaf $f));[IO.File]::Copy($f,$copy,$true);$all+=[pscustomobject]@{at=$f;copy=$copy}
    }
    $all
}
function Keep-Run{
    if(!(Test-Path $run)){return}
    foreach($n in (Get-Item $run).Property){$v=[string](Get-ItemProperty $run).$n;if($v.IndexOf($s.oldExe,[StringComparison]::OrdinalIgnoreCase) -ge 0){[pscustomobject]@{name=$n;value=$v}}}
}
function Move-Entries{
    # Pinned ones keep their place and their name: Windows knows them by file.
    foreach($f in Links $pinned @($s.oldExe)){$l=$shell.CreateShortcut($f);$l.TargetPath=$s.newExe;$l.WorkingDirectory=$now;$l.IconLocation="$($s.newExe),0";$l.Save()}
    foreach($e in @($s.run)){
        $at=$e.value.IndexOf($s.oldExe,[StringComparison]::OrdinalIgnoreCase)
        Remove-ItemProperty $run $e.name -ErrorAction SilentlyContinue
        Set-ItemProperty $run ($e.name.Replace('Drew Orbit','Godview').Replace('DrewOrbit','Godview').Replace('Orbit','Godview')) ($e.value.Remove($at,$s.oldExe.Length).Insert($at,$s.newExe))
    }
}
function Entries-Back{
    foreach($f in Links ($places+$pinned) @($s.newExe)){if(@($s.links|ForEach-Object{$_.at}) -notcontains $f -and $s.oldExe -ne $s.newExe){[IO.File]::Delete($f)}}
    foreach($l in @($s.links)){[void][IO.Directory]::CreateDirectory((Split-Path -Parent $l.at));[IO.File]::Copy($l.copy,$l.at,$true)}
    foreach($e in @($s.run)){
        Remove-ItemProperty $run ($e.name.Replace('Drew Orbit','Godview').Replace('DrewOrbit','Godview').Replace('Orbit','Godview')) -ErrorAction SilentlyContinue
        Set-ItemProperty $run $e.name $e.value
    }
}
# --- going back. Every part looks first whether it is still needed, so it may be cut off and begun again.
function Return-Old($why){
    Say "Going back to the version from before. $why"
    $s.why=$why;Save 'back';Remind $true
    if(Test-Path -LiteralPath $s.newExe){Quit $s.newExe $true}
    $aside=Join-Path $work 'not kept';[void][IO.Directory]::CreateDirectory($aside)
    $stamp=Get-Date -Format 'yyyyMMdd-HHmmss'
    if($s.inPlace){
        $kept=Join-Path $s.backup 'program'
        if(Test-Path -LiteralPath $kept){
            if(Test-Path -LiteralPath $now){Move-Folder $now (Join-Path $aside "program $stamp")}
            Move-Folder $kept $now
        }
        Save 'back' # The same settings folder: put back the files as they were, and keep the newer ones aside.
        if($s.settingsKept){
            $new=Join-Path $aside "settings $stamp"
            Copy-Checked $newData $new $big
            foreach($f in Files $newData){
                $name=Below $f.FullName $newData
                if($big -notcontains ($name -split '\\')[0] -and ![IO.File]::Exists((Join-Path $s.backup "settings\$name"))){[IO.File]::Delete($f.FullName)}
            }
            Copy-Checked (Join-Path $s.backup 'settings') $newData @()
        }
    }else{
        if(Test-Path -LiteralPath $now){Move-Folder $now (Join-Path $aside "program $stamp")}
        # The old version never stopped using its own folder, and nothing there was changed.
        if($s.carried){
            if(Test-Path -LiteralPath $newData){Move-Folder $newData (Join-Path $aside "settings $stamp")}
            $s.carried=$false;Save 'back'
        }
        $before=Join-Path $s.backup 'godview-settings-before'
        if((Test-Path -LiteralPath $before) -and !(Test-Path -LiteralPath $newData)){Move-Folder $before $newData}
        $before=Join-Path $s.backup 'godview-program-before'
        if((Test-Path -LiteralPath $before) -and !(Test-Path -LiteralPath $now)){Move-Folder $before $now}
    }
    Entries-Back
    if($s.wasOpen){
        Start-Process -FilePath $s.oldExe -WorkingDirectory (Split-Path -Parent $s.oldExe)|Out-Null
        for($i=0;$i -lt 20 -and !(Running $s.oldExe);$i++){Start-Sleep -Milliseconds 500}
    }
    Save 'returned';Remind $false
    Say 'The version from before is back, with its settings, models and shortcuts.'
}
# --- the new version is in place: does it really work?
function Try-New{
    Save 'trial'
    Say 'Starting the new version. It listens for a moment.'
    $r=Report $s.newExe '--after-update' 180 $true
    if(!$r.ok){return Reason $r.why}
    if($r.quiet){Say 'It was quiet just now. This version did hear the microphone before it was put in, so it stays.'}
    if(!$s.inPlace){
        if(!(Test-Path -LiteralPath (Join-Path $newData 'About this folder.txt'))){return 'It did not take over the settings.'}
        foreach($f in @(Get-ChildItem -LiteralPath $oldData -File -Force)+@(Get-ChildItem -LiteralPath (Join-Path $oldData 'References') -File -Force -ErrorAction SilentlyContinue)){
            if(@('.tmp','.part','.partial') -notcontains $f.Extension.ToLowerInvariant() -and ![IO.File]::Exists((Join-Path $newData (Below $f.FullName $oldData)))){return 'Something you saved did not come along.'}
        }
    }
    if($s.models -and !@(Files (Join-Path $newData 'Models')|Where-Object{$_.Length -ge 1MB})){
        if($s.inPlace -or !(Test-Path -LiteralPath (Join-Path $oldData 'Models'))){return 'The models did not come along.'}
    }
    Move-Entries
    # The app itself renames the ones on the desktop and in the Start menu, just after its start.
    if($s.oldExe -ne $s.newExe){
        for($i=0;$i -lt 40 -and (Links $places @($s.oldExe));$i++){Start-Sleep -Milliseconds 500}
        if(Links ($places+$pinned) @($s.oldExe)){return 'A shortcut still opens the old version.'}
    }
    ''
}
function Finish{
    [IO.File]::WriteAllText((Join-Path $work 'Go back to the old version.cmd'),"@echo off`r`npowershell.exe -NoProfile -ExecutionPolicy Bypass -File ""%~dp0Update.ps1"" -GoBack`r`npause`r`n")
    Save 'done';Remind $false
    Say 'Done. Godview is updated: it starts, it hears, and your settings, models and shortcuts came along.'
}
function Go-On($unfinished){ # After a power cut.
    Remind $true
    switch($s.stage){
        'back'{Return-Old $s.why}
        'trial'{
            Say 'The update was cut off after the new version was put in. Checking it again.'
            if(!$test){Start-Sleep 20} # Just after signing in, the microphone may not be ready.
            Quit $s.newExe $true
            $bad=Try-New;if($bad){Return-Old $bad}else{Finish}
        }
        'switching'{Return-Old 'The update was cut off halfway.'}
        default{ # Nothing was replaced yet.
            Save 'nothing';Remind $false;Say 'The update was cut off before anything was replaced. The version you have is unchanged.'
        }
    }
}
$lock=New-Object Threading.Mutex($false,'Local\GodviewUpdateStep')
if(!$lock.WaitOne(0)){Write-Host 'An update is already running.';exit 3}
$code=0
try{
    foreach($p in $programs,$was,$now,$work,$oldData,$newData){Plain $p}
    $s=Load
    $open=$s -ne $null -and @('done','returned','nothing') -notcontains $s.stage
    if($Resume){if($open){Go-On};Remind $false;exit 0}
    if($GoBack){
        if($open){Go-On}elseif($s -ne $null -and $s.stage -eq 'done'){Return-Old 'You asked for it.'}else{Say 'There is no update to go back from.'}
        exit 0
    }
    if($open){if($Check){throw [Stop]'An earlier update was cut off. Start this without -Check first.'};Go-On}
    # --- 1. Look first
    $package=Join-Path $PSScriptRoot 'package'
    if(!(Test-Path -LiteralPath "$package\Godview.exe") -or !(Test-Path -LiteralPath "$PSScriptRoot\files.sha256")){throw [Stop]'The new version is not beside this file.'}
    $inPlace=Test-Path -LiteralPath "$now\Godview.exe"
    $folder=if($inPlace){$now}else{$was}
    $oldExe=@("$folder\Godview.exe","$folder\DrewOrbit.exe"|Where-Object{Test-Path -LiteralPath $_})|Select-Object -First 1
    if(!$oldExe){throw [Stop]'I found no installed Godview to update.'}
    $size=(Files $package|Measure-Object Length -Sum).Sum
    $oldSize=(Files $folder|Where-Object{$extras -notcontains ((Below $_.FullName $folder) -split '\\')[0]}|Measure-Object Length -Sum).Sum
    $free=(New-Object IO.DriveInfo ([IO.Path]::GetPathRoot($local))).AvailableFreeSpace
    if($test -and $env:GODVIEW_UPDATE_FREE){$free=[long]$env:GODVIEW_UPDATE_FREE}
    if($free -lt $size*2+$oldSize+1GB){throw [Stop]("Too little free space: I need {0:N1} GB more on this drive." -f (($size*2+$oldSize+1GB-$free)/1GB))}
    [void][IO.Directory]::CreateDirectory($work)
    if($PSScriptRoot -ne $work){[IO.File]::Copy($PSCommandPath,(Join-Path $work 'Update.ps1'),$true)}
    $stamp=Get-Date -Format 'yyyyMMdd-HHmmss'
    $s=[pscustomobject]@{stage='';why='';inPlace=$inPlace;oldExe=$oldExe;newExe="$now\Godview.exe";backup=(Join-Path $work "backup $stamp");wasOpen=$false;carried=$false;settingsKept=$false;models=$false;links=@();run=@()}
    Remind $true;Save 'preparing'
    Say 'Copying the new version beside the old one.'
    $new=Join-Path $work 'new';Remove-Ours $new
    Copy-Checked $package $new @()
    $count=0
    foreach($line in Get-Content -LiteralPath "$PSScriptRoot\files.sha256" -Encoding UTF8){
        if($line -notmatch '^([0-9a-fA-F]{64})  (.+)$'){continue}
        $hash=$Matches[1];$file=Join-Path $new $Matches[2];$count++
        if(![IO.File]::Exists($file) -or (Hash $file) -ne $hash){throw [Stop]'The new version is damaged. Get it again.'}
    }
    if($count -eq 0 -or $count -ne @(Files $new).Count){throw [Stop]'The new version is damaged. Get it again.'}
    foreach($x in $extras){if(Test-Path -LiteralPath "$folder\$x"){Bring "$folder\$x" "$new\$x"}}
    Say 'Trying whether it can hear on this PC. Nothing is replaced yet.'
    $r=Report "$new\Godview.exe" '--hears' 150 $false
    if(!$r.ok){throw [Stop](Reason $r.why)}
    if($Check){Remove-Ours $new;Save 'nothing';Remind $false;Say 'It would work. Nothing was replaced.';exit 0}
    # --- 2. Back up
    $s.wasOpen=[bool](Running $oldExe)
    Quit $oldExe $false
    Say 'Backing up the version you have, its settings and its shortcuts.'
    $b=$s.backup;[void][IO.Directory]::CreateDirectory($b)
    $data=if($inPlace){$newData}else{$oldData}
    $s.models=[bool]@(Files (Join-Path $data 'Models')|Where-Object{$_.Length -ge 1MB})
    if(Test-Path -LiteralPath $data){Copy-Checked $data (Join-Path $b 'settings') $big}
    if(Test-Path -LiteralPath $oldSound){Copy-Checked $oldSound (Join-Path $b 'sound settings') @()}
    if(!$inPlace){Copy-Checked $folder (Join-Path $b 'program') $extras}
    $s.settingsKept=$true;$s.links=@(Keep-Links);$s.run=@(Keep-Run)
    # --- 3. Replace
    Save 'switching'
    if($inPlace){Move-Folder $now (Join-Path $b 'program')}
    else{
        if(Test-Path -LiteralPath $now){Move-Folder $now (Join-Path $b 'godview-program-before')}
        if(Test-Path -LiteralPath $newData){Move-Folder $newData (Join-Path $b 'godview-settings-before')}
        $s.carried=$true;Save 'switching'
    }
    Move-Folder $new $now
    # --- 4. Does it start and hear?
    $bad=Try-New
    if($bad){Return-Old $bad;$code=1}else{Finish}
}catch{
    $text=if($_.Exception -is [Stop]){$_.Exception.Message}else{"Something unexpected went wrong ($($_.Exception.GetType().Name), line $($_.InvocationInfo.ScriptLineNumber))."}
    if($s -ne $null -and @('switching','trial') -contains $s.stage){
        try{Return-Old $text;$code=1}catch{Say "Going back was interrupted: $($_.Exception.Message) I try again at the next Windows start.";$code=2}
    }elseif($s -ne $null -and $s.stage -eq 'back'){Say "Going back was interrupted: $text I try again at the next Windows start.";$code=2}
    else{
        if($s -ne $null -and $s.stage -eq 'preparing'){
            $reopen=$s.wasOpen -and !(Running $s.oldExe)
            try{Save 'nothing';Remind $false;Remove-Ours (Join-Path $work 'new')}catch{}
            if($reopen){Start-Process -FilePath $s.oldExe -WorkingDirectory (Split-Path -Parent $s.oldExe)|Out-Null}
        }
        Say "$text Nothing was replaced.";$code=1
    }
}finally{$lock.ReleaseMutex();$lock.Dispose()}
exit $code
