# City parks and natural ponds

New parks created through **New Game > Free Play** use the urban landscape. Existing saves retain their old layout, terrain and entrance placement rules.

## Designer settings

Select `Assets/Mythologicum/Resources/Terrain/UrbanPark.asset` in the Project window.

- **Flat Border Cells / Border Height** define the protected, level entrance strip. The minimum strip is six construction cells, leaving space for the current entrance footprint. Terraforming cannot reshape this strip.
- **Border Feather Cells / Border Feather Variation** control the broad, uneven transition beyond the flat strip. Terrain heights and vegetation density ease into the interior; separate edge weights soften corners. The map preview uses the same generation rules. Existing saved terrain remains unchanged.
- **Natural Water Level** is the shared elevation of natural ponds, relative to the map origin. **Pond Chance**, **Pond Radius Fraction** and **Pond Depth** tune generation. Aquarium tanks retain their individual levels and excavated floors.
- **Woodland Coverage** controls interior woodland patches. The new-game vegetation slider scales trees, bushes and reeds. The edge no longer requires a forest ring.
- **City Rows** controls detailed inner rows (default three). **Simplified City Rows** adds two rows of plain solids, roofs and textured windows. **Facade City Rows** adds four rows made from facade images on cheap shells, with flat roof caps so high camera angles do not reveal paper-thin buildings. **Distant Block Scale** tunes their footprint and height. The generated default city uses nine mesh batches, plus the separate iron boundary. These objects have no gameplay colliders and do not form enclosures.
- **Horizon Ground Extent** extends the ground behind the skyline (default 2,000 metres) so ordinary camera views do not reveal the former platform edge. Weather lighting and fog affect the backdrop as well as the park.
- **City Seed** is independent of the terrain seed: the city can be reused across different landscape seeds. Geometry and its facade atlas are generated once per size/settings combination during a play session and reused when another park loads. Up to three inactive configurations are retained; active geometry is never evicted. Generation is never performed during ordinary frame updates. Only the boundary railing rebuilds when entrances change.
- **Far Facade Atlas** optionally replaces the generated facade images. Use four columns by two rows of building images, transparent above their roofs. The included shader is stored under Resources so it is available in builds. The default 512 x 512 atlas is generated once and shared with the cached geometry.
- **Cross Street Spacing / Width / Jitter / Stagger** create intermittent streets between city rings. Each street remains straight across its row of buildings, while neighbouring rows shift their connections along the boulevard. Every second row aligns again. Buildings fit between the streets; the expedition tracks split in opposite directions and follow separate connections through the staggered network. Placing or demolishing a centre leaves the city geometry intact.
- **City Prefabs** can replace the detailed inner blocks during the art pass. Prefabs preserve their pivot, face toward the boulevard and have their colliders disabled. Their local width scales to fit each street frontage; match their nominal width/depth to the block spacing above. Leaving the list empty uses the generated Paris-inspired buildings. Custom prefab configurations currently bypass the mesh cache to retain prefab-specific components; the distant rows still use cheap facade images.

Settings affect newly generated parks. Saved terrain and natural water level are restored from the save; city presentation uses the current asset.

## Entrances and visitors

Move an entrance preview near any map edge: it snaps and faces into the park. Its rear sits on the decorative boundary, which opens around the footprint. Interior placement is invalid. Add a public path to its inward-facing door to open it.

A park starts with one entrance slot, plus one per full star, up to six slots. A rating drop does not remove existing entrances. Each additional **open** entrance doubles base visitor capacity: one entrance = 1x, two = 2x, three = 4x, etc. Capacity does not multiply the visitor arrival rate. Visitors can enter and leave through different reachable entrances; each entrance collects its own ticket price. Separate entrance path networks can operate independently. Park Management lists built entrances, open entrances and the current slot limit.

New expedition centres also attach to the boundary, with an inward public-path
entrance and twin railway lines extending through a city avenue. They do not
consume park entrance slots or multiply visitor capacity. Older interior centres
remain valid. See `Expedition-Railway-Guide.md` for mission timing, model assignment
and designer settings.

## Landscape and water

The map generator offers **Automatic**, **None** and **Central pond**. Automatic deterministically chooses whether the seed has a pond. None starts without a pond, but lowering interior terrain below the common water level can still create water. Raising it above that level removes natural water. Banks with no water surface are above the water plane.

Natural ground includes grass, dirt, thicket, stone and sand, with swamp/sand/dirt shoreline patches. Trees, rocks, food bushes and reeds are seeded in the interior. Natural pond bottoms remain editable biomes. Constructed aquarium floors keep their separate restrictions. The water mask updates when terrain or aquarium geometry changes, rather than every simulation tick.

## Check in Unity

1. Start a new Free Play park, choose Central pond and inspect the map preview. Create the park; inspect all four city sides and the clear, level iron boundary.
2. Select Park entrance. Try the interior, then each edge; verify placement only succeeds on an edge, faces inward and opens a matching railing gap.
3. Connect a public path. At one full star add a second entrance and connect it; check the doubled visitor limit and admissions at both doors. Remove its path and check that only open entrances contribute capacity.
4. Inspect the pond shore. Terraform an interior clearing below/above the water plane. Build an aquarium separately and verify it keeps its own water level.
5. Save and reload, checking pond level, entrances, prices and path access. Load an older park and verify its original layout is preserved.

The repeatable native integration fixture is `Tests/Terrain/Unity/UrbanParkNativeChecks.cs`; run it only in a disposable `LocalCache` project. It checks actual imported settings, generation, perimeter rules, independent entrance networks, admissions/exits, capacity, aquarium separation and scene save/load, and captures map-generation/city screenshots.
