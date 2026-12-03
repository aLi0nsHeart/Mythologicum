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
        private Action closeChoices;
        private Action<int> changeChoicePage;
        private string shownChoiceTitle;
        private int choiceLanguage = -1;
        private int shownChoicePage = -1, shownChoiceCount = -1;
        private sealed class ConstructionTile
        {
            public Image Icon;
            public Text Caption;
        }
        private readonly Dictionary<Button, ConstructionTile> constructionTiles = new Dictionary<Button, ConstructionTile>();

        private void BuildConstructionChoices()
        {
            choicesPanel = Panel(transform, "Construction item panel", new Rect(0, 0, 700, Definition.choicesHeight));
            choicesPanel.anchorMin = choicesPanel.anchorMax = choicesPanel.pivot = Vector2.zero;
            foreach (Transform child in choicesPanel)
            {
                var rect = (RectTransform)child; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            choicesTitle = Label(choicesPanel, "Construction category title", new Rect(12, 1, 610, 26), Definition.labelFontSize);
            choicesTitle.rectTransform.anchorMax = Vector2.one; choicesTitle.rectTransform.sizeDelta = new Vector2(-60, 26);
            var close = TextButton(choicesPanel, "Close construction choices", new Rect(654, 3, 24, 22), () => closeChoices?.Invoke());
            close.GetComponentInChildren<Text>().text = "X";
            var closeRect = (RectTransform)close.transform; closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = Vector2.one; closeRect.anchoredPosition = new Vector2(-8, -3);
            UIHoverTooltip.Attach(close, "ui.common.close");
            ConstructionChoicesRoot = ManagementWidgets.Rect(choicesPanel, "Construction item pages", Vector2.zero, Vector2.zero);
            ConstructionChoicesRoot.anchorMin = Vector2.zero; ConstructionChoicesRoot.anchorMax = Vector2.one;
            ConstructionChoicesRoot.offsetMin = new Vector2(12, 24); ConstructionChoicesRoot.offsetMax = new Vector2(-12, -28);
            PreviousChoicePage = IconButton(choicesPanel, "Previous construction page", new Rect(12, 0, 24, 20), Definition.previous, null);
            NextChoicePage = IconButton(choicesPanel, "Next construction page", new Rect(656, 0, 24, 20), Definition.next, null);
            PreviousChoicePage.onClick.AddListener(() => changeChoicePage?.Invoke(-1)); NextChoicePage.onClick.AddListener(() => changeChoicePage?.Invoke(1));
            var previous = (RectTransform)PreviousChoicePage.transform; previous.anchorMin = previous.anchorMax = previous.pivot = Vector2.zero; previous.anchoredPosition = new Vector2(12, 2);
            var next = (RectTransform)NextChoicePage.transform; next.anchorMin = next.anchorMax = next.pivot = new Vector2(1, 0); next.anchoredPosition = new Vector2(-12, 2);
            choicePageCaption = Label(choicesPanel, "Construction page count", new Rect(50, 0, 600, 20), 14);
            var caption = choicePageCaption.rectTransform; caption.anchorMin = caption.pivot = Vector2.zero; caption.anchorMax = new Vector2(1, 0); caption.anchoredPosition = new Vector2(50, 2); caption.sizeDelta = new Vector2(-100, 20);
            choicePageCaption.alignment = TextAnchor.MiddleCenter;
            choicesPanel.gameObject.SetActive(false);
        }
        public void ConfigureConstruction(Action close, Action<int> page)
        { closeChoices = close; changeChoicePage = page; ControlsOpening = close; }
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
        public void StyleConstructionButton(Button button, Sprite icon, bool iconOnly = false)
        {
            if (constructionTiles.TryGetValue(button, out var existing)) { existing.Icon.sprite = icon; return; }
            // Keep the original label as the model/tooltip source. Existing placement and
            // research code can continue updating it without putting long stats in the tile.
            var model = button.GetComponentInChildren<Text>(); model.enabled = false; Ignore(model);
            var background = button.GetComponent<Image>(); Ignore(background);
            background.sprite = background.overrideSprite = null; background.color = Definition.background;
            UIIcon.Attach(button, UIIconKind.None); button.spriteState = default;
            var edge = Shape(button.transform, "Construction tile border", Rect.zero, Color.white, 4);
            edge.outline = 2; var edgeRect = edge.rectTransform;
            edgeRect.anchorMin = Vector2.zero; edgeRect.anchorMax = Vector2.one;
            edgeRect.offsetMin = edgeRect.offsetMax = Vector2.zero;
            button.targetGraphic = edge; button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Definition.gold; colors.highlightedColor = Definition.text;
            colors.pressedColor = colors.selectedColor = Definition.selected;
            colors.disabledColor = Definition.disabled; colors.colorMultiplier = 1; button.colors = colors;
            float padding = iconOnly ? Definition.categoryIconPadding : Definition.choiceIconPadding;
            float captionHeight = iconOnly ? 0 : Definition.choiceCaptionHeight;
            var picture = Picture(button.transform, "Construction symbol", Rect.zero, icon);
            picture.color = Definition.gold;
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
            constructionTiles.Add(button, new ConstructionTile { Icon = picture, Caption = caption });
            UIHoverTooltip.Attach(button);
        }
        public void RefreshConstructionTile(Button button, string caption, Sprite icon = null)
        {
            if (!constructionTiles.TryGetValue(button, out var tile)) return;
            if (caption != null && tile.Caption.text != caption)
            { tile.Caption.text = caption; tile.Caption.font = LocalizationFonts.For(Definition.font, caption); }
            if (icon != null && tile.Icon.sprite != icon) tile.Icon.sprite = icon;
            tile.Icon.color = button.interactable ? Definition.gold : Definition.disabled;
            tile.Caption.color = button.interactable ? Definition.text : Definition.disabled;
        }
        public void HighlightCategory(Button button, bool selected)
        {
            button.GetComponent<Image>().color = selected ? Color.Lerp(Definition.background, Definition.selected, .2f) : Definition.background;
            var colors = button.colors; colors.normalColor = selected ? Definition.selected : Definition.gold; button.colors = colors;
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
            float left = Definition.leftDockOffset.x + Definition.leftDockSize.x * scale + 12;
            float available = Mathf.Max(100, canvasRect.rect.width - left - 76 * scale);
            choicesPanel.anchoredPosition = new Vector2(left, 0);
            choicesPanel.localScale = Vector3.one * scale;
            choicesPanel.sizeDelta = new Vector2(available / scale, Definition.choicesHeight);
        }
    }
}
