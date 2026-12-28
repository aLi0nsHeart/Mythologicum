using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using DynamicWeatherSystem;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class WeatherVisualValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "WeatherVisualResults.txt");
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("WEATHER VISUAL PASS: " + why); }
    private static void Near(float expected, float actual, string why) => Check(Math.Abs(expected - actual) < .002f, why + ": " + actual);
    private static void Force(BuildModeController park, WeatherKind kind)
    { var saved = park.Weather.Capture(); saved.current = kind; park.Weather.Restore(saved); park.WeatherVisuals.RefreshWeather(true); }
    private static object Call(object owner, string name, params object[] values) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, values);
    static WeatherVisualValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("WeatherVisualValidation.running", false)) return;
            SessionState.SetBool("WeatherVisualValidation.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 360) throw new Exception("Weather visual validation timed out or failed to load");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " native weather appearance, transition, rain rendering and cleanup assertions."); EditorApplication.Exit(0);
            } catch (Exception error) { steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Debug.LogException(error); EditorApplication.Exit(1); }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "WeatherVisualValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool("WeatherVisualValidation.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Material menuSky = RenderSettings.skybox; var menuFogMode = RenderSettings.fogMode; bool menuFog = RenderSettings.fog;
        var settings = WeatherVisualDefinition.Current;
        Check(settings != null && settings.rig != null && settings.skyMaterial != null, "Visual settings, rig and sky material import correctly");
        foreach (var (slot, sky) in new[] { ("_Sunny", "Midday"), ("_Rainy", "Midnight"), ("_Dry", "Daybreak"), ("_Foggy", "Sunset") })
            Check(settings.skyMaterial.GetTexture(slot) is Cubemap cube && cube.width > 0 &&
                AssetDatabase.GetAssetPath(cube) == "Assets/Mythologicum/Textures/Environment/FarlandSkies/CloudyCrown_" + sky + ".png",
                slot + " uses the project copy of Cloudy Crown " + sky);
        var sourceJson = Enumerable.Range(0, 4).Select(i => JsonUtility.ToJson(settings.State((WeatherKind)i))).ToArray();
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions {
            width = 50, depth = 50, relief = 0, forestDensity = 0, featureSize = 28, seed = 134781 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        var visuals = park.WeatherVisuals; var sun = visuals.Manager.GetModule<LightModule>().DirectionalLight;
        Check(visuals != null && sun != null && RenderSettings.skybox == visuals.Sky, "Gameplay automatically creates one connected visual rig");
        Check(visuals.Manager.Modules.Count == 4 && visuals.GetComponent<WeatherCycle>() == null,
            "Only rain, fog, light and sky modules run; the saved park clock remains authoritative");
        Check(visuals.GetComponentInChildren<AudioSource>() == null, "Weather adds no audio before the sound-effects phase");
        Check(visuals.Rain.Particles.main.simulationSpace == ParticleSystemSimulationSpace.World && !visuals.Rain.Particles.main.useUnscaledTime,
            "Rain uses world-space particles and respects pause");
        Check(visuals.Rain.Particles.main.maxParticles <= 3000, "Rain has a bounded particle budget");
        var baseRotation = sun.transform.rotation;
        Color[] sunnyPixels = null, dryPixels = null;
        foreach (WeatherKind kind in Enum.GetValues(typeof(WeatherKind)))
        {
            Force(park, kind); visuals.Rain.Particles.Clear(true);
            var state = settings.State(kind);
            Near(state.lightIntensity, sun.intensity, kind + " drives sunlight intensity");
            Check(Vector4.Distance(sun.color, state.lightColor) < .002f, kind + " drives sunlight colour");
            Check(!RenderSettings.fog, kind + " leaves global fog off so the city smog stays local");
            Near(state.rainIntensity, visuals.Rain.CurrentIntensity, kind + " drives precipitation");
            var weights = visuals.Manager.GetModule<ParkWeatherSkyModule>().Weights;
            Near(1, weights[(int)kind], kind + " selects its imported sky");
            if (kind == WeatherKind.Rainy) visuals.Rain.Particles.Simulate(4, true, true, false);
            var pixels = Capture(park, kind.ToString());
            if (kind == WeatherKind.Sunny) sunnyPixels = pixels;
            if (kind == WeatherKind.Dry) dryPixels = pixels;
            if (kind == WeatherKind.Rainy)
            {
                Check(visuals.Rain.Particles.particleCount > 300, "Rainy actually spawns a visible local shower");
                var renderer = visuals.Rain.Particles.GetComponent<ParticleSystemRenderer>(); renderer.enabled = false;
                var noRain = Capture(park, "RainyWithoutParticles"); renderer.enabled = true;
                int changed = pixels.Where((p, i) => Mathf.Abs(p.r - noRain[i].r) + Mathf.Abs(p.g - noRain[i].g) + Mathf.Abs(p.b - noRain[i].b) > .025f).Count();
                Check(changed > 100, "Rain particles produce visible GPU-rendered streaks (" + changed + " changed pixels)");
            }
        }
        double sunnyWarmth = sunnyPixels.Average(p => (double)p.r - p.b), dryWarmth = dryPixels.Average(p => (double)p.r - p.b);
        Check(dryWarmth > sunnyWarmth + .025, "Dry has a measurably warmer orange summer-evening appearance");
        Check(Quaternion.Angle(baseRotation, sun.transform.rotation) < .1f, "Non-Dry weather returns to the authored sun angle");
        Force(park, WeatherKind.Sunny); visuals.Manager.SetWeather(settings.rainy, 10);
        Color before = sun.color; double beforeClock = park.Weather.Remaining;
        for (int i = 0; i < 8; i++) yield return null;
        Check(Vector4.Distance(before, sun.color) < .002f && park.Weather.Remaining == beforeClock,
            "Pause freezes visual transitions and the gameplay weather clock together");
        visuals.Manager.ApplyBlend(settings.sunny, settings.rainy, .5f);
        var skyModule = visuals.Manager.GetModule<ParkWeatherSkyModule>(); var midway = skyModule.Weights;
        Check(Mathf.Abs(midway.x - .5f) < .002f && Mathf.Abs(midway.y - .5f) < .002f, "Skies crossfade rather than snapping");
        visuals.Manager.SetWeather(settings.dry, 10);
        Check(Vector4.Distance(midway, skyModule.Weights) < .002f, "An interrupted transition preserves the exact visible sky");
        var from = (WeatherStateData)typeof(WeatherManager).GetField("_fromState", Hidden).GetValue(visuals.Manager);
        visuals.Manager.ApplyBlend(from, settings.dry, .5f);
        Near(.25f, skyModule.Weights.x, "Interrupted sky retains its Sunny contribution");
        Near(.25f, skyModule.Weights.y, "Interrupted sky retains its Rainy contribution");
        Near(.5f, skyModule.Weights.z, "Interrupted sky smoothly adds the Dry destination");
        int changes = 0; visuals.Manager.WeatherChanged += state => changes++;
        Force(park, WeatherKind.Rainy); int applied = changes;
        for (int i = 0; i < 1000; i++) visuals.RefreshWeather();
        Check(changes == applied, "Steady weather does not restart transitions or reapply all modules every frame");
        var camera = park.GetComponent<IsometricCameraController>(); camera.FocusOn(camera.SavedFocus + new Vector3(15, 0, 9));
        Call(visuals, "Update"); Call(visuals.Rain, "LateUpdate");
        var emitter = visuals.Rain.transform.position; var focus = camera.SavedFocus;
        float spawnHeight = (float)typeof(RainModule).GetField("spawnHeight", Hidden).GetValue(visuals.Rain);
        var upwindOffset = -visuals.Rain.CurrentWindVelocity * (spawnHeight / settings.rainy.rainSpeed) * .5f;
        Check(Vector3.Distance(emitter, focus + Vector3.up * spawnHeight + upwindOffset) < .1f,
            "Rain follows the camera ground focus when panning, including the module's upwind compensation");
        var saved = park.CapturePark(); park.ValidateSave(saved);
        var oldSky = visuals.Sky;
        ParkSaveStore.Pending = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(saved)); NewGameSetup.Pending = null;
        SceneTransition.Load("GameScene");
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        Check(park.Weather.Current == WeatherKind.Rainy && park.WeatherVisuals.Manager.CurrentState == settings.rainy,
            "Loading a rainy save immediately restores rainy visuals without starting in Sunny");
        Check(oldSky == null && Object.FindObjectsByType<ParkWeatherVisuals>(FindObjectsSortMode.None).Length == 1,
            "Scene reload destroys the old sky instance and does not duplicate weather rigs");
        for (int i = 0; i < 4; i++) Check(sourceJson[i] == JsonUtility.ToJson(settings.State((WeatherKind)i)), "Runtime leaves " + (WeatherKind)i + " source preset unchanged");
        ParkSaveStore.Pending = null; NewGameSetup.Pending = null; SceneTransition.Load("MainMenuScene");
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Check(Object.FindObjectsByType<ParkWeatherVisuals>(FindObjectsSortMode.None).Length == 0, "Returning to the main menu removes weather effects");
        Check(RenderSettings.skybox == menuSky && RenderSettings.fogMode == menuFogMode && RenderSettings.fog == menuFog,
            "Weather cleanup preserves the main menu's own environment");
    }
    private static Color[] Capture(BuildModeController park, string name)
    {
        const int width = 1280, height = 720;
        var camera = park.GetComponent<Camera>(); var canvas = SceneTransition.GameplayCanvas;
        bool oldCanvas = canvas.gameObject.activeSelf; var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); target.Create();
        Texture2D image = null;
        try
        {
            canvas.gameObject.SetActive(false); camera.targetTexture = target;
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply(); var pixels = image.GetPixels();
            Check(pixels.Count(p => p.r > .9f && p.b > .9f && p.g < .1f) < pixels.Length / 1000, name + " has no missing-shader magenta");
            Check(pixels.Average(p => (double)p.grayscale) > .02, name + " produces a nonblank rendered scene");
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "WeatherVisualCaptures"); Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG()); return pixels;
        }
        finally
        {
            camera.targetTexture = oldTarget; canvas.gameObject.SetActive(oldCanvas); RenderTexture.active = oldActive;
            if (image != null) Object.DestroyImmediate(image); target.Release(); Object.DestroyImmediate(target);
        }
    }
}
