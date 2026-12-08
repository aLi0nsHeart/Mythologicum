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
public static class AerialSaveValidation
{
    private const string Running = "AerialSaveValidation.running";
    private const BindingFlags Hidden = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "AerialSaveResults.txt");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("AERIAL SAVE PASS: " + why); }
    static AerialSaveValidation()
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
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " aerial save, restore and validation checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "AerialSave";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static void Set(object target, string field, object value)
    { var info = target.GetType().GetField(field, Hidden); if (info != null) info.SetValue(target, value); else target.GetType().GetProperty(field, Hidden).SetValue(target, value); }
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
        var world = Field<CreatureWorld>(park, "creatureWorld");
        var trees = Field<TreeConstruction>(park, "trees");
        var source = Resources.Load<CreatureDefinition>("Creatures/Thunderbird");
        Check(source.Flight.canFly && source.Flight.lightningAttack && source.Flight.swoopHunting && source.Flight.buildsNest
            && !source.Flight.canHover && source.Flight.minimumAirSpeed > 0, "Unity imports flight defaults and retains lightning");
        var bird = Object.Instantiate(source); bird.name = "Thunderbird"; bird.visualPrefab = null;
        bird.needsFood = false; bird.Thirst.needsWater = false; bird.energyDrainPerSecond = 0;
        bird.randomEscapeChance = bird.hungryEscapeChance = bird.agitatedEscapeChance = bird.crowdedEscapeChance = 0;
        bird.Flight.carryPreyChance = 1;
        Check(trees.TryPlace(new Vector2Int(12, 12)), "place production tree");
        Check(world.TrySpawn(bird, new Vector2Int(12, 10)), "spawn production nest builder");
        var actor = world.Agents.Last(); int frames = 0;
        while (!world.CaptureFlightNest(actor).HasValue && frames++ < 1200) { world.Tick(.05f); yield return null; }
        Check(world.CaptureFlightNest(actor).HasValue, "production nest is built");
        var nest = world.CaptureFlightNest(actor).Value;
        var data = park.CapturePark(); park.ValidateSave(data);
        data = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(data)); park.ValidateSave(data);
        Check(data.shelters.Exists(s => s.kind == ConstructedShelterKind.Nest && s.cell == nest && s.height > 0)
            && data.creatures.Single().hasFlightNest, "tree nest and owner survive production save validation and JSON");
        Check(world.RestoreFlightNest(actor, nest, true), "settle bird in its nest");
        var sleeping = park.CapturePark(); park.ValidateSave(sleeping);
        Call(park, "RestoreActor", actor, sleeping.creatures.Single());
        Check(actor.Activity == CreatureActivity.Sleeping && world.CaptureFlightNest(actor) == nest, "sleeping nest pose restores");
        // Fresh spawned prey remain alive after the initial strike; this exercises
        // live capture links rather than only the already-dead meal continuation.
        Set(actor, "Activity", CreatureActivity.Resting); Set(actor, "WantsSleep", false);
        bird.needsFood = true; actor.Vitals.Restore(100, 0); Set(actor, "DecisionTimer", 0f);
        var prey = world.SpawnExternal(Resources.Load<CreatureDefinition>("Creatures/Unicorn"), new Vector2Int(14, 12));
        Check(prey != null, "spawn larger live prey");
        frames = 0;
        while ((world.CaptureAerialHunt(actor)?.phase != AerialHuntPhase.Returning || !prey.Alive) && frames++ < 1500)
        { Set(prey, "DecisionTimer", 100000f); world.Tick(.05f); yield return null; }
        Check(prey.Alive && world.CaptureAerialHunt(actor)?.phase == AerialHuntPhase.Returning, "swoop captures living prey");
        // External creatures are staff/visitors normally; make this fixture prey
        // autonomous so the production park creature list owns both records.
        Set(prey, "ExternallyControlled", false);
        data = park.CapturePark(); park.ValidateSave(data);
        var disk = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(data)); park.ValidateSave(disk);
        Check(disk.creatures.Count == 2 && disk.creatures.Single(s => s.species == "Unicorn").capturedByAerial,
            "live captured prey and hunter link survive JSON");
        var savedBird = disk.creatures.Single(s => s.species == "Thunderbird");
        Check(savedBird.aerialHunt != null && !savedBird.aerialHunt.mealReady, "live meal is not granted before the kill");
        // Restore actual production objects and links, without rebuilding a scene.
        Set(actor, "Activity", CreatureActivity.Resting);
        Call(park, "RestoreActor", actor, savedBird);
        Check(Vector3.Distance(actor.transform.position, savedBird.worldPosition) < .001f
            && Vector3.Distance(actor.Motion.Velocity, savedBird.flightVelocity) < .001f, "airborne world pose and velocity restore exactly");
        Call(park, "RestoreActor", prey, disk.creatures.Single(s => s.species == "Unicorn"));
        Set(prey, "CapturedBy", null);
        Check(world.RestoreAerialHunt(actor, prey, savedBird.aerialHunt), "restored live capture resumes a physical return route");
        frames = 0;
        while (actor.Vitals.Hunger >= 100 && frames++ < 1800) { world.Tick(.05f); yield return null; }
        Check(actor.Vitals.Hunger < 100 && !prey.Alive, "restored carried prey reaches nest and becomes an actual meal");
        // Dead prey are intentionally absent from the park creature list.
        actor.Vitals.Restore(100, 0);
        var dead = world.SpawnExternal(Resources.Load<CreatureDefinition>("Creatures/Goat"), new Vector2Int(14, 12));
        Set(actor, "DecisionTimer", 0f); frames = 0;
        while (world.CaptureAerialHunt(actor)?.mealReady != true && frames++ < 1500) { Set(dead, "DecisionTimer", 100000f); world.Tick(.05f); yield return null; }
        Check(world.CaptureAerialHunt(actor)?.mealReady == true, "single-hit kill creates a pending meal");
        data = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark())); park.ValidateSave(data);
        Check(data.creatures.Count == 1 && data.creatures[0].aerialHunt.mealReady, "dead cargo saves as pending meal without resurrecting prey");
        Set(dead, "CapturedBy", null);
        Call(park, "RestoreActor", actor, data.creatures[0]);
        Check(world.RestoreAerialHunt(actor, null, data.creatures[0].aerialHunt), "pending meal restores without a corpse actor");
        frames = 0;
        while (actor.Vitals.Hunger >= 100 && frames++ < 1600) { world.Tick(.05f); yield return null; }
        Check(actor.Vitals.Hunger < 100, "pending saved meal finishes after returning home");
        var invalid = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(disk));
        invalid.creatures.Single(s => s.species == "Unicorn").captureHunter = 99;
        bool rejected = false; try { park.ValidateSave(invalid); } catch (InvalidDataException) { rejected = true; }
        Check(rejected, "corrupt aerial capture links are rejected");
        invalid = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(disk));
        invalid.shelters.Single(s => s.kind == ConstructedShelterKind.Nest).height = float.NaN;
        rejected = false; try { park.ValidateSave(invalid); } catch (InvalidDataException) { rejected = true; }
        Check(rejected, "non-finite nest height is rejected");
        var homeTree = GameObject.Find("Tree [" + nest.x + ", " + nest.y + "]");
        Check(homeTree != null && homeTree.GetComponent<DemolitionTarget>().Demolish(), "remove the supporting tree");
        world.Tick(.05f);
        Check(!world.CaptureFlightNest(actor).HasValue, "removing tree invalidates elevated nest");
        park.ValidateSave(park.CapturePark());
        Object.Destroy(bird);
        // Reload a fresh game scene through the same pending-save entry point used
        // by the player. This also covers shelter-before-actor restore ordering.
        ParkSaveStore.Pending = disk;
        SceneTransition.Load("GameScene");
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        world = Field<CreatureWorld>(park, "creatureWorld");
        actor = world.Agents.Single(a => a.Definition.name == "Thunderbird");
        prey = world.Agents.Single(a => a.Definition.name == "Unicorn");
        Check(world.CaptureFlightNest(actor) == nest && Field<CreatureAgent>(prey, "CapturedBy") == actor,
            "full scene load restores nest ownership and the live aerial capture link");
        frames = 0;
        while (world.CaptureAerialHunt(actor) != null && frames++ < 1800) { world.Tick(.05f); yield return null; }
        Check(world.CaptureAerialHunt(actor) == null && !prey.Alive, "full scene restore completes the pending hunt");
    }
}

