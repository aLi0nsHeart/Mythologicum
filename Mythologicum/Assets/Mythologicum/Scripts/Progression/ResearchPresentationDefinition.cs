using System;
using UnityEngine;

namespace Mythologicum
{
    [Serializable]
    public sealed class ResearchCategoryDefinition
    {
        [Tooltip("Stable presentation ID. Technologies refer to this ID; changing the label does not change the research itself.")]
        public string id;
        [Tooltip("Localization ID for the category label.")]
        public string name;
        public UIIconKind fallbackIcon = UIIconKind.Research;
        public string DisplayName => Loc.Resolve(name);
    }

    [Serializable]
    public sealed class ResearchItemPresentation
    {
        [Tooltip("Technology ID from the progression definition. Prices, requirements and effects remain in that definition.")]
        public string technologyId;
        [Tooltip("ID of one of the categories above.")]
        public string categoryId;
        [Tooltip("Artwork for this technology's square selection tile. The image keeps its original aspect ratio.")]
        public Sprite icon;
        [Tooltip("Theme icon used when no individual sprite has been assigned.")]
        public UIIconKind fallbackIcon = UIIconKind.Research;
    }

    [CreateAssetMenu(menuName = "Mythologicum/Research presentation", fileName = "ResearchPresentation")]
    public sealed class ResearchPresentationDefinition : ScriptableObject
    {
        private static ResearchPresentationDefinition current;
        private static readonly ResearchCategoryDefinition otherCategory = new ResearchCategoryDefinition
        {
            id = "other", name = "research.category.other", fallbackIcon = UIIconKind.Research
        };

        public static ResearchPresentationDefinition Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<ResearchPresentationDefinition>("ResearchPresentation");
                if (current != null) return current;
                current = CreateInstance<ResearchPresentationDefinition>();
                current.hideFlags = HideFlags.HideAndDontSave;
                return current;
            }
        }

        [Header("Categories, in display order")]
        [Tooltip("Empty categories are hidden. Keep the fallback category so future technologies remain accessible.")]
        public ResearchCategoryDefinition[] categories =
        {
            new ResearchCategoryDefinition { id = "amenities", name = "research.category.amenities", fallbackIcon = UIIconKind.Food },
            new ResearchCategoryDefinition { id = "attractions", name = "research.category.attractions", fallbackIcon = UIIconKind.Visitors },
            new ResearchCategoryDefinition { id = "containment", name = "research.category.containment", fallbackIcon = UIIconKind.Building },
            new ResearchCategoryDefinition { id = "staff", name = "research.category.staff", fallbackIcon = UIIconKind.Visitors },
            new ResearchCategoryDefinition { id = "expeditions", name = "research.category.expeditions", fallbackIcon = UIIconKind.Expeditions },
            new ResearchCategoryDefinition { id = "other", name = "research.category.other", fallbackIcon = UIIconKind.Research }
        };
        [Tooltip("Unmapped technologies use this category, including technologies added to the progression definition later.")]
        public string fallbackCategoryId = "other";

        [Header("Technology icons and categories")]
        public ResearchItemPresentation[] items = Array.Empty<ResearchItemPresentation>();

        [Header("Research window (no scrolling)")]
        public DatabaseWindowLayout windowLayout = new DatabaseWindowLayout();
        public Rect centreRect = new Rect(32, 132, 1416, 60);
        public Rect gridRect = new Rect(12, 8, 330, 534);
        public Rect iconsCardRect = new Rect(0, 0, 354, 590);
        public Rect detailsCardRect = new Rect(366, 0, 790, 590);
        public Rect descriptionRect = new Rect(384, 124, 758, 204);
        public Rect projectRect = new Rect(32, 810, 1416, 124);
        [Min(1)] public int categoriesPerPage = 6;
        [Min(0)] public float tileGap = 12;

        [Header("Icon pages")]
        [Min(1)] public int gridColumns = 3;
        [Min(1)] public int gridRows = 5;
        [Min(0), Tooltip("Padding inside each square tile, in reference UI units.")]
        public float iconPadding = 8f;

        [Header("Tile status colours")]
        public Color selectedColor = new Color(1f, .82f, .36f, 1f);
        public Color lockedColor = new Color(.47f, .45f, .42f, .75f);
        public Color completedColor = new Color(.67f, .84f, .47f, 1f);

        public ResearchItemPresentation Item(string technologyId)
        {
            if (string.IsNullOrEmpty(technologyId) || items == null) return null;
            foreach (var item in items)
                if (item != null && string.Equals(item.technologyId, technologyId, StringComparison.Ordinal)) return item;
            return null;
        }

        public ResearchCategoryDefinition CategoryFor(string technologyId)
        {
            var item = Item(technologyId);
            return Category(item != null ? item.categoryId : null)
                ?? Category(fallbackCategoryId) ?? Category(otherCategory.id) ?? otherCategory;
        }

        public Sprite IconFor(string technologyId, UITheme theme = null)
        {
            var item = Item(technologyId);
            if (item != null && item.icon != null) return item.icon;
            if (theme == null) theme = UITheme.Current;
            if (theme == null) return null;
            var kind = item != null && item.fallbackIcon != UIIconKind.None
                ? item.fallbackIcon : CategoryFor(technologyId).fallbackIcon;
            var icon = theme.Icon(kind);
            if (icon != null && icon.normal != null) return icon.normal;
            return theme.Icon(UIIconKind.Research)?.normal;
        }

        private ResearchCategoryDefinition Category(string id)
        {
            if (string.IsNullOrEmpty(id) || categories == null) return null;
            foreach (var category in categories)
                if (category != null && string.Equals(category.id, id, StringComparison.Ordinal)) return category;
            return null;
        }

        private void OnValidate()
        {
            gridColumns = Mathf.Max(1, gridColumns);
            gridRows = Mathf.Max(1, gridRows);
            iconPadding = Mathf.Max(0, iconPadding);
            categoriesPerPage = Mathf.Max(1, categoriesPerPage);
            tileGap = Mathf.Max(0, tileGap);
        }
    }
}
