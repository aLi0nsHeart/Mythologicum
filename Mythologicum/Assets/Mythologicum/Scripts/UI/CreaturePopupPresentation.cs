using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    public enum PortraitInspectionSubject { Creature, Visitor, Staff }

    /// <summary>Shared exhibition portrait for creatures, visitors and staff. Inspectors own their information and actions.</summary>
    public sealed class CreaturePopupPresentation : MonoBehaviour
    {
        public CreaturePopupDefinition Definition { get; private set; }
        public RectTransform Content { get; private set; }
        public RectTransform Header { get; private set; }
        public RectTransform InformationContent { get; private set; }
        public float FooterControlsY { get; private set; }
        public Rect ArtworkArea { get; private set; }
        public Rect InformationArea { get; private set; }
        public Rect ActionsArea { get; private set; }
        public float InformationHeight { get; private set; }
        public float ActionsStart { get; private set; }
        private RectTransform canvasRect;
        private GameObject infoArtwork, actionsArtwork;
        private GameObject portraitMask;
        private RawImage portrait;
        private CreatureDefinition portraitSpecies;
        private int portraitVariant;
        private readonly List<Sprite> sprites = new List<Sprite>();
        private readonly List<Text> labels = new List<Text>();
        public static CreaturePopupPresentation Attach(GameObject root, PortraitInspectionSubject subject = PortraitInspectionSubject.Creature)
        {
            var view = root.AddComponent<CreaturePopupPresentation>(); view.Build(subject); return view;
        }
        private void Build(PortraitInspectionSubject subject)
        {
            Definition = CreaturePopupDefinition.Current;
            if (Definition == null) throw new InvalidOperationException("The creature popup definition is missing.");
            canvasRect = (RectTransform)GetComponentInParent<Canvas>().transform;
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one; rect.sizeDelta = Definition.referenceSize;
            GetComponent<Image>().color = Color.clear; UIThemeElement.Mark(gameObject, UIThemeRole.Ignore);
            var size = Definition.referenceSize;
            var body = Panel(transform, "Creature exhibition frame", new Rect(Vector2.zero, size), Definition.pattern,
                Definition.teal, Definition.cornerRadius, Definition.frameWidth);
            body.Find("Backing").GetComponent<LoadingScreenRoundedGraphic>().raycastTarget = true;
            Shape(transform, "Inset gold hairline", new Rect(10, 10, size.x - 20, size.y - 20), Definition.highlight,
                Definition.cornerRadius - 5, 1);
            Picture(transform, "Creature crest", Definition.crestRect, Definition.crest,
                new Rect(.015625f, 0, .96875f, .8359375f));
            // Keep the paired birds for staff, visitors and species without a usable preview.
            var art = Definition.artworkRect; art.y = Definition.headerRect.yMax + Definition.sectionGap; ArtworkArea = art;
            var arch = Shape(transform, "Burgundy bird niche", art, Definition.recess, art.width * .5f, 0);
            arch.roundBottom = false;
            Shape(transform, "Bird niche gold surround", art, Definition.gold, art.width * .5f, 5).roundBottom = false;
            Shape(transform, "Bird niche inner highlight", new Rect(art.x + 7, art.y + 7, art.width - 14, art.height - 14),
                Definition.highlight, art.width * .5f - 7, 1).roundBottom = false;
            float birdHeight = art.height * .76f, birdWidth = art.width * .40f;
            Picture(transform, "Left golden bird", new Rect(art.center.x - birdWidth - 3, art.y + 22, birdWidth, birdHeight), Definition.leftBird, Definition.leftBirdCrop);
            Picture(transform, "Right golden bird", new Rect(art.center.x + 3, art.y + 22, birdWidth, birdHeight), Definition.rightBird, Definition.rightBirdCrop);
            Line(transform, "Bird pedestal", new Rect(art.x + 26, art.yMax - 23, art.width - 52, 2));
            Line(transform, "Bird pedestal detail", new Rect(art.x + 43, art.yMax - 16, art.width - 86, 1));
            if (subject == PortraitInspectionSubject.Creature)
            {
                var area = new Rect(art.position + Vector2.one * 8, art.size - Vector2.one * 16);
                var mask = Shape(transform, "Creature portrait arch", area, Color.white, area.width * .5f, 0);
                mask.roundBottom = false;
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                portraitMask = mask.gameObject;
                Shape(mask.transform, "Portrait ground", new Rect(Vector2.zero, area.size), Definition.recess, 0, 0);
                if (Definition.burgundyPattern != null)
                    Pattern(mask.transform, area.size, Definition.burgundyPattern, new Color(1f, 1f, 1f, .52f));
                float span = Mathf.Max(area.width, area.height);
                portrait = ManagementWidgets.Rect(mask.transform, "Creature portrait", (area.size - Vector2.one * span) * .5f,
                    Vector2.one * span).gameObject.AddComponent<RawImage>();
                portrait.raycastTarget = false;
                UIThemeElement.Mark(portrait.gameObject, UIThemeRole.Ignore);
                portraitMask.SetActive(false);
            }
            Header = Panel(transform, "Creature blue title plaque", Definition.headerRect, Definition.bluePattern, Color.white, 26, 4);
            var infoArea = subject == PortraitInspectionSubject.Visitor ? Definition.visitorInfoRect
                : subject == PortraitInspectionSubject.Staff ? Definition.staffInfoRect : Definition.infoRect;
            var actionsArea = subject == PortraitInspectionSubject.Staff ? Definition.staffActionsRect : Definition.actionsRect;
            infoArea.y = art.yMax + Definition.sectionGap;
            actionsArea.y = infoArea.yMax + Definition.sectionGap;
            InformationArea = infoArea; ActionsArea = actionsArea;
            infoArtwork = Panel(transform, "Creature info plaque", infoArea, Definition.burgundyPattern, Color.white, 18, 3).gameObject;
            var informationPattern = infoArtwork.transform.Find("Pattern mask/Pattern")?.GetComponent<RawImage>();
            if (informationPattern != null) informationPattern.color = new Color(1, 1, 1, Definition.infoPatternOpacity);
            InformationContent = ManagementWidgets.Rect(infoArtwork.transform, "Portrait fact sections", Vector2.zero, infoArea.size);
            if (subject != PortraitInspectionSubject.Visitor)
            {
                actionsArtwork = Panel(transform, "Creature actions surround", actionsArea, null, Definition.recess, 18, 2).gameObject;
                // Keep the patterned teal interior behind the action buttons.
                actionsArtwork.transform.Find("Backing").GetComponent<LoadingScreenRoundedGraphic>().color = new Color(.03f, .12f, .13f, .35f);
                HeadingRules(actionsArtwork.transform, actionsArea.width, 18);
            }
            Picture(transform, "Creature footer crest", new Rect(size.x * .5f - 45, size.y - 23, 90, 38), Definition.crest,
                new Rect(.015625f, 0, .96875f, .8359375f));
            Content = ManagementWidgets.Rect(transform, "Creature popup content", new Vector2(Definition.contentRect.x, infoArea.y), Definition.contentRect.size);
            float contentScale = Mathf.Max(.01f, Definition.contentRect.width / 350);
            Content.localScale = Vector3.one * contentScale;
            Content.sizeDelta = new Vector2(350, Definition.contentRect.height / contentScale);
            InformationHeight = infoArea.height / contentScale;
            ActionsStart = (actionsArea.y - infoArea.y) / contentScale;
            float sectionBottom = subject == PortraitInspectionSubject.Visitor ? infoArea.yMax : actionsArea.yMax;
            FooterControlsY = (sectionBottom + Definition.sectionGap - infoArea.y) / contentScale;
            RefreshLayout();
        }
        private void HeadingRules(Transform parent, float width, float y)
        {
            Line(parent, "Heading left rule", new Rect(24, y, width * .27f, 1));
            Line(parent, "Heading right rule", new Rect(width * .73f - 24, y, width * .27f, 1));
        }
        private void Line(Transform parent, string name, Rect area) => Shape(parent, name, area, Definition.gold, 0, 0);
        public void ShowDeveloperDetails(bool show)
        { infoArtwork.SetActive(!show); if (actionsArtwork != null) actionsArtwork.SetActive(!show); }
        public void ShowPortrait(CreatureDefinition species, int variant = 0)
        {
            if (portrait == null || portraitSpecies == species && portraitVariant == variant) return;
            portraitSpecies = species;
            portraitVariant = variant;
            portrait.texture = CreaturePreviewCache.TryGet(species, out var preview, variant) ? preview.Portrait : null;
            portraitMask.SetActive(portrait.texture != null);
        }
        public void StyleLabel(Text label, int size)
        {
            label.font = LocalizationFonts.For(Definition.font != null ? Definition.font : UITheme.BodyFont, label.text);
            label.fontSize = Mathf.RoundToInt(size * Definition.fontScale); label.color = Definition.text;
            label.supportRichText = false; label.raycastTarget = false;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            UIThemeElement.Mark(label.gameObject, UIThemeRole.Ignore);
            labels.Add(label);
        }
        public void RefreshFonts()
        {
            foreach (var label in labels)
                if (label != null) label.font = LocalizationFonts.For(Definition.font != null ? Definition.font : UITheme.BodyFont, label.text);
        }
        public void StyleButton(Button button)
        {
            UIIcon.Attach(button,UIIconKind.None);
            var label=button.GetComponentInChildren<Text>();StyleLabel(label,label.fontSize);label.alignment=TextAnchor.MiddleCenter;
            label.resizeTextForBestFit=true;label.resizeTextMaxSize=label.fontSize;label.resizeTextMinSize=12;
            ExhibitionButtonSkin.Apply(button,ExhibitionSkinDefinition.Current,label);
        }
        private RectTransform Panel(Transform parent, string name, Rect area, Sprite pattern, Color tint, float radius, float stroke)
        {
            stroke *= Definition.trim / 2f;
            var rect = ManagementWidgets.Rect(parent, name, area.position, area.size);
            Shape(rect, "Backing", new Rect(Vector2.zero, area.size), Definition.recess, radius, 0);
            if (pattern != null)
            {
                float inset = stroke * .35f;
                var mask = Shape(rect, "Pattern mask", new Rect(Vector2.one * inset, area.size - Vector2.one * inset * 2),
                    Color.white, Mathf.Max(0, radius - inset), 0);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                Pattern(mask.transform, area.size - Vector2.one * inset * 2, pattern, tint);
            }
            Shape(rect, "Gold trim", new Rect(Vector2.zero, area.size), Definition.gold, radius, stroke);
            float edge = Mathf.Min(1, stroke * .3f);
            Shape(rect, "Trim highlight", new Rect(Vector2.one * edge, area.size - Vector2.one * edge * 2), Definition.highlight,
                Mathf.Max(0, radius - edge), edge);
            return rect;
        }
        private void Pattern(Transform parent, Vector2 size, Sprite pattern, Color tint)
        {
            var image = ManagementWidgets.Rect(parent, "Pattern", Vector2.zero, size).gameObject.AddComponent<RawImage>();
            image.texture = pattern.texture; image.color = tint; image.raycastTarget = false;
            Rect crop = pattern == Definition.pattern ? new Rect(0, 0, 1, 1) : Definition.plaqueCrop;
            float source = pattern.texture.width * crop.width / (pattern.texture.height * crop.height), aspect = size.x / size.y;
            float width = Mathf.Min(1, aspect / source), height = Mathf.Min(1, source / aspect);
            image.uvRect = new Rect(crop.x + crop.width * (1 - width) * .5f, crop.y + crop.height * (1 - height) * .5f, crop.width * width, crop.height * height);
            UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore);
        }
        private LoadingScreenRoundedGraphic Shape(Transform parent, string name, Rect area, Color color, float radius, float stroke)
        {
            var shape = ManagementWidgets.Rect(parent, name, area.position, area.size).gameObject.AddComponent<LoadingScreenRoundedGraphic>();
            shape.color = color; shape.radius = radius; shape.outline = stroke; shape.raycastTarget = false;
            UIThemeElement.Mark(shape.gameObject, UIThemeRole.Ignore); return shape;
        }
        private void Picture(Transform parent, string name, Rect area, Sprite source, Rect crop)
        {
            if (source == null) return;
            var r = source.rect;
            var sprite = Sprite.Create(source.texture, new Rect(r.x + r.width * crop.x, r.y + r.height * crop.y,
                r.width * crop.width, r.height * crop.height), new Vector2(.5f, .5f), source.pixelsPerUnit);
            sprite.hideFlags = HideFlags.HideAndDontSave; sprites.Add(sprite);
            var image = ManagementWidgets.Rect(parent, name, area.position, area.size).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false; UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore);
        }
        public void RefreshLayout()
        {
            if (canvasRect == null) return;
            var size = Definition.referenceSize; var margin = Definition.screenMargin;
            float overhang = Mathf.Max(0, -Definition.crestRect.y);
            float scale = Mathf.Min(Definition.maximumScale, (canvasRect.rect.width - margin.x * 2) / size.x,
                (canvasRect.rect.height * Definition.screenHeightFraction - margin.y * 2) / (size.y + overhang));
            scale = Mathf.Max(.01f, scale); transform.localScale = Vector3.one * scale;
            ((RectTransform)transform).anchoredPosition = new Vector2(-margin.x, -margin.y - overhang * scale);
        }
        private void LateUpdate() => RefreshLayout();
        private void OnDestroy() { foreach (var sprite in sprites) if (sprite != null) Destroy(sprite); }
    }
}
