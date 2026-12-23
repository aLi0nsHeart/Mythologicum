using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>The exhibition's front door, assembled from the designer's main-menu layout.</summary>
    public sealed class MainMenuPresentation : MonoBehaviour
    {
        private sealed class MenuAction
        {
            public MainMenuActionAppearance Appearance;
            public Action Execute;
            public Button Button;
            public Text Label;
        }
        private readonly List<MenuAction> actions = new List<MenuAction>();
        private readonly List<MenuAction> modeActions = new List<MenuAction>();
        private readonly List<Image> separators = new List<Image>();
        private RectTransform canvasRect;
        private float refreshAt;
        private bool hasSave, canContinue, browserWasOpen, wasCovered;
        private RectTransform panelRoot;
        private Text modeHeading;
        public bool ChoosingMode { get; private set; }
        public Text GameTitle { get; private set; }
        public Text Message { get; private set; }
        public MainMenuDefinition Definition { get; private set; }
        public Image Artwork { get; private set; }
        public RectTransform LayoutRoot { get; private set; }
        public MainMenuBackdrop Backdrop { get; private set; }
        public IReadOnlyList<Button> MenuButtons
        {
            get { var result = new List<Button>(); foreach (var item in actions) result.Add(item.Button); return result; }
        }
        public IReadOnlyList<Button> ModeButtons
        {
            get { var result = new List<Button>(); foreach (var item in modeActions) result.Add(item.Button); return result; }
        }

        public static MainMenuPresentation Create(Canvas canvas, SceneNavigation navigation, Action load, Action continueLatest = null)
        {
            if (canvas == null || navigation == null) throw new ArgumentNullException("The main menu requires a canvas and scene navigation.");
            foreach (Transform child in canvas.transform)
            {
                // Scene navigation can be authored beneath the canvas; keep its behaviour alive.
                if (child.GetComponentInChildren<SceneNavigation>(true) != null)
                {
                    foreach (var graphic in child.GetComponentsInChildren<Graphic>(true)) graphic.enabled = false;
                    foreach (var selectable in child.GetComponentsInChildren<Selectable>(true)) selectable.interactable = false;
                }
                else child.gameObject.SetActive(false);
            }
            Canvas.ForceUpdateCanvases();
            var root = ManagementWidgets.Modal(canvas, "Main menu");
            root.GetComponent<Image>().color = Color.clear;
            UIThemeElement.Mark(root, UIThemeRole.Ignore);
            var result = root.AddComponent<MainMenuPresentation>();
            result.Build(canvas, navigation, load, continueLatest);
            root.SetActive(true); root.transform.SetAsFirstSibling();
            result.RefreshSaveAvailability(); UIThemeApplicator.ApplyAll(canvas);
            return result;
        }

        private void Build(Canvas canvas, SceneNavigation navigation, Action load, Action continueLatest)
        {
            Definition = MainMenuDefinition.Current;
            canvasRect = (RectTransform)canvas.transform;
            Backdrop = MainMenuBackdrop.Attach((RectTransform)transform, Definition.background);
            LayoutRoot = ManagementWidgets.Rect(transform, "Art Deco main menu layout", Vector2.zero, Definition.referenceSize);
            LayoutRoot.anchorMin = LayoutRoot.anchorMax = LayoutRoot.pivot = new Vector2(.5f, .5f);
            panelRoot = ManagementWidgets.Rect(LayoutRoot, "Main menu panel", Vector2.zero, Definition.referenceSize);
            panelRoot.anchorMin = panelRoot.anchorMax = panelRoot.pivot = new Vector2(.5f, .5f);
            Artwork = MakeImage("Main menu artwork", Definition.artworkRect, Definition.artwork, Definition.artworkTint);
            if (Definition.separators != null)
                for (int i = 0; i < Definition.separators.Length; i++)
                    separators.Add(MakeImage("Main menu separator " + i, Definition.separators[i], Definition.separator, Definition.separatorTint));
            BuildActions(Definition.actions, actions, navigation, load, continueLatest);
            BuildActions(Definition.modeActions, modeActions, navigation, load, continueLatest);
            modeHeading = ManagementWidgets.Label(panelRoot, "New game heading", Definition.modeHeadingRect.position, Definition.modeHeadingRect.size);
            UIThemeElement.Mark(modeHeading.gameObject, UIThemeRole.Ignore);
            modeHeading.alignment = TextAnchor.MiddleCenter;
            GameTitle = ManagementWidgets.Label(LayoutRoot, "Game title", Definition.titleRect.position, Definition.titleRect.size);
            UIThemeElement.Mark(GameTitle.gameObject, UIThemeRole.Ignore);
            GameTitle.alignment = TextAnchor.MiddleCenter;
            GameTitle.supportRichText = false;
            var shadow = GameTitle.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .8f); shadow.effectDistance = new Vector2(2, -3);
            Message = ManagementWidgets.Label(panelRoot, "ui.main_menu.main_menu_message", Definition.messageRect.position, Definition.messageRect.size);
            Message.text = ""; Message.alignment = TextAnchor.MiddleCenter;
            UIThemeElement.Mark(Message.gameObject, UIThemeRole.Ignore);
            SetChoosingMode(false);
            Loc.Changed += RefreshText;
            RefreshText(); RefreshLayout();
        }

        private void BuildActions(MainMenuActionAppearance[] appearances, List<MenuAction> target,
            SceneNavigation navigation, Action load, Action continueLatest)
        {
            if (appearances != null)
                foreach (var appearance in appearances)
                {
                    if (appearance == null) continue;
                    Action execute;
                    string name;
                    switch (appearance.action)
                    {
                        case MainMenuActionKind.Continue: name = "Continue"; execute = continueLatest; break;
                        case MainMenuActionKind.LoadGame: name = "Load Game"; execute = load; break;
                        case MainMenuActionKind.NewGame: name = "New Game"; execute = () => SetChoosingMode(true); break;
                        case MainMenuActionKind.Settings: name = "Settings"; execute = navigation.OpenSettings; break;
                        case MainMenuActionKind.Quit: name = "Quit"; execute = navigation.QuitGame; break;
                        case MainMenuActionKind.GrandExhibition: name = "The Grand Exhibition"; execute = null; break;
                        case MainMenuActionKind.FreePlay: name = "Free Play"; execute = navigation.StartGame; break;
                        case MainMenuActionKind.Tutorial: name = "Tutorial"; execute = navigation.StartTutorial; break;
                        case MainMenuActionKind.Back: name = "Back"; execute = () => SetChoosingMode(false); break;
                        default: continue;
                    }
                    var entry = new MenuAction { Appearance = appearance, Execute = execute };
                    entry.Button = ManagementWidgets.Button(panelRoot, name, appearance.rectangle.position, appearance.rectangle.size, () => Execute(entry));
                    entry.Button.name = name;
                    entry.Button.GetComponent<Image>().color = Color.clear;
                    UIThemeElement.Mark(entry.Button.gameObject, UIThemeRole.Ignore);
                    // This screen uses plain gold lettering and its own control states.
                    UIIcon.Attach(entry.Button, UIIconKind.None);
                    entry.Label = entry.Button.GetComponentInChildren<Text>();
                    UIThemeElement.Mark(entry.Label.gameObject, UIThemeRole.Ignore);
                    entry.Button.targetGraphic = entry.Label;
                    entry.Button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
                    target.Add(entry);
                }
        }

        private void SetChoosingMode(bool choosing)
        {
            ChoosingMode = choosing;
            foreach (var item in actions) item.Button.gameObject.SetActive(!choosing);
            foreach (var item in modeActions) item.Button.gameObject.SetActive(choosing);
            if (modeHeading != null) modeHeading.gameObject.SetActive(choosing);
            if (Message != null) Message.text = "";
            RefreshButtons();
            if (!choosing && EventSystem.current != null)
                foreach (var item in actions)
                    if (item.Appearance.action == MainMenuActionKind.NewGame)
                        EventSystem.current.SetSelectedGameObject(item.Button.gameObject);
            FocusDefaultAction();
        }

        private Image MakeImage(string name, Rect rectangle, Sprite sprite, Color tint)
        {
            var image = ManagementWidgets.Rect(panelRoot, name, rectangle.position, rectangle.size).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.color = tint; image.raycastTarget = false;
            image.preserveAspect = sprite != null;
            UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore);
            return image;
        }

        private void Execute(MenuAction item)
        {
            if (SceneTransition.IsLoading || SettingsPresentation.IsOpen || NewGameSetup.IsOpen
                || SaveBrowserPresentation.IsOpen || !item.Button.interactable || !item.Button.gameObject.activeInHierarchy) return;
            item.Execute?.Invoke();
        }

        private void RefreshText()
        {
            foreach (var item in actions)
                item.Label.text = Loc.Text(item.Appearance.localizationId).ToUpperInvariant();
            foreach (var item in modeActions)
                item.Label.text = Loc.Text(item.Appearance.localizationId).ToUpperInvariant();
            GameTitle.text = Loc.Text(Definition.titleId).ToUpperInvariant();
            modeHeading.text = Loc.Text("ui.menu.new_game").ToUpperInvariant();
        }

        public void RefreshSaveAvailability()
        {
            hasSave = canContinue = false;
            try
            {
                hasSave = ParkSaveStore.Exists;
                if (hasSave) foreach (var slot in ParkSaveStore.ListSlots()) if (slot.IsValid) { canContinue = true; break; }
            }
            catch (Exception error) { Debug.LogWarning("Cannot inspect saved parks: " + error.Message); }
            RefreshButtons();
            FocusDefaultAction();
        }

        private void RefreshButtons()
        {
            foreach (var item in actions)
                item.Button.interactable = item.Execute != null && (item.Appearance.action == MainMenuActionKind.Continue ? canContinue
                    : item.Appearance.action != MainMenuActionKind.LoadGame || hasSave);
            foreach (var item in modeActions) item.Button.interactable = item.Execute != null;
        }

        private static bool Covered => SceneTransition.IsLoading || SettingsPresentation.IsOpen
            || NewGameSetup.IsOpen || SaveBrowserPresentation.IsOpen;

        private void FocusDefaultAction()
        {
            if (Covered || EventSystem.current == null) return;
            var selection = EventSystem.current.currentSelectedGameObject;
            if (selection != null && selection.activeInHierarchy && selection.GetComponent<Button>() is Button selected
                && selected.interactable && selected.GetComponentInParent<MainMenuPresentation>() == this) return;
            foreach (var item in ChoosingMode ? modeActions : actions)
                if (item.Button.interactable)
                {
                    EventSystem.current.firstSelectedGameObject = item.Button.gameObject;
                    EventSystem.current.SetSelectedGameObject(item.Button.gameObject);
                    return;
                }
        }

        private static void Place(RectTransform rect, Rect rectangle)
        {
            rect.anchoredPosition = new Vector2(rectangle.x, -rectangle.y);
            rect.sizeDelta = rectangle.size;
        }

        public void RefreshLayout()
        {
            if (Definition == null || canvasRect == null || LayoutRoot == null) return;
            Vector2 size = Vector2.Max(Vector2.one, Definition.referenceSize);
            LayoutRoot.sizeDelta = size; LayoutRoot.anchoredPosition = Definition.position;
            float fit = Mathf.Min(canvasRect.rect.width / size.x, canvasRect.rect.height / size.y);
            LayoutRoot.localScale = Vector3.one * Mathf.Max(.01f, fit * Mathf.Clamp(Definition.scale, .5f, 1.5f));
            panelRoot.sizeDelta = size; panelRoot.anchoredPosition = Definition.panelOffset;
            panelRoot.localScale = Vector3.one * Mathf.Clamp(Definition.panelScale, .5f, 1.5f);
            Artwork.sprite = Definition.artwork; Artwork.color = Definition.artworkTint;
            Place(Artwork.rectTransform, Definition.artworkRect);
            for (int i = 0; i < separators.Count && i < Definition.separators.Length; i++)
            {
                Place(separators[i].rectTransform, Definition.separators[i]);
                separators[i].sprite = Definition.separator; separators[i].color = Definition.separatorTint;
            }
            var font = Definition.font != null ? Definition.font : UITheme.BodyFont;
            foreach (var item in AllActions())
            {
                Place((RectTransform)item.Button.transform, item.Appearance.rectangle);
                var label = item.Label.rectTransform;
                label.anchorMin = Vector2.zero; label.anchorMax = Vector2.one;
                label.offsetMin = new Vector2(6, 2); label.offsetMax = new Vector2(-6, -2);
                item.Label.font = font; item.Label.fontSize = Mathf.Max(12, item.Appearance.fontSize);
                item.Label.resizeTextForBestFit = true;
                item.Label.resizeTextMinSize = Mathf.Max(12, item.Appearance.fontSize - 8);
                item.Label.resizeTextMaxSize = Mathf.Max(12, item.Appearance.fontSize);
                var colors = item.Button.colors;
                colors.normalColor = Definition.textColor; colors.highlightedColor = colors.selectedColor = Definition.highlightedColor;
                colors.pressedColor = Definition.pressedColor; colors.disabledColor = Definition.disabledColor;
                colors.colorMultiplier = 1; colors.fadeDuration = Mathf.Max(0, Definition.colourFadeSeconds);
                item.Button.colors = colors;
                item.Label.color = Color.white;
            }
            Place(GameTitle.rectTransform, Definition.titleRect);
            GameTitle.font = Definition.titleFont != null ? Definition.titleFont : font;
            GameTitle.fontSize = GameTitle.resizeTextMaxSize = Mathf.Max(12, Definition.titleFontSize);
            GameTitle.resizeTextForBestFit = true; GameTitle.resizeTextMinSize = 24;
            GameTitle.color = Definition.textColor;
            Place(modeHeading.rectTransform, Definition.modeHeadingRect);
            modeHeading.font = font; modeHeading.fontSize = Definition.modeHeadingFontSize;
            modeHeading.color = Definition.highlightedColor;
            Place(Message.rectTransform, Definition.messageRect);
            Message.font = font; Message.fontSize = Mathf.Max(12, Definition.messageFontSize); Message.color = Definition.highlightedColor;
        }

        private IEnumerable<MenuAction> AllActions()
        {
            foreach (var item in actions) yield return item;
            foreach (var item in modeActions) yield return item;
        }

        private void LateUpdate() => RefreshLayout();
        private void Update()
        {
            bool covered = Covered;
            if (ChoosingMode && !wasCovered && !covered && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                SetChoosingMode(false);
            if (wasCovered && !covered) FocusDefaultAction();
            wasCovered = covered;
            bool browserClosed = browserWasOpen && !SaveBrowserPresentation.IsOpen;
            browserWasOpen = SaveBrowserPresentation.IsOpen;
            if (browserClosed) RefreshSaveAvailability();
            if (Time.unscaledTime < refreshAt) return;
            refreshAt = Time.unscaledTime + .5f;
            // Presence is cheap; parse save metadata only on opening, focusing or a changed save list.
            bool present;
            try { present = ParkSaveStore.Exists; } catch { present = false; }
            if (present != hasSave) RefreshSaveAvailability();
        }
        private void OnApplicationFocus(bool focused) { if (focused && Definition != null) RefreshSaveAvailability(); }
        private void OnDestroy() => Loc.Changed -= RefreshText;
    }
}
