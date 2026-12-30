# Weather visuals

Gameplay automatically creates the weather rig at runtime. No scene edits or manual setup are needed.
The saved `ParkWeather` forecast remains the only weather clock; the imported pack's independent `WeatherCycle` is not used.

## Graphics options

Choose **Options → Graphics** from the main menu or pause menu and click
**Apply** to save changes on this computer. Both quality presets support
the following controls.

- **Cartoon Shader** combines Flat Kit cel shading and ink outlines. It is
  on by default. Switch it off for the original park lighting.
- **Anti-aliasing** offers Off, FXAA and SMAA at Low, Medium or High.
  SMAA High preserves the game's original gameplay camera setting.
- **VSync** synchronizes presentation with the display refresh rate on
  supported platforms. It is off by default.

Tune `Assets/Mythologicum/Materials/FlatKit/ParkIllustration.mat` in the
Inspector while looking at the park in Game view. **Sunlit tint** and
**Shaded tint** colour the two sides of the cel transition. **Shadow
coverage** shifts that transition and **Edge softness** softens it.
**Ink** alpha controls line strength. Raise **Minimum depth step** to
suppress lines around small foliage. Keep **Full ink depth step** higher
than the minimum. The fade distances are in world units from the camera.

Both URP renderers run one full-screen pass on the gameplay camera before
transparent objects when Cartoon Shader is enabled. The terrain colour and
depth-normal passes share the same blended cliff rim normals so obscured
rock faces cannot draw ink lines across the plateau.
Weather still drives the light direction and colour.
Portrait cameras and UI keep their own rendering.

## Designer settings

Select `Assets/Mythologicum/Resources/Weather/WeatherVisuals.asset`:

- **Sunny / Rainy / Dry / Foggy** reference the four editable appearance presets in the same folder. Select a preset to adjust sunlight, ambient light, sky tint and exposure, rain and wind. White sky tint and exposure 1 preserve the artwork. The park disables global fog and uses local city smog.
- **Transition Seconds** is the blend duration in simulation seconds (12 by default). Pausing stops the blend and rain animation; faster game speeds advance them.
- **Dry Elevation Offset** lowers the sun relative to the scene's authored light. The default -20 degrees and orange light accompany Daybreak. Other weather restores the authored sun angle.
- **Rain Density / Rain Drop Width / Minimum and Maximum Rain Screen Size** control the budget and readability of the rain. The maximum size prevents nearby drops from filling the screen while zooming.
- **Sky Material** points to `WeatherSky.mat`. Sunny uses Midday, Rainy uses Midnight, Dry uses Daybreak and Foggy (Misty) uses Sunset. The GameScene preview uses Midday. Rotation turns all four skies together.
- **Rig** points to `WeatherRig.prefab`. Open it to adjust the imported Rain Module's emission rate, spawn height and radius. Its Rain anchor reference follows the camera's ground focus at runtime, including the water-surface camera elevation, rather than moving the emitter high above the camera.

The sky blends continuously between cubemaps, even if a transition is interrupted. Only active cubemap contributions are sampled. Sun, sky, fog and rain use the same appearance target. The original source presets and sky materials are never changed during gameplay; each park owns a runtime sky instance, released when leaving the scene. The main menu keeps its own environment.

Rain is a bounded world-space particle effect around the camera focus (2,400 particles with default density). It does not instantiate rain over the entire map, rebuild navigation, update global illumination every frame or perform per-drop physics raycasts. It fades out through the particles' normal lifetimes. All gameplay need, perception and mood effects still use `Resources/Management/DefaultWeather.asset`.

Audio, snow and lightning modules are intentionally not attached. Weather audio can be added during the sound-effects phase.

## Imported dependencies

The integration uses URP Dynamic Weather System's `WeatherManager`, `WeatherStateData`, `LightModule`, `FogModule` and `RainModule`, with a Mythologicum sky module for four-way cubemap blending. The sky artwork comes from Farland Skies - Cloudy Crown. Runtime sky textures are self-contained in `Assets/Mythologicum/Textures/Environment/FarlandSkies`.

To rebuild a Cloudy Crown cubemap, pack the six original 2048-pixel square faces in a single horizontal strip in this order — Left, Right, Up, Down, Front, Back. Copy at pixel size, ignoring image DPI. Import as an sRGB Cube with automatic layout, seamless mipmaps and a 1024-pixel face limit. The resulting cubemaps are ready at load time. The city smog samples the same skies with the same weather weights, tint and exposure.

Graphics Settings uses Custom fog shader retention with the existing Linear, Exponential and Exponential Squared modes all retained. Automatic scene-only stripping removed the Exponential Squared variant because the authored scenes start with Linear fog; the weather pack changes modes at runtime. A standalone player check verifies that fog remains visible after building.

## Quick play check

1. Before Play mode, temporarily reduce **Interval Seconds** in `Resources/Management/DefaultWeather.asset` to 20 and reduce the visual transition to 3 seconds.
2. Observe the HUD weather name and watch the park change sky, light and fog. Rain should remain visible while panning and zooming.
3. Pause halfway through a transition and verify lighting and raindrops stop moving; resume to continue.
4. Save during Rainy or Foggy, reload and verify the corresponding appearance is present immediately.
5. Return to the main menu, then start/load another park and check that no old rain or sky remains.
6. Restore 600-second weather periods and 12-second visual transitions after testing.

Native validation: `Tests/Management/Unity/WeatherVisualValidation.cs` in the disposable Unity validation project. It checks all four rendered looks, visible rain pixels, particle budgets, interrupted blends, pause, save/load, source-asset preservation and scene cleanup.

Integration validation passed 60 native Editor assertions and eight assertions in an actual Windows player. The player test uses `WeatherVisualPlayerBuild.cs` and `WeatherVisualPlayerSmoke.cs` in the disposable project only; it checks the real built sky/rain shaders and compares rendered fog on/off after shader stripping. These test behaviours are not included in the game's Assets.
