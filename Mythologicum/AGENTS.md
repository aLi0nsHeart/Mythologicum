# Project decisions

- Internal visitor trams are reserved for a possible Attractions DLC. Base-game
  expedition trams operate outside the park, through boundary expedition centres.

- Use `Assets/Mythologicum/UI/Fonts/BebasNeue.ttf` as the default font for all
  new UI elements. Preserve designer font overrides and localization fallbacks.
- Bigfoot, Yeti and the Loch Ness Monster are reserved for DLC. Do not add them
  to the base game's expedition pools.
- Keep the 23 expedition regions in `Assets/Mythologicum/Scripts/Progression/WorldRegionCatalog.cs`.
  Assign future creatures to those regions instead of adding country-specific
  locations. See `Assets/Mythologicum/Documentation/World-Regions-Guide.md` for
  the designer's map conventions. Creature territory is geography (Mongolia is
  within East Asia); origin is mythological tradition. Preserve individual
  capture provenance through expedition stock, delivery, cancellation and saves.
- Preserve legacy region save migration and the progression region schema
  marker when changing expedition data. Old merged or split permits must not
  duplicate rewards or lose paid access.
- Keep generated Unity `.asset` YAML contiguous, without blank separator lines.
  Unity's importer discarded later creature fields when these were present.
  Verify actual imported values in Unity as well as source-file contents.
- Existing scene and art edits belong to the designer. Keep programming changes
  small and data-driven; do not overwrite scenes or assets without authorization.
- Autonomous creatures use world-space destinations and routes, independent of
  construction-grid route finding. Keep grid authoring/habitat queries at the
  geometry/resource boundary. See `Assets/Mythologicum/Documentation/Creature-Navigation-Guide.md`.
- The designer has an upcoming natural-walking idea for navigation phase two
  (turning, gait and avoidance). Three-dimensional aquatic movement is phase three.
