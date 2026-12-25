# Scenery snapping and easier inspection

## Placement

Under **Enclosures**, choose **Gravestones** or **Scarecrow**. Use **R** (the rebindable **Rotate building** key) to cycle through seven gravestones or two scarecrows. The preview keeps your choice between clicks. Graves remain walkable sleep sites and scarecrows remain reusable fear sources. Their model lists and thumbnails live in `Resources/Environment/ParkScenery.asset`. Saves store prefab names. Older parks and missing models use the first variant.

Park decorations, aquarium decorations, trees, gravestones, scarecrows and rocks snap automatically to either a tile centre or a tile vertex, whichever is nearer the pointer. The model preview shows the actual position. Rocks are available under Enclosures. Rotation, repeated placement, demolition, costs and construction undo use the existing tools.

A corner belongs to one adjacent available cell for construction and habitat bookkeeping. The snap helper tries the neighboring cells when the cell under the pointer is occupied, allowing a streetlamp beside a path without replacing that path. The current one-object-per-bookkeeping-cell rule remains; nearby occupied cells or solid obstacles can still prevent placement. One vertex cannot host duplicate scenery objects. Decorations keep their existing category and aquarium/ground requirements. Functional buildings, feeders, troughs and caves retain their existing footprints.

All scenery uses `SceneryPlacement.Snap` and `SceneryAnchor`. A per-grid registry records corner coordinates separately from existing cell coordinates. Terrain attachment updates sample the actual vertex height; aquarium scenery samples its owner's excavated floor. Saves add optional corner metadata, so old saves continue to restore objects at their original tile centres.

Creature approaches translate registered resources into world positions near the real trunk, gravestone, food plant or scarecrow. A small inward offset keeps the interaction point in its registered habitat cell. Arriving somewhere else in that same cell does not count as reaching a corner resource. Tree obstacles for flying navigation and creature-built nests also use the shifted tree position.

## Inspection

Direct actor hits retain priority. When the ray misses a body collider, the click handler tests padded screen-space bounds for living creatures, visitors and staff before trying buildings or enclosure ground. The closest screen target wins; a foreground building blocks actors hidden behind it. This runs on clicks only and creates no additional collider or physics layer.

Adjust **Inspection Padding Pixels** in `Assets/Mythologicum/Resources/Creatures/SimulationSettings.asset`. The default is 14 pixels at 1080p and scales with viewport height. Underground actors are excluded from padded picking. Physical body sizes, avoidance and damage collision remain separate.

## Haze

The park weather rig disables Unity's distance fog through the fog module's runtime `AllowFog` switch. Weather changes and transitions cannot re-enable it. Rain, sky, lighting, the weather clock and gameplay weather effects remain active. The original authored scene settings are restored when the weather rig is disposed; no designer scene asset is overwritten. A replacement atmospheric shader can be integrated separately.

## Checks

`Tests/UI/Unity/SceneryUxNativeChecks.cs` runs in a disposable `LocalCache` project. It checks snapping, a lamp beside a path, corner uniqueness, undo, all enrichment types, aquarium floor placement, resource arrival positions, weather changes, padded picking without enlarged colliders, foreground building occlusion, invalid save rejection, actual scene loading and demolition after loading.
