# Navigation branch: pre-merge audit, 10 December 2026

Unity 6000.0.74f1. See `Comparison.json`, `Stress-Before.json` and
`Stress-After.json` for hardware, populations and complete CPU timing statistics.
Measurements come from this Editor/hardware; they are not game FPS guarantees.

Each stress workload uses a 64 by 64 map, 180 warm-up ticks and 600 measured
ticks at 1/30 simulation second. The fixture yields rendered frames between
batches so native asynchronous navigation actually completes. It uses real
movement, avoidance and visitor/staff controllers with procedural models.
Needs/threat/damage are held to preserve populations. Unity Random is seeded;
visitor appearance/offset seeds remain stochastic. Rendering, GPU, full UI,
imported art, autosave and terrain rendering are outside these CPU timings.

| Workload | Actors | Median before → after | 95th percentile before → after | Mean before → after |
| --- | ---: | ---: | ---: | ---: |
| Small: 30 creatures, 50 visitors, 6 staff | 86 | 0.98 → 1.01 ms | 9.99 → 6.75 ms | 2.43 → 2.05 ms |
| Busy: 120 creatures, 180 visitors, 18 staff | 318 | 11.20 → 9.65 ms | 24.41 → 17.44 ms | 11.38 → 8.98 ms |
| Crowded: 240 creatures, 480 visitors, 30 staff | 750 | 34.50 → 24.17 ms | 65.26 → 40.59 ms | 37.57 → 25.43 ms |
| Mixed flight/water with repeated construction | 316 | 7.94 → 9.24 ms | 229.81 → 28.11 ms | 26.35 → 13.55 ms |

The mixed case contains 32 ground creatures, 48 flyers, 64 swimmers (including
whales), 160 visitors and 12 staff. It makes 15 physical fence edits during the
measured interval. Staggering periodic work distributes its cost: the median
can rise while the mean and large spikes fall substantially.

All workloads preserved their exact actor counts, showed ongoing creature
movement and had zero invalid positions or out-of-map samples. Native ground
navigation profiles remained bounded (one or two profiles in these cases).
After disposal, there were zero leftover actors or navigation settings. Managed
heap after forced cleanup stayed around 477 MB across all four cases, without
an accumulating trend; this includes the Editor and main-menu baseline.

The per-thread allocation counter in this Unity Editor failed a known-allocation
probe. Its reported zero-byte values must be treated as unavailable. Heap,
collection counts and object/navigation cleanup were measured separately.
Reusable corner arrays and cached animation hashes remove known source-level
allocation sites, but this report does not claim zero total allocations.

## Production saved-park replay

The same copied 72 by 72 park restored exactly 9 creatures, 29 visitors and
2 staff through the production loader and ran for 1,800 ticks (60 simulation
seconds), using its imported models and normal report/UI refresh methods.
The original save is not included or modified. Rendering, GPU, scheduling,
input and autosave remain outside the timed sections.

- Full-run median: 2.340 → 2.068 ms; 95th percentile: 4.702 → 4.474 ms.
- After excluding the first 120 ticks: median 2.321 → 2.048 ms;
  95th percentile 3.585 → 3.423 ms.
- Cold first-tick work remains around 106–109 ms. It is included in full-run
  maximum values, rather than concealed by the warm statistics.
- An intermediate run exposed frequent keeper flee searches. After the staff
  cache/route fix, staff p99 returned from 17.575 ms in that run to 0.189 ms.
  This is diagnostic evidence, not an isolated microbenchmark: ordinary
  gameplay continues, visitors can depart, and staff can be killed.
- Starting populations match in both runs. Ending populations differ through
  normal gameplay (before: 9/26/2; after: 9/26/1). See the machine-readable
  comparison rather than interpreting these as identical simulation traces.

## Changes and validation

- Threat queries skip whole harmless species groups and reject candidates that
  cannot beat the current result. Exact distance ties retain original spawn
  order. Membership checks use a set rather than scanning the actor list.
- Habitat and ordinary visitor decisions are distributed across their existing
  maximum check intervals. Immediate danger and explicit refreshes remain active.
- Aquatic shelter searches check the current valid unreserved tile first and
  test reservation capacity only for candidates that can improve the result.
- Native NavMesh corners reuse a growing buffer. A 40-wall winding maze verifies
  routes exceeding 32 corners retain their real destination.
- Imported actor animation names use precomputed hashes.
- Exact staff reachability results use a bounded cache with original BFS order.
  Construction, water and access changes invalidate it. Already-fleeing staff
  keep their valid route when the escape destination stays the same.

`NavigationOptimizationValidation.StartWithRegressions` passed 258 decision,
lifecycle, cache, cadence and long-route checks against exhaustive/reference
algorithms, then the transition, crowd, recovery, flight, swimming, full-roster
care, feeding, production-save and attraction suites. The production keeper
swimming-training/restocking/aquatic-transport workflow also passed afterwards.
Player runtime compilation and the relevant pure navigation/cache checks pass.

`NavigationStressValidation.Start` repeats the four workloads inside the
disposable validation project. `MYTHOLOGICUM_NAV_STRESS_TAG` names the report;
`MYTHOLOGICUM_NAV_MARKERS=1` enables optional existing profiler-marker recording
for diagnosis. The before/after timing table uses runs without those recorders.

## Merge assessment

No correctness or cleanup blocker was found for the existing 100-actor runtime
limit. The stress fixture temporarily raises its own limit; shipping balance
assets are unchanged. The 750-actor case remains expensive, and cold loading or
large edits can still cause outliers. Larger production populations need more
visitor/path-query work and a separate rendering/GPU budget. This audit supports
merging the navigation work at its current limit, not raising that limit.
