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
public static class CrowdAvoidanceValidation
{
    private sealed class DirectRoutes : ICreaturePathfinder
    {
        public int Revision => 0;
        public bool CanTravel(CreatureTravelProfile profile, Vector3 from, Vector3 to) => true;
        public CreaturePathResult FindPath(CreatureTravelProfile profile, Vector3 from, Vector3 to, CreaturePassage permissions, List<CreatureWaypoint> path)
        { path.Clear(); path.Add(new CreatureWaypoint(from)); path.Add(new CreatureWaypoint(to)); return CreaturePathResult.Complete; }
    }
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static int checks;
    private static double began;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "CrowdAvoidanceResults.txt");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static void Set(object target, string name, object value)
    { var field = target.GetType().GetField(name, Hidden); if (field != null) field.SetValue(target, value); else target.GetType().GetProperty(name, Hidden).SetValue(target, value); }
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; }
    static CrowdAvoidanceValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("CrowdAvoidanceValidation.running", false)) return;
            SessionState.SetBool("CrowdAvoidanceValidation.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 360) throw new Exception("Timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " native creature/visitor crowd checks."); EditorApplication.Exit(0);
            } catch (Exception error) { steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error); EditorApplication.Exit(1); }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool("CrowdAvoidanceValidation.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    public static void StartWithRegressions()
    { SessionState.SetBool("CrowdAvoidanceValidation.regressions", true); Start(); }
    public static void StartWithPredatorsAndPassengers()
    { SessionState.SetBool("CrowdAvoidanceValidation.predators", true); Start(); }
    public static void StartWithPassengers()
    { SessionState.SetBool("CrowdAvoidanceValidation.passengers", true); Start(); }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        var profile = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Goat"));
        profile.visualPrefab = null; profile.bodyScale = new Vector3(.6f, .5f, .6f);
        profile.needsFood = false; profile.energyDrainPerSecond = 0;
        var simulation = ScriptableObject.CreateInstance<CreatureSimulationDefinition>(); simulation.populationLimit = 2000; simulation.placementSpacingTiles = 0;
        // This suite checks ordinary collision/separation guarantees. Timed soft
        // overlap is exercised separately by ActorRecoveryNativeChecks.
        simulation.actorRecovery.enabled = false;
        var grid = new SquareBuildGrid(new Vector3(1000, 0, -1000), 2, 60, 60);
        var fences = new FenceLayout(grid); var buildings = new ParkBuildingNetwork(grid, fences);
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var world = new CreatureWorld(grid, fences, buildings, null, material, new[] { profile }, null, simulation, new DirectRoutes());
        VisitorWorld visitors = null;
        var lightweightActors = new List<GameObject>();
        try
        {
            foreach (var species in Resources.LoadAll<CreatureDefinition>("Creatures"))
                Check(species.Locomotion.avoidance != null && species.Locomotion.avoidance.enabled, "Existing imported species has initialized avoidance: " + species.name);
            Check(Resources.Load<VisitorDefinition>("Visitors/DefaultVisitors").avoidance.enabled, "Existing imported visitor asset has initialized avoidance");
            world.TrySpawn(profile, new Vector2Int(10, 10)); world.TrySpawn(profile, new Vector2Int(14, 10));
            var a = world.Agents[0]; var b = world.Agents[1]; var crowd = Field<CrowdAvoidance>(world, "crowd");
            var fromA = a.transform.position; var fromB = b.transform.position;
            Set(a.Motion, "Velocity", Vector3.right * 2); Set(b.Motion, "Velocity", Vector3.left * 2);
            var goal = typeof(CreatureWorld).GetMethod("SetGoal", Hidden, null, new[] { typeof(CreatureAgent), typeof(Vector3), typeof(bool) }, null);
            var follow = (Action<CreatureAgent, float, float, bool>)Delegate.CreateDelegate(typeof(Action<CreatureAgent, float, float, bool>), world,
                typeof(CreatureWorld).GetMethod("FollowWorldPath", Hidden));
            goal.Invoke(world, new object[] { a, fromB, true }); goal.Invoke(world, new object[] { b, fromA, true });
            float closest = 100;
            for (int i = 0; i < 400; i++)
            {
                Set(world, "time", i * .05f); crowd.Rebuild(world.Agents);
                follow(a, 2, .05f, true); follow(b, 2, .05f, true);
                closest = Mathf.Min(closest, Vector3.Distance(a.transform.position, b.transform.position));
            }
            Check(closest > .55f, "Head-on creatures pass with separation, minimum=" + closest);
            Check(Vector3.Distance(a.transform.position, fromB) < .15f && Vector3.Distance(b.transform.position, fromA) < .15f, "Both creatures finish their original routes");
            a.transform.position = fromA; b.transform.position = fromA + Vector3.right * .3f;
            Set(a, "Prey", b); crowd.Rebuild(world.Agents);
            Check(crowd.Correction(a, Vector3.right * 2, profile.Locomotion.avoidance, false) == Vector3.zero, "Predator does not avoid its prey");
            Check(crowd.Correction(b, Vector3.left * 2, profile.Locomotion.avoidance, false) == Vector3.zero, "Prey is free to flee rather than socially steer round its hunter");
            Set(a, "Prey", null); b.transform.position = a.transform.position + Vector3.up * 5; crowd.Rebuild(world.Agents);
            Check(crowd.Correction(a, Vector3.right, profile.Locomotion.avoidance, true) == Vector3.zero, "Different swimming/flight heights do not repel one another");
            b.transform.position = a.transform.position + Vector3.up * .1f; crowd.Rebuild(world.Agents);
            Check(crowd.Correction(a, Vector3.right, profile.Locomotion.avoidance, true).sqrMagnitude > .001f, "Overlapping volumetric bodies separate vertically");
            a.transform.position = fromA; b.transform.position = fromB;

            for (int x = 1; x < 30; x++) grid.TryOccupy(new Vector2Int(x, 2), BuildCellContent.Path);
            for (int z = 3; z < 12; z++) grid.TryOccupy(new Vector2Int(20, z), BuildCellContent.Path);
            var definition = ScriptableObject.CreateInstance<VisitorDefinition>(); definition.maximumVisitors = 0;
            visitors = new VisitorWorld(grid, fences, buildings, world, definition, new ParkEconomy(1000));
            var create = typeof(VisitorWorld).GetMethod("CreateGuest", Hidden);
            var route = typeof(VisitorWorld).GetMethod("SetRoute", Hidden);
            var move = (Action<VisitorAgent, float>)Delegate.CreateDelegate(typeof(Action<VisitorAgent, float>), visitors, typeof(VisitorWorld).GetMethod("Move", Hidden));
            var vc = Field<CrowdAvoidance>(visitors, "visitorCrowd");
            var guests = new List<VisitorAgent>();
            foreach (var cell in new[] { new Vector2Int(2, 2), new Vector2Int(25, 2) })
                guests.Add((VisitorAgent)create.Invoke(visitors, new object[] { cell, VisitorType.Legacy }));
            route.Invoke(visitors, new object[] { guests[0], new Vector2Int(20, 10), false });
            route.Invoke(visitors, new object[] { guests[1], new Vector2Int(2, 2), false });
            float visitorClosest = 100;
            for (int i = 0; i < 1800; i++)
            {
                Set(visitors, "time", i * .05f); vc.Rebuild(world.Agents);
                foreach (var guest in guests)
                {
                    move(guest, .05f);
                    Check(grid.ContentAt(grid.WorldToCell(guest.Actor.transform.position)) == BuildCellContent.Path, "Visitors stay on an L-shaped single-tile path");
                }
                visitorClosest = Mathf.Min(visitorClosest, Vector3.Distance(guests[0].Actor.transform.position, guests[1].Actor.transform.position));
            }
            Check(visitorClosest > .25f, "Visitors pass without sharing the tile centre: " + visitorClosest);
            Check(guests[0].Actor.Cell == new Vector2Int(20, 10) && guests[1].Actor.Cell == new Vector2Int(2, 2), "Opposite visitors pass and finish routes including the corner");
            var arrivals = new List<VisitorAgent>();
            for (int i = 0; i < 6; i++)
            {
                var guest = (VisitorAgent)create.Invoke(visitors, new object[] { new Vector2Int(5 + i, 2), VisitorType.Legacy });
                arrivals.Add(guest); route.Invoke(visitors, new object[] { guest, new Vector2Int(14, 2), false });
            }
            for (int i = 0; i < 1600; i++)
            {
                Set(visitors, "time", 95 + i * .05f); vc.Rebuild(world.Agents);
                foreach (var guest in arrivals) move(guest, .05f);
            }
            Check(arrivals.All(g => g.Actor.Cell == new Vector2Int(14, 2) && Field<List<Vector2Int>>(g.Actor, "Route").Count == 0), "A group arriving at one viewing tile does not wait forever for an occupied exact slot");
            var approaching = (VisitorAgent)create.Invoke(visitors, new object[] { new Vector2Int(5, 2), VisitorType.Legacy });
            var visitType = typeof(VisitorWorld).Assembly.GetType("Mythologicum.VisitorAttractionVisit");
            var visit = Activator.CreateInstance(visitType);
            Set(visit, "Access", new Vector2Int(18, 2)); Set(visit, "Phase", VisitorAttractionPhase.Approaching);
            Set(approaching, "Attraction", visit); route.Invoke(visitors, new object[] { approaching, new Vector2Int(18, 2), false });
            var controlled = typeof(VisitorWorld).GetMethod("CrowdControlled", Hidden);
            Check(!(bool)controlled.Invoke(visitors, new object[] { approaching }), "Public path approach to an attraction still uses crowd avoidance");
            var entranceRoute = Field<List<Vector2Int>>(approaching.Actor, "Route"); entranceRoute.Clear(); entranceRoute.Add(new Vector2Int(18, 2));
            Check((bool)controlled.Invoke(visitors, new object[] { approaching }), "Final attraction doorway retains an exact entry pose");
            entranceRoute.Clear(); Set(approaching, "Attraction", null);
            var standing = new List<VisitorAgent>();
            for (int i = 0; i < 6; i++) standing.Add((VisitorAgent)create.Invoke(visitors, new object[] { new Vector2Int(15, 2), VisitorType.Legacy }));
            for (int i = 0; i < 400; i++)
            {
                Set(visitors, "time", 100 + i * .05f); vc.Rebuild(world.Agents);
                foreach (var guest in standing) move(guest, .05f);
            }
            float spread = standing.Max(g => g.Actor.transform.position.x) - standing.Min(g => g.Actor.transform.position.x)
                + standing.Max(g => g.Actor.transform.position.z) - standing.Min(g => g.Actor.transform.position.z);
            Check(spread > .8f, "Stationary visitors distribute within the tile instead of stacking, spread=" + spread);
            Check(standing.All(g => grid.WorldToCell(g.Actor.transform.position) == new Vector2Int(15, 2)), "Standing separation cannot push visitors off the path");
            float settledTravel=0;
            for(int i=0;i<100;i++) {
                Set(visitors,"time",125+i*.05f);vc.Rebuild(world.Agents);
                foreach(var guest in standing) {var beforePosition=guest.Actor.transform.position;move(guest,.05f);settledTravel+=Vector3.Distance(beforePosition,guest.Actor.transform.position);}
            }
            Check(settledTravel<.5f,"Idle visitors settle rather than continually orbit occupied standing spots: "+settledTravel);
            // A stationary staff-sized body occupies the exact requested endpoint.
            var blockedGuest=(VisitorAgent)create.Invoke(visitors,new object[]{new Vector2Int(23,2),VisitorType.Legacy});
            Set(blockedGuest,"CrowdSeed",123);
            route.Invoke(visitors,new object[]{blockedGuest,new Vector2Int(27,2),false});
            var crowdPosition=typeof(VisitorWorld).GetMethod("CrowdPosition",Hidden);
            var staffProfile=Object.Instantiate(profile);staffProfile.bodyScale=new Vector3(1,1,1);
            var staff=world.SpawnExternal(staffProfile,new Vector2Int(27,2));
            staff.transform.position=(Vector3)crowdPosition.Invoke(visitors,new object[]{blockedGuest,new Vector2Int(27,2)});
            float staffDistance=100;
            for(int i=0;i<600;i++) {
                Set(visitors,"time",140+i*.05f);vc.Rebuild(world.Agents);move(blockedGuest,.05f);
                staffDistance=Mathf.Min(staffDistance,Vector3.Distance(blockedGuest.Actor.transform.position,staff.transform.position));
            }
            Check(blockedGuest.Actor.Cell==new Vector2Int(27,2)&&Field<List<Vector2Int>>(blockedGuest.Actor,"Route").Count==0,"Occupied final slot completes without a visitor circling the stationary staff member");
            Check(staffDistance>=CrowdAvoidance.Radius(staff)+CrowdAvoidance.Radius(blockedGuest.Actor)-.03f,"Crowded arrival never forces a visitor through the staff body: "+staffDistance+" required="+(CrowdAvoidance.Radius(staff)+CrowdAvoidance.Radius(blockedGuest.Actor)));
            // Repeat with the blocker on an intermediate waypoint, not just the destination.
            var passingGuest=(VisitorAgent)create.Invoke(visitors,new object[]{new Vector2Int(22,2),VisitorType.Legacy});
            Set(passingGuest,"CrowdSeed",917);
            route.Invoke(visitors,new object[]{passingGuest,new Vector2Int(26,2),false});
            Set(staff,"Cell",new Vector2Int(24,2));
            staff.transform.position=(Vector3)crowdPosition.Invoke(visitors,new object[]{passingGuest,new Vector2Int(24,2)});
            for(int i=0;i<600;i++) {Set(visitors,"time",180+i*.05f);vc.Rebuild(world.Agents);move(passingGuest,.05f);}
            Check(passingGuest.Actor.Cell==new Vector2Int(26,2)&&Field<List<Vector2Int>>(passingGuest.Actor,"Route").Count==0,"An occupied intermediate slot does not trap a visitor in repeated avoidance circles: "+passingGuest.Actor.Cell+" "+passingGuest.Actor.transform.position+" route="+Field<List<Vector2Int>>(passingGuest.Actor,"Route").Count+" bypass="+Field<int>(passingGuest,"CrowdBypassSide")+" blocked="+Field<float>(passingGuest,"CrowdBlockedSeconds")+" goal="+Field<Vector3>(passingGuest,"CrowdGoal")+" blocker="+staff.transform.position);
            Object.Destroy(staffProfile);
            // Social interactions are exclusive pairs with body-sized spacing, even from an overlap.
            var socialActors=new List<CreatureAgent>();
            foreach(var cell in new[]{new Vector2Int(35,35),new Vector2Int(36,35),new Vector2Int(37,35)}) {
                Check(world.TrySpawn(profile,cell),"spawn social-spacing regression creature");socialActors.Add(world.Agents[world.Agents.Count-1]);
            }
            var socialA=socialActors[0];var socialB=socialActors[1];var socialC=socialActors[2];
            socialB.transform.position=socialA.transform.position;Set(socialB,"Cell",socialA.Cell);
            var beginSocial=typeof(CreatureWorld).GetMethod("TryBeginSocializing",Hidden);
            Check((bool)beginSocial.Invoke(world,new object[]{socialA}),"overlapping idle creatures begin one mutual social interaction");
            Check(Field<CreatureAgent>(socialA,"SocialPartner")==socialB&&Field<CreatureAgent>(socialB,"SocialPartner")==socialA,"both creatures share the same exclusive partner");
            socialC.transform.position=socialA.transform.position+Vector3.right;Set(socialC,"Cell",socialA.Cell);
            Check(!(bool)beginSocial.Invoke(world,new object[]{socialC}),"a third creature cannot occupy an existing social pair");
            // Keep the third creature out of the settling corridor after checking pairing.
            socialC.transform.position+=Vector3.right*4;
            var socialMove=(Func<CreatureAgent,float,bool>)Delegate.CreateDelegate(typeof(Func<CreatureAgent,float,bool>),world,typeof(CreatureWorld).GetMethod("MoveSocializing",Hidden));
            for(int i=0;i<80;i++) {crowd.Rebuild(world.Agents);socialMove(socialA,.05f);socialMove(socialB,.05f);}
            float expectedSpacing=CrowdAvoidance.Radius(socialA)+CrowdAvoidance.Radius(socialB)+profile.Behaviour.socialBodyGap;
            Check(Vector3.Distance(socialA.transform.position,socialB.transform.position)>=expectedSpacing-.02f,"social partners settle with clear space between their bodies");
            typeof(CreatureWorld).GetMethod("RefreshVisual",Hidden).Invoke(world,new object[]{socialA});
            typeof(CreatureWorld).GetMethod("RefreshVisual",Hidden).Invoke(world,new object[]{socialB});
            Check(Vector3.Dot(socialA.transform.forward,socialB.transform.forward)<-.99f,"social partners face one another instead of stacking");
            Set(socialB,"IsSedated",true);socialMove(socialA,.05f);
            Check(Field<CreatureAgent>(socialA,"SocialPartner")==null&&Field<CreatureAgent>(socialB,"SocialPartner")==null,"sedation safely releases both social partners");
            Debug.Log("CROWD SPACING: creature head-on=" + closest + "m, visitor head-on=" + visitorClosest + "m, waiting spread=" + spread + "m");
            var saved = new SavedActor { hasCrowdSeed = true, crowdSeed = -1737 };
            var loaded = JsonUtility.FromJson<SavedActor>(JsonUtility.ToJson(saved));
            Check(loaded.hasCrowdSeed && loaded.crowdSeed == -1737, "Visitor offset identity round-trips through JSON");
            var actors = new List<CreatureAgent>(world.Agents);
            for (int i = actors.Count; i < 1000; i++)
            {
                var body = new GameObject("Crowd stress body"); lightweightActors.Add(body);
                var actor = body.AddComponent<CreatureAgent>(); Set(actor, "Definition", profile);
                body.transform.position = fromA + new Vector3((i % 20) * .03f, 0, (i / 20) * .03f);
                actors.Add(actor);
            }
            var settings = new CrowdAvoidanceSettings { candidateBudget = 32 };
            crowd.Rebuild(actors); for (int i = 0; i < 50; i++) crowd.Correction(a, Vector3.right, settings, false);
            long probeBefore = GC.GetAllocatedBytesForCurrentThread(); var allocationProbe = new byte[8192];
            bool counterAvailable = GC.GetAllocatedBytesForCurrentThread() - probeBefore >= allocationProbe.Length;
            GC.KeepAlive(allocationProbe);
            long before = GC.GetAllocatedBytesForCurrentThread();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 10000; i++) crowd.Correction(a, Vector3.right, settings, false);
            watch.Stop(); long allocations = GC.GetAllocatedBytesForCurrentThread() - before;
            Check(crowd.LastCandidates <= 32, "Dense queries respect their hard candidate budget");
            Check(!counterAvailable || allocations < 4096, "Crowd query allocation budget (counter available=" + counterAvailable + "): " + allocations);
            Debug.Log("CROWD TIMING: 10000 dense budgeted queries=" + watch.ElapsedMilliseconds + "ms, bytes=" + (counterAvailable ? allocations.ToString() : "unavailable"));
            var budgetWatch = System.Diagnostics.Stopwatch.StartNew(); before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) crowd.Rebuild(actors);
            budgetWatch.Stop(); allocations = GC.GetAllocatedBytesForCurrentThread() - before;
            Check(!counterAvailable || allocations == 0, "1000-body snapshot allocation budget (counter available=" + counterAvailable + ")");
            Debug.Log("CROWD TIMING: 100 snapshots of 1000 bodies=" + budgetWatch.ElapsedMilliseconds + "ms, bytes=" + (counterAvailable ? allocations.ToString() : "unavailable"));
            Object.Destroy(definition);
        }
        finally { foreach (var body in lightweightActors) Object.Destroy(body); visitors?.Dispose(); world.Dispose(); Object.Destroy(material); Object.Destroy(profile); Object.Destroy(simulation); }
        yield return null;
        bool full = SessionState.GetBool("CrowdAvoidanceValidation.regressions", false);
        if (full || SessionState.GetBool("CrowdAvoidanceValidation.predators", false))
        {
            SessionState.SetBool("CrowdAvoidanceValidation.regressions", false);
            SessionState.SetBool("CrowdAvoidanceValidation.predators", false);
            SessionState.SetBool("CreatureObstacleRecoveryValidation.regressions", full);
            foreach (string name in full ? new[] { "CreatureObstacleRecoveryValidation", "PredatorFeedingValidation" } : new[] { "PredatorFeedingValidation" })
            {
                // Production save fixtures visit GameScene. Every independent fixture starts in the menu.
                UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenuScene");
                yield return null; began = EditorApplication.timeSinceStartup;
                var type = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(name)).First(t => t != null);
                var run = (IEnumerator)type.GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
                while (run.MoveNext()) yield return run.Current;
                Check(true, name + " passes with avoidance");
                yield return null;
            }
            Check(AttractionPassengerNativeChecks.RunChecks() > 0, "Scripted passenger, gate and seat poses survive crowd steering");
        }
        else if (SessionState.GetBool("CrowdAvoidanceValidation.passengers", false))
        {
            SessionState.SetBool("CrowdAvoidanceValidation.passengers", false);
            Check(AttractionPassengerNativeChecks.RunChecks() > 0, "Scripted passenger, gate and seat poses survive crowd steering");
        }
    }
}
