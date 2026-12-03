using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Production pause state, frozen camera backdrop, GPU layout and modal controls. Disposable project only.</summary>
[InitializeOnLoad]
public static class ArtDecoPauseMenuValidation
{
    private const string Running = "ArtDecoPauseMenuValidation.running";
    private const string Slot = "manual-44444444444444444444444444444444";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static IEnumerator steps;
    private static BuildModeController park;
    private static GameObject hudMarker;
    private static int checks, captures;
    private static double began;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "ArtDecoPauseMenuValidationResults.txt");
    private static string Captures => Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "ArtDecoPauseMenuValidation");
    private static Canvas Canvas => SceneTransition.GameplayCanvas;
    private static GameSaveMenu Controller => park.GetComponent<GameSaveMenu>();
    private static GameObject Overlay => (GameObject)typeof(GameSaveMenu).GetField("overlay", Hidden).GetValue(Controller);
    private static PauseMenuPresentation Menu => Overlay.GetComponent<PauseMenuPresentation>();
    private static Button Button(string name) => Menu.MenuButtons.Single(item => item.name == name);
    private static Button FindButton(Transform root, string name)
        => root.GetComponentsInChildren<Button>(true).Single(button => button.name == name);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("ART DECO PAUSE PASS: " + why); }
    private static void Click(Button button)
    {
        Check(button != null && button.gameObject.activeInHierarchy && button.interactable,
            "the real pause control is available: " + (button == null ? "missing" : button.name));
        button.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
    }
    static ArtDecoPauseMenuValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); checks = captures = 0;
            began = EditorApplication.timeSinceStartup; steps = Run();
        };
        EditorApplication.update += Tick;
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/"))
            throw new InvalidOperationException("Run this fixture only in a disposable LocalCache Unity project.");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "ArtDecoPauseMenuValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }
    private static void Cleanup()
    {
        SettingsPresentation.CloseActive(); SaveBrowserPresentation.CloseActive(); DeveloperMode.SetEnabled(false);
        if (hudMarker != null) { hudMarker.SetActive(false); Object.Destroy(hudMarker); hudMarker = null; }
        if (park != null && GameSaveMenu.IsOpen) GameSaveMenu.TogglePause();
        foreach (string suffix in new[] { "", ".bak", ".tmp" })
        {
            string path = SaveSlotPaths.Resolve(Application.persistentDataPath, Slot) + suffix;
            if (File.Exists(path)) File.Delete(path);
        }
        Time.timeScale = 1;
    }
    private static void Tick()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 240)
                throw new Exception("Art Deco pause preparation failed or timed out.");
            if (steps.MoveNext()) return;
            steps = null; Cleanup();
            File.WriteAllText(Result, "PASS: " + checks + " Art Deco pause, captured-world blur, speed restoration, developer controls, modal shielding and GPU checks; " + captures + " captures.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            steps = null; try { Cleanup(); } catch (Exception cleanup) { Debug.LogException(cleanup); }
            Debug.LogException(error); File.WriteAllText(Result, "FAIL after " + checks + " checks: " + error); EditorApplication.Exit(1);
        }
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions
            { width = 50, depth = 50, seed = 120226, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false;
        var camera = Camera.main; camera.GetComponent<IsometricCameraController>().enabled = false;
        Check(Application.persistentDataPath.Contains("ArtDecoPauseMenuValidation"), "the fixture owns isolated saves and settings");
        Check(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "the fixture uses a real graphics device");
        var saved = park.CapturePark(); park.ValidateSave(saved); ParkSaveStore.WriteSlot(saved, Slot, "Art Deco pause fixture");
        SimulationSpeed.Select(2);
        hudMarker = new GameObject("Pause capture must exclude this magenta HUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        hudMarker.transform.SetParent(Canvas.transform, false);
        var markerRect = (RectTransform)hudMarker.transform; markerRect.anchorMin = Vector2.zero; markerRect.anchorMax = Vector2.one;
        markerRect.offsetMin = markerRect.offsetMax = Vector2.zero;
        var marker = hudMarker.GetComponent<Image>(); marker.color = Color.magenta; marker.raycastTarget = false;
        UIThemeElement.Mark(hudMarker, UIThemeRole.Ignore);
        yield return null;
        var previousTarget = camera.targetTexture;
        GameSaveMenu.TogglePause(); yield return null;
        Check(GameSaveMenu.IsOpen && Time.timeScale == 0, "opening the actual pause menu freezes a double-speed simulation");
        Check(Menu.Definition == Resources.Load<PauseMenuDefinition>("ArtDecoPauseMenu"), "Unity imports the editable Art Deco pause definition");
        Check(Menu.Artwork.sprite != null && Menu.Artwork.sprite.name == "menu_frame_2", "pause uses the same gold frame and statues as the main menu");
        Check(Menu.MenuButtons.Select(item => item.name).SequenceEqual(new[]
            { "Resume", "Save game", "Load game", "Settings", "Developer Mode", "Quit to main menu", "Quit game" }),
            "the Editor pause menu retains all seven existing actions in order");
        Check(Menu.GetComponentsInChildren<ScrollRect>(true).Length == 0 && Menu.GetComponentsInChildren<UIFramedPanel>(true).Length == 0,
            "pause has no old frame or scrolling field");
        Check(Menu.Backdrop.HasCapture && Menu.Backdrop.CapturedTexture != null && Menu.Backdrop.CapturedTexture.IsCreated(),
            "pause captures a real frozen render texture of the current park");
        Check(camera.targetTexture == previousTarget, "taking the pause snapshot restores the live camera target");
        var snapshot = Menu.Backdrop.CapturedTexture; int captureCount = Menu.Backdrop.CaptureCount;
        var blurred = Menu.Backdrop.GetComponentInChildren<RawImage>().texture as RenderTexture;
        Check(blurred != null && blurred != snapshot && blurred.IsCreated() && blurred.filterMode == FilterMode.Bilinear,
            "pause displays a separate bilinear Gaussian result rather than the old sparse sampling material");
        ulong frozenHash = SnapshotHash(snapshot, true);
        hudMarker.SetActive(false); Object.Destroy(hudMarker); hudMarker = null;
        foreach (var graphic in Menu.Backdrop.GetComponentsInChildren<Graphic>(true))
            Check(!graphic.raycastTarget, "captured world graphics never intercept clicks: " + graphic.name);
        foreach (var item in Menu.MenuButtons)
        {
            Check(item.targetGraphic is Text && item.navigation.mode != Navigation.Mode.None, "pause uses keyboard-accessible plain lettering: " + item.name);
            Check(item.GetComponent<UIIcon>() == null || item.GetComponent<UIIcon>().Kind == UIIconKind.None,
                "the pause action has no legacy button icon: " + item.name);
        }
        var artwork = Menu.Artwork.sprite; var fonts = Menu.MenuButtons.Select(item => item.GetComponentInChildren<Text>().font).ToArray();
        UIThemeApplicator.ApplyAll(Canvas); yield return null;
        Check(Menu.Artwork.sprite == artwork && Menu.MenuButtons.Select(item => item.GetComponentInChildren<Text>().font).SequenceEqual(fonts),
            "global styling preserves the Art Deco pause artwork and typography");
        CheckFocusedAction("opening pause selects a usable keyboard action"); CheckHitTargets();
        Capture("Pause-1280", 1280, 720); Capture("Pause-1920", 1920, 1080);
        Capture("Pause-Small", 1000, 600); Capture("Pause-Ultrawide", 2560, 1080);
        var oldPosition = camera.transform.position; camera.transform.position += camera.transform.right * 5;
        double deadline = Time.realtimeSinceStartupAsDouble + .25;
        while (Time.realtimeSinceStartupAsDouble < deadline) yield return null;
        Check(Menu.Backdrop.CaptureCount == captureCount && Menu.Backdrop.CapturedTexture == snapshot && SnapshotHash(snapshot, false) == frozenHash,
            "paused frames and camera changes retain one frozen snapshot without per-frame recapture");
        Check(Menu.Backdrop.GetComponentInChildren<RawImage>().texture == blurred,
            "the frozen Gaussian output is reused while pause remains open");

        Click(Button("Settings")); yield return null;
        Check(SettingsPresentation.IsOpen && GameSaveMenu.IsOpen && Time.timeScale == 0, "Options opens above pause without resuming the game");
        Button("Resume").onClick.Invoke(); Check(GameSaveMenu.IsOpen && Time.timeScale == 0, "the options modal shields the underlying Resume action");
        FindButton(GameObject.Find("Settings window").transform, "Cancel").onClick.Invoke(); yield return null;
        Check(Menu.Backdrop.CapturedTexture == snapshot && Menu.Backdrop.CaptureCount == captureCount, "returning from Options retains the same frozen game backdrop");
        CheckFocusedAction("returning from Options restores a usable pause selection");

        Click(Button("Save game")); yield return null;
        Check(SaveBrowserPresentation.IsOpen && GameSaveMenu.IsOpen && Time.timeScale == 0, "Save opens its existing browser while preserving pause");
        Button("Resume").onClick.Invoke(); Check(GameSaveMenu.IsOpen && Time.timeScale == 0, "the save browser shields the underlying Resume action");
        SaveBrowserPresentation.CloseActive(); yield return null;
        Click(Button("Load game")); yield return null;
        Check(SaveBrowserPresentation.IsOpen && Menu.Backdrop.CapturedTexture == snapshot, "Load opens its existing save list above the retained backdrop");
        SaveBrowserPresentation.CloseActive(); yield return null;
        Click(Button("Quit to main menu")); yield return null;
        var confirmation = GameObject.Find("Confirm action"); Check(confirmation != null, "quit to main menu retains a confirmation");
        Button("Resume").onClick.Invoke(); Check(GameSaveMenu.IsOpen && Time.timeScale == 0, "quit confirmation shields the underlying Resume action");
        FindButton(confirmation.transform, "Cancel").onClick.Invoke(); yield return null;
        Check(SceneManager.GetActiveScene().name == "GameScene" && Menu.Backdrop.CapturedTexture == snapshot,
            "cancelling quit keeps the current park and its captured background");
        Click(Button("Quit game")); yield return null;
        confirmation = GameObject.Find("Confirm action"); Check(confirmation != null, "quit game retains a confirmation");
        FindButton(confirmation.transform, "Cancel").onClick.Invoke(); yield return null;

        float money = park.Economy.Balance; string oldCaption = Button("Developer Mode").GetComponentInChildren<Text>().text;
        Click(Button("Developer Mode")); yield return null;
        Check(DeveloperMode.Enabled && park.Economy.UnlimitedFunds && Mathf.Approximately(money, park.Economy.Balance),
            "the Editor-only control still enables developer mode and infinite money without replacing funds");
        Check(Button("Developer Mode").GetComponentInChildren<Text>().text != oldCaption && Time.timeScale == 0,
            "the developer caption updates while the park remains paused");
        Capture("Pause-Developer", 1920, 1080);
        Click(Button("Developer Mode")); Check(!DeveloperMode.Enabled && !park.Economy.UnlimitedFunds, "the developer action returns to ordinary funded play");
        Click(Button("Resume")); yield return null;
        Check(!GameSaveMenu.IsOpen && Mathf.Approximately(Time.timeScale, 2), "Resume restores the exact pre-pause double speed");
        Check(!Menu.Backdrop.HasCapture && Menu.Backdrop.CapturedTexture == null && (snapshot == null || !snapshot.IsCreated()),
            "Resume releases the captured render texture rather than retaining gameplay screenshots");
        GameSaveMenu.TogglePause(); yield return null;
        Check(Menu.Backdrop.HasCapture && Menu.Backdrop.CaptureCount == captureCount + 1 && SnapshotHash(Menu.Backdrop.CapturedTexture, false) != frozenHash,
            "opening pause again captures the newly visible game instead of showing the old camera view");
        Capture("Pause-Recaptured", 1920, 1080);
        Click(Button("Resume")); yield return null;
        camera.transform.position = oldPosition;
        SimulationSpeed.TogglePause(); Check(Time.timeScale == 0 && !GameSaveMenu.IsOpen, "simulation hold can precede opening the menu");
        GameSaveMenu.TogglePause(); yield return null; Click(Button("Resume")); yield return null;
        Check(!GameSaveMenu.IsOpen && Time.timeScale == 0, "closing pause preserves a simulation that was already held before opening it");
        SimulationSpeed.TogglePause(); Check(Mathf.Approximately(Time.timeScale, 2), "the held simulation can still resume its selected speed afterwards");
    }

    private static ulong SnapshotHash(RenderTexture source, bool validate)
    {
        var previous = RenderTexture.active; Texture2D readback = null;
        try
        {
            RenderTexture.active = source; readback = new Texture2D(source.width, source.height, TextureFormat.RGB24, false);
            readback.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0); readback.Apply();
            ulong hash = 1469598103934665603; long brightness = 0; int magenta = 0;
            var pixels = readback.GetPixels32();
            foreach (var pixel in pixels)
            {
                hash = (hash ^ pixel.r) * 1099511628211; hash = (hash ^ pixel.g) * 1099511628211; hash = (hash ^ pixel.b) * 1099511628211;
                brightness += pixel.r + pixel.g + pixel.b;
                if (pixel.r > 230 && pixel.b > 230 && pixel.g < 25) magenta++;
            }
            if (validate)
            {
                Check(brightness > (long)pixels.Length * 8 && brightness < (long)pixels.Length * 750, "the captured world is a nonblank rendered scene");
                Check(magenta < pixels.Length / 100, "world capture excludes the full-screen HUD marker and missing-shader magenta");
            }
            return hash;
        }
        finally { RenderTexture.active = previous; if (readback != null) Object.DestroyImmediate(readback); }
    }
    private static void CheckFocusedAction(string why)
    {
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        var button = selected != null ? selected.GetComponent<Button>() : null;
        Check(button != null && button.gameObject.activeInHierarchy && button.interactable
            && button.GetComponentInParent<PauseMenuPresentation>() == Menu, why);
    }
    private static void CheckHitTargets()
    {
        UnityEngine.Canvas.ForceUpdateCanvases();
        var camera = Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : Canvas.worldCamera;
        foreach (var button in Menu.MenuButtons.Where(item => item.interactable))
        {
            var rect = (RectTransform)button.transform;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
            var hit = hits.FirstOrDefault(item => item.module is GraphicRaycaster);
            Check(hit.gameObject != null && hit.gameObject.GetComponentInParent<Button>() == button,
                "the actual EventSystem reaches " + button.name + " through artwork and game blur");
        }
    }
    private static float CaptureScale(CanvasScaler scaler, int width, int height, float fallback)
    {
        if (scaler == null) return fallback;
        if (scaler.uiScaleMode == CanvasScaler.ScaleMode.ConstantPixelSize) return scaler.scaleFactor;
        if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) return fallback;
        float widthScale = width / Mathf.Max(1f, scaler.referenceResolution.x), heightScale = height / Mathf.Max(1f, scaler.referenceResolution.y);
        switch (scaler.screenMatchMode)
        {
            case CanvasScaler.ScreenMatchMode.Expand: return Mathf.Min(widthScale, heightScale);
            case CanvasScaler.ScreenMatchMode.Shrink: return Mathf.Max(widthScale, heightScale);
            default: return Mathf.Pow(2, Mathf.Lerp(Mathf.Log(widthScale, 2), Mathf.Log(heightScale, 2), scaler.matchWidthOrHeight));
        }
    }
    private static void Capture(string name, int width, int height)
    {
        Directory.CreateDirectory(Captures);
        var canvas = Canvas; var camera = Camera.main;
        var oldTarget = camera.targetTexture; var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera;
        float oldDistance = canvas.planeDistance; var oldActive = RenderTexture.active;
        var scaler = canvas.GetComponent<CanvasScaler>(); bool scalerWasEnabled = scaler != null && scaler.enabled;
        float oldScaleFactor = canvas.scaleFactor;
        var buttonTints = Menu.MenuButtons.Select(button => button.targetGraphic.canvasRenderer.GetColor()).ToArray();
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); target.Create();
        Texture2D image = null;
        try
        {
            camera.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            float exportScale = CaptureScale(scaler, width, height, oldScaleFactor);
            if (scaler != null) scaler.enabled = false;
            canvas.scaleFactor = exportScale;
            UnityEngine.Canvas.ForceUpdateCanvases(); Menu.RefreshLayout();
            UIThemeApplicator.ApplyAll(canvas); UnityEngine.Canvas.ForceUpdateCanvases();
            foreach (var button in Menu.MenuButtons)
                button.targetGraphic.canvasRenderer.SetColor((!button.interactable ? button.colors.disabledColor
                    : EventSystem.current != null && EventSystem.current.currentSelectedGameObject == button.gameObject
                        ? button.colors.selectedColor : button.colors.normalColor) * button.colors.colorMultiplier);
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            Check(Mathf.Abs(Menu.LayoutRoot.lossyScale.x - Menu.LayoutRoot.lossyScale.y) < .0001f, name + " scales the menu uniformly");
            Check(Mathf.Abs(Menu.Artwork.rectTransform.rect.width / Menu.Artwork.rectTransform.rect.height
                - Menu.Artwork.sprite.rect.width / Menu.Artwork.sprite.rect.height) < .001f, name + " preserves the source frame proportions");
            var ordered = Menu.MenuButtons.Select(item => (RectTransform)item.transform).OrderByDescending(item => item.anchoredPosition.y).ToArray();
            for (int i = 1; i < ordered.Length; i++)
            {
                var previous = ordered[i - 1]; var next = ordered[i];
                Check(previous.anchoredPosition.y - previous.rect.height * previous.pivot.y
                    >= next.anchoredPosition.y + next.rect.height * (1 - next.pivot.y) - .5f, name + " keeps neighbouring actions separate");
            }
            foreach (var button in Menu.MenuButtons)
            {
                var corners = new Vector3[4]; ((RectTransform)button.transform).GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var point = RectTransformUtility.WorldToScreenPoint(camera, corner);
                    Check(point.x >= -.5f && point.x <= width + .5f && point.y >= -.5f && point.y <= height + .5f,
                        name + " keeps " + button.name + " inside the viewport");
                }
                var label = button.GetComponentInChildren<Text>();
                Check(label.font != null && label.preferredHeight <= label.rectTransform.rect.height + 2, name + " fits " + button.name + " text");
            }
            RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            var pixels = image.GetPixels32(); long brightness = 0; int magenta = 0;
            foreach (var pixel in pixels) { brightness += pixel.r + pixel.g + pixel.b; if (pixel.r > 230 && pixel.b > 230 && pixel.g < 25) magenta++; }
            Check(brightness > (long)pixels.Length * 8 && brightness < (long)pixels.Length * 750, name + " renders a nonblank GPU image");
            Check(magenta < pixels.Length / 100, name + " has no missing-shader magenta");
            File.WriteAllBytes(Path.Combine(Captures, name + ".png"), image.EncodeToPNG()); captures++;
        }
        finally
        {
            camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera; canvas.planeDistance = oldDistance;
            for (int i = 0; i < Menu.MenuButtons.Count; i++) Menu.MenuButtons[i].targetGraphic.canvasRenderer.SetColor(buttonTints[i]);
            if (scaler != null) scaler.enabled = scalerWasEnabled;
            canvas.scaleFactor = oldScaleFactor; RenderTexture.active = oldActive;
            if (image != null) Object.DestroyImmediate(image); target.Release(); Object.DestroyImmediate(target);
            UnityEngine.Canvas.ForceUpdateCanvases(); Menu.RefreshLayout(); UnityEngine.Canvas.ForceUpdateCanvases();
        }
    }
}
