using System;
using System.Collections;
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
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class EnclosureDashboardNativeChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "EnclosureDashboardResults.txt");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);
    private static Vector2Int C(int x, int z) => new Vector2Int(x, z);
    private static void Check(bool yes, string why) { checks++; if (!yes) throw new Exception(why); }
    static EnclosureDashboardNativeChecks()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("EnclosureDashboard.running", false)) return;
            SessionState.SetBool("EnclosureDashboard.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 180) throw new Exception("Enclosure dashboard checks timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " enclosure dashboard, imported style, live habitat stats, no tabs/scrolling, pointer, localization and layout checks."); EditorApplication.Exit(0);
            } catch (Exception error) { steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Debug.LogException(error); EditorApplication.Exit(1); }
        };
    }
    public static void Start()
    {
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "EnclosureDashboardValidation";
        if (File.Exists(Result)) File.Delete(Result); SessionState.SetBool("EnclosureDashboard.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Loc.SetLanguage(GameLanguage.ENGLISH);
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions { width = 50, depth = 50, seed = 891144, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false;
        park.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0; park.Visitors.Definition.maximumVisitors = 0;
        foreach (string name in new[] { "Enrichment trees", "Natural rocks" }) {
            var group = GameObject.Find(name); if (group != null) foreach (var target in group.GetComponentsInChildren<DemolitionTarget>()) target.Demolish();
        }
        GameObject.Find("Prototype Landmarks")?.SetActive(false); Physics.SyncTransforms();
        var fences = Field<FenceConstruction>(park, "fences"); var map = Field<EnclosureMap>(park, "enclosureMap");
        var ui = Field<EnclosurePresentation>(park, "enclosurePresentation"); var grid = Field<SquareBuildGrid>(park, "grid");
        var style = Resources.Load<EnclosurePopupDefinition>("ArtDecoEnclosurePopup");
        Check(style != null && style.frame == BuildingPopupDefinition.Current && style.biomeColors.Length == 7,
            "Unity imports the enclosure settings, shared exhibition style and all seven biome colors");
        for (int i = 18; i < 24; i++) {
            Check(fences.TryPlace(new FenceEdge(C(i, 18), true)) && fences.TryPlace(new FenceEdge(C(i, 24), true)), "horizontal enclosure walls place");
            Check(fences.TryPlace(new FenceEdge(C(18, i), false)) && fences.TryPlace(new FenceEdge(C(24, i), false)), "vertical enclosure walls place");
        }
        map.Refresh(_ => false); ui.Select(C(20, 20)); ui.Refresh(); yield return null;
        Check(ui.Selected.IsSecured && ui.Stats.Tiles == 36 && ui.Stats.Area == 144, "dashboard selects the actual closed enclosure");
        Check(!park.GetComponent<IsometricCameraController>().IsFollowing && park.CloseManagementWindow(),
            "Escape consumes the enclosure selection even when the camera is not following an actor");
        ui.Refresh();
        Check(ui.Selected == null && !ui.PanelRect.gameObject.activeSelf && !GameObject.Find("Selected enclosure area"),
            "Escape clears the selected cell, dashboard and highlight across refreshes");
        Check(!GameSaveMenu.IsOpen && !park.CloseManagementWindow(), "only a subsequent Escape reaches Pause");
        ui.Select(C(20, 20));
        Check(ui.MetricValues["area"].text == Loc.Format("enclosure.inspection.area_value", 144, 36), "area and tile count show the real measurement");
        Check(ui.PanelRect.GetComponentsInChildren<Button>(true).Length == 1 && ui.CloseButton.gameObject.activeInHierarchy,
            "Close is the only enclosure button; neither tabs nor page switching remain");
        Check(ui.PanelRect.GetComponentsInChildren<ScrollRect>(true).Length == 0 && ui.PanelRect.GetComponentsInChildren<Scrollbar>(true).Length == 0,
            "the entire dashboard has no scrolling controls");
        Check(ui.BiomeValues.Count == 7 && ui.BiomeValues.All(pair => pair.Value.isActiveAndEnabled), "every biome is visible in the same view");
        Check(ui.CloseButton.GetComponentInChildren<Text>().text == Loc.Text("ui.common.close"), "Close uses a localized caption");
        int originalOpen = ui.Stats.OpenTiles;
        Check(Field<TreeConstruction>(park, "trees").TryPlace(C(19, 19)), "a real tree places inside the enclosure");
        Check(Field<GravestoneConstruction>(park, "graves").TryPlace(C(21, 19)), "a real gravestone places inside the enclosure");
        Check(Field<ScarecrowConstruction>(park, "scarecrows").TryPlace(C(22, 19)), "a real scarecrow places inside the enclosure");
        foreach (var biome in new[] { HabitatBiome.Dirt, HabitatBiome.Thicket, HabitatBiome.Stone, HabitatBiome.Sand, HabitatBiome.Swamp }) {
            int x = 18 + Array.IndexOf(new[] { HabitatBiome.Dirt, HabitatBiome.Thicket, HabitatBiome.Stone, HabitatBiome.Sand, HabitatBiome.Swamp }, biome);
            Check(grid.Habitat.PaintBiome(new Vector2(x + .5f, 22.5f), .45f, biome, null, out _), "paints the real " + biome + " biome");
        }
        map.Refresh(_ => false); ui.Refresh();
        Check(ui.Stats.OpenTiles < originalOpen && !ui.MetricValues.ContainsKey("trees") && !ui.MetricValues.ContainsKey("forest") && !ui.MetricValues.ContainsKey("gravestones") && !ui.MetricValues.ContainsKey("scarecrows"),
            "open space still reflects obstacles while obsolete decoration counters are removed");
        foreach (var pair in ui.BiomeValues) Check(pair.Value.text == Loc.Format("enclosure.inspection.percent_value", ui.Stats.BiomePercent(pair.Key)), "live ground percentage matches " + pair.Key);
        Check(ui.PerimeterText.text.Contains(Loc.Text("park.enclosure_presentation.secured_perimeter").Trim()), "perimeter status is shown separately from metrics");
        Check(ui.StaffAccessText.text == Loc.Text("park.enclosure_presentation.staff_access_no_park_path").Trim(), "staff access is visible even without a path");
        var creatures = Field<CreatureWorld>(park, "creatureWorld");
        var buildings = Field<BuildingConstruction>(park, "buildingConstruction");
        var paths = Field<PathConstruction>(park, "paths");
        var definition = Field<CreatureDefinition[]>(park, "creatureCatalog").Single(item => item.name == "Goat");
        CreatureAgent Animal(CreatureDiet diet, Vector2Int cell, bool food = true, bool fear = false) {
            var profile = Object.Instantiate(definition); profile.diet = diet; profile.needsFood = food; profile.feedsOnFear = fear;
            Check(creatures.TrySpawn(profile, cell), "real census actor spawns: " + diet); return creatures.Agents.Last();
        }
        var herbivore = Animal(CreatureDiet.Herbivore, C(19, 20));
        var carnivore = Animal(CreatureDiet.Carnivore, C(20, 20));
        var fishEater = Animal(CreatureDiet.Pescatarian, C(21, 20));
        Animal(CreatureDiet.Carnivore, C(22, 20), food: false);
        Animal(CreatureDiet.Carnivore, C(23, 20), fear: true);
        Animal(CreatureDiet.Carnivore, C(10, 10));
        ParkBuildingRecord Home(BuildingKind kind, int x) {
            var data = Field<BuildingDefinition[]>(park, "buildingCatalog").Single(item => item.kind == kind).Copy();
            data.width = data.depth = 1; data.entranceColumn = 0; data.visualPrefab = null; data.useVisualCatalogFallback = false;
            Check(buildings.TryPlace(new BuildingFootprint(data, C(x, 3), 0)), "staff census building places: " + kind);
            return buildings.Network.Records.Last();
        }
        Home(BuildingKind.ParkEntrance, 2);
        var keeperHome = Home(BuildingKind.ZookeeperHut, 4); var mercenaryHome = Home(BuildingKind.MercenaryHQ, 6);
        for (int x = 2; x <= 6; x++) Check(paths.TryPlace(C(x, 2)), "staff census access path places");
        buildings.Network.Refresh();
        Check(park.Personnel.TryHire(keeperHome) && park.Personnel.TryHire(mercenaryHome), "real keeper and mercenary are hired");
        var keeper = park.Personnel.Staff.Single(worker => worker.Role == StaffRole.Zookeeper);
        var mercenary = park.Personnel.Staff.Single(worker => worker.Role == StaffRole.Mercenary);
        keeper.Actor.transform.position = grid.CellCenter(C(20, 21)); mercenary.Actor.transform.position = grid.CellCenter(C(21, 21));
        var guest = (VisitorAgent)Call(park.Visitors, "RestoreGuestWithType", C(22, 21), VisitorType.Adventurers);
        var outsideGuest = (VisitorAgent)Call(park.Visitors, "RestoreGuestWithType", C(9, 10), VisitorType.Children);
        Check(guest != null && outsideGuest != null, "real visitors spawn inside and outside the selected enclosure");
        // Force a new selection census; subsequent movement checks use the real timer.
        ui.ConfigurePopulation(creatures, park.Personnel, park.Visitors); ui.Refresh();
        Check(ui.MetricValues["carnivores"].text == "2" && ui.MetricValues["herbivores"].text == "1",
            "diet counts include fish eaters, exclude fear/foodless creatures, and ignore animals outside");
        Check(ui.MetricValues["zookeepers"].text == "1" && ui.MetricValues["mercenaries"].text == "1" && ui.MetricValues["visitors"].text == "1",
            "only live staff and visitors physically inside the selected boundary are counted");
        foreach (string key in new[] { "carnivores", "herbivores", "zookeepers", "mercenaries", "visitors" }) {
            var icon = ui.PanelRect.GetComponentsInChildren<Image>().Single(image => image.name == "Enclosure " + key + " icon");
            Check(icon.sprite != null && icon.sprite == style.PopulationIcon(key) && icon.preserveAspect && !icon.raycastTarget,
                "the occupant counter has its editable, non-blocking icon: " + key);
        }
        Capture(ui, "Enclosure-Occupied", 1280, 720);
        int populationStatsRevision = map.StatsRevision;
        herbivore.transform.position = grid.CellCenter(C(11, 10));
        double until = EditorApplication.timeSinceStartup + 2;
        while (ui.MetricValues["herbivores"].text != "0" && EditorApplication.timeSinceStartup < until) { ui.Refresh(); yield return null; }
        Check(ui.MetricValues["herbivores"].text == "0" && map.StatsRevision == populationStatsRevision,
            "moving out updates the census using world position without a new habitat sample, even while paused");
        carnivore.Health.Damage(carnivore.Health.Maximum); keeper.Actor.Health.Damage(keeper.Actor.Health.Maximum);
        guest.Actor.transform.position = grid.CellCenter(C(12, 10));
        until = EditorApplication.timeSinceStartup + 2;
        while ((ui.MetricValues["carnivores"].text != "1" || ui.MetricValues["zookeepers"].text != "0" || ui.MetricValues["visitors"].text != "0")
            && EditorApplication.timeSinceStartup < until) { ui.Refresh(); yield return null; }
        Check(ui.MetricValues["carnivores"].text == "1" && ui.MetricValues["zookeepers"].text == "0" && ui.MetricValues["visitors"].text == "0",
            "dead actors and departing visitors stop contributing before actor cleanup");
        Object.Destroy(fishEater.gameObject); yield return null;
        until = EditorApplication.timeSinceStartup + 2;
        while (ui.MetricValues["carnivores"].text != "0" && EditorApplication.timeSinceStartup < until) { ui.Refresh(); yield return null; }
        Check(ui.MetricValues["carnivores"].text == "0", "destroyed actor references in the roster are skipped safely");
        Field<System.Collections.Generic.List<CreatureAgent>>(creatures, "agents").Remove(fishEater);
        int objects = ui.PanelRect.GetComponentsInChildren<Transform>(true).Length;
        var openLabel = ui.MetricValues["space"].text;
        for (int i = 0; i < 500; i++) ui.Refresh();
        Check(ui.PanelRect.GetComponentsInChildren<Transform>(true).Length == objects && ui.MetricValues["space"].text == openLabel,
            "stationary inspection refreshes reuse existing controls and text");
        Capture(ui, "Enclosure-1280", 1280, 720); Capture(ui, "Enclosure-1920", 1920, 1080); Capture(ui, "Enclosure-640", 640, 480);
        Loc.SetLanguage(GameLanguage.GERMAN); ui.Refresh(); Capture(ui, "Enclosure-German-Fallback", 1280, 720);
        Check(ui.PanelRect.GetComponentsInChildren<Text>().All(text => !text.text.Contains("enclosure.inspection.")), "untranslated German entries fall back to English without showing IDs");
        Loc.SetLanguage(GameLanguage.ENGLISH);
        Check(fences.TryPlaceGate(new FenceEdge(C(20, 18), true)), "a real staff gate places in the boundary");
        map.Refresh(_ => true); ui.Refresh();
        Check(ui.MetricValues["gates"].text == "1" && ui.StaffAccessText.text == Loc.Text("park.enclosure_presentation.staff_access_connected").Trim(), "gates and connected staff access update in the same dashboard");
        int statsRevision = map.StatsRevision; map.Refresh(_ => false); ui.Refresh();
        Check(map.StatsRevision == statsRevision && ui.StaffAccessText.text == Loc.Text("park.enclosure_presentation.staff_access_no_park_path").Trim(), "path access changes refresh even when the habitat sample is unchanged");
        Check(fences.Layout.TryRemove(new FenceEdge(C(18, 18), true)), "a real fence breach opens the enclosure");
        map.Refresh(_ => false); ui.Refresh();
        Check(!ui.Selected.IsSecured && ui.PerimeterText.color == ui.Presentation.Definition.closedStatusColor, "a breached perimeter updates the dashboard warning immediately");
        Capture(ui, "Enclosure-Breached", 1280, 720);
        ui.CloseButton.onClick.Invoke(); Check(!ui.PanelRect.gameObject.activeSelf && ui.Selected == null, "Close clears the selected enclosure and hides its frame");
        Check(!GameObject.Find("Selected enclosure area"), "Close hides the world-space enclosure highlight");
        for (int i = 30; i < 38; i++) {
            Check(fences.TryPlace(new FenceEdge(C(i, 10), true), FenceKind.Aquarium) && fences.TryPlace(new FenceEdge(C(i, 18), true), FenceKind.Aquarium), "aquarium horizontal walls place");
        }
        for (int i = 10; i < 18; i++) {
            Check(fences.TryPlace(new FenceEdge(C(30, i), false), FenceKind.Aquarium) && fences.TryPlace(new FenceEdge(C(38, i), false), FenceKind.Aquarium), "aquarium vertical walls place");
        }
        Call(park, "RefreshSpecialEnclosures"); Call(park, "RefreshTerrainAttachments"); map.Refresh(_ => false);
        ui.Select(C(33, 13)); ui.Refresh();
        Check(ui.Stats.BiomePercent(HabitatBiome.Aquarium) == 100 && ui.BiomeValues[HabitatBiome.Aquarium].text == Loc.Format("enclosure.inspection.percent_value", 100), "the actual tank floor displays an aquarium biome of one hundred percent");
        var specialText = ui.PanelRect.GetComponentsInChildren<Text>().Single(text => text.name == "Enclosure special containment");
        Check(specialText.isActiveAndEnabled && specialText.text == Loc.Text("special.enclosure.aquarium").Trim(), "tank containment information remains visible beneath the perimeter statuses");
        Capture(ui, "Enclosure-Aquarium", 1280, 720); Capture(ui, "Enclosure-Aquarium-640", 640, 480);
        ui.CloseButton.onClick.Invoke();
    }
    private static void Capture(EnclosurePresentation ui, string name, int width, int height)
    {
        var begin = typeof(LiveGameBackdrop).GetMethod("BeginSnapshot", BindingFlags.Static | BindingFlags.NonPublic);
        var end = typeof(LiveGameBackdrop).GetMethod("EndSnapshot", BindingFlags.Static | BindingFlags.NonPublic); begin.Invoke(null, null);
        var canvas = ui.PanelRect.GetComponentInParent<Canvas>(); var camera = Camera.main;
        var oldTarget = camera.targetTexture; var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera; float oldDistance = canvas.planeDistance;
        var active = RenderTexture.active; var target = new RenderTexture(width, height, 24); target.Create(); Texture2D image = null;
        try {
            camera.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            UIThemeApplicator.ApplyAll(canvas); Canvas.ForceUpdateCanvases(); ui.Presentation.RefreshLayout(); Canvas.ForceUpdateCanvases();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 3; i++) { Canvas.ForceUpdateCanvases(); ui.Presentation.RefreshLayout(); Canvas.ForceUpdateCanvases(); RenderPipeline.SubmitRenderRequest(camera, request); }
            foreach (var text in ui.PanelRect.GetComponentsInChildren<Text>()) if (!string.IsNullOrWhiteSpace(text.text)) {
                Check(text.rectTransform.rect.height + 2 >= text.preferredHeight || text.resizeTextForBestFit,
                    name + " text fits its row: " + text.name);
                Check(text.canvasRenderer.GetMesh() != null && text.canvasRenderer.GetMesh().vertexCount > 0, name + " renders the text " + text.name);
            }
            var panelCorners = new Vector3[4]; ui.PanelRect.GetWorldCorners(panelCorners);
            foreach (var corner in panelCorners) {
                var screen = RectTransformUtility.WorldToScreenPoint(camera, corner);
                Check(screen.x >= -1 && screen.x <= width + 1 && screen.y >= -1 && screen.y <= height + 1,
                    name + " frame fits on screen: " + screen + "; panel=" + ui.PanelRect.rect + "; scale=" + ui.PanelRect.localScale + "; canvas=" + canvas.GetComponent<RectTransform>().rect);
            }
            var corners = new Vector3[4]; ui.CloseButton.GetComponent<RectTransform>().GetWorldCorners(corners);
            Check(corners.All(point => { var p = ui.PanelRect.InverseTransformPoint(point); return ui.PanelRect.rect.Contains(p); }), name + " Close fits inside the frame");
            if (width == 640) {
                var rect = (RectTransform)ui.CloseButton.transform;
                var point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
                var data = new PointerEventData(EventSystem.current) { position = point };
                var hits = new System.Collections.Generic.List<RaycastResult>(); EventSystem.current.RaycastAll(data, hits);
                Check(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == ui.CloseButton, "the rendered Close button receives pointer input");
            }
            RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            var folder = Path.Combine(Directory.GetCurrentDirectory(), "EnclosureDashboardCaptures"); Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
        } finally { camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera; canvas.planeDistance = oldDistance;
            RenderTexture.active = active; if (image != null) Object.Destroy(image); target.Release(); Object.Destroy(target); end.Invoke(null, null); }
    }
}
