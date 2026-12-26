using UnityEngine;

namespace Mythologicum
{
    /// <summary>Shared, fixed state names; no string concatenation/hashing for every actor every frame.</summary>
    internal static class ActorAnimationHashes
    {
        internal static readonly int Idle = Animator.StringToHash("Base Layer.idle");
        internal static readonly int Death = Animator.StringToHash("Base Layer.death");
        internal static readonly int Hit = Animator.StringToHash("Base Layer.hit");
        private static readonly int Rest = Animator.StringToHash("Base Layer.stand_to_sit");
        private static readonly int Eat = Animator.StringToHash("Base Layer.eating");
        private static readonly int Attack = Animator.StringToHash("Base Layer.attack");
        private static readonly int Run = Animator.StringToHash("Base Layer.run_forward");
        private static readonly int Walk = Animator.StringToHash("Base Layer.walk_forward");
        internal static int For(string state) => state switch {
            "death" => Death, "hit" => Hit, "stand_to_sit" => Rest, "eating" => Eat,
            "attack" => Attack, "run_forward" => Run, "walk_forward" => Walk, _ => Idle
        };
    }
}
