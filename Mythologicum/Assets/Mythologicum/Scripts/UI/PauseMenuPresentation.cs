using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Art Deco pause controls over a frozen view of the current park.</summary>
    public sealed class PauseMenuPresentation : MonoBehaviour
    {
        private sealed class Entry
        {
            public PauseMenuActionAppearance Appearance;
            public Button Button;
            public Text Label;
        }
        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<Image> separators = new List<Image>();
        private RectTransform canvasRect;
        private Action<PauseMenuActionKind> execute;
        private Func<bool> covered;
        private bool wasCovered;
        public GameObject OverlayRoot => gameObject;
        public PauseMenuDefinition Definition { get; private set; }
        public Image Artwork { get; private set; }
        public RectTransform LayoutRoot { get; private set; }
        public PauseGameBackdrop Backdrop { get; private set; }
        public Text Message { get; private set; }
        public IReadOnlyList<Button> MenuButtons
        {
            get { var result = new List<Button>(); foreach (var item in entries) result.Add(item.Button); return result; }
        }

        public static PauseMenuPresentation Create(Canvas canvas, Action<PauseMenuActionKind> execute, Func<bool> covered)
        {
            if (canvas == null) throw new ArgumentNullException(nameof(canvas));
            var root = ManagementWidgets.Modal(canvas, "Pause menu");
            root.GetComponent<Image>().color = Color.clear;
            UIThemeElement.Mark(root, UIThemeRole.Ignore);
            var result = root.AddComponent<PauseMenuPresentation>();
            result.Build(canvas, execute, covered);
            root.SetActive(false);
            return result;
        }

        private void Build(Canvas canvas, Action<PauseMenuActionKind> execute, Func<bool> covered)
        {
            this.execute = execute; this.covered = covered;
            canvasRect = (RectTransform)canvas.transform; Definition = PauseMenuDefinition.Current;
            var appearance = Definition.Appearance;
            Backdrop = PauseGameBackdrop.Attach((RectTransform)transform);
            LayoutRoot = ManagementWidgets.Rect(transform, "Art Deco pause layout", Vector2.zero, appearance.referenceSize);
            LayoutRoot.anchorMin = LayoutRoot.anchorMax = LayoutRoot.pivot = new Vector2(.5f, .5f);
            Artwork = MakeImage("Pause menu artwork", appearance.artworkRect, appearance.artwork, appearance.artworkTint);
            if (appearance.separators != null)
                for (int i = 0; i < appearance.separators.Length; i++)
                    separators.Add(MakeImage("Pause menu separator " + i, appearance.separators[i], appearance.separator, appearance.separatorTint));
            if (Definition.actions != null)
                foreach (var action in Definition.actions)
                {
                    if (action == null) continue;
#if !UNITY_EDITOR
                    if (action.action == PauseMenuActionKind.DeveloperMode) continue;
#endif
                    var item = new Entry { Appearance = action };
                    string name = StableName(action.action);
                    item.Button = ManagementWidgets.Button(LayoutRoot, name, action.rectangle.position, action.rectangle.size, () => Execute(item));
                    item.Button.name = name;
                    item.Button.GetComponent<Image>().color = Color.clear;
                    UIThemeElement.Mark(item.Button.gameObject, UIThemeRole.Ignore);
                    UIIcon.Attach(item.Button, UIIconKind.None);
                    item.Label = item.Button.GetComponentInChildren<Text>();
                    UIThemeElement.Mark(item.Label.gameObject, UIThemeRole.Ignore);
                    item.Button.targetGraphic = item.Label;
                    item.Button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
                    entries.Add(item);
                }
            Message = ManagementWidgets.Label(LayoutRoot, "Pause menu feedback", Definition.messageRect.position, Definition.messageRect.size);
            Message.text = ""; Message.alignment = TextAnchor.MiddleCenter;
            UIThemeElement.Mark(Message.gameObject, UIThemeRole.Ignore);
            Loc.Changed += RefreshCaptions;
            RefreshCaptions(); RefreshLayout();
        }

        private static string StableName(PauseMenuActionKind kind)
        {
            switch (kind)
            {
                case PauseMenuActionKind.Resume: return "Resume";
                case PauseMenuActionKind.SaveGame: return "Save game";
                case PauseMenuActionKind.LoadGame: return "Load game";
                case PauseMenuActionKind.Settings: return "Settings";
                case PauseMenuActionKind.DeveloperMode: return "Developer Mode";
                case PauseMenuActionKind.QuitToMainMenu: return "Quit to main menu";
                case PauseMenuActionKind.QuitGame: return "Quit game";
                default: return kind.ToString();
            }
        }

        private Image MakeImage(string name, Rect rectangle, Sprite sprite, Color tint)
        {
            var image = ManagementWidgets.Rect(LayoutRoot, name, rectangle.position, rectangle.size).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.color = tint; image.raycastTarget = false; image.preserveAspect = sprite != null;
            UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore);
            return image;
        }

        private void Execute(Entry item)
        {
            if (!gameObject.activeInHierarchy || (covered?.Invoke() ?? false) || !item.Button.interactable) return;
            execute?.Invoke(item.Appearance.action);
        }

        public Button ButtonFor(PauseMenuActionKind action)
        {
            foreach (var item in entries) if (item.Appearance.action == action) return item.Button;
            return null;
        }

        public void Open(Camera gameplayCamera)
        {
            Backdrop.Capture(gameplayCamera, Definition.blurRadiusPixels, Definition.darken, Definition.maxCaptureHeight);
            gameObject.SetActive(true); transform.SetAsLastSibling();
            Message.text = ""; RefreshCaptions(); RefreshActions(); RefreshLayout(); FocusDefaultAction();
            wasCovered = covered?.Invoke() ?? false;
        }

        public void Close()
        {
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
                && EventSystem.current.currentSelectedGameObject.GetComponentInParent<PauseMenuPresentation>() == this)
                EventSystem.current.SetSelectedGameObject(null);
            gameObject.SetActive(false); Backdrop.Clear();
        }

        public void RefreshCaptions()
        {
            foreach (var item in entries)
            {
                string key = item.Appearance.action == PauseMenuActionKind.DeveloperMode
                    ? (DeveloperMode.Enabled ? "ui.pause.developer_mode_on" : "ui.pause.developer_mode_off") : item.Appearance.localizationId;
                item.Label.text = Loc.Text(key).ToUpperInvariant();
            }
        }

        private void RefreshActions()
        {
            bool hasSaves;
            try { hasSaves = ParkSaveStore.Exists; } catch { hasSaves = false; }
            foreach (var item in entries)
                item.Button.interactable = execute != null && (item.Appearance.action != PauseMenuActionKind.LoadGame || hasSaves);
        }

        private void FocusDefaultAction()
        {
            if ((covered?.Invoke() ?? false) || EventSystem.current == null) return;
            var selected = EventSystem.current.currentSelectedGameObject;
            if (selected != null && selected.activeInHierarchy && selected.GetComponent<Button>() is Button button
                && button.interactable && button.GetComponentInParent<PauseMenuPresentation>() == this) return;
            foreach (var item in entries)
                if (item.Button.interactable)
                {
                    EventSystem.current.firstSelectedGameObject = item.Button.gameObject;
                    EventSystem.current.SetSelectedGameObject(item.Button.gameObject); return;
                }
        }

        private static void Place(RectTransform target, Rect rect)
        { target.anchoredPosition = new Vector2(rect.x, -rect.y); target.sizeDelta = rect.size; }

        public void RefreshLayout()
        {
            if (Definition == null || canvasRect == null || LayoutRoot == null) return;
            var appearance = Definition.Appearance;
            Vector2 size = Vector2.Max(Vector2.one, appearance.referenceSize);
            LayoutRoot.sizeDelta = size; LayoutRoot.anchoredPosition = appearance.position;
            float scale = Mathf.Min(canvasRect.rect.width / size.x, canvasRect.rect.height / size.y);
            LayoutRoot.localScale = Vector3.one * Mathf.Max(.01f, scale * Mathf.Clamp(appearance.scale, .5f, 1.5f));
            Artwork.sprite = appearance.artwork; Artwork.color = appearance.artworkTint; Place(Artwork.rectTransform, appearance.artworkRect);
            for (int i = 0; i < separators.Count && i < appearance.separators.Length; i++)
            {
                Place(separators[i].rectTransform, appearance.separators[i]);
                separators[i].sprite = appearance.separator; separators[i].color = appearance.separatorTint;
            }
            var font = appearance.font != null ? appearance.font : UITheme.BodyFont;
            foreach (var item in entries)
            {
                Place((RectTransform)item.Button.transform, item.Appearance.rectangle);
                var rect = item.Label.rectTransform;
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(6, 2); rect.offsetMax = new Vector2(-6, -2);
                item.Label.font = font; item.Label.fontSize = Mathf.Max(12, item.Appearance.fontSize);
                item.Label.resizeTextForBestFit = true;
                item.Label.resizeTextMinSize = Mathf.Max(12, item.Appearance.fontSize - 8);
                item.Label.resizeTextMaxSize = Mathf.Max(12, item.Appearance.fontSize);
                item.Label.color = Color.white;
                var colors = item.Button.colors;
                colors.normalColor = appearance.textColor; colors.highlightedColor = colors.selectedColor = appearance.highlightedColor;
                colors.pressedColor = appearance.pressedColor; colors.disabledColor = appearance.disabledColor;
                colors.colorMultiplier = 1; colors.fadeDuration = Mathf.Max(0, appearance.colourFadeSeconds);
                item.Button.colors = colors;
            }
            Place(Message.rectTransform, Definition.messageRect);
            Message.font = font; Message.fontSize = Mathf.Max(12, Definition.messageFontSize); Message.color = appearance.highlightedColor;
        }

        private void Update()
        {
            bool isCovered = covered?.Invoke() ?? false;
            if (wasCovered && !isCovered) { RefreshActions(); FocusDefaultAction(); }
            wasCovered = isCovered;
        }
        private void LateUpdate() => RefreshLayout();
        private void OnDestroy() => Loc.Changed -= RefreshCaptions;
    }
}
