# Read-only hardware/runtime inventory. This script does not install drivers,
# load models, compile networks, or submit inference requests.
$ErrorActionPreference = 'SilentlyContinue'
$computer = Get-CimInstance Win32_ComputerSystem
$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
$video = @(Get-CimInstance Win32_VideoController | ForEach-Object {
    [pscustomobject]@{ name=$_.Name; driverVersion=$_.DriverVersion; status=$_.Status }
})
$npuDrivers = @(Get-CimInstance Win32_PnPSignedDriver | Where-Object { $_.DeviceName -match 'Intel\(R\) AI Boost' } | ForEach-Object {
    [pscustomobject]@{ device=$_.DeviceName; driverVersion=$_.DriverVersion; driverDate=$_.DriverDate }
})
$counterSets = @(Get-Counter -ListSet '*' | Where-Object { $_.CounterSetName -match 'NPU|GPU' } | Select-Object -ExpandProperty CounterSetName -Unique)
$nvidia = $null
if (Get-Command nvidia-smi) {
    $nvidia = (& nvidia-smi --query-gpu=name,driver_version,memory.total,memory.used,utilization.gpu,temperature.gpu,power.draw --format=csv,noheader,nounits 2>$null | Out-String).Trim()
}

$openVino = [pscustomobject]@{ pythonInterpreterPresent=$false; pythonRuntimePresent=$false; deviceEnumeration=$null; error=$null }
$python = Get-Command python -ErrorAction SilentlyContinue
if ($python) {
    $version = & $python.Source --version 2>$null
    if ($LASTEXITCODE -eq 0) {
        $openVino.pythonInterpreterPresent = $true
        $probe = & $python.Source -c "import importlib.util; print('yes' if importlib.util.find_spec('openvino') else 'no')" 2>$null
        if ($LASTEXITCODE -eq 0 -and $probe -eq 'yes') {
            $openVino.pythonRuntimePresent = $true
            $enumerator = "import json; import openvino as ov; c=ov.Core(); print(json.dumps([{'device':d,'name':c.get_property(d,'FULL_DEVICE_NAME')} for d in c.available_devices]))"
            try {
                $devices = & $python.Source -c $enumerator 2>$null | Out-String
                if ($LASTEXITCODE -eq 0) { $openVino.deviceEnumeration = $devices.Trim() }
                else { $openVino.error = 'OpenVINO device enumeration failed; no inference was attempted.' }
            } catch { $openVino.error = 'OpenVINO import/device enumeration failed; no inference was attempted.' }
        }
    }
}

[pscustomobject]@{
    observedUtc = [DateTimeOffset]::UtcNow.ToString('O')
    cpuName = $cpu.Name
    logicalProcessors = $computer.NumberOfLogicalProcessors
    physicalMemoryBytes = [uint64]$computer.TotalPhysicalMemory
    videoControllers = $video
    intelNpuDriverRecords = $npuDrivers
    openVino = $openVino
    acceleratorCounterSets = $counterSets
    nvidiaSmiSystemSnapshot = $nvidia
    utilizationScope = 'NVIDIA values are system-wide; Windows counter-set names indicate availability only, not a per-request measurement.'
    inferenceStarted = $false
} | ConvertTo-Json -Depth 6
$global:LASTEXITCODE = 0
