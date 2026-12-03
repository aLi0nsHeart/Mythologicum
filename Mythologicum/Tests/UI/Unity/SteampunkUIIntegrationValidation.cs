using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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

/// <summary>Runs only in the disposable validation project, with a real graphics device.</summary>
[InitializeOnLoad]
public static class SteampunkUIIntegrationValidation
{
    const string Running = "SteampunkUIValidation.running";
    static bool pending;
    static int stage, checks, captures;
    static double readyAt, deadline;
    static ParkSaveData saved;
    static IEnumerator steps;
    static string Result => Path.Combine(Directory.GetCurrentDirectory(), "SteampunkUIValidationResults.txt");
    static string Captures => Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "SteampunkUIValidation");

    static SteampunkUIIntegrationValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); pending = true; WaitForScene();
        };
        EditorApplication.update += Tick;
    }

    public static void Start()
    {
        PlayerSettings.companyName = "MythologicumValidation";
        PlayerSettings.productName = "SteampunkUIValidation";
        Directory.CreateDirectory(Captures);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }
    static void WaitForScene(double seconds = 1)
    { readyAt = EditorApplication.timeSinceStartup + seconds; deadline = readyAt + 120; }
    static void Tick()
    {
        if (!pending || !Application.isPlaying || EditorApplication.timeSinceStartup < readyAt) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Timed out in UI validation stage " + stage);
            if (SceneTransition.HasFailed) throw new Exception("Scene preparation failed during UI validation stage " + stage);
            if (SceneTransition.IsLoading) return;
            if (stage == 0) PrepareIsolatedSave();
            else if (stage == 1 || stage == 2 || stage == 3)
            {
                if (steps == null) steps = stage == 1 ? ValidateMenuWithoutSave() : stage == 2 ? ValidateGame() : ValidateMenuWithSave();
                if (steps.MoveNext()) readyAt = EditorApplication.timeSinceStartup + .25;
                else steps = null;
            }
            else ValidateLoadedGame();
        }
        catch (Exception error)
        {
            pending = false; Debug.LogException(error);
            File.WriteAllText(Result, "FAIL: " + error); EditorApplication.Exit(1);
        }
    }
    static void Check(bool value, string message)
    { checks++; if (!value) throw new Exception(message); Debug.Log("STEAMPUNK UI PASS: " + message); }
    static bool Near(float a, float b, float tolerance = .005f) => Mathf.Abs(a - b) <= tolerance;
    static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);
    static object Invoke(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(owner, args);
    static Button FindButton(Transform owner, string name) => owner.GetComponentsInChildren<Button>(true).Single(button => button.name == name);
    static void SelectResearchIcon(TechnologyResearchPresentation ui, string id)
    {
        string category = ui.Catalog.CategoryFor(id).id;
        ui.CategoryButtons.Single(button => button.name == "Research category " + category).onClick.Invoke();
        for (int i = 0; ui.PreviousItemsButton.interactable && i < 100; i++) ui.PreviousItemsButton.onClick.Invoke();
        for (int i = 0; i < 100; i++)
        {
            var item = ui.ItemButtons.FirstOrDefault(pair => pair.Key.id == id && pair.Value.gameObject.activeInHierarchy);
            if (item.Value != null) { item.Value.onClick.Invoke(); return; }
            if (!ui.NextItemsButton.interactable) break;
            ui.NextItemsButton.onClick.Invoke();
        }
        throw new Exception("Research icon is unreachable through its category pages: " + id);
    }
    static Canvas CurrentCanvas => SceneTransition.GameplayCanvas;
    static Vector2Int Cell(int x, int y) => new Vector2Int(x, y);
    static Camera CurrentCamera => UnityEngine.Object.FindFirstObjectByType<Camera>();

    static void PrepareIsolatedSave()
    {
        if (SceneManager.GetActiveScene().name != "MainMenuScene" || GameObject.Find("Main menu") == null) return;
        Check(Application.companyName == "MythologicumValidation" && Application.productName == "SteampunkUIValidation",
            "Save and settings checks use their own validation application identity");
        Check(ParkSaveStore.SavePath.Contains("MythologicumValidation") && ParkSaveStore.SavePath.Contains("SteampunkUIValidation"),
            "The test save belongs to the disposable validation identity");
        string saveDirectory = Path.GetFullPath(Path.GetDirectoryName(ParkSaveStore.SavePath));
        foreach (string suffix in new[] { "", ".bak", ".tmp" })
        {
            string target = Path.GetFullPath(ParkSaveStore.SavePath + suffix);
            Check(target.StartsWith(saveDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase),
                "Legacy validation save cleanup remains inside its isolated application directory");
            if (File.Exists(target)) File.Delete(target);
        }
        string slotsDirectory = Path.Combine(saveDirectory, "Saves");
        if (Directory.Exists(slotsDirectory)) foreach (string file in Directory.GetFiles(slotsDirectory))
        {
            string target = Path.GetFullPath(file);
            Check(target.StartsWith(slotsDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase),
                "Slot cleanup remains inside the isolated validation save folder");
            string name = Path.GetFileName(target);
            if (name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
            if (!name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
            string id = name.Substring(0, name.Length - 5);
            if (SaveSlotPaths.IsManual(id) || SaveSlotPaths.IsAutomatic(id)) File.Delete(target);
        }
        GameSettings.ResetDefaults();
        Check(!ParkSaveStore.Exists, "Managed validation slots and their backups are empty before the no-save menu test");
        stage = 1; WaitForScene(); SceneManager.LoadScene("MainMenuScene");
    }

    static IEnumerator ValidateMenuWithoutSave()
    {
        if (SceneManager.GetActiveScene().name != "MainMenuScene") yield break;
        var menu = GameObject.Find("Main menu"); if (menu == null) yield break;
        Check(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "UI validation uses a real graphics device");
        checks += SaveSlotNativeChecks.Run(Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "SaveSlotValidation"));
        checks += LocalizationNativeChecks.Run(CurrentCanvas);
        yield return null;
        ValidateThemeAssets(); ValidateFrameBackingShapes(); ValidateMenuActions(menu);
        ValidateCursor(true);
        Check(menu.GetComponentsInChildren<UIIcon>().All(icon => icon.Kind == UIIconKind.None),
            "The Art Deco main menu uses plain gold lettering without legacy button icons");
        Check(!FindButton(menu.transform, "Continue").interactable, "Continue is disabled when the save slot is empty");
        Check(!FindButton(menu.transform, "Load Game").interactable, "Load Game is disabled when the save slot is empty");
        Capture("MainMenu-NoSave", menu, 1280, 720);
        Capture("MainMenu-NoSave-1920", menu, 1920, 1080);
        FindButton(menu.transform, "Settings").onClick.Invoke();
        yield return null;
        Check(SettingsPresentation.IsOpen, "Main-menu Settings opens a working settings window");
        var settings = GameObject.Find("Settings window");
        var settingsController = settings.GetComponent<SettingsPresentation>();
        float originalVolume = GameSettings.MasterVolume, originalMovement = GameSettings.MoveSensitivity;
        float originalRotation = GameSettings.RotationSensitivity, originalZoom = GameSettings.ZoomSensitivity;
        settingsController.ScrollTo("Movement keys");
        yield return null;
        ValidateMovementInstructions(settings);
        settingsController.ScrollTo("Master volume");
        var volume = settings.transform.Find("Master volume")?.GetComponent<Slider>()
            ?? settings.GetComponentsInChildren<Slider>(true).Single(slider => slider.name == "Master volume");
        volume.value = .35f;
        Check(Near(settingsController.Draft.MasterVolume, .35f) && Near(AudioListener.volume, originalVolume)
            && Near(GameSettings.MasterVolume, originalVolume), "Master volume remains pending until Apply");
        foreach (var item in new[] { new KeyValuePair<string, float>("Camera movement", 1.4f),
            new KeyValuePair<string, float>("Camera rotation", 1.6f), new KeyValuePair<string, float>("Camera zoom", 1.8f) })
            settings.GetComponentsInChildren<Slider>(true).Single(slider => slider.name == item.Key).value = item.Value;
        Check(Near(settingsController.Draft.MoveSensitivity, 1.4f) && Near(settingsController.Draft.RotationSensitivity, 1.6f)
            && Near(settingsController.Draft.ZoomSensitivity, 1.8f) && Near(GameSettings.MoveSensitivity, originalMovement)
            && Near(GameSettings.RotationSensitivity, originalRotation) && Near(GameSettings.ZoomSensitivity, originalZoom),
            "All camera sensitivity edits remain in the options draft");
        var quality = settings.GetComponentsInChildren<Dropdown>(true).Single(dropdown => dropdown.name == "Quality");
        Check(quality.options.Select(option => option.text).SequenceEqual(QualitySettings.names), "Quality choices come from the project's actual quality levels");
        int oldQuality = QualitySettings.GetQualityLevel();
        int nextQuality = (oldQuality + 1) % Mathf.Max(1, QualitySettings.names.Length);
        quality.value = nextQuality;
        Check(settingsController.Draft.Quality == nextQuality && QualitySettings.GetQualityLevel() == oldQuality,
            "Quality selection does not change rendering before Apply");
        quality.value = oldQuality;
        var mode = settings.GetComponentsInChildren<Dropdown>(true).Single(dropdown => dropdown.name == "Window mode");
        Check(mode.options.Count >= 2, "Display settings offer fullscreen and windowed modes");
        Check(!string.IsNullOrWhiteSpace(mode.captionText.text) && mode.captionText.text == mode.options[mode.value].text,
            "The window-mode dropdown displays its currently selected option");
        Check(!string.IsNullOrWhiteSpace(quality.captionText.text) && quality.captionText.text == quality.options[quality.value].text,
            "The quality dropdown displays its currently selected option");
        settingsController.ScrollTo("Window mode"); yield return null;
        Capture("Settings", settings, 1280, 720);
        settingsController.ScrollTo("Language");
        var languagePicker = settings.GetComponentsInChildren<Dropdown>(true).Single(dropdown => dropdown.name == "Language");
        languagePicker.Show(); yield return null;
        var languageList = GameObject.Find("Dropdown List");
        Check(languageList != null && languageList.GetComponentsInChildren<Toggle>().Length == 12, "The language dropdown opens all twelve language options");
        var languageBlocker = GameObject.Find("Blocker");
        UIThemeApplicator.ApplyAll(CurrentCanvas);
        Check(languageBlocker != null && languageBlocker.GetComponent<Image>().color.a == 0
            && languageBlocker.GetComponent<Image>().sprite == null, "A dropdown's outside-click blocker remains transparent after theming");
        Capture("Settings-Languages", languageList, Screen.width, Screen.height);
        languagePicker.Hide(); yield return null;
        settingsController.ScrollTo("Window mode");
        mode.Show(); yield return null;
        var dropdownList = GameObject.Find("Dropdown List");
        Check(dropdownList != null, "The display dropdown creates its real option popup");
        Capture("Settings-DisplayOptions", dropdownList, 1280, 720);
        var options = dropdownList.GetComponentsInChildren<Toggle>().Where(toggle => toggle.gameObject.activeInHierarchy).ToArray();
        Check(options.Length == mode.options.Count, "The display dropdown opens all real window-mode choices");
        mode.Hide(); yield return null;
        settingsController.ScrollTo("Rebind Buildings"); yield return null;
        Check(settings.GetComponentsInChildren<Button>(true).Count(button => button.name.StartsWith("Rebind "))
            == Enum.GetValues(typeof(GameplayAction)).Length, "The single options scroll exposes every configurable shortcut");
        Check(settingsController.SettingsScroll != null && settingsController.SettingsContent != null,
            "All options and shortcuts share the explicit settings scroll");
        Capture("Settings-KeyboardShortcuts", settings, 1280, 720);
        yield return null;
        FindButton(settings.transform, "Rebind Buildings").onClick.Invoke();
        Check(GameInput.IsCapturing && GameInput.BlocksGameplayInput, "The visible shortcut button starts protected key capture");
        GameInput.CancelCapture(); settingsController.ScrollTo("Rebind Decorations"); yield return null;
        Check(!GameInput.IsCapturing && FindButton(settings.transform, "Rebind Decorations").gameObject.activeInHierarchy,
            "The final shortcut remains available in the same options scroll after cancelling capture");
        Capture("Settings-KeyboardShortcuts-End", settings, 1280, 720);
        settingsController.ApplyButton.onClick.Invoke();
        Check(!SettingsPresentation.IsOpen && menu.activeInHierarchy && Near(GameSettings.MasterVolume, .35f)
            && Near(AudioListener.volume, .35f) && Near(GameSettings.MoveSensitivity, 1.4f)
            && Near(GameSettings.RotationSensitivity, 1.6f) && Near(GameSettings.ZoomSensitivity, 1.8f),
            "Apply commits the complete options draft and returns to the main menu");
        Check(PlayerPrefs.HasKey("Mythologicum.Settings.Volume") && Near(PlayerPrefs.GetFloat("Mythologicum.Settings.Volume"), .35f)
            && Near(PlayerPrefs.GetFloat("Mythologicum.Settings.CameraMove"), 1.4f), "Settings record audio and camera preferences for later sessions");
        FindButton(menu.transform, "Settings").onClick.Invoke();
        yield return null;
        settings = GameObject.Find("Settings window");
        settingsController = settings.GetComponent<SettingsPresentation>();
        Check(Near(settings.GetComponentsInChildren<Slider>(true).Single(slider => slider.name == "Master volume").value, .35f),
            "Settings retain their chosen values when reopened");
        settingsController.ResetButton.onClick.Invoke();
        Check(Near(settingsController.Draft.MasterVolume, GameSettings.DefaultMasterVolume)
            && Near(GameSettings.MasterVolume, .35f) && Near(GameSettings.MoveSensitivity, 1.4f),
            "Reset defaults changes the draft without overwriting applied preferences");
        settingsController.CancelButton.onClick.Invoke();
        Check(!SettingsPresentation.IsOpen && Near(GameSettings.MasterVolume, .35f), "Cancel discards a pending reset");
        FindButton(menu.transform, "Settings").onClick.Invoke(); yield return null;
        settingsController = GameObject.Find("Settings window").GetComponent<SettingsPresentation>();
        settingsController.ResetButton.onClick.Invoke(); settingsController.ApplyButton.onClick.Invoke();
        Check(Near(GameSettings.MasterVolume, 1f) && Near(GameSettings.MoveSensitivity, 1f)
            && Near(GameSettings.RotationSensitivity, 1f) && Near(GameSettings.ZoomSensitivity, 1f), "Applying defaults restores audio and camera controls");
        FindButton(menu.transform, "New Game").onClick.Invoke();
        Check(menu.GetComponent<MainMenuPresentation>().ChoosingMode && !NewGameSetup.IsOpen, "New Game opens the mode choices");
        FindButton(menu.transform, "Free Play").onClick.Invoke();
        yield return null;
        Check(NewGameSetup.IsOpen && SceneManager.GetActiveScene().name == "MainMenuScene", "New Game opens map setup before entering a park");
        var setup = GameObject.Find("New park setup");
        Check(setup.GetComponent<NewGameSetup>().PreviewImage.texture != null, "The themed new-game window retains its generated map preview");
        Capture("NewGameSetup", setup, 1280, 720);
        FindButton(setup.transform, "Cancel").onClick.Invoke();
        Check(!NewGameSetup.IsOpen && menu.activeInHierarchy, "Cancelling setup returns to the main menu");
        FindButton(menu.transform, "Free Play").onClick.Invoke();
        yield return null;
        setup = GameObject.Find("New park setup");
        FindButton(setup.transform, "Create park").onClick.Invoke();
        stage = 2; WaitForScene(2);
    }

    static void ValidateThemeAssets()
    {
        var theme = UITheme.Current;
        Check(theme != null && AssetDatabase.GetAssetPath(theme).StartsWith("Assets/Mythologicum/UI/", StringComparison.Ordinal),
            "The shared steampunk theme lives in the project's UI folder");
        foreach (var sprite in new[] { theme.windowFrame, theme.panelFrame, theme.buttonNormal, theme.buttonHover,
            theme.buttonPressed, theme.buttonDisabled, theme.inputField, theme.sliderTrack, theme.sliderFill,
            theme.sliderHandle, theme.scrollbarTrack, theme.scrollbarHandle })
            Check(sprite != null && AssetDatabase.GetAssetPath(sprite).StartsWith("Assets/Mythologicum/UI/", StringComparison.Ordinal),
                "A required theme role resolves a retained steampunk sprite: " + (sprite != null ? sprite.name : "unassigned"));
        foreach (var sprite in new[] { theme.checkmark, theme.envelope, theme.closeIcon })
            if (sprite != null)
                Check(AssetDatabase.GetAssetPath(sprite).StartsWith("Assets/Mythologicum/UI/", StringComparison.Ordinal),
                    "An optional theme icon resolves retained artwork: " + sprite.name);
        Check(theme.verticalInfoFrame != null && theme.verticalInfoFrame.name == "Steampunk_UI_Frames_1_2",
            "Vertical information frames use the designer's exact selected artwork");
        Check(theme.horizontalInfoFrame != null && theme.horizontalInfoFrame.name == "Steampunk_UI_Dialogue_2_0",
            "Horizontal information frames use the designer's exact selected artwork");
        Check(theme.expeditionMapBackground != null && theme.expeditionMapBackground.name == "Steampunk_UI_Dialogue_1_1",
            "The expedition map retains the designer's exact parchment background");
        foreach (Font font in new[] { theme.bodyFont, theme.headingFont, theme.titleFont })
            Check(font != null, "Theme fonts are available for legacy UGUI text");
        Check(theme.bodyFont != null && AssetDatabase.GetAssetPath(theme.bodyFont).StartsWith("Assets/Mythologicum/UI/", StringComparison.Ordinal),
            "Body text uses a retained UI font");
        Check(theme.background != null && AssetDatabase.GetAssetPath(theme.background).StartsWith("Assets/Mythologicum/UI/", StringComparison.Ordinal),
            "The theme background resolves retained UI artwork");
        Check(theme.envelope != null && theme.envelope.name == "Steampunk_UI_gameplay_icons_4_12",
            "Read mail uses the exact parchment-and-quill icon requested by the designer");
        Check(theme.envelopeUnread != null && theme.envelopeUnread.name == "Steampunk_UI_gameplay_icons_4_14",
            "Unread mail uses the exact highlighted notification icon requested by the designer");
        Check(theme.Icon(UIIconKind.Building)?.normal != null
            && theme.Icon(UIIconKind.Building).normal.name == "Steampunk_UI_gameplay_icons_4_5",
            "Building uses the exact selected steampunk scroll icon");
        foreach (var kind in new[] { UIIconKind.Building, UIIconKind.ParkManagement, UIIconKind.Encyclopedia,
            UIIconKind.Pause, UIIconKind.Play, UIIconKind.Settings, UIIconKind.Quit, UIIconKind.Funds })
        {
            var set = theme.Icon(kind);
            Check(set != null && set.normal != null && set.highlighted != null && set.pressed != null && set.disabled != null,
                "The " + kind + " icon has normal, hover, pressed and disabled artwork");
            foreach (var sprite in new[] { set.normal, set.highlighted, set.pressed, set.disabled })
                Check(AssetDatabase.GetAssetPath(sprite).StartsWith("Assets/Mythologicum/UI/", StringComparison.Ordinal),
                    "The " + kind + " icon state comes from the integrated UI art: " + sprite.name);
        }
        Check(theme.cursorSource != null && theme.cursorSource.name == "Steampunk_UI_inventory_cursor_icons_6",
            "The cursor is derived from the exact requested inventory cursor sprite");
        Check(theme.cursorTexture != null && AssetDatabase.GetAssetPath(theme.cursorTexture)
            .StartsWith("Assets/Mythologicum/UI/Cursors/", StringComparison.Ordinal),
            "The cursor uses its own cropped project texture rather than the full sprite atlas");
        var cursorImporter = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(theme.cursorTexture)) as TextureImporter;
        Check(cursorImporter != null && cursorImporter.textureType == TextureImporterType.Cursor && cursorImporter.isReadable
            && !cursorImporter.mipmapEnabled && cursorImporter.textureCompression == TextureImporterCompression.Uncompressed,
            "The custom cursor is imported as a readable, uncompressed cursor without mipmaps");
        Check(theme.cursorTexture.width > 0 && theme.cursorTexture.height > 0 && theme.cursorTexture.width <= 64
            && theme.cursorTexture.height <= 64 && theme.cursorTexture.width < theme.cursorSource.texture.width,
            "The cursor is small enough for hardware cursors and contains only the selected icon");
        Check(theme.cursorHotspot.x >= 0 && theme.cursorHotspot.x < theme.cursorTexture.width
            && theme.cursorHotspot.y >= 0 && theme.cursorHotspot.y < theme.cursorTexture.height,
            "The cursor's click hotspot is inside the cropped image");
        var cursorPixels = theme.cursorTexture.GetPixels32();
        Check(cursorPixels.Count(pixel => pixel.a > 32) > 20 && cursorPixels.Count(pixel => pixel.a < 10) > 20,
            "The cropped cursor has visible artwork and transparent surrounding pixels");
        var forbidden = Directory.GetDirectories("Assets", "*", SearchOption.AllDirectories).Where(path =>
        {
            string normalized = path.Replace('\\', '/');
            if (normalized.Contains("/Documentation/")) return false;
            string name = Path.GetFileName(path);
            return name.Equals("Third Party", StringComparison.OrdinalIgnoreCase) || name.Equals("ThirdParty", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Gentleland", StringComparison.OrdinalIgnoreCase);
        }).ToArray();
        Check(forbidden.Length == 0, "No forbidden vendor or Third Party folders remain outside documentation: " + string.Join(", ", forbidden));
    }
    static void ValidateMenuActions(GameObject menu)
    {
        var buttons = menu.GetComponentsInChildren<Button>().Where(button => button.gameObject.activeInHierarchy).ToArray();
        Check(buttons.Length == 5 && buttons.Select(button => button.name).OrderBy(name => name).SequenceEqual(
            new[] { "Continue", "New Game", "Load Game", "Settings", "Quit" }.OrderBy(name => name)), "Main menu exposes the five Art Deco reference actions");
        Check(FindButton(menu.transform, "New Game").interactable && FindButton(menu.transform, "Settings").interactable
            && FindButton(menu.transform, "Quit").interactable, "New Game, Settings and Quit remain available");
    }

    static BuildingDefinition Definition(BuildingKind kind)
    {
        var definition = JsonUtility.FromJson<BuildingDefinition>(JsonUtility.ToJson(BuildingDefinition.Defaults().Single(item => item.kind == kind)));
        definition.width = definition.depth = 2; definition.height = 2; definition.entranceColumn = 1;
        definition.visualPrefab = null; return definition;
    }
    static IEnumerator ValidateGame()
    {
        var controller = UnityEngine.Object.FindFirstObjectByType<BuildModeController>();
        if (controller?.Terrain == null || controller.Personnel == null) yield break;
        Check(SceneManager.GetActiveScene().name == "GameScene", "Create park enters the actual game scene");
        controller.enabled = false; controller.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0;
        var canvas = CurrentCanvas; var grid = Field<SquareBuildGrid>(controller, "grid");
        var building = Field<BuildingConstruction>(controller, "buildingConstruction");
        var paths = Field<PathConstruction>(controller, "paths"); var fences = Field<FenceConstruction>(controller, "fences");
        var creatures = Field<CreatureWorld>(controller, "creatureWorld");
        var palette = Field<ConstructionPalette>(controller, "palette");
        ValidateGameplayBalanceAssets(controller);
        ValidateGameplayChrome(canvas, palette);
        ValidateParkStatus(controller, true);
        ValidateCursor(false);
        ValidateFrameworkEdgeCases(canvas);
        var maintenanceChecks = UIMaintenanceNativeChecks.Run(canvas, Check);
        try { while (maintenanceChecks.MoveNext()) yield return null; }
        finally { (maintenanceChecks as IDisposable)?.Dispose(); }
        ValidateButtonIcon(FindButton(palette.Root.transform, "Building"), UIIconKind.Building, true);
        ValidateButtonIcon(FindButton(palette.Root.transform, "Park Management"), UIIconKind.ParkManagement);
        ValidateButtonIcon(FindButton(palette.Root.transform, "Encyclopedia"), UIIconKind.Encyclopedia);
        ValidateButtonIcon(FindButton(palette.Root.transform, "Pause"), UIIconKind.Pause);
        var hoverButton = FindButton(palette.Root.transform, "Building");
        var hover = hoverButton.GetComponent<UIHoverTooltip>();
        Check(hover != null && !hover.IsVisible, "Standalone HUD icons keep their names hidden until hovered");
        var hoverPointer = new PointerEventData(EventSystem.current)
        {
            position = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
                ((RectTransform)hoverButton.transform).TransformPoint(((RectTransform)hoverButton.transform).rect.center)),
            button = PointerEventData.InputButton.Left
        };
        ExecuteEvents.Execute(hoverButton.gameObject, hoverPointer, ExecuteEvents.pointerEnterHandler);
        yield return null;
        yield return null;
        Check(hover.IsVisible && GameObject.Find("HUD tooltip") != null,
            "Hovering a standalone icon reveals its name after the tooltip delay, even with the simulation paused");
        Check(GameObject.Find("HUD tooltip").GetComponentsInChildren<Text>().Any(text => text.text.Contains("Building")),
            "The Building tooltip explains the unlabeled icon");
        Check(GameObject.Find("HUD tooltip").GetComponentsInChildren<Graphic>().All(graphic => !graphic.raycastTarget),
            "The delayed HUD tooltip does not steal input from its icon or the world");
        Capture("InGame-Hover-Building", canvas.gameObject, 1280, 720);
        ExecuteEvents.Execute(hoverButton.gameObject, hoverPointer, ExecuteEvents.pointerDownHandler);
        Check(!hover.IsVisible, "Pressing a standalone icon immediately hides its tooltip");
        ExecuteEvents.Execute(hoverButton.gameObject, hoverPointer, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(hoverButton.gameObject, hoverPointer, ExecuteEvents.pointerExitHandler);
        yield return null;
        Check(!hover.IsVisible, "Leaving an icon removes its tooltip and restores the uncluttered HUD");
        DeveloperMode.SetEnabled(false); palette.Refresh(false);
        FindButton(palette.Root.transform, "Building").onClick.Invoke();
        yield return null;
        Check(palette.IsOpen, "Building unfolds the construction categories");
        var tools = GameObject.Find("Building tools");
        Check(tools != null, "Building has its own expandable construction row");
        var ordinaryCategories = tools.GetComponentsInChildren<Button>().Select(button => button.name).ToArray();
        Check(ordinaryCategories.SequenceEqual(new[]
            { "Buildings (B)", "Enclosures (H)", "Terrain (T)", "Paths (P)", "Fences (F)", "Attractions", "Decorations", "Demolish (X)" }),
            "Ordinary construction shows eight building tools with dedicated attractions and decorations; actual="
                + string.Join(" | ", ordinaryCategories));
        Check(!FindButton(tools.transform, "Creatures (C)").gameObject.activeInHierarchy,
            "The direct creature-placement catalogue is hidden outside Developer Mode");
        Check(FindButton(tools.transform, "Buildings (B)").interactable && FindButton(tools.transform, "Terrain (T)").interactable,
            "New parks can choose buildings and terrain before placing an entrance");
        Check(!FindButton(tools.transform, "Paths (P)").interactable && !FindButton(tools.transform, "Fences (F)").interactable
            && !FindButton(tools.transform, "Enclosures (H)").interactable && !FindButton(tools.transform, "Attractions").interactable
            && !FindButton(tools.transform, "Decorations").interactable,
            "The nested construction menu preserves the park-entrance requirement");
        Capture("Building-Tools-BeforeEntrance", palette.Root, 1280, 720);
        FindButton(palette.Root.transform, "Building").onClick.Invoke();
        Check(!palette.IsOpen, "Clicking Building again folds away its categories");
        palette.Toggle(ConstructionCategory.Terrain);
        Check(palette.IsOpen && GameObject.Find("Terrain Choices") != null,
            "A direct construction-category shortcut unfolds its parent Building row");
        palette.Close();
        Check(grid.Width >= 45 && grid.Depth >= 40, "Default new-game map retains room for the UI interaction fixture");
        foreach (string name in new[] { "Enrichment trees", "Natural rocks" })
            foreach (var target in GameObject.Find(name).GetComponentsInChildren<DemolitionTarget>()) target.Demolish();
        GameObject.Find("Prototype Landmarks")?.SetActive(false);
        controller.Terrain.ImportHeights(new float[(grid.Width + 1) * (grid.Depth + 1)]); Physics.SyncTransforms();
        var records = new Dictionary<BuildingKind, ParkBuildingRecord>();
        var placements = new[] { new KeyValuePair<BuildingKind, Vector2Int>(BuildingKind.ParkEntrance, Cell(5, 7)),
            new KeyValuePair<BuildingKind, Vector2Int>(BuildingKind.ResearchCentre, Cell(13, 7)),
            new KeyValuePair<BuildingKind, Vector2Int>(BuildingKind.ExpeditionCentre, Cell(21, 7)),
            new KeyValuePair<BuildingKind, Vector2Int>(BuildingKind.MercenaryHQ, Cell(29, 7)),
            new KeyValuePair<BuildingKind, Vector2Int>(BuildingKind.ZookeeperHut, Cell(37, 7)),
            new KeyValuePair<BuildingKind, Vector2Int>(BuildingKind.Kiosk, Cell(13, 15)),
            new KeyValuePair<BuildingKind, Vector2Int>(BuildingKind.RestArea, Cell(21, 15)) };
        foreach (var item in placements)
        {
            Check(building.TryPlace(new BuildingFootprint(Definition(item.Key), item.Value, 0)), "UI fixture places " + item.Key);
            records.Add(item.Key, building.Network.Records.Last());
        }
        for (int x = 6; x <= 43; x++) { paths.TryPlace(Cell(x, 6)); paths.TryPlace(Cell(x, 14)); }
        // The entrance itself occupies x=5..6/z=7..8, so connect the two service roads at x=10.
        for (int z = 6; z <= 14; z++) if (grid.ContentAt(Cell(10, z)) == BuildCellContent.Empty)
            Check(paths.TryPlace(Cell(10, z)), "The UI fixture connects its service roads at " + Cell(10, z));
        building.Network.Refresh(); Check(records.Values.All(record => record.IsOpen), "All UI fixture buildings have real entrance-connected paths: "
            + string.Join(", ", records.Select(item => item.Key + "=" + item.Value.IsOpen + " at " + item.Value.Footprint.AccessCell)));
        Check(controller.Personnel.TryHire(records[BuildingKind.ResearchCentre]), "Research UI has an actual hired researcher");
        Check(creatures.TrySpawn(Resources.Load<CreatureDefinition>("Creatures/Chupacabra"), Cell(19, 18)), "Creature inspector has a living mythological creature");
        var animal = creatures.Agents.Last();
        var guest = controller.Visitors.TrySpawn(); Check(guest != null, "Visitor HUD and inspector retain working visitor admission");
        building.Refresh(CurrentCamera);
        creatures.RefreshExternal(guest.Actor);
        CheckNoWorldLabels("Buildings, staff, visitors and creatures");
        checks += ParkOperationsNativeChecks.Run(controller);
        var undoInputChecks = ConstructionUndoInputNativeChecks.Run(controller, Check);
        try { while (undoInputChecks.MoveNext()) yield return undoInputChecks.Current; }
        finally { (undoInputChecks as IDisposable)?.Dispose(); }
        var overlayChecks = Field<ParkOverlayPresentation>(controller, "overlays");
        overlayChecks.SetMode(ParkOverlayMode.PathConnections);
        yield return null;
        Capture("Overlay-PathConnections", canvas.gameObject, 1280, 720);
        overlayChecks.SetMode(ParkOverlayMode.StaffAccess);
        yield return null;
        Capture("Overlay-StaffAccess", canvas.gameObject, 1280, 720);
        overlayChecks.SetMode(ParkOverlayMode.Off);
        var cameraChecks = ValidateCameraFollow(controller, animal, guest, records[BuildingKind.ResearchCentre]);
        while (cameraChecks.MoveNext()) yield return cameraChecks.Current;
        controller.Visitors.RefreshReputation(); controller.Economy.Advance(10); BuildingEconomy.Tick(building.Network, controller.Economy, 10);
        controller.Economy.Earn(25, ParkTransactionCategory.Food);
        ValidateParkStatus(controller, true);
        string previousFunds = GameObject.Find("Park status").GetComponentsInChildren<Text>().Single(text => text.name == "Park funds").text;
        controller.Economy.Earn(7.25f, ParkTransactionCategory.Other);
        ValidateParkStatus(controller, true);
        Check(GameObject.Find("Park status").GetComponentsInChildren<Text>().Single(text => text.name == "Park funds").text != previousFunds,
            "The compact funds display updates immediately when real park funds change");
        palette.Refresh(true);
        Field<VisitorPresentation>(controller, "visitorPresentation").Refresh();
        yield return null;
        Capture("InGame-HUD", canvas.gameObject, 1280, 720);
        Capture("InGame-HUD-1920", canvas.gameObject, 1920, 1080);
        FindButton(palette.Root.transform, "Building").onClick.Invoke();
        yield return null;
        Check(FindButton(GameObject.Find("Building tools").transform, "Paths (P)").interactable,
            "Placing the entrance enables the nested path tools");
        DeveloperMode.SetEnabled(true); palette.Refresh(true);
        Check(FindButton(GameObject.Find("Building tools").transform, "Creatures (C)").gameObject.activeInHierarchy,
            "Developer Mode retains the direct creature-placement tools for debugging");
        Check(GameObject.Find("Building tools").GetComponentsInChildren<Button>().Length == 9,
            "Developer Mode adds its creature catalogue without displacing either new construction category");
        DeveloperMode.SetEnabled(false); palette.Refresh(true);
        Check(!FindButton(GameObject.Find("Building tools").transform, "Creatures (C)").gameObject.activeInHierarchy,
            "Disabling Developer Mode removes the creature catalogue again without changing the park's stock");
        FindButton(GameObject.Find("Building tools").transform, "Buildings (B)").onClick.Invoke();
        yield return null;
        Check(!GameObject.Find("Buildings Choices").GetComponentsInChildren<Button>().Any(button => button.name == "Attractions"),
            "The building flyout no longer nests the attraction catalogue");
        Capture("Construction-Buildings", palette.Root, 1280, 720);
        Capture("Construction-Buildings-1920", palette.Root, 1920, 1080); palette.Close();
        palette.ToggleBuilding();
        FindButton(GameObject.Find("Building tools").transform, "Attractions").onClick.Invoke();
        yield return null;
        Check(GameObject.Find("Attractions Choices") != null && GameObject.Find("Buildings Choices") == null,
            "The top-level Attractions category opens its own catalogue directly");
        Capture("Construction-Attractions", palette.Root, 1280, 720); palette.Close();
        palette.ToggleBuilding();
        FindButton(GameObject.Find("Building tools").transform, "Decorations").onClick.Invoke();
        yield return null;
        Check(GameObject.Find("Decorations Choices") != null && GameObject.Find("Decorations Choices").GetComponentsInChildren<Button>().Length >= 2,
            "The top-level Decorations category contains placeable park furnishings");
        Capture("Construction-Decorations", palette.Root, 1280, 720); palette.Close();
        palette.Toggle(ConstructionCategory.Enclosures); yield return null;
        Capture("Construction-Enclosures", palette.Root, 1280, 720); palette.Close();
        FindButton(palette.Root.transform, "Building").onClick.Invoke();
        FindButton(GameObject.Find("Building tools").transform, "Demolish (X)").onClick.Invoke();
        Check(!palette.IsOpen, "Demolish selects the existing tool and folds the Building menu");
        Check(Field<object>(controller, "tool").ToString() == "Demolish", "The nested Demolish action selects the real demolition tool");
        Invoke(controller, "OpenParkManagement");
        Field<ParkManagementPresentation>(controller, "parkManagement").Close();
        var buildingInfo = Field<BuildingInspection>(controller, "buildingInspection");
        DeveloperMode.SetEnabled(false);
        foreach (var kind in new[] { BuildingKind.ParkEntrance, BuildingKind.Kiosk, BuildingKind.RestArea })
        {
            buildingInfo.SetInspecting(true); buildingInfo.Select(records[kind]);
            yield return null;
            RefreshResponsiveInspectors();
            var shortPanel = Field<GameObject>(buildingInfo, "panel");
            ValidateInfoFrame(shortPanel, false);
            Check(shortPanel.GetComponentsInChildren<ScrollRect>(true).Length == 0,
                kind + " uses a horizontal amenity layout with no scrolling text surface");
            Check(buildingInfo.ProfitText.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(buildingInfo.ProfitText.text)
                && !buildingInfo.DeveloperDetailsRoot.activeInHierarchy && !buildingInfo.DeveloperTabButton.gameObject.activeInHierarchy,
                kind + " shows current profit while hiding technical operating information from players");
            Check(shortPanel.GetComponentsInChildren<InputField>(true).Length == 0
                && buildingInfo.PriceDecreaseButton.gameObject.activeInHierarchy && buildingInfo.PriceIncreaseButton.gameObject.activeInHierarchy,
                kind + " changes its price with immediate arrow controls rather than an input and Apply action");
            if (kind == BuildingKind.Kiosk)
            {
                float before = records[kind].Price;
                buildingInfo.PriceIncreaseButton.onClick.Invoke(); buildingInfo.Refresh();
                Check(Near(records[kind].Price, before + AmenityCustomizationDefinition.Current.Profile(kind).priceStep),
                    "The real kiosk charge arrow immediately changes the price used by future customers");
                var mealRow = buildingInfo.ChoiceRows.Single(row => row.GroupId == "meal");
                string previousMeal = records[kind].ChoiceId("meal");
                mealRow.NextButton.onClick.Invoke(); buildingInfo.Refresh();
                Check(records[kind].ChoiceId("meal") != previousMeal && mealRow.IconImage.sprite != null,
                    "The real kiosk meal arrow changes the selected menu while retaining imported item artwork");
                Capture("Building-Kiosk", shortPanel, 1280, 720);
                Capture("Building-Kiosk-1920", shortPanel, 1920, 1080);
            }
        }
        var designerChecks = ValidateDesignerControls(controller, buildingInfo, records[BuildingKind.Kiosk]);
        while (designerChecks.MoveNext()) yield return designerChecks.Current;
        buildingInfo.SetInspecting(true); buildingInfo.Select(records[BuildingKind.ResearchCentre]);
        yield return null;
        ValidateInfoFrame(Field<GameObject>(buildingInfo, "panel"), false);
        Capture("Building-Inspector", Field<GameObject>(buildingInfo, "panel"), 1280, 720);
        buildingInfo.Select(null);
        var creatureInfo = Field<CreatureInspection>(controller, "creatureInspection");
        creatureInfo.SetInspecting(true); creatureInfo.Select(animal);
        yield return null;
        ValidateInfoFrame(Field<GameObject>(creatureInfo, "panel"), true);
        Check(creatureInfo.PanelRect.GetComponentsInChildren<ScrollRect>(true).Length == 0
            && creatureInfo.InfoRoot.activeInHierarchy && !creatureInfo.DeveloperDetailsRoot.activeInHierarchy,
            "Ordinary creature inspection uses compact vertical information without scrolling diagnostics");
        Check(creatureInfo.MoveButton.gameObject.activeInHierarchy && !creatureInfo.MoveButton.interactable,
            "The awake creature's Move action remains visible but greyed out");
        Capture("Creature-Inspector", Field<GameObject>(creatureInfo, "panel"), 1280, 720);
        Capture("Creature-Inspector-1920", Field<GameObject>(creatureInfo, "panel"), 1920, 1080);
        creatureInfo.Select(null);
        var visitorInfo = Field<VisitorPresentation>(controller, "visitorPresentation"); visitorInfo.SetInspecting(true); visitorInfo.Select(guest);
        yield return null;
        ValidateInfoFrame(Field<GameObject>(visitorInfo, "panel"), true);
        Check(visitorInfo.PanelRect.GetComponentsInChildren<ScrollRect>(true).Length == 0
            && visitorInfo.InfoRoot.activeInHierarchy && !visitorInfo.DeveloperDetailsRoot.activeInHierarchy,
            "Ordinary visitor information is compact and its diagnostics use developer pages without scrolling");
        Capture("Visitor-Inspector", Field<GameObject>(visitorInfo, "panel"), 1280, 720); visitorInfo.Select(null);

        for (int x = 18; x < 22; x++) { fences.TryPlace(new FenceEdge(Cell(x, 17), true)); fences.TryPlace(new FenceEdge(Cell(x, 21), true)); }
        for (int z = 17; z < 21; z++) { fences.TryPlace(new FenceEdge(Cell(18, z), false)); fences.TryPlace(new FenceEdge(Cell(22, z), false)); }
        var damagedEdge = new FenceEdge(Cell(18, 17), true);
        Check(fences.Layout.TryDamage(damagedEdge, 10f) > 0, "The label check includes a genuinely damaged fence");
        fences.Refresh(CurrentCamera);
        CheckNoWorldLabels("Damaged fences and all placed park objects");
        var enclosures = Field<EnclosureMap>(controller, "enclosureMap"); enclosures.Refresh(building.Network.IsPathConnected);
        var enclosureInfo = Field<EnclosurePresentation>(controller, "enclosurePresentation"); enclosureInfo.SetInspecting(true); enclosureInfo.Select(Cell(19, 18)); enclosureInfo.Refresh();
        Check(Field<GameObject>(enclosureInfo, "panel").activeSelf, "Enclosure information remains selectable after restyling");
        Check(enclosureInfo.PanelRect.GetComponentsInChildren<ScrollRect>(true).Length == 0
            && !enclosureInfo.PanelRect.GetComponent<UIFramedPanel>().Vertical,
            "Enclosure environment reports use horizontal tabs/pages without a scrolling text field");
        yield return null;
        Capture("Enclosure-Inspector", Field<GameObject>(enclosureInfo, "panel"), 1280, 720); enclosureInfo.Select(null); enclosureInfo.Refresh();
        var notifications = Field<NotificationPresentation>(controller, "notifications");
        controller.Progression.Inbox.MarkAllRead(); notifications.Refresh();
        ValidateMailIcon(canvas, false);
        controller.Progression.Inbox.Post("ui-test-fence", ParkNoticeKind.FenceOpened, "Fence opened", "The brass notification frame preserves readable event text.", Cell(19, 18));
        notifications.Refresh();
        ValidateMailIcon(canvas, true);
        yield return null;
        Capture("InGame-UnreadMail", canvas.gameObject, 1280, 720);
        notifications.Toggle();
        ValidateMailIcon(canvas, true);
        Check(controller.Progression.Inbox.UnreadCount > 0, "Opening the inbox keeps unread letters unread until the player reads them");
        yield return null;
        Capture("Notifications", Field<GameObject>(notifications, "panel"), 1280, 720);
        Capture("Notifications-1920", Field<GameObject>(notifications, "panel"), 1920, 1080);
        FindButton(Field<GameObject>(notifications, "panel").transform, "Mark all read").onClick.Invoke();
        ValidateMailIcon(canvas, false);
        Check(controller.Progression.Inbox.UnreadCount == 0, "Mark all read explicitly clears the inbox's unread state");
        FindButton(Field<GameObject>(notifications, "panel").transform, "Filter unread letters").onClick.Invoke();
        Check(Field<GameObject>(notifications, "panel").GetComponentsInChildren<Text>()
            .Any(text => text.text == "No unread letters."), "The unread filter shows a clear empty state after letters are read");
        FindButton(Field<GameObject>(notifications, "panel").transform, "Filter unread letters").onClick.Invoke();
        notifications.Close();
        FindButton(palette.Root.transform, "Park Management").onClick.Invoke();
        var progressionLinks = Field<GameObject>(Field<ParkManagementPresentation>(controller, "parkManagement"), "root");
        FindButton(progressionLinks.transform, "Expeditions").onClick.Invoke();
        yield return null;
        var progression = Field<ProgressionPresentation>(controller, "management");
        Capture("Expeditions", Field<GameObject>(progression, "map"), 1280, 720);
        Capture("Expeditions-1920", Field<GameObject>(progression, "map"), 1920, 1080);
        var worldMap = Field<GameObject>(progression, "map").GetComponentsInChildren<Image>()
            .Single(image => image.name == "World map");
        Check(worldMap.sprite != null && worldMap.sprite.name == "Steampunk_UI_Dialogue_1_1",
            "The actual expedition region map renders on the chosen parchment artwork");
        Check(worldMap.color.a > .9f, "The world map parchment is visible behind its continent drawing and region controls");
        FindButton(Field<GameObject>(progression, "map").transform, "Buy team").onClick.Invoke();
        Check(controller.Progression.Teams == 1, "Restyled expedition controls preserve their purchase action");
        FindButton(Field<GameObject>(progression, "map").transform, "Buy team").onClick.Invoke(); progression.Refresh();
        Check(progression.TeamIcons.Count(icon => icon.gameObject.activeInHierarchy) == 2
            && progression.TeamIcons.All(icon => icon.color.grayscale >= .75f && icon.sprite != null && icon.preserveAspect),
            "The top team strip displays both purchased teams as available artwork");
        var expeditionPins = Field<List<KeyValuePair<ExpeditionRegion, Button>>>(progression, "pins");
        expeditionPins.Single(pair => pair.Key.id == "north-america").Value.onClick.Invoke();
        if (!controller.Progression.HasAccess("north-america"))
            Field<Button>(progression, "buyRegion").onClick.Invoke();
        Field<List<KeyValuePair<ExpeditionDifficulty, Button>>>(progression, "difficulties")
            .First(pair => controller.Progression.Eligible("north-america", pair.Key.id).Count > 0).Value.onClick.Invoke();
        Check(Field<Button>(progression, "send").interactable, "An unlocked idle region can dispatch an available team");
        Field<Button>(progression, "send").onClick.Invoke();
        var expeditionMission = controller.Progression.ActiveMission("north-america");
        Check(expeditionMission != null && expeditionMission.teams == 1, "The selected map location owns its newly dispatched mission");
        controller.Progression.Tick(expeditionMission.duration * .25f); progression.Refresh(); yield return null;
        Check(Near(progression.MissionProgressFill.fillAmount, .25f)
            && progression.TeamIcons.Count(icon => icon.color.grayscale < .75f) == 1
            && controller.Progression.AvailableTeams == 1 && !Field<Button>(progression, "send").interactable,
            "The selected region shows quarter progress, a greyed busy team and a spare available team without allowing duplicate dispatch");
        Capture("Expeditions-Active-Selected-Region", Field<GameObject>(progression, "map"), 1280, 720);
        Capture("Expeditions-Active-Selected-Region-1920", Field<GameObject>(progression, "map"), 1920, 1080);
        expeditionPins.Single(pair => pair.Key.id == "caribbean").Value.onClick.Invoke(); progression.Refresh();
        Check(Near(progression.MissionProgressFill.fillAmount, 0), "An idle selected region never inherits another location's progress");
        expeditionPins.Single(pair => pair.Key.id == "north-america").Value.onClick.Invoke(); progression.Close();
        FindButton(palette.Root.transform, "Park Management").onClick.Invoke();
        FindButton(progressionLinks.transform, "Research").onClick.Invoke();
        yield return null;
        Capture("Technology-Research", Field<GameObject>(progression, "research"), 1280, 720);
        Capture("Technology-Research-1920", Field<GameObject>(progression, "research"), 1920, 1080);
        var researchScreen = Field<TechnologyResearchPresentation>(progression, "researchUI");
        var foodResearch = controller.Progression.Technology("food-service");
        SelectResearchIcon(researchScreen, foodResearch.id); progression.Refresh();
        Check(researchScreen.StartButton.interactable, "The selected research item has an explicit affordable Start action");
        researchScreen.StartButton.onClick.Invoke();
        controller.Progression.AdvanceResearch(researchScreen.Home, foodResearch.workSeconds * .25f);
        SelectResearchIcon(researchScreen, "reinforced-fences"); progression.Refresh(); yield return null;
        Check(researchScreen.SelectedTechnologyId == "reinforced-fences"
            && researchScreen.CurrentProjectText.text.Contains(foodResearch.DisplayName)
            && Near(researchScreen.ProgressFill.fillAmount, .25f),
            "The bottom band retains active research and progress while another icon is selected");
        Capture("Research-Active-Selected-Fence", Field<GameObject>(progression, "research"), 1280, 720);
        Capture("Research-Active-Selected-Fence-1920", Field<GameObject>(progression, "research"), 1920, 1080); progression.Close();
        FindButton(palette.Root.transform, "Park Management").onClick.Invoke();
        yield return null;
        var management = Field<ParkManagementPresentation>(controller, "parkManagement"); var managementRoot = Field<GameObject>(management, "root");
        ValidateInfoFrame(managementRoot, false);
        foreach (string tab in new[] { "Statistics", "Finances", "Prices & budget", "Star rating", "Map overlays" })
        {
            FindButton(managementRoot.transform, tab).onClick.Invoke(); yield return null;
            Capture("Management-" + tab.Replace(" & ", "-").Replace(' ', '-'), managementRoot, 1280, 720);
        }
        Capture("Management-MapOverlays-1920", managementRoot, 1920, 1080);
        FindButton(managementRoot.transform, "Star rating").onClick.Invoke();
        Capture("Management-Stars-1920", managementRoot, 1920, 1080); management.Close();
        FindButton(palette.Root.transform, "Encyclopedia").onClick.Invoke();
        yield return null;
        var encyclopedia = Field<EncyclopediaPresentation>(controller, "encyclopedia");
        var book = GameObject.Find("Encyclopedia window");
        Check(encyclopedia.IsOpen && book != null && controller.ManagementOpen,
            "The bottom Encyclopedia button opens a modal and blocks world construction input");
        Check(!palette.IsOpen && !management.IsOpen && !progression.IsOpen,
            "Opening the encyclopedia folds construction and closes other management windows");
        FindButton(book.transform, "Park").onClick.Invoke();
        yield return null;
        Capture("Encyclopedia-Park", book, 1280, 720);
        Check(book.GetComponentsInChildren<Button>().Any(button => button.name == "Getting started"),
            "The Park encyclopedia tab contains a browsable guide list");
        FindButton(book.transform, "Creatures").onClick.Invoke();
        var chupacabra = Resources.Load<CreatureDefinition>("Creatures/Chupacabra");
        FindButton(book.transform, Loc.InternalName(chupacabra.displayName)).onClick.Invoke();
        yield return null;
        var article = book.GetComponentsInChildren<Text>().Single(text => text.name == "Encyclopedia article");
        var articleSummary = book.GetComponentsInChildren<Text>().Single(text => text.name == "Encyclopedia article summary");
        var research = controller.Personnel.Research;
        Check(Near(research.Progress(chupacabra), 0) && articleSummary.text.Contains("0%"),
            "Creature biographies use the existing research system's initial progress");
        Check(article.text.Contains(research.Description(chupacabra)) && !article.text.Contains("Food: ")
            && !article.text.Contains("Habitat: ") && !article.text.Contains("Containment: "),
            "Unresearched creature biographies conceal the locked care and containment discoveries");
        Capture("Encyclopedia-Creature-Unknown", book, 1280, 720);
        var unknownArticleScroll = book.GetComponentsInChildren<ScrollRect>()
            .Single(scroll => scroll.name == "Encyclopedia article scroll");
        ValidateScrollInput(unknownArticleScroll, false, "Unresearched creature biography");
        Check(research.Study(chupacabra, 25), "The encyclopedia fixture advances real researcher knowledge");
        encyclopedia.Refresh(); yield return null;
        Check(articleSummary.text.Contains("25%") && article.text.Contains(research.Description(chupacabra))
            && article.text.Contains("Food: ") && !article.text.Contains("Habitat: "),
            "The open biography expands its first discovery without leaking later research stages");
        Capture("Encyclopedia-Creature-FirstDiscovery", book, 1280, 720);
        Check(research.Study(chupacabra, 75), "The encyclopedia fixture completes real species research");
        encyclopedia.Refresh(); yield return null;
        Check(articleSummary.text.Contains("100%") && article.text.Contains(research.Description(chupacabra))
            && article.text.Contains("Habitat: ") && article.text.Contains("Sleep: ") && article.text.Contains("Space: ")
            && article.text.Contains("Group: ") && article.text.Contains("Containment: "),
            "Completed research expands the same biography with all unlocked creature-care information");
        Capture("Encyclopedia-Creature-Researched", book, 1280, 720);
        var articleScroll = book.GetComponentsInChildren<ScrollRect>().Single(scroll => scroll.name == "Encyclopedia article scroll");
        Check(articleScroll.content.rect.height >= article.preferredHeight,
            "The researched biography grows its scrollable content to fit all unlocked notes");
        if (articleScroll.content.rect.height > articleScroll.viewport.rect.height + 1)
        {
            articleScroll.verticalNormalizedPosition = .4f; encyclopedia.Refresh();
            Check(Near(articleScroll.verticalNormalizedPosition, .4f, .03f), "Refreshing encyclopedia progress preserves the reader's scroll position");
        }
        FindButton(book.transform, "Management").onClick.Invoke();
        foreach (string entry in new[] { "Economy & prices", "Staff", "Creature care" })
        {
            FindButton(book.transform, entry).onClick.Invoke(); yield return null;
            Check(!string.IsNullOrWhiteSpace(article.text), "The Management encyclopedia explains " + entry);
        }
        Capture("Encyclopedia-Management", book, 1280, 720);
        Capture("Encyclopedia-Management-1920", book, 1920, 1080);
        Capture("Encyclopedia-Management-4x3", book, 1024, 768);
        Capture("Encyclopedia-Management-Ultrawide", book, 2560, 1080);
        Check(controller.CloseManagementWindow() && !encyclopedia.IsOpen,
            "The normal management-window close route dismisses the encyclopedia");
        // Long technical reports are explicitly paginated and available only in Developer Mode.
        controller.Personnel.SetResearchTarget(records[BuildingKind.ResearchCentre], chupacabra);
        buildingInfo.Select(records[BuildingKind.ResearchCentre]);
        DeveloperMode.SetEnabled(true); buildingInfo.ShowDeveloperDetails(true);
        yield return null;
        RefreshResponsiveInspectors();
        var researchPanel = Field<GameObject>(buildingInfo, "panel");
        Check(researchPanel.GetComponentsInChildren<ScrollRect>(true).Length == 0
            && buildingInfo.DeveloperDetailsRoot.activeInHierarchy && buildingInfo.DetailsPageCount > 1,
            "Fully researched workplace notes use explicit Developer Mode pages without creating a text scroller");
        buildingInfo.NextDetailsButton.onClick.Invoke(); int retainedPage = buildingInfo.DetailsPage;
        buildingInfo.Refresh();
        Check(buildingInfo.DetailsPage == retainedPage,
            "Refreshing a long developer report preserves its selected page");
        Capture("Building-Research-Expanded", researchPanel, 1280, 720);
        DeveloperMode.SetEnabled(false); buildingInfo.Refresh();
        foreach (int repeat in new[] { 0, 1 })
        {
            buildingInfo.Select(records[BuildingKind.Kiosk]); RefreshResponsiveInspectors();
            Check(researchPanel.GetComponentsInChildren<ScrollRect>(true).Length == 0
                && !buildingInfo.DeveloperDetailsRoot.activeInHierarchy,
                "Returning to the kiosk restores player controls without scrolling or leaked developer details, selection " + repeat);
            buildingInfo.Select(records[BuildingKind.ResearchCentre]); RefreshResponsiveInspectors();
        }
        buildingInfo.Select(null);
        Invoke(controller, "SelectTerrainBrush", TerrainBrushMode.Raise);
        yield return null;
        var terrain = Field<TerrainEditingPresentation>(controller, "terrainEditing");
        Capture("Terrain-Tools", Field<GameObject>(terrain, "root"), 1280, 720);
        FindButton(Field<GameObject>(terrain, "root").transform, "Radius +").onClick.Invoke();
        Check(terrain.Radius == 4, "Restyled terrain controls preserve their radius action");
        FindButton(Field<GameObject>(terrain, "root").transform, "Done").onClick.Invoke();
        FindButton(palette.Root.transform, "Building").onClick.Invoke();
        Check(palette.IsOpen, "Construction is open before testing the bottom Pause action");
        var pause = controller.GetComponent<GameSaveMenu>(); Time.timeScale = 1;
        FindButton(palette.Root.transform, "Pause").onClick.Invoke();
        yield return null;
        Check(GameSaveMenu.IsOpen && Time.timeScale == 0, "Pause still freezes the simulation after restyling");
        Check(!palette.IsOpen, "The bottom Pause action folds construction before opening its menu");
        var overlay = Field<GameObject>(pause, "overlay"); Capture("Pause", overlay, 1280, 720);
        Capture("Pause-1920", overlay, 1920, 1080);
        FindButton(overlay.transform, "Quit to main menu").onClick.Invoke();
        yield return null;
        var confirm = GameObject.Find("Confirm action"); Check(confirm != null, "Quit-to-menu retains its confirmation dialog");
        Capture("Pause-Confirmation", confirm, 1280, 720); FindButton(confirm.transform, "Cancel").onClick.Invoke();
        Check(SceneManager.GetActiveScene().name == "GameScene" && GameSaveMenu.IsOpen, "Cancelling quit preserves the current paused park");
        if (overlay.GetComponentsInChildren<Button>(true).Any(button => button.name == "Settings"))
        {
            FindButton(overlay.transform, "Settings").onClick.Invoke(); Check(SettingsPresentation.IsOpen, "Settings are available from the in-game pause menu");
            yield return null;
            GameObject.Find("Settings window").GetComponent<SettingsPresentation>().ScrollTo("Movement keys");
            yield return null;
            ValidateMovementInstructions(GameObject.Find("Settings window"));
            Capture("Pause-Settings", GameObject.Find("Settings window"), 1280, 720);
            FindButton(GameObject.Find("Settings window").transform, "Cancel").onClick.Invoke();
            Check(GameSaveMenu.IsOpen && Time.timeScale == 0, "Returning from settings preserves the pause state");
        }
        FindButton(overlay.transform, "Save game").onClick.Invoke();
        yield return null;
        Check(SaveBrowserPresentation.IsOpen && GameSaveMenu.IsOpen && Time.timeScale == 0,
            "Save game opens the named-slot browser while the park stays paused");
        var saveBrowser = GameObject.Find("Save browser");
        Check(saveBrowser.GetComponent<SaveBrowserPresentation>().Definition.frame != null,
            "The save browser uses its independent Art Deco frame definition");
        Capture("Save-Browser-NewPark", saveBrowser, 1280, 720);
        Capture("Save-Browser-NewPark-1920", saveBrowser, 1920, 1080);
        saveBrowser.GetComponentsInChildren<InputField>().Single(input => input.name == "Save name").text = "UI validation park";
        saveBrowser.GetComponent<SaveBrowserPresentation>().PrimaryButton.onClick.Invoke();
        yield return null;
        var manualSlot = ParkSaveStore.ListSlots().Single(slot => !slot.IsAutosave && !slot.IsLegacy && slot.Name == "UI validation park");
        Check(manualSlot.IsValid, "Creating a named save writes a readable manual park slot");
        saved = ParkSaveStore.ReadSlot(manualSlot.Id); controller.ValidateSave(saved);
        Check(saved.progression.projects.Any(project => project.technology == foodResearch.id && project.work > 0),
            "The normal save menu stores the project started through the category/icon research screen");
        Check(saved.progression.missions.Any(mission => mission.id == expeditionMission.id && mission.region == "north-america"
            && mission.remaining > 0 && mission.remaining < mission.duration),
            "The normal save menu stores the partly completed expedition shown on the selected world-map location");
        Capture("Save-Browser-NamedPark", saveBrowser, 1280, 720);
        saveBrowser.GetComponent<SaveBrowserPresentation>().SelectSlot(manualSlot.Id);
        saveBrowser.GetComponent<SaveBrowserPresentation>().PrimaryButton.onClick.Invoke();
        yield return null;
        confirm = GameObject.Find("Save confirmation");
        Check(confirm != null && confirm.GetComponentsInChildren<Text>().Any(text => text.text.Contains("UI validation park")),
            "Overwriting a named park requires a confirmation identifying that park");
        Capture("Save-Browser-OverwriteConfirmation", confirm, 1280, 720);
        FindButton(confirm.transform, "Confirm save action").onClick.Invoke();
        yield return null;
        Check(ParkSaveStore.ListSlots().Single(slot => slot.Id == manualSlot.Id).BackupIsValid,
            "Confirmed overwriting preserves the previous named save as a readable backup");
        // Keep the original API represented as well: old park-save.json remains selectable in the browser.
        ParkSaveStore.Write(saved);
        saveBrowser.GetComponent<SaveBrowserPresentation>().BackButton.onClick.Invoke();
        FindButton(overlay.transform, "Load game").onClick.Invoke();
        yield return null;
        var loadBrowser = GameObject.Find("Save browser");
        Check(SaveBrowserPresentation.IsOpen && loadBrowser.GetComponent<SaveBrowserPresentation>().SelectSlot(SaveSlotPaths.Legacy)
            && loadBrowser.GetComponent<SaveBrowserPresentation>().PrimaryButton.interactable,
            "Pause Load game lists the existing legacy park save alongside named slots");
        Capture("Load-Browser-Pause", loadBrowser, 1280, 720);
        Capture("Load-Browser-Pause-1920", loadBrowser, 1920, 1080);
        loadBrowser.GetComponent<SaveBrowserPresentation>().PrimaryButton.onClick.Invoke();
        yield return null;
        confirm = GameObject.Find("Save confirmation");
        Check(confirm != null, "Loading a slot during play asks before discarding unsaved changes");
        FindButton(confirm.transform, "Cancel save action").onClick.Invoke();
        Check(SaveBrowserPresentation.IsOpen && GameSaveMenu.IsOpen && Time.timeScale == 0,
            "Cancelling a slot load preserves the paused park and browser");
        loadBrowser.GetComponent<SaveBrowserPresentation>().BackButton.onClick.Invoke();
        saved = ParkSaveStore.Read(); controller.ValidateSave(saved);
        stage = 3; WaitForScene(); UnityEngine.Object.FindFirstObjectByType<SceneNavigation>().MainMenu();
    }

    static IEnumerator ValidateMenuWithSave()
    {
        if (SceneManager.GetActiveScene().name != "MainMenuScene") yield break;
        var menu = GameObject.Find("Main menu"); if (menu == null) yield break;
        ValidateMenuActions(menu);
        Check(FindButton(menu.transform, "Load Game").interactable, "Load Game becomes available when a save exists");
        Capture("MainMenu-WithSave", menu, 1920, 1080);
        FindButton(menu.transform, "Load Game").onClick.Invoke();
        yield return null;
        Check(SaveBrowserPresentation.IsOpen, "Main-menu Load Game opens the same save-slot browser");
        var browser = GameObject.Find("Save browser");
        Capture("Load-Browser-MainMenu", browser, 1280, 720);
        Capture("Load-Browser-MainMenu-1920", browser, 1920, 1080);
        browser.GetComponent<SaveBrowserPresentation>().SelectSlot(SaveSlotPaths.Legacy);
        browser.GetComponent<SaveBrowserPresentation>().PrimaryButton.onClick.Invoke();
        stage = 4; WaitForScene(2);
    }
    static void ValidateLoadedGame()
    {
        var controller = UnityEngine.Object.FindFirstObjectByType<BuildModeController>(); if (controller?.Terrain == null || controller.Personnel == null) return;
        controller.enabled = false;
        Check(SceneManager.GetActiveScene().name == "GameScene" && GameSaveMenu.IsOpen && Time.timeScale == 0,
            "Main-menu Load Game restores the park and opens its pause menu");
        var actual = controller.CapturePark();
        Check(actual.buildings.Count == saved.buildings.Count && actual.creatures.Count == saved.creatures.Count
            && actual.visitors.Count == saved.visitors.Count && actual.staff.Count == saved.staff.Count, "The themed menu preserves the saved park population and buildings");
        Check(Near(actual.balance, saved.balance) && Near(actual.income, saved.income) && Near(actual.expenses, saved.expenses),
            "UI replacement does not charge or reset saved money");
        Check(actual.reputation.reviewedVisitors == saved.reputation.reviewedVisitors && actual.reputation.fatalities == saved.reputation.fatalities,
            "UI replacement preserves saved park reputation history");
        Check(saved.buildings.Select((expected, index) => new { expected, actual = actual.buildings[index] }).All(pair =>
            Near(pair.expected.price, pair.actual.price) && pair.actual.hasFinance && pair.actual.finance != null
            && (pair.expected.choices ?? Array.Empty<AmenityChoiceSelection>()).All(choice =>
                (pair.actual.choices ?? Array.Empty<AmenityChoiceSelection>()).Any(loaded => loaded.groupId == choice.groupId && loaded.optionId == choice.optionId))),
            "The real save-menu round trip retains every building charge, amenity menu selection and operating-window presence");
        Check(actual.progression.projects.Count == saved.progression.projects.Count
            && saved.progression.projects.All(expected => actual.progression.projects.Any(project =>
                project.building == expected.building && project.technology == expected.technology && Near(project.work, expected.work))),
            "The category/icon research redesign preserves each saved project's workplace, technology and completed work");
        Check(actual.progression.missions.Count == saved.progression.missions.Count
            && saved.progression.missions.All(expected => actual.progression.missions.Any(mission =>
                mission.id == expected.id && mission.region == expected.region && mission.difficulty == expected.difficulty
                && mission.teams == expected.teams && Near(mission.remaining, expected.remaining) && Near(mission.duration, expected.duration)
                && Near(mission.chance, expected.chance) && mission.succeeds == expected.succeeds
                && mission.species == expected.species && mission.quantity == expected.quantity)),
            "The world-map redesign preserves every saved mission's location, teams, exact progress and pre-rolled outcome");
        Check(Near(controller.Personnel.Research.Progress(Resources.Load<CreatureDefinition>("Creatures/Chupacabra")), 100),
            "The park save preserves the encyclopedia's completed species research");
        ValidateParkStatus(controller, false);
        ValidateCursor(false);
        Capture("Loaded-Park-Pause", Field<GameObject>(controller.GetComponent<GameSaveMenu>(), "overlay"), 1280, 720);
        File.WriteAllText(Result, "PASS: " + checks + " steampunk asset, menu, settings, UI layout, GPU, interaction and save/load checks.\nCaptures: " + captures + " in " + Captures);
        pending = false; EditorApplication.Exit(0);
    }

    static void CheckNoWorldLabels(string population)
    {
        var labels = UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None)
            .Where(label => label.gameObject.activeInHierarchy).ToArray();
        Check(labels.Length == 0, population + " have no floating TextMesh labels: "
            + string.Join(", ", labels.Select(label => label.name)));
        Check(!UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Any(canvas => canvas.renderMode == RenderMode.WorldSpace && canvas.GetComponentsInChildren<Text>()
                .Any(text => text.enabled && !string.IsNullOrWhiteSpace(text.text))),
            population + " do not replace their removed floating labels with world-space text canvases");
    }

    static void ValidateInfoFrame(GameObject panel, bool vertical)
    {
        UIThemeApplicator.ApplyAll(CurrentCanvas); Canvas.ForceUpdateCanvases();
        var portrait = panel.GetComponent<CreaturePopupPresentation>();
        if (portrait != null)
        {
            var rectangle = (RectTransform)panel.transform;
            Check(vertical && rectangle.rect.height > rectangle.rect.width
                && portrait.Definition == CreaturePopupDefinition.Current,
                panel.name + " uses the shared exhibition portrait frame");
            return;
        }
        string expected = vertical ? "Steampunk_UI_Frames_1_2" : "Steampunk_UI_Dialogue_2_0";
        var surfaces = panel.GetComponentsInChildren<Image>().Where(image => image.sprite != null
            && image.sprite.name == expected && image.isActiveAndEnabled).ToArray();
        Check(surfaces.Length > 0, panel.name + " uses the selected " + (vertical ? "vertical" : "horizontal") + " information frame");
        foreach (var image in surfaces) ValidateFrameProportions(image, panel.name);
    }

    static void ValidateFrameProportions(Image image, string page)
    {
        Check(image.type == Image.Type.Simple && image.preserveAspect,
            page + " renders the complete frame proportionally rather than stretching its ornament: " + image.name);
        var corners = new Vector3[4]; image.rectTransform.GetWorldCorners(corners);
        float width = Vector3.Distance(corners[0], corners[3]);
        float height = Vector3.Distance(corners[0], corners[1]);
        float sourceAspect = image.sprite.rect.width / image.sprite.rect.height;
        Check(height > 0 && Mathf.Abs(width / height / sourceAspect - 1f) < .01f,
            page + " keeps the artwork's original aspect ratio: " + image.sprite.name
                + "; displayed=" + width + "x" + height + "; source=" + image.sprite.rect.size);
    }

    static void ValidateGameplayBalanceAssets(BuildModeController controller)
    {
        var park = Resources.Load<ParkBalanceDefinition>("Management/DefaultParkBalance");
        var catalog = Resources.Load<BuildingCatalogDefinition>("Buildings/DefaultBuildings");
        var fences = Resources.Load<FenceBalanceDefinition>("Fences/DefaultFences");
        var simulation = Resources.Load<CreatureSimulationDefinition>("Creatures/SimulationSettings");
        Check(park != null && park == ParkBalanceDefinition.Current && park.economy != null && park.reputation != null,
            "The shipped park balance asset supplies initialized economy and reputation rules");
        Check(catalog != null && catalog == BuildingCatalogDefinition.Current && catalog.buildings.Length > 0,
            "The shipped building catalogue supplies persistent construction and service settings");
        Check(fences != null && fences == FenceBalanceDefinition.Current && fences.rules != null
            && fences.rules.wooden != null && fences.rules.spiked != null && fences.rules.heavy != null && fences.rules.sanctified != null,
            "The shipped fence balance asset supplies every fence type's configurable rules");
        Check(simulation != null && simulation == CreatureSimulationDefinition.Current && simulation.populationLimit > 0,
            "The shipped creature simulation asset supplies population and shared creature settings");
        Check(ReferenceEquals(controller.Visitors.Reputation.Rules, park.reputation)
            && Near(controller.Visitors.Reputation.GuestScore, park.reputation.initialGuestScore),
            "The live visitor world uses the park asset's reputation rules and initial score");
        Check(Near(controller.Economy.Balance, park.economy.startingFunds)
            && controller.Economy.UnlimitedFunds == DeveloperMode.Enabled,
            "A new park uses the asset's starting cash and the Editor developer-mode funds policy");
        Check(ReferenceEquals(controller.Barriers.Rules, fences.rules)
            && ReferenceEquals(Field<CreatureSimulationDefinition>(Field<CreatureWorld>(controller, "creatureWorld"), "simulation"), simulation),
            "The live fence and creature worlds receive the shared balance assets");

        var visitors = Resources.Load<VisitorDefinition>("Visitors/DefaultVisitors");
        var staff = Resources.Load<StaffDefinition>("Staff/DefaultStaff");
        var progression = Resources.Load<ProgressionDefinition>("Progression/DefaultProgression");
        var terrain = Resources.Load<TerrainDefinition>("Terrain/DefaultTerrain");
        Check(visitors != null && visitors.mood != null && Near(visitors.mood.patienceSeconds, 120f)
            && Near(visitors.maximumHealth, 60f) && Near(visitors.mealSatisfactionReward, 8f),
            "Existing visitor asset YAML initializes the newly added mood, health and reward fields");
        Check(staff != null && staff.discoveries != null && Near(staff.discoveries.foodDiscovery, 25f)
            && Near(staff.discoveries.containmentDiscovery, 100f) && Near(staff.technologyWorkPerSecond, 1f),
            "Existing staff asset YAML initializes the newly added discovery and laboratory fields");
        Check(ReferenceEquals(controller.Personnel.Research.Rules, staff.discoveries),
            "The live species research system uses the editable staff discovery milestones");
        Check(progression != null && progression.rules != null && progression.rules.startingRegions != null
            && progression.rules.startingTechnologies != null && progression.rules.startingCreatures != null
            && progression.rules.startingFences != null && Array.IndexOf(progression.rules.startingFences, FenceKind.Wooden) >= 0
            && Near(progression.rules.minimumMissionSeconds, 1f),
            "Existing progression asset YAML initializes the new starting-unlock and mission fields");
        Check(terrain != null && terrain.brush != null && Near(terrain.settings.uphillCostMultiplier, .25f),
            "Existing terrain asset YAML initializes editable brush settings and uphill travel cost");
        var legacyTerrain = JsonUtility.FromJson<SavedTerrain>("{\"seed\":1,\"maximumWalkSlope\":45,\"maximumPathSlope\":28,\"maximumFoundationEarthwork\":4,\"heights\":[0,0,0,0]}");
        var legacyField = new GridHeightField(1, 1, 2f);
        legacyField.Restore(legacyTerrain);
        Check(Near(legacyField.UphillCostMultiplier, .25f),
            "Restoring legacy terrain JSON without uphill cost retains its former movement-cost default");
        var zeroUphillField = new GridHeightField(1, 1, 2f, uphillCostMultiplier: 0f);
        var savedZeroUphill = JsonUtility.FromJson<SavedTerrain>(JsonUtility.ToJson(zeroUphillField.Capture()));
        var restoredZeroUphill = new GridHeightField(1, 1, 2f);
        restoredZeroUphill.Restore(savedZeroUphill);
        Check(Near(restoredZeroUphill.UphillCostMultiplier, 0f),
            "An explicitly configured zero uphill cost survives native JSON save and restore");

        string catalogBefore = JsonUtility.ToJson(catalog);
        var viewingWindow = ViewingWindowDefinition.Current;
        string viewingWindowBefore = JsonUtility.ToJson(viewingWindow);
        var runtime = catalog.CreateRuntimeCatalog();
        foreach (var item in runtime)
        {
            var original = item.kind == BuildingKind.ViewingWindow ? viewingWindow.CreateBuildingDefinition()
                : catalog.buildings.Single(source => source.kind == item.kind);
            Check(!ReferenceEquals(item, original) && item.width == original.width && item.depth == original.depth
                && Near(item.height, original.height) && Near(item.constructionCost, original.constructionCost)
                && Near(item.operatingCostPerSecond, original.operatingCostPerSecond),
                "A runtime building clone retains the editable footprint and costs before visual binding: " + item.kind);
            item.width++; item.constructionCost += 17f;
        }
        var visuals = Resources.Load<BuildingVisualCatalog>("Buildings/BuildingVisuals");
        Check(visuals != null, "The building appearance catalogue remains available for fallback models");
        visuals.ApplyTo(runtime);
        foreach (var item in runtime)
        {
            var original = item.kind == BuildingKind.ViewingWindow ? viewingWindow.CreateBuildingDefinition()
                : catalog.buildings.Single(source => source.kind == item.kind);
            Check(item.width == original.width + 1 && item.depth == original.depth && Near(item.height, original.height)
                && item.entranceColumn == original.entranceColumn && Near(item.constructionCost, original.constructionCost + 17f),
                "Visual binding preserves edited building geometry, doors and balance values: " + item.kind);
        }
        var explicitAppearance = catalog.buildings.First(item => item.visualPrefab != null).Copy();
        var chosenPrefab = explicitAppearance.visualPrefab;
        explicitAppearance.visualYaw = 47f;
        visuals.ApplyTo(new[] { explicitAppearance });
        Check(explicitAppearance.visualPrefab == chosenPrefab && Near(explicitAppearance.visualYaw, 47f),
            "Explicit building prefab and rotation choices take precedence over appearance fallbacks");
        Check(JsonUtility.ToJson(catalog) == catalogBefore,
            "Runtime catalogue edits do not modify the designer's building asset");
        Check(JsonUtility.ToJson(viewingWindow) == viewingWindowBefore,
            "Runtime catalogue edits do not modify the designer's shared viewing-window asset");
        var customBuilding = catalog.buildings.First(item => item.IsEmployeeBuilding).Copy();
        customBuilding.staffCapacity = 9;
        customBuilding.staffSalaryPerSecond = 2f;
        var record = new ParkBuildingRecord(new BuildingFootprint(customBuilding, Cell(1, 1), 0));
        typeof(ParkBuildingRecord).GetProperty("HiredCount").GetSetMethod(true).Invoke(record, new object[] { 8 });
        Check(record.Capacity == 9 && record.HiredCount == 8
            && Near(record.UpkeepPerSecond, customBuilding.operatingCostPerSecond + 16f),
            "An edited building capacity allows more than five employees and charges their configured salaries");

        var species = Resources.LoadAll<CreatureDefinition>("Creatures");
        foreach (var definition in species)
            Check(definition.behaviour != null && Near(definition.Behaviour.initialHappiness, 75f),
                "Existing species asset YAML initializes its new behavior settings: " + definition.name);
        CreatureDefinition clone = null;
        CreatureSimulationDefinition simulationClone = null;
        CreatureWorld testWorld = null;
        var oldRandomState = UnityEngine.Random.state;
        string sourceBefore = JsonUtility.ToJson(species[0]);
        try
        {
            clone = UnityEngine.Object.Instantiate(species[0]);
            clone.visualPrefab = null;
            clone.Behaviour.initialHappiness = 23f;
            clone.initialHunger = 13f;
            clone.initialEnergy = 41f;
            clone.maximumHealth = 17f;
            simulationClone = UnityEngine.Object.Instantiate(simulation);
            simulationClone.populationLimit = 1;
            var testGrid = new SquareBuildGrid(new Vector3(10000f, 0f, 10000f), 2f, 8, 8);
            var testFences = new FenceLayout(testGrid, fences.rules);
            var testBuildings = new ParkBuildingNetwork(testGrid, testFences);
            testWorld = new CreatureWorld(testGrid, testFences, testBuildings, CurrentCamera,
                Field<Material>(controller, "buildingMaterial"), new[] { clone }, null, simulationClone);
            Check(testWorld.TrySpawn(clone, Cell(3, 3)), "A disposable creature world can spawn an edited species profile");
            var animal = testWorld.Agents.Single();
            Check(Near(animal.Wellbeing.Happiness, 23f) && Near(animal.Vitals.Hunger, 13f)
                && Near(animal.Energy.Energy, 41f) && Near(animal.Health.Maximum, 17f),
                "Spawned creatures use edited happiness, hunger, energy and health rather than fixed spawn values");
            Check(testWorld.PopulationLimit == 1 && !testWorld.TrySpawn(clone, Cell(5, 5)),
                "The creature world's injected population setting limits actual spawning");
            Check(JsonUtility.ToJson(species[0]) == sourceBefore,
                "Editing a cloned species' nested behavior settings leaves its source asset untouched");
        }
        finally
        {
            if (testWorld != null) UnityEngine.Object.DestroyImmediate(Field<GameObject>(testWorld, "root"));
            if (clone != null) UnityEngine.Object.DestroyImmediate(clone);
            if (simulationClone != null) UnityEngine.Object.DestroyImmediate(simulationClone);
            UnityEngine.Random.state = oldRandomState;
        }
    }

    static void ValidateFrameBackingShapes()
    {
        foreach (var source in new[] { UITheme.Current.verticalInfoFrame, UITheme.Current.horizontalInfoFrame })
        {
            bool vertical = source == UITheme.Current.verticalInfoFrame;
            var root = new GameObject("Frame backing GPU validation");
            RenderTexture target = null;
            Texture2D capture = null;
            var oldActive = RenderTexture.active;
            try
            {
                var cameraObject = new GameObject("Frame backing probe camera", typeof(Camera));
                cameraObject.transform.SetParent(root.transform, false);
                cameraObject.transform.localPosition = new Vector3(0, 0, -10);
                var camera = cameraObject.GetComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = source.rect.height * .5f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.4f, .6f, .8f, 1f);
                camera.cullingMask = 1 << 30;
                camera.nearClipPlane = .1f;
                camera.farClipPlane = 20f;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                var canvasObject = new GameObject("Frame backing probe canvas", typeof(RectTransform), typeof(Canvas));
                canvasObject.transform.SetParent(root.transform, false);
                canvasObject.layer = 30;
                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = camera;
                ((RectTransform)canvas.transform).sizeDelta = source.rect.size;
                var fillObject = new GameObject("Frame backing probe", typeof(RectTransform), typeof(UIFrameFillGraphic));
                fillObject.transform.SetParent(canvas.transform, false);
                fillObject.layer = 30;
                var fill = fillObject.GetComponent<UIFrameFillGraphic>();
                var rect = fill.rectTransform;
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                fill.color = new Color(.055f, .035f, .018f, .5f);
                fill.raycastTarget = false;
                fill.Configure(source);
                Check(fill.Source == source && fill.HasMatchedInterior,
                    source.name + " derives its backing from the enclosed transparent interior");
                Check(fill.Covers(new Vector2(.5f, .5f)) && !fill.Covers(new Vector2(.01f, .01f)),
                    source.name + " fills the middle while leaving exterior corners transparent");
                var gaps = vertical ? new[] { new Vector2(.25f, .85f), new Vector2(.5f, .065f) }
                    : new[] { new Vector2(.18f, .84f) };
                foreach (var gap in gaps)
                    Check(fill.Covers(gap), source.name + " closes the former rectangular-backing gap at " + gap);
                fill.Configure(source, false);
                Check(!fill.HasMatchedInterior, source.name + " supports the optional manual rectangular backing");
                fill.Configure(source);
                Check(fill.HasMatchedInterior, source.name + " restores its matched backing after manual mode");

                int width = Mathf.RoundToInt(source.rect.width), height = Mathf.RoundToInt(source.rect.height);
                target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                target.Create(); camera.targetTexture = target;
                camera.aspect = (float)width / height;
                capture = new Texture2D(width, height, TextureFormat.RGB24, false);
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                Action render = () =>
                {
                    Canvas.ForceUpdateCanvases();
                    for (int pass = 0; pass < 3; pass++) RenderPipeline.SubmitRenderRequest(camera, request);
                    RenderTexture.active = target;
                    capture.ReadPixels(new Rect(0, 0, width, height), 0, 0); capture.Apply();
                };
                fill.enabled = false; render();
                var background = capture.GetPixels();
                fill.enabled = true; render();
                var pixels = capture.GetPixels();
                Color middle = pixels[(height / 2) * width + width / 2];
                Check(ColorDistance(middle, background[(height / 2) * width + width / 2]) > .1f,
                    source.name + " actually draws its dark translucent backing on the GPU");
                foreach (var gap in gaps)
                {
                    Color sample = pixels[Mathf.FloorToInt(gap.y * height) * width + Mathf.FloorToInt(gap.x * width)];
                    Check(ColorDistance(sample, middle) < .02f,
                        source.name + " renders former gaps with the same opacity as its center at " + gap);
                }
                int interiorSamples = 0, exteriorSamples = 0, badSamples = 0;
                var neighbors = new[] { new Vector2(-2, -2), new Vector2(-2, 2), new Vector2(2, -2), new Vector2(2, 2) };
                for (int y = 3; y < height - 3; y += 5)
                    for (int x = 3; x < width - 3; x += 5)
                    {
                        bool center = fill.Covers(new Vector2((x + .5f) / width, (y + .5f) / height));
                        // Skip the rasterized outline itself; compare stable interior/exterior pixels.
                        if (neighbors.Any(offset => fill.Covers(new Vector2((x + .5f + offset.x) / width,
                                (y + .5f + offset.y) / height)) != center)) continue;
                        int index = y * width + x;
                        if (center) interiorSamples++; else exteriorSamples++;
                        if (ColorDistance(pixels[index], center ? middle : background[index]) > .02f) badSamples++;
                    }
                Check(interiorSamples > 500 && exteriorSamples > 100 && badSamples == 0,
                    source.name + " has continuous single-layer opacity with no darkening outside its shape; interior="
                        + interiorSamples + "; exterior=" + exteriorSamples + "; mismatches=" + badSamples);
                File.WriteAllBytes(Path.Combine(Captures, "Frame-Backing-" + (vertical ? "Vertical" : "Horizontal") + ".png"), capture.EncodeToPNG());
                captures++;
            }
            finally
            {
                RenderTexture.active = oldActive;
                UnityEngine.Object.DestroyImmediate(root);
                if (capture != null) UnityEngine.Object.DestroyImmediate(capture);
                if (target != null) { target.Release(); UnityEngine.Object.DestroyImmediate(target); }
            }
        }
    }

    static float ColorDistance(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));

    static void ValidatePanelBacking(UIFramedPanel frame, string page)
    {
        if (frame.GetComponent<UtilityPanelArt>() is UtilityPanelArt utility)
        {
            var backing = utility.GetComponentsInChildren<LoadingScreenRoundedGraphic>().Single(g => g.name == "Opaque utility backing");
            Check(backing.color.a == 1 && !backing.raycastTarget, page + " has a complete opaque Art Deco backing");
            Check(!frame.GetComponentsInChildren<Image>().Any(g => g.isActiveAndEnabled && g.sprite != null && g.sprite.name.StartsWith("Steampunk_UI_", StringComparison.Ordinal)),
                page + " contains no enabled legacy frame artwork");
            return;
        }
        var fill = frame.GetComponentInChildren<UIFrameFillGraphic>();
        Check(fill != null && fill.Source == frame.Artwork && !fill.raycastTarget,
            page + " keeps the backing matched to its frame without intercepting clicks: " + frame.name);
        if (!UILayoutSettings.Current.matchFrameBackingToArtwork) return;
        Check(fill.HasMatchedInterior, page + " uses the complete contoured interior backing: " + frame.name);
        var fillCorners = new Vector3[4]; var artCorners = new Vector3[4];
        fill.rectTransform.GetWorldCorners(fillCorners);
        frame.GetComponentsInChildren<Image>().Single(image => image.name == "Panel artwork").rectTransform.GetWorldCorners(artCorners);
        Check(fillCorners.Zip(artCorners, Vector3.Distance).All(distance => distance < .01f),
            page + " aligns backing geometry with the entire frame instead of an inset rectangle: " + frame.name);
    }

    static void ValidateScrollInput(ScrollRect scroll, bool overflowExpected, string report)
    {
        UIOverflowScroll.Attach(scroll).Refresh(); Canvas.ForceUpdateCanvases();
        Check(scroll.content != null && scroll.viewport != null, report + " retains a real content viewport");
        float overflow = scroll.content.rect.height - scroll.viewport.rect.height;
        Check(overflowExpected ? overflow > 2f : overflow <= 1f,
            report + (overflowExpected ? " has genuinely overflowing content" : " contains no artificial blank overflow")
                + "; content=" + scroll.content.rect.height + "; viewport=" + scroll.viewport.rect.height);
        Check(scroll.vertical == overflowExpected, report + " only enables vertical scrolling when its content needs it");
        if (scroll.verticalScrollbar != null)
            Check(scroll.verticalScrollbar.gameObject.activeInHierarchy == overflowExpected,
                report + " only shows its scrollbar when its content needs it");
        scroll.verticalNormalizedPosition = 1; scroll.StopMovement();
        Vector2 start = scroll.content.anchoredPosition;
        Vector2 point = RectTransformUtility.WorldToScreenPoint(CurrentCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : CurrentCanvas.worldCamera,
            scroll.viewport.TransformPoint(scroll.viewport.rect.center));
        var wheel = new PointerEventData(EventSystem.current) { position = point, scrollDelta = new Vector2(0, -3f) };
        ExecuteEvents.Execute(scroll.gameObject, wheel, ExecuteEvents.scrollHandler);
        Check(overflowExpected ? Vector2.Distance(scroll.content.anchoredPosition, start) > 1f
                : Vector2.Distance(scroll.content.anchoredPosition, start) < .01f,
            report + (overflowExpected ? " responds to a real scroll-wheel event" : " ignores scroll-wheel input while all content fits"));
        scroll.verticalNormalizedPosition = 1; scroll.StopMovement(); start = scroll.content.anchoredPosition;
        var drag = new PointerEventData(EventSystem.current) { position = point, pressPosition = point,
            button = PointerEventData.InputButton.Left };
        ExecuteEvents.Execute(scroll.gameObject, drag, ExecuteEvents.initializePotentialDrag);
        ExecuteEvents.Execute(scroll.gameObject, drag, ExecuteEvents.beginDragHandler);
        drag.position = point + Vector2.up * 80; drag.delta = Vector2.up * 80;
        ExecuteEvents.Execute(scroll.gameObject, drag, ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(scroll.gameObject, drag, ExecuteEvents.endDragHandler);
        Check(overflowExpected ? Vector2.Distance(scroll.content.anchoredPosition, start) > 1f
                : Vector2.Distance(scroll.content.anchoredPosition, start) < .01f,
            report + (overflowExpected ? " responds to a real drag event" : " does not drag when all content fits"));
        scroll.verticalNormalizedPosition = 1; scroll.StopMovement();
    }

    static bool SameColor(Color a, Color b) => Mathf.Abs(a.r - b.r) < .005f && Mathf.Abs(a.g - b.g) < .005f
        && Mathf.Abs(a.b - b.b) < .005f && Mathf.Abs(a.a - b.a) < .005f;

    static Text DesignerText(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>(); text.font = UITheme.BodyFont; text.fontSize = 18;
        text.text = name; text.color = color; text.raycastTarget = false;
        text.rectTransform.sizeDelta = new Vector2(350, 50);
        UIThemeElement.Mark(go, UIThemeRole.Text);
        return text;
    }

    static void ApplyDesignerChanges(Canvas canvas)
    {
        UIThemeApplicator.ApplyAll(canvas); Canvas.ForceUpdateCanvases();
        RefreshResponsiveInspectors(); UIThemeApplicator.ApplyAll(canvas); Canvas.ForceUpdateCanvases();
    }

    static Type DesignerEditorType(string name)
    {
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(name, false)).FirstOrDefault(candidate => candidate != null);
        Check(type != null, "The designer authoring command is available: " + name);
        return type;
    }

    static object DesignerCommand(Type owner, string method, params object[] arguments)
    {
        var command = owner.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Check(command != null, "The designer authoring operation is available: " + method);
        return command.Invoke(null, arguments);
    }

    static T DesignerAssetReadback<T>(string sourcePath, string readbackPath) where T : UnityEngine.Object
    {
        if (AssetDatabase.LoadMainAssetAtPath(readbackPath) != null) AssetDatabase.DeleteAsset(readbackPath);
        File.WriteAllBytes(readbackPath, File.ReadAllBytes(sourcePath));
        AssetDatabase.ImportAsset(readbackPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        var loaded = AssetDatabase.LoadAssetAtPath<T>(readbackPath);
        Check(loaded != null, "The saved designer asset is readable from a fresh disk copy: " + typeof(T).Name);
        return loaded;
    }

    static IEnumerator ValidateDesignerControls(BuildModeController controller, BuildingInspection inspector, ParkBuildingRecord kiosk)
    {
        var canvas = CurrentCanvas; var theme = UITheme.Current; var layout = UILayoutSettings.Current;
        Check(theme != null && layout != null && AssetDatabase.GetAssetPath(layout) == "Assets/Mythologicum/UI/Resources/ExhibitionLayout.asset",
            "Designer layout settings load from the persistent project asset rather than a temporary runtime default");
        Check(Path.GetFullPath(Directory.GetCurrentDirectory()).EndsWith(Path.Combine("LocalCache", "SaveValidation"), StringComparison.OrdinalIgnoreCase),
            "Designer asset-writing checks run only inside the disposable validation project");
        string originalTheme = EditorJsonUtility.ToJson(theme), originalLayout = EditorJsonUtility.ToJson(layout);
        string themeAssetPath = AssetDatabase.GetAssetPath(theme), layoutAssetPath = AssetDatabase.GetAssetPath(layout);
        byte[] originalThemeBytes = File.ReadAllBytes(themeAssetPath), originalLayoutBytes = File.ReadAllBytes(layoutAssetPath);
        var originalSelection = Selection.activeObject;
        bool designerSettingsOpen = false;
        var fixtures = new GameObject("Designer configuration fixtures", typeof(RectTransform));
        fixtures.transform.SetParent(canvas.transform, false);
        var warning = DesignerText(fixtures.transform, "Designer warning", new Color(.95f, .1f, .1f));
        inspector.SetInspecting(true); inspector.Select(kiosk);
        var panel = Field<GameObject>(inspector, "panel"); var frame = panel.GetComponent<UIFramedPanel>();
        var accounts = inspector.PriceText;
        var unrelated = DesignerText(fixtures.transform, accounts.name, Color.white);
        var apply = inspector.PriceIncreaseButton;
        var applyText = apply.GetComponentInChildren<Text>(); var price = inspector.ChoiceRows.First().ValueText;
        string accountsName = accounts.name, priceIncreaseName = apply.name;
        var funds = GameObject.Find("Park status").GetComponentsInChildren<Text>().Single(text => text.name == "Park funds");
        bool originalInteractable = apply.interactable;
        float originalPrice = kiosk.Price;
        bool originalDeveloperMode = DeveloperMode.Enabled;
        var accountsStyle = accounts.GetComponent<UIThemeElement>();
        const string savedThemePath = "Assets/Editor/DesignerValidationTheme.asset";
        const string textReadbackPath = "Assets/Editor/DesignerAuthoringThemeReadback.asset";
        const string layoutReadbackPath = "Assets/Editor/DesignerAuthoringLayoutReadback.asset";
        UITheme savedTheme = null;
        try
        {
            ApplyDesignerChanges(canvas);
            var alternativeFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Mythologicum/UI/Fonts/Arvo.ttf");
            Check(alternativeFont != null, "A retained project font is available for the live designer preview");
            Color bodyColor = new Color(.24f, .82f, .58f), buttonColor = new Color(.51f, .78f, .98f);
            Color inputColor = new Color(.97f, .86f, .35f), hudColor = new Color(.76f, .85f, 1f);
            theme.bodyText.font = alternativeFont; theme.bodyText.overrideColor = true; theme.bodyText.color = bodyColor;
            theme.bodyText.fitMode = UITextFitMode.FixedSize;
            var serializedTheme = new SerializedObject(theme);
            var bodySize = serializedTheme.FindProperty("bodyText")?.FindPropertyRelative("fontSize");
            Check(bodySize != null, "Body font size is a serialized Inspector control");
            bodySize.intValue = 20; serializedTheme.ApplyModifiedPropertiesWithoutUndo();
            theme.buttonText.fontSize = 19; theme.buttonText.fitMode = UITextFitMode.FixedSize;
            theme.buttonText.overrideColor = true; theme.buttonText.color = buttonColor;
            theme.inputText.fontSize = 21; theme.inputText.fitMode = UITextFitMode.FixedSize;
            theme.inputText.overrideColor = true; theme.inputText.color = inputColor;
            theme.hudText.fontSize = 31; theme.hudText.fitMode = UITextFitMode.FixedSize;
            theme.hudText.overrideColor = true; theme.hudText.color = hudColor;
            theme.textShadows = true; theme.shadowColor = new Color(.12f, .04f, .2f, .7f); theme.shadowOffset = new Vector2(2, -2);
            theme.frameTint = new Color(.87f, .93f, 1f);
            theme.panelLiningColor = new Color(.12f, .08f, .035f, .9f);
            theme.iconTint = new Color(.83f, .94f, 1f);
            yield return null; ApplyDesignerChanges(canvas);
            Check(accounts.font == alternativeFont && accounts.fontSize == 20 && SameColor(accounts.color, bodyColor),
                "Editing the theme updates the real building price label's font, size and colour while the screen is open");
            Check(applyText.fontSize == 19 && SameColor(applyText.color, buttonColor),
                "Button captions use their independently editable size and colour profile");
            Check(price.fontSize == 20 && SameColor(price.color, bodyColor),
                "The selected amenity option uses the editable body text profile without introducing an input field");
            Check(funds.fontSize == 31 && SameColor(funds.color, hudColor),
                "The funds HUD responds to its separate editable typography profile");
            var shadow = accounts.GetComponent<Shadow>();
            Check(shadow != null && shadow.enabled && SameColor(shadow.effectColor, theme.shadowColor)
                && shadow.effectDistance == theme.shadowOffset, "Text shadow colour and offset are live theme controls");
            Check(SameColor(panel.GetComponentsInChildren<Image>().Single(image => image.name == "Panel artwork").color, theme.frameTint)
                && SameColor(panel.GetComponentsInChildren<Graphic>().Single(image => image.name == "Panel lining").color, theme.panelLiningColor),
                "Panel artwork tint and backing colour update through the shared appearance asset");
            var dockIcon = FindButton(Field<ConstructionPalette>(controller, "palette").Root.transform, "Building").GetComponent<UIIcon>();
            dockIcon.Refresh();
            Check(SameColor(dockIcon.IconImage.color, theme.iconTint), "The icon tint responds to the shared appearance asset");
            for (int repeat = 0; repeat < 3; repeat++) UIThemeApplicator.ApplyAll(canvas);
            Check(accounts.fontSize == 20, "Repeated theme refreshes do not compound font-size adjustments");
            theme.buttonHover = theme.buttonPressed;
            var buttonPointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(apply.gameObject, buttonPointer, ExecuteEvents.pointerEnterHandler);
            for (int repeat = 0; repeat < 3; repeat++) UIThemeApplicator.ApplyAll(canvas);
            Check(apply.GetComponent<Image>().sprite == theme.buttonHover,
                "A designer's hover artwork survives repeated shared-theme refreshes");
            ExecuteEvents.Execute(apply.gameObject, buttonPointer, ExecuteEvents.pointerExitHandler);
            theme.globalTextScale = 1.25f;
            yield return null; ApplyDesignerChanges(canvas);
            Check(accounts.fontSize == 25 && price.fontSize == 25 && funds.fontSize == 39,
                "Global text scaling applies predictably across selected-price, amenity-option and HUD labels");
            theme.globalTextScale = 1f;
            yield return null; ApplyDesignerChanges(canvas);
            theme.bodyText.fontSize = 36;
            yield return null; ApplyDesignerChanges(canvas);
            DeveloperMode.SetEnabled(true); inspector.ShowDeveloperDetails(true); ApplyDesignerChanges(canvas);
            Check(inspector.DeveloperDetailsText.fontSize == 36 && inspector.DetailsPageCount > 1,
                "Larger designer text reflows the technical report into explicit pages at its configured size");
            Check(panel.GetComponentsInChildren<ScrollRect>(true).Length == 0,
                "Intentionally large developer text never turns a building panel into a scrolling text field");
            theme.bodyText.fontSize = 20;
            yield return null; ApplyDesignerChanges(canvas);
            inspector.ShowDeveloperDetails(false); DeveloperMode.SetEnabled(originalDeveloperMode); ApplyDesignerChanges(canvas);
            Check(inspector.ProfitText.gameObject.activeInHierarchy && panel.GetComponentsInChildren<ScrollRect>(true).Length == 0,
                "Restoring normal designer text returns to the compact profit-and-customization layout");

            Color individualColor = new Color(.72f, .46f, .95f);
            theme.textOverrides = (theme.textOverrides ?? Array.Empty<UITextOverride>()).Concat(new[]
            {
                new UITextOverride { elementNameOrPath = accountsName, screenName = "Building information",
                    appearance = new UITextAppearance { fontSize = 23, fitMode = UITextFitMode.FixedSize,
                        overrideColor = true, color = individualColor } }
            }).ToArray();
            yield return null; ApplyDesignerChanges(canvas);
            Check(accounts.fontSize == 23 && SameColor(accounts.color, individualColor),
                "A persistent named text exception changes the intended inspector label");
            Check(unrelated.fontSize == 20 && SameColor(unrelated.color, bodyColor),
                "A screen-scoped text exception leaves an identically named label on another screen unchanged");
            accountsStyle.LocalAppearance = new UITextAppearance { fontSize = 25, fitMode = UITextFitMode.FixedSize,
                overrideColor = true, color = new Color(.9f, .6f, .45f), overrideAlignment = true, alignment = TextAnchor.MiddleCenter };
            accountsStyle.LocalAppearanceEnabled = true;
            yield return null; ApplyDesignerChanges(canvas);
            Check(accounts.fontSize == 25 && accounts.alignment == TextAnchor.MiddleCenter
                && SameColor(accounts.color, accountsStyle.LocalAppearance.color),
                "An authored element's local appearance can override the shared profile without editing code");
            accountsStyle.LocalAppearanceEnabled = false;
            theme.bodyText.overrideColor = false; theme.buttonText.overrideColor = false;
            theme.dangerColor = new Color(.93f, .43f, .17f); theme.mutedColor = new Color(.46f, .56f, .66f);
            theme.buttonDisabledTint = new Color(.28f, .38f, .45f, .65f);
            kiosk.SetPrice(AmenityCustomizationDefinition.Current.Profile(BuildingKind.Kiosk).maxPrice); inspector.Refresh();
            theme.buttonDisabled = theme.buttonPressed;
            theme.textShadows = false;
            yield return null; ApplyDesignerChanges(canvas);
            Check(SameColor(warning.color, theme.dangerColor), "Warnings use the editable warning colour after typography changes");
            Check(SameColor(applyText.color, theme.mutedColor) && SameColor(apply.GetComponent<Image>().color, theme.buttonDisabledTint),
                "Disabled controls retain the editable disabled text and surface colours");
            Check(apply.GetComponent<Image>().sprite == theme.buttonDisabled,
                "A designer's disabled artwork remains applied while a control is unavailable");
            Check(!accounts.GetComponent<Shadow>().enabled, "Text shadows can be switched off through the theme asset");
            theme.textOutlines = true; theme.outlineColor = new Color(.15f,.1f,.3f,1); theme.outlineOffset = new Vector2(2,-1);
            ApplyDesignerChanges(canvas);
            var textOutline = accounts.GetComponent<Outline>();
            Check(textOutline != null && textOutline.enabled && SameColor(textOutline.effectColor, theme.outlineColor)
                && textOutline.effectDistance == theme.outlineOffset, "Enabling outlines adds the configured effect to ordinary labels");
            theme.textOutlines = false; ApplyDesignerChanges(canvas);
            Check(!textOutline.enabled, "Ordinary text outlines can be disabled again without changing HUD outlines");

            EditorJsonUtility.FromJsonOverwrite(originalTheme, theme); kiosk.SetPrice(originalPrice); inspector.Refresh();
            yield return null; ApplyDesignerChanges(canvas);
            var settings = SettingsPresentation.Open(canvas); designerSettingsOpen = true;
            settings.ScrollTo("Window mode");
            var display = settings.GetComponentsInChildren<Dropdown>().Single(dropdown => dropdown.name == "Window mode");
            int authoredOptionSize = display.itemText.fontSize;
            theme.globalTextScale = 1.1f; theme.inputText.fontSize = 20; theme.inputText.fitMode = UITextFitMode.FixedSize;
            yield return null; ApplyDesignerChanges(canvas);
            display.Show(); yield return null; ApplyDesignerChanges(canvas);
            var optionLabels = GameObject.Find("Dropdown List").GetComponentsInChildren<Text>()
                .Where(text => text.GetComponentInParent<Toggle>() != null).ToArray();
            Check(optionLabels.Length == display.options.Count && optionLabels.All(text => text.fontSize == settings.Definition.dropdownFontSize
                && text.font == settings.Definition.bodyFont),
                "Opened Art Deco options retain their own editable font and row size under global maintenance");
            display.Hide(); yield return null;
            theme.inputText.fontSize = 0; theme.inputText.sizeScale = 1.1f;
            ApplyDesignerChanges(canvas); display.Show(); yield return null; ApplyDesignerChanges(canvas);
            optionLabels = GameObject.Find("Dropdown List").GetComponentsInChildren<Text>()
                .Where(text => text.GetComponentInParent<Toggle>() != null).ToArray();
            Check(optionLabels.All(text => text.fontSize == authoredOptionSize && text.font == settings.Definition.bodyFont),
                "Cloned Art Deco choices preserve options typography when the park theme changes; expected "
                    + authoredOptionSize + "; actual " + string.Join(",", optionLabels.Select(text => text.fontSize)));
            display.Hide(); settings.Cancel(); designerSettingsOpen = false;
            EditorJsonUtility.FromJsonOverwrite(originalTheme, theme);
            yield return null; ApplyDesignerChanges(canvas);
            var panelSettings = layout.Panel("Building information");
            Check(panelSettings != null, "Building inspector geometry has a named entry in the editable layout asset");
            var rect = (RectTransform)panel.transform; Vector2 authoredPosition = rect.anchoredPosition;
            panelSettings.preferredWidth = 420f; panelSettings.overridePosition = true;
            panelSettings.position = authoredPosition + new Vector2(-12, -10);
            yield return null; ApplyDesignerChanges(canvas);
            Check(Near(rect.rect.width, 420f) && Vector2.Distance(rect.anchoredPosition, panelSettings.position) < .1f,
                "Changing panel width and position in the layout asset updates the open inspector");
            ValidateInfoFrame(panel, false);
            float bodyWidth = frame.Content.rect.width;
            var insets = layout.horizontalBodyInsets; insets.left += .03f; layout.horizontalBodyInsets = insets;
            yield return null; ApplyDesignerChanges(canvas);
            Check(frame.Content.rect.width < bodyWidth - 10f,
                "Frame safe-area settings adjust the actual content area without reshaping the artwork");
            layout.elementOverrides = (layout.elementOverrides ?? Array.Empty<UIElementLayoutOverride>()).Concat(new[]
            {
                new UIElementLayoutOverride { elementNameOrPath = priceIncreaseName, screenName = "Building information",
                    overridePosition = true, position = new Vector2(100, -3), overrideSize = true, size = new Vector2(110, 32) }
            }).ToArray();
            yield return null; ApplyDesignerChanges(canvas);
            var applyRect = (RectTransform)apply.transform;
            Check(Vector2.Distance(applyRect.anchoredPosition, new Vector2(100, -3)) < .1f
                && Vector2.Distance(applyRect.rect.size, new Vector2(110, 32)) < .1f,
                "A persistent element geometry exception overrides a generated control's position and dimensions");
            var palette = Field<ConstructionPalette>(controller, "palette");
            layout.toolbarIconSize = 72f; layout.buildingIconPosition += new Vector2(5, 6);
            palette.Refresh(true);
            yield return null; ApplyDesignerChanges(canvas);
            var buildingIcon = (RectTransform)FindButton(palette.Root.transform, "Building").transform;
            Check(Vector2.Distance(buildingIcon.sizeDelta, new Vector2(72, 72)) < .1f
                && Vector2.Distance(buildingIcon.anchoredPosition, layout.buildingIconPosition) < .1f,
                "The icon dock's size and curved positions are controlled by the layout asset");

            var designerWindow = DesignerEditorType("Mythologicum.Editor.UIDesignerWindow");
            Selection.activeGameObject = accounts.gameObject;
            string textPath = (string)DesignerCommand(designerWindow, "ElementPath", accounts.transform);
            var savedAppearance = new UITextAppearance { font = alternativeFont, fontSize = 22, fitMode = UITextFitMode.FixedSize,
                overrideColor = true, color = new Color(.58f, .81f, .94f) };
            DesignerCommand(designerWindow, "SaveText", theme, textPath, savedAppearance);
            yield return null; ApplyDesignerChanges(canvas);
            Check(accounts.fontSize == 22 && accounts.font == alternativeFont && SameColor(accounts.color, savedAppearance.color),
                "The Designer Tools text-save command updates the actual selected label");
            var themeReadback = DesignerAssetReadback<UITheme>(themeAssetPath, textReadbackPath);
            Check(AssetDatabase.IsOpenForEdit(theme) && themeReadback.textOverrides.Any(entry => entry != null
                && entry.elementNameOrPath == textPath && entry.appearance != null && entry.appearance.fontSize == 22
                && entry.appearance.font == alternativeFont && SameColor(entry.appearance.color, savedAppearance.color)),
                "The Designer Tools text exception is written to the editable theme asset on disk");
            Selection.activeGameObject = apply.gameObject;
            string geometryPath = (string)DesignerCommand(designerWindow, "ElementPath", apply.transform);
            applyRect.anchoredPosition = new Vector2(120, -4);
            applyRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 128);
            applyRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 34);
            DesignerCommand(designerWindow, "SaveGeometry", applyRect, geometryPath);
            applyRect.anchoredPosition = new Vector2(-30, -20);
            applyRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 80);
            yield return null; ApplyDesignerChanges(canvas);
            Check(Vector2.Distance(applyRect.anchoredPosition, new Vector2(120, -4)) < .1f
                && Vector2.Distance(applyRect.rect.size, new Vector2(128, 34)) < .1f,
                "The Designer Tools geometry-save command persists after a generated control is laid out again");
            var layoutReadback = DesignerAssetReadback<UILayoutSettings>(layoutAssetPath, layoutReadbackPath);
            Check(AssetDatabase.IsOpenForEdit(layout) && layoutReadback.elementOverrides.Any(entry => entry != null
                && entry.elementNameOrPath == geometryPath && entry.overridePosition && entry.overrideSize
                && Vector2.Distance(entry.position, new Vector2(120, -4)) < .1f
                && Vector2.Distance(entry.size, new Vector2(128, 34)) < .1f),
                "The selected control's saved dimensions are serialized in the layout asset on disk");
            theme.bodyFont = alternativeFont; theme.textColor = new Color(.72f, .84f, .91f);
            theme.bodyText.fontSize = 19;
            theme.sliderFill = null;
            var savedBodyColor = theme.textColor;
            DesignerCommand(DesignerEditorType("Mythologicum.Editor.SteampunkArtSetup"), "Apply");
            Check(theme.sliderFill != null && theme.bodyFont == alternativeFont && SameColor(theme.textColor, savedBodyColor)
                && theme.bodyText.fontSize == 19 && theme.textOverrides.Any(entry => entry.elementNameOrPath == textPath),
                "Repairing a missing UI reference preserves the designer's font, palette, typography and saved exceptions");
            Check(AssetDatabase.GetAssetPath(theme.sliderFill).StartsWith("Assets/Mythologicum/UI/", StringComparison.Ordinal),
                "The repair command restores missing control artwork from retained project assets");

            savedTheme = UnityEngine.Object.Instantiate(theme);
            savedTheme.bodyText = new UITextAppearance { font = alternativeFont, fontSize = 21, fitMode = UITextFitMode.FixedSize,
                overrideColor = true, color = individualColor };
            savedTheme.textOverrides = Array.Empty<UITextOverride>();
            if (AssetDatabase.LoadMainAssetAtPath(savedThemePath) != null) AssetDatabase.DeleteAsset(savedThemePath);
            AssetDatabase.CreateAsset(savedTheme, savedThemePath); EditorUtility.SetDirty(savedTheme); AssetDatabase.SaveAssetIfDirty(savedTheme);
            Resources.UnloadAsset(savedTheme); savedTheme = AssetDatabase.LoadAssetAtPath<UITheme>(savedThemePath);
            Check(savedTheme != null && savedTheme.bodyText.fontSize == 21 && savedTheme.bodyText.font == alternativeFont
                && SameColor(savedTheme.bodyText.color, individualColor),
                "A designer theme retains its font, size and colour after an actual asset save and reload");
            layout.activeTheme = savedTheme;
            yield return null; ApplyDesignerChanges(canvas);
            Check(UITheme.Current == savedTheme && accounts.fontSize == 21 && SameColor(accounts.color, individualColor),
                "Assigning another saved active theme switches the real open interface to that appearance");
        }
        finally
        {
            if (designerSettingsOpen) SettingsPresentation.CloseActive();
            inspector.ShowDeveloperDetails(false); DeveloperMode.SetEnabled(originalDeveloperMode);
            kiosk.SetPrice(originalPrice);
            accountsStyle.LocalAppearanceEnabled = false; accountsStyle.LocalAppearance = new UITextAppearance();
            apply.interactable = originalInteractable;
            EditorJsonUtility.FromJsonOverwrite(originalTheme, theme); EditorJsonUtility.FromJsonOverwrite(originalLayout, layout);
            EditorUtility.SetDirty(theme); AssetDatabase.SaveAssetIfDirty(theme);
            EditorUtility.SetDirty(layout); AssetDatabase.SaveAssetIfDirty(layout);
            File.WriteAllBytes(themeAssetPath, originalThemeBytes); File.WriteAllBytes(layoutAssetPath, originalLayoutBytes);
            AssetDatabase.ImportAsset(themeAssetPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(layoutAssetPath, ImportAssetOptions.ForceUpdate);
            Selection.activeObject = originalSelection;
            fixtures.SetActive(false); UnityEngine.Object.Destroy(fixtures);
            ApplyDesignerChanges(canvas); Field<ConstructionPalette>(controller, "palette").Refresh(true);
            if (AssetDatabase.LoadMainAssetAtPath(savedThemePath) != null) AssetDatabase.DeleteAsset(savedThemePath);
            if (AssetDatabase.LoadMainAssetAtPath(textReadbackPath) != null) AssetDatabase.DeleteAsset(textReadbackPath);
            if (AssetDatabase.LoadMainAssetAtPath(layoutReadbackPath) != null) AssetDatabase.DeleteAsset(layoutReadbackPath);
        }
        yield return null; ApplyDesignerChanges(canvas);
        Check(UITheme.Current == theme, "The designer checks restore the original active theme and preserve the artist's existing font choices");
        inspector.Select(null);
    }

    static void ValidateFrameworkEdgeCases(Canvas canvas)
    {
        var list = new GameObject("Exact-fit list validation", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ScrollRect));
        list.transform.SetParent(canvas.transform, false);
        var listRect = (RectTransform)list.transform;
        listRect.anchorMin = listRect.anchorMax = listRect.pivot = new Vector2(.5f, .5f);
        listRect.sizeDelta = new Vector2(240, 160);
        list.GetComponent<Image>().color = Color.clear; UIThemeElement.Mark(list, UIThemeRole.Ignore);
        var viewportObject = new GameObject("Viewport", typeof(RectTransform));
        viewportObject.transform.SetParent(list.transform, false);
        var viewport = (RectTransform)viewportObject.transform;
        viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
        viewport.offsetMin = viewport.offsetMax = Vector2.zero;
        var contentObject = new GameObject("Content", typeof(RectTransform));
        contentObject.transform.SetParent(viewport, false);
        var content = (RectTransform)contentObject.transform;
        content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(0, 1);
        content.sizeDelta = new Vector2(0, 160);
        var rows = new GameObject[6];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = new GameObject("32-pixel row " + i, typeof(RectTransform));
            rows[i].transform.SetParent(content, false);
            var row = (RectTransform)rows[i].transform;
            row.anchorMin = new Vector2(0, 1); row.anchorMax = Vector2.one; row.pivot = new Vector2(0, 1);
            row.anchoredPosition = new Vector2(0, -32 * i); row.sizeDelta = new Vector2(0, 32);
        }
        rows[5].SetActive(false);
        var scroll = list.GetComponent<ScrollRect>(); scroll.viewport = viewport; scroll.content = content;
        Canvas.ForceUpdateCanvases();
        ValidateScrollInput(scroll, false, "Five 32-pixel rows in an exactly 160-pixel viewport");
        Check(Near(content.rect.height, 160f, .05f), "An exactly fitting list does not acquire padding that invents overflow");
        ((RectTransform)rows[4].transform).sizeDelta = new Vector2(0, 33);
        var overflowState = UIOverflowScroll.Attach(scroll); overflowState.Refresh();
        Check(Near(content.rect.height, 161f, .05f) && overflowState.HasOverflow && scroll.vertical,
            "One extra pixel of real row content enables scrolling at the exact-fit boundary");
        ((RectTransform)rows[4].transform).sizeDelta = new Vector2(0, 32);
        ValidateScrollInput(scroll, false, "Exact-fit list after its extra pixel is removed");
        rows[5].SetActive(true);
        ValidateScrollInput(scroll, true, "A sixth real row in the 160-pixel viewport");
        rows[5].SetActive(false);
        ValidateScrollInput(scroll, false, "Exact-fit list after its extra row is removed");
        list.SetActive(false); UnityEngine.Object.Destroy(list);

        var corner = new GameObject("Corner frame validation", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        corner.transform.SetParent(canvas.transform, false);
        var cornerRect = (RectTransform)corner.transform;
        cornerRect.anchorMin = cornerRect.anchorMax = cornerRect.pivot = Vector2.zero;
        cornerRect.anchoredPosition = new Vector2(24, 210);
        UIFramedPanel.Attach(corner, true, 500);
        Capture("Native-Frame-Corner-600", corner, 1000, 600);
        corner.SetActive(false); UnityEngine.Object.Destroy(corner);
    }

    static IEnumerator ValidateCameraFollow(BuildModeController controller, CreatureAgent animal,
        VisitorAgent guest, ParkBuildingRecord building)
    {
        var camera = controller.GetComponent<IsometricCameraController>();
        Vector3 originalFocus = camera.SavedFocus;
        float originalYaw = camera.SavedYaw, originalZoom = camera.SavedZoom;
        var toolType = Field<object>(controller, "tool").GetType();
        Invoke(controller, "SelectTool", Enum.Parse(toolType, "None"));
        camera.RestorePose(originalFocus, originalYaw, 18f);
        camera.enabled = true;
        Check((bool)Invoke(controller, "TryInspectObject", animal.GetComponent<Collider>()),
            "Click routing recognizes a creature's actual collider");
        Check(camera.IsFollowing && camera.FollowingTarget == animal.transform,
            "Selecting a living creature attaches the camera to that creature");
        for (int i = 0; i < 8; i++) yield return null;
        Check(camera.SavedZoom < 18f - 1f, "Selecting a small creature smoothly zooms in from the overview");
        var animalViewport = CurrentCamera.WorldToViewportPoint(animal.GetComponent<Collider>().bounds.center);
        var creatureInfo = Field<CreatureInspection>(controller, "creatureInspection");
        float creatureViewportX = animalViewport.x;
        Check(animalViewport.z > 0 && animalViewport.x > .05f
            && animalViewport.x < InspectorLeft(Field<GameObject>(creatureInfo, "panel")) - .02f
            && animalViewport.y > .05f && animalViewport.y < .95f,
            "The selected creature is framed in the visible park area beside its vertical information panel");
        Check(Field<GameObject>(creatureInfo, "panel").activeSelf,
            "Camera focus preserves the selected creature's information panel");
        Capture("Camera-Follow-Creature", Field<GameObject>(creatureInfo, "panel"), 1280, 720);
        Vector3 oldPosition = animal.transform.position, oldFocus = camera.SavedFocus;
        animal.transform.position += new Vector3(4f, 0f, 2f);
        Physics.SyncTransforms();
        for (int i = 0; i < 6; i++) yield return null;
        var movedViewport = CurrentCamera.WorldToViewportPoint(animal.GetComponent<Collider>().bounds.center);
        Check(camera.IsFollowing && (camera.SavedFocus - oldFocus).sqrMagnitude > 9f
            && Near(movedViewport.x, creatureViewportX, .045f) && Near(movedViewport.y, animalViewport.y, .08f),
            "The attached camera follows the creature as it moves across the park; following=" + camera.IsFollowing
                + "; focus " + oldFocus + " -> " + camera.SavedFocus + "; viewport=" + movedViewport
                + "; expected x=" + creatureViewportX + "; original viewport=" + animalViewport
                + "; actor=" + animal.transform.position + "; collider=" + animal.GetComponent<Collider>().bounds.center);
        animal.transform.position = oldPosition;
        Physics.SyncTransforms();
        Check((bool)Invoke(controller, "TryInspectObject", guest.Actor.GetComponent<Collider>())
            && camera.FollowingTarget == guest.Actor.transform,
            "Selecting a visitor switches camera attachment to that visitor");
        float visitorZoom = (float)Invoke(camera, "SelectionZoom");
        var worker = controller.Personnel.Staff.First();
        Check((bool)Invoke(controller, "TryInspectObject", worker.Actor.GetComponent<Collider>())
            && camera.FollowingTarget == worker.Actor.transform,
            "Selecting a staff member follows the person rather than their workplace");
        var staffInfo = Field<StaffInspection>(controller, "staffInspection");
        Check(staffInfo.Selected == worker && staffInfo.PanelRect.gameObject.activeSelf
            && staffInfo.PanelRect.GetComponent<CreaturePopupPresentation>() != null
            && !Field<GameObject>(Field<BuildingInspection>(controller, "buildingInspection"), "panel").activeSelf,
            "Selecting staff opens that employee's own vertical panel rather than their workplace inspector");
        var selection = UnityEngine.Object.FindObjectsByType<BuildingSelection>(FindObjectsSortMode.None)
            .Single(candidate => candidate.Record == building);
        Check((bool)Invoke(controller, "TryInspectObject", selection.GetComponent<Collider>())
            && camera.FollowingTarget == selection.transform,
            "Selecting a building moves camera attachment to that building");
        for (int i = 0; i < 6; i++) yield return null;
        var viewport = CurrentCamera.WorldToViewportPoint(selection.GetComponent<Collider>().bounds.center);
        var buildingPanel = Field<GameObject>(Field<BuildingInspection>(controller, "buildingInspection"), "panel");
        float buildingTop = InspectorTop(buildingPanel);
        Check(viewport.z > 0 && Near(viewport.x, .5f, .08f) && viewport.y > buildingTop + .02f && viewport.y < .98f,
            "The focused building remains visibly framed above its horizontal amenity panel");
        ValidateBuildingSelectionBounds(selection.GetComponent<Collider>().bounds, buildingPanel, visitorZoom);
        var previousKeyboard = Keyboard.current;
        var keyboard = InputSystem.AddDevice<Keyboard>("Camera follow validation keyboard");
        float oldTimeScale = Time.timeScale;
        try
        {
            Time.timeScale = 1;
            float oldYaw = camera.SavedYaw;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q)); InputSystem.Update();
            keyboard.MakeCurrent();
            // The batch editor has separate Editor and Player input-state buffers. Consume the
            // injected state in the same update before another loop swaps the active buffer.
            Invoke(camera, "Update");
            Check(camera.IsFollowing && !Near(camera.SavedYaw, oldYaw),
                "The player can rotate the view while it remains attached to a selected object; "
                    + CameraInputDiagnostic(camera, keyboard, controller, oldYaw));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState()); InputSystem.Update();
            for (int i = 0; i < 4; i++) yield return null;
            ValidateBuildingSelectionBounds(selection.GetComponent<Collider>().bounds, buildingPanel, visitorZoom);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W)); InputSystem.Update();
            keyboard.MakeCurrent(); Invoke(camera, "Update");
            Check(!camera.IsFollowing, "Manual WASD camera movement releases the selected-object attachment; "
                + CameraInputDiagnostic(camera, keyboard, controller, camera.SavedYaw));
        }
        finally
        {
            Time.timeScale = oldTimeScale; InputSystem.RemoveDevice(keyboard);
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
        }
        Invoke(controller, "TryInspectObject", animal.GetComponent<Collider>());
        Invoke(controller, "SelectTool", Enum.Parse(toolType, "Demolish"));
        Check(!camera.IsFollowing, "Starting a construction tool releases the selected-object camera");
        Invoke(controller, "SelectTool", Enum.Parse(toolType, "None"));
        Invoke(controller, "TryInspectObject", animal.GetComponent<Collider>());
        Check(controller.CloseManagementWindow() && !camera.IsFollowing && !GameSaveMenu.IsOpen
            && !Field<GameObject>(creatureInfo, "panel").activeSelf,
            "The Escape close route releases the selected creature and inspector before opening Pause");
        Invoke(controller, "TryInspectObject", animal.GetComponent<Collider>());
        typeof(CreatureAgent).GetProperty("Alive").SetValue(animal, false);
        yield return null;
        Check(!camera.IsFollowing, "The camera releases a selected creature as soon as it dies");
        typeof(CreatureAgent).GetProperty("Alive").SetValue(animal, true);
        var disposable = new GameObject("Camera follow validation target");
        camera.Follow(disposable.transform, new Bounds(disposable.transform.position, Vector3.one));
        UnityEngine.Object.Destroy(disposable);
        yield return null;
        Check(!camera.IsFollowing, "Destroying a selected object safely clears the camera attachment");
        camera.Follow(animal.transform, new Bounds(animal.transform.position, Vector3.one));
        camera.FocusOn(originalFocus);
        Check(!camera.IsFollowing, "A location focus command releases object follow");
        camera.Follow(animal.transform, new Bounds(animal.transform.position, Vector3.one));
        camera.RestorePose(originalFocus, originalYaw, originalZoom);
        Check(!camera.IsFollowing && Near(camera.SavedZoom, originalZoom),
            "Restoring a saved camera pose releases follow and restores its saved zoom");
        camera.enabled = false;
        Field<BuildingInspection>(controller, "buildingInspection").Select(null);
        Field<VisitorPresentation>(controller, "visitorPresentation").Select(null);
        staffInfo.Select(null);
        creatureInfo.Select(null);
    }

    static float InspectorLeft(GameObject panel)
    {
        var corners = new Vector3[4]; ((RectTransform)panel.transform).GetWorldCorners(corners);
        Camera input = CurrentCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : CurrentCanvas.worldCamera;
        return RectTransformUtility.WorldToScreenPoint(input, corners[0]).x / Screen.width;
    }

    static float InspectorTop(GameObject panel)
    {
        var corners = new Vector3[4]; ((RectTransform)panel.transform).GetWorldCorners(corners);
        Camera input = CurrentCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : CurrentCanvas.worldCamera;
        return RectTransformUtility.WorldToScreenPoint(input, corners[2]).y / Screen.height;
    }

    static void ValidateBuildingSelectionBounds(Bounds bounds, GameObject panel, float visitorZoom)
    {
        float top = InspectorTop(panel);
        var viewport = CurrentCamera.WorldToViewportPoint(bounds.center);
        Check(viewport.z > 0 && viewport.x > 0 && viewport.x < 1 && viewport.y > top - .02f && viewport.y < 1,
            "The selected building's centre stays above its horizontal inspector");
        Check(Near((float)Invoke(CurrentCamera.GetComponent<IsometricCameraController>(), "SelectionZoom"), visitorZoom, .001f),
            "Building inspection and rotation retain the visitor's close zoom instead of fitting every model corner");
    }

    static string CameraInputDiagnostic(IsometricCameraController camera, Keyboard keyboard,
        BuildModeController controller, float oldYaw)
    {
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        var input = selected != null ? selected.GetComponent<InputField>() : null;
        return "following=" + camera.IsFollowing + "; yaw=" + oldYaw + " -> " + camera.SavedYaw
            + "; currentKeyboard=" + (Keyboard.current == keyboard) + "; Q=" + keyboard.qKey.isPressed
            + "; W=" + keyboard.wKey.isPressed + "; updateType=" + InputState.currentUpdateType
            + "; focusedInput=" + (input != null && input.isFocused) + "; selected=" + selected
            + "; pause=" + GameSaveMenu.IsOpen + "; settings=" + SettingsPresentation.IsOpen
            + "; management=" + controller.ManagementOpen + "; cameraEnabled=" + camera.enabled
            + "; delta=" + Time.unscaledDeltaTime;
    }

    static void ValidateMovementInstructions(GameObject settings)
    {
        var instructions = settings.GetComponentsInChildren<Text>().SingleOrDefault(text => text.name == "Movement keys");
        Check(instructions != null, "Movement instructions are available inside Settings");
        string keys = instructions.text.Replace(" ", "").ToLowerInvariant();
        Check(keys.Contains("wasd") && keys.Contains("arrow") && keys.Contains("q/e") && keys.Contains("mousewheel")
            && keys.Contains("esc"), "Settings explain movement, rotation, zoom and cancelling with the actual game controls");
        Check(instructions.preferredHeight <= instructions.rectTransform.rect.height + 2,
            "All movement instruction lines fit inside Settings; preferred " + instructions.preferredHeight
            + "; available " + instructions.rectTransform.rect.height);
        var notice = Field<Text>(settings.GetComponent<SettingsPresentation>(), "notice");
        Check(notice != null && notice.preferredHeight <= notice.rectTransform.rect.height + 2,
            "The complete settings preference notice fits beside the keyboard-shortcuts control; preferred "
            + notice.preferredHeight + "; available " + notice.rectTransform.rect.height);
    }

    static void ValidateCursor(bool exerciseLifecycle)
    {
        var cursors = UnityEngine.Object.FindObjectsByType<ExhibitionCursor>(FindObjectsSortMode.None);
        Check(cursors.Length == 1 && cursors[0].isActiveAndEnabled,
            "Exactly one active custom-cursor controller survives menu and park scene changes");
        var cursor = cursors[0];
        if (exerciseLifecycle)
        {
            cursor.enabled = false;
            Check(!ExhibitionCursor.IsApplied && ExhibitionCursor.CurrentTexture == null,
                "Disabling the custom cursor restores the system pointer");
            cursor.enabled = true;
        }
        cursor.ApplyThemeCursor();
        if (ExhibitionCursor.IsApplied)
            Check(ExhibitionCursor.CurrentTexture == UITheme.Current.cursorTexture
                && ExhibitionCursor.CurrentHotspot == UITheme.Current.cursorHotspot,
                "A focused game uses the configured cropped cursor and its click hotspot");
        else
            Check(!Application.isFocused && ExhibitionCursor.CurrentTexture == null,
                "An unfocused batch-mode game safely leaves the system pointer in control");
    }

    static void ValidateButtonIcon(Button button, UIIconKind kind, bool exerciseStates = false)
    {
        UIThemeApplicator.ApplyAll(CurrentCanvas);
        var icon = button.GetComponent<UIIcon>();
        Check(icon != null && icon.Kind == kind, "The " + button.name + " control has a meaningful " + kind + " icon");
        var set = UITheme.Current.Icon(kind);
        var image = icon.IconImage;
        Check(image != null && new[] { set.normal, set.highlighted, set.pressed, set.disabled }.Contains(image.overrideSprite),
            "The " + button.name + " control renders its assigned icon without a leftover button-frame override");
        Check(image != null && image.sprite != null && !image.raycastTarget && image.preserveAspect,
            "The " + button.name + " icon preserves its shape and does not block pointer input");
        var label = button.GetComponentsInChildren<Text>(true).FirstOrDefault(text => text.transform.parent == button.transform);
        if (icon.IconOnly)
        {
            Check(label == null || !label.isActiveAndEnabled,
                "The " + button.name + " HUD icon has no permanent text label");
            var backing = button.GetComponent<Image>();
            Check(backing != null && backing.color.a <= .01f && backing.raycastTarget,
                "The " + button.name + " standalone icon has an invisible input target without an extra box");
            Check(button.targetGraphic == image && image.rectTransform.rect.width >= 48 && image.rectTransform.rect.height >= 48,
                "The " + button.name + " standalone artwork fills a usable icon-sized target");
        }
        else
            Check(label != null && label.isActiveAndEnabled && label.rectTransform.offsetMin.x >= icon.LabelPadding - .5f,
                "The " + button.name + " menu label leaves room for its icon");
        if (!exerciseStates) return;
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        icon.OnPointerUp(pointer); icon.OnPointerExit(pointer); icon.OnDeselect(new BaseEventData(EventSystem.current)); icon.Refresh();
        bool wasEnabled = button.interactable;
        button.interactable = true; icon.Refresh();
        Check(image.sprite == set.normal, "The " + button.name + " icon uses its normal artwork at rest");
        icon.OnPointerEnter(pointer); icon.Refresh();
        Check(image.sprite == set.highlighted, "The " + button.name + " icon responds to hover with imported artwork");
        icon.OnPointerDown(pointer); icon.Refresh();
        Check(image.sprite == set.pressed, "The " + button.name + " icon responds to pressing with imported artwork");
        button.interactable = false; icon.Refresh();
        Check(image.sprite == set.disabled, "The " + button.name + " icon has readable disabled artwork");
        button.interactable = wasEnabled;
        icon.OnPointerUp(pointer); icon.OnPointerExit(pointer); icon.OnDeselect(new BaseEventData(EventSystem.current)); icon.Refresh();
        Check(image.sprite == (wasEnabled ? set.normal : set.disabled),
            "The " + button.name + " icon returns to the correct state after interaction");
    }

    static void ValidateParkStatus(BuildModeController controller, bool refresh)
    {
        var status = Field<ParkStatusPresentation>(controller, "parkStatus");
        Check(status != null, "The park owns a bare funds-and-stars presentation");
        if (refresh) status.Refresh();
        var root = GameObject.Find("Park status");
        Check(root != null && root.activeInHierarchy, "Current funds and stars are visible in the park view");
        var rect = (RectTransform)root.transform;
        Check(rect.anchorMin == new Vector2(0, 1) && rect.anchorMax == new Vector2(0, 1)
            && rect.rect.width <= 360 && rect.rect.height <= 130,
            "The bare funds-and-stars display stays compact in the upper-left corner");
        Check(root.GetComponentsInChildren<Image>(true).Length == 0,
            "The upper-left status has no backplate, border or decorative money icon");
        var labels = root.GetComponentsInChildren<Text>().Where(text => text.isActiveAndEnabled).ToArray();
        var funds = labels.Single(text => text.name == "Park funds");
        Check(labels.Length == 1 && funds.text == controller.Economy.Balance.ToString("$#,##0;-$#,##0;$0", CultureInfo.InvariantCulture),
            "The funds display shows only a dollar amount from the actual balance, without a label or numeric star counter");
        Check(funds.preferredHeight <= funds.rectTransform.rect.height + 2,
            "The plain dollar balance fits inside its visible row");
        var stars = root.GetComponentsInChildren<StarRatingGraphic>().Single();
        Check(Near(Field<float>(stars, "rating"), controller.Visitors.Reputation.Stars),
            "The five bare stars reflect the actual park rating");
        var fundsBounds = new Vector3[4]; var starBounds = new Vector3[4];
        funds.rectTransform.GetWorldCorners(fundsBounds); stars.rectTransform.GetWorldCorners(starBounds);
        Check(starBounds.Max(point => point.y) <= fundsBounds.Min(point => point.y) + 1,
            "The rating stars sit immediately beneath the dollar balance");
    }

    static void ValidateMailIcon(Canvas canvas, bool unread)
    {
        var letter = FindButton(canvas.transform, "Letters");
        var symbol = letter.GetComponent<UIIcon>();
        Check(symbol != null && symbol.IconOnly && symbol.Kind == (unread ? UIIconKind.MailUnread : UIIconKind.Mail),
            "Mail remains a standalone icon when its notification state changes");
        var icon = symbol.IconImage;
        Sprite expected = unread ? UITheme.Current.envelopeUnread : UITheme.Current.envelope;
        Check(icon.sprite == expected && !icon.raycastTarget && icon.preserveAspect,
            unread ? "A new unread letter switches Mail to the requested highlighted notification icon"
                : "Reading all letters returns Mail to the requested normal parchment icon");
        Check(letter.GetComponentsInChildren<EnvelopeGraphic>(true).Length == 0,
            "Mail uses the imported artwork instead of the old drawn envelope");
        ValidateButtonIcon(letter, unread ? UIIconKind.MailUnread : UIIconKind.Mail);
    }

    static void ValidateGameplayChrome(Canvas canvas, ConstructionPalette palette)
    {
        var topButtons = palette.Root.GetComponentsInChildren<Button>()
            .Where(button => button.transform.parent == palette.Root.transform).ToArray();
        Check(topButtons.Select(button => button.name).SequenceEqual(new[] { "Building", "Park Management", "Encyclopedia", "Pause" }),
            "The HUD preserves the four main menu actions");
        var arc = new[] { FindButton(palette.Root.transform, "Building"), FindButton(palette.Root.transform, "Park Management"),
            FindButton(palette.Root.transform, "Encyclopedia"), FindButton(canvas.transform, "Letters"), FindButton(palette.Root.transform, "Pause") };
        var canvasRect = (RectTransform)canvas.transform;
        var centers = arc.Select(button =>
        {
            var rect = (RectTransform)button.transform;
            return (Vector2)canvasRect.InverseTransformPoint(rect.TransformPoint(rect.rect.center)) - canvasRect.rect.min;
        }).ToArray();
        for (int i = 0; i < arc.Length; i++)
        {
            var symbol = arc[i].GetComponent<UIIcon>();
            Check(symbol != null && symbol.IconOnly, "The " + arc[i].name + " HUD action is a standalone icon");
            Check(!arc[i].GetComponentsInChildren<Text>().Any(text => text.transform.parent == arc[i].transform && text.isActiveAndEnabled),
                "The " + arc[i].name + " arc icon has no permanent text label");
            var rect = (RectTransform)arc[i].transform;
            Check(rect.rect.width >= 54 && rect.rect.width <= 88 && rect.rect.height >= 54 && rect.rect.height <= 88,
                "The " + arc[i].name + " icon has a clear compact hit area");
            Check(centers[i].x > 0 && centers[i].x < canvasRect.rect.width * .36f && centers[i].y > 0 && centers[i].y < 230,
                "The " + arc[i].name + " icon stays together with the lower-left HUD arc");
            if (i > 0) Check(centers[i].x > centers[i - 1].x + 50,
                "The HUD arc keeps adjacent icons separate and ordered");
        }
        Check(Mathf.Abs(centers[0].y - centers[1].y) <= 20 && centers[0].y > centers[4].y + 75
            && centers[2].y < centers[1].y && centers[3].y < centers[2].y && centers[4].y < centers[3].y,
            "The standalone icons form the requested descending lower-left curve");
        Check(!palette.IsOpen, "The Building categories start folded away");
        var visibleText = canvas.GetComponentsInChildren<Text>().Where(text => text.isActiveAndEnabled).ToArray();
        Check(!canvas.GetComponentsInChildren<Transform>().Any(item => item.gameObject.activeInHierarchy && item.name == "Park overview"),
            "The old top-left finance and visitor HUD is removed");
        Check(!visibleText.Any(text => text.text.IndexOf("WASD", StringComparison.OrdinalIgnoreCase) >= 0),
            "Movement instructions no longer cover the park view");
        Check(!visibleText.Any(text => text.text.Contains("Choose a construction category below")),
            "The generic construction-category prompt no longer covers the park view");
        Check(!visibleText.Any(text => text.text.Contains("Vegetation art:") || text.text.Contains("LUX ART STUDIOS")),
            "The vegetation credit is no longer displayed over the park view");
        var pauseButtons = canvas.GetComponentsInChildren<Button>().Where(button => button.gameObject.activeInHierarchy
            && button.GetComponentsInChildren<Text>().Any(text => text.text == "Pause")).ToArray();
        Check(pauseButtons.Length == 1 && pauseButtons[0].transform.parent == palette.Root.transform,
            "Pause is reachable only from its new bottom-toolbar position");
    }

    static void Capture(string name, GameObject focus, int width, int height)
    {
        var canvas = CurrentCanvas; var camera = CurrentCamera;
        UIThemeApplicator.ApplyAll(canvas); Canvas.ForceUpdateCanvases();
        Check(focus != null && focus.activeInHierarchy, "The " + name + " interface is visible");
        // Pointer input must use the production canvas mode and the real Game view.
        // The temporary render-target camera below exists only to export larger screenshots.
        var inputCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        ValidateVectorGraphics(canvas, name);
        foreach (var selectable in focus.GetComponentsInChildren<Selectable>())
            CheckClickable(selectable, inputCamera, Screen.width, Screen.height, name);
        var oldTarget = camera.targetTexture; var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera;
        var oldDistance = canvas.planeDistance; var oldActive = RenderTexture.active;
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); target.Create();
        Texture2D image = null;
        try
        {
            camera.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases(); RefreshResponsiveInspectors();
            UIThemeApplicator.ApplyAll(canvas); Canvas.ForceUpdateCanvases();
            // New dialogs can be created and captured within this same editor callback.
            // Populate CanvasRenderer absolute depths before asking GraphicRaycaster to sort them.
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            foreach (var frame in focus.GetComponentsInChildren<UIFramedPanel>()) ValidatePanelBacking(frame, name);
            foreach (var frameImage in focus.GetComponentsInChildren<Image>())
            {
                if (frameImage.sprite == null || !frameImage.isActiveAndEnabled) continue;
                string spriteName = frameImage.sprite.name;
                if (spriteName != "Steampunk_UI_Frames_1_2" && spriteName != "Steampunk_UI_Dialogue_2_0"
                    && spriteName != "Steampunk_UI_Dialogue_1_1") continue;
                ValidateFrameProportions(frameImage, name + " at " + width + "x" + height);
                CheckOnScreen(frameImage.rectTransform, camera, width, height, name + "/" + frameImage.name);
            }
            foreach (var button in focus.GetComponentsInChildren<Button>())
            {
                if (button.GetComponentInParent<ScrollRect>() == null) CheckOnScreen((RectTransform)button.transform, camera, width, height, name + "/" + button.name);
                var graphic = button.targetGraphic as Image;
                if (button.GetComponentInParent<GameHudPresentation>() != null || button.GetComponentInParent<DatabaseScreen>() != null || button.GetComponentInParent<ExpeditionMapPresentation>() != null)
                    Check(button.targetGraphic != null, "The HUD control retains its pointer target: " + button.name);
                else if (button.GetComponentInParent<UtilityPanelArt>() != null && button.GetComponentInParent<ConfirmationDialog>() == null)
                    Check(button.GetComponent<Image>().sprite == UtilityPanelDefinition.Current.ButtonSprite, "The utility action uses the shared native Art Deco button: " + button.name);
                else if (button.name.StartsWith("Research item ", StringComparison.Ordinal))
                {
                    var itemIcon = button.transform.Find("Item icon")?.GetComponent<Image>();
                    Check(graphic != null && itemIcon != null && itemIcon.sprite != null && itemIcon.preserveAspect
                        && AssetDatabase.GetAssetPath(itemIcon.sprite).StartsWith("Assets/Mythologicum/UI/", StringComparison.Ordinal),
                        "The square " + name + " research tile uses actual integrated icon artwork: " + button.name);
                }
                else if (button.targetGraphic is Text && (button.GetComponentInParent<MainMenuPresentation>() != null
                    || button.GetComponentInParent<PauseMenuPresentation>() != null || button.GetComponentInParent<SettingsPresentation>() != null
                    || button.GetComponentInParent<BuildingPopupPresentation>() != null || button.GetComponentInParent<CreaturePopupPresentation>() != null || button.GetComponentInParent<SaveBrowserPresentation>() != null
                    || button.GetComponentInParent<NewGameSetup>() != null || button.GetComponentInParent<ConfirmationDialog>() != null))
                    Check(button.targetGraphic is Text && (graphic == null || graphic.sprite == null),
                        "The " + name + " Art Deco action uses plain lettering: " + button.name);
                else Check(graphic != null && graphic.sprite != null && AssetDatabase.GetAssetPath(graphic.sprite).StartsWith("Assets/Mythologicum/UI/", StringComparison.Ordinal),
                    "The " + name + " button uses integrated artwork: " + button.name);
                foreach (var label in button.GetComponentsInChildren<Text>()) Check(label.font != null, "A themed button retains readable text: " + button.name);
            }
            foreach (var icon in focus.GetComponentsInChildren<UIIcon>())
            {
                if (icon.Kind == UIIconKind.None) continue;
                var set = UITheme.Current.Icon(icon.Kind);
                var graphic = icon.IconImage;
                Check(set != null && graphic != null && graphic.enabled && !graphic.raycastTarget && graphic.preserveAspect,
                    "The " + name + " icon is visible, keeps its shape and leaves clicks to its control: " + icon.name);
                Check(graphic.sprite == set.normal || graphic.sprite == set.highlighted || graphic.sprite == set.pressed || graphic.sprite == set.disabled,
                    "The " + name + " icon displays a valid imported state: " + icon.name);
            }
            foreach (var selectable in focus.GetComponentsInChildren<Selectable>())
            {
                if (selectable is Button) continue;
                var graphic = selectable.targetGraphic as Image;
                if (selectable.GetComponentInParent<DatabaseScreen>() != null)
                    Check(selectable.targetGraphic != null, "The database control retains its pointer target: " + selectable.name);
                else if (selectable.GetComponentInParent<SettingsPresentation>() != null)
                {
                    // Option sprites are runtime crops of imported textures. Popup rows use a solid tint.
                    if (selectable is Toggle)
                        Check(graphic != null, "The " + name + " option row retains its visible selection surface: " + selectable.name);
                    else Check(graphic != null && graphic.sprite != null
                        && AssetDatabase.GetAssetPath(graphic.sprite.texture).StartsWith("Assets/Mythologicum/UI/", StringComparison.Ordinal),
                        "The " + name + " options control uses a crop of integrated artwork: " + selectable.name);
                }
                else Check(graphic != null && graphic.sprite != null && AssetDatabase.GetAssetPath(graphic.sprite).StartsWith("Assets/Mythologicum/UI/", StringComparison.Ordinal),
                    "The " + name + " input control uses integrated artwork: " + selectable.name);
            }
            foreach (var text in focus.GetComponentsInChildren<Text>())
            {
                if (text.GetComponentInParent<ScrollRect>() != null || text.rectTransform.rect.height < 80 || text.GetComponentInParent<InputField>() != null) continue;
                Check(text.preferredHeight <= text.rectTransform.rect.height + 8, "The " + name + " text fits vertically: " + text.name
                    + "; preferred " + text.preferredHeight + "; available " + text.rectTransform.rect.height
                    + "; font " + text.font.name + " size " + text.fontSize + "; lines " + text.cachedTextGenerator.lineCount
                    + "; source lines " + (text.text.Count(value => value == '\n') + 1));
            }
            for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            var colors = image.GetPixels(); double mean = colors.Average(color => (double)color.grayscale);
            Check(mean > .015 && mean < .98, "The " + name + " GPU capture is nonblank");
            Check(colors.Count(color => color.r > .9f && color.b > .9f && color.g < .1f) < colors.Length / 100,
                "The " + name + " capture has no significant missing-shader magenta");
            File.WriteAllBytes(Path.Combine(Captures, name + ".png"), image.EncodeToPNG()); captures++;
        }
        catch
        {
            RenderTexture.active = target;
            if (image == null)
            {
                image = new Texture2D(width, height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            }
            File.WriteAllBytes(Path.Combine(Captures, name + "-Failure.png"), image.EncodeToPNG());
            throw;
        }
        finally
        {
            camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera; canvas.planeDistance = oldDistance;
            RenderTexture.active = oldActive; if (image != null) UnityEngine.Object.DestroyImmediate(image);
            target.Release(); UnityEngine.Object.DestroyImmediate(target); Canvas.ForceUpdateCanvases();
            RefreshResponsiveInspectors(); UIThemeApplicator.ApplyAll(canvas); Canvas.ForceUpdateCanvases();
        }
    }
    static void RefreshResponsiveInspectors()
    {
        // Exporting at another resolution changes the root canvas within this same editor
        // callback. Run the production sizing path before rendering instead of waiting a frame.
        var canvas = CurrentCanvas;
        foreach (var frame in canvas.GetComponentsInChildren<UIFramedPanel>()) frame.Refresh();
        foreach (var hud in canvas.GetComponentsInChildren<GameHudPresentation>()) hud.RefreshLayout();
        foreach (var database in canvas.GetComponentsInChildren<DatabaseScreen>()) database.RefreshLayout();
        Canvas.ForceUpdateCanvases();
        var controller = UnityEngine.Object.FindFirstObjectByType<BuildModeController>();
        if (controller != null)
        {
            Field<CreatureInspection>(controller, "creatureInspection")?.Refresh();
            Field<BuildingInspection>(controller, "buildingInspection")?.Refresh();
            Field<VisitorPresentation>(controller, "visitorPresentation")?.Refresh();
            Field<StaffInspection>(controller, "staffInspection")?.Refresh();
            Field<EnclosurePresentation>(controller, "enclosurePresentation")?.Refresh();
        }
        Canvas.ForceUpdateCanvases();
        foreach (var scroll in canvas.GetComponentsInChildren<ScrollRect>()) UIOverflowScroll.Attach(scroll).Refresh();
    }
    static void CheckOnScreen(RectTransform rect, Camera camera, int width, int height, string name)
    {
        var corners = new Vector3[4]; rect.GetWorldCorners(corners);
        foreach (var corner in corners)
        {
            var pixel = RectTransformUtility.WorldToScreenPoint(camera, corner);
            Check(pixel.x >= -3 && pixel.x <= width + 3 && pixel.y >= -3 && pixel.y <= height + 3,
                "The " + name + " control stays inside " + width + "x" + height);
        }
    }
    static void ValidateVectorGraphics(Canvas canvas, string page)
    {
        foreach (var graphic in canvas.GetComponentsInChildren<Graphic>())
        {
            if (!(graphic is EnvelopeGraphic) && !(graphic is ExpeditionMapGraphic) && !(graphic is StarRatingGraphic)) continue;
            // Do not use Graphic.canvasRenderer until after this check: its getter silently adds a missing renderer.
            var renderer = graphic.GetComponent<CanvasRenderer>();
            Check(renderer != null, "The " + page + " vector graphic has its own renderer: " + HierarchyPath(graphic.transform));
            var mesh = renderer.GetMesh();
            var parentGraphic = graphic.transform.parent.GetComponent<Graphic>();
            var parentRenderer = parentGraphic != null ? parentGraphic.GetComponent<CanvasRenderer>() : null;
            string detail = HierarchyPath(graphic.transform) + "; depth " + renderer.absoluteDepth + "; cull " + renderer.cull
                + "; verts " + (mesh != null ? mesh.vertexCount : 0) + "; materials " + renderer.materialCount
                + "; texture " + (graphic.mainTexture != null ? graphic.mainTexture.name : "none")
                + "; tint " + graphic.color + "; renderer tint " + renderer.GetColor()
                + "; shader " + (graphic.materialForRendering != null ? graphic.materialForRendering.shader.name : "none")
                + "; parent depth " + (parentRenderer != null ? parentRenderer.absoluteDepth.ToString() : "none");
            Debug.Log("STEAMPUNK VECTOR DIAGNOSTIC " + page + ": " + detail);
            Check(mesh != null && mesh.vertexCount > 0 && renderer.materialCount > 0 && !renderer.cull,
                "The " + page + " vector graphic has visible geometry: " + detail);
            Check(parentRenderer == null || renderer.absoluteDepth > parentRenderer.absoluteDepth,
                "The " + page + " vector graphic draws above its panel: " + detail);
        }
    }
    static void CheckClickable(Selectable button, Camera camera, int width, int height, string page)
    {
        if (!button.interactable || !button.gameObject.activeInHierarchy) return;
        var rect = (RectTransform)button.transform;
        Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
        if (point.x < 0 || point.x > width || point.y < 0 || point.y > height) return;
        var scroll = button.GetComponentInParent<ScrollRect>();
        if (scroll != null && scroll.viewport != null && !RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport, point, camera)) return;
        Check(EventSystem.current != null, "The " + page + " interface retains its EventSystem");
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
        var hit = hits.FirstOrDefault(result => result.module is GraphicRaycaster);
        var hitGraphic = hit.gameObject != null ? hit.gameObject.GetComponent<Graphic>() : null;
        var targetGraphic = button.targetGraphic;
        bool contains = RectTransformUtility.RectangleContainsScreenPoint(rect, point, camera);
        bool acceptsRaycast = targetGraphic != null && targetGraphic.Raycast(point, camera);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, point, camera, out Vector2 projectedLocal);
        Check(hit.gameObject != null && hit.gameObject.GetComponentInParent<Selectable>() == button,
            "Artwork does not intercept clicks on " + page + "/" + button.name
            + "; target " + HierarchyPath(button.transform) + " depth " + (button.targetGraphic != null ? button.targetGraphic.depth.ToString() : "none")
            + "; hit " + (hit.gameObject != null ? HierarchyPath(hit.gameObject.transform) : "none")
            + " depth " + (hitGraphic != null ? hitGraphic.depth.ToString() : "none")
            + "; point " + point + "; contains " + contains + "; acceptsRaycast " + acceptsRaycast
            + "; local from ray " + projectedLocal + "; local center " + rect.rect.center + "; rect " + rect.rect
            + "; camera " + (camera != null ? camera.pixelRect + " aspect " + camera.aspect : "production overlay")
            + "; screen " + Screen.width + "x" + Screen.height
            + "; target cull " + (targetGraphic != null ? targetGraphic.canvasRenderer.cull.ToString() : "none")
            + "; raycastTarget " + (targetGraphic != null ? targetGraphic.raycastTarget.ToString() : "none")
            + "; hits " + string.Join(" | ", hits.Select(result => HierarchyPath(result.gameObject.transform) + " depth " + result.depth)));
    }
    static string HierarchyPath(Transform transform)
    {
        string path = transform.name;
        while (transform.parent != null) { transform = transform.parent; path = transform.name + "/" + path; }
        return path;
    }
}
