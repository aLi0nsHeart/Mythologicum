using System;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Brush state only. Tools live in the construction ribbon; no secondary panel is created.</summary>
    public sealed class TerrainEditingPresentation : IDisposable
    {
        public float Radius { get; }
        public float Strength { get; }
        public TerrainBrushMode Mode { get; private set; }
        public TerrainEditingPresentation(Canvas canvas, Action<TerrainBrushMode> select, Action close, TerrainBrushSettings settings = null)
        {
            settings = settings ?? new TerrainBrushSettings(); settings.Validate();
            Radius = settings.radiusMetres; Strength = settings.initialStrength;
        }
        public void SetMode(TerrainBrushMode mode)
        {
            if (Array.IndexOf(TerrainBrushRules.Available, mode) >= 0) Mode = mode;
        }
        public void SetActive(bool active) { }
        public void Dispose() { }
    }
}
