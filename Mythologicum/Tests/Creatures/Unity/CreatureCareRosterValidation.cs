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

/// <summary>Imported species rest, hydration, plant/fear feeding and food-free exceptions in native Unity.</summary>
[InitializeOnLoad]
public static class CreatureCareRosterValidation
{
    private const BindingFlags Hidden = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const string Running = "CreatureCareRosterValidation.running";
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "CreatureCareRosterResults.txt");
    private static void Set(object target, string field, object value)
    { var info = target.GetType().GetField(field, Hidden); if (info != null) info.SetValue(target, value); else target.GetType().GetProperty(field, Hidden).SetValue(target, value); }
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("ROSTER CARE PASS: " + why); }
    static CreatureCareRosterValidation()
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
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " native full-roster care checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error);
                Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "CreatureCareRosterValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static readonly System.Collections.Generic.List<string> failures = new System.Collections.Generic.List<string>();
    private static void Observe(bool value, string why)
    { if (value) Check(true, why); else { failures.Add(why); Debug.Log("ROSTER CARE FAILURE: " + why); } }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        failures.Clear();
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var simulation = Object.Instantiate(CreatureSimulationDefinition.Current); simulation.navigationRebuildDelay = .05f;
        var origin = new Vector3(1000, 0, -1000);
        var roster = Resources.LoadAll<CreatureDefinition>("Creatures")
            .Where(d => (d.tags & (CreatureTags.Staff | CreatureTags.Visitor)) == 0).OrderBy(d => d.name).ToArray();
        foreach (var source in roster)
        {
            UnityEngine.Random.InitState(1717);
            string unchanged = JsonUtility.ToJson(source);
            var species = Object.Instantiate(source); species.name = source.name; species.visualPrefab = null;
            species.needsFood = false; species.hungerPerSecond = species.energyDrainPerSecond = 0;
            species.initialEnergy = 0; species.Thirst.needsWater = false; species.Thirst.thirstPerSecond = 0;
            species.randomEscapeChance = species.hungryEscapeChance = species.agitatedEscapeChance = species.crowdedEscapeChance = 0;
            var grid = new SquareBuildGrid(origin, 2, 24, 24); var environment = new EnvironmentGrid(grid);
            var fences = new FenceLayout(grid); var buildings = new ParkBuildingNetwork(grid, fences);
            if (source.Aquatic.waterOnly)
            {
                var edits = Enumerable.Range(1, 22).SelectMany(x => Enumerable.Range(1, 22)
                    .Select(z => new WaterSurfaceEdit(new Vector2Int(x, z), true, 0))).ToArray();
                Check(grid.Habitat.TryApplyTankWaterSurfaces(edits, out _, -8), "aquarium for " + source.name);
            }
            else if (source.Shelter.mode == CreatureShelterMode.Water)
                for (int x = 12; x < 17; x++) for (int z = 8; z < 17; z++)
                    grid.Habitat.PaintBiome(new Vector2(x + .5f, z + .5f), .49f, HabitatBiome.Swamp, _ => true, out _);
            if (source.Shelter.mode == CreatureShelterMode.TreeShade || source.Shelter.mode == CreatureShelterMode.TreeCanopy || source.Flight.canFly)
                environment.AddTree(new Vector2Int(12, 10));
            if (source.Shelter.mode == CreatureShelterMode.Gravestone) environment.AddGravestone(new Vector2Int(12, 10));
            var root = new GameObject("Roster care fixture");
            var shelters = new ShelterConstruction(grid, environment, root.transform, material);
            var troughs = new WaterTroughConstruction(grid, environment, root.transform, material);
            var plants = new DecorationConstruction(grid, root.transform, material);
            if (source.Shelter.mode == CreatureShelterMode.Cave) Check(shelters.TryPlaceCave(new Vector2Int(12, 10)), "cave for " + source.name);
            if (!source.Aquatic.waterOnly) Check(troughs.TryPlace(new Vector2Int(9, 10)), "trough for " + source.name);
            var world = new CreatureWorld(grid, fences, buildings, null, material, new[] { species }, environment, simulationSettings: simulation);
            world.ConfigureShelters(shelters); world.ConfigureDrinking(troughs, cell => grid.Habitat.IsWater(cell));
            world.ConfigureForagePlants(plants);
            try
            {
                var spawn = new Vector2Int(10, 10);
                Check(world.TrySpawn(species, spawn), "spawn imported care profile " + source.name);
                var actor = world.Agents.Last(); int frames = 0;
                while (actor.Energy.Energy < 20 && frames++ < 800) { world.Tick(.05f); yield return null; }
                Observe(actor.Energy.Energy >= 20, "reachable sleep restores energy: " + source.name
                    + "; activity=" + actor.Activity + " route=" + actor.Motion.Path.Count + " result=" + actor.Motion.Result);
                Set(actor, "Energy", new CreatureEnergy(100)); Set(actor, "DecisionTimer", 0f);
                if (source.Thirst.needsWater)
                {
                    species.Thirst.needsWater = true; actor.Vitals.Restore(0, 0, 100); frames = 0;
                    while (actor.Vitals.Thirst >= 100 && frames++ < 1000) { world.Tick(.05f); yield return null; }
                    Observe(actor.Vitals.Thirst < 100, "leaves shelter and hydrates: " + source.name
                        + "; activity=" + actor.Activity + " route=" + actor.Motion.Path.Count + " result=" + actor.Motion.Result);
                }
                species.Thirst.needsWater = false;
                if (source.needsFood && (source.diet == CreatureDiet.Herbivore || source.feedsOnFear))
                {
                    var food = new Vector2Int(10, 12);
                    if (source.feedsOnFear) Check(environment.AddScarecrow(food), "practice scarecrow for " + source.name);
                    else Check(plants.TryPlace(plants.Get("food-bush"), food), "edible bush for " + source.name);
                    species.needsFood = true; actor.Vitals.Restore(100, 0); Set(actor, "DecisionTimer", 0f); frames = 0;
                    bool flyingGrazer = source.Flight.canFly && source.diet == CreatureDiet.Herbivore;
                    if (flyingGrazer)
                    {
                        Set(actor, "Activity", CreatureActivity.Wandering);
                        world.RestoreFlightAltitude(actor, 4f);
                        Check(actor.IsAirborne, "Begin the grazing trip in flight: " + source.name);
                    }
                    while (actor.Vitals.Hunger >= 100 && frames++ < 1000) { world.Tick(.05f); yield return null; }
                    if (flyingGrazer)
                        Observe(world.FlightAltitude(actor) < .05f, "Lands beside the plant to eat: " + source.name);
                    Observe(actor.Vitals.Hunger < 100, "appropriate food relieves hunger: " + source.name
                        + "; activity=" + actor.Activity + " route=" + actor.Motion.Path.Count + " result=" + actor.Motion.Result);
                }
                if (!source.needsFood)
                {
                    actor.Vitals.Restore(100, 0); world.Tick(.05f);
                    Check(actor.Vitals.Hunger == 0, "food-free profile stays full: " + source.name);
                }
                if (source.needsFood && source.diet == CreatureDiet.Carnivore)
                    Observe((source.EdiblePreyTags & (CreatureTags.Visitor | CreatureTags.Staff)) == (CreatureTags.Visitor | CreatureTags.Staff),
                        "imported carnivore recognizes both visitors and staff as potential prey: " + source.name);
                Check(JsonUtility.ToJson(source) == unchanged, "original designer species asset remains unchanged: " + source.name);
            }
            finally { world.Dispose(); plants.Dispose(); troughs.Dispose(); shelters.Dispose(); Object.Destroy(root); Object.Destroy(species); }
            yield return null;
        }
        Object.Destroy(material); Object.Destroy(simulation);
        Check(failures.Count == 0, "full roster care audit: " + string.Join("; ", failures));
    }
}

