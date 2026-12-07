using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>
    /// Draws the HUD into the existing game camera, with open windows on a sharp overlay.
    /// Canvas routing changes only on opening/closing a window, never for a timed scene capture.
    /// All changes are runtime-only and the original hierarchy and canvas settings are restored.
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public sealed class LiveBackdropCanvasLayer : MonoBehaviour
    {
        private readonly List<Entry> moved = new List<Entry>();
        private readonly HashSet<Transform> desired = new HashSet<Transform>();
        private Canvas source, overlay;
        private LiveBackdropCanvasLayer canonical;
        private RenderMode originalMode;
        private Camera originalCamera;
        private float originalDistance;
        private bool routed, refreshing;
        public LiveGameBackdrop Top { get; private set; }
        internal bool IsSharpOverlay => canonical != null;
        private sealed class Entry
        {
            public Transform panel, parent, placeholder;
        }

        internal static LiveBackdropCanvasLayer For(Transform panel)
        {
            var root = panel.GetComponentInParent<Canvas>()?.rootCanvas;
            if (root == null) return null;
            var owner = root.GetComponent<LiveBackdropCanvasLayer>();
            if (owner == null) owner = root.gameObject.AddComponent<LiveBackdropCanvasLayer>();
            if (owner.source == null) owner.source = root;
            return owner.canonical != null ? owner.canonical : owner;
        }

        private void LateUpdate() => Refresh();
        internal void Refresh()
        {
            if (refreshing || source == null) return;
            refreshing = true;
            try { RefreshLayer(); }
            finally { refreshing = false; }
        }
        private void RefreshLayer()
        {
            Top = null;
            int highest = -1, first = int.MaxValue;
            desired.Clear();
            if (!LiveGameBackdrop.Suspended)
                foreach (var request in LiveGameBackdrop.Active)
                {
                    if (request == null || !request.isActiveAndEnabled) continue;
                    var slot = OriginalSlot(request.transform);
                    if (slot.parent != source.transform || !slot.gameObject.activeInHierarchy) continue;
                    int index = slot.GetSiblingIndex();
                    if (index >= highest) { highest = index; Top = request; }
                }
            if (Top == null || Camera.main == null)
            {
                Restore();
                return;
            }
            first = highest;
            desired.Add(Top.transform);
            // Confirmations and dropdown/modal windows opened above this screen stay sharp too.
            for (int i = first + 1; i < source.transform.childCount; i++)
            {
                var child = source.transform.GetChild(i);
                if (child.gameObject.activeInHierarchy && child.GetComponent<LiveBackdropPanel>() != null)
                    desired.Add(child);
            }
            foreach (var entry in moved)
                if (entry.panel != null && entry.panel.gameObject.activeSelf && entry.placeholder != null
                    && entry.placeholder.GetSiblingIndex() > first
                    && entry.panel.GetComponent<LiveBackdropPanel>() != null) desired.Add(entry.panel);
            for (int i = moved.Count - 1; i >= 0; i--)
                if (moved[i].panel == null || !desired.Contains(moved[i].panel)) Return(i);

            if (!routed)
            {
                if (overlay == null)
                {
                    var go = new GameObject("Sharp modal canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                    go.transform.SetParent(source.transform.parent, false);
                    overlay = go.GetComponent<Canvas>(); overlay.renderMode = RenderMode.ScreenSpaceOverlay;
                    // This alias resolves requests added while a window is already on the overlay.
                    var alias = go.AddComponent<LiveBackdropCanvasLayer>(); alias.source = source;
                    alias.canonical = this;
                    alias.enabled = false;
                }
                originalMode = source.renderMode; originalCamera = source.worldCamera; originalDistance = source.planeDistance;
                source.renderMode = RenderMode.ScreenSpaceCamera; source.worldCamera = Camera.main;
                source.planeDistance = Camera.main.nearClipPlane + .1f;
                routed = true;
            }
            overlay.gameObject.SetActive(true);
            overlay.scaleFactor = source.scaleFactor; overlay.referencePixelsPerUnit = source.referencePixelsPerUnit;
            overlay.targetDisplay = source.targetDisplay; overlay.pixelPerfect = source.pixelPerfect;
            overlay.sortingLayerID = source.sortingLayerID; overlay.sortingOrder = source.sortingOrder + 1;
            foreach (var panel in desired)
            {
                if (panel.parent != source.transform) continue;
                var placeholder = new GameObject("Modal hierarchy slot", typeof(RectTransform)).transform;
                placeholder.SetParent(source.transform, false); placeholder.SetSiblingIndex(panel.GetSiblingIndex());
                moved.Add(new Entry { panel = panel, parent = panel.parent, placeholder = placeholder });
                panel.SetParent(overlay.transform, false);
            }
            moved.Sort((a, b) => a.placeholder.GetSiblingIndex().CompareTo(b.placeholder.GetSiblingIndex()));
            for (int i = 0; i < moved.Count; i++) moved[i].panel.SetSiblingIndex(i);
        }
        private Transform OriginalSlot(Transform panel)
        {
            foreach (var entry in moved) if (entry.panel == panel) return entry.placeholder;
            return panel;
        }
        private void Return(int index)
        {
            var entry = moved[index]; moved.RemoveAt(index);
            if (entry.panel != null && entry.parent != null)
            {
                entry.panel.SetParent(entry.parent, false);
                if (entry.placeholder != null) entry.panel.SetSiblingIndex(entry.placeholder.GetSiblingIndex());
            }
            if (entry.placeholder != null)
            {
                entry.placeholder.gameObject.SetActive(false);
                // Remove the slot immediately from ordering, even though destruction is deferred.
                entry.placeholder.SetParent(null, false);
                Destroy(entry.placeholder.gameObject);
            }
        }
        private void Restore()
        {
            for (int i = moved.Count - 1; i >= 0; i--) Return(i);
            if (routed && source != null)
            {
                source.renderMode = originalMode; source.worldCamera = originalCamera; source.planeDistance = originalDistance;
            }
            routed = false; Top = null;
            if (overlay != null) overlay.gameObject.SetActive(false);
        }
        private void OnDisable()
        {
            // Never reparent children while Unity is deactivating a canvas hierarchy.
            if (overlay != null) overlay.gameObject.SetActive(false);
        }
        private void OnDestroy()
        {
            if (overlay != null) Destroy(overlay.gameObject);
        }
    }
}
