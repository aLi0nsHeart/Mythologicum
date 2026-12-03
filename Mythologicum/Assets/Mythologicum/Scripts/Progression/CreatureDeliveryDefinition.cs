using UnityEngine;

namespace Mythologicum
{
    [CreateAssetMenu(menuName = "Mythologicum/Creature delivery", fileName = "CreatureDeliverySettings")]
    public sealed class CreatureDeliveryDefinition : ScriptableObject
    {
        private static CreatureDeliveryDefinition current;
        public static CreatureDeliveryDefinition Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<CreatureDeliveryDefinition>("Progression/CreatureDeliverySettings");
                if (current == null)
                {
                    current = CreateInstance<CreatureDeliveryDefinition>();
                    current.hideFlags = HideFlags.HideAndDontSave;
                }
                return current;
            }
        }
        [Min(.1f)] public float walkSpeed = 2.2f;
        [Min(.05f), Tooltip("Retry interval for temporarily blocked exits, routes and drop-off tiles.")]
        public float retrySeconds = 1f;
        [Min(.1f)] public float transportSedationSeconds = 90f;
        [Min(0), Tooltip("Seconds of sedation remaining after the delivered creature is put down.")]
        public float wakeAfterDropSeconds = 5f;
        [Min(1)] public float maximumHealth = 100;
        [Min(0)] public float threat = 35;
        [Min(1), Tooltip("Additional confirmed claims wait in the centre's queue without spawning extra people.")]
        public int maxConcurrentPerCentre = 1;
        private void OnValidate()
        {
            walkSpeed = Positive(walkSpeed, .1f); retrySeconds = Positive(retrySeconds, .05f);
            transportSedationSeconds = Positive(transportSedationSeconds, .1f);
            wakeAfterDropSeconds = Positive(wakeAfterDropSeconds, 0);
            maximumHealth = Positive(maximumHealth, 1); threat = Positive(threat, 0);
            maxConcurrentPerCentre = Mathf.Max(1, maxConcurrentPerCentre);
        }
        private static float Positive(float value, float minimum) => float.IsNaN(value) || float.IsInfinity(value) ? minimum : Mathf.Max(minimum, value);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => current = null;
    }
}
