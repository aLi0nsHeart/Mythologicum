using UnityEngine;

namespace Mythologicum
{
    internal sealed class CreatureSwimmingRuntime
    {
        internal bool Initialized, ManualTarget, Circling, Surfacing;
        internal float BreathRemaining, SurfaceHold, CircleDirection, CircleRadius, CircleUntil;
        internal Vector3 CircleCenter;
    }
    public sealed partial class CreatureWorld
    {
        private bool SwimmingEnabled(CreatureAgent actor) => actor != null && !actor.ExternallyControlled
            && !actor.Definition.Flight.canFly && actor.Definition.Aquatic.canSwim && actor.Definition.Aquatic.swimInThreeDimensions;
        private static bool SwimmingControlled(CreatureAgent actor) => !actor.Alive || actor.IsSedated || actor.CarriedBy != null
            || actor.CapturedBy != null || actor.AttractionPoseControlled;
        private CreatureSwimmingRuntime SwimmingState(CreatureAgent actor)
        {
            if (actor.SwimmingState == null) actor.SwimmingState = new CreatureSwimmingRuntime
                { BreathRemaining = actor.Definition.Aquatic.breathHoldSeconds };
            return actor.SwimmingState;
        }
        private Vector3 CruiseSwimmingPoint(CreatureAgent actor, Vector3 point)
        {
            if (!waterNavigation.Deep(point)) return waterNavigation.Project(actor.Definition, point);
            var settings = actor.Definition.Aquatic;
            point.y = waterNavigation.Surface(actor.Definition, point)
                - Random.Range(Mathf.Max(0, settings.cruiseDepth - settings.depthVariation), settings.cruiseDepth + settings.depthVariation);
            return waterNavigation.Project(actor.Definition, point);
        }
        private Vector3 PrepareSwimmingTarget(CreatureAgent actor, Vector3 point)
        {
            var state = SwimmingState(actor); state.Circling = false;
            if (state.ManualTarget) return point;
            if (!waterNavigation.Deep(point)) return waterNavigation.Project(actor.Definition, point);
            // Terrain/resource anchors have a floor or surface height, while actual
            // swimming prey and explicit underwater destinations already have XYZ.
            bool anchor = Mathf.Abs(point.y - grid.GroundHeight(point)) < .05f;
            if (actor.Prey == null && (anchor || point.y >= waterNavigation.Surface(actor.Definition, point)))
                return CruiseSwimmingPoint(actor, point);
            return waterNavigation.Project(actor.Definition, point);
        }
        private bool PlanSwimming(CreatureAgent actor, Vector3 point)
        {
            var state = SwimmingState(actor); state.ManualTarget = true;
            try { return SetGoal(actor, point, true); }
            finally { state.ManualTarget = false; }
        }
        private void TickSwimmingNeeds(CreatureAgent actor, float dt)
        {
            if (!SwimmingEnabled(actor)) return;
            var state = SwimmingState(actor); var settings = actor.Definition.Aquatic;
            if (SwimmingControlled(actor)) { state.Circling = state.Surfacing = false; return; }
            if (!waterNavigation.Deep(actor.transform.position))
            { state.Circling = state.Surfacing = false; state.BreathRemaining = settings.breathHoldSeconds; return; }
            state.Initialized = true;
            actor.transform.position = waterNavigation.Project(actor.Definition, actor.transform.position);
            if (!settings.breathesAir) return;
            bool atSurface = actor.transform.position.y >= waterNavigation.Surface(actor.Definition, actor.transform.position) - settings.arrivalDistance;
            state.BreathRemaining = atSurface ? settings.breathHoldSeconds : Mathf.Max(0, state.BreathRemaining - dt);
            if (state.Surfacing)
            {
                state.SurfaceHold = atSurface ? state.SurfaceHold + dt : 0;
                if (state.SurfaceHold >= settings.surfaceSeconds)
                { state.Surfacing = false; state.SurfaceHold = 0; actor.Activity = CreatureActivity.Resting; actor.DecisionTimer = 0; actor.ClearMovementPath(); }
                return;
            }
            // Finish a brief physical grapple/meal before starting the next breath.
            if (state.BreathRemaining > settings.breathHoldSeconds * settings.surfaceAtBreathFraction
                || actor.WaterHuntActive || actor.CapturedBy != null || actor.Activity == CreatureActivity.Attacking || actor.Activity == CreatureActivity.Feeding) return;
            var point = actor.transform.position; point.y = waterNavigation.Surface(actor.Definition, point);
            if (!PlanSwimming(actor, point)) return;
            state.Surfacing = true; state.SurfaceHold = 0; actor.Activity = CreatureActivity.Surfacing;
        }
        private void MoveSwimming(CreatureAgent actor, float dt)
        {
            if (SwimmingControlled(actor)) return;
            var state = SwimmingState(actor); var settings = actor.Definition.Aquatic;
            bool sleeping = actor.Activity == CreatureActivity.Sleeping;
            bool stopped = sleeping || actor.Activity == CreatureActivity.Attacking || actor.Activity == CreatureActivity.Feeding
                || actor.Activity == CreatureActivity.Drinking || actor.Activity == CreatureActivity.Ambushing || actor.Activity == CreatureActivity.Grazing;
            if (!state.Surfacing) RefreshPursuit(actor);
            if (state.Circling && !sleeping && !state.Surfacing && time >= state.CircleUntil) TryWanderWorld(actor, true);
            float speed = settings.swimSpeed * (sleeping ? settings.restingSpeedMultiplier : 1);
            if (actor.Activity == CreatureActivity.Hunting && actor.AmbushCell.HasValue && time < actor.AmbushChaseUntil) speed *= settings.ambushRushMultiplier;
            if (stopped && !(sleeping && settings.continuousSwimming))
            { actor.Motion.Velocity = Vector3.zero; return; }
            FollowSwimmingPath(actor, speed, dt);
        }
        private void FollowSwimmingPath(CreatureAgent actor, float speed, float dt)
        {
            var state = SwimmingState(actor); var settings = actor.Definition.Aquatic; var motion = actor.Motion;
            if (motion.Result == CreaturePathResult.Pending && motion.Destination.HasValue)
            { if (time < motion.ReplanAfter) return; PlanSwimming(actor, motion.Destination.Value); }
            if (motion.Path.Count > 0 && motion.Path[0].Passage != null)
            { FollowWorldPath(actor, speed, dt, true); return; }
            if (motion.Path.Count == 0 && !state.Circling)
            {
                if (!settings.continuousSwimming && !state.Surfacing) { motion.Velocity = Vector3.zero; return; }
                if (!BeginSwimmingCircle(actor))
                { if (!state.Surfacing && actor.Activity != CreatureActivity.Sleeping) TryWanderWorld(actor, true); return; }
            }
            float remaining = dt;
            while (remaining > .000001f)
            {
                float step = Mathf.Min(CreatureLocomotion.MaximumStep, remaining); remaining -= step;
                var position = actor.transform.position;
                while (motion.Path.Count > 0 && Vector3.Distance(position, motion.Path[0].Position) <= settings.arrivalDistance) motion.Path.Advance();
                float lookAhead = Mathf.Max(TravelProfile(actor).Radius * 2, motion.Speed * actor.Definition.Locomotion.swimming.lookAheadSeconds);
                while (motion.Path.Count > 1 && motion.Path[1].Passage == null && Vector3.Distance(position, motion.Path[0].Position) < lookAhead
                    && waterNavigation.Clear(TravelProfile(actor), position, motion.Path[1].Position)) motion.Path.Advance();
                if (motion.Path.Count == 0 && !state.Circling)
                {
                    bool stop = actor.Activity == CreatureActivity.DraggingPrey || actor.Activity == CreatureActivity.SeekingSleep
                        || actor.Activity == CreatureActivity.SeekingWater || !settings.continuousSwimming;
                    if (stop) { motion.Velocity = Vector3.zero; return; }
                    if (!BeginSwimmingCircle(actor)) { motion.Velocity = Vector3.zero; return; }
                }
                Vector3 target = state.Circling ? SwimmingCircleTarget(actor, position) : motion.Path[0].Position;
                float desired = SwimmingDesiredSpeed(actor, position, target, speed, motion.Path.Count, state.Circling);
                var velocity = SwimmingVelocityStep(actor, motion.Velocity, AvoidanceDirection(actor, target - position, desired, true), desired, step, !state.Circling && motion.Path.Count <= 1 && !motion.PursuitActive);
                Vector3 raw = position + velocity * step, proposed = waterNavigation.Project(actor.Definition, raw);
                if (Mathf.Abs(proposed.y - raw.y) > .001f) velocity.y = 0;
                if (!waterNavigation.Clear(TravelProfile(actor), position, proposed))
                {
                    motion.Velocity = Vector3.zero; state.Circling = false;
                    motion.Path.Clear(); motion.Result = CreaturePathResult.Pending; motion.ReplanAfter = time + simulation.navigationReplanSeconds;
                    return;
                }
                ObserveShoreline(actor, position, proposed);
                actor.transform.position = proposed; actor.Cell = grid.WorldToCell(proposed);
                if (actor.Activity == CreatureActivity.Sleeping && actor.Definition.Shelter.mode == CreatureShelterMode.Water)
                    actor.SleepTree = actor.ShelterCell = actor.Cell;
                motion.Velocity = velocity; motion.SteeringTarget = target; motion.RequestedSpeed = speed; motion.DesiredSpeed = desired;
                Vector3 heading = velocity; heading.y = 0;
                if (heading.sqrMagnitude > .0001f) actor.transform.rotation = Quaternion.LookRotation(heading);
                if (!waterNavigation.Deep(proposed)) { state.Circling = false; return; }
            }
        }
        private float SwimmingDesiredSpeed(CreatureAgent actor, Vector3 position, Vector3 target, float speed, int count, bool circling)
        {
            var tuning = actor.Definition.Locomotion.swimming;
            if (circling) return Mathf.Min(speed, tuning.arrivalTurnMargin * Mathf.Sqrt(tuning.nimbleness * actor.SwimmingState.CircleRadius));
            if (count <= 1 && !actor.Motion.PursuitActive)
                return Mathf.Min(speed, Mathf.Sqrt(2 * tuning.braking * Vector3.Distance(position, target)));
            return speed;
        }
        private Vector3 SwimmingVelocityStep(CreatureAgent actor, Vector3 velocity, Vector3 direction, float speed, float dt, bool arrival)
        {
            var tuning = actor.Definition.Locomotion.swimming; var settings = actor.Definition.Aquatic;
            float current = velocity.magnitude;
            Vector3 heading = current > .01f ? velocity / current : direction.normalized;
            float radians = Mathf.Min(tuning.maximumTurnDegrees * Mathf.Deg2Rad, tuning.nimbleness / Mathf.Max(.2f, current));
            float bearing = Vector3.Angle(heading, direction);
            if (arrival && bearing > 30)
            {
                float radius = direction.magnitude / (2 * Mathf.Sin(Mathf.Min(90, bearing) * Mathf.Deg2Rad));
                speed = Mathf.Min(speed, tuning.arrivalTurnMargin * Mathf.Min(tuning.maximumTurnDegrees * Mathf.Deg2Rad * radius, Mathf.Sqrt(tuning.nimbleness * radius)));
            }
            var steered = Vector3.RotateTowards(heading, direction.normalized, radians * dt, 0);
            var result = steered * Mathf.MoveTowards(current, speed, (speed < current ? tuning.braking : tuning.acceleration) * dt);
            result.y = Mathf.MoveTowards(velocity.y, Mathf.Clamp(result.y, -settings.diveSpeed, settings.riseSpeed), settings.verticalAcceleration * dt);
            return result;
        }
        private Vector3 SwimmingCircleTarget(CreatureAgent actor, Vector3 position)
        {
            var state = actor.SwimmingState;
            float angle = Mathf.Atan2(position.z - state.CircleCenter.z, position.x - state.CircleCenter.x);
            float lead = Mathf.Clamp(actor.Definition.Locomotion.swimming.lookAheadSeconds * actor.Definition.Aquatic.swimSpeed / state.CircleRadius, .15f, .8f);
            return state.CircleCenter + new Vector3(Mathf.Cos(angle + lead * state.CircleDirection), 0, Mathf.Sin(angle + lead * state.CircleDirection)) * state.CircleRadius;
        }
        private bool BeginSwimmingCircle(CreatureAgent actor)
        {
            var state = SwimmingState(actor); Vector3 position = actor.transform.position;
            Vector3 heading = actor.Motion.Velocity; heading.y = 0; heading = heading.sqrMagnitude > .01f ? heading.normalized : actor.transform.forward;
            var side = Vector3.Cross(Vector3.up, heading);
            for (int ring = 0; ring < 3; ring++) for (int sign = 1; sign >= -1; sign -= 2)
            {
                float radius = actor.Definition.Aquatic.orbitRadius / (1 << ring);
                var center = position + side * radius * sign; bool clear = true; var previous = position;
                for (int i = 0; i <= 16; i++)
                {
                    float angle = i * Mathf.PI / 8;
                    var point = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
                    if (!waterNavigation.Clear(TravelProfile(actor), previous, point) || !waterNavigation.Deep(point)) { clear = false; break; }
                    previous = point;
                }
                if (!clear) continue;
                state.Circling = true; state.CircleCenter = center; state.CircleRadius = radius; state.CircleDirection = -sign;
                state.CircleUntil = time + Mathf.Max(1, PauseDuration(actor)); actor.Motion.Path.Clear(); actor.Motion.Destination = center;
                return true;
            }
            return false;
        }
        private void AnimateSwimming(CreatureAgent actor)
        {
            if (!SwimmingEnabled(actor) || SwimmingControlled(actor) || !waterNavigation.Deep(actor.transform.position) || actor.Body == null) return;
            float horizontal = new Vector2(actor.Motion.Velocity.x, actor.Motion.Velocity.z).magnitude;
            float pitch = -Mathf.Atan2(actor.Motion.Velocity.y, Mathf.Max(.01f, horizontal)) * Mathf.Rad2Deg;
            actor.Body.localRotation *= Quaternion.Euler(Mathf.Clamp(pitch, -actor.Definition.Aquatic.maximumPitch, actor.Definition.Aquatic.maximumPitch), 0, 0);
        }
        public bool HasSwimmingState(CreatureAgent actor) => SwimmingEnabled(actor) && actor.SwimmingState?.Initialized == true;
        public float SwimmingBreath(CreatureAgent actor) => HasSwimmingState(actor) ? actor.SwimmingState.BreathRemaining : actor.Definition.Aquatic.breathHoldSeconds;
        public void RestoreSwimmingPose(CreatureAgent actor, Vector3 position, Vector3 velocity, float breath)
        {
            if (!SwimmingEnabled(actor) || SwimmingControlled(actor)) return;
            var state = SwimmingState(actor); state.Initialized = true; state.Surfacing = state.Circling = false;
            actor.transform.position = waterNavigation.Project(actor.Definition, position); actor.Cell = grid.WorldToCell(actor.transform.position);
            state.BreathRemaining = Mathf.Clamp(breath, 0, actor.Definition.Aquatic.breathHoldSeconds);
            actor.Motion.Velocity = Vector3.ClampMagnitude(velocity, actor.Definition.Aquatic.swimSpeed * Mathf.Max(1, actor.Definition.Aquatic.ambushRushMultiplier));
        }
#if UNITY_EDITOR
        private int PredictSwimming(CreatureAgent actor, Vector3[] points)
        {
            var state = SwimmingState(actor); var motion = actor.Motion; var settings = actor.Definition.Aquatic;
            Vector3 position = actor.transform.position, velocity = motion.Velocity; int count = 1, cursor = 0; points[0] = position;
            if (SwimmingControlled(actor) || actor.Activity == CreatureActivity.Feeding || actor.Activity == CreatureActivity.Attacking
                || actor.Activity == CreatureActivity.Ambushing || actor.Activity == CreatureActivity.Sleeping && !settings.continuousSwimming) return count;
            float requested = settings.swimSpeed * (actor.Activity == CreatureActivity.Sleeping ? settings.restingSpeedMultiplier : 1);
            if (actor.Activity == CreatureActivity.DraggingPrey) requested *= settings.dragSpeedMultiplier;
            for (int i = 1; i < points.Length * 3 && count < points.Length; i++)
            {
                while (cursor < motion.Path.Count && Vector3.Distance(position, motion.Path[cursor].Position) <= settings.arrivalDistance) cursor++;
                float lookAhead = Mathf.Max(TravelProfile(actor).Radius * 2, velocity.magnitude * actor.Definition.Locomotion.swimming.lookAheadSeconds);
                while (motion.Path.Count - cursor > 1 && motion.Path[cursor + 1].Passage == null
                    && Vector3.Distance(position, motion.Path[cursor].Position) < lookAhead
                    && waterNavigation.Clear(TravelProfile(actor), position, motion.Path[cursor + 1].Position)) cursor++;
                if (!state.Circling && cursor >= motion.Path.Count) break;
                var target = state.Circling ? SwimmingCircleTarget(actor, position) : motion.Path[cursor].Position;
                float desired = SwimmingDesiredSpeed(actor, position, target, requested, motion.Path.Count - cursor, state.Circling);
                velocity = SwimmingVelocityStep(actor, velocity, AvoidanceDirection(actor, target - position, desired, true, true), desired, CreatureLocomotion.MaximumStep,
                    !state.Circling && motion.Path.Count - cursor <= 1 && !motion.PursuitActive);
                var raw = position + velocity * CreatureLocomotion.MaximumStep; var next = waterNavigation.Project(actor.Definition, raw);
                if (Mathf.Abs(next.y - raw.y) > .001f) velocity.y = 0;
                if (!waterNavigation.Clear(TravelProfile(actor), position, next)) break;
                position = next; if (i % 3 == 0) points[count++] = position;
            }
            return count;
        }
#endif
    }
}
