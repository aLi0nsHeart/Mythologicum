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
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Real inspection controls and environmental edits; disposable Unity project only.</summary>
[InitializeOnLoad]
public static class CreatureInspectionValidation
{
    private const string Running = "CreatureInspectionValidation.running";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static IEnumerator steps;
    private static BuildModeController park;
    private static int checks;
    private static double began;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "CreatureInspectionValidationResults.txt");
    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    private static object Call(object owner, string name, params object[] values) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, values);
    private static SquareBuildGrid Grid => Field<SquareBuildGrid>(park, "grid");
    private static BuildingConstruction Buildings => Field<BuildingConstruction>(park, "buildingConstruction");
    private static CreatureWorld Creatures => Field<CreatureWorld>(park, "creatureWorld");
    private static CreatureInspection Inspector => Field<CreatureInspection>(park, "creatureInspection");
    private static EnclosurePresentation Enclosure => Field<EnclosurePresentation>(park, "enclosurePresentation");
    private static EnclosureMap Map => Field<EnclosureMap>(park, "enclosureMap");
    private static Vector2Int C(int x, int y) => new Vector2Int(x, y);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("CREATURE INSPECTION PASS: " + why); }
    private static void Equal(float expected, float actual, string why)
        => Check(!float.IsNaN(actual) && Mathf.Abs(expected - actual) < .003f,
            why + "; expected=" + expected + ", actual=" + actual);
    private static void Click(Button button)
    {
        Check(button != null && button.gameObject.activeInHierarchy && button.interactable,
            "the real action is available: " + (button == null ? "missing" : button.name));
        button.onClick.Invoke(); Canvas.ForceUpdateCanvases();
    }
    private static void Inspect(CreatureAgent actor)
    {
        Call(park, "SelectTool", Enum.ToObject(typeof(BuildModeController).GetNestedType("Tool", BindingFlags.NonPublic), 0));
        Check((bool)Call(park, "TryInspectObject", actor.GetComponent<Collider>()), "actual collider selection opens the creature's inspector");
        Inspector.Refresh(); Canvas.ForceUpdateCanvases();
    }
    private static CreatureAgent Spawn(CreatureDefinition definition, Vector2Int cell)
    {
        Check(Creatures.TrySpawn(definition, cell), "the actual simulation places " + definition.name);
        return Creatures.Agents[Creatures.Agents.Count - 1];
    }
    private static ParkBuildingRecord PlaceBuilding(BuildingKind kind, int x)
    {
        var definition = Field<BuildingDefinition[]>(park, "buildingCatalog").Single(item => item.kind == kind).Copy();
        definition.width = definition.depth = 1; definition.entranceColumn = 0; definition.height = 1;
        definition.visualPrefab = null; definition.useVisualCatalogFallback = false;
        Check(Buildings.TryPlace(new BuildingFootprint(definition, C(x, 4), 0)), "a real " + kind + " supplies the fixture's staff access");
        return Buildings.Network.Records.Last();
    }
    private static void RefreshEnclosure()
    {
        Map.Refresh(Buildings.Network.IsPathConnected); Enclosure.Refresh();
        Canvas.ForceUpdateCanvases();
    }
    private static void Capture(string name, GameObject target, int width = 1280, int height = 720)
    {
        Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "SteampunkUIValidation"));
        var owner = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("SteampunkUIIntegrationValidation", false)).FirstOrDefault(type => type != null);
        Check(owner != null, "the isolated project contains the established GPU capture helper");
        owner.GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { name, target, width, height });
    }
    private static string VisibleCreatureText() => string.Join("\n", Inspector.PanelRect.GetComponentsInChildren<Text>()
        .Where(text => text.isActiveAndEnabled).Select(text => text.text));
    private static void CheckNormal(CreatureAgent animal)
    {
        Check(Inspector.InfoRoot.activeInHierarchy && !Inspector.DeveloperDetailsRoot.activeInHierarchy,
            "ordinary inspection shows the compact info/actions view only");
        Check(Inspector.InfoText.text.Contains(animal.Definition.Origin) && Inspector.InfoText.text.Contains(animal.Definition.DisplayName)
            && Inspector.InfoText.text.Contains(Loc.Enum(animal.Activity)), "normal information contains origin, species and the actual current activity");
        string visible = VisibleCreatureText();
        foreach (var diagnostic in new[] { "Hunger:", "Health:", "Happiness:", "Thirst:", "Energy:", "Fear:", "Agitation:", "Ground suitability:" })
            Check(!visible.Contains(diagnostic), "ordinary creature inspection does not disclose " + diagnostic);
        Check(Inspector.PanelRect.GetComponentsInChildren<ScrollRect>(true).Length == 0,
            "neither ordinary nor hidden creature inspection contains a scrolling field");
        Check(Inspector.PanelRect.GetComponent<CreaturePopupPresentation>() != null && Inspector.PanelRect.rect.height > Inspector.PanelRect.rect.width,
            "creature inspection keeps the requested vertical information frame");
        var skin = Inspector.PanelRect.GetComponent<CreaturePopupPresentation>();
        Check(skin.Definition.font != null && skin.Definition.font.name == "BebasNeue"
            && skin.Definition.contentRect.width > 0 && skin.Definition.contentRect.height > 0
            && skin.Definition.artworkRect.width > 0 && skin.Definition.leftBird != null && skin.Definition.rightBird != null,
            "Unity imports the portrait layout, BebasNeue and both decorative bird sprites");
    }
    static CreatureInspectionValidation()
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
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "CreatureInspectionValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true); EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 300)
                throw new Exception("Creature inspection preparation failed or validation timed out.");
            if (steps.MoveNext()) return;
            steps = null; DeveloperMode.SetEnabled(false);
            File.WriteAllText(Result, "PASS: " + checks + " creature info/actions, live staff availability, encyclopedia, developer pages, enclosure environment and camera checks.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            steps = null; DeveloperMode.SetEnabled(false); Debug.LogException(error);
            File.WriteAllText(Result, "FAIL after " + checks + " checks: " + error); EditorApplication.Exit(1);
        }
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions
            { width = 50, depth = 50, seed = 951147, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false;
        var camera = park.GetComponent<IsometricCameraController>(); camera.enabled = false; Time.timeScale = 0;
        park.Visitors.Definition.maximumVisitors = 0; DeveloperMode.SetEnabled(false);
        Check(ParkSaveStore.SavePath.Contains("CreatureInspectionValidation"), "the fixture owns a separate save identity");
        foreach (string name in new[] { "Enrichment trees", "Natural rocks" })
        {
            var group = GameObject.Find(name);
            if (group != null) foreach (var target in group.GetComponentsInChildren<DemolitionTarget>()) target.Demolish();
        }
        GameObject.Find("Prototype Landmarks")?.SetActive(false); Physics.SyncTransforms();
        PlaceBuilding(BuildingKind.ParkEntrance, 4);
        var mercenaryHome = PlaceBuilding(BuildingKind.MercenaryHQ, 10);
        var keeperHome = PlaceBuilding(BuildingKind.ZookeeperHut, 16);
        var deliveryHome = PlaceBuilding(BuildingKind.ExpeditionCentre, 22);
        for (int x = 4; x <= 22; x++) Check(Field<PathConstruction>(park, "paths").TryPlace(C(x, 3)), "public access is connected at " + C(x, 3));
        Buildings.Network.Refresh();
        var species = Resources.Load<CreatureDefinition>("Creatures/Chupacabra");
        var animal = Spawn(species, C(22, 25)); var retiredAnimal = Spawn(species, C(40, 25));
        Inspect(animal); CheckNormal(animal);
        Check(!Inspector.RetireButton.interactable && !Inspector.SedateButton.interactable,
            "retirement and sedation are greyed out when no matching hired personnel exist");
        Check(Inspector.MoveButton.gameObject.activeInHierarchy && !Inspector.MoveButton.interactable,
            "Move stays visible and disabled while its selected animal is awake");
        Check(!Inspector.DeveloperTabButton.gameObject.activeInHierarchy, "the ordinary player has no developer report button");
        yield return null;
        Capture("Creature-Inspection-Compact", Inspector.PanelRect.gameObject);
        Capture("Creature-Inspection-Compact-1920", Inspector.PanelRect.gameObject, 1920, 1080);

        var stock = park.Progression.Capture(Buildings.Network.Records);
        stock.inventory.RemoveAll(item => item.species == species.name); stock.inventory.Add(new CreatureStock { species = species.name, count = 1 });
        park.Progression.Restore(stock, Buildings.Network.Records);
        Check(park.Deliveries.Request(deliveryHome, species, C(42, 8)), "an actual expedition request supplies a temporary courier");
        park.Deliveries.Tick(.1f); Inspector.Refresh();
        Check(park.Deliveries.Deliveries.Any(order => order.Carrier != null) && park.Personnel.Staff.Count == 0
            && !Inspector.RetireButton.interactable && !Inspector.SedateButton.interactable,
            "temporary courier personnel do not enable mercenary or keeper actions");
        Check(park.Personnel.TryHire(mercenaryHome), "a normal mercenary can be hired through the actual staff system");
        Inspector.Refresh(); Check(Inspector.RetireButton.interactable && !Inspector.SedateButton.interactable,
            "hiring a mercenary enables only its matching creature action");
        Check(park.Personnel.Fire(mercenaryHome), "the actual dismissal removes that mercenary");
        Inspector.Refresh(); Check(!Inspector.RetireButton.interactable, "dismissal immediately disables retirement");
        yield return null;
        Check(park.Personnel.TryHire(mercenaryHome), "another normal mercenary can be hired");
        var mercenary = park.Personnel.Staff.Single(worker => worker.Role == StaffRole.Mercenary);
        mercenary.Actor.Health.Damage(mercenary.Actor.Health.Maximum); Inspector.Refresh();
        Check(!Inspector.RetireButton.interactable && park.Personnel.Staff.Contains(mercenary),
            "a dead worker still awaiting simulation cleanup does not count as available personnel");
        park.Personnel.Fire(mercenaryHome);
        yield return null;
        Check(park.Personnel.TryHire(mercenaryHome) && park.Personnel.TryHire(keeperHome), "both hired roles are available for real action requests");
        Inspector.Refresh(); Check(Inspector.RetireButton.interactable && Inspector.SedateButton.interactable,
            "both actions become enabled when their actual hired roles are present");
        Inspect(retiredAnimal); Click(Inspector.RetireButton);
        Check(retiredAnimal.RetirementRequested && retiredAnimal.Alive && !Inspector.RetireButton.interactable,
            "Retire queues a real staff request for the selected animal without instantly killing it");
        Inspect(animal); Click(Inspector.SedateButton);
        Check(animal.SedationRequested && !animal.IsSedated && !Inspector.SedateButton.interactable,
            "Sedate queues its real keeper request instead of instantly tranquilizing the creature");
        Check(Creatures.Sedate(animal, 90), "the actual simulation can put the selected animal into a sedated state");
        Inspector.Refresh(); Check(Inspector.MoveButton.gameObject.activeInHierarchy && Inspector.MoveButton.interactable,
            "the visible Move action becomes available for a sedated animal");
        Click(Inspector.MoveButton);
        Check(Field<object>(park, "tool").ToString() == "MoveCreature", "Move enters the production location-selection tool");
        Check(park.CloseManagementWindow(), "the location tool can be closed normally"); Inspect(animal);

        float knowledgeBefore = park.Personnel.Research.Progress(species);
        Click(Inspector.EncyclopediaButton);
        var encyclopedia = Field<EncyclopediaPresentation>(park, "encyclopedia");
        Check(encyclopedia.IsOpen && encyclopedia.SelectedSpecies == species,
            "the action opens this exact species' encyclopedia entry without choosing it from a list");
        Equal(knowledgeBefore, park.Personnel.Research.Progress(species), "opening a biography never grants research progress");
        Check(encyclopedia.CreatureArticle.UnlockedStages == park.Personnel.Research.UnlockedStages(species)
            && encyclopedia.CreatureArticle.ResearchNotes == string.Join("\n", Enumerable.Range(1, park.Personnel.Research.UnlockedStages(species))
                .Select(stage => park.Personnel.Research.DiscoveryDescription(species, stage))).Trim(),
            "the direct encyclopedia link respects the current research-gated biography");
        encyclopedia.Close(); Inspect(animal); CheckNormal(animal);

        DeveloperMode.SetEnabled(true); Inspector.Refresh();
        Check(Inspector.DeveloperTabButton.gameObject.activeInHierarchy && !Inspector.DeveloperView,
            "Editor developer mode exposes an optional report without replacing the ordinary view");
        Inspector.ConfigureResearch(_ => string.Join("\n", Enumerable.Range(0, 70).Select(index => "Inspector marker " + index.ToString("D2"))));
        Click(Inspector.DeveloperTabButton);
        Check(Inspector.DeveloperView && Inspector.DeveloperDetailsRoot.activeInHierarchy && !Inspector.InfoRoot.activeInHierarchy
            && Inspector.DetailsPageCount > 1, "long developer diagnostics use explicit text pages");
        var report = new List<string>();
        for (int page = 0; page < Inspector.DetailsPageCount; page++)
        { report.Add(Inspector.DeveloperDetailsText.text); if (page + 1 < Inspector.DetailsPageCount) Click(Inspector.NextDetailsButton); }
        string allPages = System.Text.RegularExpressions.Regex.Replace(string.Join("\n", report), @"\s+", " ");
        foreach (int marker in Enumerable.Range(0, 70)) Check(allPages.Contains("Inspector marker " + marker.ToString("D2")), "developer pagination retains diagnostic line " + marker);
        Check(allPages.Contains("Health:") && allPages.Contains("Hunger:") && allPages.Contains("Thirst:"), "former quantitative creature data remains available through the developer report");
        while (Inspector.PreviousDetailsButton.interactable) Click(Inspector.PreviousDetailsButton);
        yield return null; Capture("Creature-Inspection-Developer", Inspector.PanelRect.gameObject);
        DeveloperMode.SetEnabled(false);
        Check(!Inspector.DeveloperView && !Inspector.DeveloperDetailsRoot.activeInHierarchy && !Inspector.DeveloperTabButton.gameObject.activeInHierarchy,
            "disabling developer mode immediately hides the open report and restores ordinary information");
        Inspector.ConfigureResearch(park.Personnel.Research.Description); CheckNormal(animal);

        camera.RestorePose(Grid.CellCenter(animal.Cell), 45, 18); camera.enabled = true; Inspect(animal);
        for (int frame = 0; frame < 10; frame++) yield return null;
        var corners = new Vector3[4]; Inspector.PanelRect.GetWorldCorners(corners);
        float panelLeft = RectTransformUtility.WorldToScreenPoint(null, corners[0]).x / Screen.width;
        var view = camera.GetComponent<Camera>().WorldToViewportPoint(animal.GetComponent<Collider>().bounds.center);
        Check(camera.IsFollowing && view.z > 0 && view.x > .05f && view.x < panelLeft - .01f
            && view.y > .05f && view.y < .95f,
            "the selected animal remains visible beside its vertical info panel");
        Capture("Creature-Inspection-Camera", Inspector.PanelRect.gameObject); camera.enabled = false; camera.StopFollowing(); Inspector.Select(null);

        var fences = Field<FenceConstruction>(park, "fences");
        for (int x = 18; x < 28; x++) { Check(fences.TryPlace(new FenceEdge(C(x, 18), true)), "closed pen lower edge"); Check(fences.TryPlace(new FenceEdge(C(x, 28), true)), "closed pen upper edge"); }
        for (int y = 18; y < 28; y++) { Check(fences.TryPlace(new FenceEdge(C(18, y), false)), "closed pen left edge"); Check(fences.TryPlace(new FenceEdge(C(28, y), false)), "closed pen right edge"); }
        Enclosure.SetInspecting(true); Enclosure.Select(C(22, 25)); RefreshEnclosure();
        Check(Enclosure.Selected != null && Enclosure.Selected.IsSecured && Enclosure.Stats.Tiles == 100,
            "clicking the enclosure samples its entire real 100-tile region");
        Equal(400, Enclosure.Stats.Area, "total enclosure area is measured in square metres");
        int unchangedStatsRevision = Map.StatsRevision;
        for (int refresh = 0; refresh < 8; refresh++) RefreshEnclosure();
        Check(Map.StatsRevision == unchangedStatsRevision, "unchanged enclosure reports reuse their cached environment sample");
        int initialOpen = Enclosure.Stats.OpenTiles;
        Check(Field<TreeConstruction>(park, "trees").TryPlace(C(19, 19)), "an enrichment tree changes enclosure space");
        RefreshEnclosure(); Check(Enclosure.Stats.TreeCount == 1 && Enclosure.Stats.OpenTiles == initialOpen - 1,
            "tree count and clear open space update after construction without rebuilding the fence");
        Check(Field<GravestoneConstruction>(park, "graves").TryPlace(C(21, 19)), "a grave supplies another physical enclosure feature");
        Check(Field<ScarecrowConstruction>(park, "scarecrows").TryPlace(C(23, 19)), "a scarecrow supplies another physical enclosure feature");
        Check(Field<PathConstruction>(park, "paths").TryPlace(C(19, 21)), "a path occupies enclosure floor area");
        var decorations = Field<DecorationConstruction>(park, "decorations");
        Check(decorations.TryPlace(decorations.Get("wooden-sign"), C(21, 21)), "a decoration occupies enclosure floor area");
        Check(Field<RockConstruction>(park, "rocks").TryPlace(C(23, 21)), "a rock occupies enclosure floor area");
        Check(Field<ShelterConstruction>(park, "shelters").TryPlaceCave(C(25, 21)), "a cave occupies enclosure floor area");
        Check(Field<WaterTroughConstruction>(park, "waterTroughs").TryPlace(C(27, 21)), "a water trough occupies enclosure floor area");
        RefreshEnclosure(); Check(Enclosure.Stats.OpenTiles == initialOpen - 8 && Enclosure.Stats.GravestoneCount == 1 && Enclosure.Stats.ScarecrowCount == 1,
            "open space excludes constructed features, paths and decorative obstacles as well as vegetation");
        Equal(Enclosure.Stats.OpenTiles * 4, Enclosure.Stats.OpenArea, "clear open area uses the same square metre units as total space");
        foreach (var item in new[] { (HabitatBiome.Dirt, C(19, 23)), (HabitatBiome.Thicket, C(21, 23)), (HabitatBiome.Stone, C(23, 23)), (HabitatBiome.Sand, C(25, 23)) })
            Check(Grid.Habitat.PaintBiome(new Vector2(item.Item2.x + .5f, item.Item2.y + .5f), .45f, item.Item1, null, out _), "the actual terrain tool paints " + item.Item1);
        RefreshEnclosure();
        Equal(96, Enclosure.Stats.BiomePercent(HabitatBiome.Grass), "grass percentage describes the whole enclosure rather than the selected animal's perception radius");
        foreach (var biome in new[] { HabitatBiome.Dirt, HabitatBiome.Thicket, HabitatBiome.Stone, HabitatBiome.Sand }) Equal(1, Enclosure.Stats.BiomePercent(biome), "each individually painted ground tile is represented: " + biome);
        Check(Grid.Habitat.AddWater(new Vector2(24.5f, 25.5f), 1.2f, Grid.Origin.y, 1, null, out _), "the enclosure receives actual excavated habitat water");
        Call(park, "RefreshTerrainAttachments"); Physics.SyncTransforms(); RefreshEnclosure();
        int waterTiles = Grid.Habitat.WaterCells.Count(cell => Enclosure.Selected.Cells.Contains(cell));
        Check(waterTiles > 0 && Enclosure.Stats.WaterTiles == waterTiles && Enclosure.Stats.DryTiles == 100 - waterTiles,
            "water and dry ground are reported separately for the selected enclosure");
        Equal(waterTiles * 4, Enclosure.Stats.WaterArea, "water area is measured from the real wet tiles");
        Equal(100, Enum.GetValues(typeof(HabitatBiome)).Cast<HabitatBiome>().Sum(biome => Enclosure.Stats.BiomePercent(biome)), "dry-ground biome percentages add up to one hundred");
        Check(Enclosure.PanelRect.GetComponentsInChildren<ScrollRect>(true).Length == 0 && !Enclosure.PanelRect.GetComponent<UIFramedPanel>().Vertical,
            "enclosure information uses the new horizontal style and has no scrolling field");
        yield return null; Capture("Enclosure-Inspection-Overview", Enclosure.PanelRect.gameObject);
        Capture("Enclosure-Inspection-Overview-1920", Enclosure.PanelRect.gameObject, 1920, 1080);
        Click(Enclosure.GroundButton); yield return null; Capture("Enclosure-Inspection-Ground-Water", Enclosure.PanelRect.gameObject);
        string groundText = Enclosure.InformationText.text;
        for (int page = Enclosure.Page; page + 1 < Enclosure.PageCount; page++) { Click(Enclosure.NextPageButton); groundText += "\n" + Enclosure.InformationText.text; }
        foreach (var biome in Enum.GetValues(typeof(HabitatBiome)).Cast<HabitatBiome>()) Check(groundText.Contains(Loc.Enum(biome)), "the enclosure's ground view exposes " + biome);
        Check(decorations.TryRemove(C(21, 21)), "the ordinary demolition entry point removes an enclosure obstacle");
        int beforeRemoveOpen = Enclosure.Stats.OpenTiles; RefreshEnclosure();
        Check(Enclosure.Stats.OpenTiles == beforeRemoveOpen + 1, "enclosure open space refreshes immediately after obstacle removal");
        int beforeCaveRemoval = Enclosure.Stats.OpenTiles;
        Check(Field<ShelterConstruction>(park, "shelters").TryRemove(C(25, 21)), "the ordinary shelter registry can remove a cave");
        RefreshEnclosure();
        Check(Enclosure.Stats.OpenTiles == beforeCaveRemoval + 1,
            "foreign shelter revisions invalidate the selected enclosure's cached open space");
    }
}
