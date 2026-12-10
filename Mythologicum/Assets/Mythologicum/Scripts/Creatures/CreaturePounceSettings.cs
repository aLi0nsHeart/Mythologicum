using System;
using UnityEngine;

namespace Mythologicum
{
    [Serializable]
    public sealed class CreaturePounceSettings
    {
        public bool enabled;
        public bool fromAmbush = true, duringChase = true;
        [Min(.1f)] public float maximumDistance = 7;
        [Min(.1f)] public float minimumChaseDistance = 2.5f;
        [Min(.1f)] public float speed = 12;
        [Min(0)] public float arcHeight = 1.2f;
        [Min(0)] public float energyCost = 12;
        [Min(0)] public float minimumEnergyReserve = 10;
        [Min(.1f)] public float cooldownSeconds = 7;
        [Min(.05f)] public float blockedLandingSeconds = .25f;
        [Min(.05f)] public float attemptRetrySeconds = .25f;
        public void Validate()
        {
            maximumDistance = Mathf.Max(.1f, maximumDistance);
            minimumChaseDistance = Mathf.Clamp(minimumChaseDistance, .1f, maximumDistance);
            speed = Mathf.Max(.1f, speed); arcHeight = Mathf.Max(0, arcHeight);
            energyCost = Mathf.Clamp(energyCost, 0, 100); minimumEnergyReserve = Mathf.Clamp(minimumEnergyReserve, 0, 100);
            cooldownSeconds = Mathf.Max(.1f, cooldownSeconds); blockedLandingSeconds = Mathf.Max(.05f, blockedLandingSeconds);
            attemptRetrySeconds = Mathf.Max(.05f, attemptRetrySeconds);
        }
    }
    internal sealed class CreaturePounceRuntime
    {
        internal bool Active, Blocked;
        internal Vector3 Start, End;
        internal float Duration, Elapsed, ReadyAt, CheckAfter;
    }
}
