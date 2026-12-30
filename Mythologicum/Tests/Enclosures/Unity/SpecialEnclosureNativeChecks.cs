using System;
using System.Collections.Generic;
using System.Linq;
using Mythologicum;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Called by a prepared disposable Play-mode fixture; does not launch or save a player park.</summary>
public static class SpecialEnclosureNativeChecks
{
    private static int checks;
    private static readonly Vector2Int[] Directions = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
    private static void Check(bool value, string why) { if (!value) throw new Exception("Special enclosures: " + why); checks++; }
    private static Vector2Int C(int x, int y) => new Vector2Int(x, y);
    private static HashSet<Vector2Int> Box(int x, int y, int width, int depth)
    { var result = new HashSet<Vector2Int>(); for (int z = y; z < y + depth; z++) for (int a = x; a < x + width; a++) result.Add(C(a, z)); return result; }
    private static List<FenceEdge> Ring(FenceLayout fences, HashSet<Vector2Int> cells, FenceKind kind)
    {
        var result = new List<FenceEdge>();
        foreach (var cell in cells) foreach (var direction in Directions)
        {
            var next = cell + direction; if (cells.Contains(next)) continue;
            var edge = cell.x != next.x ? new FenceEdge(C(Math.Max(cell.x, next.x), cell.y), false)
                : new FenceEdge(C(cell.x, Math.Max(cell.y, next.y)), true);
            fences.TryAdd(edge, kind); result.Add(edge);
        }
        return result;
    }
    public static int RunChecks()
    {
        checks = 0;
        var imported = Resources.Load<SpecialEnclosureDefinition>("Enclosures/DefaultSpecialEnclosures");
        Check(imported != null && imported.rules != null && imported.rules.aviaryHeight >= 6
            && imported.rules.aquariumDepth >= 1 && imported.rules.minimumPoolCells >= 4,
            "the editable cage and aquarium rules import as a real resource");
        var settings = Object.Instantiate(imported);
        var root = new GameObject("Special enclosure native fixture");
        root.transform.SetPositionAndRotation(new Vector3(5, 0, 8), Quaternion.Euler(0, 20, 0));
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        var terrain = new GridHeightField(26, 24, 2);
        var origin = new Vector3(144000, 30, -144000);
        var grid = new SquareBuildGrid(origin, 2, 26, 24, terrain);
        var fences = new FenceLayout(grid);
        var map = new SpecialEnclosureMap(grid, fences, settings.rules);
        bool temporaryBlock = true;
        var structures = new SpecialEnclosureConstruction(grid, map, root.transform, material, settings,
            cell => !temporaryBlock || cell != C(15, 14));
        HabitatTerrainSurface surface = null;
        SpecialEnclosureConstruction restored = null;
        try
        {
            var pavilion = Ring(fences, Box(3, 3, 1, 1), FenceKind.Aviary);
            structures.Refresh();
            var smallRoof = ActiveMeshes(root).Single(item => item.name.StartsWith("Complete aviary roof"));
            Check(smallRoof.GetComponent<MeshRenderer>().bounds.max.y > map.FlightCeiling(C(3, 3)) + 1
                && smallRoof.sharedMesh.normals.All(n => n.sqrMagnitude > .5f),
                "a single bay has a raised lantern and valid ribs even without interior grid nodes");
            foreach (var edge in pavilion) fences.TryRemove(edge);
            var cage = Box(3, 3, 6, 6); var aviary = Ring(fences, cage, FenceKind.Aviary); var gap = aviary[0];
            fences.TryRemove(gap); structures.Refresh();
            Check(!map.IsAviary(C(5, 5)) && !ActiveMeshes(root).Any(item => item.name.StartsWith("Complete aviary roof")),
                "an unfinished mesh ring has neither roof geometry nor flight containment");
            fences.TryAdd(gap, FenceKind.Aviary); structures.Refresh();
            var roof = ActiveMeshes(root).Single(item => item.name.StartsWith("Complete aviary roof"));
            var mesh = roof.sharedMesh;
            Check(map.IsAviary(C(5, 5)) && mesh != null && mesh.vertexCount > 100 && mesh.triangles.Length > 0,
                "closing the final segment creates an actual large cage mesh");
            Check(mesh.subMeshCount == 1 && mesh.uv.Distinct().Count() >= 5
                && roof.GetComponent<MeshRenderer>().bounds.max.y > map.FlightCeiling(C(5, 5)) + 1,
                "the vaulted ironwork and lantern share one palette mesh above the flight ceiling");
            Check(roof.GetComponent<MeshRenderer>().bounds.max.y >= map.FlightCeiling(C(5, 5)) - .01f
                && Math.Abs(roof.GetComponent<MeshRenderer>().bounds.min.y - origin.y) < .1f,
                "support posts and roof use world terrain coordinates even under a transformed parent");
            Check(mesh.normals.Length == mesh.vertexCount && mesh.normals.All(normal => normal.sqrMagnitude > .5f)
                && roof.GetComponent<Collider>() == null && roof.gameObject.layer == 2,
                "cage normals face real surfaces and the visual roof cannot block flight Physics queries or selection");
            int roofIdentity = roof.gameObject.GetInstanceID();
            for (int i = 0; i < 10; i++) structures.Refresh();
            Check(ActiveMeshes(root).Single(item => item.name.StartsWith("Complete aviary roof")).gameObject.GetInstanceID() == roofIdentity,
                "unchanged refreshes reuse the same cage instead of rebuilding meshes every frame");
            fences.TrySetGate(gap); structures.Refresh();
            Check(map.IsAviary(C(5, 5)) && !map.CanFlyAcross(gap.CellA, gap.CellB), "a staff gate retains the roof and its underlying mesh protection");
            fences.TryRemove(gap); structures.Refresh();
            Check(!map.IsAviary(C(5, 5)) && !ActiveMeshes(root).Any(item => item.name.StartsWith("Complete aviary roof")),
                "a real breach disables the roof mesh immediately and releases air routes");
            fences.TryAdd(gap, FenceKind.Aviary); structures.Refresh();

            var poolCells = Box(14, 3, 4, 4);
            poolCells.Remove(C(17, 6)); // Exercise an inside corner as well as outside corners.
            var poolRing = Ring(fences, poolCells, FenceKind.Aquarium); var opening = poolRing[0];
            fences.TryRemove(opening); structures.Refresh();
            Check(!poolCells.Any(grid.Habitat.HasWaterSurface), "an unfinished aquarium never mutates water or ground");
            var untouchedOutside = terrain.Node(13, 4); fences.TryAdd(opening, FenceKind.Aquarium); structures.Refresh();
            Check(poolCells.All(grid.Habitat.IsWater) && poolCells.All(cell => grid.Habitat.WaterDepth(cell) >= .35f)
                && grid.CellCenter(C(15,4)).y < origin.y-3 && terrain.Node(13, 4) == untouchedOutside,
                "closing a glass loop excavates and fills a real pool without moving outside rim terrain");
            Check(poolCells.All(cell => !grid.Habitat.IsSwamp(cell) && grid.Habitat.BiomeAt(cell) == HabitatBiome.Aquarium),
                "the excavated aquarium has real water and the dedicated aquarium floor biome");
            var glass = ActiveMeshes(root).Single(item => item.name.StartsWith("Complete aquarium walls")).sharedMesh;
            var rim = glass.vertices.Select(v => new Vector2(v.x, v.z)).Distinct().ToArray();
            var lower = grid.NodePosition(C(14, 3));
            var upper = grid.NodePosition(C(18, 7));
            var notch = grid.NodePosition(C(17, 6));
            Check(rim.Length == poolRing.Count, "retaining panes meet at every corner, including the inside corner");
            Check(rim.All(p => p.x > lower.x && p.x < upper.x && p.y > lower.z && p.y < upper.z
                && (p.x < notch.x || p.y < notch.z)), "glass stays inside the pool and clear of the vertical terrain cuts");
            surface = new HabitatTerrainSurface(grid, null, root.transform); surface.Refresh();
            var water = ActiveMeshes(root).Where(item => item.name.StartsWith("Pond water")).ToArray();
            Check(water.Length > 0 && water.All(item => item.sharedMesh != null && item.sharedMesh.triangles.Length > 0),
                "the ordinary habitat surface renderer draws the generated pool");
            Check(water.All(item => item.sharedMesh.normals.All(n => n.y > .99f)), "tank water normals face upward");
            int waterIdentity = water[0].sharedMesh.GetInstanceID();
            grid.Habitat.PaintBiome(new Vector2(1.5f,1.5f), .49f, HabitatBiome.Swamp, null, out _); surface.Refresh();
            Check(water[0].sharedMesh.GetInstanceID() == waterIdentity && !grid.Habitat.IsWater(C(1,1)),
                "painting a separate swamp creates no physical water or pool mesh rebuild");
            var groundBefore = terrain.Capture().heights; var waterBefore = grid.Habitat.Capture(); var receipt = structures.Capture();
            Check(receipt.completedPoolCells.Count == poolCells.Count && receipt.terrain.Count == 0 && receipt.water.Count == poolCells.Count
                && grid.Habitat.Capture().floors.Count==poolCells.Count, "tank floors persist without rewriting shared terrain nodes");
            fences.TryRemove(opening); structures.Refresh();
            Check(!map.IsAquarium(C(15, 4)) && poolCells.All(grid.Habitat.IsWater)
                && terrain.Capture().heights.SequenceEqual(groundBefore), "demolition loses containment while retaining all excavated ground and water");
            var editCell = C(15, 4);
            float requestedWater = origin.y + .4f;
            Check(grid.Habitat.TryApplyTankWaterSurfaces(new[] { new WaterSurfaceEdit(editCell, true, requestedWater) }, out _), "a later authored water edit is accepted before repairing the pool");
            float authoredWater = grid.Habitat.WaterLevel(editCell);
            Check(Mathf.Approximately(authoredWater, requestedWater),
                $"the habitat stores the requested authored water level (requested {requestedWater:R}, actual {authoredWater:R})");
            var edits = terrain.Capture().heights; edits[4 * (terrain.Width + 1) + 15] += .1f; terrain.ImportHeights(edits);
            var authoredGround = terrain.Capture().heights;
            fences.TryAdd(opening, FenceKind.Aquarium); structures.Refresh();
            float repairedWater = grid.Habitat.WaterLevel(editCell); var repairedGround = terrain.Capture().heights;
            var groundChanges = repairedGround.Select((height, index) => new { height, index })
                .Where(item => item.height != authoredGround[item.index]).Take(5)
                .Select(item => $"{item.index}: {authoredGround[item.index]:R}->{item.height:R}");
            Check(Mathf.Approximately(repairedWater, authoredWater) && Mathf.Approximately(repairedWater, requestedWater)
                && repairedGround.SequenceEqual(authoredGround),
                $"repair and reclosure never refill or re-excavate over later authored edits (water {authoredWater:R}->{repairedWater:R}; ground diffs {string.Join(", ", groundChanges)})");
            var json = JsonUtility.ToJson(structures.Capture());
            var snapshot = JsonUtility.FromJson<SavedSpecialEnclosures>(json);
            SpecialEnclosureConstruction.ValidateSave(snapshot, grid.Width, grid.Depth);
            Check(snapshot.completedPoolCells.Count == poolCells.Count && snapshot.terrain.Count == 0, "native JSON retains sparse completion metadata without shared-node earthworks");
            var terrainSave = terrain.Capture(); var habitatSave = grid.Habitat.Capture();
            var otherTerrain = new GridHeightField(grid.Width, grid.Depth, grid.CellSize); otherTerrain.Restore(terrainSave);
            var otherGrid = new SquareBuildGrid(origin, grid.CellSize, grid.Width, grid.Depth, otherTerrain); otherGrid.Habitat.Restore(habitatSave);
            var otherFences = new FenceLayout(otherGrid);
            foreach (var edge in fences.Edges) { otherFences.TryAdd(edge, fences.KindAt(edge)); if (fences.IsGate(edge)) otherFences.TrySetGate(edge); }
            var otherMap = new SpecialEnclosureMap(otherGrid, otherFences, settings.rules);
            restored = new SpecialEnclosureConstruction(otherGrid, otherMap, root.transform, material, settings);
            restored.Restore(snapshot); int waterRevision = otherGrid.Habitat.Revision, terrainRevision = otherTerrain.Revision;
            restored.Refresh(); restored.Refresh();
            Check(otherGrid.Habitat.Revision == waterRevision && otherTerrain.Revision == terrainRevision
                && otherTerrain.Capture().heights.SequenceEqual(authoredGround)
                && Mathf.Approximately(otherGrid.Habitat.WaterLevel(editCell), authoredWater),
                $"restoring ordinary terrain plus receipts is idempotent and preserves later manual water levels (water {authoredWater:R}->{otherGrid.Habitat.WaterLevel(editCell):R}; water revision {waterRevision}->{otherGrid.Habitat.Revision}; terrain revision {terrainRevision}->{otherTerrain.Revision})");
            Check(otherMap.IsAviary(C(5, 5)) && otherMap.IsAquarium(C(15, 4)), "roof and pool containment reconstruct from saved fence topology");
            otherFences.TryRemove(opening); restored.Refresh();
            Check(otherGrid.Habitat.IsWater(editCell), "a loaded pool also keeps its water after another breach");

            var blockedCells = Box(14, 12, 4, 4); Ring(fences, blockedCells, FenceKind.Aquarium);
            var beforeBlocked = terrain.Capture().heights; structures.Refresh();
            Check(structures.HasBlockedPools && !blockedCells.Any(grid.Habitat.HasWaterSurface)
                && terrain.Capture().heights.SequenceEqual(beforeBlocked), "temporary protected occupancy rejects the entire automatic pool transaction");
            temporaryBlock = false; structures.Tick(settings.rules.blockedPoolRetrySeconds + .1f);
            Check(!structures.HasBlockedPools && blockedCells.All(grid.Habitat.IsWater), "a bounded retry activates a pool after its temporary obstruction moves");
            var pondCells = Box(3, 14, 4, 4); grid.Habitat.TryApplyTankWaterSurfaces(new[] { new WaterSurfaceEdit(C(4,15), true, origin.y + .9f) }, out _);
            var pondGround = terrain.Capture().heights; var pondWater = grid.Habitat.Capture();
            Ring(fences, pondCells, FenceKind.Aquarium); structures.Refresh();
            Check(map.IsAquarium(C(4, 15)) && pondCells.All(grid.Habitat.IsWater)
                && Mathf.Approximately(grid.Habitat.WaterLevel(C(4,15)), origin.y + .9f),
                "closing walls around existing water fills the rest at the established surface level");
            var independent = structures.Capture(); structures.Restore(independent); independent.completedPoolCells.Clear();
            Check(structures.Capture().completedPoolCells.Count >= poolCells.Count + blockedCells.Count + pondCells.Count,
                "save restoration takes copies and does not retain mutable caller-owned receipt lists");

            var oldTerrain = new GridHeightField(12,12,2); var oldGrid = new SquareBuildGrid(Vector3.zero,2,12,12,oldTerrain);
            var oldFences = new FenceLayout(oldGrid); var oldCells = Box(3,3,4,4); Ring(oldFences,oldCells,FenceKind.Aquarium);
            oldGrid.Habitat.TryApplyWaterSurfaces(oldCells.Select(c => new WaterSurfaceEdit(c,true,0)).ToArray(), out _);
            bool occupied = true;
            using (var migrating = new SpecialEnclosureConstruction(oldGrid,new SpecialEnclosureMap(oldGrid,oldFences),root.transform,material,settings,_ => !occupied))
            {
                migrating.Restore(new SavedSpecialEnclosures { version=1, completedPoolCells=oldCells.ToList() }); migrating.Refresh();
                var pending=migrating.Capture();
                Check(pending.version==3 && pending.pendingPoolCells.Count==oldCells.Count && !oldGrid.Habitat.WaterCells.Any(),
                    "an occupied legacy swamp aquarium defers excavation and saves its pending migration");
                migrating.Restore(JsonUtility.FromJson<SavedSpecialEnclosures>(JsonUtility.ToJson(pending))); occupied=false;
                migrating.Tick(settings.rules.blockedPoolRetrySeconds + .1f);
                Check(oldCells.All(oldGrid.Habitat.IsWater) && migrating.Capture().pendingPoolCells.Count==0,
                    "legacy tanks become physical pools once clear, including after saving a deferred migration");
                var beforeRetry=oldTerrain.Capture().heights; migrating.Refresh(true);
                Check(oldTerrain.Capture().heights.SequenceEqual(beforeRetry), "migration never excavates a converted tank twice");
            }
        }
        finally
        {
            root.SetActive(false); restored?.Dispose(); surface?.Dispose(); structures.Dispose();
            Object.Destroy(root); Object.Destroy(material); Object.Destroy(settings);
        }
        HillyTankChecks(settingsDepth: 4f);
        AquariumRimFenceChecks();
        return checks;
    }
    private static void AquariumRimFenceChecks()
    {
        var field=new GridHeightField(16,16,2);var grid=new SquareBuildGrid(new Vector3(144700,7,-144000),2,16,16,field);
        var root=new GameObject("Aquarium rim fence regression");
        var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        var construction=new FenceConstruction(grid,root.transform,material);
        var cells=Box(4,4,4,4);var edges=Ring(new FenceLayout(grid),cells,FenceKind.Aquarium);
        try
        {
            foreach(var edge in edges)Check(construction.TryPlace(edge,FenceKind.Aquarium),"real fence construction creates each rim orientation before the pool exists");
            var oldMeshes=root.GetComponentsInChildren<GroundConformingVisual>().Select(v=>v.GetComponent<MeshFilter>().sharedMesh.GetInstanceID()).ToArray();
            using(var structure=new SpecialEnclosureConstruction(grid,new SpecialEnclosureMap(grid,construction.Layout),root.transform,material))
            {
                var before=grid.Habitat.Capture();structure.Refresh();construction.Refresh();Physics.SyncTransforms();
                float water=grid.Habitat.WaterLevel(C(4,4));
                CheckRim(water);
                var meshes=root.GetComponentsInChildren<GroundConformingVisual>().Select(v=>v.GetComponent<MeshFilter>().sharedMesh.GetInstanceID()).ToArray();
                Check(!meshes.SequenceEqual(oldMeshes),"pool completion updates existing fence meshes despite unchanged natural terrain revision");
                for(int i=0;i<20;i++)construction.Refresh();
                Check(meshes.SequenceEqual(root.GetComponentsInChildren<GroundConformingVisual>().Select(v=>v.GetComponent<MeshFilter>().sharedMesh.GetInstanceID())),
                    "steady pool frames reuse their fence meshes");
                Check(construction.TryPlaceGate(edges[0]),"an aquarium staff gate uses the same rim anchoring");
                Check(construction.TryPlaceWindow(edges[1],5),"a viewing window uses the same rim anchoring");CheckRim(water);
                var raised=cells.Select(c=>new WaterSurfaceEdit(c,true,water+2)).ToArray();
                Check(grid.Habitat.TryApplyTankWaterSurfaces(raised,out _),"the fixture changes water level without editing natural terrain or the floor");
                construction.Refresh();Physics.SyncTransforms();CheckRim(water+2);
                grid.Habitat.Restore(before);construction.Refresh();Physics.SyncTransforms();
                foreach(var segment in root.GetComponentsInChildren<FenceSegment>())
                    Check(Mathf.Abs(segment.GetComponent<BoxCollider>().bounds.min.y-grid.Origin.y)<.03f,"removing the tank restores rim colliders to natural ground");
            }
        }
        finally {root.SetActive(false);construction.Dispose();Object.Destroy(root);Object.Destroy(material);}

        void CheckRim(float level)
        {
            foreach(var segment in root.GetComponentsInChildren<FenceSegment>())
            {
                var visual=segment.GetComponentInChildren<GroundConformingVisual>();
                var bounds=visual.GetComponent<MeshRenderer>().bounds;
                Check(bounds.min.y>=level-.03f && bounds.max.y>=level+FenceConstruction.Height-.03f,
                    "aquarium posts and rails stay above the waterline on every side, including gates and windows");
                Check(segment.GetComponent<BoxCollider>().bounds.min.y>=level-.03f,
                    "selection colliders stay aligned with the visible rim rather than the tank floor");
                Check(segment.transform.Find("Closed barrier").GetComponent<MeshCollider>().bounds.max.y>=level+FenceConstruction.Height-.03f,
                    "the solid fence barrier follows the raised frame");
            }
        }
    }
    private static void HillyTankChecks(float settingsDepth)
    {
        var field=new GridHeightField(28,24,2);field.Generate(7183,18,8);
        var origin=new Vector3(144400,30,-144000);var grid=new SquareBuildGrid(origin,2,28,24,field);
        var fences=new FenceLayout(grid);var cells=Box(4,4,18,14);var ring=Ring(fences,cells,FenceKind.Aquarium);
        var settings=Object.Instantiate(SpecialEnclosureDefinition.Current);settings.rules.aquariumDepth=settingsDepth;
        var raw=field.Capture().heights;
        var outside=grid.CellCenter(C(3,8));
        using(var structure=new SpecialEnclosureConstruction(grid,new SpecialEnclosureMap(grid,fences,settings.rules),null,null,settings))
        {
            structure.Refresh();
            Check(!structure.HasBlockedPools&&cells.All(grid.Habitat.HasTankFloor),"a large tank closes across strongly uneven terrain without flattening the site first");
            float floor=grid.Habitat.TankFloor(C(4,4));
            Check(cells.All(c=>Mathf.Abs(grid.CellCenter(c).y-floor)<.001f&&Mathf.Abs(grid.Habitat.WaterDepth(c)-settingsDepth)<.001f),
                "the entire large pool has one floor and standard depth, including all boundary tiles");
            Check(raw.SequenceEqual(field.Capture().heights)&&grid.CellCenter(C(3,8))==outside,"outside terrain and shared wall nodes retain the original hillside");
            var art=Resources.Load<TerrainArtDefinition>("Terrain/TerrainArt");
            using(var ground=new ParkTerrainSurface(grid,art.grass,art.cliff,art.soil))
            using(var habitat=new HabitatTerrainSurface(grid,art))
            {
                Physics.SyncTransforms();
                var middle=grid.CellCenter(C(12,10));
                Check(ground.Raycast(new Ray(middle+Vector3.up*80,Vector3.down),out var bed,100)&&Mathf.Abs(bed.point.y-floor)<.02f,
                    "the real ground collider follows the lowered flat tank floor");
                Check(ground.Raycast(new Ray(outside+Vector3.up*80,Vector3.down),out var bank,100)&&Mathf.Abs(bank.point.y-outside.y)<.02f,
                    "the collider immediately outside the glass keeps the original ground height");
                var edge=origin+new Vector3(8.5f,0,17);edge.y=floor+.5f;
                Check(ground.Raycast(new Ray(edge,Vector3.left),out var cut,2)&&Mathf.Abs(cut.distance-.5f)<.03f,
                    "the retaining edge is a vertical collision surface rather than a sloped bank");
                var cameraObject=new GameObject("Hilly aquarium visual capture",typeof(Camera));var camera=cameraObject.GetComponent<Camera>();
                var focus=grid.CellCenter(C(12,10));focus.y=grid.Habitat.WaterLevel(C(12,10))-1;
                camera.transform.position=focus+new Vector3(36,30,-43);camera.transform.LookAt(focus);
                camera.orthographic=true;camera.orthographicSize=25;camera.farClipPlane=250;
                var rt=new RenderTexture(1280,720,24);var previous=RenderTexture.active;
                try
                {
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest{destination=rt});
                    RenderTexture.active=rt;var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
                    image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
                    System.IO.Directory.CreateDirectory("LocalCache/AquariumValidation");
                    System.IO.File.WriteAllBytes("LocalCache/AquariumValidation/VerticalTank.png",image.EncodeToPNG());Object.Destroy(image);
                }
                finally {RenderTexture.active=previous;rt.Release();Object.Destroy(rt);Object.Destroy(cameraObject);}
            }
            fences.TryRemove(ring[0]);structure.Refresh();
            Check(cells.All(c=>grid.Habitat.HasTankFloor(c)&&grid.Habitat.IsWater(c)),"breaching the glass retains both the vertical basin and its water");
        }
        Object.Destroy(settings);
    }
    private static IEnumerable<MeshFilter> ActiveMeshes(GameObject parent)
        => parent.GetComponentsInChildren<MeshFilter>(true).Where(item => item.gameObject.activeInHierarchy);
}
