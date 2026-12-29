# City parks and natural ponds

New parks created through **New Game > Free Play** use the urban landscape. Existing saves retain their old layout, terrain and entrance placement rules.

## Designer settings

Select `Assets/Mythologicum/Resources/Terrain/UrbanPark.asset` in the Project window.

- **Flat Border Cells / Border Height** define the protected, level entrance strip. The minimum strip is six construction cells, leaving space for the current entrance footprint. Terraforming cannot reshape this strip.
- **Border Feather Cells / Border Feather Variation** control the broad, uneven transition beyond the flat strip. Terrain heights, rocks and forage ease into the interior. Tree placement extends across the flat ground. The map preview uses the same generation rules. Existing saves retain their trees.
- **Natural Water Level** is the shared elevation of natural ponds, relative to the map origin. **Pond Chance**, **Pond Radius Fraction** and **Pond Depth** tune generation. Aquarium tanks retain their individual levels and excavated floors.
- **Woodland Coverage** and the new-game vegetation slider determine the tree count for each seed. The generator distributes that count across five-by-five plots in proportion to usable land. The fence line and a seven-cell-wide opening halfway along each side stay clear for the entrance and its path. Trees elsewhere may need clearing before construction.
- **City Rows** controls detailed inner rows (default three). **Simplified City Rows** adds two rows of plain solids, roofs and textured windows. **Facade City Rows** adds four rows made from facade images on cheap shells, with flat roof caps so high camera angles do not reveal paper-thin buildings. **Distant Block Scale** tunes their footprint and height. The detailed rows use shared brick house meshes. The distant skyline, ground, boundary and smog use separate mesh batches. These objects have no gameplay colliders and do not form enclosures.
- **Horizon Ground Extent** extends the ground behind the skyline (default 2,000 metres).
- **Smog Distance** controls how far beyond the park the skyline fades into the current weather colour. The default is 165 metres, capped at the outermost building row. Lower values bring the haze closer. The playable park stays clear. Open a new park or reload for changes to take effect.
- **City Seed** is independent of the terrain seed: the city can be reused across different landscape seeds. Geometry and its facade atlas are generated once per size/settings combination during a play session and reused when another park loads. Up to three inactive configurations are retained; active geometry is never evicted. Generation is never performed during ordinary frame updates. Only the boundary railing rebuilds when entrances change.
- **Far Facade Atlas** optionally replaces the generated facade images. Use four columns by two rows of building images, transparent above their roofs. The included shader is stored under Resources so it is available in builds. The default 512 x 512 atlas is generated once and shared with the cached geometry.
- **Cross Street Spacing / Width / Jitter / Stagger** create intermittent streets between city rings. Each street remains straight across its row of buildings, while neighbouring rows shift their connections along the boulevard. Every second row aligns again. Buildings fit between the streets; the expedition tracks split in opposite directions and follow separate connections through the staggered network. Placing or demolishing a centre leaves the city geometry intact.
- **City Prefabs** can replace the detailed inner blocks during the art pass. Prefabs preserve their pivot, face toward the boulevard and have their colliders disabled. Their local width scales to fit each street frontage; match their nominal width/depth to the block spacing above. Leaving the list empty uses the brick city below. Custom prefab configurations currently bypass the mesh cache to retain prefab-specific components; the distant rows still use cheap facade images.

Each building ring also fills its four outer corner squares, so diagonal views do not reveal stepped gaps between the side rows. Two opposite inner corners feature churches.

## Brick city art

Edit `Assets/Mythologicum/Resources/Terrain/BrickCity.asset` to change the default streetscape. The **Houses** and **Church** prefabs have a centered ground pivot and face local −X. Keep a single MeshFilter and MeshRenderer at the root of each static prefab. House palettes use the pack's UV layout. Repeating a material in **Palettes** increases its frequency. **Hedges** holds the small planting, long planting and bush in that order. Use a pavement width of at least 3.5 metres to allow space for furniture and pedestrians.

The generator caches placements with the street meshes and draws visible instances per camera, grouped by mesh, submesh and material. Keep GPU instancing enabled on these materials. Buildings, trees and street furniture cast shadows within the active render pipeline shadow distance. Decorative models have no simulation actors or colliders. Restart Play Mode after editing asset lists to clear cached placements. See [Asset credits](Asset-Credits.md) for the source inventory.

## Camera and skyline

The camera can move above the park and its first boulevard. It stops 1.5 metres
short of the first building fronts, even at roof height and across street openings.
With the default pavements and road, this leaves 13.5 metres beyond each park edge.
Panning against a wall slides along it. Turning and tilting keep the requested
angle and zoom. A location link or inspection can zoom in to keep its subject
in frame. Older parks without city streets keep their previous camera limits.

The camera sets its far plane from the map dimensions, maximum viewing height
and smog distance. One transparent mesh around the boulevard uses the URP
depth texture to fade streets, walls and roofs together. The nearest streets stay clear.
The outer roofs blend into the current weather sky, leaving the sky itself untouched.
The shader uses the weather cubemaps and fog colour without
turning on global fog. The boundary and haze have no gameplay colliders.

## Decorative city activity

Select `Assets/Mythologicum/Resources/Terrain/CityAmbience.asset` to balance the scenery independently of city generation. It affects both new and loaded city parks and does not change saves, expedition timing or visitor capacity.

- **Enabled / Disabled Quality Levels**: activity is off entirely on presets named Mobile, Low or Very Low, and enabled on PC. Names are used because Unity may remap quality indices when exporting only a subset of presets. The existing Mobile preset is now also available in desktop builds; PC remains the default. Older desktop preferences keep PC quality, and future preferences store the preset name as well as its index. Turning quality down stops movement updates and all activity draw submissions. A park first opened on low does not generate any activity meshes or materials.
- **Maximum Pedestrians**: default 48, hard limit 128. These reuse the active visitor profile's People catalog (adultVisitors, falling back to civilians), including the original models, UVs and palette textures. They have no per-person GameObjects, AI, physics, Animators or navigation. They walk back and forth along short sidewalks without crossing streets. Their shadow pass uses the same animated walking pose as the visible model. Camera distance/frustum checks select nearby visible people; looking into the park hides the crowd.
- **Pedestrian Rows / Visible Distance / Metres Per Pedestrian**: default first three building rows, 160 metres and one person per nine metres of sidewalk. Visibility refreshes four times per second; visible positions update at 20 Hz. Walking speed is editable here. **Pedestrian Model Variants** defaults to four existing adult models, with a maximum of eight. **Metres Per Walk Cycle** adjusts animation cadence without changing movement speed.
- **Tram Ring** defaults to **1** on the boulevard behind the first row of buildings. Choose **0** to move the tram beside the park fence. One visual tram follows its closed loop with rounded corners. It is separate from expedition trams and has no gameplay role. Speed, turn radius, size and colours are editable. Embedded rails use one static mesh without sleepers, colliders or overhead-wire objects.

Pedestrians use one instanced draw per model/material part, plus up to two submissions for a visible tram and rails. The current four visitor models require at most eight submissions in total; looking entirely inside the park submits none. The activity has a bounded cost rather than literally zero cost. `Mythologicum.CityAmbience` in the Unity Profiler isolates its CPU work. The minimal shader and its instanced variants are included under Resources for player builds. Eight poses from each model's existing walk_forward animation are sampled during loading, one source model per loading frame. Only this preparation uses temporary rigs; the runtime crowd interpolates the shared poses on the GPU. Original prefab/mesh/material assets are not modified, and palette textures are shared without duplication. Pose meshes/materials are cached across city views and loads (up to eight inactive models retained), independently of the static city mesh cache. Low quality skips preparation; switching up later prepares missing models on demand. Change row, route or mesh appearance settings before entering Play; caps, distance, speed and enable switches also work during Play.

To check: look outward from each park corner, watch pedestrians and the second-ring tram, then switch to Mobile graphics and back. No park visitor/creature/staff totals should change. `Tests/Terrain/Unity/CityAmbienceNativeChecks.cs` runs rendered culling/quality/corner/route checks and records a native timing/allocation sample in the disposable validation project.

Standalone builds must retain the instanced versions of the city shaders. `Resources/Terrain/CitySceneryMaterial.mat` and `CityPeopleMaterial.mat` explicitly enable GPU instancing; runtime city materials clone these shared templates. This lets Unity's build scanner retain the required variants. Merely storing shaders or a variant collection under Resources, or adding the shaders to Always Included Shaders, did not stop automatic instancing stripping. General shader stripping remains enabled, and no global Keep All setting is needed. Keep **Enable GPU Instancing** checked on both templates. `Tests/Terrain/Unity/CityAmbiencePlayerBuild.cs` and `CityAmbiencePlayerSmoke.cs` build and run a disposable Windows player, comparing actual pixels for the tram and reused visitor models and checking that Mobile quality still disables them.

Settings affect newly generated parks. Saved terrain and natural water level are restored from the save; city presentation uses the current asset.

## Entrances and visitors

The perimeter uses the two-metre iron and stone panel and the pillar in `Resources/Environment/ParkScenery.asset`. Each panel includes its final post. **Panel Span** and **Panel Post Offset** specify the spacing and post centre in the original mesh. **Fence Height** in `UrbanPark.asset` scales the assembly. Straight runs adjust to fit between corners, entrances and expedition centres. The perimeter is one decorative mesh with no enclosure or collision behaviour.

Move an entrance preview near any map edge: it snaps and faces into the park. Its rear sits on the decorative boundary, which opens around the footprint. Interior placement is invalid. Add a public path to its inward-facing door to open it.

A park starts with one entrance slot, plus one per full star, up to six slots. A rating drop does not remove existing entrances. Each additional **open** entrance doubles base visitor capacity: one entrance = 1x, two = 2x, three = 4x, etc. Arrival demand grows linearly with open entrances: by default one entrance = 1x, two = 2x, three = 3x, etc., before exhibition appeal, reputation, safety and prices apply. **DefaultVisitors > Arrivals > Arrival Demand Per Extra Entrance** adjusts this bonus; zero restores the old arrival rate. Disconnected entrances provide neither bonus. Visitors can enter and leave through different reachable entrances; each entrance collects its own ticket price. Separate entrance path networks can operate independently. Park Management lists built entrances, open entrances and the current slot limit.

Visitor admission uses the displayed visitor capacity independently of the animal/staff quota in **SimulationSettings**. Staff and expedition couriers still count against that quota, including their shared human/prey tags. Goats and fish remain simulated animals for quota purposes. Loading an older save preserves existing actors and any already committed visitor departures; guests above a reduced visitor capacity leave normally rather than disappearing.

New expedition centres also attach to the boundary, with an inward public-path
entrance and twin railway lines extending through a city avenue. They do not
consume park entrance slots or multiply visitor capacity. Older interior centres
remain valid. See `Expedition-Railway-Guide.md` for mission timing, model assignment
and designer settings.

## Landscape and water

The map generator offers **Automatic**, **None** and **Central pond**. Automatic deterministically chooses whether the seed has a pond. None starts without a pond, but lowering interior terrain below the common water level can still create water. Raising it above that level removes natural water. Banks with no water surface are above the water plane.

Natural ground includes grass, dirt, thicket, stone and sand, with swamp/sand/dirt shoreline patches. The starter trees come from the **Urban Trees** list in `TerrainArt.asset`. Rocks, food bushes and reeds are seeded in the interior. Natural pond bottoms remain editable biomes. Constructed aquarium floors keep their separate restrictions. The water mask updates when terrain or aquarium geometry changes.

## Water appearance

Natural ponds and aquarium pools share the **Water** material on
`Resources/Terrain/TerrainArt.asset`. Set **Water Tint** there for deep water
colour and opacity. On `Materials/Terrain/LowPolyWater.mat`, tune **Shallows**,
**Depth to full tint**, **Foam depth**, **Foam strength** and the wave settings.
Wave height and wavelength use metres. Frequency uses cycles per second.
The park camera supplies the depth texture for the shore effect.

Waves only change the rendered surface. Swimming, drinking, tank construction
and saved elevations use the level water plane. Painting Swamp still changes
the biome without creating a water surface.

## Check in Unity

1. Start a new Free Play park, choose Central pond and inspect the map preview. Create the park; inspect all four city sides and the clear, level iron boundary.
2. Select Park entrance. Try the interior, then each edge; verify placement only succeeds on an edge, faces inward and opens a matching railing gap.
3. Connect a public path. At one full star add a second entrance and connect it; check the doubled visitor limit and admissions at both doors. Remove its path and check that only open entrances contribute capacity.
4. Inspect the pond shore. Terraform an interior clearing below/above the water plane. Build an aquarium separately and verify it keeps its own water level.
5. Save and reload, checking pond level, entrances, prices and path access. Load an older park and verify its original layout is preserved.
6. Zoom out and tilt down to 15°. Pan along each boulevard and rotate at a corner. Check that the view stays on the park side of the nearest façades and the distant roofs fade smoothly into the sky. Inspect a subject by the fence and check that it stays visible beside the inspector.

The repeatable native integration fixture is `Tests/Terrain/Unity/UrbanParkNativeChecks.cs`; run it only in a disposable `LocalCache` project. It checks actual imported settings, generation, perimeter rules, independent entrance networks, admissions/exits, capacity, aquarium separation and scene save/load, and captures map-generation/city screenshots.

For the camera checks, copy `Tests/Terrain/Unity/CityCameraValidation.cs` to
`Assets/Editor` in a disposable `LocalCache` project. Run Unity with a graphics
device and `-batchmode -executeMethod CityCameraValidation.Start`. Omit `-quit`
so Play mode can finish. The report and skyline comparisons go into
`LocalCache/CityCamera` inside that project.
