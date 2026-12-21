# AH-16N Little Owl

A $15 million scout and transport helicopter for **Nuclear Option**. Fly with twin 7.62 mm rotary guns and four store stations, carry two supply pods, or deploy an eight-person squad by fast rope.

[**Download v1.0.1 for Windows**](https://github.com/Talon-One-Fighter-Squadron/AH-16N-Little-Owl/releases/download/v1.0.1/AH-16N-Little-Owl-v1.0.1.zip) · [Releases](https://github.com/Talon-One-Fighter-Squadron/AH-16N-Little-Owl/releases) · [Credits](CREDITS.md)

## Flight changes in v1.0.1

The Owl now responds more predictably when you bank and pull back with a squad aboard. The main rotor carries more inertia and small cyclic inputs are gentler. A hard pull still costs speed, and a steep turn can still cost altitude at full collective.

**Updating from v1.0.0?** Close Nuclear Option. Move the old `Little Owl` folder outside `BepInEx` before you extract the new ZIP. Keep only one version of the aircraft installed. Your other plugins and control settings can stay in place.

## Requirements

Built for **Nuclear Option 0.35** on Windows x64 in single-player. Install both prerequisites separately.

- [BepInEx 5.4.23.5](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5) — choose the Windows x64 ZIP.
- [Blueprinter 2.2.1](https://github.com/nikkorap/NOBlueprinter-Releases/releases/tag/2.2.1) — download `Blueprinter_2.2.1.dll`.

## Install

1. In Steam, right-click **Nuclear Option** and choose **Manage → Browse local files**. This opens the folder containing `NuclearOption.exe`.
2. For a first-time BepInEx setup, extract its ZIP there. Run the game once and close it.
3. Place `Blueprinter_2.2.1.dll` in `BepInEx\plugins`.
4. With the game closed, extract **AH-16N-Little-Owl-v1.0.1.zip** into the game folder and merge the `BepInEx` folders. On the Releases page, choose the named aircraft ZIP. GitHub’s *Source code* downloads are for developers.

Keep the two aircraft files together.

```text
NuclearOption.exe
BepInEx/
  plugins/
    Blueprinter_2.2.1.dll
    Little Owl/
      AH-16N Little Owl_1.0.1.nobp
      LittleOwl.dll
```

## First flight

In **Free Flight**, pick a helicopter pad, select **AH-16N Little Owl** and choose **Light assault**. Raise throttle to start the engine and power the displays. Wait for rotor speed to settle, then raise collective.

- **Helmet view** — press **K** or rebind *AH-16N Helmet View* under **Settings → Controls → Flight**.
- **Landing camera** — use the gear control to switch between **FLIGHT** and **LAND**. The skids are fixed.
- **Transport** — choose **Transport**, hover over clear ground, select the squad and press **Fire** when ready.

[Read the pilot notes](Guides/Pilot%20notes.txt) for cargo, targeting and rope limits. To update or uninstall, close the game and move the previous `Little Owl` folder out of `BepInEx\plugins`.

## Source and assets

[Build instructions](BUILD.md) cover the plugin, aircraft blueprint and editable Blender scene. The mod uses stock game assets from your installed copy of Nuclear Option. The repository contains the mod’s own geometry, artwork, code and build tools.
