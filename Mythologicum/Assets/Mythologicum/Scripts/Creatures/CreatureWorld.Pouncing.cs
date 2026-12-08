using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private bool TryBeginPounce(CreatureAgent actor, bool ambush)
        {
            var settings = actor.Definition.Pounce; var state = actor.PounceState; var prey = actor.Prey;
            if (!settings.enabled || state.Active || time < state.ReadyAt || time < state.CheckAfter || actor.Motion.ImpactRemaining > 0
                || (ambush ? !settings.fromAmbush : !settings.duringChase)
                || actor.Energy.Energy < settings.energyCost + settings.minimumEnergyReserve
                || actor.IsSedated || actor.CarriedBy != null || actor.CapturedBy != null || actor.WantsSleep
                || prey == null || !prey.Alive || prey.CapturedBy != null || prey.IsUnderground || prey.CarriedBy != null
                || !actor.Definition.HuntsPrey || !CanSee(actor, prey, Mathf.Min(actor.Definition.visionRange, settings.maximumDistance))) return false;
            float distance = HorizontalDistance(actor.transform.position, prey.transform.position);
            if (distance > settings.maximumDistance || distance < (ambush ? actor.Definition.interactionRange * .5f : settings.minimumChaseDistance)) return false;
            state.CheckAfter = time + settings.attemptRetrySeconds;
            Vector3 start = actor.transform.position;
            Vector3 target = prey.transform.position + prey.Motion.Velocity * (distance / settings.speed);
            Vector3 offset = target - start; offset.y = 0;
            if (offset.magnitude > settings.maximumDistance) offset = offset.normalized * settings.maximumDistance;
            target = ProjectAquaticPosition(actor, start + offset);
            var profile = TravelProfile(actor);
            float radius = Mathf.Max(actor.Definition.bodyScale.x, actor.Definition.bodyScale.z) * .5f;
            // A leap never grants a fence-crossing permission or jumps a route corner.
            if (!pathfinder.CanTravel(profile, start, target)
                || movementGeometry.SweepFence(profile, start, target, radius, out _, out _, out _)) return false;
            state.Start = start; state.End = target; state.Duration = Mathf.Max(.1f, offset.magnitude / settings.speed);
            state.Elapsed = 0; state.Blocked = false;
            // Check the entire planned arc before paying for the effort.
            Vector3 previous = start;
            int samples = Mathf.Max(2, Mathf.CeilToInt(state.Duration / CreatureLocomotion.MaximumStep));
            for (int i = 1; i <= samples; i++)
            {
                Vector3 next = PouncePoint(actor, (float)i / samples);
                if (!LeapSegmentClear(actor, previous, next)) return false;
                previous = next;
            }
            state.Active = true; state.ReadyAt = time + settings.cooldownSeconds;
            actor.Energy.Spend(settings.energyCost);
            actor.HuntingPerchHeight = actor.HuntingPerchTarget = 0;
            actor.ClearMovementPath(); actor.Goal = null; actor.Motion.Destination = target;
            actor.Motion.Velocity = offset / state.Duration;
            actor.Activity = CreatureActivity.Pouncing;
            if (offset.sqrMagnitude > .001f) actor.transform.rotation = Quaternion.LookRotation(offset);
            return true;
        }
        private Vector3 PouncePoint(CreatureAgent actor, float progress)
        {
            var state = actor.PounceState;
            return Vector3.Lerp(state.Start, state.End, progress) + Vector3.up
                * (state.Blocked ? 0 : actor.Definition.Pounce.arcHeight * 4 * progress * (1 - progress));
        }
        private bool LeapSegmentClear(CreatureAgent actor, Vector3 from, Vector3 to)
        {
            float radius = Mathf.Max(.05f, Mathf.Max(actor.Definition.bodyScale.x, actor.Definition.bodyScale.z) * .5f);
            var profile = TravelProfile(actor);
            return !movementGeometry.SweepFence(profile, from, to, radius, out _, out _, out _)
                && movementGeometry.ClearMotion(profile, from, to, radius, airborne: true);
        }
        private bool TickPounce(CreatureAgent actor, float dt)
        {
            var state = actor.PounceState;
            if (!state.Active) return false;
            if (!actor.Alive || actor.IsSedated || actor.CarriedBy != null || actor.CapturedBy != null)
            { state.Active = false; actor.Elevation = 0; actor.Motion.Velocity = Vector3.zero; return false; }
            float remaining = dt;
            while (remaining > .000001f && state.Active)
            {
                float step = Mathf.Min(CreatureLocomotion.MaximumStep, remaining); remaining -= step;
                state.Elapsed = Mathf.Min(state.Duration, state.Elapsed + step);
                var next = PouncePoint(actor, state.Elapsed / state.Duration);
                if (!state.Blocked && !LeapSegmentClear(actor, actor.transform.position, next))
                {
                    // A fence/obstacle can appear after launch. Drop on the current
                    // safe side instead of completing the now-invalid arc.
                    state.Start = actor.transform.position; state.End = ProjectAquaticPosition(actor, state.Start);
                    state.Elapsed = 0; state.Duration = actor.Definition.Pounce.blockedLandingSeconds; state.Blocked = true;
                    actor.Motion.Velocity = Vector3.zero; actor.Motion.Destination = state.End;
                    continue;
                }
                actor.transform.position = next; actor.Cell = grid.WorldToCell(next);
                actor.Elevation = Mathf.Max(0, next.y - ProjectAquaticPosition(actor, next).y);
                if (state.Elapsed < state.Duration) continue;
                Vector3 landingVelocity = state.Blocked ? Vector3.zero : Vector3.ClampMagnitude(actor.Motion.Velocity, actor.Definition.runSpeed);
                state.Active = false; actor.Elevation = 0; actor.ClearMovementPath(); actor.Motion.Velocity = landingVelocity;
                actor.Activity = actor.Prey != null && actor.Prey.Alive ? CreatureActivity.Hunting : CreatureActivity.Resting;
                if (actor.Activity == CreatureActivity.Resting) actor.Motion.Velocity = Vector3.zero;
                actor.DecisionTimer = 0;
            }
            return true;
        }
        private bool TickHuntingPerch(CreatureAgent actor, float dt)
        {
            if (actor.PounceState.Active) return false;
            if (actor.HuntingPerchHeight <= 0 && actor.HuntingPerchTarget <= 0) return false;
            if (actor.Activity == CreatureActivity.ClimbingTree || actor.Activity == CreatureActivity.DescendingTree
                || actor.Activity == CreatureActivity.Sleeping)
            { actor.HuntingPerchHeight = actor.HuntingPerchTarget = 0; return false; } // shelter traversal owns the existing elevation
            bool waiting = actor.Activity == CreatureActivity.Ambushing && actor.SleepTree.HasValue && environment.TreesAt(actor.SleepTree.Value) > 0;
            if (!waiting) actor.HuntingPerchTarget = 0;
            float height = actor.HuntingPerchHeight;
            actor.HuntingPerchHeight = Mathf.MoveTowards(height, actor.HuntingPerchTarget,
                actor.Definition.Stalking.perchHeight / Mathf.Max(.1f, actor.Definition.treeClimbSeconds) * dt);
            actor.Elevation = actor.HuntingPerchHeight;
            actor.transform.position = ProjectAquaticPosition(actor, actor.transform.position) + Vector3.up * actor.Elevation;
            actor.Motion.Velocity = Vector3.zero;
            return Mathf.Abs(height - actor.HuntingPerchTarget) > .001f;
        }
        public float CapturePounceCooldown(CreatureAgent actor) => actor == null ? 0 : Mathf.Max(0, actor.PounceState.ReadyAt - time);
        public void RestorePounceCooldown(CreatureAgent actor, float remaining)
        { if (actor != null) actor.PounceState.ReadyAt = time + Mathf.Max(0, remaining); }
#if UNITY_EDITOR
        private int PredictPounce(CreatureAgent actor, Vector3[] points)
        {
            var state = actor.PounceState; int count = 1; points[0] = actor.transform.position;
            for (int i = 1; i < points.Length; i++)
            {
                float progress = Mathf.Lerp(state.Elapsed / state.Duration, 1, (float)i / (points.Length - 1));
                var next = PouncePoint(actor, progress);
                if (!state.Blocked && !LeapSegmentClear(actor, points[count - 1], next)) break;
                points[count++] = next;
            }
            return count;
        }
#endif
    }
}
