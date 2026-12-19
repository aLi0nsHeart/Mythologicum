using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private bool MovementGoalBlocked(CreatureAgent actor, Vector3 goal)
        {
            var motion = actor.Motion;
            float radius = Mathf.Max(simulation.navigationDestinationTolerance, TravelProfile(actor).Radius);
            for (int i = motion.BlockedGoals.Count - 1; i >= 0; i--)
            {
                if (time >= motion.BlockedUntil[i]) { motion.BlockedGoals.RemoveAt(i); motion.BlockedUntil.RemoveAt(i); continue; }
                if (Vector3.Distance(goal, motion.BlockedGoals[i]) <= radius) return true;
            }
            return false;
        }
        private void RejectMovementGoal(CreatureAgent actor, Vector3 goal)
        {
            var motion = actor.Motion;
            if (MovementGoalBlocked(actor, goal)) return;
            if (motion.BlockedGoals.Count >= 8) { motion.BlockedGoals.RemoveAt(0); motion.BlockedUntil.RemoveAt(0); }
            motion.BlockedGoals.Add(goal); motion.BlockedUntil.Add(time + simulation.navigationBlockedGoalSeconds);
        }
        private bool RecoveryEligible(CreatureAgent actor)
        {
            if (!actor.Alive || actor.ExternallyControlled || actor.IsSedated || actor.CarriedBy != null || actor.CapturedBy != null
                || actor.AttractionPoseControlled || actor.InBurrow || actor.Motion.ActivePassage != null || actor.PounceState.Active
                || actor.Motion.ImpactRemaining > 0) return false;
            switch (actor.Activity)
            {
                case CreatureActivity.Wandering: case CreatureActivity.Searching: case CreatureActivity.Hunting:
                case CreatureActivity.Fleeing: case CreatureActivity.SeekingSleep: case CreatureActivity.SeekingWater:
                case CreatureActivity.SeekingLand: case CreatureActivity.Stalking: case CreatureActivity.CarryingPrey:
                case CreatureActivity.Surfacing: case CreatureActivity.DraggingPrey: return true;
                default: return false;
            }
        }
        private float RemainingRoute(CreatureAgent actor)
        {
            float length = 0; var point = actor.transform.position;
            for (int i = 0; i < actor.Motion.Path.Count; i++)
            { var next = actor.Motion.Path[i].Position; length += MovementDistance(actor, point, next); point = next; }
            if (actor.Motion.Path.Count == 0 && actor.Motion.Destination.HasValue) length = MovementDistance(actor, point, actor.Motion.Destination.Value);
            return length;
        }
        private float MovementDistance(CreatureAgent actor, Vector3 a, Vector3 b) => FlightEnabled(actor)
            || SwimmingEnabled(actor) && waterNavigation.Deep(actor.transform.position) ? Vector3.Distance(a, b) : HorizontalDistance(a, b);
        private void ObserveProgress(CreatureAgent actor)
        {
            var motion = actor.Motion;
            motion.ProgressObserved = true; motion.ProgressAt = time; motion.ProgressPosition = actor.transform.position;
            motion.ProgressRemaining = RemainingRoute(actor); motion.ProgressGoal = motion.Destination ?? motion.LastRequestedGoal;
        }
        private void ContinueNavigationRecovery(CreatureAgent actor)
        {
            var motion = actor.Motion;
            if (!motion.Recovering) return;
            if (!RecoveryEligible(actor)) { motion.OverlapEscape = null; motion.Recovering = false; motion.ProgressObserved = false; return; }
            if (motion.Path.Count > 0 && time < motion.RecoveryUntil) return;
            var goal = motion.RecoveryGoal; var resource = motion.RecoveryResource; bool walking = motion.RecoveryWalkingOnly;
            motion.Recovering = false; motion.RecoveryGoal = null;
            motion.OverlapEscape = null;
            if (!goal.HasValue || !RequestRecoveryRoute(actor, goal.Value, resource, walking)) { AbandonBlockedRoute(actor, goal); return; }
            ObserveProgress(actor);
        }
        private bool RequestRecoveryRoute(CreatureAgent actor, Vector3 goal, Vector2Int resource, bool walking)
        {
            // Replan the existing physical destination, preserving landing/depth
            // intent instead of treating it as a new wandering/cruise request.
            var flight = actor.FlightState; var swimming = actor.SwimmingState;
            bool oldFlight = flight?.ManualTarget == true, oldSwimming = swimming?.ManualTarget == true;
            if (flight != null) flight.ManualTarget = true;
            if (swimming != null) swimming.ManualTarget = true;
            try { return SetDestination(actor, goal, resource, walking); }
            finally { if (flight != null) flight.ManualTarget = oldFlight; if (swimming != null) swimming.ManualTarget = oldSwimming; }
        }
        private void CheckNavigationProgress(CreatureAgent actor)
        {
            var motion = actor.Motion;
            if (time < motion.ProgressCheckAt) return;
            motion.ProgressCheckAt = time + simulation.navigationRecoveryCheckSeconds;
            bool hasIntent = motion.Path.Count > 0 || motion.Result == CreaturePathResult.Pending && motion.Destination.HasValue
                || actor.Activity == CreatureActivity.Searching && motion.LastRequestedGoal.HasValue;
            if (motion.Path.Count == 0 && motion.Result == CreaturePathResult.Complete && motion.Destination.HasValue
                && MovementDistance(actor, actor.transform.position, motion.Destination.Value) <= simulation.navigationArrivalDistance) hasIntent = false;
            if (!RecoveryEligible(actor) || !hasIntent)
            { motion.ProgressObserved = false; if (!motion.Recovering) motion.RecoveryAttempts = 0; return; }
            if (motion.AwaitingSurface && motion.Result == CreaturePathResult.Pending)
            { motion.ProgressObserved = false; return; } // A background bake is not a blocked animal.
            if (motion.Recovering) return;
            if (!motion.ProgressObserved) { ObserveProgress(actor); return; }
            if (time - motion.ProgressAt < simulation.navigationStuckSeconds) return;
            var goal = motion.Destination ?? motion.LastRequestedGoal;
            bool sameGoal = motion.ProgressGoal.HasValue && goal.HasValue
                && MovementDistance(actor, motion.ProgressGoal.Value, goal.Value) <= simulation.navigationDestinationTolerance;
            bool moved = MovementDistance(actor, actor.transform.position, motion.ProgressPosition) >= simulation.navigationProgressDistance;
            bool pursuing = actor.Activity == CreatureActivity.Hunting || actor.Activity == CreatureActivity.Fleeing;
            if (sameGoal && motion.ProgressRemaining - RemainingRoute(actor) >= simulation.navigationProgressDistance || moved && (!sameGoal || pursuing))
            {
                if (motion.RecoveryAttempts == 0 || RemainingRoute(actor) < motion.RecoveryBestRemaining - simulation.navigationProgressDistance)
                    motion.RecoveryAttempts = 0;
                ObserveProgress(actor); return;
            }
            motion.RecoveryAttempts++;
            if (goal.HasValue && TryOverlapEscape(actor, goal.Value)) return;
            if (motion.RecoveryAttempts == 1 && motion.Destination.HasValue)
            {
                motion.RecoveryBestRemaining = RemainingRoute(actor); motion.Path.Clear();
                RequestRecoveryRoute(actor, motion.Destination.Value, actor.Goal ?? grid.WorldToCell(motion.Destination.Value), motion.RequestWalkingOnly);
                ObserveProgress(actor); return;
            }
            if (motion.RecoveryAttempts <= 2 && goal.HasValue && TryNavigationBackoff(actor, goal.Value)) return;
            AbandonBlockedRoute(actor, goal);
        }
        private bool TryNavigationBackoff(CreatureAgent actor, Vector3 originalGoal)
        {
            var motion = actor.Motion; Vector3 origin = actor.transform.position;
            bool flying = FlightEnabled(actor), swimming = SwimmingEnabled(actor) && waterNavigation.Deep(origin);
            for (int ring = 0; ring < 3; ring++) for (int direction = 0; direction < 8; direction++)
            {
                var heading = Quaternion.Euler(0, direction * 45, 0) * -actor.transform.forward;
                var point = origin + heading * simulation.navigationBackoffDistance / (1 << ring);
                point = flying ? point : swimming ? waterNavigation.Project(actor.Definition, point) : ProjectAquaticPosition(actor, point);
                var profile = TravelProfile(actor);
                bool clear = flying ? airNavigation.Clear(profile, origin, point) : swimming ? waterNavigation.Clear(profile, origin, point)
                    : !movementGeometry.SweepFence(profile, origin, point, profile.Radius, out _, out _, out _)
                        && movementGeometry.ClearMotion(profile, origin, point, profile.Radius);
                if (!clear || MovementDistance(actor, origin, point) < simulation.navigationProgressDistance) continue;
                motion.RecoveryGoal = originalGoal; motion.RecoveryResource = actor.Goal ?? grid.WorldToCell(originalGoal);
                motion.RecoveryWalkingOnly = motion.RequestWalkingOnly; motion.Recovering = true;
                motion.RecoveryUntil = time + simulation.navigationStuckSeconds;
                movementScratch.Clear(); movementScratch.Add(new CreatureWaypoint(point)); motion.Path.Replace(movementScratch);
                motion.Destination = point; motion.Result = CreaturePathResult.Complete; motion.Velocity = Vector3.zero; motion.PursuitActive = false;
                if (actor.FlightState != null) actor.FlightState.Circling = false;
                if (actor.SwimmingState != null) actor.SwimmingState.Circling = false;
                return true;
            }
            return false;
        }
        private bool TryOverlapEscape(CreatureAgent actor, Vector3 goal)
        {
            if (!RecoverySettings.enabled || FlightEnabled(actor)) return false;
            var profile = TravelProfile(actor); var from = actor.transform.position;
            var escape = movementGeometry.CaptureOverlap(profile, from, buildings);
            if (escape == null) return false;
            float maximum = Mathf.Max(.2f, RecoverySettings.overlapEscapeDistance);
            var heading = Vector3.ProjectOnPlane(goal - from, Vector3.up).normalized;
            if (heading.sqrMagnitude < .01f) heading = actor.transform.forward;
            // Nearest clear point first; a bounded query only after a genuine stall.
            for (int ring = 1; ring <= 4; ring++) for (int direction = 0; direction < 16; direction++)
            {
                var point = from + Quaternion.Euler(0, direction * 22.5f, 0) * heading * (maximum * ring / 4);
                point = grid.Habitat.IsWater(grid.WorldToCell(from)) ? waterNavigation.Project(actor.Definition, point) : ProjectAquaticPosition(actor, point);
                if (!movementGeometry.EscapeDestinationClear(profile, point) || !movementGeometry.EscapeClear(profile, escape, point)) continue;
                escape.Target = point; var motion = actor.Motion;
                motion.OverlapEscape = escape; motion.RecoveryGoal = goal;
                motion.RecoveryResource = actor.Goal ?? grid.WorldToCell(goal); motion.RecoveryWalkingOnly = motion.RequestWalkingOnly;
                motion.Recovering = true;
                float speed = Mathf.Max(.1f, grid.Habitat.IsWater(grid.WorldToCell(from)) ? actor.Definition.Aquatic.swimSpeed : actor.Definition.walkSpeed);
                motion.RecoveryUntil = time + Vector3.Distance(from, point) / speed + RecoverySettings.duration;
                movementScratch.Clear(); movementScratch.Add(new CreatureWaypoint(point)); motion.Path.Replace(movementScratch);
                motion.Destination = point; motion.Result = CreaturePathResult.Complete; motion.Velocity = Vector3.zero;
                if (actor.SwimmingState != null) actor.SwimmingState.Circling = false;
                return true;
            }
            return false;
        }
        private bool MoveOverlapEscape(CreatureAgent actor, float dt)
        {
            var motion = actor.Motion; var escape = motion.OverlapEscape;
            if (escape == null || !motion.Recovering) return false;
            if (!RecoveryEligible(actor)) { motion.OverlapEscape = null; motion.Recovering = false; return false; }
            float speed = Mathf.Max(.1f, grid.Habitat.IsWater(grid.WorldToCell(actor.transform.position))
                ? actor.Definition.Aquatic.swimSpeed : actor.Definition.walkSpeed);
            var from = actor.transform.position; var point = Vector3.MoveTowards(from, escape.Target, speed * dt);
            point = grid.Habitat.IsWater(grid.WorldToCell(from)) ? waterNavigation.Project(actor.Definition, point) : ProjectAquaticPosition(actor, point);
            if (!movementGeometry.EscapeClear(TravelProfile(actor), escape, point))
            { motion.OverlapEscape = null; motion.Path.Clear(); motion.RecoveryUntil = time; motion.Velocity = Vector3.zero; return true; }
            actor.transform.position = point; actor.Cell = grid.WorldToCell(point);
            motion.Velocity = (point - from) / Mathf.Max(.001f, dt); motion.RequestedSpeed = speed; motion.SteeringTarget = escape.Target;
            var facing = Vector3.ProjectOnPlane(motion.Velocity, Vector3.up);
            if (facing.sqrMagnitude > .0001f) actor.transform.rotation = Quaternion.RotateTowards(actor.transform.rotation,
                Quaternion.LookRotation(facing), actor.Definition.Locomotion.ground.maximumTurnDegrees * dt);
            if (Vector3.Distance(point, escape.Target) <= simulation.navigationArrivalDistance)
            { motion.Path.Clear(); motion.OverlapEscape = null; }
            return true;
        }
        private void AbandonBlockedRoute(CreatureAgent actor, Vector3? goal)
        {
            if (goal.HasValue) RejectMovementGoal(actor, goal.Value);
            if (actor.SwimmingState != null) actor.SwimmingState.Surfacing = actor.SwimmingState.Circling = false;
            ReleaseClaim(actor); drinkingTargets.Remove(actor);
            if (actor.Activity == CreatureActivity.SeekingSleep) { actor.SleepTree = actor.ShelterCell = null; actor.SleepRetryAfter = 0; }
            if (actor.EscapeIntent) FinishFenceAttempt(actor, "creature.escape.blocked_by_a_fence");
            FinishSegment(actor); actor.Motion.Velocity = Vector3.zero;
            actor.Activity = CreatureActivity.Resting; actor.StateTimer = 0; actor.DecisionTimer = 0;
        }
    }
}
