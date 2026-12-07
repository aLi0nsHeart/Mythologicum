using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private readonly List<CreatureWaypoint> movementScratch = new List<CreatureWaypoint>();
        private static readonly float[] fleeAngles = { 0, 30, -30, 60, -60, 90, -90, 120, -120, 180 };
        private CreatureTravelProfile TravelProfile(CreatureAgent actor)
        {
            var species = actor.Definition;
            var medium = species.Flight.canFly ? CreatureTravelMedium.Air : species.Aquatic.canSwim
                ? (species.Aquatic.waterOnly ? CreatureTravelMedium.Water : CreatureTravelMedium.Amphibious) : CreatureTravelMedium.Ground;
            float band = Mathf.Max(.05f, simulation.navigationRadiusBand);
            float radius = Mathf.Ceil(Mathf.Max(simulation.navigationMinimumRadius,
                Mathf.Max(species.bodyScale.x, species.bodyScale.z) * .5f) / band) * band;
            float depth = medium == CreatureTravelMedium.Amphibious || medium == CreatureTravelMedium.Water
                ? (species.Aquatic.canWadeShallows && !species.Aquatic.waterOnly ? 0 : Mathf.Ceil(species.Aquatic.minimumSwimDepth * 10) / 10f) : 0;
            return new CreatureTravelProfile(medium, radius, depth, medium == CreatureTravelMedium.Air ? species : null);
        }
        private CreaturePassage PassagePermissions(CreatureAgent actor, bool walkingOnly)
        {
            if (walkingOnly) return CreaturePassage.None;
            CreaturePassage result = CreaturePassage.None;
            if (CanClimbForNeeds(actor)) result |= CreaturePassage.Climb;
            if (CanPhase(actor)) result |= CreaturePassage.Phase;
            if (CanBurrow(actor)) result |= CreaturePassage.Burrow;
            if (CanAttackFences(actor)) result |= CreaturePassage.Break;
            return result;
        }
        // Resource placement remains grid-authored. Only the boundary adapter
        // translates a resource anchor; neither the planner nor the motor sees a cell route.
        private bool SetGoal(CreatureAgent actor, Vector2Int resource, bool walkingOnly = false)
            => SetDestination(actor, GroundPosition(actor, resource), resource, walkingOnly);
        private bool SetGoal(CreatureAgent actor, Vector3 position, bool walkingOnly = false)
            => SetDestination(actor, position, grid.WorldToCell(position), walkingOnly);
        private bool SetDestination(CreatureAgent actor, Vector3 destination, Vector2Int resource, bool walkingOnly)
        {
            var motion = actor.Motion;
            var permissions = PassagePermissions(actor, walkingOnly);
            bool near = motion.Destination.HasValue && HorizontalDistance(motion.Destination.Value, destination) <= simulation.navigationDestinationTolerance;
            if (motion.Path.Count > 0 && motion.Permissions == permissions && near) return true;
            motion.RequestWalkingOnly = walkingOnly; motion.Permissions = permissions;
            motion.Destination = destination; actor.Goal = resource;
            var profile = TravelProfile(actor);
            using var routeProfile = Profiles.Route.Auto();
            var result = pathfinder.FindPath(profile, actor.transform.position, destination, CreaturePassage.None, movementScratch);
            if (result == CreaturePathResult.Unreachable && permissions != CreaturePassage.None)
                result = pathfinder.FindPath(profile, actor.transform.position, destination, permissions, movementScratch);
            motion.Result = result; motion.Revision = pathfinder.Revision;
            motion.ReplanAfter = time + Mathf.Max(.05f, simulation.navigationReplanSeconds);
            if (result == CreaturePathResult.Complete)
            {
                motion.Path.Replace(movementScratch);
                // Starting at the current position is a zero-length waypoint, not a return to a tile centre.
                SkipReachedWaypoints(actor);
                return true;
            }
            motion.Path.Clear();
            if (result == CreaturePathResult.Pending) return true;
            motion.Destination = null; actor.Goal = null; return false;
        }
        private void SkipReachedWaypoints(CreatureAgent actor)
        {
            while (actor.Motion.Path.Count > 0 && actor.Motion.Path[0].Passage == null
                && HorizontalDistance(actor.transform.position, actor.Motion.Path[0].Position) <= WaypointTolerance(actor)) actor.Motion.Path.Advance();
        }
        private float WaypointTolerance(CreatureAgent actor) => actor.Motion.Path.Count == 1
            ? Mathf.Max(.005f, simulation.navigationArrivalDistance) : .0001f;
        private void Move(CreatureAgent actor, float dt)
        {
            if (actor.Activity == CreatureActivity.Attacking || actor.Activity == CreatureActivity.Feeding
                || actor.Activity == CreatureActivity.Grazing || actor.Activity == CreatureActivity.Sleeping
                || actor.Activity == CreatureActivity.ClimbingTree || actor.Activity == CreatureActivity.DescendingTree
                || actor.Activity == CreatureActivity.ClimbingFence || actor.Activity == CreatureActivity.FailedClimb
                || actor.Activity == CreatureActivity.FailedFlight || actor.Activity == CreatureActivity.FailedPhase
                || BurrowTraversal(actor.Activity) || actor.Activity == CreatureActivity.AttackingFence
                || actor.Activity == CreatureActivity.PhasingFence || actor.Activity == CreatureActivity.EnteringGrave
                || actor.Activity == CreatureActivity.LeavingGrave || actor.Activity == CreatureActivity.Scaring
                || actor.Activity == CreatureActivity.Socializing) return;
            bool running = actor.Activity == CreatureActivity.Fleeing || actor.Activity == CreatureActivity.Hunting;
            float speed = running ? actor.Definition.runSpeed : actor.Definition.walkSpeed
                * Mathf.Lerp(1, actor.Definition.agitatedSpeedMultiplier, actor.Wellbeing.Agitation);
            if (actor.Definition.Aquatic.canSwim && IsSwimming(actor)) speed = actor.Definition.Aquatic.swimSpeed;
            speed = StalkingSpeed(actor, FlightSpeed(actor, running, speed));
            FollowWorldPath(actor, speed, dt, true);
        }
        private void FollowWorldPath(CreatureAgent actor, float speed, float dt, bool allowPassages)
        {
            var motion = actor.Motion;
            if (motion.Result == CreaturePathResult.Pending && motion.Destination.HasValue && time >= motion.ReplanAfter)
            {
                Vector3 destination = motion.Destination.Value;
                SetDestination(actor, destination, actor.Goal ?? grid.WorldToCell(destination), motion.RequestWalkingOnly);
            }
            if (motion.Path.Count == 0 || PauseForFlightTakeoff(actor)) return;
            float distance = Mathf.Max(0, speed * dt);
            int budget = motion.Path.Count + 1;
            while (motion.Path.Count > 0 && budget-- > 0)
            {
                var next = motion.Path[0];
                if (next.Passage != null && next.Passage.Identity is FenceEdge edge && fences.HasFence(edge))
                {
                    if (!allowPassages || (PassagePermissions(actor, false) & next.Passage.Passage) == 0)
                    { FinishFenceAttempt(actor, "creature.escape.blocked_by_a_fence"); return; }
                    motion.ActivePassage = next.Passage;
                    motion.TraversalStart = actor.transform.position;
                    motion.TraversalEnd = ProjectAquaticPosition(actor, next.Position);
                    Vector3 middle = fences.Center(edge);
                    bool fromA = edge.AlongX ? actor.transform.position.z >= middle.z : actor.transform.position.x >= middle.x;
                    actor.Cell = fromA ? edge.CellA : edge.CellB;
                    BeginBarrierAttempt(actor, edge, fromA ? edge.CellB : edge.CellA);
                    return;
                }
                Vector3 target = ProjectAquaticPosition(actor, next.Position);
                float remaining = Vector3.Distance(actor.transform.position, target);
                // Corridor corners are geometric constraints. Consuming one early
                // cuts through an obstacle, causing an endless corner/replan loop.
                float tolerance = WaypointTolerance(actor);
                if (remaining <= tolerance) { motion.Path.Advance(); continue; }
                if (distance <= 0) break;
                Vector3 proposed = Vector3.MoveTowards(actor.transform.position, target, distance);
                proposed = ProjectAquaticPosition(actor, proposed);
                if (!pathfinder.CanTravel(TravelProfile(actor), actor.transform.position, proposed))
                {
                    // Keep the exact world position. Never snap backwards to a tile centre.
                    motion.Path.Clear(); motion.Result = CreaturePathResult.Pending;
                    motion.ReplanAfter = time + Mathf.Max(.05f, simulation.navigationReplanSeconds);
                    return;
                }
                Vector3 direction = proposed - actor.transform.position; direction.y = 0;
                if (direction.sqrMagnitude > .000001f) actor.transform.rotation = Quaternion.LookRotation(direction);
                float travelled = Vector3.Distance(actor.transform.position, proposed);
                actor.transform.position = proposed; actor.Cell = grid.WorldToCell(proposed);
                distance = Mathf.Max(0, distance - travelled);
                if (HorizontalDistance(proposed, target) <= tolerance) motion.Path.Advance(); else break;
            }
        }
        private void CompleteWorldPassage(CreatureAgent actor)
        {
            if (actor.Motion.ActivePassage == null)
            {
                actor.Cell = actor.TraversalTo; actor.transform.position = GroundPosition(actor, actor.Cell); return;
            }
            actor.transform.position = actor.Motion.TraversalEnd;
            actor.Cell = grid.WorldToCell(actor.transform.position);
            if (actor.Motion.Path.Count > 0 && actor.Motion.Path[0].Passage != null) actor.Motion.Path.Advance();
            actor.Motion.ActivePassage = null;
        }
        private Vector3 PassageStart(CreatureAgent actor) => actor.Motion.ActivePassage != null
            ? actor.Motion.TraversalStart : GroundPosition(actor, actor.TraversalFrom);
        private Vector3 PassageEnd(CreatureAgent actor) => actor.Motion.ActivePassage != null
            ? actor.Motion.TraversalEnd : GroundPosition(actor, actor.TraversalTo);
        private Vector3 PursuitPosition(CreatureAgent prey) => prey.transform.position;
        private void Flee(CreatureAgent actor)
        {
            float safe = actor.Definition.fleeSafeDistance;
            if (actor.MovementWaypointCount > 0 && actor.Motion.Destination.HasValue
                && HorizontalDistance(actor.Motion.Destination.Value, actor.LastDanger) >= safe) return;
            Vector3 away = actor.transform.position - actor.LastDanger; away.y = 0;
            float current = away.magnitude;
            if (away.sqrMagnitude < .00001f) away = actor.transform.forward; else away.Normalize();
            float distance = Mathf.Max(TravelProfile(actor).Radius * 2, safe - current + actor.Definition.interactionRange);
            for (int pass = 0; pass < 2; pass++)
                for (int scale = 0; scale < 3; scale++)
                    foreach (float angle in fleeAngles)
                    {
                        Vector3 target = actor.transform.position + Quaternion.Euler(0, angle, 0) * away * (distance / (1 << scale));
                        if (HorizontalDistance(target, actor.LastDanger) <= current + simulation.navigationArrivalDistance
                            || !movementGeometry.CanStand(TravelProfile(actor), target)) continue;
                        if (SetGoal(actor, target, pass == 0)) return;
                    }
            if (!actor.Motion.Destination.HasValue || HorizontalDistance(actor.Motion.Destination.Value, actor.LastDanger) <= current)
                FinishSegment(actor);
        }
        // Habitat measurements can still sample authored cells. A creature on a
        // clear part of a partially obstructed cell must not lose all habitat area
        // simply because that cell's centre happens to contain a rock.
        private Vector2Int HabitatSampleOrigin(CreatureAgent actor, CreatureNavigation samples)
        {
            if (samples.IsWalkable(actor.Cell)) return actor.Cell;
            Vector2Int best = actor.Cell; float distance = float.PositiveInfinity;
            for (int z = -1; z <= 1; z++) for (int x = -1; x <= 1; x++)
            {
                var cell = actor.Cell + new Vector2Int(x, z);
                if (!samples.IsWalkable(cell)) continue;
                var point = grid.CellCenter(cell); float cost = HorizontalDistance(actor.transform.position, point);
                if (cost < distance && CanReachWorld(actor, point)) { distance = cost; best = cell; }
            }
            return best;
        }
        private bool CanReachWorld(CreatureAgent actor, Vector3 point)
            => pathfinder.FindPath(TravelProfile(actor), actor.transform.position, point,
                CreaturePassage.None, movementScratch) == CreaturePathResult.Complete;
        private bool WorldLineClear(Vector3 from, Vector3 to)
        {
            if (Physics.Linecast(from, to, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / Mathf.Max(.1f, simulation.navigationSightSpacing)));
            for (int i = 0; i <= steps; i++)
            {
                var point = Vector3.Lerp(from, to, (float)i / steps);
                if (grid.ContentAt(grid.WorldToCell(point)) == BuildCellContent.Building || grid.GroundHeight(point) > point.y + .01f) return false;
            }
            return true;
        }
        private bool TryWanderWorld(CreatureAgent actor, bool stayInWater)
        {
            float radius = Mathf.Max(.1f, actor.Definition.Behaviour.wanderRadiusMetres);
            for (int attempt = 0; attempt < 8; attempt++)
            {
                var offset = UnityEngine.Random.insideUnitCircle * radius;
                var target = actor.transform.position + new Vector3(offset.x, 0, offset.y);
                if (offset.sqrMagnitude < simulation.navigationDestinationTolerance * simulation.navigationDestinationTolerance) continue;
                if (stayInWater && !actor.Definition.Aquatic.IsSwimmable(grid, grid.WorldToCell(target))) continue;
                if (!movementGeometry.CanStand(TravelProfile(actor), target)) continue;
                if (SetGoal(actor, target, true)) return true;
            }
            return false;
        }
    }
}
