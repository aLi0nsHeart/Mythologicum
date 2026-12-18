using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mythologicum;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Runs inside SceneTransitionNativeChecks, with its isolated application/save identity.</summary>
public static class ArtDecoSaveBrowserChecks
{
    public static int Checks { get; private set; }
    private static string Captures => Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "ArtDecoSaveBrowserValidation");
    private static SaveBrowserPresentation Browser => SaveBrowserPresentation.ActiveRoot.GetComponent<SaveBrowserPresentation>();
    private static readonly List<string> owned = new List<string>();
    private static void Check(bool value, string message)
    { Checks++; if (!value) throw new Exception(message); Debug.Log("SAVE BROWSER PASS: " + message); }
    private static void Cleanup()
    {
        if (SaveBrowserPresentation.IsOpen) { SaveBrowserPresentation.CloseActive(); SaveBrowserPresentation.CloseActive(); }
        foreach (string id in owned) ParkSaveStore.DeleteSlot(id);
        owned.Clear();
    }
    public static IEnumerator Run()
    {
        Checks = 0;
        Check(Application.persistentDataPath.Contains("SceneTransitionValidation"), "save browser uses an isolated validation save directory");
        var originalLanguage = Loc.Language;
        var canvas = SceneTransition.GameplayCanvas;
        var main = Object.FindFirstObjectByType<MainMenuPresentation>();
        var repository = new ParkSaveRepository(Application.persistentDataPath);
        bool startedEmpty = repository.ListSlots().Count == 0;
        string loaded = null, savedId = null, savedName = null; bool backup = false;
        try
        {
            for (int i = 0; i < 9; i++)
            {
                string id = ParkSaveStore.NewManualSlotId(); owned.Add(id);
                var data = new ParkSaveData { version = 1, width = 32 + i, depth = 48, cellSize = 2, balance = 12000 + i * 400,
                    parkName = i == 0 ? "The Grand Exhibition" : "Exhibition park " + (i + 1), savedAt = DateTime.UtcNow.AddMinutes(-i).ToString("O") };
                data.creatures.Add(new SavedActor { species = "Chupacabra" });
                data.creatures.Add(new SavedActor { species = "Goat" });
                data.creatures.Add(new SavedActor { species = "FishSchool" });
                repository.WriteManual(data, id);
                if (i == 0) { data.balance += 100; repository.WriteManual(data, id); }
            }
            var browser = SaveBrowserPresentation.Open(canvas, false, (slot, recover) => { loaded = slot.Id; backup = recover; }, null);
            yield return null;
            Check(browser.Definition.frame != null && browser.Definition.header != null && browser.Definition.controls == OptionsMenuDefinition.Current,
                "Unity imports the designer-editable frame and shared options controls");
            Check(!main.LayoutRoot.gameObject.activeSelf && browser.SlotButtons.Count >= 9, "the large list replaces the main-menu controls while open");
            Check(browser.SlotsScroll.content.rect.height > browser.SlotsScroll.viewport.rect.height, "large save collections use the dedicated list scrollbar");
            Check(browser.SelectSlot(owned[0]) && browser.SelectedSlot.CreatureCount == 1, "selection reads actual saved park metadata");
            Check(browser.PrimaryButton.interactable && browser.BackupButton.gameObject.activeSelf, "selected readable primary and backup expose distinct load actions");
            browser.PrimaryButton.onClick.Invoke(); Check(loaded == owned[0] && !backup, "the shared Load action loads the selected primary slot");
            browser.BackupButton.onClick.Invoke(); Check(loaded == owned[0] && backup, "Load backup explicitly requests the selected recovery file");
            var field = browser.GetComponentsInChildren<Text>(true).Single(text => text.name == "Selected park statistics");
            Check(field.text.Contains("32") && field.text.Contains("48") && field.text.Contains("12,100"), "the detail panel shows actual dimensions, funds and population");
            Check(field.alignment == TextAnchor.UpperCenter, "selected park details are horizontally centered");
            var row = browser.SlotButtons.First(button => button.name == "Save slot " + owned[0]);
            Check(row.GetComponent<Mask>().showMaskGraphic && row.GetComponent<LoadingScreenRoundedGraphic>().outline == 0
                && row.GetComponentInChildren<Image>().sprite.texture == browser.Definition.selectedRowPattern.texture,
                "selection uses a filled patterned capsule instead of an unrelated gold outline");
            Check(browser.PreviewImage.texture == null && !browser.GetComponentsInChildren<ScrollRect>(true).Any(scroll => scroll != browser.SlotsScroll),
                "old saves have a labelled preview fallback and the details are never a scrolling text field");
            Capture("Load-1920x1080", browser, 1920, 1080);
            Capture("Load-1280x720", browser, 1280, 720);
            Capture("Load-2560x1080", browser, 2560, 1080);
            Capture("Load-800x600", browser, 800, 600);
            EventSystem.current.SetSelectedGameObject(browser.SlotButtons.Last().gameObject); yield return null;
            Check(browser.SelectedSlot.Id == browser.SlotButtons.Last().name.Substring("Save slot ".Length)
                && browser.SlotsScroll.content.anchoredPosition.y > 0, "keyboard selection updates details and brings the focused slot into view");
            browser.SelectSlot(owned[0]);
            string path = SaveSlotPaths.Resolve(Application.persistentDataPath, owned[0]);
            byte[] before = File.ReadAllBytes(path);
            browser.DeleteButton.onClick.Invoke();
            Check(SaveBrowserPresentation.ConfirmationOpen && !browser.PrimaryButton.interactable && !browser.DeleteButton.interactable,
                "deletion opens an identifying modal and disables underlying keyboard actions");
            Capture("Delete-confirmation", browser, 1280, 720);
            SaveBrowserPresentation.CloseActive();
            Check(SaveBrowserPresentation.IsOpen && !SaveBrowserPresentation.ConfirmationOpen && File.ReadAllBytes(path).SequenceEqual(before),
                "Escape cancels deletion without closing the browser or changing a file");
            Check(browser.DeleteButton.interactable, "cancel restores the prior action states");
            browser.DeleteButton.onClick.Invoke(); ConfirmButton().onClick.Invoke();
            Check(!File.Exists(path) && !File.Exists(path + ".bak") && repository.Inspect(owned[1]).IsValid,
                "confirmed Delete removes only the chosen save and its backup");
            bool rejected = false; try { repository.Delete("../park-save"); } catch (ArgumentException) { rejected = true; }
            Check(rejected && repository.Inspect(owned[1]).IsValid, "deletion validates opaque slot IDs before accessing files");
            SaveBrowserPresentation.CloseActive(); yield return null;
            Check(main.LayoutRoot.gameObject.activeSelf, "Back restores the main menu");
            browser = SaveBrowserPresentation.Open(canvas, true, null, (id, name) => { savedId = id; savedName = name; });
            Check(browser.SelectedSlot == null && !browser.DeleteButton.interactable
                && !browser.GetComponentsInChildren<Button>(true).Any(button => button.name == "New save"),
                "Save mode starts with a new slot without the redundant top-left New save button");
            yield return CheckSlotPointerSelection(browser, owned[1], owned[2]);
            var nameLabel = browser.GetComponentsInChildren<Text>().Single(text => text.name == "Park save name label");
            Check(nameLabel.text == "Park Name" && nameLabel.alignment == TextAnchor.MiddleCenter,
                "the naming field has a centered Park Name label");
            yield return CheckNameEditing(browser);
            browser.NameInput.text = "ui.menu.new_game <b>my park</b>";
            Loc.SetLanguage(GameLanguage.GERMAN); yield return null;
            Check(browser.NameInput.text == "ui.menu.new_game <b>my park</b>" && !browser.NameInput.textComponent.supportRichText,
                "language refresh preserves literal player-entered save names");
            Loc.SetLanguage(originalLanguage);
            browser.PrimaryButton.onClick.Invoke();
            Check(SaveSlotPaths.IsManual(savedId) && savedName == browser.NameInput.text, "Create new save uses an opaque ID and the entered name");
            browser.SelectSlot(owned[1]); browser.PrimaryButton.onClick.Invoke();
            Check(savedId == owned[1], "selecting an existing save routes the primary action to that slot");
            var selectedButton = browser.SlotButtons.Single(button => button.name == "Save slot " + owned[1]);
            var repeatedClick = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(selectedButton.gameObject, repeatedClick, ExecuteEvents.pointerDownHandler);
            yield return null;
            ExecuteEvents.Execute(selectedButton.gameObject, repeatedClick, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(selectedButton.gameObject, repeatedClick, ExecuteEvents.pointerClickHandler);
            Check(browser.SelectedSlot == null && !browser.DeleteButton.interactable,
                "clicking the selected save clears overwrite selection for a new save");
            Capture("Save-new-1920x1080", browser, 1920, 1080);
            SaveBrowserPresentation.CloseActive();
            var damaged = ParkSaveStore.ReadSlot(owned[2]); repository.WriteManual(damaged, owned[2]);
            File.WriteAllText(SaveSlotPaths.Resolve(Application.persistentDataPath, owned[2]), "{ damaged");
            browser = SaveBrowserPresentation.Open(canvas, false, (slot, recover) => { loaded = slot.Id; backup = recover; }, null);
            browser.SelectSlot(owned[2]);
            Check(!browser.PrimaryButton.interactable && browser.BackupButton.gameObject.activeSelf && browser.BackupButton.interactable,
                "a damaged primary disables Load while retaining explicit backup recovery");
            Check(browser.SelectedSlot.Name == damaged.parkName && browser.SelectedSlot.Width == damaged.width,
                "recoverable saves show their backup's real metadata");
            browser.BackupButton.onClick.Invoke(); Check(loaded == owned[2] && backup, "backup-only selection remains loadable");
            Capture("Load-damaged-backup", browser, 1280, 720);
            File.WriteAllBytes(SaveSlotPreview.PathFor(Application.persistentDataPath, owned[1]), new byte[32]);
            browser.SelectSlot(owned[1]);
            Check(browser.PreviewImage.texture == null && repository.Read(owned[1]).width > 0,
                "an invalid optional preview cannot prevent reading the park JSON");
            if (startedEmpty)
            {
                foreach (string id in owned) repository.Delete(id);
                owned.Clear(); browser.Refresh();
                Check(browser.SelectedSlot == null && !browser.PrimaryButton.interactable && !browser.DeleteButton.interactable,
                    "removing the final slot leaves a safe, readable empty load screen");
                Capture("Load-empty", browser, 1280, 720);
                SaveBrowserPresentation.CloseActive();
                browser = SaveBrowserPresentation.Open(canvas, true, null, (id, name) => { });
                Check(browser.PrimaryButton.interactable && browser.NameInput != null && !browser.DeleteButton.interactable,
                    "a fresh park can create its first save without selecting an existing slot");
                Capture("Save-empty", browser, 1280, 720);
            }
        }
        finally { Loc.SetLanguage(originalLanguage); Cleanup(); }
        yield return null;
    }
    private static IEnumerator CheckSlotPointerSelection(SaveBrowserPresentation browser, string firstId, string nextId)
    {
        browser.ChooseNewSave(); yield return null;
        foreach (var id in new[] { firstId, nextId, firstId })
        {
            var button = browser.SlotButtons.Single(item => item.name == "Save slot " + id);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            // Mouse-down focuses a row. A held press lets LateUpdate select it
            // before mouse-up, which must not turn this first click into deselection.
            yield return null; yield return null;
            Check(browser.SelectedSlot?.Id == id, "pointer focus selects the pressed save before release");
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            yield return null;
            Check(browser.SelectedSlot?.Id == id && browser.DeleteButton.interactable
                && browser.NameInput.text == browser.SelectedSlot.Name,
                "switching saves keeps the clicked file, name and overwrite selection after mouse-up");
        }
        var selected = browser.SlotButtons.Single(item => item.name == "Save slot " + firstId);
        ExecuteEvents.Execute(selected.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
        yield return null;
        Check(browser.SelectedSlot?.Id == firstId, "keyboard submit keeps a focused save selected");
        browser.ChooseNewSave(); yield return null;
    }
    private static IEnumerator CheckNameEditing(SaveBrowserPresentation browser)
    {
        // Let the new modal and canvas scaler finish their first normal frame.
        yield return null; yield return null;
        browser.RefreshLayout(); Canvas.ForceUpdateCanvases();
        var field = browser.NameInput;
        var canvas = browser.GetComponentInParent<Canvas>();
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
            position = RectTransformUtility.WorldToScreenPoint(camera, field.transform.TransformPoint(((RectTransform)field.transform).rect.center)) };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
        var target = hits.First(hit => hit.module is GraphicRaycaster).gameObject;
        Check(target.GetComponentInParent<InputField>() == field,
            "the naming field receives real pointer input above its artwork (hit " + target.name
            + "; point " + pointer.position + "; screen " + Screen.width + "x" + Screen.height + ")");
        ExecuteEvents.Execute(field.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        field.ActivateInputField(); yield return null; yield return null;
        field.caretPosition = field.text.Length;
        string before = field.text;
        field.ProcessEvent(new Event { type = EventType.KeyDown, character = 'x', keyCode = KeyCode.X });
        Check(field.isFocused && field.text == before + "x", "focused naming accepts typing at the caret");
        field.caretPosition = field.text.Length;
        float oldTimeScale = Time.timeScale; Time.timeScale = 0;
        bool visible = false, hidden = false, checkedLayer = false;
        try
        {
            float until = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < until)
            {
                Canvas.ForceUpdateCanvases();
                var caret = field.textComponent.transform.parent.Find("Save name Input Caret");
                if (caret != null)
                {
                    var mesh = caret.GetComponent<CanvasRenderer>().GetMesh();
                    visible |= mesh != null && mesh.vertexCount > 0; hidden |= mesh == null || mesh.vertexCount == 0;
                    if (!checkedLayer)
                    {
                        Check(caret.parent.GetSiblingIndex() > field.transform.Find("Save name backing").GetSiblingIndex(),
                            "the caret's text area renders above the opaque name-field backing");
                        checkedLayer = true;
                    }
                }
                if (visible && hidden) break;
                yield return null;
            }
            Check(visible && hidden, "the caret visibly blinks with paused simulation time");
            Check(field.textComponent.transform.parent.GetComponent<RectMask2D>() != null,
                "long names and their caret stay inside the naming field");
        }
        finally { Time.timeScale = oldTimeScale; }
    }
    public static IEnumerator InPark(BuildModeController park)
    {
        var repository = new ParkSaveRepository(Application.persistentDataPath);
        try
        {
            GameSaveMenu.TogglePause(); yield return null;
            var pause = Object.FindFirstObjectByType<PauseMenuPresentation>();
            var frozen = pause.Backdrop.CapturedTexture;
            pause.ButtonFor(PauseMenuActionKind.SaveGame).onClick.Invoke(); yield return null;
            var browser = Browser;
            Check(GameSaveMenu.IsOpen && Time.timeScale == 0 && pause.Backdrop.CapturedTexture == frozen,
                "the save browser preserves the frozen park and pause state");
            Check(browser.PreviewImage.texture == frozen, "a new save previews the actual unblurred paused park");
            browser.NameInput.text = "Native save browser park";
            browser.PrimaryButton.onClick.Invoke(); yield return null;
            var slot = ParkSaveStore.ListSlots().Single(item => item.Name == "Native save browser park"); owned.Add(slot.Id);
            Check(slot.IsValid && browser.SelectedSlot.Id == slot.Id, "the real save action writes a park and selects its new slot");
            Check(browser.PreviewImage.texture != null && browser.PreviewImage.texture != frozen
                && browser.PreviewImage.texture.width == browser.Definition.previewWidth,
                "the selected saved park loads its bounded thumbnail from disk");
            park.ValidateSave(ParkSaveStore.ReadSlot(slot.Id));
            Capture("Save-park-preview", browser, 1920, 1080);
            browser.PrimaryButton.onClick.Invoke();
            Check(SaveBrowserPresentation.ConfirmationOpen, "the real overwrite callback uses the new identifying confirmation");
            SaveBrowserPresentation.CloseActive();
            Check(!repository.Inspect(slot.Id).HasBackup && SaveBrowserPresentation.IsOpen,
                "cancelled overwrite preserves the original slot without generating a backup");
            browser.PrimaryButton.onClick.Invoke(); ConfirmButton().onClick.Invoke(); yield return null;
            Check(repository.Inspect(slot.Id).BackupIsValid && File.Exists(SaveSlotPreview.PathFor(Application.persistentDataPath, slot.Id, true)),
                "confirmed overwrite retains both the previous park and its matching preview");
            browser.BackButton.onClick.Invoke(); yield return null;
            pause.ButtonFor(PauseMenuActionKind.LoadGame).onClick.Invoke(); yield return null;
            browser = Browser; browser.SelectSlot(slot.Id); browser.PrimaryButton.onClick.Invoke();
            Check(SaveBrowserPresentation.ConfirmationOpen && ParkSaveStore.Pending == null,
                "loading during play asks before discarding the active park");
            SaveBrowserPresentation.CloseActive();
            browser.DeleteButton.onClick.Invoke(); ConfirmButton().onClick.Invoke();
            Check(!File.Exists(SaveSlotPreview.PathFor(Application.persistentDataPath, slot.Id))
                && !File.Exists(SaveSlotPreview.PathFor(Application.persistentDataPath, slot.Id, true)),
                "confirmed Delete cleans the selected park's preview companions too");
            SaveBrowserPresentation.CloseActive(); yield return null;
            Check(GameSaveMenu.IsOpen && pause.LayoutRoot.gameObject.activeSelf && pause.Backdrop.CapturedTexture == frozen,
                "Back restores the pause controls above the same frozen park");
            GameSaveMenu.TogglePause();
            Check(!GameSaveMenu.IsOpen && Time.timeScale > 0, "closing the browser never prevents normal Resume");
        }
        finally { Cleanup(); if (GameSaveMenu.IsOpen) GameSaveMenu.TogglePause(); }
        yield return null;
    }
    private static Button ConfirmButton() => Browser.GetComponentsInChildren<Button>().Single(button => button.name == "Confirm save action");
    private static void Capture(string name, SaveBrowserPresentation browser, int width, int height)
    {
        Directory.CreateDirectory(Captures);
        var canvas = browser.GetComponentInParent<Canvas>(); var camera = Camera.main;
        var oldTarget = camera.targetTexture; var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera;
        float oldDistance = canvas.planeDistance; var oldActive = RenderTexture.active;
        var scaler = canvas.GetComponent<CanvasScaler>(); bool scalerEnabled = scaler != null && scaler.enabled;
        float oldScale = canvas.scaleFactor;
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32); target.Create(); Texture2D image = null;
        try
        {
            camera.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            if (scaler != null)
            {
                float x = width / Mathf.Max(1f, scaler.referenceResolution.x), y = height / Mathf.Max(1f, scaler.referenceResolution.y);
                float scale = scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand ? Mathf.Min(x, y)
                    : scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Shrink ? Mathf.Max(x, y)
                    : Mathf.Pow(2, Mathf.Lerp(Mathf.Log(x, 2), Mathf.Log(y, 2), scaler.matchWidthOrHeight));
                scaler.enabled = false; canvas.scaleFactor = scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize ? scale : oldScale;
            }
            Canvas.ForceUpdateCanvases(); browser.RefreshLayout(); UIThemeApplicator.ApplyAll(canvas); Canvas.ForceUpdateCanvases();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            Check(Mathf.Abs(browser.LayoutRoot.lossyScale.x - browser.LayoutRoot.lossyScale.y) < .001f, name + " scales the layout uniformly");
            foreach (var button in new[] { browser.PrimaryButton, browser.DeleteButton, browser.BackButton })
            {
                var corners = new Vector3[4]; ((RectTransform)button.transform).GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var point = RectTransformUtility.WorldToScreenPoint(camera, corner);
                    Check(point.x >= -.5f && point.x <= width + .5f && point.y >= -.5f && point.y <= height + .5f,
                        name + " retains the fixed bottom actions on screen");
                }
            }
            if (!SaveBrowserPresentation.ConfirmationOpen)
            {
                foreach (var control in new[] { browser.PrimaryButton, browser.DeleteButton, browser.BackButton })
                {
                    if (!control.interactable) continue;
                    var rect = (RectTransform)control.transform;
                    var point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
                    var hits = new List<RaycastResult>();
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                    var hit = hits.FirstOrDefault(value => value.module is GraphicRaycaster);
                    Check(hit.gameObject != null && hit.gameObject.GetComponentInParent<Selectable>() == control,
                        name + " allows real pointer input on " + control.name);
                }
                foreach (var text in browser.GetComponentsInChildren<Text>().Where(t => !t.transform.IsChildOf(browser.SlotsScroll.content)))
                    Check(text.font != null && text.preferredHeight <= text.rectTransform.rect.height + 4,
                        name + " retains fitting non-scrolling detail text: " + text.name);
            }
            RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            File.WriteAllBytes(Path.Combine(Captures, name + ".png"), image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera; canvas.planeDistance = oldDistance;
            if (scaler != null) scaler.enabled = scalerEnabled; canvas.scaleFactor = oldScale;
            RenderTexture.active = oldActive; if (image != null) Object.DestroyImmediate(image); target.Release(); Object.DestroyImmediate(target);
            Canvas.ForceUpdateCanvases(); browser.RefreshLayout();
        }
    }
}
