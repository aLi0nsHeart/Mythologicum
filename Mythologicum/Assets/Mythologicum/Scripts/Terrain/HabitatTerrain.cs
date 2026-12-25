using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mythologicum
{
    public enum HabitatBiome { Grass, Dirt, Thicket, Stone, Sand, Swamp, Aquarium }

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
        public bool naturalWaterEnabled;
        public float naturalWaterLevel;
        public int version = 4;
        public List<SavedBiomeCell> biomes = new List<SavedBiomeCell>();
        public List<SavedWaterCell> water = new List<SavedWaterCell>();
        public List<SavedWaterCell> floors = new List<SavedWaterCell>();
    }

    /// <summary>One biome per tile, plus an independent water surface for constructed tanks. Legacy water imports as swamp.</summary>
    public sealed partial class HabitatTerrain
    {
        public const float ActiveWaterDepth = .05f;
        private readonly SquareBuildGrid grid;
        private readonly HabitatBiome[] biomes;
        private readonly bool[] painted;
        private readonly Dictionary<Vector2Int, float> tankWater = new Dictionary<Vector2Int, float>();
        private readonly Dictionary<Vector2Int, float> tankFloors = new Dictionary<Vector2Int, float>();
        public int WaterRevision { get; private set; }
        public int FloorRevision { get; private set; }
        public bool HasTankFloor(Vector2Int cell) => tankFloors.ContainsKey(cell);
        public float TankFloor(Vector2Int cell) => tankFloors.TryGetValue(cell, out float local) ? grid.Origin.y + local : float.NaN;
        public int Revision { get; private set; }
        public Vector2Int ChangedMinimum { get; private set; }
        public Vector2Int ChangedMaximum { get; private set; }
        // A terrain notification also advances Revision, but doesn't change any biome IDs.
        // Only use the last painted rectangle when it is the entire pending change.
        internal RectInt CellsSince(int previous, int previousTerrain)
        {
            if (previous < 0 || previous + 1 != Revision)
                return new RectInt(0, 0, grid.Width, grid.Depth);
            if (previousTerrain != (grid.Terrain?.Revision ?? 0)) return default;
            return new RectInt(ChangedMinimum, ChangedMaximum - ChangedMinimum + Vector2Int.one);
        }
        public event Action Changed;
        public HabitatTerrain(SquareBuildGrid grid)
        {
            this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
            int count = checked(grid.Width * grid.Depth);
            biomes = new HabitatBiome[count]; painted = new bool[count];
            if (grid.Terrain != null) grid.Terrain.Changed += () => {Revision++;RefreshNaturalWater();};
        }
        private int Index(Vector2Int cell) => cell.y * grid.Width + cell.x;
        public bool IsAquariumFloor(Vector2Int cell) => HasTankFloor(cell) || tankWater.ContainsKey(cell);
        public HabitatBiome BiomeAt(Vector2Int cell) => IsAquariumFloor(cell) ? HabitatBiome.Aquarium
            : grid.Contains(cell) ? biomes[Index(cell)] : HabitatBiome.Grass;
        public bool HasBiomeOverride(Vector2Int cell) => IsAquariumFloor(cell) || grid.Contains(cell) && painted[Index(cell)];
        public bool IsSwamp(Vector2Int cell) => grid.Contains(cell) && BiomeAt(cell) == HabitatBiome.Swamp;
        public bool IsAquaticHabitat(Vector2Int cell) => IsWater(cell) || IsSwamp(cell);
        public float HabitatSurfaceHeight(Vector2Int cell) => HasWaterSurface(cell) ? WaterLevel(cell) : IsSwamp(cell) ? grid.CellCenter(cell).y : float.NaN;
        public IEnumerable<Vector2Int> SwampCells
        {
            get { for (int z = 0; z < grid.Depth; z++) for (int x = 0; x < grid.Width; x++)
                { var cell = new Vector2Int(x, z); if (IsSwamp(cell)) yield return cell; } }
        }
        public bool HasWaterSurface(Vector2Int cell) => tankWater.ContainsKey(cell)||naturalWater.Contains(cell);
        public bool IsWater(Vector2Int cell) => WaterDepth(cell) > ActiveWaterDepth;
        public bool HasWater(Vector2Int cell) => IsWater(cell);
        public float WaterLevel(Vector2Int cell) => tankWater.TryGetValue(cell, out var level) ? grid.Origin.y + level : naturalWater.Contains(cell)?NaturalWaterLevel:float.NaN;
        public float WaterDepth(Vector2Int cell) => HasWaterSurface(cell)?Math.Max(0,WaterLevel(cell)-grid.CellCenter(cell).y):0;
        public IEnumerable<Vector2Int> WaterCells { get { foreach (var cell in WaterSurfaceCells) if (IsWater(cell)) yield return cell; } }
        public IEnumerable<Vector2Int> WaterSurfaceCells {get{foreach(var cell in tankWater.Keys)yield return cell;foreach(var cell in naturalWater)yield return cell;}}
        public IEnumerable<Vector2Int> AquaticCells
        {
            get { foreach (var cell in SwampCells) if (!IsWater(cell)) yield return cell; foreach (var cell in WaterCells) yield return cell; }
        }

        /// <summary>Explicit tank construction API. Tank floors derive an immutable aquarium biome.</summary>
        public bool CanApplyTankWaterSurfaces(IReadOnlyList<WaterSurfaceEdit> edits, out string reason)
        {
            reason = "";
            if (edits == null) { reason = Loc.Text("habitat.terrain.invalid_water"); return false; }
            foreach (var edit in edits)
                if (!grid.Contains(edit.Cell) || edit.HasSurface && (!Finite(edit.WorldLevel)
                    || grid.ContentAt(edit.Cell) != BuildCellContent.Empty || Math.Abs(edit.WorldLevel - grid.Origin.y) > 10000))
                { reason = Loc.Text("habitat.terrain.water_blocked"); return false; }
            return true;
        }
        public bool TryApplyTankWaterSurfaces(IReadOnlyList<WaterSurfaceEdit> edits, out string reason, float? worldFloor = null)
        {
            if (!CanApplyTankWaterSurfaces(edits, out reason)) return false;
            if (worldFloor.HasValue && (!Finite(worldFloor.Value) || Math.Abs(worldFloor.Value - grid.Origin.y) > 10000))
            { reason = Loc.Text("habitat.terrain.invalid_water"); return false; }
            if (worldFloor.HasValue) foreach (var edit in edits)
                if (edit.HasSurface && worldFloor.Value >= edit.WorldLevel)
                { reason = Loc.Text("habitat.terrain.invalid_water"); return false; }
            var minimum = new Vector2Int(grid.Width, grid.Depth); var maximum = new Vector2Int(-1, -1);
            bool floorChanged = false, waterChanged = false;
            foreach (var edit in edits)
            {
                float local = edit.WorldLevel - grid.Origin.y;
                if (worldFloor.HasValue && edit.HasSurface)
                {
                    float floor = worldFloor.Value - grid.Origin.y;
                    if (!tankFloors.TryGetValue(edit.Cell, out float oldFloor) || oldFloor != floor)
                    { tankFloors[edit.Cell] = floor; floorChanged = true; Include(edit.Cell, ref minimum, ref maximum); }
                }
                if (edit.HasSurface)
                {
                    if (tankWater.TryGetValue(edit.Cell, out float old) && old == local) continue;
                    tankWater[edit.Cell] = local;
                }
                else if (!tankWater.Remove(edit.Cell)) continue;
                waterChanged = true;
                Include(edit.Cell, ref minimum, ref maximum);
            }
            if (floorChanged) FloorRevision++;
            if (waterChanged) WaterRevision++;
            if (maximum.x >= 0) Touch(minimum, maximum);
            RefreshNaturalWater();
            return true;
        }

        public bool PaintBiome(Vector2 center, float radius, HabitatBiome biome, Predicate<Vector2Int> canEdit, out string reason)
        {
            reason = "";
            if (!ValidBrush(center, radius) || !Enum.IsDefined(typeof(HabitatBiome), biome) || biome == HabitatBiome.Aquarium)
            { reason = Loc.Text("habitat.terrain.invalid_brush"); return false; }
            bool changed = false; var minimum = new Vector2Int(grid.Width, grid.Depth); var maximum = new Vector2Int(-1, -1);
            foreach (var cell in BrushCells(center, radius))
            {
                if (IsAquariumFloor(cell)) continue;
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
                if (!grid.Contains(edit.Cell) || IsAquariumFloor(edit.Cell) || edit.HasSurface && (!Finite(edit.WorldLevel)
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
            var saved = new SavedHabitatTerrain{naturalWaterEnabled=NaturalWaterEnabled,naturalWaterLevel=NaturalWaterLevel-grid.Origin.y};
            for (int z = 0; z < grid.Depth; z++) for (int x = 0; x < grid.Width; x++)
            {
                var cell = new Vector2Int(x, z); int index = Index(cell);
                if (painted[index] && !IsAquariumFloor(cell)) saved.biomes.Add(new SavedBiomeCell { cell = cell, biome = biomes[index] });
                if (tankWater.TryGetValue(cell, out float level)) saved.water.Add(new SavedWaterCell { cell = cell, level = level });
                if (tankFloors.TryGetValue(cell, out float floor)) saved.floors.Add(new SavedWaterCell { cell = cell, level = floor });
            }
            return saved;
        }
        public static void ValidateSave(SavedHabitatTerrain saved, int width, int depth)
        {
            if (saved == null) return;
            if(saved.naturalWaterEnabled&&(!Finite(saved.naturalWaterLevel)||Math.Abs(saved.naturalWaterLevel)>10000))throw new InvalidDataException(Loc.Text("habitat.terrain.invalid_save"));
            if ((saved.version < 1 || saved.version > 4) || width < 1 || depth < 1 || saved.biomes == null || saved.water == null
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
            if (saved.floors != null)
            {
                if (saved.floors.Count > width * depth) throw new InvalidDataException(Loc.Text("habitat.terrain.invalid_save"));
                unique.Clear();
                foreach (var item in saved.floors)
                    if (item == null || !Contains(item.cell) || !Finite(item.level) || Math.Abs(item.level) > 10000f || !unique.Add(item.cell))
                        throw new InvalidDataException(Loc.Text("habitat.terrain.invalid_save"));
            }
        }
        public void Restore(SavedHabitatTerrain saved)
        {
            ValidateSave(saved, grid.Width, grid.Depth);
            Array.Clear(painted, 0, painted.Length); Array.Clear(biomes, 0, biomes.Length);
            tankWater.Clear(); WaterRevision++;
            tankFloors.Clear(); FloorRevision++;
            if (saved != null)
            {
                foreach (var item in saved.biomes) { int index = Index(item.cell); painted[index] = true; biomes[index] = item.biome; }
                foreach (var item in saved.water)
                    if (saved.version >= 3) tankWater.Add(item.cell, item.level);
                    else { int index = Index(item.cell); painted[index] = true; biomes[index] = HabitatBiome.Swamp; }
                if (saved.version >= 4 && saved.floors != null) foreach (var item in saved.floors) tankFloors.Add(item.cell, item.level);
            }
            Touch(Vector2Int.zero, new Vector2Int(grid.Width - 1, grid.Depth - 1));
            ConfigureNaturalWater(saved?.naturalWaterEnabled==true,grid.Origin.y+(saved?.naturalWaterLevel??0));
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
