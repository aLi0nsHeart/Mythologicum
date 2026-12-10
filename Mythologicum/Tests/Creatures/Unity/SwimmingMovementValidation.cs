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

/// <summary>Native 3D swimming, depth steering, surfacing, shore transitions and containment checks.</summary>
[InitializeOnLoad]
public static class SwimmingMovementValidation
{
    private const BindingFlags Hidden = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const string Running = "SwimmingMovementValidation.running";
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "SwimmingMovementResults.txt");
    private static MethodInfo Goal => typeof(CreatureWorld).GetMethod("SetGoal", Hidden, null,
        new[] { typeof(CreatureAgent), typeof(Vector3), typeof(bool) }, null);
    private static void Set(object target, string field, object value)
    { var info = target.GetType().GetField(field, Hidden); if (info != null) info.SetValue(target, value); else target.GetType().GetProperty(field, Hidden).SetValue(target, value); }
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("SWIM PASS: " + why); }
    private static void Advance(CreatureWorld world, CreatureAgent actor)
    { Set(actor, "DecisionTimer", 100000f); world.Tick(.05f); }
    static SwimmingMovementValidation()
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
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " native swimming movement checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error);
                Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "SwimmingMovementValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    public static void StartWithSave()
    { SessionState.SetBool("SwimmingMovementValidation.save", true); Start(); }
    public static void StartWithCareAndSave()
    { SessionState.SetBool("SwimmingMovementValidation.care", true); StartWithSave(); }
    private static CreatureDefinition Profile(string id)
    {
        var d = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/" + id)); d.name = id; d.visualPrefab = null;
        d.needsFood = false; d.Thirst.needsWater = false; d.energyDrainPerSecond = d.hungerPerSecond = 0;
        d.randomEscapeChance = d.hungryEscapeChance = d.agitatedEscapeChance = d.crowdedEscapeChance = 0;
        d.pauseMinSeconds = d.pauseMaxSeconds = 10000;
        return d;
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        UnityEngine.Random.InitState(1717);
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var origin = new Vector3(1000, 0, -1000); var grid = new SquareBuildGrid(origin, 2, 40, 40);
        var edits = Enumerable.Range(1, 38).SelectMany(x => Enumerable.Range(1, 38).Select(z => new WaterSurfaceEdit(new Vector2Int(x, z), true, 0))).ToArray();
        Check(grid.Habitat.TryApplyTankWaterSurfaces(edits, out _, -8), "deep aquarium prepared");
        var whale = Profile("Illhveli"); whale.Aquatic.continuousSwimming = whale.Aquatic.breathesAir = false;
        var fish = Profile("FishSchool"); var fences = new FenceLayout(grid);
        var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { whale, fish });
        try
        {
            Check(world.TrySpawn(whale, new Vector2Int(10, 10)), "spawn native swimming profile");
            var actor = world.Agents.Last(); Set(actor, "Activity", CreatureActivity.Wandering);
            Vector3 deep = origin + new Vector3(36, -6, 30);
            Check((bool)Goal.Invoke(world, new object[] { actor, deep, true }), "request true underwater XYZ destination");
            var preview = new Vector3[21]; var before = actor.transform.position; var velocity = actor.Motion.Velocity;
            int count = (int)typeof(CreatureWorld).GetMethod("PredictMotion", Hidden).Invoke(world, new object[] { actor, preview });
            Check(count > 3 && actor.transform.position == before && actor.Motion.Velocity == velocity, "developer swim prediction is read-only");
            for (int i = 0; i < 3; i++) { Set(actor, "DecisionTimer", 100000f); world.Tick(1f / 30); }
            Check(Vector3.Distance(actor.transform.position, preview[1]) < .02f, "developer depth curve matches real integration");
            int frames = 0;
            while ((actor.Motion.Path.Count > 0 || actor.Motion.Result == CreaturePathResult.Pending) && frames++ < 1200) { Advance(world, actor); yield return null; }
            Check(frames < 1200 && Vector3.Distance(actor.transform.position, deep) < .35f, "swimmer reaches deep destination; pose=" + actor.transform.position + " result=" + actor.Motion.Result);
            var shallow = origin + new Vector3(44, -.6f, 35);
            Goal.Invoke(world, new object[] { actor, shallow, true }); frames = 0;
            while (actor.Motion.Path.Count > 0 && frames++ < 1200) { Advance(world, actor); yield return null; }
            Check(frames < 1200 && actor.transform.position.y > -1, "same swimmer rises to another level");
            deep = actor.transform.position; deep.y = -6;
            Check((bool)Goal.Invoke(world, new object[] { actor, deep, true }) && actor.Motion.Path.Count > 0, "vertical-only route is not mistaken for arrival");
            frames = 0;
            while (actor.Motion.Path.Count > 0 && frames++ < 1000) { Advance(world, actor); yield return null; }
            Check(frames < 1000 && actor.transform.position.y < -5.6f, "pure vertical dive completes");
            var prey = world.SpawnExternal(fish, actor.Cell + new Vector2Int(2, 0));
            Check(prey != null, "spawn separate prey for depth interaction check");
            prey.transform.position = actor.transform.position + Vector3.up * 4;
            Check(!(bool)typeof(CreatureWorld).GetMethod("CanInteract", Hidden).Invoke(world, new object[] { actor, prey }), "hunter cannot bite prey four metres above it");
            world.RemoveExternal(prey);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = origin + new Vector3(52, -3.5f, 35); cube.transform.localScale = new Vector3(4, 4, 8); Physics.SyncTransforms();
            var target = origin + new Vector3(62, -3.5f, 35);
            Check((bool)Goal.Invoke(world, new object[] { actor, target, true }), "volume path finds an obstacle detour");
            frames = 0;
            while ((actor.Motion.Path.Count > 0 || actor.Motion.Result == CreaturePathResult.Pending) && frames++ < 1600) { Advance(world, actor); yield return null; }
            Check(frames < 1600 && Vector3.Distance(actor.transform.position, target) < .35f, "underwater obstacle detour completes; pose=" + actor.transform.position + " result=" + actor.Motion.Result);
            Object.Destroy(cube); yield return null;
            Check(!(bool)Goal.Invoke(world, new object[] { actor, origin + new Vector3(79, -3, 35), true }), "water-only species cannot route onto dry land");
            whale.Aquatic.continuousSwimming = true;
            Set(actor, "Activity", CreatureActivity.Resting); actor.Motion.Path.Clear();
            float distance = 0; var previous = actor.transform.position; float minimum = 1000;
            for (int i = 0; i < 160; i++) { Advance(world, actor); if (i > 20) minimum = Mathf.Min(minimum, actor.Motion.Speed); distance += Vector3.Distance(previous, actor.transform.position); previous = actor.transform.position; yield return null; }
            Check(minimum > .1f && distance > 10, "continuous swimmer cruises instead of stopping midwater");
            Set(actor, "Energy", new CreatureEnergy(0)); Set(actor, "Activity", CreatureActivity.Sleeping); previous = actor.transform.position;
            for (int i = 0; i < 100; i++) { Advance(world, actor); yield return null; }
            Check(actor.Energy.Energy > 20 && Vector3.Distance(previous, actor.transform.position) > 1, "slow swimming rest restores energy while moving");
            whale.Aquatic.breathesAir = true; whale.Aquatic.breathHoldSeconds = 6; whale.Aquatic.surfaceSeconds = .3f;
            Set(actor, "Activity", CreatureActivity.Resting);
            var submerged = actor.transform.position; submerged.y = -6;
            world.RestoreSwimmingPose(actor, submerged, Vector3.zero, .1f); frames = 0; bool surfaced = false;
            while (frames++ < 1200)
            {
                Advance(world, actor); surfaced |= actor.Activity == CreatureActivity.Surfacing;
                if (surfaced && actor.transform.position.y > -.6f && world.SwimmingBreath(actor) > 5.5f) break;
                yield return null;
            }
            Check(frames < 1200 && surfaced, "air-breathing animal rises to the surface and replenishes its breath; pose=" + actor.transform.position);
            var savedPose = actor.transform.position; savedPose.y = -4; var savedVelocity = new Vector3(1, -.4f, .5f);
            world.RestoreSwimmingPose(actor, savedPose, savedVelocity, 2);
            Check(Vector3.Distance(actor.transform.position, savedPose) < .001f && actor.Motion.Velocity == savedVelocity && world.SwimmingBreath(actor) == 2, "depth, velocity and breath restore exactly");
            world.RefreshGroundPositions();
            Check(Vector3.Distance(actor.transform.position, savedPose) < .001f, "terrain attachment refresh preserves underwater depth");
            var safe = origin + new Vector3(40, -3, 40);
            world.RestoreSwimmingPose(actor, safe, Vector3.zero, 40); Set(actor, "Activity", CreatureActivity.Wandering);
            Check((bool)Goal.Invoke(world, new object[] { actor, origin + new Vector3(60, -5, 40), true }), "route planned before a new underwater barrier");
            for (int z = 1; z < 39; z++) fences.TryAdd(new FenceEdge(new Vector2Int(24, z), false), FenceKind.Aquarium);
            for (int i = 0; i < 160; i++)
            {
                Advance(world, actor);
                if (actor.transform.position.x > origin.x + 48) throw new Exception("Swimmer crossed a new tank wall");
                yield return null;
            }
            Check(actor.transform.position.x < origin.x + 48 && fences.Edges.All(e => fences.HealthAt(e) == fences.MaximumHealthAt(e)),
                "new tank walls stop deep swimmers without accidental fence damage");
        }
        finally { world.Dispose(); Object.Destroy(whale); Object.Destroy(fish); }
        yield return null;
        foreach (var source in Resources.LoadAll<CreatureDefinition>("Creatures").Where(d => d.Aquatic.canSwim))
        {
            var profile = Profile(source.name); profile.Aquatic.breathesAir = profile.Aquatic.continuousSwimming = false;
            var map = new SquareBuildGrid(origin, 2, 32, 32);
            var water = Enumerable.Range(1, 30).SelectMany(x => Enumerable.Range(1, 30).Select(z => new WaterSurfaceEdit(new Vector2Int(x, z), true, 0))).ToArray();
            map.Habitat.TryApplyTankWaterSurfaces(water, out _, -8);
            var layout = new FenceLayout(map); var simulation = new CreatureWorld(map, layout, new ParkBuildingNetwork(map, layout), null, material, new[] { profile });
            try
            {
                Check(simulation.TrySpawn(profile, new Vector2Int(10, 10)), "spawn water roster " + source.name);
                var actor = simulation.Agents.Last(); Set(actor, "Activity", CreatureActivity.Wandering);
                var target = origin + new Vector3(34, -4, 31);
                Check((bool)Goal.Invoke(simulation, new object[] { actor, target, true }), "water roster requests a depth: " + source.name);
                int frames = 0;
                while ((actor.Motion.Path.Count > 0 || actor.Motion.Result == CreaturePathResult.Pending) && frames++ < 800) { Advance(simulation, actor); yield return null; }
                Check(frames < 800 && Vector3.Distance(actor.transform.position, target) < .4f, "water roster moves in 3D: " + source.name);
            }
            finally { simulation.Dispose(); Object.Destroy(profile); }
            yield return null;
        }
        foreach (bool swamp in new[] { false, true })
        {
            var kappa = Profile("Kappa"); var map = new SquareBuildGrid(origin, 2, 24, 24);
            if (swamp)
                for (int x = 7; x < 16; x++) for (int z = 7; z < 16; z++)
                    map.Habitat.PaintBiome(new Vector2(x + .5f, z + .5f), .49f, HabitatBiome.Swamp, _ => true, out _);
            else
            {
                var water = Enumerable.Range(4, 12).SelectMany(x => Enumerable.Range(4, 12).Select(z => new WaterSurfaceEdit(new Vector2Int(x, z), true, 0))).ToArray();
                map.Habitat.TryApplyTankWaterSurfaces(water, out _, -4);
            }
            var layout = new FenceLayout(map); var simulation = new CreatureWorld(map, layout, new ParkBuildingNetwork(map, layout), null, material, new[] { kappa });
            try
            {
                Check(simulation.TrySpawn(kappa, new Vector2Int(10, 10)), "spawn amphibian for " + (swamp ? "swamp" : "shore transition"));
                var actor = simulation.Agents.Last(); Set(actor, "Activity", CreatureActivity.Wandering);
                var target = origin + (swamp ? new Vector3(27, -7, 25) : new Vector3(36, kappa.bodyScale.y, 21));
                Check((bool)Goal.Invoke(simulation, new object[] { actor, target, true }), "amphibian accepts habitat route");
                int frames = 0;
                while ((actor.Motion.Path.Count > 0 || actor.Motion.Result == CreaturePathResult.Pending) && frames++ < 1600) { Advance(simulation, actor); yield return null; }
                if (swamp)
                    Check(frames < 1600 && Mathf.Abs(actor.transform.position.y - kappa.Aquatic.SwimmingHeight(map, actor.transform.position, kappa.bodyScale.y)) < .05f,
                        "swamp remains shallow instead of creating an underground water volume");
                else Check(frames < 1600 && !map.Habitat.IsWater(actor.Cell)
                    && Vector2.Distance(new Vector2(actor.transform.position.x, actor.transform.position.z), new Vector2(target.x, target.z)) < .5f,
                        "amphibian rises at an open bank and steps onto dry land; pose=" + actor.transform.position + " result=" + actor.Motion.Result);
                var whaleProfile = Resources.Load<CreatureDefinition>("Creatures/Illhveli");
                Check(!simulation.CanOccupy(whaleProfile, new Vector2Int(10, 10)) || !swamp, "whale still rejects swamp habitat");
            }
            finally { simulation.Dispose(); Object.Destroy(kappa); }
            yield return null;
        }
        Object.Destroy(material);
        yield return null;
        if (SessionState.GetBool("SwimmingMovementValidation.care", false))
        {
            SessionState.SetBool("SwimmingMovementValidation.care", false);
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("CreatureCareRosterValidation")).First(t => t != null);
            var validation = (IEnumerator)type.GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            while (validation.MoveNext()) yield return validation.Current;
            File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(), "CreatureCareRosterResults.txt"),
                "PASS: " + type.GetField("checks", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null) + " full-roster care checks after swimming changes.");
            Check(true, "full-roster sleep and care checks passed");
        }
        if (SessionState.GetBool("SwimmingMovementValidation.save", false))
        {
            SessionState.SetBool("SwimmingMovementValidation.save", false);
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SwimmingSaveValidation")).First(t => t != null);
            var validation = (IEnumerator)type.GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            while (validation.MoveNext()) yield return validation.Current;
            File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(), "SwimmingSaveResults.txt"),
                "PASS: " + type.GetField("checks", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null) + " swimming save and restore checks.");
            Check(true, "production save and scene-load checks passed");
        }
    }
}

