#Requires -Version 7
# Whole jobs with the real AI model (4B, on the processor) and real programs. Moves the real mouse, empties Downloads and Pictures,
# and closes Notepad, Paint and the browsers. Only for a disposable computer.
param([Parameter(Mandatory)][switch]$DisposableSession,[switch]$BuildOnly,[string]$Jobs='')
$ErrorActionPreference='Stop'
if(!$BuildOnly -and (!$DisposableSession -or ![Environment]::UserInteractive -or !$env:GITHUB_ACTIONS)){throw 'Use only an isolated interactive Windows runner.'}
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$base=if($env:RUNNER_TEMP){$env:RUNNER_TEMP}else{[IO.Path]::GetTempPath()}
$work=(New-Item -ItemType Directory (Join-Path $base ('gv'+[guid]::NewGuid().ToString('N').Substring(0,12)))).FullName
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
Copy-Item (Join-Path $root 'src/skills') $work -Recurse
Copy-Item "$PSScriptRoot/WholeTrial.cs" $work
function Update-Source($file,$old,$new){
    $path=Join-Path $work $file;$s=Get-Content -Raw -LiteralPath $path
    if($s.Split($old).Count -ne 2){throw "Update the trial boundary in $file"}
    Set-Content -LiteralPath $path -Value $s.Replace($old,$new) -Encoding utf8 -NoNewline
}
Get-ChildItem $work -Filter '*.cs' | ForEach-Object {
    $s=Get-Content -Raw -LiteralPath $_
    if($_.Name -ne 'WholeTrial.cs' -and $s.Contains('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)')){
        $s.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','System.IO.Path.GetFullPath("ONLY-FIXTURE")') | Set-Content -LiteralPath $_ -Encoding utf8 -NoNewline
    }
}
Update-Source Popup.cs 'await TypedPaint();' 'await RunWholeTrial();'
# The runner's programs run as administrator. Only this test build may use them.
Update-Source Desktop.cs '    static bool StandardUser(uint pid)' '    static bool StandardUser(uint pid)=>true;
    static bool ReallyStandard(uint pid)'
# The same model and the same start options as in the app. Only the start itself is outside, and it may take its time without a graphics card.
Update-Source Brain.cs '        string runtime=ModelStore.EngineRuntimeDirectory;' '        if(Environment.GetEnvironmentVariable("GODVIEW_ENGINE") is {Length:>0} engine){
            lock(lifecycle){process=Process.GetProcessById(int.Parse(Environment.GetEnvironmentVariable("GODVIEW_ENGINE_ID")!));client=new HttpClient{BaseAddress=new Uri(engine),Timeout=TimeSpan.FromMinutes(12)};placed=(0,null,true,false);}
            return;
        }
        string runtime=ModelStore.EngineRuntimeDirectory;'
Update-Source Brain.cs 'if(Online==null)wanted=Suited(chosen);' 'wanted="4B";'
Update-Source Brain.cs 'var patience=timeout??TimeSpan.FromSeconds(100);' 'var patience=TimeSpan.FromMinutes(10);'
Update-Source Brain.cs 'deadline.CancelAfter(patience);' '{}'
Update-Source Brain.cs '=> Generate(prompt,picture,_=>{},token,instructions,goal:goal);' '=> Popup.TrialPlan(instructions,prompt,picture,()=>Generate(prompt,picture,_=>{},token,instructions,goal:goal));'
Update-Source Brain.cs '=> Generate(prompt,null,_=>{},token,instructions,goal:goal,shape:new(900,Format:new {type="json_object"},Slot:EngineSlots.Planner));' '=> Popup.TrialPlan(instructions,prompt,null,()=>Generate(prompt,null,_=>{},token,instructions,goal:goal,shape:new(900,Format:new {type="json_object"},Slot:EngineSlots.Planner)));'
Push-Location $work
$server=$null
try{
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -p:EnableWindowsTargeting=true -o app
    if($LASTEXITCODE){throw 'Build failed'}
    if($BuildOnly){Write-Output 'Built only';return}
    New-Item -ItemType Directory engine,out | Out-Null
    curl.exe -sSfL --retry 4 -o engine.zip https://github.com/ggml-org/llama.cpp/releases/download/b13805/llama-b13805-bin-win-cpu-x64.zip
    Expand-Archive engine.zip engine
    foreach($name in 'model-4B.gguf','vision-4B.gguf'){
        $line=Get-Content "$root/src/strong-models.txt" | Where-Object {($_ -split '\s+')[1] -eq $name}
        $hash,$null,$url=$line -split '\s+'
        curl.exe -sSfL --retry 4 -o $name $url
        if((Get-FileHash $name).Hash -ne $hash){throw "$name is not the expected file"}
    }
    $exe=(Get-ChildItem engine -Recurse -Filter llama-server.exe)[0].FullName
    $server=Start-Process $exe "--host 127.0.0.1 --port 18081 -m `"$work/model-4B.gguf`" --mmproj `"$work/vision-4B.gguf`" -c 12288 -np 4 -kvu --kv-unified-per-slot 11264 --no-cache-idle-slots --offline --no-slots -t 4 -ngl 0 --no-mmproj-offload --no-webui --cache-ram 0" -PassThru -WindowStyle Hidden -RedirectStandardError "$work/engine.log"
    for($i=0;$i -lt 180;$i++){try{if((Invoke-RestMethod http://127.0.0.1:18081/health -TimeoutSec 2).status -eq 'ok'){break}}catch{};Start-Sleep 1}
    if($i -eq 180){Get-Content engine.log -Tail 20;throw 'The engine did not start'}
    $env:GODVIEW_ENGINE='http://127.0.0.1:18081/';$env:GODVIEW_ENGINE_ID=$server.Id;$env:GODVIEW_JOBS=$Jobs
    foreach($s in 'ORBIT_LONGER_JOBS','ORBIT_EDIT_TEXT','ORBIT_BEFORE_AFTER'){Set-Item "env:$s" '1'}
    # The welcome pages of a browser that was never used are not a part of these jobs.
    foreach($k in 'HKLM:\SOFTWARE\Policies\Microsoft\Edge','HKLM:\SOFTWARE\Policies\Google\Chrome'){New-Item $k -Force | Out-Null}
    New-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Edge' HideFirstRunExperience -Value 1 -PropertyType DWord -Force | Out-Null
    (New-Object -ComObject Shell.Application).MinimizeAll();Start-Sleep 1
    $p=Start-Process "$work/app/Godview.exe" '--verify-typed-paint' -WorkingDirectory "$work/out" -PassThru
    if(!$p.WaitForExit(4800000)){$p.Kill($true);Write-Warning 'The trial timed out'}
    $keep=New-Item -ItemType Directory -Force "$root/artifacts/whole-windows"
    Copy-Item "$work/out/*" $keep -Include '*.txt','*.json','*.jpg'
    Write-Output '===== whole jobs';Get-Content "$work/out/verification.txt"
}finally{if($server){Stop-Process -Id $server.Id -Force -ErrorAction Continue};Pop-Location}
