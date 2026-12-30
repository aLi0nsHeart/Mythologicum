using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Bounded world-space visibility graph. Air has real XYZ waypoints;
    /// construction coordinates are consulted only by this physical-world adapter.</summary>
    internal sealed class CreatureAirNavigation
    {
        private readonly SquareBuildGrid grid;
        private readonly EnvironmentGrid environment;
        private readonly CreatureNavigationGeometry geometry;
        private readonly Func<Vector2Int, float> ceiling;
        private readonly Collider[] obstacles = new Collider[48];
        private readonly List<Vector3> nodes = new List<Vector3>();
        private readonly float[] cost = new float[96];
        private readonly int[] parent = new int[96];
        private readonly bool[] closed = new bool[96];
        private readonly List<int> reversed = new List<int>();
        public CreatureAirNavigation(SquareBuildGrid grid, EnvironmentGrid environment, CreatureNavigationGeometry geometry, Func<Vector2Int, float> ceiling)
        { this.grid = grid; this.environment = environment; this.geometry = geometry; this.ceiling = ceiling; }
        public float Floor(CreatureDefinition species, Vector3 point)
        {
            var cell = grid.WorldToCell(point); float height = grid.GroundHeight(point);
            if (grid.Contains(cell) && grid.Habitat.IsWater(cell)) height = Mathf.Max(height, grid.Habitat.WaterLevel(cell));
            return height + species.bodyScale.y;
        }
        public float Ceiling(CreatureDefinition species, Vector3 point)
        {
            float roof = ceiling(grid.WorldToCell(point));
            float limit = Floor(species, point) + Mathf.Max(species.Flight.maximumHeight, species.Flight.cruiseHeight);
            return point.y - species.bodyScale.y > roof + species.Flight.roofClearance ? limit
                : Mathf.Min(limit, roof - species.Flight.bodyHeadroom - species.Flight.roofClearance);
        }
        public bool PointClear(CreatureTravelProfile profile, Vector3 point)
        {
            if (!grid.Contains(grid.WorldToCell(point)) || point.y < Floor(profile.Species, point) - .025f
                || point.y > Floor(profile.Species, point) + Mathf.Max(profile.Species.Flight.maximumHeight, profile.Species.Flight.cruiseHeight) + .025f) return false;
            float roof = ceiling(grid.WorldToCell(point));
            if (!float.IsInfinity(roof) && point.y + profile.Species.Flight.bodyHeadroom > roof - profile.Species.Flight.roofClearance
                && point.y - profile.Species.bodyScale.y < roof + profile.Species.Flight.roofClearance) return false;
            float radius = Mathf.Max(profile.Species.Flight.clearanceRadius, profile.Radius);
            var min = grid.WorldToCell(point - new Vector3(radius + grid.CellSize, 0, radius + grid.CellSize));
            var max = grid.WorldToCell(point + new Vector3(radius + grid.CellSize, 0, radius + grid.CellSize));
            for (int z = min.y; z <= max.y; z++) for (int x = min.x; x <= max.x; x++)
            {
                var cell = new Vector2Int(x, z);
                if (environment.TreesAt(cell) == 0) continue;
                Vector3 center = grid.Scenery.Get(SceneryKind.Tree,cell).Position(grid); float width = grid.CellSize * .45f + radius;
                if (Mathf.Abs(center.x - point.x) >= width || Mathf.Abs(center.z - point.z) >= width) continue;
                float height = environment.TreeHeightAt(cell);
                float obstacleTop = profile.NestBase is Vector3 nestBase && grid.WorldToCell(nestBase) == cell
                    ? grid.GroundHeight(nestBase) + CreatureShelterRegistry.NestHeight(height)
                    : grid.GroundHeight(center) + height;
                if (point.y < obstacleTop + profile.Species.bodyScale.y - .025f) return false;
            }
            return true;
        }
        public bool Clear(CreatureTravelProfile profile, Vector3 from, Vector3 to)
        {
            int samples = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / Mathf.Min(.4f, grid.CellSize * .4f)));
            for (int i = 1; i <= samples; i++) if (!PointClear(profile, Vector3.Lerp(from, to, (float)i / samples))) return false;
            return !geometry.SweepFence(profile, from, to, profile.Radius, out _, out _, out _)
                && geometry.ClearMotion(profile, from, to, profile.Radius, airborne: true);
        }
        public CreaturePathResult Find(CreatureTravelProfile profile, Vector3 start, Vector3 end, List<CreatureWaypoint> route)
        {
            route.Clear();
            if (!PointClear(profile, end)) return CreaturePathResult.Unreachable;
            if (Clear(profile, start, end)) { route.Add(new CreatureWaypoint(start)); route.Add(new CreatureWaypoint(end)); return CreaturePathResult.Complete; }
            nodes.Clear(); nodes.Add(start); nodes.Add(end);
            var settings = profile.Species.Flight;
            float margin = profile.Radius + .3f + settings.minimumAirSpeed * settings.minimumAirSpeed / Mathf.Max(.1f, profile.Species.Locomotion.flying.nimbleness);
            float high = Mathf.Min(Ceiling(profile.Species, start), Ceiling(profile.Species, end));
            Add(profile, new Vector3(start.x, high, start.z)); Add(profile, new Vector3(end.x, high, end.z));
            var bounds = new Bounds((start + end) * .5f, Vector3.one);
            bounds.Encapsulate(start); bounds.Encapsulate(end); bounds.Expand(settings.navigationDetourMargin * 2);
            int hits = Physics.OverlapBoxNonAlloc(bounds.center, bounds.extents, obstacles, Quaternion.identity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                var collider = obstacles[i];
                if (collider == null || collider.GetComponentInParent<CreatureAgent>() != null
                    || collider.GetComponentInParent<RuntimeGroundMesh>() != null || collider.GetComponentInParent<FenceSegment>() != null) continue;
                AddCorners(profile, collider.bounds, margin, start.y, end.y);
            }
            foreach (var cell in environment.TreeCells)
            {
                Vector3 center = grid.Scenery.Get(SceneryKind.Tree,cell).Position(grid);
                if (!bounds.Contains(new Vector3(center.x, bounds.center.y, center.z))) continue;
                float height = environment.TreeHeightAt(cell);
                AddCorners(profile, new Bounds(center + Vector3.up * height * .5f, new Vector3(grid.CellSize * .9f, height, grid.CellSize * .9f)), margin, start.y, end.y);
                if (nodes.Count >= settings.navigationMaximumNodes) break;
            }
            // Sparse detours also cover hills and roof-constrained routes without
            // introducing a construction-cell search or unbounded volume bake.
            var midpoint = (start + end) * .5f;
            for (int side = 0; side < 8; side++)
            {
                float angle = side * Mathf.PI / 4;
                var point = midpoint + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * settings.navigationDetourMargin;
                point.y = Mathf.Clamp(Mathf.Max(start.y, end.y), Floor(profile.Species, point), Ceiling(profile.Species, point)); Add(profile, point);
            }
            for (int i = 0; i < nodes.Count; i++) { cost[i] = float.PositiveInfinity; parent[i] = -1; closed[i] = false; }
            cost[0] = 0;
            for (int budget = nodes.Count; budget > 0; budget--)
            {
                int current = -1; float best = float.PositiveInfinity;
                for (int i = 0; i < nodes.Count; i++)
                {
                    float score = cost[i] + Vector3.Distance(nodes[i], end);
                    if (!closed[i] && score < best) { best = score; current = i; }
                }
                if (current < 0) break;
                if (current == 1)
                {
                    reversed.Clear(); for (int node = 1; node >= 0; node = parent[node]) reversed.Add(node);
                    for (int i = reversed.Count - 1; i >= 0; i--) route.Add(new CreatureWaypoint(nodes[reversed[i]]));
                    return CreaturePathResult.Complete;
                }
                closed[current] = true;
                for (int next = 1; next < nodes.Count; next++)
                {
                    float candidate = cost[current] + Vector3.Distance(nodes[current], nodes[next]);
                    if (closed[next] || candidate >= cost[next] || !Clear(profile, nodes[current], nodes[next])) continue;
                    cost[next] = candidate; parent[next] = current;
                }
            }
            return CreaturePathResult.Unreachable;
        }
        private void AddCorners(CreatureTravelProfile profile, Bounds bounds, float margin, float startY, float endY)
        {
            for (int side = 0; side < 4; side++)
            {
                var point = new Vector3(side % 2 == 0 ? bounds.min.x - margin : bounds.max.x + margin,
                    Mathf.Max(startY, endY), side < 2 ? bounds.min.z - margin : bounds.max.z + margin);
                Add(profile, point); point.y = bounds.max.y + profile.Radius + .2f; Add(profile, point);
            }
        }
        private void Add(CreatureTravelProfile profile, Vector3 point)
        {
            if (nodes.Count >= Mathf.Clamp(profile.Species.Flight.navigationMaximumNodes, 12, 96) || !PointClear(profile, point)) return;
            foreach (var existing in nodes) if ((existing - point).sqrMagnitude < .04f) return;
            nodes.Add(point);
        }
    }
    internal sealed class CreaturePathfinderRouter : ICreaturePathfinder
    {
        private readonly ICreaturePathfinder ground; private readonly CreatureAirNavigation air;
        private readonly CreatureWaterNavigation water;
        public CreaturePathfinderRouter(ICreaturePathfinder ground, CreatureAirNavigation air, CreatureWaterNavigation water)
        { this.ground = ground; this.air = air; this.water = water; }
        private static CreatureTravelProfile GroundProfile(CreatureTravelProfile profile)
            => profile.Medium == CreatureTravelMedium.Air ? profile : new CreatureTravelProfile(profile.Medium, profile.Radius, profile.MinimumWaterDepth);
        public int Revision => ground.Revision;
        public CreaturePathResult FindPath(CreatureTravelProfile profile, Vector3 start, Vector3 end, CreaturePassage permissions, List<CreatureWaypoint> result)
            => profile.Medium == CreatureTravelMedium.Air ? air.Find(profile, start, end, result)
                : profile.Species != null && (water.Deep(start) || water.Deep(end)) ? water.Find(profile, start, end, permissions, result)
                : ground.FindPath(GroundProfile(profile), start, end, permissions, result);
        public bool CanTravel(CreatureTravelProfile profile, Vector3 from, Vector3 to)
            => profile.Medium == CreatureTravelMedium.Air ? air.Clear(profile, from, to)
                : profile.Species != null && (water.Deep(from) || water.Deep(to)) ? water.Clear(profile, from, to)
                : ground.CanTravel(GroundProfile(profile), from, to);
    }
}
