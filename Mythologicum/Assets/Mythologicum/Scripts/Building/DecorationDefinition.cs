using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public enum DecorationVisualKind { WoodenSign, Streetlamp, Fountain, WingedStatue, Flowerbed, Coral, Seaweed, SunkenBoat, FoodBush, Reeds }

    [Serializable]
    public sealed class DecorationItemDefinition
    {
        [Tooltip("Stable save identifier. Keep this unchanged after placing the item in saved parks.")]
        public string id;
        [Tooltip("Localization ID for the construction menu.")]
        public string displayName;
        [Min(0)] public float constructionCost = 25;
        public DecorationVisualKind visualKind;
        [Tooltip("Optional artwork override. Leave empty to use the procedural artwork.")]
        public GameObject visualPrefab;
        public Sprite icon;
        [Tooltip("Requires real aquarium water. Placed on the tank floor, never on swamp or dry ground.")]
        public bool aquariumOnly;
        [Tooltip("Enclosure food plant. Animals can walk through it and herbivores can eat it.")]
        public bool isFoodPlant;
        public bool swampOnly;
        public bool providesAmbushCover;
        [Min(1), Tooltip("Simulation seconds until an eaten plant can be browsed again.")]
        public float plantRegrowthSeconds = 30;
        [Min(.1f), Tooltip("Required water depth in metres. Artwork must also fit below the surface.")]
        public float minimumWaterDepth = 2;
        [Min(0), Tooltip("Scenic value for visitors. Only the best visible instance of each item type counts.")]
        public float scenicValue = 1;
        [Min(0), Tooltip("Maximum visitor viewing distance in metres.")]
        public float viewRadius = 10;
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
        public bool RequiresFixedBiome => swampOnly || aquariumOnly;
        public DecorationItemDefinition Copy() => (DecorationItemDefinition)MemberwiseClone();

        public void Validate()
        {
            constructionCost = Amount(constructionCost, 0, 1000000);
            height = Amount(height, .1f, 20);
            visualScale = new Vector3(Amount(visualScale.x, .01f, 20), Amount(visualScale.y, .01f, 20), Amount(visualScale.z, .01f, 20));
            colliderSize = new Vector3(Amount(colliderSize.x, .05f, 20), Amount(colliderSize.y, .05f, 20), Amount(colliderSize.z, .05f, 20));
            visualYaw = float.IsNaN(visualYaw) || float.IsInfinity(visualYaw) ? 0 : Mathf.Repeat(visualYaw, 360);
            emissionIntensity = Amount(emissionIntensity, 0, 20);
            minimumWaterDepth = Amount(minimumWaterDepth, .1f, 20);
            plantRegrowthSeconds = Amount(plantRegrowthSeconds, 1, 1000000);
            if (isFoodPlant) aquariumOnly = false;
            scenicValue = Amount(scenicValue, 0, 100);
            viewRadius = Amount(viewRadius, 0, 30);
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
        [Header("Visitor scenery appreciation")]
        [Min(.1f), Tooltip("Simulation seconds between scenery samples for each visitor.")]
        public float scenerySampleInterval = 3;
        [Min(1), Tooltip("Limits visibility samples across all visitors per simulation frame.")]
        public int scenerySamplesPerFrame = 8;
        [Min(.1f), Tooltip("Visible scenic value needed for the maximum satisfaction bonus.")]
        public float sceneryScoreForMaximum = 8;
        [Min(0), Tooltip("Maximum satisfaction points per simulation second. Decorations complement food, rest and creatures.")]
        public float scenerySatisfactionPerSecond = .12f;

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
                frameColor = new Color(.16f, .2f, .2f), panelColor = new Color(1f, .8f, .36f) },
            new DecorationItemDefinition { id = "fountain", displayName = "decoration.fountain.name", constructionCost = 100,
                visualKind = DecorationVisualKind.Fountain, height = 1.6f, colliderSize = new Vector3(1.7f, 1.6f, 1.7f),
                scenicValue = 3, frameColor = new Color(.6f,.57f,.44f), panelColor = new Color(.16f,.6f,.67f) },
            new DecorationItemDefinition { id = "winged-statue", displayName = "decoration.statue.name", constructionCost = 125,
                visualKind = DecorationVisualKind.WingedStatue, height = 2.2f, colliderSize = new Vector3(1.5f, 2.2f, 1.2f),
                scenicValue = 3, frameColor = new Color(.38f,.4f,.37f), panelColor = new Color(.72f,.5f,.19f) },
            new DecorationItemDefinition { id = "flowerbed", displayName = "decoration.flowerbed.name", constructionCost = 35,
                visualKind = DecorationVisualKind.Flowerbed, height = .6f, colliderSize = new Vector3(1.6f, .6f, 1.6f),
                scenicValue = 2, frameColor = new Color(.32f,.25f,.18f), accentColor = new Color(.24f,.46f,.19f), panelColor = new Color(.8f,.3f,.53f) },
            new DecorationItemDefinition { id = "coral", displayName = "decoration.coral.name", constructionCost = 45,
                visualKind = DecorationVisualKind.Coral, aquariumOnly = true, height = 1.1f, colliderSize = new Vector3(1.5f, 1.1f, 1.4f),
                scenicValue = 2, frameColor = new Color(.42f,.42f,.34f), accentColor = new Color(.94f,.49f,.24f), panelColor = new Color(.76f,.23f,.42f) },
            new DecorationItemDefinition { id = "seaweed", displayName = "decoration.seaweed.name", constructionCost = 25,
                visualKind = DecorationVisualKind.Seaweed, aquariumOnly = true, height = 1.5f, colliderSize = new Vector3(1.2f, 1.5f, 1.2f),
                scenicValue = 1, frameColor = new Color(.38f,.38f,.3f), accentColor = new Color(.17f,.42f,.25f), panelColor = new Color(.42f,.57f,.19f) },
            new DecorationItemDefinition { id = "sunken-boat", displayName = "decoration.boat.name", constructionCost = 150,
                visualKind = DecorationVisualKind.SunkenBoat, aquariumOnly = true, height = 1.3f, colliderSize = new Vector3(1.8f, 1.3f, 1.6f),
                scenicValue = 4, frameColor = new Color(.25f,.16f,.1f), accentColor = new Color(.53f,.36f,.18f), panelColor = new Color(.18f,.31f,.25f) },
            new DecorationItemDefinition { id = "food-bush", displayName = "habitat.food_bush.name", constructionCost = 25,
                visualKind = DecorationVisualKind.FoodBush, isFoodPlant = true, providesAmbushCover = true, height = 1.2f,
                colliderSize = new Vector3(1.5f,1.2f,1.5f), plantRegrowthSeconds = 30, scenicValue = 1,
                frameColor = new Color(.3f,.2f,.12f), accentColor = new Color(.22f,.42f,.15f), panelColor = new Color(.39f,.56f,.2f) },
            new DecorationItemDefinition { id = "reeds", displayName = "habitat.reeds.name", constructionCost = 20,
                visualKind = DecorationVisualKind.Reeds, isFoodPlant = true, swampOnly = true, providesAmbushCover = true, height = 1.8f,
                colliderSize = new Vector3(1.5f,1.8f,1.5f), plantRegrowthSeconds = 25, scenicValue = 1,
                frameColor = new Color(.34f,.23f,.12f), accentColor = new Color(.38f,.49f,.2f), panelColor = new Color(.52f,.59f,.24f) }
        };

        private void OnValidate() { foreach (var item in decorations ?? Array.Empty<DecorationItemDefinition>()) item?.Validate(); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => current = null;
    }
}
