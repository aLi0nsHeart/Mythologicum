using System;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Brush state only. Tools live in the construction ribbon; no secondary panel is created.</summary>
    public sealed class TerrainEditingPresentation : IDisposable
    {
        private readonly float minimumRadius, maximumRadius, radiusStep;
        private float pendingScroll;
        public float Radius { get; private set; }
        public float Strength { get; }
        public TerrainBrushMode Mode { get; private set; }
        public TerrainEditingPresentation(Canvas canvas, Action<TerrainBrushMode> select, Action close, TerrainBrushSettings settings = null)
        {
            settings = settings ?? new TerrainBrushSettings(); settings.Validate();
            minimumRadius = settings.minimumRadius;
            maximumRadius = settings.maximumRadius;
            radiusStep = settings.radiusStep;
            Radius = Math.Max(minimumRadius, Math.Min(maximumRadius, settings.radiusMetres));
            Strength = settings.initialStrength;
        }
        public void ScrollRadius(float delta)
        {
            if (float.IsNaN(delta) || float.IsInfinity(delta)) return;
            // A high-resolution wheel can deliver a single step over several frames.
            pendingScroll += delta;
            float steps = (float)Math.Truncate(pendingScroll);
            pendingScroll -= steps;
            Radius = Math.Max(minimumRadius, Math.Min(maximumRadius, Radius + steps * radiusStep));
            if ((Radius == minimumRadius && pendingScroll < 0) || (Radius == maximumRadius && pendingScroll > 0))
                pendingScroll = 0;
        }
        public void SetMode(TerrainBrushMode mode)
        {
            if (Array.IndexOf(TerrainBrushRules.Available, mode) >= 0) Mode = mode;
        }
        public void SetActive(bool active) { if (!active) pendingScroll = 0; }
        public void Dispose() { }
    }
}
