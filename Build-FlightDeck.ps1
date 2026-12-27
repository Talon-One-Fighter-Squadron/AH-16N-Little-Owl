# Run this from a source checkout, with the game closed.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$GamePath,
    [string]$Destination = (Join-Path $PSScriptRoot 'Mods')
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $GamePath).Path
$managed=Join-Path $root 'NuclearOption_Data\Managed'
$core=Join-Path $root 'BepInEx\core'
foreach($path in @("$managed\Assembly-CSharp.dll","$core\BepInEx.dll","$core\0Harmony.dll","$core\MonoMod.Utils.dll")){
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "Missing local dependency $path"}
}
$dotnet=(Get-Command 'dotnet' -CommandType Application|Select-Object -First 1).Source
$sdk=Join-Path (Split-Path -Parent $dotnet) 'sdk'
$compiler=Get-ChildItem -Path "$sdk\*\Roslyn\bincore\csc.dll" -File | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
if(!$compiler){throw 'Install the .NET SDK to compile LittleOwl.dll.'}
$null=New-Item -Path $Destination -ItemType Directory -Force
$refs=Get-ChildItem $managed -File -Filter '*.dll'|Where-Object {$_.BaseName -match '^(mscorlib|netstandard|System(\..*)?|UnityEngine(\..*)?|Unity.TextMeshPro|Assembly-CSharp|Mirage|Mirage\.Components|Unity.Mathematics|Unity.Collections|UniTask|Newtonsoft.Json|JamesFrowen.ScriptableVariables|Unity.InputSystem|Rewired_Core)$'}
$dll=Join-Path $Destination 'LittleOwl.dll'
# Unity render passes capture the caller's source file, even in release builds.
# Give every checkout the same virtual path and keep local usernames private.
$options=@('-nologo','-nostdlib+','-optimize+','-target:library','-langversion:latest','-deterministic+',"-pathmap:$PSScriptRoot=/_/LittleOwl","-out:$dll")
foreach($file in $refs){$options+="-r:$($file.FullName)"}
foreach($file in 'BepInEx','0Harmony','MonoMod.Utils'){$options+="-r:$core\$file.dll"}
foreach($file in 'Core.Runtime','Universal.Runtime','Core.Runtime.Shared'){$options+="-r:$managed\Unity.RenderPipelines.$file.dll"}
foreach($file in (Get-ChildItem -LiteralPath "$PSScriptRoot\Src" -Filter '*.cs' -File|Where-Object { !$_.Name.StartsWith('LB') }|Sort-Object Name)){
    $options+=$file.FullName
}
$basket=Join-Path $PSScriptRoot 'Baked\Rescue\OwlRescue.bytes'
$cloth=Join-Path $PSScriptRoot 'Baked\owlformation.bundle'
$options+="-resource:$cloth,OwlFormation.bundle"
if(Test-Path -LiteralPath $basket -PathType Leaf){$options+="-resource:$basket,OwlRescue.bytes"}
$hydra=Join-Path $PSScriptRoot 'Baked\OwlHydra.bytes'
if(!(Test-Path -LiteralPath $hydra -PathType Leaf)){throw "Missing M261 art resource."}
$options+="-resource:$hydra,OwlHydra.bytes"
foreach($take in (Get-ChildItem -LiteralPath "$PSScriptRoot\Baked\Audio" -File -Filter '*.pcm' | Sort-Object Name)){
    $options+="-resource:$($take.FullName),OwlAudio.$($take.Name)"
}
foreach($side in 'Port','Starboard'){
    $name="OwlLock$side.pcm"
    $voice=Join-Path $PSScriptRoot "Baked\$name"
    if(!(Test-Path -LiteralPath $voice -PathType Leaf)){throw "Missing crew audio $name"}
    $options+="-resource:$voice,$name"
}
# The full reference and source paths can exceed the Windows command line limit.
# Keep -noconfig on the command line because Roslyn ignores it inside a response file.
$response=[System.IO.Path]::GetTempFileName()
try {
    $lines=[string[]]($options | ForEach-Object { '"' + $_ + '"' })
    [System.IO.File]::WriteAllLines($response,$lines,[System.Text.UTF8Encoding]::new($false))
    & $dotnet $compiler.FullName -noconfig "@$response"
    if($LASTEXITCODE){throw 'The flight-deck build failed.'}
} finally {
    Remove-Item -LiteralPath $response -ErrorAction SilentlyContinue
}
Get-FileHash -LiteralPath $dll -Algorithm SHA256
