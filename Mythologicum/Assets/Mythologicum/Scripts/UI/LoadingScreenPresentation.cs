using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Presentation only. The transition coordinator supplies progress and owns scene/input state.</summary>
    public sealed class LoadingScreenPresentation : MonoBehaviour
    {
        private LoadingScreenDefinition settings;
        private Canvas canvas;
        private CanvasGroup group;
        private RectTransform content;
        private RawImage background;
        private Image fill, spinner;
        private GameObject bar;
        private Text title, stage, progressLabel, tip;
        private Button returnButton;
        private Action returnToMenu;
        private Vector2 lastCanvasSize;
        private Texture lastBackgroundTexture;
        private readonly List<Sprite> ownedSprites = new List<Sprite>();
        private static int nextTip, nextPicture;
        private bool tipSelected;
        private bool pictureSelected;
        private RawImage picture;
        private RectTransform fillClip;
        private Vector2 fillSize;

        public Canvas Canvas => canvas;
        public CanvasGroup Group => group;
        public GameObject Root => gameObject;
        public bool IsVisible => gameObject.activeInHierarchy && Alpha > 0;
        public Text TitleText => title;
        public Text StageText => stage;
        public Text ProgressText => progressLabel;
        public Text TipText => tip;
        public Image ProgressImage => fill;
        public RawImage PictureImage => picture;
        public Button ReturnButton => returnButton;
        public float Progress { get; private set; }
        public bool ErrorVisible { get; private set; }
        public float Alpha
        {
            get => group == null ? 0 : group.alpha;
            set { if (group != null) group.alpha = float.IsNaN(value) ? 0 : Mathf.Clamp01(value); }
        }

        public static LoadingScreenPresentation Create(Transform parent)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            var root = new GameObject("Loading screen", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            root.transform.SetParent(parent, false);
            var presentation = root.AddComponent<LoadingScreenPresentation>();
            presentation.Build();
            return presentation;
        }

        public void Show(string titleId, string stageId)
        {
            ErrorVisible = false; returnToMenu = null; Progress = 0;
            if (picture != null && !pictureSelected) SelectPicture();
            bar.SetActive(true); progressLabel.gameObject.SetActive(settings.showPercentage); returnButton.gameObject.SetActive(false);
            spinner.gameObject.SetActive(settings.showSpinner && spinner.sprite != null);
            title.gameObject.SetActive(settings.showLoadingLabels); stage.gameObject.SetActive(settings.showLoadingLabels);
            bool hasTips = settings.tipIds != null && settings.tipIds.Length > 0;
            tip.gameObject.SetActive(hasTips);
            if (hasTips && !tipSelected)
            {
                Loc.Set(tip, settings.tipIds[nextTip % settings.tipIds.Length]);
                nextTip = nextTip == int.MaxValue ? 0 : nextTip + 1;
                tipSelected = true;
            }
            Loc.Set(title, string.IsNullOrEmpty(titleId) ? "ui.loading.title" : titleId);
            SetProgress(0, string.IsNullOrEmpty(stageId) ? "ui.loading.stage.preparing" : stageId);
            UIThemeApplicator.ApplyAll(canvas);
            UnityEngine.Canvas.ForceUpdateCanvases();
            RefreshLayout();
        }

        public void SetProgress(float value, string stageId)
        {
            if (ErrorVisible) return;
            Progress = float.IsNaN(value) || float.IsInfinity(value) ? 0 : Mathf.Clamp01(value);
            fill.fillAmount = Progress;
            if (fillClip != null)
            {
                fillClip.sizeDelta = new Vector2(fillSize.x * Progress, fillSize.y);
                fillClip.gameObject.SetActive(Progress > 0);
            }
            Loc.Set(progressLabel, "ui.loading.progress_percent", Progress * 100f);
            if (!string.IsNullOrEmpty(stageId)) Loc.Set(stage, stageId);
        }

        public void SetError(string messageId, Action returnToMenu)
        {
            ErrorVisible = true; this.returnToMenu = returnToMenu;
            bar.SetActive(false); progressLabel.gameObject.SetActive(false); spinner.gameObject.SetActive(false);
            returnButton.gameObject.SetActive(true); returnButton.interactable = returnToMenu != null;
            tip.gameObject.SetActive(false); title.gameObject.SetActive(true); stage.gameObject.SetActive(true);
            Loc.Set(title, "ui.loading.error_title");
            Loc.Set(stage, messageId);
            UIThemeApplicator.ApplyAll(canvas);
        }

        private void Build()
        {
            settings = LoadingScreenDefinition.Current;
            canvas = GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true; canvas.sortingOrder = 32000;
            group = GetComponent<CanvasGroup>(); group.alpha = 1; group.blocksRaycasts = true; group.interactable = true;
            var scaler = GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = settings.referenceResolution; scaler.matchWidthOrHeight = settings.matchWidthOrHeight;

            var cover = Image("Loading cover", transform, Vector2.zero, Vector2.zero);
            Stretch(cover.rectTransform); var coverColor = settings.backgroundColor; coverColor.a = 1; cover.color = coverColor;
            cover.raycastTarget = true; UIThemeElement.Mark(cover.gameObject, UIThemeRole.Ignore);
            var backgroundRect = Rect("Loading background", transform, Vector2.zero, Vector2.zero); Stretch(backgroundRect);
            background = backgroundRect.gameObject.AddComponent<RawImage>(); background.raycastTarget = false;
            background.texture = settings.backgroundTexture != null ? settings.backgroundTexture
                : settings.useThemeBackground && UITheme.Current != null ? UITheme.Current.background : null;
            var backgroundTint = settings.backgroundTextureTint; backgroundTint.a *= settings.backgroundTextureOpacity;
            background.color = backgroundTint;
            UIThemeElement.Mark(background.gameObject, UIThemeRole.Ignore);

            content = Rect("Loading content", transform, settings.contentOffset, settings.contentSize);
            if (settings.exhibitionStyle) BuildExhibitionTrim();
            if (settings.artwork != null)
                foreach (var layer in settings.artwork)
                {
                    if (layer == null || layer.sprite == null) continue;
                    var image = Image(layer.name, content, layer.rectangle.position, layer.rectangle.size);
                    image.sprite = Crop(layer.sprite, layer.crop, layer.sliceBorder);
                    image.preserveAspect = layer.preserveAspect; image.color = layer.tint;
                    if (layer.sliceBorder != Vector4.zero) image.type = UnityEngine.UI.Image.Type.Sliced;
                    image.rectTransform.localRotation = Quaternion.Euler(0, 0, layer.rotation);
                }
            if (settings.useMainMenuPictures) BuildPicture();
            if (!settings.exhibitionStyle)
            {
                var brand = Label("Loading brand", settings.brandPosition, settings.brandSize, settings.brandText, UIThemeRole.Title);
                Loc.Set(brand, "ui.loading.brand");
                var subtitle = Label("Loading subtitle", settings.subtitlePosition, settings.subtitleSize, settings.subtitleText, UIThemeRole.Heading);
                Loc.Set(subtitle, "ui.loading.subtitle");
            }
            tip = Label("Loading gameplay tip", settings.tipPosition, settings.tipSize, settings.tipText, UIThemeRole.Text);
            title = Label("Loading title", settings.titlePosition, settings.titleSize, settings.titleText, UIThemeRole.Heading);
            stage = Label("Loading stage", settings.stagePosition, settings.stageSize, settings.stageText, UIThemeRole.Text);

            var barRect = Rect("Loading progress bar", content, settings.barPosition,
                new Vector2(settings.barWidth, settings.barWidth / Mathf.Max(.1f, settings.barAspectRatio)));
            bar = barRect.gameObject;
            Transform fillParent = barRect;
            if (settings.exhibitionStyle) fillParent = BuildExhibitionBar(barRect);
            fill = Image("Loading progress fill", fillParent, Vector2.zero, Vector2.zero);
            var bounds = settings.fillBounds;
            fill.rectTransform.anchorMin = settings.exhibitionStyle ? Vector2.zero : new Vector2(bounds.xMin, bounds.yMin);
            fill.rectTransform.anchorMax = settings.exhibitionStyle ? Vector2.one : new Vector2(bounds.xMax, bounds.yMax);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            if (fillClip != null)
            {
                fill.rectTransform.anchorMin = fill.rectTransform.anchorMax = new Vector2(0, .5f);
                fill.rectTransform.pivot = new Vector2(0, .5f);
                fill.rectTransform.sizeDelta = fillSize; fill.rectTransform.anchoredPosition = Vector2.zero;
            }
            fill.sprite = settings.exhibitionStyle && settings.fillPattern != null
                ? Crop(settings.fillPattern, settings.fillPatternCrop, Vector4.zero) : settings.barFill;
            fill.color = settings.fillTint;
            fill.type = UnityEngine.UI.Image.Type.Filled; fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            if (!settings.exhibitionStyle)
            {
                var rim = Image("Loading progress frame", barRect, Vector2.zero, Vector2.zero); Stretch(rim.rectTransform);
                rim.sprite = settings.barFrame; rim.preserveAspect = true; rim.color = settings.frameTint;
                rim.transform.SetAsFirstSibling();
            }
            progressLabel = Label("Loading percentage", settings.progressPosition, settings.progressSize,
                settings.progressText, UIThemeRole.Text);

            spinner = Image("Loading activity gear", content, settings.spinnerPosition, settings.spinnerSize);
            spinner.sprite = settings.spinnerSprite != null ? settings.spinnerSprite : UITheme.Current?.Icon(UIIconKind.Settings)?.normal;
            spinner.preserveAspect = true; spinner.color = settings.spinnerTint;

            var buttonRect = Rect("Loading return to menu", content, settings.returnButtonPosition, settings.returnButtonSize);
            var buttonImage = buttonRect.gameObject.AddComponent<Image>(); buttonImage.color = Color.white;
            returnButton = buttonRect.gameObject.AddComponent<Button>(); returnButton.targetGraphic = buttonImage;
            returnButton.navigation = new Navigation { mode = Navigation.Mode.None };
            returnButton.onClick.AddListener(() => this.returnToMenu?.Invoke());
            UIThemeElement.Mark(buttonRect.gameObject, settings.exhibitionStyle ? UIThemeRole.Ignore : UIThemeRole.Button);
            if (settings.exhibitionStyle)
            {
                buttonImage.color = settings.recessColor;
                Shape("Recovery button trim", buttonRect, Vector2.zero, settings.returnButtonSize,
                    settings.goldColor, 0, settings.barRimThickness);
                UIIcon.Attach(returnButton, UIIconKind.None);
            }
            var caption = Label("Loading return caption", Vector2.zero, settings.returnButtonSize,
                settings.returnButtonText, UIThemeRole.Text, buttonRect);
            Loc.Set(caption, "ui.loading.return_to_menu");
            ExhibitionButtonSkin.Apply(returnButton,ExhibitionSkinDefinition.Current,caption);
            Show("ui.loading.title", "ui.loading.stage.preparing");
        }

        private void BuildExhibitionTrim()
        {
            Shape("Exhibition outer border", content, Vector2.zero, settings.borderSize,
                settings.goldColor, settings.borderRadius, settings.borderThickness);
            foreach (var position in new[] { settings.leftStatuePanelPosition, settings.rightStatuePanelPosition })
            {
                Shape("Statue niche", content, position, settings.statuePanelSize, settings.recessColor, settings.statuePanelRadius, 0, false);
                Shape("Statue niche gold trim", content, position, settings.statuePanelSize, settings.goldColor,
                    settings.statuePanelRadius, settings.borderThickness * 2, false);
                var innerSize = settings.statuePanelSize - Vector2.one * settings.borderThickness * 5;
                Shape("Statue niche inner trim", content, position, innerSize, settings.goldHighlight,
                    settings.statuePanelRadius, settings.borderThickness * .6f, false);
            }
        }

        private void BuildPicture()
        {
            var rectangle = settings.pictureRectangle;
            Shape("Loading picture gold trim", content, rectangle.position, rectangle.size,
                settings.goldColor, settings.pictureCornerRadius);
            var innerSize = Vector2.Max(Vector2.one, rectangle.size - Vector2.one * settings.pictureTrimThickness * 2);
            var mask = Shape("Loading picture mask", content, rectangle.position, innerSize, Color.white,
                Mathf.Max(0, settings.pictureCornerRadius - settings.pictureTrimThickness));
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var rect = Rect("Loading shared background picture", mask.transform, Vector2.zero, innerSize);
            Stretch(rect);
            picture = rect.gameObject.AddComponent<RawImage>(); picture.raycastTarget = false;
            UIThemeElement.Mark(rect.gameObject, UIThemeRole.Ignore);
        }

        private void SelectPicture()
        {
            var images = MainMenuBackgroundCatalog.Current.images;
            Texture2D selected = null;
            if (images != null && images.Length > 0)
                for (int i = 0; i < images.Length; i++)
                {
                    int index = (int)(((long)nextPicture + i) % images.Length);
                    if (images[index] == null) continue;
                    selected = images[index]; nextPicture = (index + 1) % images.Length; break;
                }
            picture.texture = selected != null ? selected : settings.pictureFallback != null
                ? settings.pictureFallback : MainMenuDefinition.Current.background?.fallback;
            pictureSelected = true;
            FitPicture();
        }

        private void FitPicture()
        {
            if (picture == null || picture.texture == null) return;
            var rect = picture.rectTransform.rect;
            float displayAspect = Mathf.Max(1, rect.width) / Mathf.Max(1, rect.height);
            float textureAspect = (float)picture.texture.width / picture.texture.height;
            picture.uvRect = displayAspect > textureAspect
                ? new Rect(0, (1 - textureAspect / displayAspect) * .5f, 1, textureAspect / displayAspect)
                : new Rect((1 - displayAspect / textureAspect) * .5f, 0, displayAspect / textureAspect, 1);
        }

        private Transform BuildExhibitionBar(RectTransform parent)
        {
            var size = parent.sizeDelta;
            for (int line = 0; line < settings.barWingLines; line++)
            {
                float fraction = (line + 1f) / (settings.barWingLines + 1);
                float width = settings.barWingWidth * (1 - fraction * .7f);
                for (int side = -1; side <= 1; side += 2)
                    Shape("Progress wing", parent, new Vector2(side * (size.x * .5f + width * .5f - settings.barInset),
                        size.y * (.5f - fraction)), new Vector2(width, settings.barRimThickness), settings.goldColor, 0);
            }
            Shape("Progress outer trim", parent, Vector2.zero, size, settings.goldColor, size.y * .5f);
            Shape("Progress bevel", parent, Vector2.zero, size - Vector2.one * settings.barRimThickness * 2,
                settings.goldHighlight, size.y * .5f);
            var maskSize = Vector2.Max(Vector2.one, size - Vector2.one * settings.barInset * 2);
            var mask = Shape("Progress rounded mask", parent, Vector2.zero, maskSize, Color.white, maskSize.y * .5f);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Shape("Progress empty track", mask.transform, Vector2.zero, maskSize, settings.recessColor, maskSize.y * .5f);
            var liveMask = Shape("Progress fill rounded end", mask.transform, Vector2.zero, maskSize, Color.white, maskSize.y * .5f);
            liveMask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            fillSize = maskSize; fillClip = liveMask.rectTransform;
            fillClip.anchorMin = fillClip.anchorMax = fillClip.pivot = new Vector2(0, .5f);
            fillClip.anchoredPosition = Vector2.zero;
            return liveMask.transform;
        }

        private LoadingScreenRoundedGraphic Shape(string name, Transform parent, Vector2 position, Vector2 size,
            Color tint, float radius, float outline = 0, bool roundBottom = true)
        {
            var graphic = Rect(name, parent, position, size).gameObject.AddComponent<LoadingScreenRoundedGraphic>();
            graphic.color = tint; graphic.radius = radius; graphic.outline = outline; graphic.roundBottom = roundBottom;
            graphic.raycastTarget = false; UIThemeElement.Mark(graphic.gameObject, UIThemeRole.Ignore);
            return graphic;
        }

        private Sprite Crop(Sprite source, Rect normalized, Vector4 border)
        {
            if (source == null) return null;
            var original = source.rect;
            float x = Mathf.Clamp(normalized.x, 0, .999f), y = Mathf.Clamp(normalized.y, 0, .999f);
            var crop = new Rect(original.x + original.width * x, original.y + original.height * y,
                original.width * Mathf.Clamp(normalized.width, .001f, 1 - x),
                original.height * Mathf.Clamp(normalized.height, .001f, 1 - y));
            var result = Sprite.Create(source.texture, crop, new Vector2(.5f, .5f), source.pixelsPerUnit,
                0, SpriteMeshType.FullRect, border);
            result.name = source.name + " loading crop"; result.hideFlags = HideFlags.HideAndDontSave;
            ownedSprites.Add(result); return result;
        }

        private void OnDestroy()
        {
            foreach (var sprite in ownedSprites) if (sprite != null) Destroy(sprite);
            ownedSprites.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() { nextTip = 0; nextPicture = 0; }

        private Text Label(string name, Vector2 position, Vector2 size, UITextAppearance appearance,
            UIThemeRole role, Transform parent = null)
        {
            var rect = Rect(name, parent != null ? parent : content, position, size);
            var label = rect.gameObject.AddComponent<Text>(); label.raycastTarget = false; label.supportRichText = false;
            label.font = UITheme.BodyFont; label.fontSize = appearance != null && appearance.fontSize > 0 ? appearance.fontSize : 22;
            label.alignment = TextAnchor.MiddleCenter; label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            var element = UIThemeElement.Mark(label.gameObject, role);
            element.LocalAppearanceEnabled = appearance != null; element.LocalAppearance = appearance;
            return label;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var root = new GameObject(name, typeof(RectTransform)); root.transform.SetParent(parent, false);
            var rect = (RectTransform)root.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
        }

        private static Image Image(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var image = Rect(name, parent, position, size).gameObject.AddComponent<Image>(); image.raycastTarget = false;
            UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore); return image;
        }

        private static void Stretch(RectTransform rect)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }

        private void LateUpdate()
        {
            RefreshLayout();
            if (spinner != null && spinner.gameObject.activeSelf && !ErrorVisible)
                spinner.rectTransform.Rotate(0, 0, -settings.spinnerDegreesPerSecond * Time.unscaledDeltaTime);
        }

        private void RefreshLayout()
        {
            if (canvas == null || content == null) return;
            FitPicture();
            Vector2 size = ((RectTransform)canvas.transform).rect.size;
            if (size == lastCanvasSize && background.texture == lastBackgroundTexture) return;
            lastCanvasSize = size; lastBackgroundTexture = background.texture;
            float availableWidth = Mathf.Max(1, size.x - settings.screenMargin * 2);
            float availableHeight = Mathf.Max(1, size.y - settings.screenMargin * 2);
            content.localScale = Vector3.one * Mathf.Min(1, availableWidth / settings.contentSize.x, availableHeight / settings.contentSize.y);
            if (background.texture == null || size.y <= 0) return;
            float displayAspect = size.x / size.y, textureAspect = (float)background.texture.width / background.texture.height;
            background.uvRect = displayAspect > textureAspect
                ? new Rect(0, (1 - textureAspect / displayAspect) * .5f, 1, textureAspect / displayAspect)
                : new Rect((1 - displayAspect / textureAspect) * .5f, 0, displayAspect / textureAspect, 1);
        }
    }
}
