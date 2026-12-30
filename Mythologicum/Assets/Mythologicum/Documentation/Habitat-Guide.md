# Biomes, drinking and creature shelters

Creatures evaluate the surroundings they can reach. Fences limit access, but a
creature does not belong to one enclosure. A suitable water source or shelter
outside its current pen can still matter when it becomes reachable.

## Give creatures water

Living species now have **Thirst**, from 0 (hydrated) to 100 (dehydrated).
The creature information panel also shows Hydration, which is the opposite
value. Thirst increases gradually and contributes to happiness. Bakotsu,
Draugr, Revenants, Vetala and Yurei have no water requirement.

Creatures drink from reachable swamp edges or water troughs. Keep a clear ground
tile beside the source. Fences can block drinking access; public visitor paths
are not required inside the enclosure.

Open **Building > Enclosures > Water trough** to place a trough. It starts full.
Click it to inspect its remaining stock, capacity and refill expenses. Drinking
uses water in proportion to the thirst actually relieved.

A critically thirsty sleeper leaves its tree, grave or burrow with the normal
exit animation before approaching water. It finishes its drink before returning
to sleep, and keeps its existing shelter home.

A hired zookeeper refills a low trough when it has physical access. Connect the
keeper's house to the park, and provide a staff gate into fenced enclosures.
Refilling takes time and charges supplies once when completed. A swamp supplies
drinking water without keeper refills.

## Paint exclusive tile biomes

Open **Building > Terrain** and choose **Grass**, **Dirt**, **Thicket**, **Stone**,
**Sand** or **Swamp**. Hold the left mouse button to paint and right-click to exit.
Each tile has exactly one biome. Repainting replaces it; biome percentages use
all sampled ground tiles as their denominator. Unpainted tiles are Grass.

Use the **mouse wheel** to resize the brush from 1 to 8 metres in 1 metre steps.
The radius starts at 2 metres and carries over between painting and sculpting
tools in the current park. Hold **Shift** while scrolling to zoom the camera.
The smallest brush snaps to one tile for paint or one height point for sculpting.

Paint under buildings, paths, decorations and food bushes without moving them.
Reeds and other swamp-only plants keep their swamp ground. Aquarium floors
keep their own biome. Sculpting still protects building foundations.

Tile edges blend visually. This does not create mixed gameplay biomes. Painting
updates a compact GPU biome-ID map without rebuilding terrain meshes or colliders.
The shared underlying height sampler still drives paths, fences and actor feet.

Swamp is a normal ground biome. It never digs a pool. Land animals and staff can
walk across it; swimming species can
dive, rest and drag prey beneath it. Swamps supply natural drinking water. Paint
any other land biome over swamp to remove that habitat. Herbivores eat placed
edible bushes and reeds; no ground texture supplies food. Burrows require non-swamp, non-stone ground.

Closed aquarium walls create a real sunken pool with one standard depth and a
level water surface. Its floor has the fixed **Aquarium** biome and cannot be
repainted with land or swamp brushes. Ordinary land routes avoid its water.
Amphibious species can use swamp and tanks, but fully aquatic species require
real aquarium water. Kelpie also needs reachable dry land. A courier can deliver a
swimming creature to a bank-adjacent water tile through a staff gate.

Tank walls cut vertically through uneven terrain; the whole interior gets a flat
floor four metres below its level water surface. The terrain mesh and ground
collider share this cut, while outside hills, paths and building foundations keep
their original heights. No manual flattening is required. Occupied or protected footprints wait until clear. Breaking a wall retains
water and the basin; closing the same loop never excavates it twice.

Old water from habitat schemas 1/2 still migrates to Swamp. Schema 3 saves physical
water; schema 4 also saves flat tank floors independently of shared terrain nodes.
Old completed sloped/swamp aquariums convert once their footprint
is clear, after saved occupants are restored. An interrupted migration is saved.

Select `Resources/Terrain/DefaultTerrain.asset` to tune **Radius Metres**
(starting size), **Minimum Radius**, **Maximum Radius**, **Radius Step** and
**Initial Strength**. `Resources/Terrain/TerrainArt.asset` supplies six
optional biome materials, **Swamp Tint** and **Biome Border Blend**. Empty biome
materials use tinted existing grass texture; no imported palette atlas is sampled
as a ground texture. Creature profiles expose **Aquatic > Swamp Submersion**, the
extra visible dive offset. Existing species can swim in Swamp without a depth requirement.
The same terrain art asset exposes **Water** and **Water Tint** for aquarium
surfaces. Aquarium depth is a shared designer setting in
`Resources/Enclosures/DefaultSpecialEnclosures.asset`; there is no player depth control.

Preferences still sample local reachable ground within each species' environment
radius. Fences affect access, rather than assigning a creature to an enclosure.

## Provide shelter

| Species | Starting shelter | Starting ground preferences |
| --- | --- | --- |
| Chupacabra | Climbs into a tree to sleep or retreat. | At least 35% Thicket and 10% Dirt. |
| Goat | Can sleep on clear ground. | At least 40% Grass. |
| Hitotsume | Prefers tree shade; can sleep on clear ground. | At least 20% Thicket and 20% Grass. |
| Antjie Somers | Prefers tree shade and can sleep on clear ground. Provide drinking water and a reachable scarecrow. | Solitary, 80 m² with at least 20% Thicket and 20% Grass. Can climb wooden fences. |
| Yurei | Uses a gravestone. | At least 25% Dirt and 20% Stone. |
| Revenant, Draugr and Vetala | Sleep inside gravestones and retreat there when frightened. | At least 60 m², 25% Dirt, 20% Stone and two gravestones within 12 m. Use sanctified fences to prevent phasing. |
| Bakotsu | Sleeps inside a gravestone and retreats there when frightened. | At least 160 m², 25% Dirt, 20% Stone and two gravestones within 12 m. Use sanctified fences to prevent phasing. |
| Oni | Requires a cave. | At least 25% Stone and 20% Dirt. |
| Ogre | Requires a cave and six trees nearby. | Temperate forest with at least 25% Thicket and 30% Grass. |
| Rakshasa | Sleeps in tree shade and wants eight trees nearby. | Jungle with at least 40% Thicket and 15% Swamp. |
| Zimwi | Sleeps in tree shade and wants two trees nearby. Provide a reachable scarecrow. | Tropical savanna with at least 50% Grass and 20% Dirt. |
| Unicorn | Requires a clear sleeping spot beside a reachable tree. | At least 60% Grass, at most 20% Stone. |
| Pegasus | Roofed aviary with tree shade, edible plants and water. | 300 m² per animal, at least 60% open ground, at least 60% Grass and at most 20% Stone. |
| Ethiopian Pegasus | Roofed aviary with tree shade, edible plants and water. | 300 m² per animal, at least 60% open ground, at least 35% Sand and 25% Grass. |
| Ceryneian Hind | Rests beside a tree and retreats into shade when frightened. | 220 m², two trees within 12 m, at least 60% Grass, at most 20% Stone and at least 60% open ground. Provide edible bushes or reeds and drinking water. |
| Fuzhu | Sleeps and takes shelter beside a tree. | 220 m², two trees within 12 m, at least 35% Grass, 20% Swamp and 45% open ground. Leave a clear bank for drinking and provide edible bushes or reeds. |
| Waldschrat | Requires tree shade. | At least 50% Thicket and 15% Grass. |
| Wolpertinger | Digs or reuses a burrow. | At least 40% Grass and 20% Dirt, at most 20% Stone. |
| Gnome | Digs or reuses a burrow. Supply edible bushes or reeds and drinking water. Use deep fences. | 2–8 Gnomes, 32 m² per individual and two nearby trees. At least 40% Grass and 20% Dirt, at most 20% Stone. |
| Kappa | Requires reachable water. | No ground mix required; wants 40 m² of water at least 0.4 m deep. |
| Kelpie | Requires reachable water. | No ground mix required; wants 96 m² of water at least 0.65 m deep. |
| Bjarndýrakóngur | Requires a cave. | At least 40% Stone and 20% Grass. No tree requirement. |
| Catoblepas | Sleeps on the ground. | At least 260 m² with 35% Swamp, 25% Grass and 40% open ground. Provide edible bushes or reeds and access to drinking water. |
| Gargoyle (Groteske) | One reachable boulder, gravestone or cliff ledge per sleeper in a roofed aviary. | At least 300 m² and 40% Stone. Painted ground and small stones in ground cover do not provide perches. |
| Gryphon (Hyppogryph) | Builds a nest in a tree. Provide one tree per bird with clearance below the aviary roof. | 400 m², at least 20% Grass and 48 m² of water at least 0.65 m deep. Stock the pond with schools of fish. Swamp paint and troughs cannot supply fishing water. |

Place caves through **Building > Enclosures > Cave**. Caves start with room for
three compatible occupants. Give each species enough reachable shelter capacity
for its group, alongside its existing space and herd requirements.

Nest builders weave an empty bowl at their chosen landing site. Tree nests sit
10% of the tree height below the tip, up to 0.5 m down. The bird can enter that
tree's upper canopy to land and take off. Other trees keep their full clearance.

Gnomes and Wolpertingers dig burrows on suitable natural ground, leaving a low mound
with a dark entrance. They reuse reachable, available burrows for sleep and
retreat, and make a new one when they cannot find a suitable existing site.
Burrows start with one occupant each. Stone and water are unsuitable for digging.

`Resources/Environment/Shelters.asset` controls the woven shapes and colours.
The same meshes appear upside down on burrows. Each site's location determines
the shape and rotation, so rebuilding the view on load keeps its appearance.

Shelter can also be a retreat when a creature is frightened. Canopies, caves,
burrows and graves provide protection appropriate to that shelter type. Tree
shade remains open ground, so it does not make a creature invulnerable. Required
shelters must be usable before sleep can restore energy properly.

## Adjust settings in Unity

Stop Play mode before changing an asset so the edits persist. Select the asset
in the Project window and expand its fields in the Inspector.

| Asset | Editable settings |
| --- | --- |
| Species assets in `Assets/Mythologicum/Resources/Creatures` | **Thirst** rates, thresholds, drinking duration and relief; **Habitat > Preferences** ground minimums, maximums and weights; **Shelter** mode, required status, search radius, retreat rules, canopy height and fear recovery; **Aquatic** movement, depth, area, prey preference and water hunting settings. |
| `Assets/Mythologicum/Resources/Environment/WaterTrough.asset` | Purchase cost, capacity, water used per thirst point, refill threshold, refill duration, refill cost, height and colours. |
| `Assets/Mythologicum/Resources/Environment/Shelters.asset` | Cave cost, cave and burrow capacity, cave height, mound height and colours. |
| `Assets/Mythologicum/Resources/Terrain/DefaultTerrain.asset` | Brush radius in metres and sculpting strength. |
| `Assets/Mythologicum/Resources/Terrain/TerrainArt.asset` | Biome materials, tints, border blending and Thicket ground-cover scale. |

Ground fractions use 0-1 values: 0.4 means 40%. Preference weights are relative;
they do not need to total one. **Behaviour > Thirst Weight** adjusts hydration's
contribution to happiness. Existing hunger, environment, space and herd weights
remain available.

Choose an explicit Shelter mode for a new species. **Legacy** supports the older
sleep flags on existing profiles. Current species use the new shelter settings.
Newly added water-free creatures can disable **Thirst > Needs Water**.

## Test a habitat

1. Place a trough inside a fenced enclosure, hire a keeper and add a staff gate.
   Watch a thirsty creature drink, then let the trough fall below its refill
   threshold and confirm the keeper brings water and records the supply expense.
2. Paint Swamp. Verify land creatures can cross it, thirsty animals drink at its
   edges, and Kappa can dive and sleep beneath it.
3. Paint an unsuitable ground type, inspect the creature's percentages, then
   restore its preferred mix and watch environment satisfaction recover.
4. Test an Oni with a cave, a Chupacabra with a tree and a Unicorn beside a tree.
   Let a tired Wolpertinger dig, wake and return to its existing mound.
5. Save with swamp, painted ground, partially used troughs and sleeping creatures.
   Load and check the biomes, trough stock, thirst and valid
   shelter homes. Older saves start creatures hydrated and retain their existing
   terrain; new habitat layers can then be added normally.

The models remain simple placeholders. Biome and shelter data are separate
from their appearance, so later art changes can keep these gameplay rules.

## Kappa and Kelpie swamp predators

Kappa has Yokai origin and belongs to the **East Asia** expedition region. The
Kelpie comes from Scottish folklore and belongs to **British Isles**. Their stable IDs remain
`Kappa` and `Nokk`. Expeditions supply specimens to claim at an expedition centre.

Both species can walk on land, swim in aquariums and dive into Swamp. They prefer reachable aquatic
area, use it for sleep and fear retreats, and drag captured meat prey into it
before feeding. People are preferred when accessible; goats also provide food.
A trough supplies drinking water but cannot replace aquatic habitat or shelter.

Swamp also attracts thirsty land creatures naturally. Fences still block routes,
so enclose paths and swamp boundaries when visitors should be protected. Keepers
and mercenaries can still interrupt a hunt. Painting another biome over the hunt's
swamp destination cancels the capture safely.

Creature profile **Aquatic** settings control swimming speed, preferred swamp
area, search radius, visible submersion, capture time, dragging speed and subduing
time. **Shelter** retains Water mode for save compatibility; it now searches
swamp and tank water. Group, space, hunger, damage, threat and visitor appeal use their ordinary
species settings. Test saving and loading during sleep and during a capture.
