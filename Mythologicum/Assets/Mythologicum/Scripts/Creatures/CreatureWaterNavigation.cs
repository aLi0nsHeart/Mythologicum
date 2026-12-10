using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>World-space water volume routes. Shore/land routes reuse the ground
    /// planner; construction cells are consulted only as habitat geometry.</summary>
    internal sealed class CreatureWaterNavigation
    {
        private readonly SquareBuildGrid grid;
        private readonly CreatureNavigationGeometry geometry;
        private readonly ICreaturePathfinder ground;
        private readonly Collider[] obstacles = new Collider[48];
        private readonly List<Vector3> nodes = new List<Vector3>();
        private readonly List<CreatureWaypoint> fallback = new List<CreatureWaypoint>();
        private readonly float[] cost = new float[96];
        private readonly int[] parent = new int[96];
        private readonly bool[] closed = new bool[96];
        private readonly List<int> reversed = new List<int>();
        public CreatureWaterNavigation(SquareBuildGrid grid, CreatureNavigationGeometry geometry, ICreaturePathfinder ground)
        { this.grid = grid; this.geometry = geometry; this.ground = ground; }
        public bool Deep(Vector3 point) => grid.Contains(grid.WorldToCell(point)) && grid.Habitat.IsWater(grid.WorldToCell(point));
        public float Floor(CreatureDefinition species, Vector3 point) => grid.GroundHeight(point) + species.bodyScale.y + species.Aquatic.bottomClearance;
        public float Surface(CreatureDefinition species, Vector3 point) => species.Aquatic.SwimmingHeight(grid, point, species.bodyScale.y);
        public float Ceiling(CreatureDefinition species, Vector3 point)
        {
            float top = Surface(species, point);
            // An amphibian raises its body before stepping onto a reachable bank.
            // Actual walls remain solid and are checked by the swept body test.
            if (!species.Aquatic.waterOnly && Deep(point))
                foreach (var direction in Directions)
                {
                    var probe = point + direction * Mathf.Max(.5f, species.bodyScale.z);
                    var cell = grid.WorldToCell(probe);
                    if (grid.Contains(cell) && grid.GroundWalkable(cell) && !grid.Habitat.IsWater(cell))
                        top = Mathf.Max(top, grid.GroundHeight(probe) + species.bodyScale.y);
                }
            return Mathf.Max(Floor(species, point), top);
        }
        private static readonly Vector3[] Directions = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        public Vector3 Project(CreatureDefinition species, Vector3 point)
        {
            if (Deep(point)) point.y = Mathf.Clamp(point.y, Floor(species, point), Ceiling(species, point));
            else point.y = species.Aquatic.IsSwimmable(grid, grid.WorldToCell(point))
                ? Surface(species, point) : grid.GroundHeight(point) + species.bodyScale.y;
            return point;
        }
        public bool PointClear(CreatureTravelProfile profile, Vector3 point)
        {
            if (!geometry.CanStand(profile, point)) return false;
            var species = profile.Species;
            if (Deep(point))
            {
                if (point.y < Floor(species, point) - .025f || point.y > Ceiling(species, point) + .025f) return false;
            }
            else if (Mathf.Abs(Project(species, point).y - point.y) > .15f) return false;
            return true;
        }
        public bool Clear(CreatureTravelProfile profile, Vector3 from, Vector3 to)
        {
            int samples = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / Mathf.Min(.35f, grid.CellSize * .35f)));
            for (int i = 1; i <= samples; i++) if (!PointClear(profile, Vector3.Lerp(from, to, i / (float)samples))) return false;
            return !geometry.SweepFence(profile, from, to, profile.Radius, out _, out _, out _)
                && geometry.ClearMotion(profile, from, to, profile.Radius, airborne: true);
        }
        private static CreatureTravelProfile GroundProfile(CreatureTravelProfile profile)
            => new CreatureTravelProfile(profile.Medium, profile.Radius, profile.MinimumWaterDepth);
        public CreaturePathResult Find(CreatureTravelProfile profile, Vector3 start, Vector3 end, CreaturePassage permissions, List<CreatureWaypoint> route)
        {
            route.Clear();
            if (!PointClear(profile, end)) return CreaturePathResult.Unreachable;
            if (Clear(profile, start, end)) { route.Add(new CreatureWaypoint(start)); route.Add(new CreatureWaypoint(end)); return CreaturePathResult.Complete; }
            nodes.Clear(); nodes.Add(start); nodes.Add(end);
            var settings = profile.Species.Aquatic;
            float margin = profile.Radius + .35f + settings.swimSpeed * settings.swimSpeed / Mathf.Max(.1f, profile.Species.Locomotion.swimming.nimbleness);
            var bounds = new Bounds(start, Vector3.one); bounds.Encapsulate(end); bounds.Expand(settings.navigationDetourMargin * 2);
            int hits = Physics.OverlapBoxNonAlloc(bounds.center, bounds.extents, obstacles, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                var item = obstacles[i];
                if (item == null || item.GetComponentInParent<CreatureAgent>() != null || item.GetComponentInParent<RuntimeGroundMesh>() != null
                    || item.GetComponentInParent<FenceSegment>() != null) continue;
                var box = item.bounds;
                // Both above and below an obstacle can be useful swimming routes.
                for (int corner = 0; corner < 4; corner++)
                {
                    var p = new Vector3(corner % 2 == 0 ? box.min.x - margin : box.max.x + margin,
                        start.y, corner < 2 ? box.min.z - margin : box.max.z + margin);
                    Add(profile, p); p.y = end.y; Add(profile, p);
                    p.y = box.min.y - profile.Radius - .15f; Add(profile, p);
                    p.y = box.max.y + profile.Radius + .15f; Add(profile, p);
                }
            }
            foreach (var p in new[] { start, end })
            {
                Add(profile, new Vector3(p.x, Floor(profile.Species, p), p.z));
                Add(profile, new Vector3(p.x, Ceiling(profile.Species, p), p.z));
            }
            for (int side = 0; side < 8; side++)
            {
                float angle = side * Mathf.PI / 4;
                var p = (start + end) * .5f + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * settings.navigationDetourMargin;
                Add(profile, Project(profile.Species, p));
            }
            for (int i = 0; i < nodes.Count; i++) { cost[i] = float.PositiveInfinity; parent[i] = -1; closed[i] = false; }
            cost[0] = 0;
            for (int budget = nodes.Count; budget > 0; budget--)
            {
                int current = -1; float best = float.PositiveInfinity;
                for (int i = 0; i < nodes.Count; i++)
                    if (!closed[i] && cost[i] + Vector3.Distance(nodes[i], end) < best)
                    { current = i; best = cost[i] + Vector3.Distance(nodes[i], end); }
                if (current < 0) break;
                if (current == 1)
                {
                    reversed.Clear(); for (int i = 1; i >= 0; i = parent[i]) reversed.Add(i);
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
            // Keep the mature ground/shore planner for winding banks and land passages.
            var result = ground.FindPath(GroundProfile(profile), start, end, permissions, fallback);
            if (result != CreaturePathResult.Complete) return result;
            route.Add(new CreatureWaypoint(start));
            for (int i = 1; i < fallback.Count; i++)
            {
                var waypoint = fallback[i]; var p = waypoint.Position;
                p.y = Mathf.Lerp(start.y, end.y, i / (float)Mathf.Max(1, fallback.Count - 1));
                p = Project(profile.Species, p);
                AddBankTransition(profile, route[route.Count - 1].Position, p, route);
                route.Add(new CreatureWaypoint(p, waypoint.Passage));
            }
            if (route.Count == 1) route.Add(new CreatureWaypoint(end));
            else route[route.Count - 1] = new CreatureWaypoint(end, route[route.Count - 1].Passage);
            return result;
        }
        private void Add(CreatureTravelProfile profile, Vector3 p)
        {
            if (nodes.Count >= profile.Species.Aquatic.navigationMaximumNodes || !PointClear(profile, p)) return;
            foreach (var existing in nodes) if ((existing - p).sqrMagnitude < .04f) return;
            nodes.Add(p);
        }
        private void AddBankTransition(CreatureTravelProfile profile, Vector3 from, Vector3 to, List<CreatureWaypoint> route)
        {
            bool startsInWater = Deep(from);
            if (startsInWater == Deep(to)) return;
            var a = from; var b = to;
            for (int i = 0; i < 14; i++)
            {
                var middle = (a + b) * .5f;
                if (Deep(middle) == startsInWater) a = middle; else b = middle;
            }
            var water = startsInWater ? a : b;
            var bank = Project(profile.Species, startsInWater ? b : a);
            water.y = bank.y;
            if (!PointClear(profile, water)) return;
            if (startsInWater) { route.Add(new CreatureWaypoint(water)); route.Add(new CreatureWaypoint(bank)); }
            else { route.Add(new CreatureWaypoint(bank)); route.Add(new CreatureWaypoint(water)); }
        }
    }
}
