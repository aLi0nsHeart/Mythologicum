using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Stopwatch = System.Diagnostics.Stopwatch;

// Copy to Assets/Editor in a disposable LocalCache project and run with
// -batchmode -executeMethod TerrainBrushPerformanceValidation.Start without -quit.
[InitializeOnLoad]
public static class TerrainBrushPerformanceValidation
{
    const string Running = "TerrainBrushPerformanceValidation.running";
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static string Report => Path.Combine(Directory.GetCurrentDirectory(), "TerrainBrushResults.txt");
    static IEnumerator steps;
    static double began;
    static BuildModeController park;
    static T Field<T>(string name) => (T)typeof(BuildModeController).GetField(name, Hidden).GetValue(park);
    static TerrainBrushPerformanceValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false);
            began = EditorApplication.timeSinceStartup;
            steps = Run();
        };
        EditorApplication.update += Tick;
    }

    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/")) throw new Exception("Use a disposable project.");
        PlayerSettings.companyName = "MythologicumValidation";
        PlayerSettings.productName = "TerrainBrushValidation";
        File.WriteAllText(Report, "Terrain editing CPU time, milliseconds per brush application, excluding frame rendering.\n");
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 240) throw new Exception("Park load failed or timed out.");
            if (steps.MoveNext()) return;
            steps = null;
            File.AppendAllText(Report, "PASS\n");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            steps = null;
            File.AppendAllText(Report, "FAIL " + e);
            EditorApplication.Exit(1);
        }
    }

    static IEnumerator Run()
    {
        while (SceneTransition.IsLoading || UnityEngine.Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        UnityEngine.Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions {
            width = 72, depth = 72, seed = 891144, cityPark = true, relief = 0, forestDensity = .85f, featureSize = 28
        });
        while (SceneTransition.IsLoading || UnityEngine.Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = UnityEngine.Object.FindFirstObjectByType<BuildModeController>();
        park.enabled = park.GetComponent<IsometricCameraController>().enabled = false;
        Time.timeScale = 0;
        var grid = Field<SquareBuildGrid>("grid");
        var surface = Field<ParkTerrainSurface>("terrainSurface");
        var biomes = Field<HabitatTerrainSurface>("habitatSurface");
        var lines = Field<GameObject>("gridObject");
        var vegetation = Field<GroundVegetation>("groundVegetation");
        var refresh = (Action)Delegate.CreateDelegate(typeof(Action), park, typeof(BuildModeController).GetMethod("RefreshTerrainAttachments", Hidden));
        var editable = (Predicate<Vector2Int>)Delegate.CreateDelegate(typeof(Predicate<Vector2Int>), park, typeof(BuildModeController).GetMethod("HabitatGroundEditable", Hidden));
        refresh();
        vegetation.Refresh();
        var timer = new Stopwatch();
        const int Samples = 12;
        foreach (bool paint in new[] { false, true })
        {
            var edits = new double[Samples];
            var attachments = new double[Samples];
            var cover = new double[Samples];
            var total = new double[Samples];
            for (int i = -2; i < Samples; i++)
            {
                var point = i % 4 < 2 ? new Vector2(24, 24) : new Vector2(32, 32);
                bool up = i % 2 == 0;
                timer.Restart();
                bool changed = paint
                    ? grid.Habitat.PaintBiome(point, 2, up ? HabitatBiome.Thicket : HabitatBiome.Dirt, editable, out string error)
                    : grid.Terrain.TryEdit(grid, point, 2, .15f, up ? TerrainBrushMode.Raise : TerrainBrushMode.Lower, 0, out error);
                double editMs = timer.Elapsed.TotalMilliseconds;
                if (!changed) throw new Exception("Brush did not change ground: " + error);
                refresh();
                double attachmentMs = timer.Elapsed.TotalMilliseconds;
                vegetation.Refresh();
                timer.Stop();
                if (i >= 0)
                {
                    total[i] = timer.Elapsed.TotalMilliseconds;
                    edits[i] = editMs;
                    attachments[i] = attachmentMs - editMs;
                    cover[i] = total[i] - attachmentMs;
                }
                var sample = grid.CellCenter(new Vector2Int((int)point.x - 1, (int)point.y - 1));
                if (!surface.Raycast(new Ray(sample + Vector3.up * 40, Vector3.down), out var hit, 100)
                    || Mathf.Abs(hit.point.y - grid.GroundHeight(sample)) > .002f) throw new Exception("Collider height mismatch at " + point);
                yield return null;
            }
            Array.Sort(total);
            File.AppendAllText(Report, $"{(paint ? "Paint" : "Sculpt")} {Samples} edits, mean {total.Average():F2}, median {(total[5] + total[6]) / 2:F2}, max {total.Last():F2}. Mean edit {edits.Average():F2}, attachments {attachments.Average():F2}, cover {cover.Average():F2}.\n");
        }

        // Check a four-chunk junction independently of the timed loop.
        var layers = new[] { surface.Root, biomes.Root, lines };
        Mesh[] Meshes(GameObject root) => root.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToArray();
        var before = layers.Select(Meshes).ToArray();
        void Raise(int at)
        {
            if (!grid.Terrain.TryEdit(grid, new Vector2(at, at), .5f, .17f, TerrainBrushMode.Raise, 0, out var error))
                throw new Exception(error);
        }
        Raise(32);
        refresh(); vegetation.Refresh();
        for (int i = 0; i < layers.Length; i++)
        {
            int replaced = Meshes(layers[i]).Where((mesh, n) => mesh != before[i][n]).Count();
            if (replaced != 4) throw new Exception(layers[i].name + " refreshed " + replaced + " chunks at a four-way seam.");
        }
        foreach (int x in new[] { 31, 32 }) foreach (int z in new[] { 31, 32 })
        {
            var sample = grid.CellCenter(new Vector2Int(x, z));
            if (!surface.Raycast(new Ray(sample + Vector3.up * 40, Vector3.down), out var hit, 100)
                || Mathf.Abs(hit.point.y - sample.y) > .002f) throw new Exception("Stale collider next to a shared node.");
        }
        // A deferred reader that missed a revision must pick up both edits.
        Raise(21); Raise(53);
        refresh(); vegetation.Refresh();
        foreach (var filter in biomes.Root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!filter.name.StartsWith("Blended biomes")) continue;
            foreach (var p in filter.sharedMesh.vertices)
                if (Mathf.Abs(p.y - .012f - grid.GroundHeight(p)) > .002f) throw new Exception("Stale biome surface at " + p);
        }
        foreach (var filter in lines.GetComponentsInChildren<MeshFilter>(true))
            foreach (var p in filter.sharedMesh.vertices)
                if (Mathf.Abs(p.y + grid.Origin.y - grid.GroundHeight(grid.Origin + p)) > .002f) throw new Exception("Stale build grid.");
        var plants = (System.Collections.Generic.Dictionary<Vector2Int, GameObject>)typeof(GroundVegetation)
            .GetField("cells", Hidden).GetValue(vegetation);
        foreach (var pair in plants)
            if (Vector3.Distance(pair.Value.transform.position, grid.CellCenter(pair.Key)) > .002f) throw new Exception("Stale vegetation at " + pair.Key);
        File.AppendAllText(Report, "Verified colliders, chunk reuse, grid, biome surfaces and vegetation across seams and deferred edits.\n");
        VerifyStroke(grid, refresh);
    }

    static void VerifyStroke(SquareBuildGrid grid, Action refresh)
    {
        var type = typeof(BuildModeController);
        type.GetMethod("SelectTerrainBrush", Hidden).Invoke(park, new object[] { TerrainBrushMode.Raise });
        var apply = (Action<Mouse, Vector3>)Delegate.CreateDelegate(typeof(Action<Mouse, Vector3>), park, type.GetMethod("ApplyTerrainBrush", Hidden));
        var update = typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic,
            null, new[] { typeof(InputUpdateType) }, null);
        var previous = InputSystem.settings;
        var settings = UnityEngine.Object.Instantiate(previous);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        var mouse = InputSystem.AddDevice<Mouse>();
        try
        {
            void Stroke(bool down, int x)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, down));
                update.Invoke(null, new object[] { InputUpdateType.Dynamic });
                apply(mouse, grid.NodePosition(new Vector2Int(x, 38)));
                refresh();
            }
            int count = park.UndoCount;
            var original = grid.Terrain.Capture().heights;
            Stroke(false, 37);
            Stroke(true, 37);
            type.GetField("terrainBudget", Hidden).SetValue(park, .06f);
            Stroke(true, 38);
            Stroke(false, 38);
            if (park.UndoCount != count + 1 || grid.Terrain.Node(37, 38) <= original[38 * (grid.Width + 1) + 37]
                || grid.Terrain.Node(38, 38) <= original[38 * (grid.Width + 1) + 38]) throw new Exception("Sculpt drag did not update both points in one action.");
            if (!park.UndoLastConstruction() || !original.SequenceEqual(grid.Terrain.Capture().heights))
                throw new Exception("Undo failed to restore the full brush stroke. " + park.UndoMessage);
            File.AppendAllText(Report, "Verified a two-point mouse stroke and one-step undo.\n");
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.settings = previous;
            UnityEngine.Object.DestroyImmediate(settings);
        }
    }
}
