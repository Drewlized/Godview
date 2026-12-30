# Lists the signs that src/PrivateWindow.cs uses. Reads only: no clicks, keys or focus.
# Page titles are left out. The name of a browser profile can appear.
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$walker=[System.Windows.Automation.TreeWalker]::RawViewWalker
$window=$walker.GetFirstChild([System.Windows.Automation.AutomationElement]::RootElement)
while($window){
    try{
        $owner=(Get-Process -Id $window.Current.ProcessId -ErrorAction Stop).ProcessName
        if($owner -match '^(chrome|chromium|msedge|brave|firefox)$'){
            $found=@();$queue=New-Object System.Collections.Queue;$queue.Enqueue($window);$seen=0
            while($queue.Count -and $seen -lt 400){
                $child=$walker.GetFirstChild($queue.Dequeue())
                while($child -and $seen -lt 400){
                    $seen++
                    $kind=$child.Current.ClassName
                    if($kind -eq 'BrowserRootView' -or $kind -like '*AvatarToolbarButton'){
                        $name=$child.Current.Name
                        # Only the end after the last dash: the browser's name and what follows it.
                        $found+="$kind ends with '"+($name -split ' [-\u2013\u2014] ')[-1]+"'"
                    }
                    if($child.Current.ControlType -ne [System.Windows.Automation.ControlType]::Document){$queue.Enqueue($child)}
                    $child=$walker.GetNextSibling($child)
                }
            }
            $end=($window.Current.Name -split ' [-\u2013\u2014] ')[-1]
            "{0}: window name ends with '{1}'; {2}" -f $owner,$end,($(if($found){$found -join '; '}else{'no signs found'}))
        }
    }catch{"skipped one window: "+$_.Exception.GetType().Name}
    $window=$walker.GetNextSibling($window)
}
