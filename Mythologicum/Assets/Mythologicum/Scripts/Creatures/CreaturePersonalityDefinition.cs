using System;
using UnityEngine;

namespace Mythologicum
{
    [Serializable]
    public sealed class CreaturePersonalityTrait
    {
        [Tooltip("Stable save ID. Keep this unchanged when renaming the displayed trait.")]
        public string id;
        public string displayName;
        public string description;
        [Min(0)] public float weight = 1;
        [Range(.1f, 4)] public float fearGain = 1;
        [Range(.1f, 4)] public float fearRecovery = 1;
        [Range(.1f, 4)] public float escapePressure = 1;
        [Tooltip("Scales dissatisfaction with an unsuitable herd, without changing species group limits.")]
        [Range(.1f, 4)] public float herdDissatisfaction = 1;
        public string Name => Loc.Resolve(displayName);
        public string Description => Loc.Resolve(description);
        internal static readonly CreaturePersonalityTrait Neutral = new CreaturePersonalityTrait {
            displayName = "creature.personality.neutral", description = "creature.personality.neutral.description" };
    }

    /// <summary>Weighted individual variation, composed with species rules rather than separate AI branches.</summary>
    [CreateAssetMenu(menuName = "Mythologicum/Creature personalities", fileName = "PersonalitySettings")]
    public sealed class CreaturePersonalityDefinition : ScriptableObject
    {
        [Min(0), Tooltip("Weight for a creature without a pronounced trait.")]
        public float neutralWeight = 2;
        public CreaturePersonalityTrait[] traits = Array.Empty<CreaturePersonalityTrait>();
        private static CreaturePersonalityDefinition current;
        public static CreaturePersonalityDefinition Current {
            get {
                if (current != null) return current;
                current = Resources.Load<CreaturePersonalityDefinition>("Creatures/PersonalitySettings");
                if (current == null) { current = CreateInstance<CreaturePersonalityDefinition>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
        public CreaturePersonalityTrait Resolve(string id)
        {
            if (!string.IsNullOrEmpty(id)) foreach (var trait in traits ?? Array.Empty<CreaturePersonalityTrait>())
                if (trait != null && trait.id == id) return trait;
            return CreaturePersonalityTrait.Neutral;
        }
        /// <summary>Pure weighted selection. The caller supplies randomness only when creating a new individual.</summary>
        public string Choose(float sample)
        {
            double total = Weight(neutralWeight);
            foreach (var trait in traits ?? Array.Empty<CreaturePersonalityTrait>())
                if (trait != null && !string.IsNullOrEmpty(trait.id)) total += Weight(trait.weight);
            if (total <= 0) return null;
            double cursor = Mathf.Clamp(float.IsNaN(sample) ? 0 : sample, 0, .999999f) * total - Weight(neutralWeight);
            if (cursor < 0) return null;
            foreach (var trait in traits ?? Array.Empty<CreaturePersonalityTrait>()) {
                if (trait == null || string.IsNullOrEmpty(trait.id)) continue;
                cursor -= Weight(trait.weight); if (cursor < 0) return trait.id;
            }
            return null;
        }
        // Bad tuning must never introduce NaN, negative rates or complete immunity to needs.
        public static float Multiplier(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 1 : Mathf.Clamp(value, .1f, 4);
        private static double Weight(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0 : Math.Max(0, value);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => current = null;
    }
}
