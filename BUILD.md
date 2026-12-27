# Building AH-16N Little Owl

For normal play, [install the release ZIP](README.md#install). The steps below are for editing and rebuilding the mod.

## What is included

| Folder | Contents |
| --- | --- |
| `Src` | Flight-deck plugin, shaders and Blueprinter editor scripts |
| `Model` | Blender model and animation scripts, textures, cockpit lettering and instrument artwork |
| `Baked` | Original aircraft geometry, pivot and sensor data, dispenser positions and custom rig weights |
| `Guides` | The text files shipped with the aircraft |

The plugin embeds the two crew lock calls from `Baked/OwlLockPort.pcm` and `Baked/OwlLockStarboard.pcm`. Both are 24 kHz mono, signed 16-bit little-endian PCM without a header. The aircraft, gun and rescue clips in `Baked/Audio` use 32 kHz with the same sample format.

Stock stores, sounds and infantry appearances resolve against the installed game. `SeatRig.weights` holds animation weights for the installed infantry mesh. The alternate rig in `Model/trooper.py` is part of the mod. No game installation files, third-party mods, or reference models are included.

## Windows build

Use a short checkout path and open PowerShell there. Substitute your local paths in the examples. Build tools are separate downloads.

### 1. Companion plugin

Use a .NET SDK and a local Nuclear Option 0.35 installation with BepInEx 5.4.23.5 for Windows x64. Close the game.

```powershell
.\Build-FlightDeck.ps1 -GamePath 'D:\SteamLibrary\steamapps\common\Nuclear Option'
```

This produces `Mods\LittleOwl.dll`. It references the local managed assemblies without copying them.

### Optional formation shader rebuild

The checked-in `Baked/owlformation.bundle` is ready for the plugin build. After editing `Src/Formation.shader`, prepare a separate Unity 6000.3.28f1 project with URP 17.3 for Windows DX11. Create the `Assets/Editor` folder, set **Instancing Variants** to **Keep All** in Graphics settings, save and close Unity.

```powershell
.\Build-Formation.ps1 -ProjectPath 'D:\Owl\Formation' -EditorPath 'D:\Unity\6000.3.28f1\Editor\Unity.exe'
```

The script copies `Tools/FitCloth.cs` and the shader into that project and replaces the bundle in this checkout. Run the plugin build again to embed the new bundle.

### 2. Aircraft art

Skip this step to use the supplied geometry. To regenerate the editable scene, use Blender 5.3.1 and Python 3 with NumPy and SciPy on PATH. The final geometry pass uses the meshoptimizer library supplied with Blender. The script exports lighter hardware first, then builds the full editable scene. The script runs `Paint/atlas.py` followed by `Paint/wrap.py` on the fresh export. The second pass maps the roof and the base of the boom on both detail levels. This rewrites the model export, so keep hand edits to generated files separately.

```powershell
.\Build-Airframe.ps1 -BlenderPath 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' -Preview
```

Open `LittleOwl.blend` and play frames 1 through 961 at 60 fps. The scene previews startup, rotors and controls. Optional stores are in the Outliner. The plugin drives the in-game displays and squad animations. The included maps work as supplied. Some optional artwork generators use Pillow, NumPy and Windows fonts.

To preview the heavy guns, pass `--gau19` after Blender's `--` separator when running `Model/build.py`. The views `gau19`, `gau19side`, `gau19fit` and `gau19nose` show the installation. Both gun sets are included in the normal export. Run `python Model/rotary_icon.py` with Pillow to regenerate the two transparent side profiles.

### 3. Aircraft blueprint

Use a dedicated [Blueprinter Editor](https://github.com/nikkorap/NOBlueprinter-Editor) project for Nuclear Option 0.35. Complete the [editor setup](https://github.com/nikkorap/NOBlueprinter-Editor/blob/main/GUIDE.md) using your own game installation. The editor project must have its game assemblies and reference placeholders prepared. Close Unity before running the batch build.

```powershell
.\Build-Blueprint.ps1 -ProjectPath 'D:\Owl\Editor' -EditorPath 'D:\Unity\6000.3.28f1\Editor\Unity.exe'
```

The builder installs its editor scripts under `Assets\Editor\LittleOwl`, writes the mod under `Assets\Blueprinter\Mods\KestrelLittleOwl` and produces `Mods\AH-16N Little Owl_1.0.6.nobp`. Use a separate project for each mod and version. For diagnostics see `Blueprint.log`.

### 4. Local install

Place the two output files side by side in `BepInEx\plugins\Little Owl` as described in the [installation guide](README.md#install). Leave Unity project files, local game data, the editor cache and all dependency bundles out of any player package.

### Rescue model

The flight-deck plugin embeds the checked-in basket model from
Baked/Rescue/OwlRescue.bytes. To regenerate it after editing the
hoist, run this from the checkout before building the plugin.

    blender --background --factory-startup --python Model/rescue_art.py

Keep the new Cabin definitions and the matching plugin together.
The installed game provides downed pilots and infantry at runtime.

### APKWS and liveries

The plugin embeds the ten-tube pod and rocket artwork from `Baked/OwlHydra.bytes`. To edit it, run the following from the checkout. The first command regenerates the paint maps with NumPy and Pillow and can be skipped to keep the supplied maps.

```powershell
python Model/APKWS/hydra_paint.py
blender --background --factory-startup --python-exit-code 1 --python Model/APKWS/hydra_art.py -- --draft
Copy-Item -LiteralPath Model/APKWS/OwlHydra.bytes -Destination Baked/OwlHydra.bytes
```

Rebuild the companion plugin to pick up the new resource. The Blender scene stays in `Model/APKWS`.

The airframe uses 4096 x 4096 maps with separate halves for each side. Use the supplied maps, or run `python Paint/patterns.py` with Pillow, NumPy, OpenCV and the Windows Bahnschrift font to regenerate the two faction finishes. Rebuild the blueprint after changing the aircraft maps. The supplied Aircraft.bin already has the livery UVs. Run the UV step only on fresh Blender exports.
