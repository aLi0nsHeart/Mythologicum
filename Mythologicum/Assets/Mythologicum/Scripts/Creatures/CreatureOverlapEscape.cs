using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    // Frozen at the start of a local escape. Only the original overlap is exempt;
    // new obstacles and every containment edge remain solid.
    internal sealed class CreatureOverlapEscape
    {
        internal Vector3 Origin, Target;
        internal readonly HashSet<Vector2Int> Footprint = new HashSet<Vector2Int>();
        internal readonly List<Collider> Colliders = new List<Collider>();
    }

    internal sealed partial class CreatureNavigationGeometry
    {
        private readonly Collider[] escapeOverlaps = new Collider[24];

        internal CreatureOverlapEscape CaptureOverlap(CreatureTravelProfile profile, Vector3 origin, ParkBuildingNetwork buildings)
        {
            var escape = new CreatureOverlapEscape { Origin = origin };
            var cell = grid.WorldToCell(origin);
            if (!grid.Contains(cell)) return null;
            if (grid.ContentAt(cell) == BuildCellContent.Building)
            {
                escape.Footprint.Add(cell);
                foreach (var record in buildings.Records)
                {
                    bool contains = false;
                    foreach (var occupied in record.Footprint.Cells()) if (occupied == cell) { contains = true; break; }
                    if (!contains) continue;
                    foreach (var occupied in record.Footprint.Cells()) escape.Footprint.Add(occupied);
                    break;
                }
            }
            int count = Physics.OverlapSphereNonAlloc(EscapeBodyCenter(profile, origin), profile.Radius, escapeOverlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == escapeOverlaps.Length) return null;
            for (int i = 0; i < count; i++)
            {
                var collider = escapeOverlaps[i];
                if (collider.GetComponentInParent<RuntimeGroundMesh>() != null
                    || collider.GetComponentInParent<FenceSegment>() != null
                    || collider.GetComponentInParent<CreatureAgent>() != null) continue;
                escape.Colliders.Add(collider);
            }
            return escape.Footprint.Count > 0 || escape.Colliders.Count > 0 ? escape : null;
        }

        private Vector3 EscapeBodyCenter(CreatureTravelProfile profile, Vector3 point)
        {
            if (!grid.Habitat.IsWater(grid.WorldToCell(point)))
                point.y = Surface(profile, point).y + profile.Radius;
            return point + Vector3.up * .05f;
        }

        internal bool EscapeDestinationClear(CreatureTravelProfile profile, Vector3 point)
        {
            if (!CanStand(profile, point)) return false;
            int count = Physics.OverlapSphereNonAlloc(EscapeBodyCenter(profile, point), profile.Radius, escapeOverlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == escapeOverlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (escapeOverlaps[i].GetComponentInParent<RuntimeGroundMesh>() == null
                    && escapeOverlaps[i].GetComponentInParent<CreatureAgent>() == null) return false;
            return true;
        }

        internal bool EscapeClear(CreatureTravelProfile profile, CreatureOverlapEscape escape, Vector3 to)
        {
            var from = escape.Origin;
            float distance = Vector3.Distance(from, to);
            if (SweepFence(profile, from, to, profile.Radius, out _, out _, out _)) return false;
            int samples = Mathf.Max(1, Mathf.CeilToInt(distance / Mathf.Max(.05f, profile.Radius * .5f)));
            bool leftFootprint = false;
            bool water = grid.Habitat.IsWater(grid.WorldToCell(from));
            for (int i = 0; i <= samples; i++)
            {
                var point = Vector3.Lerp(from, to, (float)i / samples); var cell = grid.WorldToCell(point);
                if (!grid.Contains(cell) || grid.Habitat.IsWater(cell) != water) return false;
                if (water)
                {
                    if (profile.Medium == CreatureTravelMedium.Ground || grid.Habitat.WaterDepth(cell) < profile.MinimumWaterDepth) return false;
                    float floor = grid.GroundHeight(point) + profile.Species.bodyScale.y + profile.Species.Aquatic.bottomClearance;
                    float top = profile.Species.Aquatic.SwimmingHeight(grid, point, profile.Species.bodyScale.y);
                    if (point.y < floor - .025f || point.y > Mathf.Max(floor, top) + .025f) return false;
                }
                else
                {
                    if (profile.Medium == CreatureTravelMedium.Water) return false;
                    float horizontal = new Vector2(point.x - from.x, point.z - from.z).magnitude;
                    if (Mathf.Abs(Surface(profile, point).y - Surface(profile, from).y)
                        > .3f + Mathf.Tan(MaximumWalkSlope * Mathf.Deg2Rad) * horizontal) return false;
                }
                if (grid.ContentAt(cell) == BuildCellContent.Building)
                { if (leftFootprint || !escape.Footprint.Contains(cell)) return false; }
                else leftFootprint = true;
            }
            var start = EscapeBodyCenter(profile, from); var delta = to - from;
            // An escape can move outwards/tangentially, never farther into a prop.
            foreach (var collider in escape.Colliders)
                if (collider != null && Vector3.Dot(delta, start - collider.bounds.center) < -.001f) return false;
            if (distance < .00001f) return true;
            int hits = Physics.SphereCastNonAlloc(start, profile.Radius, delta / distance, motionHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == motionHits.Length) return false;
            for (int i = 0; i < hits; i++)
            {
                var collider = motionHits[i].collider;
                if (escape.Colliders.Contains(collider) || collider.GetComponentInParent<RuntimeGroundMesh>() != null
                    || collider.GetComponentInParent<CreatureAgent>() != null) continue;
                return false;
            }
            return true;
        }
    }
}
