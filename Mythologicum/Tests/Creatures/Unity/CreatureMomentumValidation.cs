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
public static class CreatureMomentumValidation
{
    private const BindingFlags Hidden = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const string Running = "CreatureMomentumValidation.running";
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "CreatureMomentumResults.txt");
    private static MethodInfo Goal => typeof(CreatureWorld).GetMethod("SetGoal", Hidden, null,
        new[] { typeof(CreatureAgent), typeof(Vector3), typeof(bool) }, null);
    private static void Set(object target, string field, object value)
    { var info = target.GetType().GetField(field, Hidden); if (info != null) info.SetValue(target, value); else target.GetType().GetProperty(field, Hidden).SetValue(target, value); }
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("MOMENTUM PASS: " + why); }
    private static void Advance(CreatureWorld world, CreatureAgent actor)
    { Set(actor, "DecisionTimer", 100000f); world.Tick(.05f); }
    static CreatureMomentumValidation()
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
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " native momentum checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error);
                Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "MomentumValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private sealed class DirectPathfinder : ICreaturePathfinder
    {
        public int Revision => 1;
        public CreaturePathResult FindPath(CreatureTravelProfile profile, Vector3 start, Vector3 destination,
            CreaturePassage permissions, System.Collections.Generic.List<CreatureWaypoint> result)
        {
            result.Clear(); result.Add(new CreatureWaypoint(start)); result.Add(new CreatureWaypoint(destination));
            return CreaturePathResult.Complete;
        }
        public bool CanTravel(CreatureTravelProfile profile, Vector3 from, Vector3 to) => true;
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        var source = Resources.Load<CreatureDefinition>("Creatures/Goat");
        var definition = Object.Instantiate(source); definition.visualPrefab = null;
        definition.bodyScale = new Vector3(.3f, .4f, .3f);
        definition.walkSpeed = 5; definition.runSpeed = 7; definition.hungerPerSecond = 0;
        definition.Thirst.needsWater = false; definition.energyDrainPerSecond = 0;
        definition.Locomotion.ground.wanderContinuations = 2;
        var origin = new Vector3(1000, 0, -1000);
        var grid = new SquareBuildGrid(origin, 2, 40, 40);
        var fences = new FenceLayout(grid);
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material,
            new[] { definition }, pathfinder: new DirectPathfinder());
        try
        {
            Check(definition.Locomotion.swimming.braking < definition.Locomotion.ground.braking
                && definition.Locomotion.flying.nimbleness < definition.Locomotion.ground.nimbleness,
                "Unity imports medium-specific settings with greater swimming/flying inertia");
            Check(world.TrySpawn(definition, new Vector2Int(10, 10)), "spawn movement subject");
            var actor = world.Agents.Last();
            Action<Vector3> goal = target => Check((bool)Goal.Invoke(world, new object[] { actor, target, true }), "world target accepted");
            Set(actor, "Activity", CreatureActivity.Wandering);
            goal(origin + new Vector3(21, .4f, 60));
            Advance(world, actor);
            Check(actor.Motion.Speed > 0 && actor.Motion.Speed <= definition.Locomotion.ground.acceleration * .05f + .001f,
                "starting movement builds velocity rather than jumping to walk speed");
            for (int i = 0; i < 35; i++) Advance(world, actor);
            Check(actor.Motion.Speed > 4, "creature builds forward momentum");
            foreach (var activity in new[] { CreatureActivity.Wandering, CreatureActivity.Hunting, CreatureActivity.Fleeing })
            {
                actor.transform.position = origin + new Vector3(21, .4f, 21);
                actor.transform.rotation = Quaternion.identity;
                Set(actor.Motion, "Velocity", Vector3.forward * 5);
                Set(actor, "Activity", activity);
                goal(origin + new Vector3(50, .4f, 21));
                Advance(world, actor);
                Check(actor.Motion.Velocity.z > 3 && actor.Motion.Velocity.x > 0 && actor.Motion.Velocity.x < 1,
                    activity + " shares curved turning and preserves momentum across a new goal");
            }
            Vector3 slow = CreatureLocomotion.VelocityStep(Vector3.forward * 7, Vector3.forward, Vector3.right,
                7, new CreatureLocomotionProfile { nimbleness = 2 }, .1f);
            Vector3 nimble = CreatureLocomotion.VelocityStep(Vector3.forward * 7, Vector3.forward, Vector3.right,
                7, new CreatureLocomotionProfile { nimbleness = 15 }, .1f);
            Check(Vector3.Angle(Vector3.forward, nimble) > Vector3.Angle(Vector3.forward, slow) * 3,
                "nimble prey turns more tightly than a less nimble pursuer");
            var predicted = new Vector3[21];
            var preview = typeof(CreatureWorld).GetMethod("PredictMotion", Hidden);
            Vector3 pose = actor.transform.position, velocity = actor.Motion.Velocity;
            int waypoints = actor.Motion.Path.Count;
            int count = (int)preview.Invoke(world, new object[] { actor, predicted });
            Check(count > 3 && actor.transform.position == pose && actor.Motion.Velocity == velocity
                && actor.Motion.Path.Count == waypoints, "developer prediction cannot change the live simulation");
            world.Tick(CreatureLocomotion.MaximumStep); world.Tick(CreatureLocomotion.MaximumStep); world.Tick(CreatureLocomotion.MaximumStep);
            Check(Vector3.Distance(predicted[1], actor.transform.position) < .003f,
                "developer curve predicts actual controller positions");
            // A sudden turn near a physical wall: the direct test planner intentionally
            // cannot protect the motor. Containment must come from the physical sweep.
            var edge = new FenceEdge(new Vector2Int(12, 10), false); fences.TryAdd(edge);
            actor.transform.position = origin + new Vector3(23.5f, .4f, 21);
            actor.transform.rotation = Quaternion.LookRotation(Vector3.right);
            Set(actor.Motion, "Velocity", Vector3.right * 7);
            Set(actor, "Activity", CreatureActivity.Fleeing);
            goal(origin + new Vector3(30, .4f, 21));
            for (int i = 0; i < 5; i++) Advance(world, actor);
            Check(actor.transform.position.x < origin.x + 23.8f,
                "high-speed body sweep cannot cross or overlap the fence");
            Check((float)typeof(CreatureMotion).GetField("VisualImpactRemaining", Hidden).GetValue(actor.Motion) > 0,
                "fast head-on impact produces splat recovery");
            Check(actor.Motion.Speed < .01f, "splat stops movement during recovery");
            Check(fences.HasFence(edge), "collision does not perform an unrequested fence attack");
            Set(actor.Motion, "ImpactRemaining", 0f); Set(actor.Motion, "VisualImpactRemaining", 0f);
            actor.transform.position = origin + new Vector3(23.78f, .4f, 20.5f);
            Set(actor.Motion, "Velocity", new Vector3(.8f, 0, 5));
            goal(origin + new Vector3(24.5f, .4f, 30));
            Advance(world, actor);
            Check(actor.Motion.Speed > 1 && actor.transform.position.x < origin.x + 24 && actor.transform.position.z > origin.z + 20.6f,
                "a shallow fence impact keeps tangent movement instead of splatting");
            Set(actor.Motion, "ImpactRemaining", 0f);
            fences.TryRemove(edge);
            actor.transform.position = origin + new Vector3(21, .4f, 21);
            Set(actor.Motion, "Velocity", Vector3.forward * 4);
            Set(actor, "Activity", CreatureActivity.Wandering);
            var wander = typeof(CreatureWorld).GetMethod("TryWanderWorld", Hidden);
            UnityEngine.Random.InitState(1717);
            Check((bool)wander.Invoke(world, new object[] { actor, false }), "start a genuine wandering journey");
            Vector3 firstDestination = actor.Motion.Destination.Value;
            bool extended = false; float speedAtExtension = 0;
            for (int i = 0; i < 400 && !extended; i++)
            {
                Advance(world, actor);
                extended = actor.Motion.Destination.HasValue && actor.Motion.Destination.Value != firstDestination;
                speedAtExtension = actor.Motion.Speed;
            }
            Check(extended && speedAtExtension > .2f, "wandering chooses its next destination while still moving");
            DeveloperMode.SetEnabled(true);
            int visualFrames = 0;
            while (!Object.FindObjectsByType<CreatureMotionDebug>(FindObjectsSortMode.None).SelectMany(d => d.GetComponentsInChildren<LineRenderer>(true)).Any(l => l.name == "Predicted movement" && l.enabled)
                && visualFrames++ < 80) yield return null;
            Check(Object.FindObjectsByType<CreatureMotionDebug>(FindObjectsSortMode.None).SelectMany(d => d.GetComponentsInChildren<LineRenderer>(true)).Any(l => l.name == "Predicted movement" && l.enabled),
                "developer mode shows movement curves in the Game view");
            DeveloperMode.SetEnabled(false);
            Check(!Object.FindObjectsByType<CreatureMotionDebug>(FindObjectsSortMode.None).SelectMany(d => d.GetComponentsInChildren<LineRenderer>(true)).Any(l => l.name == "Predicted movement" && l.enabled),
                "turning developer mode off immediately hides movement visuals");
            world.Sedate(actor, 10); world.Tick(.05f);
            Check(actor.Motion.Speed == 0, "sedation clears autonomous momentum");
        }
        finally { world.Dispose(); Object.Destroy(material); Object.Destroy(definition); DeveloperMode.SetEnabled(false); }
        yield return null;
        Check(!Object.FindObjectsByType<CreatureMotionDebug>(FindObjectsSortMode.None).Any(), "world disposal removes developer displays");
    }
}
