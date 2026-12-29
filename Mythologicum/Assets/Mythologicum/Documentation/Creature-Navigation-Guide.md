# Creature navigation: world-space foundation

Autonomous creatures now request routes between **world positions in metres**.
The construction grid is still used to author terrain, buildings, fences,
resource anchors and enclosure/habitat measurements. It does not generate
autonomous creature movement routes.

## Cliffs

Dry cliffs interrupt ordinary walking. The terrain exports downhill spans between
walkable landings, including drops across multiple steep tiles. The navigation
adapter checks barriers and places two directed Unity NavMesh links per clear span.
Ground and amphibious creatures may descend. Creatures with `canClimbWoodenFences`
can also ascend, with the duration scaled by height and `fenceClimbSeconds`.
Falling costs no health. A new cliff under a walker can cause an immediate slide
to a clear lower landing. Water-only creatures retain their swimming constraints.

Food and shelter searches include reachable landings in the allowed direction.
Flight uses ordinary air routes to the upper rim. Gargoyles can sleep there.
Other fliers can pause there between flights and keep their usual nest requirements.

Run `Tests/Creatures/Unity/CliffTrial.cs` in an isolated validation project under
`LocalCache` by copying the file into `Assets/Editor` and running `-executeMethod CliffTrial.Start`.

## Responsibilities

| Part | Responsibility |
| --- | --- |
| Creature behaviour | Chooses food, shelter, prey, fear responses and escape intentions. |
| `CreatureMotion.cs` | World-space destinations, waypoints, passage permissions and movement state. Defines `ICreaturePathfinder`. |
| `CreatureNavigationGeometry.cs` | Adapts authored terrain and physical obstacles into world geometry. Construction coordinates stay at this boundary. |
| `CreatureNavMeshPathfinder.cs` | Runtime NavMesh routing, shared navigation surfaces, background rebuilds and explicit fence passage links. |
| `CreatureWaterNavigation.cs` | Bounded XYZ routes through aquarium volumes, with ground-planner fallback for winding banks and land passages. |
| `CreatureWorld.Swimming.cs` | Depth steering, cruising loops, breathing/surfacing, swim poses, persistence and developer prediction. |
| `CreatureWorld.Movement.cs` | Connects decisions to the navigator, anticipates route corners, brakes for interactions and validates physical movement. |
| `CreatureWorld.NavigationRecovery.cs` | Detects stalled journeys, replans, performs a collision-checked back-off and temporarily rejects persistently blocked targets. |
| `CreatureLocomotion.cs` | Shared acceleration and speed-dependent turning integration, independent of behaviours and construction coordinates. |
| `CreatureMotionDebug.cs` | Editor-only Game-view preview using the same controller integration and collision sweeps. |

Wandering and fleeing choose free world positions. Pursuit follows the prey's
actual position and remembers its last seen position. Food plants, trees,
troughs and other placed resources retain authored anchors, translated into
world destinations at the boundary.

Creature sight and close interactions use actual positions. Attacking no longer
requires standing at a tile centre. Construction edits and cancelled intentions
do not reposition an animal onto a tile centre.

## Existing systems

- Every creature profile uses the new routing, including goats, fish schools,
  amphibious animals, flying creatures and fully aquatic creatures.
- Climbing, phasing, burrowing and fence attacks are explicit route passages.
  Their existing eligibility, failure animations, one-attempt cooldowns and
  single-strike damage rules remain in the behaviour layer.
- Closed staff gates still contain creatures. Staff and visitors are externally
  controlled actors; their existing path-network routes and access rules remain
  separate for now.
- `CreatureAgent.Cell` is a derived habitat/placement lookup. Its legacy
  `Route` buffer belongs to those external controllers. Autonomous creatures
  use `Motion.Path`.
- `CreatureNavigation` and the cached cell regions remain for habitat sampling,
  resource/enclosure queries and existing external helpers. Autonomous movement
  does not call their `FindPath`.
- Ground and mixed shore travel share native navigation surfaces. Air and deep
  water use bounded three-dimensional routes. Swamps retain their shallow
  submersion pose; aquarium water has an actual navigable depth range.

## Designer settings

Open **Assets/Mythologicum/Resources/Creatures/SimulationSettings.asset**.
The **World-space creature navigation** group contains:

- Minimum clearance radius and radius bands for sharing surfaces.
- Voxel size: smaller preserves narrower passages, at greater bake cost.
- Final arrival distance and moving-destination tolerance.
- Background rebuild delay and blocked/pending request retry interval.
- Destination projection distance and terrain sight-sampling spacing.

On each creature definition, **Behaviour > Socializing and local exploration >
Wander Radius Metres** controls wandering distance. The previous
`wanderSearchSteps` remains serialized for compatibility but is hidden.
Restart Play mode after changing navigation bake settings.

No scene setup, NavMeshSurface component or art import changes are required.
Navigation data and agent types are created at runtime and removed on disposal.
Imported non-readable collider meshes use conservative physical bounds, avoiding
a dependency on art meshes having CPU read access in a player build.

## Rebuild and save behaviour

Navigation surfaces are shared by travel profile. At most one waiting surface
starts a background rebuild each frame, after a short construction debounce.
Terrain mesh identity is retained when only fences/props change, allowing the
native incremental bake to retain unaffected navigation tiles. Movement checks
current barriers while rebuilds are pending.

New saves record an optional continuous world position. Older saves without it
retain their safe-cell restore. In-flight fence actions continue to restore on
their safe side with the existing cooldown, preventing save/load from granting
another immediate strike. Capture provenance and expedition region migration
are unchanged. Routes are rebuilt at runtime rather than serialized.

## Testing in Unity

1. Restart Play mode after compilation.
2. Place creatures in an enclosure with some trees/rocks. Observe diagonal
   movement and routes around obstacles rather than four-direction tile chains.
3. Add/remove a fence while an animal moves. It should respect a new barrier
   and find a new route after removal, without jumping back to a tile centre.
4. Check ordinary and blocked escape methods, including an Oni's single strike.
5. Save/reload a creature between tile centres; its horizontal position should
   remain the same.

Native validation fixtures live in `Tests/Creatures/Unity` and must run only
in a disposable project. They cover every imported creature profile, different
construction-grid resolutions representing the same ground, arbitrary endpoints,
obstacles outside grid occupancy, non-readable art meshes, fence passages and
failed attempts, live edits, actual sight/contact/hunting, temporary resource
cleanup, production save validation and legacy restore.

## Momentum and curved movement

Wandering, pursuit, fleeing and journeys to resources use the same persistent
world-space velocity. Replacing a destination does not reset it. Acceleration,
braking and sideways acceleration limit each turn: approximately **radius =
speed squared / nimbleness**. A fast creature turns wider than the same creature
moving slowly. Route corners can be anticipated only when the replacement
segment is clear; tight obstacle corners require slowing down.

Wandering plans a continuation before the current leg finishes. It eventually
stops for a deliberate pause, social interaction or another need. Hunting and
fleeing retain their existing perception and stable target-selection rules,
but steering reacts to their updated targets without snapping the heading.

Physical body sweeps are separate from NavMesh clearance margins. Fast,
head-on fence impacts squash/recoil the visual and briefly interrupt movement;
shallow contacts slide along the fence. An impact does **not** damage a fence
or grant an escape attempt. Deliberate climbing, phasing, digging and the
agitated single strike still belong to the existing behaviour system.

If an animal starts inside a fence's body-clearance margin, motion farther through
the fence is blocked immediately. It can still slide along or move away from the
barrier. This also applies to Deep fences, gates and viewing windows; burrowing
permissions never bypass the physical motor. `FenceContainmentNativeChecks`
covers both imported Wolpertinger and Tatzelwurm profiles and live Deep upgrades.

Select a creature species asset in **Assets/Mythologicum/Resources/Creatures**,
then expand **Momentum and turning > Locomotion**:

| Setting | Effect |
| --- | --- |
| Ground / Swimming / Flying | Separate movement settings for each medium. Amphibious creatures switch with their surroundings. |
| Acceleration / Braking | How quickly speed builds and how much distance stopping requires. |
| Nimbleness | Higher values produce tighter turns. Try 14 for nimble prey and 4 for a heavy pursuer. |
| Maximum Turn Degrees | Upper limit on heading change per second at low speed. |
| Look Ahead Seconds | How early route corners and wandering continuations are considered. |
| Wander Continuations | Number of extra legs before a deliberate wandering pause. Zero restores separate wandering trips. |
| Arrival Turn Margin | Brakes earlier when a nearby stopping point requires a tight turn, preventing an endless orbit. |
| Splat Speed / Head On Fraction | Normal impact speed and angle required for a splat. |
| Splat Recovery / Squash | Recovery duration and visible deformation. |
| Glancing Speed Retention | Speed retained while sliding along a fence. |

No species assets or art have been overwritten. Existing profiles acquire
editable defaults on import. Swimming and flying defaults accelerate, brake
and turn more gradually than ground movement. Sleeping, sedation, carrying
and scripted traversals keep their explicit control of the pose. Saves retain
continuous positions; as before, transient routes and movement restart safely
after loading rather than resuming an interrupted action.

### Developer display

In Editor Play mode, enable **Developer Mode** from Pause. Cyan shows a short
prediction of the current steering curve and a small ring at the immediate
steering target. Gold marks the final behavioural destination. It is a live
prediction, so future perception, new targets or construction edits can change
it. It does not choose destinations or alter the simulation.

The display is capped and distance-limited. Its refresh interval, maximum
actors, range, line width and colours are editable under **SimulationSettings >
Developer movement display**. It disappears immediately when Developer Mode
is disabled; display code is excluded from player builds.

Test a fleeing goat and hunting predator, then change their nimbleness settings.
Use a tight enclosure to observe glancing contacts and high-speed missed turns.
Also test deliberate feeding/sleep, blocked escape methods and saving/loading.
`CreatureMomentumValidation` checks native integration, preview accuracy,
collision outcomes, continuation and display lifecycle in a disposable project.

Local crowd avoidance and the entrance/gate/ladder overhaul remain further
phase-two work. Three-dimensional flight and the first phase-three swimming,
diving and surfacing implementation are described below.

## Predator feeding balance

Visible, moving prey is a pursuit target, not a stopping destination. The final
approach therefore does not apply ordinary arrival braking while prey remains
visible. Pursuit is refreshed at a configurable interval and can lead the
prey's current velocity; blocked predictions fall back to its actual position.
Last-seen searching still brakes normally and retains the existing memory limit.
Capturing prey deliberately stops both actors for the attack/grapple, preventing
the predator from coasting out of range and cancelling its own attack.

**Locomotion > Moving-prey pursuit** exposes the refresh interval and prediction
lead time. **Aquatic > Shoreline ambush hunting > Ambush Rush Multiplier** adds
a short burst during the existing chase window; cruising and dragging speeds
are unchanged. Swamp visual submersion does not put interaction rays underground.

Ground run speeds were adjusted in the species assets (metres/second):

| Species | Run speed |
| --- | --- |
| Chupacabra | 6.2 |
| Allghoi Khorkhoi | 5.3 |
| Oni | 5.4 |
| Grootslang | 5.2 |
| Nandi Bear | 5.8 |
| Tatzelwurm | 5.6 |
| Inkanyamba | 3.3, plus the shoreline attack burst |

Goats retain 4.5 m/s. Other predators keep their existing speeds unless adjusted
above. Success still depends on visibility, suitable habitat, accessible prey,
turning space and intact containment; predators do not receive automatic kills.

`PredatorFeedingValidation.StartWithRegressions` runs the full imported
food-requiring predator roster against moving goats/fish, plus autonomous
Chupacabra/goat and covered Wendigo scenarios. It verifies actual kills and
hunger relief, including the return-to-water and drowning phases, then runs
the existing world-navigation and momentum fixtures. Copy all three fixtures
from `Tests/Creatures/Unity` into the disposable project's `Assets/Editor`.
It warms native navigation surfaces before releasing full-speed benchmark
prey; ordinary creature decisions remain active during hunts.

## Cover ambushes and attack leaps

Chase and ambush are combinable capabilities. Chupacabra prefers actual tree,
bush or thicket cover when hungry, waits concealed, then leaps at nearby prey.
Tree ambushes climb to a real elevated waiting position. If the strike misses,
it can pursue and use another leap after its cooldown. A bare habitat still
permits ordinary chasing, and unmet rest/thirst/fear needs can interrupt waiting.

Kelpie prefers reachable reed cover over an open bank, including reeds placed
after it started waiting. It retains a bank fallback when no cover exists.
Grazing depletes a reed/bush's food supply without deleting its hiding cover.

On a species asset, expand **Stalking and ambush > Stalking** to adjust cover
search radius, tree/bush use, tree preference, perch height, waiting time,
strike range, detection range and chase duration. Existing stalker profiles
retain their original behavior unless **Wait In Cover** is enabled.

**Predator attack leap > Pounce** controls the shared leap ability:

| Setting | Effect |
| --- | --- |
| Enabled / From Ambush / During Chase | Enable the ability and its uses per species. |
| Maximum Distance / Minimum Chase Distance | How far the leap can reach and when closing the gap is worthwhile. |
| Speed / Arc Height | Horizontal travel speed and visible arc. |
| Energy Cost / Minimum Energy Reserve | Immediate effort and energy that must remain. Chupacabra spends 12 energy and keeps at least 10. |
| Cooldown Seconds | Minimum interval between attempts that launched; Chupacabra defaults to 7 seconds. |
| Attempt Retry Seconds | Throttles checks for an obstructed leap without charging energy. |
| Blocked Landing Seconds | Duration of a safe drop when construction interrupts an airborne leap. |

The leap follows a checked world-space arc. It grants no fence-crossing
permission, and buildings, terrain boundaries and physical obstacles still
block it. A new barrier during flight interrupts the arc on its safe side.
Damage occurs through the existing attack/capture system after actual contact;
leaping does not grant an automatic hit. A missed leap retains running momentum
on landing. Cost is paid once, and insufficient energy or cooldown prevents
another leap. The cooldown persists in saves; loading resumes safely on the
ground rather than replaying an airborne attack.

Developer Mode displays the leap's current arc using the same sampler and
collision checks as movement. `PounceAmbushValidation` covers tree/bush waiting,
concealment, feeding, energy, cooldown, blocked/in-flight construction,
developer preview and real reed placement in a disposable Unity project.
Its `StartWithRegressions` entry point also runs the predator-feeding,
world-navigation and momentum fixtures; copy those fixtures into the same
disposable `Assets/Editor` directory before using that entry point.

## Continuous flight, swoops and self-built nests

Flying creatures now follow world-space XYZ routes, with acceleration, limited
turning, vertical acceleration and visible banking. Cruise targets vary in
altitude. A non-hovering bird circles when it has an airborne waiting intent;
sleeping, drinking and eating require landing. Trees and high ground can host
self-built nests. There is no nest construction button: the bird chooses a
reachable site and builds it itself, preferring trees and cliff edges.

Air navigation uses a bounded visibility graph around physical obstacles and
tree canopies. It neither requests construction-grid routes nor bakes a full
three-dimensional voxel volume. Terrain, water surfaces, tree heights, fences
and completed aviary roofs remain geometry inputs. Birds inside a completed
aviary cannot fly through its roof or walls; birds already above it can pass
over the roof. Obstacles added during flight cause a safe stop and replanning.

Swoop hunters approach the prey's actual height and capture only on physical
contact. Depending on prey size, the carry chance and an available nest, they
carry prey home or land to eat at the kill site. Prey visibly follows the bird
while carried. Thunderbird retains lightning during its attack. Hunger is
relieved only after the actual attack and feeding sequence finishes.

On a creature asset, expand **Flight**:

| Controls | Purpose |
| --- | --- |
| Can Hover / Minimum Air Speed / Orbit Radius | Distinguish hovering flyers from birds that circle. |
| Minimum Cruise Height / Cruise Height / Height Variation / Maximum Height | Set the range of ordinary cruise targets and the permitted flight envelope. |
| Flight Speed / Pursuit Speed / Rise Speed / Descent Speed / Vertical Acceleration | Adjust horizontal and vertical movement. Turning and braking use **Locomotion > Flying**. |
| Swoop Hunting / Carry Prey Chance / Maximum Carry Volume | Choose attack behavior and whether prey is small enough to carry. Volume uses its body scale. |
| Builds Nest / Nest Search Radius / Nest Build Seconds / Nest Search Retry Seconds | Control automatic nest construction. |
| Tree Preference / Cliff Preference | Weight suitable tree and high-ground sites. |
| Carrying Speed Multiplier / Flight Energy Multiplier / Climbing Energy Multiplier | Balance transport speed and flight effort. |
| Navigation Detour Margin / Navigation Maximum Nodes | Bound the obstacle-detour search. |

Nest ownership, nest height, sleeping pose, flight velocity and unfinished
carried meals persist in saves. A dead carried creature is saved as a pending
meal rather than resurrected on load. Removing a nest's supporting tree
invalidates the nest. Legacy saves without these fields retain safe defaults.

Developer Mode shows the current three-dimensional route and predicted curve
using the same flight steering and obstacle checks as the mover.
`AerialMovementValidation.Start` and `AerialSaveValidation.Start` exercise the
native Unity movement and production serialization paths in the disposable
validation project. They do not modify designer scenes.

## Full-roster consistency checks

`PredatorFeedingValidation.Start` audits the imported roster and tests every
food-requiring predator against moving goats or fish, using shoreline approaches
for ambushers. All land/air hunters additionally pursue an autonomous fleeing
goat with two fixed random seeds. These checks isolate feeding from competing
needs; they verify a real kill and hunger relief rather than simply reaching
the prey's tile. They demonstrate that feeding is possible in the tested
conditions, not that every hunt must succeed in every enclosure.

`CreatureCareRosterValidation.Start` tests all imported species with their
appropriate shelter and water/food sources. It checks sleep recovery, leaving
shelter to hydrate, all herbivore profiles eating placed bushes, Hitotsume
feeding at a scarecrow, and the food-free Yurei/Fish School exceptions. It also
checks that carnivores recognize both visitors and staff as potential prey,
and that running the fixture does not change the original species assets.

Chupacabra and Oni now include **Staff** in their editable **Prey Tags**, like
the other carnivores. This changes prey eligibility; staff still need to be
visible and physically reachable. Piscivorous Aspidochelone remains fish-only.

## Swimming depth, underwater hunting and surfacing

Aquarium swimmers follow world-space XYZ destinations between the physical
bottom and their surface swimming pose. Cruising selects varying depths;
predators pursue the prey's actual depth. Sight and attacks account for vertical
distance, so swimming directly underneath an animal does not grant a hit.
Captured shoreline prey follows its captor below the aquarium surface while
the existing dragging/drowning sequence completes. Swamp diving remains a
shallow visual pose and does not create an underground water volume.

Underwater routes can pass above or below obstacles. Tank walls remain barriers
at every depth, including walls added after a route was planned. Amphibious
creatures can raise themselves at an open bank and transition to land. Whales
and fish cannot use that transition, and whales still cannot occupy swamp.
Staff keep their existing surface routes, gates, swimming research and ladders.

In each species asset, expand **Aquatic > Three-dimensional swimming**:

| Setting | Effect |
| --- | --- |
| Swim In Three Dimensions | Enable depth navigation in aquarium water. |
| Cruise Depth / Depth Variation | Metres below the ordinary surface pose and the variation used for cruise destinations. |
| Bottom Clearance | Additional distance between the bottom and the creature's ordinary body-height origin. |
| Rise Speed / Dive Speed / Vertical Acceleration | Limit vertical motion. **Locomotion > Swimming** controls acceleration, braking and nimbleness. |
| Continuous Swimming / Orbit Radius | Cruise in loops instead of stopping in open water. Enabled for Illhveli and fish schools. |
| Resting Speed Multiplier | Slow swimming rest for continuous swimmers; rest still replenishes energy. |
| Breathes Air / Breath Hold Seconds / Surface At Breath Fraction / Surface Seconds | Schedule a surfacing journey and time at the surface. Enabled for Illhveli and Aspidochelone; fish do not need air. |
| Navigation Detour Margin / Navigation Maximum Nodes | Bound obstacle-detour work. |

Surface breathing is a movement need; it adds no new suffocation damage rule.
The existing requirement for amphibians to reach dry land remains separate.
Short grapples and feeding finish before the next breathing journey begins.

Depth, swim velocity and remaining breath persist in saves. Older saves without
these fields retain their saved surface pose and use the new cruising rules
after loading. Developer Mode shows the current three-dimensional steering
curve using the same controller and obstacle sweeps as movement.

`SwimmingMovementValidation.StartWithSave` runs movement, obstacle, containment,
swamp, bank and all-aquatic-roster checks, followed by production save validation
and a full scene reload. Copy both `SwimmingMovementValidation.cs` and
`SwimmingSaveValidation.cs` into the disposable project's `Assets/Editor`.

## Blocked approaches and automatic recovery

An endpoint projected onto a nearby NavMesh polygon is no longer treated as
exact arrival unless the remaining physical segment is clear. The planner
includes that final segment, and its baked radius includes a small extra
clearance margin to compensate for voxel rounding at obstacle corners.
Bake height also covers the same spherical body clearance used by movement.

Active journeys are checked for progress in simulation time. A stalled creature
first requests a fresh route from its actual position. If the route still fails,
it turns and walks a short, collision-checked back-off, then retries the original
destination. A repeatedly blocked destination is temporarily ignored so the
creature can choose another food source, water approach or intention. Recovery
does not teleport the animal, cross barriers or grant fence damage. Normal
sleep, feeding, ambush waiting, explicit traversals and background NavMesh bakes
are excluded from the stuck timer. New threats can interrupt the back-off to
start fleeing. Moving-prey pursuits can continue while
genuinely moving even if the prey is keeping its distance.

**SimulationSettings > World-space creature navigation** exposes **Navigation
Clearance Padding**, **Navigation Stuck Seconds**, **Navigation Progress
Distance**, **Navigation Recovery Check Seconds**, **Navigation Backoff
Distance**, and **Navigation Blocked Goal Seconds**. Defaults are 0.1 m, 3 s,
0.15 m, 0.25 s, 2 m and 8 s respectively. Recovery state is temporary and is not
stored in saves.

`CreatureObstacleRecoveryValidation.Start` reproduces the blocked-endpoint
failure, tests dispenser-sized corner approaches with four creature sizes,
forces a stale route to exercise physical recovery, checks alternative food
selection under an overhang and verifies that deliberate rest and immediate
fear reactions are preserved. Its `StartWithRegressions` entry point also runs
the flight, swimming, full-roster care and production save fixtures.

## Local avoidance and visitor spacing

Creatures now anticipate nearby bodies and steer gently around them through
the existing momentum/turning kernel. This applies to ground movement, flight
and three-dimensional swimming. Body size and vertical separation matter;
animals at different depths or on different floors do not repel each other.
A hunter and its intended prey are exempt, so social separation does not
prevent attacks, pounces or capture. Stationary animals remain stationary;
moving animals go around them. Explicit traversals and recovery retain control.
Static geometry, fences and habitat constraints still validate every step.
Developer curve previews use the current avoidance steering as well.

Each creature profile exposes **Locomotion > Local avoidance > Avoidance**:
Enabled, Refresh Seconds, Range, Strength, Padding, Anticipation Seconds and
Candidate Budget. Range is a minimum; speed and body size extend the local
look-ahead. Refreshes are staggered to distribute work. This is local steering,
not a rigid-body crowd simulation or a replacement for route planning.

Visitors retain their existing construction-path graph and arrival caches.
**Resources/Visitors/DefaultVisitors > Movement and perception** now exposes
Walking Offset Tiles, Passing Lane Preference, Turning Degrees Per Second,
Path Edge Margin, Crowd Settling Speed, Crowd Settle Seconds, Crowded Arrival Distance,
Crowded Waypoint Patience, Crowd Progress Distance and Avoidance. Visitors prefer the right
side of travel, have stable varied tile destinations, and gently spread out
while waiting. A bounded swept-disc check reduces clipping between steering
refreshes. Both walking and settling remain within the current/next legal
route tile; avoidance cannot open a fence or invent a new route. Scripted
attraction entries, seats and tunnel/ladder transitions retain exact poses.
Visitor offset identity is saved; older saves receive it on restoration.
Groups can finish arriving near an occupied final slot instead of waiting
forever for its exact point. Ordinary public-path approaches to attractions use
avoidance; the final doorway approach returns control to the scripted entry.

Visitors track progress towards their current waypoint. If its preferred spot
stays occupied, they may finish that step from a safe position inside the correct
tile. Before reaching that tile, a stalled visitor commits to the opposite passing
side instead of endlessly circling the obstacle. Arrival includes a short settling
period to leave space at the tile edge; afterwards waiting visitors only separate
overlaps and stop pursuing occupied ideal spots. Path-edge clamping rechecks body
contact when it changes an avoidance slide. These rules keep the existing path
graph and never relocate visitors through staff, fences, or off the path.

Social interactions use exclusive, mutual pairs. Their world-space standing spots
leave both body radii plus **Behaviour > Social Body Gap** between them, and they
settle at **Social Position Speed** times walking speed. Walls and fences are checked
before reserving the spots; if one side is blocked, the partner with space can
make room instead. Both creatures face each other. Sleep, danger, feeding, sedation
or losing the partner can interrupt the interaction. Airborne birds and creatures
that must continuously swim keep moving instead of starting a standing interaction.

Staff use the same bounded crowd queries while retaining their staff-path graph.
They prefer separate passing lanes, can switch sides after a stall, and accept a
safe arrival position inside an ordinary destination tile. Research, repairs and
other jobs use that actual arrival position instead of requiring a return to its
occupied centre. Treatment uses a reserved position beside the patient. Gates,
ladders, tunnels and highwalks retain their precise traversal poses; staff wait
when a precise approach is occupied. Transport cages and portable tanks contribute
their measured size and driver platform to the crowd footprint as they assemble.

Select **Resources/Staff/DefaultStaff > Crowd Movement** to adjust avoidance,
walking offsets, path margin, arrival distance, stalled-waypoint patience, progress
distance and settling speed. These are separate from visitor tuning.

Drinking, plant feeding and keeper treatment share `InteractionSpots`, a session
service that reserves physical standing positions using each user's body radius
plus a gap. It checks reservations across resource types, so a keeper cannot book
the same position as a creature drinking beside the patient. Resource selection
still checks habitat/access at its geometry boundary; creature routes remain in
world space. The feeding reservation retains the source plant independently of
the creature's standing cell, including plants placed on construction vertices.

Select **Resources/Creatures/SimulationSettings > Shared Interaction Positions**
to adjust body gap, reservation lease time, candidate count, arrival distance,
moving-target tolerance and plant stand-off. A stable reservation renews with a
dictionary lookup. New or moved positions check other active reservations.
Interrupted or abandoned positions expire; invalid resources, death and cleared
keeper jobs release their positions. Food regrowth and finite trough stock keep
their existing consumption rules. Reservations are rebuilt after loading; they
do not add persistent actor identities or change creature capture provenance.

Both systems use reusable world-space spatial buckets, independent of the
construction grid, and hard limits on nearby-body checks. Queries and snapshot
refreshes reuse buffers after warm-up. Very crowded tiles have finite
space; gentle separation cannot create unlimited standing room.

To check visually, place several goats together, send creatures towards one
another, and watch visitors walking in both directions and gathering at an
exhibit. Check that they spread out without leaving paths, and that predators
can still catch prey. `CrowdAvoidanceValidation.Start` covers head-on routes,
height separation, hunting exemptions, single-tile path corners, waiting
crowds, imported settings, save identity and dense-query allocation budgets.

`StaffInteractionNativeChecks.Start` adds head-on staff traffic, a stationary
blocker, measured cart clearance, simultaneous drinking, shared regrowing plants,
keeper treatment, expired/dead-owner reservations and the production navigation
mesh. The production-mesh check yields Editor frames for asynchronous baking,
then checks staff-gate entry, finite water consumption and a single refill charge.
`CreatureTransportNativeChecks.Start` also checks cage/tank loading, unloading,
cross-pool travel, expedition deliveries, capture provenance and actual scene
save/load. These fixtures run only in the disposable `LocalCache` project.
`StartWithRegressions` also runs recovery, flight, swimming, predator feeding
and attraction passenger fixtures in the disposable validation project.

## Movement transition polish

Climbing, phasing and burrowing across fences now ease in and out rather than
starting/ending at a constant horizontal speed. Heading blends from the
creature's actual starting rotation. Climbing uses the current fence height,
plus the species' extra clearance, so a taller climbable fence receives an
appropriate arc. Permissions, failure attempts, energy costs and fence damage
rules are unchanged.

**Creature profile > Locomotion > Movement transitions** exposes:
- **Shoreline Blend Seconds**: visible body-height blend when an amphibian
  crosses a swamp/shallow-water boundary (default 0.3 s; zero disables it).
- **Fence Climb Clearance**: extra height above the fence (default 0.65 m).
- **Traversal Turn Fraction**: fraction of the crossing used to face towards
  it (default 0.3).

Shoreline blending affects the visible body only. The navigation/physics origin
continues to use a valid ground or water position. Repeated direction changes
blend from the remaining visible offset instead of accumulating height errors.
The short visual blend is transient and does not change saves or habitats.

**Creature profile > Flight > Landing Response** controls the final approach
rate (default 2 per second). Birds decelerate near touchdown and keep following
the final segment to the normal precise navigation tolerance. The previous
up-to-0.3-m landing snap is removed; takeoff continues using the existing
acceleration and geometry checks. Developer curve previews use the same final
approach and tolerance as the real motor.

**Resources/Staff/DefaultStaff > Travel** exposes Travel Acceleration, Travel
Braking, Turning Degrees Per Second, Ladder Acceleration, Ladder Braking and
Gate Speed Multiplier, alongside the existing walk/run/swim/ladder speeds.
Staff turn gradually, accelerate into ordinary travel and slow at gates and
final destinations. Their existing route graph remains in use.

Ladders now own an explicit source/destination until the physical crossing
finishes. A new destination is queued until the endpoint is reached. Cancelling
a job, losing workplace access, or invalidating the crossing makes the employee
retrace the already travelled segments to the original endpoint. It does not
teleport them back to a tile centre. Jobs resume after the transition releases
pose control; swimming research and gate access still govern new crossings.
Captured or removed staff release their ladder state to the owning system.

To inspect this pass, watch a bird land and take off, send an amphibian across
a swamp edge, observe a fence climb, and watch a trained keeper enter and leave
a tank. `MovementTransitionValidation.StartWithRegressions` checks transitions
plus the existing crowd, obstacle, flight, swimming, care, save, hunting and
attraction suites. `StartWithStaffRegressions` additionally exercises the
production swimming-training, fish-feeder-restocking and aquatic-relocation
workflow. Both entry points require the disposable validation project.

## Pre-merge performance pass

Creature and visitor threat queries now group actors by their shared species
profile, skip nonthreatening groups and avoid expensive visibility/reachability
checks for candidates that cannot win. Equal-distance choices keep original
spawn order. Spawn, departure and corpse cleanup maintain these indexes and
constant-time registration checks. Individual capture provenance is unchanged.
If future code changes an actor's species profile at runtime, update its
registration together with that change.

Periodic habitat checks and ordinary visitor decisions are staggered within
their existing configured intervals. Forced needs refreshes and immediate fear
responses are preserved. Aquatic shelter searches first check the current
valid, unreserved water cell, then skip candidates that cannot improve the
original nearest-site score. Shelter capacities and selection tie order remain
the same.

Native ground routes reuse a growing corner buffer rather than allocating a
new corner array on every request. Imported-model animation states use cached
hashes. Staff reuse exact reachability searches and retain a valid escape route
when its destination stays the same. **DefaultStaff > Travel > Reachability
Cache Entries** controls the bounded cache (default 16, range 1–64). Construction,
water and swimming/access changes invalidate it immediately, including queries
made before the next simulation tick. Returned search buffers remain owned by
the staff world and are consumed synchronously.

The [performance audit](../../../Tests/Performance/Baselines/2026-12-10-Navigation/README.md)
contains before/after timings, reference-equivalence tests, a long maze route,
750-actor stress testing, construction churn and production-save replay. These
are CPU simulation measurements; rendering/GPU and cold startup remain separate
budgets. The current 100-actor runtime limit is unchanged. The Editor's thread
allocation counter failed its support probe, so recorded zero-byte values must
not be interpreted as proof of zero allocations. Retained-heap and actor/navmesh
cleanup were checked separately.

## Automatic recovery from local obstructions

`Resources/Creatures/SimulationSettings` now exposes **Stuck actor recovery**
for creatures, visitors and staff. Defaults are four simulation seconds without
useful progress, three seconds of relaxed crowd collision, a six-second cooldown
and a maximum four-metre search for a way out of an overlapping prop. Progress
checks survive changes of destination and passing side, so repeatedly choosing
another approach does not indefinitely postpone recovery. Normal idle/working
poses, sedation and scripted transitions do not activate it. Pausing also pauses
these timers.

Humans temporarily ignore other actors and follow their existing authorized
route. Staff can also pass a prop or fence post encroaching on that corridor;
the route still checks every fence/gate crossing and ladder permission. Visitors
remain within their current path corridor. Normal avoidance resumes when the
short recovery ends or the actor stops travelling. This intentionally allows
brief visual overlap instead of making the player fire or relocate an actor.

Autonomous creatures retain world-space movement and physical containment.
If stuck inside an existing dispenser/prop, a bounded local search finds a clear
point outside the original overlap. The animal moves there continuously, then
replans towards its original destination. Only the original prop/footprint can
be ignored: new obstacles, fences, tank edges, water depth and ground slope are
still checked. Recovery cannot invent a route through a closed enclosure or put
an aquatic animal onto land. If no safe local exit exists, ordinary backoff and
unreachable-target handling remain responsible. Airborne creatures relax crowd
steering but retain their existing flight obstacle recovery.

`Tests/Creatures/Unity/ActorRecoveryNativeChecks.cs` contains native Play-mode
checks for timed recovery, stationary crowds, normal routes, closed fences,
aquatic feeder overlaps and resuming the original target. Its
`StartWithRegressions` entry also runs the staff interaction, crowd avoidance,
obstacle recovery and movement transition suites in the disposable validation
project.
