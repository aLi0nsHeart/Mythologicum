# Visitor navigation performance pass — 15 December 2026

Unity 6000.0.74f1, Intel Core i5-10600K. Raw timing distributions and marker
measurements are in `Before.json` and `After.json`. Both runs use the same
`NavigationStressValidation` fixture with profiler-marker recording enabled.

| Workload | Actors | Mean before → after | 95th percentile before → after |
| --- | ---: | ---: | ---: |
| Small | 86 | 1.91 → 1.50 ms | 5.23 → 2.40 ms |
| Busy | 318 | 10.17 → 8.37 ms | 21.79 → 16.62 ms |
| Crowded | 750 | 30.60 → 23.05 ms | 57.26 → 37.79 ms |
| Mixed flight/water with repeated fence edits | 316 | 15.10 → 12.49 ms | 30.76 → 19.48 ms |

The crowded workload's visitor CPU mean fell from 20.58 to 13.64 ms. This was the
largest measured subsystem in the baseline. The optimization reuses synchronous
BFS work buffers and lazily caches directed visitor connections until grid/fence
revisions change. Species AI, needs, movement speeds, path costs, visitor choice
scoring and decision intervals are unchanged.

Each workload uses a 64×64 map, 180 warm-up ticks and 600 measured 1/30-second
ticks, with player-loop updates between batches for asynchronous native routing.
Needs/threat/damage are held to retain populations; ordinary movement, decisions
and avoidance remain active. The mixed workload makes 15 physical fence edits.
Unity Random is seeded; visitor appearance/offset seeds remain stochastic.
These are a before/after comparison on this machine, not universal timing targets.

All workloads passed with exact initial/final populations, ongoing creature
movement, zero invalid positions, zero escaped bounds and zero leftover actors or
navigation types after cleanup. Native route surface counts remained bounded.
`Correctness.txt` records 7,769 exact search/visitor-choice comparisons and cleanup
checks against reference algorithms. Dynamic edits include gates, staff-only
paths, slopes, physical obstructions, tank water and both types of elevated or
submerged passage, including directed exits after closure.
`InfrastructureRegression.txt` records another 169 production park workflow,
staff access, highwalk, transport and save/load checks. There were 7,938 checks
across the two correctness suites, in addition to the four stress workloads.

GPU/rendering, full UI, imported art, autosave and ordinary frame scheduling are
outside the timing scope. No whole-game FPS improvement is claimed. The native
per-thread allocation counter failed its calibration probe; allocation figures
must be treated as unavailable. Heap/collection and cleanup observations remain
available in the JSON.

## Reproduce

Use the disposable Unity project described in `Tests/README.md`. Copy
`VisitorNavigationPerformanceValidation.cs` and `VisitorPerformanceNativeChecks.cs`
from `Tests/Performance/Unity` into its `Assets/Editor` folder. Run
`-executeMethod VisitorNavigationPerformanceValidation.Run`; it exits the Editor
and writes `VisitorNavigationPerformanceResults.txt`.

For timing, copy the updated `NavigationStressValidation.cs` and run
`-executeMethod NavigationStressValidation.Start`. Set
`MYTHOLOGICUM_NAV_STRESS_TAG` to a report tag and `MYTHOLOGICUM_NAV_MARKERS=1` for the
same diagnostic setup as this comparison. Reports are written under
`LocalCache/NavigationStress` in that disposable project. The fixture's staff
restore call now supplies the current mercenary-type parameter explicitly.
