using System;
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

        private void BuildConstructionChoices()
        {
            choicesPanel = Panel(transform, "Construction item panel", new Rect(0, 0, 700, Definition.choicesHeight));
            choicesPanel.anchorMin = choicesPanel.anchorMax = choicesPanel.pivot = Vector2.zero;
            foreach (Transform child in choicesPanel)
            {
                var rect = (RectTransform)child; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            choicesTitle = Label(choicesPanel, "Construction category title", new Rect(16, 5, 610, 30), Definition.labelFontSize);
            choicesTitle.rectTransform.anchorMax = Vector2.one; choicesTitle.rectTransform.sizeDelta = new Vector2(-72, 30);
            var close = TextButton(choicesPanel, "Close construction choices", new Rect(654, 5, 32, 30), () => closeChoices?.Invoke());
            close.GetComponentInChildren<Text>().text = "X";
            var closeRect = (RectTransform)close.transform; closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = Vector2.one; closeRect.anchoredPosition = new Vector2(-12, -5);
            UIHoverTooltip.Attach(close, "ui.common.close");
            ConstructionChoicesRoot = ManagementWidgets.Rect(choicesPanel, "Construction item pages", Vector2.zero, Vector2.zero);
            ConstructionChoicesRoot.anchorMin = Vector2.zero; ConstructionChoicesRoot.anchorMax = Vector2.one;
            ConstructionChoicesRoot.offsetMin = new Vector2(12, 38); ConstructionChoicesRoot.offsetMax = new Vector2(-12, -44);
            PreviousChoicePage = IconButton(choicesPanel, "Previous construction page", new Rect(12, 210, 32, 26), Definition.previous, null);
            NextChoicePage = IconButton(choicesPanel, "Next construction page", new Rect(656, 210, 32, 26), Definition.next, null);
            PreviousChoicePage.onClick.AddListener(() => changeChoicePage?.Invoke(-1)); NextChoicePage.onClick.AddListener(() => changeChoicePage?.Invoke(1));
            var previous = (RectTransform)PreviousChoicePage.transform; previous.anchorMin = previous.anchorMax = previous.pivot = Vector2.zero; previous.anchoredPosition = new Vector2(12, 6);
            var next = (RectTransform)NextChoicePage.transform; next.anchorMin = next.anchorMax = next.pivot = new Vector2(1, 0); next.anchoredPosition = new Vector2(-12, 6);
            choicePageCaption = Label(choicesPanel, "Construction page count", new Rect(50, 210, 600, 26), 18);
            var caption = choicePageCaption.rectTransform; caption.anchorMin = caption.pivot = Vector2.zero; caption.anchorMax = new Vector2(1, 0); caption.anchoredPosition = new Vector2(50, 6); caption.sizeDelta = new Vector2(-100, 26);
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
            for (int i = 0; i < buttons.Length; i++)
            {
                var button = buttons[i];
                PlaceExisting(button, root, new Rect(8 + i % 2 * 160, 5 + i / 2 * 44, 154, 39));
                StyleConstructionButton(button);
            }
            ConstructionButton = buttons[0];
            PlaceExisting(developerChoice, LeftDock, new Rect(16, 48, 204, 32)); StyleConstructionButton(developerChoice);
        }
        public void StyleConstructionButton(Button button)
        {
            SkinIcon(button, null, CropTab(Definition.leftTabMiddle, false));
            var colors = button.colors; colors.disabledColor = new Color(.68f, .68f, .68f, 1); button.colors = colors;
            var label = button.GetComponentInChildren<Text>(); label.fontSize = Definition.choiceFontSize;
            label.resizeTextMaxSize = label.fontSize; label.resizeTextMinSize = 12;
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(5, 2); label.rectTransform.offsetMax = new Vector2(-5, -2);
        }
        public void HighlightCategory(Button button, bool selected)
        { button.GetComponent<Image>().color = selected ? Definition.selected : Color.white; }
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
