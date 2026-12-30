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
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Art Deco scrolling options, staged preferences and menu/pause continuity. Disposable project only.</summary>
[InitializeOnLoad]
public static class ArtDecoOptionsValidation
{
    private const string Running = "ArtDecoOptionsValidation.running";
    private static IEnumerator steps;
    private static int checks, captures;
    private static double began;
    private static Keyboard keyboard, previousKeyboard;
    private static InputSettings inputSettings, previousSettings;
    private static bool previousBackground;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "ArtDecoOptionsValidationResults.txt");
    private static string Captures => Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "ArtDecoOptionsValidation");
    private static Canvas Canvas => SceneTransition.GameplayCanvas;
    private static SettingsPresentation Options => Object.FindFirstObjectByType<SettingsPresentation>();
    private static Button[] ActiveButtons => Options.GetComponentsInChildren<Button>().Where(item => item.gameObject.activeInHierarchy).ToArray();
    private static readonly MethodInfo UpdateInput = typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic,
        null, new[] { typeof(InputUpdateType) }, null);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("ART DECO OPTIONS PASS: " + why); }
    private static bool Near(float left, float right) => Mathf.Abs(left - right) < .002f;
    private static Button FindButton(Transform root, string name)
        => root.GetComponentsInChildren<Button>(true).Single(button => button.name == name);
    private static T Control<T>(string name) where T : Component
        => Options.GetComponentsInChildren<T>(true).Single(item => item.name == name);
    private static void Click(Button button)
    {
        Check(button != null && button.gameObject.activeInHierarchy && button.interactable,
            "the real options control is available: " + (button == null ? "missing" : button.name));
        button.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
    }
    static ArtDecoOptionsValidation()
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
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "ArtDecoOptionsValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }
    private static void Cleanup()
    {
        GameInput.CancelCapture();
        if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
        if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
        if (previousSettings != null) InputSystem.settings = previousSettings;
        if (inputSettings != null) Object.DestroyImmediate(inputSettings);
        if (previousSettings != null) Application.runInBackground = previousBackground;
        keyboard = null; inputSettings = null;
        SettingsPresentation.CloseActive();
        if (SettingsPresentation.IsOpen) SettingsPresentation.CloseActive();
        GameSettings.ResetDefaults(); Time.timeScale = 1;
    }
    private static void Tick()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 300)
                throw new Exception("Art Deco options preparation failed or timed out.");
            if (steps.MoveNext()) return;
            steps = null; Cleanup();
            File.WriteAllText(Result, "PASS: " + checks + " Art Deco scrolling options, staged Apply/Cancel preferences, inline bindings, menu/pause continuity and GPU checks; " + captures + " captures.");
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
        Check(Application.persistentDataPath.Contains("ArtDecoOptionsValidation"), "the fixture owns isolated preferences and save data");
        Check(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "validation uses a real graphics device");
        GameSettings.ResetDefaults(); SetupKeyboard();
        var main = Object.FindFirstObjectByType<MainMenuPresentation>();
        string initialState = RuntimeState();
        OpenMainOptions(main); yield return null;
        Check(SettingsPresentation.IsOpen && Time.timeScale == 1, "opening Options from the main menu preserves running simulation time");
        Check(Options.Definition == Resources.Load<OptionsMenuDefinition>("ArtDecoOptions"), "Unity imports the editable Art Deco options definition");
        foreach (var heading in Options.GetComponentsInChildren<Text>(true).Where(text => text.name.EndsWith(" section", StringComparison.Ordinal)))
            Check(heading.alignment == TextAnchor.MiddleCenter && heading.fontSize == Options.Definition.sectionHeadingFontSize
                && heading.fontSize > Options.Definition.bodyFontSize,
                "the section heading is larger and centred: " + heading.name);
        var master = Control<Slider>("Master volume");
        var sliderFrame = master.transform.Find("Slider frame").GetComponent<Image>();
        Check(sliderFrame.sprite != null && sliderFrame.sprite.texture == Options.Definition.sliderFrame.texture
            && Options.Definition.sliderFrame.name == "slider_round_2", "sliders use the requested round-ended artwork");
        // The current ArtDecoOptions layout leaves 16 units between sections.
        Check(Options.Definition.rowHeight <= 60 && Options.Definition.sectionGap <= 16
            && Options.Definition.sliderRectInRow.yMin >= 0 && Options.Definition.dropdownRectInRow.yMin >= 0
            && Options.Definition.sliderRectInRow.yMax <= Options.Definition.rowHeight
            && Options.Definition.dropdownRectInRow.yMax <= Options.Definition.rowHeight,
            "the compact settings rows retain room for the complete slider and dropdown hit targets");
        foreach (var image in new[] { Options.FrameImage, Options.HeaderImage })
            Check(image != null && image.sprite != null && AssetDatabase.GetAssetPath(image.sprite).StartsWith("Assets/Mythologicum/UI/Art Deco GUI/", StringComparison.Ordinal),
                "the options frame/header use imported Art Deco artwork");
        Check(Options.GetComponentsInChildren<UIFramedPanel>(true).Length == 0, "Options uses its own Art Deco frame");
        Check(Options.SettingsScroll != null && Options.SettingsScroll.vertical && !Options.SettingsScroll.horizontal
            && Options.SettingsScroll.content == Options.SettingsContent && Options.SettingsScroll.viewport != null,
            "all settings share one vertically scrolling content area");
        Check(Options.SettingsContent.rect.height > Options.SettingsScroll.viewport.rect.height + 200,
            "the content extends below the viewport instead of hiding preferences behind tabs");
        Check(Options.SettingsScroll.verticalNormalizedPosition > .999f,
            "opening Options starts at the top of the unified list");
        Check(Options.SettingsScroll.viewport.GetComponent<RectMask2D>() != null || Options.SettingsScroll.viewport.GetComponent<Mask>() != null,
            "the settings viewport clips controls at its boundaries");
        var scrollbar = Options.SettingsScroll.verticalScrollbar;
        Check(scrollbar != null && scrollbar.gameObject.activeInHierarchy && scrollbar.GetComponentsInChildren<Image>(true)
            .Any(image => image.sprite != null && (AssetDatabase.GetAssetPath(image.sprite).StartsWith("Assets/Mythologicum/UI/Art Deco GUI/", StringComparison.Ordinal)
                || AssetDatabase.GetAssetPath(image.sprite.texture).StartsWith("Assets/Mythologicum/UI/Art Deco GUI/", StringComparison.Ordinal))),
            "a working gold Art Deco scrollbar is present at the side");
        Check(Options.ApplyButton != null && Options.CancelButton != null && Options.ResetButton != null,
            "the permanent footer offers Apply, Cancel and Reset defaults");
        Check(Options.GetComponentsInChildren<Button>(true).Count(item => item.name.StartsWith("Rebind ", StringComparison.Ordinal))
            == Enum.GetValues(typeof(GameplayAction)).Length, "all configurable gameplay bindings are present in the same list");
        var frame = Options.FrameImage.sprite; var header = Options.HeaderImage.sprite;
        UIThemeApplicator.ApplyAll(Canvas); yield return null;
        Check(Options.FrameImage.sprite == frame && Options.HeaderImage.sprite == header, "global maintenance preserves Art Deco options art");
        Options.ScrollTo("Master volume"); yield return null;
        Check(Options.SettingsScroll.verticalNormalizedPosition > .999f,
            "navigating to the first option does not move focus to a closed offscreen selector");
        CheckHitTargets(); Capture("Options-Top-1280", 1280, 720); Capture("Options-Top-1920", 1920, 1080);
        float firstPosition = Options.SettingsScroll.verticalNormalizedPosition;
        Options.SettingsScroll.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, -4) });
        UnityEngine.Canvas.ForceUpdateCanvases();
        Check(Options.SettingsScroll.verticalNormalizedPosition < firstPosition,
            "a real scroll-wheel event moves the unified settings list");
        scrollbar.value = .5f; UnityEngine.Canvas.ForceUpdateCanvases();
        Check(Mathf.Abs(Options.SettingsScroll.verticalNormalizedPosition - .5f) < .02f, "moving the gold scrollbar controls the settings content");
        Options.ScrollTo("Movement keys"); yield return null;
        var cameraHelp = Control<Text>("Movement keys");
        Check(cameraHelp.text.Contains(Options.Draft.KeyCaption(GameplayAction.ResetTilt))
            && cameraHelp.text.Contains(Options.Draft.KeyCaption(GameplayAction.TiltSteeper))
            && cameraHelp.text.Contains(Options.Draft.KeyCaption(GameplayAction.TiltFlatter))
            && cameraHelp.preferredHeight <= cameraHelp.rectTransform.rect.height + 2,
            "Camera help fits and displays the configured tilt keys");
        Capture("Options-Camera", 1280, 720);
        var backdrop = main.Backdrop.GetComponentsInChildren<RawImage>(true).First(); var firstUV = backdrop.uvRect;
        double deadline = Time.realtimeSinceStartupAsDouble + .3;
        while (Time.realtimeSinceStartupAsDouble < deadline) yield return null;
        Check(backdrop.uvRect != firstUV, "the main-menu background keeps moving behind Options");
        StagePreferences();
        Check(RuntimeState() == initialState && Near(Options.Draft.MasterVolume, .37f),
            "changing sliders, dropdowns and language edits the draft without changing runtime preferences or saved values");
        Options.ScrollTo("Rebind Buildings"); yield return null;
        Click(FindButton(Options.transform, "Rebind Buildings"));
        Check(GameInput.IsCapturing && GameInput.BlocksGameplayInput, "the real inline binding control starts protected key capture");
        KeyState(Key.F8); GameInput.UpdateCapture(); KeyState(); yield return null;
        Check(!GameInput.IsCapturing && Options.Draft.GetKey(GameplayAction.Buildings) == Key.F8
            && GameInput.GetKey(GameplayAction.Buildings) == GameInput.DefaultKey(GameplayAction.Buildings) && RuntimeState() == initialState,
            "capturing a real key edits only the draft binding until Apply");
        Options.ScrollTo("Language"); yield return null;
        CheckHitTargets(); Capture("Options-Middle", 1920, 1080);
        Options.ScrollTo("Rebind ResetTilt"); yield return null;
        CheckHitTargets(); Capture("Options-Bindings-Bottom", 1920, 1080);
        Capture("Options-Small", 1000, 600); Capture("Options-Ultrawide", 2560, 1080);
        Click(Options.CancelButton); yield return null;
        Check(!SettingsPresentation.IsOpen && main.gameObject.activeInHierarchy && RuntimeState() == initialState && Time.timeScale == 1,
            "Cancel closes Options and discards every draft change including language and keys");

        OpenMainOptions(main); yield return null;
        StagePreferences(); Options.ScrollTo("Rebind Buildings"); yield return null;
        Click(FindButton(Options.transform, "Rebind Buildings")); KeyState(Key.F8); GameInput.UpdateCapture(); KeyState(); yield return null;
        int expectedQuality = Control<Dropdown>("Quality").value, expectedMode = Control<Dropdown>("Window mode").value;
        float expectedScale = Control<Slider>("Interface scale").value;
        Check(RuntimeState() == initialState, "a second edited draft is still unapplied before Apply");
        Click(Options.ApplyButton); yield return null;
        Check(!SettingsPresentation.IsOpen && Near(GameSettings.MasterVolume, .37f) && Near(AudioListener.volume, .37f)
            && Near(GameSettings.MoveSensitivity, 1.4f) && Near(GameSettings.RotationSensitivity, 1.6f) && Near(GameSettings.ZoomSensitivity, 1.8f),
            "Apply closes Options and commits audio and camera preferences to the live game");
        Check(GameSettings.WindowMode == expectedMode && GameSettings.Quality == expectedQuality && QualitySettings.GetQualityLevel() == expectedQuality
            && Near(GameSettings.UIScale, expectedScale) && Loc.Language == GameLanguage.FRENCH,
            "Apply commits graphics, display, interface scale and language together");
        Check(!GameSettings.CartoonShader && GameSettings.AntiAliasing == AntiAliasingOption.FXAA && GameSettings.VSync
            && PlayerPrefs.GetInt("Mythologicum.Settings.CartoonShader", -1) == 0
            && PlayerPrefs.GetInt("Mythologicum.Settings.AntiAliasing", -1) == (int)AntiAliasingOption.FXAA
            && PlayerPrefs.GetInt("Mythologicum.Settings.VSync", -1) == 1, "Apply persists the graphics choices independently of quality");
        Check(GameInput.GetKey(GameplayAction.Buildings) == Key.F8 && PlayerPrefs.GetInt("Mythologicum.Controls.Buildings") == (int)Key.F8
            && Near(PlayerPrefs.GetFloat("Mythologicum.Settings.Volume"), .37f)
            && Near(PlayerPrefs.GetFloat("Mythologicum.Settings.CameraMove"), 1.4f)
            && Near(PlayerPrefs.GetFloat("Mythologicum.Settings.UIScale"), expectedScale) && !GameSettings.HasUnsavedChanges,
            "Apply persists the committed preferences and key binding");
        string committedState = RuntimeState();
        OpenMainOptions(main); yield return null;
        Check(Control<Dropdown>("Cartoon Shader").value == 0 && Control<Dropdown>("VSync").value == 1
            && Control<Dropdown>("Anti-aliasing").value == (int)AntiAliasingOption.FXAA
            && Near(Control<Slider>("Master volume").value, .37f) && Options.Draft.GetKey(GameplayAction.Buildings) == Key.F8,
            "reopening Options creates its draft from the committed values");
        Click(Options.ResetButton); yield return null;
        Check(SettingsPresentation.IsOpen && Near(Options.Draft.MasterVolume, 1) && Options.Draft.GetKey(GameplayAction.Buildings) == GameInput.DefaultKey(GameplayAction.Buildings)
            && RuntimeState() == committedState, "Reset defaults changes the draft without silently committing it");
        Click(Options.CancelButton); yield return null;
        Check(RuntimeState() == committedState, "Cancel after Reset leaves all committed preferences intact");
        OpenMainOptions(main); yield return null; Click(Options.ResetButton); yield return null; Click(Options.ApplyButton); yield return null;
        Check(GameSettings.CartoonShader && !GameSettings.VSync && GameSettings.AntiAliasing == AntiAliasingOption.SMAAHigh
            && Near(GameSettings.MasterVolume, 1) && Near(GameSettings.MoveSensitivity, 1) && Near(GameSettings.RotationSensitivity, 1)
            && Near(GameSettings.ZoomSensitivity, 1) && Near(GameSettings.UIScale, 1) && Loc.Language == GameLanguage.ENGLISH
            && GameInput.GetKey(GameplayAction.Buildings) == GameInput.DefaultKey(GameplayAction.Buildings),
            "Reset followed by Apply commits all defaults including the gameplay keys");
        string resetState = RuntimeState();
        OpenMainOptions(main); yield return null; Options.ScrollTo("Rebind Buildings"); yield return null;
        Click(FindButton(Options.transform, "Rebind Buildings")); SettingsPresentation.CloseActive(); yield return null;
        Check(!GameInput.IsCapturing && SettingsPresentation.IsOpen, "the first Escape-style close cancels key capture without closing Options");
        SettingsPresentation.CloseActive(); yield return null;
        Check(!SettingsPresentation.IsOpen && RuntimeState() == resetState, "the next Escape-style close discards the draft safely");

        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions
            { width = 50, depth = 50, seed = 120326, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false;
        var cameraData = park.GetComponent<UniversalAdditionalCameraData>();
        Check(cameraData.renderPostProcessing && cameraData.antialiasing == AntialiasingMode.SubpixelMorphologicalAntiAliasing
            && cameraData.antialiasingQuality == AntialiasingQuality.High, "new parks use high quality SMAA by default");
        foreach (AntiAliasingOption option in Enum.GetValues(typeof(AntiAliasingOption)))
        {
            var draft = SettingsDraft.Capture();
            draft.AntiAliasing = option;
            draft.CartoonShader = false;
            draft.VSync = true;
            Check(draft.Apply(out _) && !GameSettings.CartoonShader && cameraData.requiresDepthTexture && QualitySettings.vSyncCount == 1,
                "live graphics changes apply with " + option);
            var expected = option == AntiAliasingOption.Off ? AntialiasingMode.None
                : option == AntiAliasingOption.FXAA ? AntialiasingMode.FastApproximateAntialiasing
                : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            Check(cameraData.antialiasing == expected && (expected != AntialiasingMode.SubpixelMorphologicalAntiAliasing
                || (int)cameraData.antialiasingQuality == (int)option - (int)AntiAliasingOption.SMAALow),
                "gameplay camera updates immediately for " + option);
            yield return null;
        }
        GameSettings.SetGraphics(GameSettings.DefaultCartoonShader, GameSettings.DefaultAntiAliasing, GameSettings.DefaultVSync);
        GameSettings.Save();
        GameSaveMenu.TogglePause(); yield return null;
        var pause = Object.FindFirstObjectByType<PauseMenuPresentation>(); var frozen = pause.Backdrop.CapturedTexture; int captureCount = pause.Backdrop.CaptureCount;
        Click(FindButton(pause.transform, "Settings")); yield return null;
        Check(SettingsPresentation.IsOpen && GameSaveMenu.IsOpen && Time.timeScale == 0, "opening pause Options preserves the paused simulation");
        Options.ScrollTo("Master volume"); yield return null; Capture("Options-FromPause", 1920, 1080);
        Check(pause.Backdrop.CapturedTexture == frozen && pause.Backdrop.CaptureCount == captureCount, "pause Options retains the same frozen game background without recapture");
        string pausedState = RuntimeState(); Control<Slider>("Master volume").value = .21f;
        Click(Options.CancelButton); yield return null;
        Check(!SettingsPresentation.IsOpen && GameSaveMenu.IsOpen && Time.timeScale == 0 && pause.Backdrop.CapturedTexture == frozen && RuntimeState() == pausedState,
            "Cancel returns to the existing pause screen without committing audio or replacing its captured park");
        Click(FindButton(pause.transform, "Resume")); yield return null;
        Check(!GameSaveMenu.IsOpen && Near(Time.timeScale, 1), "the park resumes normally after cancelling pause Options");
    }
    private static void OpenMainOptions(MainMenuPresentation main)
        => Click(FindButton(main.transform, "Settings"));
    private static void StagePreferences()
    {
        SetSlider("Master volume", .37f); SetSlider("Camera movement", 1.4f);
        SetSlider("Camera rotation", 1.6f); SetSlider("Camera zoom", 1.8f);
        SetSlider("Interface scale", 1.15f);
        Options.ScrollTo("Quality"); var quality = Control<Dropdown>("Quality");
        quality.value = (quality.value + 1) % Mathf.Max(1, quality.options.Count);
        Control<Dropdown>("Cartoon Shader").value = 0;
        Control<Dropdown>("VSync").value = 1;
        var aa = Control<Dropdown>("Anti-aliasing");
        Check(aa.options.Count == Enum.GetValues(typeof(AntiAliasingOption)).Length, "every anti-aliasing option is available");
        aa.value = (int)AntiAliasingOption.FXAA;
        Options.ScrollTo("Window mode"); var display = Control<Dropdown>("Window mode");
        display.value = (display.value + 1) % Mathf.Max(1, display.options.Count);
        Options.ScrollTo("Language"); Control<Dropdown>("Language").value = (int)GameLanguage.FRENCH;
    }
    private static void SetSlider(string name, float value)
    {
        Options.ScrollTo(name); var slider = Control<Slider>(name);
        slider.value = Mathf.Clamp(value, slider.minValue, slider.maxValue);
    }
    private static string RuntimeState()
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var text = new System.Text.StringBuilder();
        foreach (float value in new[] { GameSettings.MasterVolume, AudioListener.volume, GameSettings.MoveSensitivity,
            GameSettings.RotationSensitivity, GameSettings.ZoomSensitivity, GameSettings.UIScale }) text.Append(value.ToString("R", culture)).Append('|');
        text.Append(GameSettings.WindowMode).Append('|').Append(GameSettings.Quality).Append('|').Append(QualitySettings.GetQualityLevel()).Append('|').Append(Loc.Language).Append('|');
        foreach (string key in new[] { "Volume", "CameraMove", "CameraRotation", "CameraZoom", "UIScale" })
            text.Append(PlayerPrefs.GetFloat("Mythologicum.Settings." + key, -9999).ToString("R", culture)).Append('|');
        text.Append(GameSettings.CartoonShader).Append('|').Append(GameSettings.AntiAliasing).Append('|').Append(GameSettings.VSync).Append('|');
        foreach (string key in new[] { "WindowMode", "Quality", "CartoonShader", "AntiAliasing", "VSync" })
            text.Append(PlayerPrefs.GetInt("Mythologicum.Settings." + key, -9999)).Append('|');
        text.Append(PlayerPrefs.GetString("Mythologicum.Settings.Language", "missing")).Append('|');
        foreach (GameplayAction action in Enum.GetValues(typeof(GameplayAction)))
            text.Append((int)GameInput.GetKey(action)).Append(':').Append(PlayerPrefs.GetInt("Mythologicum.Controls." + action, -9999)).Append('|');
        return text.ToString();
    }
    private static void SetupKeyboard()
    {
        previousKeyboard = Keyboard.current; previousSettings = InputSystem.settings; previousBackground = Application.runInBackground;
        inputSettings = Object.Instantiate(previousSettings);
        inputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        inputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = inputSettings; Application.runInBackground = true;
        keyboard = InputSystem.AddDevice<Keyboard>("Art Deco options validation keyboard"); KeyState();
    }
    private static void KeyState(params Key[] keys)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        UpdateInput.Invoke(null, new object[] { InputUpdateType.Dynamic }); keyboard.MakeCurrent();
    }
    private static bool InVisibleContent(RectTransform rect)
    {
        if (!rect.IsChildOf(Options.SettingsContent)) return true;
        var corners = new Vector3[4]; rect.GetWorldCorners(corners); var viewport = Options.SettingsScroll.viewport;
        foreach (var corner in corners)
        {
            Vector2 point = viewport.InverseTransformPoint(corner);
            if (!viewport.rect.Contains(point)) return false;
        }
        return true;
    }
    private static void CheckHitTargets()
    {
        UnityEngine.Canvas.ForceUpdateCanvases(); var camera = Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : Canvas.worldCamera;
        foreach (var item in Options.GetComponentsInChildren<Selectable>().Where(control => control.gameObject.activeInHierarchy && control.interactable))
        {
            var rect = (RectTransform)item.transform; if (!InVisibleContent(rect)) continue;
            var point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
            var hit = hits.FirstOrDefault(value => value.module is GraphicRaycaster);
            Check(hit.gameObject != null && hit.gameObject.GetComponentInParent<Selectable>() == item, "the actual EventSystem reaches visible " + item.name);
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
        Directory.CreateDirectory(Captures); var canvas = Canvas; var camera = Camera.main;
        var oldTarget = camera.targetTexture; var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera;
        float scrollPosition = Options.SettingsScroll.verticalNormalizedPosition;
        float oldDistance = canvas.planeDistance; var oldActive = RenderTexture.active;
        var scaler = canvas.GetComponent<CanvasScaler>(); bool scalerWasEnabled = scaler != null && scaler.enabled; float oldScaleFactor = canvas.scaleFactor;
        var buttons = ActiveButtons; var tints = buttons.Select(item => item.targetGraphic.canvasRenderer.GetColor()).ToArray();
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); target.Create(); Texture2D image = null;
        try
        {
            camera.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            float exportScale = CaptureScale(scaler, width, height, oldScaleFactor); if (scaler != null) scaler.enabled = false; canvas.scaleFactor = exportScale;
            UnityEngine.Canvas.ForceUpdateCanvases(); Options.RefreshLayout(); UIThemeApplicator.ApplyAll(canvas); UnityEngine.Canvas.ForceUpdateCanvases();
            Options.SettingsScroll.verticalNormalizedPosition = scrollPosition; UnityEngine.Canvas.ForceUpdateCanvases();
            foreach (var button in buttons)
                if (button.targetGraphic is Text) button.targetGraphic.canvasRenderer.SetColor((!button.interactable ? button.colors.disabledColor
                    : EventSystem.current != null && EventSystem.current.currentSelectedGameObject == button.gameObject ? button.colors.selectedColor : button.colors.normalColor) * button.colors.colorMultiplier);
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            Check(Mathf.Abs(Options.LayoutRoot.lossyScale.x - Options.LayoutRoot.lossyScale.y) < .0001f, name + " scales the options layout uniformly");
            foreach (var control in Options.GetComponentsInChildren<Selectable>().Where(item => item.gameObject.activeInHierarchy))
            {
                if (!InVisibleContent((RectTransform)control.transform)) continue;
                var corners = new Vector3[4]; ((RectTransform)control.transform).GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var point = RectTransformUtility.WorldToScreenPoint(camera, corner);
                    Check(point.x >= -.5f && point.x <= width + .5f && point.y >= -.5f && point.y <= height + .5f, name + " keeps " + control.name + " in the viewport");
                }
            }
            foreach (var text in Options.GetComponentsInChildren<Text>().Where(item => item.gameObject.activeInHierarchy && item.isActiveAndEnabled && InVisibleContent(item.rectTransform)))
                Check(text.font != null && text.preferredHeight <= text.rectTransform.rect.height + 3, name + " retains readable fitting text: " + text.name);
            RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply(); var pixels = image.GetPixels32(); long brightness = 0; int magenta = 0;
            foreach (var pixel in pixels) { brightness += pixel.r + pixel.g + pixel.b; if (pixel.r > 230 && pixel.b > 230 && pixel.g < 25) magenta++; }
            Check(brightness > (long)pixels.Length * 8 && brightness < (long)pixels.Length * 750, name + " renders a nonblank GPU image");
            Check(magenta < pixels.Length / 100, name + " has no missing-shader magenta");
            File.WriteAllBytes(Path.Combine(Captures, name + ".png"), image.EncodeToPNG()); captures++;
        }
        finally
        {
            camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera; canvas.planeDistance = oldDistance;
            for (int i = 0; i < buttons.Length; i++) buttons[i].targetGraphic.canvasRenderer.SetColor(tints[i]);
            if (scaler != null) scaler.enabled = scalerWasEnabled; canvas.scaleFactor = oldScaleFactor; RenderTexture.active = oldActive;
            if (image != null) Object.DestroyImmediate(image); target.Release(); Object.DestroyImmediate(target);
            UnityEngine.Canvas.ForceUpdateCanvases(); Options.RefreshLayout(); UnityEngine.Canvas.ForceUpdateCanvases();
            Options.SettingsScroll.verticalNormalizedPosition = scrollPosition; UnityEngine.Canvas.ForceUpdateCanvases();
        }
    }
}
