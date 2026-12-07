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
public static class CreatureWorldPoseSaveValidation
{
    private const string Running = "CreatureWorldPoseSaveValidation.running";
    private const BindingFlags Hidden = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "CreatureWorldPoseSaveResults.txt");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("CREATURE POSE SAVE PASS: " + why); }
    static CreatureWorldPoseSaveValidation()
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
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " world-position save, migration and pose checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "CreatureWorldPoseSave";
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
        var goat = Resources.Load<CreatureDefinition>("Creatures/Goat");
        Check(world.TrySpawn(goat, new Vector2Int(12, 12)), "spawn production creature");
        var actor = world.Agents.Last();
        actor.transform.position = world.ProjectAquaticPosition(actor, actor.transform.position + new Vector3(.23f, 0, .37f));
        var expected = actor.transform.position;
        typeof(CreatureAgent).GetProperty("CaptureRegion").SetValue(actor, "north-america");
        var snapshot = park.CapturePark(); park.ValidateSave(snapshot);
        var serialized = JsonUtility.ToJson(snapshot);
        var fromDisk = JsonUtility.FromJson<ParkSaveData>(serialized); park.ValidateSave(fromDisk);
        var saved = fromDisk.creatures.Single();
        Check(saved.hasWorldPosition && Vector3.Distance(saved.worldPosition, expected) < .0001f, "save preserves a non-centred world position through JSON");
        Check(saved.captureRegion == "north-america", "capture provenance is preserved with the new pose fields");
        actor.transform.position += new Vector3(.4f, 0, .2f);
        Call(park, "RestoreActor", actor, saved);
        Check(Vector3.Distance(actor.transform.position, expected) < .0001f, "production restore keeps the exact horizontal world position");
        var legacy = JsonUtility.FromJson<SavedActor>(JsonUtility.ToJson(saved)); legacy.hasWorldPosition = false;
        Call(park, "RestoreActor", actor, legacy);
        Check(Vector2.Distance(new Vector2(actor.transform.position.x, actor.transform.position.z),
            new Vector2(grid.CellCenter(saved.cell).x, grid.CellCenter(saved.cell).z)) < .0001f,
            "legacy saves without world coordinates retain safe-cell restoration");
        saved.worldPosition = new Vector3(float.NaN, expected.y, expected.z);
        bool rejected = false; try { park.ValidateSave(fromDisk); } catch (InvalidDataException) { rejected = true; }
        Check(rejected, "non-finite world positions are rejected");
        saved.worldPosition = expected + Vector3.right * (grid.CellSize * 2);
        rejected = false; try { park.ValidateSave(fromDisk); } catch (InvalidDataException) { rejected = true; }
        Check(rejected, "a world position cannot silently disagree with its saved habitat cell");
        saved.worldPosition = expected; park.ValidateSave(fromDisk); Call(park, "RestoreActor", actor, saved);
        Check(world.Sedate(actor, 30), "sedation remains available after world-position restore");
        Check(Vector3.Distance(actor.transform.position, expected) < .0001f && actor.Motion.Path.Count == 0,
            "sedating a creature stops its route without snapping it to a tile");
        world.ApplyDamage(actor, actor.Health.Maximum);
        Check(new Vector2(actor.transform.position.x - expected.x, actor.transform.position.z - expected.z).magnitude < .0001f,
            "death pose also preserves the continuous horizontal position");
    }
}
