using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mythologicum
{
    public enum ConstructedShelterKind { Cave, Burrow, Nest }
    [Serializable] public sealed class SavedShelter { public Vector2Int cell; public ConstructedShelterKind kind; public float height; }

    /// <summary>Persistent physical sites. Creatures can use any reachable site rather than owning an enclosure.</summary>
    public sealed class CreatureShelterRegistry
    {
        private readonly SquareBuildGrid grid;
        private readonly Dictionary<Vector2Int, ConstructedShelterKind> entries = new Dictionary<Vector2Int, ConstructedShelterKind>();
        // Saves store the full supporting tree height. Apply the inset once, including for older parks.
        private readonly Dictionary<Vector2Int, float> heights = new Dictionary<Vector2Int, float>();
        internal static float NestHeight(float treeHeight) => treeHeight - Mathf.Min(treeHeight * .1f, .5f);
        public float HeightAt(Vector2Int cell) => heights.TryGetValue(cell, out float value) ? NestHeight(value) : 0;
        public int Revision { get; private set; }
        public int CaveCapacity { get; }
        public int BurrowCapacity { get; }
        public IEnumerable<Vector2Int> Cells => entries.Keys;
        public CreatureShelterRegistry(SquareBuildGrid grid, int caveCapacity = 3, int burrowCapacity = 1)
        { this.grid = grid ?? throw new ArgumentNullException(nameof(grid)); CaveCapacity = Math.Max(1, caveCapacity); BurrowCapacity = Math.Max(1, burrowCapacity); }
        public bool Occupies(Vector2Int cell) => entries.ContainsKey(cell);
        public bool Contains(Vector2Int cell, ConstructedShelterKind kind) => entries.TryGetValue(cell, out var actual) && actual == kind;
        public bool TryAdd(Vector2Int cell, ConstructedShelterKind kind, float height = 0)
        {
            if (!Enum.IsDefined(typeof(ConstructedShelterKind), kind) || !grid.Contains(cell) || !grid.IsAvailable(cell)
                || !grid.GroundWalkable(cell) || entries.ContainsKey(cell) || float.IsNaN(height) || float.IsInfinity(height) || height < 0 || height > 50
                || kind != ConstructedShelterKind.Nest && height != 0) return false;
            entries.Add(cell, kind); heights[cell] = height; Revision++; return true;
        }
        public bool TryRemove(Vector2Int cell) { if (!entries.Remove(cell)) return false; heights.Remove(cell); Revision++; return true; }
        public List<SavedShelter> Capture()
        {
            var result = new List<SavedShelter>();
            foreach (var entry in entries) result.Add(new SavedShelter { cell = entry.Key, kind = entry.Value, height = heights[entry.Key] });
            result.Sort((a,b) => a.cell.y != b.cell.y ? a.cell.y.CompareTo(b.cell.y) : a.cell.x.CompareTo(b.cell.x));
            return result;
        }
        public static void ValidateSaved(IEnumerable<SavedShelter> saved, SquareBuildGrid grid)
        {
            if (saved == null) return;
            var cells = new HashSet<Vector2Int>();
            foreach (var entry in saved)
                if (entry == null || !Enum.IsDefined(typeof(ConstructedShelterKind), entry.kind) || !grid.Contains(entry.cell)
                    || !grid.IsAvailable(entry.cell) || !grid.GroundWalkable(entry.cell) || !cells.Add(entry.cell)
                    || float.IsNaN(entry.height) || float.IsInfinity(entry.height) || entry.height < 0 || entry.height > 50
                    || entry.kind != ConstructedShelterKind.Nest && entry.height != 0)
                    throw new InvalidDataException(Loc.Text("habitat.shelter.invalid_save"));
        }
    }
}
