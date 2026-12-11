using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Reusable patterned button: gold artwork on hover, keyboard focus or an active option.</summary>
    public sealed class ArtDecoPatternButton : Button
    {
        private RawImage pattern;
        private Sprite normalPattern, highlightedPattern;
        private Rect crop;
        private Color normalTint, normalText, highlightedText;
        private bool chosen;

        public void Configure(RawImage image, Sprite normal, Sprite highlighted, Rect normalizedCrop,
            Color tint, Color text, Color highlightedCaption, Color disabledCaption, float fadeSeconds)
        {
            pattern = image; normalPattern = normal; highlightedPattern = highlighted; crop = normalizedCrop;
            if (crop.width <= 0 || crop.height <= 0) crop = new Rect(0, 0, 1, 1);
            normalTint = tint; normalText = text; highlightedText = highlightedCaption;
            var palette = colors;
            palette.normalColor = chosen ? highlightedText : normalText;
            palette.highlightedColor = palette.selectedColor = palette.pressedColor = highlightedText;
            palette.disabledColor = disabledCaption; palette.colorMultiplier = 1;
            palette.fadeDuration = Mathf.Max(0, fadeSeconds); colors = palette;
            if (targetGraphic != null) targetGraphic.color = Color.white;
            DoStateTransition(currentSelectionState, true);
        }

        public void SetChosen(bool value)
        {
            if (chosen == value) return;
            chosen = value;
            var palette = colors; palette.normalColor = chosen ? highlightedText : normalText; colors = palette;
            DoStateTransition(currentSelectionState, false);
        }

        /// <summary>Allow icon tiles to show their status tint while keeping the shared gold hover/selection treatment.</summary>
        public void SetNormalTextColor(Color value)
        {
            if (normalText == value) return;
            normalText = value;
            var palette = colors; palette.normalColor = chosen ? highlightedText : normalText; colors = palette;
            DoStateTransition(currentSelectionState, false);
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            if (pattern == null) return;
            bool highlight = state != SelectionState.Disabled && (chosen || state == SelectionState.Highlighted
                || state == SelectionState.Selected || state == SelectionState.Pressed);
            var source = highlight && highlightedPattern != null ? highlightedPattern : normalPattern;
            pattern.texture = source != null ? source.texture : null;
            pattern.color = highlight ? Color.white : normalTint;
            if (source == null) return;
            var rectangle = source.rect; var texture = source.texture;
            var area = new Rect((rectangle.x + rectangle.width * crop.x) / texture.width,
                (rectangle.y + rectangle.height * crop.y) / texture.height,
                rectangle.width * crop.width / texture.width, rectangle.height * crop.height / texture.height);
            float targetAspect = pattern.rectTransform.rect.width / Mathf.Max(1, pattern.rectTransform.rect.height);
            float sourceAspect = texture.width * area.width / (texture.height * area.height);
            float width = area.width * Mathf.Min(1, targetAspect / sourceAspect);
            float height = area.height * Mathf.Min(1, sourceAspect / targetAspect);
            pattern.uvRect = new Rect(area.x + (area.width - width) * .5f, area.y + (area.height - height) * .5f, width, height);
        }
    }
}
