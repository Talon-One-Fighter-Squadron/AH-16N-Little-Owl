# AH-16N Little Owl

![AH-16N Little Owl in flight](Guides/AH-16N-Little-Owl-Thumbnail.jpg)

A $15 million scout, transport and rescue helicopter for **Nuclear Option**. Choose 7.62 mm or GAU-19 rotary guns alongside four store stations, carry two supply pods, or deploy an eight-person squad on foot or by fast rope.

[Public releases](https://github.com/Talon-One-Fighter-Squadron/AH-16N-Little-Owl/releases) · [Credits](CREDITS.md)

[Download v1.0.8.53](https://github.com/Talon-One-Fighter-Squadron/AH-16N-Little-Owl/releases/download/v1.0.8.53/AH-16N-Little-Owl-v1.0.8.53.zip) · [Install](#install) · [Pilot notes](Guides/Pilot%20notes.txt)

**Standalone edition.** This release includes the helicopter and its eight-person squad. [Ground Zero](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases) already includes the helicopter. Install only one edition.

**Updating?** Close the game and move the old Little Owl folder outside BepInEx. Replace both files, including the blueprint with the 1.0.6 filename.

## New in v1.0.8.53

- **Squad fire control** — Anti-tank gunners favor separate targets. Once a friendly Owl gunner launches a missile, the others hold their follow-up shots on that target while the missile is in flight.
- **Aircraft and weapon audio** — Listen for the turbine starting and winding down, different rotor sounds inside and outside the cockpit, and distinct spin and firing sounds for the 7.62 mm guns and GAU-19s. The rescue winch and water spray have their own sounds.
- **Rendering** — A lighter airframe and rescue basket reduce geometry. Distant uniforms use simpler meshes. Stationary troops share some animation and rendering work, while each soldier keeps individual hit detection and pickup state.

## v1.0.8.42 · Low flight, guns and squad support

The Little Owl no longer plays the spoken **“Pull up”** callout. Watch the visual terrain warnings during low passes. Other alerts and aircraft keep their usual audio.

- **Handling** — In forward flight, a brief cyclic correction helps reduce the roll and pitch that follow a quick collective change. It fades as you move the stick or pedals and settles out when you hold collective steady.
- **Engine heat** — The right display shows **HEAT**, the turbine’s infrared output as a percentage. It builds under load and takes longer to fade. Flare effectiveness varies with heat and the angle of the incoming missile.
- **GAU-19** — Select the gun and a target, then bring the sight close to the lead cue. Brawler-style aim assist smooths small corrections. You can steer away at any time. Assistance fades inside 500 m and ends at 300 m. The Owl’s GAU-19 damage has also been rebalanced against vehicles and structures.
- **Squad** — Gunners can cover the rest of the team as soon as they reach their posts. They prioritize threats firing at the squad and check clearance around teammates. The Stingers now use **IRM-S2** on the benches and on foot. The anti-tank gunners have new launcher models and a two-stage launch. Their missiles climb before diving on the target.
- **Transport and rearming** — Exposed riders can take individual hits, and a crash can throw them from the benches. To rearm survivors, pick them up and park near a friendly munitions truck for about two seconds. The **SQUAD** message confirms how many rounds they received.
- **Rescue and visuals** — The stowed basket sways and twists in flight. On the water it bobs as a pilot climbs in. The update also improves infantry movement, rotor wash over grass and water, and livery coverage around the rotor cowling and tail boom.

## v1.0.8.25 · Armed transport, air defense and sea rescue

You can now fly with **eight troops and two GAU-19s**. Choose **Infantry Squad** under **Cabin**, then fit a GAU-19 on either or both inboard stations. Each carries 400 rounds. Switch to **FLIGHT** and use **Fire Guns**. Select **SQUAD** and press **Fire** to deploy the team.

- **Squad air defense** — Two rear gunners carry FIM-92 Stingers. In flight, each covers their own side out to 2 nautical miles and waits for a clear shot. Brief lock calls share a cooldown. The pair continues to cover the squad on the ground. Two other soldiers carry AT-145s for vehicles. Each launcher has two rounds.
- **Sea rescue** — Swimmers now follow the basket through small changes in your hover and can take hold as they reach the rim. Keep the basket afloat and the pilot inside the pickup circle. **Pilot secured** means the winch is lifting. Hold your hover until **Pilot rescued** confirms credit.
- **Basket movement** — The stowed basket swings gently as you bank and brake, then settles as you level out.
- **Armor** — Revised protection against small arms and fire from below. The Owl still takes less punishment than the Chicane in the firing tests.

## New in v1.0.8.15 · APKWS and squad recovery

The Little Owl can now carry **20 APKWS rockets** in two ten-tube pods. Equip **APKWS x10 (laser)** on the main pylons. You can keep the 7.62 mm or GAU-19 guns and fit twin IRM-S1, AGM-48 or Eyeball racks on the tips.

- **Guided fire** — Select targets, bring them inside the sight ring and hold **Fire**. The HUD counts up to two launch-ready targets with a clear line of sight. The guided minimum is **300 m**. Sweep across the group to pick up new targets. Heavy tanks can receive a second rocket.
- **Manual fire** — Clear your targets, release **Fire** and press it again when **MANUAL** appears. Losing a target while holding the trigger pauses fire.
- **Squad recovery** — After a ground deployment, stay parked near your squad while your side captures the base. Survivors return to the helicopter automatically.
- **Airframe and equipment** — Choose BDF Temperate, PALA Red Mesa or Graphite. The Owl now carries 60 flares. This update also revises the canopy and crew seating, improves skid contact on rooftops and uneven surfaces, and adds protection against small-arms fire.
- **Guns and rescue** — The GAU-19 gets an armor-piercing belt for light vehicles. Downed pilots use a smoother swim stroke and reach for the basket one hand at a time.

## New in v1.0.7.4 · Performance and rescue

- The cockpit reuses unchanged radar and targeting graphics while live contacts and camera feeds continue updating. Screen resolution, refresh intervals and flight settings are unchanged.
- Crash damage reuses geometry buffers and limits repeated collision checks to overlapping debris. The rescue cable, rotors and infantry also do less repeated work.
- The tail rotor mount, stabilizers, boom joint, rotor cowling and fast-rope supports have been refined.
- The rescue guide tracks sleeping survivors. With the cable down it also shows a bearing to the nearest eligible pilot between 40 and 500 m away. Empty recalls grant no credit. Rescued pilots clear from the scene after boarding.

### Rescue alignment guide

Select **HOIST** in the cockpit. The Ibis hook rings appear when a friendly downed pilot is within 40 m horizontally or the basket is out. No target lock is needed. The top of the guide points along the nose. Each diamond marks a friendly pilot and the larger diamond is the pickup candidate. Cargo and enemies stay off the guide.

Fly toward the diamond to bring it into the pickup circle. The centre follows the right-side hoist while stowed and the swinging basket after deployment. Hold steady and tap **Fire** when you see **FIRE TO LOWER**. The pilot needs a clear path within 13 m on land or 10 m in water. The guide clears as boarding starts.

The guide fits above the instrument panel as you zoom. The range stays at 40 m. **BOARDING** means the pilot is climbing in. **Pilot secured / Winching in** confirms they are in the basket. Hold the hover until **Pilot rescued** appears and the **SAVED** count increases.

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
4. With the game closed, extract **AH-16N-Little-Owl-v1.0.8.53.zip** into the game folder and merge the `BepInEx` folders.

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
