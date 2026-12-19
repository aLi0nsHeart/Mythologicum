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
public static class VisitorAttendanceNativeChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Running = "VisitorAttendanceNativeChecks.running";
    private static IEnumerator steps;
    private static int checks;
    private static double began;
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("ATTENDANCE PASS: " + why); }
    private static object Call(object owner, string method, params object[] args) => owner.GetType().GetMethod(method, Hidden).Invoke(owner, args);
    private static void Set(object owner, string name, object value)
    { var field = owner.GetType().GetField(name, Hidden); if (field != null) field.SetValue(owner, value); else owner.GetType().GetProperty(name, Hidden).SetValue(owner, value); }
    static VisitorAttendanceNativeChecks()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Running, false))
            { SessionState.SetBool(Running, false); began = EditorApplication.timeSinceStartup; steps = Run(); }
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 360) throw new Exception("Timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; File.WriteAllText("VisitorAttendanceResults.txt", "PASS: " + checks + " native attendance, quotas, patience and bounded arrival checks."); EditorApplication.Exit(0);
            } catch (Exception e) { steps = null; File.WriteAllText("VisitorAttendanceResults.txt", "FAIL after " + checks + ": " + e); EditorApplication.Exit(1); }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "VisitorAttendanceValidation";
        SessionState.SetBool(Running, true); EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        var imported = Resources.Load<VisitorDefinition>("Visitors/DefaultVisitors");
        Check(imported.arrivalDemandPerExtraEntrance == 1 && imported.mood.patienceSeconds == 240 && imported.maximumStaySeconds == 900,
            "Unity imports all new attendance settings and contiguous mood YAML");
        Check(imported.typeSettings.Length == 4 && imported.SettingsFor(VisitorType.Children).patienceMultiplier == .75f,
            "later serialized visitor-type settings survive the new mood block");
        var rules = new VisitorMoodRules { baselineLossPerSecond = 0 };
        var content = new VisitorMood(71, rules); var bored = new VisitorMood(20, rules); var happy = new VisitorMood(100, rules);
        for (int i = 0; i < 300; i++)
        { content.Tick(1, 0, 100, 0, false, false, 30, 900); bored.Tick(1, 0, 100, 0, false, false, 30, 900); happy.Tick(1, 0, 100, 0, false, false, 30, 900); }
        Check(content.ShouldLeave && bored.ShouldLeave && !happy.ShouldLeave, "ordinary happy visits extend beyond five minutes while poor visits still end earlier");
        for (int i = 300; i < 599; i++) happy.Tick(1, 0, 100, 0, true, true, 30, 900);
        Check(!happy.ShouldLeave, "fully satisfied visitors can enjoy almost ten minutes");
        happy.Tick(2, 0, 100, 0, true, true, 30, 900); Check(happy.ShouldLeave, "happy visitors eventually depart instead of staying forever");
        var leisurely = new VisitorMood(100, new VisitorMoodRules { patienceSeconds = 100000 });
        leisurely.Tick(900, 0, 100, 0, true, true, 30, imported.maximumStaySeconds); Check(leisurely.ShouldLeave, "absolute fifteen-minute stay cap is still enforced");
        var unhappy = new VisitorMood(0, rules); unhappy.Tick(29, 0, 100, 0, false, false, 30, 900);
        Check(!unhappy.ShouldLeave, "minimum stay retained"); unhappy.Tick(1, 0, 100, 0, false, false, 30, 900);
        Check(unhappy.ShouldLeave, "unhappy guests can still leave after thirty seconds");
        var restored = new VisitorMood(rules: rules); restored.Restore(85, 180, .5f, false);
        Check(restored.Age == 180 && restored.VisitProgress == .5f && restored.RemainingPatience == 120 && !restored.ShouldLeave,
            "saved age and normalized patience remain compatible with the new tuning");
        restored.Restore(100, 180, .5f, true); restored.Tick(1, 0, 100, 0, true, true, 30, 900);
        Check(restored.ShouldLeave, "loading never reverses an already committed departure");

        var grid = new SquareBuildGrid(new Vector3(6000, 0, 6000), 2, 24, 24) { CityPark = true };
        var fences = new FenceLayout(grid); var buildings = new ParkBuildingNetwork(grid, fences);
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var animal = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Goat"));
        animal.visualPrefab = null; animal.threat = animal.damage = 0; animal.needsFood = false; animal.Thirst.needsWater = false; animal.energyDrainPerSecond = 0;
        var simulation = ScriptableObject.CreateInstance<CreatureSimulationDefinition>(); simulation.populationLimit = 3; simulation.placementSpacingTiles = 0;
        var definition = Object.Instantiate(imported); definition.people = null; definition.initialHunger = definition.thirstPerSecond = definition.hungerPerSecond = definition.energyDrainPerSecond = 0;
        definition.initialEnergy = 100; definition.reputationRefreshSeconds = 100000; definition.mood.initialSatisfaction = 90;
        definition.mood.baselineLossPerSecond = definition.mood.maximumThirstLossPerSecond = 0;
        CreatureWorld world = new CreatureWorld(grid, fences, buildings, null, material, new[] { animal }, null, simulation);
        VisitorWorld visitors = new VisitorWorld(grid, fences, buildings, world, definition, new ParkEconomy(10000));
        try
        {
            buildings.StarRating = () => 5;
            for (int x = 1; x < 23; x++) for (int z = 1; z < 23; z++) grid.TryOccupy(new Vector2Int(x, z), BuildCellContent.Path);
            var entrance = new BuildingDefinition { kind = BuildingKind.ParkEntrance, width = 1, depth = 1, admissionPrice = 0 };
            var records = new List<ParkBuildingRecord>();
            foreach (var corner in new[] { new Vector2Int(12, 0), new Vector2Int(0, 12), new Vector2Int(23, 12), new Vector2Int(12, 23) })
            {
                var placed = buildings.TryPlace(grid.SnapEntrance(entrance, grid.CellCenter(corner))); Check(placed != null, "boundary entrance placed");
                records.Add(placed); buildings.Refresh();
                Check(buildings.OpenEntranceCount == records.Count, "connected entrances open independently");
                Check(Math.Abs(visitors.ArrivalDemandMultiplier / visitors.Reputation.DemandMultiplier - records.Count) < .001f,
                    "arrival demand scales linearly with open entrance count");
                Check(visitors.MaximumVisitors == 30 * (1 << (records.Count - 1)), "the existing doubling of capacity is preserved");
            }
            float beforeAppeal = visitors.ExpectedArrivalsPerMinute;
            visitors.Reputation.UpdateExhibition(new[] { new ParkExhibit("fixture-a", 5, 3), new ParkExhibit("fixture-b", 5, 3), new ParkExhibit("fixture-c", 5, 3) });
            Check(visitors.ExpectedArrivalsPerMinute > beforeAppeal, "better exhibits and stars still increase expected arrivals");
            foreach (var record in records) record.SetPrice(100000);
            Check(visitors.ExpectedArrivalsPerMinute == 0 && visitors.TrySpawn() == null, "unaffordable admissions still reject arrivals");
            foreach (var record in records) record.SetPrice(0);
            Check(visitors.ExpectedArrivalsPerMinute > 0, "affordable admission restores demand");
            Check(world.TrySpawn(animal, new Vector2Int(5, 5)) && world.TrySpawn(animal, new Vector2Int(6, 5)), "two animals fit the animal/staff quota");
            var worker = Object.Instantiate(animal); worker.tags = CreatureTags.Staff | CreatureTags.Visitor;
            Check(world.SpawnExternal(worker, new Vector2Int(7, 5)) != null && world.NonVisitorPopulation == 3, "staff carrying the Visitor tag still consume the staff/animal quota");
            Check(!world.TrySpawn(animal, new Vector2Int(8, 5)) && world.SpawnExternal(worker, new Vector2Int(8, 5)) == null,
                "the independent animal/staff limit still blocks extra animals and staff");
            Check(visitors.TrySpawn() != null, "the advertised visitor capacity remains available even when animal/staff quota is full");
            int maximum = visitors.Population, largestBatch = 0;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int tick = 0; tick < 1200; tick++)
            {
                int previous = visitors.Population; visitors.Tick(.5f);
                largestBatch = Math.Max(largestBatch, visitors.Population - previous); maximum = Math.Max(maximum, visitors.Population);
                if (tick % 120 == 0) { Check(visitors.Population <= visitors.MaximumVisitors, "simulated admissions never exceed displayed capacity"); yield return null; }
            }
            watch.Stop();
            Check(maximum > 100 && visitors.Population > 100, "healthy multi-entrance attendance grows past both the old thirty-visitor plateau and shared hundred-actor ceiling: peak=" + maximum);
            Check(largestBatch <= 1, "arrivals remain staggered to at most one new visitor per tick");
            Check(world.NonVisitorPopulation == 3 && world.Population > 100 && world.PopulationLimit == 3, "high visitor attendance neither consumes nor enlarges the independent animal/staff quota");
            int population = visitors.Population; var door = records[0].Footprint.AccessCell;
            grid.TryRemove(door, BuildCellContent.Path); buildings.Refresh();
            Check(buildings.OpenEntranceCount == 3 && visitors.MaximumVisitors == 120 && visitors.Population == population,
                "closing an entrance reduces capacity without deleting existing guests");
            Check(Math.Abs(visitors.ArrivalDemandMultiplier / visitors.Reputation.DemandMultiplier - 3) < .001f, "closing a gate immediately removes its arrival bonus");
            // Alarm activation is separately gated by bunker research. Isolate its
            // admission effect here without bypassing that research in gameplay.
            Set(visitors, "AlarmActive", true); Check(visitors.ExpectedArrivalsPerMinute == 0 && visitors.TrySpawn() == null, "park alarm still suspends admissions");
            Debug.Log("ATTENDANCE TIMING: 600 simulation seconds, peak=" + maximum + ", final=" + population + ", CPU ms=" + watch.Elapsed.TotalMilliseconds);
        }
        finally { visitors.Dispose(); world.Dispose(); Object.Destroy(material); Object.Destroy(animal); Object.Destroy(definition); Object.Destroy(simulation); }
        yield return null;
    }
}
