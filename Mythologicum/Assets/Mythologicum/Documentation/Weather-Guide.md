# Weather

`Assets/Mythologicum/Resources/Management/DefaultWeather.asset` is the balancing asset.
Select it in Unity's Project window to edit:

- **Interval Seconds**: simulation seconds per period; 600 is ten minutes. Pause freezes this clock and game speeds advance it with the rest of the simulation.
- **Forecast Count**: one to eight upcoming periods; defaults to three.
- **Starting Weather** and each weather's **Weight**: starting conditions and relative probability. Consecutive periods use different weather. If all eligible weights are zero, another type is chosen uniformly.
- **Thirst Multiplier**, **Sight Multiplier**, **Exhaustion Multiplier**: 1 is normal. Sight can only be shortened (0–1); thirst and exhaustion support 0–10. Default Dry thirst is 1.75, Foggy sight is 0.55 and Rainy exhaustion is 1.5. Sunny is neutral.
- **HUD icons**: shared sprite overrides for the HUD, report and encyclopedia. Defaults use the integrated Art Deco sun and PictoIcon droplet (rain), flame (dry heat) and cloud (fog). If a sprite is cleared, a procedural fallback remains available.

Creature species retain their individual hydration, fatigue and mood settings. Weather multiplies existing need rates; species that do not drink remain exempt. Normal sleep recovery is unchanged. Fog shortens creature, visitor and staff detection, visitor viewing and attraction exhibit ranges. Resource knowledge and explicit staff orders are not removed by fog; a park's structural exhibition rating is not recalculated as if fog had removed its exhibits.

Visitors have initial thirst, thirst rate, thirst threshold and refreshment relief in `Assets/Mythologicum/Resources/Visitors/DefaultVisitors.asset`. Their mood rules include a thirst discomfort threshold and loss rate. Kiosk orders include refreshments at the existing order price; no separate drink building is needed. A thirsty visitor may leave an attraction to seek a kiosk. Thirst is available in visitor developer information and already uses the saved actor thirst field.

Park Management's **Weather report** shows the current weather, one countdown until the next change, the ordered forecast as icons with names, and actual effect multipliers. Clicking the HUD weather icon beside the funds counter opens that report. The encyclopedia's **Weather** entry uses the same icons beside each weather description. New strings live under `weather.*` in `Resources/Localization/localization.csv`; English is supplied and other languages fall back to it. New labels inherit the shared BebasNeue UI font and designer overrides.

Weather state, remaining time, announced forecast and the independent random sequence are saved. Legacy saves start a fresh Sunny schedule. No scenes, materials, lighting or art are changed; atmospheric visual effects can be added later.

## Play check

1. Temporarily set **Interval Seconds** to 15 before entering Play mode.
2. Open Park Management → Weather report, compare its current weather with the HUD symbol, and wait for an announced change.
3. Pause and confirm the countdown stops; resume at a faster speed and confirm it advances faster.
4. Observe thirst during Dry and energy during Rainy using creature/visitor developer information. Keep troughs, kiosks and rest areas accessible. In Foggy weather visitors need closer viewing positions.
5. Save mid-period, note the forecast/countdown, reload, and compare. Restore the interval to 600 after testing.

Automated checks: `Tests/Creatures/RunChecks.ps1 -CheckNames '..\Management\WeatherChecks'`; native Unity integration: `Tests/Management/Unity/WeatherIntegrationValidation.cs`, copied into the disposable validation project's `Assets/Editor` only.
