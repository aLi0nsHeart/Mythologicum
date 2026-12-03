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

/// <summary>Run only in the disposable Unity project. Exercises claims, physical couriers and actual scene loads.</summary>
[InitializeOnLoad]
public static class CreatureDeliveryValidation
{
    private const string Running = "CreatureDeliveryValidation.running";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static IEnumerator steps;
    private static BuildModeController park;
    private static int checks;
    private static double started;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "CreatureDeliveryValidationResults.txt");
    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    private static object Call(object owner, string name, params object[] arguments)
        => owner.GetType().GetMethod(name, Hidden).Invoke(owner, arguments);
    private static SquareBuildGrid Grid => Field<SquareBuildGrid>(park, "grid");
    private static BuildingConstruction Buildings => Field<BuildingConstruction>(park, "buildingConstruction");
    private static CreatureWorld Creatures => Field<CreatureWorld>(park, "creatureWorld");
    private static BuildingInspection Inspector => Field<BuildingInspection>(park, "buildingInspection");
    private static CreatureDeliveryWorld World => park.Deliveries;
    private static CreatureDefinition Chupacabra => Resources.Load<CreatureDefinition>("Creatures/Chupacabra");
    private static ParkBuildingRecord Home(int column = 6) => Buildings.Network.Records.Single(record =>
        record.Footprint.Definition.kind == BuildingKind.ExpeditionCentre && record.Footprint.Anchor.x == column);
    private static Vector2Int C(int x, int y) => new Vector2Int(x, y);
    private static string Tool => Field<object>(park, "tool").ToString();
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("CREATURE DELIVERY PASS: " + why); }
    private static void Equal(float expected, float actual, string why)
        => Check(!float.IsNaN(actual) && Mathf.Abs(expected - actual) < .003f, why + "; expected=" + expected + ", actual=" + actual);
    private static void Reject(Action action, string why)
    {
        bool rejected = false;
        try { action(); } catch (InvalidDataException) { rejected = true; }
        Check(rejected, why);
    }
    private static void Click(Button button)
    {
        Check(button != null && button.gameObject.activeInHierarchy && button.interactable,
            "the real holding control is available: " + (button == null ? "missing" : button.name));
        button.onClick.Invoke(); Canvas.ForceUpdateCanvases();
    }
    private static void Inspect(ParkBuildingRecord home)
    {
        Inspector.SetInspecting(true); Inspector.Select(home);
        UIThemeApplicator.ApplyAll(SceneTransition.GameplayCanvas); Canvas.ForceUpdateCanvases(); Inspector.Refresh();
    }
    private static CreatureHoldingRow HoldingRow(string id)
    {
        for (int page = 0; Inspector.PreviousHoldingButton.interactable && page < 100; page++) Click(Inspector.PreviousHoldingButton);
        for (int page = 0; page < 100; page++)
        {
            var row = Inspector.HoldingRows.FirstOrDefault(item => item.Species.name == id);
            if (row != null) return row;
            if (!Inspector.NextHoldingButton.interactable) break;
            Click(Inspector.NextHoldingButton);
        }
        throw new Exception("Acquired species is not reachable in expedition holding: " + id);
    }
    private static void Claim(Vector2Int destination)
    {
        Inspect(Home()); var row = HoldingRow(Chupacabra.name); int stock = park.Progression.Stock(Chupacabra.name);
        Click(row.ClaimButton);
        Check(Tool == "DeliverCreature" && park.Progression.Stock(Chupacabra.name) == stock,
            "claim enters destination selection without consuming inventory");
        Check((bool)Call(park, "ConfirmCreatureDelivery", destination), "the real confirmation accepts its reachable destination");
        Check(Tool == "DeliverCreature" && park.Progression.Stock(Chupacabra.name) == stock - 1,
            "confirming reserves exactly one specimen and keeps the destination tool ready for another claim");
    }
    private static void Tick(float seconds)
    {
        for (float elapsed = 0; elapsed < seconds; elapsed += .1f)
        { Creatures.Tick(.1f); World.Tick(.1f); }
    }
    private static bool Until(Func<bool> predicate, float seconds)
    {
        for (float elapsed = 0; elapsed < seconds; elapsed += .1f)
        { if (predicate()) return true; Tick(.1f); }
        return predicate();
    }
    private static void QuietSpecies()
    {
        // Isolate transport from autonomous hunting/escape decisions in this disposable fixture.
        var species = Chupacabra;
        species.hungerPerSecond = species.energyDrainPerSecond = species.damage = 0;
        species.walkSpeed = species.runSpeed = 0;
        species.randomEscapeChance = species.hungryEscapeChance = species.agitatedEscapeChance = species.crowdedEscapeChance = 0;
    }
    private static int ReleasedAnimals => Creatures.Agents.Count(actor => actor.Alive && actor.Definition.name == Chupacabra.name
        && !Field<bool>(actor, "ExternallyControlled") && !World.IsCargo(actor));
    private static void Conservation(int total, string context)
    {
        int stock = park.Progression.Stock(Chupacabra.name);
        int reserved = World.Deliveries.Count(order => order.Definition.name == Chupacabra.name && order.Phase != CreatureDeliveryPhase.Returning);
        Check(stock + reserved + ReleasedAnimals == total,
            context + " accounts for every creature exactly once; stock=" + stock + ", reserved=" + reserved + ", released=" + ReleasedAnimals);
        Check(park.Personnel.Staff.Count == 0 && Buildings.Network.Records.All(record => record.HiredCount == 0),
            context + " creates no normal staff or employee salaries");
    }
    private static ParkSaveData Snapshot()
    {
        var saved = park.CapturePark(); park.ValidateSave(saved);
        var copy = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(saved)); park.ValidateSave(copy);
        return copy;
    }
    private static IEnumerator Load(ParkSaveData saved)
    {
        Inspector.Select(null); Call(park, "SelectTool", Enum.ToObject(typeof(BuildModeController).GetNestedType("Tool", BindingFlags.NonPublic), 0));
        DeveloperMode.SetEnabled(false); ParkSaveStore.Pending = saved; SceneTransition.Load("GameScene");
        yield return null;
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false;
        park.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0;
        park.Visitors.Definition.maximumVisitors = 0; QuietSpecies();
        Check(!DeveloperMode.Enabled && !park.Economy.UnlimitedFunds, "delivery scene loads never enable developer tools or infinite funds");
    }
    private static void Capture(string name, int width = 1280, int height = 720)
    {
        Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "SteampunkUIValidation"));
        var owner = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("SteampunkUIIntegrationValidation", false))
            .FirstOrDefault(type => type != null);
        Check(owner != null, "the isolated project contains the existing GPU capture helper");
        owner.GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null,
            new object[] { name, Field<GameObject>(Inspector, "panel"), width, height });
    }

    static CreatureDeliveryValidation()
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
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "CreatureDeliveryValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true); EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }
    private static void TickEditor()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - started > 360)
                throw new Exception("Creature delivery preparation failed or validation timed out.");
            if (steps.MoveNext()) return;
            steps = null; DeveloperMode.SetEnabled(false);
            File.WriteAllText(Result, "PASS: " + checks + " creature holding, claims, physical courier, routing, stock conservation and actual save/load checks.");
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
            { width = 50, depth = 50, seed = 771122, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false;
        park.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0;
        DeveloperMode.SetEnabled(false); park.Visitors.Definition.maximumVisitors = 0; QuietSpecies();
        Check(Application.companyName == "MythologicumValidation" && Application.productName == "CreatureDeliveryValidation"
            && ParkSaveStore.SavePath.Contains("CreatureDeliveryValidation"), "the fixture uses its own isolated save identity");
        foreach (string name in new[] { "Enrichment trees", "Natural rocks" })
        {
            var group = GameObject.Find(name);
            if (group != null) foreach (var target in group.GetComponentsInChildren<DemolitionTarget>()) target.Demolish();
        }
        GameObject.Find("Prototype Landmarks")?.SetActive(false); Physics.SyncTransforms();
        var definitions = Field<BuildingDefinition[]>(park, "buildingCatalog");
        foreach (var item in new[] { (BuildingKind.ParkEntrance, 2), (BuildingKind.ExpeditionCentre, 6), (BuildingKind.ExpeditionCentre, 10) })
        {
            var definition = definitions.Single(profile => profile.kind == item.Item1).Copy();
            definition.width = definition.depth = 1; definition.entranceColumn = 0; definition.height = 1;
            definition.visualPrefab = null; definition.useVisualCatalogFallback = false;
            Check(Buildings.TryPlace(new BuildingFootprint(definition, C(item.Item2, 3), 0)), "the actual placer creates " + item.Item1);
        }
        var paths = Field<PathConstruction>(park, "paths");
        for (int x = 2; x <= 10; x++) Check(paths.TryPlace(C(x, 2)), "public entrance access is placed at " + C(x, 2));
        Buildings.Network.Refresh(); Check(Home().IsOpen && Home(10).IsOpen, "both expedition centres have real park-entrance access");
        var tuning = Resources.Load<CreatureDeliveryDefinition>("Progression/CreatureDeliverySettings");
        Check(tuning != null && ReferenceEquals(tuning, CreatureDeliveryDefinition.Current) && tuning.maxConcurrentPerCentre == 1
            && tuning.walkSpeed > 0 && tuning.transportSedationSeconds > 0,
            "Unity imports the editable courier settings and one-active-courier-per-centre default");

        var palette = Field<ConstructionPalette>(park, "palette"); palette.Refresh(true); palette.ToggleBuilding();
        var debugButton = palette.Root.GetComponentsInChildren<Button>(true).Single(button => button.name == "Creatures (C)");
        Check(!debugButton.gameObject.activeInHierarchy, "ordinary construction no longer shows the complete creature catalogue");
        DeveloperMode.SetEnabled(true); palette.Refresh(true);
        Check(debugButton.gameObject.activeInHierarchy, "the full direct-placement catalogue is retained only as an Editor developer tool");
        DeveloperMode.SetEnabled(false); palette.Refresh(true); palette.Close();

        Inspect(Home());
        Check(Inspector.HoldingRoot.activeInHierarchy && Inspector.HoldingRows.Count == 0,
            "an empty expedition centre shows holding rather than every zero-stock species");
        Check(Field<GameObject>(Inspector, "panel").GetComponentsInChildren<ScrollRect>(true).Length == 0,
            "the holding panel contains no scrolling text or lists");
        var source = park.Progression.Capture(Buildings.Network.Records); source.inventory.Clear();
        var acquired = new List<CreatureDefinition> { Chupacabra };
        acquired.AddRange(Field<CreatureDefinition[]>(park, "creatureCatalog").Where(profile => profile.manuallyPlaceable && !profile.IsDomestic
            && profile.name != Chupacabra.name).Take(7));
        foreach (var profile in acquired) source.inventory.Add(new CreatureStock { species = profile.name, count = profile.name == Chupacabra.name ? 5 : 1 });
        park.Progression.Restore(source, Buildings.Network.Records); Inspect(Home());
        Check(Inspector.HoldingPageCount == 2, "eight acquired species use explicit holding pages rather than an overcrowded build flyout");
        var seen = new HashSet<string>();
        for (int page = 0; page < 2; page++)
        {
            foreach (var row in Inspector.HoldingRows)
            {
                Check(seen.Add(row.Species.name) && row.AvailableCount > 0 && row.ClaimButton.interactable,
                    "the visible holding card belongs to an acquired, claimable species: " + row.Species.name);
                Check(row.NameText.text.Contains(row.Species.DisplayName) && !string.IsNullOrWhiteSpace(row.CountText.text),
                    "the holding card shows its own localized species and stock");
            }
            if (page == 0) Click(Inspector.NextHoldingButton);
        }
        Check(seen.SetEquals(acquired.Select(profile => profile.name)), "holding pages expose only the eight actual acquisitions");
        Check(!Inspector.NextHoldingButton.interactable, "holding paging stops at the last acquired species");
        Inspect(Home(10)); Check(HoldingRow(Chupacabra.name).AvailableCount == 5, "expedition centres share the park's existing specimen inventory");
        Inspect(Home()); HoldingRow(Chupacabra.name);
        yield return null;
        Capture("Creature-Holding", 1280, 720);
        yield return null;
        Capture("Creature-Holding-1920", 1920, 1080);

        int balanceBefore = park.Progression.Stock(Chupacabra.name);
        Click(HoldingRow(Chupacabra.name).ClaimButton);
        Check(Tool == "DeliverCreature" && park.Progression.Stock(Chupacabra.name) == balanceBefore && World.Deliveries.Count == 0,
            "pressing Claim creates only a destination preview, with no stock reservation or spawned mercenary");
        Check(park.CloseManagementWindow() && Tool == "None" && park.Progression.Stock(Chupacabra.name) == balanceBefore,
            "Escape cancels the claim preview without losing a specimen");
        Inspect(Home()); Click(HoldingRow(Chupacabra.name).ClaimButton);
        Check(!(bool)Call(park, "ConfirmCreatureDelivery", Home().Footprint.Anchor) && park.Progression.Stock(Chupacabra.name) == 5,
            "a building-occupied destination cannot consume a held creature");
        park.CloseManagementWindow();
        var fences = Field<FenceConstruction>(park, "fences");
        for (int x = 18; x < 24; x++) { Check(fences.TryPlace(new FenceEdge(C(x, 14), true)), "pen bottom fence"); Check(fences.TryPlace(new FenceEdge(C(x, 20), true)), "pen top fence"); }
        for (int y = 14; y < 20; y++) { Check(fences.TryPlace(new FenceEdge(C(18, y), false)), "pen left fence"); Check(fences.TryPlace(new FenceEdge(C(24, y), false)), "pen right fence"); }
        Check(!World.CanDeliver(Home(), Chupacabra, C(21, 17)), "a sealed enclosure needs a staff gate or opening before courier delivery");
        var gate = new FenceEdge(C(18, 17), false);
        Check(fences.TryPlaceGate(gate) && World.CanDeliver(Home(), Chupacabra, C(21, 17)), "a real staff gate supplies a physical route into the enclosure");
        int originalLimit = Creatures.PopulationLimit; Creatures.PopulationLimit = 0;
        Check(!World.Request(Home(), Chupacabra, C(21, 17)) && park.Progression.Stock(Chupacabra.name) == 5,
            "population-limit failure preserves the creature and creates no delivery");
        Creatures.PopulationLimit = originalLimit;

        Claim(C(21, 17)); Claim(C(22, 17)); Conservation(5, "two accepted reservations");
        Inspect(Home()); var inTransit = HoldingRow(Chupacabra.name);
        Check(inTransit.AvailableCount == 3 && inTransit.DeliveryCount == 2, "holding distinguishes three available specimens from two confirmed deliveries");
        var queued = Snapshot();
        Check(queued.creatureDeliveries.Count == 2 && queued.creatureDeliveries.All(item => item.phase == CreatureDeliveryPhase.Queued
            && !item.hasCourier && !item.hasCargo) && queued.staff.Count == 0 && queued.creatures.Count == 0,
            "queued orders save as reservations without inventing staff or duplicate creature actors");
        var malformed = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(queued));
        malformed.creatureDeliveries.Add(malformed.creatureDeliveries[0]); Reject(() => park.ValidateSave(malformed), "duplicate saved delivery IDs are rejected");
        malformed = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(queued)); malformed.nextCreatureDeliveryId = 0;
        Reject(() => park.ValidateSave(malformed), "saved delivery IDs cannot exceed their persisted counter");
        var loadQueued = Load(queued); while (loadQueued.MoveNext()) yield return loadQueued.Current;
        Check(park.Progression.Stock(Chupacabra.name) == 3 && World.Deliveries.Count == 2,
            "an actual scene load restores queued reservations without reserving inventory again");
        Conservation(5, "queued save load");
        Check(Until(() => World.Deliveries.Any(order => order.Phase == CreatureDeliveryPhase.Outbound && order.Cargo != null), 10),
            "a queued delivery spawns its temporary mercenary and visible carried creature");
        Check(World.Deliveries.Count(order => order.Carrier != null) == 1,
            "the second order stays queued instead of spawning another courier at the same centre");
        var carrying = World.Deliveries.First(order => order.Phase == CreatureDeliveryPhase.Outbound);
        Check(carrying.Cargo.CarriedBy == carrying.Carrier && carrying.Cargo.IsSedated && carrying.Carrier.GetComponent<StaffAgent>() == null,
            "the acquired creature uses the normal physical carried state with a temporary mercenary rather than hired staff");
        var beforePosition = carrying.Carrier.transform.position; Tick(.1f);
        var delta = carrying.Carrier.transform.position - beforePosition;
        Check(new Vector2(delta.x, delta.z).magnitude > .001f
            && new Vector2(delta.x, delta.z).magnitude <= tuning.walkSpeed * .1f + .02f
            && carrying.Carrier.Cell != carrying.Destination,
            "the mercenary advances physically at its configured speed instead of teleporting to the drop-off");
        var outbound = Snapshot();
        Check(outbound.creatureDeliveries.Count(item => item.phase == CreatureDeliveryPhase.Outbound && item.hasCourier && item.hasCargo) == 1
            && outbound.creatures.Count == 0 && outbound.staff.Count == 0,
            "a carried specimen and its courier are serialized once inside the outbound order");
        var loadOutbound = Load(outbound); while (loadOutbound.MoveNext()) yield return loadOutbound.Current;
        carrying = World.Deliveries.First(order => order.Phase == CreatureDeliveryPhase.Outbound);
        Check(carrying.Cargo.CarriedBy == carrying.Carrier && park.Progression.Stock(Chupacabra.name) == 3,
            "the actual outbound save load reattaches cargo without creating another specimen or charging stock again");
        Conservation(5, "outbound save load");
        // Close the gate by replacing its layout entry with a solid segment; the saved route must not bypass it.
        var layout = park.Barriers; Check(layout.TryRemove(gate) && layout.TryAdd(gate, FenceKind.Heavy), "a route can become blocked after dispatch");
        Tick(8);
        Check(carrying.Phase == CreatureDeliveryPhase.Outbound && carrying.Cargo.CarriedBy == carrying.Carrier
            && carrying.Carrier.Cell != carrying.Destination, "a newly closed fence makes delivery wait without teleporting or losing its cargo");
        Check(layout.TrySetGate(gate), "restoring a staff gate reopens the courier route");
        Check(Until(() => World.Deliveries.Any(order => order.Phase == CreatureDeliveryPhase.Returning), 80),
            "the courier reaches the enclosure and physically puts down the reserved creature");
        var returning = World.Deliveries.First(order => order.Phase == CreatureDeliveryPhase.Returning);
        Check(returning.Cargo == null && ReleasedAnimals == 1 && returning.Carrier != null,
            "after drop-off the creature is a normal park actor while its courier returns to the expedition centre");
        Conservation(5, "first physical drop-off");
        var returnSave = Snapshot();
        Check(returnSave.creatures.Count == 1 && returnSave.creatureDeliveries.Any(item => item.phase == CreatureDeliveryPhase.Returning
            && item.hasCourier && !item.hasCargo), "returning saves keep the released creature outside the courier payload");
        var loadReturn = Load(returnSave); while (loadReturn.MoveNext()) yield return loadReturn.Current;
        Check(ReleasedAnimals == 1 && World.Deliveries.Any(order => order.Phase == CreatureDeliveryPhase.Returning),
            "an actual returning-phase load keeps one released creature and resumes the temporary mercenary's trip home");
        Conservation(5, "returning save load");
        Check(Until(() => World.Deliveries.Count == 0, 180), "both couriers return and despawn after their completed deliveries");
        Check(ReleasedAnimals == 2 && !Creatures.Agents.Any(actor => actor.Alive && actor.GetComponent<CreatureDeliveryCourier>() != null),
            "two claims produce exactly two ordinary creatures and no lingering mercenary delivery actors");
        Conservation(5, "all deliveries complete");
        Equal(0, park.Economy.ExpensesInWindow(ParkTransactionCategory.Salary), "temporary courier trips never create normal staff salaries");

        Check(World.Request(Home(10), Chupacabra, C(30, 12)), "delivery also supports a clear destination outside a rigid enclosure assignment");
        Equal(2, park.Progression.Stock(Chupacabra.name), "the last queued claim reserves one specimen");
        var homeView = (Transform)Call(Buildings, "TransformFor", Home(10));
        Check(homeView.GetComponent<DemolitionTarget>().Demolish(), "the normal demolition operation removes a centre with a queued claim");
        Tick(.2f); Equal(3, park.Progression.Stock(Chupacabra.name), "a centre lost before dispatch returns its unspawned reservation exactly once");
        Tick(.2f); Equal(3, park.Progression.Stock(Chupacabra.name), "repeated ticks cannot refund the same cancelled reservation twice");
        Conservation(5, "demolished queued centre");

        var legacy = Snapshot(); legacy.creatureDeliveries = null; legacy.nextCreatureDeliveryId = 0;
        var loadLegacy = Load(legacy); while (loadLegacy.MoveNext()) yield return loadLegacy.Current;
        Check(World.Deliveries.Count == 0 && park.Progression.Stock(Chupacabra.name) == 3 && ReleasedAnimals == 2,
            "a park predating delivery fields keeps its existing stock and placed creatures without spawning couriers");

        var swimmer = Resources.Load<CreatureDefinition>("Creatures/Nokk");
        Check(swimmer != null && swimmer.Aquatic.canSwim, "the courier scenario uses the park's actual Nordic water creature");
        swimmer.hungerPerSecond = swimmer.energyDrainPerSecond = swimmer.damage = 0;
        swimmer.preyTags = CreatureTags.None;
        swimmer.randomEscapeChance = swimmer.hungryEscapeChance = swimmer.agitatedEscapeChance = swimmer.crowdedEscapeChance = 0;
        var aquaticStock = park.Progression.Capture(Buildings.Network.Records);
        var waterStock = aquaticStock.inventory.FirstOrDefault(item => item.species == swimmer.name);
        if (waterStock == null) aquaticStock.inventory.Add(new CreatureStock { species = swimmer.name, count = 1 }); else waterStock.count = 1;
        park.Progression.Restore(aquaticStock, Buildings.Network.Records);
        Check(Grid.Habitat.AddWater(new Vector2(34.5f, 28.5f), 3, Grid.Origin.y, 2, null, out _),
            "the real terrain system excavates a water habitat for the delivered swimmer");
        Call(park, "RefreshTerrainAttachments"); Physics.SyncTransforms();
        var staffNavigation = new StaffNavigation(Grid, park.Barriers, Creatures.IsClear);
        var directions = new[] { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
        var wetCells = Grid.Habitat.WaterCells.Where(cell => swimmer.Aquatic.CanOccupy(Grid, cell)
            && directions.Any(direction => staffNavigation.IsWalkable(cell + direction)
                && staffNavigation.FindPath(Home().Footprint.AccessCell, cell + direction).Count > 0)).ToArray();
        Check(wetCells.Length > 0, "the excavated pond has a suitable wet destination beside a reachable dry bank");
        var wet = wetCells[0]; var bankEdges = new List<FenceEdge>();
        foreach (var direction in directions)
        {
            var bank = wet + direction;
            if (!staffNavigation.IsWalkable(bank)) continue;
            var edge = bank.x != wet.x ? new FenceEdge(C(Math.Max(bank.x, wet.x), bank.y), false)
                : new FenceEdge(C(bank.x, Math.Max(bank.y, wet.y)), true);
            Check(park.Barriers.TryAdd(edge, FenceKind.Aquarium), "an aquarium wall protects the dry-to-wet hand-off edge");
            bankEdges.Add(edge);
        }
        Check(bankEdges.Count > 0 && !World.CanDeliver(Home(), swimmer, wet),
            "a courier cannot hand a swimmer through a solid aquarium wall");
        Check(park.Barriers.TrySetGate(bankEdges[0]) && World.CanDeliver(Home(), swimmer, wet),
            "an authorized opening allows delivery from a dry bank into the water");
        Check(!World.CanDeliver(Home(), Chupacabra, wet), "the same wet target still rejects an ordinary land creature");
        Check(World.Request(Home(), swimmer, wet) && park.Progression.Stock(swimmer.name) == 0,
            "the aquatic claim reserves its one real held specimen");
        Check(Until(() => World.Deliveries.Any(order => order.Definition.name == swimmer.name && order.Cargo != null), 10),
            "a water creature can be created directly in the normal carried state over dry land");
        var aquaticOrder = World.Deliveries.Single(order => order.Definition.name == swimmer.name);
        var deliveredSwimmer = aquaticOrder.Cargo;
        Check(deliveredSwimmer.CarriedBy == aquaticOrder.Carrier && !Grid.Habitat.IsWater(aquaticOrder.Carrier.Cell),
            "the temporary mercenary carries its aquatic cargo while walking on dry ground");
        Check(Until(() => aquaticOrder.Phase == CreatureDeliveryPhase.Returning, 100),
            "the aquatic courier reaches the bank and completes its physical hand-off");
        Check(deliveredSwimmer.CarriedBy == null && deliveredSwimmer.Cell == wet && Grid.Habitat.IsWater(deliveredSwimmer.Cell)
            && !Grid.Habitat.IsWater(aquaticOrder.Carrier.Cell)
            && Math.Abs(aquaticOrder.Carrier.Cell.x - wet.x) + Math.Abs(aquaticOrder.Carrier.Cell.y - wet.y) == 1,
            "the swimmer is placed in water while the mercenary remains on the adjacent dry bank");
        Check(Until(() => World.Deliveries.Count == 0, 100) && park.Progression.Stock(swimmer.name) == 0
            && Creatures.Agents.Count(actor => actor.Alive && actor.Definition.name == swimmer.name) == 1,
            "the aquatic courier returns and despawns without duplicating or refunding the delivered swimmer");
        Conservation(5, "aquatic delivery leaves other species untouched");
        Inspect(Home());
        yield return null;
        Capture("Creature-Holding-After-Delivery");
    }
}
