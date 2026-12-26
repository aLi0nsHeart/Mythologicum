# Swamp, aquariums, forage plants and ambush predators

## Playing

**Swamp** is shallow wetland ground. Land animals can walk across it, and amphibious creatures such as Kappa and Kelpie can submerge in it. **Aquarium water** is the separate, deep water inside constructed tanks. Illhveli and fish schools require real aquarium water and cannot live in swamp or on land. A stranded fully aquatic creature takes health damage after its species' grace period.

**Kelpie needs reachable dry land as well as water.** Missing land reduces habitat satisfaction. After 45 simulation seconds in deep aquarium water it attempts to return ashore. After 90 seconds it starts taking drowning damage. Dry land clears immersion exposure at four seconds per second spent ashore. Swamp does not accumulate deep-water immersion time, but dry ground is still needed for land satisfaction and recovering existing exposure. These are game rules, adjustable per species. Other species only receive this land requirement when their profile enables it.

An ordinary aquarium staff ladder remains staff access; it does not let animals climb out. Putting Kelpie in an entirely water-filled, sealed tank is therefore unsafe. Use a swamp habitat with accessible dry land for it.

### Herbivore feeding

Under **Building → Enclosures**, place **Edible bush** or **Reeds**. Reeds require swamp; bushes can be planted on clear land or swamp. Both reserve one construction tile but remain passable for creatures. They cannot be placed on public paths, building entrances, tunnels, other features or aquarium floors.

All ordinary herbivores now seek these plants when hungry. **Grass, Thicket and other ground textures do not feed animals.** This also applies to existing parks: add reachable food plants for goats, unicorns, Wolpertinger, Waldschrat and other herbivores. No plants are added automatically to designer scenes or saved parks.

Browsing takes the species' existing Graze Seconds and relieves hunger by its Food Relief. One animal consumes the available meal; another must wait for regrowth or find a different plant. Browsed plants shrink visibly and regrow without keeper restocking. Default regrowth is 30 simulation seconds for bushes and 25 for reeds. Flowerbeds, decorative seaweed and trees do not automatically become food sources.

### Shoreline ambush hunting

Kappa, Kelpie, Kalupelik, Dingonek, Ninki Nanka and Inkanyamba use ambush hunting. When hungry, they choose a reachable water/wetland spot near walkable ground, preferring mature cover and adjacent food plants. They settle there and wait, concealed at distance. Prey can approach naturally for plant food or drinking.

When suitable prey enters strike range, the predator reveals itself and makes a short pursuit. It uses the existing capture, drag-to-water, drowning and feeding sequence. If prey escapes beyond the configured pursuit distance or time, the predator returns to its ambush instead of chasing across the whole park. Cover does not bypass fences, visibility obstructions, sealed tunnels or viewing galleries.

Reeds can serve as both food and cover. Grazing can temporarily reduce their cover until they regrow. Predators still respond to fear, sedation, fatigue, thirst and escape pressure. Ambush mode takes precedence over the older active lure behaviour for species that enable both.

### Aquarium floors

All excavated tank floors derive the fixed **Aquarium** biome. Land and swamp brushes skip them, including through the legacy water-painting APIs. The biome is not available as a terrain brush. The floor remains Aquarium after a wall is breached, matching the persistent basin. Old land-biome paint underneath saved tanks is ignored automatically.

Coral, seaweed and wrecks still sit on the tank floor. Terrain art has an optional Aquarium Floor material and tint for its appearance; this does not change habitat rules or tank depth.

## Designer settings

- `Resources/Decorations/DefaultDecorations.asset`: the `food-bush` and `reeds` entries expose costs, artwork, food-plant status, swamp-only placement, ambush cover and regrowth time. Stable IDs must remain unchanged. The enclosure menu automatically includes food plants. Existing decoration entries retain their normal menu.
- Each creature profile's **Aquatic** settings: Water Only / Swim In Swamp, Requires Land, Minimum Dry Land Area, Maximum Aquarium Seconds, Seek Land At Fraction, drowning damage, land recovery, invalid-habitat grace/damage and ambush settings.
- **Ambush** fields: strike range, pursuit distance/time, settling time, failed-site retry interval, cover/food preferences and detection ranges in open water or cover. Defaults: 3.5 m strike range, 6 m pursuit distance, 5 s pursuit time, 1.5 s settling and 0.75 m detection in mature cover.
- Creature **Behaviour → Grazing Search Steps**, **Graze Seconds**, **Food Relief**, **Hunt Threshold**: herbivore food search and eating. The old global grass-regrowth field is retained for serialization and hidden from the Inspector.
- Terrain Art: Aquarium Floor material/tint. English labels and research descriptions are in `Resources/Localization/localization.csv`.

Plant regrowth, immersion exposure and invalid-habitat exposure save their remaining/current values. Loading cannot refill a browsed plant or reset drowning exposure. Ambushers resume normal decisions from their saved safe cell; captured prey use the existing aquatic-hunt save relationship.

## Checking in Unity

1. Make a swamp patch with some dry land. Place reeds on the swamp and bushes nearby. A hungry herbivore should approach and browse a plant, leaving a smaller, depleted plant that regrows.
2. With no plants nearby, a hungry herbivore should remain hungry even on Grass or Thicket.
3. Place a hungry Kappa in or near the reeds. It should show **Waiting in ambush**, then strike when prey approaches. Watch it drag prey back into swamp and feed.
4. A whale must reject swamp placement. Kelpie can use swamp, while an all-water tank makes it seek land and eventually take drowning damage. Watch the normal activity label; immersion and dry-land diagnostics are available in the developer details.
5. Try painting every land biome on the aquarium floor. It must remain Aquarium. Save and reload a browsed plant and a submerged Kelpie; recovery/exposure values must persist.

`Tests/Creatures/Unity/WetlandEcosystemValidation.cs` runs these interactions and an actual disk/scene save/load round trip in the disposable validation project. It also checks imported profile values and the aquarium terrain shader. Never run this fixture against the designer's working scene/save.
