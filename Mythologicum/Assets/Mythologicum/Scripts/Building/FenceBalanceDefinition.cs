using System;
using UnityEngine;

namespace Mythologicum
{
    [Serializable]
    public sealed class FenceTypeRules
    {
        [Min(0)] public float constructionCost=2;
        [Tooltip("Full health of one fence segment. Changes apply to newly built segments and the repair limit.")]
        [Min(1f)] public float maximumHealth = 120f;
        [Tooltip("Allows a creature with a climbing ability to cross this fence. Closed gates remain unclimbable.")]
        public bool allowsClimbing;
        [Tooltip("Stops a spirit's phasing ability, including when this fence contains a staff gate.")]
        public bool blocksPhasing;
        [Tooltip("Creature attacks cannot damage this fence, including its gates. The player may still demolish it.")]
        public bool resistsCreatureDamage;
        [Tooltip("Buried foundations prevent creatures from digging underneath this fence, including its gates.")]
        public bool blocksBurrowing;

        public void Validate()
        {
            constructionCost=float.IsNaN(constructionCost)||float.IsInfinity(constructionCost)?0:Math.Max(0,constructionCost);
            maximumHealth = float.IsNaN(maximumHealth) || float.IsInfinity(maximumHealth) ? 1f : Math.Max(1f, maximumHealth);
        }
    }

    /// <summary>Plain rules can be injected into the model without accessing Unity resources.</summary>
    [Serializable]
    public sealed class FenceRules
    {
        [Min(0)] public float gateConstructionCost=2;
        public FenceTypeRules wooden = new FenceTypeRules { constructionCost=1, maximumHealth = 120f, allowsClimbing = true };
        public FenceTypeRules spiked = new FenceTypeRules { maximumHealth = 220f };
        [Tooltip("Reinforced fences have the same containment abilities as wood and more health.")]
        public FenceTypeRules heavy = ReinforcedDefaults();
        public FenceTypeRules sanctified = new FenceTypeRules { maximumHealth = 300f, blocksPhasing = true };
        [Tooltip("A climbable, damageable fence with buried foundations that stop digging.")]
        public FenceTypeRules deep = new FenceTypeRules { maximumHealth = 400f, allowsClimbing = true, blocksBurrowing = true };
        public FenceTypeRules aviary = new FenceTypeRules { maximumHealth = 500f };
        public FenceTypeRules aquarium = new FenceTypeRules { maximumHealth = 650f, blocksBurrowing = true };

        private static FenceTypeRules ReinforcedDefaults() => new FenceTypeRules { maximumHealth = 800f, allowsClimbing = true };

        public FenceTypeRules For(FenceKind kind) => kind == FenceKind.Heavy ? heavy : kind == FenceKind.Sanctified ? sanctified
            : kind == FenceKind.Deep ? deep : kind == FenceKind.Aviary ? aviary : kind == FenceKind.Aquarium ? aquarium
            : kind == FenceKind.Spiked ? spiked : wooden;

        public void Validate()
        {
            if (wooden == null) wooden = new FenceTypeRules { constructionCost=1, maximumHealth = 120f, allowsClimbing = true };
            if (spiked == null) spiked = new FenceTypeRules { maximumHealth = 220f };
            if (heavy == null) heavy = ReinforcedDefaults();
            if (sanctified == null) sanctified = new FenceTypeRules { maximumHealth = 300f, blocksPhasing = true };
            if (deep == null) deep = new FenceTypeRules { maximumHealth = 400f, allowsClimbing = true, blocksBurrowing = true };
            if (aviary == null) aviary = new FenceTypeRules { maximumHealth = 500f };
            if (aquarium == null) aquarium = new FenceTypeRules { maximumHealth = 650f, blocksBurrowing = true };
            wooden.Validate(); spiked.Validate(); heavy.Validate(); sanctified.Validate(); deep.Validate();
            aviary.Validate(); aquarium.Validate();
        }
    }

    [CreateAssetMenu(menuName = "Mythologicum/Buildings/Fence balance", fileName = "DefaultFences")]
    public sealed class FenceBalanceDefinition : ScriptableObject
    {
        private static FenceBalanceDefinition current;
        public static FenceBalanceDefinition Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<FenceBalanceDefinition>("Fences/DefaultFences");
                if (current == null)
                {
                    current = CreateInstance<FenceBalanceDefinition>();
                    current.hideFlags = HideFlags.HideAndDontSave;
                }
                return current;
            }
        }

        public FenceRules rules = new FenceRules();
        private void OnValidate() { if (rules == null) rules = new FenceRules(); rules.Validate(); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => current = null;
    }
}
