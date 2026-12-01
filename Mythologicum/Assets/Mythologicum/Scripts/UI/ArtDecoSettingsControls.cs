using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Options controls retain their own artwork and typography under global UI maintenance.</summary>
    public sealed class ArtDecoSettingsControls : IDisposable
    {
        private readonly OptionsMenuDefinition definition;
        private readonly Dictionary<string, Sprite> cropped = new Dictionary<string, Sprite>();

        public ArtDecoSettingsControls(OptionsMenuDefinition definition)
        { this.definition = definition != null ? definition : throw new ArgumentNullException(nameof(definition)); }

        public Text Label(Transform parent, string name, Rect rectangle, int fontSize = 0)
        {
            var rect = Rect(parent, name, rectangle);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = definition.bodyFont != null ? definition.bodyFont : UITheme.BodyFont;
            text.fontSize = fontSize > 0 ? fontSize : definition.bodyFontSize;
            text.color = definition.textColor; text.raycastTarget = false;
            text.alignment = TextAnchor.MiddleLeft; text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow;
            if (Loc.Has(name)) Loc.Set(text, name); else text.text = name;
            UIThemeElement.Mark(text.gameObject, UIThemeRole.Ignore);
            return text;
        }

        public Button Button(Transform parent, string stableName, string labelKey, Rect rectangle, Action clicked,
            Sprite artwork = null, bool selected = false)
        {
            var rect = Rect(parent, stableName, rectangle);
            var image = rect.gameObject.AddComponent<Image>(); image.color = Color.clear;
            UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore);
            var button = rect.gameObject.AddComponent<Button>();
            var text = Label(rect, stableName + " caption", new Rect(6, 2, rectangle.width - 12, rectangle.height - 4));
            text.alignment = TextAnchor.MiddleCenter;
            if (Loc.Has(labelKey)) Loc.Set(text, labelKey); else text.text = Loc.Resolve(labelKey);
            text.resizeTextForBestFit = true; text.resizeTextMinSize = Mathf.Max(12, definition.bodyFontSize - 4);
            text.resizeTextMaxSize = definition.bodyFontSize;
            Stretch(text.rectTransform, new Vector2(6, 2), new Vector2(-6, -2));
            button.targetGraphic = text; button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            button.onClick.AddListener(() => { if (button.interactable) clicked?.Invoke(); });
            UIIcon.Attach(button, UIIconKind.None);
            SetButtonArtwork(button, artwork != null ? artwork : definition.actionButton);
            SetButtonSelected(button, selected);
            return button;
        }

        public void SetButtonSelected(Button button, bool selected)
        {
            if (button == null) return;
            var colors = button.colors;
            colors.normalColor = selected ? definition.highlightedColor : definition.goldColor;
            colors.highlightedColor = colors.selectedColor = definition.highlightedColor;
            colors.pressedColor = definition.pressedColor; colors.disabledColor = definition.disabledColor;
            colors.fadeDuration = Mathf.Max(0, definition.colourFadeSeconds); colors.colorMultiplier = 1;
            button.colors = colors;
            if (button.targetGraphic is Text text) text.color = Color.white;
        }

        public void SetButtonArtwork(Button button, Sprite artwork)
        {
            if (button == null || !button.TryGetComponent<Image>(out var image)) return;
            var crop = new Rect(0, 0, 1, 1);
            bool isTab = false;
            if (artwork != null)
            {
                if (artwork == definition.tabLeft || artwork == definition.tabLeftSelected) { crop = definition.tabLeftCrop; isTab = true; }
                else if (artwork == definition.tabMiddle || artwork == definition.tabMiddleSelected) { crop = definition.tabMiddleCrop; isTab = true; }
                else if (artwork == definition.tabRight || artwork == definition.tabRightSelected) { crop = definition.tabRightCrop; isTab = true; }
            }
            image.sprite = Crop(artwork, crop, isTab ? definition.tabBorder : Vector4.zero); image.preserveAspect = false;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.color = artwork != null ? Color.white : Color.clear;
        }

        public Slider Slider(Transform parent, string name, Rect rectangle, float min, float max, Action<float> changed)
        {
            var rect = Rect(parent, name, rectangle);
            var hit = rect.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            UIThemeElement.Mark(hit.gameObject, UIThemeRole.Ignore);
            var slider = rect.gameObject.AddComponent<Slider>(); slider.minValue = min; slider.maxValue = max;
            var area = definition.sliderTrackArea;
            var track = Image(rect, "Track", new Rect(0, 0, 1, 1), Crop(definition.sliderTrack, definition.sliderTrackCrop));
            SetAnchors(track.rectTransform, area);
            var fillArea = Rect(rect, "Fill area", new Rect(0, 0, 1, 1)); SetAnchors(fillArea, area);
            var fill = Image(fillArea, "Fill", new Rect(0, 0, 1, 1), Crop(definition.sliderFill, definition.sliderFillCrop));
            Stretch(fill.rectTransform, Vector2.zero, Vector2.zero);
            var artwork = Image(rect, "Slider frame", new Rect(0, 0, rectangle.width, rectangle.height),
                Crop(definition.sliderFrame, definition.sliderFrameCrop));
            Stretch(artwork.rectTransform, Vector2.zero, Vector2.zero);
            var handleArea = Rect(rect, "Handle area", new Rect(0, 0, 1, 1));
            SetAnchors(handleArea, new Rect(area.x, 0, area.width, 1));
            var handle = Image(handleArea, "Handle", new Rect(0, 0, definition.sliderHandleSize, rectangle.height),
                Crop(definition.sliderHandle, definition.sliderHandleCrop));
            handle.preserveAspect = true; handle.raycastTarget = true;
            handle.rectTransform.pivot = new Vector2(.5f, .5f);
            handle.rectTransform.anchorMin = Vector2.zero; handle.rectTransform.anchorMax = Vector2.up;
            handle.rectTransform.anchoredPosition = Vector2.zero;
            handle.rectTransform.sizeDelta = new Vector2(definition.sliderHandleSize, 0);
            slider.fillRect = fill.rectTransform; slider.handleRect = handle.rectTransform; slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            slider.colors = ControlColors();
            slider.onValueChanged.AddListener(value => changed?.Invoke(value));
            return slider;
        }

        public Dropdown Dropdown(Transform parent, string name, Rect rectangle, string[] options, Action<int> changed)
        {
            options ??= Array.Empty<string>();
            var rect = Rect(parent, name, rectangle);
            var image = Image(rect, "Dropdown frame", new Rect(0, 0, rectangle.width, rectangle.height),
                Crop(definition.dropdownFrame, definition.dropdownCrop, 2));
            Stretch(image.rectTransform, Vector2.zero, Vector2.zero); image.type = UnityEngine.UI.Image.Type.Sliced;
            image.raycastTarget = true;
            var dropdown = rect.gameObject.AddComponent<Dropdown>(); dropdown.targetGraphic = image;
            dropdown.navigation = new Navigation { mode = Navigation.Mode.Automatic }; dropdown.colors = ControlColors();
            var caption = Label(rect, "Selected", new Rect(14, 2, rectangle.width - 44, rectangle.height - 4), definition.dropdownFontSize);
            caption.alignment = TextAnchor.MiddleCenter; caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 12; caption.resizeTextMaxSize = definition.dropdownFontSize;
            Stretch(caption.rectTransform, new Vector2(14, 2), new Vector2(-30, -2));
            dropdown.captionText = caption;
            float rowHeight = Mathf.Max(18, definition.dropdownRowHeight);
            float height = rowHeight * Mathf.Max(1, options.Length) + 8;
            var template = Rect(rect, "Template", new Rect(0, rectangle.height, rectangle.width, height));
            var panel = template.gameObject.AddComponent<Image>();
            panel.sprite = Crop(definition.dropdownOpen, definition.dropdownOpenCrop, 2);
            panel.type = UnityEngine.UI.Image.Type.Sliced; panel.color = Color.white;
            UIThemeElement.Mark(panel.gameObject, UIThemeRole.Ignore);
            var viewport = Rect(template, "Viewport", new Rect(4, 4, rectangle.width - 8, height - 8));
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect(viewport, "Content", new Rect(0, 0, rectangle.width - 8, rowHeight));
            var item = Rect(content, "Item", new Rect(0, 0, rectangle.width - 8, rowHeight));
            var itemImage = item.gameObject.AddComponent<Image>(); itemImage.color = Color.white;
            UIThemeElement.Mark(item.gameObject, UIThemeRole.Ignore);
            var toggle = item.gameObject.AddComponent<Toggle>(); toggle.targetGraphic = itemImage;
            toggle.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = definition.backgroundColor; colors.highlightedColor = colors.selectedColor = new Color(.25f, .18f, .10f, 1);
            colors.pressedColor = new Color(.35f, .26f, .12f, 1); toggle.colors = colors;
            var check = Image(item, "Item checkmark", new Rect(5, (rowHeight - 18) * .5f, 18, 18), definition.checkmark);
            check.preserveAspect = true; toggle.graphic = check;
            var itemText = Label(item, "Item label", new Rect(29, 0, rectangle.width - 48, rowHeight), definition.dropdownFontSize);
            itemText.alignment = TextAnchor.MiddleLeft;
            dropdown.template = template; dropdown.itemText = itemText;
            dropdown.options = new List<Dropdown.OptionData>();
            foreach (string option in options) dropdown.options.Add(new Dropdown.OptionData(option));
            template.gameObject.SetActive(false); dropdown.RefreshShownValue();
            dropdown.onValueChanged.AddListener(value => changed?.Invoke(value));
            return dropdown;
        }

        /// <summary>A masked list with its own gold rail, draggable thumb and arrow controls.</summary>
        public ScrollRect Scroll(Transform parent, string name, Rect viewportRect, Rect scrollbarRect,
            float contentWidth, out RectTransform content)
        {
            var root = Rect(parent, name, new Rect(0, 0, Mathf.Max(viewportRect.xMax, scrollbarRect.xMax),
                Mathf.Max(viewportRect.yMax, scrollbarRect.yMax)));
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            var viewport = Rect(root, "Options viewport", viewportRect);
            var hit = viewport.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            UIThemeElement.Mark(viewport.gameObject, UIThemeRole.Ignore);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Rect(viewport, "Options content", new Rect(0, 0, Mathf.Max(1, contentWidth), 0));
            scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.inertia = false;
            scroll.scrollSensitivity = Mathf.Max(1, definition.scrollSensitivity);

            var railRect = Rect(root, "Options gold scrollbar", scrollbarRect);
            var rail = railRect.gameObject.AddComponent<Image>();
            rail.sprite = Crop(definition.scrollRail, definition.scrollRailCrop, definition.scrollRailBorder);
            rail.type = UnityEngine.UI.Image.Type.Sliced; rail.color = Color.white;
            UIThemeElement.Mark(rail.gameObject, UIThemeRole.Ignore);
            var bar = railRect.gameObject.AddComponent<Scrollbar>();
            var slide = Rect(railRect, "Sliding area", new Rect(0, 0, scrollbarRect.width, scrollbarRect.height));
            var inset = definition.scrollTrackInsets;
            Stretch(slide, new Vector2(inset.x, inset.y), new Vector2(-inset.z, -inset.w));
            var thumb = Image(slide, "Gold thumb", new Rect(0, 0, 1, 1),
                Crop(definition.scrollThumb, definition.scrollThumbCrop, definition.scrollThumbBorder));
            thumb.type = UnityEngine.UI.Image.Type.Sliced; thumb.raycastTarget = true;
            Stretch(thumb.rectTransform, Vector2.zero, Vector2.zero);
            bar.handleRect = thumb.rectTransform; bar.targetGraphic = thumb;
            bar.direction = Scrollbar.Direction.BottomToTop; bar.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            bar.colors = ControlColors(); bar.value = 1;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            scroll.verticalScrollbarSpacing = 0;

            float arrowHeight = Mathf.Min(scrollbarRect.height * .5f, Mathf.Max(16, definition.scrollButtonHeight));
            ScrollArrow(railRect, "Scroll up", new Rect(0, 0, scrollbarRect.width, arrowHeight), scroll, 1);
            ScrollArrow(railRect, "Scroll down", new Rect(0, scrollbarRect.height - arrowHeight, scrollbarRect.width, arrowHeight), scroll, -1);
            UIOverflowScroll.Attach(scroll).ExternallyManaged = true;
            return scroll;
        }

        private void ScrollArrow(Transform parent, string name, Rect rectangle, ScrollRect scroll, int direction)
        {
            var rect = Rect(parent, name, rectangle);
            var hit = rect.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            UIThemeElement.Mark(hit.gameObject, UIThemeRole.Ignore);
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = hit;
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            UIIcon.Attach(button, UIIconKind.None);
            button.onClick.AddListener(() =>
            {
                if (!button.interactable || scroll == null || scroll.content == null || scroll.viewport == null) return;
                float overflow = scroll.content.rect.height - scroll.viewport.rect.height;
                if (overflow <= 0) return;
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition
                    + direction * Mathf.Max(1, definition.scrollButtonStep) / overflow);
            });
        }

        private ColorBlock ControlColors()
        {
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = Color.white; colors.highlightedColor = colors.selectedColor = new Color(1, 1, .90f, 1);
            colors.pressedColor = new Color(.85f, .75f, .58f, 1); colors.disabledColor = definition.disabledColor;
            colors.fadeDuration = Mathf.Max(0, definition.colourFadeSeconds);
            return colors;
        }

        private Image Image(Transform parent, string name, Rect rectangle, Sprite sprite)
        {
            var rect = Rect(parent, name, rectangle); var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.color = Color.white; image.raycastTarget = false;
            UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore); return image;
        }

        private static RectTransform Rect(Transform parent, string name, Rect rectangle)
        {
            var go = new GameObject(name, typeof(RectTransform)); var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(rectangle.x, -rectangle.y); rect.sizeDelta = rectangle.size;
            return rect;
        }

        private static void Stretch(RectTransform rect, Vector2 minimum, Vector2 maximum)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = minimum; rect.offsetMax = maximum; }
        private static void SetAnchors(RectTransform rect, Rect area)
        { rect.anchorMin = area.min; rect.anchorMax = area.max; rect.offsetMin = rect.offsetMax = Vector2.zero; }

        private Sprite Crop(Sprite source, Rect normalized, float border = 0)
            => Crop(source, normalized, new Vector4(border, border, border, border));

        private Sprite Crop(Sprite source, Rect normalized, Vector4 border)
        {
            if (source == null) return null;
            string key = source.GetInstanceID() + "|" + normalized + "|" + border;
            if (cropped.TryGetValue(key, out var result)) return result;
            var original = source.rect;
            float x = Mathf.Clamp01(normalized.x), y = Mathf.Clamp01(normalized.y);
            float width = Mathf.Clamp(normalized.width, .001f, 1 - x), height = Mathf.Clamp(normalized.height, .001f, 1 - y);
            var rect = new Rect(original.x + original.width * x, original.y + original.height * y,
                original.width * width, original.height * height);
            result = Sprite.Create(source.texture, rect, new Vector2(.5f, .5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect,
                border);
            result.name = source.name + " options crop"; result.hideFlags = HideFlags.HideAndDontSave;
            cropped.Add(key, result); return result;
        }

        public void Dispose()
        {
            foreach (var sprite in cropped.Values)
                if (sprite != null)
                { if (Application.isPlaying) UnityEngine.Object.Destroy(sprite); else UnityEngine.Object.DestroyImmediate(sprite); }
            cropped.Clear();
        }
    }
}
