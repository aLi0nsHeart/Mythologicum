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
public static class PredatorFeedingValidation
{
    private const BindingFlags Hidden = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const string Running = "PredatorFeedingValidation.running";
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "PredatorFeedingResults.txt");
    private static MethodInfo Goal => typeof(CreatureWorld).GetMethod("SetGoal", Hidden, null,
        new[] { typeof(CreatureAgent), typeof(Vector3), typeof(bool) }, null);
    private static void Set(object target, string field, object value)
    { var info = target.GetType().GetField(field, Hidden); if (info != null) info.SetValue(target, value); else target.GetType().GetProperty(field, Hidden).SetValue(target, value); }
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("PREDATOR PASS: " + why); }
    private static void Advance(CreatureWorld world, CreatureAgent actor)
    { Set(actor, "DecisionTimer", 100000f); world.Tick(.05f); }
    static PredatorFeedingValidation()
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
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " native predator feeding checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error);
                Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "PredatorFeedingValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    public static void StartWithRegressions()
    { SessionState.SetBool("PredatorFeedingValidation.regressions", true); Start(); }
    private static CreatureDefinition Profile(CreatureDefinition source)
    {
        var d = Object.Instantiate(source); d.name = source.name; d.visualPrefab = null;
        d.hungerPerSecond = 0; d.initialHunger = d.HuntsPrey ? 100 : 0;
        d.Thirst.needsWater = false; d.energyDrainPerSecond = 0;
        d.randomEscapeChance = d.hungryEscapeChance = d.agitatedEscapeChance = d.crowdedEscapeChance = 0;
        return d;
    }
    private static CreatureAgent Captor(CreatureAgent actor) => (CreatureAgent)typeof(CreatureAgent).GetField("CapturedBy", Hidden).GetValue(actor);
    private static readonly System.Collections.Generic.List<string> failures = new System.Collections.Generic.List<string>();
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        failures.Clear();
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var simulation = Object.Instantiate(CreatureSimulationDefinition.Current); simulation.navigationRebuildDelay = .05f;
        var origin = new Vector3(1000, 0, -1000);
        var roster = Resources.LoadAll<CreatureDefinition>("Creatures")
            .Where(d => (d.tags & (CreatureTags.Staff | CreatureTags.Visitor)) == 0).OrderBy(d => d.name).ToArray();
        Check(roster.Length >= 28, "complete imported roster audited, including herbivores and non-food feeders");
        foreach (var species in roster)
        {
            Check(species.maximumHealth > 0 && species.walkSpeed > 0 && species.runSpeed >= species.walkSpeed
                && species.interactionRange > 0 && species.visionRange >= species.interactionRange
                && species.sleepRecoveryPerSecond > 0 && species.wakeThreshold > species.sleepThreshold,
                "usable health, movement, perception and rest settings: " + species.name);
            if (!species.needsFood) Check(species.HungerRate == 0 && species.StartingHunger == 0, "food-free exception remains full: " + species.name);
            else Check(species.foodRelief > 0 && (species.feedsOnFear || species.diet == CreatureDiet.Herbivore
                    || roster.Any(food => food != species && (food.tags & species.EdiblePreyTags) != 0)),
                "supported feeding source exists: " + species.name);
        }
        var profiles = roster
            .Where(d => d.needsFood && d.HuntsPrey && !d.feedsOnFear && (d.tags & (CreatureTags.Staff | CreatureTags.Visitor)) == 0)
            .OrderBy(d => d.name).ToArray();
        Check(profiles.Length >= 19, "full food-requiring predator roster imported");
        Check(Resources.Load<CreatureDefinition>("Creatures/Chupacabra").runSpeed == 6.2f,
            "Unity imports the faster Chupacabra setting from contiguous YAML");
        foreach (var source in profiles)
        {
            UnityEngine.Random.InitState(1457);
            var hunterProfile = Profile(source);
            var preyProfile = Profile(Resources.Load<CreatureDefinition>(hunterProfile.Aquatic.waterOnly ? "Creatures/FishSchool" : "Creatures/Goat"));
            var grid = new SquareBuildGrid(origin, 2, hunterProfile.Aquatic.ambushFromWater ? 28 : 80,
                hunterProfile.Aquatic.ambushFromWater ? 28 : 80);
            if (hunterProfile.Aquatic.waterOnly)
            {
                var edits = Enumerable.Range(1, 78).SelectMany(x => Enumerable.Range(1, 78)
                    .Select(z => new WaterSurfaceEdit(new Vector2Int(x, z), true, 0))).ToArray();
                Check(grid.Habitat.TryApplyTankWaterSurfaces(edits, out _, -8), "aquarium prepared for " + source.name);
            }
            else if (hunterProfile.Aquatic.ambushFromWater)
                for (int x = 10; x <= 14; x++) for (int z = 10; z <= 14; z++)
                    grid.Habitat.PaintBiome(new Vector2(x + .5f, z + .5f), .49f, HabitatBiome.Swamp, _ => true, out _);
            var fences = new FenceLayout(grid);
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material,
                new[] { hunterProfile, preyProfile }, simulationSettings: simulation);
            try
            {
                Check(world.TrySpawn(hunterProfile, new Vector2Int(12, 12)), "spawn imported hunter " + source.name);
                var hunter = world.Agents.Last(); Set(hunter, "EscapeAfter", 100000f);
                // Bake before releasing a full-speed victim. Editor test time can
                // advance much faster than the asynchronous native surface bake.
                Set(hunter, "DecisionTimer", 100000f);
                Goal.Invoke(world, new object[] { hunter, hunter.transform.position, true });
                int warm = 0;
                while (hunter.Motion.Result == CreaturePathResult.Pending && warm++ < 800)
                { Set(hunter, "DecisionTimer", 100000f); world.Tick(.05f); yield return null; }
                Set(hunter, "DecisionTimer", 0f);
                if (hunterProfile.Aquatic.ambushFromWater)
                {
                    int settle = 0;
                    while (hunter.Activity != CreatureActivity.Ambushing && settle++ < 500)
                    { world.Tick(.05f); yield return null; }
                    Check(hunter.Activity == CreatureActivity.Ambushing, source.name + " chooses a real shoreline ambush site");
                }
                Vector3 start = hunter.transform.position + Vector3.forward * (hunterProfile.Aquatic.ambushFromWater ? 5 : 6);
                var prey = world.SpawnExternal(preyProfile, grid.WorldToCell(start));
                Check(prey != null, "spawn moving food for " + source.name);
                prey.transform.position = world.ProjectAquaticPosition(prey, start);
                float elapsed = 0, topSpeed = 0; bool launched = false, grabbed = false; float minDistance = 10000;
                while (hunter.Vitals.Hunger >= 100 && elapsed < 45)
                {
                    float dt = .05f;
                    if (prey.Alive && Captor(prey) == null)
                    {
                        Vector3 direction = hunterProfile.Aquatic.ambushFromWater && !launched ? Vector3.back : Vector3.forward;
                        float speed = hunterProfile.Aquatic.waterOnly ? preyProfile.Aquatic.swimSpeed : preyProfile.runSpeed;
                        Set(prey.Motion, "Velocity", direction * speed);
                        var next = world.ProjectAquaticPosition(prey, prey.transform.position + direction * speed * dt);
                        if (grid.Contains(grid.WorldToCell(next))) { prey.transform.position = next; Set(prey, "Cell", grid.WorldToCell(next)); }
                    }
                    world.Tick(dt); elapsed += dt;
                    launched |= hunter.Activity == CreatureActivity.Hunting;
                    grabbed |= Captor(prey) == hunter;
                    topSpeed = Mathf.Max(topSpeed, hunter.Motion.Speed);
                    minDistance = Mathf.Min(minDistance, Vector3.Distance(hunter.transform.position, prey.transform.position));
                    yield return null;
                }
                string details = source.name + " hunger=" + hunter.Vitals.Hunger.ToString("F1") + " activity=" + hunter.Activity
                    + " preyHealth=" + prey.Health.Current + " seconds=" + elapsed.ToString("F1")
                    + " topSpeed=" + topSpeed.ToString("F1") + " nearest=" + minDistance.ToString("F2") + " grabbed=" + grabbed
                    + " pose=" + hunter.transform.position + " cell=" + hunter.Cell + " route=" + hunter.Motion.Path.Count
                    + " result=" + hunter.Motion.Result + " destination=" + hunter.Motion.Destination;
                if (hunter.Vitals.Hunger >= 100 || prey.Alive) { failures.Add(details); Debug.Log("PREDATOR FAILURE: " + details); }
                else Check(true, "moving prey killed and hunger relieved: " + details);
            }
            finally { world.Dispose(); Object.Destroy(hunterProfile); Object.Destroy(preyProfile); }
            yield return null;
        }
        foreach (var source in profiles.Where(d => !d.Aquatic.waterOnly && !d.Aquatic.ambushFromWater))
        foreach (int seed in new[] { 1717, 31415 })
        {
            string species = source.name;
            UnityEngine.Random.InitState(seed);
            var hunterProfile = Profile(source);
            var goatProfile = Profile(Resources.Load<CreatureDefinition>("Creatures/Goat"));
            var grid = new SquareBuildGrid(origin, 2, 40, 40);
            if (species == "Wendigo")
                for (int x = 10; x <= 14; x++) for (int z = 10; z <= 14; z++)
                    grid.Habitat.PaintBiome(new Vector2(x + .5f, z + .5f), .49f, HabitatBiome.Thicket, _ => true, out _);
            var fences = new FenceLayout(grid);
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material,
                new[] { hunterProfile, goatProfile }, simulationSettings: simulation);
            try
            {
                Check(world.TrySpawn(hunterProfile, new Vector2Int(12, 12)), "spawn autonomous " + species);
                var hunter = world.Agents.Last(); Set(hunter, "EscapeAfter", 100000f);
                Set(hunter, "DecisionTimer", 100000f); Goal.Invoke(world, new object[] { hunter, hunter.transform.position, true });
                int frames = 0;
                while (hunter.Motion.Result == CreaturePathResult.Pending && frames++ < 800)
                { Set(hunter, "DecisionTimer", 100000f); world.Tick(.05f); yield return null; }
                Check(world.TrySpawn(goatProfile, new Vector2Int(12, 15)), "spawn autonomous goat for " + species);
                var goat = world.Agents.Last(); Set(goat, "EscapeAfter", 100000f); Set(hunter, "DecisionTimer", 0f);
                bool stalked = false; frames = 0;
                while (hunter.Vitals.Hunger >= 100 && frames++ < 900)
                { world.Tick(.05f); stalked |= hunter.Activity == CreatureActivity.Stalking; yield return null; }
                string details = species + " seed=" + seed + " hunger=" + hunter.Vitals.Hunger + " activity=" + hunter.Activity
                    + " health=" + goat.Health.Current + " distance=" + Vector3.Distance(hunter.transform.position, goat.transform.position)
                    + " result=" + hunter.Motion.Result + " route=" + hunter.Motion.Path.Count;
                if (goat.Alive || hunter.Vitals.Hunger >= 100) { failures.Add(details); Debug.Log("PREDATOR FAILURE: autonomous " + details); }
                else Check(true, species + " feeds with both predator and goat using their real decisions; seed=" + seed);
                if (species == "Wendigo" && !goat.Alive) Check(stalked, "Wendigo uses cover stalking before the successful attack");
            }
            finally { world.Dispose(); Object.Destroy(hunterProfile); Object.Destroy(goatProfile); }
            yield return null;
        }
        Object.Destroy(material); Object.Destroy(simulation);
        Check(failures.Count == 0, "all predator feeding scenarios passed: " + string.Join("; ", failures));
        if (SessionState.GetBool("PredatorFeedingValidation.regressions", false))
        {
            SessionState.SetBool("PredatorFeedingValidation.regressions", false);
            foreach (string name in new[] { "CreatureWorldNavigationValidation", "CreatureMomentumValidation" })
            {
                var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null);
                if (type == null) throw new Exception("Copy the regression fixture into Assets/Editor: " + name);
                var regression = (IEnumerator)type.GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
                while (regression.MoveNext()) yield return regression.Current;
                Check(true, name + " passed after predator feeding scenarios");
            }
        }
    }
}
