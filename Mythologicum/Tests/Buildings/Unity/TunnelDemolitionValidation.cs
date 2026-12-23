using System;
using System.Collections;
using System.Linq;
using System.IO;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class TunnelDemolitionValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static Mouse mouse;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "TunnelDemolitionResults.txt");
    private static readonly MethodInfo UpdateInput = typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic,
        null, new[] { typeof(InputUpdateType) }, null);
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, args);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("TUNNEL DEMOLITION PASS: " + why); }
    private static Vector2Int Cell(int x, int y) => new Vector2Int(x, y);
    private static void MouseState(Vector2 pointer, bool pressed)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer, buttons = (ushort)(pressed ? 1 : 0) });
        UpdateInput.Invoke(null, new object[] { InputUpdateType.Dynamic }); mouse.MakeCurrent();
    }
    static TunnelDemolitionValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("TunnelDemolition.running", false)) return;
            SessionState.SetBool("TunnelDemolition.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 240) throw new Exception("Tunnel demolition validation timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " native demolition selection, input, occupancy, routing and persistence assertions."); EditorApplication.Exit(0);
            } catch (Exception error) { steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Debug.LogException(error); EditorApplication.Exit(1); }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "TunnelDemolitionValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool("TunnelDemolition.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions {
            width = 50, depth = 50, relief = 0, forestDensity = 0, featureSize = 28, seed = 8356 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        park.GetComponent<IsometricCameraController>().enabled = false;
        foreach (var name in new[] { "Enrichment trees", "Natural rocks" })
        { var group = GameObject.Find(name); if (group != null) foreach (var old in group.GetComponentsInChildren<DemolitionTarget>()) old.Demolish(); }
        GameObject.Find("Prototype Landmarks")?.SetActive(false); yield return null;
        var grid = Field<SquareBuildGrid>(park, "grid"); var fences = Field<FenceConstruction>(park, "fences");
        var paths = Field<PathConstruction>(park, "paths");
        for (int x = 16; x < 32; x++)
        { Check(fences.TryPlace(new FenceEdge(Cell(x, 12), true), FenceKind.Aquarium), "Place south wall"); Check(fences.TryPlace(new FenceEdge(Cell(x, 28), true), FenceKind.Aquarium), "Place north wall"); }
        for (int y = 12; y < 28; y++)
        { Check(fences.TryPlace(new FenceEdge(Cell(16, y), false), FenceKind.Aquarium), "Place west wall"); Check(fences.TryPlace(new FenceEdge(Cell(32, y), false), FenceKind.Aquarium), "Place east wall"); }
        Call(park, "RefreshSpecialEnclosures"); Call(park, "RefreshTerrainAttachments"); Physics.SyncTransforms();
        var first = new FenceEdge(Cell(16, 20), false); var second = new FenceEdge(Cell(32, 20), false);
        Check(paths.TryPlace(Cell(15, 20)) && paths.TryPlace(Cell(32, 20)), "Place both bank approaches");
        var plan = grid.Tunnels.Plan(first, second); Check(plan != null && paths.TryPlaceTunnel(plan), "Place an actual underwater tunnel");
        var record = grid.Tunnels.Records.Single(); var target = GameObject.Find("Underwater tunnel").GetComponent<DemolitionTarget>();
        Check(target.GetComponent<Collider>() == null && target.GetComponentsInChildren<Collider>().Any(c => c.enabled),
            "Reproduce a tunnel with child colliders and no root collider");
        Check(target.TryGetBounds(out var bounds) && target.GetComponentsInChildren<Collider>().Where(c => c.enabled)
            .All(c => bounds.Contains(c.bounds.min) && bounds.Contains(c.bounds.max)), "Selection bounds include all tunnel segment colliders");
        var navigation = new VisitorNavigation(grid, fences.Layout, Field<CreatureWorld>(park, "creatureWorld").IsClear);
        Check(navigation.FindPath(Cell(15, 20), Cell(32, 20)).Count > 0, "Visitor route crosses the tunnel before demolition");
        var camera = park.GetComponent<Camera>(); camera.transform.SetPositionAndRotation(bounds.center + Vector3.up * 25, Quaternion.Euler(90, 0, 0));
        var point = grid.CellCenter(record.cells[record.cells.Count / 2]) + Vector3.up * record.height;
        Vector2 pointer = camera.WorldToScreenPoint(point);
        var oldInputSettings = InputSystem.settings; var inputSettings = Object.Instantiate(oldInputSettings);
        inputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        inputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = inputSettings; Application.runInBackground = true;
        mouse = InputSystem.AddDevice<Mouse>("Tunnel demolition test mouse");
        MouseState(pointer, false); Physics.SyncTransforms();
        Check((DemolitionTarget)Call(park, "TargetAt", pointer) == target, "Real pointer ray selects the underwater tunnel");
        Call(park, "ApplyDemolition", mouse, pointer);
        var preview = Field<GameObject>(park, "preview");
        Check(preview.activeSelf && Vector3.Distance(preview.transform.position, bounds.center) < .001f,
            "Hovering the tunnel draws the demolition preview without an exception");
        var guard = paths.CanRemoveTunnel; paths.CanRemoveTunnel = tunnel => false;
        MouseState(pointer, true); Call(park, "ApplyDemolition", mouse, pointer);
        Check(grid.Tunnels.Contains(record.cells[0]) && !target.CanDemolish, "In-use tunnel safeguard still blocks demolition");
        MouseState(pointer, false); paths.CanRemoveTunnel = guard;
        // Give the Input System a new game frame between the blocked click and the next press.
        yield return null;
        Call(park, "BeginConstructionAction", "aquarium.tunnel.place"); Check(paths.TryPlace(Cell(5, 5)), "Place a regular path for the undo journal"); Call(park, "CommitConstructionAction", 0f);
        Check(park.UndoCount > 0, "Construction journal exists before demolition");
        var normal = GameObject.Find("Path [5, 5]").GetComponent<DemolitionTarget>();
        Check(normal.TryGetBounds(out var normalBounds) && normalBounds == normal.GetComponent<Collider>().bounds,
            "Regular construction keeps its authored root selection bounds");
        int revision = grid.Revision;
        MouseState(pointer, true); Check(mouse.leftButton.wasPressedThisFrame, "Send a real demolition click");
        Call(park, "ApplyDemolition", mouse, pointer);
        Check(grid.Tunnels.Records.Count == 0 && record.cells.All(c => !grid.Tunnels.Contains(c) && grid.ContentAt(c) == BuildCellContent.Empty),
            "Clicking removes the whole tunnel and every occupied path cell");
        Check(grid.Revision > revision && navigation.FindPath(Cell(15, 20), Cell(32, 20)).Count == 0,
            "Demolition invalidates navigation and removes the crossing route");
        Check(record.cells.All(c => grid.Habitat.HasTankFloor(c) && grid.Habitat.IsWater(c)) && fences.Layout.HasFence(first) && fences.Layout.HasFence(second),
            "Tank water, floor and glass fence remain intact");
        Check(!target.Demolish() && !target.TryGetBounds(out _), "Already-removed targets cannot be demolished or highlighted twice");
        Check(park.UndoCount == 0, "Demolition clears the placement journal consistently with other objects");
        Check(park.CapturePark().aquariumTunnels.Count == 0, "Saves no longer contain the demolished tunnel");
        yield return null; Check(target == null, "The complete tunnel visual is destroyed after the frame");
        MouseState(pointer, false); Call(park, "ApplyDemolition", mouse, pointer); Check(!preview.activeSelf, "Empty ground has no stale demolition highlight");
        var empty = new GameObject("Collider-free demolition target").AddComponent<DemolitionTarget>(); empty.Initialize(() => { });
        Check(!empty.TryGetBounds(out _), "Collider-free targets safely report no highlight bounds"); Object.Destroy(empty.gameObject);
        InputSystem.RemoveDevice(mouse);
        InputSystem.settings = oldInputSettings; Object.Destroy(inputSettings);
    }
}
