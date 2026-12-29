using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        // Habitat queries for food, shelter and prey must respect direction. Never enlarge the
        // shared walking region in place or a creature below would also see resources above.
        private readonly Dictionary<(HashSet<Vector2Int>, float, bool), HashSet<Vector2Int>> cliffHabitat
            = new Dictionary<(HashSet<Vector2Int>, float, bool), HashSet<Vector2Int>>();

        private HashSet<Vector2Int> IncludeCliffHabitat(CreatureAgent actor, HashSet<Vector2Int> local, bool abilities)
        {
            if (CliffPermissions(actor) == CreaturePassage.None || local.Count == 0) return local;
            bool climb = actor.Definition.canClimbWoodenFences;
            float radius = TravelProfile(actor).Radius;
            var key = (local, radius, climb);
            if (cliffHabitat.TryGetValue(key, out var region)) return region;
            region = local;
            bool expanded;
            do
            {
                expanded = false;
                foreach (var rim in grid.Terrain.CliffDrops)
                foreach (var foot in rim.Value)
                {
                    bool above = region.Contains(rim.Key);
                    if (!above && !climb || above == region.Contains(foot)) continue;
                    if (!movementGeometry.CliffClear(grid.CellCenter(rim.Key), grid.CellCenter(foot), radius)) continue;
                    var other = above ? foot : rim.Key;
                    var extension = abilities ? AbilityRegionOnLevel(actor, other) : StrictRegionOnLevel(actor, other);
                    if (!extension.Contains(other)) continue;
                    if (region == local) region = new HashSet<Vector2Int>(local);
                    region.UnionWith(extension);
                    expanded = true;
                }
            } while (expanded);
            return cliffHabitat[key] = region;
        }

        private CreaturePassage CliffPermissions(CreatureAgent actor)
        {
            if (grid.Terrain?.HasCliffs != true || FlightEnabled(actor) || actor.Definition.Aquatic.waterOnly
                || actor.ExternallyControlled) return CreaturePassage.None;
            return actor.Definition.canClimbWoodenFences
                ? CreaturePassage.Drop | CreaturePassage.ScaleCliff : CreaturePassage.Drop;
        }

        // A terrain edit or a restored position can leave a walker on a newly steep face.
        private bool TrySlideFromCliff(CreatureAgent actor)
        {
            if (grid.Terrain?.IsCliff(actor.Cell) != true || CliffPermissions(actor) == CreaturePassage.None
                || actor.Motion.ActivePassage != null || actor.InBurrow || actor.Elevation != 0
                || actor.AttractionPoseControlled || grid.Habitat.IsWater(actor.Cell)) return false;
            var from = actor.transform.position;
            Vector3 destination = from;
            foreach (var direction in cliffDirections)
            {
                if (!grid.Terrain.TryCliffFoot(actor.Cell, direction, out var foot)) continue;
                var point = grid.CellCenter(foot);
                if (point.y + actor.Definition.bodyScale.y >= destination.y
                    || !movementGeometry.CliffClear(from, point, TravelProfile(actor).Radius)) continue;
                destination = point;
            }
            if (destination == from) return false;
            FinishSegment(actor);
            actor.Activity = CreatureActivity.Wandering;
            return BeginCliffTraversal(actor, new CreaturePassageLink(actor.Cell, from, destination, CreaturePassage.Drop));
        }

        private static readonly Vector2Int[] cliffDirections =
            { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        private bool BeginCliffTraversal(CreatureAgent actor, CreaturePassageLink passage)
        {
            var motion = actor.Motion;
            var from = actor.transform.position;
            var to = grid.ProjectToGround(passage.Exit, actor.Definition.bodyScale.y);
            bool climb = passage.Passage == CreaturePassage.ScaleCliff;
            if ((CliffPermissions(actor) & passage.Passage) == 0 || climb != (to.y > from.y)
                || !grid.GroundWalkable(grid.WorldToCell(to))
                || !movementGeometry.CliffClear(from, to, TravelProfile(actor).Radius)) return false;
            motion.ActivePassage = passage;
            motion.TraversalStart = from;
            motion.TraversalEnd = to;
            motion.CliffTime = 0;
            motion.CliffTerrainRevision = grid.Terrain.Revision;
            motion.CliffFenceRevision = fences.Revision;
            float height = Mathf.Abs(to.y - from.y);
            motion.CliffDuration = climb ? Mathf.Max(.5f, height * actor.Definition.fenceClimbSeconds / 3)
                : Mathf.Max(.35f, Mathf.Sqrt(2 * height / 9.81f) / .7f);
            var direction = to - from;
            direction.y = 0;
            if (direction.sqrMagnitude > .001f) actor.transform.rotation = Quaternion.LookRotation(direction);
            motion.Velocity = Vector3.zero;
            return true;
        }

        private bool TickCliffTraversal(CreatureAgent actor, float dt)
        {
            var motion = actor.Motion;
            if (motion.CliffTerrainRevision != grid.Terrain.Revision || motion.CliffFenceRevision != fences.Revision)
            {
                FinishSegment(actor);
                GroundActor(actor);
                actor.DecisionTimer = 0;
                return true;
            }
            motion.CliffTime += dt;
            float t = Mathf.Clamp01(motion.CliffTime / motion.CliffDuration);
            bool climb = motion.ActivePassage.Passage == CreaturePassage.ScaleCliff;
            var from = motion.TraversalStart;
            var to = motion.TraversalEnd;
            // Keep the body on the exposed side of the lip while it gains or loses height.
            float travel = climb ? t * t * t : 1 - (1 - t) * (1 - t);
            var point = Vector3.Lerp(from, to, travel);
            float fall = Mathf.Clamp01((t - .3f) / .7f);
            point.y = Mathf.Max(grid.GroundHeight(point) + actor.Definition.bodyScale.y,
                Mathf.Lerp(from.y, to.y, climb ? Mathf.Min(1, t / .8f) : fall * fall));
            actor.transform.position = point;
            actor.Cell = grid.WorldToCell(point);
            if (t >= 1)
            {
                CompleteWorldPassage(actor);
                actor.DecisionTimer = 0;
            }
            return true;
        }

        private bool IsCliffPerch(Vector2Int site) => grid.Terrain != null && grid.Terrain.CliffDrops.ContainsKey(site)
            && grid.GroundWalkable(site) && !grid.Habitat.HasTankFloor(site)
            && grid.ContentAt(site) != BuildCellContent.Building && environment.TreesAt(site) == 0;

        // A short stop during free flight does not replace a required nest or other sleeping site.
        private bool TryCliffRest(CreatureAgent actor)
        {
            if (!FlightEnabled(actor) || grid.Terrain?.HasCliffs != true || Random.value > .35f) return false;
            var state = FlightState(actor);
            if (state.BuildingNest.HasValue || state.HuntPhase != AerialHuntPhase.None) return false;
            if (!FindStonePerch(actor, true, out var site, cliffsOnly: true)) return false;
            return PlanAir(actor, StonePerchPosition(actor, site), true);
        }
    }
}
