using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    [Serializable]
    public sealed class AmenityChoiceSelection
    {
        public string groupId, optionId;
    }

    [Serializable]
    public sealed class AmenityOption
    {
        [Tooltip("Stable option ID used by park saves. Keep this ID when changing its name or artwork.")]
        public string id;
        [Tooltip("Localization ID for the option's display name.")]
        public string name;
        public Sprite icon;
        public UIIconKind fallbackIcon = UIIconKind.Food;
        [Min(0), Tooltip("Supply expense for one completed customer visit. Cancellations do not consume supplies.")]
        public float unitCost;
        [Range(-100, 100), Tooltip("Hunger relief added to the building's ordinary meal. The final relief stays between zero and 100.")]
        public float foodReliefBonus;
        [Min(0), Tooltip("Extra satisfaction awarded for one completed visit.")]
        public float satisfactionBonus;
        [Min(.1f), Tooltip("Recovery multiplier while a visitor uses a rest area. One preserves normal recovery.")]
        public float restRecoveryMultiplier = 1f;
        public string DisplayName => Loc.Resolve(name);
        public Sprite Icon => icon != null ? icon : UITheme.Current?.Icon(fallbackIcon)?.normal;

        internal void Validate()
        {
            unitCost = Amount(unitCost); satisfactionBonus = Amount(satisfactionBonus);
            foodReliefBonus = float.IsNaN(foodReliefBonus) || float.IsInfinity(foodReliefBonus) ? 0 : Mathf.Clamp(foodReliefBonus, -100, 100);
            restRecoveryMultiplier = float.IsNaN(restRecoveryMultiplier) || float.IsInfinity(restRecoveryMultiplier)
                ? 1 : Mathf.Max(.1f, restRecoveryMultiplier);
        }
        private static float Amount(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0 : Mathf.Max(0, value);
    }

    [Serializable]
    public sealed class AmenityChoiceGroup
    {
        public string id, name;
        [Tooltip("The first option is the default for a new building or an older save with no customization.")]
        public AmenityOption[] options = Array.Empty<AmenityOption>();
        public string DisplayName => Loc.Resolve(name);
    }

    [Serializable]
    public sealed class AmenityProfile
    {
        public BuildingKind kind;
        [Min(.01f)] public float priceStep = 1;
        [Min(0)] public float minPrice;
        [Min(0)] public float maxPrice = 1000;
        [Tooltip("Optional selections shown above Charge. Empty means that only the price is adjustable.")]
        public AmenityChoiceGroup[] groups = Array.Empty<AmenityChoiceGroup>();
        /// <summary>Shared price-arrow rules for building inspection and park management.</summary>
        public float AdjustedPrice(float current, int direction)
        {
            double next = (double)current + direction * Math.Max(.01f, priceStep);
            // Legacy prices outside a new designer range can still move towards it gradually.
            return (float)(direction < 0 ? Math.Max(minPrice, next)
                : Math.Min(maxPrice, Math.Max(minPrice, next)));
        }
        internal void Validate()
        {
            priceStep = Positive(priceStep, .01f); minPrice = Positive(minPrice, 0); maxPrice = Mathf.Max(minPrice, Positive(maxPrice, 1000));
            if (groups != null) foreach (var group in groups)
                if (group?.options != null) foreach (var option in group.options) option?.Validate();
        }
        private static float Positive(float value, float minimum)
            => float.IsNaN(value) || float.IsInfinity(value) ? minimum : Mathf.Max(minimum, value);
    }

    /// <summary>Value snapshot: changing the menu later cannot change a meal or ride already sold.</summary>
    public struct AmenityServiceQuote
    {
        public float unitCost, foodReliefBonus, satisfactionBonus, restRecoveryMultiplier;
        public static AmenityServiceQuote Neutral => new AmenityServiceQuote { restRecoveryMultiplier = 1 };

        public void Include(AmenityOption option)
        {
            if (option == null) return;
            unitCost = Sum(unitCost, NonNegative(option.unitCost));
            satisfactionBonus = Sum(satisfactionBonus, NonNegative(option.satisfactionBonus));
            float relief = Finite(option.foodReliefBonus) ? option.foodReliefBonus : 0;
            foodReliefBonus = (float)Math.Max(-float.MaxValue,
                Math.Min(float.MaxValue, (double)foodReliefBonus + Mathf.Clamp(relief, -100, 100)));
            float recovery = Finite(option.restRecoveryMultiplier) ? Mathf.Max(.1f, option.restRecoveryMultiplier) : 1;
            restRecoveryMultiplier = (float)Math.Min(float.MaxValue, (double)restRecoveryMultiplier * recovery);
        }

        public static AmenityServiceQuote Capture(ParkBuildingRecord building)
        {
            var quote = Neutral;
            if (building == null) return quote;
            var profile = AmenityCustomizationDefinition.Current.Profile(building.Footprint.Definition.kind);
            if (profile.groups != null) foreach (var group in profile.groups)
                if (group != null) quote.Include(building.Choice(group.id));
            return quote;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static float NonNegative(float value) => Finite(value) ? Mathf.Max(0, value) : 0;
        private static float Sum(float first, float second) => (float)Math.Min(float.MaxValue, (double)first + second);
    }

    [CreateAssetMenu(menuName = "Mythologicum/Amenity customization", fileName = "AmenityCustomization")]
    public sealed class AmenityCustomizationDefinition : ScriptableObject
    {
        private static AmenityCustomizationDefinition current;
        private readonly Dictionary<BuildingKind, AmenityProfile> fallbackProfiles = new Dictionary<BuildingKind, AmenityProfile>();
        public static AmenityCustomizationDefinition Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<AmenityCustomizationDefinition>("AmenityCustomization");
                if (current != null) return current;
                current = CreateInstance<AmenityCustomizationDefinition>();
                current.hideFlags = HideFlags.HideAndDontSave;
                return current;
            }
        }

        [Header("Prices for buildings without a special profile")]
        [Min(.01f)] public float defaultPriceStep = 1;
        [Min(0)] public float defaultMinPrice;
        [Min(0)] public float defaultMaxPrice = 1000;
        [Header("Optional selections by building type")]
        public AmenityProfile[] profiles = CreateDefaultProfiles();

        public AmenityProfile Profile(BuildingKind kind)
        {
            if (profiles != null) foreach (var profile in profiles) if (profile != null && profile.kind == kind) return profile;
            if (!fallbackProfiles.TryGetValue(kind, out var fallback))
            { fallback = new AmenityProfile { kind = kind }; fallbackProfiles.Add(kind, fallback); }
            fallback.priceStep = defaultPriceStep; fallback.minPrice = defaultMinPrice; fallback.maxPrice = defaultMaxPrice;
            return fallback;
        }

        public AmenityOption Option(BuildingKind kind, string groupId, string optionId)
        {
            var profile = Profile(kind);
            if (profile.groups != null) foreach (var group in profile.groups)
            {
                if (group == null || group.id != groupId || group.options == null) continue;
                AmenityOption fallback = null;
                foreach (var option in group.options)
                {
                    if (option == null) continue;
                    if (fallback == null) fallback = option;
                    if (string.Equals(option.id, optionId, StringComparison.Ordinal)) return option;
                }
                return fallback;
            }
            return null;
        }

        public static AmenityProfile[] CreateDefaultProfiles() => new[]
        {
            new AmenityProfile { kind = BuildingKind.Kiosk, groups = new[]
            {
                Group("meal", "amenity.group.meal", Option("stew", "hearty_stew", UIIconKind.Food),
                    Option("skewers", "grilled_skewers", UIIconKind.Food, 1, 10, 2),
                    Option("garden", "garden_platter", UIIconKind.Food, .5f, -5, 1)),
                Group("side", "amenity.group.side", Option("none", "no_side", UIIconKind.Food),
                    Option("wedges", "potato_wedges", UIIconKind.Food, .5f, 5, 1),
                    Option("fruit", "fresh_fruit", UIIconKind.Food, .75f, 10, 2))
            } },
            new AmenityProfile { kind = BuildingKind.RestArea, groups = new[]
            {
                Group("comfort", "amenity.group.comfort", Option("standard", "standard_seating", UIIconKind.Rest),
                    Option("cushioned", "cushioned_seating", UIIconKind.Rest, .25f, 0, 1, 1.25f),
                    Option("picnic", "picnic_seating", UIIconKind.Rest, .5f, 0, 2, 1.1f))
            } },
            new AmenityProfile { kind = BuildingKind.TricksterTheatre, groups = new[]
            {
                Group("programme", "amenity.group.programme", Option("silly", "silly_scares", UIIconKind.Visitors),
                    Option("spooky", "spooky_stories", UIIconKind.Visitors, .5f, 0, 2))
            } },
            new AmenityProfile { kind = BuildingKind.CabinetOfCuriosities, groups = new[]
            {
                Group("collection", "amenity.group.collection", Option("folklore", "folklore_collection", UIIconKind.Encyclopedia),
                    Option("oddities", "rare_oddities", UIIconKind.Encyclopedia, .5f, 0, 2))
            } },
            new AmenityProfile { kind = BuildingKind.ExpeditionPavilion, groups = new[]
            {
                Group("programme", "amenity.group.programme", Option("stories", "explorer_stories", UIIconKind.Expeditions),
                    Option("demonstrations", "field_demonstrations", UIIconKind.Expeditions, .5f, 0, 2))
            } },
            new AmenityProfile { kind = BuildingKind.ClockworkCarousel, groups = new[]
            {
                Group("programme", "amenity.group.programme", Option("classic", "classic_ride", UIIconKind.Play),
                    Option("exhibition", "grand_exhibition", UIIconKind.Play, .5f, 0, 2))
            } }
        };

        private static AmenityChoiceGroup Group(string id, string name, params AmenityOption[] options)
            => new AmenityChoiceGroup { id = id, name = name, options = options };
        private static AmenityOption Option(string id, string name, UIIconKind icon, float cost = 0, float relief = 0,
            float satisfaction = 0, float recovery = 1) => new AmenityOption { id = id, name = "amenity.option." + name,
                fallbackIcon = icon, unitCost = cost, foodReliefBonus = relief, satisfactionBonus = satisfaction, restRecoveryMultiplier = recovery };

        private void OnValidate()
        {
            defaultPriceStep = float.IsNaN(defaultPriceStep) || float.IsInfinity(defaultPriceStep) ? 1 : Mathf.Max(.01f, defaultPriceStep);
            defaultMinPrice = float.IsNaN(defaultMinPrice) || float.IsInfinity(defaultMinPrice) ? 0 : Mathf.Max(0, defaultMinPrice);
            defaultMaxPrice = float.IsNaN(defaultMaxPrice) || float.IsInfinity(defaultMaxPrice) ? 1000 : Mathf.Max(defaultMinPrice, defaultMaxPrice);
            if (profiles != null) foreach (var profile in profiles) profile?.Validate();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => current = null;
    }
}
