using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>A scale plate at the start of the species article. Both subjects use one pixels-per-metre value.</summary>
    internal sealed class CreatureSizeComparison
    {
        private readonly RectTransform plate, inset, baseline;
        private readonly RawImage human, creature;
        private readonly Text reference, dimensions;
        private readonly RectTransform[] rulings = new RectTransform[5];
        private readonly RectTransform[] ticks = new RectTransform[2];
        private readonly DatabaseScreen view;
        private static readonly Color Ink = new Color(.06f, .15f, .15f);
        private static readonly Color Sepia = new Color(.41f, .25f, .11f);

        public CreatureSizeComparison(DatabaseScreen view, Transform parent)
        {
            this.view = view;
            plate = ManagementWidgets.Rect(parent, "Creature size comparison", Vector2.zero, Vector2.one);
            var paper = plate.gameObject.AddComponent<LoadingScreenRoundedGraphic>();
            paper.radius = 14; paper.color = new Color(.92f, .82f, .61f); paper.raycastTarget = false;
            UIThemeElement.Mark(plate.gameObject, UIThemeRole.Ignore);
            inset = ManagementWidgets.Rect(plate, "Plate border", Vector2.one * 6, Vector2.one);
            var border = inset.gameObject.AddComponent<LoadingScreenRoundedGraphic>();
            border.radius = 10; border.color = Sepia; border.outline = 1.5f; border.raycastTarget = false;
            UIThemeElement.Mark(inset.gameObject, UIThemeRole.Ignore);
            for (int i = 0; i < rulings.Length; i++)
                rulings[i] = Rule("Half metre", new Color(.4f, .23f, .08f, .25f));
            baseline = Rule("Common baseline", Sepia);
            for (int i = 0; i < ticks.Length; i++) ticks[i] = Rule("Baseline end", Sepia);
            human = Figure("Human silhouette");
            creature = Figure("Creature silhouette");
            reference = Caption("Reference height");
            dimensions = Caption("Creature measurements");
        }

        public float Layout(CreatureDefinition definition, float width)
        {
            if (!CreaturePreviewCache.TryGet(definition, out var image) || CreaturePreviewCache.Human == null)
            {
                plate.gameObject.SetActive(false);
                return 0;
            }
            plate.gameObject.SetActive(true);
            float height = Mathf.Max(140, view.Definition.creatureComparisonHeight);
            width = Mathf.Max(160, width);
            float ground = height - 46, left = width * .28f;
            Vector2 person = CreaturePreviewCache.HumanSize, animal = image.Size;
            float scale = Mathf.Min((ground - 20) / Mathf.Max(person.y, animal.y),
                (left - 34) / person.x, (width - left - 36) / animal.x);
            left = Mathf.Min(width * .405f, width - animal.x * scale - 36);
            plate.sizeDelta = new Vector2(width, height);
            inset.sizeDelta = plate.sizeDelta - Vector2.one * 12;
            Place(baseline, 21, ground, width - 42, 2);
            for (int i = 0; i < ticks.Length; i++) Place(ticks[i], i == 0 ? 21 : width - 23, ground - 5, 2, 12);
            float step = scale * .5f;
            while (step > 0 && step * (rulings.Length + 1) < ground - 20) step *= 2;
            for (int i = 0; i < rulings.Length; i++)
            {
                float y = ground - (i + 1) * step;
                rulings[i].gameObject.SetActive(y >= 20);
                Place(rulings[i], 21, y, width - 42, 1.4f);
            }
            human.texture = CreaturePreviewCache.Human;
            creature.texture = image.Silhouette;
            float mid = left * .5f + 6;
            SetFigure(human, mid, person * scale);
            SetFigure(creature, (width + left) * .5f - 6, animal * scale);
            Loc.Set(reference, "ui.encyclopedia.creature.human_height", person.y);
            Loc.Set(dimensions, "ui.encyclopedia.creature.dimensions", animal.x, animal.y);
            Place(reference.rectTransform, 12, ground + 4, left - 12, 31);
            Place(dimensions.rectTransform, left, ground + 4, width - left - 12, 31);
            return height;

            void SetFigure(RawImage figure, float centre, Vector2 size)
            {
                // Both images have the same 1% bleed to protect the outer contour.
                size *= 1.01f;
                Place(figure.rectTransform, centre - size.x * .5f, ground - size.y * .995f, size.x, size.y);
            }
        }

        private RectTransform Rule(string name, Color colour)
        {
            var rect = ManagementWidgets.Rect(plate, name, Vector2.zero, Vector2.one);
            var rule = rect.gameObject.AddComponent<Image>(); rule.color = colour; rule.raycastTarget = false;
            UIThemeElement.Mark(rect.gameObject, UIThemeRole.Ignore);
            return rect;
        }

        private RawImage Figure(string name)
        {
            var image = ManagementWidgets.Rect(plate, name, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            image.color = Ink; image.raycastTarget = false; UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore);
            return image;
        }

        private Text Caption(string name)
        {
            var label = view.Label(plate, name, Rect.zero, view.Definition.smallSize);
            label.color = Ink; label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 12; label.resizeTextMaxSize = label.fontSize;
            return label;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
