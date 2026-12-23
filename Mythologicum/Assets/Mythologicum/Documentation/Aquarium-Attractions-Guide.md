# Aquarium attractions

## Underwater tunnels are paths

Research **Aquariums**, **Attractions**, **Underwater viewing gallery**, then **Underwater tunnels**. Choose **Building → Paths → Underwater tunnel**. Click one unused aquarium wall and then another wall around the same tank. The tool finds a clear cardinal route along the tank floor and builds the entire glass corridor, including a stairwell at each end. It stays selected for another tunnel; right click or Escape finishes placement.

Connect ordinary public paths to the dry bank tiles outside **both** stairwells. The tunnel then belongs to the public path network. Visitors descend, walk along the bottom, watch creatures and climb out at the other end. This is a path, so it has no separate attraction ticket. Its exhibits contribute through ordinary visitor viewing and park admission.

The corridor occupies path cells while creatures retain their swimming layer above it. The glass protects visitors from predation and prevents frightened visitors from walking out into the surrounding water. Tunnel endpoints never open the logical animal fence. A broken or removed endpoint closes new admission; passengers can leave along the corridor. Its water and floor remain unchanged.

Routes require a flat tank floor and enough water to cover the glass roof. The default corridor is 2.3 metres high, requires 0.3 metres of water above it, and costs 35 per tile. The two selected wall pieces must have dry, walkable banks. Staff gates, viewing windows, other tunnels and attached attractions cannot share those wall pieces. Corridors cannot overlap or branch in this first version; each is one complete route between its two stairwells.

Demolishing any tunnel segment removes its entire corridor. Demolition is blocked while visitors occupy it or are travelling toward it. Construction Undo also removes the complete route and preserves the tank. Public stair banks are reserved against new building footprints. Saved tunnels retain their own height when construction defaults change later.

## Ticketed attractions

All three are under **Attractions**, after their respective research projects. Click an unused aquarium wall to snap a building to it. Each reserves two fence segments and a 2×1 room inside the pool, with a dry public-path entrance outside. Rotation chooses the side. The floor is preserved; these structures do not flatten or refill the tank.

- **Underwater viewing gallery:** visitors descend from the bank to a glazed room on the tank floor. The initial ticket is 7, capacity is four and the visit takes 12 simulation seconds. Strongest interest: Wonderlust visitors.
- **Aquatic feeding platform:** visitors enter a platform above the water and watch real fish schools being released. The show buys one school for 3 every eight seconds while attended, with at most two living schools belonging to this platform. The initial ticket is 12, capacity is six and the visit takes 20 seconds. Strongest interest: Thrill Seekers. The existing fish dispenser remains the ordinary animal-care feeding source; the paid attraction buys its own show supplies.
- **Diving-bell ride:** a sealed cabin boards a group, descends, spends time underwater, returns to its dock and unloads before taking the next group. Passengers follow the cabin. The initial ticket is 18, capacity is six and a ride takes 30 seconds. Strongest interest: Adventurers. The dive is limited by the actual pool floor as well as its configured distance.

Actual aquatic creatures in the pool are required for an available experience. Prices use the existing building information panel and ordinary completed-visit accounting. Show food costs appear in the platform's operating accounts. Visitors inside these sealed attractions are protected from aquatic predators. Breaking their attached aquarium walls closes them; occupied rides use the existing return-and-exit behavior.

## Designer settings

- `Resources/Buildings/DefaultBuildings.asset`: the three building entries, footprints, tickets, upkeep, capacities and visitor interests. The nested Attraction settings include aquatic-exhibit requirements, minimum water depth, boarding/entry/exit time and dive distance. A building's footprint and price continue to use normal saved-building data.
- `Resources/Buildings/AquariumAttractions.asset`: new tunnel height and tile cost, gallery glazing height, fish-show interval/cap/cost/profile, glass opacity and frame color.
- `Resources/Progression/DefaultProgression.asset`: project costs, work and prerequisites for `underwater-gallery`, `underwater-tunnels`, `aquatic-feeding` and `diving-bell`.
- `UI/Resources/ResearchPresentation.asset` and `ConstructionIcons.asset`: individual icons shared by research and construction.
- `Resources/Localization/localization.csv`: English text IDs; other language columns retain their existing English fallback behavior.

The models are procedural placeholders. No scenes or imported art are replaced. Tank shape, wall protection, swimming research and fish/Illhveli feeding behavior continue to use their existing systems. New UI controls inherit the project's current theme and BebasNeue font.

## Validation

`Tests/Buildings/AquariumAttractionChecks.cs` covers route topology, public-path connectivity, animal containment, protected panic routes, snapshots, breach evacuation and building data. `Tests/Buildings/Unity/AquariumAttractionValidation.cs` runs in the isolated Unity project and covers real imported settings, research/icons, construction Undo, bottom-level visitor movement, protection, gallery height, paid feeding, diving passengers, and production disk/scene save and load.

## Glass rendering in builds

`Resources/Buildings/AquariumGlass.mat` and `AquariumWater.mat` explicitly retain the transparent URP shader variants in standalone builds. Runtime tank walls, viewing windows, attraction glazing and tunnel previews clone the shared glass template; default tank water clones the water template. The existing per-feature colors and opacity settings still control their appearance, and an authored terrain-water material remains supported.

Glass uses queue 2990 and water uses queue 3000, so a moving camera cannot reverse their draw order based on mesh bounds. Neither writes to the depth buffer. Closed primitive glazing is double sided; retaining-wall meshes already contain both windings and retain back-face culling to avoid drawing each face twice. Do not replace these references with `Shader.Find` alone: an Editor-only shader/keyword lookup does not retain player variants.

`Tests/Buildings/Unity/AquariumRenderValidation.cs` and `AquariumRenderSmoke.cs` exercise real tank, gallery, preview and tunnel construction, then compare rendered pixels with glazing enabled/disabled from six angles each, in the Editor and a non-development Windows player.
