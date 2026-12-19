using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private readonly CrowdAvoidance crowd = new CrowdAvoidance();
        private Vector3 AvoidanceDirection(CreatureAgent actor, Vector3 direction, float speed, bool volume, bool preview = false)
        {
            var motion = actor.Motion; var settings = actor.Definition.Locomotion.avoidance;
            if (settings == null || !settings.enabled || speed <= 0 || motion.Recovering || motion.CrowdRecovery.Active || motion.ActivePassage != null) return direction;
            if (!preview && time >= motion.AvoidanceAfter)
            {
                float phase = (unchecked((uint)actor.GetInstanceID()) % 17) / 16f;
                motion.AvoidanceAfter = time + Mathf.Max(.05f, settings.refreshSeconds) * Mathf.Lerp(.85f, 1.15f, phase);
                var lookAheadVelocity=direction.normalized*speed;
                if(motion.Path.Count<=1&&Interactions.TryGet(actor,actor.Activity==CreatureActivity.SeekingWater?InteractionKind.Drinking:InteractionKind.Grazing,time,out var spot))
                    lookAheadVelocity=Vector3.ClampMagnitude(lookAheadVelocity,HorizontalDistance(actor.transform.position,spot.Position)/Mathf.Max(.05f,settings.anticipationSeconds));
                motion.AvoidanceCorrection = crowd.Correction(actor, lookAheadVelocity, settings, volume);
                if (motion.AvoidanceCorrection.sqrMagnitude > .0001f)
                {
                    var origin = actor.transform.position; var travel = TravelProfile(actor);
                    var probe = origin + CrowdAvoidance.Direction(direction, motion.AvoidanceCorrection).normalized
                        * Mathf.Min(1, speed * settings.anticipationSeconds);
                    bool clear = volume ? actor.Definition.Flight.canFly ? airNavigation.Clear(travel, origin, probe)
                        : waterNavigation.Clear(travel, origin, waterNavigation.Project(actor.Definition, probe))
                        : !movementGeometry.SweepFence(travel, origin, probe, travel.Radius, out _, out _, out _)
                            && movementGeometry.ClearMotion(travel, origin, probe, travel.Radius);
                    if (!clear) motion.AvoidanceCorrection = Vector3.zero;
                }
            }
            return CrowdAvoidance.Direction(direction, motion.AvoidanceCorrection);
        }
    }
}
