# Buildings, personnel and creature care

Restart Play mode after the scripts import. Placed buildings, personnel, prices and
research are retained in park saves; see `SavingAndLoading.md`. The bottom Park
management button shows recent finances, editable prices and park reputation;
see `ParkManagement.md` and `EconomyBalance.md` for current operating costs.

## Shared construction controls

Choose a construction category and an item once, then keep placing that item
with the left mouse button. Successful placements keep the same tool and
rotation selected. **Right click** finishes placement; **Escape** also works.
Paths and fences still use a start click and an end click for each route. After
building a route, choose the next start and end without reopening the menu.
Terrain brushes and demolition retain their hold/drag interaction and use the
same right-click exit.

Placement checks, construction costs and creature stock still apply to every
copy. An occupied location, insufficient funds or empty specimen stock blocks
the next placement without creating an object or leaving the tool. The park
entrance remains unique. Creature delivery can queue another specimen of the
selected species; moving a sedated creature updates that same creature's
destination while it remains eligible, rather than producing another creature.
Leaving the tool does not cancel already confirmed deliveries or staff jobs.

The controller shares placement completion and cancellation. Geometry checks
remain specific to each object: buildings use footprints and entrances,
fences use grid edges, paths use tile routes and habitat objects use suitable
ground. This keeps the controls consistent without discarding those rules.

`BuildModeController.Placement.cs` contains the shared atomic purchase/history
boundary, placement completion and right-click cancellation. Route construction
keeps its existing multi-object journal, then uses the same completion routine.
Completion clears transient previews and route starts, preserving the selected
item and rotation; it does not reselect the tool or reopen an inspection panel.

`PersistentPlacementValidation.Start` passed **193** native checks on
2026-12-01 using real injected mouse edges through the production handlers.
These cover repeated placement, independent costs/undo, the unique entrance,
limited creature stock, keeper move retargeting, and cancellation for every
tool, including pointers over UI or outside the viewport. The fixture is
`Tests/UI/Unity/PersistentPlacementValidation.cs`; run it only in the disposable
Unity project. Results are in
`LocalCache/SaveValidation/PersistentPlacementValidationResults.txt`.
The updated creature delivery suite also passed **145** checks, including
actual scene save/load, and the wider UI regression passed **7,012** checks
with **72** GPU captures after the shared placement change.

## Inspect creatures and enclosures

Finish placement, then click a creature. Its vertical information panel sits
on the right, with identity above its actions. Ordinary play shows
only **Origin**, **Species** and **Current activity**, beside four actions:

- **Encyclopedia** opens that exact species' existing research-backed article.
  Following the link does not grant knowledge or change research progress.
- **Retire** requires a living hired mercenary. Temporary expedition couriers do
  not count as employees. Busy personnel can receive the usual queued request.
- **Sedate** requires a living hired zookeeper and an eligible unsedated animal.
- **Move** stays visible, but requires a sedated animal that can be transported.
  Ordinary sleep does not enable moving. A carried animal keeps its current
  job; another eligible click can retarget an uncollected animal's destination.

Unavailable actions are greyed out. In Editor **Developer Mode**, a Developer
button exposes the former detailed vitals, happiness, habitat, escape and
research report. Longer reports use previous/next pages. Disabling the mode
immediately restores the ordinary panel. Neither view uses a scrolling field.

Click the ground inside an enclosure to inspect its own environment. **Overview**
shows the perimeter, total area, clear open space, forest coverage, trees,
gravestones, scarecrows and staff access. **Ground & water** shows grass, dirt,
thicket, stone and sand percentages across dry land, plus dry and water area.
Dry-land biome percentages total 100% when dry land exists; a fully wet
enclosure has zero dry-land percentages. Open space means clear, walkable dry
tiles without paths, buildings, trees or placed enclosure objects. These cached
measurements update after construction, vegetation, water and ground edits.
They describe the selected enclosure; creatures still evaluate their local
surroundings and are not bound to an enclosure record.

Visitors use the same vertical frame. Ordinary inspection keeps visitor type,
interests, current activity/intent and satisfaction, plus a relevant price
complaint when present. Health, hunger, fear, energy, visit timers, patience,
discovery counts and detailed attraction diagnostics are Developer pages.

Clicking a hired employee opens their own vertical panel instead of selecting
their building. It shows the employee's role, current work task, actual job
status and workplace. **Go to workplace** opens and focuses that exact building
without changing the employee's job. The button is disabled if the home no
longer exists. Extra staff vitals, targets, destinations and work timers are
Developer pages. All three portrait panels preserve the artwork's aspect ratio
and use pages for long text, never scrolling fields.

The portrait inspector follow-up on 2026-12-01 passed **153** native checks in
`PortraitInspectionValidation.Start`, with **8** GPU captures. These include
visitor diagnostic gating, actual staff tasks/status, independent selection,
workplace navigation without job mutation, invalid homes, staff deaths and
camera framing at 1280x720 and 1920x1080. The updated creature/enclosure suite
passed **263** checks and the wider UI regression passed **7,062** with **72**
captures. The portrait result is
`LocalCache/SaveValidation/PortraitInspectionValidationResults.txt`.

`CreatureInspectionValidation.Start` passed **271** native checks on
2026-12-01, including real employee hiring/dismissal/death, queued actions,
species encyclopedia links without research unlocks, measured developer pages,
camera framing and enclosure statistics after environmental edits. Seven GPU
captures cover both panels at 1280x720 and 1920x1080. The final panel check also
passed after removing duplicated overview labels. Staff-control regression
passed **26** checks, creature-needs/save continuity passed **48**, and the wider
UI regression passed **7,059** with **72** captures. Run these fixtures only in
the disposable project; the focused result is
`LocalCache/SaveValidation/CreatureInspectionValidationResults.txt`.

## Inspect buildings and change prices

1. Place the park entrance and connect its entrance tile to paths, then add visitor facilities as before.
2. Finish construction with **right click** or **Escape**, then click a building. Its horizontal panel uses selection rows like the JPOG reference, with item previews below and current **profit per minute** at the bottom.
3. Use the left/right arrows beside **Charge** to change a paid building's price immediately. This includes admission, food, rest and attraction tickets. Other buildings of the same type keep their own prices.
4. Entry starts at **15**, meals start at **8**, and rest starts free. The actual price displayed on each placed building is authoritative. Prices affect new customers; a visitor already eating or resting finishes at the price quoted when that service began.

The footer shows actual operating income minus operating expenses during the last **60 simulation seconds**, rather than lifetime profit or an estimate based on one customer. Income is recorded at admission or when a service completes. Costs include upkeep, salaries, deliveries and selected menu/programme supplies. One-time construction, hiring, research and expedition investments stay in lifetime accounts and park finances instead of distorting the building's current trading margin. Upkeep continues for disconnected buildings and includes salaries until personnel are dismissed or lost.

Detailed accounts, connection state, staff activity, attraction diagnostics and research notes are hidden during ordinary play. In Editor Play mode, enable **Developer Mode** in Pause, then choose **Developer** in the building panel. Longer reports use explicit pages, with no scrolling text. Turning Developer Mode off hides the report immediately. Infinite funds are part of that Editor-only mode; see `Developer-Mode-Guide.md`.

## Customize amenities

- Kiosks have separate **Meal** and **Side order** arrows.
- Rest areas offer **Comfort** choices.
- Trickster theatres, expedition pavilions and clockwork carousels have **Programme** choices; curiosity cabinets have **Collection** choices.
- Simpler amenities, including viewing points, just expose their charge. Employee workplaces keep personnel and study controls rather than unnecessary service choices.

Each row shows the selected option and its per-customer supply cost. The icons below represent the selected groups. Food options can change hunger relief and satisfaction; comfort can improve rest recovery; programmes can add satisfaction. Options and prices are individual to each building. A visitor already eating, resting or riding keeps the options and price quoted when their visit began. Cancelled visits do not consume supplies; a completed visit charges its quoted supplies once.

Select `Assets/Mythologicum/UI/Resources/AmenityCustomization.asset` to edit price increments, arrow limits, option names, icons, per-visit costs and effects. Profiles identify existing building kinds; the first option in each group is the default. Keep group and option IDs stable once saves exist. Default options preserve the existing service balance. The current art uses editable Steampunk theme fallbacks; assign an option's **Icon** to replace it. New optional groups work without changing the panel code; longer configurations use pages instead of scrolling.

Saves retain prices, selected option IDs and recent operating history. Older saves load their original prices and lifetime accounts, use default options and start with a fresh recent window rather than inventing past sales. Attraction visits also retain their quoted options through save/load. A water trough is an enclosure supply object, not a trading building; its footer uses a dash instead of a fabricated profit figure, with stock/refill details available in Developer Mode.

The expedition centre's ordinary panel now contains **Acquired creatures**.
Its paginated holding cards offer **Claim**, followed by destination selection
and physical delivery by a temporary courier. The catalogue only lists owned
stock and pending deliveries, rather than every possible species. See
`ProgressionPrototype.md` for access, transport and save/load behavior.

## Hire personnel

Three additional choices are available under **Buildings**: **Research centre**, **Mercenary headquarters**, and **Zookeeper station**. They use the imported building models and need a path connection to the park entrance.

1. Build and connect one of these workplaces.
2. Leave construction mode and click it.
3. Use the right **Personnel** arrow to hire. Each workplace holds at most **5 employees**. A hire costs **50**
   by default. Salaries are **6 per minute per zookeeper**, **9 per researcher** and
   **12 per mercenary**, in addition to the building's base upkeep.
4. Use the left **Personnel** arrow to dismiss one employee and stop that salary. Detailed employee activity is available on the panel's Developer page.

Employees appear near their workplace and travel through the park. A disconnected workplace cannot start normal work. Demolishing it removes its personnel. A task cannot cross a solid fence without an accessible staff gate or an existing gap.

The current models use a doctor for researchers, police for mercenaries and the construction worker for zookeepers. They are role placeholders; staff behaviour comes from the game simulation.

## Research creature care

1. Place a living creature and build a connected research centre.
2. Hire a researcher, then choose a creature species using the building panel's **Study** arrows.
3. Researchers travel to a reachable viewing position and observe a living specimen. Research requires a visible animal; placing a building and hiring staff alone is insufficient.
4. Read unlocked care information through the creature information/encyclopedia system. The building's Developer report also includes its care notes; long reports use pages.

Each active researcher contributes **1 percentage point per second** of observation by default. Park-wide knowledge for a species unlocks four stages:

| Progress | Information revealed |
| --- | --- |
| 25% | Food and feeding behaviour |
| 50% | Habitat enrichment and sleeping site |
| 75% | Space and group needs |
| 100% | Containment abilities and escape pressure |

Several researchers can study the same species. Knowledge remains available if a
particular employee or research centre is removed. Choose another species after a
study completes. Creature research is separate from **technology research**; see
`ProgressionPrototype.md` for technology projects and unlocks.

## Mercenaries and retirement

Mercenaries patrol visitor paths and respond to creatures that can reach the public path network without crossing a containing barrier. A fenced exhibit remains protected; a missing segment can expose its creatures to the public area.

A mercenary contributes **35 group strength**. A target's threat determines the needed group size, so a threat-100 Oni requires **3 mercenaries** at the current defaults. They find one another and regroup before approaching a threat they cannot handle alone. Too few available mercenaries means the response waits for help. Shooting range starts at **8 metres**, with **35 damage** per shot and a **1-second** firing interval.

To request retirement, finish construction, click a creature and press **Retire**. Mercenary shots cannot cross fences or gates. Provide a staff gate or gap so mercenaries can enter an enclosure and find a clear firing position. Clicking the button does not instantly kill the creature.

## Zookeeper care, fences and feeder deliveries

Zookeepers automatically look for injured creatures, damaged standing fences and low goat-feeder supplies. Care requires a route to the patient, fence or feeder. Build a staff gate into an enclosure when keepers need to enter it.

- **Healing:** keepers restore **20 health per second** while treating a patient. They sedate dangerous patients before approaching for treatment.
- **Fence repair:** a keeper restores **30 fence health per second**. The fence must still exist; a completely destroyed segment must be rebuilt by the player.
- **Goat feeders:** each dispenser starts with **6 releases** in stock. Stock is consumed only when a goat is successfully released. Keepers deliver supplies when stock is low; a delivery takes **3 seconds** at the feeder and costs **12** by default. An empty feeder waits for supplies. Dispensers pause at **5 living goats in the same fence area**, counting goats from every source, including manual placement and other feeders. Deaths or escapes free a place for a release at the normal interval; existing surplus goats are left alone. Buildings and vegetation do not split this shared limit, and unfenced feeders share their connected area. Adjust the target through **DefaultBuildings → Goat dispenser → Maximum Dispensed**. Fish feeders retain their individual live-school limit.

Personnel can be frightened or attacked. A path connection to a workplace does not guarantee that every enclosure or job is reachable or safe.

## Sedate and physically move a creature

1. Click a living creature and press **Sedate**. A zookeeper travels close enough to fire a sedative dart.
2. Wait for its information panel to show that it is sedated. Sedation lasts **90 seconds** by default; ordinary sleeping does not enable transport.
3. Press **Move**, then click clear ground at the desired destination. The tool stays selected so another eligible click updates that creature's destination. **Right click** or **Escape** finishes choosing destinations; confirmed staff jobs continue.
4. A zookeeper walks to the creature, picks it up, carries it along a valid route, and places it at the selected location. The animal remains visible during transport.

Moving is a staff job, not a teleport. Both the pickup point and destination need staff access. A sealed enclosure needs an appropriate gate or gap before a keeper can carry an animal into it. Occupied or blocked destinations are rejected. Sedation does not expire while the creature is being carried, but it can wear off while a request is still waiting for a keeper. If no keeper is available, hire one at a connected zookeeper station.

An animal sleeping up a tree, hidden inside a gravestone, or currently crossing a fence must return to accessible ground before it can be tranquilized and collected. The keeper waits for a safe opportunity.

## Attractions and decorations

The construction dock has eight ordinary categories: **Buildings**, **Enclosures**,
**Terrain**, **Paths**, **Fences**, **Attractions**, **Decorations** and **Demolish**.
Attractions opens directly from that row; it is no longer inside Buildings.
Existing attraction research requirements and the fence viewing-window shortcut
remain in effect. The default shortcuts for Attractions and Decorations are
**I** and **O**, and can be changed in Settings. Shortcut controls use pages.

Decorations starts with a **Wooden sign** (20) and **Streetlamp** (45). Choose an
item, click clear dry ground, and use **R** to rotate before placing it. Placement
stays active for multiple copies; right click or Escape finishes. Place these
beside paths: each reserves one ground tile, and cannot overlap a path, building,
entrance, creature or enclosure feature. Decorations use the shared demolition
tool and construction undo. Saves preserve their type, position and rotation;
loading an older park requires no decoration data.

Select `Assets/Mythologicum/Resources/Decorations/DefaultDecorations.asset` to
adjust costs, colours, height, scale, collider dimensions and optional artwork
prefabs. Add another catalogue entry with a unique, permanent **Id** and a
localized **Display Name** to add more decoration choices without placement
code. Keep IDs after shipping saves. The initial sign and lamp use simple
procedural artwork; the lamp's glass is emissive. New decoration entries have
no service income or running costs.

`DecorationsValidation.Start` passed **103** checks in the disposable Unity
project on 2026-12-01. It verifies the actual eight-category menu, entry
selection, editable imported defaults, rotation, single charges, funds and
obstacle rejection, minimum-size grid colliders, gentle slopes, movement
occupancy, demolition, undo/refunds and actual scene save/load, including old
parks without decoration fields. Three GPU captures cover the category panel
at 1280x720 and 1920x1080 and the placed sign and lamp beside a path. Run
`Tests/UI/Unity/DecorationsValidation.cs` only in the disposable project; its
result is `LocalCache/SaveValidation/DecorationsValidationResults.txt`.

The final wider UI regression passed **7,012** checks with **72** GPU captures,
including both shortcut pages, the two new categories and existing management,
building and save/load flows. `DecorationDefinitionChecks` passed **17** model
checks for catalogue IDs, independent runtime copies and editable values.

## Adjusting prototype values

Stop Play mode before making lasting Inspector changes.

- **Assets > Mythologicum > Resources > Buildings > DefaultBuildings** holds construction costs, base upkeep, hiring cost, salaries, feeder capacity and delivery costs.
- **Assets > Mythologicum > Resources > Staff > DefaultStaff** holds movement, mercenary group strength, weapon range/damage, healing, repair, sedation and research rates.
- Creature profiles retain each species' health, threat, habitat and containment needs.

Imported character clips do not include every job animation. Shooting effects, care work and carrying use simple prototype presentation where necessary.

## Amenity UI validation, 2026-11-30

`AmenityInspectionValidation.Start` passed **697** checks in the disposable
`LocalCache/SaveValidation` project, including native import of all six profiles,
seven groups and seventeen options, real arrow edits for every building kind,
developer-only reports without scrolling, personnel/study actions, paid visitor
service completion, last-minute profit expiry and actual customized/legacy park
loads. Four GPU previews cover kiosk layouts at 1280x720 and 1920x1080, research
personnel and fence-window pricing.

The full `SteampunkUIIntegrationValidation.Start` regression passed **6,526**
checks with **69** captures, including live designer typography/layout changes,
camera framing above the amenity panel, menus and scene/save transitions. The
final wider arrow buttons and panel foreground order also passed the focused
697-check run. Pure model suites passed **482** finance, menu quotation and
attraction-save checks. Run native fixtures only in the disposable project.
