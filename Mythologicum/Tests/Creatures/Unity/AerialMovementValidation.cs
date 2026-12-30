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

/// <summary>Disposable native checks for continuous 3D flight, self-built nests, swooping and aviary containment.</summary>
[InitializeOnLoad]
public static class AerialMovementValidation
{
    private const BindingFlags Hidden = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const string Running = "AerialMovementValidation.running";
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "AerialMovementResults.txt");
    private static MethodInfo Goal => typeof(CreatureWorld).GetMethod("SetGoal", Hidden, null,
        new[] { typeof(CreatureAgent), typeof(Vector3), typeof(bool) }, null);
    private static void Set(object target, string field, object value)
    { var info = target.GetType().GetField(field, Hidden); if (info != null) info.SetValue(target, value); else target.GetType().GetProperty(field, Hidden).SetValue(target, value); }
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("AERIAL PASS: " + why); }
    private static void Advance(CreatureWorld world, CreatureAgent actor)
    { Set(actor, "DecisionTimer", 100000f); world.Tick(.05f); }
    static AerialMovementValidation()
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
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " native aerial movement checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error);
                Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "AerialMovementValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static CreatureDefinition Profile(string id)
    {
        var d = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/" + id)); d.name = id; d.visualPrefab = null;
        d.needsFood = false; d.initialHunger = d.hungerPerSecond = d.energyDrainPerSecond = 0;
        d.Thirst.needsWater = false; d.pauseMinSeconds = d.pauseMaxSeconds = 10000;
        d.randomEscapeChance = d.hungryEscapeChance = d.agitatedEscapeChance = d.crowdedEscapeChance = 0;
        return d;
    }
    private static object State(CreatureAgent actor) => typeof(CreatureAgent).GetField("FlightState", Hidden).GetValue(actor);
    private static T Value<T>(object target, string field) => (T)target.GetType().GetField(field, Hidden).GetValue(target);
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        UnityEngine.Random.InitState(1717);
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var origin = new Vector3(1000, 0, -1000);
        {
            var bird = Profile("Thunderbird"); bird.Flight.buildsNest = false;
            var grid = new SquareBuildGrid(origin, 2, 48, 48); var fences = new FenceLayout(grid);
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { bird });
            try
            {
                Check(world.TrySpawn(bird, new Vector2Int(10, 10)), "spawn flyer");
                var actor = world.Agents.Last(); Set(actor, "Activity", CreatureActivity.Wandering);
                Vector3 target = origin + new Vector3(38, 9, 30);
                Check((bool)Goal.Invoke(world, new object[] { actor, target, true }), "request true 3D destination");
                var preview = new Vector3[21];
                var pose = actor.transform.position; var velocity = actor.Motion.Velocity; int routeCount = actor.Motion.Path.Count;
                int predicted = (int)typeof(CreatureWorld).GetMethod("PredictMotion", Hidden).Invoke(world, new object[] { actor, preview });
                Check(predicted > 3 && actor.transform.position == pose && actor.Motion.Velocity == velocity && actor.Motion.Path.Count == routeCount,
                    "3D developer preview leaves the simulation unchanged");
                for (int i = 0; i < 3; i++) { Set(actor, "DecisionTimer", 100000f); world.Tick(1f / 30); }
                Check(Vector3.Distance(actor.transform.position, preview[1]) < .01f, "developer flight curve uses the actual vertical and turning integration");
                int frames = 0; float high = 0;
                while (actor.Motion.Path.Count > 0 && frames++ < 800)
                { Advance(world, actor); high = Mathf.Max(high, actor.transform.position.y); yield return null; }
                Check(frames < 800 && high > 8, "flight reaches a high world-space route");
                float minimum = 1000; var previous = actor.transform.position; float travelled = 0;
                for (int i = 0; i < 160; i++)
                { Advance(world, actor); minimum = Mathf.Min(minimum, actor.Motion.Speed); travelled += Vector3.Distance(previous, actor.transform.position); previous = actor.transform.position; yield return null; }
                Check(minimum > .5f && travelled > 20, "stationary airborne intent produces continuous circling instead of hovering; speed=" + minimum);
                target = origin + new Vector3(50, 3.2f, 35); Goal.Invoke(world, new object[] { actor, target, true }); frames = 0;
                while (actor.Motion.Path.Count > 0 && frames++ < 800) { Advance(world, actor); yield return null; }
                Check(frames < 800 && actor.transform.position.y < 4.2f, "a later route descends to a different flight height");
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.position = origin + new Vector3(58, 4, 35); cube.transform.localScale = new Vector3(6, 8, 8); Physics.SyncTransforms();
                try
                {
                    target = origin + new Vector3(72, 10, 35);
                    Check((bool)Goal.Invoke(world, new object[] { actor, target, true }), "3D route detours around an unregistered solid obstacle");
                    frames = 0;
                    while ((actor.Motion.Path.Count > 0 || actor.Motion.Result == CreaturePathResult.Pending) && frames++ < 1000)
                    {
                        Advance(world, actor);
                        yield return null;
                    }
                    Check(frames < 1000 && Vector3.Distance(actor.transform.position, target) < 1,
                        "obstacle detour completes without getting stuck; position=" + actor.transform.position + " result=" + actor.Motion.Result);
                }
                finally { Object.Destroy(cube); }
            }
            finally { world.Dispose(); Object.Destroy(bird); }
            yield return null;
        }
        foreach (bool carry in new[] { true, false })
        {
            UnityEngine.Random.InitState(1717);
            var bird = Profile("Thunderbird"); bird.Flight.carryPreyChance = carry ? 1 : 0;
            var goat = Profile("Goat"); var grid = new SquareBuildGrid(origin, 2, 40, 40);
            var environment = new EnvironmentGrid(grid); environment.AddTree(new Vector2Int(10, 10)); environment.SetTreeHeight(new Vector2Int(10, 10), 3);
            var fences = new FenceLayout(grid); var root = new GameObject("Nest fixture");
            var shelters = new ShelterConstruction(grid, environment, root.transform, material, foreignOccupancy: cell => cell == new Vector2Int(11, 11));
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { bird, goat }, environment);
            world.ConfigureShelters(shelters);
            try
            {
                Check(!shelters.CanPlaceNest(new Vector2Int(11, 11)) && !shelters.TryEnsureNest(new Vector2Int(11, 11), 0), "nest construction respects existing features and reserved access");
                Check(world.TrySpawn(bird, new Vector2Int(10, 8)), "spawn nest builder");
                var actor = world.Agents.Last(); int frames = 0;
                Check(world.TrySpawn(bird, new Vector2Int(8, 8)), "spawn another simultaneous nest builder");
                var second = world.Agents.Last();
                while ((!world.CaptureFlightNest(actor).HasValue || !world.CaptureFlightNest(second).HasValue) && frames++ < 1000) { world.Tick(.05f); yield return null; }
                Check(world.CaptureFlightNest(actor).HasValue, "bird constructs its own persistent nest");
                Check(world.CaptureFlightNest(second).HasValue && world.CaptureFlightNest(second) != world.CaptureFlightNest(actor), "simultaneous builders reserve different nest sites");
                typeof(CreatureWorld).GetMethod("RemoveActor", Hidden).Invoke(world, new object[] { second });
                var nest = world.CaptureFlightNest(actor).Value; var record = shelters.Capture().Single(r => r.cell == nest);
                Check(record.kind == ConstructedShelterKind.Nest && record.height >= 3, "nearby tree supports the nest instead of a floating marker");
                var saved = JsonUtility.FromJson<SavedShelter>(JsonUtility.ToJson(record));
                Check(saved.height == record.height && saved.kind == ConstructedShelterKind.Nest, "nest height and kind survive serialization");
                bird.needsFood = true; actor.Vitals.Restore(100, 0); Set(actor, "DecisionTimer", 0f);
                var prey = world.SpawnExternal(goat, new Vector2Int(14, 10));
                Check(prey != null, "spawn prey for swooping hunt");
                bool captured = false, transported = false, lightning = false; frames = 0;
                while (actor.Vitals.Hunger >= 100 && frames++ < 1400)
                {
                    world.Tick(.05f);
                    var state = State(actor);
                    captured |= Value<CreatureAgent>(state, "Cargo") == prey;
                    transported |= Value<AerialHuntPhase>(state, "HuntPhase") == AerialHuntPhase.Returning && actor.IsAirborne;
                    lightning |= Value<float>(state, "BeamUntil") > world.SimulationTime;
                    yield return null;
                }
                Check(captured && lightning, "swoop physically captures prey and retains Thunderbird lightning");
                Check(actor.Vitals.Hunger < 100 && !prey.Alive, "flight hunt completes a meal: carry=" + carry + " phase=" + Value<AerialHuntPhase>(State(actor), "HuntPhase") + " position=" + actor.transform.position);
                if (carry) Check(transported && actor.Cell == nest, "captured prey is physically returned to the nest before feeding");
                else Check(actor.Cell != nest, "eat-on-site mode lands at the kill instead of returning home");
                Check(world.RestoreFlightNest(actor, nest, true), "settle nest sleeping pose");
                Check((int)typeof(CreatureWorld).GetMethod("PredictMotion", Hidden).Invoke(world, new object[] { actor, new Vector3[21] }) == 1,
                    "sleeping flyers do not display a moving developer curve");
                var lines = root.GetComponentsInChildren<Collider>();
                Check(lines.All(c => c.isTrigger || !c.enabled), "nest artwork does not obstruct its own landing");
            }
            finally { world.Dispose(); shelters.Dispose(); Object.Destroy(root); Object.Destroy(bird); Object.Destroy(goat); }
            yield return null;
        }
        {
            var bird = Profile("Thunderbird"); bird.Flight.buildsNest = false;
            var grid = new SquareBuildGrid(origin, 2, 32, 32); var fences = new FenceLayout(grid);
            for (int i = 5; i < 24; i++)
                foreach (var edge in new[] { new FenceEdge(new Vector2Int(i, 5), true), new FenceEdge(new Vector2Int(i, 24), true),
                    new FenceEdge(new Vector2Int(5, i), false), new FenceEdge(new Vector2Int(24, i), false) }) fences.TryAdd(edge, FenceKind.Aviary);
            var map = new SpecialEnclosureMap(grid, fences); map.Refresh();
            var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { bird });
            world.ConfigureFlightContainment(map.CanFlyAcross, map.FlightCeiling, () => { map.Refresh(); return map.Revision; });
            try
            {
                Check(world.TrySpawn(bird, new Vector2Int(12, 12)), "spawn inside a completed aviary");
                var actor = world.Agents.Last(); Set(actor, "Activity", CreatureActivity.Wandering);
                Check(!(bool)Goal.Invoke(world, new object[] { actor, origin + new Vector3(55, 6, 25), true }), "3D route cannot cross a sealed aviary wall");
                Goal.Invoke(world, new object[] { actor, origin + new Vector3(30, 13, 30), true });
                for (int i = 0; i < 300; i++)
                {
                    Advance(world, actor);
                    Check(actor.transform.position.y + bird.Flight.bodyHeadroom <= map.FlightCeiling(actor.Cell) + .05f, "flight stays below the physical roof");
                    yield return null;
                }
            }
            finally { world.Dispose(); Object.Destroy(bird); }
        }
        CheckStonePerches(material);
        CheckGryphon(material);
        Object.Destroy(material);
    }

    public static void CheckGryphon(Material material)
    {
        var species = Resources.Load<CreatureDefinition>("Creatures/Gryphon");
        var fish = Resources.Load<CreatureDefinition>("Creatures/FishSchool");
        Check(species.active && species.MatchesName("Hyppogryph") && species.VisualVariantCount == 2
            && species.VisualFor(0) != species.VisualFor(1), "one Gryphon species with two models");
        Check(species.FishesFromAir && species.EdiblePreyTags == CreatureTags.Fish
            && species.Flight.requiresTreeNest && species.Flight.buildsNest, "fish-only diet and tree nests");
        var terrain = new GridHeightField(32,32,2);
        var grid = new SquareBuildGrid(new Vector3(1900,0,-2000),2,32,32,terrain);
        grid.Habitat.ConfigureNaturalWater(true,-.5f);
        var fences = new FenceLayout(grid);
        for (int i = 4; i < 28; i++)
            foreach (var edge in new[] { new FenceEdge(new Vector2Int(i,4),true), new FenceEdge(new Vector2Int(i,28),true),
                new FenceEdge(new Vector2Int(4,i),false), new FenceEdge(new Vector2Int(28,i),false) })
                fences.TryAdd(edge,FenceKind.Aviary);
        var map = new SpecialEnclosureMap(grid,fences); map.Refresh();
        var environment = new EnvironmentGrid(grid);
        var buildings = new ParkBuildingNetwork(grid,fences);
        var world = new CreatureWorld(grid,fences,buildings,null,material,new[]{species,fish},environment);
        world.ConfigureFlightContainment(map.CanFlyAcross,map.FlightCeiling,()=>{ map.Refresh(); return map.Revision; });
        var root = new GameObject("Fishing aviary");
        using var shelters = new ShelterConstruction(grid,environment,root.transform,material);
        world.ConfigureShelters(shelters);
        try
        {
            Check(world.TrySpawn(species,new Vector2Int(12,13),visualVariant:1),"spawn Hyppogryph in aviary");
            var bird = world.Agents.Last();
            world.RefreshWellbeing();
            Check(bird.WaterSatisfaction == 0 && (bird.Wellbeing.Scores.UnmetNeeds & CreatureUnmetNeeds.FishingWater) != 0,
                "dry aviary reports missing fishing water");
            var floor = terrain.Capture();
            for (int x=0; x<=3; x++) for (int z=11; z<=17; z++) floor.heights[z*33+x]=-2;
            terrain.Restore(floor);
            world.RefreshWellbeing();
            Check(bird.WaterSatisfaction == 0,"a pond across the aviary wall does not meet the need");
            for (int x=16; x<=22; x++) for (int z=11; z<=17; z++) floor.heights[z*33+x]=-2;
            terrain.Restore(floor);
            world.RefreshWellbeing();
            Check(bird.WaterSatisfaction == 100 && !world.IsSwimming(bird),"natural pond meets fishing needs without swimming");
            var tree = new Vector2Int(12,16);
            environment.AddTree(tree); environment.SetTreeHeight(tree,4);
            for(int i=0;i<400 && !world.CaptureFlightNest(bird).HasValue;i++) world.Tick(.05f);
            Check(world.CaptureFlightNest(bird)==tree && Mathf.Approximately(shelters.Registry.HeightAt(tree),3.6f),
                "built nest inside the upper crown");
            var entrance = BuildingDefinition.Defaults().Single(d=>d.kind==BuildingKind.ParkEntrance);
            Check(buildings.TryPlace(new BuildingFootprint(entrance,new Vector2Int(6,6),0))!=null,"place test entrance");
            var feeder = BuildingDefinition.Defaults().Single(d=>d.kind==BuildingKind.FishDispenser);
            feeder.dispenseInterval = .1f;
            feeder.maximumDispensed = 1;
            var record = buildings.TryPlace(new BuildingFootprint(feeder,new Vector2Int(19,15),0));
            Check(record!=null,"place fish dispenser on the aviary pond");
            for(int i=0;i<20 && world.Agents.Count==1;i++) world.Tick(.05f);
            Check(world.Agents.Any(a=>a.Definition==fish),"dispenser stocks pond with a school of fish");
            bird.Vitals.Restore(75,0);
            bool carried = false;
            for(int i=0;i<800 && bird.Vitals.Hunger>50;i++)
            {
                world.Tick(.05f);
                carried |= bird.Activity == CreatureActivity.CarryingPrey;
            }
            Check(carried && bird.Vitals.Hunger<50 && bird.Cell==tree,"Gryphon catches fish and returns to eat at its nest");
            bird.Energy.Spend(100);
            for(int i=0;i<400 && bird.Activity!=CreatureActivity.Sleeping;i++) world.Tick(.05f);
            Check(bird.Activity==CreatureActivity.Sleeping && bird.Cell==tree
                && Mathf.Abs(world.FlightAltitude(bird)-shelters.Registry.HeightAt(tree)) < .01f,
                "Gryphon sleeps at the nest height inside the tree");
            environment.RemoveTree(tree);
            for(int i=0;i<180;i++) world.Tick(.05f);
            Check(!world.CaptureFlightNest(bird).HasValue && bird.Activity!=CreatureActivity.Sleeping,
                "removing the nesting tree wakes the Gryphon without a ground fallback");
        }
        finally { world.Dispose(); Object.Destroy(root); }
    }

    public static void CheckStonePerches(Material material)
    {
        var species = Resources.Load<CreatureDefinition>("Creatures/Gargoyle");
        Check(species.active && species.MatchesName("Groteske") && species.VisualVariantCount == 2
            && species.VisualFor(0) != species.VisualFor(1), "one Gargoyle species with two distinct models");
        Check(species.Flight.canFly && !species.Flight.buildsNest && !species.Flight.lightningAttack
            && species.Shelter.mode == CreatureShelterMode.StonePerch, "Gargoyle uses stone perches");
        var root = new GameObject("Perch test");
        var grid = new SquareBuildGrid(new Vector3(1500, 0, -1800), 2, 32, 32);
        var fences = new FenceLayout(grid);
        var environment = new EnvironmentGrid(grid);
        var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null, material, new[] { species }, environment);
        using var rocks = new RockConstruction(grid, root.transform, material);
        using var graves = new GravestoneConstruction(grid, environment, root.transform, material);
        try
        {
            var rock = new Vector2Int(12, 12);
            var grave = new Vector2Int(19, 12);
            Check(world.TrySpawn(species, rock + Vector2Int.up * 4, visualVariant: 0)
                && world.TrySpawn(species, grave + Vector2Int.up * 4, visualVariant: 1), "both Gargoyle variants spawn");
            var pair = world.Agents.ToArray();
            Check(!world.HasShelterAvailable(pair[0]), "ground alone is not a perch");
            Check(rocks.TryPlace(rock) && graves.TryPlace(new SceneryAnchor(grave, grave + Vector2Int.one)), "place boulder and corner gravestone");
            Physics.SyncTransforms();
            foreach (var actor in pair)
            {
                world.RestoreFlightAltitude(actor, 4f);
                actor.Energy.Spend(100f);
            }
            bool flew = false, landed = false;
            for (int i = 0; i < 300 && pair.Any(a => a.Activity != CreatureActivity.Sleeping); i++)
            {
                world.Tick(.05f);
                string state = Value<string>(pair[0], "AnimationState");
                flew |= state == "fly";
                landed |= state == "land";
            }
            Check(flew && landed && pair.All(a => Value<string>(a, "AnimationState") == "stand_to_sit"),
                "flight and landing animations lead into the statue pose");
            Check(pair.All(a => a.Activity == CreatureActivity.Sleeping && !a.IsAirborne && world.FlightAltitude(a) > .5f),
                "both land and sleep above ground");
            Check(world.CaptureValidShelterHome(pair[0]) == rock && world.CaptureValidShelterHome(pair[1]) == grave,
                "each sleeper claims a separate stone");
            Check((bool)typeof(RockConstruction).GetMethod("TryRemove", Hidden).Invoke(rocks, new object[] { rock }), "demolish occupied boulder");
            for (int i = 0; i < 20; i++) world.Tick(.05f);
            Check(pair[0].Activity != CreatureActivity.Sleeping && !world.CaptureValidShelterHome(pair[0]).HasValue
                && !world.HasShelterAvailable(pair[0]), "displaced sleeper cannot share the occupied grave");
            bool tookOff = false;
            for (int i = 0; i < 225; i++)
            {
                world.Tick(.05f);
                tookOff |= Value<string>(pair[1], "AnimationState") == "takeoff";
            }
            Check(tookOff && pair[1].IsAirborne && pair[1].Energy.Energy > 75, "rested Gargoyle takes off again");
        }
        finally { world.Dispose(); Object.Destroy(root); }
    }
}
