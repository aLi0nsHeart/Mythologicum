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

/// <summary>Imported burrowers, Deep foundations and physical movement from overlapping fence contact.</summary>
[InitializeOnLoad]
public static class FenceContainmentNativeChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "FenceContainmentResults.txt");
    private static void Check(bool yes, string why) { checks++; if (!yes) throw new Exception(why); }
    private static object Call(object owner, string method, params object[] args) => owner.GetType().GetMethod(method, Hidden).Invoke(owner, args);
    private static void Set(object owner, string name, object value)
    {
        var field = owner.GetType().GetField(name, Hidden);
        if (field != null) field.SetValue(owner, value); else owner.GetType().GetProperty(name, Hidden).SetValue(owner, value);
    }
    static FenceContainmentNativeChecks()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("FenceContainment.running", false)) return;
            SessionState.SetBool("FenceContainment.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 240) throw new Exception("Fence containment checks timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " native fence-contact, imported burrower, Deep gate/window and live foundation checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                (steps as IDisposable)?.Dispose(); steps = null;
                File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "FenceContainmentValidation";
        checks = 0; if (File.Exists(Result)) File.Delete(Result); SessionState.SetBool("FenceContainment.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static void CheckFenceRules(FenceBalanceDefinition rules)
    {
        Check(rules != null && rules.rules.deep.blocksBurrowing, "Unity imports Deep foundation protection");
        var barrier = new FenceLayout(new SquareBuildGrid(Vector3.zero, 2, 4, 4), rules.rules);
        var edge = new FenceEdge(new Vector2Int(1, 1), false);
        Check(barrier.TryAdd(edge, FenceKind.Heavy) && barrier.HealthAt(edge) == 800f
            && barrier.CanClimb(edge) && barrier.CanPhase(edge) && barrier.CanBurrow(edge),
            "Imported reinforced fences have 800 HP and allow climbing, phasing and digging");
        Check(barrier.TryDamage(edge, 90f) == 90f && barrier.TrySetGate(edge) && barrier.HealthAt(edge) == 710f
            && !barrier.CanClimb(edge) && barrier.CanPhase(edge) && barrier.CanBurrow(edge) && barrier.CanBreak(edge),
            "Reinforced gates keep damage and allow the same escapes as wooden gates");
        Check(barrier.TrySetKind(edge, FenceKind.Deep) && barrier.IsGate(edge) && !barrier.CanBurrow(edge)
            && barrier.TrySetKind(edge, FenceKind.Heavy) && barrier.IsGate(edge) && barrier.CanBurrow(edge),
            "Repainting a gate adds and removes Deep foundations immediately");
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        var rules = Resources.Load<FenceBalanceDefinition>("Fences/DefaultFences");
        CheckFenceRules(rules);
        var a = Vector3.zero; var b = Vector3.forward * 10;
        foreach (float radius in new[] { .2f, .485f, .66f, .95f }) foreach (int side in new[] { -1, 1 })
            foreach (float separation in new[] { .05f, .5f, .99f, 1.01f, 0f })
            {
                Vector3 from = new Vector3(side * radius * separation, 0, 5);
                Vector3 to = from + Vector3.left * side * (radius + .5f);
                Check(CreatureLocomotion.SweepFence(from, to, a, b, radius, out float fraction, out _)
                    && fraction >= 0 && fraction <= 1, "An actor overlapping the fence's body clearance cannot move through it: radius=" + radius + ", separation=" + separation + ", side=" + side);
                if (separation == 0) continue; // An exactly centered pose has no known safe side.
                Check(!CreatureLocomotion.SweepFence(from, from + Vector3.right * side, a, b, radius, out _, out _), "An overlapping actor can move away from the fence");
                Check(!CreatureLocomotion.SweepFence(from, from + Vector3.forward * .1f, a, b, radius, out _, out _), "An overlapping actor can slide along the fence");
            }
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        try
        {
            foreach (string species in new[] { "Wolpertinger", "Tatzelwurm" })
            {
                var source = Resources.Load<CreatureDefinition>("Creatures/" + species);
                Check(source != null && source.canBurrowFences && !source.canBreakFences && !source.canClimbWoodenFences && !source.canPhaseFences,
                    species + " uses burrowing rather than another fence bypass");
                var profile = Object.Instantiate(source); profile.visualPrefab = null;
                profile.hungerPerSecond = profile.energyDrainPerSecond = 0; profile.Thirst.needsWater = false;
                var origin = new Vector3(species == "Wolpertinger" ? 2000 : 2100, 0, -2000);
                var grid = new SquareBuildGrid(origin, 1, 18, 18); var fences = new FenceLayout(grid, rules.rules);
                for (int i = 5; i < 11; i++)
                {
                    fences.TryAdd(new FenceEdge(new Vector2Int(5, i), false), FenceKind.Deep);
                    fences.TryAdd(new FenceEdge(new Vector2Int(11, i), false), FenceKind.Deep);
                    fences.TryAdd(new FenceEdge(new Vector2Int(i, 5), true), FenceKind.Deep);
                    fences.TryAdd(new FenceEdge(new Vector2Int(i, 11), true), FenceKind.Deep);
                }
                var gate = new FenceEdge(new Vector2Int(5, 7), false); var window = new FenceEdge(new Vector2Int(11, 7), false);
                Check(fences.TrySetGate(gate) && fences.TrySetWindow(window, 5), "Deep gates and viewing windows are included");
                var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { profile });
                try
                {
                    Check(world.TrySpawn(profile, new Vector2Int(8, 8)), "The actual world spawns " + species);
                    var actor = world.Agents.Single(); Set(actor, "DecisionTimer", 100000f);
                    world.Tick(.01f);
                    actor.Wellbeing.Restore(100, 0); // Isolate digging from the intentional agitated-strike behaviour.
                    foreach (var edge in fences.Edges.ToArray())
                    {
                        Check(!fences.CanBurrow(edge), "The live Deep segment retains its foundation");
                        Vector3 normal = edge.AlongX ? Vector3.forward : Vector3.right;
                        Vector3 center = fences.Center(edge);
                        bool aInside = edge.CellA.x >= 5 && edge.CellA.x < 11 && edge.CellA.y >= 5 && edge.CellA.y < 11;
                        Vector3 inward = aInside ? normal : -normal;
                        Vector3 from = center + inward * .1f; from.y += profile.bodyScale.y;
                        actor.transform.position = from; Set(actor, "Cell", aInside ? edge.CellA : edge.CellB);
                        var args = new object[] { actor, from, from - inward * .6f, -inward * 8, Vector3.zero, true };
                        Call(world, "ResolveMotion", args);
                        var resolved = (Vector3)args[2];
                        Check(Vector3.Dot(resolved - center, inward) >= -.00001f, species + " remains inside when starting too close to a Deep fence, gate or window");
                    }
                    actor.transform.position = grid.CellCenter(new Vector2Int(5, 7)) + Vector3.up * profile.bodyScale.y; Set(actor, "Cell", new Vector2Int(5, 7));
                    Set(actor, "EscapeIntent", true); Set(actor, "EscapeUntil", 100000f); Set(actor, "AttemptAfter", 0f);
                    Call(world, "BeginBarrierAttempt", actor, gate, gate.CellB);
                    Check(actor.Activity == CreatureActivity.FailedBurrow, species + " still visibly tries and fails to dig underneath a Deep staff gate");
                    Set(actor, "StateTimer", 0f); Call(world, "TickBurrowTraversal", actor);
                    Check(actor.Cell == gate.CellA && !(bool)actor.GetType().GetField("EscapeIntent", Hidden).GetValue(actor), "One failed attempt ends without crossing or losing the retry cooldown");

                    // Exercise a live upgrade on an ordinary segment as well as the gate above.
                    var digEdge = new FenceEdge(new Vector2Int(5, 8), false);
                    Check(fences.TrySetKind(digEdge, FenceKind.Wooden), "A normal Deep segment can be replaced by wooden containment");
                    actor.transform.position = grid.CellCenter(digEdge.CellA) + Vector3.up * profile.bodyScale.y; Set(actor, "Cell", digEdge.CellA);
                    Set(actor, "EscapeIntent", true); Set(actor, "EscapeUntil", 100000f); Set(actor, "AttemptAfter", 0f);
                    Call(world, "BeginBarrierAttempt", actor, digEdge, digEdge.CellB);
                    Check(actor.Activity == CreatureActivity.BurrowingFence, species + " can still dig under an ordinary wooden fence");
                    Check(fences.TrySetKind(digEdge, FenceKind.Deep), "The ordinary fence upgrades to Deep during digging");
                    Set(actor, "StateTimer", 0f); Call(world, "TickBurrowTraversal", actor);
                    Check(actor.Activity == CreatureActivity.FailedBurrow && actor.Cell == digEdge.CellA, "An in-progress tunnel is cancelled if upgraded to Deep");
                    Check(fences.Edges.All(edge => fences.HealthAt(edge) == fences.MaximumHealthAt(edge)), "No collision or failed dig damages the enclosure");
                    if (profile.damage > 0)
                    {
                        actor.Wellbeing.Restore(0, 1);
                        Set(actor, "EscapeIntent", true); Set(actor, "EscapeUntil", 100000f); Set(actor, "AttemptAfter", 0f);
                        float before = fences.HealthAt(digEdge);
                        Call(world, "BeginBarrierAttempt", actor, digEdge, digEdge.CellB);
                        Check(actor.Activity == CreatureActivity.FailedBurrow, "Agitated creatures must still fail their usual dig method first");
                        Set(actor, "StateTimer", 0f); Call(world, "TickSpecialTraversal", actor);
                        Check(actor.Activity == CreatureActivity.AttackingFence, "Agitation may still trigger the designed follow-up fence strike");
                        Set(actor, "StateTimer", 0f); Call(world, "TickSpecialTraversal", actor);
                        Call(world, "TickSpecialTraversal", actor);
                        Check(fences.HealthAt(digEdge) == before - profile.damage && actor.Cell == digEdge.CellA
                            && !(bool)actor.GetType().GetField("EscapeIntent", Hidden).GetValue(actor), "Deep fences take one legitimate agitated strike, then retain containment and the retry cooldown");
                    }
                }
                finally { world.Dispose(); Object.Destroy(profile); }
                yield return null;
            }
        }
        finally { Object.Destroy(material); }
    }
}
