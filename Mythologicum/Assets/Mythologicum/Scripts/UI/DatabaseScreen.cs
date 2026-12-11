using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Shared database frame with an expandable catalogue and independently scrolling articles.</summary>
    public sealed class DatabaseScreen : MonoBehaviour
    {
        public DatabaseScreenDefinition Definition { get; private set; }
        public RectTransform Window { get; private set; }
        public RectTransform Navigation { get; private set; }
        public ScrollRect NavigationScroll { get; private set; }
        public RectTransform Content { get; private set; }
        public RectTransform Footer { get; private set; }
        public Button Exit { get; private set; }
        private RectTransform canvasRect;
        private readonly Dictionary<Text, ScrollRect> reports = new Dictionary<Text, ScrollRect>();
        private readonly List<Sprite> sprites = new List<Sprite>();
        private ArtDecoSettingsControls footerArt;
        private DatabaseWindowLayout layout;
        public Vector2 ReferenceSize => layout != null ? layout.referenceSize : Definition.referenceSize;
        private Rect NavigationArea => layout != null ? layout.navigationRect : Definition.navigationRect;
        private float OrnamentWidth => layout != null ? layout.ornamentWidth : Definition.ornamentWidth;
        public static DatabaseScreen Create(Canvas canvas, string name, string title, Action close, DatabaseWindowLayout layout = null)
        {
            var root = ManagementWidgets.Modal(canvas, name);
            root.GetComponent<Image>().color = new Color(.015f, .008f, .008f, .64f);
            UIThemeElement.Mark(root, UIThemeRole.Ignore);
            var view = root.AddComponent<DatabaseScreen>(); view.layout = layout; view.Build(canvas, title, close); return view;
        }
        private void Build(Canvas canvas, string title, Action close)
        {
            Definition = DatabaseScreenDefinition.Current;
            if (Definition == null) throw new InvalidOperationException("The Art Deco database definition is missing.");
            canvasRect = (RectTransform)canvas.transform;
            ModalGameBackdrop.Attach(gameObject, Definition.blurRadius, Definition.backdropDarkening, Definition.backdropRefreshSeconds);
            Window = ManagementWidgets.Rect(transform, "Database frame", Vector2.zero, ReferenceSize);
            Window.anchorMin = Window.anchorMax = Window.pivot = new Vector2(.5f, .5f);
            var size = ReferenceSize;
            bool loadingBackground = layout != null && layout.useLoadingBackground;
            var lining = Shape(Window, "Database opaque interior", new Rect(Vector2.zero, size),
                loadingBackground ? LoadingScreenDefinition.Current.backgroundColor : Definition.background, 66, 0);
            lining.raycastTarget = true;
            if (loadingBackground)
            {
                var settings = LoadingScreenDefinition.Current;
                var mask = Shape(Window, "Database patterned interior mask", new Rect(Vector2.zero, size), Color.white, 66);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                var pattern = ManagementWidgets.Rect(mask.transform, "Loading screen background pattern", Vector2.zero, size).gameObject.AddComponent<RawImage>();
                pattern.texture = settings.backgroundTexture != null ? settings.backgroundTexture
                    : settings.useThemeBackground ? UITheme.Current?.background : null;
                var tint = settings.backgroundTextureTint; tint.a *= settings.backgroundTextureOpacity;
                pattern.color = tint; pattern.raycastTarget = false; UIThemeElement.Mark(pattern.gameObject, UIThemeRole.Ignore);
                if (pattern.texture != null)
                {
                    float displayAspect = size.x / size.y, textureAspect = (float)pattern.texture.width / pattern.texture.height;
                    pattern.uvRect = displayAspect > textureAspect
                        ? new Rect(0, (1 - textureAspect / displayAspect) * .5f, 1, textureAspect / displayAspect)
                        : new Rect((1 - displayAspect / textureAspect) * .5f, 0, displayAspect / textureAspect, 1);
                }
            }
            var headerMask = Shape(Window, "Database header mask", new Rect(12, 12, size.x - 24, 100), Color.white, 58, 0);
            headerMask.roundBottom = false; headerMask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Pattern(headerMask.transform, "Burgundy quilted header", new Rect(0, 0, size.x - 24, 100), Definition.header, new Rect(.08f, .02f, .84f, .60f));
            // The supplied artwork is a top and sides frame. Two sliced halves preserve its gold grain and rounded corners.
            var trim = Crop(Definition.frame, new Rect(17f / 1024, 0, 990f / 1024, 1), new Vector4(90, 0, 90, 100));
            var top = Picture(Window, "Database upper gold frame", new Rect(0, 0, size.x, size.y * .5f), trim);
            top.type = Image.Type.Sliced; top.preserveAspect = false; top.fillCenter = false;
            var bottom = Picture(Window, "Database lower gold frame", new Rect(0, size.y * .5f, size.x, size.y * .5f), trim);
            bottom.rectTransform.pivot = new Vector2(.5f, .5f); bottom.rectTransform.anchoredPosition = new Vector2(size.x * .5f, -size.y * .75f);
            bottom.transform.localScale = new Vector3(1, -1, 1); bottom.type = Image.Type.Sliced; bottom.preserveAspect = false; bottom.fillCenter = false;
            var titleText = Label(Window, title, new Rect(40 + Definition.titleOffset.x, 26 + Definition.titleOffset.y, size.x - 80, 68), Definition.titleSize);
            titleText.alignment = TextAnchor.MiddleCenter;
            Rule(Window, "Header gold rule", new Rect(20, 112, size.x - 40, 2));
            Rule(Window, "Navigation divider", new Rect(NavigationArea.xMax + 26, layout != null ? NavigationArea.y : 120, 1,
                layout != null ? NavigationArea.height : size.y - 150));
            float footerTop = size.y - Definition.footerOverlap;
            Ornament("Left database bird", Crop(Definition.leftBird, new Rect(.30078125f, 0, .697265625f, .674804688f)),
                Definition.ornamentOverlap - OrnamentWidth, footerTop);
            Ornament("Right database bird", Crop(Definition.rightBird, new Rect(.001953125f, 0, .697265625f, .674804688f)),
                size.x - Definition.ornamentOverlap, footerTop);
            BuildNavigation();
            var contentArea = layout != null ? layout.contentRect : Definition.contentRect;
            Content = ManagementWidgets.Rect(Window, "Database content", contentArea.position, contentArea.size);
            // The landscape frame owns its footer geometry independently of authored
            // adjustments to the old portrait footer.
            var footer = Picture(Window, layout != null ? "Landscape footer gold bar" : "Database footer gold bar", new Rect(-26, footerTop, size.x + 52, Definition.footerHeight),
                Crop(Definition.goldBar, new Rect(428f / 2048, 0, 1191f / 2048, 55f / 64), new Vector4(32, 4, 32, 4)));
            Footer = footer.rectTransform;
            footer.type = Image.Type.Sliced; footer.preserveAspect = false;
            footer.rectTransform.pivot = new Vector2(.5f, .5f);
            footer.rectTransform.anchoredPosition = new Vector2(size.x * .5f, -(footerTop + Definition.footerHeight * .5f));
            footer.transform.localScale = new Vector3(1, -1, 1);
            Exit = ActionButton(Window, "Database exit", new Rect(size.x * .5f - 170, footerTop + (Definition.footerHeight - 40) * .5f, 340, 40), close);
            var closeCaption = Exit.GetComponentInChildren<Text>(true);
            Loc.Set(closeCaption, "ui.common.close"); StyleLabel(closeCaption, Definition.navigationSize);
            closeCaption.alignment = TextAnchor.MiddleCenter;
            UILayoutElement.Attach(Window).RefreshLayout = RefreshLayout; RefreshLayout();
        }
        private void BuildNavigation()
        {
            var area = NavigationArea;
            if (layout != null && !layout.scrollNavigation)
            {
                Navigation = ManagementWidgets.Rect(Window, "Database navigation entries", area.position, area.size); return;
            }
            footerArt ??= new ArtDecoSettingsControls(OptionsMenuDefinition.Current);
            NavigationScroll = footerArt.Scroll(Window, "Database navigation", new Rect(0, 0, area.width, area.height),
                new Rect(area.width + 4, 0, 20, area.height), area.width, out var entries);
            ((RectTransform)NavigationScroll.transform).anchoredPosition = new Vector2(area.x, -area.y);
            Navigation = entries; Navigation.name = "Database navigation entries";
            NavigationScroll.viewport.GetComponent<Image>().canvasRenderer.cullTransparentMesh = false;
        }
        private void Ornament(string name, Sprite sprite, float x, float bottom)
        {
            if (sprite == null) return;
            // Match the native image aspect exactly. A taller rect with preserveAspect leaves
            // invisible space below a top-pivoted Image and detaches its base from the footer.
            float height = OrnamentWidth * sprite.rect.height / sprite.rect.width;
            Picture(Window, name, new Rect(x, bottom - height + 1, OrnamentWidth, height), sprite);
        }
        public void Open() { gameObject.SetActive(true); transform.SetAsLastSibling(); RefreshLayout(); }
        public void Close() => gameObject.SetActive(false);
        public Text Label(Transform parent, string name, Rect rect, int size = 0)
        {
            var label = ManagementWidgets.Label(parent, name, rect.position, rect.size, size == 0 ? Definition.bodySize : size);
            StyleLabel(label, size == 0 ? Definition.bodySize : size); return label;
        }
        public void StyleLabel(Text label, int size)
        {
            UIThemeElement.Mark(label.gameObject, UIThemeRole.Ignore);
            label.font = LocalizationFonts.For(Definition.font, label.text); label.fontSize = size; label.fontStyle = FontStyle.Normal;
            label.color = Definition.text; label.supportRichText = false; label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
        }
        public Button Button(Transform parent, string name, Rect area, Action action, Sprite icon = null)
        {
            var button = ManagementWidgets.Button(parent, name, area.position, area.size, () => action?.Invoke(), Definition.smallSize);
            StyleButton(button); if (icon != null)
            {
                button.GetComponentInChildren<Text>(true).enabled = false;
                Picture(button.transform, "Button symbol", new Rect(10, 4, area.width - 20, area.height - 8), icon).color = Definition.gold;
            }
            return button;
        }
        public void StyleButton(Button button)
        {
            var image = button.GetComponent<Image>(); UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore); UIIcon.Attach(button, UIIconKind.None);
            button.transition = Selectable.Transition.ColorTint; button.spriteState = default; image.overrideSprite = null; image.sprite = null;
            image.color = Definition.background; image.canvasRenderer.cullTransparentMesh = false;
            var label = button.GetComponentInChildren<Text>(true); StyleLabel(label, Definition.navigationSize); label.alignment = TextAnchor.MiddleLeft;
            label.resizeTextForBestFit = true; label.resizeTextMaxSize = Definition.navigationSize; label.resizeTextMinSize = 14;
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(10, 2); label.rectTransform.offsetMax = new Vector2(-8, -2);
            button.targetGraphic = label;
            var colors = button.colors; colors.normalColor = Definition.gold; colors.highlightedColor = Color.white;
            colors.selectedColor = Definition.text; colors.pressedColor = Definition.gold; colors.disabledColor = Definition.disabled; colors.colorMultiplier = 1; button.colors = colors;
        }
        public void SelectRow(Button button, bool selected)
        {
            var label = button.GetComponentInChildren<Text>(true); label.color = selected ? Definition.text : Definition.gold;
            var marker = button.transform.Find("Selected entry marker");
            if (marker == null)
            {
                var ring = Shape(button.transform, "Selected entry marker", new Rect(0, 15, 14, 14), Definition.gold, 7, 0);
                Shape(ring.transform, "Selected red centre", new Rect(2, 2, 10, 10), Definition.selected, 5, 0); marker = ring.transform;
                label.rectTransform.offsetMin = new Vector2(24, 2);
            }
            marker.gameObject.SetActive(selected);
        }
        public void NavigationHeight(float height)
        {
            Navigation.sizeDelta = new Vector2(NavigationArea.width, height);
            UpdateScroll(NavigationScroll);
        }
        public Image Picture(Transform parent, string name, Rect area, Sprite sprite)
        {
            var image = ManagementWidgets.Rect(parent, name, area.position, area.size).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false; UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore); return image;
        }
        public RectTransform Banner(Transform parent, Rect area, Sprite icon = null)
        {
            var mask = Shape(parent, "Database banner mask", area, Color.white, area.height * .5f, 0);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var picture = ManagementWidgets.Rect(mask.transform, "Database banner", Vector2.zero, area.size).gameObject.AddComponent<RawImage>();
            picture.texture = Definition.banner; picture.raycastTarget = false; UIThemeElement.Mark(picture.gameObject, UIThemeRole.Ignore);
            if (picture.texture != null)
            {
                float fraction = Mathf.Min(1, picture.texture.width / (float)picture.texture.height / (area.width / area.height));
                picture.uvRect = new Rect(0, (1 - fraction) * .5f, 1, fraction);
            }
            if (icon != null) Picture(mask.transform, "Banner symbol", new Rect(area.width * .5f - 44, 4, 88, area.height - 8), icon).color = Definition.gold;
            return mask.rectTransform;
        }
        public Text SectionHeading(Transform parent, string name, Rect area, string key = null)
        {
            var row = ManagementWidgets.Rect(parent, name + " heading line", area.position, area.size);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter; layout.spacing = 16;
            layout.childControlWidth = true;
            layout.childControlHeight = layout.childForceExpandHeight = layout.childForceExpandWidth = false;
            Line("Left divider");
            var text = Label(row, name, new Rect(0, 0, 0, area.height), Definition.headingSize);
            text.alignment = TextAnchor.MiddleCenter; text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.color = Definition.gold; if (!string.IsNullOrEmpty(key)) Loc.Set(text, key);
            Line("Right divider"); return text;
            void Line(string side)
            {
                var line = Shape(row, side, new Rect(0, 0, 0, 3), Definition.gold, 0, 0);
                line.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            }
        }
        public RectTransform Card(Transform parent, string name, Rect area, Color? fill = null)
        {
            var rect = ManagementWidgets.Rect(parent, name, area.position, area.size);
            if (fill.HasValue) Shape(rect, "Card backing", new Rect(Vector2.zero, area.size), fill.Value, 16);
            Shape(rect, "Card border", new Rect(Vector2.zero, area.size), Definition.gold, 16, 2);
            return rect;
        }
        public Button ActionButton(Transform parent, string name, Rect area, Action action, float? cornerRadius = null)
        {
            float radius = cornerRadius ?? area.height * .5f;
            var rect = ManagementWidgets.Rect(parent, name, area.position, area.size);
            var hit = rect.gameObject.AddComponent<Image>(); hit.color = Color.clear; UIThemeElement.Mark(rect.gameObject, UIThemeRole.Ignore);
            // This transparent image owns pointer input; keep it in the canvas mesh.
            hit.canvasRenderer.cullTransparentMesh = false;
            Shape(rect, "Button backing", new Rect(Vector2.zero, area.size), Definition.background, radius);
            var mask = Shape(rect, "Button pattern mask", new Rect(2, 2, area.width - 4, area.height - 4), Color.white, Mathf.Max(0, radius - 2));
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var pattern = ManagementWidgets.Rect(mask.transform, "Button pattern", Vector2.zero, area.size - Vector2.one * 4).gameObject.AddComponent<RawImage>();
            pattern.raycastTarget = false; UIThemeElement.Mark(pattern.gameObject, UIThemeRole.Ignore);
            Shape(rect, "Button gold trim", new Rect(Vector2.zero, area.size), Definition.gold, radius, 2);
            var label = Label(rect, "Action caption", new Rect(10, 2, area.width - 20, area.height - 4), Definition.smallSize);
            label.alignment = TextAnchor.MiddleCenter;
            var button = rect.gameObject.AddComponent<ArtDecoPatternButton>(); button.targetGraphic = label;
            UIIcon.Attach(button, UIIconKind.None);
            button.Configure(pattern, Definition.actionPattern, Definition.actionHighlightPattern, Definition.actionCrop,
                Definition.actionTint, Definition.text, Definition.actionHighlightText, Definition.disabled, .12f);
            button.onClick.AddListener(() => { if (button.interactable) action?.Invoke(); }); return button;
        }
        public void SetReport(Text target, string report, bool reset = false)
        {
            if (!reports.TryGetValue(target, out var scroll))
            {
                var rect = target.rectTransform;
                scroll = CreateScrollArea(rect.parent, target.name + " scroll", new Rect(rect.anchoredPosition.x, -rect.anchoredPosition.y, rect.rect.width, rect.rect.height));
                // Keep the text as the scroll content so its preferred height includes all wrapped lines.
                Destroy(scroll.content.gameObject);
                rect.SetParent(scroll.viewport, false); rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = Vector2.zero; scroll.content = rect; reports.Add(target, scroll);
            }
            target.font = LocalizationFonts.For(Definition.font, report);
            target.text = report ?? ""; target.raycastTarget = true;
            RefreshReport(target, scroll, reset);
        }
        public void SetReportVisible(Text target, bool visible)
        {
            if (reports.TryGetValue(target, out var scroll)) scroll.gameObject.SetActive(visible);
            target.gameObject.SetActive(visible);
        }
        private void RefreshReport(Text target, ScrollRect scroll, bool reset)
        {
            target.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, scroll.viewport.rect.width);
            target.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(scroll.viewport.rect.height, target.preferredHeight + 4));
            UpdateScroll(scroll, reset);
        }
        public ScrollRect CreateScrollArea(Transform parent, string name, Rect area)
        {
            footerArt ??= new ArtDecoSettingsControls(OptionsMenuDefinition.Current);
            var scroll = footerArt.Scroll(parent, name, new Rect(0, 0, area.width - 30, area.height),
                new Rect(area.width - 20, 0, 20, area.height), area.width - 30, out var entries);
            ((RectTransform)scroll.transform).anchoredPosition = new Vector2(area.x, -area.y);
            scroll.viewport.GetComponent<Image>().canvasRenderer.cullTransparentMesh = false;
            return scroll;
        }
        public void UpdateScroll(ScrollRect scroll, bool reset = false)
        {
            if (scroll == null) return;
            bool overflow = scroll.content.rect.height > scroll.viewport.rect.height + 1;
            scroll.vertical = overflow; scroll.verticalScrollbar.gameObject.SetActive(overflow);
            var position = scroll.content.anchoredPosition;
            position.y = reset || !overflow ? 0 : Mathf.Clamp(position.y, 0, scroll.content.rect.height - scroll.viewport.rect.height);
            scroll.content.anchoredPosition = position;
            if (reset || !overflow) scroll.StopMovement();
        }
        private LoadingScreenRoundedGraphic Shape(Transform parent, string name, Rect area, Color color, float radius, float stroke = 0)
        {
            var shape = ManagementWidgets.Rect(parent, name, area.position, area.size).gameObject.AddComponent<LoadingScreenRoundedGraphic>();
            shape.color = color; shape.radius = radius; shape.outline = stroke; shape.raycastTarget = false; UIThemeElement.Mark(shape.gameObject, UIThemeRole.Ignore); return shape;
        }
        private void Rule(Transform parent, string name, Rect area) => Shape(parent, name, area, Definition.gold, 0, 0);
        private void Pattern(Transform parent, string name, Rect area, Sprite source, Rect crop)
        {
            if (source == null) return;
            var image = ManagementWidgets.Rect(parent, name, area.position, area.size).gameObject.AddComponent<RawImage>();
            image.texture = source.texture; image.uvRect = crop; image.raycastTarget = false; UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore);
        }
        private Sprite Crop(Sprite source, Rect crop, Vector4 border = default)
        {
            if (source == null) return null; var r = source.rect;
            var sprite = Sprite.Create(source.texture, new Rect(r.x + r.width * crop.x, r.y + r.height * crop.y, r.width * crop.width, r.height * crop.height),
                new Vector2(.5f, .5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
            sprite.hideFlags = HideFlags.HideAndDontSave; sprites.Add(sprite); return sprite;
        }
        public void RefreshLayout()
        {
            if (canvasRect == null) return;
            float sideAllowance = layout != null ? Mathf.Max(0, 2 * (OrnamentWidth - Definition.ornamentOverlap)) + 44 : 540;
            float scale = Mathf.Min(Definition.maximumScale, canvasRect.rect.height * Definition.screenFraction / (ReferenceSize.y + 12),
                canvasRect.rect.width * Definition.screenFraction / (ReferenceSize.x + sideAllowance));
            Window.localScale = Vector3.one * Mathf.Max(.1f, scale);
            UpdateScroll(NavigationScroll);
            foreach (var pair in reports) if (pair.Key != null)
            {
                pair.Value.gameObject.SetActive(pair.Key.gameObject.activeSelf);
                if (pair.Key.isActiveAndEnabled) RefreshReport(pair.Key, pair.Value, false);
            }
        }
        private void LateUpdate() => RefreshLayout();
        private void OnDestroy() { footerArt?.Dispose(); foreach (var sprite in sprites) if (sprite != null) Destroy(sprite); }
    }
}
