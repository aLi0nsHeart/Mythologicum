using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>Exact reference BFS/A* order and cache invalidation; disposable Unity project only.</summary>
public static class VisitorNavigationPerformanceValidation
{
    private static readonly Vector2Int[] Directions = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
    private static int checks;
    private static Vector2Int V(int x, int y) => new Vector2Int(x, y);
    private static void Check(bool good, string why) { if (!good) throw new Exception(why); checks++; }
    private static List<Vector2Int> ReferenceReachable(VisitorNavigation nav, Vector2Int start, bool ground)
    {
        var result = new List<Vector2Int>(); if (!nav.IsWalkable(start, ground)) return result;
        var seen = new HashSet<Vector2Int> { start }; var queue = new Queue<Vector2Int>(); queue.Enqueue(start);
        while (queue.Count > 0) {
            var cell = queue.Dequeue(); result.Add(cell);
            foreach (var direction in Directions) {
                var next = cell + direction; if (!nav.CanCross(cell, next, ground)) continue;
                if (seen.Add(next)) queue.Enqueue(next);
            }
        }
        return result;
    }
    private static void Compare(VisitorNavigation reference, VisitorNavigation cached, SquareBuildGrid grid, int phase)
    {
        foreach (bool ground in new[] { false, true })
        foreach (var start in new[] { V(-1, 0), V(0, 0), V(2, 2), V(3, 5), V(6, 6), V(10, 8), V(15, 11) }) {
            var expected = ReferenceReachable(reference, start, ground);
            var actual = cached.Reachable(start, ground);
            Check(actual.SequenceEqual(expected), "BFS membership and exact order, phase " + phase + " ground " + ground + " from " + start);
            // Repeat warm and interleave a different origin; retained public results must remain owned.
            cached.Reachable(V(7, 3), !ground);
            Check(actual.SequenceEqual(expected) && cached.Reachable(start, ground).SequenceEqual(expected), "owned results and mixed-mode warm searches");
            foreach (var goal in new[] { V(0, 0), V(2, 2), V(5, 6), V(10, 8), V(15, 11), V(50, 50) }) {
                var route = cached.FindPath(start, goal, ground); var old = reference.FindPath(start, goal, ground);
                Check(route.SequenceEqual(old), "exact weighted A* route and tie order, phase " + phase + " from " + start + " to " + goal);
                for (int i = 1; i < route.Count; i++) Check(reference.CanCross(route[i - 1], route[i], ground), "every cached route edge remains physically usable");
            }
        }
    }
    private static void PassageChecks(bool aquatic)
    {
        var grid = new SquareBuildGrid(Vector3.zero, 2, 16, 12); var fences = new FenceLayout(grid);
        if (aquatic) {
            var water = new List<WaterSurfaceEdit>();
            for (int y = 3; y < 9; y++) for (int x = 5; x < 11; x++) water.Add(new WaterSurfaceEdit(V(x, y), true, 0));
            Check(grid.Habitat.TryApplyTankWaterSurfaces(water, out _, -4), "prepare tank for directed tunnel checks");
        }
        for (int y = 0; y < 12; y++) for (int x = 0; x < 16; x++) if (x < 5 || x > 10 || y < 3 || y > 8) grid.TryOccupy(V(x, y), BuildCellContent.Path);
        var kind = aquatic ? FenceKind.Aquarium : FenceKind.Wooden;
        for (int y = 3; y < 9; y++) { fences.TryAdd(new FenceEdge(V(5, y), false), kind); fences.TryAdd(new FenceEdge(V(11, y), false), kind); }
        for (int x = 5; x < 11; x++) { fences.TryAdd(new FenceEdge(V(x, 3), true), kind); fences.TryAdd(new FenceEdge(V(x, 9), true), kind); }
        var reference = new VisitorNavigation(grid, fences); var cached = new VisitorNavigation(grid, fences, cacheConnections: true);
        Compare(reference, cached, grid, 20);
        var first = new FenceEdge(V(5, 5), false); var second = new FenceEdge(V(11, 5), false);
        if (aquatic) { var plan = grid.Tunnels.Plan(first, second); Check(plan != null && grid.Tunnels.Add(plan), "add underwater tunnel after warm navigation queries"); }
        else { var plan = grid.Highwalks.Plan(first, second); Check(plan != null && grid.Highwalks.Add(plan), "add elevated walkway after warm navigation queries"); }
        Compare(reference, cached, grid, 21);
        Check(cached.FindPath(V(4, 5), V(11, 5)).Any(c => aquatic ? grid.Tunnels.Contains(c) : grid.Highwalks.Contains(c)), "cached public route uses the real passage");
        grid.TryRemove(V(4, 5), BuildCellContent.Path);
        Compare(reference, cached, grid, 22);
        // Existing passengers can leave a closed passage; entrances remain closed.
        Check(cached.FindPath(V(7, 5), V(11, 5)).SequenceEqual(reference.FindPath(V(7, 5), V(11, 5))), "directed exit remains usable after closure");
        if (aquatic) Check(grid.Tunnels.Remove(grid.Tunnels.Records.Single()), "remove tunnel and invalidate warm geometry");
        else Check(grid.Highwalks.Remove(grid.Highwalks.Records.Single()), "remove highwalk and invalidate warm geometry");
        Compare(reference, cached, grid, 23);
    }
    public static void Run()
    {
        try {
            if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable validation project required");
            EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
            checks = 0;
            var terrain = new GridHeightField(16, 12, 2);
            var grid = new SquareBuildGrid(Vector3.zero, 2, 16, 12, terrain); var fences = new FenceLayout(grid);
            var blocked = new HashSet<Vector2Int>(); Predicate<Vector2Int> clear = cell => !blocked.Contains(cell);
            var reference = new VisitorNavigation(grid, fences, clear); var cached = new VisitorNavigation(grid, fences, clear, cacheConnections: true);
            for (int y = 0; y < 12; y++) for (int x = 0; x < 16; x++) grid.TryOccupy(V(x, y), BuildCellContent.Path);
            Compare(reference, cached, grid, 0);
            // Dynamic predicate remains uncached for ordinary public callers.
            blocked.Add(V(2, 2)); Check(reference.Reachable(V(2, 2)).Count == 0, "default constructor preserves mutable-clearance semantics");
            grid.NotifyPhysicalChange(); Compare(reference, cached, grid, 1);
            blocked.Clear(); grid.NotifyPhysicalChange();
            for (int y = 0; y < 12; y++) fences.TryAdd(new FenceEdge(V(8, y), false), FenceKind.Spiked);
            Compare(reference, cached, grid, 2);
            Check(fences.TrySetGate(new FenceEdge(V(8, 5), false)), "open staff gate in the partition"); Compare(reference, cached, grid, 3);
            Check(fences.TryRemove(new FenceEdge(V(8, 8), false)), "demolish one partition segment"); Compare(reference, cached, grid, 4);
            for (int y = 0; y < 12; y++) grid.SetPathKind(V(6, y), PathKind.StaffOnly);
            Compare(reference, cached, grid, 5);
            grid.TryRemove(V(2, 2), BuildCellContent.Path); grid.TryOccupy(V(2, 2), BuildCellContent.Building);
            grid.TryRemove(V(10, 8), BuildCellContent.Path);
            Compare(reference, cached, grid, 6);
            var water = new[] { new WaterSurfaceEdit(V(3, 5), true, 0), new WaterSurfaceEdit(V(3, 6), true, 0) };
            foreach (var edit in water) grid.TryRemove(edit.Cell, BuildCellContent.Path);
            Check(grid.Habitat.TryApplyTankWaterSurfaces(water, out _, -4), "excavate aquarium terrain for invalidation checks");
            Compare(reference, cached, grid, 7);
            var heights = new float[17 * 13]; for (int y = 0; y < 13; y++) for (int x = 0; x < 17; x++) heights[y * 17 + x] = x < 4 ? x * .3f : x < 9 ? 6 : 1;
            terrain.ImportHeights(heights); Compare(reference, cached, grid, 8);
            typeof(VisitorNavigation).GetField("searchStamp", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(cached, int.MaxValue);
            Compare(reference, cached, grid, 9);
            // Explicit invalidation supports custom opted-in callers beyond the production world.
            blocked.Add(V(3, 4)); cached.Invalidate(); Compare(reference, cached, grid, 10);
            PassageChecks(false); PassageChecks(true);
            int calls = 0; var flat = new SquareBuildGrid(Vector3.zero, 2, 40, 40); var flatFences = new FenceLayout(flat);
            for (int y = 0; y < 40; y++) for (int x = 0; x < 40; x++) flat.TryOccupy(V(x, y), BuildCellContent.Path);
            var measured = new VisitorNavigation(flat, flatFences, cell => { calls++; return true; }, cacheConnections: true);
            var initial = measured.Reachable(V(10, 10)); calls = 0;
            Check(measured.Reachable(V(10, 10)).SequenceEqual(initial) && calls <= 2, "warm BFS reuses geometry rather than retesting every edge");
            int count = VisitorPerformanceNativeChecks.RunChecks(); checks += count;
            File.WriteAllText("VisitorNavigationPerformanceResults.txt", "PASS: " + checks + " exact BFS/A*, visitor choice, edit invalidation, owned-result and cleanup checks.");
            Debug.Log("VISITOR NAVIGATION PERFORMANCE PASS: " + checks); EditorApplication.Exit(0);
        } catch (Exception e) { File.WriteAllText("VisitorNavigationPerformanceResults.txt", "FAIL after " + checks + ": " + e); Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
