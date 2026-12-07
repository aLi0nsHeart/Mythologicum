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
| `CreatureWorld.Movement.cs` | Connects decisions to the navigator and follows its world-space route. This is the integration point for the next walking-design phase. |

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

## Next phases

The designer has a specific idea for natural-looking path walking, to be
discussed in phase two. Smooth turns, gait/steering and local avoidance are
reserved for that phase, together with the entrance/gate/ladder overhaul.
Phase three adds three-dimensional swimming, diving towards prey and surfacing.
