using System;
using System.Collections;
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

/// <summary>Real modal screens, camera count, HUD routing, cache reuse and cleanup. Disposable project only.</summary>
[InitializeOnLoad]
public static class SharedBackdropValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string Running = "SharedBackdropValidation.running";
    private static IEnumerator steps;
    private static double began;
    private static int checks, cameraRenders;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "SharedBackdropResults.txt");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("BACKDROP PASS: " + why); }
    static SharedBackdropValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); began = EditorApplication.timeSinceStartup; checks = 0; steps = Run();
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 240) throw new Exception("Timed out");
                if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " shared live/cached backdrop checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                steps = null; File.WriteAllText(Result, "FAIL after " + checks + " checks: " + error);
                Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "SharedBackdropValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    public static void StartCompatibility() { SessionState.SetBool("SharedBackdrop.compatibility", true); Start(); }
    public static void StartBoth() { SessionState.SetBool("SharedBackdrop.both", true); Start(); }
    private static void CountCamera(ScriptableRenderContext context, Camera camera) => cameraRenders++;
    private static void Render(RenderTexture target)
    {
        var camera = Camera.main; var previous = camera.targetTexture;
        try {
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
        }
        finally { camera.targetTexture = previous; }
    }
    private static IEnumerator Run()
    {
        var renderSettings = GraphicsSettings.GetRenderPipelineSettings<RenderGraphSettings>();
        renderSettings.enableRenderCompatibilityMode = SessionState.GetBool("SharedBackdrop.compatibility", false);
        SessionState.SetBool("SharedBackdrop.compatibility", false);
        bool both = SessionState.GetBool("SharedBackdrop.both", false); SessionState.SetBool("SharedBackdrop.both", false);
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        BackdropGaussianNativeChecks.Run(Check);
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions {
            width = 50, depth = 50, relief = 0, forestDensity = 0, seed = 59172, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        park.GetComponent<IsometricCameraController>().enabled = false;
        var canvas = SceneTransition.GameplayCanvas;
        var mode = canvas.renderMode; var uiCamera = canvas.worldCamera; float distance = canvas.planeDistance;
        var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        var originalFeatures = pipeline.rendererDataList.ToArray().Where(d => d != null).Distinct().ToDictionary(d => d, d => d.rendererFeatures.Count);
        var management = Field<ParkManagementPresentation>(park, "parkManagement");
        var encyclopedia = Field<EncyclopediaPresentation>(park, "encyclopedia");
        var progression = Field<ProgressionPresentation>(park, "management");
        var research = Field<TechnologyResearchPresentation>(progression, "researchUI");
        var letters = Field<NotificationPresentation>(park, "notifications");
        var map = Field<ExpeditionMapPresentation>(progression, "mapView");
        Action[] open = { management.Open, () => encyclopedia.OpenSpecies(Resources.Load<CreatureDefinition>("Creatures/Chupacabra")),
            () => research.Open(), letters.Toggle, () => progression.OpenExpeditions(null) };
        Action[] close = { management.Close, encyclopedia.Close, research.Close, letters.Close, progression.Close };
        Component[] panels = { management.View, encyclopedia.View, research.View, letters.View, map };
        string[] names = { "Management", "Encyclopedia", "Research", "Letters", "Expeditions" };
        var target = new RenderTexture(1280, 720, 24); target.Create(); Render(target);
        var marker = new GameObject("Live HUD marker", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)marker.transform; rect.SetParent(canvas.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(4, -4); rect.sizeDelta = new Vector2(100, 100);
        var image = marker.GetComponent<Image>(); image.color = Color.red; image.raycastTarget = false;
        UIThemeElement.Mark(marker, UIThemeRole.Ignore);
        for (int repeat = 0; repeat < (both ? 4 : 2); repeat++)
        {
            if (both && repeat == 2) renderSettings.enableRenderCompatibilityMode = true;
            for (int screen = 0; screen < open.Length; screen++)
            {
                var panel = panels[screen]; var parent = panel.transform.parent; int sibling = panel.transform.GetSiblingIndex();
                open[screen](); sibling = panel.transform.GetSiblingIndex(); yield return null;
                var live = panel.GetComponent<LiveGameBackdrop>(); Call(live, "LateUpdate");
                Check(canvas.renderMode == RenderMode.ScreenSpaceCamera && canvas.worldCamera == Camera.main,
                    names[screen] + " sends the existing HUD through the game camera");
                Check(panel.transform.parent != canvas.transform && panel.GetComponentInParent<Canvas>().rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay,
                    names[screen] + " keeps its controls on the sharp overlay");
                foreach (var entry in originalFeatures) Check(entry.Key.rendererFeatures.Count == entry.Value + 1,
                    names[screen] + " uses just one shared renderer feature");
                int before = live.RenderCount; cameraRenders = 0; RenderPipelineManager.beginCameraRendering += CountCamera;
                for (int frame = 0; frame < 12; frame++) { Render(target); yield return null; }
                RenderPipelineManager.beginCameraRendering -= CountCamera;
                Check(cameraRenders == 12 && live.RenderCount - before == 12,
                    names[screen] + " produces twelve live frames from twelve scene renders, without recapture");
                Check(live.WorkingSize == new Vector2Int(640, 360), names[screen] + " runs both Gaussian passes at half resolution");
                // Read the background outside the central window. HUD colours must
                // update with a stationary camera, while no screenshot exists.
                image.color = Color.red; Canvas.ForceUpdateCanvases(); Render(target);
                Color red = Read(target, 35, target.height - 35);
                image.color = Color.green; Canvas.ForceUpdateCanvases(); Render(target);
                Color green = Read(target, 35, target.height - 35);
                Check(red.r > red.g + .2f && green.g > green.r + .2f,
                    names[screen] + " shows live HUD changes through the blur: " + red + " / " + green
                    + "; canvas=" + ((RectTransform)canvas.transform).rect + "; marker=" + rect.position
                    + "; mask=" + Camera.main.cullingMask);
                var stableParent = panel.transform.parent;
                Call(live, "LateUpdate"); Call(live, "LateUpdate");
                Check(panel.transform.parent == stableParent, names[screen] + " does not rebuild canvas routing each frame");
                close[screen]();
                Call(canvas.GetComponent<LiveBackdropCanvasLayer>(), "Refresh");
                yield return null;
                Check(canvas.renderMode == mode && canvas.worldCamera == uiCamera && canvas.planeDistance == distance
                    && panel.transform.parent == parent && panel.transform.GetSiblingIndex() == sibling,
                    names[screen] + " restores original canvas settings, parent and sibling order");
                int closed = live.RenderCount; Render(target);
                Check(live.RenderCount == closed, names[screen] + " stops blur when closed");
                foreach (var entry in originalFeatures) Check(entry.Key.rendererFeatures.Count == entry.Value,
                    names[screen] + " releases its temporary renderer feature");
                yield return null;
            }
        }
        // Nested screens share one convolution and closing the upper screen resumes the lower one.
        management.Open(); yield return null; Call(management.View.GetComponent<LiveGameBackdrop>(), "LateUpdate");
        encyclopedia.OpenSpecies(Resources.Load<CreatureDefinition>("Creatures/Chupacabra")); yield return null;
        var lower = management.View.GetComponent<LiveGameBackdrop>(); var upper = encyclopedia.View.GetComponent<LiveGameBackdrop>();
        Call(upper, "LateUpdate"); int lowerBefore = lower.RenderCount, upperBefore = upper.RenderCount; Render(target);
        Check(lower.RenderCount == lowerBefore && upper.RenderCount == upperBefore + 1, "nested modals never stack blur passes");
        encyclopedia.Close(); Call(lower, "LateUpdate"); Render(target);
        Check(lower.RenderCount == lowerBefore + 1, "closing the upper modal resumes the lower live blur");
        management.Close();
        // Pause intentionally caches a frozen picture; Options and Save reuse it.
        GameSaveMenu.TogglePause(); yield return null;
        var pause = Object.FindFirstObjectByType<PauseMenuPresentation>();
        Check(pause != null && pause.Backdrop.HasCapture, "Pause has a cached park image");
        var snapshot = pause.Backdrop.CapturedTexture; int captures = pause.Backdrop.CaptureCount;
        var gaussian = Field<BackdropGaussianBlur>(pause.Backdrop, "blur"); int convolutions = gaussian.RenderCount;
        for (int frame = 0; frame < 20; frame++) { Call(pause.Backdrop, "Refresh"); yield return null; }
        Check(pause.Backdrop.CaptureCount == captures && gaussian.RenderCount == convolutions, "Pause never recaptures or reconvolves unchanged frames");
        SettingsPresentation.Open(canvas); yield return null;
        Check(pause.Backdrop.CapturedTexture == snapshot && pause.Backdrop.CaptureCount == captures, "Options reuses the same paused image");
        SettingsPresentation.CloseActive(); yield return null;
        pause.ButtonFor(PauseMenuActionKind.SaveGame).onClick.Invoke(); yield return null;
        Check(SaveBrowserPresentation.IsOpen && pause.Backdrop.CapturedTexture == snapshot && gaussian.RenderCount == convolutions,
            "Save browser reuses the frozen blur and its save-preview source");
        SaveBrowserPresentation.CloseActive(); GameSaveMenu.TogglePause(); yield return null;
        Check(!pause.Backdrop.HasCapture, "Resume releases the cached pause image");
        Object.Destroy(marker); target.Release(); Object.Destroy(target);
    }
    private static Color Read(RenderTexture source, int x, int y)
    {
        var old = RenderTexture.active; var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        try { RenderTexture.active = source; pixel.ReadPixels(new Rect(x, y, 1, 1), 0, 0); pixel.Apply(); return pixel.GetPixel(0, 0); }
        finally { RenderTexture.active = old; Object.Destroy(pixel); }
    }
}
