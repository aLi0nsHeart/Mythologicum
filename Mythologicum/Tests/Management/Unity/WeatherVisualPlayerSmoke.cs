using System;
using System.Collections;
using System.IO;
using System.Linq;
using Mythologicum;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Copied into the disposable player's Assets only. Never shipped as part of the actual game.</summary>
public sealed class WeatherVisualPlayerSmoke : MonoBehaviour
{
    private static int checks;
    private static string Result => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "WeatherPlayerResults.txt"));
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!Environment.GetCommandLineArgs().Contains("--weather-smoke")) return;
        var root = new GameObject("Weather player smoke test"); DontDestroyOnLoad(root); root.AddComponent<WeatherVisualPlayerSmoke>();
    }
    private void Start() => StartCoroutine(Guard(Run()));
    private IEnumerator Guard(IEnumerator run)
    {
        var began = DateTime.UtcNow;
        while (true)
        {
            object current = null; bool next = false; Exception error = null;
            try { if ((DateTime.UtcNow - began).TotalSeconds > 180) throw new Exception("Player smoke test timed out"); next = run.MoveNext(); if (next) current = run.Current; }
            catch (Exception caught) { error = caught; }
            if (error != null) { File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Application.Quit(1); yield break; }
            if (!next) { File.WriteAllText(Result, "PASS: " + checks + " standalone weather shader, rain and fog assertions."); Application.Quit(0); yield break; }
            yield return current;
        }
    }
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("WEATHER PLAYER PASS: " + why); }
    private IEnumerator Run()
    {
        while (FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions {
            width = 50, depth = 50, relief = 0, forestDensity = 0, featureSize = 28, seed = 134781 });
        while (SceneTransition.IsLoading || FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        var visuals = park.WeatherVisuals;
        Check(visuals != null && visuals.Sky.shader.isSupported, "Player includes the custom weather sky shader");
        var renderer = visuals.Rain.Particles.GetComponent<ParticleSystemRenderer>();
        Check(renderer.sharedMaterial.shader.isSupported, "Player includes the transparent URP rain shader");
        foreach (WeatherKind kind in Enum.GetValues(typeof(WeatherKind)))
        {
            var state = park.Weather.Capture(); state.current = kind; park.Weather.Restore(state); visuals.RefreshWeather(true);
            visuals.Rain.Particles.Clear(true);
            if (kind == WeatherKind.Rainy) visuals.Rain.Particles.Simulate(4, true, true, false);
            var pixels = Capture(park);
            Check(pixels.Count(p => p.r > .9f && p.b > .9f && p.g < .1f) < pixels.Length / 1000, kind + " renders without missing-shader magenta in the player");
            if (kind == WeatherKind.Rainy)
            {
                renderer.enabled = false; var clear = Capture(park); renderer.enabled = true;
                Check(pixels.Where((p, i) => Mathf.Abs(p.r - clear[i].r) + Mathf.Abs(p.g - clear[i].g) + Mathf.Abs(p.b - clear[i].b) > .025f).Count() > 100,
                    "Rain particles remain visible after player shader stripping");
            }
        }
        visuals.Rain.Particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        RenderSettings.fog = false; var withoutFog = Capture(park);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .025f;
        var withFog = Capture(park);
        double difference = withFog.Select((p, i) => (double)Mathf.Abs(p.r - withoutFog[i].r) + Mathf.Abs(p.g - withoutFog[i].g) + Mathf.Abs(p.b - withoutFog[i].b)).Average();
        Check(difference > .05, "Runtime exponential-squared fog survives player shader stripping (difference " + difference + ")");
    }
    private static Color[] Capture(BuildModeController park)
    {
        const int width = 640, height = 360;
        var camera = park.GetComponent<Camera>(); var canvas = SceneTransition.GameplayCanvas;
        bool oldCanvas = canvas.gameObject.activeSelf; var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); target.Create(); Texture2D image = null;
        try
        {
            canvas.gameObject.SetActive(false); camera.targetTexture = target;
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply(); return image.GetPixels();
        }
        finally
        {
            camera.targetTexture = oldTarget; canvas.gameObject.SetActive(oldCanvas); RenderTexture.active = oldActive;
            if (image != null) DestroyImmediate(image); target.Release(); DestroyImmediate(target);
        }
    }
}
