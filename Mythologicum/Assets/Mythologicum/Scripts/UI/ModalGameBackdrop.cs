using UnityEngine;
using System.Collections.Generic;

namespace Mythologicum
{
    /// <summary>Full-screen park and HUD blur. Captures exclude their own modal and reuse GPU resources.</summary>
    [DefaultExecutionOrder(31000)]
    [DisallowMultipleComponent]
    public sealed class ModalGameBackdrop : MonoBehaviour
    {
        private static readonly List<ModalGameBackdrop> active = new List<ModalGameBackdrop>();
        private GameObject backdropRoot;
        private PauseGameBackdrop backdrop;
        private CanvasGroup panelVisibility, backdropVisibility;
        private float radius, darkening, interval, nextCapture;
        public PauseGameBackdrop Backdrop => backdrop;
        internal static bool Covers(Transform panel)
        {
            foreach (var other in active)
                if (other != null && other.transform.parent == panel.parent && other.transform.GetSiblingIndex() > panel.GetSiblingIndex()) return true;
            return false;
        }
        public static ModalGameBackdrop Attach(GameObject panel, float radius, float darkening, float interval)
        {
            var owner = panel.AddComponent<ModalGameBackdrop>();
            owner.radius = radius; owner.darkening = darkening; owner.interval = Mathf.Max(.05f, interval);
            owner.panelVisibility = panel.GetComponent<CanvasGroup>();
            if (owner.panelVisibility == null) owner.panelVisibility = panel.AddComponent<CanvasGroup>();
            return owner;
        }
        private void LateUpdate()
        {
            if (panelVisibility == null) return;
            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return;
            foreach (var other in active)
                if (other != null && other != this && other.transform.parent == transform.parent
                    && other.transform.GetSiblingIndex() > transform.GetSiblingIndex())
                { if (backdropRoot != null) backdropRoot.SetActive(false); return; }
            if (backdropRoot == null)
            {
                var rect = ManagementWidgets.Rect(canvas.transform, "Modal full-screen backdrop", Vector2.zero, Vector2.zero);
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
                backdropRoot = rect.gameObject; backdropVisibility = backdropRoot.AddComponent<CanvasGroup>();
                backdropVisibility.blocksRaycasts = false; backdrop = PauseGameBackdrop.Attach(rect);
            }
            backdropRoot.SetActive(true);
            // Follow the panel's sibling position so the background never covers its controls.
            backdropRoot.transform.SetSiblingIndex(transform.GetSiblingIndex() - (backdropRoot.transform.GetSiblingIndex() < transform.GetSiblingIndex() ? 1 : 0));
            if (Time.unscaledTime < nextCapture) return;
            nextCapture = Time.unscaledTime + interval;
            float alpha = panelVisibility.alpha;
            try
            {
                panelVisibility.alpha = 0;
                foreach (var other in active) if (other != null && other.backdropVisibility != null) other.backdropVisibility.alpha = 0;
                backdrop.Capture(Camera.main, radius, darkening, 1080, true);
            }
            finally
            {
                panelVisibility.alpha = alpha;
                foreach (var other in active) if (other != null && other.backdropVisibility != null) other.backdropVisibility.alpha = 1;
            }
        }
        private void OnEnable() { if (!active.Contains(this)) active.Add(this); }
        private void OnDisable() { active.Remove(this); if (backdropRoot != null) backdropRoot.SetActive(false); nextCapture = 0; }
        private void OnDestroy() { if (backdropRoot != null) Destroy(backdropRoot); }
    }
}
