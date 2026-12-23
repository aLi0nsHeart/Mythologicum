using System;
using UnityEngine;

namespace Mythologicum
{
    public enum TerrainBrushMode { Raise, Lower, Smooth, Flatten, Water, RemoveWater, Grass, Dirt, Thicket, Stone, Sand, Swamp }

    /// <summary>Pure circular brush falloff and bounded movement toward a sampled target.</summary>
    public static class TerrainBrushRules
    {
        // Retired Water/RemoveWater enum values stay reserved for compatibility.
        public static readonly TerrainBrushMode[] Available = { TerrainBrushMode.Raise, TerrainBrushMode.Lower,
            TerrainBrushMode.Smooth, TerrainBrushMode.Flatten, TerrainBrushMode.Grass, TerrainBrushMode.Dirt,
            TerrainBrushMode.Thicket, TerrainBrushMode.Stone, TerrainBrushMode.Sand, TerrainBrushMode.Swamp };
        public static bool IsSculpting(TerrainBrushMode mode) => mode == TerrainBrushMode.Raise
            || mode == TerrainBrushMode.Lower || mode == TerrainBrushMode.Smooth || mode == TerrainBrushMode.Flatten;
        public static bool TryBiome(TerrainBrushMode mode, out HabitatBiome biome)
        {
            biome = HabitatBiome.Grass;
            switch (mode)
            {
                case TerrainBrushMode.Grass: biome = HabitatBiome.Grass; return true;
                case TerrainBrushMode.Dirt: biome = HabitatBiome.Dirt; return true;
                case TerrainBrushMode.Thicket: biome = HabitatBiome.Thicket; return true;
                case TerrainBrushMode.Stone: biome = HabitatBiome.Stone; return true;
                case TerrainBrushMode.Sand: biome = HabitatBiome.Sand; return true;
                case TerrainBrushMode.Swamp: biome = HabitatBiome.Swamp; return true;
                default: return false;
            }
        }

        // A small circle can fit between all samples. Snap precision brushes to
        // a single height vertex for sculpting or the hovered tile for painting.
        public static Vector2 SnapCenter(Vector2 center, float radius, TerrainBrushMode mode)
        {
            if (radius * radius > .5f) return center;
            if (IsSculpting(mode))
                return new Vector2((float)Math.Floor(center.x + .5f), (float)Math.Floor(center.y + .5f));
            return new Vector2((float)Math.Floor(center.x) + .5f, (float)Math.Floor(center.y) + .5f);
        }

        public static float Falloff(float distance, float radius)
        {
            if (!Finite(distance) || !Finite(radius) || radius <= 0f || distance < 0f || distance >= radius) return 0f;
            float weight = 1f - distance / radius;
            return weight * weight * (3f - 2f * weight);
        }

        public static float MoveTowards(float current, float target, float maximumChange)
        {
            if (maximumChange <= 0f) return current;
            float difference = target - current;
            return Math.Abs(difference) <= maximumChange ? target : current + Math.Sign(difference) * maximumChange;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
