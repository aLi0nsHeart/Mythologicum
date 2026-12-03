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

/// <summary>Production menu, GPU rendering, background animation and save navigation. Disposable project only.</summary>
[InitializeOnLoad]
public static class ArtDecoMainMenuValidation
{
    private const string Running = "ArtDecoMainMenuValidation.running";
    private const string OlderId = "manual-11111111111111111111111111111111";
    private const string LatestId = "manual-22222222222222222222222222222222";
    private const string DamagedId = "manual-33333333333333333333333333333333";
    private static IEnumerator steps;
    private static int checks, captures;
    private static double began;
    private static MainMenuBackgroundAppearance editedAppearance;
    private static string originalAppearance;
    private static string extraBackgroundPath;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "ArtDecoMainMenuValidationResults.txt");
    private static string Captures => Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "ArtDecoMainMenuValidation");
    private static Canvas Canvas => SceneTransition.GameplayCanvas;
    private static MainMenuPresentation Menu => Object.FindFirstObjectByType<MainMenuPresentation>();
    private static Button Button(string name) => Menu.MenuButtons.Single(button => button.name == name);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("ART DECO MENU PASS: " + why); }
    private static void Click(Button button)
    {
        Check(button != null && button.gameObject.activeInHierarchy && button.interactable,
            "the real control is available: " + (button == null ? "missing" : button.name));
        button.onClick.Invoke(); UnityEngine.Canvas.ForceUpdateCanvases();
    }
    private static Button FindButton(Transform root, string name)
        => root.GetComponentsInChildren<Button>(true).Single(button => button.name == name);

    static ArtDecoMainMenuValidation()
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
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "ArtDecoMainMenuValidation";
        if (File.Exists(Result)) File.Delete(Result);
        Mythologicum.Editor.MainMenuBackgroundCatalogBuilder.Rebuild();
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }
    private static void Cleanup()
    {
        if (editedAppearance != null && originalAppearance != null) JsonUtility.FromJsonOverwrite(originalAppearance, editedAppearance);
        if (extraBackgroundPath != null)
        {
            AssetDatabase.DeleteAsset(extraBackgroundPath); extraBackgroundPath = null;
            Mythologicum.Editor.MainMenuBackgroundCatalogBuilder.Rebuild();
        }
        editedAppearance = null; originalAppearance = null; Time.timeScale = 1;
    }
    private static void Tick()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 300)
                throw new Exception("Art Deco menu preparation failed or timed out.");
            if (steps.MoveNext()) return;
            steps = null; Cleanup();
            File.WriteAllText(Result, "PASS: " + checks + " Art Deco menu, live hit testing, background motion, crossfade, save navigation and GPU checks; " + captures + " captures.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            steps = null; Cleanup(); Debug.LogException(error);
            File.WriteAllText(Result, "FAIL after " + checks + " checks: " + error); EditorApplication.Exit(1);
        }
    }
    private static IEnumerator Run()
    {
        while (Menu == null) yield return null;
        Check(Application.persistentDataPath.Contains("ArtDecoMainMenuValidation"), "the fixture owns an isolated save directory");
        foreach (string id in new[] { OlderId, LatestId, DamagedId, SaveSlotPaths.Legacy })
        {
            string path = SaveSlotPaths.Resolve(Application.persistentDataPath, id);
            foreach (string file in new[] { path, path + ".bak", path + ".tmp" }) if (File.Exists(file)) File.Delete(file);
        }
        Menu.RefreshSaveAvailability();
        Check(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "validation uses a real graphics device");
        BackdropGaussianNativeChecks.Run(Check);
        Check(Menu.Definition == Resources.Load<MainMenuDefinition>("ArtDecoMainMenu"), "Unity imports the editable Art Deco menu definition");
        Check(Menu.GameTitle.text == Loc.Text(Menu.Definition.titleId).ToUpperInvariant()
            && Menu.GameTitle.font == (Menu.Definition.titleFont != null ? Menu.Definition.titleFont : Menu.Definition.font),
            "the game name uses the localized title and preserves the designer's font override (text=" + Menu.GameTitle.text
            + ", expected=" + Loc.Text(Menu.Definition.titleId).ToUpperInvariant() + ", font=" + Menu.GameTitle.font?.name
            + ", override=" + Menu.Definition.titleFont?.name + ", body=" + Menu.Definition.font?.name + ")");
        Check(Menu.Definition.panelOffset.y < 0 && Menu.Definition.panelScale < 1,
            "Unity imports the lower, slightly smaller panel placement beneath the game title");
        Check(Menu.Artwork.sprite != null && Menu.Artwork.sprite.name == "menu_frame_2"
            && AssetDatabase.GetAssetPath(Menu.Artwork.sprite).StartsWith("Assets/Mythologicum/UI/Art Deco GUI/", StringComparison.Ordinal),
            "the menu uses the reference's combined gold frame and statues");
        Check(Menu.MenuButtons.Select(button => button.name).SequenceEqual(new[] { "Continue", "Load Game", "New Game", "Settings", "Quit" }),
            "five actions retain the reference's order and existing navigation names");
        Check(!Button("Continue").interactable && !Button("Load Game").interactable,
            "Continue and Load Game are disabled without a saved park");
        Check(Button("New Game").interactable && Button("Settings").interactable && Button("Quit").interactable,
            "new park, options and exit remain available");
        CheckFocusedAction("the initial keyboard selection is an available main-menu action");
        Check(Button("Settings").GetComponentInChildren<Text>().text == Loc.Text("ui.menu.options").ToUpperInvariant()
            && Button("Quit").GetComponentInChildren<Text>().text == Loc.Text("ui.menu.exit").ToUpperInvariant(),
            "Options and Exit use the reference's localized captions");
        Check(Menu.GetComponentsInChildren<ScrollRect>(true).Length == 0
            && Menu.GetComponentsInChildren<UIFramedPanel>(true).Length == 0,
            "the new main menu contains no legacy frame or scrolling field");
        foreach (var button in Menu.MenuButtons)
        {
            Check(button.navigation.mode != Navigation.Mode.None, "keyboard navigation remains available for " + button.name);
            var symbol = button.GetComponent<UIIcon>();
            Check(symbol == null || symbol.Kind == UIIconKind.None, "plain text keeps " + button.name + " free of legacy icons");
        }
        var fonts = Menu.MenuButtons.Select(button => button.GetComponentInChildren<Text>().font).ToArray();
        var artwork = Menu.Artwork.sprite;
        UIThemeApplicator.ApplyAll(Canvas); yield return null;
        Check(Menu.Artwork.sprite == artwork && Menu.MenuButtons.Select(button => button.GetComponentInChildren<Text>().font).SequenceEqual(fonts),
            "global maintenance preserves the menu's own artwork and typography");
        Check(Menu.Backdrop != null && Menu.Backdrop.ImageCount == MainMenuBackgroundCatalog.Current.images.Length && Menu.Backdrop.ImageCount >= 3,
            "all imported folder images are available to the menu through its runtime resource catalogue");
        var blur = Resources.Load<Shader>("UI/MainMenuBackdropBlur");
        Check(blur != null && blur.isSupported, "the included blur shader is supported and survives resource loading");
        foreach (var image in Menu.Backdrop.GetComponentsInChildren<Graphic>(true))
            Check(!image.raycastTarget, "background layers never intercept menu clicks: " + image.name);
        yield return null;
        CheckHitTargets(); Capture("MainMenu-NoSave-1280", 1280, 720);
        Capture("MainMenu-NoSave-1920", 1920, 1080); Capture("MainMenu-NoSave-Small", 1000, 600);
        Capture("MainMenu-NoSave-Ultrawide", 2560, 1080);
        typeof(GameSaveMenu).GetMethod("ContinueLatest", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(Object.FindFirstObjectByType<GameSaveMenu>(), null);
        Check(Menu.Message.text == Loc.Text("ui.save.no_saved_game") && !SceneTransition.IsLoading,
            "an unavailable Continue request leaves the menu open with visible save feedback");
        Menu.Message.text = "";

        Time.timeScale = 0;
        var current = Menu.Backdrop.GetComponentsInChildren<RawImage>(true).First();
        Rect initialUV = current.uvRect;
        double waitUntil = Time.realtimeSinceStartupAsDouble + .3;
        while (Time.realtimeSinceStartupAsDouble < waitUntil) yield return null;
        Check(current.uvRect != initialUV, "gentle background movement continues while simulation time is paused");
        editedAppearance = Menu.Definition.background; originalAppearance = JsonUtility.ToJson(editedAppearance);
        editedAppearance.holdSeconds = .12f; editedAppearance.crossfadeSeconds = .3f;
        double transitionDeadline = Time.realtimeSinceStartupAsDouble + 4;
        while ((Menu.Backdrop.TransitionAlpha <= .02f || Menu.Backdrop.TransitionAlpha >= .98f)
            && Time.realtimeSinceStartupAsDouble < transitionDeadline) yield return null;
        Check(Menu.Backdrop.TransitionAlpha > .02f && Menu.Backdrop.TransitionAlpha < .98f,
            "backgrounds crossfade smoothly on unscaled time");
        Check(Menu.Backdrop.CurrentImageIndex != Menu.Backdrop.NextImageIndex, "a transition blends two different folder images");
        Capture("MainMenu-Crossfade", 1920, 1080);
        JsonUtility.FromJsonOverwrite(originalAppearance, editedAppearance); editedAppearance = null; originalAppearance = null; Time.timeScale = 1;

        Click(Button("Settings")); yield return null;
        Check(SettingsPresentation.IsOpen, "Options opens the existing settings menu");
        Button("New Game").onClick.Invoke(); Check(!NewGameSetup.IsOpen, "an options modal blocks underlying new-game actions");
        EventSystem.current.SetSelectedGameObject(FindButton(GameObject.Find("Settings window").transform, "Cancel").gameObject);
        SettingsPresentation.CloseActive(); yield return null;
        CheckFocusedAction("closing Options restores keyboard selection to the main menu");
        Click(Button("New Game")); yield return null;
        Check(Menu.ChoosingMode && !NewGameSetup.IsOpen, "New Game opens mode selection before map setup");
        Check(Menu.MenuButtons.All(button => !button.gameObject.activeInHierarchy)
            && Menu.ModeButtons.All(button => button.gameObject.activeInHierarchy), "mode choices replace the original actions in the same frame");
        var story = Menu.ModeButtons.Single(button => button.name == "The Grand Exhibition");
        var tutorial = Menu.ModeButtons.Single(button => button.name == "Tutorial");
        var free = Menu.ModeButtons.Single(button => button.name == "Free Play");
        Check(!story.interactable && !tutorial.interactable && free.interactable,
            "only implemented Free Play is selectable; story and tutorial are greyed out");
        Check(story.GetComponentInChildren<Text>().text == Loc.Text("ui.menu.mode.grand_exhibition").ToUpperInvariant()
            && tutorial.GetComponentInChildren<Text>().text == Loc.Text("ui.menu.mode.tutorial").ToUpperInvariant(),
            "unavailable modes show their localized names without coming-soon text");
        story.onClick.Invoke(); tutorial.onClick.Invoke();
        Check(!NewGameSetup.IsOpen && !SceneTransition.IsLoading, "forced clicks on unavailable modes cannot launch a park");
        Check(EventSystem.current.currentSelectedGameObject == free.gameObject, "Free Play receives initial keyboard focus");
        CheckHitTargets(); Capture("NewGame-Modes-1280", 1280, 720); Capture("NewGame-Modes-1920", 1920, 1080);
        Capture("NewGame-Modes-Small", 1000, 600); Capture("NewGame-Modes-Ultrawide", 2560, 1080);
        Click(Menu.ModeButtons.Single(button => button.name == "Back")); yield return null;
        Check(!Menu.ChoosingMode && EventSystem.current.currentSelectedGameObject == Button("New Game").gameObject,
            "Back returns to the main menu and restores New Game focus");
        Click(Button("New Game")); yield return null;
        PressEscape(); yield return null;
        Check(!Menu.ChoosingMode && !NewGameSetup.IsOpen, "Escape closes mode selection without starting a park");
        Click(Button("New Game")); yield return null;
        Click(free); yield return null;
        Check(NewGameSetup.IsOpen && SceneManager.GetActiveScene().name == "MainMenuScene", "Free Play opens map setup without leaving the main menu");
        free.onClick.Invoke();
        Check(Object.FindObjectsByType<NewGameSetup>(FindObjectsSortMode.None).Length == 1,
            "the map setup modal blocks duplicate Free Play requests");
        EventSystem.current.SetSelectedGameObject(FindButton(GameObject.Find("New park setup").transform, "Cancel").gameObject);
        Object.FindFirstObjectByType<NewGameSetup>().Close(); yield return null;
        Check(!NewGameSetup.IsOpen && Menu.gameObject.activeInHierarchy, "cancelling map setup returns to the new menu");
        Check(Menu.ChoosingMode && free.gameObject.activeInHierarchy, "cancelling setup returns to mode selection");
        CheckFocusedAction("cancelling map setup restores keyboard selection to the main menu");
        Click(Menu.ModeButtons.Single(button => button.name == "Back")); yield return null;

        var catalogChanges = ValidateAutomaticFolderChanges();
        while (catalogChanges.MoveNext()) yield return catalogChanges.Current;
        var edgeCases = ValidateEmptyAndSingleBackgrounds();
        while (edgeCases.MoveNext()) yield return edgeCases.Current;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions
            { width = 50, depth = 50, seed = 120126, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false;
        park.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0;
        var oldSave = park.CapturePark(); ParkSaveStore.WriteSlot(oldSave, OlderId, "Art Deco older park");
        var latest = park.CapturePark(); ParkSaveStore.WriteSlot(latest, LatestId, "Art Deco latest usable park");
        File.SetLastWriteTimeUtc(SaveSlotPaths.Resolve(Application.persistentDataPath, OlderId), DateTime.UtcNow.AddMinutes(-3));
        File.SetLastWriteTimeUtc(SaveSlotPaths.Resolve(Application.persistentDataPath, LatestId), DateTime.UtcNow.AddMinutes(-2));
        File.WriteAllText(SaveSlotPaths.Resolve(Application.persistentDataPath, DamagedId), "intentionally damaged fixture save");
        Object.FindFirstObjectByType<SceneNavigation>().MainMenu();
        while (SceneTransition.IsLoading || Menu == null) yield return null;
        Menu.RefreshSaveAvailability(); yield return null;
        Check(Button("Continue").interactable && Button("Load Game").interactable, "usable saves enable Continue and the load browser");
        CheckHitTargets(); Capture("MainMenu-WithSave", 1920, 1080);
        Click(Button("Load Game")); yield return null;
        Check(SaveBrowserPresentation.IsOpen, "Load Game opens the existing save browser");
        Button("New Game").onClick.Invoke(); Check(!NewGameSetup.IsOpen, "the save browser blocks underlying new-game actions");
        SaveBrowserPresentation.CloseActive(); yield return null;
        Click(Button("Continue"));
        Check(ParkSaveStore.Pending != null && ParkSaveStore.Pending.parkName == "Art Deco latest usable park",
            "Continue selects the latest usable park rather than the newest damaged file or oldest save");
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        Check(SceneManager.GetActiveScene().name == "GameScene" && ParkSaveStore.ActiveParkName == "Art Deco latest usable park",
            "Continue completes a real scene/save restore into the selected park");
    }

    private static IEnumerator ValidateAutomaticFolderChanges()
    {
        int originalCount = MainMenuBackgroundCatalog.Current.images.Length;
        extraBackgroundPath = MainMenuBackgroundCatalog.SourceFolder + "/ArtDecoMainMenuValidation-extra.png";
        string source = AssetDatabase.GetAssetPath(MainMenuBackgroundCatalog.Current.images[0]);
        Check(!File.Exists(extraBackgroundPath) && AssetDatabase.CopyAsset(source, extraBackgroundPath),
            "the disposable fixture adds one new image to the designer's background folder");
        AssetDatabase.ImportAsset(extraBackgroundPath, ImportAssetOptions.ForceSynchronousImport);
        double deadline = EditorApplication.timeSinceStartup + 10;
        while (MainMenuBackgroundCatalog.Current.images.Length != originalCount + 1
            && EditorApplication.timeSinceStartup < deadline) yield return null;
        Check(MainMenuBackgroundCatalog.Current.images.Length == originalCount + 1
            && MainMenuBackgroundCatalog.Current.images.Any(image => AssetDatabase.GetAssetPath(image) == extraBackgroundPath),
            "asset import automatically adds a new image to the build-safe catalogue without manual wiring");
        var root = new GameObject("New catalogue menu fixture", typeof(RectTransform)); root.transform.SetParent(Canvas.transform, false);
        var backdrop = MainMenuBackdrop.Attach((RectTransform)root.transform, new MainMenuBackgroundAppearance());
        Check(backdrop.ImageCount == originalCount + 1, "the next background presentation includes the newly imported image");
        root.SetActive(false); Object.Destroy(root);
        Check(AssetDatabase.DeleteAsset(extraBackgroundPath), "the disposable added image can be removed normally");
        extraBackgroundPath = null;
        deadline = EditorApplication.timeSinceStartup + 10;
        while (MainMenuBackgroundCatalog.Current.images.Length != originalCount
            && EditorApplication.timeSinceStartup < deadline) yield return null;
        Check(MainMenuBackgroundCatalog.Current.images.Length == originalCount,
            "deleting an image automatically removes its stale reference from the catalogue");
        yield return null;
    }

    private static IEnumerator ValidateEmptyAndSingleBackgrounds()
    {
        var catalog = MainMenuBackgroundCatalog.Current; var originals = catalog.images;
        var root = new GameObject("Background edge-case fixture", typeof(RectTransform));
        root.transform.SetParent(Canvas.transform, false);
        var rect = (RectTransform)root.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        try
        {
            catalog.images = Array.Empty<Texture2D>();
            var empty = MainMenuBackdrop.Attach(rect, new MainMenuBackgroundAppearance()); yield return null;
            Check(empty.ImageCount == 0 && empty.TransitionAlpha == 0, "an empty image folder safely displays the fallback colour");
            empty.gameObject.SetActive(false); Object.Destroy(empty.gameObject);
            catalog.images = new[] { originals[0] };
            var single = MainMenuBackdrop.Attach(rect, new MainMenuBackgroundAppearance { holdSeconds = .1f, crossfadeSeconds = .1f });
            yield return null;
            Check(single.ImageCount == 1 && single.CurrentImageIndex == 0 && single.NextImageIndex == 0 && single.TransitionAlpha == 0,
                "one background remains stable without fading to an empty or duplicate image");
            var image = single.GetComponentsInChildren<RawImage>(true).First();
            Check(single.CurrentSource == originals[0] && image.texture is RenderTexture && image.uvRect.xMin >= 0 && image.uvRect.yMin >= 0
                && image.uvRect.xMax <= 1 && image.uvRect.yMax <= 1, "single-image cover cropping stays inside source image edges");
        }
        finally { catalog.images = originals; root.SetActive(false); Object.Destroy(root); }
    }
    private static void CheckHitTargets()
    {
        UnityEngine.Canvas.ForceUpdateCanvases();
        var camera = Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : Canvas.worldCamera;
        foreach (var button in Menu.MenuButtons.Concat(Menu.ModeButtons).Where(item => item.interactable && item.gameObject.activeInHierarchy))
        {
            var rect = (RectTransform)button.transform;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
            var hit = hits.FirstOrDefault(item => item.module is GraphicRaycaster);
            Check(hit.gameObject != null && hit.gameObject.GetComponentInParent<Button>() == button,
                "the actual EventSystem reaches " + button.name + " through artwork and background layers");
        }
    }
    private static void PressEscape()
    {
        var previousKeyboard = Keyboard.current;
        var previousSettings = InputSystem.settings;
        var settings = Object.Instantiate(previousSettings);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        var keyboard = InputSystem.AddDevice<Keyboard>("Mode selection validation keyboard");
        var update = typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic,
            null, new[] { typeof(InputUpdateType) }, null);
        try
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState()); update.Invoke(null, new object[] { InputUpdateType.Dynamic });
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape)); update.Invoke(null, new object[] { InputUpdateType.Dynamic });
            keyboard.MakeCurrent();
            Check(keyboard.escapeKey.wasPressedThisFrame, "the isolated input fixture delivers Escape to the game");
            typeof(MainMenuPresentation).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Menu, null);
        }
        finally
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState()); update.Invoke(null, new object[] { InputUpdateType.Dynamic });
            InputSystem.RemoveDevice(keyboard); InputSystem.settings = previousSettings;
            if (previousKeyboard != null) previousKeyboard.MakeCurrent();
            Object.Destroy(settings);
        }
    }
    private static void CheckFocusedAction(string why)
    {
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        var button = selected != null ? selected.GetComponent<Button>() : null;
        Check(button != null && button.gameObject.activeInHierarchy && button.interactable
            && button.GetComponentInParent<MainMenuPresentation>() == Menu, why);
    }
    private static float CaptureScale(CanvasScaler scaler, int width, int height, float fallback)
    {
        if (scaler == null) return fallback;
        if (scaler.uiScaleMode == CanvasScaler.ScaleMode.ConstantPixelSize) return scaler.scaleFactor;
        if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) return fallback;
        float widthScale = width / Mathf.Max(1f, scaler.referenceResolution.x);
        float heightScale = height / Mathf.Max(1f, scaler.referenceResolution.y);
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
        var canvas = Canvas; var camera = Camera.main ?? Object.FindFirstObjectByType<Camera>();
        var oldTarget = camera.targetTexture; var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera;
        float oldDistance = canvas.planeDistance; var oldActive = RenderTexture.active;
        var scaler = canvas.GetComponent<CanvasScaler>(); bool scalerWasEnabled = scaler != null && scaler.enabled;
        float oldScaleFactor = canvas.scaleFactor;
        var buttons = Menu.MenuButtons.Concat(Menu.ModeButtons).Where(button => button.gameObject.activeInHierarchy).ToArray();
        var buttonTints = buttons.Select(button => button.targetGraphic.canvasRenderer.GetColor()).ToArray();
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); target.Create();
        Texture2D image = null;
        try
        {
            camera.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            // CanvasScaler normally reads the tiny batch Game view rather than this render target.
            // Use the scale a real window of the exported dimensions would receive, so dynamic
            // fonts rasterize at their intended pixel density instead of magnifying a small atlas.
            float exportScale = CaptureScale(scaler, width, height, oldScaleFactor);
            if (scaler != null) scaler.enabled = false;
            canvas.scaleFactor = exportScale;
            UnityEngine.Canvas.ForceUpdateCanvases(); Menu.RefreshLayout();
            typeof(MainMenuBackdrop).GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Menu.Backdrop, null);
            UIThemeApplicator.ApplyAll(canvas); UnityEngine.Canvas.ForceUpdateCanvases();
            foreach (var button in buttons)
            {
                Color finalTint = !button.interactable ? button.colors.disabledColor
                    : EventSystem.current != null && EventSystem.current.currentSelectedGameObject == button.gameObject
                        ? button.colors.selectedColor : button.colors.normalColor;
                button.targetGraphic.canvasRenderer.SetColor(finalTint * button.colors.colorMultiplier);
            }
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            File.WriteAllBytes(Path.Combine(Captures, name + ".png"), image.EncodeToPNG());
            var scale = Menu.LayoutRoot.lossyScale;
            Check(Mathf.Abs(scale.x - scale.y) < .0001f, name + " scales the menu uniformly");
            var art = Menu.Artwork;
            Check(Mathf.Abs(art.rectTransform.rect.width / art.rectTransform.rect.height - art.sprite.rect.width / art.sprite.rect.height) < .001f,
                name + " preserves the full artwork proportions");
            Check(Menu.GameTitle.cachedTextGenerator.characterCountVisible >= Menu.GameTitle.text.Length
                && Menu.GameTitle.cachedTextGenerator.lines.Count == 1,
                name + " renders the complete game title on one readable line: chars=" + Menu.GameTitle.cachedTextGenerator.characterCountVisible
                + "/" + Menu.GameTitle.text.Length + ", lines=" + Menu.GameTitle.cachedTextGenerator.lines.Count
                + ", fittedFont=" + Menu.GameTitle.cachedTextGenerator.fontSizeUsedForBestFit
                + ", preferredHeight=" + Menu.GameTitle.preferredHeight + ", text=" + Menu.GameTitle.text);
            foreach (var button in buttons)
            {
                var corners = new Vector3[4]; ((RectTransform)button.transform).GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var point = RectTransformUtility.WorldToScreenPoint(camera, corner);
                    Check(point.x >= -.5f && point.x <= width + .5f && point.y >= -.5f && point.y <= height + .5f,
                        name + " keeps " + button.name + " inside the viewport");
                }
                var label = button.GetComponentInChildren<Text>();
                Check(label.font != null && label.preferredHeight <= label.rectTransform.rect.height + 2,
                    name + " retains readable, fitting text for " + button.name);
            }
            foreach (var background in Menu.Backdrop.GetComponentsInChildren<RawImage>(true).Where(item => item.texture != null && item.enabled))
            {
                var uv = background.uvRect;
                Check(uv.xMin >= -.0001f && uv.yMin >= -.0001f && uv.xMax <= 1.0001f && uv.yMax <= 1.0001f,
                    name + " crops its background without exposing image edges");
                float sampledAspect = uv.width * background.texture.width / (uv.height * background.texture.height);
                float targetAspect = background.rectTransform.rect.width / background.rectTransform.rect.height;
                Check(Mathf.Abs(sampledAspect - targetAspect) < .01f, name + " fills its viewport without stretching the image");
            }
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            var pixels = image.GetPixels32(); long brightness = 0; int magenta = 0;
            foreach (var pixel in pixels)
            { brightness += pixel.r + pixel.g + pixel.b; if (pixel.r > 230 && pixel.b > 230 && pixel.g < 25) magenta++; }
            Check(brightness > (long)pixels.Length * 8 && brightness < (long)pixels.Length * 750, name + " renders a nonblank GPU image");
            Check(magenta < pixels.Length / 100, name + " has no missing-shader magenta");
            File.WriteAllBytes(Path.Combine(Captures, name + ".png"), image.EncodeToPNG()); captures++;
        }
        finally
        {
            camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera; canvas.planeDistance = oldDistance;
            for (int i = 0; i < buttons.Length; i++) buttons[i].targetGraphic.canvasRenderer.SetColor(buttonTints[i]);
            if (scaler != null) scaler.enabled = scalerWasEnabled;
            canvas.scaleFactor = oldScaleFactor;
            RenderTexture.active = oldActive; if (image != null) Object.DestroyImmediate(image);
            target.Release(); Object.DestroyImmediate(target); UnityEngine.Canvas.ForceUpdateCanvases();
            Menu.RefreshLayout(); UnityEngine.Canvas.ForceUpdateCanvases();
        }
    }
}
