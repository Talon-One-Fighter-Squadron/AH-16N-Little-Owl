# Run on the editable project. Blender regenerates the scene and Unity inputs.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$BlenderPath,
    [switch]$Preview
)
$ErrorActionPreference='Stop'
$blender=(Resolve-Path -LiteralPath $BlenderPath).Path
foreach($folder in 'renders','Baked'){
    $null=New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot $folder)
}
$views=if($Preview){'full,port,look,door'}else{'none'}
& $blender --background --factory-startup --python-exit-code 1 --python "$PSScriptRoot\Model\build.py" -- --tag littleowl --views $views --size 1600 --samples 18 --slate --save --export --inspect
if($LASTEXITCODE){throw 'Blender did not complete.'}
# The supplied 4K maps give each side its own UV space.
& python "$PSScriptRoot\Paint\atlas.py"
if($LASTEXITCODE){throw 'Livery UV export failed. Check Python and NumPy.'}
& python "$PSScriptRoot\Paint\wrap.py"
if($LASTEXITCODE){throw 'Roof and fairing livery coverage export failed.'}
Get-Item -LiteralPath "$PSScriptRoot\LittleOwl.blend","$PSScriptRoot\Baked\Aircraft.bin" |Select-Object Name,Length
