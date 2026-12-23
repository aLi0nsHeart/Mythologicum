using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Isolated real-save UI CPU and synchronized rendering comparisons; not an FPS benchmark.</summary>
[InitializeOnLoad]
public static class BranchPerformanceValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static double began;
    private static readonly List<Sample> samples = new List<Sample>();
    [Serializable] public sealed class Sample
    {
        public string name;
        public int repeats, rectangles, graphics, layoutOverrides, textOverrides, particles;
        public double medianMs, p95Ms, bytesPerCall;
    }
    [Serializable] private sealed class Report
    {
        public string scope = "Disposable Unity Editor, copied park and imported art. UI callbacks measured directly; rendering is a 1280x720 URP camera submission with synchronous GPU readback, not player FPS. Weather remains paused for fixed camera/population comparisons.";
        public List<Sample> measurements;
    }
    private static string DirectoryPath => Path.Combine(Directory.GetCurrentDirectory(), "LocalCache/BranchPerformance");
    private static string Tag => Environment.GetEnvironmentVariable("MYTHOLOGICUM_BRANCH_PERF_TAG") ?? "Before";
    private static readonly Func<long> Allocated = AllocationCounter();
    private static Func<long> AllocationCounter()
    {
        var method = typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread");
        if (method == null) return null;
        var counter = (Func<long>)Delegate.CreateDelegate(typeof(Func<long>), method);
        long before = counter(); var probe = new byte[4096]; long after = counter(); GC.KeepAlive(probe);
        // Some Unity Mono versions expose a stub that always returns zero.
        return after > before ? counter : null;
    }
    static BranchPerformanceValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("BranchPerformance.running", false)) return;
            SessionState.SetBool("BranchPerformance.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 240) throw new Exception("Performance capture timed out or failed to load");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; Write(); EditorApplication.Exit(0);
            } catch (Exception error) {
                (steps as IDisposable)?.Dispose(); steps = null;
                File.WriteAllText(Path.Combine(DirectoryPath, Tag + ".error.txt"), error.ToString());
                UnityEngine.Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "BranchPerformanceValidation";
        Directory.CreateDirectory(DirectoryPath); samples.Clear(); SessionState.SetBool("BranchPerformance.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        ParkSaveStore.Pending = JsonUtility.FromJson<ParkSaveData>(File.ReadAllText(Path.Combine(DirectoryPath, "Park.json")));
        SceneTransition.Load("GameScene");
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        for (int i = 0; i < 10; i++) yield return null;
        var canvas = SceneTransition.GameplayCanvas;
        var maintainer = canvas.GetComponent<UIThemeApplicator>();
        var scan = (Action)Delegate.CreateDelegate(typeof(Action), maintainer, typeof(UIThemeApplicator).GetMethod("Scan", Hidden));
        var apply = (Action<bool>)Delegate.CreateDelegate(typeof(Action<bool>), maintainer, typeof(UIThemeApplicator).GetMethod("Apply", Hidden));
        var layout = UILayoutSettings.Current; var theme = UITheme.Current;
        var originalLayouts = layout.elementOverrides; var originalTexts = theme.textOverrides;
        try
        {
            foreach (bool edits in new[] { true, false })
            {
                layout.elementOverrides = edits ? originalLayouts : Array.Empty<UIElementLayoutOverride>();
                theme.textOverrides = edits ? originalTexts : Array.Empty<UITextOverride>();
                string prefix = edits ? "Authored" : "NoOverrides";
                Measure(prefix + ".Scan", scan, 32, canvas);
                Measure(prefix + ".Apply", () => apply(false), 96, canvas);
                var rectangles = canvas.GetComponentsInChildren<RectTransform>(true);
                Measure(prefix + ".LayoutMatching", () => { foreach (var rect in rectangles) layout.Element(rect); }, 16, canvas);
            }
        }
        finally { layout.elementOverrides = originalLayouts; theme.textOverrides = originalTexts; scan(); apply(true); }
        yield return null;
        var view = Camera.main; var oldTarget = view.targetTexture; var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera;
        float distance = canvas.planeDistance; var target = new RenderTexture(1280, 720, 24); target.Create();
        var sky = RenderSettings.skybox;
        try
        {
            view.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = view; canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            foreach (var weather in new[] { WeatherKind.Sunny, WeatherKind.Rainy, WeatherKind.Foggy })
            {
                var saved = park.Weather.Capture(); saved.current = weather; park.Weather.Restore(saved); park.WeatherVisuals.RefreshWeather(true);
                if (weather == WeatherKind.Rainy) park.WeatherVisuals.Rain.Particles.Simulate(8, true, true);
                else park.WeatherVisuals.Rain.Particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                int particles = park.WeatherVisuals.Rain.Particles.particleCount;
                Measure(weather + ".Render", Render, 16, canvas, particles);
                yield return null;
            }
            RenderSettings.skybox = null;
            park.WeatherVisuals.Rain.Particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            Measure("NoSkyNoRain.Render", Render, 16, canvas);
            void Render()
            {
                RenderPipeline.SubmitRenderRequest(view, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                var readback = AsyncGPUReadback.Request(target, 0, TextureFormat.RGBA32); readback.WaitForCompletion();
                if (readback.hasError) throw new Exception("GPU readback failed");
            }
        }
        finally {
            RenderSettings.skybox = sky; view.targetTexture = oldTarget; canvas.renderMode = oldMode;
            canvas.worldCamera = oldCamera; canvas.planeDistance = distance; target.Release(); Object.Destroy(target);
        }
    }
    private static void Measure(string name, Action action, int repeats, Canvas canvas, int particles = 0)
    {
        for (int i = 0; i < 3; i++) action();
        var times = new double[repeats]; long allocation = Allocated?.Invoke() ?? 0;
        for (int i = 0; i < repeats; i++) { long start = Stopwatch.GetTimestamp(); action(); times[i] = (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency; }
        long allocated = (Allocated?.Invoke() ?? 0) - allocation; Array.Sort(times);
        var result = new Sample { name = name, repeats = repeats, rectangles = canvas.GetComponentsInChildren<RectTransform>(true).Length,
            graphics = canvas.GetComponentsInChildren<Graphic>(true).Length, layoutOverrides = UILayoutSettings.Current.elementOverrides.Length,
            textOverrides = UITheme.Current.textOverrides.Length, particles = particles,
            medianMs = times[repeats / 2], p95Ms = times[(int)(repeats * .95)], bytesPerCall = Allocated == null ? -1 : allocated / (double)repeats };
        samples.Add(result); UnityEngine.Debug.Log("BRANCH PERF: " + JsonUtility.ToJson(result)); Write();
    }
    private static void Write() => File.WriteAllText(Path.Combine(DirectoryPath, Tag + ".json"), JsonUtility.ToJson(new Report { measurements = samples }, true));
}
