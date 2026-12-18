# Paths, highwalks, loudspeakers and transport

These additions use the current construction toolbar and research screen. No scene changes are required.

## Playing and testing

1. Research Ornamental paving, Staff-only path, Scenic path and Highwalk in their respective categories. Open **Paths** to select them. Ground paths use the existing start/end placement and can repave existing ground paths. Right-click finishes construction.
2. Ornamental paving is decorative. Staff-only paths accept employees, but visitors cannot enter them. Employee workplaces can open through a staff-only connection to the park entrance; visitor amenities require a public connection. Conversion to a staff-only path waits until visitors have left the affected tiles and routes.
3. Scenic paths give a small satisfaction reward to visitors using them. Panicked and departing visitors do not receive this reward. They otherwise behave like ordinary public paths.
4. For a highwalk, put a public path beside each of two enclosure fence edges. Select Highwalk, click the first fence, then the second. The preview finds a clear route between them. The finished span has stairs, railings and stilts; the fences remain intact underneath. Gates, windows and other attachments cannot occupy the same entrances. Visitors and staff use the deck; creatures continue navigating the ground below. The raised deck is safe from all creatures, including climbers and flying predators. A connected highwalk above an enclosure does not count as exposed ground paths. Public ground paths outside the stairs still require normal containment. An occupied highwalk cannot be demolished.
5. Research Acoustic deterrent under Containment, then place it from **Enclosures**. Its inspection panel switches it between active and muted. It needs no path. Nearby autonomous creatures gain fear and use their normal retreat behaviour. Fear affects welfare, so leaving it active beside a habitat has a cost. The speaker currently drives behaviour; an audio recording can be added during the sound pass.
6. Research Field transport, then Heavy transport under Expeditions. They add one and two specimens respectively to successful future missions. Already dispatched missions keep their original cargo allowance. Capture region provenance and the existing delivery workflow are preserved.
7. Save and reload a park containing the new paths, a highwalk, guests on the deck and a muted speaker. The geometry, path access, speaker state and research effects should be retained.

## Designer settings

All paths below are relative to `Assets/Mythologicum/`.

| Asset | Editable values |
| --- | --- |
| `Resources/Buildings/PathTypes.asset` | Path names, required technology, cost per tile, material override, paving/joint colours, scenic reward per second |
| `Resources/Buildings/Highwalk.asset` | Height clearance, tile cost, maximum length, deck/railing/stilt dimensions and colours (the legacy creature climbing duration is unused) |
| `Resources/Buildings/DefaultBuildings.asset` → Acoustic deterrent | Footprint, price, upkeep, speaker range and fear per second |
| Creature species assets | Noise sensitivity; zero makes a species immune. Highwalk decks protect visitors regardless of creature climbing or flight capabilities. |
| `Resources/Progression/DefaultProgression.asset` | Project prices, research effort, prerequisites, transport capacity bonuses |
| `UI/Resources/ResearchPresentation.asset` | Research category, sorting and icon for every added project |
| `Resources/Localization/localization.csv` | English source text under `paths.*`, `expedition.transport.*` and `expedition.heavy_transport.*` |

The generated paving is a placeholder for later art. Assigning a material to a path profile replaces it without changing access rules. Existing designer materials are not modified.

## Implementation and limits

- The authored highwalk footprint belongs to the construction grid, like the underwater tunnel. Animals use ordinary world-space navigation below the deck. Creatures never climb the supports to hunt; elevated visitors are excluded from predation and fear checks. Alert and security reachability exclude raised deck tiles but retain public ground paths.
- Visitor and employee travel retain their existing lightweight grid navigation, with explicit height transitions at the stairs. Ground paths and highwalks cannot share the same construction tile. Trees may stand beneath a highwalk; other occupied construction tiles are excluded.
- The span height is fixed when built. Sculpting under its supports and stairs is blocked until it is removed, keeping the structure and saves valid. Biome painting remains available. The generated stairs and stilts are functional prototype geometry for the future art pass.
- Saves preserve the highwalk and guests/employees on it. The former highwalk climbing activity enum values remain for save compatibility; creatures restored from that legacy activity use the existing safe-position restoration behaviour.
- Native checks live in `Tests/Staff/Unity/ParkInfrastructureNativeChecks.cs`. Run only in the disposable validation copy. They exercise imported settings, access rules, satisfaction, real stair travel, attacks on elevated visitors, sound response, research cargo snapshots and a full park save/load.
