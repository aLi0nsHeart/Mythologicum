using System;
using UnityEngine;

namespace Mythologicum
{
    [Serializable]
    public sealed class ConstructionIconEntry
    {
        [Tooltip("Stable item ID, such as category.Buildings, building.ParkEntrance or terrain.Raise.")]
        public string id;
        public Sprite icon;
    }

    [CreateAssetMenu(menuName = "Mythologicum/UI/Construction icons", fileName = "ConstructionIcons")]
    public sealed class ConstructionIconDefinition : ScriptableObject
    {
        public static ConstructionIconDefinition Current => Resources.Load<ConstructionIconDefinition>("ConstructionIcons");
        public Sprite fallback;
        public ConstructionIconEntry[] items = Array.Empty<ConstructionIconEntry>();

        public Sprite BuildingIcon(BuildingKind kind, ProgressionRules progression)
            => IconFor("building." + kind, ResearchForBuilding(kind, progression));
        public static string ResearchForBuilding(BuildingKind kind, ProgressionRules progression)
        {
            foreach (var technology in progression?.technologies ?? Array.Empty<TechnologyDefinition>())
                if (technology != null && Array.IndexOf(technology.buildings ?? Array.Empty<BuildingKind>(), kind) >= 0) return technology.id;
            return null;
        }

        public Sprite IconFor(string id, string technologyId = null)
        {
            // Share the actual research reference, rather than copying sprites into a second list.
            if (!string.IsNullOrEmpty(technologyId)) return ResearchPresentationDefinition.Current.IconFor(technologyId);
            foreach (var item in items ?? Array.Empty<ConstructionIconEntry>())
                if (item != null && item.id == id && item.icon != null) return item.icon;
            return fallback;
        }
    }
}
