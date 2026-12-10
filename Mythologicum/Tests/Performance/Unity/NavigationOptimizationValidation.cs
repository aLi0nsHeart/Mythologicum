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

/// <summary>Compare optimized decisions with the original exhaustive algorithms before running movement regressions.</summary>
[InitializeOnLoad]
public static class NavigationOptimizationValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "NavigationOptimizationResults.txt");
    private delegate bool WaterSearch(CreatureAgent actor, bool retreat, out Vector2Int site);
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static void Set(object target, string name, object value)
    { var field = target.GetType().GetField(name, Hidden); if (field != null) field.SetValue(target, value); else target.GetType().GetProperty(name, Hidden).SetValue(target, value); }
    private static T Bind<T>(object target, string name) where T : Delegate
        => (T)Delegate.CreateDelegate(typeof(T), target, target.GetType().GetMethod(name, Hidden, null,
            typeof(T).GetMethod("Invoke").GetParameters().Select(p => p.ParameterType).ToArray(), null));
    private static void Check(bool yes, string why) { if (!yes) throw new Exception(why); checks++; }
    static NavigationOptimizationValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("NavigationOptimizationValidation.running", false)) return;
            SessionState.SetBool("NavigationOptimizationValidation.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 600) throw new Exception("Timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " optimized/exhaustive decision and lifecycle checks plus movement regressions."); EditorApplication.Exit(0);
            } catch (Exception error) { steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error); EditorApplication.Exit(1); }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool("NavigationOptimizationValidation.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    public static void StartWithRegressions() { SessionState.SetBool("NavigationOptimizationValidation.regressions", true); Start(); }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        var owned = new List<Object>(); var definitions = new List<CreatureDefinition>();
        CreatureDefinition Profile(float threat)
        {
            var p = ScriptableObject.CreateInstance<CreatureDefinition>(); owned.Add(p); definitions.Add(p);
            p.Flight.canFly = p.Flight.canHover = true; p.Flight.buildsNest = false; p.bodyScale = Vector3.one * .5f;
            p.threat = threat; p.needsFood = false; p.Thirst.needsWater = false; return p;
        }
        var observerType = Profile(5); var bType = Profile(30); var cType = Profile(40);
        var grid = new SquareBuildGrid(new Vector3(20000, 0, 20000), 2, 32, 32); var fences = new FenceLayout(grid);
        for (int x = 0; x < 20; x++) for (int y = 0; y < 20; y++) grid.TryOccupy(new Vector2Int(x, y), BuildCellContent.Path);
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")); owned.Add(material);
        var simulation = ScriptableObject.CreateInstance<CreatureSimulationDefinition>(); owned.Add(simulation); simulation.placementSpacingTiles = 0;
        var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, definitions.ToArray(), null, simulation);
        VisitorWorld visitors = null;
        try
        {
            CreatureAgent Spawn(CreatureDefinition type, int x, int y)
            { var a = world.SpawnExternal(type, new Vector2Int(x, y)); a.transform.position += Vector3.up * 3; return a; }
            var observer = Spawn(observerType, 5, 5); var firstB = Spawn(bType, 15, 5);
            var earlierC = Spawn(cType, 8, 5); var laterB = Spawn(bType, 8, 5);
            var reach = Bind<Func<CreatureAgent, Vector3, bool>>(world, "CanReachWorld");
            var petting = Bind<Func<CreatureAgent, CreatureAgent, bool>>(world, "AuthorizedPettingGuest");
            CreatureAgent Reference(CreatureAgent actor, float range)
            {
                CreatureAgent closest = null; float best = float.MaxValue;
                foreach (var other in world.Agents)
                {
                    if (other == actor || !other.Alive || other.IsSedated || other.Definition.threat <= actor.Definition.threat
                        || petting(actor, other) || !world.CanSee(actor, other, range)) continue;
                    bool exposed = actor.Definition.Aquatic.canSwim || other.Definition.Aquatic.canSwim ? reach(other, actor.transform.position) : reach(actor, other.transform.position);
                    if (!exposed) continue;
                    var d = actor.transform.position - other.transform.position; d.y = 0; float distance = d.magnitude;
                    if (distance < best) { best = distance; closest = other; }
                }
                return closest;
            }
            Check(world.FindThreat(observer, 30) == earlierC, "Cross-species exact ties retain global spawn order");
            var visitorDefinition = ScriptableObject.CreateInstance<VisitorDefinition>(); owned.Add(visitorDefinition);
            visitors = new VisitorWorld(grid, fences, new ParkBuildingNetwork(grid, fences), world, visitorDefinition, new ParkEconomy(1000));
            var guest = (VisitorAgent)typeof(VisitorWorld).GetMethod("RestoreGuest", Hidden).Invoke(visitors, new object[] { new Vector2Int(6, 6) });
            var visitorThreat = Bind<Func<VisitorAgent, CreatureAgent>>(visitors, "FindThreat");
            var region = Bind<Func<Vector2Int, HashSet<Vector2Int>>>(visitors, "GroundRegion");
            CreatureAgent ReferenceVisitor()
            {
                CreatureAgent best = null; float nearest = float.MaxValue;
                foreach (var other in world.Agents)
                {
                    if (!other.Alive || other.IsSedated || (other.Definition.tags & CreatureTags.Staff) != 0 || other.Definition.threat <= guest.Actor.Definition.threat
                        || !world.CanSee(guest.Actor, other, visitorDefinition.fearRange)) continue;
                    if (!region(guest.Actor.Cell).Contains(other.Cell) && !(other.Definition.Aquatic.canSwim && world.CanApproach(other, guest.Actor.Cell))) continue;
                    var delta = guest.Actor.transform.position - other.transform.position; delta.y = 0;
                    if (delta.magnitude < nearest) { nearest = delta.magnitude; best = other; }
                }
                return best;
            }
            var random = new System.Random(712703);
            for (int trial = 0; trial < 80; trial++)
            {
                foreach (var actor in new[] { firstB, earlierC, laterB })
                {
                    var cell = new Vector2Int(random.Next(2, 18), random.Next(2, 18)); Set(actor, "Cell", cell);
                    actor.transform.position = grid.CellCenter(cell) + Vector3.up * 3.5f;
                    Set(actor, "IsSedated", random.Next(5) == 0);
                }
                bType.threat = random.Next(3) == 0 ? 1 : 30;
                cType.tags = trial % 4 == 0 ? CreatureTags.Staff : CreatureTags.Predator;
                Check(world.FindThreat(observer, 20) == Reference(observer, 20), "Creature threat agrees with exhaustive search " + trial);
                Check(visitorThreat(guest) == ReferenceVisitor(), "Visitor threat agrees with exhaustive search " + trial);
            }
            world.RemoveExternal(firstB); world.RemoveExternal(laterB);
            var groups = Field<Dictionary<CreatureDefinition, List<CreatureAgent>>>(world, "speciesActors");
            Check(!groups.ContainsKey(bType) && groups.Values.Sum(group => group.Count) == world.Agents.Count,
                "Removing the last member releases the species group without dangling actors");
            Check(Field<HashSet<CreatureAgent>>(world, "registeredActors").SetEquals(world.Agents), "Constant-time membership agrees with the ordered actor list after removals");

            var staffTuning = ScriptableObject.CreateInstance<StaffDefinition>(); owned.Add(staffTuning); staffTuning.reachabilityCacheEntries = 2;
            using (var personnel = new StaffWorld(grid, fences, new ParkBuildingNetwork(grid, fences), world, new ParkEconomy(1000), null, definitions.ToArray(), staffTuning))
            {
                var reachable = personnel.GetType().GetMethod("ReachableWorkCells", Hidden);
                var nav = Field<StaffNavigation>(personnel, "navigation"); var start = new Vector2Int(5, 5);
                var expected = nav.Reachable(start, false);
                var actual = (List<Vector2Int>)reachable.Invoke(personnel, new object[] { start, false, null });
                Check(actual.SequenceEqual(expected), "Cached employee reachability keeps the exact reference BFS order");
                Check(ReferenceEquals(actual, reachable.Invoke(personnel, new object[] { start, false, null })), "Repeated employee searches reuse their buffers");
                reachable.Invoke(personnel, new object[] { new Vector2Int(6, 5), false, null });
                reachable.Invoke(personnel, new object[] { new Vector2Int(7, 5), false, null });
                Check(Field<IList>(personnel, "reachabilityEntries").Count <= 2, "Employee reachability cache respects its configured size");
                for (int z = 0; z < grid.Depth; z++) fences.TryAdd(new FenceEdge(new Vector2Int(16, z), false), FenceKind.Spiked);
                actual = (List<Vector2Int>)reachable.Invoke(personnel, new object[] { start, false, null });
                Check(actual.SequenceEqual(nav.Reachable(start, false)) && actual.Count < expected.Count,
                    "Construction immediately invalidates cached employee access, including calls before the next Tick");
            }

            var waterType = ScriptableObject.CreateInstance<CreatureDefinition>(); owned.Add(waterType);
            waterType.Aquatic.canSwim = waterType.Aquatic.waterOnly = true; waterType.shelter = new CreatureShelterSettings { mode = CreatureShelterMode.Water };
            waterType.bodyScale = Vector3.one * .4f;
            var cells = Enumerable.Range(22, 8).SelectMany(x => Enumerable.Range(22, 8).Select(y => new Vector2Int(x, y))).ToArray();
            Check(grid.Habitat.TryApplyTankWaterSurfaces(cells.Select(cell => new WaterSurfaceEdit(cell, true, 0)).ToArray(), out _, -4), "Prepare water selection comparison");
            var swimmers = new List<CreatureAgent>();
            for (int i = 0; i < 20; i++)
            {
                var actor = world.SpawnExternal(waterType, cells[i]); Set(actor, "ExternallyControlled", false); swimmers.Add(actor);
                if (i % 3 == 0) Set(actor, "SleepTree", (Vector2Int?)cells[(i + 1) % cells.Length]);
            }
            var strict = Bind<Func<CreatureAgent, HashSet<Vector2Int>>>(world, "StrictRegion");
            var reserved = Bind<Func<CreatureAgent, Vector2Int, CreatureShelterMode, bool>>(world, "SiteReserved");
            var water = Bind<WaterSearch>(world, "TryFindWater");
            foreach (var actor in swimmers)
            {
                Vector2Int expected = default; float best = float.MaxValue; var reachable = strict(actor);
                for (int x = 0; x < grid.Width; x++) for (int y = 0; y < grid.Depth; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (!reachable.Contains(cell) || !waterType.Aquatic.IsSwimmable(grid, cell) || reserved(actor, cell, CreatureShelterMode.Water)) continue;
                    var delta = grid.CellCenter(cell) - actor.transform.position; delta.y = 0;
                    if (delta.magnitude > waterType.Aquatic.waterSearchRadius) continue;
                    float distance = Math.Abs(actor.Cell.x - x) + Math.Abs(actor.Cell.y - y);
                    if (distance >= best) continue; best = distance; expected = cell;
                }
                bool found = water(actor, false, out var actual);
                Check(found == (best < float.MaxValue) && (!found || actual == expected), "Water fast path preserves nearest unreserved site and tie order");
            }
            var animalType = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Goat")); owned.Add(animalType); animalType.visualPrefab = null;
            var timers = new HashSet<int>();
            for (int i = 0; i < 32; i++)
            {
                Check(world.TrySpawn(animalType, new Vector2Int(2 + i % 16, 18)), "Habitat cadence fixture spawns");
                float timer = Field<float>(world.Agents.Last(), "NeedsTimer");
                Check(timer > 0 && timer <= animalType.Behaviour.needsCheckSeconds + .001f, "Habitat updates stay inside their configured cadence");
                timers.Add(Mathf.RoundToInt(timer * 10000));
            }
            Check(timers.Count > 20, "Habitat updates are spread across time after a mass spawn");
        }
        finally { visitors?.Dispose(); world.Dispose(); foreach (var value in owned) Object.Destroy(value); }
        yield return null;
        var mazeProfile = ScriptableObject.CreateInstance<CreatureDefinition>(); mazeProfile.needsFood = false; mazeProfile.Thirst.needsWater = false;
        var mazeMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var mazeGrid = new SquareBuildGrid(new Vector3(30000, 0, 30000), 2, 128, 10); var mazeFences = new FenceLayout(mazeGrid);
        for (int wall = 0; wall < 40; wall++) for (int z = 0; z < 10; z++)
            if (wall % 2 == 0 ? z < 8 : z >= 2) mazeFences.TryAdd(new FenceEdge(new Vector2Int(3 + wall * 3, z), false), FenceKind.Spiked);
        var mazeWorld = new CreatureWorld(mazeGrid, mazeFences, new ParkBuildingNetwork(mazeGrid, mazeFences), null, mazeMaterial, new[] { mazeProfile });
        try
        {
            Check(mazeWorld.TrySpawn(mazeProfile, new Vector2Int(1, 1)), "Long-route fixture spawns");
            var actor = mazeWorld.Agents.Last(); var target = mazeGrid.CellCenter(new Vector2Int(125, 1));
            var goal = typeof(CreatureWorld).GetMethod("SetGoal", Hidden, null, new[] { typeof(CreatureAgent), typeof(Vector3), typeof(bool) }, null);
            goal.Invoke(mazeWorld, new object[] { actor, target, true }); int frames = 0;
            while (actor.Motion.Result == CreaturePathResult.Pending && frames++ < 1200)
            { Set(actor, "DecisionTimer", 100000f); mazeWorld.Tick(.05f); yield return null; }
            Check(actor.Motion.Result == CreaturePathResult.Complete && actor.Motion.Path.Count > 32,
                "A winding native route has more than 32 corners: result=" + actor.Motion.Result + " count=" + actor.Motion.Path.Count);
            Check(Vector2.Distance(new Vector2(actor.Motion.Path[actor.Motion.Path.Count - 1].Position.x, actor.Motion.Path[actor.Motion.Path.Count - 1].Position.z), new Vector2(target.x, target.z)) < .05f,
                "The growing nonalloc corner buffer retains the actual destination of a long route");
            var nav = Field<object>(mazeWorld, "movementNavigation");
            Check(Field<Vector3[]>(nav, "cornerBuffer").Length > 32, "Corner storage grows instead of silently truncating");
        }
        finally { mazeWorld.Dispose(); Object.Destroy(mazeMaterial); Object.Destroy(mazeProfile); }
        yield return null;
        if (SessionState.GetBool("NavigationOptimizationValidation.regressions", false))
        {
            SessionState.SetBool("NavigationOptimizationValidation.regressions", false);
            SessionState.SetBool("MovementTransitionValidation.regressions", true);
            var run = (IEnumerator)typeof(MovementTransitionValidation).GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            while (run.MoveNext()) yield return run.Current;
            Check(true, "Full transition, crowd, navigation, flight, water, feeding and save regressions pass");
        }
    }
}
