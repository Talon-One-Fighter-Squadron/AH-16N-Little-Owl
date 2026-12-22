# AH-16N Little Owl

A $15 million scout, transport and rescue helicopter for **Nuclear Option**. Choose 7.62 mm or GAU-19 rotary guns alongside four store stations, carry two supply pods, or deploy an eight-person squad on foot or by fast rope.

[Public releases](https://github.com/Talon-One-Fighter-Squadron/AH-16N-Little-Owl/releases) · [Credits](CREDITS.md)

## New in v1.0.6 · Rescue and squad extraction

The Little Owl can now bring pilots and surviving squad members home.

- **Rescue hoist** — Choose **Rescue** or **Cabin → Rescue basket**. Select **HOIST** and tap **Fire** to lower the basket. Hold a steady hover within the 24 m cable limit. A nearby friendly pilot walks or swims over and climbs in. The winch lifts automatically. Tap **Fire** again before boarding to recall an empty basket.
- **Landed rescue** — Set down within 15 m on dry ground with a clear cabin. A pilot boards from the nearest accessible side. With the basket stowed on the right, leave the nose and left door clear.
- **Squad extraction** — Return in the same Transport helicopter and land within 24 m of the survivors. Hold still until **ABOARD** appears. Wounds and remaining missiles carry over to the next deployment.

### Flight and animation changes

- Revised ground effect and low-speed lift through the transition to forward flight.
- Smoother small stick and pedal inputs, less yaw when changing collective, and less drift as the skids lift.
- Main and tail rotor visuals follow RPM. Troops step over the bench during boarding and dismounts.
- Fixed the metallic skid scrape continuing after takeoff.

## What's new in v1.0.5

Under **Left inboard** or **Right inboard**, choose **GAU-19 12.7 mm (400 rounds)**. Fit one or both. The 7.62 mm guns remain the default with 800 rounds each. A loaded GAU-19 adds about 55 kg per side, so check takeoff weight with a full missile load.

After liftoff, switch to **FLIGHT** with the gear control. **Fire Guns** fires both inboard guns even with rockets or missiles selected. The new three-barrel guns have their own side-view icon, red tracers, muzzle flash and a visible spin-down.

## Cockpit and transport fixes in v1.0.4

- The pilot's view is 21 cm higher, level with the helmet. Both main displays sit in one instrument panel, in view at the standard 16:9 zoom. See the [pilot notes](Guides/Pilot%20notes.txt) to adjust the viewpoint.
- Land and wait for **ON FOOT**, then press **Fire** with the squad selected. The troops step off the benches and move into position. In a steady hover, **READY** still means a fast-rope insertion.

## Earlier fixes in v1.0.3

- The tail boom stays aligned with the fuselage in hard turns. The joint can still fail under damage or overload.
- The radar cap above the main rotor sits on a fixed spindle that stays visible at a distance. The rotor turns around the spindle, and the radar can take damage independently.
- The skids sit more evenly on the ground and make a metallic sound on touchdown and during a slide.
- The squad can engage OTB-31 hovercraft as well as ground vehicles. Riders' collars reflect less light.

## Flight changes in v1.0.1

The Owl now responds more predictably when you bank and pull back with a squad aboard. The main rotor carries more inertia and small cyclic inputs are gentler. A hard pull still costs speed, and a steep turn can still cost altitude at full collective.

**Updating from an earlier release?** Close Nuclear Option. Move the old `Little Owl` folder outside `BepInEx` before you extract the new ZIP. Keep only one version of the aircraft installed. Your other plugins and control settings can stay in place.

## Requirements

Built for **Nuclear Option 0.35** on Windows x64 in single-player. Install both prerequisites separately.

- [BepInEx 5.4.23.5](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5) — choose the Windows x64 ZIP.
- [Blueprinter 2.2.1](https://github.com/nikkorap/NOBlueprinter-Releases/releases/tag/2.2.1) — download `Blueprinter_2.2.1.dll`.

## Install

1. In Steam, right-click **Nuclear Option** and choose **Manage → Browse local files**. This opens the folder containing `NuclearOption.exe`.
2. For a first-time BepInEx setup, extract its ZIP there. Run the game once and close it.
3. Place `Blueprinter_2.2.1.dll` in `BepInEx\plugins`.
4. With the game closed, extract [**AH-16N-Little-Owl-v1.0.6.zip**](https://github.com/Talon-One-Fighter-Squadron/AH-16N-Little-Owl/releases/download/v1.0.6/AH-16N-Little-Owl-v1.0.6.zip) into the game folder and merge the `BepInEx` folders.

Keep the two aircraft files together.

```text
NuclearOption.exe
BepInEx/
  plugins/
    Blueprinter_2.2.1.dll
    Little Owl/
      AH-16N Little Owl_1.0.6.nobp
      LittleOwl.dll
```

## First flight

In **Free Flight**, pick a helicopter pad, select **AH-16N Little Owl** and choose **Light assault**. Raise throttle to start the engine and power the displays. Wait for rotor speed to settle, then raise collective.

- **Nightglass helmet view** — press **K** for a translucent view through the airframe with blue skid guides. Rebind *AH-16N Helmet View* under **Settings → Controls → Flight**.
- **Landing camera** — use the gear control to switch between **FLIGHT** and **LAND**. The skids are fixed.
- **Transport** — select **Infantry Squad** and press **Fire** when the display reads **ON FOOT** on the ground or **READY** in a hover. Keep steady until the team is clear.

[Read the pilot notes](Guides/Pilot%20notes.txt) for rescue, transport, handling settings and rope limits. To update or uninstall, close the game and move the previous `Little Owl` folder out of `BepInEx\plugins`.

## Source and assets

[Build instructions](BUILD.md) cover the plugin, aircraft blueprint and editable Blender scene. The mod uses stock game assets from your installed copy of Nuclear Option. The repository contains the mod’s own geometry, artwork, code and build tools.

**AI disclosure** — AI wrote the custom code and created the original models and textures. The creator directed the design, flew test builds and guided the revisions.
