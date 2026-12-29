using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Mythologicum
{
    /// <summary>Runtime world-space navigation. No cell graph, cardinal neighbours or construction route finder.</summary>
    internal sealed class CreatureNavMeshPathfinder : ICreaturePathfinder, IDisposable
    {
        private readonly CreatureNavigationGeometry geometry;
        private readonly CreatureSimulationDefinition tuning;
        private readonly Dictionary<CreatureTravelProfile, SurfaceData> surfaces = new Dictionary<CreatureTravelProfile, SurfaceData>();
        private readonly NavMeshPath path = new NavMeshPath();
        private Vector3[] cornerBuffer = new Vector3[32];
        private float changedAt;
        private int lastTickFrame = -1;
        public int Revision => geometry.Revision;
        public int SurfaceCount => surfaces.Count;
        private sealed class SurfaceData
        {
            public CreatureTravelProfile profile;
            public NavMeshBuildSettings settings;
            public NavMeshData data;
            public NavMeshDataInstance instance;
            public AsyncOperation pending;
            public Mesh mesh;
            public int meshRevision = -1;
            public int revision = -1, bakingRevision;
            public readonly List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
            public readonly List<NavMeshLinkInstance> links = new List<NavMeshLinkInstance>();
            public readonly List<CreaturePassageLink> passages = new List<CreaturePassageLink>();
        }
        public CreatureNavMeshPathfinder(CreatureNavigationGeometry geometry, CreatureSimulationDefinition tuning)
        { this.geometry = geometry; this.tuning = tuning; }

        public void Tick()
        {
            bool changed = geometry.Refresh();
            if (changed) changedAt = Time.realtimeSinceStartup;
            if (!changed && lastTickFrame == Time.frameCount) return;
            lastTickFrame = Time.frameCount;
            bool started = false;
            foreach (var surface in surfaces.Values)
            {
                if (surface.pending != null && surface.pending.isDone)
                {
                    surface.pending = null; surface.revision = surface.bakingRevision;
                    RebuildPassages(surface);
                }
                if (!started && surface.pending == null && surface.revision != Revision
                    && Time.realtimeSinceStartup >= changedAt + tuning.navigationRebuildDelay)
                { Build(surface); started = true; }
            }
        }
        private SurfaceData Get(CreatureTravelProfile profile)
        {
            if (surfaces.TryGetValue(profile, out var surface)) return surface;
            var settings = NavMesh.CreateSettings();
            settings.agentRadius = profile.Radius + tuning.navigationClearancePadding;
            settings.agentHeight = Mathf.Max(.8f, profile.Radius * 2 + .1f);
            settings.agentClimb = .3f; settings.agentSlope = profile.Medium == CreatureTravelMedium.Air ? 89 : geometry.MaximumWalkSlope;
            settings.minRegionArea = 0; settings.overrideVoxelSize = true;
            settings.voxelSize = Mathf.Max(.02f, Mathf.Min(tuning.navigationVoxelSize, profile.Radius * .5f));
            settings.overrideTileSize = true; settings.tileSize = 64;
            surface = new SurfaceData { profile = profile, settings = settings, data = new NavMeshData(settings.agentTypeID) { hideFlags = HideFlags.HideAndDontSave } };
            surface.instance = NavMesh.AddNavMeshData(surface.data);
            surfaces.Add(profile, surface);
            // Tick exports at most one waiting surface each frame. A mass spawn or
            // restored park must not bake every species profile in one request.
            return surface;
        }
        private void Build(SurfaceData surface)
        {
            if (surface.meshRevision != geometry.SurfaceRevision)
            {
                if (surface.mesh != null) UnityEngine.Object.Destroy(surface.mesh);
                surface.mesh = null; surface.meshRevision = geometry.SurfaceRevision;
            }
            // Preserve source mesh identity when only fences/props change, so the
            // incremental native bake can keep unaffected navigation tiles.
            surface.mesh = geometry.Collect(surface.profile, surface.sources, surface.mesh);
            surface.bakingRevision = Revision;
            surface.pending = NavMeshBuilder.UpdateNavMeshDataAsync(surface.data, surface.settings, surface.sources, geometry.Bounds);
        }
        private static int Area(CreaturePassage passage) => passage == CreaturePassage.Climb ? 3
            : passage == CreaturePassage.Phase ? 4 : passage == CreaturePassage.Burrow ? 5
            : passage == CreaturePassage.Drop ? 7 : passage == CreaturePassage.ScaleCliff ? 8 : 6;
        private static int Mask(CreaturePassage permissions)
        {
            int mask = 1;
            if ((permissions & CreaturePassage.Climb) != 0) mask |= 1 << 3;
            if ((permissions & CreaturePassage.Phase) != 0) mask |= 1 << 4;
            if ((permissions & CreaturePassage.Burrow) != 0) mask |= 1 << 5;
            if ((permissions & CreaturePassage.Break) != 0) mask |= 1 << 6;
            if ((permissions & CreaturePassage.Drop) != 0) mask |= 1 << 7;
            if ((permissions & CreaturePassage.ScaleCliff) != 0) mask |= 1 << 8;
            return mask;
        }
        private static NavMeshQueryFilter Filter(SurfaceData surface, CreaturePassage permissions)
            => new NavMeshQueryFilter { agentTypeID = surface.settings.agentTypeID, areaMask = Mask(permissions) };
        private void RebuildPassages(SurfaceData surface)
        {
            foreach (var link in surface.links) if (NavMesh.IsLinkValid(link)) NavMesh.RemoveLink(link);
            surface.links.Clear(); surface.passages.Clear();
            if (surface.revision != Revision) return;
            var filter = Filter(surface, CreaturePassage.None);
            foreach (var passage in geometry.Passages(surface.profile))
            {
                float range = Mathf.Max(.15f, tuning.navigationProjectionDistance);
                if (!NavMesh.SamplePosition(passage.Entry, out var a, range, filter)
                    || !NavMesh.SamplePosition(passage.Exit, out var b, range, filter)) continue;
                var axis = passage.Exit - passage.Entry; axis.y = 0;
                var center = (passage.Entry + passage.Exit) * .5f;
                if (Vector3.Dot(a.position - center, axis) >= 0 || Vector3.Dot(b.position - center, axis) <= 0) continue;
                if (passage.IsCliff && !geometry.CliffClear(a.position, b.position, surface.profile.Radius)) continue;
                var link = NavMesh.AddLink(new NavMeshLinkData { startPosition = a.position, endPosition = b.position,
                    agentTypeID = surface.settings.agentTypeID, bidirectional = !passage.IsCliff, width = 0,
                    area = Area(passage.Passage), costModifier = passage.Passage == CreaturePassage.Break ? 30 : 3 });
                if (!NavMesh.IsLinkValid(link)) continue;
                surface.links.Add(link);
                surface.passages.Add(new CreaturePassageLink(passage.Identity, a.position, b.position, passage.Passage));
            }
        }

        public CreaturePathResult FindPath(CreatureTravelProfile profile, Vector3 start, Vector3 destination,
            CreaturePassage permissions, List<CreatureWaypoint> result)
        {
            result.Clear(); Tick();
            if (!geometry.CanStand(profile, destination)) return CreaturePathResult.Unreachable;
            var surface = Get(profile);
            if (surface.revision != Revision) return CreaturePathResult.Pending;
            var filter = Filter(surface, permissions);
            float range = Mathf.Max(.1f, tuning.navigationProjectionDistance);
            if (!NavMesh.SamplePosition(geometry.Surface(profile, start), out var a, range + profile.Radius, filter)
                || !NavMesh.SamplePosition(geometry.Surface(profile, destination), out var b, range, filter)
                || !NavMesh.CalculatePath(a.position, b.position, filter, path)
                || path.status != NavMeshPathStatus.PathComplete) return CreaturePathResult.Unreachable;
            int cornerCount = path.GetCornersNonAlloc(cornerBuffer);
            // A full buffer may mean truncation. Grow and retry rather than
            // losing the end of a long route through a complicated enclosure.
            while (cornerCount >= cornerBuffer.Length)
            { Array.Resize(ref cornerBuffer, cornerBuffer.Length * 2); cornerCount = path.GetCornersNonAlloc(cornerBuffer); }
            if (cornerCount == 0) return CreaturePathResult.Unreachable;
            // Sampling can find a nearby free polygon even when the requested point
            // is inside an obstacle's clearance margin. That is not exact arrival.
            var endpoint = geometry.Surface(profile, destination);
            var sampledEnd = geometry.Surface(profile, b.position);
            if (geometry.FirstFence(sampledEnd, endpoint, out var endFence, out _) && geometry.Blocks(profile, endFence)
                || !geometry.ClearMotion(profile, sampledEnd, endpoint, profile.Radius)) return CreaturePathResult.Unreachable;
            Vector3 previous = start;
            for (int i = 0; i < cornerCount; i++)
            {
                var corner = cornerBuffer[i];
                // A cliff link is directional. Match both native endpoints, including their heights.
                CreaturePassageLink cliff = null;
                if ((permissions & (CreaturePassage.Drop | CreaturePassage.ScaleCliff)) != 0)
                    foreach (var candidate in surface.passages)
                        if (candidate.IsCliff && (candidate.Passage & permissions) != 0
                            && (candidate.Entry - previous).sqrMagnitude < .04f && (candidate.Exit - corner).sqrMagnitude < .04f)
                        { cliff = candidate; break; }
                if (cliff == null && geometry.FirstFence(previous, corner, out var edge, out _) && geometry.Blocks(profile, edge))
                {
                    CreaturePassageLink chosen = null;
                    foreach (var candidate in surface.passages)
                    {
                        if (!Equals(candidate.Identity, edge) || (candidate.Passage & permissions) == 0) continue;
                        if (chosen == null || PassagePriority(candidate.Passage) < PassagePriority(chosen.Passage)) chosen = candidate;
                    }
                    if (chosen == null) { result.Clear(); return CreaturePathResult.Unreachable; }
                    bool reverse = (previous - chosen.Exit).sqrMagnitude < (previous - chosen.Entry).sqrMagnitude;
                    if (reverse) chosen = new CreaturePassageLink(chosen.Identity, chosen.Exit, chosen.Entry, chosen.Passage);
                    Add(result, new CreatureWaypoint(chosen.Entry));
                    Add(result, new CreatureWaypoint(chosen.Exit, chosen));
                }
                Add(result, new CreatureWaypoint(corner, cliff)); previous = corner;
            }
            Add(result, new CreatureWaypoint(endpoint));
            return CreaturePathResult.Complete;
        }
        private static int PassagePriority(CreaturePassage passage) => passage == CreaturePassage.Burrow ? 0
            : passage == CreaturePassage.Phase ? 1 : passage == CreaturePassage.Climb ? 2 : 3;
        private static void Add(List<CreatureWaypoint> result, CreatureWaypoint point)
        {
            if (result.Count > 0 && (result[result.Count - 1].Position - point.Position).sqrMagnitude < .0001f) return;
            result.Add(point);
        }
        public bool CanTravel(CreatureTravelProfile profile, Vector3 from, Vector3 to)
        {
            if (!geometry.CanStand(profile, to)) return false;
            if (geometry.FirstFence(from, to, out var fence, out _) && geometry.Blocks(profile, fence)) return false;
            var surface = Get(profile);
            if (surface.revision < 0) return false;
            if (surface.revision != Revision)
            {
                var delta = to - from; float length = delta.magnitude;
                var start = geometry.Surface(profile, from) + Vector3.up * (profile.Radius + .05f);
                if (length > .0001f && Physics.SphereCast(start, profile.Radius, delta / length, out _, length,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            }
            var filter = Filter(surface, CreaturePassage.None);
            float projection = tuning.navigationProjectionDistance + profile.Radius;
            if (!NavMesh.SamplePosition(geometry.Surface(profile, from), out var a, projection, filter)
                || !NavMesh.SamplePosition(geometry.Surface(profile, to), out var b, projection, filter)) return false;
            if (!NavMesh.Raycast(a.position, b.position, out _, filter)) return true;
            // Recast contour corners can lie on a polygon edge to floating-point
            // precision. A tangent ray may report that edge at distance zero even
            // when its endpoint is on the surface. Validate the short physical
            // sweep instead of endlessly cancelling/replanning at that corner.
            Vector3 tangentDelta = to - from; float tangentLength = tangentDelta.magnitude;
            if (tangentLength < .00001f) return true;
            if (tangentLength > Mathf.Max(profile.Radius, tuning.navigationVoxelSize * 2)
                || HorizontalOffset(b.position, geometry.Surface(profile, to)) > tuning.navigationVoxelSize * .5f) return false;
            int samples = Mathf.Max(1, Mathf.CeilToInt(tangentLength / Mathf.Max(.02f, tuning.navigationVoxelSize * .5f)));
            for (int i = 1; i <= samples; i++) if (!geometry.CanStand(profile, Vector3.Lerp(from, to, (float)i / samples))) return false;
            Vector3 tangentStart = geometry.Surface(profile, from) + Vector3.up * (profile.Radius + .05f);
            return !Physics.SphereCast(tangentStart, profile.Radius, tangentDelta / tangentLength, out _, tangentLength,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }
        private static float HorizontalOffset(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        public void Dispose()
        {
            foreach (var surface in surfaces.Values)
            {
                if (surface.pending != null) NavMeshBuilder.Cancel(surface.data);
                foreach (var link in surface.links) if (NavMesh.IsLinkValid(link)) NavMesh.RemoveLink(link);
                if (surface.instance.valid) surface.instance.Remove();
                if (surface.mesh != null) UnityEngine.Object.Destroy(surface.mesh);
                UnityEngine.Object.Destroy(surface.data); NavMesh.RemoveSettings(surface.settings.agentTypeID);
            }
            surfaces.Clear();
        }
    }
}
