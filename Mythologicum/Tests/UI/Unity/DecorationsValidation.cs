using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Run only in the disposable Unity project; never edits the designer's scene or save.</summary>
[InitializeOnLoad]
public static class DecorationsValidation
{
    private const string Running = "DecorationsValidation.running";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static IEnumerator steps;
    private static BuildModeController park;
    private static int checks;
    private static double started;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "DecorationsValidationResults.txt");
    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    private static object Call(object owner, string name, params object[] arguments)
        => owner.GetType().GetMethod(name, Hidden).Invoke(owner, arguments);
    private static SquareBuildGrid Grid => Field<SquareBuildGrid>(park, "grid");
    private static BuildingConstruction Buildings => Field<BuildingConstruction>(park, "buildingConstruction");
    private static DecorationConstruction Decorations => Field<DecorationConstruction>(park, "decorations");
    private static ConstructionPalette Palette => Field<ConstructionPalette>(park, "palette");
    private static PathConstruction Paths => Field<PathConstruction>(park, "paths");
    private static Vector2Int C(int x, int y) => new Vector2Int(x, y);
    private static string Tool => Field<object>(park, "tool").ToString();
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("DECORATIONS PASS: " + why); }
    private static void Equal(float expected, float actual, string why)
        => Check(!float.IsNaN(actual) && Mathf.Abs(expected - actual) < .003f,
            why + "; expected=" + expected + ", actual=" + actual);
    private static void Reject(Action action, string why)
    {
        bool rejected = false;
        try { action(); } catch (InvalidDataException) { rejected = true; }
        Check(rejected, why);
    }
    private static Button Button(Transform parent, string name)
        => parent.GetComponentsInChildren<Button>(true).Single(button => button.name == name);
    private static void Click(Button button)
    {
        Check(button != null && button.gameObject.activeInHierarchy && button.interactable,
            "the real construction button is available: " + (button == null ? "missing" : button.name));
        button.onClick.Invoke(); Canvas.ForceUpdateCanvases();
    }
    private static void Select(DecorationItemDefinition item)
    {
        Palette.Close(); Palette.ToggleBuilding();
        Click(Button(GameObject.Find("Building tools").transform, "Decorations"));
        Click(Button(GameObject.Find("Decorations Choices").transform, "Decoration " + item.id));
        Check(Tool == "Decoration" && Field<DecorationItemDefinition>(park, "selectedDecoration")?.id == item.id,
            "the actual decoration choice enters placement for " + item.id);
    }
    private static bool Place(Vector2Int cell, int rotation)
    {
        park.GetType().GetField("buildingRotation", Hidden).SetValue(park, rotation);
        Physics.SyncTransforms(); return (bool)Call(park, "PlaceDecoration", cell);
    }
    private static void Capture(string name, int width = 1280, int height = 720)
    {
        Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "SteampunkUIValidation"));
        var owner = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("SteampunkUIIntegrationValidation", false))
            .FirstOrDefault(type => type != null);
        Check(owner != null, "the isolated project contains the existing GPU capture helper");
        owner.GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null,
            new object[] { name, Palette.Root, width, height });
    }
    private static ParkSaveData Snapshot()
    {
        var saved = park.CapturePark(); park.ValidateSave(saved);
        var copy = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(saved)); park.ValidateSave(copy);
        return copy;
    }
    private static IEnumerator Load(ParkSaveData saved)
    {
        Palette.Close(); Call(park, "SelectTool", Enum.ToObject(typeof(BuildModeController).GetNestedType("Tool", BindingFlags.NonPublic), 0));
        DeveloperMode.SetEnabled(false); ParkSaveStore.Pending = saved; SceneTransition.Load("GameScene");
        yield return null;
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false;
        park.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0;
        park.Visitors.Definition.maximumVisitors = 0;
        Check(!DeveloperMode.Enabled && !park.Economy.UnlimitedFunds,
            "loading decoration saves does not enable developer tools or infinite funds");
    }

    static DecorationsValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); checks = 0; started = EditorApplication.timeSinceStartup; steps = Run();
        };
        EditorApplication.update += TickEditor;
    }
    public static void Start()
    {
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "DecorationsValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true); EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }
    private static void TickEditor()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - started > 240)
                throw new Exception("Decoration preparation failed or validation timed out.");
            if (steps.MoveNext()) return;
            steps = null; DeveloperMode.SetEnabled(false);
            File.WriteAllText(Result, "PASS: " + checks + " construction categories, decoration placement, occupancy, costs, undo, terrain, demolition and actual save/load checks.");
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
            { width = 50, depth = 50, seed = 193102, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false;
        park.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0;
        DeveloperMode.SetEnabled(false); park.Visitors.Definition.maximumVisitors = 0;
        Check(Application.companyName == "MythologicumValidation" && Application.productName == "DecorationsValidation"
            && ParkSaveStore.SavePath.Contains("DecorationsValidation"), "the fixture uses its own isolated save identity");
        foreach (string name in new[] { "Enrichment trees", "Natural rocks" })
        {
            var group = GameObject.Find(name);
            if (group != null) foreach (var target in group.GetComponentsInChildren<DemolitionTarget>()) target.Demolish();
        }
        GameObject.Find("Prototype Landmarks")?.SetActive(false); Physics.SyncTransforms();
        var settings = Resources.Load<DecorationDefinition>("Decorations/DefaultDecorations");
        Check(settings != null && ReferenceEquals(settings, DecorationDefinition.Current) && ReferenceEquals(settings, Decorations.Settings),
            "Unity imports the editable decoration catalogue rather than using a silent fallback");
        Check(settings.decorations != null && settings.decorations.Length >= 2 && settings.decorations.Select(item => item.id).Distinct().Count() == settings.decorations.Length,
            "the imported catalogue has distinct stable decoration IDs");
        var sign = Decorations.Get("wooden-sign"); var lamp = Decorations.Get("streetlamp");
        Check(sign != null && lamp != null && sign.constructionCost > 0 && lamp.constructionCost > 0
            && Loc.Has(sign.displayName) && Loc.Has(lamp.displayName), "sign and streetlamp import real editable prices and localized names");
        var tinyGrid = new SquareBuildGrid(new Vector3(10000, 0, 10000), .25f, 4, 4);
        var tinyRoot = new GameObject("Isolated small-grid decoration probe");
        using (var tiny = new DecorationConstruction(tinyGrid, tinyRoot.transform, Field<Material>(park, "buildingMaterial")))
        {
            Check(tiny.TryPlace(tiny.Get("streetlamp"), C(1, 1)), "the common decoration system supports the minimum configurable square size");
            var collider = tiny.RecordAt(C(1, 1)).Root.GetComponent<BoxCollider>();
            Check(collider.size.x > 0 && collider.size.z > 0 && collider.size.x <= tinyGrid.CellSize && collider.size.z <= tinyGrid.CellSize,
                "small-grid decoration colliders retain positive dimensions inside their reserved tile");
        }
        Object.Destroy(tinyRoot);
        Check(GameInput.DefaultKey(GameplayAction.Attractions) == Key.I && GameInput.DefaultKey(GameplayAction.Decorations) == Key.O
            && GameInput.Name(GameplayAction.Attractions) != GameInput.NameId(GameplayAction.Attractions)
            && GameInput.Name(GameplayAction.Decorations) != GameInput.NameId(GameplayAction.Decorations),
            "the new shortcuts have localized, rebindable action names and distinct default keys");
        Palette.Refresh(false); Palette.ToggleBuilding();
        var tools = GameObject.Find("Building tools");
        var ordinaryCategories = tools.GetComponentsInChildren<Button>().Select(button => button.name).ToArray();
        Check(ordinaryCategories.SequenceEqual(new[]
            { "Buildings (B)", "Enclosures (H)", "Terrain (T)", "Paths (P)", "Fences (F)", "Attractions", "Decorations", "Demolish (X)" }),
            "all eight ordinary construction categories occupy the two rows in their requested order; actual="
                + string.Join(" | ", ordinaryCategories));
        Check(!Button(tools.transform, "Attractions").interactable && !Button(tools.transform, "Decorations").interactable,
            "attractions and decorations require the initial park entrance");
        DeveloperMode.SetEnabled(true); Palette.Refresh(false);
        Check(tools.GetComponentsInChildren<Button>().Length == 9 && Button(tools.transform, "Creatures (C)").gameObject.activeInHierarchy,
            "developer mode adds its creature catalogue without losing any ordinary category");
        DeveloperMode.SetEnabled(false); Palette.Refresh(false); Palette.Close();

        var entrance = Field<BuildingDefinition[]>(park, "buildingCatalog").Single(item => item.kind == BuildingKind.ParkEntrance).Copy();
        entrance.width = entrance.depth = 1; entrance.entranceColumn = 0; entrance.height = 1;
        entrance.visualPrefab = null; entrance.useVisualCatalogFallback = false;
        Check(Buildings.TryPlace(new BuildingFootprint(entrance, C(4, 4), 0)), "the actual placer creates the fixture's park entrance");
        for (int x = 4; x <= 19; x++) Check(Paths.TryPlace(C(x, 3)), "a clear visitor path is laid at " + C(x, 3));
        Buildings.Network.Refresh(); Palette.Refresh(true);
        var layout = UILayoutSettings.Current;
        float oldCompactThreshold = layout.compactThreshold;
        layout.compactThreshold = 0;
        DeveloperMode.SetEnabled(true); Palette.Refresh(true); Palette.Toggle(ConstructionCategory.Decorations);
        var developerMenu = (RectTransform)tools.transform;
        var developerChoices = (RectTransform)GameObject.Find("Decorations Choices").transform;
        Check(developerChoices.anchoredPosition.y >= developerMenu.anchoredPosition.y + developerMenu.rect.height,
            "the developer-only third category row does not overlap its construction choices");
        layout.compactThreshold = oldCompactThreshold;
        DeveloperMode.SetEnabled(false); Palette.Refresh(true); Palette.Close();
        Palette.Toggle(ConstructionCategory.Buildings);
        Check(!GameObject.Find("Buildings Choices").GetComponentsInChildren<Button>().Any(button => button.name == "Attractions"),
            "the building list no longer contains a nested Attractions button");
        Click(Button(tools.transform, "Attractions"));
        Check(GameObject.Find("Attractions Choices") != null && GameObject.Find("Buildings Choices") == null
            && GameObject.Find("Attractions Choices").GetComponentsInChildren<Button>().Length > 1,
            "the top-level attraction button opens its existing research-aware attraction catalogue");
        Click(Button(tools.transform, "Decorations"));
        Check(GameObject.Find("Decorations Choices") != null && GameObject.Find("Attractions Choices") == null,
            "the decoration category replaces the attraction flyout without stacking panels");
        Check(Palette.Root.GetComponentsInChildren<ScrollRect>(true).Length == 0, "construction categories and decoration choices have no scrolling fields");
        yield return null; Capture("Construction-Categories-Decorations"); Capture("Construction-Categories-Decorations-1920", 1920, 1080);

        Select(sign); int historyBefore = park.UndoCount; float startingFunds = park.Economy.Balance;
        Check(!Place(C(7, 3), 0) && !Place(C(4, 4), 0) && !Place(C(-1, 0), 0),
            "paths, buildings and off-map cells reject decoration placement");
        Equal(startingFunds, park.Economy.Balance, "invalid decoration destinations cannot spend money");
        Check(park.UndoCount == historyBefore && Decorations.Records.Count == 0,
            "rejected decoration placements create no object or construction history");
        var originalIncome = park.Economy.Income; var originalExpenses = park.Economy.Expenses; var originalFinance = park.Economy.CaptureFinance();
        park.Economy.Restore(0, originalIncome, originalExpenses, false);
        Check(!Place(C(8, 4), 1) && Decorations.Records.Count == 0 && park.UndoCount == historyBefore,
            "insufficient funds reject decoration placement without spawning a free object or undo receipt");
        Equal(0, park.Economy.Balance, "an unaffordable placement cannot create debt");
        park.Economy.Restore(startingFunds, originalIncome, originalExpenses, false); park.Economy.RestoreFinance(originalFinance);
        Check(Place(C(8, 4), 1), "the real decoration tool places its first sign beside the path");
        Equal(startingFunds - sign.constructionCost, park.Economy.Balance, "placing a decoration charges exactly its editable construction price");
        var signRecord = Decorations.RecordAt(C(8, 4));
        Check(signRecord != null && signRecord.Definition.id == sign.id && signRecord.Rotation == 1 && Tool == "Decoration",
            "placed decoration records preserve their stable ID and quarter-turn while repeat placement remains active");
        Equal(0, Quaternion.Angle(Quaternion.Euler(0, -90, 0), signRecord.Root.transform.rotation), "the sign's visual follows placement rotation");
        Check(signRecord.Root.GetComponentsInChildren<Renderer>().Length > 0 && signRecord.Root.GetComponent<DemolitionTarget>() != null,
            "the placed sign has real visible geometry and the shared demolition component");
        Check(Grid.ContentAt(C(8, 4)) == BuildCellContent.Building && !Grid.IsAvailable(C(8, 4))
            && !new StaffNavigation(Grid, park.Barriers).IsWalkable(C(8, 4)),
            "decoration occupancy blocks construction and ordinary staff movement through its cell");
        Check(!Paths.TryPlace(C(8, 4)) && !Decorations.CanPlace(lamp, C(8, 4)),
            "later paths and decorations cannot overwrite the placed sign");
        Check(park.UndoCount == historyBefore + 1 && park.UndoLastConstruction(), "decoration placement participates in the real construction undo journal");
        Check(Decorations.RecordAt(C(8, 4)) == null && Grid.IsAvailable(C(8, 4)), "undo releases the decoration's logical occupancy");
        Equal(startingFunds, park.Economy.Balance, "undo refunds the one construction charge");
        Check(!park.UndoLastConstruction(), "the same decoration receipt cannot be refunded a second time");
        Equal(startingFunds, park.Economy.Balance, "repeated undo preserves the refunded balance");

        Select(sign); Check(Place(C(8, 4), 1), "a sign can be placed again after undo");
        Select(lamp); Check(Place(C(12, 4), 3), "the streetlamp uses the same placement workflow with an independent orientation");
        var lampRecord = Decorations.RecordAt(C(12, 4));
        Check(lampRecord != null && lampRecord.Root.GetComponentsInChildren<Renderer>().Length > 0
            && lampRecord.Root.GetComponentsInChildren<Light>().All(light => light.shadows == LightShadows.None),
            "the lamp is visible and adds no shadow-casting realtime light");
        Equal(0, Quaternion.Angle(Quaternion.Euler(0, -270, 0), lampRecord.Root.transform.rotation), "the lamp keeps its requested orientation");
        Equal(startingFunds - sign.constructionCost - lamp.constructionCost, park.Economy.Balance,
            "separate decoration purchases each charge their own catalogue price once");
        var trees = Field<TreeConstruction>(park, "trees");
        Check(trees.TryPlace(C(24, 18)), "a real tree supplies a foreign-occupancy rejection case");
        Check(!Place(C(24, 18), 0), "decoration placement rejects an enrichment tree even though trees are not building tiles");
        Check(Field<RockConstruction>(park, "rocks").TryPlace(C(26, 18)), "a real generated rock supplies a solid obstacle rejection case");
        Check(!Place(C(26, 18), 0), "decoration placement rejects a physical rock instead of filtering out its ground-mesh collider");
        var occupiedCost = park.Economy.Balance;
        Check(!Place(Buildings.Network.Entrance.Footprint.AccessCell, 0), "decoration placement cannot obstruct a building's dedicated entrance");
        Equal(occupiedCost, park.Economy.Balance, "foreign objects and dedicated entrances cannot cause partial charges");

        var heights = Grid.Terrain.Capture().heights;
        for (int x = 8; x <= 9; x++) for (int y = 4; y <= 5; y++) heights[y * (Grid.Width + 1) + x] += .35f;
        Grid.Terrain.ImportHeights(heights);
        foreach (var record in Buildings.Network.Records)
            if (record.Footprint.RequiresFoundation) Check(Grid.Terrain.RegisterFoundation(record, record.Footprint), "the isolated height import preserves the existing building foundation");
        Call(park, "RefreshTerrainAttachments"); Physics.SyncTransforms();
        Equal(Grid.CellCenter(C(8, 4)).y, Decorations.RecordAt(C(8, 4)).Root.transform.position.y,
            "terrain attachment refresh places the decoration on the changed ground height");
        Check(Grid.GroundWalkable(C(9, 4)) && Decorations.CanPlace(lamp, C(9, 4)),
            "a gentle real terrain slope remains available for decoration placement above its surface collider");
        Check(Grid.Habitat.AddWater(new Vector2(32.5f, 26.5f), 2.5f, Grid.Origin.y, 2, null, out _),
            "the real habitat system creates a water-placement rejection case");
        Call(park, "RefreshTerrainAttachments"); Physics.SyncTransforms();
        var water = Grid.Habitat.WaterCells.First();
        Select(lamp); float beforeWater = park.Economy.Balance;
        Check(!Place(water, 0), "ordinary decorations reject underwater cells");
        Equal(beforeWater, park.Economy.Balance, "water rejection preserves the player's funds");

        Check(Place(C(16, 4), 0), "a third decoration is available to test ordinary demolition");
        var demolished = Decorations.RecordAt(C(16, 4)); float beforeDemolition = park.Economy.Balance;
        Check(demolished.Root.GetComponent<DemolitionTarget>().Demolish(), "the standard demolition entry point removes a streetlamp");
        Check(!Decorations.Occupies(C(16, 4)) && Grid.IsAvailable(C(16, 4)), "demolition removes the registry record and frees the tile immediately");
        Equal(beforeDemolition, park.Economy.Balance, "ordinary demolition does not manufacture an undo refund");
        Check(Paths.TryPlace(C(16, 4)), "another construction tool can reuse the demolished decoration tile");
        Call(park, "SelectTool", Enum.ToObject(typeof(BuildModeController).GetNestedType("Tool", BindingFlags.NonPublic), 0));
        Palette.Close(); park.GetComponent<IsometricCameraController>().RestorePose(Grid.CellCenter(C(10, 4)), 45, 18);
        yield return null; Capture("Decorated-Park");

        var saved = Snapshot();
        Check(saved.decorations.Count == 2 && saved.decorations.Any(item => item.id == sign.id && item.cell == C(8, 4) && item.rotation == 1)
            && saved.decorations.Any(item => item.id == lamp.id && item.cell == C(12, 4) && item.rotation == 3),
            "saves retain only surviving decorations with stable catalogue IDs and quarter-turn rotations");
        var malformed = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(saved)); malformed.decorations.Add(malformed.decorations[0]);
        Reject(() => park.ValidateSave(malformed), "duplicate saved decoration occupancy is rejected");
        malformed = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(saved)); malformed.decorations[0].id = "missing-decoration";
        Reject(() => park.ValidateSave(malformed), "unknown saved decoration IDs are rejected");
        malformed = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(saved)); malformed.decorations[0].rotation = 4;
        Reject(() => park.ValidateSave(malformed), "out-of-range saved decoration rotations are rejected");
        malformed = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(saved)); malformed.decorations[0].cell = saved.paths[0];
        Reject(() => park.ValidateSave(malformed), "saved decorations cannot overlap paths");
        malformed = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(saved)); malformed.decorations[0].cell = water;
        Reject(() => park.ValidateSave(malformed), "saved decorations cannot sit underwater");
        var loaded = Load(saved); while (loaded.MoveNext()) yield return loaded.Current;
        Check(Decorations.Records.Count == 2 && Decorations.RecordAt(C(8, 4))?.Definition.id == "wooden-sign"
            && Decorations.RecordAt(C(12, 4))?.Definition.id == "streetlamp", "an actual scene load reconstructs both decorations exactly once");
        Check(Decorations.RecordAt(C(8, 4)).Rotation == 1 && Decorations.RecordAt(C(12, 4)).Rotation == 3,
            "loaded decorations keep their independently chosen rotations");
        Equal(saved.balance, park.Economy.Balance, "loading decorations does not purchase them again");
        Equal(Grid.CellCenter(C(8, 4)).y, Decorations.RecordAt(C(8, 4)).Root.transform.position.y,
            "loading reconstructs decoration placement at the saved terrain height");
        Check(!new StaffNavigation(Grid, park.Barriers).IsWalkable(C(8, 4)) && !Paths.TryPlace(C(12, 4)),
            "loaded decorations restore navigation and construction occupancy");
        var legacy = Snapshot(); legacy.decorations = null;
        var loadedLegacy = Load(legacy); while (loadedLegacy.MoveNext()) yield return loadedLegacy.Current;
        Check(Decorations.Records.Count == 0 && Grid.IsAvailable(C(8, 4)) && Grid.IsAvailable(C(12, 4)),
            "legacy parks without decoration fields load without phantom objects or occupied tiles");
        Equal(legacy.balance, park.Economy.Balance, "legacy decoration omission leaves existing park money untouched");
    }
}
