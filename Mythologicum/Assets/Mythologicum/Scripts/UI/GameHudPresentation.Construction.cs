using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    public sealed partial class GameHudPresentation
    {
        public RectTransform ConstructionCategoriesRoot { get; private set; }
        public RectTransform ConstructionChoicesRoot { get; private set; }
        public Button PreviousChoicePage { get; private set; }
        public Button NextChoicePage { get; private set; }
        private RectTransform choicesPanel;
        private Text choicesTitle, choicePageCaption;
        private Image constructionDecoration;
        private Action<int> changeChoicePage;
        private string shownChoiceTitle;
        private int choiceLanguage = -1;
        private int shownChoicePage = -1, shownChoiceCount = -1;
        private sealed class ConstructionTile
        {
            public Image Icon;
            public Text Caption;
            public ExhibitionButtonSkin Skin;
        }
        private readonly Dictionary<Button, ConstructionTile> constructionTiles = new Dictionary<Button, ConstructionTile>();

        private void BuildConstructionDecoration()
        {
            var source = Definition.constructionFrame;
            if (source == null) return;
            var area = source.rect; var crop = Definition.constructionFrameCrop;
            var sprite = Sprite.Create(source.texture,
                new Rect(area.x + area.width * crop.x, area.y + area.height * crop.y, area.width * crop.width, area.height * crop.height),
                new Vector2(.5f, .5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect, Definition.constructionFrameBorder);
            sprite.hideFlags = HideFlags.HideAndDontSave; sprites.Add(sprite);
            constructionDecoration = Picture(LeftDock, "Rotated gold construction frame", Rect.zero, sprite);
            constructionDecoration.type = Image.Type.Sliced; constructionDecoration.preserveAspect = false;
            constructionDecoration.pixelsPerUnitMultiplier = Definition.constructionFrameArtworkScale;
            var rect = constructionDecoration.rectTransform; rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(177, -177);
            rect.localRotation = Quaternion.Euler(0, 0, -90);
            rect.sizeDelta = new Vector2(182 + 2 * Definition.constructionFrameOverhang.y, 330 + 2 * Definition.constructionFrameOverhang.x);
        }
        private void BuildConstructionChoices()
        {
            choicesPanel = Panel(transform, "Construction item panel", new Rect(0, 0, 700, Definition.choicesHeight));
            choicesPanel.anchorMin = choicesPanel.anchorMax = choicesPanel.pivot = Vector2.zero;
            choicesTitle = Label(choicesPanel, "Construction category title", new Rect(12, 1, 610, 26), Definition.labelFontSize);
            choicesTitle.rectTransform.anchorMax = Vector2.one; choicesTitle.rectTransform.sizeDelta = new Vector2(-24, 26);
            ConstructionChoicesRoot = ManagementWidgets.Rect(choicesPanel, "Construction item pages", Vector2.zero, Vector2.zero);
            ConstructionChoicesRoot.anchorMin = Vector2.zero; ConstructionChoicesRoot.anchorMax = Vector2.one;
            float gutter = Definition.choicePanelPadding + Definition.choicePageArrowWidth + Definition.choicePageArrowGap;
            ConstructionChoicesRoot.offsetMin = new Vector2(gutter, 24); ConstructionChoicesRoot.offsetMax = new Vector2(-gutter, -28);
            PreviousChoicePage = IconButton(choicesPanel, "Previous construction page", new Rect(0, 28, Definition.choicePageArrowWidth, Definition.categorySide), Definition.previous, "progression.management.previous_page");
            NextChoicePage = IconButton(choicesPanel, "Next construction page", new Rect(0, 28, Definition.choicePageArrowWidth, Definition.categorySide), Definition.next, "progression.management.next_page");
            PreviousChoicePage.onClick.AddListener(() => changeChoicePage?.Invoke(-1)); NextChoicePage.onClick.AddListener(() => changeChoicePage?.Invoke(1));
            var previous = (RectTransform)PreviousChoicePage.transform; previous.anchorMin = previous.anchorMax = previous.pivot = Vector2.up; previous.anchoredPosition = new Vector2(Definition.choicePanelPadding, -28);
            var next = (RectTransform)NextChoicePage.transform; next.anchorMin = next.anchorMax = next.pivot = Vector2.one; next.anchoredPosition = new Vector2(-Definition.choicePanelPadding, -28);
            choicePageCaption = Label(choicesPanel, "Construction page count", new Rect(50, 0, 600, 20), 14);
            var caption = choicePageCaption.rectTransform; caption.anchorMin = caption.pivot = Vector2.zero; caption.anchorMax = new Vector2(1, 0); caption.anchoredPosition = new Vector2(50, 2); caption.sizeDelta = new Vector2(-100, 20);
            choicePageCaption.alignment = TextAnchor.MiddleCenter;
            choicesPanel.gameObject.SetActive(false);
        }
        public void ConfigureConstruction(Action close, Action<int> page)
        { changeChoicePage = page; ControlsOpening = close; }
        public void AdoptCategories(GameObject menu, Button[] buttons, Button developerChoice)
        {
            menu.transform.SetParent(ConstructionCategoriesRoot, false);
            var root = (RectTransform)menu.transform; root.anchorMin = root.anchorMax = root.pivot = new Vector2(0, 1);
            root.anchoredPosition = Vector2.zero; root.sizeDelta = ConstructionCategoriesRoot.rect.size;
            menu.GetComponent<Image>().color = Color.clear; menu.GetComponent<Image>().raycastTarget = false; Ignore(menu.GetComponent<Image>());
            menu.SetActive(true);
            string[] categoryIds = { "Buildings", "Enclosures", "Terrain", "Paths", "Fences", "Attractions", "Decorations", "Demolish" };
            int columns = Mathf.Max(1, Definition.categoryColumns), rows = Mathf.CeilToInt(buttons.Length / (float)columns);
            float side = Definition.categorySide, gap = Definition.categoryGap;
            var origin = new Vector2((root.rect.width - columns * side - (columns - 1) * gap) * .5f,
                (root.rect.height - rows * side - (rows - 1) * gap) * .5f);
            for (int i = 0; i < buttons.Length; i++)
            {
                var button = buttons[i];
                PlaceExisting(button, root, new Rect(origin.x + i % columns * (side + gap), origin.y + i / columns * (side + gap), side, side));
                StyleConstructionButton(button, ConstructionIconDefinition.Current.IconFor("category." + categoryIds[i]), true);
            }
            ConstructionButton = buttons[0];
            PlaceExisting(developerChoice, LeftDock, new Rect(16, 34, 46, 46));
            StyleConstructionButton(developerChoice, ConstructionIconDefinition.Current.IconFor("category.Creatures"), true);
        }
        public void StyleConstructionButton(Button button, Sprite icon, bool iconOnly = false, bool fullColor = false)
        {
            if (constructionTiles.TryGetValue(button, out var existing)) { existing.Icon.sprite = icon; return; }
            // Keep the original label as the model/tooltip source. Existing placement and
            // research code can continue updating it without putting long stats in the tile.
            var model = button.GetComponentInChildren<Text>(); model.enabled = false; Ignore(model);
            UIIcon.Attach(button, UIIconKind.None);
            float padding = iconOnly ? Definition.categoryIconPadding : Definition.choiceIconPadding;
            float captionHeight = iconOnly ? 0 : Definition.choiceCaptionHeight;
            var picture = Picture(button.transform, "Construction symbol", Rect.zero, icon);
            picture.color = fullColor ? Color.white : Skin.palette.gold;
            picture.rectTransform.pivot = new Vector2(.5f, .5f);
            picture.rectTransform.anchorMin = Vector2.zero; picture.rectTransform.anchorMax = Vector2.one;
            picture.rectTransform.offsetMin = new Vector2(padding, padding + captionHeight);
            picture.rectTransform.offsetMax = new Vector2(-padding, -padding);
            var caption = Label(button.transform, "Construction item caption", Rect.zero, Definition.choiceFontSize);
            caption.resizeTextMinSize = Mathf.Min(10, Definition.choiceFontSize);
            caption.alignment = TextAnchor.MiddleCenter;
            caption.rectTransform.anchorMin = Vector2.zero; caption.rectTransform.anchorMax = Vector2.right;
            caption.rectTransform.pivot = new Vector2(.5f, 0); caption.rectTransform.anchoredPosition = new Vector2(0, padding);
            caption.rectTransform.sizeDelta = new Vector2(-padding * 2, captionHeight);
            caption.gameObject.SetActive(!iconOnly);
            var skin = fullColor ? ExhibitionButtonSkin.Apply(button, Skin, caption)
                : ExhibitionButtonSkin.Apply(button, Skin, picture, caption);
            constructionTiles.Add(button, new ConstructionTile { Icon = picture, Caption = caption, Skin = skin });
            UIHoverTooltip.Attach(button);
        }
        public void RefreshConstructionTile(Button button, string caption, Sprite icon = null)
        {
            if (!constructionTiles.TryGetValue(button, out var tile)) return;
            if (caption != null && tile.Caption.text != caption)
            { tile.Caption.text = caption; tile.Caption.font = LocalizationFonts.For(Definition.font, caption); }
            if (icon != null && tile.Icon.sprite != icon) tile.Icon.sprite = icon;
            tile.Skin.RefreshState();
        }
        public void HighlightCategory(Button button, bool selected)
        {
            if (constructionTiles.TryGetValue(button, out var tile)) tile.Skin.SetChosen(selected);
            RefreshConstructionTile(button, null);
        }
        public void ShowChoices(string titleId, int page = 0, int count = 0)
        {
            bool show = titleId != null;
            if (show && !choicesPanel.gameObject.activeSelf) CloseControls();
            choicesPanel.gameObject.SetActive(show);
            if (!show) return;
            bool translated = choiceLanguage != Loc.Revision;
            if (shownChoiceTitle != titleId || translated)
            { shownChoiceTitle = titleId; choiceLanguage = Loc.Revision; Loc.Set(choicesTitle, titleId); }
            bool paging = count > 1;
            PreviousChoicePage.gameObject.SetActive(paging); NextChoicePage.gameObject.SetActive(paging); choicePageCaption.gameObject.SetActive(paging);
            PreviousChoicePage.interactable = page > 0; NextChoicePage.interactable = page + 1 < count;
            if (shownChoicePage != page || shownChoiceCount != count || translated)
            {
                shownChoicePage = page; shownChoiceCount = count;
                Loc.Set(choicePageCaption, "amenity.ui.page", page + 1, Mathf.Max(1, count));
            }
        }
        private void RefreshConstructionLayout(float scale)
        {
            float left = Definition.leftDockOffset.x + (Definition.leftDockSize.x + Definition.choiceDockGap) * scale;
            float available = Mathf.Max(100, canvasRect.rect.width - left - RightRail.rect.width * scale);
            choicesPanel.anchoredPosition = new Vector2(left, 0);
            choicesPanel.localScale = Vector3.one * scale;
            choicesPanel.sizeDelta = new Vector2(available / scale, Definition.choicesHeight);
            float side = Mathf.Min(Definition.categorySide, ConstructionChoicesRoot.rect.height);
            ((RectTransform)PreviousChoicePage.transform).sizeDelta = ((RectTransform)NextChoicePage.transform).sizeDelta = new Vector2(Definition.choicePageArrowWidth, side);
        }
    }
}
