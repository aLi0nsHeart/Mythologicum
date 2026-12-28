using UnityEngine;

namespace Mythologicum
{
    /// <summary>Shared, fixed state names; no string concatenation/hashing for every actor every frame.</summary>
    internal static class ActorAnimationHashes
    {
        internal static readonly int Idle = Animator.StringToHash("Base Layer.idle");
        internal static readonly int Death = Animator.StringToHash("Base Layer.death");
        internal static readonly int Hit = Animator.StringToHash("Base Layer.hit");
        internal static readonly int Cast = Animator.StringToHash("Base Layer.cast");
        internal static readonly int Scare = Animator.StringToHash("Base Layer.scare");
        private static readonly int Rest = Animator.StringToHash("Base Layer.stand_to_sit");
        private static readonly int Eat = Animator.StringToHash("Base Layer.eating");
        private static readonly int Attack = Animator.StringToHash("Base Layer.attack");
        private static readonly int Run = Animator.StringToHash("Base Layer.run_forward");
        private static readonly int Walk = Animator.StringToHash("Base Layer.walk_forward");
        internal static readonly int Fly = Animator.StringToHash("Base Layer.fly");
        private static readonly int Takeoff = Animator.StringToHash("Base Layer.takeoff");
        private static readonly int Land = Animator.StringToHash("Base Layer.land");
        internal static int For(string state) => state switch {
            "death" => Death, "hit" => Hit, "stand_to_sit" => Rest, "eating" => Eat,
            "takeoff" => Takeoff, "fly" => Fly, "land" => Land,
            "cast" => Cast, "scare" => Scare,
            "attack" => Attack, "run_forward" => Run, "walk_forward" => Walk, _ => Idle
        };
    }
}
