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
        typeof(SteampunkUIIntegrationValidation).GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { name, view.gameObject, width, height });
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
        yield return null; Capture("Game-HUD-Empty-1920", view, 1920, 1080); Capture("Game-HUD-Empty-1280", view, 1280, 720);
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
        yield return null; Capture("Game-HUD-Construction", view, 1280, 720); park.CloseManagementWindow();
        Click(view.SpeedTab);
        float animationEnd = Time.unscaledTime + view.Definition.slideSeconds + .1f; while (Time.unscaledTime < animationEnd) yield return null;
        Check(view.ControlsOpen && view.ControlsReveal > .99f, "the right panel slides in on selecting its speed tab even while paused");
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
        var categories = view.ConstructionCategoriesRoot.GetComponentsInChildren<Button>();
        Click(categories[3]); Click(view.ConstructionChoicesRoot.GetComponentsInChildren<Button>().First());
        Check(Field<object>(park, "tool").ToString() == "Path" && !Field<ConstructionPalette>(park, "palette").IsOpen
            && view.ConstructionCategoriesRoot.gameObject.activeInHierarchy,
            "choosing a path enters its real placement tool and closes only the item catalogue");
        park.CloseManagementWindow();
        Click(categories[4]);
        Check(view.NextChoicePage.gameObject.activeInHierarchy && view.NextChoicePage.interactable,
            "a long fence catalogue uses explicit item pages without scrolling or overflowing");
        var firstItems = view.ConstructionChoicesRoot.GetComponentsInChildren<Button>().Select(b => b.name).ToArray();
        Click(view.NextChoicePage);
        Check(view.PreviousChoicePage.interactable && !firstItems.SequenceEqual(view.ConstructionChoicesRoot.GetComponentsInChildren<Button>().Select(b => b.name)),
            "construction pagination reveals another set of actual placement actions");
        yield return null; Capture("Game-HUD-Fences-Page2", view, 1280, 720);
        park.CloseManagementWindow();
        DeveloperMode.SetEnabled(true); park.RefreshInterfacePresentation();
        Click(Field<Button>(Field<ConstructionPalette>(park, "palette"), "creaturesCategory"));
        Check(view.NextChoicePage.interactable, "developer creature placement remains available through its own paginated catalogue");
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
