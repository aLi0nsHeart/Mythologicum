using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using Unity.Profiling;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

/// <summary>Actual Play-mode navigation/AI, with real frames for asynchronous bakes. Disposable project only.</summary>
[InitializeOnLoad]
public static class NavigationStressValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const int Warmup = 180, Measured = 600;
    private const float Step = 1f / 30;
    private static IEnumerator steps;
    private static double began;
    private static Report report;
    private static string output;
    [Serializable] public sealed class Timing
    {
        public int samples, over16, over33;
        public double medianMs, p95Ms, p99Ms, maxMs, meanMs;
        public static Timing From(List<double> values)
        {
            var sorted = values.OrderBy(x => x).ToArray();
            return new Timing { samples = sorted.Length, medianMs = sorted[(int)(sorted.Length * .5)],
                p95Ms = sorted[Math.Min(sorted.Length - 1, (int)(sorted.Length * .95))], p99Ms = sorted[Math.Min(sorted.Length - 1, (int)(sorted.Length * .99))],
                maxMs = sorted.Last(), meanMs = sorted.Average(), over16 = sorted.Count(x => x > 16.667), over33 = sorted.Count(x => x > 33.333) };
        }
    }
    [Serializable] public sealed class Result
    {
        public string name;
        public int ground, airborne, aquatic, visitors, staff, finalActors, initialActors, invalidPositions, escapedBounds,
            movingCreatures, movementSamples, routePending, navSurfaces, edits, gen0Collections, leakedActors, leakedNavTypes;
        public double coldWorstMs, meanAllocatedBytes, maxAllocatedBytes;
        public long managedBefore, managedAfter, managedRetainedAfterCleanup;
        public Timing total, creature, visitor, personnel;
        public List<Marker> markers = new List<Marker>();
    }
    [Serializable] public sealed class Marker { public string name; public bool valid; public double totalMs, maximumFrameMs; }
    [Serializable] public sealed class Report
    {
        public string status, tag, unity, cpu;
        public string scope = "Real Play-mode CPU simulation with native world-space routes, avoidance and grid visitors/staff; procedural models, rendered frames between batches, 180 warm-up + 600 measured 1/30-s ticks per workload. Needs, threat and damage held to retain populations; normal decisions/movement/avoidance remain active. Unity Random seeded; per-person appearance/offset seeds remain stochastic. Excludes GPU, full UI, imported art, autosave and terrain rendering; not an FPS claim. Per-thread allocation values are unavailable when allocationCounterAvailable is false.";
        public bool allocationCounterAvailable;
        public List<Result> workloads = new List<Result>();
    }
    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    private static void Set(object owner, string name, object value)
    { var field = owner.GetType().GetField(name, Hidden); if (field != null) field.SetValue(owner, value); else owner.GetType().GetProperty(name, Hidden).SetValue(owner, value); }
    private static double Ms(long begin) => (Stopwatch.GetTimestamp() - begin) * (1000d / Stopwatch.Frequency);
    static NavigationStressValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("NavigationStressValidation.running", false)) return;
            SessionState.SetBool("NavigationStressValidation.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 600) throw new Exception("Stress run timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; Write("PASS"); EditorApplication.Exit(0);
            } catch (Exception error) { steps = null; Write("FAIL: " + error); EditorApplication.Exit(1); }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        string tag = Environment.GetEnvironmentVariable("MYTHOLOGICUM_NAV_STRESS_TAG") ?? "Before";
        if (tag.Any(c => !char.IsLetterOrDigit(c) && c != '-')) throw new Exception("Invalid report tag");
        SessionState.SetBool("NavigationStressValidation.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static void Write(string status)
    {
        if (report != null && output != null)
        { report.status = status; Directory.CreateDirectory(Path.GetDirectoryName(output)); File.WriteAllText(output, JsonUtility.ToJson(report, true)); }
        File.WriteAllText("NavigationStressResults.txt", status + "\n" + output);
    }
    private sealed class Fixture : IDisposable
    {
        internal readonly SquareBuildGrid Grid;
        internal readonly FenceLayout Fences;
        internal readonly CreatureWorld Creatures;
        internal readonly VisitorWorld Visitors;
        internal readonly StaffWorld Staff;
        internal readonly List<CreatureAgent> Animals = new List<CreatureAgent>();
        private readonly List<Object> owned = new List<Object>();
        private readonly List<Vector2Int> ground = new List<Vector2Int>();
        private readonly List<Vector2Int> paths = new List<Vector2Int>();
        private readonly List<Vector2Int> water = new List<Vector2Int>();
        private readonly System.Random random = new System.Random(2471);
        private T Own<T>(T value) where T : Object { owned.Add(value); return value; }
        internal Fixture(Result request)
        {
            Random.InitState(2471);
            Grid = new SquareBuildGrid(new Vector3(10000, 0, 10000), 2, 64, 64); Fences = new FenceLayout(Grid);
            var buildings = new ParkBuildingNetwork(Grid, Fences);
            ParkBuildingRecord Place(BuildingKind kind, int x) => buildings.TryPlace(new BuildingFootprint(
                new BuildingDefinition { kind = kind, width = 1, depth = 1, staffCapacity = 1000, hireCost = 0 }, new Vector2Int(x, 1), 0));
            Place(BuildingKind.ParkEntrance, 1); var lab = Place(BuildingKind.ResearchCentre, 4);
            var mercs = Place(BuildingKind.MercenaryHQ, 8); var keepers = Place(BuildingKind.ZookeeperHut, 12);
            Place(BuildingKind.Kiosk, 16); Place(BuildingKind.RestArea, 20);
            for (int z = 40; z < 60; z++) for (int x = 40; x < 60; x++) water.Add(new Vector2Int(x, z));
            if (!Grid.Habitat.TryApplyTankWaterSurfaces(water.Select(c => new WaterSurfaceEdit(c, true, 0)).ToArray(), out _, -8)) throw new Exception("Cannot prepare aquarium");
            foreach (var cell in water) foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                if (water.Contains(cell + d)) continue;
                var next = cell + d; var edge = cell.x == next.x ? new FenceEdge(new Vector2Int(cell.x, Math.Max(cell.y, next.y)), true)
                    : new FenceEdge(new Vector2Int(Math.Max(cell.x, next.x), cell.y), false);
                if (!Fences.HasFence(edge)) Fences.TryAdd(edge, FenceKind.Aquarium);
            }
            for (int z = 0; z < 38; z++) for (int x = 0; x < 64; x++)
                if ((z % 4 == 0 || x % 4 == 0) && Grid.IsAvailable(new Vector2Int(x, z))) Grid.TryOccupy(new Vector2Int(x, z), BuildCellContent.Path);
            buildings.Refresh();
            for (int z = 0; z < 64; z++) for (int x = 0; x < 64; x++)
            {
                var cell = new Vector2Int(x, z);
                if (buildings.IsPathConnected(cell)) paths.Add(cell);
                else if (Grid.IsAvailable(cell) && !Grid.Habitat.IsWater(cell)) ground.Add(cell);
            }
            Shuffle(paths); Shuffle(ground); Shuffle(water);
            CreatureDefinition Profile(string id)
            {
                var p = Own(Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/" + id))); p.name = id; p.visualPrefab = null;
                p.needsFood = false; p.Thirst.needsWater = false; p.energyDrainPerSecond = p.hungerPerSecond = 0;
                p.damage = 0; p.diet = CreatureDiet.None; p.minimumSpace = 0; p.minimumCompanions = 0; p.maximumCompanions = -1;
                p.threat = 1000;
                p.randomEscapeChance = p.hungryEscapeChance = p.agitatedEscapeChance = p.crowdedEscapeChance = 0;
                p.Flight.buildsNest = p.Flight.lightningAttack = false;
                return p;
            }
            var goat = Profile("Goat"); var bird = Profile("Thunderbird"); var fish = Profile("FishSchool"); var whale = Profile("Illhveli");
            var settings = Own(ScriptableObject.CreateInstance<CreatureSimulationDefinition>());
            settings.populationLimit = request.ground + request.airborne + request.aquatic + request.visitors + request.staff; settings.placementSpacingTiles = 0;
            var material = Own(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            Creatures = new CreatureWorld(Grid, Fences, buildings, null, material, new[] { goat, bird, fish, whale }, null, settings);
            void Spawn(CreatureDefinition profile, Vector2Int cell)
            { if (!Creatures.TrySpawn(profile, cell)) throw new Exception("Cannot spawn " + profile.name); Animals.Add(Creatures.Agents.Last()); }
            for (int i = 0; i < request.ground; i++) Spawn(goat, ground[i]);
            for (int i = 0; i < request.airborne; i++) Spawn(bird, ground[i + request.ground]);
            for (int i = 0; i < request.aquatic; i++) Spawn(i % 16 == 0 ? whale : fish, water[i]);
            var visitor = Own(ScriptableObject.CreateInstance<VisitorDefinition>()); visitor.maximumVisitors = request.visitors; visitor.people = null;
            visitor.spawnInterval = 100000; visitor.hungerPerSecond = visitor.energyDrainPerSecond = 0;
            visitor.threat = 1000; visitor.mood.initialSatisfaction = 100;
            visitor.minimumStaySeconds = visitor.maximumStaySeconds = visitor.mood.patienceSeconds = 100000;
            var economy = new ParkEconomy(10000000); economy.UnlimitedFunds = true;
            Visitors = new VisitorWorld(Grid, Fences, buildings, Creatures, visitor, economy);
            var restore = typeof(VisitorWorld).GetMethod("RestoreGuestWithType", Hidden);
            for (int i = 0; i < request.visitors; i++)
                if (restore.Invoke(Visitors, new object[] { paths[i % paths.Count], (VisitorType)(1 + i % 4) }) == null) throw new Exception("Visitor population capped");
            var staff = Own(ScriptableObject.CreateInstance<StaffDefinition>()); staff.mercenaryDamage = 0; staff.researchPerSecond = 0;
            staff.civilianThreat = staff.mercenaryStrength = 1000;
            Staff = new StaffWorld(Grid, Fences, buildings, Creatures, economy, null, new[] { goat, bird, fish, whale }, staff);
            var hire = typeof(StaffWorld).GetMethod("RestoreEmployee", Hidden); var homes = new[] { lab, mercs, keepers };
            for (int i = 0; i < request.staff; i++)
                if (hire.Invoke(Staff, new object[] { homes[i % 3], paths[(i + request.visitors) % paths.Count], MercenaryType.Rifleman }) == null) throw new Exception("Staff population capped");
            foreach (var worker in Staff.Staff) Set(worker, "ShotTimer", 100000f);
            foreach (var actor in Creatures.Agents) foreach (var renderer in actor.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            Physics.SyncTransforms();
        }
        private void Shuffle<T>(List<T> list) { for (int i = list.Count - 1; i > 0; i--) { int j = random.Next(i + 1); var value = list[i]; list[i] = list[j]; list[j] = value; } }
        internal void Edit(int edit)
        {
            // Repeat physical revision changes at a distant boundary without trapping/removing agents.
            var edge = new FenceEdge(new Vector2Int(2 + edit % 20, 62), true);
            if (Fences.HasFence(edge)) Fences.TryRemove(edge); else Fences.TryAdd(edge, FenceKind.Spiked);
        }
        public void Dispose() { Staff?.Dispose(); Visitors?.Dispose(); Creatures?.Dispose(); foreach (var item in owned) Object.Destroy(item); }
    }
    private static IEnumerator Run()
    {
        string tag = Environment.GetEnvironmentVariable("MYTHOLOGICUM_NAV_STRESS_TAG") ?? "Before";
        output = Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "NavigationStress", tag + ".json");
        long start = GC.GetAllocatedBytesForCurrentThread(); var probe = new byte[8192];
        bool allocations = GC.GetAllocatedBytesForCurrentThread() - start >= probe.Length; GC.KeepAlive(probe);
        report = new Report { tag = tag, unity = Application.unityVersion, cpu = SystemInfo.processorType, allocationCounterAvailable = allocations };
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        foreach (var result in new[] {
            new Result {name="Small",ground=30,visitors=50,staff=6},
            new Result {name="Busy",ground=120,visitors=180,staff=18},
            new Result {name="Crowded",ground=240,visitors=480,staff=30},
            new Result {name="FlightWaterEdits",ground=32,airborne=48,aquatic=64,visitors=160,staff=12} })
        {
            int actorsBefore = Object.FindObjectsByType<CreatureAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            int navTypesBefore = UnityEngine.AI.NavMesh.GetSettingsCount();
            var total = new List<double>(Measured); var creatures = new List<double>(Measured);
            var visitors = new List<double>(Measured); var staff = new List<double>(Measured);
            using (var fixture = new Fixture(result))
            {
                var names = new[] { "Mythologicum.CreatureRouteSearch", "Mythologicum.CreatureRegionSearch", "Mythologicum.CreatureNeeds", "Mythologicum.VisitorDecision", "Mythologicum.ExhibitRecount" };
                var recorders = Environment.GetEnvironmentVariable("MYTHOLOGICUM_NAV_MARKERS") == "1"
                    ? names.Select(name => ProfilerRecorder.StartNew(ProfilerCategory.Scripts, name, 1)).ToArray() : Array.Empty<ProfilerRecorder>();
                if (recorders.Length > 0) foreach (var name in names) result.markers.Add(new Marker { name = name });
                result.initialActors = fixture.Creatures.Agents.Count;
                int gen0 = 0; long allocated = 0;
                for (int tick = 0; tick < Warmup + Measured; tick++)
                {
                    if (tick == Warmup) { gen0 = GC.CollectionCount(0); result.managedBefore = Profiler.GetMonoUsedSizeLong(); }
                    if (result.name == "FlightWaterEdits" && tick >= Warmup && (tick - Warmup) % 40 == 0) fixture.Edit(result.edits++);
                    long bytes = GC.GetAllocatedBytesForCurrentThread(), t = Stopwatch.GetTimestamp(), part = t;
                    fixture.Creatures.Tick(Step); double creature = Ms(part); part = Stopwatch.GetTimestamp();
                    fixture.Staff.Tick(Step); double personnel = Ms(part); part = Stopwatch.GetTimestamp();
                    fixture.Visitors.Tick(Step); double visitor = Ms(part), all = Ms(t);
                    long amount = GC.GetAllocatedBytesForCurrentThread() - bytes;
                    if (tick < Warmup) result.coldWorstMs = Math.Max(result.coldWorstMs, all);
                    else { total.Add(all); creatures.Add(creature); visitors.Add(visitor); staff.Add(personnel); allocated += amount; result.maxAllocatedBytes = Math.Max(result.maxAllocatedBytes, amount); }
                    if (tick % 20 == 0)
                    {
                        foreach (var actor in fixture.Creatures.Agents)
                        {
                            var p = actor.transform.position;
                            if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || float.IsInfinity(p.x) || float.IsInfinity(p.y) || float.IsInfinity(p.z)) result.invalidPositions++;
                            if (!fixture.Grid.Contains(fixture.Grid.WorldToCell(p))) result.escapedBounds++;
                        }
                        foreach (var actor in fixture.Animals) { result.movementSamples++; if (actor.Motion.Speed > .1f) result.movingCreatures++; }
                    }
                    if ((tick + 1) % 4 == 0)
                    {
                        yield return null;
                        if (tick >= Warmup) for (int i = 0; i < recorders.Length; i++)
                        {
                            var marker = result.markers[i]; marker.valid = recorders[i].Valid;
                            if (!marker.valid) continue;
                            double ms = recorders[i].LastValue * .000001;
                            marker.totalMs += ms; marker.maximumFrameMs = Math.Max(marker.maximumFrameMs, ms);
                        }
                    }
                }
                result.finalActors = fixture.Creatures.Agents.Count; result.gen0Collections = GC.CollectionCount(0) - gen0;
                result.managedAfter = Profiler.GetMonoUsedSizeLong(); result.meanAllocatedBytes = allocated / (double)Measured;
                result.routePending = fixture.Animals.Count(a => a.Motion.Result == CreaturePathResult.Pending);
                var navigator = Field<object>(fixture.Creatures, "movementNavigation");
                result.navSurfaces = (int)navigator.GetType().GetProperty("SurfaceCount", Hidden).GetValue(navigator);
                result.total = Timing.From(total); result.creature = Timing.From(creatures); result.visitor = Timing.From(visitors); result.personnel = Timing.From(staff);
                foreach (var recorder in recorders) recorder.Dispose();
                report.workloads.Add(result); Write("RUNNING");
                if (result.invalidPositions > 0 || result.escapedBounds > 0 || result.finalActors != result.initialActors
                    || result.movingCreatures == 0 || result.navSurfaces > 4) throw new Exception("Invalid stress workload: " + result.name);
            }
            yield return null;
            result.leakedActors = Object.FindObjectsByType<CreatureAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length - actorsBefore;
            result.leakedNavTypes = UnityEngine.AI.NavMesh.GetSettingsCount() - navTypesBefore;
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            result.managedRetainedAfterCleanup = Profiler.GetMonoUsedSizeLong(); Write("RUNNING");
            if (result.leakedActors != 0 || result.leakedNavTypes != 0) throw new Exception("Stress cleanup leaked actors/navigation types: " + result.name);
        }
    }
}
