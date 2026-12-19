using System;
using UnityEngine;

namespace Mythologicum
{
    [Serializable]
    public sealed class ActorRecoverySettings
    {
        public bool enabled = true;
        [Min(.5f), Tooltip("Simulation seconds without useful progress before temporarily ignoring other actors.")]
        public float stuckSeconds = 4;
        [Min(.05f)] public float progressDistance = .25f;
        [Min(.2f)] public float duration = 3;
        [Min(.5f)] public float cooldown = 6;
        [Min(.2f), Tooltip("Maximum local distance for backing out of an already overlapping prop. Fences and habitat boundaries remain solid.")]
        public float overlapEscapeDistance = 4;
    }

    /// <summary>A movement watchdog shared by humans and creatures. Retargeting or
    /// changing passing side does not restart its clock; idling always does.</summary>
    public sealed class ActorRecovery
    {
        public bool Active { get; private set; }
        public int Activations { get; private set; }
        private bool observed;
        private Vector3 anchor, goal;
        private float blocked, remaining, cooldown;

        public void Reset()
        { Active = observed = false; blocked = remaining = cooldown = 0; }

        public bool Tick(Vector3 position, Vector3 destination, float dt, ActorRecoverySettings settings, bool moving)
        {
            if (!moving || settings == null || !settings.enabled)
            { Reset(); return false; }
            if (dt <= 0) return Active;
            cooldown = Mathf.Max(0, cooldown - dt);
            if (Active)
            {
                remaining -= dt;
                if (remaining > 0) return true;
                Active = false; observed = false; cooldown = Mathf.Max(.5f, settings.cooldown);
            }
            if (!observed)
            { observed = true; anchor = position; goal = destination; blocked = 0; return false; }
            float progress = Mathf.Max(.05f, settings.progressDistance);
            // Reaching a waypoint is progress too, even when its last few
            // centimetres are shorter than the ordinary displacement threshold.
            if (Vector3.Distance(position, goal) <= progress && Vector3.Distance(goal, destination) > progress)
            { anchor = position; goal = destination; blocked = 0; }
            // Count displacement AND improvement, so a small orbit or jitter does
            // not look like progress. Keep the original goal through retargets.
            if (Vector3.Distance(anchor, position) >= progress
                && Vector3.Distance(anchor, goal) - Vector3.Distance(position, goal) >= progress)
            { anchor = position; goal = destination; blocked = 0; }
            else blocked += dt;
            if (cooldown > 0 || blocked < Mathf.Max(.5f, settings.stuckSeconds)) return false;
            Active = true; Activations++; remaining = Mathf.Max(.2f, settings.duration); blocked = 0;
            return true;
        }
    }
}
