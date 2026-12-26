# Central European creatures

The Unicorn and Waldschrat are available through **Western Europe** expeditions.
Both have Central European origins. Stock starts at zero. Claim captured animals
at the expedition centre for delivery. The Wolpertinger remains available for
developer tests.

## Starting balance

| Species | Food and habitat | Social preference | Special behaviour |
| --- | --- | --- | --- |
| Wolpertinger, rating 1 | Grazes; 32 m² of accessible ground | 2–8 total | Digs a sleeping burrow and can tunnel under fences during an escape attempt |
| Unicorn, rating 2 | Grazes; 160 m²; at least 70% nearby open meadow and 1 tree | 2–5 total | Shy around stronger threats; prefers reachable tree shade for ground rest |
| Waldschrat, rating 3 | Grazes; 500 m²; 12 nearby trees within 18 m | 1–3 total | Large, hungry forest herbivore; can deliver one agitated fence strike |

These are editable starting values. Creature space, food and habitat are measured
at its actual position, including outside any enclosure. Meadow counts reachable,
unpaved nonforest ground. Extra meadow does not replace the Unicorn's tree need.
Both the Unicorn and Waldschrat need a clear sleeping spot beside a reachable
tree. Give the Waldschrat at least 50% Thicket and 15% Grass. Plant edible
bushes within reach to feed it.

## Burrowing

Wolpertinger digs into clear natural ground when exhausted, sleeps out of sight,
and visibly emerges after recovering energy. Paving, buildings, physical obstacles
and unwalkable slopes prevent a new burrow. Paving an occupied sleeping site
wakes the animal safely. Burrows are temporary creature actions rather than
permanent construction objects.

An escape desire allows one tunnel attempt. Creatures can dig under wooden,
spiked, reinforced and sanctified fences. Deep fences have buried foundations
that block digging. Both entry and exit must be clear natural ground. The logical cell changes
only when the crossing finishes. A blocked attempt animates, ends the desire and
retains its retry cooldown. Existing one-strike agitation rules remain in force.

Underground creatures cannot be watched, detected as prey, shot or sedated from
the surface. Staff must wait for them to emerge. On loading, underground sleepers
and interrupted tunnels restore on the surface at their saved logical cell;
energy is retained and escape cooldowns prevent a free replacement attempt.

## Editing the creatures

Select the assets in `Assets/Mythologicum/Resources/Creatures`:

- **Wolpertinger:** Requires Burrow For Sleep, Can Burrow Fences, Burrow Seconds,
  Burrow Depth and Burrow Energy Cost.
- **Unicorn:** Minimum Open Ground Fraction, Required Trees and Prefers Tree Shade
  For Sleep, plus normal fear and herd settings.
- **Waldschrat:** Required Trees, Environment Radius, Minimum Space, Hunger Per
  Second, Damage and normal escape settings.

Each profile includes health, damage, threat, diet, origin, herd and happiness
tuning. The new Herbivore tag lets existing carnivores recognize these animals as
potential prey without giving them the goat's domestic/infinite-placement status.

In **Fences/DefaultFences**, each fence type's **Blocks Burrowing** setting controls
buried protection. Deep and aquarium fences have this protection by default.

The Unicorn uses one rigged model at its original scale. Its project prefab is
`Prefabs/Creatures/Unicorn/Unicorn.prefab`. The animator uses the pack's idle,
walk, run, hit, attack and death motions. Grazing and drinking share the lowered
muzzle animation. Sleep and sedation use a standing rest pose. Movement stays
under simulation control. The Wolpertinger still uses a placeholder.

The Waldschrat uses **Stag Fantasy Undead** at native scale in
`Prefabs/Creatures/Waldschrat/Waldschrat.prefab`. Grazing and drinking share the
stag's eating motion. Sleep and sedation use a separate resting loop.

## Play-mode check

1. Buy Western Europe expedition access and a team at a connected expedition centre.
   Capture missions can find both the Unicorn and Waldschrat.
2. In developer mode, give a Wolpertinger natural ground and observe burrow sleep when it tires. Compare
   escape attempts against wooden, reinforced and Deep fences. Only Deep blocks digging here.
3. Compare a Unicorn's environment score in an open meadow and a densely wooded
   area, then observe ground rest near a reachable tree.
4. Give the Waldschrat a large forested area, edible bushes and water. Check its
   grazing motion, shaded rest and portrait.
5. Save and load with both active species present. Check specimen counts, needs and positions.

The Unicorn also supports petting-zoo visits. See the [attractions guide](Attractions-Guide.md).
Native and model test entry points are described in `Tests/README.md`.
