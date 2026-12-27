# Dedicated shader-only project with URP 17.3, Windows DX11.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$ProjectPath,[Parameter(Mandatory=$true)][string]$EditorPath)
$ErrorActionPreference='Stop'
$project=(Resolve-Path -LiteralPath $ProjectPath).Path
if(!(Select-String -LiteralPath "$project\ProjectSettings\GraphicsSettings.asset" -Pattern 'm_InstancingStripping: 2$' -Quiet)){throw "Dedicated shader project requires KeepAll instancing"}
if(!(Test-Path "$project\ProjectSettings\ProjectVersion.txt") -or !(Test-Path "$project\Assets\Editor")){throw 'Need a prepared shader project'}
Copy-Item "$PSScriptRoot\Tools\FitCloth.cs" "$project\Assets\Editor"
Copy-Item "$PSScriptRoot\Src\Formation.shader" "$project\Assets"
$log="$project\build.log"
$opt="-batchmode -nographics -quit -projectPath ""$project"" -buildTarget Win64 -executeMethod FitCloth.Package -logFile ""$log"""
$proc=Start-Process -FilePath (Resolve-Path $EditorPath).Path -WindowStyle Hidden -ArgumentList $opt -WorkingDirectory $project -Wait -PassThru
if($proc.ExitCode -ne 0 -or !(Select-String -Path $log -Pattern '^OWL_FORMATION_READY' -Quiet)){throw "Check $log"}
Copy-Item "$project\Packed\owlformation.bundle" "$PSScriptRoot\Baked\owlformation.bundle"
(Get-FileHash "$PSScriptRoot\Baked\owlformation.bundle").Hash
