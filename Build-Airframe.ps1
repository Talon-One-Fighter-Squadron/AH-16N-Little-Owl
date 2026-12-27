# Run on the editable project. Blender regenerates the scene and Unity inputs.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$BlenderPath,
    [string]$PythonPath='python',
    [switch]$Preview
)
$ErrorActionPreference='Stop'
$blender=(Resolve-Path -LiteralPath $BlenderPath).Path
foreach($folder in 'renders','Baked'){
    $null=New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot $folder)
}
$views=if($Preview){'full,port,look,door'}else{'none'}
# Bake the lighter fittings separately. Build the high-detail source last so
# the editable .blend, collision and rig files stay at their original detail.
& $PythonPath -c "import scipy.sparse, numpy"
if($LASTEXITCODE){throw 'Select a Python environment with NumPy and SciPy.'}
$hardware=Join-Path $PSScriptRoot 'Baked\Aircraft.trim.bin'
& $blender --background --factory-startup --python-exit-code 1 --python "$PSScriptRoot\Model\build.py" -- --tag littleowl --views none --size 1600 --samples 18 --slate --light-hardware --export
if($LASTEXITCODE){throw 'Hardware export failed.'}
& $PythonPath "$PSScriptRoot\Paint\atlas.py"
if($LASTEXITCODE){throw 'Hardware UV export failed.'}
& $PythonPath "$PSScriptRoot\Paint\wrap.py"
if($LASTEXITCODE){throw 'Hardware UV wrap failed.'}
Copy-Item -LiteralPath "$PSScriptRoot\Baked\Aircraft.bin" -Destination $hardware -Force
& $blender --background --factory-startup --python-exit-code 1 --python "$PSScriptRoot\Model\build.py" -- --tag littleowl --views $views --size 1600 --samples 18 --slate --save --export --inspect
if($LASTEXITCODE){throw 'Blender did not complete.'}
# The supplied 4K maps give each side its own UV space.
& $PythonPath "$PSScriptRoot\Paint\atlas.py"
if($LASTEXITCODE){throw 'Livery UV export failed. Check Python and NumPy.'}
& $PythonPath "$PSScriptRoot\Paint\wrap.py"
if($LASTEXITCODE){throw 'Roof and fairing livery coverage export failed.'}
# Work on the fresh export after the UV pass. Only replace it after a successful
# round trip, using Blender's own meshoptimizer library at build time.
$optimizer=Join-Path (Split-Path -Parent $blender) 'blender.shared\meshoptimizer.dll'
$raw=Join-Path $PSScriptRoot 'Baked\Aircraft.bin'
$temp=Join-Path $PSScriptRoot ('Baked\Aircraft.'+[guid]::NewGuid().ToString('N')+'.tmp')
& $PythonPath "$PSScriptRoot\Model\detailpass.py" $raw $hardware $temp --dll $optimizer
if($LASTEXITCODE){throw 'Airframe mesh optimization failed. The fresh unoptimized export is intact.'}
[System.IO.File]::Replace($temp,$raw,($raw+'.unoptimized'))
Get-Item -LiteralPath "$PSScriptRoot\LittleOwl.blend","$PSScriptRoot\Baked\Aircraft.bin" |Select-Object Name,Length
