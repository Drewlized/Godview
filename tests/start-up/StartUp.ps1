#Requires -Version 7
# How long from the click until the window is there, and until Godview can hear the first word?
# Four copies of the app with the real speech models: before, with the reader loading beside the window, with its
# model also read only once, and with the program compiled ahead as well. The first start of each copy is shown apart.
# Only for a disposable GitHub computer: it starts Godview many times and installs speech models for this user.
param([int]$Times=8,[string]$Only)
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable GitHub runner.'}
$project=(Resolve-Path "$PSScriptRoot/../..").Path
$work=Join-Path $project ('artifacts/start-up-'+[guid]::NewGuid().ToString('N').Substring(0,10))
function Set-Once([string]$file,[string]$old,[string]$new){
    $text=[IO.File]::ReadAllText($file).Replace("`r`n","`n");$parts=$text.Split($old)
    if($parts.Count -ne 2){throw "Update the start-up test: '$old' in $(Split-Path $file -Leaf) was found $($parts.Count-1) times"}
    [IO.File]::WriteAllText($file,$parts[0]+$new+$parts[1])
}
function New-Copy([string]$name,[bool]$loadsBeside,[bool]$readsOnce,[bool]$ready){
    $src="$work/$name-src";Copy-Item "$project/src" $src -Recurse -Exclude bin,obj
    Copy-Item "$PSScriptRoot/Marks.cs" $src
    if(!$loadsBeside){Set-Once "$src/Popup.cs" "        if(hearSoon)LoadReader();`n" ''}
    if(!$readsOnce){Set-Once "$src/Streaming.cs" 'ReaderKind.Of(cfg.ModelConfig.Transducer.Encoder)' '""'}
    Set-Once "$src/Popup.cs" "        check=args.Contains(`"--verify`");`n" "        Marks.Now(`"main`");if(args.Contains(`"--install-speech`")){Marks.Install().GetAwaiter().GetResult();return;}`n        check=args.Contains(`"--verify`");`n"
    Set-Once "$src/Popup.cs" "        InitializeComponent();`n" "        Marks.Now(`"window made`");`n        InitializeComponent();Marks.Now(`"window read`");`n"
    Set-Once "$src/Popup.cs" "        Restore();`n        HistoryPrune();`n" "        Marks.Now(`"start`");Restore();Marks.Now(`"settings`");`n        HistoryPrune();`n"
    Set-Once "$src/Popup.cs" "        GetReadyToHear();`n    }`n" "        _=Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,()=>Marks.Now(`"shown`"));GetReadyToHear();`n    }`n"
    Set-Once "$src/Streaming.cs" "        var cfg=new OnlineRecognizerConfig();`n" "        Marks.Now(`"reader begins`");var cfg=new OnlineRecognizerConfig();`n"
    Set-Once "$src/Streaming.cs" "        decoder=new OnlineRecognizer(cfg);`n" "        decoder=new OnlineRecognizer(cfg);Marks.Now(`"reader ready`");`n"
    Set-Once "$src/Live.cs" "            _=Task.Run(voice.LoadCommandModel);`n" "            Marks.Now(`"hears`");_=Task.Run(voice.LoadCommandModel);`n"
    $said=dotnet publish "$src/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false "-p:PublishReadyToRun=$ready" -o "$work/$name" 2>&1
    if($LASTEXITCODE){$said | Out-String | Write-Output;throw 'publish failed'}
    $size=(Get-ChildItem "$work/$name" -File | Measure-Object Length -Sum).Sum/1MB
    "{0}: {1:0} MB" -f $name,$size
}
function Start-One([string]$name,[string]$mode,[string]$opening){
    $settings=New-Item -ItemType Directory -Force "$([Environment]::GetFolderPath('LocalApplicationData'))/Drew Orbit"
    if($opening){Set-Content "$settings/preferences.json" ('{"Opening":{"Start":"'+$opening+'"}}')}else{Remove-Item "$settings/preferences.json" -ErrorAction SilentlyContinue}
    $file="$work/marks.txt";Remove-Item $file -ErrorAction SilentlyContinue;$env:GODVIEW_MARKS=$file
    $go=@{FilePath="$work/$name/DrewOrbit.exe";PassThru=$true};if($mode){$go.ArgumentList=$mode}
    $p=Start-Process @go
    $wait=[Diagnostics.Stopwatch]::StartNew()
    while(!(Test-Path $file) -and $wait.Elapsed.TotalSeconds -lt 40 -and !$p.HasExited){Start-Sleep -Milliseconds 100}
    Start-Sleep -Milliseconds 300
    if(!$p.HasExited){$p.Kill();$p.WaitForExit()}
    if(!(Test-Path $file)){"$name`: nothing after $([int]$wait.Elapsed.TotalSeconds) s";return}
    $marks=[ordered]@{};foreach($line in Get-Content $file){$k,$v=$line.Split('=');$marks[$k]=[int]$v};,$marks
}
$code=1
try{
    New-Item -ItemType Directory $work | Out-Null
    $all=@{}
    # --talk begins to listen at once. Without it, this is a click on the program, and the reader loads by itself.
    $kinds=@('before','beside','once','compiled' | ForEach-Object{,@($_,$_,'--talk','none')})+@(,@('click before','before','','none'))+@(,@('click once','once','','none'))
    if(Test-Path "$project/src/Openings.cs"){$kinds+=,@('click once, opening','once','','')}
    if($Only){$kinds=@($kinds | Where-Object{$_[0] -match $Only})}
    # The copy called before also installs the speech models.
    foreach($copy in @('before') + @($kinds | ForEach-Object{$_[1]}) | Select-Object -Unique){New-Copy $copy ($copy -ne 'before') ($copy -in 'once','compiled') ($copy -eq 'compiled')}
    $install=Start-Process "$work/before/DrewOrbit.exe" --install-speech -PassThru -Wait;"speech models: exit $($install.ExitCode)"
    for($i=0;$i -le $Times;$i++){foreach($kind in $kinds){
        $name=$kind[0]
        $m=Start-One $kind[1] $kind[2] $kind[3]
        if($m -is [string]){$m;continue}
        if($i -eq 0){"FIRST $name "+(($m.GetEnumerator() | ForEach-Object{"$($_.Key) $($_.Value)"}) -join ', ');continue}
        if(!$all[$name]){$all[$name]=[Collections.Generic.List[object]]::new()};$all[$name].Add($m)
    }}
    foreach($name in $kinds | ForEach-Object{$_[0]}){
        if(!$all[$name]){continue}
        $line=foreach($k in $all[$name][0].Keys){$v=@($all[$name] | ForEach-Object{$_[$k]} | Sort-Object);"$k $($v[[int][math]::Floor($v.Count/2)]) ($($v[0])-$($v[-1]))"}
        "MIDDLE of $($all[$name].Count) $name`: "+($line -join ', ')
    }
    'END OF START-UP';$code=0
}catch{$_ | Out-String | Write-Output}
finally{Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue}
exit $code
