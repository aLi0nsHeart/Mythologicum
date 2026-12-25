using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Common demolition entry point for constructed objects, independent of their type.</summary>
    public sealed class DemolitionTarget : MonoBehaviour
    {
        private Action onRemoved;
        private bool removed;
        private Func<bool> canRemove;
        private List<Collider> selectionColliders;
        public bool CanDemolish => !removed && (canRemove?.Invoke() ?? true);
        internal ConstructionSite Site { get; private set; }

        internal void Initialize(ConstructionSite site, Action onRemoved, Func<bool> canRemove = null)
        {
            Site = site;
            Initialize(onRemoved, canRemove);
        }

        public void Initialize(Action onRemoved, Func<bool> canRemove = null) { this.onRemoved = onRemoved; this.canRemove = canRemove; }

        /// <summary>Composite constructions may keep selection colliders on their children, like tunnel segments.</summary>
        public bool TryGetBounds(out Bounds bounds)
        {
            bounds = default;
            if (removed) return false;
            // Preserve authored selection boxes on ordinary paths, buildings and fences.
            if (TryGetComponent<Collider>(out var root) && root.enabled && root.gameObject.activeInHierarchy)
            { bounds = root.bounds; return true; }
            selectionColliders ??= new List<Collider>();
            GetComponentsInChildren(false, selectionColliders);
            bool found = false;
            foreach (var collider in selectionColliders)
            {
                if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy) continue;
                if (found) bounds.Encapsulate(collider.bounds);
                else { bounds = collider.bounds; found = true; }
            }
            return found;
        }

        public bool Demolish()
        {
            if (!CanDemolish) return false;
            removed = true;
            foreach (Collider collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
            onRemoved?.Invoke();
            Destroy(gameObject);
            return true;
        }
    }
}
