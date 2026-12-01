using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public enum DecorationVisualKind { WoodenSign, Streetlamp }

    [Serializable]
    public sealed class DecorationItemDefinition
    {
        [Tooltip("Stable save identifier. Keep this unchanged after placing the item in saved parks.")]
        public string id;
        [Tooltip("Localization ID for the construction menu.")]
        public string displayName;
        [Min(0)] public float constructionCost = 25;
        public DecorationVisualKind visualKind;
        [Tooltip("Optional artwork override. Leave empty to use the procedural sign or streetlamp.")]
        public GameObject visualPrefab;
        [Min(.1f), Tooltip("Height of procedural artwork in metres. Prefab artwork uses its original dimensions multiplied by Visual Scale.")]
        public float height = 2;
        public Vector3 visualScale = Vector3.one;
        public float visualYaw;
        [Tooltip("Physical collider dimensions in metres. Grid reservation remains one entire square.")]
        public Vector3 colliderSize = new Vector3(.65f, 2, .65f);
        public Color frameColor = new Color(.26f, .18f, .1f);
        public Color accentColor = new Color(.7f, .49f, .19f);
        public Color panelColor = new Color(.43f, .28f, .12f);
        [Min(0), Tooltip("Streetlamp glass emission. This does not create per-lamp realtime lights.")]
        public float emissionIntensity = 1.2f;
        public string DisplayName => Loc.Resolve(displayName);
        public DecorationItemDefinition Copy() => (DecorationItemDefinition)MemberwiseClone();

        public void Validate()
        {
            constructionCost = Amount(constructionCost, 0, 1000000);
            height = Amount(height, .1f, 20);
            visualScale = new Vector3(Amount(visualScale.x, .01f, 20), Amount(visualScale.y, .01f, 20), Amount(visualScale.z, .01f, 20));
            colliderSize = new Vector3(Amount(colliderSize.x, .05f, 20), Amount(colliderSize.y, .05f, 20), Amount(colliderSize.z, .05f, 20));
            visualYaw = float.IsNaN(visualYaw) || float.IsInfinity(visualYaw) ? 0 : Mathf.Repeat(visualYaw, 360);
            emissionIntensity = Amount(emissionIntensity, 0, 20);
            frameColor = ValidColor(frameColor); accentColor = ValidColor(accentColor); panelColor = ValidColor(panelColor);
            if (!Enum.IsDefined(typeof(DecorationVisualKind), visualKind)) visualKind = DecorationVisualKind.WoodenSign;
        }

        private static float Amount(float value, float minimum, float maximum)
            => float.IsNaN(value) || float.IsInfinity(value) ? minimum : Mathf.Clamp(value, minimum, maximum);
        private static Color ValidColor(Color color) => new Color(Amount(color.r, 0, 1), Amount(color.g, 0, 1), Amount(color.b, 0, 1), Amount(color.a, 0, 1));
    }

    /// <summary>Designer-owned decoration catalogue. New prefab entries need no placement or save code.</summary>
    [CreateAssetMenu(menuName = "Mythologicum/Buildings/Decorations", fileName = "DefaultDecorations")]
    public sealed class DecorationDefinition : ScriptableObject
    {
        private static DecorationDefinition current;
        public static DecorationDefinition Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<DecorationDefinition>("Decorations/DefaultDecorations");
                if (current == null) { current = CreateInstance<DecorationDefinition>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }

        public DecorationItemDefinition[] decorations = Defaults();

        public DecorationItemDefinition[] CreateRuntimeCatalog()
        {
            var result = new List<DecorationItemDefinition>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in decorations ?? Array.Empty<DecorationItemDefinition>())
            {
                if (item == null || string.IsNullOrWhiteSpace(item.id) || !ids.Add(item.id)) continue;
                var copy = item.Copy(); copy.Validate(); result.Add(copy);
            }
            return result.ToArray();
        }

        public static DecorationItemDefinition[] Defaults() => new[]
        {
            new DecorationItemDefinition { id = "wooden-sign", displayName = "decoration.sign.name", constructionCost = 20,
                visualKind = DecorationVisualKind.WoodenSign, height = 1.8f, colliderSize = new Vector3(1.25f, 1.8f, .3f) },
            new DecorationItemDefinition { id = "streetlamp", displayName = "decoration.streetlamp.name", constructionCost = 45,
                visualKind = DecorationVisualKind.Streetlamp, height = 3.2f, colliderSize = new Vector3(.7f, 3.2f, .7f),
                frameColor = new Color(.16f, .2f, .2f), panelColor = new Color(1f, .8f, .36f) }
        };

        private void OnValidate() { foreach (var item in decorations ?? Array.Empty<DecorationItemDefinition>()) item?.Validate(); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => current = null;
    }
}
