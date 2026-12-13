using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Real HUD navigation, population accounting, simulation controls and undo. Disposable project only.</summary>
[InitializeOnLoad]
public static class GameHudNativeChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string Running = "GameHudNativeChecks.running";
    private static IEnumerator steps;
    private static BuildModeController park;
    private static int checks;
    private static double began;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "GameHudNativeChecksResults.txt");
    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    private static object Call(object owner, string name, params object[] values) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, values);
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; Debug.Log("HUD PASS: " + message); }
    private static void Click(Button button)
    { Check(button != null && button.gameObject.activeInHierarchy && button.interactable, "the real HUD action is available: " + button?.name); button.onClick.Invoke(); Canvas.ForceUpdateCanvases(); }
    private static void Capture(string name, GameHudPresentation view, int width, int height)
    {
        Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "SteampunkUIValidation"));
        foreach (var label in view.GetComponentsInChildren<Text>(true)) label.SetAllDirty();
        typeof(SteampunkUIIntegrationValidation).GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { name, view.gameObject, width, height });
    }
    private static void CheckAttachments(GameHudPresentation view)
    {
        var pause = (RectTransform)view.PauseButton.transform;
        var pauseBacking = view.PauseButton.GetComponent<Image>();
        Check(view.PauseButton.GetComponent<ExhibitionButtonSkin>()?.Surface.Burgundy == true
            && view.OverlayTab.GetComponent<ExhibitionButtonSkin>()?.Definition == view.Definition.skin,
            "Pause and overlay actions share the portrait's burgundy button skin");
        Vector2 attachedCorner = view.TopBar.InverseTransformPoint(pause.TransformPoint(pause.rect.max));
        Check(Vector2.Distance(attachedCorner, new Vector2(view.TopBar.rect.xMax, view.TopBar.rect.yMin)) < .1f,
            "Pause attaches directly beneath the top bar at the screen's right edge");
        foreach (var button in new[] { view.ManagementButton, view.EncyclopediaButton, view.ResearchButton, view.ExpeditionsButton })
        {
            var rect = (RectTransform)button.transform;
            float left = view.LeftDock.InverseTransformPoint(rect.TransformPoint(rect.rect.min)).x;
            float panelRight = view.LeftDock.InverseTransformPoint(view.ConstructionCategoriesRoot.TransformPoint(view.ConstructionCategoriesRoot.rect.max)).x;
            Check(Mathf.Abs(left - panelRight) < .1f, "the sidebar meets the construction panel without a gap: " + button.name);
        }
        foreach (var name in new[] { "Left top ornament", "Right top ornament" })
        {
            var ornament = (RectTransform)view.TopBar.Find(name);
            float bottom = view.TopBar.InverseTransformPoint(ornament.TransformPoint(ornament.rect.min)).y;
            Check(Mathf.Abs(bottom - view.TopBar.rect.yMin - 2) < .1f,
                "the decoration reaches the top bar's bottom rule: " + name);
        }
        if (view.ControlsReveal > .99f)
        {
            var frame = (RectTransform)view.RightDock.Find("Controls recess");
            var root = (RectTransform)view.transform;
            float right = root.InverseTransformPoint(frame.TransformPoint(frame.rect.max)).x;
            Check(Mathf.Abs(right - root.rect.xMax) < .1f, "the opened teal controls panel meets the right screen edge without an inset");
            Check(frame.GetComponent<ExhibitionSurface>()?.Burgundy == false,
                "the controls use aspect-safe teal pattern artwork");
        }
    }
    static GameHudNativeChecks()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); checks = 0; began = EditorApplication.timeSinceStartup; steps = Run();
        };
        EditorApplication.update += Tick;
    }
    public static void Start()
    {
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "GameHudValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true); EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 300) throw new Exception("HUD validation preparation failed or timed out.");
            if (steps.MoveNext()) return;
            steps = null; DeveloperMode.SetEnabled(false); File.WriteAllText(Result, "PASS: " + checks + " HUD population, direct navigation, speed, pause, overlays, mail and construction undo checks."); EditorApplication.Exit(0);
        }
        catch (Exception error)
        { steps = null; DeveloperMode.SetEnabled(false); Debug.LogException(error); File.WriteAllText(Result, "FAIL after " + checks + " checks: " + error); EditorApplication.Exit(1); }
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions { width = 50, depth = 50, seed = 891144, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; park.GetComponent<IsometricCameraController>().enabled = false;
        Time.timeScale = 0; DeveloperMode.SetEnabled(false);
        foreach (string name in new[] { "Enrichment trees", "Natural rocks" })
        { var group = GameObject.Find(name); if (group != null) foreach (var target in group.GetComponentsInChildren<DemolitionTarget>()) target.Demolish(); }
        var view = Object.FindFirstObjectByType<GameHudPresentation>();
        Check(view != null && view.Definition == GameHudDefinition.Current && view.Definition.font.name == "BebasNeue", "Unity imports the HUD definition and BebasNeue");
        Check(ParkSaveStore.SavePath.Contains("GameHudValidation"), "HUD checks use an isolated save identity");
        foreach (var text in view.GetComponentsInChildren<Text>(true)) Check(text.font == view.Definition.font, "the HUD uses the designer's font: " + text.name);
        Check(view.GetComponentsInChildren<ScrollRect>(true).Length == 0, "the HUD uses fixed controls without scrolling");
        Check(view.ConstructionCategoriesRoot.GetComponentsInChildren<Button>().Length == 8 && !view.RightDock.gameObject.activeSelf,
            "eight construction categories are permanent and the right panel starts tucked away");
        Check(view.TopBar.GetComponentsInChildren<ExhibitionSurface>().Where(surface => surface.Burgundy)
                .All(surface => surface.GetComponentInParent<Button>() == view.WeatherButton || surface.GetComponentInParent<Button>() == view.PauseButton),
            "only the weather button uses a red background in the top information strip");
        var decoration = view.LeftDock.Find("Rotated gold construction frame");
        Check(view.Definition.constructionFrameCrop.width > .6f && view.Definition.constructionFrameCrop.height > .8f
            && decoration.GetComponent<Image>().sprite.rect.width > 600,
            "Unity imports the frame's crop and produces a nonempty gold sprite");
        Check(decoration != null && !decoration.GetComponent<Image>().raycastTarget
            && Mathf.Abs(Mathf.DeltaAngle(decoration.localEulerAngles.z, -90)) < .01f
            && decoration.GetSiblingIndex() < view.ConstructionCategoriesRoot.GetSiblingIndex(),
            "the gold frame rotates clockwise behind the construction dock without intercepting clicks");
        foreach (var category in view.ConstructionCategoriesRoot.GetComponentsInChildren<Button>())
        {
            var rect = (RectTransform)category.transform;
            Check(Mathf.Abs(rect.rect.width - rect.rect.height) < .01f
                && category.GetComponentsInChildren<Text>(true).All(text => !text.isActiveAndEnabled),
                "the construction category is a square without a permanent label: " + category.name);
            Check(category.transform.Find("Construction symbol").GetComponent<Image>().sprite != null
                && !string.IsNullOrWhiteSpace(category.GetComponent<UIHoverTooltip>().Caption),
                "the category has an icon and a descriptive hover tooltip: " + category.name);
        }
        Check(view.Definition.skin == ExhibitionSkinDefinition.Current
            && view.Definition.skin.palette == CreaturePopupDefinition.Current,
            "the imported HUD profile shares the exact portrait palette and artwork");
        foreach (var button in view.LeftDock.GetComponentsInChildren<Button>(true)
            .Concat(view.RightDock.GetComponentsInChildren<Button>(true)).Concat(view.RightRail.GetComponentsInChildren<Button>(true))
            .Concat(new[] { view.PauseButton, view.WeatherButton }))
            Check(button.GetComponent<ExhibitionButtonSkin>()?.Surface.Burgundy == true,
                "HUD action uses the burgundy portrait skin: " + button.name);
        var actionSkin = view.ExpeditionsButton.GetComponent<ExhibitionButtonSkin>();
        var foreground = view.ExpeditionsButton.targetGraphic;
        var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
        actionSkin.OnPointerEnter(pointer);
        float fadeUntil = Time.unscaledTime + .2f; while (Time.unscaledTime < fadeUntil) yield return null;
        Check(Vector4.Distance(foreground.canvasRenderer.GetColor(), Color.white) < .01f,
            "hover brightens the pictogram without changing its burgundy background");
        actionSkin.OnPointerDown(pointer);
        fadeUntil = Time.unscaledTime + .2f; while (Time.unscaledTime < fadeUntil) yield return null;
        Check(Vector4.Distance(foreground.canvasRenderer.GetColor(), view.Definition.skin.palette.highlight) < .01f,
            "pressed actions use the portrait gold highlight");
        actionSkin.OnPointerUp(pointer); actionSkin.OnPointerExit(pointer);
        view.ExpeditionsButton.interactable = false; actionSkin.RefreshState(true);
        Check(Vector4.Distance(foreground.canvasRenderer.GetColor(), view.Definition.skin.palette.disabledText) < .01f,
            "disabled actions have the portrait muted foreground");
        view.ExpeditionsButton.interactable = true; actionSkin.RefreshState(true);
        actionSkin.SetChosen(true);
        Check(actionSkin.Surface.Edge.outline == view.Definition.skin.selectedTrim
            && actionSkin.transform.Find("Selected exhibition marker").gameObject.activeSelf,
            "selection has a distinct gold outline and marker without green artwork");
        actionSkin.SetChosen(false);
        yield return null; CheckAttachments(view);
        Capture("Game-HUD-Empty-1920", view, 1920, 1080); Capture("Game-HUD-Empty-1280", view, 1280, 720);
        Capture("Game-HUD-Empty-Small", view, 1000, 600); Capture("Game-HUD-Empty-Ultrawide", view, 2560, 1080);
        var tooltip = view.ExpeditionsButton.GetComponent<UIHoverTooltip>(); Call(tooltip, "Show");
        Check(tooltip.IsVisible && Field<Text>(tooltip, "caption").font == view.Definition.font
            && Field<RectTransform>(tooltip, "popup").GetComponent<Image>().sprite == null,
            "hover text uses BebasNeue and its new Art Deco background");
        Capture("Game-HUD-Tooltip", view, 1280, 720);
        var tooltipRect = Field<RectTransform>(tooltip, "popup");
        Debug.Log("HUD TOOLTIP RENDER: active=" + tooltip.IsVisible + "; rect=" + tooltipRect.rect + "; position=" + tooltipRect.position
            + "; canvas=" + tooltipRect.GetComponentInParent<Canvas>().name + "; text=" + Field<Text>(tooltip, "caption").text
            + "; graphics=" + string.Join(" | ", tooltipRect.GetComponentsInChildren<Graphic>(true).Select(g => g.name + ": depth=" + g.depth
                + ", culled=" + g.canvasRenderer.cull + ", size=" + g.rectTransform.rect.size + ", verts=" + g.canvasRenderer.GetMesh().vertexCount)));
        Check(tooltip.IsVisible && tooltipRect.GetComponentsInChildren<LoadingScreenRoundedGraphic>().All(g => g.canvasRenderer.GetMesh().vertexCount > 0),
            "the new tooltip retains visible background geometry after the native GPU render");
        tooltip.Hide();
        Click(view.ManagementButton); Check(Field<ParkManagementPresentation>(park, "parkManagement").IsOpen, "management opens from its new icon");
        Click(view.EncyclopediaButton); Check(Field<EncyclopediaPresentation>(park, "encyclopedia").IsOpen && !Field<ParkManagementPresentation>(park, "parkManagement").IsOpen, "encyclopedia replaces the previous management window");
        Click(view.ResearchButton); Check(Field<ProgressionPresentation>(park, "management").IsOpen && !Field<EncyclopediaPresentation>(park, "encyclopedia").IsOpen, "research opens directly without clicking or owning a research building");
        Click(view.ExpeditionsButton); var progressionUI = Field<ProgressionPresentation>(park, "management");
        Check(progressionUI.IsOpen && Field<GameObject>(progressionUI, "map").activeSelf, "expeditions opens the world map directly"); park.CloseManagementWindow();
        Click(view.ConstructionButton); Check(Field<ConstructionPalette>(park, "palette").IsOpen && view.ConstructionChoicesRoot.gameObject.activeInHierarchy,
            "a category in the permanent dock opens its separate construction item panel");
        Check(view.ConstructionChoicesRoot.parent.Find("Close construction choices") == null,
            "the ribbon has no redundant close X");
        foreach (var arrow in new[] { view.PreviousChoicePage, view.NextChoicePage })
        {
            var arrowRect = (RectTransform)arrow.transform;
            Check(Mathf.Abs(arrowRect.rect.height - view.Definition.categorySide) < .01f
                && Mathf.Abs(arrowRect.rect.width - view.Definition.choicePageArrowWidth) < .01f,
                "paging arrows remain slim with a full tile-height click target: " + arrow.name);
            Vector2 min = view.ConstructionChoicesRoot.InverseTransformPoint(arrowRect.TransformPoint(arrowRect.rect.min));
            Vector2 max = view.ConstructionChoicesRoot.InverseTransformPoint(arrowRect.TransformPoint(arrowRect.rect.max));
            Check(max.x <= view.ConstructionChoicesRoot.rect.xMin || min.x >= view.ConstructionChoicesRoot.rect.xMax,
                "the paging target stays beside the item area rather than covering an item: " + arrow.name);
        }
        Check(Mathf.FloorToInt((view.ConstructionChoicesRoot.rect.width + view.Definition.choiceGap)
                / (view.Definition.categorySide + view.Definition.choiceGap)) >= 10,
            "the compact ribbon now has room for a tenth item");
        var choices = view.ConstructionChoicesRoot.GetComponentsInChildren<Button>(true);
        foreach (var choice in choices.Where(button => button.gameObject.activeInHierarchy))
        {
            var rect = (RectTransform)choice.transform;
            var caption = choice.transform.Find("Construction item caption").GetComponent<Text>();
            Check(Mathf.Abs(rect.rect.width - rect.rect.height) < .01f && caption.isActiveAndEnabled
                && caption.fontSize == view.Definition.choiceFontSize && !string.IsNullOrWhiteSpace(caption.text),
                "construction items are square with a compact caption beneath the icon: " + choice.name);
            Check(Mathf.Abs(rect.rect.width - ((RectTransform)view.ConstructionButton.transform).rect.width) < .01f,
                "the item square matches the main construction category size: " + choice.name);
        }
        var kiosk = choices.Single(button => button.GetComponentInChildren<Text>().text.Contains(Loc.Text("park.progression_definition.food_services")));
        Check(kiosk.transform.Find("Construction symbol").GetComponent<Image>().sprite == ResearchPresentationDefinition.Current.IconFor("food-service"),
            "the kiosk uses the exact same sprite reference as its research project");
        Check(!kiosk.interactable && kiosk.GetComponent<UIHoverTooltip>().Caption.Contains(Loc.Text("park.progression_definition.food_services")),
            "locked construction items retain their research explanation in the tooltip");
        yield return null; Capture("Game-HUD-Construction", view, 1280, 720);
        Check(((RectTransform)view.ConstructionChoicesRoot.parent).rect.height <= view.Definition.categorySide + 52.1f,
            "the item catalogue is a single compact ribbon with space only for its header and paging controls");
        foreach (var choice in choices.Where(button => button.gameObject.activeInHierarchy))
        {
            var symbol = choice.transform.Find("Construction symbol").GetComponent<Image>();
            var mesh = symbol.canvasRenderer.GetMesh();
            Check(mesh != null && mesh.vertexCount > 0, "the item icon has native rendered geometry: " + choice.name);
            var vertices = mesh.vertices;
            var center = new Vector2((vertices.Min(v => v.x) + vertices.Max(v => v.x)) * .5f,
                (vertices.Min(v => v.y) + vertices.Max(v => v.y)) * .5f);
            Check(Vector2.Distance(center, symbol.GetPixelAdjustedRect().center) < 1.1f,
                "the visible icon is centred within its pixel-adjusted area: " + choice.name
                + "; mesh=" + center + "; rect=" + symbol.GetPixelAdjustedRect().center);
        }
        Capture("Game-HUD-Construction-Small", view, 1000, 600); park.CloseManagementWindow();
        Click(view.ConstructionCategoriesRoot.GetComponentsInChildren<Button>()[2]);
        var terrainChoices = view.ConstructionChoicesRoot.Find("Terrain Choices").GetComponentsInChildren<Button>(true);
        Check(terrainChoices.Length == TerrainBrushRules.Available.Length
            && terrainChoices.All(button => button.transform.Find("Construction symbol").GetComponent<Image>().sprite != null),
            "all terrain tools have icons and remain available through the square item pages");
        yield return null; Capture("Game-HUD-Terrain-Tiles", view, 1280, 720); park.CloseManagementWindow();
        Click(view.SpeedTab);
        float animationEnd = Time.unscaledTime + view.Definition.slideSeconds + .1f; while (Time.unscaledTime < animationEnd) yield return null;
        Check(view.ControlsOpen && view.ControlsReveal > .99f, "the right panel slides in on selecting its speed tab even while paused");
        CheckAttachments(view); Capture("Game-HUD-Speed-1280", view, 1280, 720);
        Click(view.SpeedButtons[2]); Check(Mathf.Approximately(Time.timeScale, PlayControlsDefinition.Current.doubleSpeed), "the new speed button selects the configured double speed");
        Click(view.SpeedButtons[0]); Check(Time.timeScale == 0, "hold pauses simulation without opening the menu");
        Click(view.SpeedButtons[0]); Check(Time.timeScale == SimulationSpeed.SelectedSpeed, "hold resumes the previously selected speed");
        Click(view.PauseButton); Check(GameSaveMenu.IsOpen && Time.timeScale == 0, "the top-right stop icon opens the real pause menu");
        GameSaveMenu.TogglePause(); Check(!GameSaveMenu.IsOpen && Time.timeScale == SimulationSpeed.SelectedSpeed, "closing pause restores the selected game speed"); Time.timeScale = 0;
        Click(view.OverlayTab); Click(view.OverlayButtons[1]);
        Check(Field<ParkOverlayPresentation>(park, "overlays").Mode == ParkOverlayMode.PathConnections, "the map control switches the real path overlay");
        animationEnd = Time.unscaledTime + view.Definition.slideSeconds + .1f; while (Time.unscaledTime < animationEnd) yield return null;
        Check(!Field<ParkOverlayPresentation>(park, "overlays").LegendRect.gameObject.activeSelf, "map overlays have no redundant Hide popup");
        Capture("Game-HUD-Overlays", view, 1920, 1080);
        Click(view.OverlayButtons[0]); Check(Field<ParkOverlayPresentation>(park, "overlays").Mode == ParkOverlayMode.Off, "Off removes the map overlay");
        Click(view.OverlayTab);
        animationEnd = Time.unscaledTime + view.Definition.slideSeconds + .1f; while (Time.unscaledTime < animationEnd) yield return null;
        Check(!view.ControlsOpen && !view.RightDock.gameObject.activeSelf && view.OverlayTab.gameObject.activeInHierarchy,
            "deselecting the tab slides the panel away while keeping its sidebar accessible");
        park.Progression.Inbox.Post("hud-check", ParkNoticeKind.ResearchFinished, "HUD validation", "Test notification"); park.RefreshInterfacePresentation();
        Check(view.transform.Find("Park navigation dock").GetComponentsInChildren<Text>().Any(t => t.text == "!" && t.isActiveAndEnabled), "an unread letter lights the mail badge");
        Click(Field<NotificationPresentation>(park, "notifications").LetterButton); Check(Field<NotificationPresentation>(park, "notifications").IsOpen, "the relocated mail button opens the real inbox");
        park.Progression.Inbox.MarkAllRead(); park.RefreshInterfacePresentation(); Check(!view.GetComponentsInChildren<Text>().Any(t => t.text == "!" && t.isActiveAndEnabled), "reading all mail clears the unread badge"); park.CloseManagementWindow();
        var buildings = Field<BuildingConstruction>(park, "buildingConstruction"); var paths = Field<PathConstruction>(park, "paths");
        ParkBuildingRecord mercenaryHome = null, keeperHome = null;
        int column = 4;
        foreach (var kind in new[] { BuildingKind.ParkEntrance, BuildingKind.MercenaryHQ, BuildingKind.ZookeeperHut })
        {
            var definition = Field<BuildingDefinition[]>(park, "buildingCatalog").Single(item => item.kind == kind).Copy();
            definition.width = definition.depth = 1; definition.entranceColumn = 0; definition.visualPrefab = null; definition.useVisualCatalogFallback = false;
            Check(buildings.TryPlace(new BuildingFootprint(definition, new Vector2Int(column, 4), 0)), "a real building provides " + kind);
            var placed = buildings.Network.Records.Last(); if (kind == BuildingKind.MercenaryHQ) mercenaryHome = placed; if (kind == BuildingKind.ZookeeperHut) keeperHome = placed; column += 8;
        }
        for (int x = 4; x <= 20; x++) Check(paths.TryPlace(new Vector2Int(x, 3)), "staff access path is placed"); buildings.Network.Refresh();
        var staff = park.Personnel;
        Check(staff.TryHire(mercenaryHome) && staff.TryHire(keeperHome), "actual hiring supplies one mercenary and one keeper");
        var visitors = Field<VisitorWorld>(park, "visitorWorld");
        foreach (var type in new[] { VisitorType.ThrillSeekers, VisitorType.Wonderlust, VisitorType.Adventurers, VisitorType.Children, VisitorType.Legacy })
            Check(Call(visitors, "RestoreGuestWithType", new Vector2Int(26 + (int)type, 10), type) != null, "a real guest is present for " + type);
        var creatures = Field<CreatureWorld>(park, "creatureWorld");
        Check(creatures.TrySpawn(Resources.Load<CreatureDefinition>("Creatures/Chupacabra"), new Vector2Int(30, 25))
            && creatures.TrySpawn(Resources.Load<CreatureDefinition>("Creatures/Goat"), new Vector2Int(34, 25)), "the animal population includes an exhibit and a feeding goat");
        float until = Time.unscaledTime + .3f; while (Time.unscaledTime < until) yield return null; park.RefreshInterfacePresentation();
        for (int i = 1; i <= 6; i++) Check(view.Counters[i].text == "1", "the HUD reports each visitor and hired staff category independently: " + i);
        Check(view.Counters[7].text == "2", "animals exclude visitors, staff and other externally controlled actors");
        Check(view.Counters[0].text == Loc.Format("ui.hud.funds_value", park.Economy.Balance), "funds match actual admission and hiring transactions");
        yield return null; Capture("Game-HUD-Populated", view, 1920, 1080);
        Click(view.ConstructionCategoriesRoot.GetComponentsInChildren<Button>()[1]);
        yield return null;
        Check(view.ConstructionChoicesRoot.GetComponentsInChildren<Button>().Length >= 10,
            "the enclosure catalogue shows at least ten real choices on its first page");
        Capture("Game-HUD-Enclosures-Ten-Items", view, 1280, 720);
        if (view.NextChoicePage.gameObject.activeInHierarchy && view.NextChoicePage.interactable)
        {
            Click(view.NextChoicePage);
            Check(view.PreviousChoicePage.interactable, "the tall paging button reaches the remaining enclosure items");
            Click(view.PreviousChoicePage);
        }
        park.CloseManagementWindow();
        var categories = view.ConstructionCategoriesRoot.GetComponentsInChildren<Button>();
        Click(categories[3]); Click(view.ConstructionChoicesRoot.GetComponentsInChildren<Button>().First());
        Check(Field<object>(park, "tool").ToString() == "Path" && !Field<ConstructionPalette>(park, "palette").IsOpen
            && view.ConstructionCategoriesRoot.gameObject.activeInHierarchy,
            "choosing a path enters its real placement tool and closes only the item catalogue");
        var placement = Field<Text>(park, "status");
        placement.text = Loc.Format("park.build_mode_controller.click_place_building_rotate_90_degrees_cyan_tile_path_entr", GameInput.KeyCaption(GameplayAction.RotateBuilding))
            + Loc.Format("park.build_mode_controller.cost", 600);
        view.RefreshLayout(); UIThemeApplicator.ApplyAll(SceneTransition.GameplayCanvas); Canvas.ForceUpdateCanvases();
        var backing = Field<Image>(placement.GetComponent<UIThemeElement>(), "hintBacking");
        var hintSurface = backing.GetComponentInChildren<ExhibitionSurface>();
        Check(backing != null && backing.gameObject.activeSelf && hintSurface != null && !hintSurface.Burgundy,
            "placement instructions use the shared quiet teal surface with gold trim");
        Check(!backing.raycastTarget && hintSurface.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget),
            "the placement hint does not intercept clicks");
        var hudRect = (RectTransform)view.transform;
        Vector2 hintBottom = hudRect.InverseTransformPoint(backing.rectTransform.TransformPoint(backing.rectTransform.rect.min));
        Vector2 hintTop = hudRect.InverseTransformPoint(backing.rectTransform.TransformPoint(backing.rectTransform.rect.max));
        float dockRight = hudRect.InverseTransformPoint(view.LeftDock.TransformPoint(view.LeftDock.rect.max)).x;
        float sidebarLeft = hudRect.InverseTransformPoint(view.RightRail.TransformPoint(view.RightRail.rect.min)).x;
        Check(hintBottom.y >= hudRect.rect.yMin && hintTop.y < hudRect.rect.yMin + 100
            && hintBottom.x >= dockRight && hintTop.x <= sidebarLeft,
            "the placement hint stays at the bottom, clear of the construction dock and controls sidebar");
        yield return null; Capture("Game-HUD-Placement-Hint", view, 1280, 720);
        Capture("Game-HUD-Placement-Hint-Small", view, 1000, 600);
        placement.text = ""; UIThemeApplicator.ApplyAll(SceneTransition.GameplayCanvas);
        Check(!backing.gameObject.activeSelf, "clearing placement instructions also hides their entire backing");
        park.CloseManagementWindow();
        Click(categories[4]);
        var spiked = view.ConstructionChoicesRoot.GetComponentsInChildren<Button>(true)
            .Single(button => button.transform.Find("Construction item caption").GetComponent<Text>().text == Loc.Text("park.construction_palette.spiked_fence"));
        Check(spiked.transform.Find("Construction symbol").GetComponent<Image>().sprite == ResearchPresentationDefinition.Current.IconFor("spiked-fences"),
            "the spiked-fence construction tile shares its research icon");
        if (view.NextChoicePage.gameObject.activeInHierarchy)
        {
            Check(view.NextChoicePage.interactable, "an overflowing fence ribbon offers another page");
            Click(view.NextChoicePage);
        }
        else Check(view.ConstructionChoicesRoot.Find("Fences Choices").GetComponentsInChildren<Button>().Length
            == view.ConstructionChoicesRoot.Find("Fences Choices").GetComponentsInChildren<Button>(true).Length,
            "a fence catalogue that fits the compact ribbon needs no page switching");
        yield return null; Capture("Game-HUD-Fences-Ribbon", view, 1280, 720);
        park.CloseManagementWindow();
        DeveloperMode.SetEnabled(true); park.RefreshInterfacePresentation();
        Click(Field<Button>(Field<ConstructionPalette>(park, "palette"), "creaturesCategory"));
        Check(view.NextChoicePage.interactable, "developer creature placement remains available through its own paginated catalogue");
        var firstItems = view.ConstructionChoicesRoot.GetComponentsInChildren<Button>().Select(b => b.name).ToArray();
        Click(view.NextChoicePage);
        Check(view.PreviousChoicePage.interactable && !firstItems.SequenceEqual(view.ConstructionChoicesRoot.GetComponentsInChildren<Button>().Select(b => b.name)),
            "ribbon pagination reveals another set of actual creature placement actions");
        DeveloperMode.SetEnabled(false); park.RefreshInterfacePresentation();
        Check(!Field<ConstructionPalette>(park, "palette").IsOpen, "leaving Developer Mode closes its creature catalogue without hiding normal categories");
        Check(staff.Fire(mercenaryHome), "dismissal removes a real mercenary");
        creatures.ApplyDamage(creatures.Agents.First(a => !Field<bool>(a, "ExternallyControlled") && a.Definition.name == "Goat"), 9999);
        until = Time.unscaledTime + .3f; while (Time.unscaledTime < until) yield return null; park.RefreshInterfacePresentation();
        Check(view.Counters[6].text == "0" && view.Counters[7].text == "1", "dismissed staff and dead creatures disappear from their live counters");
        Call(park, "BeginConstructionAction", "HUD undo test"); Check(paths.TryPlace(new Vector2Int(40, 35)), "a new construction action places a path"); Call(park, "CommitConstructionAction", 0f);
        var undo = Field<Button>(park, "undoConstructionButton"); Click(undo);
        Check(Field<SquareBuildGrid>(park, "grid").ContentAt(new Vector2Int(40, 35)) == BuildCellContent.Empty && park.UndoCount == 0,
            "the relocated undo button reverses the actual construction action");
    }
}
