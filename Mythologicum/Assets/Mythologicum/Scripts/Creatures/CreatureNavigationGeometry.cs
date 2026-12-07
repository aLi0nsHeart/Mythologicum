using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Mythologicum
{
    /// <summary>
    /// Authoring adapter: exports terrain triangles and physical barriers in metres.
    /// Construction cells describe the world, but never become path nodes or movement waypoints.
    /// </summary>
    internal sealed class CreatureNavigationGeometry
    {
        private readonly SquareBuildGrid grid;
        private readonly FenceLayout fences;
        private readonly Func<CreatureDefinition, Vector2Int, Vector2Int, bool> flightAllowed;
        private readonly Func<int> roofRevision;
        private readonly Func<CreatureDefinition, Vector2Int, float> maximumFlightAltitude;
        private readonly List<NavMeshBuildSource> obstacles = new List<NavMeshBuildSource>();
        private readonly List<FenceEdge> boundaryEdges = new List<FenceEdge>();
        private int gridRevision = -1, fenceRevision = -1, ceilingRevision = -1;
        private int surfaceHash;
        public int Revision { get; private set; }
        public int SurfaceRevision { get; private set; }
        public Bounds Bounds { get; private set; }
        public float MaximumWalkSlope => grid.Terrain?.MaximumWalkSlope ?? 45;
        public CreatureNavigationGeometry(SquareBuildGrid grid, FenceLayout fences,
            Func<CreatureDefinition, Vector2Int, Vector2Int, bool> flightAllowed, Func<int> roofRevision,
            Func<CreatureDefinition, Vector2Int, float> maximumFlightAltitude)
        {
            this.grid = grid; this.fences = fences; this.flightAllowed = flightAllowed;
            this.roofRevision = roofRevision; this.maximumFlightAltitude = maximumFlightAltitude;
        }

        public bool Refresh()
        {
            int roof = roofRevision?.Invoke() ?? 0;
            if (gridRevision == grid.Revision && fenceRevision == fences.Revision && ceilingRevision == roof) return false;
            gridRevision = grid.Revision; fenceRevision = fences.Revision; ceilingRevision = roof; Revision++;
            float low = grid.Origin.y, high = low;
            int hash = unchecked((grid.Terrain?.Revision ?? 0) * 397 ^ grid.Habitat.FloorRevision);
            for (int z = 0; z < grid.Depth; z++) for (int x = 0; x < grid.Width; x++)
            {
                var cell = new Vector2Int(x, z); float y = grid.CellCenter(cell).y;
                low = Mathf.Min(low, y); high = Mathf.Max(high, y);
                if (grid.Habitat.HasWaterSurface(cell)) high = Mathf.Max(high, grid.Habitat.WaterLevel(cell));
                unchecked
                {
                    hash = hash * 31 + (grid.ContentAt(cell) == BuildCellContent.Building ? 1 : 0);
                    hash = hash * 31 + (grid.Habitat.HasWaterSurface(cell) ? 1 : 0);
                    hash = hash * 31 + (grid.Habitat.HasWaterSurface(cell) ? grid.Habitat.WaterLevel(cell).GetHashCode() : 0);
                }
            }
            if (SurfaceRevision == 0 || hash != surfaceHash) { surfaceHash = hash; SurfaceRevision++; }
            boundaryEdges.Clear(); boundaryEdges.AddRange(fences.Edges);
            boundaryEdges.Sort((a, b) => a.Start.x != b.Start.x ? a.Start.x.CompareTo(b.Start.x)
                : a.Start.y != b.Start.y ? a.Start.y.CompareTo(b.Start.y) : a.AlongX.CompareTo(b.AlongX));
            Bounds = new Bounds(grid.Origin + new Vector3(grid.Width * grid.CellSize * .5f, (low + high) * .5f - grid.Origin.y, grid.Depth * grid.CellSize * .5f),
                new Vector3(grid.Width * grid.CellSize, high - low + 12, grid.Depth * grid.CellSize));
            Physics.SyncTransforms();
            var collected = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(Bounds, Physics.DefaultRaycastLayers, NavMeshCollectGeometry.PhysicsColliders,
                1, new List<NavMeshBuildMarkup>(), collected);
            obstacles.Clear();
            foreach (var source in collected)
            {
                var collider = source.component as Collider;
                if (collider == null || !collider.enabled || collider.isTrigger
                    || collider.GetComponentInParent<CreatureAgent>() != null || collider.GetComponentInParent<RuntimeGroundMesh>() != null
                    || collider.GetComponentInParent<FenceSegment>() != null) continue;
                if (collider.bounds.max.y <= grid.NaturalGroundHeight(collider.bounds.center) + .03f) continue;
                var obstacle = source; obstacle.area = 1;
                // Imported collider meshes need not have CPU read access in a
                // player build. Keep their physical bounds without changing art import settings.
                if (source.sourceObject is Mesh imported && !imported.isReadable)
                {
                    obstacle.shape = NavMeshBuildSourceShape.Box; obstacle.sourceObject = null;
                    obstacle.transform = Matrix4x4.TRS(collider.bounds.center, Quaternion.identity, Vector3.one);
                    obstacle.size = collider.bounds.size;
                }
                obstacles.Add(obstacle);
            }
            obstacles.Sort((a, b) => a.component.GetInstanceID().CompareTo(b.component.GetInstanceID()));
            return true;
        }

        public bool CanStand(CreatureTravelProfile profile, Vector3 point)
        {
            var cell = grid.WorldToCell(point);
            if (!grid.Contains(cell) || grid.ContentAt(cell) == BuildCellContent.Building) return false;
            if (profile.Medium == CreatureTravelMedium.Air) return true;
            if (grid.Habitat.IsWater(cell)) return profile.Medium != CreatureTravelMedium.Ground
                && grid.Habitat.WaterDepth(cell) >= profile.MinimumWaterDepth;
            return profile.Medium != CreatureTravelMedium.Water;
        }
        public Vector3 Surface(CreatureTravelProfile profile, Vector3 point)
        {
            if (profile.Medium == CreatureTravelMedium.Air) { point.y = grid.Origin.y; return point; }
            var cell = grid.WorldToCell(point);
            point.y = grid.Habitat.IsWater(cell) && profile.Medium != CreatureTravelMedium.Ground
                ? grid.Habitat.WaterLevel(cell) : grid.GroundHeight(point);
            return point;
        }
        private float Height(CreatureTravelProfile profile, Vector2Int cell, float x, float z)
            => profile.Medium == CreatureTravelMedium.Air ? grid.Origin.y : grid.Habitat.IsWater(cell) && profile.Medium != CreatureTravelMedium.Ground
                ? grid.Habitat.WaterLevel(cell) : grid.GroundHeightInCell(cell, x, z);

        private Mesh SurfaceMesh(CreatureTravelProfile profile)
        {
            var vertices = new List<Vector3>(); var indices = new List<int>();
            for (int z = 0; z < grid.Depth; z++) for (int x = 0; x < grid.Width; x++)
            {
                var cell = new Vector2Int(x, z);
                if (!CanStand(profile, grid.CellCenter(cell))) continue;
                for (int sx = 0; sx < GridHeightField.Subdivisions; sx++) for (int sz = 0; sz < GridHeightField.Subdivisions; sz++)
                {
                    float step = 1f / GridHeightField.Subdivisions, a = x + sx * step, b = z + sz * step;
                    int start = vertices.Count;
                    AddVertex(vertices, profile, cell, a, b);
                    AddVertex(vertices, profile, cell, a + step, b);
                    AddVertex(vertices, profile, cell, a + step, b + step);
                    AddVertex(vertices, profile, cell, a, b + step);
                    indices.Add(start); indices.Add(start + 3); indices.Add(start + 2);
                    indices.Add(start); indices.Add(start + 2); indices.Add(start + 1);
                }
            }
            var mesh = new Mesh { name = "Runtime creature navigation surface", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices); mesh.SetTriangles(indices, 0); mesh.RecalculateBounds();
            return mesh;
        }
        public Mesh Collect(CreatureTravelProfile profile, List<NavMeshBuildSource> sources, Mesh mesh = null)
        {
            if (mesh == null) mesh = SurfaceMesh(profile);
            sources.Clear(); sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = mesh, transform = Matrix4x4.identity, area = 0 });
            foreach (var obstacle in obstacles)
            {
                var collider = obstacle.component as Collider;
                if (collider == null || !collider.enabled || collider.isTrigger) continue;
                if (profile.Medium != CreatureTravelMedium.Air) { sources.Add(obstacle); continue; }
                var bounds = collider.bounds;
                var point = bounds.center; var cell = grid.WorldToCell(point);
                float altitude = Mathf.Min(profile.Species.Flight.cruiseHeight, maximumFlightAltitude(profile.Species, cell));
                float baseline = grid.Habitat.HasWaterSurface(cell) ? Mathf.Max(grid.GroundHeight(point), grid.Habitat.WaterLevel(cell)) : grid.GroundHeight(point);
                float height = baseline + profile.Species.bodyScale.y + altitude, radius = profile.Species.Flight.clearanceRadius;
                if (bounds.max.y < height - radius || bounds.min.y > height + radius) continue;
                point.y = Bounds.center.y;
                sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, area = 1,
                    transform = Matrix4x4.TRS(point, Quaternion.identity, Vector3.one),
                    size = new Vector3(bounds.size.x, Bounds.size.y, bounds.size.z) });
            }
            foreach (var edge in boundaryEdges)
            {
                if (!Blocks(profile, edge)) continue;
                var center = fences.Center(edge); center.y = Bounds.center.y;
                sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, area = 1,
                    transform = Matrix4x4.TRS(center, Quaternion.identity, Vector3.one),
                    size = edge.AlongX ? new Vector3(grid.CellSize + .02f, Bounds.size.y, .12f) : new Vector3(.12f, Bounds.size.y, grid.CellSize + .02f) });
            }
            return mesh;
        }
        private void AddVertex(List<Vector3> vertices, CreatureTravelProfile profile, Vector2Int cell, float x, float z)
            => vertices.Add(new Vector3(grid.Origin.x + x * grid.CellSize, Height(profile, cell, x, z), grid.Origin.z + z * grid.CellSize));
        public bool Blocks(CreatureTravelProfile profile, FenceEdge edge) => fences.HasFence(edge)
            && (profile.Medium != CreatureTravelMedium.Air || flightAllowed == null || !flightAllowed(profile.Species, edge.CellA, edge.CellB));

        public IEnumerable<CreaturePassageLink> Passages(CreatureTravelProfile profile)
        {
            if (profile.Medium == CreatureTravelMedium.Air) yield break;
            foreach (var edge in boundaryEdges)
            {
                if (!grid.Contains(edge.CellA) || !grid.Contains(edge.CellB)) continue;
                var center = fences.Center(edge);
                var normal = edge.AlongX ? Vector3.forward : Vector3.right;
                float clearance = profile.Radius + .22f;
                var a = Surface(profile, center - normal * clearance); var b = Surface(profile, center + normal * clearance);
                if (!CanStand(profile, a) || !CanStand(profile, b)) continue;
                if (fences.CanClimb(edge)) yield return new CreaturePassageLink(edge, a, b, CreaturePassage.Climb);
                if (fences.CanPhase(edge)) yield return new CreaturePassageLink(edge, a, b, CreaturePassage.Phase);
                if (fences.CanBurrow(edge) && CreatureBurrowing.CanDigGround(grid, edge.CellA) && CreatureBurrowing.CanDigGround(grid, edge.CellB))
                    yield return new CreaturePassageLink(edge, a, b, CreaturePassage.Burrow);
                if (fences.CanBreak(edge)) yield return new CreaturePassageLink(edge, a, b, CreaturePassage.Break);
            }
        }

        // Spatial lookup against authored fence segments, not a route search. Handles
        // long diagonal segments and never permits a shortcut through a fence corner.
        public bool FirstFence(Vector3 from, Vector3 to, out FenceEdge edge, out float fraction)
        {
            var cell = grid.WorldToCell(from); var end = grid.WorldToCell(to);
            float dx = to.x - from.x, dz = to.z - from.z;
            int sx = Math.Sign(dx), sz = Math.Sign(dz);
            float tx = sx == 0 ? float.PositiveInfinity : (grid.Origin.x + (cell.x + (sx > 0 ? 1 : 0)) * grid.CellSize - from.x) / dx;
            float tz = sz == 0 ? float.PositiveInfinity : (grid.Origin.z + (cell.y + (sz > 0 ? 1 : 0)) * grid.CellSize - from.z) / dz;
            float stepX = sx == 0 ? float.PositiveInfinity : grid.CellSize / Mathf.Abs(dx);
            float stepZ = sz == 0 ? float.PositiveInfinity : grid.CellSize / Mathf.Abs(dz);
            int budget = Mathf.Abs(end.x - cell.x) + Mathf.Abs(end.y - cell.y) + 2;
            while (cell != end && budget-- > 0)
            {
                bool corner = Mathf.Abs(tx - tz) < .00001f;
                if (tx <= tz)
                {
                    edge = new FenceEdge(new Vector2Int(cell.x + (sx > 0 ? 1 : 0), cell.y), false);
                    if (fences.HasFence(edge)) { fraction = Mathf.Clamp01(tx); return true; }
                    if (corner)
                    {
                        var other = new FenceEdge(new Vector2Int(cell.x, cell.y + (sz > 0 ? 1 : 0)), true);
                        if (fences.HasFence(other)) { edge = other; fraction = Mathf.Clamp01(tz); return true; }
                    }
                    cell.x += sx; tx += stepX;
                }
                else
                {
                    edge = new FenceEdge(new Vector2Int(cell.x, cell.y + (sz > 0 ? 1 : 0)), true);
                    if (fences.HasFence(edge)) { fraction = Mathf.Clamp01(tz); return true; }
                    cell.y += sz; tz += stepZ;
                }
            }
            edge = default; fraction = 0; return false;
        }
    }
}
