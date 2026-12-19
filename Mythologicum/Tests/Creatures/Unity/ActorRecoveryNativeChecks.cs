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
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ActorRecoveryNativeChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Running = "ActorRecoveryNativeChecks.running";
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private sealed class DirectRoutes : ICreaturePathfinder
    {
        public int Revision => 0;
        public bool CanTravel(CreatureTravelProfile p, Vector3 a, Vector3 b) => true;
        public CreaturePathResult FindPath(CreatureTravelProfile p, Vector3 a, Vector3 b, CreaturePassage permissions, List<CreatureWaypoint> path)
        { path.Clear(); path.Add(new CreatureWaypoint(b)); return CreaturePathResult.Complete; }
    }
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static void Set(object target, string name, object value)
    { var field = target.GetType().GetField(name, Hidden); if (field != null) field.SetValue(target, value); else target.GetType().GetProperty(name, Hidden).SetValue(target, value); }
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);
    private static void Check(bool good, string why)
    { if (!good) throw new Exception(why); checks++; Debug.Log("RECOVERY PASS: " + why); }
    private static Vector2Int V(int x, int z) => new Vector2Int(x, z);
    static ActorRecoveryNativeChecks()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 360) throw new Exception("Timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; File.WriteAllText("ActorRecoveryResults.txt", "PASS: " + checks + " native actor recovery checks."); EditorApplication.Exit(0);
            } catch (Exception error) { steps = null; File.WriteAllText("ActorRecoveryResults.txt", "FAIL after " + checks + ": " + error); EditorApplication.Exit(1); }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        SessionState.SetBool(Running, true); EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    public static void StartWithRegressions()
    { SessionState.SetBool("ActorRecoveryNativeChecks.regressions", true); Start(); }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Check(Resources.Load<CreatureSimulationDefinition>("Creatures/SimulationSettings").actorRecovery.stuckSeconds == 4,
            "existing simulation asset imports adjustable recovery defaults");
        var settings = new ActorRecoverySettings(); var watchdog = new ActorRecovery();
        for (int i = 0; i < 35; i++) Check(!watchdog.Tick(Vector3.zero, Vector3.right * 5, .1f, settings, true), "no early noclip");
        for (int i = 0; i < 10; i++) watchdog.Tick(Vector3.zero, i % 2 == 0 ? Vector3.right * 5 : Vector3.forward * 5, .1f, settings, true);
        Check(watchdog.Active, "changing goals does not reset a genuine stall");
        for (int i = 0; i < 40; i++) watchdog.Tick(Vector3.zero, Vector3.right * 5, .1f, settings, true);
        Check(!watchdog.Active, "recovery expires and restores collision");
        for (int i = 0; i < 20; i++) watchdog.Tick(Vector3.zero, Vector3.right * 5, .1f, settings, true);
        Check(!watchdog.Active, "cooldown prevents continuous noclip");
        watchdog.Tick(Vector3.zero, Vector3.one, .1f, settings, false);
        Check(!watchdog.Active, "idling cancels recovery");
        for (int i = 0; i < 160; i++) watchdog.Tick(Vector3.right * i * .1f, Vector3.right * 100, .1f, settings, true);
        Check(!watchdog.Active, "normal movement never activates recovery");

        var profile = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Goat"));
        profile.visualPrefab = null; profile.bodyScale = new Vector3(.6f, .5f, .6f); profile.needsFood = false;
        profile.Thirst.needsWater = false; profile.energyDrainPerSecond = 0;
        var simulation = ScriptableObject.CreateInstance<CreatureSimulationDefinition>(); simulation.placementSpacingTiles = 0;
        var grid = new SquareBuildGrid(new Vector3(3000, 0, 3000), 2, 30, 24);
        var fences = new FenceLayout(grid); var buildings = new ParkBuildingNetwork(grid, fences);
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        CreatureWorld world = new CreatureWorld(grid, fences, buildings, null, material, new[] { profile }, null, simulation, new DirectRoutes());
        StaffWorld staff = null; VisitorWorld visitors = null; GameObject prop = null;
        try
        {
            for (int x = 1; x < 26; x++) grid.TryOccupy(V(x, 2), BuildCellContent.Path);
            buildings.TryPlace(new BuildingFootprint(new BuildingDefinition { kind = BuildingKind.ParkEntrance, width = 1, depth = 1 }, V(1, 3), 0));
            var home = buildings.TryPlace(new BuildingFootprint(new BuildingDefinition { kind = BuildingKind.ZookeeperHut, width = 1, depth = 1, staffCapacity = 5, hireCost = 0 }, V(3, 3), 0));
            buildings.Refresh(); var staffSettings = ScriptableObject.CreateInstance<StaffDefinition>();
            staff = new StaffWorld(grid, fences, buildings, world, new ParkEconomy(10000), null, new[] { profile }, staffSettings);
            Check(staff.TryHire(home), "hire a physical keeper"); var keeper = staff.Staff[0];
            Set(keeper.Actor, "Cell", V(4, 2)); keeper.Actor.transform.position = grid.ActorPosition(V(4, 2), keeper.Actor.Definition.bodyScale.y);
            Set(keeper, "Task", StaffTask.Returning); Check((bool)Call(staff, "SetGoal", keeper, V(12, 2), false), "keeper has a viable route");
            var large = Object.Instantiate(profile); large.bodyScale = new Vector3(3.5f, 1, 3.5f);
            var blocker = world.SpawnExternal(large, V(7, 2));
            var staffCrowd = Field<CrowdAvoidance>(staff, "staffCrowd");
            for (int i = 0; i < 600 && Field<List<Vector2Int>>(keeper.Actor, "Route").Count > 0; i++)
            { Set(staff, "workQueryTime", i * .05f); staffCrowd.Rebuild(world.Agents); Call(staff, "Move", keeper, .05f); }
            Check(keeper.Actor.Cell == V(12, 2) && keeper.Actor.Motion.CrowdRecovery.Activations > 0, "keeper passes an impassable crowd and finishes the original route");
            Call(staff, "Move", keeper, .05f); Check(!keeper.Actor.Motion.CrowdRecovery.Active, "keeper restores normal collision when work travel ends");
            var definition = ScriptableObject.CreateInstance<VisitorDefinition>(); definition.maximumVisitors = 0;
            visitors = new VisitorWorld(grid, fences, buildings, world, definition, new ParkEconomy(1000));
            var guest = (VisitorAgent)Call(visitors, "CreateGuest", V(4, 2), VisitorType.Legacy);
            Check((bool)Call(visitors, "SetRoute", guest, V(12, 2), false), "visitor has a viable path");
            var visitorCrowd = Field<CrowdAvoidance>(visitors, "visitorCrowd");
            for (int i = 0; i < 600 && Field<List<Vector2Int>>(guest.Actor, "Route").Count > 0; i++)
            { Set(visitors, "time", i * .05f); visitorCrowd.Rebuild(world.Agents); Call(visitors, "Move", guest, .05f); Check(grid.ContentAt(grid.WorldToCell(guest.Actor.transform.position)) == BuildCellContent.Path, "recovering visitor stays on paths"); }
            Check(guest.Actor.Cell == V(12, 2) && guest.Actor.Motion.CrowdRecovery.Activations > 0, "visitor recovers from a stationary staff-sized obstruction");
            // A valid human route may not turn recovery into access through a closed fence.
            Set(keeper.Actor, "Cell", V(4, 2)); keeper.Actor.transform.position = grid.ActorPosition(V(4, 2), keeper.Actor.Definition.bodyScale.y);
            Check((bool)Call(staff, "SetGoal", keeper, V(12, 2), false), "keeper route exists before edit");
            Check(fences.TryAdd(new FenceEdge(V(5, 2), false), FenceKind.Deep), "close route with a containment fence");
            for (int i = 0; i < 120; i++) Call(staff, "Move", keeper, .05f);
            Check(keeper.Actor.Cell == V(4, 2), "even an active recovery cannot cross a closed fence on a human route");
            // Simulate an old save/spawn leaving a fully aquatic animal underneath its feeder.
            var cells = Enumerable.Range(15, 8).SelectMany(x => Enumerable.Range(8, 8).Select(z => V(x, z))).ToArray();
            Check(grid.Habitat.TryApplyTankWaterSurfaces(cells.Select(c => new WaterSurfaceEdit(c, true, 0)).ToArray(), out _, -4), "create a real tank volume");
            var fish = Object.Instantiate(profile); fish.Aquatic.canSwim = fish.Aquatic.waterOnly = true; fish.Aquatic.breathesAir = false;
            fish.Aquatic.continuousSwimming = false;
            var swimmer = world.SpawnExternal(fish, V(18, 11)); Set(swimmer, "ExternallyControlled", false);
            Set(swimmer, "Activity", CreatureActivity.Searching);
            swimmer.transform.position = world.ProjectAquaticPosition(swimmer, grid.CellCenter(V(18, 11)));
            grid.TryOccupy(V(18, 11), BuildCellContent.Building);
            prop = GameObject.CreatePrimitive(PrimitiveType.Cube); prop.name = "overlapping feeder";
            prop.transform.position = swimmer.transform.position; prop.transform.localScale = new Vector3(1.5f, 1, 1.5f); Physics.SyncTransforms();
            Vector3 destination = world.ProjectAquaticPosition(swimmer, grid.CellCenter(V(21, 11)));
            Set(swimmer.Motion, "LastRequestedGoal", destination);
            Set(swimmer, "DecisionTimer", 100000f);
            for (int i = 0; i < 80 && Field<object>(swimmer.Motion, "OverlapEscape") == null; i++) world.Tick(.05f);
            Check(Field<object>(swimmer.Motion, "OverlapEscape") != null, "normal simulation detects the aquatic stall and starts a safe local escape");
            Vector3 start = swimmer.transform.position;
            for (int i = 0; i < 160 && Field<object>(swimmer.Motion, "OverlapEscape") != null; i++)
            { Call(world, "MoveOverlapEscape", swimmer, .05f); Check(grid.Habitat.IsWater(swimmer.Cell), "swimmer remains inside its tank during recovery"); }
            Check(grid.ContentAt(swimmer.Cell) != BuildCellContent.Building && Vector3.Distance(start, swimmer.transform.position) > 1, "swimmer leaves the feeder without sedation or teleporting");
            Call(world, "ContinueNavigationRecovery", swimmer);
            Check(!Field<bool>(swimmer.Motion, "Recovering") && swimmer.Motion.Destination.HasValue
                && Vector3.Distance(swimmer.Motion.Destination.Value, destination) < .1f, "aquatic escape resumes the original destination");
            // Solid prop recovery must never cross the surrounding containment perimeter.
            Set(swimmer, "Cell", V(18, 11)); swimmer.transform.position = start; swimmer.Motion.Clear();
            foreach (var edge in new[] { new FenceEdge(V(18, 11), false), new FenceEdge(V(19, 11), false), new FenceEdge(V(18, 11), true), new FenceEdge(V(18, 12), true) }) fences.TryAdd(edge, FenceKind.Aquarium);
            Check(!(bool)Call(world, "TryOverlapEscape", swimmer, destination), "overlap recovery cannot escape a closed tank cell");
            Set(swimmer, "Activity", CreatureActivity.Sleeping);
            Check(!(bool)Call(world, "RecoveryEligible", swimmer), "sleeping creatures cannot activate recovery");
        }
        finally { visitors?.Dispose(); staff?.Dispose(); world.Dispose(); if (prop != null) Object.DestroyImmediate(prop); Object.DestroyImmediate(material); }
        yield return null;
        if (SessionState.GetBool("ActorRecoveryNativeChecks.regressions", false))
        {
            SessionState.SetBool("ActorRecoveryNativeChecks.regressions", false);
            foreach (var type in new[] { typeof(StaffInteractionNativeChecks), typeof(CrowdAvoidanceValidation),
                typeof(CreatureObstacleRecoveryValidation), typeof(MovementTransitionValidation) })
            {
                var regression = (IEnumerator)type.GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
                while (regression.MoveNext()) yield return regression.Current;
                Check(true, type.Name + " regression suite passed");
            }
        }
    }
}
