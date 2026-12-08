using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public readonly struct EnvironmentStats
    {
        public int Tiles { get; }
        public float Area { get; }
        public float ForestArea { get; }
        public float ForestPercent => Area > 0f ? ForestArea / Area * 100f : 0f;
        public int TreeCount { get; }
        public int GravestoneCount { get; }
        public int ScarecrowCount { get; }
        public int OpenTiles { get; }
        public float OpenArea { get; }
        public float OpenPercent => Tiles > 0 ? OpenTiles * 100f / Tiles : 0f;
        public int WaterTiles { get; }
        public float WaterArea { get; }
        public float WaterPercent => Tiles > 0 ? WaterTiles * 100f / Tiles : 0f;
        public int DryTiles => Tiles - WaterTiles;
        public float DryArea => Area - WaterArea;
        private readonly int grassTiles, dirtTiles, thicketTiles, stoneTiles, sandTiles, aquariumTiles;
        public EnvironmentStats(int tiles, float area, float forestArea)
            : this(tiles, area, forestArea, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0) { }
        internal EnvironmentStats(int tiles, float area, float forestArea, int trees, int graves, int scarecrows,
            int openTiles, int waterTiles, int grass, int dirt, int thicket, int stone, int sand, int aquarium = 0)
        {
            Tiles = tiles; Area = area; ForestArea = forestArea;
            TreeCount = trees; GravestoneCount = graves; ScarecrowCount = scarecrows;
            OpenTiles = openTiles; WaterTiles = waterTiles;
            float cellArea = tiles > 0 ? area / tiles : 0;
            OpenArea = openTiles * cellArea; WaterArea = waterTiles * cellArea;
            grassTiles = grass; dirtTiles = dirt; thicketTiles = thicket; stoneTiles = stone; sandTiles = sand;
            aquariumTiles = aquarium;
        }
        /// <summary>Exclusive tile biomes sum to 100%; blending is visual only.</summary>
        public float BiomePercent(HabitatBiome biome)
        {
            int count = biome == HabitatBiome.Grass ? grassTiles : biome == HabitatBiome.Dirt ? dirtTiles
                : biome == HabitatBiome.Thicket ? thicketTiles : biome == HabitatBiome.Stone ? stoneTiles
                : biome == HabitatBiome.Sand ? sandTiles : biome == HabitatBiome.Swamp ? WaterTiles - aquariumTiles
                : biome == HabitatBiome.Aquarium ? aquariumTiles : 0;
            return Tiles > 0 ? count * 100f / Tiles : 0;
        }
    }

    /// <summary>Environment exists across the whole map, independently of fences or creature ownership.</summary>
    public sealed class EnvironmentGrid
    {
        private readonly SquareBuildGrid grid;
        private readonly float forestCoveragePerTree;
        private readonly Dictionary<Vector2Int, float> forest = new Dictionary<Vector2Int, float>();
        private readonly HashSet<Vector2Int> trees = new HashSet<Vector2Int>();
        private readonly Dictionary<Vector2Int, float> treeHeights = new Dictionary<Vector2Int, float>();
        public IEnumerable<Vector2Int> TreeCells => trees;
        public float TreeHeightAt(Vector2Int cell) => trees.Contains(cell) ? treeHeights.TryGetValue(cell, out float value) ? value : 3.4f : 0;
        public void SetTreeHeight(Vector2Int cell, float height)
        { if (trees.Contains(cell) && !float.IsNaN(height) && !float.IsInfinity(height)) { treeHeights[cell] = Math.Max(.1f, height); Revision++; } }
        private readonly HashSet<Vector2Int> gravestones = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> scarecrows = new HashSet<Vector2Int>();
        public IReadOnlyCollection<Vector2Int> ScarecrowCells => scarecrows;
        public int Revision { get; private set; }
        public EnvironmentGrid(SquareBuildGrid grid, float forestCoveragePerTree = .5f)
        {
            this.grid = grid;
            this.forestCoveragePerTree = float.IsNaN(forestCoveragePerTree) || float.IsInfinity(forestCoveragePerTree)
                ? .5f : Math.Max(0f, Math.Min(1f, forestCoveragePerTree));
        }

        public int TreesAt(Vector2Int cell) => trees.Contains(cell) ? 1 : 0;
        public int GravestonesAt(Vector2Int cell) => gravestones.Contains(cell) ? 1 : 0;
        public int ScarecrowsAt(Vector2Int cell) => scarecrows.Contains(cell) ? 1 : 0;

        public bool AddScarecrow(Vector2Int cell)
        {
            if (!grid.Contains(cell) || trees.Contains(cell) || gravestones.Contains(cell) || !scarecrows.Add(cell)) return false;
            Revision++;
            return true;
        }

        public bool RemoveScarecrow(Vector2Int cell)
        {
            if (!scarecrows.Remove(cell)) return false;
            Revision++;
            return true;
        }

        public bool AddGravestone(Vector2Int cell)
        {
            if (!grid.Contains(cell) || trees.Contains(cell) || scarecrows.Contains(cell) || !gravestones.Add(cell)) return false;
            Revision++;
            return true;
        }

        public bool RemoveGravestone(Vector2Int cell)
        {
            if (!gravestones.Remove(cell)) return false;
            Revision++;
            return true;
        }

        public int TreeCount(IEnumerable<Vector2Int> cells)
        {
            int count = 0;
            var visited = new HashSet<Vector2Int>();
            foreach (Vector2Int cell in cells)
                if (visited.Add(cell) && trees.Contains(cell)) count++;
            return count;
        }

        public bool AddTree(Vector2Int cell)
        {
            if (!grid.Contains(cell) || gravestones.Contains(cell) || scarecrows.Contains(cell) || !trees.Add(cell)) return false;
            Revision++;
            return true;
        }

        public bool RemoveTree(Vector2Int cell)
        {
            if (!trees.Remove(cell)) return false;
            treeHeights.Remove(cell);
            Revision++;
            return true;
        }

        public void SetForestCoverage(Vector2Int cell, float fraction)
        {
            if (!grid.Contains(cell) || float.IsNaN(fraction) || fraction < 0f || fraction > 1f)
                throw new ArgumentOutOfRangeException(nameof(fraction));
            if (forest.TryGetValue(cell, out float old) && old == fraction) return;
            forest[cell] = fraction;
            Revision++;
        }

        public EnvironmentStats Sample(IEnumerable<Vector2Int> cells)
        {
            int count = 0;
            float forestTiles = 0f;
            foreach (Vector2Int cell in cells)
            {
                if (!grid.Contains(cell)) continue;
                count++;
                forest.TryGetValue(cell, out float value);
                // Authored ground coverage and constructed trees are independent layers.
                // Demolishing a tree must restore the underlying environment exactly.
                forestTiles += Math.Min(1f, value + (trees.Contains(cell) ? forestCoveragePerTree : 0f));
            }
            float cellArea = grid.CellSize * grid.CellSize;
            return new EnvironmentStats(count, count * cellArea, forestTiles * cellArea);
        }

        /// <summary>Whole-enclosure inventory, sampled only when its geometry or environment changes.</summary>
        public EnvironmentStats SampleEnclosure(IEnumerable<Vector2Int> cells, Func<Vector2Int, bool> occupied = null)
        {
            int count = 0, treeCount = 0, graveCount = 0, scarecrowCount = 0, openCount = 0, waterCount = 0;
            int grass = 0, dirt = 0, thicket = 0, stone = 0, sand = 0, aquarium = 0;
            float forestTiles = 0;
            foreach (var cell in cells)
            {
                if (!grid.Contains(cell)) continue;
                count++;
                bool tree = trees.Contains(cell), grave = gravestones.Contains(cell), scarecrow = scarecrows.Contains(cell);
                if (tree) treeCount++;
                if (grave) graveCount++;
                if (scarecrow) scarecrowCount++;
                forest.TryGetValue(cell, out float value);
                forestTiles += Math.Min(1f, value + (tree ? forestCoveragePerTree : 0));
                switch (grid.Habitat.BiomeAt(cell))
                {
                    case HabitatBiome.Grass: grass++; break;
                    case HabitatBiome.Dirt: dirt++; break;
                    case HabitatBiome.Thicket: thicket++; break;
                    case HabitatBiome.Stone: stone++; break;
                    case HabitatBiome.Sand: sand++; break;
                    case HabitatBiome.Swamp: waterCount++; break;
                    case HabitatBiome.Aquarium: waterCount++; aquarium++; break;
                }
                if (!tree && !grave && !scarecrow && grid.IsAvailable(cell) && grid.GroundWalkable(cell)
                    && !(occupied?.Invoke(cell) ?? false)) openCount++;
            }
            float cellArea = grid.CellSize * grid.CellSize;
            return new EnvironmentStats(count, count * cellArea, forestTiles * cellArea, treeCount, graveCount,
                scarecrowCount, openCount, waterCount, grass, dirt, thicket, stone, sand, aquarium);
        }

        // Future creatures can sample their surroundings anywhere, even outside all enclosures.
        public EnvironmentStats SampleAround(Vector2Int center, int radius)
        {
            if (radius < 0) throw new ArgumentOutOfRangeException(nameof(radius));
            var cells = new List<Vector2Int>();
            for (int x = Math.Max(0, center.x - radius); x <= Math.Min(grid.Width - 1, center.x + radius); x++)
            for (int z = Math.Max(0, center.y - radius); z <= Math.Min(grid.Depth - 1, center.y + radius); z++)
                if ((long)(x - center.x) * (x - center.x) + (long)(z - center.y) * (z - center.y) <= (long)radius * radius)
                    cells.Add(new Vector2Int(x, z));
            return Sample(cells);
        }
    }
}
