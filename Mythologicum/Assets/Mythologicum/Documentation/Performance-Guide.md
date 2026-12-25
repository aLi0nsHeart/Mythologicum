# Performance

## Terrain brush updates

Sculpting recalculates slopes only for cells sharing an edited height point.
The physical ground, biome surface and build grid refresh the affected 16 × 16
chunks. Grid lines and scenery include a one-cell margin to catch objects that
straddle a boundary. Painting updates ground cover and biome weights locally.
Loading, undo, tank floor changes and missed revisions retain a full refresh
where necessary. Continuous sculpting samples at 60 ms intervals and painting
at 33 ms intervals, subject to frame rate. A drag remains one undo action.

`Tests/Performance/Unity/TerrainBrushPerformanceValidation.cs` measures the
edit, attachment refresh and ground cover work in Unity Play mode. The comparison
uses the same 72 × 72 city park, a two-cell radius, two warm-up applications and
12 measured applications per tool, alternating between a chunk interior and
a four-way seam.

| Mean CPU time per application | Before | After |
| --- | ---: | ---: |
| Raise and lower | 104.80 ms | 7.97 ms |
| Paint thicket and dirt | 8.26 ms | 1.90 ms |

These Editor timings exclude frame rendering, unrelated simulation work and
the undo snapshots at the start and end of a drag. The fixture also checks
collider heights, unchanged distant chunks, two edits before a refresh, and
restoring the original heights with a single undo.

## Visitor navigation workspace and connection reuse

Visitor decisions share one reusable ordered-BFS workspace instead of creating a
queue, visited hash set and temporary reachable-path list for every guest. The
public `VisitorNavigation.Reachable` API still returns an owned list; only the
synchronous visitor decision loop reuses its scratch result.

The production visitor navigator opts into lazy outgoing-connection caches for
public paths and panic ground travel separately. Grid/fence revisions invalidate
them, including reported physical obstacles, terrain, biomes, water, path types,
gates, tunnels and highwalks. Connections are directed: passengers can still leave
a closed tunnel/highwalk without permitting new visitors to enter it. Arbitrary
clearance predicates remain uncached by default. An opted-in external caller must
report physical edits through `grid.NotifyPhysicalChange()` or call
`VisitorNavigation.Invalidate()`.

This changes search work, not decisions, intervals, A* costs or tie-breaking.
Creatures retain their independent world-space navigation. Persistent workspace
storage is shared per visitor navigator, not per visitor: 8 bytes per map cell for
the integer queue/visit stamps, plus up to 2 bytes per cell for lazy connection
caches and the reusable reachable-list capacity. No individual full-map route
cache is retained for each guest.

The 15 December 2026 comparison in
`Tests/Performance/Baselines/2026-12-15-VisitorNavigation` ran the same four native
stress workloads before and after the change. Mean simulation CPU times fell by
17–25%; 95th-percentile times fell by 24–54%. The crowded 750-actor case went from
30.60 to 23.05 ms mean and 57.26 to 37.79 ms at the 95th percentile. All workloads
retained their exact populations, ongoing creature movement and zero invalid
positions, out-of-map samples, leftover actors or navigation settings.

These are Editor CPU simulation measurements with procedural actors. Rendering,
GPU, complete UI, imported art and autosaves are excluded; they are not game FPS
claims. Existing profiler-marker recording was enabled in both comparison runs.
The allocation counter was unavailable, so no numerical allocation reduction is
claimed. Source-level reusable buffers remove the identified repeated collection
creation without claiming that the whole simulation allocates nothing.

`Tests/Performance/Unity/VisitorNavigationPerformanceValidation.cs` compares exact
ordered BFS results and weighted A* routes against uncached/reference searches,
including construction changes, slopes, staff-only paths, gates, aquarium water,
highwalk/tunnel additions, closures and demolition, mutable physical clearance,
mixed travel modes, visit-stamp rollover and owned-result lifetime. It also runs
the existing exhaustive visitor viewing-choice checks.

## Live UI adjustments and periodic scans

Saved geometry and typography exceptions retain their normal hierarchy suffix,
screen scope and last-matching-rule priority. Their path keys are normalized only
when edited. Matching compares the relevant end of the hierarchy directly instead
of constructing a complete hierarchy path for every rule and every control.
Layout discovery also reads each control's name once across all candidate rules.
No persistent target/hierarchy cache is used, so renaming, reparenting, enabling or
editing a rule still takes effect during play.

A December 11, 2026 Editor comparison on a copied 50-by-50 park with 1,512 UI
rectangles and 16 saved geometry exceptions measured the periodic UI scan at
78.0 ms median before this change and 7.5 ms afterwards. The scan runs every
0.2 real seconds, including when information panels are closed. Matching alone
fell from 72.6 ms to 3.1 ms. Weather appearances and all designer exceptions were
retained. These are isolated callback timings, not a claim about whole-game FPS;
the benchmark also exercises sunny, rainy and foggy rendering separately.

`Tests/Performance/Unity/BranchPerformanceValidation.cs` captures the callback
and synchronized rendering comparisons in a disposable project. Supply a copied
save as `LocalCache/BranchPerformance/Park.json`; reports stay in that disposable
project. `Tests/UI/Unity/UIOverrideMatchingValidation.cs` checks the matching
against the previous implementation and exercises live geometry/text editing.

The first optimization pass shares visitor exhibit visibility checks during each
simulation tick, uses indexed grid occupancy and revision-checked terrain centre
heights, and removes allocating search-frontier nodes and BFS neighbour iterators.
Routes retain their original costs, priorities and tie order. Creature decisions,
movement timing and the reported back-and-forth behaviour have not been redesigned.

UI maintenance styles visible graphics during ordinary frames and refreshes layout
and scroll components once in hierarchy order. Explicit refresh still includes
hidden menus for localization and designer edits. Most ordinary UI rectangles no
longer require individual layout update components. Creature placeholder animation
also reuses its material-property storage and dispenser bookkeeping buffers.

## Smoother visitor arrivals

Imported visitor models and animation resources are prepared one model per frame
behind the loading screen. Temporary models are removed before gameplay and never
become visitors or affect admissions. Ordinary arrivals still receive fresh actor
state and the correct adult/child model; models are not pooled between visitors.
This preparation reduces first-use work without promising that every graphics
driver or shader variant has been warmed.

The entrance's connected public paths are prepared incrementally and shared by
new arrivals. This preserves the original BFS order and exhibit-choice ties.
Grid, terrain, physical-obstacle and fence revisions restart preparation. A new
visitor can wait briefly at the entrance until the complete result is ready;
escape responses and leaving the park never wait for this preparation. Existing
visitors elsewhere continue to use their individual navigation searches.

Arrivals also reuse the scheduled exhibition/reputation snapshot instead of
forcing another recount. Its default interval remains 5 simulation seconds;
construction changes invalidate it immediately. Current admission prices and
visitor reputation feedback still apply normally.

Select `Resources/Visitors/DefaultVisitors.asset`, or open **Mythologicum >
Gameplay > Balancing Tools > Visitors**. Under **Simulation Updates**:

- **Prewarm Visitor Models** (`prewarmVisitorModels`, default on) moves model
  preparation into loading. Turning it off shortens preparation but can restore
  first-use work during gameplay.
- **Arrival Path Cells Per Frame** (`arrivalPathCellsPerFrame`, default 256)
  limits entrance-search work per simulation update. Lower it if preparation
  frames are expensive; raise it if arrivals wait too long after major path
  changes. It changes preparation time, not which paths visitors can reach.
- **Reputation Refresh Seconds** (default 5) controls the scheduled exhibition
  recount. Increase it for fewer recounts, at the cost of slower updates when
  creatures move into or out of view.

## Staff queries and status formatting

Staff ranged-approach queries now reject candidates that cannot improve the
existing score before testing sight or clear shots. The original BFS order and
strictly better-score rule remain unchanged. Synchronous staff searches share
one set of map-sized scratch buffers instead of allocating new lists, queues and
sets for every query; the public navigation API still returns an owned list.

Civilian staff reuse strict-ground component membership for danger checks. This
cache is invalidated by the existing grid/fence revision checks and continues to
treat intact fences and closed staff gates as containment. Actual work routes
still permit authorized staff gates. No per-worker map-sized caches were added.

Travelling employees also retain a valid observation or firing approach instead
of searching the entire map every frame. Current visibility and firing safety
are still checked every frame. Moving targets, obstructions and construction
changes can invalidate an approach; unsuccessful searches retry at the existing
staff decision interval. Repair jobs retain their reachable fence side.

Unused visitor/staff status formatting left over from the removed floating labels
has been removed. Selected-object panels continue to read their live localized
status messages, so changing language and opening those panels still work.

## Recurring creature search spikes

A hungry predator looking for prey behind an impassable fence previously flooded
the far side of every fence segment separately. Long stretches of the same
enclosure could therefore trigger dozens of identical map searches in a single
decision. Far-side connectivity now shares the existing cache for the creature's
current fence abilities. Building, physical-obstacle, fence, biome, water and
terrain changes invalidate that connectivity normally.

Route planning also skips ordinary walking searches when existing connectivity
already proves the destination is disconnected. It still considers permitted
climbing, phasing, breaking and burrowing routes. Local habitat and meadow
measurements scan nearby cells and test their reachability; whole reachable area
still supplies space requirements. Shelter reservation checks run only for cells
that actually contain a suitable shelter. Species settings and decision timers
are unchanged.

In a 20 November 2026 CPU replay of a 72-by-72 saved park with nine creatures,
including two hungry Chupacabras, 92 updates after the first update exceeded
50 ms during 60 simulation seconds. After the fix there were none. The 95th
percentile fell from 235.5 ms to 1.6 ms, and the slowest update after the first
fell from 427.1 ms to 11.8 ms. A second save with two Wolpertingers was already
smooth and remained so. These measure simulation and reports, not rendered FPS;
initial loading/JIT work, graphics and autosave have different costs. Ordinary
visitor arrivals remain stochastic. See the comparison data in
`Tests/Performance/Baselines/2026-11-20-SavedParks/Comparison.json`.

## Measuring your park

Use Unity's CPU Profiler while playing a representative park. The following
samples separate the main runtime costs:

- `Mythologicum.Creatures`
- `Mythologicum.Visitors`
- `Mythologicum.Staff`
- `Mythologicum.InterfaceReports`
- `Mythologicum.InterfaceMaintenance`

For creature search spikes, inspect these nested samples:

- `Mythologicum.CreatureRegionSearch`
- `Mythologicum.CreatureBlockedFenceSearch`
- `Mythologicum.CreatureRouteSearch`
- `Mythologicum.CreatureNeeds`

For an arrival hitch, compare these more specific samples:

- `Mythologicum.VisitorArrival`: admission and creation of one new visitor.
- `Mythologicum.VisitorModelPreparation`: loading-time model/avatar preparation.
- `Mythologicum.ArrivalPathPreparation`: the current frame's entrance-search work.
- `Mythologicum.VisitorDecision`: an individual visitor's service/exhibit decision.
- `Mythologicum.ExhibitRecount`: the scheduled or explicitly requested exhibition
  visibility/reputation recount.

Test the same save, camera position, simulation speed and graphics settings before
and after a change. Check both ordinary frames and occasional long frames. A
standalone development build is useful for assessing the actual player workload;
the Editor and its tools add their own costs.

**Mythologicum > Gameplay > Run large park benchmark** measures creature, visitor
and staff simulation on repeatable populations and writes JSON/CSV to
`LocalCache/Performance`. The benchmark uses placeholder actors on flat ground.
It excludes rendering, imported models, terrain art, reports, combat effects and
construction invalidation; it does not predict game FPS. Run it outside Play mode.

The native UI benchmark in `Tests/Performance/Unity` separately measures generated
UI maintenance with closed and open construction menus. See `Tests/README.md` for
the disposable-project setup. It excludes rendering, canvas rebuilding, input and
dynamic report generation.

## Interpreting memory measurements

The benchmark calibrates the per-thread allocation counter using a known
allocation. This Unity Editor's native runtime does not expose a working counter.
When `allocationCounterAvailable` is false, ignore allocation totals; the CSV
leaves them blank and the UI report uses `-1`. Zero from an unsupported counter
does not mean no garbage was generated. The bundled Mono model checks separately
compare allocation counts against the original search implementations.

The grid caches use storage proportional to map area: approximately 4 bytes per
cell for occupancy, plus 8 bytes per cell when terrain centre heights are cached.
Terrain edits, foundations, regeneration and loading invalidate those heights.
Visitor geometry is refreshed every tick and its lists are reused.
The entrance search reserves one reusable path list, queue and visited set sized
to the map. It does not keep a separate map-sized arrival cache per visitor.

Measured comparisons and their workload limits are recorded in
`Tests/Performance/Baselines/2026-11-13/README.md`. Remaining CPU spikes, rendering
and larger real parks should guide subsequent optimization. No additional Unity
Store package is required for this pass.
