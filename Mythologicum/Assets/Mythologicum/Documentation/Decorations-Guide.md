# Park and aquarium decorations

Open **Building → Decorations** after placing the park entrance for public park scenery: signs, streetlamps, an exhibition fountain, a winged statue and flowerbeds.

**Building → Enclosures** contains coral, seaweed and the sunken rowboat for aquarium interiors, alongside edible bushes and reeds. The same catalogue asset supplies both menus: aquarium-only items and food plants automatically appear under Enclosures. Bushes and reeds feed herbivores and provide ambush cover; see `Wetland-Ecosystem-Guide.md`.

Placement uses the usual grid: rotate with the configured Rotate key, click repeatedly to place more, and right-click or Escape to finish. Undo refunds the last construction transaction; the shared demolition tool removes scenery. All decorations save their stable catalogue ID, cell and rotation.

## Placement

- Park decorations reserve one solid land tile. Place them beside paths, keeping building entrances and tunnel stairwells clear.
- Coral, seaweed and the boat require actual aquarium water with an excavated floor and sufficient depth. Swamp is still a ground biome and does not qualify.
- Aquarium decorations sit on the tank floor. They reserve their tile against other construction while leaving the swimming water column available for fish, aquatic creatures and qualified swimming staff. They do not occupy tunnels or aquarium attraction rooms.
- Decorations do not drain tanks, change biomes, flatten terrain or satisfy unrelated creature food/shelter requirements.

## Visitor appreciation and performance

Visitors receive a small satisfaction bonus from nearby scenery they can actually see. Walls, terrain and solid obstacles can obstruct the view. Fences/glass and other people do not prevent appreciation. Visitors fleeing danger, leaving the park or being carried by a predator receive no scenery reward.

Only one visible instance of each catalogue item ID counts. Combining different scenery types increases the bonus up to its cap; filling an area with identical statues does not multiply it. Food, rest and creature exhibits remain important.

Visibility is sampled every three simulation seconds, with a shared budget of eight visitor samples per simulation frame. Appreciation uses the sampled score between checks, so demolition or movement can take a few seconds to affect the bonus. No extra scene-wide scans or per-decoration Update methods are used. Generated artwork is combined into at most three mesh renderers per item. Streetlamps use emissive glass, without additional realtime lights.

## Designer settings

Select **Assets/Mythologicum/Resources/Decorations/DefaultDecorations.asset** in Unity's Project window.

Each item exposes purchase cost, scenic value, viewing radius, aquarium-only placement, minimum water depth, height, collider dimensions, colors, scale and orientation. Existing IDs must remain unchanged for saved parks. New catalogue entries automatically appear in the menu and use the same save/placement logic.

The catalogue's **Visitor scenery appreciation** settings control sample interval, samples per frame, score needed for the maximum bonus and satisfaction per simulation second. Defaults give a maximum of **0.12 satisfaction/second** at **8 visible scenic points**.

The procedural models are replaceable prototypes. Assign **Visual Prefab** to use finished artwork. Keep it inside the reserved single tile and set Height, Visual Scale and Collider Size to match. Prefab colliders and realtime lights are disabled by the construction system; the shared picking collider remains responsible for demolition. Aquarium artwork must fit fully below the water surface.

Icons are mapped by `decoration.<stable-id>` in **UI/Resources/ConstructionIcons.asset**. Names use `Resources/Localization/localization.csv`; English is supplied and other languages continue to fall back to English.

Restart Play mode after changing catalogue entries so the runtime copies are recreated.

## Quick check in Unity

1. Place an entrance and a path. Place a fountain, flowerbed and statue beside it; verify rotation, repeated placement, Undo and demolition.
2. Complete an aquarium fence. Place coral, seaweed and the boat inside it. Check they rest on the bottom and cannot be placed on land, swamp, paths or one another.
3. Add fish or Illhveli. They should swim above and across scenery tiles.
4. Save, return to the main menu and load. Positions, rotations, tank floor and aquatic creatures should remain intact.

Automated checks: `Tests/Buildings/DecorationDefinitionChecks.cs` and the disposable-project native fixture `Tests/Buildings/Unity/AquariumDecorationValidation.cs`. Never run the native fixture in the designer's working project.
