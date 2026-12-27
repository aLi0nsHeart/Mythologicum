using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private Vector3 PrepareFlightTarget(CreatureAgent actor, Vector3 target)
        {
            var state = FlightState(actor); var settings = actor.Definition.Flight;
            if (state.ManualTarget) return target;
            state.Landed = false;
            state.Circling = false;
            // Stone sleepers land only on the explicit elevated destination from PlanAir.
            state.Landing = state.LandingForSleep || FlightLandedActivity(actor.Activity)
                || actor.WantsSleep && actor.Definition.Shelter.mode != CreatureShelterMode.StonePerch;
            float floor = airNavigation.Floor(actor.Definition, target), ceiling = airNavigation.Ceiling(actor.Definition, target);
            if (state.Landing) target.y = floor;
            else if (actor.Prey != null && actor.Activity == CreatureActivity.Hunting) target.y = Mathf.Max(floor, target.y);
            else if (target.y <= floor + .05f) target.y = floor + Random.Range(settings.minimumCruiseHeight, Mathf.Max(settings.minimumCruiseHeight, settings.cruiseHeight + settings.heightVariation));
            target.y = Mathf.Clamp(target.y, floor, Mathf.Max(floor, ceiling));
            return target;
        }
        private bool PlanAir(CreatureAgent actor, Vector3 target, bool landing)
        {
            var state = FlightState(actor); state.ManualTarget = true; state.Landing = landing; state.Circling = false;
            if (Vector3.Distance(actor.transform.position, target) > actor.Definition.Flight.arrivalDistance) state.Landed = false;
            try { return SetGoal(actor, target, true); }
            finally { state.ManualTarget = false; }
        }
        private void MoveFlying(CreatureAgent actor, float dt)
        {
            if (FlightControlled(actor) || actor.Activity == CreatureActivity.Sleeping
                || actor.Activity == CreatureActivity.ClimbingTree || actor.Activity == CreatureActivity.DescendingTree) return;
            var state = FlightState(actor); var settings = actor.Definition.Flight;
            if (state.HuntPhase == AerialHuntPhase.Eating || state.Landed && (actor.Activity == CreatureActivity.Feeding
                || actor.Activity == CreatureActivity.Grazing || actor.Activity == CreatureActivity.Drinking))
            { actor.Motion.Velocity = Vector3.zero; return; }
            if (state.Circling && state.HuntPhase == AerialHuntPhase.None && time >= state.CircleUntil && !actor.WantsSleep)
                TryWanderWorld(actor, false);
            if (TickAerialNeeds(actor, dt)) return;
            if (state.HuntPhase == AerialHuntPhase.None) RefreshPursuit(actor);
            if (actor.Motion.Result == CreaturePathResult.Pending && actor.Motion.Destination.HasValue)
            {
                if (time < actor.Motion.ReplanAfter) return;
                PlanAir(actor, actor.Motion.Destination.Value, state.Landing);
            }
            if (state.LandingForSleep && !state.Landing && state.HuntPhase == AerialHuntPhase.None)
                PlanAir(actor, FlightBase(actor.Definition, actor.transform.position), true);
            if (actor.Motion.Path.Count == 0)
            {
                if (state.Landing && actor.Motion.Destination.HasValue || FlightAltitude(actor) < .05f && actor.Activity == CreatureActivity.Resting && actor.StateTimer > 0) return;
                if (state.Landing) state.Landing = false;
                if (!settings.canHover && !state.Circling && !BeginCircling(actor))
                { TryLandNearby(actor); return; }
            }
            float remaining = dt;
            while (remaining > .000001f)
            {
                float step = Mathf.Min(CreatureLocomotion.MaximumStep, remaining); remaining -= step;
                Vector3 position = actor.transform.position; var motion = actor.Motion;
                float arrival = settings.arrivalDistance;
                while (motion.Path.Count > 0 && Vector3.Distance(position, motion.Path[0].Position)
                    <= (state.Landing && motion.Path.Count == 1 ? Mathf.Min(arrival, simulation.navigationArrivalDistance) : arrival)) motion.Path.Advance();
                float lookAhead = Mathf.Max(TravelProfile(actor).Radius * 2, motion.Speed * actor.Definition.Locomotion.flying.lookAheadSeconds);
                while (motion.Path.Count > 1 && Vector3.Distance(position, motion.Path[0].Position) < lookAhead
                    && airNavigation.Clear(TravelProfile(actor), position, motion.Path[1].Position)) motion.Path.Advance();
                if (motion.Path.Count == 0 && !state.Circling)
                {
                    if (state.Landing)
                    {
                        if (motion.Destination.HasValue && Vector3.Distance(position, motion.Destination.Value) <= Mathf.Min(arrival, simulation.navigationArrivalDistance))
                        {
                            // Touchdown consumes only the final short landing segment.
                            if (airNavigation.Clear(TravelProfile(actor), position, motion.Destination.Value)) actor.transform.position = motion.Destination.Value;
                            motion.Velocity = Vector3.zero; state.Landed = true; state.Altitude = Mathf.Max(0, actor.transform.position.y - airNavigation.Floor(actor.Definition, actor.transform.position));
                            return;
                        }
                        return;
                    }
                    if (settings.canHover) { motion.Velocity = Vector3.MoveTowards(motion.Velocity, Vector3.zero, actor.Definition.Locomotion.flying.braking * step); return; }
                    if (!BeginCircling(actor)) { TryLandNearby(actor); return; }
                }
                Vector3 target;
                if (state.Circling)
                {
                    float angle = Mathf.Atan2(position.z - state.CircleCenter.z, position.x - state.CircleCenter.x);
                    float lead = Mathf.Clamp(actor.Definition.Locomotion.flying.lookAheadSeconds * settings.flightSpeed / settings.orbitRadius, .15f, .8f);
                    target = state.CircleCenter + new Vector3(Mathf.Cos(angle + lead * state.CircleDirection), 0, Mathf.Sin(angle + lead * state.CircleDirection)) * settings.orbitRadius;
                    if (state.HuntPhase == AerialHuntPhase.None) actor.Activity = CreatureActivity.Circling;
                }
                else target = motion.Path[0].Position;
                bool landingEnd = state.Landing && motion.Path.Count <= 1;
                float speed = FlightDesiredSpeed(actor, position, target, motion.Path.Count > 1 ? motion.Path[1].Position : (Vector3?)null, state.Circling, landingEnd);
                Vector3 velocity = FlightVelocityStep(actor, motion.Velocity, AvoidanceDirection(actor, target - position, speed, true), speed, step, landingEnd);
                Vector3 proposed = position + velocity * step;
                if (!airNavigation.Clear(TravelProfile(actor), position, proposed))
                {
                    // Retry at the same world pose; no projection through a roof/wall.
                    motion.Velocity = Vector3.zero; state.Circling = false;
                    motion.Path.Clear();
                    if (motion.Destination.HasValue)
                    { motion.Result = CreaturePathResult.Pending; motion.ReplanAfter = time + simulation.navigationReplanSeconds; }
                    else if (!state.Landing && !BeginCircling(actor)) TryLandNearby(actor);
                    return;
                }
                Vector3 oldHeading = motion.Velocity; oldHeading.y = 0; Vector3 heading = velocity; heading.y = 0;
                if (heading.sqrMagnitude > .0001f)
                {
                    float turn = oldHeading.sqrMagnitude > .0001f ? Vector3.SignedAngle(oldHeading, heading, Vector3.up) / Mathf.Max(.001f, step) : 0;
                    state.Bank = Mathf.MoveTowards(state.Bank, Mathf.Clamp(turn * .4f, -settings.bankDegrees, settings.bankDegrees), settings.bankDegrees * step * 4);
                    actor.transform.rotation = Quaternion.LookRotation(heading);
                }
                actor.transform.position = proposed; actor.Cell = grid.WorldToCell(proposed);
                motion.Velocity = velocity; motion.SteeringTarget = target; motion.DesiredSpeed = motion.RequestedSpeed = speed;
                state.Altitude = Mathf.Max(0, proposed.y - airNavigation.Floor(actor.Definition, proposed));
                FollowAerialCargo(actor);
            }
        }
        private float FlightDesiredSpeed(CreatureAgent actor, Vector3 position, Vector3 target, Vector3? next, bool circling, bool landing)
        {
            var settings = actor.Definition.Flight; var tuning = actor.Definition.Locomotion.flying;
            float speed = actor.Activity == CreatureActivity.Hunting || actor.Activity == CreatureActivity.Fleeing ? settings.pursuitSpeed : settings.flightSpeed;
            if (actor.FlightState.Cargo != null) speed *= settings.carryingSpeedMultiplier;
            if (landing)
            {
                float distance = Vector3.Distance(position, target);
                speed = Mathf.Min(speed, Mathf.Min(Mathf.Sqrt(2 * tuning.braking * distance), distance * Mathf.Max(.1f, settings.landingResponse)));
            }
            else if (!settings.canHover) speed = Mathf.Max(settings.minimumAirSpeed, speed);
            if (!circling && next.HasValue)
            {
                float corner = Vector3.Angle(target - position, next.Value - target);
                if (corner > 30)
                {
                    float radius = Vector3.Distance(position, target) / (2 * Mathf.Sin(Mathf.Min(90, corner) * Mathf.Deg2Rad));
                    speed = Mathf.Min(speed, Mathf.Max(settings.minimumAirSpeed, tuning.arrivalTurnMargin * Mathf.Sqrt(tuning.nimbleness * radius)));
                }
            }
            return speed;
        }
        private Vector3 FlightVelocityStep(CreatureAgent actor, Vector3 velocity, Vector3 direction, float speed, float dt, bool landing)
        {
            var settings = actor.Definition.Flight; var tuning = actor.Definition.Locomotion.flying;
            float current = velocity.magnitude;
            Vector3 heading = current > .01f ? velocity / current : direction.normalized;
            float radians = Mathf.Min(tuning.maximumTurnDegrees * Mathf.Deg2Rad, tuning.nimbleness / Mathf.Max(.2f, current));
            Vector3 steered = Vector3.RotateTowards(heading, direction.normalized, radians * dt, 0);
            if (landing)
            {
                float bearing = Vector3.Angle(heading, direction);
                if (bearing > 30)
                {
                    float radius = direction.magnitude / (2 * Mathf.Sin(Mathf.Min(90, bearing) * Mathf.Deg2Rad));
                    speed = Mathf.Min(speed, tuning.arrivalTurnMargin * Mathf.Min(tuning.maximumTurnDegrees * Mathf.Deg2Rad * radius, Mathf.Sqrt(tuning.nimbleness * radius)));
                }
            }
            float next = Mathf.MoveTowards(current, speed, (speed < current ? tuning.braking : tuning.acceleration) * dt);
            var result = steered * next;
            result.y = Mathf.MoveTowards(velocity.y, Mathf.Clamp(result.y, -settings.descentSpeed, settings.riseSpeed), settings.verticalAcceleration * dt);
            return result;
        }
        private bool BeginCircling(CreatureAgent actor)
        {
            var state = FlightState(actor); var settings = actor.Definition.Flight;
            Vector3 heading = actor.Motion.Velocity; heading.y = 0;
            if (heading.sqrMagnitude < .01f) heading = actor.transform.forward; else heading.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, heading);
            for (int sign = 1; sign >= -1; sign -= 2)
            {
                Vector3 center = actor.transform.position + side * settings.orbitRadius * sign;
                bool clear = true; Vector3 previous = actor.transform.position;
                for (int i = 0; i < 16; i++)
                {
                    float angle = i * Mathf.PI / 8;
                    Vector3 point = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * settings.orbitRadius;
                    if (!airNavigation.Clear(TravelProfile(actor), previous, point)) { clear = false; break; }
                    previous = point;
                }
                if (!clear) continue;
                state.CircleCenter = center; state.CircleDirection = -sign; state.CircleUntil = time + Mathf.Max(1, PauseDuration(actor));
                state.Circling = true; state.Landing = false; state.Landed = false;
                actor.Motion.Path.Clear(); actor.Motion.Destination = center; return true;
            }
            return false;
        }
        private bool TryLandNearby(CreatureAgent actor)
        {
            Vector3 origin = actor.transform.position;
            for (int ring = 0; ring < 4; ring++) for (int spoke = 0; spoke < (ring == 0 ? 1 : 8); spoke++)
            {
                float angle = spoke * Mathf.PI / 4;
                var point = origin + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * ring * actor.Definition.Flight.orbitRadius;
                point = FlightBase(actor.Definition, point);
                if (PlanAir(actor, point, true)) return true;
            }
            return false;
        }
#if UNITY_EDITOR
        private int PredictFlight(CreatureAgent actor, Vector3[] points)
        {
            var state = FlightState(actor); Vector3 position = actor.transform.position, velocity = actor.Motion.Velocity;
            int count = 1, cursor = 0; points[0] = position;
            if (FlightControlled(actor) || actor.Activity == CreatureActivity.Sleeping
                || actor.Activity == CreatureActivity.ClimbingTree || actor.Activity == CreatureActivity.DescendingTree
                || state.HuntPhase == AerialHuntPhase.Eating || state.BuildingNest.HasValue && state.Landed
                || state.Landed && (actor.Activity == CreatureActivity.Feeding || actor.Activity == CreatureActivity.Grazing
                    || actor.Activity == CreatureActivity.Drinking)) return count;
            for (int i = 1; i < points.Length * 3 && count < points.Length; i++)
            {
                while (cursor < actor.Motion.Path.Count && Vector3.Distance(position, actor.Motion.Path[cursor].Position)
                    <= (state.Landing && actor.Motion.Path.Count - cursor == 1 ? Mathf.Min(actor.Definition.Flight.arrivalDistance, simulation.navigationArrivalDistance) : actor.Definition.Flight.arrivalDistance)) cursor++;
                float lookAhead = Mathf.Max(TravelProfile(actor).Radius * 2, velocity.magnitude * actor.Definition.Locomotion.flying.lookAheadSeconds);
                while (actor.Motion.Path.Count - cursor > 1 && Vector3.Distance(position, actor.Motion.Path[cursor].Position) < lookAhead
                    && airNavigation.Clear(TravelProfile(actor), position, actor.Motion.Path[cursor + 1].Position)) cursor++;
                Vector3 target = cursor < actor.Motion.Path.Count ? actor.Motion.Path[cursor].Position : actor.Motion.SteeringTarget;
                if (state.Circling)
                {
                    float angle = Mathf.Atan2(position.z - state.CircleCenter.z, position.x - state.CircleCenter.x);
                    float lead = Mathf.Clamp(actor.Definition.Locomotion.flying.lookAheadSeconds * actor.Definition.Flight.flightSpeed / actor.Definition.Flight.orbitRadius, .15f, .8f);
                    target = state.CircleCenter + new Vector3(Mathf.Cos(angle + lead * state.CircleDirection), 0, Mathf.Sin(angle + lead * state.CircleDirection)) * actor.Definition.Flight.orbitRadius;
                }
                bool landing = state.Landing && actor.Motion.Path.Count - cursor <= 1;
                float speed = FlightDesiredSpeed(actor, position, target, actor.Motion.Path.Count - cursor > 1 ? actor.Motion.Path[cursor + 1].Position : (Vector3?)null, state.Circling, landing);
                velocity = FlightVelocityStep(actor, velocity, AvoidanceDirection(actor, target - position, speed, true, true), speed, CreatureLocomotion.MaximumStep, landing);
                Vector3 next = position + velocity * CreatureLocomotion.MaximumStep;
                if (!airNavigation.Clear(TravelProfile(actor), position, next)) break;
                position = next; if (i % 3 == 0) points[count++] = position;
            }
            return count;
        }
#endif
    }
}
