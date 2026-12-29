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
    internal sealed partial class CreatureNavigationGeometry
    {
        private readonly SquareBuildGrid grid;
        private readonly FenceLayout fences;
        private readonly Func<CreatureDefinition, Vector2Int, Vector2Int, bool> flightAllowed;
        private readonly Func<int> roofRevision;
        private readonly Func<CreatureDefinition, Vector2Int, float> maximumFlightAltitude;
        private readonly Func<Vector2Int, float> physicalFlightRoof;
        private readonly List<NavMeshBuildSource> obstacles = new List<NavMeshBuildSource>();
        private readonly List<FenceEdge> boundaryEdges = new List<FenceEdge>();
        private readonly RaycastHit[] motionHits = new RaycastHit[16];
        private int gridRevision = -1, fenceRevision = -1, ceilingRevision = -1;
        private int surfaceHash;
        public int Revision { get; private set; }
        public int SurfaceRevision { get; private set; }
        public Bounds Bounds { get; private set; }
        public float MaximumWalkSlope => grid.Terrain?.MaximumWalkSlope ?? 45;
        public CreatureNavigationGeometry(SquareBuildGrid grid, FenceLayout fences,
            Func<CreatureDefinition, Vector2Int, Vector2Int, bool> flightAllowed, Func<int> roofRevision,
            Func<CreatureDefinition, Vector2Int, float> maximumFlightAltitude, Func<Vector2Int, float> physicalFlightRoof = null)
        {
            this.grid = grid; this.fences = fences; this.flightAllowed = flightAllowed;
            this.roofRevision = roofRevision; this.maximumFlightAltitude = maximumFlightAltitude;
            this.physicalFlightRoof = physicalFlightRoof;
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
            if (!grid.Contains(cell)) return false;
            if (profile.Medium == CreatureTravelMedium.Air) return true;
            if (grid.ContentAt(cell) == BuildCellContent.Building) return false;
            if (grid.Habitat.IsWater(cell)) return profile.Medium != CreatureTravelMedium.Ground
                && grid.Habitat.WaterDepth(cell) >= profile.MinimumWaterDepth;
            return profile.Medium != CreatureTravelMedium.Water && grid.Terrain?.IsCliff(cell) != true;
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
            if (grid.Terrain != null && profile.Medium != CreatureTravelMedium.Water)
            {
                foreach (var rim in grid.Terrain.CliffDrops)
                foreach (var foot in rim.Value)
                {
                    var top = grid.CellCenter(rim.Key);
                    var bottom = grid.CellCenter(foot);
                    if (!CanStand(profile, top) || !CanStand(profile, bottom) || !CliffClear(top, bottom, profile.Radius)) continue;
                    yield return new CreaturePassageLink(rim.Key, top, bottom, CreaturePassage.Drop);
                    yield return new CreaturePassageLink(rim.Key, bottom, top, CreaturePassage.ScaleCliff);
                }
            }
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

        public bool CliffClear(Vector3 from, Vector3 to, float radius)
        {
            if (FirstFence(from, to, out _, out _)) return false;
            int steps = Mathf.CeilToInt(new Vector2(to.x - from.x, to.z - from.z).magnitude * 2 / grid.CellSize);
            for (int i = 0; i <= steps; i++)
            {
                var p = Vector3.Lerp(from, to, (float)i / Mathf.Max(1, steps));
                var cell = grid.WorldToCell(p);
                if (!grid.Contains(cell) || grid.Habitat.IsWater(cell) || grid.Habitat.HasTankFloor(cell)
                    || grid.ContentAt(cell) == BuildCellContent.Building) return false;
                p.y = grid.GroundHeight(p) + radius + .05f;
                if (Physics.CheckSphere(p, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            }
            return true;
        }

        // Physical movement can enter the planner's clearance margin when inertia
        // carries an actor wide. It still cannot enter solids or cross a habitat boundary.
        public bool ClearMotion(CreatureTravelProfile profile, Vector3 from, Vector3 to, float radius, bool airborne = false)
        {
            float distance = Vector3.Distance(from, to);
            int samples = Mathf.Max(1, Mathf.CeilToInt(distance / Mathf.Max(.05f, radius * .5f)));
            for (int i = 1; i <= samples; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, (float)i / samples);
                if (!CanStand(profile, p)) return false;
                if (!airborne && profile.Medium != CreatureTravelMedium.Air)
                {
                    float a = Surface(profile, from).y, b = Surface(profile, p).y;
                    float horizontal = new Vector2(p.x - from.x, p.z - from.z).magnitude;
                    if (Mathf.Abs(b - a) > .3f + Mathf.Tan(MaximumWalkSlope * Mathf.Deg2Rad) * horizontal) return false;
                }
            }
            Vector3 delta = to - from;
            // Actual actor height is used for flying/swimming, not the planning plane.
            if (distance < .00001f) return true;
            Vector3 start = from + Vector3.up * .05f;
            if (!airborne && profile.Medium != CreatureTravelMedium.Air && !grid.Habitat.IsWater(grid.WorldToCell(from)))
                start.y = Surface(profile, from).y + radius + .05f;
            int hits = Physics.SphereCastNonAlloc(start, radius, delta / distance, motionHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == motionHits.Length) return false;
            for (int i = 0; i < hits; i++)
            {
                var hit = motionHits[i];
                if (hit.distance <= .005f)
                {
                    // PhysX can report a zero-distance hit when a sphere merely
                    // touches a wall. Permit tangential/outward escape, while
                    // still rejecting motion farther into the actual solid.
                    Vector3 outward = start - hit.collider.ClosestPoint(start);
                    if (outward.sqrMagnitude > .000001f && Vector3.Dot(delta, outward.normalized) >= -.00001f) continue;
                }
                // Terrain height/slope is sampled above. A horizontal body sweep
                // must not mistake the ground under a low-bodied worm for a wall.
                if (motionHits[i].collider.GetComponentInParent<RuntimeGroundMesh>() == null) return false;
            }
            return true;
        }

        public bool SweepFence(CreatureTravelProfile profile, Vector3 from, Vector3 to, float radius,
            out FenceEdge edge, out float fraction, out Vector3 normal)
        {
            edge = default; fraction = 1; normal = Vector3.zero; bool found = false;
            var min = grid.WorldToCell(Vector3.Min(from, to) - new Vector3(radius, 0, radius));
            var max = grid.WorldToCell(Vector3.Max(from, to) + new Vector3(radius, 0, radius));
            for (int x = Mathf.Max(0, min.x); x <= Mathf.Min(grid.Width, max.x + 1); x++)
                for (int z = Mathf.Max(0, min.y); z <= Mathf.Min(grid.Depth, max.y + 1); z++)
                    for (int orientation = 0; orientation < 2; orientation++)
                    {
                        var candidate = new FenceEdge(new Vector2Int(x, z), orientation == 0);
                        if (!fences.HasFence(candidate)) continue;
                        if (profile.Medium == CreatureTravelMedium.Air && Blocks(profile, candidate) && physicalFlightRoof != null)
                        {
                            float roof = Mathf.Min(physicalFlightRoof(candidate.CellA), physicalFlightRoof(candidate.CellB));
                            if (!float.IsInfinity(roof) && Mathf.Min(from.y, to.y) - profile.Species.bodyScale.y > roof + profile.Species.Flight.roofClearance) continue;
                        }
                        if (profile.Medium == CreatureTravelMedium.Air && !Blocks(profile, candidate)
                            && Mathf.Min(from.y, to.y) - radius > fences.Center(candidate).y + FenceConstruction.HeightFor(fences.KindAt(candidate))) continue;
                        Vector3 center = fences.Center(candidate);
                        var axis = candidate.AlongX ? Vector3.right : Vector3.forward;
                        if (!CreatureLocomotion.SweepFence(from, to, center - axis * grid.CellSize * .5f,
                            center + axis * grid.CellSize * .5f, radius + .06f, out float t, out var n) || t > fraction) continue;
                        edge = candidate; fraction = t; normal = n; found = true;
                    }
            return found;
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
