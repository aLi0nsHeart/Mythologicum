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
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Real mouse edges through production placement handlers. Disposable project only.</summary>
[InitializeOnLoad]
public static class PersistentPlacementValidation
{
    private const string Running = "PersistentPlacementValidation.running";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static IEnumerator steps;
    private static BuildModeController park;
    private static Mouse mouse, previousMouse;
    private static Keyboard keyboard, previousKeyboard;
    private static InputSettings inputSettings, previousSettings;
    private static bool previousBackground;
    private static int checks;
    private static double began;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "PersistentPlacementValidationResults.txt");
    private static T Field<T>(string name) => (T)typeof(BuildModeController).GetField(name, Hidden).GetValue(park);
    private static void Set(string name, object value) => typeof(BuildModeController).GetField(name, Hidden).SetValue(park, value);
    private static object Call(string name, params object[] values) => typeof(BuildModeController).GetMethod(name, Hidden).Invoke(park, values);
    private static SquareBuildGrid Grid => Field<SquareBuildGrid>("grid");
    private static BuildingConstruction Buildings => Field<BuildingConstruction>("buildingConstruction");
    private static FenceConstruction Fences => Field<FenceConstruction>("fences");
    private static CreatureWorld Creatures => Field<CreatureWorld>("creatureWorld");
    private static string Tool => Field<object>("tool").ToString();
    private static Vector2Int C(int x, int y) => new Vector2Int(x, y);
    private static readonly Vector2 Offscreen = new Vector2(-100000, -100000);
    private static readonly MethodInfo UpdateInput = typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic,
        null, new[] { typeof(InputUpdateType) }, null);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("PERSISTENT PLACEMENT PASS: " + why); }
    private static void Equal(float expected, float actual, string why)
        => Check(!float.IsNaN(actual) && Mathf.Abs(expected - actual) < .003f, why + "; expected=" + expected + ", actual=" + actual);
    private static void SelectTool(string tool)
        => Call("SelectTool", Enum.Parse(typeof(BuildModeController).GetNestedType("Tool", BindingFlags.NonPublic), tool));
    private static void MouseState(ushort buttons, Vector2? position = null)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState { buttons = buttons, position = position ?? Offscreen });
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        UpdateInput.Invoke(null, new object[] { InputUpdateType.Dynamic });
        mouse.MakeCurrent(); keyboard.MakeCurrent();
    }
    private static void Click(string method, object target)
    {
        MouseState(0); MouseState(1);
        Check(mouse.leftButton.wasPressedThisFrame, "a real left-click edge reaches " + method);
        Physics.SyncTransforms(); Call(method, mouse, target); MouseState(0);
    }
    private static Vector3 EdgePoint(FenceEdge edge) => (Grid.NodePosition(edge.Start) + Grid.NodePosition(edge.End)) * .5f;
    private static void RepeatCells(string tool, string method, Vector2Int first, Vector2Int second, Func<Vector2Int, bool> exists, float cost = 0)
    {
        SelectTool(tool); int history = park.UndoCount; float funds = park.Economy.Balance;
        Click(method, first);
        Check(Tool == tool && exists(first), tool + " stays selected after its first real placement");
        Click(method, second);
        Check(Tool == tool && exists(first) && exists(second), tool + " places another object without selecting its menu again");
        Check(park.UndoCount == history + 2, tool + " records two independent undo actions");
        Equal(funds - 2 * cost, park.Economy.Balance, tool + " charges exactly twice its configured price");
        Click(method, second);
        Check(Tool == tool && park.UndoCount == history + 2, tool + " rejects an occupied location without leaving its mode or recording another action");
        Equal(funds - 2 * cost, park.Economy.Balance, tool + " rejection cannot charge a third time");
    }
    private static BuildingDefinition SmallBuilding(BuildingKind kind)
    {
        var result = Field<BuildingDefinition[]>("buildingCatalog").Single(item => item.kind == kind).Copy();
        result.width = result.depth = 1; result.entranceColumn = 0; result.height = 1;
        result.visualPrefab = null; result.useVisualCatalogFallback = false;
        return result;
    }
    private static void SetupInput()
    {
        previousMouse = Mouse.current; previousKeyboard = Keyboard.current; previousSettings = InputSystem.settings;
        previousBackground = Application.runInBackground;
        inputSettings = Object.Instantiate(previousSettings);
        inputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        inputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = inputSettings; Application.runInBackground = true;
        mouse = InputSystem.AddDevice<Mouse>("Persistent placement mouse validation");
        keyboard = InputSystem.AddDevice<Keyboard>("Persistent placement keyboard validation");
        MouseState(0); EventSystem.current.SetSelectedGameObject(null);
    }
    private static void CleanupInput()
    {
        if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
        if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
        if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
        if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
        if (previousSettings != null) InputSystem.settings = previousSettings;
        Application.runInBackground = previousBackground;
        if (inputSettings != null) Object.Destroy(inputSettings);
    }
    static PersistentPlacementValidation()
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
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "PersistentPlacementValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true); EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 240)
                throw new Exception("Persistent placement preparation failed or validation timed out.");
            if (steps.MoveNext()) return;
            steps = null; CleanupInput(); DeveloperMode.SetEnabled(false);
            File.WriteAllText(Result, "PASS: " + checks + " real mouse placement, repeated construction, route continuation, costs, stock, undo and centralized right-click cancellation checks.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            steps = null; CleanupInput(); DeveloperMode.SetEnabled(false); Debug.LogException(error);
            File.WriteAllText(Result, "FAIL after " + checks + " checks: " + error); EditorApplication.Exit(1);
        }
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions
            { width = 72, depth = 72, seed = 771544, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false;
        park.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0;
        DeveloperMode.SetEnabled(false); park.Visitors.Definition.maximumVisitors = 0;
        Check(ParkSaveStore.SavePath.Contains("PersistentPlacementValidation"), "the fixture uses its own isolated save identity");
        foreach (string name in new[] { "Enrichment trees", "Natural rocks" })
        {
            var group = GameObject.Find(name);
            if (group != null) foreach (var target in group.GetComponentsInChildren<DemolitionTarget>()) target.Demolish();
        }
        GameObject.Find("Prototype Landmarks")?.SetActive(false); Physics.SyncTransforms(); SetupInput();

        var entrance = SmallBuilding(BuildingKind.ParkEntrance); Call("SelectBuilding", entrance);
        Click("ApplyBuilding", C(4, 4));
        Check(Tool == "Building" && Buildings.Network.HasEntrance, "the unique entrance remains in placement mode after being built");
        float afterEntrance = park.Economy.Balance; int entranceHistory = park.UndoCount;
        Click("ApplyBuilding", C(7, 4));
        Check(Tool == "Building" && Buildings.Network.Records.Count == 1 && park.UndoCount == entranceHistory,
            "the unique entrance cannot be duplicated by persistent placement");
        Equal(afterEntrance, park.Economy.Balance, "an invalid second entrance cannot spend money");
        SelectTool("None");
        var progression = park.Progression.Capture(Buildings.Network.Records);
        progression.technologies = park.Progression.Rules.technologies.Select(item => item.id).ToList();
        progression.inventory.RemoveAll(item => item.species == "Chupacabra");
        progression.inventory.Add(new CreatureStock { species = "Chupacabra", count = 4 });
        park.Progression.Restore(progression, Buildings.Network.Records);

        var kiosk = SmallBuilding(BuildingKind.Kiosk); Call("SelectBuilding", kiosk); Set("buildingRotation", 1);
        float kioskFunds = park.Economy.Balance; int kioskHistory = park.UndoCount;
        Click("ApplyBuilding", C(9, 6)); Click("ApplyBuilding", C(12, 6));
        Check(Tool == "Building" && Buildings.Network.Records.Count(item => item.Footprint.Definition.kind == BuildingKind.Kiosk) == 2,
            "two normal buildings can be placed without returning to their catalogue");
        Check(Field<int>("buildingRotation") == 1 && Buildings.Network.Records.Where(item => item.Footprint.Definition.kind == BuildingKind.Kiosk).All(item => item.Footprint.Rotation == 1),
            "repeated placement preserves the selected building orientation");
        Equal(kioskFunds - 2 * kiosk.constructionCost, park.Economy.Balance, "two buildings each charge exactly one construction price");
        Check(park.UndoCount == kioskHistory + 2 && park.UndoLastConstruction(), "each repeated building is a separate reversible construction action");
        Equal(kioskFunds - kiosk.constructionCost, park.Economy.Balance, "undo refunds only the latest repeated building");
        yield return null;
        var expensive = SmallBuilding(BuildingKind.Kiosk); expensive.constructionCost = park.Economy.Balance + 100;
        Call("SelectBuilding", expensive); float beforeRejected = park.Economy.Balance; int beforeRejectedHistory = park.UndoCount;
        Click("ApplyBuilding", C(15, 6));
        Check(Tool == "Building" && park.UndoCount == beforeRejectedHistory, "insufficient funds do not leave the selected construction mode");
        Equal(beforeRejected, park.Economy.Balance, "insufficient funds never create a partial construction charge");

        SelectTool("Path"); int beforePaths = park.UndoCount;
        Click("ApplyPathRoute", C(18, 18)); Click("ApplyPathRoute", C(21, 18));
        Check(Tool == "Path" && !Field<ConstructionRouteSelection<Vector2Int>>("pathSelection").HasStart,
            "finishing a path stretch keeps its tool and resets only the route's click state");
        Click("ApplyPathRoute", C(21, 18)); Click("ApplyPathRoute", C(24, 18));
        Check(Tool == "Path" && Enumerable.Range(18, 7).All(x => Grid.ContentAt(C(x, 18)) == BuildCellContent.Path)
            && park.UndoCount == beforePaths + 2, "a continuation from the previous path endpoint builds a second separately undoable stretch");
        SelectTool("Fence"); int beforeFences = park.UndoCount;
        Click("ApplyFenceRoute", EdgePoint(new FenceEdge(C(18, 24), true)));
        Click("ApplyFenceRoute", EdgePoint(new FenceEdge(C(21, 24), true)));
        Check(Tool == "Fence" && !Field<ConstructionRouteSelection<FenceEdge>>("fenceSelection").HasStart,
            "finishing a fence stretch keeps its tool and resets only route click state");
        Click("ApplyFenceRoute", EdgePoint(new FenceEdge(C(22, 24), true)));
        Click("ApplyFenceRoute", EdgePoint(new FenceEdge(C(25, 24), true)));
        Check(Tool == "Fence" && Enumerable.Range(18, 8).All(x => park.Barriers.HasFence(new FenceEdge(C(x, 24), true)))
            && park.UndoCount == beforeFences + 2, "another contiguous fence stretch needs no catalogue selection");
        SelectTool("Gate"); Click("ApplyGate", EdgePoint(new FenceEdge(C(19, 24), true)));
        Click("ApplyGate", EdgePoint(new FenceEdge(C(23, 24), true)));
        Check(Tool == "Gate" && park.Barriers.IsGate(new FenceEdge(C(19, 24), true)) && park.Barriers.IsGate(new FenceEdge(C(23, 24), true)),
            "staff gates can be placed repeatedly with the same selected tool");

        RepeatCells("Tree", "ApplyTree", C(29, 5), C(32, 5), cell => Field<TreeConstruction>("trees").Occupies(cell));
        RepeatCells("Gravestone", "ApplyGravestone", C(29, 9), C(32, 9), cell => Field<GravestoneConstruction>("graves").Occupies(cell));
        RepeatCells("Scarecrow", "ApplyScarecrow", C(29, 13), C(32, 13), cell => Field<ScarecrowConstruction>("scarecrows").Occupies(cell), Field<ScarecrowConstruction>("scarecrows").Cost);
        RepeatCells("WaterTrough", "ApplyWaterTrough", C(29, 17), C(32, 17), cell => Field<WaterTroughConstruction>("waterTroughs").Occupies(cell), Field<WaterTroughConstruction>("waterTroughs").Cost);
        RepeatCells("Cave", "ApplyCave", C(29, 21), C(32, 21), cell => Field<ShelterConstruction>("shelters").Occupies(cell), Field<ShelterConstruction>("shelters").CaveCost);
        var decoration = Field<DecorationConstruction>("decorations").Get("wooden-sign"); Call("SelectDecoration", decoration);
        int decorationHistory = park.UndoCount; float decorationFunds = park.Economy.Balance;
        Click("ApplyDecoration", C(29, 25)); Click("ApplyDecoration", C(32, 25));
        Check(Tool == "Decoration" && Field<DecorationConstruction>("decorations").Occupies(C(29, 25))
            && Field<DecorationConstruction>("decorations").Occupies(C(32, 25)) && park.UndoCount == decorationHistory + 2,
            "decorations use the same persistent completion flow and independent undo journal");
        Equal(decorationFunds - 2 * decoration.constructionCost, park.Economy.Balance, "decoration repetition charges once per placed item");

        for (int x = 38; x < 49; x++)
        { Check(Fences.TryPlace(new FenceEdge(C(x, 35), true)), "the test pen has a closed lower edge"); Check(Fences.TryPlace(new FenceEdge(C(x, 46), true)), "the test pen has a closed upper edge"); }
        for (int y = 35; y < 46; y++)
        { Check(Fences.TryPlace(new FenceEdge(C(38, y), false)), "the test pen has a closed left edge"); Check(Fences.TryPlace(new FenceEdge(C(49, y), false)), "the test pen has a closed right edge"); }
        Call("SelectViewingWindow"); Click("ApplyViewingWindow", EdgePoint(new FenceEdge(C(40, 35), true)));
        Click("ApplyViewingWindow", EdgePoint(new FenceEdge(C(45, 35), true)));
        Check(Tool == "ViewingWindow" && Buildings.Network.Records.Count(item => item.Footprint.Definition.kind == BuildingKind.ViewingWindow) == 2,
            "fence-mounted viewing rooms remain selected after two real placements");
        var petting = Field<BuildingDefinition[]>("buildingCatalog").Single(item => item.kind == BuildingKind.PettingZoo);
        Call("SelectBuilding", petting); Click("ApplyPettingEntrance", EdgePoint(new FenceEdge(C(40, 46), true)));
        Click("ApplyPettingEntrance", EdgePoint(new FenceEdge(C(45, 46), true)));
        Check(Tool == "Building" && Buildings.Network.Records.Count(item => item.Footprint.Definition.kind == BuildingKind.PettingZoo) == 2,
            "fence-mounted petting entrances keep their selected building after each placement");

        var centre = SmallBuilding(BuildingKind.ExpeditionCentre); Call("SelectBuilding", centre); Click("ApplyBuilding", C(10, 4));
        for (int x = 4; x <= 10; x++) Check(Field<PathConstruction>("paths").TryPlace(C(x, 3)), "public access connects the expedition centre");
        Buildings.Network.Refresh(); var home = Buildings.Network.Records.Single(item => item.Footprint.Definition.kind == BuildingKind.ExpeditionCentre);
        var species = Resources.Load<CreatureDefinition>("Creatures/Chupacabra");
        Call("BeginCreatureDelivery", home, species); Click("ApplyCreatureDelivery", C(53, 8)); Click("ApplyCreatureDelivery", C(56, 8));
        Check(Tool == "DeliverCreature" && park.Deliveries.Deliveries.Count == 2 && park.Progression.Stock(species.name) == 2,
            "one Claim can reserve two individual creature deliveries without reopening holding");
        DeveloperMode.SetEnabled(true); Call("SelectCreature", species); Click("ApplyCreature", C(53, 14)); Click("ApplyCreature", C(56, 14));
        Check(Tool == "Creature" && park.Progression.Stock(species.name) == 2
            && Creatures.Agents.Count(actor => actor.Alive && actor.Definition == species) == 2,
            "developer creature placement repeats without consuming acquired expedition specimens");
        var emptyStock = park.Progression.Capture(Buildings.Network.Records); emptyStock.inventory.Clear();
        park.Progression.Restore(emptyStock, Buildings.Network.Records);
        var palette = Field<ConstructionPalette>("palette"); palette.Refresh(true); palette.Toggle(ConstructionCategory.Creatures);
        var creatureChoices = palette.Root.transform.Find("Creatures Choices").GetComponentsInChildren<Button>(true);
        Check(creatureChoices.Length == Field<CreatureDefinition[]>("creatureCatalog").Count(item => item.manuallyPlaceable)
            && creatureChoices.All(button => button.interactable),
            "every species in the developer catalogue is selectable with zero acquired specimens");
        creatureChoices.Single(button => button.GetComponentInChildren<Text>().text.Contains(species.DisplayName)).onClick.Invoke();
        Check(Tool == "Creature" && Field<CreatureDefinition>("selectedCreature") == species,
            "the real zero-stock species button starts direct developer placement");
        Click("ApplyCreature", C(59, 14)); Click("ApplyCreature", C(62, 14));
        Check(Tool == "Creature" && park.Progression.Stock(species.name) == 0
            && Creatures.Agents.Count(actor => actor.Alive && actor.Definition == species) == 4,
            "zero-stock developer placement repeats without inventing expedition inventory");
        int originalPopulationLimit = Creatures.PopulationLimit;
        try
        {
            Creatures.PopulationLimit = Creatures.Population;
            Check(!Creatures.CanSpawn(species, C(53, 24)) && !Creatures.TrySpawn(species, C(53, 24)),
                "normal creature spawning keeps the population limit while Developer Mode is enabled");
            Click("ApplyCreature", C(65, 14));
            Check(Tool == "Creature" && Creatures.Population > Creatures.PopulationLimit
                && Creatures.Agents.Count(actor => actor.Alive && actor.Definition == species) == 5,
                "direct developer placement can exceed the normal population limit for testing");
            Click("ApplyCreature", C(65, 14));
            Check(Creatures.Agents.Count(actor => actor.Alive && actor.Definition == species) == 5,
                "unlimited developer placement still rejects a location occupied by another creature");
        }
        finally { Creatures.PopulationLimit = originalPopulationLimit; }
        DeveloperMode.SetEnabled(false);
        Check(Tool == "None", "disabling Developer Mode immediately cancels direct creature placement");
        Call("SelectCreature", species);
        Check(Tool == "None", "ordinary play cannot select the unlimited creature placement tool");
        int afterDeveloperPlacement = Creatures.Agents.Count;
        Click("ApplyCreature", C(68, 14));
        Check(Creatures.Agents.Count == afterDeveloperPlacement && park.Progression.Stock(species.name) == 0,
            "a stale direct-placement handler cannot create creatures after Developer Mode is disabled");
        palette.Refresh(true); palette.ToggleBuilding();
        Check(!palette.Root.GetComponentsInChildren<Button>(true).Single(button => button.name == "Creatures (C)").gameObject.activeInHierarchy,
            "ordinary construction hides the unlimited creature catalogue again");
        palette.Close(); Call("BeginCreatureDelivery", home, species);
        // Begin refuses empty inventory; resume the existing saved choice to verify exhausted-preview behavior itself.
        Set("selectedCreature", species); SelectTool("DeliverCreature"); Set("deliveryHome", home);
        Click("ApplyCreatureDelivery", C(59, 8));
        Check(Tool == "DeliverCreature" && park.Deliveries.Deliveries.Count == 2 && park.Progression.Stock(species.name) == 0,
            "empty holding stock blocks another delivery without dismissing the current placement mode");

        var animals = Creatures.Agents.Where(actor => actor.Alive && actor.Definition == species).ToArray();
        var moving = animals[0]; int actorsBeforeMove = Creatures.Agents.Count;
        Check(Creatures.Sedate(moving, 90), "the existing animal can be genuinely sedated for a keeper move command");
        Call("BeginCreatureMove", moving);
        Click("ApplyCreatureMove", C(53, 18));
        Check(Tool == "MoveCreature" && moving.MoveRequestedDestination == C(53, 18),
            "a successful keeper move request retains its selected animal and destination mode");
        Click("ApplyCreatureMove", C(56, 18));
        Check(Tool == "MoveCreature" && moving.MoveRequestedDestination == C(56, 18)
            && Creatures.Agents.Count == actorsBeforeMove && park.Progression.Stock(species.name) == 0,
            "another move click updates the same animal's destination without cloning an animal or consuming stock");
        var carrier = animals[1]; var carrierCell = carrier.Cell; var carrierPosition = carrier.transform.position;
        typeof(CreatureAgent).GetProperty("Cell").SetValue(carrier, moving.Cell);
        carrier.transform.position = moving.transform.position + Vector3.right * .5f;
        Check(Creatures.BeginCarry(moving, carrier), "the blocked move case enters the real carried state");
        Click("ApplyCreatureMove", C(59, 18));
        Check(Tool == "MoveCreature" && moving.CarriedBy == carrier && moving.MoveRequestedDestination == C(56, 18),
            "a carried animal cannot receive another move target and the blocked tool stays selected");
        Creatures.CancelCarry(moving);
        typeof(CreatureAgent).GetProperty("Cell").SetValue(carrier, carrierCell); carrier.transform.position = carrierPosition;
        typeof(CreatureAgent).GetProperty("IsSedated").SetValue(moving, false);
        Click("ApplyCreatureMove", C(59, 18));
        Check(Tool == "MoveCreature" && !moving.IsSedated && Creatures.Agents.Count == actorsBeforeMove,
            "an animal waking up blocks its move preview without leaving the mode or creating another animal");

        foreach (string selected in new[] { "Building", "Path", "Fence", "Gate", "Creature", "Tree", "Gravestone", "MoveCreature", "Terraform", "Scarecrow", "ViewingWindow", "WaterTrough", "Cave", "DeliverCreature", "Decoration", "Demolish" })
        {
            SelectTool(selected);
            Field<ConstructionRouteSelection<Vector2Int>>("pathSelection").Begin(C(18, 18));
            Field<ConstructionRouteSelection<FenceEdge>>("fenceSelection").Begin(new FenceEdge(C(18, 24), true));
            Field<GameObject>("preview").SetActive(true); Field<GameObject>("entrancePreview").SetActive(true);
            MouseState(0); MouseState(2);
            Check(mouse.rightButton.wasPressedThisFrame && (bool)Call("HandlePlacementCancelInput", mouse),
                "the actual right-click edge centrally exits " + selected + " even outside the viewport");
            Check(Tool == "None" && !Field<ConstructionRouteSelection<Vector2Int>>("pathSelection").HasStart
                && !Field<ConstructionRouteSelection<FenceEdge>>("fenceSelection").HasStart && !Field<GameObject>("gridObject").activeSelf
                && !Field<GameObject>("preview").activeSelf && !Field<GameObject>("entrancePreview").activeSelf
                && Field<GameObject>("modelPreview") == null && Field<List<GameObject>>("routePreviews").Count == 0,
                "right-click clears the grid, both route starts and all transient previews for " + selected);
            MouseState(0);
        }
        SelectTool("Path"); Field<ConstructionRouteSelection<Vector2Int>>("pathSelection").Begin(C(18, 18));
        MouseState(0); MouseState(2); Call("LateUpdate");
        Check(Tool == "None" && !Field<ConstructionRouteSelection<Vector2Int>>("pathSelection").HasStart,
            "production LateUpdate handles right-click before rejecting an offscreen pointer");
        MouseState(0);
        var pointerGuard = new GameObject("Persistent placement pointer UI guard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var guardRect = (RectTransform)pointerGuard.transform;
        guardRect.SetParent(SceneTransition.GameplayCanvas.transform, false);
        guardRect.anchorMin = Vector2.zero; guardRect.anchorMax = Vector2.one;
        guardRect.offsetMin = guardRect.offsetMax = Vector2.zero;
        SelectTool("Path"); Field<ConstructionRouteSelection<Vector2Int>>("pathSelection").Begin(C(18, 18));
        var uiPoint = new Vector2(Screen.width * .5f, Screen.height * .5f);
        MouseState(0, uiPoint); Canvas.ForceUpdateCanvases();
        yield return null;
        EventSystem.current.currentInputModule.Process();
        Check(EventSystem.current.IsPointerOverGameObject(), "the real EventSystem sees the injected pointer over a raycastable UI panel");
        MouseState(2, uiPoint); Call("LateUpdate");
        Check(Tool == "None" && !Field<ConstructionRouteSelection<Vector2Int>>("pathSelection").HasStart,
            "production LateUpdate handles right-click before the pointer-over-UI placement guard");
        MouseState(0); pointerGuard.SetActive(false); Object.Destroy(pointerGuard);
        yield return null;
    }
}
