#Requires -Version 7
# Builds a temporary copy of the production setup and engine sources whose pinned
# sizes and digests describe small synthetic files. Every check in those sources
# stays in force. Transfers go to a loopback server. No model is downloaded.
param([string]$Source=(Join-Path $PSScriptRoot '..\..\src'))
$ErrorActionPreference='Stop'
$root=Join-Path $env:TEMP ('godview-setup-build-'+[guid]::NewGuid().ToString('N'))
$payload=Join-Path $root 'payload'
New-Item -ItemType Directory -Path "$root/app","$root/server",$payload | Out-Null
function Swap([string]$Text,[string]$Old,[string]$New){
    if(!$Text.Contains($Old)){throw "Production source no longer contains: $Old"}
    $Text.Replace($Old,$New)
}
try{
    @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><AssemblyName>llama-server</AssemblyName><TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings><DebugType>none</DebugType></PropertyGroup>
</Project>
'@ | Set-Content -LiteralPath "$root/server/llama-server.csproj"
    Copy-Item "$PSScriptRoot/FakeLlamaServer.cs" "$root/server/Program.cs"
    dotnet build "$root/server/llama-server.csproj" -c Release -o "$root/runtime" --nologo -v q
    if($LASTEXITCODE){throw 'Could not build the stand-in server.'}
    Compress-Archive -Path "$root/runtime/*" -DestinationPath "$payload/runtime.zip"
    $records=[string[]]@(Get-ChildItem -LiteralPath "$root/runtime" -File | ForEach-Object{(Get-FileHash -LiteralPath $_).Hash+' '+$_.Name})
    [Array]::Sort($records,[StringComparer]::Ordinal)
    $digest=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($records -join "`n")))

    foreach($file in 'AppPaths.cs','OldName.cs','ModelStore.cs','ModelInstaller.cs','HushModel.cs','ModelSafety.cs','LocalModelSetup.cs','Brain.cs','AdapterBudget.cs'){
        Copy-Item (Join-Path $Source $file) "$root/app/"
    }
    foreach($file in 'PortOwner.cs','EngineJob.cs','CheckedModels.cs','LateRequest.cs','GraphicsGuard.cs','GraphicsPause.cs','EngineRest.cs','SortingLesson.cs','GraphicsTurn.cs','CardRoom.cs','PartHealth.cs','WhySlow.cs','OrbRest.cs','OldName.cs','CardWatch.cs'){if(Test-Path (Join-Path $Source $file)){Copy-Item (Join-Path $Source $file) "$root/app/"}}
    $installer=Get-Content -Raw "$root/app/ModelInstaller.cs"
    $installer=Swap $installer '6C7B5B12A95352B7F1B58A3BC073A11B221CB269228636E250296BF2D9E00E54' $digest
    Set-Content -NoNewline -LiteralPath "$root/app/ModelInstaller.cs" $installer
    $zip=Get-Item "$payload/runtime.zip"
    $speech=Get-Content (Join-Path $Source 'speech-models.txt') | ForEach-Object{
        if($_ -match ' llama-runtime-vulkan (\S+) '){(Get-FileHash $zip).Hash.ToLower()+" $($zip.Length) llama-runtime-vulkan $($Matches[1]) https://fixture.invalid/runtime.zip"}else{$_}
    }
    $speech | Set-Content "$root/app/speech-models.txt"

    # Both shards share one size, so only their content can tell them apart.
    $safety=Get-Content -Raw "$root/app/ModelSafety.cs"
    $sizes=@{}
    foreach($match in [regex]::Matches($safety,'(?:"((?:model|vision)[^"]*\.gguf)"|(Q4First|Q4Second|Q4Vision))=>(\d+)L')){
        $key=$match.Groups[1].Value+$match.Groups[2].Value
        $sizes[$key]=$match.Groups[3].Value
    }
    if($sizes.Count -ne 11){throw 'Update the synthetic catalog for the pinned model list.'}
    $small=2621452
    foreach($key in $sizes.Keys){
        $length=if($key -like '*Vision' -or $key -like 'vision*'){1048600}else{$small}
        $safety=$safety.Replace($sizes[$key]+'L',"${length}L")
    }
    Set-Content -NoNewline -LiteralPath "$root/app/ModelSafety.cs" $safety
    Copy-Item (Join-Path $Source 'PackedBlocks.cs') "$root/app/" # The installer unpacks with it.
    $seed=0
    $models=Get-Content (Join-Path $Source 'strong-models.txt') | Where-Object{$_.Trim()} | ForEach-Object{
        $name=($_ -split '\s+')[1]
        $bytes=[byte[]]::new($(if($name -match 'vision|mmproj'){1048600}else{$small}))
        [Random]::new(++$seed).NextBytes($bytes)
        [Text.Encoding]::ASCII.GetBytes('GGUF').CopyTo($bytes,0)
        $path=Join-Path $payload $name
        New-Item -ItemType Directory -Force -Path (Split-Path $path) | Out-Null
        [IO.File]::WriteAllBytes($path,$bytes)
        (Get-FileHash $path).Hash.ToLower()+"  $name https://fixture.invalid/$name"
    }
    $models | Set-Content "$root/app/strong-models.txt"

    # Brain needs only the shape of the cloud provider and saved preferences.
    Copy-Item "$PSScriptRoot/Program.cs","$PSScriptRoot/Loopback.cs","$PSScriptRoot/Stubs.cs" "$root/app/"
    @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><AssemblyName>SetupReliability</AssemblyName><TargetFramework>net10.0-windows10.0.19041.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup>
  <ItemGroup>
    <EmbeddedResource Include="strong-models.txt" LogicalName="models.sha256" />
    <EmbeddedResource Include="speech-models.txt" LogicalName="speech-models.txt" />
    <PackageReference Include="SharpCompress" Version="0.50.12" />
    <PackageReference Include="Vortice.Direct3D11" Version="3.8.3" />
    <PackageReference Include="System.Diagnostics.EventLog" Version="10.0.0" />
  </ItemGroup>
</Project>
'@ | Set-Content "$root/app/SetupReliability.csproj"
    dotnet build "$root/app/SetupReliability.csproj" -c Release -o "$root/out" --nologo -v q
    if($LASTEXITCODE){throw 'Could not build the setup checks.'}
    & "$root/out/SetupReliability.exe" $payload
    if($LASTEXITCODE){throw 'Model setup reliability checks failed.'}
}finally{
    $base=[IO.Path]::GetFullPath($env:TEMP).TrimEnd('\')+'\'
    $target=[IO.Path]::GetFullPath($root)
    if($target.StartsWith($base,[StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $target)){
        Remove-Item -LiteralPath $target -Recurse -Force
    }
}
