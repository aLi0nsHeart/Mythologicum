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

/// <summary>Raised public paths must not expose the enclosure beneath them.</summary>
[InitializeOnLoad] public static class HighwalkSafetyNativeChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static double began;
    private static readonly List<string> results = new List<string>();
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "HighwalkSafetyResults.txt");
    private static object Call(object owner, string method, params object[] args) => owner.GetType().GetMethod(method, Hidden).Invoke(owner, args);
    private static void Set(object owner, string property, object value)
    {
        var member = owner.GetType().GetProperty(property, Hidden);
        if (member != null) member.SetValue(owner, value); else owner.GetType().GetField(property, Hidden).SetValue(owner, value);
    }
    private static Vector2Int V(int x, int z) => new Vector2Int(x, z);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); results.Add("PASS: " + why); }
    static HighwalkSafetyNativeChecks()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("HighwalkSafety.running", false)) return;
            SessionState.SetBool("HighwalkSafety.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 180) throw new Exception("Timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; results.Add("PASS: " + results.Count + " native highwalk safety checks.");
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
        SessionState.SetBool("HighwalkSafety.running", true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        var grid = new SquareBuildGrid(new Vector3(1000, 0, -1000), 2, 32, 32);
        var fences = new FenceLayout(grid);
        var buildings = new ParkBuildingNetwork(grid, fences);
        var entrance = new BuildingDefinition { kind = BuildingKind.ParkEntrance, width = 1, depth = 1, entranceColumn = 0 };
        Check(buildings.TryPlace(new BuildingFootprint(entrance, V(2, 2), 0)) != null, "Place an entrance for genuine public path connectivity");
        for (int x = 2; x <= 20; x++) grid.TryOccupy(V(x, 1), BuildCellContent.Path);
        for (int z = 2; z <= 14; z++) { grid.TryOccupy(V(9, z), BuildCellContent.Path); grid.TryOccupy(V(20, z), BuildCellContent.Path); }
        for (int x = 10; x < 20; x++) {
            fences.TryAdd(new FenceEdge(V(x, 10), true), FenceKind.Deep);
            fences.TryAdd(new FenceEdge(V(x, 18), true), FenceKind.Deep);
        }
        for (int z = 10; z < 18; z++) {
            fences.TryAdd(new FenceEdge(V(10, z), false), FenceKind.Deep);
            fences.TryAdd(new FenceEdge(V(20, z), false), FenceKind.Deep);
        }
        var plan = grid.Highwalks.Plan(new FenceEdge(V(10, 14), false), new FenceEdge(V(20, 14), false));
        Check(plan != null && grid.Highwalks.Add(plan), "Build a real raised span across a sealed enclosure");
        buildings.Refresh();
        Check(buildings.IsPathConnected(V(14, 14)), "The raised deck is publicly connected");
        var navigation = new VisitorNavigation(grid, fences);
        Check(navigation.FindPath(V(9, 14), V(20, 14)).Any(grid.Highwalks.Contains), "Visitors retain a route across the attraction");
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var profiles = new[] { "Chupacabra", "Thunderbird", "Kappa" }.Select(id => Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/" + id))).ToArray();
        foreach (var profile in profiles) profile.visualPrefab = null;
        var environment = new EnvironmentGrid(grid);
        var creatures = new CreatureWorld(grid, fences, buildings, null, material, profiles, environment);
        var economy = new ParkEconomy(10000);
        var visitors = new VisitorWorld(grid, fences, buildings, creatures, Resources.Load<VisitorDefinition>("Visitors/DefaultVisitors"), economy);
        var staff = new StaffWorld(grid, fences, buildings, creatures, economy, null, profiles);
        try {
            var guest = (VisitorAgent)Call(visitors, "RestoreGuestWithType", V(14, 14), VisitorType.ThrillSeekers);
            var person = guest.Actor;
            Set(person, "Cell", V(14, 14)); person.transform.position = grid.Highwalks.Position(person.Cell, person.Definition.bodyScale.y);
            Set(person, "Elevation", plan.level);
            Check(creatures.TrySpawn(profiles[0], V(13, 14)), "Spawn an actual climbing predator beneath the deck");
            var climber = creatures.Agents.Last(); climber.Vitals.Restore(100, 0, 0);
            var inbox = new NotificationInbox();
            var monitor = new ParkAlertMonitor(grid, fences, buildings, creatures, visitors, staff,
                new EnclosureMap(grid, fences, environment), inbox, new ParkAlertRules { placementGraceSeconds = 0 });
            monitor.ResetBaseline();
            Check(!(bool)Call(monitor, "CanReachVisitorPath", climber.Cell), "Public deck cells do not count as exposed ground paths");
            Check(!(bool)Call(staff, "IsExposed", climber), "Mercenaries leave the contained climber alone");
            var sharedHealth = person.Health.Current;
            foreach (var profile in profiles) {
                var hunter = profile == profiles[0] ? climber : null;
                if (hunter == null) {
                    Check(creatures.TrySpawn(profile, V(profile == profiles[1] ? 16 : 18, 16)), "Spawn " + profile.name + " for safety checks");
                    hunter = creatures.Agents.Last();
                }
                // Put each predator within attack range at the deck height to test
                // protection itself rather than relying on fences or height separation.
                hunter.transform.position = person.transform.position + Vector3.right * .1f;
                Set(hunter, "Cell", person.Cell); Set(hunter, "Elevation", 0f);
                Check(!creatures.CanSee(hunter, person, 100), profile.name + " does not select a highwalk visitor as prey");
                Check(!(bool)Call(creatures, "CanInteract", hunter, person), profile.name + " cannot hit the protected visitor even at point blank range");
                Check(!creatures.HighwalkThreatRelevant(person, hunter), profile.name + " does not cause panic on the deck");
                if (profile == profiles[2]) Check(!(bool)Call(creatures, "AquaticPreyAvailable", hunter, person), "Aquatic ambushes reject highwalk passengers");
                hunter.transform.position = grid.ActorPosition(V(13, 14), profile.bodyScale.y); Set(hunter, "Cell", V(13, 14));
            }
            // Exercise live feeding with an already assigned prey reference, as a
            // visitor can step onto the stairs while being chased.
            Set(climber, "Prey", person); Set(climber, "Activity", CreatureActivity.Hunting);
            for (int n = 0; n < 20; n++) { Call(creatures, "Feed", climber, .25f); yield return null; }
            Check(person.Health.Current == sharedHealth && person.Alive, "An existing hunt cannot damage a passenger after entering the deck");
            monitor.Tick(1);
            Check(!inbox.Entries.Any(n => n.kind == ParkNoticeKind.CreatureExposed), "No false exposure letter is produced by a live monitor");
            var saved = JsonUtility.FromJson<SavedHighwalk>(JsonUtility.ToJson(grid.Highwalks.Capture().Single()));
            Check(grid.Highwalks.Remove(grid.Highwalks.Records.Single()) && grid.Highwalks.Add(saved, true), "Saved highwalk geometry restores without a schema change");
            buildings.Refresh();
            Check(!(bool)Call(monitor, "CanReachVisitorPath", climber.Cell) && !(bool)Call(creatures, "CanInteract", climber, person), "Restored highwalks retain both safety rules");
            // Ground visitors remain vulnerable, including when standing beneath a deck.
            person.transform.position = grid.ActorPosition(person.Cell, person.Definition.bodyScale.y); Set(person, "Elevation", 0f);
            climber.transform.position = person.transform.position + Vector3.right * .1f;
            Check(creatures.CanSee(climber, person, 100) && (bool)Call(creatures, "CanInteract", climber, person), "Protection does not extend to ordinary ground visitors beneath the span");
            Set(climber, "Cell", V(9, 12)); climber.transform.position = grid.ActorPosition(climber.Cell, climber.Definition.bodyScale.y);
            Check((bool)Call(monitor, "CanReachVisitorPath", climber.Cell), "A creature outside containment can still reach genuine visitor paths");
            staff.Tick(.01f);
            Check((bool)Call(staff, "IsExposed", climber), "Mercenaries still recognize real ground-path threats");
            monitor.Tick(1);
            Check(inbox.Entries.Any(n => n.kind == ParkNoticeKind.CreatureExposed), "A real exposure still generates its warning letter");
        } finally {
            staff.Dispose(); visitors.Dispose(); creatures.Dispose(); Object.Destroy(material);
            foreach (var profile in profiles) Object.Destroy(profile);
        }
    }
}
