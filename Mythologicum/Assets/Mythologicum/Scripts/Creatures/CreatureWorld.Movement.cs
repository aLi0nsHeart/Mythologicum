using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private readonly List<CreatureWaypoint> movementScratch = new List<CreatureWaypoint>();
        private static readonly float[] fleeAngles = { 0, 30, -30, 60, -60, 90, -90, 120, -120, 180 };
        private CreatureTravelProfile TravelProfile(CreatureAgent actor, Vector3? nestBase = null)
        {
            var species = actor.Definition;
            var medium = species.Flight.canFly ? CreatureTravelMedium.Air : species.Aquatic.canSwim
                ? (species.Aquatic.waterOnly ? CreatureTravelMedium.Water : CreatureTravelMedium.Amphibious) : CreatureTravelMedium.Ground;
            float band = Mathf.Max(.05f, simulation.navigationRadiusBand);
            float radius = Mathf.Ceil(Mathf.Max(simulation.navigationMinimumRadius,
                Mathf.Max(species.bodyScale.x, species.bodyScale.z) * .5f) / band) * band;
            float depth = medium == CreatureTravelMedium.Amphibious || medium == CreatureTravelMedium.Water
                ? (species.Aquatic.canWadeShallows && !species.Aquatic.waterOnly ? 0 : Mathf.Ceil(species.Aquatic.minimumSwimDepth * 10) / 10f) : 0;
            if (medium == CreatureTravelMedium.Air && !nestBase.HasValue
                && (actor.FlightState?.BuildingNest ?? actor.FlightState?.Nest) is Vector2Int site)
                nestBase = grid.Scenery.ResourcePosition(grid, site);
            return new CreatureTravelProfile(medium, radius, depth, medium == CreatureTravelMedium.Air || SwimmingEnabled(actor) ? species : null, nestBase);
        }
        private CreaturePassage PassagePermissions(CreatureAgent actor, bool walkingOnly)
        {
            CreaturePassage result = CliffPermissions(actor);
            if (walkingOnly) return result;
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
            if (actor.Motion.Recovering) return true;
            if (FlightEnabled(actor)) destination = PrepareFlightTarget(actor, destination);
            else if (SwimmingEnabled(actor)) destination = PrepareSwimmingTarget(actor, destination);
            var motion = actor.Motion;
            if (MovementGoalBlocked(actor, destination)) return false;
            motion.LastRequestedGoal = destination;
            var permissions = PassagePermissions(actor, walkingOnly);
            bool near = motion.Destination.HasValue && (FlightEnabled(actor) || SwimmingEnabled(actor) ? Vector3.Distance(motion.Destination.Value, destination) : HorizontalDistance(motion.Destination.Value, destination)) <= simulation.navigationDestinationTolerance;
            if (motion.Path.Count > 0 && motion.Permissions == permissions && near) return true;
            motion.RequestWalkingOnly = walkingOnly; motion.Permissions = permissions;
            motion.ContinuationChecked = false;
            motion.WanderContinuations = 0;
            motion.Destination = destination; actor.Goal = resource;
            var profile = TravelProfile(actor);
            using var routeProfile = Profiles.Route.Auto();
            var terrain = CliffPermissions(actor);
            var result = pathfinder.FindPath(profile, actor.transform.position, destination, terrain, movementScratch);
            if (result == CreaturePathResult.Unreachable && permissions != terrain)
                result = pathfinder.FindPath(profile, actor.transform.position, destination, permissions, movementScratch);
            motion.Result = result; motion.Revision = pathfinder.Revision;
            motion.AwaitingSurface = result == CreaturePathResult.Pending;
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
                && (FlightEnabled(actor) || SwimmingEnabled(actor) && waterNavigation.Deep(actor.transform.position)
                    ? Vector3.Distance(actor.transform.position, actor.Motion.Path[0].Position) : HorizontalDistance(actor.transform.position, actor.Motion.Path[0].Position)) <= WaypointTolerance(actor)) actor.Motion.Path.Advance();
        }
        private float WaypointTolerance(CreatureAgent actor) => Mathf.Max(.005f, simulation.navigationArrivalDistance);
        private CreatureLocomotionProfile LocomotionProfile(CreatureAgent actor)
        {
            var settings = actor.Definition.Locomotion;
            return FlightEnabled(actor) ? settings.flying : IsSwimming(actor) ? settings.swimming : settings.ground;
        }
        private void Move(CreatureAgent actor, float dt)
        {
            var goal = actor.Motion.Destination ?? actor.Motion.LastRequestedGoal;
            bool wasRecovering = actor.Motion.CrowdRecovery.Active;
            bool crowdRecovery = actor.Motion.CrowdRecovery.Tick(actor.transform.position, goal ?? actor.transform.position, dt, RecoverySettings,
                goal.HasValue && RecoveryEligible(actor) && !actor.Motion.AwaitingSurface
                    && (actor.Motion.Path.Count > 0 || actor.Activity == CreatureActivity.Searching));
            if (crowdRecovery && !wasRecovering && !actor.Motion.Recovering && goal.HasValue) TryOverlapEscape(actor, goal.Value);
            if (MoveOverlapEscape(actor, dt)) return;
            if (MoveSocializing(actor,dt)) return;
            if(actor.Activity==CreatureActivity.Drinking||actor.Activity==CreatureActivity.Grazing) {
                actor.Motion.Velocity=Vector3.zero;actor.Motion.DesiredSpeed=actor.Motion.RequestedSpeed=0;return;
            }
            if (FlightEnabled(actor)) { MoveFlying(actor, dt); return; }
            if (SwimmingEnabled(actor) && waterNavigation.Deep(actor.transform.position)) { MoveSwimming(actor, dt); return; }
            RefreshPursuit(actor);
            if (!actor.Motion.Recovering && actor.Activity == CreatureActivity.Hunting && actor.HuntingPerchHeight <= 0 && TryBeginPounce(actor, false)) return;
            if (actor.HuntingPerchHeight > 0) return;
            bool posing = actor.Activity == CreatureActivity.ClimbingTree || actor.Activity == CreatureActivity.DescendingTree
                || actor.Activity == CreatureActivity.ClimbingFence || actor.Activity == CreatureActivity.FailedClimb
                || actor.Activity == CreatureActivity.FailedFlight || actor.Activity == CreatureActivity.FailedPhase
                || BurrowTraversal(actor.Activity) || actor.Activity == CreatureActivity.AttackingFence
                || actor.Activity == CreatureActivity.PhasingFence || actor.Activity == CreatureActivity.EnteringGrave
                || actor.Activity == CreatureActivity.LeavingGrave || actor.Activity == CreatureActivity.Sleeping;
            if (posing) { actor.Motion.Velocity = Vector3.zero; actor.Motion.DesiredSpeed = actor.Motion.RequestedSpeed = 0; return; }
            bool stopped = actor.Activity == CreatureActivity.Attacking || actor.Activity == CreatureActivity.Feeding
                || actor.Activity == CreatureActivity.Grazing || actor.Activity == CreatureActivity.Scaring
                || actor.Activity == CreatureActivity.Socializing || actor.Activity == CreatureActivity.Drinking;
            stopped |= actor.Activity == CreatureActivity.Ambushing;
            bool running = actor.Activity == CreatureActivity.Fleeing || actor.Activity == CreatureActivity.Hunting;
            float speed = running ? actor.Definition.runSpeed : actor.Definition.walkSpeed
                * Mathf.Lerp(1, actor.Definition.agitatedSpeedMultiplier, actor.Wellbeing.Agitation);
            if (actor.Definition.Aquatic.canSwim && IsSwimming(actor)) speed = actor.Definition.Aquatic.swimSpeed;
            speed = StalkingSpeed(actor, FlightSpeed(actor, running, speed));
            if (actor.Activity == CreatureActivity.Hunting && actor.Definition.Aquatic.ambushFromWater
                && actor.AmbushCell.HasValue && time < actor.AmbushChaseUntil)
                speed *= actor.Definition.Aquatic.ambushRushMultiplier;
            FollowWorldPath(actor, stopped ? 0 : speed, dt, true);
        }
        private void RefreshPursuit(CreatureAgent actor)
        {
            if (actor.Motion.Recovering) return;
            var motion = actor.Motion; var prey = actor.Prey;
            if (actor.Activity != CreatureActivity.Hunting || prey == null || !prey.Alive || prey.CapturedBy != null
                || !actor.Definition.HuntsPrey || actor.Definition.feedsOnFear
                || actor.Definition.Aquatic.ambushFromWater && actor.AmbushCell.HasValue && time >= actor.AmbushChaseUntil)
            { motion.PursuitActive = false; motion.TrackedPrey = null; return; }
            if (motion.TrackedPrey == prey && time < motion.PursuitAfter) return;
            motion.TrackedPrey = prey;
            motion.PursuitAfter = time + actor.Definition.Locomotion.pursuitRefreshSeconds;
            motion.PursuitActive = CanSee(actor, prey, actor.Definition.visionRange);
            if (!motion.PursuitActive) return;
            actor.PreyLastSeen = time; actor.LastSeenPreyPosition = prey.transform.position; actor.LastSeenPreyCell = prey.Cell;
            Vector3 target = prey.transform.position + prey.Motion.Velocity * actor.Definition.Locomotion.pursuitLeadSeconds;
            var profile = TravelProfile(actor);
            if (!movementGeometry.CanStand(profile, target) || !pathfinder.CanTravel(profile, prey.transform.position, target))
                target = prey.transform.position;
            SetGoal(actor, target, motion.RequestWalkingOnly);
        }
        private void FollowWorldPath(CreatureAgent actor, float speed, float dt, bool allowPassages)
        {
            var motion = actor.Motion;
            if (motion.Result == CreaturePathResult.Pending && motion.Destination.HasValue && time >= motion.ReplanAfter)
            {
                Vector3 destination = motion.Destination.Value;
                SetDestination(actor, destination, actor.Goal ?? grid.WorldToCell(destination), motion.RequestWalkingOnly);
            }
            if (PauseForFlightTakeoff(actor)) speed = 0;
            if (motion.Recovering && motion.Destination.HasValue && motion.Speed < .1f)
            {
                var heading = motion.Destination.Value - actor.transform.position; heading.y = 0;
                if (heading.sqrMagnitude > .0001f && Vector3.Angle(actor.transform.forward, heading) > 10)
                { actor.transform.rotation = Quaternion.RotateTowards(actor.transform.rotation, Quaternion.LookRotation(heading), LocomotionProfile(actor).maximumTurnDegrees * dt); return; }
            }
            motion.RequestedSpeed = speed;
            if (speed > 0) ExtendWander(actor);
            // Bound integration steps at every simulation speed, including accelerated time.
            float remainingTime = dt;
            while (remainingTime > .000001f)
            {
                float step = Mathf.Min(CreatureLocomotion.MaximumStep, remainingTime); remainingTime -= step;
                if (motion.ImpactRemaining > 0)
                { motion.ImpactRemaining = Mathf.Max(0, motion.ImpactRemaining - step); motion.DesiredSpeed = 0; continue; }
                SkipReachedWaypoints(actor);
                if (speed > 0 && motion.Path.Count > 0 && motion.Path[0].Passage?.IsCliff == true)
                {
                    if (!BeginCliffTraversal(actor, motion.Path[0].Passage)) FinishSegment(actor);
                    return;
                }
                if (speed > 0 && motion.Path.Count > 0 && motion.Path[0].Passage != null
                    && motion.Path[0].Passage.Identity is FenceEdge edge && fences.HasFence(edge))
                {
                    if (!allowPassages || (PassagePermissions(actor, false) & motion.Path[0].Passage.Passage) == 0)
                    { FinishFenceAttempt(actor, "creature.escape.blocked_by_a_fence"); return; }
                    // Deliberate traversal is a stopped interaction, not a ballistic collision.
                    motion.Velocity = Vector3.MoveTowards(motion.Velocity, Vector3.zero, LocomotionProfile(actor).braking * step);
                    if (motion.Speed > actor.Definition.Locomotion.stoppedSpeed) continue;
                    motion.Velocity = Vector3.zero;
                    motion.ActivePassage = motion.Path[0].Passage;
                    motion.TraversalStart = actor.transform.position;
                    motion.TraversalEnd = ProjectAquaticPosition(actor, motion.Path[0].Position);
                    Vector3 middle = fences.Center(edge);
                    bool fromA = edge.AlongX ? actor.transform.position.z >= middle.z : actor.transform.position.x >= middle.x;
                    actor.Cell = fromA ? edge.CellA : edge.CellB;
                    BeginBarrierAttempt(actor, edge, fromA ? edge.CellB : edge.CellA);
                    return;
                }
                SelectSteering(actor, speed);
                Vector3 oldPosition = actor.transform.position;
                var profile = LocomotionProfile(actor);
                Vector3 velocity = CreatureLocomotion.VelocityStep(motion.Velocity, actor.transform.forward,
                    AvoidanceDirection(actor, motion.SteeringTarget - oldPosition, motion.DesiredSpeed, false), motion.DesiredSpeed, profile, step);
                Vector3 proposed = ProjectAquaticPosition(actor, oldPosition + velocity * step);
                if (ResolveMotion(actor, oldPosition, ref proposed, ref velocity, out Vector3 impact))
                {
                    float normalSpeed = -Vector3.Dot(motion.Velocity, impact);
                    var settings = actor.Definition.Locomotion;
                    if (normalSpeed >= settings.splatSpeed && normalSpeed >= motion.Speed * settings.splatHeadOnFraction)
                    {
                        motion.ImpactRemaining = motion.VisualImpactRemaining = settings.splatRecoverySeconds;
                        motion.ImpactNormal = impact; velocity = Vector3.zero;
                        // One collision, then a fresh route; this never performs an escape strike.
                        ReplanMotion(actor);
                    }
                }
                ObserveShoreline(actor, oldPosition, proposed);
                actor.transform.position = proposed; actor.Cell = grid.WorldToCell(proposed);
                motion.Velocity = velocity;
                if (velocity.sqrMagnitude > .0001f) actor.transform.rotation = Quaternion.LookRotation(velocity);
                if (motion.Path.Count == 1 && motion.Path[0].Passage == null
                    && HorizontalDistance(proposed, motion.Path[0].Position) <= simulation.navigationArrivalDistance
                    && motion.Speed <= Mathf.Max(.2f, profile.braking * step))
                { motion.Path.Advance(); motion.Velocity = Vector3.zero; }
            }
        }
        private void SelectSteering(CreatureAgent actor, float speed)
        {
            var motion = actor.Motion; int cursor = 0;
            SteeringSample(actor, actor.transform.position, motion.Velocity, speed, ref cursor,
                out Vector3 target, out float desiredSpeed);
            while (cursor-- > 0) motion.Path.Advance();
            motion.SteeringTarget = target; motion.DesiredSpeed = desiredSpeed;
        }
        private void SteeringSample(CreatureAgent actor, Vector3 position, Vector3 velocity, float speed,
            ref int cursor, out Vector3 target, out float desiredSpeed)
        {
            var path = actor.Motion.Path; var profile = LocomotionProfile(actor);
            float lookAhead = Mathf.Max(TravelProfile(actor).Radius, velocity.magnitude * profile.lookAheadSeconds);
            // Only shortcut a corner when the complete replacement segment is clear.
            // A corner beside an obstacle remains a real constraint and is approached slowly.
            while (path.Count - cursor > 1 && path[cursor].Passage == null && path[cursor + 1].Passage == null
                && HorizontalDistance(position, path[cursor].Position) < lookAhead
                && pathfinder.CanTravel(TravelProfile(actor), position, path[cursor + 1].Position)) cursor++;
            target = path.Count > cursor ? ProjectAquaticPosition(actor, path[cursor].Position) : position + velocity;
            desiredSpeed = path.Count <= cursor || path[cursor].Passage != null ? 0 : speed;
            if (desiredSpeed > 0 && !(actor.Motion.PursuitActive && path.Count - cursor == 1))
            {
                float distance = HorizontalDistance(position, target);
                desiredSpeed = Mathf.Min(speed, Mathf.Sqrt(2 * Mathf.Max(.1f, profile.braking)
                    * Mathf.Max(0, distance - simulation.navigationArrivalDistance * .5f)));
                if (velocity.sqrMagnitude > .0001f)
                {
                    float bearing = Vector3.Angle(velocity, new Vector3(target.x - position.x, 0, target.z - position.z));
                    if (bearing > 30)
                    {
                        // A circle that reaches the goal needs R <= d/(2*sin(bearing)).
                        // Respect BOTH yaw and lateral-acceleration limits; braking by
                        // distance alone can create a stable orbit at low transport speeds.
                        float radius = distance / (2 * Mathf.Sin(Mathf.Min(90, bearing) * Mathf.Deg2Rad));
                        float turnSpeed = Mathf.Min(Mathf.Max(1, profile.maximumTurnDegrees) * Mathf.Deg2Rad * radius,
                            Mathf.Sqrt(Mathf.Max(.1f, profile.nimbleness) * radius));
                        desiredSpeed = Mathf.Min(desiredSpeed, turnSpeed * profile.arrivalTurnMargin);
                    }
                }
            }
        }
        private bool ResolveMotion(CreatureAgent actor, Vector3 from, ref Vector3 proposed,
            ref Vector3 velocity, out Vector3 normal, bool preview = false)
        {
            var travel = TravelProfile(actor);
            float radius = Mathf.Max(.05f, Mathf.Max(actor.Definition.bodyScale.x, actor.Definition.bodyScale.z) * .5f);
            normal = Vector3.zero;
            if (movementGeometry.SweepFence(travel, from, proposed, radius, out _, out float fraction, out normal))
            {
                Vector3 contact = Vector3.Lerp(from, proposed, Mathf.Max(0, fraction - .001f));
                Vector3 slide = ProjectAquaticPosition(actor, contact + Vector3.ProjectOnPlane(proposed - contact, normal));
                proposed = !movementGeometry.SweepFence(travel, contact, slide, radius, out _, out _, out _)
                    && movementGeometry.ClearMotion(travel, contact, slide, radius) ? slide : ProjectAquaticPosition(actor, contact);
                velocity = Vector3.ProjectOnPlane(velocity, normal) * actor.Definition.Locomotion.glancingSpeedRetention;
                if (!preview) ReplanMotion(actor);
                return true;
            }
            if (!movementGeometry.ClearMotion(travel, from, proposed, radius))
            {
                proposed = from; velocity = Vector3.zero;
                // Keep the destination and current world pose. Replan is throttled and
                // changing route never resets momentum on an otherwise clear segment.
                if (!preview) ReplanMotion(actor);
            }
            return false;
        }
        private void ReplanMotion(CreatureAgent actor)
        {
            actor.Motion.AwaitingSurface = false;
            actor.Motion.Path.Clear(); actor.Motion.Result = CreaturePathResult.Pending;
            actor.Motion.ReplanAfter = time + Mathf.Max(.05f, simulation.navigationReplanSeconds);
        }
#if UNITY_EDITOR
        // Same integration and sweeps, with private prediction state: no AI decisions,
        // waypoint consumption, escape strikes or target selection happen in the preview.
        internal int PredictMotion(CreatureAgent actor, Vector3[] points)
        {
            if (FlightEnabled(actor)) return PredictFlight(actor, points);
            if (SwimmingEnabled(actor) && waterNavigation.Deep(actor.transform.position)) return PredictSwimming(actor, points);
            if (actor.PounceState.Active) return PredictPounce(actor, points);
            if (actor.Motion.Recovering && actor.Motion.Speed < .1f && actor.Motion.Destination.HasValue
                && Vector3.Angle(actor.transform.forward, Vector3.ProjectOnPlane(actor.Motion.Destination.Value - actor.transform.position, Vector3.up)) > 10)
            { points[0] = actor.transform.position; return 1; }
            Vector3 position = actor.transform.position, velocity = actor.Motion.Velocity;
            Vector3 forward = actor.transform.forward; int cursor = 0, count = 0;
            var profile = LocomotionProfile(actor); points[count++] = position;
            if (actor.Motion.ImpactRemaining > 0) return count;
            for (int i = 1; i < points.Length * 3 && count < points.Length; i++)
            {
                while (cursor < actor.Motion.Path.Count && actor.Motion.Path[cursor].Passage == null
                    && HorizontalDistance(position, actor.Motion.Path[cursor].Position) <= simulation.navigationArrivalDistance) cursor++;
                SteeringSample(actor, position, velocity, actor.Motion.RequestedSpeed, ref cursor, out var target, out float speed);
                velocity = CreatureLocomotion.VelocityStep(velocity, forward, AvoidanceDirection(actor, target - position, speed, false, true), speed, profile, CreatureLocomotion.MaximumStep);
                Vector3 proposed = ProjectAquaticPosition(actor, position + velocity * CreatureLocomotion.MaximumStep);
                bool hit = ResolveMotion(actor, position, ref proposed, ref velocity, out var normal, true);
                // Contact schedules a new route. Do not invent that future route
                // in the preview: end the currently predictable curve at contact.
                if (hit)
                { points[count++] = proposed; break; }
                position = proposed; if (velocity.sqrMagnitude > .0001f) forward = velocity.normalized;
                if (i % 3 == 0) points[count++] = position;
                if (speed == 0 && velocity.sqrMagnitude < .00001f) break;
            }
            return count;
        }
#endif
        private void ExtendWander(CreatureAgent actor)
        {
            if (actor.Motion.Recovering) return;
            if (SwimmingEnabled(actor) && waterNavigation.Deep(actor.transform.position)) return;
            var motion = actor.Motion;
            if (actor.Activity != CreatureActivity.Wandering || motion.ContinuationChecked
                || motion.WanderContinuations <= 0 || motion.Path.Count == 0 || !motion.Destination.HasValue) return;
            var settings = LocomotionProfile(actor);
            float anticipation = Mathf.Max(1, motion.Speed * settings.lookAheadSeconds
                + motion.Speed * motion.Speed / (2 * Mathf.Max(.1f, settings.braking)));
            if (HorizontalDistance(actor.transform.position, motion.Destination.Value) > anticipation) return;
            motion.ContinuationChecked = true;
            Vector3 end = motion.Destination.Value;
            float radius = Mathf.Max(anticipation * 2, actor.Definition.Behaviour.wanderRadiusMetres);
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector3 heading = motion.Velocity.sqrMagnitude > .01f ? motion.Velocity.normalized : actor.transform.forward;
                var target = end + Quaternion.Euler(0, UnityEngine.Random.Range(-85f, 85f), 0) * heading
                    * UnityEngine.Random.Range(radius * .5f, radius);
                if (!movementGeometry.CanStand(TravelProfile(actor), target)) continue;
                if (pathfinder.FindPath(TravelProfile(actor), end, target, CliffPermissions(actor), movementScratch) != CreaturePathResult.Complete
                    || movementScratch.Count < 2) continue;
                motion.Path.Append(movementScratch); motion.Destination = target; actor.Goal = grid.WorldToCell(target);
                motion.WanderContinuations--; motion.ContinuationChecked = false; return;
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
            float safe = Mathf.Max(actor.Definition.fleeSafeDistance,actor.NoiseRange+grid.CellSize);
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
            => !MovementGoalBlocked(actor, point) && pathfinder.FindPath(TravelProfile(actor), actor.transform.position, point,
                CliffPermissions(actor), movementScratch) == CreaturePathResult.Complete;
        private readonly RaycastHit[] guardSightHits=new RaycastHit[32];
        private bool WorldLineClear(Vector3 from, Vector3 to, ParkBuildingRecord guardPost=null)
        {
            if(guardPost==null)
            {if (Physics.Linecast(from, to, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;}
            else
            {
                var ray=to-from;float length=ray.magnitude;
                int count=length>.001f?Physics.RaycastNonAlloc(from,ray/length,guardSightHits,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore):0;
                if(count==guardSightHits.Length)return false;
                for(int hit=0;hit<count;hit++)
                    if(guardSightHits[hit].collider.GetComponentInParent<BuildingSelection>()?.Record!=guardPost)return false;
            }
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / Mathf.Max(.1f, simulation.navigationSightSpacing)));
            for (int i = 0; i <= steps; i++)
            {
                var point = Vector3.Lerp(from, to, (float)i / steps);
                var cell=grid.WorldToCell(point);
                if(grid.ContentAt(cell)==BuildCellContent.Building)
                {
                    if(buildings==null)return false;
                    bool found=false;
                    for(int index=0;index<buildings.Records.Count;index++)
                    {
                        var building=buildings.Records[index];
                        if(!building.Footprint.Contains(cell))continue;
                        found=true;
                        if(building!=guardPost&&point.y<=building.Footprint.Center(grid).y+building.Footprint.Definition.height)return false;
                    }
                    if(!found)return false;
                }
                if (grid.GroundHeight(point) > point.y + .01f) return false;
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
                if (FlightEnabled(actor)) target.y = airNavigation.Floor(actor.Definition, target)
                    + UnityEngine.Random.Range(actor.Definition.Flight.minimumCruiseHeight,
                        Mathf.Max(actor.Definition.Flight.minimumCruiseHeight, actor.Definition.Flight.cruiseHeight + actor.Definition.Flight.heightVariation));
                else if (SwimmingEnabled(actor)) target = CruiseSwimmingPoint(actor, target);
                if (offset.sqrMagnitude < simulation.navigationDestinationTolerance * simulation.navigationDestinationTolerance) continue;
                if (stayInWater && !actor.Definition.Aquatic.IsSwimmable(grid, grid.WorldToCell(target))) continue;
                if (!movementGeometry.CanStand(TravelProfile(actor), target)) continue;
                if (SetGoal(actor, target, true))
                {
                    actor.Motion.WanderContinuations = LocomotionProfile(actor).wanderContinuations;
                    actor.Motion.ContinuationChecked = false; return true;
                }
            }
            return false;
        }
    }
}
