using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>One selected park, one details panel and shared Save/Load/Delete actions.</summary>
    public sealed class SaveBrowserPresentation : MonoBehaviour
    {
        private sealed class Row
        {
            public SaveSlotInfo Slot;
            public Button Button;
            public LoadingScreenRoundedGraphic Backing;
            public Image Pattern;
        }
        private static SaveBrowserPresentation active;
        public static bool IsOpen => active != null && active.gameObject.activeSelf;
        public static Transform ActiveRoot => IsOpen ? active.transform : null;
        public static bool EditingName => active != null && active.nameInput != null && active.nameInput.isFocused;
        public static bool ConfirmationOpen => IsOpen && active.confirmation != null;
        private Action<SaveSlotInfo, bool> load;
        private Action<string, string> save;
        private Action closed;
        private ArtDecoSettingsControls art;
        private OptionsMenuDefinition controls;
        private RectTransform canvasRect, content;
        private Text feedback, selectedName, selectedKind, selectedStats, missingPreview;
        private RawImage preview;
        private Texture2D ownedPreview;
        private InputField nameInput;
        private bool saving, built;
        private GameObject confirmation, lastSelection;
        private readonly List<Row> rows = new List<Row>();
        private readonly List<GameObject> underlyingMenus = new List<GameObject>();
        private readonly Dictionary<string, Sprite> cropped = new Dictionary<string, Sprite>();
        private readonly Dictionary<Selectable, bool> modalControls = new Dictionary<Selectable, bool>();
        private readonly Vector3[] corners = new Vector3[4];
        public SaveBrowserDefinition Definition { get; private set; }
        public RectTransform LayoutRoot { get; private set; }
        public ScrollRect SlotsScroll { get; private set; }
        public SaveSlotInfo SelectedSlot { get; private set; }
        public Button PrimaryButton { get; private set; }
        public Button DeleteButton { get; private set; }
        public Button BackButton { get; private set; }
        public Button BackupButton { get; private set; }
        public RawImage PreviewImage => preview;
        public InputField NameInput => nameInput;
        public IReadOnlyList<Button> SlotButtons
        {
            get { var result = new List<Button>(); foreach (var row in rows) result.Add(row.Button); return result; }
        }

        public static SaveBrowserPresentation Open(Canvas canvas, bool saving, Action<SaveSlotInfo, bool> load,
            Action<string, string> save, Action closed = null)
        {
            if (canvas == null) throw new ArgumentNullException(nameof(canvas));
            if (active != null) active.Finish();
            var root = ManagementWidgets.Modal(canvas, "Save browser");
            UIThemeElement.Mark(root, UIThemeRole.Ignore);
            active = root.AddComponent<SaveBrowserPresentation>();
            active.saving = saving; active.load = load; active.save = save; active.closed = closed;
            active.Build(canvas); root.SetActive(true); root.transform.SetAsLastSibling();
            UIThemeApplicator.ApplyAll(canvas); Canvas.ForceUpdateCanvases();
            active.SlotsScroll.verticalNormalizedPosition = 1;
            active.Focus(saving ? (Selectable)active.nameInput : active.BackButton);
            return active;
        }
        public static void CloseActive()
        {
            if (active == null) return;
            if (active.confirmation != null) active.DismissConfirmation(); else active.Finish();
        }
        public static void ShowFeedback(string id, params object[] arguments)
        {
            if (active == null) return;
            Loc.Set(active.feedback, id, arguments); active.Refresh();
        }
        public static bool ConfirmActive(string id, UnityAction action, params object[] arguments)
        {
            if (!IsOpen) return false;
            active.Confirm(id, action, arguments); return true;
        }
        public static bool SelectActiveSlot(string id) => active != null && active.SelectSlot(id);
        private void OnEnable() => Loc.Changed += LanguageChanged;
        private void OnDisable() { Loc.Changed -= LanguageChanged; RestoreUnderlyingMenus(); }
        private void LanguageChanged() { if (built) { DismissConfirmation(); Refresh(); } }

        private void Build(Canvas canvas)
        {
            Definition = SaveBrowserDefinition.Current; controls = Definition.controls != null ? Definition.controls : OptionsMenuDefinition.Current;
            art = new ArtDecoSettingsControls(controls); canvasRect = (RectTransform)canvas.transform;
            GetComponent<Image>().color = new Color(.09f, .055f, .045f, Definition.darkening);
            foreach (var menu in canvas.GetComponentsInChildren<MainMenuPresentation>()) HideMenu(menu.LayoutRoot);
            foreach (var menu in canvas.GetComponentsInChildren<PauseMenuPresentation>()) HideMenu(menu.LayoutRoot);
            LayoutRoot = ManagementWidgets.Rect(transform, "Art Deco save browser layout", Vector2.zero, Definition.referenceSize);
            LayoutRoot.anchorMin = LayoutRoot.anchorMax = LayoutRoot.pivot = new Vector2(.5f, .5f);
            Shape(LayoutRoot, "Save browser interior", Definition.bodyFillRect, Definition.backgroundColor, Definition.paneRadius * 2);
            Picture(LayoutRoot, "Save browser patterned header", Definition.headerRect, Crop(Definition.header, Definition.headerCrop, Definition.headerBorder), Color.white, true);
            Picture(LayoutRoot, "Save browser blue frame", Definition.frameRect, Crop(Definition.frame, Definition.frameCrop, Definition.frameBorder), Color.white, true);
            Picture(LayoutRoot, "Save browser crest", Definition.crestRect, Crop(Definition.crest, Definition.crestCrop), Color.white, false, true);
            Picture(LayoutRoot, "Left header statue", Definition.leftStatueRect, Crop(Definition.leftStatue, Definition.statueCrop), Color.white, false, true);
            Picture(LayoutRoot, "Right header statue", Definition.rightStatueRect, Crop(Definition.rightStatue, Definition.statueCrop), Color.white, false, true);
            var title = Label(LayoutRoot, "Save browser title", Definition.titleRect, Definition.titleFontSize);
            title.font = Definition.titleFont != null ? Definition.titleFont : controls.titleFont;
            title.alignment = TextAnchor.MiddleCenter; Loc.Set(title, saving ? "ui.save_browser.save_game" : "ui.save_browser.load_game");
            Pane(LayoutRoot, "Saved parks panel", Definition.listPaneRect);
            SlotsScroll = art.Scroll(LayoutRoot, "Saved parks", Definition.viewportRect, Definition.scrollbarRect, Definition.viewportRect.width, out content);
            var details = Pane(LayoutRoot, "Selected park panel", Definition.detailRect);
            var previewRect = Definition.previewRect;
            Pane(details, "Preview trim", previewRect);
            var insetPreview = new Rect(previewRect.x + 4, previewRect.y + 4, previewRect.width - 8, previewRect.height - 8);
            var previewMask = Shape(details, "Preview rounded mask", insetPreview, Color.white, Mathf.Max(0, Definition.paneRadius - 4));
            previewMask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var imageRect = ManagementWidgets.Rect(previewMask.transform, "Selected save preview", Vector2.zero, insetPreview.size);
            preview = imageRect.gameObject.AddComponent<RawImage>(); preview.raycastTarget = false;
            UIThemeElement.Mark(preview.gameObject, UIThemeRole.Ignore);
            missingPreview = Label(details, "Save preview unavailable", insetPreview, Definition.metadataFontSize);
            missingPreview.alignment = TextAnchor.MiddleCenter; Loc.Set(missingPreview, "ui.save_browser.no_preview");
            selectedName = Label(details, "Selected park name", Definition.selectedNameRect, Definition.rowFontSize);
            selectedName.alignment = TextAnchor.MiddleCenter;
            selectedKind = Label(details, "Selected save kind", Definition.selectedKindRect, Definition.metadataFontSize);
            selectedKind.color = Definition.goldColor; selectedKind.alignment = TextAnchor.MiddleCenter;
            selectedStats = Label(details, "Selected park statistics", Definition.selectedStatsRect, Definition.detailFontSize);
            selectedStats.alignment = TextAnchor.UpperCenter;
            BackupButton = ActionButton(details, "Load backup", "ui.save_browser.load_backup", Definition.backupButtonRect, LoadBackup, controls.tabMiddle);
            if (saving)
            {
                var nameLabel = Label(LayoutRoot, "Park save name label", Definition.nameLabelRect, Definition.metadataFontSize);
                nameLabel.alignment = TextAnchor.MiddleCenter;
                Loc.Set(nameLabel, "ui.save_browser.park_save_name");
                var inputRect = Pane(LayoutRoot, "Save name", Definition.nameInputRect);
                nameInput = inputRect.gameObject.AddComponent<InputField>();
                var hit = inputRect.gameObject.AddComponent<Image>(); hit.color = Color.clear; UIThemeElement.Mark(hit.gameObject, UIThemeRole.Ignore);
                nameInput.targetGraphic = hit; nameInput.contentType = InputField.ContentType.Standard; nameInput.characterLimit = 64;
                // InputField puts its generated caret first in the text's parent. Keep
                // that parent above the pane backing so the caret cannot hide behind it.
                var textArea = ManagementWidgets.Rect(inputRect, "Save name text area", new Vector2(12, 3),
                    new Vector2(Definition.nameInputRect.width - 24, Definition.nameInputRect.height - 6));
                textArea.gameObject.AddComponent<RectMask2D>();
                var label = Label(textArea, "Entered save name", new Rect(Vector2.zero, textArea.sizeDelta), Definition.detailFontSize);
                label.resizeTextForBestFit = false;
                nameInput.customCaretColor = true; nameInput.caretColor = Definition.textColor;
                nameInput.caretWidth = Mathf.Clamp(Definition.nameCaretWidth, 1, 5);
                nameInput.caretBlinkRate = Mathf.Clamp(Definition.nameCaretBlinkRate, .1f, 4f);
                nameInput.textComponent = label; nameInput.text = ParkSaveStore.ActiveParkName;
            }
            PrimaryButton = ActionButton(LayoutRoot, "Save browser primary action", "ui.save_browser.load", Definition.primaryButtonRect, ExecutePrimary, controls.tabLeftSelected);
            DeleteButton = ActionButton(LayoutRoot, "Delete save", "ui.save_browser.delete", Definition.deleteButtonRect, RequestDelete, controls.tabMiddleSelected);
            BackButton = ActionButton(LayoutRoot, "Back", "ui.save_browser.back", Definition.backButtonRect, Finish, controls.tabRight);
            feedback = Label(LayoutRoot, "Save browser feedback", Definition.feedbackRect, Definition.metadataFontSize);
            feedback.alignment = TextAnchor.MiddleCenter;
            built = true; Refresh(); RefreshLayout();
        }

        public void Refresh()
        {
            if (content == null) return;
            string previousId = SelectedSlot?.Id;
            float previousScroll = content.anchoredPosition.y;
            foreach (var row in rows) { row.Button.gameObject.SetActive(false); Destroy(row.Button.gameObject); }
            rows.Clear(); SelectedSlot = null;
            IReadOnlyList<SaveSlotInfo> slots;
            try { slots = ParkSaveStore.ListSlots(); }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            { Loc.Set(feedback, "ui.save_browser.folder_unreadable"); slots = Array.Empty<SaveSlotInfo>(); }
            foreach (var slot in slots)
            {
                if (saving && slot.IsAutosave) continue;
                BuildRow(slot, rows.Count * (Definition.rowHeight + Definition.rowGap));
                if (slot.Id == previousId) SelectedSlot = slot;
            }
            if (SelectedSlot == null && !saving && rows.Count > 0) SelectedSlot = rows[0].Slot;
            var oldEmpty = content.Find("No saved parks");
            if (oldEmpty != null) { oldEmpty.gameObject.SetActive(false); Destroy(oldEmpty.gameObject); }
            if (rows.Count == 0)
            {
                var empty = Label(content, "No saved parks", new Rect(20, 24, Definition.viewportRect.width - 40, 100), Definition.detailFontSize);
                Loc.Set(empty, saving ? "ui.save_browser.no_manual_saves" : "ui.save_browser.no_saves");
            }
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(0, rows.Count * (Definition.rowHeight + Definition.rowGap) - Definition.rowGap));
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(previousScroll, 0, Mathf.Max(0, content.rect.height - SlotsScroll.viewport.rect.height)));
            UpdateSelection();
        }
        private void BuildRow(SaveSlotInfo slot, float y)
        {
            var rectangle = new Rect(0, y, Definition.viewportRect.width, Definition.rowHeight);
            var backing = Shape(content, "Save slot " + slot.Id, rectangle, Definition.backgroundColor, Definition.rowRadius);
            var rect = backing.rectTransform; backing.raycastTarget = true;
            rect.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var image = Picture(rect, "Save row pattern", new Rect(Vector2.zero, rectangle.size),
                Crop(Definition.rowPattern, Definition.rowCrop, Definition.headerBorder), Color.white, true);
            var button = rect.gameObject.AddComponent<SaveSlotButton>(); button.targetGraphic = image;
            button.IsSlotSelected = () => SelectedSlot?.Id == slot.Id;
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            UIIcon.Attach(button, UIIconKind.None);
            var colors = button.colors; colors.highlightedColor = colors.selectedColor = new Color(1, 1, .9f); button.colors = colors;
            button.onClick.AddListener(() =>
            {
                if (saving && button.RepeatedPointerClick) ChooseNewSave();
                else if (SelectedSlot?.Id != slot.Id) SelectSlot(slot.Id);
            });
            Picture(rect, "Park icon", Definition.rowIconRect, Crop(Definition.parkIcon, Definition.iconCrop), Definition.goldColor, false, true);
            var name = Label(rect, "Park name", Definition.rowNameRect, Definition.rowFontSize); name.text = slot.Name;
            var funds = Label(rect, "Saved funds", Definition.rowFundsRect, Definition.metadataFontSize);
            var size = Label(rect, "Saved park size", Definition.rowSizeRect, Definition.metadataFontSize);
            var date = Label(rect, "Saved date", Definition.rowDateRect, Definition.metadataFontSize);
            if (slot.IsValid || slot.BackupIsValid)
            {
                Loc.Set(funds, "ui.save_browser.funds_value", slot.Funds);
                Loc.Set(size, "ui.save_browser.size_value", slot.Width, slot.Depth);
            }
            else { Loc.Set(funds, "ui.save_browser.damaged_short"); size.text = ""; }
            Loc.Set(date, "ui.save_browser.date_value", slot.SavedUtc.ToLocalTime());
            rows.Add(new Row { Slot = slot, Button = button, Backing = backing, Pattern = image });
        }
        public bool SelectSlot(string id)
        {
            if (confirmation != null) return false;
            foreach (var row in rows)
                if (row.Slot.Id == id)
                {
                    SelectedSlot = row.Slot;
                    if (nameInput != null) nameInput.text = row.Slot.Name;
                    UpdateSelection(); return true;
                }
            return false;
        }
        public void ChooseNewSave()
        {
            if (!saving || confirmation != null) return;
            SelectedSlot = null; nameInput.text = ParkSaveStore.ActiveParkName; UpdateSelection(); Focus(nameInput);
        }
        private void UpdateSelection()
        {
            foreach (var row in rows)
            {
                bool selected = SelectedSlot?.Id == row.Slot.Id;
                row.Backing.color = selected ? Definition.selectedColor : Definition.backgroundColor;
                row.Pattern.sprite = Crop(selected ? Definition.selectedRowPattern : Definition.rowPattern, Definition.rowCrop, Definition.headerBorder);
                row.Pattern.color = selected ? Definition.selectedColor : Color.white;
            }
            Loc.Set(PrimaryButton.GetComponentInChildren<Text>(), saving
                ? SelectedSlot == null ? "ui.save_browser.create_new_save" : "ui.save_browser.overwrite"
                : "ui.save_browser.load");
            PrimaryButton.interactable = saving ? save != null : SelectedSlot != null && SelectedSlot.IsValid && load != null;
            DeleteButton.interactable = SelectedSlot != null;
            BackupButton.gameObject.SetActive(!saving && SelectedSlot != null && SelectedSlot.BackupIsValid);
            BackupButton.interactable = load != null;
            ReleasePreview();
            if (SelectedSlot == null)
            {
                Loc.Set(selectedName, saving ? "ui.save_browser.new_save" : "ui.save_browser.no_selection");
                Loc.Set(selectedKind, saving ? "ui.save_browser.manual_kind" : "ui.save_browser.select_park");
                selectedStats.text = "";
                var pause = FindFirstObjectByType<PauseMenuPresentation>();
                if (saving && pause != null && pause.Backdrop.HasCapture) preview.texture = pause.Backdrop.CapturedTexture;
            }
            else
            {
                // This label previously showed a localized empty-state caption. Clear that
                // binding before displaying a player's literal name, even if they match.
                Loc.Set(selectedName, null);
                selectedName.text = SelectedSlot.Name;
                string kind = SelectedSlot.IsAutosave ? "ui.save_browser.autosave_kind" : SelectedSlot.IsLegacy ? "ui.save_browser.legacy_kind" : "ui.save_browser.manual_kind";
                Loc.Set(selectedKind, SelectedSlot.IsValid ? kind : SelectedSlot.BackupIsValid ? "ui.save_browser.backup_available_short" : "ui.save_browser.damaged_short");
                if (SelectedSlot.IsValid || SelectedSlot.BackupIsValid)
                    Loc.Set(selectedStats, "ui.save_browser.selected_stats", SelectedSlot.Width, SelectedSlot.Depth, SelectedSlot.Funds,
                        SelectedSlot.CreatureCount, SelectedSlot.VisitorCount, SelectedSlot.SavedUtc.ToLocalTime());
                else Loc.Set(selectedStats, "ui.save_browser.damaged_other_saves_available");
                ownedPreview = SaveSlotPreview.Read(Application.persistentDataPath, SelectedSlot.Id, !SelectedSlot.IsValid);
                preview.texture = ownedPreview;
            }
            preview.gameObject.SetActive(preview.texture != null); missingPreview.gameObject.SetActive(preview.texture == null);
            RefreshPreviewCrop();
        }
        private void ExecutePrimary()
        {
            if (!PrimaryButton.interactable || confirmation != null) return;
            if (saving) save?.Invoke(SelectedSlot?.Id ?? ParkSaveStore.NewManualSlotId(), nameInput.text);
            else if (SelectedSlot != null) load?.Invoke(SelectedSlot, false);
        }
        private void LoadBackup()
        { if (confirmation == null && SelectedSlot != null && SelectedSlot.BackupIsValid) load?.Invoke(SelectedSlot, true); }
        private void RequestDelete()
        {
            if (SelectedSlot == null || confirmation != null) return;
            string id = SelectedSlot.Id, name = SelectedSlot.Name;
            Confirm("ui.save_browser.delete_confirmation", () =>
            {
                try
                {
                    ParkSaveStore.DeleteSlot(id); SelectedSlot = null;
                    Loc.Set(feedback, "ui.save_browser.deleted", name); Refresh();
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                { Loc.Set(feedback, "ui.save_browser.delete_failed"); Refresh(); }
            }, name);
        }
        private void Confirm(string key, UnityAction action, params object[] arguments)
        {
            DismissConfirmation();
            foreach (var control in LayoutRoot.GetComponentsInChildren<Selectable>(true))
            { modalControls[control] = control.interactable; control.interactable = false; }
            confirmation = ConfirmationDialog.Create(LayoutRoot, "Save confirmation", key,
                () => { DismissConfirmation(); action?.Invoke(); }, DismissConfirmation,
                "Confirm save action", "Cancel save action", arguments, Definition.confirmationRect.size).gameObject;
        }

        private void DismissConfirmation()
        {
            if (confirmation == null) return;
            confirmation.SetActive(false); Destroy(confirmation); confirmation = null; Focus(BackButton);
            foreach (var pair in modalControls) if (pair.Key != null) pair.Key.interactable = pair.Value;
            modalControls.Clear();
        }
        private Button ActionButton(Transform parent, string name, string key, Rect rectangle, Action action, Sprite sprite)
        {
            var result = art.Button(parent, name, key, rectangle, action, sprite);
            var caption = result.GetComponentInChildren<Text>(); ApplyTypography(caption, Definition.actionFontSize);
            caption.alignment = TextAnchor.MiddleCenter;
            return result;
        }
        private Text Label(Transform parent, string name, Rect rectangle, int fontSize)
        {
            var text = art.Label(parent, name, rectangle, fontSize); text.text = "";
            ApplyTypography(text, fontSize); return text;
        }
        private void ApplyTypography(Text text, int size)
        {
            text.font = Definition.bodyFont != null ? Definition.bodyFont : controls.bodyFont != null ? controls.bodyFont : UITheme.BodyFont;
            text.fontSize = size; text.color = Definition.textColor; text.supportRichText = false;
            text.verticalOverflow = VerticalWrapMode.Truncate; text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.resizeTextForBestFit = true; text.resizeTextMinSize = Mathf.Max(12, size - 6); text.resizeTextMaxSize = size;
        }
        private Image Picture(Transform parent, string name, Rect rectangle, Sprite sprite, Color tint, bool sliced = false, bool preserve = false)
        {
            var rect = ManagementWidgets.Rect(parent, name, rectangle.position, rectangle.size);
            var image = rect.gameObject.AddComponent<Image>(); image.sprite = sprite; image.color = tint; image.raycastTarget = false;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple; image.preserveAspect = preserve;
            UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore); return image;
        }
        private RectTransform Pane(Transform parent, string name, Rect rectangle)
        {
            var rect = ManagementWidgets.Rect(parent, name, rectangle.position, rectangle.size);
            Shape(rect, name + " backing", new Rect(0, 0, rectangle.width, rectangle.height), Definition.backgroundColor, Definition.paneRadius);
            Shape(rect, name + " gold trim", new Rect(0, 0, rectangle.width, rectangle.height), Definition.goldColor, Definition.paneRadius, Definition.trimThickness);
            return rect;
        }
        private LoadingScreenRoundedGraphic Shape(Transform parent, string name, Rect rectangle, Color color, float radius, float outline = 0)
        {
            var rect = ManagementWidgets.Rect(parent, name, rectangle.position, rectangle.size);
            var graphic = rect.gameObject.AddComponent<LoadingScreenRoundedGraphic>(); graphic.color = color;
            graphic.radius = radius; graphic.outline = outline; graphic.raycastTarget = false;
            UIThemeElement.Mark(graphic.gameObject, UIThemeRole.Ignore); return graphic;
        }
        private Sprite Crop(Sprite source, Rect normalized, Vector4 border = default)
        {
            if (source == null) return null;
            string key = source.GetInstanceID() + "|" + normalized + "|" + border;
            if (cropped.TryGetValue(key, out var cached)) return cached;
            var original = source.rect;
            float x = Mathf.Clamp(normalized.x, 0, .999f), y = Mathf.Clamp(normalized.y, 0, .999f);
            var area = new Rect(original.x + original.width * x, original.y + original.height * y,
                original.width * Mathf.Clamp(normalized.width, .001f, 1 - x), original.height * Mathf.Clamp(normalized.height, .001f, 1 - y));
            var sprite = Sprite.Create(source.texture, area, new Vector2(.5f, .5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
            sprite.name = source.name + " save browser crop"; sprite.hideFlags = HideFlags.HideAndDontSave;
            cropped.Add(key, sprite); return sprite;
        }
        private void HideMenu(RectTransform menu)
        { if (menu != null && menu.gameObject.activeSelf) { underlyingMenus.Add(menu.gameObject); menu.gameObject.SetActive(false); } }
        private void RestoreUnderlyingMenus()
        { foreach (var menu in underlyingMenus) if (menu != null) menu.SetActive(true); underlyingMenus.Clear(); }
        private void Focus(Selectable target)
        { if (target != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(target.gameObject); }
        private void ReleasePreview()
        {
            if (preview != null) preview.texture = null;
            if (ownedPreview != null) { Destroy(ownedPreview); ownedPreview = null; }
        }
        private void RefreshPreviewCrop()
        {
            if (preview == null || preview.texture == null) return;
            float aspect = preview.rectTransform.rect.width / Mathf.Max(1, preview.rectTransform.rect.height);
            float source = (float)preview.texture.width / preview.texture.height;
            preview.uvRect = aspect > source ? new Rect(0, (1 - source / aspect) * .5f, 1, source / aspect)
                : new Rect((1 - aspect / source) * .5f, 0, aspect / source, 1);
        }
        public void RefreshLayout()
        {
            if (LayoutRoot == null || canvasRect == null) return;
            var size = Vector2.Max(Vector2.one, Definition.referenceSize);
            LayoutRoot.sizeDelta = size; LayoutRoot.anchoredPosition = Definition.position;
            LayoutRoot.localScale = Vector3.one * Mathf.Max(.01f, Mathf.Min(canvasRect.rect.width / size.x, canvasRect.rect.height / size.y) * Definition.scale);
            RefreshPreviewCrop();
        }
        private void LateUpdate()
        {
            RefreshLayout();
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == lastSelection) return;
            lastSelection = selected;
            if (confirmation != null || selected == null) return;
            foreach (var row in rows)
                if (row.Button.gameObject == selected)
                {
                    if (SelectedSlot?.Id != row.Slot.Id) SelectSlot(row.Slot.Id);
                    row.Button.GetComponent<RectTransform>().GetWorldCorners(corners);
                    float top = -content.InverseTransformPoint(corners[1]).y;
                    float bottom = -content.InverseTransformPoint(corners[0]).y;
                    float current = content.anchoredPosition.y, height = SlotsScroll.viewport.rect.height;
                    if (top < current) content.anchoredPosition = new Vector2(0, Mathf.Max(0, top));
                    else if (bottom > current + height) content.anchoredPosition = new Vector2(0, Mathf.Min(content.rect.height - height, bottom - height));
                    break;
                }
        }
        private void Finish()
        {
            gameObject.SetActive(false); if (active == this) active = null;
            closed?.Invoke(); Destroy(gameObject);
        }
        private void OnDestroy()
        {
            RestoreUnderlyingMenus(); ReleasePreview(); art?.Dispose();
            foreach (var sprite in cropped.Values) if (sprite != null) Destroy(sprite);
            cropped.Clear(); if (active == this) active = null;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => active = null;
    }
}
