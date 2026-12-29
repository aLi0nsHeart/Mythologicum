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

/// <summary>Run in an isolated LocalCache project with -executeMethod CliffTrial.Start.</summary>
[InitializeOnLoad]
public static class CliffTrial
{
    private const BindingFlags Hidden = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const string Running = "CliffTrial.running";
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "CliffTrialResults.txt");
    private static MethodInfo Goal => typeof(CreatureWorld).GetMethod("SetGoal", Hidden, null,
        new[] { typeof(CreatureAgent), typeof(Vector3), typeof(bool) }, null);
    private static void Set(object target, string field, object value)
    { var info = target.GetType().GetField(field, Hidden); if (info != null) info.SetValue(target, value); else target.GetType().GetProperty(field, Hidden).SetValue(target, value); }
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("CLIFF PASS " + why); }
    private static void Advance(CreatureWorld world, CreatureAgent actor)
    { Set(actor, "DecisionTimer", 100000f); world.Tick(.05f); }

    // UV and normal seams split vertices. Every directed geometric edge must
    // still have a reverse edge, including the end caps and the buried underside.
    private static bool Closed(Mesh mesh)
    {
        var points = mesh.vertices;
        var triangles = mesh.triangles;
        var balance = new Dictionary<(Vector3,Vector3), int>();
        for (int i = 0; i < triangles.Length; i += 3)
        for (int j = 0; j < 3; j++)
        {
            var a = points[triangles[i+j]];
            var b = points[triangles[i+(j+1)%3]];
            balance.TryGetValue((a,b), out int count);
            balance[(a,b)] = count + 1;
            balance.TryGetValue((b,a), out count);
            balance[(b,a)] = count - 1;
        }
        return triangles.Length > 0 && balance.Values.All(count => count == 0);
    }

    private static bool CornersMeet(Mesh[] chunks, Vector3 node)
    {
        var sides = new Dictionary<Vector3Int, int>();
        foreach (var mesh in chunks)
        {
            var seam = mesh.vertices.Where(p => p.y > .05f && p.y < 3.95f &&
                (Mathf.Abs(p.x - node.x) < .001f || Mathf.Abs(p.z - node.z) < .001f));
            foreach (var key in seam.Select(p => Vector3Int.RoundToInt((p - node) * 1000)).Distinct())
            {
                sides.TryGetValue(key, out int count);
                sides[key] = count + 1;
            }
        }
        return chunks.Length == 4 && sides.Count >= 32 && sides.Values.All(count => count == 2);
    }
    static CliffTrial()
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
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " cliff checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error);
                Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "WorldNavigationValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        const int size = 18;
        var origin = new Vector3(1000, 0, -1000);
        var terrain = new GridHeightField(size, size, 2);
        var grid = new SquareBuildGrid(origin, 2, size, size, terrain);
        var fences = new FenceLayout(grid);
        var art = Resources.Load<TerrainArtDefinition>("Terrain/TerrainArt");
        Check(art.cliffTiles.Length == 3 && art.diagonalCliff && art.convexCliff && art.concaveCliff
            && art.cliffFace && art.cliffFace.mainTexture, "cliff assets");
        var surface = new HabitatTerrainSurface(grid, art);
        var sim = Object.Instantiate(CreatureSimulationDefinition.Current);
        sim.navigationRebuildDelay = .02f;
        var goat = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Goat"));
        goat.bodyScale = new Vector3(.3f, .4f, .3f);
        var climber = Object.Instantiate(goat);
        climber.name = "Climber";
        climber.canClimbWoodenFences = true;
        var bird = Resources.Load<CreatureDefinition>("Creatures/Gargoyle");
        var pegasus = Resources.Load<CreatureDefinition>("Creatures/Pegasus");
        var world = new CreatureWorld(grid, fences, new ParkBuildingNetwork(grid, fences), null,
            art.grass, new[] { goat, climber, bird, pegasus }, simulationSettings: sim);
        try
        {
            var empty = terrain.Capture();
            bool Rocks() => surface.Root.GetComponentsInChildren<MeshRenderer>().Any(r => r.sharedMaterial == art.cliffFace);
            Mesh[] Faces() => surface.Root.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial == art.cliffFace)
                .Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray();
            Check(terrain.TryEdit(grid, new Vector2(6, 6), 1, 5, TerrainBrushMode.Raise, 0, out _), "raise past slope limit");
            surface.Refresh();
            Check(terrain.HasCliffs && Rocks(), "brush creates rocks");
            var map = (Texture2D)surface.Root.GetComponentInChildren<MeshRenderer>().sharedMaterial.GetTexture("_BiomeMap");
            Check(map.GetPixel(6, 6).g > .9f, "brush exposes stone below rock faces");
            var raised = terrain.Capture();
            terrain.Restore(empty);
            surface.Refresh();
            Check(!terrain.HasCliffs && !Rocks(), "restoring level terrain removes rocks");
            terrain.Restore(raised);
            surface.Refresh();
            Check(terrain.HasCliffs && Rocks(), "saved elevations rebuild cliffs");
            Check(terrain.TryEdit(grid, new Vector2(6, 6), 1, 5, TerrainBrushMode.Lower, 0, out _), "lower cliff with brush");
            surface.Refresh();
            Check(!terrain.HasCliffs && !Rocks(), "lowering restores walkability and removes rock");
            Check(map.GetPixel(6, 6).g < .1f, "lowering clears stone overlay");
            foreach (bool peak in new[] {true, false})
            {
                string shape = peak ? "outside" : "inside";
                var test = Enumerable.Repeat(peak ? 0f : 4f, (size + 1)*(size + 1)).ToArray();
                test[16*(size + 1)+16] = peak ? 4 : 0;
                terrain.ImportHeights(test);
                surface.Refresh();
                var pieces = Faces();
                Check(CornersMeet(pieces, grid.NodePosition(new Vector2Int(16, 16))), shape + " corners meet across chunk seams");
                Check(pieces.All(Closed), shape + " corners are sealed");
                Check(pieces.All(m => m.subMeshCount == 2 && m.GetIndexCount(1) > 0
                    && m.uv2.Any(p => p.x == 1 && p.y > .99f)), shape + " corners carry the terrain blend");
            }
            terrain.Generate(193, 19, 12);
            surface.Refresh();
            Check(terrain.HasCliffs && Rocks(), "generated relief creates rocks");
            Check(Faces().All(Closed), "generated ridges have no open mesh edges");
            var heights = new float[(size + 1) * (size + 1)];
            for (int z = 0; z <= size; z++)
            for (int x = 0; x <= 8; x++) heights[z * (size + 1) + x] = 5;
            terrain.ImportHeights(heights);
            surface.Refresh();
            Check(terrain.IsCliff(new Vector2Int(8, 8)) && Rocks(), "five metre wall");
            Check(Faces().All(Closed), "straight cliff ends are sealed at the map boundary");
            var bank = (float[])heights.Clone();
            for (int z = 0; z <= size; z++)
            for (int x = 0; x <= 8; x++)
                bank[z * (size + 1) + x] = 5 + .35f * Mathf.Sin(z * .5f) + .25f * (x - 8);
            terrain.ImportHeights(bank);
            grid.Habitat.ConfigureNaturalWater(true, 2.4f);
            surface.Refresh();
            var contact = Faces().SelectMany(mesh => mesh.vertices)
                .Where(p => Mathf.Abs(p.x - origin.x - 16) < .001f && p.y > 4).ToArray();
            Check(contact.Length > size && contact.All(p => p.y < grid.NaturalGroundHeight(p)
                && p.y > grid.NaturalGroundHeight(p) - .05f), "shoreline rim overlaps uneven ground");
            var soil = surface.Root.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.sharedMaterial.HasProperty("_BiomeMap"))
                .Select(r => r.GetComponent<MeshFilter>().sharedMesh);
            Check(soil.Any(m => m.uv2.Any(uv => uv.x < 0 && uv.y == 0)), "shoreline lighting reaches adjacent soil");
            grid.Habitat.ConfigureNaturalWater(false, 0);
            terrain.ImportHeights(heights);
            surface.Refresh();
            float Crest() => surface.Root.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.sharedMaterial == art.cliffFace).Max(r => r.bounds.max.y);
            float crest = Crest();
            var top = new Vector2Int(5, 6);
            var bottom = new Vector2Int(12, 6);
            Check(world.TrySpawn(goat, top), "spawn on plateau");
            var actor = world.Agents.Last();
            bool GoalFor(CreatureAgent who, Vector2Int cell) =>
                (bool)Goal.Invoke(world, new object[] { who, grid.CellCenter(cell), true });
            Set(actor, "Activity", CreatureActivity.Wandering);
            Check(GoalFor(actor, bottom), "request downhill route");
            for (int i = 0; i < 500 && actor.Motion.Result == CreaturePathResult.Pending; i++)
            { Advance(world, actor); yield return null; }
            Check(actor.Motion.Result == CreaturePathResult.Complete, "directed downhill route");
            bool Sees(CreatureAgent who, Vector2Int cell) =>
                ((System.Collections.Generic.HashSet<Vector2Int>)typeof(CreatureWorld).GetMethod("StrictRegion",
                    Hidden, null, new[] { typeof(CreatureAgent) }, null).Invoke(world, new object[] { who })).Contains(cell);
            Check(Sees(actor, bottom), "downhill food is accessible");
            bool falling = false;
            for (int i = 0; i < 500 && actor.Cell != bottom; i++)
            {
                Advance(world, actor);
                falling |= actor.Motion.ActivePassage?.Passage == CreaturePassage.Drop;
            }
            Check(falling && actor.Cell == bottom, "goat falls and lands on the low side");
            Check(!GoalFor(actor, top), "goat cannot climb back");
            Check(!Sees(actor, top), "uphill food is out of reach");
            Check(world.TrySpawn(climber, new Vector2Int(12, 11)), "spawn climber");
            var skilled = world.Agents.Last();
            Set(skilled, "Activity", CreatureActivity.Wandering);
            var goal = new Vector2Int(5, 11);
            Check(GoalFor(skilled, goal), "request uphill route");
            Check(Sees(skilled, goal), "climber can seek uphill food");
            bool scaling = false;
            for (int i = 0; i < 500 && skilled.Cell != goal; i++)
            {
                Advance(world, skilled);
                scaling |= skilled.Motion.ActivePassage?.Passage == CreaturePassage.ScaleCliff;
            }
            Check(scaling && skilled.Cell == goal, "climber scales cliff");
            Check(world.TrySpawn(bird, new Vector2Int(4, 15)), "spawn flier");
            var gargoyle = world.Agents.Last();
            gargoyle.Energy.Spend(100);
            for (int i = 0; i < 500 && gargoyle.Activity != CreatureActivity.Sleeping; i++) world.Tick(.05f);
            Check(gargoyle.Activity == CreatureActivity.Sleeping && gargoyle.Cell.x == 7, "Gargoyle sleeps on the rim");
            Check(world.TrySpawn(pegasus, new Vector2Int(4, 3)), "spawn Pegasus");
            var flyer = world.Agents.Last();
            var rest = typeof(CreatureWorld).GetMethod("TryCliffRest", Hidden);
            bool perched = false;
            for (int i = 0; i < 50 && !perched; i++)
                perched = (bool)rest.Invoke(world, new object[] { flyer });
            Check(perched, "Pegasus chooses a cliff perch");
            for (int i = 0; i < 500 && (flyer.Cell.x != 7 || flyer.IsAirborne); i++) Advance(world, flyer);
            Check(flyer.Cell.x == 7 && !flyer.IsAirborne, "Pegasus lands on rim");
            Check(world.TrySpawn(goat, new Vector2Int(12, 2)), "spawn beside earthworks");
            var slider = world.Agents.Last();
            for (int z = 0; z <= size; z++)
            for (int x = 0; x <= 12; x++) heights[z * (size + 1) + x] = 9;
            terrain.ImportHeights(heights);
            world.RefreshGroundPositions();
            surface.Refresh();
            Check(Crest() > crest + 3.5f, "a taller drop raises the rock crest");
            Advance(world, slider);
            Check(slider.Motion.ActivePassage?.Passage == CreaturePassage.Drop, "new face dislodges walker");
            for (int i = 0; i < 80 && slider.Motion.ActivePassage != null; i++) Advance(world, slider);
            Check(slider.Cell.x == 13 && slider.transform.position.y < 1, "walker lands below new cliff");
            for (int z = 0; z < size; z++)
                if (!fences.TryAdd(new FenceEdge(new Vector2Int(13, z), false))) throw new Exception("Test fence");
            Advance(world, skilled);
            Set(skilled, "Activity", CreatureActivity.Wandering);
            var farSide = new Vector2Int(15, 11);
            bool accepted = GoalFor(skilled, farSide);
            for (int i = 0; i < 500 && accepted && skilled.Motion.Result == CreaturePathResult.Pending; i++)
            { Advance(world, skilled); yield return null; }
            Check(!GoalFor(skilled, farSide) && skilled.Motion.Result != CreaturePathResult.Pending, "fence blocks cliff route");
            Check(!Sees(skilled, farSide), "fence separates cliff habitat");
            terrain.Restore(empty);
            var path = new Vector2Int(3, 5);
            grid.TryOccupy(path, BuildCellContent.Path);
            Check(!terrain.TryEdit(grid, new Vector2(3, 5), 1, 6, TerrainBrushMode.Raise, 0, out _)
                && !terrain.HasCliffs, "path slope protection is preserved");
        }
        finally
        {
            world.Dispose();
            surface.Dispose();
            Object.Destroy(sim);
            Object.Destroy(goat);
            Object.Destroy(climber);
        }
    }
}
