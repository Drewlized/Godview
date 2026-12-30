#Requires -Version 7
# Switches tabs in imitation browser windows on a private desktop. No real browser is opened.
param([string]$Source)   # another revision's src folder, to compare
$ErrorActionPreference='Stop'
$project=(Resolve-Path "$PSScriptRoot/../..").Path
if(!$Source){$Source=Join-Path $project 'src'}
$work=New-Item -ItemType Directory -Path (Join-Path $project ('artifacts/vertical-'+[guid]::NewGuid().ToString('N').Substring(0,10)))
try{
    Get-ChildItem -LiteralPath $Source -File | Copy-Item -Destination $work
    Copy-Item "$PSScriptRoot/../PrivateDesktop.ps1","$PSScriptRoot/VerticalTabsFixture.cs" $work
    # The private desktop has no foreground window and no pointer. Everything else is the shipped code.
    foreach($x in @(
        @('BrowserOps.cs','internal static bool Browser(IntPtr h){','return h!=0;'),
        @('Navigation.cs','internal static void BrowserFocus(IntPtr h,CancellationToken ct,Action<string>? log=null){','return;'),
        @('Desktop.cs','static void RequireFocus(IntPtr hwnd)','return;'),
        @('Presence.cs','internal static Activity Measure()','return default;'))){
        $path=Join-Path $work $x[0];$s=[IO.File]::ReadAllText($path);$at=$s.IndexOf($x[1])
        if($at -lt 0 -or $s.IndexOf($x[1],$at+1) -ge 0){throw "Update the test: $($x[1])"}
        $open=$s.IndexOf('{',$at)
        [IO.File]::WriteAllText($path,$s.Substring(0,$open+1)+'if(VerticalTabsFixture.On){'+$x[2]+'}'+$s.Substring($open+1))
    }
    if(!(Select-String -Path "$work/OrdinalTabs.cs" -SimpleMatch 'SwitchTab(' -Quiet)){
        # Revisions from before vertical tabs have no direction argument.
        (Get-Content "$work/VerticalTabsFixture.cs" -Raw).Replace('#define VERTICAL','') | Set-Content "$work/VerticalTabsFixture.cs"
    }
    Push-Location $work
    $build=dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.VerticalTabsFixture -o app
    if($LASTEXITCODE){$build | Select-String error | Select-Object -First 10 | Out-Host;throw 'Fixture build failed'}
    powershell.exe -NoProfile -File ./PrivateDesktop.ps1 | Out-Null
    $log=Get-Content ./run-*/verification.txt
    $log | Write-Output
    if($log[-1] -ne 'PASS vertical tabs'){throw 'Vertical tabs test failed'}
}finally{
    while((Get-Location).Path -like "$work*"){Pop-Location}
    if("$work" -like "$project*artifacts*vertical-*"){Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue}
}
