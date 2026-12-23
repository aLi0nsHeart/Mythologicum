using DynamicWeatherSystem;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mythologicum
{
    /// <summary>Presentation only: the park's saved weather clock owns all weather choices and timing.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class ParkWeatherVisuals : MonoBehaviour
    {
        public WeatherManager Manager { get; private set; }
        public RainModule Rain { get; private set; }
        public Material Sky { get; private set; }
        private WeatherVisualDefinition settings;
        private ParkWeather weather;
        private IsometricCameraController cameraController;
        private Transform rainAnchor;
        private Camera view;
        private WeatherKind shown = (WeatherKind)(-1);
        private Light sun;
        private Color oldSunColor, oldAmbient, oldSkyAmbient, oldEquatorAmbient, oldGroundAmbient, oldFogColor;
        private float oldSunIntensity, oldAmbientIntensity, oldFogDensity, oldFogStart, oldFogEnd;
        private Quaternion oldSunRotation;
        private AmbientMode oldAmbientMode;
        private FogMode oldFogMode;
        private bool oldFog, disposed;
        private Material oldSky;
        private CameraClearFlags oldClearFlags;
        public static ParkWeatherVisuals Attach(ParkWeather weather, IsometricCameraController camera)
        {
            var settings = WeatherVisualDefinition.Current;
            if (settings == null || settings.rig == null || settings.skyMaterial == null)
            { Debug.LogWarning("Weather visuals require Resources/Weather/WeatherVisuals and its rig/sky material."); return null; }
            var root = Instantiate(settings.rig); root.name = "Park weather visuals";
            var visuals = root.AddComponent<ParkWeatherVisuals>(); visuals.Initialize(settings, weather, camera); return visuals;
        }
        private void Initialize(WeatherVisualDefinition definition, ParkWeather state, IsometricCameraController camera)
        {
            settings = definition; weather = state; cameraController = camera; view = camera.GetComponent<Camera>();
            Manager = GetComponent<WeatherManager>(); Rain = Manager.GetModule<RainModule>();
            sun = Manager.GetModule<LightModule>().DirectionalLight;
            oldSky = RenderSettings.skybox; oldFog = RenderSettings.fog; oldFogColor = RenderSettings.fogColor;
            oldFogMode = RenderSettings.fogMode; oldFogDensity = RenderSettings.fogDensity;
            oldFogStart = RenderSettings.fogStartDistance; oldFogEnd = RenderSettings.fogEndDistance;
            var fog=Manager.GetModule<FogModule>();if(fog!=null)fog.AllowFog=false;
            RenderSettings.fog=false;
            oldAmbientMode = RenderSettings.ambientMode; oldAmbient = RenderSettings.ambientLight;
            oldSkyAmbient = RenderSettings.ambientSkyColor; oldEquatorAmbient = RenderSettings.ambientEquatorColor;
            oldGroundAmbient = RenderSettings.ambientGroundColor; oldAmbientIntensity = RenderSettings.ambientIntensity;
            if (sun != null) { oldSunColor = sun.color; oldSunIntensity = sun.intensity; oldSunRotation = sun.transform.rotation; }
            oldClearFlags = view.clearFlags; view.clearFlags = CameraClearFlags.Skybox;
            Sky = new Material(settings.skyMaterial) { name = "Park weather sky (runtime)" }; RenderSettings.skybox = Sky;
            Manager.GetModule<ParkWeatherSkyModule>().Initialize(settings, Sky, sun);
            rainAnchor = transform.Find("Rain anchor"); UpdateRainAnchor();
            Rain.DensityMultiplier = settings.rainDensity;
            var main = Rain.Particles.main; main.useUnscaledTime = false;
            main.startSize = new ParticleSystem.MinMaxCurve(settings.rainDropWidth.x, settings.rainDropWidth.y);
            Rain.Particles.GetComponent<ParticleSystemRenderer>().minParticleSize = settings.minimumRainScreenSize;
            Rain.Particles.GetComponent<ParticleSystemRenderer>().maxParticleSize = Mathf.Max(settings.minimumRainScreenSize, settings.maximumRainScreenSize);
            Rain.Particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            RefreshWeather(true);
        }
        public void RefreshWeather(bool immediate = false)
        {
            if (disposed || weather == null || (!immediate && shown == weather.Current)) return;
            shown = weather.Current;
            Manager.SetWeather(settings.State(shown), immediate ? 0 : Mathf.Max(0, settings.transitionSeconds));
        }
        private void UpdateRainAnchor()
        {
            if (rainAnchor != null && cameraController != null) rainAnchor.position = cameraController.SavedFocus;
        }
        private void Update()
        {
            if (disposed || SceneTransition.IsLoading) return;
            UpdateRainAnchor();
            RefreshWeather();
        }
        private void LateUpdate() { if (!disposed) UpdateRainAnchor(); }
        public void Dispose()
        {
            if (disposed) return; disposed = true;
            if (Manager != null) Manager.StopAllCoroutines();
            if (Rain != null && Rain.Particles != null) Rain.Particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            // A new scene may already have installed its own environment by the time the old rig is destroyed.
            if (RenderSettings.skybox == Sky)
            {
                RenderSettings.skybox = oldSky; RenderSettings.fog = oldFog; RenderSettings.fogMode = oldFogMode;
                RenderSettings.fogColor = oldFogColor; RenderSettings.fogDensity = oldFogDensity;
                RenderSettings.fogStartDistance = oldFogStart; RenderSettings.fogEndDistance = oldFogEnd;
                RenderSettings.ambientMode = oldAmbientMode; RenderSettings.ambientLight = oldAmbient;
                RenderSettings.ambientSkyColor = oldSkyAmbient; RenderSettings.ambientEquatorColor = oldEquatorAmbient;
                RenderSettings.ambientGroundColor = oldGroundAmbient; RenderSettings.ambientIntensity = oldAmbientIntensity;
            }
            if (sun != null) { sun.color = oldSunColor; sun.intensity = oldSunIntensity; sun.transform.rotation = oldSunRotation; }
            if (view != null) view.clearFlags = oldClearFlags;
            if (Sky != null) Destroy(Sky);
            Destroy(gameObject);
        }
        private void OnDestroy() { if (!disposed) Dispose(); }
    }
}
