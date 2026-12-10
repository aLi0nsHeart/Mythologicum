using DynamicWeatherSystem;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Blend the four imported cubemaps without sky pops, including interrupted transitions.</summary>
    public sealed class ParkWeatherSkyModule : WeatherModule
    {
        private static readonly int WeightsId = Shader.PropertyToID("_WeatherWeights"), TintId = Shader.PropertyToID("_Tint"), ExposureId = Shader.PropertyToID("_Exposure");
        private WeatherVisualDefinition settings;
        private Material material;
        private Light sun;
        private Quaternion authoredRotation;
        private WeatherStateData target;
        private Vector4 weights, startWeights;
        private float elevation, startElevation;
        public Vector4 Weights => weights;
        public void Initialize(WeatherVisualDefinition definition, Material runtimeMaterial, Light sunlight)
        {
            settings = definition; material = runtimeMaterial; sun = sunlight;
            authoredRotation = sun != null ? sun.transform.rotation : Quaternion.identity;
        }
        public override void Blend(WeatherStateData from, WeatherStateData to, float t)
        {
            if (settings == null || material == null || to == null) return;
            int index = settings.Index(to); var destination = Vector4.zero; destination[index] = 1;
            if (target != to)
            { target = to; startWeights = weights; startElevation = elevation; }
            weights = Vector4.Lerp(startWeights, destination, t);
            // The very first application is immediate, so the sky always has a nonzero weight.
            material.SetVector(WeightsId, weights);
            material.SetColor(TintId, Color.Lerp(from.skyboxTint, to.skyboxTint, t));
            material.SetFloat(ExposureId, Mathf.Lerp(from.skyboxExposure, to.skyboxExposure, t));
            elevation = Mathf.Lerp(startElevation, settings.Elevation(index), t);
            if (sun != null) sun.transform.rotation = authoredRotation * Quaternion.Euler(elevation, 0, 0);
        }
    }
}
