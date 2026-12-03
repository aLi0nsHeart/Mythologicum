using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mythologicum
{
    public enum HabitatBiome { Grass, Dirt, Thicket, Stone, Sand, Swamp }

    public readonly struct WaterSurfaceEdit
    {
        public Vector2Int Cell { get; }
        public bool HasSurface { get; }
        public float WorldLevel { get; }
        public WaterSurfaceEdit(Vector2Int cell, bool hasSurface, float worldLevel = 0)
        { Cell = cell; HasSurface = hasSurface; WorldLevel = worldLevel; }
    }

    [Serializable] public sealed class SavedBiomeCell
    {
        public Vector2Int cell;
        public HabitatBiome biome;
    }
    [Serializable] public sealed class SavedWaterCell
    {
        public Vector2Int cell;
        // Surface elevation relative to the map origin; the seabed remains ordinary terrain.
        public float level;
    }
    [Serializable] public sealed class SavedHabitatTerrain
    {
        public int version = 2;
        public List<SavedBiomeCell> biomes = new List<SavedBiomeCell>();
        public List<SavedWaterCell> water = new List<SavedWaterCell>();
    }

    /// <summary>One authoritative biome per tile. Legacy water imports as swamp without excavating ground.</summary>
    public sealed class HabitatTerrain
    {
        public const float ActiveWaterDepth = .05f;
        private readonly SquareBuildGrid grid;
        private readonly HabitatBiome[] biomes;
        private readonly bool[] painted;
        public int Revision { get; private set; }
        public Vector2Int ChangedMinimum { get; private set; }
        public Vector2Int ChangedMaximum { get; private set; }
        public event Action Changed;
        public HabitatTerrain(SquareBuildGrid grid)
        {
            this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
            int count = checked(grid.Width * grid.Depth);
            biomes = new HabitatBiome[count]; painted = new bool[count];
            if (grid.Terrain != null) grid.Terrain.Changed += () => Revision++;
        }
        private int Index(Vector2Int cell) => cell.y * grid.Width + cell.x;
        public HabitatBiome BiomeAt(Vector2Int cell) => grid.Contains(cell) ? biomes[Index(cell)] : HabitatBiome.Grass;
        public bool HasBiomeOverride(Vector2Int cell) => grid.Contains(cell) && painted[Index(cell)];
        public bool IsSwamp(Vector2Int cell) => grid.Contains(cell) && BiomeAt(cell) == HabitatBiome.Swamp;
        public float HabitatSurfaceHeight(Vector2Int cell) => IsSwamp(cell) ? grid.CellCenter(cell).y : float.NaN;
        public IEnumerable<Vector2Int> SwampCells
        {
            get { for (int z = 0; z < grid.Depth; z++) for (int x = 0; x < grid.Width; x++)
                { var cell = new Vector2Int(x, z); if (IsSwamp(cell)) yield return cell; } }
        }
        // Compatibility for old callers/save fixtures. There are no physical water surfaces.
        public bool HasWaterSurface(Vector2Int cell) => false;
        public bool IsWater(Vector2Int cell) => false;
        public bool HasWater(Vector2Int cell) => false;
        public float WaterLevel(Vector2Int cell) => HabitatSurfaceHeight(cell);
        public float WaterDepth(Vector2Int cell) => 0f;
        public IEnumerable<Vector2Int> WaterCells { get { yield break; } }
        public IEnumerable<Vector2Int> WaterSurfaceCells { get { yield break; } }

        public bool PaintBiome(Vector2 center, float radius, HabitatBiome biome, Predicate<Vector2Int> canEdit, out string reason)
        {
            reason = "";
            if (!ValidBrush(center, radius) || !Enum.IsDefined(typeof(HabitatBiome), biome))
            { reason = Loc.Text("habitat.terrain.invalid_brush"); return false; }
            bool changed = false; var minimum = new Vector2Int(grid.Width, grid.Depth); var maximum = new Vector2Int(-1, -1);
            foreach (var cell in BrushCells(center, radius))
            {
                if (!(canEdit?.Invoke(cell) ?? (grid.ContentAt(cell) == BuildCellContent.Empty))) continue;
                int index = Index(cell);
                if (painted[index] && biomes[index] == biome) continue;
                painted[index] = true; biomes[index] = biome; changed = true; Include(cell, ref minimum, ref maximum);
            }
            if (changed) Touch(minimum, maximum);
            return changed;
        }

        // Retired water-writing APIs import to swamp for legacy tools and save migrations.
        // They never dig, flood, or create a separate water layer.
        public bool AddWater(Vector2 center, float radius, float worldLevel, float depth, Predicate<Vector2Int> canEdit, out string reason)
            => PaintBiome(center, radius, HabitatBiome.Swamp, canEdit, out reason);
        public bool RemoveWater(Vector2 center, float radius, Predicate<Vector2Int> canEdit, out string reason)
            => PaintBiome(center, radius, HabitatBiome.Grass, cell => IsSwamp(cell) && (canEdit?.Invoke(cell) ?? true), out reason);
        public bool TrySetWater(Vector2Int cell, float worldLevel)
            => grid.Contains(cell) && Finite(worldLevel) && Math.Abs(worldLevel - grid.Origin.y) <= 10000f
                && PaintBiome(new Vector2(cell.x + .5f, cell.y + .5f), .49f, HabitatBiome.Swamp, null, out _);
        public bool TryApplyWaterSurfaces(IReadOnlyList<WaterSurfaceEdit> edits, out string reason)
        {
            reason = "";
            if (edits == null) { reason = Loc.Text("habitat.terrain.invalid_brush"); return false; }
            foreach (var edit in edits)
                if (!grid.Contains(edit.Cell) || edit.HasSurface && (!Finite(edit.WorldLevel)
                    || grid.ContentAt(edit.Cell) != BuildCellContent.Empty || Math.Abs(edit.WorldLevel - grid.Origin.y) > 10000f))
                { reason = Loc.Text("habitat.terrain.invalid_brush"); return false; }
            var minimum = new Vector2Int(grid.Width, grid.Depth); var maximum = new Vector2Int(-1, -1);
            foreach (var edit in edits)
            {
                int index = Index(edit.Cell);
                var biome = edit.HasSurface ? HabitatBiome.Swamp : HabitatBiome.Grass;
                if (!edit.HasSurface && !IsSwamp(edit.Cell) || painted[index] && biomes[index] == biome) continue;
                painted[index] = true; biomes[index] = biome; Include(edit.Cell, ref minimum, ref maximum);
            }
            if (maximum.x >= 0) Touch(minimum, maximum);
            return true;
        }

        public SavedHabitatTerrain Capture()
        {
            var saved = new SavedHabitatTerrain();
            for (int z = 0; z < grid.Depth; z++) for (int x = 0; x < grid.Width; x++)
            {
                var cell = new Vector2Int(x, z); int index = Index(cell);
                if (painted[index]) saved.biomes.Add(new SavedBiomeCell { cell = cell, biome = biomes[index] });
            }
            return saved;
        }
        public static void ValidateSave(SavedHabitatTerrain saved, int width, int depth)
        {
            if (saved == null) return;
            if ((saved.version != 1 && saved.version != 2) || width < 1 || depth < 1 || saved.biomes == null || saved.water == null
                || saved.biomes.Count > width * depth || saved.water.Count > width * depth)
                throw new InvalidDataException(Loc.Text("habitat.terrain.invalid_save"));
            bool Contains(Vector2Int cell) => cell.x >= 0 && cell.y >= 0 && cell.x < width && cell.y < depth;
            var unique = new HashSet<Vector2Int>();
            foreach (var item in saved.biomes)
                if (item == null || !Contains(item.cell) || !Enum.IsDefined(typeof(HabitatBiome), item.biome) || !unique.Add(item.cell))
                    throw new InvalidDataException(Loc.Text("habitat.terrain.invalid_save"));
            unique.Clear();
            foreach (var item in saved.water)
                if (item == null || !Contains(item.cell) || !Finite(item.level) || Math.Abs(item.level) > 10000f || !unique.Add(item.cell))
                    throw new InvalidDataException(Loc.Text("habitat.terrain.invalid_save"));
        }
        public void Restore(SavedHabitatTerrain saved)
        {
            ValidateSave(saved, grid.Width, grid.Depth);
            Array.Clear(painted, 0, painted.Length); Array.Clear(biomes, 0, biomes.Length);
            if (saved != null)
            {
                foreach (var item in saved.biomes) { int index = Index(item.cell); painted[index] = true; biomes[index] = item.biome; }
                foreach (var item in saved.water) { int index = Index(item.cell); painted[index] = true; biomes[index] = HabitatBiome.Swamp; }
            }
            Touch(Vector2Int.zero, new Vector2Int(grid.Width - 1, grid.Depth - 1));
        }
        private bool ValidBrush(Vector2 center, float radius) => Finite(center.x) && Finite(center.y) && Finite(radius) && radius > 0f
            && radius <= Math.Max(grid.Width, grid.Depth) * 2 && center.x >= 0 && center.y >= 0 && center.x <= grid.Width && center.y <= grid.Depth;
        private IEnumerable<Vector2Int> BrushCells(Vector2 center, float radius)
        {
            for (int z = Math.Max(0, (int)Math.Floor(center.y - radius)); z <= Math.Min(grid.Depth - 1, (int)Math.Floor(center.y + radius)); z++)
            for (int x = Math.Max(0, (int)Math.Floor(center.x - radius)); x <= Math.Min(grid.Width - 1, (int)Math.Floor(center.x + radius)); x++)
            {
                float dx = x + .5f - center.x, dz = z + .5f - center.y;
                if (dx * dx + dz * dz < radius * radius) yield return new Vector2Int(x, z);
            }
        }
        private static void Include(Vector2Int cell, ref Vector2Int minimum, ref Vector2Int maximum)
        { minimum = Vector2Int.Min(minimum, cell); maximum = Vector2Int.Max(maximum, cell); }
        private void Touch(Vector2Int minimum, Vector2Int maximum)
        { ChangedMinimum = minimum; ChangedMaximum = maximum; Revision++; Changed?.Invoke(); }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
