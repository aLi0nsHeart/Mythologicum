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
        private readonly VegetationDefinition definition;
        private readonly Dictionary<Vector2Int, VegetationDefinition.GroundCover> populated = new();
        private readonly float thicketScale;
        private int terrainRevision = -1, habitatRevision = -1;
        private readonly Predicate<Vector2Int> blocked;

        public GroundVegetation(SquareBuildGrid grid, EnvironmentGrid environment, VegetationDefinition definition,Predicate<Vector2Int> blocked=null)
        {
            this.grid = grid;
            this.environment = environment;
            this.definition = definition;
            this.blocked=blocked;
            thicketScale=Mathf.Max(1,Resources.Load<TerrainArtDefinition>("Terrain/TerrainArt")?.thicketCoverScale??1.45f);
            root = new GameObject("Ground vegetation");
            if (definition == null) return;
            for (int z = 0; z < grid.Depth; z++)
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell = new Vector2Int(x, z);
                    var patchRoot = new GameObject($"Ground cover [{x}, {z}]");
                    patchRoot.transform.SetParent(root.transform, false);
                    patchRoot.transform.position = grid.CellCenter(cell);
                    cells.Add(cell, patchRoot);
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
            var habitat = grid.Habitat;
            var biome = habitat.BiomeAt(cell);
            bool water = habitat.IsWater(cell);
            bool pond = water && biome != HabitatBiome.Aquarium;
            bool available = (water || grid.Terrain?.IsCliff(cell) != true) && grid.IsAvailable(cell, water) && environment.TreesAt(cell) == 0
                && environment.GravestonesAt(cell) == 0 && !(blocked?.Invoke(cell) ?? false);
            if (biome == HabitatBiome.Aquarium && !water) available = false;

            VegetationDefinition.GroundCover cover = null;
            foreach (var option in definition.cover)
                if (option.pond == pond && (pond || option.biome == biome)) { cover = option; break; }
            bool visible = available && (cover != null || biome == HabitatBiome.Grass || biome == HabitatBiome.Thicket);
            bool revealed = visible && !patch.activeSelf;
            if (patch.activeSelf != visible) patch.SetActive(visible);
            if (!visible) return;

            // Pool the patch slots. Repainting only swaps the affected cells' shared artwork.
            if (!populated.TryGetValue(cell, out var previous) || previous != cover)
            {
                Populate(parent, cell, cover, biome);
                populated[cell] = cover;
                groundChanged = true;
            }
            if (!groundChanged && !revealed && !water) return;
            for (int i = 0; i < parent.childCount; i++)
            {
                var plant = parent.GetChild(i);
                if (!plant.gameObject.activeSelf) continue;
                var p = plant.position;
                p.y = (pond ? habitat.WaterLevel(cell) : grid.GroundHeight(p)) + .005f;
                plant.position = p;
                if (water && !pond)
                {
                    var mesh = plant.GetComponent<MeshFilter>().sharedMesh;
                    float target = Mathf.Min(PlantHeight(cover, cell, i), habitat.WaterDepth(cell) * .8f);
                    plant.localScale = Vector3.one * Scale(mesh, target);
                }
            }
        }

        private float PlantHeight(VegetationDefinition.GroundCover cover, Vector2Int cell, int index)
        {
            var range = cover?.heights ?? new Vector2(.22f, .48f);
            return Mathf.Lerp(range.x, range.y, NatureGeneration.Hash(cell.x, cell.y, definition.scatterSeed + index * 71));
        }

        private float Scale(Mesh mesh, float height)
        {
            var size = mesh.bounds.size;
            return Mathf.Min(height / Mathf.Max(.01f, size.y), grid.CellSize * .78f / Mathf.Max(.01f, Mathf.Max(size.x, size.z)));
        }

        private void Populate(Transform parent, Vector2Int cell, VegetationDefinition.GroundCover cover, HabitatBiome biome)
        {
            int seed = definition.scatterSeed ^ (grid.Terrain?.Seed ?? 0);
            for (int i = 0; i < definition.patchesPerCell; i++)
            {
                float Roll(int salt) => NatureGeneration.Hash(cell.x, cell.y, seed + i * 41 + salt);
                var choices = cover?.plants ?? definition.grasses;
                if (biome == HabitatBiome.Grass && cover?.pond != true)
                    choices = Roll(2) < .14f ? definition.flowers : Roll(2) < .26f ? definition.herbs : choices;
                bool active = choices != null && choices.Length > 0 && Roll(1) < (cover?.density ?? 1);
                var slot = i < parent.childCount ? parent.GetChild(i).gameObject :
                    new GameObject("Ground plant", typeof(MeshFilter), typeof(MeshRenderer));
                if (slot.transform.parent != parent) slot.transform.SetParent(parent, false);
                slot.SetActive(active);
                if (!active) continue;
                var source = choices[Mathf.Min(choices.Length - 1, (int)(Roll(3) * choices.Length))];
                var filter = source != null ? source.GetComponent<MeshFilter>() : null;
                if (filter == null) { slot.SetActive(false); continue; }
                var mesh = filter.sharedMesh;
                slot.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = slot.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                float height = PlantHeight(cover, cell, i);
                if (biome == HabitatBiome.Thicket && cover?.pond != true) height *= thicketScale;
                slot.transform.localScale = Vector3.one * Scale(mesh, height);
                slot.transform.localRotation = Quaternion.Euler(0, Roll(4) * 360, 0);
                slot.transform.localPosition = new Vector3(Roll(5) - .5f, 0, Roll(6) - .5f) * (grid.CellSize * .65f);
            }
        }

        public void Dispose() => UnityEngine.Object.Destroy(root);
    }
}
