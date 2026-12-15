# Smooth visual biome transitions

Select `Assets/Mythologicum/Resources/Terrain/TerrainArt.asset`. Its **Visual biome transitions** section controls the appearance of biome edges, including existing saved parks.

- **Biome Border Blend**: radius in tiles of the rounded blend, default 1.6. Larger values create wider feathering; smaller values make painted regions more sharply defined. Very small isolated painted patches appear softer than broad regions.
- **Biome Blend Warp**: how far the shader can gently bend a boundary, in tiles, default 0.28. Zero retains rounded blending with regular outlines. This moves the visual transition only.
- **Biome Blend Noise Scale**: the size in metres of the broad undulations, default 5. Larger values make longer, gentler curves.
- **Biome Blend Pixels Per Tile**: resolution of the visual weight maps, default 4. Higher values increase memory and paint-update cost. Four is sufficient for ordinary views.

These four controls apply live in Play mode. Follow the normal Unity workflow for keeping asset edits. Terrain materials and their existing designer color/UV overrides remain separate from the blend controls.

## Gameplay and saving

Every tile still stores exactly one biome. Creature preferences, habitat percentages, painting and saves all use that exclusive biome ID. Render weights are derived from the IDs when loading a park and are never saved as habitat state. This change works on existing parks; no new map is required.

Constructed aquarium floors keep their dedicated material and exact structural boundary. Warped land transitions do not spread onto their excavated floors.

## Rendering and performance

The renderer derives two small RGBA weight maps using a compact radial kernel. This rounds corners and creates diagonal transitions rather than interpolating narrow horizontal and vertical strips. World-space shader noise gently curves their outlines. All terrain chunks share the maps, so blends remain continuous across chunk seams.

At default resolution, a 72 x 72 tile park uses two 288 x 288 weight textures, about 648 KiB of GPU texture data, plus reusable CPU upload buffers. Painting recalculates only the affected kernel region and uploads the two small textures. Unchanged frames do not rebuild or upload them. Terrain height changes alone do not rebuild weights when biome IDs remain the same. There are no new renderers, colliders, physics updates or terrain mesh rebuilds for biome painting.

The shader reads two blend maps and the exact tile ID mask, instead of four neighboring ID samples; its seven ground texture samples remain unchanged. The added boundary noise is shader arithmetic, with no animated CPU work.

Native verification: `Tests/Terrain/Unity/BiomeBlendingNativeChecks.cs`, run only inside a disposable `LocalCache` project. It checks actual imported settings, wide and diagonal blending, weight normalization, exclusive IDs, local paint updates, unchanged-frame caching, live tuning, aquarium masks and actual scene save/load. It also captures overview and close-up screenshots.
