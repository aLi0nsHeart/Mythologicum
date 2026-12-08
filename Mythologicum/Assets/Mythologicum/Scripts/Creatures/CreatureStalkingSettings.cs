using System;
using UnityEngine;

namespace Mythologicum
{
    [Serializable]
    public sealed class CreatureStalkingSettings
    {
        public bool enabled;
        [Tooltip("Wait in actual cover even before prey is visible, rather than only approaching an already selected victim.")]
        public bool waitInCover;
        public bool useTrees = true, useBushes = true, perchInTrees;
        [Min(.1f)] public float coverSearchRadiusMetres = 20;
        [Min(.1f)] public float coverSearchRetrySeconds = 2;
        [Min(0)] public float treeCoverPreference = 3;
        [Min(.1f)] public float perchHeight = 1.8f;
        [Min(.1f)] public float hiddenDetectionRange = 1.25f;
        [Min(.1f)] public float ambushChaseSeconds = 10;
        [Min(1)] public int coverSearchSteps = 10;
        [Min(0)] public int coverTreeRadius = 1;
        [Min(1)] public int minimumCoverTrees = 1;
        [Range(.05f, 1f)] public float stalkSpeedMultiplier = .45f;
        [Min(0)] public float minimumStalkSeconds = 2f;
        [Min(.1f)] public float maximumStalkSeconds = 9f;
        [Min(.1f)] public float ambushRange = 3f;
        [Min(.1f)] public float preferredCoverDistance = 5f;
        [Min(0)] public float coverWaitSeconds = 1f;
        [Min(0)] public float crouchOffset = .28f;

        public void Validate()
        {
            coverSearchSteps = Math.Max(1, Math.Min(64, coverSearchSteps));
            coverTreeRadius = Math.Max(0, Math.Min(8, coverTreeRadius)); minimumCoverTrees = Math.Max(1, minimumCoverTrees);
            stalkSpeedMultiplier = Mathf.Clamp(Amount(stalkSpeedMultiplier), .05f, 1);
            minimumStalkSeconds = Amount(minimumStalkSeconds);
            maximumStalkSeconds = Mathf.Max(.1f, minimumStalkSeconds, Amount(maximumStalkSeconds));
            ambushRange = Mathf.Max(.1f, Amount(ambushRange)); preferredCoverDistance = Mathf.Max(.1f, Amount(preferredCoverDistance));
            coverWaitSeconds = Amount(coverWaitSeconds); crouchOffset = Amount(crouchOffset);
            coverSearchRadiusMetres = Mathf.Max(.1f, Amount(coverSearchRadiusMetres));
            coverSearchRetrySeconds = Mathf.Max(.1f, Amount(coverSearchRetrySeconds));
            treeCoverPreference = Amount(treeCoverPreference); perchHeight = Mathf.Max(.1f, Amount(perchHeight));
            hiddenDetectionRange = Mathf.Max(.1f, Amount(hiddenDetectionRange)); ambushChaseSeconds = Mathf.Max(.1f, Amount(ambushChaseSeconds));
        }
        private static float Amount(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0 : Math.Max(0, value);
    }
}
