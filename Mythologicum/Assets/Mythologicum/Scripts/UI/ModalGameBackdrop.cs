using UnityEngine;

namespace Mythologicum
{
    /// <summary>Database and expedition screens share the live scene/HUD blur with building popups.</summary>
    [DisallowMultipleComponent]
    public sealed class ModalGameBackdrop : MonoBehaviour
    {
        public LiveGameBackdrop Backdrop { get; private set; }

        public static ModalGameBackdrop Attach(GameObject panel, float radius, float darkening, float interval)
        {
            var owner = panel.AddComponent<ModalGameBackdrop>();
            // interval remains in existing definitions; live blur no longer samples the park on a timer.
            owner.Backdrop = LiveGameBackdrop.Attach(panel, radius, darkening, 1080);
            return owner;
        }
    }
}
