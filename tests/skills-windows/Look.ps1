#Requires -Version 7
# Writes down what Windows tells about a program's window, menus and tabs, so that skills get the right names.
# ONLY for a disposable GitHub computer: it installs and starts programs. It presses nothing but the program's own menus and tabs.
param([switch]$DisposableSession,[Parameter(Mandatory)][string]$Program)
if(!$DisposableSession -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable GitHub computer'}
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Windows.Forms
try{Set-DisplayResolution -Width 1920 -Height 1080 -Force -ErrorAction Stop}catch{}
$A=[Windows.Automation.AutomationElement];$S=[Windows.Automation.TreeScope];$T=[Windows.Automation.ControlType];$any=[Windows.Automation.Condition]::TrueCondition
$known=@{
    handbrake=@('HandBrake.HandBrake',"$env:ProgramFiles\HandBrake\HandBrake.exe","`"$env:PUBLIC\clip.y4m`"")
    chromeset=@('',"$env:ProgramFiles\Google\Chrome\Application\chrome.exe",'--force-renderer-accessibility --no-first-run --no-default-browser-check --start-maximized chrome://settings/')
    edgeset=@('',"${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",'--force-renderer-accessibility --no-first-run --start-maximized edge://settings/')
    '7zip'=@('7zip.7zip',"$env:ProgramFiles\7-Zip\7zFM.exe",'')
    reader=@('Adobe.Acrobat.Reader.64-bit',"$env:ProgramFiles\Adobe\Acrobat DC\Acrobat\Acrobat.exe",'')
    brave=@('Brave.Brave',"$env:ProgramFiles\BraveSoftware\Brave-Browser\Application\brave.exe",'about:blank')
    sharex=@('ShareX.ShareX',"$env:ProgramFiles\ShareX\ShareX.exe",'')
    sumatra=@('SumatraPDF.SumatraPDF',"$env:ProgramFiles\SumatraPDF\SumatraPDF.exe",'')
    qbittorrent=@('qBittorrent.qBittorrent',"$env:ProgramFiles\qBittorrent\qbittorrent.exe",'')
    gimp=@('GIMP.GIMP.3',"$env:ProgramFiles\GIMP 3\bin\gimp-3.exe",'')
    calibre=@('calibre.calibre',"$env:ProgramFiles\Calibre2\calibre.exe",'')
}
function Put($e,$depth){
    try{$c=$e.Current;$kind=$c.ControlType.ProgrammaticName.Substring(12);$r=$c.BoundingRectangle
        $state='';$p=$null
        if($e.TryGetCurrentPattern([Windows.Automation.TogglePattern]::Pattern,[ref]$p)){$state+=" [$($p.Current.ToggleState)]"}
        if($e.TryGetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$p)){$state+=" {$($p.Current.ExpandCollapseState)}"}
        "$('  '*$depth)$kind `"$($c.Name)`" #$($c.AutomationId) <$($c.AcceleratorKey)|$($c.AccessKey)>$state$(if(!$c.IsEnabled){' off'})$(if($c.IsOffscreen){' hidden'}) $([int]$r.X),$([int]$r.Y),$([int]$r.Width)x$([int]$r.Height)"
    }catch{}
}
$script:left=0
# A made-up video of ten seconds.
$film=[IO.File]::Create("$env:PUBLIC/clip.y4m");$b=[Text.Encoding]::ASCII.GetBytes("YUV4MPEG2 W320 H240 F10:1 Ip A1:1 C420jpeg`n");$film.Write($b,0,$b.Length);$f=[Text.Encoding]::ASCII.GetBytes("FRAME`n");$half=[byte[]]::new(38400);[Array]::Fill($half,[byte]128)
for($i=0;$i -lt 100;$i++){$y=[byte[]]::new(76800);[Array]::Fill($y,[byte](40+$i));$film.Write($f,0,6);$film.Write($y,0,76800);$film.Write($half,0,38400)};$film.Close()
function Tree($e,$depth,$max){
    if($script:left-- -le 0){return}
    Put $e $depth
    if($depth -ge $max){return}
    try{foreach($c in $e.FindAll($S::Children,$any)){Tree $c ($depth+1) $max}}catch{}
}
function Windows-Of($name){
    foreach($w in $A::RootElement.FindAll($S::Children,$any)){try{if((Get-Process -Id $w.Current.ProcessId -ErrorAction Stop).ProcessName -like $name){$w}}catch{}}
}
foreach($key in $Program.Split('+')){
    $id,$exe,$arg=$known[$key]
    "######## $key"
    if(!(Test-Path $exe)){winget install --id $id --exact --source winget --scope machine --silent --accept-package-agreements --accept-source-agreements --disable-interactivity 2>&1|Select-Object -Last 2}
    if(!(Test-Path $exe)){winget install --id $id --exact --source winget --silent --accept-package-agreements --accept-source-agreements --disable-interactivity 2>&1|Select-Object -Last 2
        $leaf=Split-Path -Leaf $exe;$exe=(Get-ChildItem $env:ProgramFiles,${env:ProgramFiles(x86)},"$env:LOCALAPPDATA" -Recurse -Filter $leaf -ErrorAction SilentlyContinue|Select-Object -First 1).FullName}
    if(!$exe){"NOT INSTALLED $key";continue}
    "$exe $((Get-Item $exe).VersionInfo.ProductVersion)"
    if($arg){$p=Start-Process $exe $arg -PassThru}else{$p=Start-Process $exe -PassThru}
    Start-Sleep 20
    $name=[IO.Path]::GetFileNameWithoutExtension($exe)
    # A browser opens its own pages only when they are typed.
    if($key -like '*set'){Add-Type -AssemblyName System.Windows.Forms;[Windows.Forms.SendKeys]::SendWait('{ESC}');Start-Sleep 1;[Windows.Forms.SendKeys]::SendWait('^l');Start-Sleep 1;[Windows.Forms.SendKeys]::SendWait("$($arg.Split(' ')[-1]){ENTER}");Start-Sleep 8}
    foreach($w in Windows-Of $name){"=== window $($w.Current.ClassName)";$script:left=$(if($key -like '*set'){1500}else{500});Tree $w 0 $(if($key -like '*set'){45}else{14})}
    if($key -like '*set'){Get-Process $name -ErrorAction SilentlyContinue|Stop-Process -Force;continue}
    $seen=@{}
    foreach($w in @(Windows-Of $name)){
        try{$menus=@($w.FindAll($S::Descendants,[Windows.Automation.PropertyCondition]::new($A::ControlTypeProperty,$T::MenuItem)))}catch{$menus=@()}
        foreach($m in $menus|Select-Object -First 30){
            $p2=$null;try{$n=$m.Current.Name;if($n -in 'System','' -or $seen[$n]){continue};$seen[$n]=1
                if(!$m.TryGetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$p2)){continue}
                "=== menu $n";$p2.Expand();Start-Sleep -Milliseconds 900;$script:left=150
                if(@($m.FindAll($S::Children,$any)).Count){Tree $m 0 4}else{foreach($x in Windows-Of $name){if($x.Current.ControlType -eq $T::Menu -or $x.Current.ClassName -match 'Popup|#32768'){Tree $x 0 4}};foreach($x in $w.FindAll($S::Children,[Windows.Automation.PropertyCondition]::new($A::ControlTypeProperty,$T::Menu))){Tree $x 0 4}}
                $p2.Collapse();Start-Sleep -Milliseconds 300
            }catch{"  $_"}
        }
        if($key -eq 'handbrake'){try{foreach($m in $w.FindAll($S::Descendants,[Windows.Automation.PropertyCondition]::new($A::ControlTypeProperty,$T::ComboBox))){$p2=$null;try{if($m.TryGetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$p2)){"=== list $($m.Current.Name) #$($m.Current.AutomationId)";$p2.Expand();Start-Sleep -Milliseconds 500;$script:left=40;Tree $m 0 2;$p2.Collapse()}}catch{"  $_"}}}catch{}}
        $tabs=@();try{$tabs=@($w.FindAll($S::Descendants,[Windows.Automation.PropertyCondition]::new($A::ControlTypeProperty,$T::TabItem)))}catch{}
        if($key -in 'handbrake','sharex','qbittorrent'){foreach($t2 in $tabs|Select-Object -First 12){$p2=$null;try{"=== tab $($t2.Current.Name)";if($t2.TryGetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern,[ref]$p2)){$p2.Select();Start-Sleep -Milliseconds 700;$script:left=120;Tree $w 0 14}}catch{"  $_"}}}
    }
    Get-Process $name -ErrorAction SilentlyContinue|Stop-Process -Force
}
'END look'
