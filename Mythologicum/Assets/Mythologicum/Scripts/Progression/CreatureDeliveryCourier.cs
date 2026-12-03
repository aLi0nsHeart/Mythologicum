using UnityEngine;

namespace Mythologicum
{
    /// <summary>A temporary delivery person, deliberately separate from employed StaffAgent.</summary>
    public sealed class CreatureDeliveryCourier : MonoBehaviour
    {
        public CreatureDelivery Delivery { get; internal set; }
        public CreatureAgent Actor => GetComponent<CreatureAgent>();
    }
}
