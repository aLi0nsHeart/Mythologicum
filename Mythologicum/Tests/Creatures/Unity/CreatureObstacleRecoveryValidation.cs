using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Disposable native checks for continuous 3D flight, self-built nests, swooping and aviary containment.</summary>
[InitializeOnLoad]
public static class CreatureObstacleRecoveryValidation
{
    private sealed class StaleNavigator : ICreaturePathfinder
    {
        public int Revision => 0;
        public bool CanTravel(CreatureTravelProfile profile, Vector3 from, Vector3 to) => true;
        public CreaturePathResult FindPath(CreatureTravelProfile profile, Vector3 start, Vector3 end, CreaturePassage permissions, System.Collections.Generic.List<CreatureWaypoint> route)
        { route.Clear(); route.Add(new CreatureWaypoint(start)); route.Add(new CreatureWaypoint(end)); return CreaturePathResult.Complete; }
    }
    private const BindingFlags Hidden = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const string Running = "CreatureObstacleRecoveryValidation.running";
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "CreatureObstacleRecoveryResults.txt");
    private static MethodInfo Goal => typeof(CreatureWorld).GetMethod("SetGoal", Hidden, null,
        new[] { typeof(CreatureAgent), typeof(Vector3), typeof(bool) }, null);
    private static void Set(object target, string field, object value)
    { var info = target.GetType().GetField(field, Hidden); if (info != null) info.SetValue(target, value); else target.GetType().GetProperty(field, Hidden).SetValue(target, value); }
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("OBSTACLE PASS: " + why); }
    private static void Advance(CreatureWorld world, CreatureAgent actor)
    { Set(actor, "DecisionTimer", 100000f); world.Tick(.05f); }
    static CreatureObstacleRecoveryValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); began = EditorApplication.timeSinceStartup; checks = 0; steps = Run();
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 300) throw new Exception("Timed out");
                EditorApplication.QueuePlayerLoopUpdate();
                if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " native obstacle movement checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error);
                Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "CreatureObstacleRecoveryValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    public static void StartWithRegressions()
    { SessionState.SetBool("CreatureObstacleRecoveryValidation.regressions", true); Start(); }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        UnityEngine.Random.InitState(1717);
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var origin = new Vector3(1000, 0, -1000);
        foreach (string id in new[] { "Goat", "Oni", "Grootslang", "Waldschrat" })
        {
            var profile = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/" + id)); profile.visualPrefab = null;
            profile.needsFood = false; profile.Thirst.needsWater = false; profile.energyDrainPerSecond = 0;
            profile.randomEscapeChance = profile.hungryEscapeChance = profile.agitatedEscapeChance = profile.crowdedEscapeChance = 0;
            var grid = new SquareBuildGrid(origin, 2, 24, 24); var fences = new FenceLayout(grid);
            var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstacle.name = "Dispenser-sized obstacle"; obstacle.transform.position = origin + new Vector3(21, 1, 21);
            obstacle.transform.localScale = new Vector3(1.84f, 2, 1.84f); Physics.SyncTransforms();
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { profile });
            try
            {
                Check(world.TrySpawn(profile, new Vector2Int(6, 6)), "spawn " + id);
                var actor = world.Agents.Last();
                foreach (var route in new[] {
                    new[] {new Vector3(16, 0, 19.8f), new Vector3(26, 0, 21.3f)},
                    new[] {new Vector3(21, 0, 16), new Vector3(23.8f, 0, 26)},
                    new[] {new Vector3(18, 0, 18), new Vector3(26, 0, 26)},
                    new[] {new Vector3(25, 0, 21), new Vector3(16, 0, 19.9f)} })
                {
                    actor.transform.position = world.ProjectAquaticPosition(actor, origin + route[0]);
                    Set(actor, "Cell", grid.WorldToCell(actor.transform.position)); Set(actor.Motion, "Velocity", Vector3.zero);
                    Set(actor, "Activity", CreatureActivity.Searching);
                    Goal.Invoke(world, new object[] { actor, origin + route[1], true }); int frames = 0;
                    while ((actor.Motion.Path.Count > 0 || actor.Motion.Result == CreaturePathResult.Pending) && frames++ < 1200)
                    { Advance(world, actor); yield return null; }
                    Check(frames < 1200 && Vector2.Distance(new Vector2(actor.transform.position.x, actor.transform.position.z),
                        new Vector2(origin.x + route[1].x, origin.z + route[1].z)) < .08f,
                        id + " walks around obstacle: pose=" + actor.transform.position + " goal=" + (origin + route[1]) + " result=" + actor.Motion.Result);
                }
                actor.transform.position = world.ProjectAquaticPosition(actor, origin + new Vector3(25, 0, 21));
                Set(actor, "Cell", grid.WorldToCell(actor.transform.position)); Set(actor.Motion, "Velocity", Vector3.zero);
                var goal = origin + new Vector3(22.05f, 0, 21);
                Goal.Invoke(world, new object[] { actor, goal, true }); int nearFrames = 0;
                while ((actor.Motion.Path.Count > 0 || actor.Motion.Result == CreaturePathResult.Pending) && nearFrames++ < 1200)
                { Advance(world, actor); yield return null; }
                Check(actor.Motion.Result == CreaturePathResult.Unreachable
                    || Vector2.Distance(new Vector2(actor.transform.position.x, actor.transform.position.z), new Vector2(goal.x, goal.z)) < .08f,
                    "an obstructed endpoint must not report a completed exact route: " + id + " pose=" + actor.transform.position + " result=" + actor.Motion.Result);
            }
            finally { world.Dispose(); Object.Destroy(obstacle); Object.Destroy(profile); }
            yield return null;
        }
        {
            var profile = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Goat")); profile.visualPrefab = null;
            profile.needsFood = false; profile.Thirst.needsWater = false; profile.energyDrainPerSecond = 0;
            profile.randomEscapeChance = profile.hungryEscapeChance = profile.agitatedEscapeChance = profile.crowdedEscapeChance = 0;
            var grid = new SquareBuildGrid(origin, 2, 24, 24); var fences = new FenceLayout(grid);
            var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstacle.transform.position = origin + new Vector3(21, 1, 21); obstacle.transform.localScale = new Vector3(1.84f, 2, 1.84f); Physics.SyncTransforms();
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { profile }, pathfinder: new StaleNavigator());
            try
            {
                Check(world.TrySpawn(profile, new Vector2Int(8, 10)), "spawn actor with a stale route");
                var actor = world.Agents.Last(); Set(actor, "Activity", CreatureActivity.Searching);
                var goal = origin + new Vector3(26, 0, 21); Goal.Invoke(world, new object[] { actor, goal, true });
                bool backedAway = false; var previous = actor.transform.position; int frames = 0;
                while (actor.Activity == CreatureActivity.Searching && frames++ < 1000)
                {
                    Advance(world, actor);
                    backedAway |= (bool)typeof(CreatureMotion).GetField("Recovering", Hidden).GetValue(actor.Motion);
                    if (Vector3.Distance(previous, actor.transform.position) > profile.runSpeed * .05f + .02f) throw new Exception("Recovery teleported the creature");
                    if (actor.transform.position.x > origin.x + 20) throw new Exception("Recovery crossed the obstacle");
                    previous = actor.transform.position; yield return null;
                }
                Check(frames < 1000 && backedAway && actor.Activity == CreatureActivity.Resting, "stale route triggers a physical back-off and ends the impossible search");
                Check((bool)typeof(CreatureWorld).GetMethod("MovementGoalBlocked", Hidden).Invoke(world, new object[] { actor, goal }), "failed destination is temporarily avoided");
                Set(actor, "Activity", CreatureActivity.Sleeping); Set(actor, "Energy", new CreatureEnergy(0)); previous = actor.transform.position;
                for (int i = 0; i < 120; i++) { Advance(world, actor); yield return null; }
                Check(actor.transform.position == previous && actor.Energy.Energy > 20, "intentional rest is not treated as stuck movement");
                Set(actor, "Activity", CreatureActivity.Searching);
                Check((bool)typeof(CreatureWorld).GetMethod("TryNavigationBackoff", Hidden).Invoke(world, new object[] { actor, goal }), "start physical back-off before a new threat");
                var dangerProfile = Object.Instantiate(profile); dangerProfile.threat = 100; dangerProfile.tags = CreatureTags.Predator;
                var danger = world.SpawnExternal(dangerProfile, actor.Cell + new Vector2Int(0, -1));
                Check(danger != null, "spawn a nearby threat during recovery");
                Set(actor, "DecisionTimer", 0f); world.Tick(.05f);
                Check(actor.Activity == CreatureActivity.Fleeing && !(bool)typeof(CreatureMotion).GetField("Recovering", Hidden).GetValue(actor.Motion),
                    "a real threat interrupts recovery and starts fleeing immediately");
                world.RemoveExternal(danger); Object.Destroy(dangerProfile);
            }
            finally { world.Dispose(); Object.Destroy(obstacle); Object.Destroy(profile); }
            yield return null;
        }
        {
            var profile = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Waldschrat")); profile.visualPrefab = null;
            profile.initialHunger = 100; profile.hungerPerSecond = profile.energyDrainPerSecond = 0; profile.Thirst.needsWater = false;
            profile.randomEscapeChance = profile.hungryEscapeChance = profile.agitatedEscapeChance = profile.crowdedEscapeChance = 0;
            var grid = new SquareBuildGrid(origin, 2, 24, 24); var fences = new FenceLayout(grid); var root = new GameObject("Food approaches");
            var plants = new DecorationConstruction(grid, root.transform, material);
            var blocked = new Vector2Int(11, 10); var alternative = new Vector2Int(9, 13);
            Check(plants.TryPlace(plants.Get("food-bush"), blocked) && plants.TryPlace(plants.Get("food-bush"), alternative), "place alternate food sources");
            var overhang = GameObject.CreatePrimitive(PrimitiveType.Cube);
            overhang.transform.position = grid.CellCenter(blocked) + Vector3.up * 2; overhang.transform.localScale = new Vector3(1.2f, 1.3f, 1.2f); Physics.SyncTransforms();
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { profile }); world.ConfigureForagePlants(plants);
            try
            {
                Check(world.TrySpawn(profile, new Vector2Int(9, 10)), "spawn hungry creature near an obstructed food source");
                var actor = world.Agents.Last(); int frames = 0;
                while (actor.Vitals.Hunger >= 100 && frames++ < 1400) { world.Tick(.05f); yield return null; }
                Check(frames < 1400 && actor.Vitals.Hunger < 100 && plants.RecordAt(alternative).FoodRecoveryRemaining > 0,
                    "creature selects reachable food instead of searching forever under an overhang; activity=" + actor.Activity + " pose=" + actor.transform.position);
            }
            finally { world.Dispose(); plants.Dispose(); Object.Destroy(root); Object.Destroy(overhang); Object.Destroy(profile); }
        }
        Object.Destroy(material);
        yield return null;
        if (SessionState.GetBool("CreatureObstacleRecoveryValidation.regressions", false))
        {
            SessionState.SetBool("CreatureObstacleRecoveryValidation.regressions", false);
            foreach (string name in new[] { "AerialMovementValidation", "SwimmingMovementValidation" })
            {
                if (name == "SwimmingMovementValidation")
                { SessionState.SetBool("SwimmingMovementValidation.care", true); SessionState.SetBool("SwimmingMovementValidation.save", true); }
                var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
                var validation = (IEnumerator)type.GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
                while (validation.MoveNext()) yield return validation.Current;
                Check(true, name + " passed with obstacle recovery enabled");
                yield return null;
            }
        }
    }
}

