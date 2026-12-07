# Shared UI background blur

The database and expedition screens previously called a separate camera render
every 0.2 seconds, changing the HUD canvas mode and forcing its layout twice
per capture. Building popups already used the camera colour, but their vertical
Gaussian still ran over the full-resolution image.

All of these screens now share one temporary renderer feature. Both Gaussian
passes run at half resolution, capped by the existing maximum backdrop height.
Render Graph hands this result to URP's existing final display blit, avoiding
an additional full-screen copy. Compatibility mode uses a single-sample
full-resolution composite to finish the effect. The Gaussian
radius scales with resolution and UI scale. The park and HUD remain live.

While a screen is open, its original gameplay canvas renders into the existing
camera and its controls use a separate sharp overlay. Routing changes on window
transitions; it does not recapture the scene, force layout every frame, or move
panels repeatedly. Nested screens share one convolution. Closing restores the
original parent, sibling position and canvas settings. Renderer features and
textures are released when the final live window closes. No renderer/scene asset
is saved or replaced.

Pause still takes one frozen scene capture, which Options and Save reuse.
Snapshot creation temporarily suspends the live effect so it does not blur
an already blurred image. Main-menu photographs retain their existing cached
Gaussian textures; pan/zoom and fading do not invalidate those textures.
The obsolete database/expedition capture interval remains serialized for
compatibility but is hidden in the Inspector.

## Validation

Use the fixtures only in a disposable Unity project:

- `SharedBackdropValidation.Start` and `.StartCompatibility`: 136 checks in
  each URP path. Real Management, Encyclopedia, Research, Letters and Expedition
  screens are opened/closed twice. Twelve requested frames produce exactly
  twelve scene renders and blur executions per screen. GPU pixel readback
  verifies live HUD changes with a stationary camera. Also checks nested
  windows, hierarchy/canvas restoration, feature cleanup, true Gaussian kernels
  and reuse/release of Pause/Options/Save textures.
  `.StartBoth` checks both rendering modes in one run.
- `BuildingPanelPerformanceValidation.Start`: real building controls, twelve
  scene renders/twelve live blur frames, visibly moving world geometry and
  feature cleanup.
- Editor and player developer-mode checks pass; the full player runtime compiles
  without UnityEditor.

`Before.json` and `After.json` record whole-camera batch-mode measurements.
Submission timings are not GPU timings. The added synchronized timings include
the entire camera render and blocking readback, not just blur. Samples are noisy
and the 4K after sample was slower; these runs do **not** establish an overall
FPS improvement in a busy player save.

`BackdropKernelBenchmark.Start` compares the previous and optimized
Render Graph commands (including the common final display blit) in the same
process, alternating batches and waiting for GPU completion. It isolates the
shader work from the park and UI workload; its results are also not player FPS.
`Kernel.json` recorded lower optimized cost at all three tested resolutions
on the local RTX 3060 Ti. Driver/synchronization effects make these absolute
numbers unsuitable as predictions of the player's frame rate.
