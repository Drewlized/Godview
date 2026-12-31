# Reads the names of the buttons and menus in Windows' own small programs. Only for a disposable GitHub computer.
param([switch]$DisposableSession)
if(!$DisposableSession -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable GitHub computer'}
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Windows.Forms,System.Drawing
Add-Type 'using System;using System.Runtime.InteropServices;public static class W{[DllImport("user32.dll")]public static extern bool SetForegroundWindow(IntPtr h);[DllImport("user32.dll")]public static extern void keybd_event(byte k,byte s,uint f,UIntPtr e);}'
$A=[Windows.Automation.AutomationElement];$all=[Windows.Automation.Condition]::TrueCondition
function Tops{@($A::RootElement.FindAll('Children',$all))}
function Items($e){foreach($i in $e.FindAll('Descendants',$all)){try{$c=$i.Current;if($c.Name){[pscustomobject]@{T=$c.ControlType.ProgrammaticName.Substring(12);N=$c.Name;K=$c.AcceleratorKey;Off=$c.IsOffscreen;Id=$c.AutomationId;E=$i}}}catch{}}}
function Show($list){($list|ForEach-Object{"$($_.T) '$($_.N)'"+$(if($_.K){" <$($_.K)>"})+$(if($_.Id -and $_.Id.Length -lt 40){" #$($_.Id)"})+$(if($_.Off){' off'})}|Select-Object -Unique) -join ' | '}
$pic="$env:TEMP\made-up.png";$b=[Drawing.Bitmap]::new(400,300);$b.Save($pic);$b.Dispose()
'Windows '+(Get-CimInstance Win32_OperatingSystem).Caption+' '+[Environment]::OSVersion.Version
Get-AppxPackage|Where-Object Name -match 'Notepad|Paint|Calculator|Photos|ScreenSketch|Clock|Alarms|StickyNotes|Terminal|Todos|MediaPlayer|ZuneMusic'|ForEach-Object{"package $($_.Name) $($_.Version)"}
$apps='shell:AppsFolder\'
Add-AppxPackage -DisableDevelopmentMode -Register "$((Get-AppxPackage Microsoft.WindowsNotepad).InstallLocation)\AppxManifest.xml" -ErrorAction Continue
foreach($run in @(@('Notepad',($apps+'Microsoft.WindowsNotepad_8wekyb3d8bbwe!App'),''),@('Paint',($apps+'Microsoft.Paint_8wekyb3d8bbwe!App'),''),@('Photos',($apps+'Microsoft.Windows.Photos_8wekyb3d8bbwe!App'),''),@('Sticky Notes',($apps+'Microsoft.MicrosoftStickyNotes_8wekyb3d8bbwe!App'),''),@('Photo',"ms-photos:viewer?fileName=$pic",''))){
    "=== $($run[0])"
    try{
        $was=@(Tops|ForEach-Object{$_.Current.NativeWindowHandle})
        if($run[2]){Start-Process $run[1] $run[2]}else{Start-Process $run[1]}
        Start-Sleep 12
        $new=@(Tops|Where-Object{$_.Current.NativeWindowHandle -notin $was})
        foreach($w in $new){
            $p=(Get-Process -Id $w.Current.ProcessId).ProcessName
            "window '$($w.Current.Name)' $($w.Current.ClassName) of $p"
            $null=[W]::SetForegroundWindow([IntPtr]$w.Current.NativeWindowHandle);Start-Sleep -Milliseconds 500
            $list=@(Items $w);Show ($list|Select-Object -First 260)
            foreach($i in $list|Where-Object{$_.T -in 'MenuItem','Button','SplitButton','ComboBox' -and !$_.Off}|Select-Object -First 90){
                $x=$null;if(!$i.E.TryGetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$x)){continue}
                try{
                    if($x.Current.ExpandCollapseState -ne 'Collapsed'){continue}
                    $before=@(Items $w|ForEach-Object{"$($_.T)$($_.N)"});$x.Expand();Start-Sleep -Milliseconds 900
                    $now=@(Items $w)+@(Tops|Where-Object{$_.Current.NativeWindowHandle -notin $was -and $_.Current.NativeWindowHandle -ne $w.Current.NativeWindowHandle}|ForEach-Object{Items $_})
                    "  menu $($i.T) '$($i.N)': "+(Show ($now|Where-Object{"$($_.T)$($_.N)" -notin $before}))
                    [W]::keybd_event(27,0,0,[UIntPtr]::Zero);[W]::keybd_event(27,0,2,[UIntPtr]::Zero);Start-Sleep -Milliseconds 400
                }catch{"  menu '$($i.N)': $($_.Exception.Message)"}
            }
        }
        foreach($w in $new){$x=$null;if($w.TryGetCurrentPattern([Windows.Automation.WindowPattern]::Pattern,[ref]$x)){$x.Close()}}
        Start-Sleep 1
    }catch{"  $($_.Exception.Message)"}
}
