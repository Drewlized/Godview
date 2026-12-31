#Requires -Version 7
# Every step of the start, and the first request: from the click until the window stands, until it hears, and until
# "what time is it" and "open notepad" are done, typed at once, a moment later, or spoken. Warm is a start soon after another one. Cold is
# a start after Windows gave up every file it had kept in memory, as after switching the PC on.
# The microphone is made up and says one sentence. The speech models are the real ones. No AI model: these requests need none.
# Only for a disposable GitHub computer: it starts Godview many times and installs speech models for this user.
# -OwnPc also tries the hidden measurement for somebody's own PC (Control.cs), with the same copies.
# -Before names a commit to compare with. -Kinds: now, before, compiled (compiled ahead), plain (without the running profile of .NET).
param([int]$Warm=7,[int]$Cold=3,[string]$Before='',[string[]]$Kinds=@('now'),[string[]]$First=@('none','time','app','later','spoken'),[switch]$OwnPc)
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable GitHub runner.'}
$Kinds=@($Kinds -split ',');$First=@($First -split ',')
$project=(Resolve-Path "$PSScriptRoot/../..").Path
$work=Join-Path $project ('artifacts/start-steps-'+[guid]::NewGuid().ToString('N').Substring(0,10))
Add-Type -TypeDefinition @'
using System;using System.Runtime.InteropServices;
public static class Memory{
    [StructLayout(LayoutKind.Sequential,Pack=1)] struct Right{public int Count;public long Luid;public int Attributes;}
    [DllImport("advapi32.dll",SetLastError=true)] static extern bool OpenProcessToken(IntPtr p,int access,out IntPtr token);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool LookupPrivilegeValue(string system,string name,out long luid);
    [DllImport("advapi32.dll",SetLastError=true)] static extern bool AdjustTokenPrivileges(IntPtr token,bool none,ref Right right,int size,IntPtr old,IntPtr length);
    [DllImport("ntdll.dll")] static extern int NtSetSystemInformation(int what,ref int value,int size);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    public static string Forget(){
        IntPtr token;var right=new Right{Count=1,Attributes=2};
        OpenProcessToken(GetCurrentProcess(),0x28,out token);LookupPrivilegeValue(null,"SeProfileSingleProcessPrivilege",out right.Luid);
        AdjustTokenPrivileges(token,false,ref right,0,IntPtr.Zero,IntPtr.Zero);
        string said="";foreach(int step in new[]{3,4}){int value=step;said+=NtSetSystemInformation(80,ref value,4).ToString("x")+" ";}return said.Trim(); // Write changed pages, then empty the standby list.
    }
}
'@
function New-Copy([string]$name,[string]$source,[bool]$ready){
    $said=dotnet run -c Release --project "$PSScriptRoot/patch" -- "$work/$name-src" $source 2>&1
    if($LASTEXITCODE){$said | Out-String | Write-Output;throw 'patch failed'}
    $said=dotnet publish "$work/$name-src/DrewOrbit.csproj" -c Release -r win-x64 --self-contained true "-p:PublishReadyToRun=$ready" -o "$work/$name" 2>&1
    if($LASTEXITCODE){$said | Out-String | Write-Output;throw 'publish failed'}
    "{0}: {1:0} MB" -f $name,((Get-ChildItem "$work/$name" -File | Measure-Object Length -Sum).Sum/1MB)
}
function Start-One([string]$kind,[string]$first){
    $file="$work/steps.txt";Remove-Item $file -ErrorAction SilentlyContinue
    $env:DOTNET_TieredPGO=($kind -eq 'plain') ? '0' : $null
    $exe=($kind -eq 'plain') ? "$work/now/Godview.exe" : "$work/$kind/Godview.exe"
    $options=@('--start-steps',$first,$file);if($first -eq 'spoken'){$options+='--talk'}
    $p=Start-Process $exe -ArgumentList $options -PassThru -WorkingDirectory $work
    if(!$p.WaitForExit(80000)){$p.Kill();$p.WaitForExit()}
    if(Test-Path $file){return ,@(Get-Content $file)}
    ,@("STEP 0 FAIL nothing written, exit $($p.ExitCode)")
}
function Middle($v){$v=@($v | Sort-Object);$v[[int][math]::Floor(($v.Count-1)/2)]}
$code=1
try{
    New-Item -ItemType Directory "$work/profile" -Force | Out-Null
    $env:STEPS_PROFILE="$work/profile"
    New-Copy now "$project/src" $false
    if($Before){git -C $project worktree add -q --detach "$work/old" $Before;if($LASTEXITCODE){throw 'no such commit'};New-Copy before "$work/old/src" $false}
    if($Kinds -contains 'compiled'){New-Copy compiled "$project/src" $true}
    $voice=New-Object -ComObject SAPI.SpVoice;$to=New-Object -ComObject SAPI.SpFileStream
    $to.Format.Type=18;$to.Open("$work/words.wav",3);$voice.AudioOutputStream=$to;[void]$voice.Speak('What time is it?');$to.Close();$env:STEPS_WORDS="$work/words.wav"
    $install=Start-Process "$work/now/Godview.exe" --install-speech -PassThru -Wait;"speech models: exit $($install.ExitCode)"
    $env:STEPS_MODELS="$([Environment]::GetFolderPath('LocalApplicationData'))/Godview/Models"
    $all=@{};$bad=0
    for($i=0;$i -le $Warm+$Cold;$i++){foreach($what in $First){foreach($kind in $Kinds){
        $temper=$i -eq 0 ? 'first' : $i -le $Warm ? 'warm' : 'cold'
        if($temper -eq 'cold'){$said=[Memory]::Forget();if($said -ne '0 0'){"standby list: $said"}}
        $lines=Start-One $kind $what
        foreach($line in $lines | Where-Object{$_ -cmatch 'FAIL'}){$bad++;"$temper $kind $what`: $line"}
        $key="$temper|$what|$kind";if(!$all[$key]){$all[$key]=[Collections.Generic.List[object]]::new()};$all[$key].Add($lines)
    }}}
    foreach($temper in 'first','warm','cold'){foreach($what in $First){foreach($kind in $Kinds){
        $runs=$all["$temper|$what|$kind"];if(!$runs){continue}
        $points=@($runs[0] | Where-Object{$_ -match '^STEP \d+ (POINT|reader|microphone|request)'} | ForEach-Object{($_ -split ' ',3)[2]} | Select-Object -Unique)
        $said=foreach($p in $points){$v=@($runs | ForEach-Object{$_ | Where-Object{$_ -like "STEP * $p"} | Select-Object -First 1} | ForEach-Object{[int]($_ -split ' ')[1]});if($v){"$($p -replace '^POINT ','**') $(Middle $v) ($(($v | Measure-Object -Minimum).Minimum)-$(($v | Measure-Object -Maximum).Maximum))"}}
        "TIMES $temper, $what, $kind ($($runs.Count)): "+($said -join ' | ')
    }}}
    foreach($temper in 'warm','cold'){foreach($kind in $Kinds){
        $runs=$all["$temper|$($First[0])|$kind"];if(!$runs){continue}
        "PIECES $temper $kind, each of 8 ms or more:"
        $names=@($runs[0] | Where-Object{$_ -like 'STEP *'} | ForEach-Object{($_ -split ' ',3)[2]})
        $took=@{};$at=@{}
        foreach($run in $runs){$last=0;foreach($line in $run | Where-Object{$_ -like 'STEP *'}){$n,$ms,$name=$line -split ' ',3;if($name -like 'reader*'){continue};if(!$took[$name]){$took[$name]=@();$at[$name]=@()};$took[$name]+=[int]$ms-$last;$at[$name]+=[int]$ms;$last=[int]$ms}}
        foreach($name in $names){if($took[$name] -and (Middle $took[$name]) -ge 8){"  {0,5} ms, done at {1,5}  {2}" -f (Middle $took[$name]),(Middle $at[$name]),$name}}
        "BUSY $temper $kind, one start, the window's thread for 40 ms or more:"
        $runs[-1] | Where-Object{$_ -match '^WORK (\d+) (\d+) ' -and [int]$Matches[2] -ge 40} | Select-Object -First 25 | ForEach-Object{"  $_"}
    }}
    if($OwnPc){
        New-Item -ItemType Directory "$work/pc" | Out-Null
        foreach($copy in 'before','now'){if(Test-Path "$work/$copy"){Copy-Item "$work/$copy" "$work/pc/$copy" -Recurse}}
        foreach($name in 'STEPS_PROFILE','STEPS_MODELS','STEPS_WORDS','DOTNET_TieredPGO'){Remove-Item "env:$name" -ErrorAction SilentlyContinue}
        $p=Start-Process "$work/pc/now/Godview.exe" --start-steps-control -PassThru;$seen=0
        while(!$p.WaitForExit(200)){$seen=[Math]::Max($seen,(Get-Process Godview -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0).Count)}
        "OWN PC: exit $($p.ExitCode), windows seen $seen, left running $(@(Get-Process Godview -ErrorAction SilentlyContinue).Count), work folder left $(Test-Path "$work/pc/work")"
        Get-Content "$work/pc/result.txt" | ForEach-Object{"  $_"}
        if($p.ExitCode -or $seen){$bad++}
    }
    "END OF START-STEPS, $bad problems";$code=$bad ? 2 : 0
}catch{$_ | Out-String | Write-Output}
finally{
    if($Before){git -C $project worktree remove --force "$work/old" 2>$null}
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
exit $code
