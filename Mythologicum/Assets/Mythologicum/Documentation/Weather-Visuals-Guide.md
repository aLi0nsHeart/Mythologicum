# Weather visuals

Gameplay automatically creates the weather rig at runtime. No scene edits or manual setup are needed.
The saved `ParkWeather` forecast remains the only weather clock; the imported pack's independent `WeatherCycle` is not used.

## Designer settings

Select `Assets/Mythologicum/Resources/Weather/WeatherVisuals.asset`:

- **Sunny / Rainy / Dry / Foggy** reference the four editable appearance presets in the same folder. Select a preset to adjust sunlight colour/intensity, ambient light, fog colour/density, sky tint/exposure, rain intensity/colour/speed and light wind tilt.
- **Transition Seconds** is the blend duration in simulation seconds (12 by default). Pausing stops the blend and rain animation; faster game speeds advance them.
- **Dry Elevation Offset** lowers the sun relative to the scene's authored light. The default -20 degrees, orange light and warm sky produce a summer-evening look. Other weather restores the authored sun angle.
- **Rain Density / Rain Drop Width / Minimum and Maximum Rain Screen Size** control the budget and readability of the rain. The maximum size prevents nearby drops from filling the screen while zooming.
- **Sky Material** points to `WeatherSky.mat`. Its four cubemap slots use the imported skybox DEMO skies: 20 (Sunny), 18 (Rainy), 4 (Dry) and 19 (Foggy). Replace any slot to change that weather's sky. Rotation turns the sky artwork.
- **Rig** points to `WeatherRig.prefab`. Open it to adjust the imported Rain Module's emission rate, spawn height and radius. Its Rain anchor reference follows the camera's ground focus at runtime, including the water-surface camera elevation, rather than moving the emitter high above the camera.

The sky blends continuously between cubemaps, even if a transition is interrupted. Only active cubemap contributions are sampled. Sun, sky, fog and rain use the same appearance target. The original source presets and sky materials are never changed during gameplay; each park owns a runtime sky instance, released when leaving the scene. The main menu keeps its own environment.

Rain is a bounded world-space particle effect around the camera focus (2,400 particles with default density). It does not instantiate rain over the entire map, rebuild navigation, update global illumination every frame or perform per-drop physics raycasts. It fades out through the particles' normal lifetimes. All gameplay need, perception and mood effects still use `Resources/Management/DefaultWeather.asset`.

Audio, snow and lightning modules are intentionally not attached. Weather audio can be added during the sound-effects phase.

## Imported dependencies

The integration uses URP Dynamic Weather System's `WeatherManager`, `WeatherStateData`, `LightModule`, `FogModule` and `RainModule`, with a Mythologicum sky module for four-way cubemap blending. Source packs remain intact in `Assets/DynamicWeatherSystem` and `Assets/skybox DEMO`, including their documentation and demos; the game's runtime configuration lives entirely in Mythologicum's folders. Keeping the original imports makes future vendor updates and comparisons possible.

The selected sky images are already imported as cubemaps. The new sky and rain material assets reference their shaders directly so the required shaders are dependencies of player builds.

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
