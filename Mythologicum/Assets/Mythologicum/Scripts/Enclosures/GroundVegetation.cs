using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Decorative ground cover; never occupies cells or interferes with physics queries.</summary>
    public sealed class GroundVegetation : IDisposable
    {
        private readonly SquareBuildGrid grid;
        private readonly EnvironmentGrid environment;
        private readonly GameObject root;
        private readonly Dictionary<Vector2Int, GameObject> cells = new Dictionary<Vector2Int, GameObject>();
        private int gridRevision = -1, environmentRevision = -1;
        private readonly Dictionary<Transform,float> baseHeights=new Dictionary<Transform,float>();
        private readonly Dictionary<Transform,Vector3> baseScales=new Dictionary<Transform,Vector3>();
        private readonly float thicketScale;
        private int terrainRevision = -1, habitatRevision = -1;
        private readonly Predicate<Vector2Int> blocked;

        public GroundVegetation(SquareBuildGrid grid, EnvironmentGrid environment, VegetationDefinition definition,Predicate<Vector2Int> blocked=null)
        {
            this.grid = grid;
            this.environment = environment;
            this.blocked=blocked;
            thicketScale=Mathf.Max(1,Resources.Load<TerrainArtDefinition>("Terrain/TerrainArt")?.thicketCoverScale??1.45f);
            root = new GameObject("Ground vegetation");
            if (definition == null) return;
            var random = new System.Random(definition.scatterSeed);
            for (int z = 0; z < grid.Depth; z++)
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell = new Vector2Int(x, z);
                    var patchRoot = new GameObject($"Ground cover [{x}, {z}]");
                    patchRoot.transform.SetParent(root.transform, false);
                    patchRoot.transform.position = grid.CellCenter(cell);
                    cells.Add(cell, patchRoot);
                    for (int i = 0; i < definition.patchesPerCell; i++)
                    {
                        double roll = random.NextDouble();
                        GameObject[] choices = roll < 0.6 ? definition.grasses : roll < 0.85 ? definition.herbs : definition.flowers;
                        if (choices == null || choices.Length == 0) continue;
                        GameObject prefab = choices[random.Next(choices.Length)];
                        if (prefab == null) continue;
                        float height = (float)(0.22 + random.NextDouble() * 0.26);
                        GameObject plant = VegetationVisuals.Create(prefab, patchRoot.transform, height,
                            (float)random.NextDouble() * 360f, false);
                        plant.transform.localPosition += new Vector3((float)(random.NextDouble() - 0.5) * grid.CellSize * 0.65f,
                            0.005f, (float)(random.NextDouble() - 0.5) * grid.CellSize * 0.65f);
                        baseHeights[plant.transform]=plant.transform.localPosition.y;
                        baseScales[plant.transform]=plant.transform.localScale;
                    }
                }
            Refresh();
        }

        public void Refresh()
        {
            if (gridRevision == grid.Revision && environmentRevision == environment.Revision) return;
            bool groundChanged=terrainRevision!=(grid.Terrain?.Revision??0);
            // Occupancy, scenery or several edits since the last frame require a full refresh.
            RectInt? region = null;
            if (gridRevision >= 0 && gridRevision + 1 == grid.Revision && environmentRevision == environment.Revision
                && habitatRevision + 1 == grid.Habitat.Revision)
                region = groundChanged ? grid.Terrain?.EditedCellsSince(terrainRevision)
                    : grid.Habitat.CellsSince(habitatRevision, terrainRevision);
            if (region.HasValue)
            {
                foreach (var cell in region.Value.allPositionsWithin)
                    if (cells.TryGetValue(cell, out var patch)) RefreshCell(cell, patch, groundChanged);
            }
            else foreach (var pair in cells) RefreshCell(pair.Key, pair.Value, groundChanged);
            gridRevision = grid.Revision;
            environmentRevision = environment.Revision;
            terrainRevision=grid.Terrain?.Revision??0;
            habitatRevision=grid.Habitat.Revision;
        }

        private void RefreshCell(Vector2Int cell, GameObject patch, bool groundChanged)
        {
            var parent = patch.transform;
            if (groundChanged) parent.position = grid.CellCenter(cell);
            var biome = grid.Habitat.BiomeAt(cell);
            for (int i = 0; i < parent.childCount; i++)
            {
                var plant = parent.GetChild(i);
                if (groundChanged)
                {
                    var p = plant.localPosition;
                    p.y = baseHeights[plant] + grid.GroundHeight(plant.position) - parent.position.y;
                    plant.localPosition = p;
                }
                var scale = baseScales[plant] * (biome == HabitatBiome.Thicket ? thicketScale : 1);
                if (plant.localScale != scale) plant.localScale = scale;
            }
            bool visible = grid.IsAvailable(cell) && environment.TreesAt(cell) == 0
                && (biome == HabitatBiome.Grass || biome == HabitatBiome.Thicket)
                && environment.GravestonesAt(cell) == 0 && !(blocked?.Invoke(cell) ?? false);
            if (patch.activeSelf != visible) patch.SetActive(visible);
        }

        public void Dispose() => UnityEngine.Object.Destroy(root);
    }
}
