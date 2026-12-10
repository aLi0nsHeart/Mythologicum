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

/// <summary>Production park save validation and restore, including legacy saves and free creature positions.</summary>
[InitializeOnLoad]
public static class SwimmingSaveValidation
{
    private const string Running = "SwimmingSaveValidation.running";
    private const BindingFlags Hidden = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "SwimmingSaveResults.txt");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("SWIM SAVE PASS: " + why); }
    static SwimmingSaveValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); began = EditorApplication.timeSinceStartup; checks = 0; steps = Run();
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 240) throw new Exception("Save fixture failed to load or timed out");
                if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " swimming save and restore checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "SwimmingSave";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions {
            width = 50, depth = 50, relief = 0, forestDensity = 0, featureSize = 28, seed = 711234 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        foreach (string name in new[] { "Enrichment trees", "Natural rocks" })
        { var root = GameObject.Find(name); if (root != null) foreach (var target in root.GetComponentsInChildren<DemolitionTarget>()) target.Demolish(); }
        yield return null;
        var world = Field<CreatureWorld>(park, "creatureWorld"); var grid = Field<SquareBuildGrid>(park, "grid");
        var fences = Field<FenceConstruction>(park, "fences");
        for (int i = 12; i < 32; i++)
            foreach (var edge in new[] { new FenceEdge(new Vector2Int(i, 12), true), new FenceEdge(new Vector2Int(i, 32), true),
                new FenceEdge(new Vector2Int(12, i), false), new FenceEdge(new Vector2Int(32, i), false) })
                if (!fences.TryPlace(edge, FenceKind.Aquarium)) throw new Exception("Tank wall failed");
        Call(park, "RefreshSpecialEnclosures");
        var species = Resources.Load<CreatureDefinition>("Creatures/Illhveli");
        Check(species.Aquatic.swimInThreeDimensions && species.Aquatic.breathesAir && species.Aquatic.continuousSwimming, "whale imports its swimming and breathing settings");
        Check(Resources.Load<CreatureDefinition>("Creatures/Aspidochelone").Aquatic.breathesAir
            && !Resources.Load<CreatureDefinition>("Creatures/FishSchool").Aquatic.breathesAir, "turtle breathes air; fish retain gills");
        Check(world.TrySpawn(species, new Vector2Int(22, 22)), "spawn whale in a real constructed aquarium");
        var actor = world.Agents.Last(); var point = actor.transform.position;
        float surface = species.Aquatic.SwimmingHeight(grid, point, species.bodyScale.y);
        float floor = grid.GroundHeight(point) + species.bodyScale.y + species.Aquatic.bottomClearance;
        point.y = Mathf.Lerp(floor, surface, .4f);
        var velocity = new Vector3(.7f, -.2f, .3f);
        world.RestoreSwimmingPose(actor, point, velocity, 8);
        var save = park.CapturePark(); park.ValidateSave(save);
        var disk = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(save)); park.ValidateSave(disk);
        var record = disk.creatures.Single();
        Check(record.hasSwimmingState && Vector3.Distance(record.worldPosition, point) < .001f
            && record.swimmingVelocity == velocity && record.swimmingBreath == 8, "production JSON preserves exact depth, momentum and remaining breath");
        world.RestoreSwimmingPose(actor, new Vector3(point.x, surface, point.z), Vector3.zero, 60);
        Call(park, "RestoreActor", actor, record);
        Check(Vector3.Distance(actor.transform.position, point) < .001f && actor.Motion.Velocity == velocity
            && world.SwimmingBreath(actor) == 8, "production actor restore preserves underwater state");
        var invalid = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(disk)); invalid.creatures[0].swimmingBreath = -1;
        bool rejected = false; try { park.ValidateSave(invalid); } catch (InvalidDataException) { rejected = true; }
        Check(rejected, "negative saved breath is rejected");
        invalid = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(disk)); invalid.creatures[0].swimmingVelocity.x = float.NaN;
        rejected = false; try { park.ValidateSave(invalid); } catch (InvalidDataException) { rejected = true; }
        Check(rejected, "non-finite swim momentum is rejected");
        var legacy = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(disk)); legacy.creatures[0].hasSwimmingState = false;
        legacy.creatures[0].swimmingBreath = 0; legacy.creatures[0].swimmingVelocity = Vector3.zero;
        park.ValidateSave(legacy); Call(park, "RestoreActor", actor, legacy.creatures[0]);
        Check(grid.Habitat.IsWater(actor.Cell), "legacy surface-swimming saves still load safely");
        ParkSaveStore.Pending = disk; SceneTransition.Load("GameScene");
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        world = Field<CreatureWorld>(park, "creatureWorld"); actor = world.Agents.Single(a => a.Definition.name == "Illhveli");
        Check(Vector3.Distance(actor.transform.position, point) < .25f && world.SwimmingBreath(actor) < 10, "full scene load retains depth and does not reset breath");
        int frames = 0;
        while ((actor.transform.position.y < surface - .3f || world.SwimmingBreath(actor) <= 40) && frames++ < 1200) { world.Tick(.05f); yield return null; }
        Check(frames < 1200 && world.SwimmingBreath(actor) > 40, "restored whale completes its pending surfacing journey; pose=" + actor.transform.position + " activity=" + actor.Activity);
        typeof(CreatureAgent).GetProperty("Energy", Hidden).SetValue(actor, new CreatureEnergy(0)); frames = 0;
        while ((actor.Activity != CreatureActivity.Sleeping || actor.Motion.Speed < .1f) && frames++ < 800)
        { world.Tick(.05f); yield return null; }
        Check(frames < 800, "whale settles into slow swimming rest");
        var resting = park.CapturePark(); park.ValidateSave(resting); var sleep = resting.creatures.Single();
        Check(sleep.shelterSleeping && sleep.shelterHome == sleep.cell, "moving water rest saves a valid current shelter position");
        Call(park, "RestoreActor", actor, sleep);
        Check(world.RestoreShelterState(actor, sleep.shelterHome, true, false)
            && Vector3.Distance(actor.Motion.Velocity, sleep.swimmingVelocity) < .001f
            && Vector3.Distance(actor.transform.position, sleep.worldPosition) < .001f,
            "sleeping swimmer restores its depth and momentum without stopping");
        // Exercise the existing carrying/drowning save schema at actual depth.
        var kappa = Resources.Load<CreatureDefinition>("Creatures/Kappa");
        Check(world.TrySpawn(kappa, new Vector2Int(26, 22)), "spawn amphibious hunter in tank");
        var hunter = world.Agents.Last(); var prey = world.SpawnExternal(Resources.Load<CreatureDefinition>("Creatures/Goat"), new Vector2Int(34, 22));
        var submerged = hunter.transform.position; submerged.y = Mathf.Lerp(floor, surface, .4f);
        world.RestoreSwimmingPose(hunter, submerged, Vector3.zero, 60);
        var hunt = new AquaticHuntSave { phase = CreatureActivity.DrowningPrey, waterCell = hunter.Cell, releaseCell = new Vector2Int(34, 22), remaining = 1 };
        Check(world.RestoreAquaticHunt(hunter, prey, hunt), "aquatic struggle restores in the deep water column");
        Check(Mathf.Abs(prey.transform.position.y - hunter.transform.position.y) < .5f, "captured prey restores beside the submerged captor");
    }
}

