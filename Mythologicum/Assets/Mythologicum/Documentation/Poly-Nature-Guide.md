# Poly Nature

## Playing

New city parks start with birches, oaks and fir-shaped evergreens. Poly Nature supplies the mature spruce models for those evergreens. All 15 species remain available for manual planting. Existing saves keep their original trees.

Choose **Enclosures > Rocks** and press **R** (or your rebound **Rotate building** key) to cycle through 13 shapes. The preview keeps the chosen shape as you move between cells and place multiple rocks. Size and facing vary by location. Saves record manually chosen models by prefab name. Generated rocks and older saves use the map seed and cell.

After placing the entrance, open **Enclosures**. The mixed tree tool still picks a random mature model. Page through the species tiles to pick a specific tree. Use the **Rotate building** key to cycle its available forms, including mature variations, saplings, young trees and dead wood. The status line shows the current selection. Each tree retains its model, height and facing when saved.

**Decorations** includes garden plants, topiary, logs, stones and swamp plants. **Enclosures** includes underwater decorations, reeds and forage bushes. Automatically scattered plants are cosmetic. Placing forage bushes and reeds still supplies the gameplay resources.

## Tuning

All three assets are under `Assets/Mythologicum/Resources`.

- `Environment/Vegetation.asset` contains the species menu and icons, mixed tree pool, rock models and cover rules. Keep prefab names stable for saves. Cover density is the probability of filling each patch slot. Heights are in metres, capped by footprint to keep low plants inside their tile. The pond rule floats plants at the natural water level. Aquarium plants grow on the tank floor and scale to the available depth.
- `Terrain/TerrainArt.asset` supplies biome materials, thicket scale, forest heights and the **Urban Trees** list used to plant new city parks. The map seed and forest slider determine the positions. New urban parks distribute trees across the interior and flat perimeter, leaving a clear entrance site halfway along each side. Large rocks stay inland.
- `Decorations/DefaultDecorations.asset` controls the 28 additional purchases. Each starts at 25. Preserve item IDs when changing artwork, pricing or visitor value.

Repainting a biome updates its cover. Placed objects stay in place. Construction hides cover on occupied tiles and demolition restores it. A loaded park keeps its saved tree positions. If a legacy prefab name is unavailable, the mixed tree pool supplies a replacement.

Run `PolyNatureValidation.Start` from `Tests/Terrain/Unity/PolyNatureValidation.cs` in a disposable Unity validation project to check the catalogue, HUD, generation, biome painting and placement.
