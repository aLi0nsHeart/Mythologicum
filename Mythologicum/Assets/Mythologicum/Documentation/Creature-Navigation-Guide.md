# Creature navigation: world-space foundation

Autonomous creatures now request routes between **world positions in metres**.
The construction grid is still used to author terrain, buildings, fences,
resource anchors and enclosure/habitat measurements. It does not generate
autonomous creature movement routes.

## Responsibilities

| Part | Responsibility |
| --- | --- |
| Creature behaviour | Chooses food, shelter, prey, fear responses and escape intentions. |
| `CreatureMotion.cs` | World-space destinations, waypoints, passage permissions and movement state. Defines `ICreaturePathfinder`. |
| `CreatureNavigationGeometry.cs` | Adapts authored terrain and physical obstacles into world geometry. Construction coordinates stay at this boundary. |
| `CreatureNavMeshPathfinder.cs` | Runtime NavMesh routing, shared navigation surfaces, background rebuilds and explicit fence passage links. |
| `CreatureWorld.Movement.cs` | Connects decisions to the navigator, anticipates route corners, brakes for interactions and validates physical movement. |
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
- Ground, amphibious, water and air have separate navigation surfaces.
  Swimming retains the current depth policy; flying retains its current height
  and roof limits. True volumetric diving and surfacing belong to phase three.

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
phase-two work. Three-dimensional flight is implemented below. Phase three
still adds three-dimensional swimming, diving towards prey and surfacing.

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

Nökk prefers reachable reed cover over an open bank, including reeds placed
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
