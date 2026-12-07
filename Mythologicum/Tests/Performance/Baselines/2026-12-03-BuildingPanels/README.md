# Building-panel live blur

This implementation has been superseded by the
[shared scene/HUD blur](../2026-12-07-SharedBlur/README.md), which also replaces
the database and expedition capture loops. The notes below describe the earlier
building-only implementation.

The actual designer Editor capture (`EditorAblation.json`) showed median frame
times of 5.45 ms with the full panel, 5.80 ms with its backdrop disabled, and
6.18 ms with the full panel and fixed camera. These are sequential stages with
live simulation, not a controlled FPS benchmark. There was no persistent engine
frame-rate collapse in that trace. The visible park *was* frozen or updated at
only 5 Hz because the full-screen backdrop was a photograph. Caching that
photograph did not fix the visible motion.

Buildings now use a two-pass Gaussian on the existing camera colour every frame.
The HUD remains sharp; camera, simulation and panel controls stay live. No extra
world render or screenshot/canvas conversion is required. The temporary renderer
feature is installed in memory and removed on teardown; renderer asset files
are not changed.

Run `BuildingPanelPerformanceValidation.Start` (Render Graph) or
`BuildingPanelPerformanceValidation.StartCompatibility` in the disposable Unity
project. Both verify 12 requested scene renders receive 12 live blur passes and
exactly 12 camera renders. A coloured object moves with the camera stationary;
GPU readback checks its old position actually changes. Closing disables blur,
and destroying the component restores the original renderer feature counts.
Saved timings are CPU submissions, **not player FPS or GPU completion times**.

Both rendering paths passed, including moving-object pixels and no blur after
closing. Compatibility mode also checked restoration of renderer feature counts
on teardown. The existing amenity suite passed all 797 checks; Editor/player
developer-mode checks and compilation of the full player runtime passed too.

The older `Before.json` and `After.json` below document the superseded snapshot
cache experiment. It reduced callback work but froze the visible background;
it must not be interpreted as a successful gameplay performance fix.

| Work | Before | After |
| --- | ---: | ---: |
| Background request median | 4.6921 ms | 0.0307 ms |
| Background request maximum (12 samples) | 9.1435 ms | 0.3566 ms |
| Extra camera renders for 12 stationary requests | 12 | 0 |
| Normal building-panel refresh | 0.013135 ms | 0.013621 ms |

Database and pause menus retain their existing capture policy.
