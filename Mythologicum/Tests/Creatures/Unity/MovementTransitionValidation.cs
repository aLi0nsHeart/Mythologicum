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
public static class MovementTransitionValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "MovementTransitionResults.txt");
    private static void Set(object owner, string name, object value)
    { var field = owner.GetType().GetField(name, Hidden); if (field != null) field.SetValue(owner, value); else owner.GetType().GetProperty(name, Hidden).SetValue(owner, value); }
    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, args);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("TRANSITION PASS: " + why); }
    static MovementTransitionValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("MovementTransitionValidation.running", false)) return;
            SessionState.SetBool("MovementTransitionValidation.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 600) throw new Exception("Timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " native transition assertions."); EditorApplication.Exit(0);
            } catch (Exception error) { steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error); EditorApplication.Exit(1); }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool("MovementTransitionValidation.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    public static void StartWithRegressions()
    { SessionState.SetBool("MovementTransitionValidation.regressions", true); Start(); }
    public static void StartWithStaffRegressions()
    { SessionState.SetBool("MovementTransitionValidation.staff", true); Start(); }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var bird = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Thunderbird")); bird.visualPrefab = null;
        var swimmer = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Kappa")); swimmer.visualPrefab = null;
        var climber = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Chupacabra")); climber.visualPrefab = null;
        var simulation = ScriptableObject.CreateInstance<CreatureSimulationDefinition>(); simulation.placementSpacingTiles = 0;
        var grid = new SquareBuildGrid(new Vector3(1000, 0, -1000), 2, 40, 40);
        var fences = new FenceLayout(grid); var buildings = new ParkBuildingNetwork(grid, fences);
        var world = new CreatureWorld(grid, fences, buildings, null, material, new[] { bird, swimmer, climber }, null, simulation);
        var tuning = Object.Instantiate(Resources.Load<StaffDefinition>("Staff/DefaultStaff"));
        var staff = new StaffWorld(grid, fences, buildings, world, new ParkEconomy(10000), null, new[] { swimmer }, tuning);
        try
        {
            Check(bird.Flight.landingResponse > 0 && tuning.ladderAcceleration > 0 && swimmer.Locomotion.shorelineBlendSeconds > 0,
                "Existing imported assets initialize editable transition tuning");
            Check(world.TrySpawn(bird, new Vector2Int(4, 4)), "spawn landing bird");
            var flyer = world.Agents.Last(); float floor = grid.GroundHeight(flyer.transform.position) + bird.bodyScale.y;
            var target = flyer.transform.position; target.y = floor;
            flyer.transform.position = target + Vector3.up * .24f; Set(flyer.Motion, "Velocity", Vector3.down * 1.2f);
            Call(world, "PlanAir", flyer, target, true); var flight = Field<object>(flyer, "FlightState"); Set(flight, "Landed", false);
            var previous = flyer.transform.position; Call(world, "MoveFlying", flyer, .05f);
            Check(Vector3.Distance(previous, flyer.transform.position) <= .07f && flyer.transform.position.y > floor,
                "Landing no longer snaps the last 24 centimetres or immediately erases descent");
            for (int i = 0; i < 600 && !Field<bool>(flight, "Landed"); i++) Call(world, "MoveFlying", flyer, .05f);
            Check(Field<bool>(flight, "Landed") && Vector3.Distance(flyer.transform.position, target) < .045f && flyer.Motion.Speed == 0,
                "Final approach converges to a settled touchdown");
            Call(world, "PlanAir", flyer, target + new Vector3(10, 5, 0), false); previous = flyer.transform.position;
            Call(world, "MoveFlying", flyer, .05f);
            Check(Vector3.Distance(previous, flyer.transform.position) < .03f && flyer.transform.position.y > floor,
                "Takeoff accelerates from rest without a height jump");

            var wetCell = new Vector2Int(10, 10); Check(grid.Habitat.TrySetWater(wetCell, 0), "paint shallow swamp shoreline");
            Check(world.TrySpawn(swimmer, wetCell + Vector2Int.left), "spawn amphibian beside swamp");
            var amphibian = world.Agents.Last();
            var dry = grid.CellCenter(wetCell + Vector2Int.left); dry.x = grid.Origin.x + wetCell.x * 2 - .001f;
            dry = world.ProjectAquaticPosition(amphibian, dry);
            var wet = dry + Vector3.right * .002f; wet = world.ProjectAquaticPosition(amphibian, wet);
            amphibian.transform.position = wet; Call(world, "ObserveShoreline", amphibian, dry, wet);
            Check(Mathf.Abs(wet.y + Field<Vector3>(amphibian.Motion, "ShorelineVisualOffset").y - dry.y) < .001f,
                "Shoreline blend preserves visible height across the semantic swamp pose change");
            Set(amphibian.Motion, "ShorelineBlendRemaining", swimmer.Locomotion.shorelineBlendSeconds * .5f);
            Call(world, "ObserveShoreline", amphibian, wet, dry);
            float expected = (dry.y - wet.y) * .5f + wet.y - dry.y;
            Check(Mathf.Abs(Field<Vector3>(amphibian.Motion, "ShorelineVisualOffset").y - expected) < .001f,
                "Reversing at a shoreline blends the remaining visible offset instead of accumulating jumps");

            var from = new Vector2Int(19, 12); var to = from + Vector2Int.right; var climbEdge = new FenceEdge(to, false);
            Check(fences.TryAdd(climbEdge), "wooden climb barrier");
            Check(world.TrySpawn(climber, from), "spawn climbing creature"); var animal = world.Agents.Last();
            animal.transform.rotation = Quaternion.LookRotation(Vector3.left); var oldRotation = animal.transform.rotation;
            Call(world, "BeginFenceClimb", animal, to); Set(animal, "TraversalDuration", 2f); Set(animal, "StateTimer", 1.95f);
            Check(Quaternion.Angle(oldRotation, animal.transform.rotation) < .01f, "Starting a fence climb does not snap the heading");
            previous = animal.transform.position; Call(world, "TickTraversal", animal, .05f);
            Check(Vector3.Distance(previous, animal.transform.position) < .06f, "Climb starts with an eased position and height");
            Set(animal, "StateTimer", 0f); Call(world, "TickTraversal", animal, .05f);
            Check(animal.Cell == to && Vector3.Distance(animal.transform.position, grid.ActorPosition(to, climber.bodyScale.y)) < .01f,
                "Climb finishes on the valid far side");

            var waterCell = new Vector2Int(25, 20); var bankCell = waterCell + Vector2Int.left;
            Check(grid.Habitat.TryApplyTankWaterSurfaces(new[] { new WaterSurfaceEdit(waterCell, true, 0) }, out _, -4), "prepare staff tank");
            var gate = new FenceEdge(waterCell, false); Check(fences.TryAdd(gate, FenceKind.Aquarium) && fences.TrySetGate(gate), "staff ladder gate");
            var actor = world.SpawnExternal(swimmer, bankCell); var worker = actor.gameObject.AddComponent<StaffAgent>();
            Set(worker, "Actor", actor); Set(worker, "Role", StaffRole.Zookeeper); Set(staff, "swimmingEnabled", true);
            var route = Field<List<Vector2Int>>(actor, "Route"); route.Add(waterCell);
            var move = (Action<StaffAgent, float>)Delegate.CreateDelegate(typeof(Action<StaffAgent, float>), staff, typeof(StaffWorld).GetMethod("Move", Hidden));
            var start = actor.transform.position;
            for (int i = 0; i < 14; i++) move(worker, .05f);
            Check(Field<bool>(actor, "AttractionPoseControlled") && Vector3.Distance(actor.transform.position, start) > .05f, "keeper is physically travelling on ladder");
            previous = actor.transform.position; Call(staff, "StopLadder", worker); route.Clear();
            Check(actor.transform.position == previous, "Cancelling a ladder job changes no position instantly");
            for (int i = 0; i < 600 && Field<bool>(actor, "AttractionPoseControlled"); i++)
            {
                previous = actor.transform.position; move(worker, .05f);
                Check(Vector3.Distance(previous, actor.transform.position) <= tuning.ladderSpeed * .05f + .01f, "Retreat steps are bounded by ladder speed");
            }
            Check(!Field<bool>(actor, "AttractionPoseControlled") && actor.Cell == bankCell && Vector3.Distance(actor.transform.position, start) < .01f,
                "Cancelled ladder returns along its route to the original bank and releases pose control");
            route.Add(waterCell); for (int i = 0; i < 12; i++) move(worker, .05f);
            var pending = bankCell + Vector2Int.up; Call(staff, "SetGoal", worker, pending, false);
            for (int i = 0; i < 600 && Field<bool>(actor, "AttractionPoseControlled"); i++) move(worker, .05f);
            Check(actor.Cell == waterCell && Field<Vector2Int?>(actor, "Goal") == pending,
                "Retargeting during a ladder crossing queues the new route until the water endpoint is reached");
            route.Clear(); route.Add(bankCell);
            for (int i = 0; i < 12; i++) move(worker, .05f);
            fences.TryRemove(gate); previous = actor.transform.position;
            move(worker, .05f);
            Check(Vector3.Distance(previous, actor.transform.position) <= tuning.ladderSpeed * .05f + .01f,
                "Removing a gate during a climb starts a bounded retreat instead of snapping");
            for (int i = 0; i < 600 && Field<bool>(actor, "AttractionPoseControlled"); i++) move(worker, .05f);
            Check(actor.Cell == waterCell && !Field<bool>(actor, "AttractionPoseControlled"), "Interrupted exit returns safely to the water endpoint");
            route.Clear(); route.Add(bankCell); previous = actor.transform.position; Set(staff, "swimmingEnabled", false); move(worker, .05f);
            Check(actor.transform.position == previous && !Field<bool>(actor, "AttractionPoseControlled"), "Ladder animation does not grant swimming or gate permissions");
        }
        finally { staff.Dispose(); world.Dispose(); Object.Destroy(tuning); Object.Destroy(material); Object.Destroy(bird); Object.Destroy(swimmer); Object.Destroy(climber); Object.Destroy(simulation); }
        yield return null;
        if (SessionState.GetBool("MovementTransitionValidation.staff", false))
        {
            SessionState.SetBool("MovementTransitionValidation.staff", false);
            Check(AquariumFeedingNativeChecks.RunChecks() > 0, "Production keeper swimming training, ladder, feeder delivery and aquatic transport pass");
            yield return null;
        }
        if (SessionState.GetBool("MovementTransitionValidation.regressions", false))
        {
            SessionState.SetBool("MovementTransitionValidation.regressions", false);
            SessionState.SetBool("CrowdAvoidanceValidation.regressions", true);
            var type = typeof(CrowdAvoidanceValidation);
            var run = (IEnumerator)type.GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            while (run.MoveNext()) yield return run.Current;
            Check(true, "Crowd, obstacle, flight, swimming, care, save, hunting and attraction regressions pass");
        }
    }
}
