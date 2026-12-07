using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Explicit plant-backed grazing availability; ground textures never provide food.</summary>
    public sealed class GrazingField
    {
        private readonly SquareBuildGrid grid;
        private readonly Dictionary<Vector2Int, float> recoversAt = new Dictionary<Vector2Int, float>();
        private readonly float regrowthSeconds;
        private readonly Func<Vector2Int,bool> plantAt;
        public GrazingField(SquareBuildGrid grid, float regrowthSeconds = 20f, Func<Vector2Int,bool> plantAt = null)
        { this.grid = grid; this.regrowthSeconds = Math.Max(0f, regrowthSeconds); this.plantAt=plantAt; }

        public bool HasFood(Vector2Int cell, float now) => grid.Contains(cell)
            && (grid.ContentAt(cell) == BuildCellContent.Empty || grid.ContentAt(cell)==BuildCellContent.ForagePlant)
            && !grid.Habitat.IsWater(cell) && (plantAt?.Invoke(cell) ?? false)
            && (!recoversAt.TryGetValue(cell, out float ready) || now >= ready);

        public bool TryConsume(Vector2Int cell, float now)
        {
            if (!HasFood(cell, now)) return false;
            recoversAt[cell] = now + regrowthSeconds;
            return true;
        }
    }
}
