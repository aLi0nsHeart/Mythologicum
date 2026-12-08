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

/// <summary>Disposable native checks for cover waiting, physical attack leaps, effort, containment and reed selection.</summary>
[InitializeOnLoad]
public static class PounceAmbushValidation
{
    private const BindingFlags Hidden = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const string Running = "PounceAmbushValidation.running";
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "PounceAmbushResults.txt");
    private static MethodInfo Goal => typeof(CreatureWorld).GetMethod("SetGoal", Hidden, null,
        new[] { typeof(CreatureAgent), typeof(Vector3), typeof(bool) }, null);
    private static void Set(object target, string field, object value)
    { var info = target.GetType().GetField(field, Hidden); if (info != null) info.SetValue(target, value); else target.GetType().GetProperty(field, Hidden).SetValue(target, value); }
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("POUNCE PASS: " + why); }
    private static void Advance(CreatureWorld world, CreatureAgent actor)
    { Set(actor, "DecisionTimer", 100000f); world.Tick(.05f); }
    static PounceAmbushValidation()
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
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " native pounce and ambush checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error);
                Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "PounceAmbushValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static CreatureDefinition Profile(string id)
    {
        var d = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/" + id));
        d.visualPrefab = null; d.hungerPerSecond = d.energyDrainPerSecond = 0;
        d.initialHunger = id == "Goat" ? 0 : 100; d.Thirst.needsWater = false;
        d.randomEscapeChance = d.hungryEscapeChance = d.agitatedEscapeChance = d.crowdedEscapeChance = 0;
        return d;
    }
    public static void StartWithRegressions()
    { SessionState.SetBool("PounceAmbushValidation.regressions", true); Start(); }
    private static object State(CreatureAgent actor) => typeof(CreatureAgent).GetField("PounceState", Hidden).GetValue(actor);
    private static bool Active(CreatureAgent actor) => (bool)State(actor).GetType().GetField("Active", Hidden).GetValue(State(actor));
    private static bool Leap(CreatureWorld world, CreatureAgent actor, bool ambush = false)
        => (bool)typeof(CreatureWorld).GetMethod("TryBeginPounce", Hidden).Invoke(world, new object[] { actor, ambush });
    private static IEnumerator Warm(CreatureWorld world, CreatureAgent actor)
    {
        Goal.Invoke(world, new object[] { actor, actor.transform.position, true }); int frames = 0;
        while (actor.Motion.Result == CreaturePathResult.Pending && frames++ < 800)
        { Advance(world, actor); yield return null; }
        Set(actor, "DecisionTimer", 0f);
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        var source = Resources.Load<CreatureDefinition>("Creatures/Chupacabra");
        Check(source.Pounce.enabled && source.Stalking.waitInCover && source.Stalking.perchInTrees,
            "Unity imports Chupacabra leap and tree/bush ambush settings");
        Check(Resources.Load<CreatureDefinition>("Creatures/Nokk").Aquatic.preferAmbushCover, "Unity imports Nokk reed preference");
        Check(Loc.Enum(CreatureActivity.Pouncing) != "enum.CreatureActivity.Pouncing", "new activity has an English localization");
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var origin = new Vector3(1000, 0, -1000);
        foreach (bool tree in new[] { true, false })
        {
            var profile = Profile("Chupacabra"); var goatProfile = Profile("Goat");
            var grid = new SquareBuildGrid(origin, 2, 32, 32); var fences = new FenceLayout(grid);
            var environment = new EnvironmentGrid(grid);
            if (tree) environment.AddTree(new Vector2Int(10, 10));
            else grid.Habitat.PaintBiome(new Vector2(10.5f, 10.5f), .49f, HabitatBiome.Thicket, _ => true, out _);
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material,
                new[] { profile, goatProfile }, environment);
            try
            {
                Check(world.TrySpawn(profile, new Vector2Int(10, 10)), "spawn cover hunter");
                var actor = world.Agents.Last(); Set(actor, "EscapeAfter", 100000f);
                var warm = Warm(world, actor); while (warm.MoveNext()) yield return warm.Current;
                int frames = 0;
                while ((actor.Activity != CreatureActivity.Ambushing || tree && actor.transform.position.y < profile.bodyScale.y + 1.7f) && frames++ < 500)
                { world.Tick(.05f); yield return null; }
                Check(actor.Activity == CreatureActivity.Ambushing, "waits in " + (tree ? "tree" : "bush") + " before prey exists");
                Check(!tree || actor.transform.position.y > profile.bodyScale.y + 1.7f, "tree waiting pose physically climbs above the ground");
                var prey = world.SpawnExternal(goatProfile, new Vector2Int(10, 13));
                Check(prey != null, "spawn ambush victim");
                Check(!world.CanSee(prey, actor, 20), "waiting predator remains concealed from distant prey; activity=" + actor.Activity
                    + " concealed=" + world.IsConcealedPredator(actor) + " elevation=" + actor.transform.position.y);
                float energy = actor.Energy.Energy; frames = 0;
                while (!Active(actor) && frames++ < 250) { world.Tick(.05f); yield return null; }
                Check(Active(actor), "ambush launches a real attack leap");
                Check(Mathf.Abs(actor.Energy.Energy - (energy - profile.Pounce.energyCost)) < .01f, "leap spends energy exactly once");
                float startZ = actor.transform.position.z, peak = actor.transform.position.y; frames = 0;
                while (Active(actor) && frames++ < 100)
                { world.Tick(.025f); peak = Mathf.Max(peak, actor.transform.position.y); yield return null; }
                Check(actor.transform.position.z > startZ + 3 && peak > profile.bodyScale.y + .5f, "visible multi-metre airborne movement");
                frames = 0;
                while (actor.Vitals.Hunger >= 100 && frames++ < 400) { world.Tick(.05f); yield return null; }
                Check(!prey.Alive && actor.Vitals.Hunger < 100, "ambush ends in a kill and a completed meal");
                Check(typeof(CreatureAgent).GetField("SleepTree", Hidden).GetValue(actor) == null,
                    "finished ambush releases its temporary tree reservation");
            }
            finally { world.Dispose(); Object.Destroy(profile); Object.Destroy(goatProfile); }
            yield return null;
        }
        {
            var profile = Profile("Chupacabra"); profile.Stalking.enabled = false;
            var goatProfile = Profile("Goat"); var grid = new SquareBuildGrid(origin, 2, 32, 32);
            var fences = new FenceLayout(grid);
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { profile, goatProfile });
            try
            {
                Check(world.TrySpawn(profile, new Vector2Int(10, 10)), "spawn chase subject"); var actor = world.Agents.Last();
                var warm = Warm(world, actor); while (warm.MoveNext()) yield return warm.Current;
                var prey = world.SpawnExternal(goatProfile, new Vector2Int(13, 10));
                Set(actor, "Prey", prey); Set(actor, "Activity", CreatureActivity.Hunting);
                Check(Leap(world, actor), "chase jump starts without ambush cover");
                float spent = actor.Energy.Energy;
                Check(!Leap(world, actor) && actor.Energy.Energy == spent, "one active leap cannot spend energy repeatedly");
                var points = new Vector3[21];
                int count = (int)typeof(CreatureWorld).GetMethod("PredictMotion", Hidden).Invoke(world, new object[] { actor, points });
                Check(count > 3 && points.Any(p => p.y > actor.transform.position.y + .3f), "developer display shows the actual leap arc");
                world.Tick(.05f);
                for (int z = 0; z < 32; z++) fences.TryAdd(new FenceEdge(new Vector2Int(12, z), false), FenceKind.Spiked);
                int frames = 0; while (Active(actor) && frames++ < 100) { Advance(world, actor); yield return null; }
                Check(actor.transform.position.x < origin.x + 24 && actor.transform.position.y < profile.bodyScale.y + .02f,
                    "fence added mid-flight causes a safe landing on the near side");
                float cooldown = world.CapturePounceCooldown(actor);
                Check(cooldown > 0, "blocked leap still consumes cooldown");
                var saved = JsonUtility.FromJson<SavedActor>(JsonUtility.ToJson(new SavedActor { pounceCooldown = cooldown }));
                Set(State(actor), "ReadyAt", 0f); world.RestorePounceCooldown(actor, saved.pounceCooldown);
                Check(Mathf.Abs(world.CapturePounceCooldown(actor) - cooldown) < .001f, "optional saved cooldown round-trips and restores");
                Set(State(actor), "ReadyAt", 0f); Set(State(actor), "CheckAfter", 0f); Set(actor, "Prey", prey);
                float before = actor.Energy.Energy;
                Check(!Leap(world, actor) && actor.Energy.Energy == before, "leap cannot bypass a pre-existing spiked fence");
                foreach (var edge in fences.Edges.ToArray()) fences.TryRemove(edge);
                Set(actor, "Energy", new CreatureEnergy(profile.Pounce.energyCost + profile.Pounce.minimumEnergyReserve - .1f));
                Set(State(actor), "CheckAfter", 0f);
                Check(!Leap(world, actor), "exhausted hunter refuses another leap");
            }
            finally { world.Dispose(); Object.Destroy(profile); Object.Destroy(goatProfile); }
            yield return null;
        }
        {
            var profile = Profile("Nokk"); var goat = Profile("Goat"); var grid = new SquareBuildGrid(origin, 2, 28, 28);
            for (int x = 10; x <= 14; x++) for (int z = 10; z <= 14; z++)
                grid.Habitat.PaintBiome(new Vector2(x + .5f, z + .5f), .49f, HabitatBiome.Swamp, _ => true, out _);
            var parent = new GameObject("Reed test"); var plants = new DecorationConstruction(grid, parent.transform, material);
            var fences = new FenceLayout(grid); var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { profile, goat });
            try
            {
                world.ConfigureForagePlants(plants);
                Check(world.TrySpawn(profile, new Vector2Int(13, 12)), "spawn Nokk near reeds");
                var actor = world.Agents.Last(); Set(actor, "EscapeAfter", 100000f);
                int frames = 0; while (actor.Activity != CreatureActivity.Ambushing && frames++ < 600)
                { world.Tick(.05f); yield return null; }
                Check(actor.Activity == CreatureActivity.Ambushing, "open bank remains usable before reeds are planted");
                Check(plants.TryPlace(plants.Get("reeds"), new Vector2Int(11, 12)), "place real reeds after Nokk starts waiting");
                frames = 0; while ((actor.Activity != CreatureActivity.Ambushing || actor.Cell != new Vector2Int(11, 12)) && frames++ < 600)
                { world.Tick(.05f); yield return null; }
                Check(actor.Activity == CreatureActivity.Ambushing && actor.Cell == new Vector2Int(11, 12), "Nokk settles in reed cover instead of an open bank");
                Check(plants.TryEatPlant(new Vector2Int(11, 12)) && plants.HasAmbushCover(new Vector2Int(11, 12)),
                    "grazing depletes food but does not delete reed cover");
            }
            finally { world.Dispose(); plants.Dispose(); Object.Destroy(parent); Object.Destroy(profile); Object.Destroy(goat); }
            yield return null;
        }
        Object.Destroy(material);
        if (SessionState.GetBool("PounceAmbushValidation.regressions", false))
        {
            SessionState.SetBool("PounceAmbushValidation.regressions", false);
            SessionState.SetBool("PredatorFeedingValidation.regressions", true);
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("PredatorFeedingValidation")).First(t => t != null);
            var regression = (IEnumerator)type.GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            while (regression.MoveNext()) yield return regression.Current;
            Check(true, "feeding, navigation, containment and momentum regressions passed");
        }
    }
}
