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

/// <summary>Actual runtime navigation surfaces, world-space routes and all imported creature profiles.</summary>
[InitializeOnLoad]
public static class CreatureWorldNavigationValidation
{
    private const BindingFlags Hidden = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const string Running = "CreatureWorldNavigationValidation.running";
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "CreatureWorldNavigationResults.txt");
    private static MethodInfo Goal => typeof(CreatureWorld).GetMethod("SetGoal", Hidden, null,
        new[] { typeof(CreatureAgent), typeof(Vector3), typeof(bool) }, null);
    private static void Set(object target, string field, object value)
    { var info = target.GetType().GetField(field, Hidden); if (info != null) info.SetValue(target, value); else target.GetType().GetProperty(field, Hidden).SetValue(target, value); }
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("WORLD NAVIGATION PASS: " + why); }
    private static void Advance(CreatureWorld world, CreatureAgent actor)
    { Set(actor, "DecisionTimer", 100000f); world.Tick(.05f); }
    static CreatureWorldNavigationValidation()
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
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " real world-space creature navigation checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error);
                Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "WorldNavigationValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        int originalAgentTypes = UnityEngine.AI.NavMesh.GetSettingsCount();
        var simulation = Object.Instantiate(CreatureSimulationDefinition.Current); simulation.navigationRebuildDelay = .05f;
        var goatSource = Resources.Load<CreatureDefinition>("Creatures/Goat");
        Check(goatSource != null && goatSource.Behaviour.wanderRadiusMetres > 0, "Unity imports the metre-based wander setting");
        var goat = Object.Instantiate(goatSource); goat.visualPrefab = null; goat.bodyScale = new Vector3(.3f, .4f, .3f);
        var origin = new Vector3(1000, 0, -1000);
        // Same physical ground, represented by two different construction grids.
        foreach (float size in new[] { 1f, 2f })
        {
            int width = Mathf.RoundToInt(24 / size);
            var grid = new SquareBuildGrid(origin, size, width, width);
            var fences = new FenceLayout(grid);
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { goat }, simulationSettings: simulation);
            try
            {
                Check(world.TrySpawn(goat, grid.WorldToCell(origin + new Vector3(3.2f, 0, 3.2f))), "spawn on " + size + "m construction grid");
                var actor = world.Agents.Last(); Set(actor, "DecisionTimer", 100000f); Set(actor, "Activity", CreatureActivity.Wandering);
                actor.transform.position = origin + new Vector3(3.23f, .4f, 3.41f);
                Vector3 target = origin + new Vector3(17.37f, .4f, 12.63f);
                Check((bool)Goal.Invoke(world, new object[] { actor, target, true }), "world-position request accepted");
                int frames = 0;
                while (actor.Motion.Result == CreaturePathResult.Pending && frames++ < 500) { Advance(world, actor); yield return null; }
                Check(actor.Motion.Result == CreaturePathResult.Complete && actor.Motion.Path.Count <= 3,
                    "open-ground route has world-space corners instead of a cardinal tile chain");
                Vector3 previous = actor.transform.position; frames = 0;
                while (actor.Motion.Path.Count > 0 && frames++ < 500)
                {
                    Advance(world, actor);
                    Check(Vector3.Distance(actor.transform.position, previous) <= actor.Definition.runSpeed * .05f + .02f,
                        "movement never teleports to a tile centre");
                    previous = actor.transform.position; yield return null;
                }
                Check(Horizontal(actor.transform.position, target) < .07f, "arbitrary endpoint reached on " + size + "m construction grid");
                Check(Horizontal(actor.transform.position, grid.CellCenter(actor.Cell)) > .1f, "creature remains away from the tile centre");
                var externalRoute = (System.Collections.ICollection)typeof(CreatureAgent).GetField("Route", Hidden).GetValue(actor);
                Check(externalRoute.Count == 0, "autonomous movement never fills the external tile-route buffer");
            }
            finally { world.Dispose(); }
            yield return null;
        }
        var profiles = Resources.LoadAll<CreatureDefinition>("Creatures")
            .Where(d => (d.tags & (CreatureTags.Visitor | CreatureTags.Staff)) == 0).ToArray();
        Check(profiles.Length >= 28, "complete imported creature roster is available");
        foreach (var source in profiles)
        {
            var definition = Object.Instantiate(source); definition.visualPrefab = null; definition.energyDrainPerSecond = 0;
            var grid = new SquareBuildGrid(origin, 2, 20, 20);
            if (definition.Aquatic.canSwim)
            {
                var water = Enumerable.Range(1, 18).SelectMany(x => Enumerable.Range(1, 18).Select(z => new WaterSurfaceEdit(new Vector2Int(x, z), true, 0))).ToArray();
                Check(grid.Habitat.TryApplyTankWaterSurfaces(water, out _, -6), "prepare aquatic surface for " + source.name);
            }
            var fences = new FenceLayout(grid);
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { definition }, simulationSettings: simulation);
            try
            {
                Check(world.TrySpawn(definition, new Vector2Int(6, 6)), "spawn imported " + source.name);
                var actor = world.Agents.Last(); Set(actor, "DecisionTimer", 100000f); Set(actor, "Activity", CreatureActivity.Wandering);
                var target = origin + new Vector3(25.37f, 0, 22.63f);
                Check((bool)Goal.Invoke(world, new object[] { actor, target, true }), "independent route requested for " + source.name);
                int frames = 0;
                while ((actor.Motion.Result == CreaturePathResult.Pending || actor.Motion.Path.Count > 0) && frames++ < 600)
                { Advance(world, actor); yield return null; }
                float tolerance = definition.Flight.canFly ? definition.Flight.arrivalDistance + definition.Flight.flightSpeed * .05f + .05f
                    : definition.Aquatic.canSwim && definition.Aquatic.swimInThreeDimensions ? definition.Aquatic.arrivalDistance + definition.Aquatic.swimSpeed * .05f + .05f : .08f;
                Check(actor.Motion.Result == CreaturePathResult.Complete && Horizontal(actor.transform.position, target) < tolerance,
                    "world-space travel succeeds for " + source.name + "; result=" + actor.Motion.Result + "; position=" + actor.transform.position);
            }
            finally { world.Dispose(); Object.Destroy(definition); }
            yield return null;
        }
        // Every existing special escape uses an explicit passage in the same world route.
        foreach (string species in new[] { "Chupacabra", "Yurei", "Wolpertinger", "Oni" })
        {
            var definition = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/" + species));
            definition.visualPrefab = null; definition.energyDrainPerSecond = 0;
            var grid = new SquareBuildGrid(origin, 2, 16, 16); var fences = new FenceLayout(grid);
            for (int i = 3; i < 10; i++)
                foreach (var edge in new[] { new FenceEdge(new Vector2Int(i, 3), true), new FenceEdge(new Vector2Int(i, 10), true),
                    new FenceEdge(new Vector2Int(3, i), false), new FenceEdge(new Vector2Int(10, i), false) })
                    Check(fences.TryAdd(edge), "construct containment for " + species);
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { definition }, simulationSettings: simulation);
            try
            {
                Check(world.TrySpawn(definition, new Vector2Int(5, 5)), "spawn contained " + species);
                var actor = world.Agents.Last(); Set(actor, "DecisionTimer", 100000f); Set(actor, "Activity", CreatureActivity.Wandering);
                Check((bool)Goal.Invoke(world, new object[] { actor, actor.transform.position, true }), "warm contained navigation");
                int frames = 0;
                while (actor.Motion.Result == CreaturePathResult.Pending && frames++ < 500) { Advance(world, actor); yield return null; }
                var target = origin + new Vector3(26.37f, 0, 11.63f);
                Check(!(bool)Goal.Invoke(world, new object[] { actor, target, true }), "ordinary route cannot cross a closed fence: " + species);
                Set(actor, "EscapeIntent", true); Set(actor, "EscapeUntil", world.SimulationTime + 1000);
                Set(actor, "Activity", CreatureActivity.Escaping); actor.Wellbeing.Restore(0, 1);
                actor.Vitals.Restore(100, 0);
                Check((bool)Goal.Invoke(world, new object[] { actor, target, false }), "ability route exists for " + species);
                Check(Enumerable.Range(0, actor.Motion.Path.Count).Any(i => actor.Motion.Path[i].Passage != null),
                    "route includes an explicit world-space passage: " + species);
                float beforeHealth = fences.Edges.Sum(e => fences.HealthAt(e));
                frames = 0;
                while ((bool)typeof(CreatureAgent).GetField("EscapeIntent", Hidden).GetValue(actor) && frames++ < 800)
                { Advance(world, actor); yield return null; }
                Check(frames < 800, "one escape attempt completes: " + species + "; activity=" + actor.Activity);
                if (species == "Oni")
                {
                    Check(Mathf.Abs(beforeHealth - fences.Edges.Sum(e => fences.HealthAt(e)) - definition.damage) < .02f,
                        "Oni performs one damage increment, not a continuous demolition");
                    Check(actor.transform.position.x < origin.x + 20, "Oni stays on the near side after its single strike");
                }
                else Check(actor.transform.position.x > origin.x + 20, "special traversal reaches the actual far side: " + species);
                Check(actor.Motion.Path.Count == 0, "escape completion releases the old route: " + species);
            }
            finally { world.Dispose(); Object.Destroy(definition); }
            yield return null;
        }
        // Adding a barrier during a route must stop movement before the background
        // bake finishes; removing it must permit a new route without repositioning the actor.
        {
            var grid = new SquareBuildGrid(origin, 1, 24, 24); var fences = new FenceLayout(grid);
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { goat }, simulationSettings: simulation);
            try
            {
                Check(world.TrySpawn(goat, new Vector2Int(3, 5)), "spawn edit-during-movement actor");
                var actor = world.Agents.Last(); Set(actor, "DecisionTimer", 100000f); Set(actor, "Activity", CreatureActivity.Wandering);
                var target = origin + new Vector3(20.37f, 0, 5.63f);
                Goal.Invoke(world, new object[] { actor, target, true }); int frames = 0;
                while (actor.transform.position.x < origin.x + 7 && frames++ < 500) { Advance(world, actor); yield return null; }
                for (int z = 0; z < 24; z++) fences.TryAdd(new FenceEdge(new Vector2Int(12, z), false));
                var previous = actor.transform.position; frames = 0;
                while (actor.Motion.Result != CreaturePathResult.Unreachable && frames++ < 500)
                {
                    Advance(world, actor);
                    Check(actor.transform.position.x < origin.x + 12, "new barrier is respected before its mesh finishes rebuilding");
                    Check(Vector3.Distance(actor.transform.position, previous) <= actor.Definition.runSpeed * .05f + .02f,
                        "construction edits never snap a moving creature backwards");
                    previous = actor.transform.position; yield return null;
                }
                Check(actor.Motion.Result == CreaturePathResult.Unreachable, "blocked route reports unreachable instead of oscillating");
                foreach (var edge in fences.Edges.ToArray()) fences.TryRemove(edge);
                Goal.Invoke(world, new object[] { actor, target, true }); frames = 0;
                while ((actor.Motion.Result == CreaturePathResult.Pending || actor.Motion.Path.Count > 0) && frames++ < 600)
                { Advance(world, actor); yield return null; }
                Check(Horizontal(actor.transform.position, target) < .08f, "removing a barrier restores continuous movement");
            }
            finally { world.Dispose(); }
        }
        foreach (var blocked in new[] { new { Species = "Chupacabra", Fence = FenceKind.Spiked, Failure = CreatureActivity.FailedClimb },
            new { Species = "Wolpertinger", Fence = FenceKind.Deep, Failure = CreatureActivity.FailedBurrow } })
        {
            var definition = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/" + blocked.Species));
            definition.visualPrefab = null; definition.damage = 0; definition.energyDrainPerSecond = 0;
            var grid = new SquareBuildGrid(origin, 2, 16, 16); var fences = new FenceLayout(grid);
            for (int i = 3; i < 10; i++)
                foreach (var edge in new[] { new FenceEdge(new Vector2Int(i, 3), true), new FenceEdge(new Vector2Int(i, 10), true),
                    new FenceEdge(new Vector2Int(3, i), false), new FenceEdge(new Vector2Int(10, i), false) })
                    fences.TryAdd(edge, blocked.Fence);
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { definition }, simulationSettings: simulation);
            try
            {
                Check(world.TrySpawn(definition, new Vector2Int(5, 5)), "spawn blocked-ability actor");
                var actor = world.Agents.Last(); Set(actor, "Activity", CreatureActivity.Wandering);
                Goal.Invoke(world, new object[] { actor, actor.transform.position, true }); int frames = 0;
                while (actor.Motion.Result == CreaturePathResult.Pending && frames++ < 500) { Advance(world, actor); yield return null; }
                actor.Vitals.Restore(100, 0); Set(actor, "EscapeIntent", true); Set(actor, "EscapeUntil", world.SimulationTime + 1000);
                Set(actor, "DecisionTimer", 0f); bool attempted = false; frames = 0;
                while ((bool)typeof(CreatureAgent).GetField("EscapeIntent", Hidden).GetValue(actor) && frames++ < 1000)
                {
                    // This case intentionally runs the real decision loop, not the controlled route driver.
                    world.Tick(.05f); attempted |= actor.Activity == blocked.Failure;
                    Check(actor.transform.position.x > origin.x + 6 && actor.transform.position.x < origin.x + 20
                        && actor.transform.position.z > origin.z + 6 && actor.transform.position.z < origin.z + 20,
                        "blocked ability never crosses containment");
                    yield return null;
                }
                Check(attempted && frames < 1000, "normal escape method is attempted and fails against " + blocked.Fence);
                Check(fences.Edges.Count() == 28 && fences.Edges.All(e => fences.HealthAt(e) == fences.MaximumHealthAt(e)),
                    "failed ability does not silently bypass or damage the fence");
            }
            finally { world.Dispose(); Object.Destroy(definition); }
            yield return null;
        }
        // Obstacles can exist anywhere in world space, without occupying a construction cell.
        foreach (bool flying in new[] { false, true })
        {
            var definition = Object.Instantiate(flying ? Resources.Load<CreatureDefinition>("Creatures/Thunderbird") : goat);
            definition.visualPrefab = null; definition.energyDrainPerSecond = 0;
            var grid = new SquareBuildGrid(origin, 1, 24, 24); var fences = new FenceLayout(grid);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = origin + new Vector3(12, 1, 12); cube.transform.localScale = new Vector3(4, 2, 4);
            Mesh colliderMesh = null;
            if (!flying)
            {
                cube.GetComponent<BoxCollider>().enabled = false;
                colliderMesh = Object.Instantiate(cube.GetComponent<MeshFilter>().sharedMesh);
                cube.AddComponent<MeshCollider>().sharedMesh = colliderMesh;
                colliderMesh.UploadMeshData(true);
                Check(!colliderMesh.isReadable, "static collider mesh uses player-build read-access restrictions");
            }
            Physics.SyncTransforms();
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { definition }, simulationSettings: simulation);
            try
            {
                Check(world.TrySpawn(definition, new Vector2Int(4, 12)), "spawn beside a free-positioned obstacle");
                var actor = world.Agents.Last(); Set(actor, "Activity", CreatureActivity.Wandering);
                var target = origin + new Vector3(20.37f, 0, 12.63f);
                Goal.Invoke(world, new object[] { actor, target, true }); int frames = 0;
                while (actor.Motion.Result == CreaturePathResult.Pending && frames++ < 500) { Advance(world, actor); yield return null; }
                Check(actor.Motion.Result == CreaturePathResult.Complete && (flying ? actor.Motion.Path.Count <= 2 : actor.Motion.Path.Count >= 2),
                    flying ? "flying route passes over a low obstacle" : "ground route detours around an obstacle outside grid occupancy");
                frames = 0;
                while ((actor.Motion.Path.Count > 0 || actor.Motion.Result == CreaturePathResult.Pending) && frames++ < 500) { Advance(world, actor); yield return null; }
                float tolerance = flying ? definition.Flight.arrivalDistance + definition.Flight.flightSpeed * .05f + .05f : .08f;
                Check(Horizontal(actor.transform.position, target) < tolerance,
                    "world obstacle route reaches its arbitrary destination; position=" + actor.transform.position
                    + "; result=" + actor.Motion.Result + "; points=" + actor.Motion.Path.Count + "; frames=" + frames);
            }
            finally { world.Dispose(); Object.Destroy(definition); Object.Destroy(cube); if (colliderMesh != null) Object.Destroy(colliderMesh); }
            yield return null;
        }
        yield return null;
        // Contact and sight depend on continuous positions, including diagonally
        // adjacent construction cells and partially obstructed habitat samples.
        {
            var hunter = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Chupacabra"));
            hunter.visualPrefab = null; hunter.energyDrainPerSecond = 0;
            var grid = new SquareBuildGrid(origin, 1, 24, 24); var fences = new FenceLayout(grid);
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { goat, hunter }, simulationSettings: simulation);
            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.transform.position = origin + new Vector3(10.5f, .5f, 10.5f); blocker.transform.localScale = new Vector3(.3f, 1, .3f);
            try
            {
                Check(world.TrySpawn(goat, new Vector2Int(12, 12)) && world.TrySpawn(hunter, new Vector2Int(9, 9)), "spawn physical interaction pair");
                var prey = world.Agents.First(); var actor = world.Agents.Last();
                actor.transform.position = origin + new Vector3(10.95f, hunter.bodyScale.y, 10.95f);
                prey.transform.position = origin + new Vector3(11.05f, goat.bodyScale.y, 11.05f);
                Set(actor, "Cell", grid.WorldToCell(actor.transform.position)); Set(prey, "Cell", grid.WorldToCell(prey.transform.position));
                Physics.SyncTransforms();
                var interact = typeof(CreatureWorld).GetMethod("CanInteract", Hidden);
                Check((bool)interact.Invoke(world, new object[] { actor, prey }), "close diagonal contact is independent of tile adjacency");
                Check(world.CanSee(actor, prey, 5), "sight uses actual positions instead of an obstructed cell centre");
                var fence = new FenceEdge(new Vector2Int(11, 10), false); fences.TryAdd(fence);
                Check(!(bool)interact.Invoke(world, new object[] { actor, prey }), "a physical fence still prevents attacking across the corner");
                fences.TryRemove(fence); Object.Destroy(blocker); blocker = null;
                actor.Vitals.Restore(100, 0); Set(actor, "DecisionTimer", 0f);
                Set(actor, "EscapeAfter", world.SimulationTime + 1000); Set(prey, "EscapeAfter", world.SimulationTime + 1000);
                int frames = 0;
                while (prey.Alive && frames++ < 250) { world.Tick(.05f); yield return null; }
                Check(!prey.Alive, "real hungry-predator behaviour still catches and kills nearby prey; activity="
                    + actor.Activity + "; hunger=" + actor.Vitals.Hunger + "; health=" + prey.Health.Current
                    + "; hunter=" + actor.transform.position + "; prey=" + prey.transform.position);
            }
            finally { world.Dispose(); if (blocker != null) Object.Destroy(blocker); Object.Destroy(hunter); }
        }
        yield return null;
        Check(UnityEngine.AI.NavMesh.GetSettingsCount() == originalAgentTypes, "disposing worlds removes all temporary navigation agent types");
        Object.Destroy(goat); Object.Destroy(simulation); Object.Destroy(material);
    }
    private static float Horizontal(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
}
