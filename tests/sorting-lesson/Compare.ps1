#Requires -Version 7
# The whole app with the lesson off and on, silently: spoken phrases, talk and conversations on an imitation PC. The AI model is
# the real one, on the graphics card. No window, sound, key, mouse or file of this computer is touched.
#   pwsh Compare.ps1 -Engine <folder with llama-server.exe> -Models <folder with model-4B.gguf> -Lesson <lesson-3.gguf> -Requests <folder with *.tsv>
# Each start does one piece of one to three minutes, the next start the next one. At the end it prints the comparison.
# To stop: Ctrl+C, or a file named STOP beside this script. -Url and -UrlOn use engines that run already (off, on).
param([string]$Engine='',[string]$Models='',[string]$Lesson='',[string]$Requests='',[string]$Out="$PSScriptRoot/out",[string]$Only='',[string]$Url='',[string]$UrlOn='',[switch]$Score)
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Force $Out | Out-Null;$Out=(Resolve-Path $Out).Path
$tests=Split-Path $PSScriptRoot
function Lines($files){foreach($f in $files){Get-Content -LiteralPath $f | Where-Object {$_ -and $_ -notmatch '^#'}}}
function Pieces{
    # Own numbers: the lists count from 1 again and again.
    $n=0;$own=@(Lines @("$tests/spoken-intent/phrases.tsv","$tests/spoken-intent/guards.tsv","$tests/spoken-intent/endings.tsv") | ForEach-Object {$n++;$c=$_ -split "`t";"$n`t$($c[1])`t$($c[2])`t$($c[3])"})
    Set-Content "$Out/phrases.tsv" $own -Encoding utf8
    $names=@('phrases')
    if($Requests){
        $all=@(Lines (Get-ChildItem $Requests -Filter *.tsv | Sort-Object Name | ForEach-Object FullName) | ForEach-Object {$c=$_ -split "`t";"$($c[0])`t$($c[1])`t$($c[2])`t$($c[3])"})
        $talk=@($all | Where-Object {($_ -split "`t")[3] -eq 'none'});$jobs=@($all | Where-Object {($_ -split "`t")[3] -ne 'none'})
        Set-Content "$Out/talk.tsv" $talk -Encoding utf8;$names+='talk'
        for($i=0;$i*260 -lt $jobs.Count;$i++){Set-Content "$Out/requests$($i+1).tsv" @($jobs | Select-Object -Skip ($i*260) -First 260) -Encoding utf8;$names+="requests$($i+1)"}
    }
    $names+'conversations'
}
# What happened to one sentence, from the line the whole-app test wrote. No line: exactly what was wanted.
function Judge($want,$got){
    if($null -eq $got){return 'right'}
    $did=[regex]::Match($got,'^got (?:after )?\[(.*?)\](?: model|$| ;)').Groups[1].Value;$screen=$got -match 'operate:'
    $ways=@($want -split ' / ' | ForEach-Object Trim)
    if($ways -contains 'none' -and $ways.Count -eq 1){return $did ? 'acts on talk' : $screen ? 'talk taken for work on the screen' : 'right'}
    if($did){return ($ways | Where-Object {$_ -eq $did -or $_.Replace('+',' + ') -eq $did}) ? 'right' : 'something else done'}
    if($screen){return $ways -contains 'ai' ? 'right' : 'the slower way'}
    return ($ways | Where-Object {$_ -in 'ask','none'}) ? 'right' : 'nothing done'
}
function Compare-Runs($names){
    $order='right','the slower way','nothing done','talk taken for work on the screen','acts on talk','something else done'
    foreach($name in $names | Where-Object {$_ -ne 'conversations'}){
        $how=@{};$raw=@{}
        foreach($mode in 'off','on'){
            $file="$Out/$name-$mode.txt";if(!(Test-Path $file)){continue}
            $rows=@{};foreach($l in Get-Content $file){$c=$l -split "`t";if($c.Count -ge 6 -and $c[0] -in 'WRONG','MISS','MODEL'){$rows[$c[1]]=$c[5]}}
            $how[$mode]=@{};$raw[$mode]=$rows
            foreach($l in Get-Content "$Out/$name.tsv"){$c=$l -split "`t";$how[$mode][$c[0]]=Judge $c[3] $rows[$c[0]]}
            $count=$how[$mode].Values | Group-Object -AsHashTable -AsString
            "{0,-14}{1,-4}{2,4} sentences: {3}" -f $name,$mode,$how[$mode].Count,(($order | Where-Object {$count[$_]} | ForEach-Object {"$($count[$_].Count) $_"}) -join ', ')
        }
        if($how.Count -eq 2){foreach($l in Get-Content "$Out/$name.tsv"){$c=$l -split "`t";$a=$how.off[$c[0]];$b=$how.on[$c[0]]
            if($a -ne $b){"   $($order.IndexOf($b) -gt $order.IndexOf($a) ? 'WORSE ' : 'better') [$($c[0])] $($c[2]) | wanted $($c[3]) | off: $a $($raw.off[$c[0]]) | on: $b $($raw.on[$c[0]])"}}}
    }
    foreach($mode in 'off','on'){if(Test-Path "$Out/conversations-$mode.txt"){"conversations, lesson $mode";Get-Content "$Out/conversations-$mode.txt" | Where-Object {$_ -match '^(TOTAL|WRONG)'} | ForEach-Object {"   $_"}}}
}
$names=@(Pieces)
if($Score){Compare-Runs $names;return}
if($Only){$next=$Only}else{$next=@(foreach($m in 'off','on'){foreach($n in $names){if(!(Test-Path "$Out/$n-$m.txt")){"$n-$m"}}})[0]}
if(!$next){Compare-Runs $names;'Everything is done.';return}
if(Test-Path "$PSScriptRoot/STOP"){'There is a file named STOP here. Nothing was started.';return}
$name,$mode=$next -split '-';$server=$null;$at=$mode -eq 'on' ? $UrlOn : $Url;$key=''
$clock=[Diagnostics.Stopwatch]::StartNew()
try{
    if(!$at){
        $exe=Join-Path $Engine 'llama-server.exe';$gguf=Join-Path $Models 'model-4B.gguf'
        foreach($f in @($exe,$gguf)+($mode -eq 'on' ? $Lesson : @())){if(!$f -or !(Test-Path -LiteralPath $f)){throw "Not found: $f. Give -Engine, -Models and -Lesson."}}
        $list=(& $exe --list-devices 2>&1 | ForEach-Object {"$_"} | Out-String)
        $dev=[regex]::Matches($list,'(?m)^\s*(Vulkan\d+): ([^\r\n]+)') | Sort-Object {!$_.Value.Contains('NVIDIA')} | Select-Object -First 1
        if(!$dev){throw 'The engine sees no graphics card.'}
        $free=[regex]::Match($dev.Value,'(\d+) MiB free');$need=[int]((Get-Item -LiteralPath $gguf).Length/1MB)+3000
        if($free.Success -and [int]$free.Groups[1].Value -lt $need){throw "Only $($free.Groups[1].Value) MB of graphics memory is free and this needs about $need. Close Godview or the game first."}
        $probe=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$probe.Start();$port=$probe.LocalEndpoint.Port;$probe.Stop();$at="http://127.0.0.1:$port";$key=[guid]::NewGuid().ToString('N')
        # As Godview starts it, without the part for pictures.
        $a="--host 127.0.0.1 --port $port -m `"$gguf`" -c 12288 -np $($mode -eq 'on' ? 6 : 5) -kvu --kv-unified-per-slot 11264 --no-cache-idle-slots --offline --no-slots -t 6 -ngl 99 -ub 128 -dev $($dev.Groups[1].Value) --reasoning off --no-webui --log-disable --cache-ram 0"
        if($mode -eq 'on'){$a+=" --lora `"$Lesson`""}
        $env:LLAMA_API_KEY=$key;$server=Start-Process -FilePath $exe -ArgumentList $a -WorkingDirectory $Engine -WindowStyle Hidden -PassThru;$env:LLAMA_API_KEY=$null
        while($true){
            if($server.HasExited){throw "The engine stopped with code $($server.ExitCode)."}
            try{if((Invoke-WebRequest "$at/health" -TimeoutSec 2 -SkipHttpErrorCheck).StatusCode -eq 200){break}}catch{}
            if($clock.Elapsed.TotalSeconds -gt 60){throw 'The engine did not get ready within 60 seconds.'}
            Start-Sleep -Milliseconds 200}
    }
    $env:ORBIT_TEST_ENGINE=$at;$env:ORBIT_TEST_KEY=$key;$env:ORBIT_TEST_LESSON=$mode -eq 'on' ? '1' : ''
    $temp="$Out/$next.part"
    if($name -eq 'conversations'){& "$tests/conversation/Conversation.ps1" *>&1 | Out-File $temp -Encoding utf8}
    else{& "$tests/spoken-intent/SpokenIntent.ps1" -Phrases "$Out/$name.tsv" -Set All *>&1 | Out-File $temp -Encoding utf8}
    Move-Item $temp "$Out/$next.txt" -Force
    "$next done in $([int]$clock.Elapsed.TotalSeconds) seconds: $(Get-Content "$Out/$next.txt" -Tail 1)"
    if(!$Only){"Start again for the next piece."}
}finally{
    $env:ORBIT_TEST_ENGINE=$env:ORBIT_TEST_KEY=$env:ORBIT_TEST_LESSON=$null
    if($server -and !$server.HasExited){$server.Kill();[void]$server.WaitForExit(5000)}   # Only the engine started here.
}
