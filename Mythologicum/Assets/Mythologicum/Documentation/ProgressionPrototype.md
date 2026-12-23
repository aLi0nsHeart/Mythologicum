# Expeditions, research and letters

New parks begin with an entrance, expedition centre, research centre, mercenary headquarters, zookeeper station and goat dispenser available. Basic paths, wooden fences, staff gates, trees and gravestones are available. Kiosks, rest areas and advanced fences need technology research. All manually placed creature stock starts at zero, including after enabling Infinite funds. Goats are supplied by the dispenser.

## Expeditions

1. Place the park entrance and connect paths to an expedition centre.
2. Choose **Park Management** in the bottom-left menu, then **Expeditions**. The world map opens without selecting a building. A connected expedition centre is still needed for purchases and dispatch.
3. Buy a team (first team 250; each additional team costs 100 more). Teams are shared between expedition centres, with a maximum of 12. Their icons appear across the top of the map: coloured icons are available, grey icons are already on a mission. The count shows available / owned teams. The artwork and availability tint come from the UI theme's expedition icon set and icon colours.
4. Select a populated region on the large world map, then buy its permit (350 by default). All 23 markers are visible together; hover one to see its name. Permits are permanent and shared by the park. The [world regions guide](World-Regions-Guide.md) lists the fixed regions.
5. Choose a mission and assign available teams with the minus/plus controls. The screen shows its full price, duration, success chance and possible creatures before dispatch.
6. Click a region to see its current expedition and live progress below the map. Only one mission can run at each location. Its dispatch and team-assignment controls stay disabled while that mission is running; click a different region to prepare another mission.

| Mission | Base success | Duration | Cost per team | Creature ratings |
| --- | --- | --- | --- | --- |
| Survey | 80% | 60 seconds | 120 | 1-2 |
| Capture | 60% | 120 seconds | 200 | 2-3 |
| Dangerous | 35% | 180 seconds | 350 | 3-5 |

Each additional team adds 12 percentage points to success, capped at 95%. Each successful mission returns two creatures of one eligible species. Teams return on failure too. Different locations can run missions concurrently, and several teams can join one mission. A team can only join one active mission. Journeys continue if their expedition centre closes or is demolished.

Older saves can already contain multiple missions at one location, especially after a legacy region merge. These all finish normally with their original rewards and reserved teams. The map shows the first remaining mission there, then the next; new departures remain blocked until the location is clear. This rule does not change region migration or the save format.

Chupacabra (rating 2) appears across the four American regions. East Asia offers Hitotsume (1), Kappa (2), Yurei (3), Allghoi Khorkhoi (4) and Oni (5), depending on mission difficulty. Europe and Africa also have populated regional pools; West Asia offers Manticore. Empty future regions stay visible but cannot be purchased until they have a creature roster. Rating is separate from combat threat.

A successful return adds specimens to **Acquired creatures** in the expedition centre's building panel. Click a centre to see only species with stock or deliveries in progress. For example, two Chupacabras permit two individual claims. Centres share the park's existing specimen inventory; normal goat dispensers remain independent of it.

## Claim and deliver creatures

1. Click an expedition centre, then **Claim** on a held species. The holding panel uses six cards per page instead of listing every zero-stock species in construction.
2. Choose a suitable location in the park. The preview checks the creature's habitat, spacing and the courier's access. Use a staff gate or opening to reach a sealed enclosure. Aquatic creatures can be lowered into suitable water from an adjacent reachable dry bank, through an opening or staff gate.
3. Confirm a location to reserve one specimen. The tool stays active for another delivery of the same species from that centre; each additional confirmed location reserves one more specimen. Empty stock blocks further claims. Right click or Escape finishes destination selection without spending more stock or cancelling deliveries already confirmed.
4. A temporary mercenary appears at the centre entrance, physically carries the sedated creature to the destination, puts it down, returns to the centre and despawns. It does not occupy an employee slot, need a mercenary headquarters or earn a normal staff salary.

Additional confirmed claims queue at their centre; the default is one active courier per centre. Blocked routes, exits and occupied drop-off points wait and retry rather than teleporting. If a centre is demolished before a queued specimen departs, that reservation returns to holding once. A departed creature remains accounted for if its courier is lost; it is released safely, or returned to holding when the courier's terrain cannot support it. Placed creatures retain the existing freedom to live outside an enclosure.

Queued, carrying and returning deliveries survive saves. Held cargo is saved once in its delivery payload rather than also appearing as a placed creature. Once put down, the creature is saved normally while the empty courier returns. Old saves keep their original stock and placed creatures; no delivery fields are required.

The ordinary construction menu no longer shows the full creature catalogue. In the Editor, **Developer Mode** restores the direct-placement catalogue with unlimited specimens for testing. These placements neither require nor consume expedition stock and bypass the population cap; a park entrance, suitable habitat, clear ground and normal spacing are still required. Visitors, feeders and expedition claims retain their normal population limit. Test creatures save normally, and disabling Developer Mode cancels direct placement. The normal **C** shortcut opens holding at an available expedition centre.

Tune travel speed, retries, sedation, courier health/threat and per-centre concurrency in `Assets/Mythologicum/Resources/Progression/CreatureDeliverySettings.asset`. All 23 expedition regions and their legacy migration rules remain unchanged.

### Delivery validation, 2026-12-01

`CreatureDeliveryValidation.Start` passed 145 checks in the disposable Unity
project. It exercises the real Claim controls, cancellation without stock loss,
staff-gate access, queued orders, physical travel, conservation of specimens,
and actual scene loads while queued, carrying and returning. It also checks
aquatic cargo carried over dry ground and lowered into a pond from a dry bank,
closed aquarium walls, blocked-route recovery, queued-centre demolition,
legacy saves, courier despawning and the absence of employee salaries.
The imported courier settings and holding panel are checked in Unity, with
rendered captures at 1280x720 and 1920x1080. The panel has no scrolling fields.

`CreatureDeliverySaveChecks` passed 49 model checks; the existing progression,
region migration and staff navigation suites passed 77, 51 and 33 respectively.
The native fixture is `Tests/UI/Unity/CreatureDeliveryValidation.cs`; its result
is `LocalCache/SaveValidation/CreatureDeliveryValidationResults.txt`.

The updated `SteampunkUIIntegrationValidation.Start` also passed 6,499 checks
with 69 GPU captures, including the six ordinary construction categories,
developer-only creature catalogue, existing management menus, building controls
and actual save/load round trips.

## Technology research

Hire researchers at a connected research centre, then choose **Park Management > Research**. You can also open the browser before building its centre; browsing stays available and the start button explains the missing requirement.

The screen follows the reference's three-column composition: choose a category on the left, a square item icon in the middle, and read its description, price, required work and prerequisites on the right. **Start research** is a separate action; selecting an icon never spends money. Locked and completed projects remain inspectable. Visitor services, attractions, containment, staff and expeditions have their own categories. The icon grid has three columns and four rows, so every current category fits on one page, including all ten attraction technologies. Item page controls stay hidden unless a future category exceeds the configured capacity; long descriptions use text pages, never a scrolling field.

The bottom strip shows the selected centre's **actual running project** and live progress. Browsing a different project or category does not change this strip. The centre arrows switch between laboratories without finding them on the map; a disconnected selected centre remains selected and shows its paused progress. Expedition progress is selected by clicking its region on the world map, without a mission pager.

Each centre can run one technology project, and the same technology cannot be researched twice. Projects cost money up front. Each hired researcher travels to that centre's entrance and supplies one researcher-second of work per second. Several researchers speed up the project. Disconnecting the centre pauses the work; reconnecting resumes it. Dismissing all researchers pauses it too. Demolishing the centre cancels its project without refund.

- **Food services**: unlocks kiosks (200, 30 researcher-seconds).
- **Visitor comfort**: unlocks rest areas (150, 25).
- **Spiked fences**: unlocks spikes (250, 45).
- **Reinforced fences**: requires spikes, unlocks heavy barriers (600, 90).
- **Sanctified fences**: requires spikes, unlocks spirit-resistant barriers (700, 100).
- **Staff training**: makes creature research, technology work, healing and fence repair 25% faster (450, 60).
- **Expedition equipment**: adds 10 percentage points to future mission success (350, 45).
- **Expedition logistics**: requires equipment; future journeys take 25% less time (500, 60).

Creature observation and discovered care descriptions remain separate. A centre's researchers resume their chosen creature study after its technology project finishes. Other centres can keep studying creatures meanwhile. Expedition purchases and project costs appear in the relevant building's operating expenses.

## Letters

The bottom-right envelope button shows a red **!** when unread letters arrive. Open it to read the inbox; existing letters are marked read. New letters arriving while it is open remain unread until selected or marked read. Letters include destroyed or demolished fence gaps, expedition successes/failures, completed technology and creature research, and projects interrupted by demolition. Similar fence events within five seconds are grouped. The latest 100 letters are retained. Click a fence/research location letter to focus the camera there.

The map and research windows keep simulation time running. Escape closes the management window first; Escape again opens Pause. Pause freezes missions and research along with the rest of the park.

## Management and research UI validation, 2026-11-29

`ParkManagementProgressionValidation.Start` passed 625 checks in the disposable
`LocalCache/SaveValidation` project. It exercises the actual bottom-left menu
links, missing-building requirements, all 23 region markers, team icons and grey
busy states, selected-location mission progress, duplicate-dispatch rejection,
all 21 research icons and their categories, three icons per row, every current
category fitting one page with hidden paging controls, locked/completed browsing, independent
projects in two centres, disconnected paths, reconnection and demolition.
The imported presentation asset's grid, categories and actual Sprite references
are checked in Unity. Text checks compare rendered glyphs with an unclipped
reference; a deliberately long description is reconstructed from every page to
verify no words disappear. Building selection opens normal inspection only.

`ProgressionChecks` passed 77 model checks and `RegionMigrationChecks` passed 51.
These include multiple teams in one mission, concurrent distinct locations,
side-effect-free rejection of duplicate departures, and preservation of legacy
missions that map to the same modern region. `WorldRegionsUIValidation.Start`
passed 4,940 checks with four GPU captures: all 23 markers remain visible,
non-overlapping and clickable at 1280x720, 1920x1080, 1024x768 and 2560x1080.

The fixture is `Tests/UI/Unity/ParkManagementProgressionValidation.cs`; run it
only in the disposable copy. Its result is
`LocalCache/SaveValidation/ParkManagementProgressionValidationResults.txt`.

The full UI regression run passed 6,446 checks with 69 GPU captures, including
research and expedition screens at 1280x720 and 1920x1080. A research project at
25% remains visible while a different, locked technology is selected. A selected
North American expedition at 25% shows one grey busy team beside one available
team, with further dispatch to that region disabled. The save-menu round trip
preserves partial research and the expedition's ID, canonical region, assigned
teams, remaining time, duration, chance, specimens and pre-rolled outcome.
Research descriptions, prices and required work remain visible without
scrolling or reducing the configured text size.

## Tuning and saves

Select `Assets/Mythologicum/Resources/Progression/DefaultProgression.asset` in Unity's Project window. Expand **Rules** to edit prices, durations, teams, regions, mission tiers, reward quantities and technology definitions. Region species entries use creature asset names, such as `Chupacabra`. **Map Position** uses normalized coordinates: (0,0) bottom left, (1,1) top right. Keep region, difficulty and technology IDs stable once saves exist. Individual creature **Rating** is editable in its species asset.

Select `Assets/Mythologicum/UI/Resources/ResearchPresentation.asset` to adjust the research browser's presentation:

- **Categories** controls their order and localized names. Empty categories are hidden.
- **Items** assigns each technology ID to a category and an icon sprite. Icons keep their original aspect ratio inside square tiles. The supplied icons use existing Steampunk artwork and can be replaced individually.
- **Grid columns / rows** controls items per page; the default is three columns and four rows. All current categories fit without switching icon pages.
- **Icon padding** and the selected, locked and completed colours adjust tile appearance.
- **Fallback category ID** keeps newly added, unmapped technologies reachable under Other. Keep that category available.

These are display settings only. Technology IDs, costs, work, prerequisites and unlocks remain in `DefaultProgression.asset`; font and text colours remain in `UI/Resources/SteampunkTheme.asset`, and panel placement/size remains in `UI/Resources/ExhibitionLayout.asset`. English labels are in `Resources/Localization/localization.csv`, with empty translations falling back to English. No scene or art replacement is needed for this research layout.

Save format 2 includes team ownership, permits, active mission reservations and results, unplaced creature stock, completed technologies, partial research and inbox read state. Dispatched missions retain their original duration and chance; loading does not reroll them or issue completed rewards twice. Time does not advance while the game is closed. Version 1 saves remain loadable: placed creatures/buildings are preserved, and technologies needed for their existing buildings/fences are adopted. Other progress begins at zero.

Automated checks: `Tests/Progression/ProgressionChecks.cs` exercises the rules without Play mode. `Tests/Progression/Unity/ProgressionIntegrationValidation.cs` tests actual UI purchases, employee work, event notifications and saving/loading in an isolated project.

Technology entries must explicitly serialize `legacyOnly`, `unlockShotgunners`, `unlockParkAlarm`, `keeperPredatorDeterrent` and `expeditionCapacityBonus`, including zero values. Unity can retain values from the C# default array at the same index when a serialized field is missing and asset/default orders differ. This previously hid Underwater Tunnel as retired research and assigned unrelated security/transport effects to some attractions. Keep IDs stable and verify the actual imported values. `Tests/UI/Unity/ResearchTunnelNativeChecks.cs` checks these flags by technology ID and exercises Aquariums → Underwater Gallery → Underwater Tunnel through the real research menu, placement unlock and save validation.
