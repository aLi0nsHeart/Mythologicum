using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private void BeginPassageFacing(CreatureAgent actor) => actor.Motion.TraversalFacingStart = actor.transform.rotation;
        private void BlendPassageFacing(CreatureAgent actor, float progress)
        {
            var direction = PassageEnd(actor) - PassageStart(actor); direction.y = 0;
            if (direction.sqrMagnitude < .0001f) return;
            float blend = Mathf.SmoothStep(0, 1, progress / Mathf.Max(.05f, actor.Definition.Locomotion.traversalTurnFraction));
            actor.transform.rotation = Quaternion.Slerp(actor.Motion.TraversalFacingStart, Quaternion.LookRotation(direction), blend);
        }
        private void ObserveShoreline(CreatureAgent actor, Vector3 before, Vector3 after)
        {
            if (actor.ExternallyControlled || !actor.Definition.Aquatic.canSwim || actor.Definition.Flight.canFly) return;
            var water = actor.Definition.Aquatic;
            bool wasWet = water.IsSwimmable(grid, grid.WorldToCell(before)), isWet = water.IsSwimmable(grid, grid.WorldToCell(after));
            if (wasWet == isWet) return;
            float seconds = actor.Definition.Locomotion.shorelineBlendSeconds;
            // This blends only the visible model. Physics, bank clearance and occupancy
            // continue to use the real, valid position supplied by navigation.
            if (seconds <= 0 || Mathf.Abs(before.y - after.y) < .02f) return;
            float previous = Mathf.SmoothStep(0, 1, Mathf.Clamp01(actor.Motion.ShorelineBlendRemaining / seconds));
            actor.Motion.ShorelineVisualOffset = actor.Motion.ShorelineVisualOffset * previous + Vector3.up * (before.y - after.y);
            actor.Motion.ShorelineBlendRemaining = seconds;
        }
        private void AnimateShoreline(CreatureAgent actor)
        {
            var motion = actor.Motion;
            if (motion.ShorelineBlendRemaining <= 0 || actor.Body == null) return;
            if (!actor.Alive || actor.IsSedated || actor.CarriedBy != null || actor.CapturedBy != null || actor.IsUnderground)
            { motion.ShorelineVisualOffset = Vector3.zero; motion.ShorelineBlendRemaining = 0; return; }
            float fraction = Mathf.Clamp01(motion.ShorelineBlendRemaining / Mathf.Max(.001f, actor.Definition.Locomotion.shorelineBlendSeconds));
            actor.Body.localPosition += actor.transform.InverseTransformVector(motion.ShorelineVisualOffset * Mathf.SmoothStep(0, 1, fraction));
        }
    }
}
