using System;
using UnityEngine;

namespace Mythologicum
{
    [Serializable]
    public sealed class CreatureLocomotionProfile
    {
        [Min(.1f)] public float acceleration = 5;
        [Min(.1f)] public float braking = 7;
        [Tooltip("Maximum sideways acceleration in metres/second squared. Higher nimbleness means tighter turns; turning radius grows with speed squared.")]
        [Min(.1f)] public float nimbleness = 9;
        [Min(1)] public float maximumTurnDegrees = 300;
        [Min(.05f)] public float lookAheadSeconds = .45f;
        [Min(0)] public int wanderContinuations = 3;
        [Range(.1f, 1f), Tooltip("Turning margin on approaches that must stop. Lower values brake earlier to avoid orbiting a nearby goal.")]
        public float arrivalTurnMargin = .8f;
        public void Validate()
        {
            acceleration = Mathf.Max(.1f, acceleration); braking = Mathf.Max(.1f, braking);
            nimbleness = Mathf.Max(.1f, nimbleness); maximumTurnDegrees = Mathf.Max(1, maximumTurnDegrees);
            lookAheadSeconds = Mathf.Max(.05f, lookAheadSeconds); wanderContinuations = Mathf.Max(0, wanderContinuations);
            arrivalTurnMargin = Mathf.Clamp(arrivalTurnMargin, .1f, 1);
        }
    }

    [Serializable]
    public sealed class CreatureLocomotionSettings
    {
        [Header("Local avoidance")]
        public CrowdAvoidanceSettings avoidance = new CrowdAvoidanceSettings();
        [Header("Movement transitions")]
        [Min(0), Tooltip("Seconds to blend visible body height when crossing a shallow-water or swamp shoreline. Navigation keeps its valid physical pose.")]
        public float shorelineBlendSeconds = .3f;
        [Min(0), Tooltip("Extra height above the actual fence when climbing.")]
        public float fenceClimbClearance = .65f;
        [Range(.05f, 1), Tooltip("Fraction of a fence crossing spent smoothly turning towards it.")]
        public float traversalTurnFraction = .3f;
        public CreatureLocomotionProfile ground = new CreatureLocomotionProfile();
        public CreatureLocomotionProfile swimming = new CreatureLocomotionProfile
            { acceleration = 2, braking = 2.5f, nimbleness = 3, maximumTurnDegrees = 120, lookAheadSeconds = .8f, wanderContinuations = 8 };
        public CreatureLocomotionProfile flying = new CreatureLocomotionProfile
            { acceleration = 2.5f, braking = 3, nimbleness = 4, maximumTurnDegrees = 140, lookAheadSeconds = .9f, wanderContinuations = 10 };
        [Tooltip("Head-on speed into a fence needed for a visible impact. Glancing impacts slide instead.")]
        [Min(.1f)] public float splatSpeed = 2.5f;
        [Range(0, 1)] public float splatHeadOnFraction = .65f;
        [Min(.05f)] public float splatRecoverySeconds = .7f;
        [Range(0, .8f)] public float splatSquash = .3f;
        [Range(0, 1)] public float glancingSpeedRetention = .8f;
        [Min(.005f)] public float stoppedSpeed = .08f;
        [Header("Moving-prey pursuit")]
        [Min(.05f), Tooltip("Seconds between visible-prey tracking and route updates. Does not extend sight or prey memory.")]
        public float pursuitRefreshSeconds = .15f;
        [Min(0), Tooltip("Aim this far ahead along visible prey velocity. A blocked prediction falls back to the prey's actual position.")]
        public float pursuitLeadSeconds = .25f;
        public void Validate()
        {
            ground ??= new CreatureLocomotionProfile();
            swimming ??= new CreatureLocomotionProfile { acceleration = 2, braking = 2.5f, nimbleness = 3, maximumTurnDegrees = 120 };
            flying ??= new CreatureLocomotionProfile { acceleration = 2.5f, braking = 3, nimbleness = 4, maximumTurnDegrees = 140 };
            ground.Validate(); swimming.Validate(); flying.Validate();
            shorelineBlendSeconds = Mathf.Max(0, shorelineBlendSeconds);
            fenceClimbClearance = Mathf.Max(0, fenceClimbClearance);
            traversalTurnFraction = Mathf.Clamp(traversalTurnFraction, .05f, 1);
            splatSpeed = Mathf.Max(.1f, splatSpeed); splatHeadOnFraction = Mathf.Clamp01(splatHeadOnFraction);
            splatRecoverySeconds = Mathf.Max(.05f, splatRecoverySeconds); splatSquash = Mathf.Clamp(splatSquash, 0, .8f);
            glancingSpeedRetention = Mathf.Clamp01(glancingSpeedRetention); stoppedSpeed = Mathf.Max(.005f, stoppedSpeed);
            pursuitRefreshSeconds = Mathf.Max(.05f, pursuitRefreshSeconds); pursuitLeadSeconds = Mathf.Max(0, pursuitLeadSeconds);
        }
    }

    /// <summary>The same deterministic integration is used by movement and its developer preview.
    /// Coordinates and speeds are world metres; this has no construction-grid dependency.</summary>
    public static class CreatureLocomotion
    {
        public const float MaximumStep = 1f / 30;
        public static Vector3 VelocityStep(Vector3 velocity, Vector3 forward, Vector3 desiredDirection,
            float desiredSpeed, CreatureLocomotionProfile settings, float dt)
        {
            velocity.y = 0; desiredDirection.y = 0; forward.y = 0;
            float speed = velocity.magnitude;
            if (desiredDirection.sqrMagnitude < .000001f || desiredSpeed <= 0)
                return Vector3.MoveTowards(velocity, Vector3.zero, Mathf.Max(.1f, settings.braking) * dt);
            Vector3 heading = speed > .001f ? velocity / speed : forward.normalized;
            if (heading.sqrMagnitude < .1f) heading = desiredDirection.normalized;
            float angle = Vector3.Angle(heading, desiredDirection);
            // Tight corners are approached more slowly, but direction changes still
            // obey the lateral acceleration limit instead of instantly rotating velocity.
            float cornerSpeed = Mathf.Lerp(1, .2f, Mathf.InverseLerp(30, 150, angle));
            float targetSpeed = desiredSpeed * cornerSpeed;
            float nextSpeed = Mathf.MoveTowards(speed, targetSpeed,
                Mathf.Max(.1f, targetSpeed < speed ? settings.braking : settings.acceleration) * dt);
            float radians = Mathf.Min(Mathf.Max(1, settings.maximumTurnDegrees) * Mathf.Deg2Rad,
                Mathf.Max(.1f, settings.nimbleness) / Mathf.Max(.2f, speed));
            Vector3 direction = Vector3.RotateTowards(heading, desiredDirection.normalized, radians * dt, 0).normalized;
            return direction * nextSpeed;
        }

        /// <summary>Swept circle against a finite segment, including round end caps.</summary>
        public static bool SweepFence(Vector3 from, Vector3 to, Vector3 a, Vector3 b, float radius,
            out float fraction, out Vector3 normal)
        {
            from.y = to.y = a.y = b.y = 0;
            Vector3 delta = to - from, axis = (b - a).normalized;
            Vector3 perpendicular = new Vector3(-axis.z, 0, axis.x);
            fraction = float.PositiveInfinity; normal = Vector3.zero;
            float length = Vector3.Distance(a, b), signed = Vector3.Dot(from - a, perpendicular);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 n = perpendicular * side; float rate = Vector3.Dot(delta, n);
                if (rate >= -.000001f) continue;
                // A spawn, tight turn or crowd contact can already overlap the
                // fence's clearance capsule. Its entry time is then negative;
                // rejecting that root lets the next step pass through the wall.
                // Block only deeper penetration, leaving outward/tangent motion free.
                float clearance = signed * side, startAlong = Vector3.Dot(from - a, axis);
                if (clearance >= 0 && clearance < radius && startAlong >= 0 && startAlong <= length)
                { fraction = 0; normal = n; continue; }
                float t = (radius - signed * side) / rate;
                float along = Vector3.Dot(from + delta * Mathf.Max(0, t) - a, axis);
                if (t <= 1 && t >= -.001f && along >= 0 && along <= length && t < fraction)
                { fraction = Mathf.Max(0, t); normal = n; }
            }
            TestCap(from, delta, a, radius, ref fraction, ref normal);
            TestCap(from, delta, b, radius, ref fraction, ref normal);
            return fraction <= 1;
        }
        private static void TestCap(Vector3 from, Vector3 delta, Vector3 center, float radius,
            ref float fraction, ref Vector3 normal)
        {
            var offset = from - center; float aa = delta.sqrMagnitude;
            if (aa < .0000001f) return;
            float bb = Vector3.Dot(offset, delta), cc = offset.sqrMagnitude - radius * radius;
            float discriminant = bb * bb - aa * cc;
            if (discriminant < 0 || bb >= 0) return;
            float t = Mathf.Max(0, (-bb - Mathf.Sqrt(discriminant)) / aa);
            if (t > 1 || t >= fraction) return;
            var n = (from + delta * t - center).normalized;
            if (Vector3.Dot(delta, n) >= 0) return;
            fraction = t; normal = n;
        }
    }
}
