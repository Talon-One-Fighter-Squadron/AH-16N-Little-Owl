# Use a dedicated Blueprinter editor project that has the matching local
# game assemblies and references prepared through Blueprinter's setup tools.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$ProjectPath,
    [Parameter(Mandatory=$true)][string]$EditorPath
)
$ErrorActionPreference='Stop'
$project=(Resolve-Path -LiteralPath $ProjectPath).Path
$unity=(Resolve-Path -LiteralPath $EditorPath).Path
foreach($req in @("$project\ProjectSettings\ProjectVersion.txt","$project\Assets\Blueprinter\_donotship\MonoBehaviour\AttackHelo1_PLACEHOLDER.asset","$PSScriptRoot\Baked\Aircraft.bin","$PSScriptRoot\Baked\SeatRig.weights")){
    if(!(Test-Path -LiteralPath $req -PathType Leaf)){throw "Project prerequisite missing at $req"}
}
$dest=Join-Path $project 'Assets\Editor\LittleOwl'
$null=New-Item -Path $dest -ItemType Directory -Force
if(Test-Path -LiteralPath "$project\Assets\Editor\LBArt.cs"){throw 'Use a clean editor project with no duplicate LB scripts.'}
foreach($file in Get-ChildItem -LiteralPath "$PSScriptRoot\Src" -File -Filter 'LB*.cs'){
    if($file.Name -ne 'LBInspect.cs'){Copy-Item -LiteralPath $file.FullName -Destination $dest -Force}
}
Copy-Item -LiteralPath "$PSScriptRoot\Src\LittleOwl.Editor.asmdef" -Destination $dest -Force
$log=Join-Path $PSScriptRoot 'Blueprint.log'
$options="-batchmode -nographics -quit -projectPath ""$project"" -executeMethod LB.Build -lbRoot ""$PSScriptRoot"" -logFile ""$log"""
$process=Start-Process -FilePath $unity -WindowStyle Hidden -ArgumentList $options -WorkingDirectory $project -PassThru -Wait
if($process.ExitCode -ne 0 -or !(Select-String -Path $log -Pattern '^LB_PACKAGED' -Quiet)){throw "Build did not finish. Read $log"}
Get-FileHash -LiteralPath "$PSScriptRoot\Mods\AH-16N Little Owl_1.0.0.nobp" -Algorithm SHA256
