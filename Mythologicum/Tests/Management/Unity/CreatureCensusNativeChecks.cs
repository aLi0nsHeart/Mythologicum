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
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad] public static class CreatureCensusNativeChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static double began;
    private static readonly List<string> results = new List<string>();
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "CreatureCensusResults.txt");
    private static T Field<T>(object target, string field) => (T)target.GetType().GetField(field, Hidden).GetValue(target);
    private static void Set(object target, string property, object value)
    {
        var member = target.GetType().GetProperty(property, Hidden);
        if (member != null) member.SetValue(target, value); else target.GetType().GetField(property, Hidden).SetValue(target, value);
    }
    private static void Check(bool yes, string why) { if (!yes) throw new Exception(why); results.Add("PASS: " + why); }
    static CreatureCensusNativeChecks()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("CreatureCensus.running", false)) return;
            SessionState.SetBool("CreatureCensus.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 180) throw new Exception("Timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; results.Add("PASS: " + results.Count + " native creature census checks.");
                File.WriteAllLines(Result, results); EditorApplication.Exit(0);
            } catch (Exception error) {
                (steps as IDisposable)?.Dispose(); steps = null; results.Add("FAIL: " + error);
                File.WriteAllLines(Result, results); Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool("CreatureCensus.running", true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        var profiles = new[] { "Goat", "FishSchool", "Chupacabra", "Oni" }
            .Select(id => Resources.Load<CreatureDefinition>("Creatures/" + id)).ToArray();
        Check(profiles.All(p => p != null), "Unity imports all four census profiles");
        Check(!profiles[0].CountsTowardsParkTotal && !profiles[1].CountsTowardsParkTotal, "Goat and fish tags exclude feeder species");
        Check(profiles[2].CountsTowardsParkTotal && profiles[3].CountsTowardsParkTotal, "Mythical species remain eligible");
        var grid = new SquareBuildGrid(new Vector3(1000, 0, -1000), 2, 20, 20);
        var fences = new FenceLayout(grid); var buildings = new ParkBuildingNetwork(grid, fences);
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var world = new CreatureWorld(grid, fences, buildings, null, material, profiles);
        var economy = new ParkEconomy(10000);
        var visitors = new VisitorWorld(grid, fences, buildings, world, Resources.Load<VisitorDefinition>("Visitors/DefaultVisitors"), economy);
        var canvas = new GameObject("Census UI", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        ParkStatusPresentation status = null; ParkManagementPresentation management = null;
        try {
            // Exercise the same restoration path that must retain all feeder actors.
            Set(world, "RestoringSave", true);
            int x = 2;
            foreach (var profile in profiles) {
                Check(world.TrySpawn(profile, new Vector2Int(x, 4)), "Restore " + profile.name + " as a simulated actor"); x += 3;
            }
            var external = world.SpawnExternal(profiles[2], new Vector2Int(15, 4));
            Check(external != null, "Register an externally controlled actor");
            Set(world, "RestoringSave", false);
            Check(world.Population == 5 && world.ParkCreatureCount == 2, "Simulation population retains feeders and external actors; collection total excludes them");
            Set(world.Agents[2], "IsSedated", true);
            Check(world.ParkCreatureCount == 2, "Sedated owned creatures remain in collection totals");
            status = new ParkStatusPresentation(canvas, economy, visitors, world);
            Check(status.View.Counters[7].text == "2", "The actual HUD creature counter excludes goats, fish and people");
            management = new ParkManagementPresentation(canvas, buildings, visitors, world, economy);
            management.Open(); management.Refresh();
            Check(Field<int>(management, "reportLiving") == 2, "The management statistics use the same creature census"); management.Close();
            world.ApplyDamage(world.Agents[3], 100000);
            Check(world.ParkCreatureCount == 1, "Dead creatures leave the collection total");
            Set(status, "nextCensus", 0f);
            status.Refresh(); Check(status.View.Counters[7].text == "1", "HUD refresh reflects deaths without counting feeders");
            var reputation = new ParkReputation();
            reputation.UpdateExhibition(new[] { new ParkExhibit("Goat", 1, 50, true), new ParkExhibit("FishSchool", 1, 90, true), new ParkExhibit("Chupacabra", 3, 2) });
            Check(reputation.DisplayedCreatures == 2 && reputation.DisplayedSpecies == 1, "Viewable collection statistics also exclude feeder animals");
            float appeal = reputation.ExhibitionScore;
            var restored = new ParkReputation(); restored.Restore(reputation.Capture());
            Check(restored.DisplayedCreatures == 2 && restored.DisplayedSpecies == 1 && restored.ExhibitionScore == appeal, "Reputation saves retain appeal while reporting the corrected counts");
            var data = new ParkSaveData { width = 20, depth = 20, cellSize = 2, balance = 10000, parkName = "Census test" };
            foreach (var species in new[] { "Goat", "Goat", "FishSchool", "Chupacabra", "Oni" }) data.creatures.Add(new SavedActor { species = species });
            var repository = new ParkSaveRepository(Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "CreatureCensusSaves"));
            string slot = ParkSaveStore.NewManualSlotId(); repository.WriteManual(data, slot);
            Check(repository.Inspect(slot).CreatureCount == 2, "Save-browser metadata excludes feeder stock in an existing-format save");
            Check(repository.Read(slot).creatures.Count == 5, "Saving retains every feeder animal for restoration");
            repository.WriteManual(data, slot); // Produce a recovery copy, then test its metadata separately.
            File.WriteAllText(SaveSlotPaths.Resolve(Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "CreatureCensusSaves"), slot), "invalid");
            var backup = repository.Inspect(slot);
            Check(!backup.IsValid && backup.BackupIsValid && backup.CreatureCount == 2, "Recovery-save metadata uses the same feeder exclusion");
            yield return null;
        } finally {
            management?.Dispose(); status?.Dispose(); visitors.Dispose(); world.Dispose();
            Object.Destroy(canvas.gameObject); Object.Destroy(material);
        }
    }
}
