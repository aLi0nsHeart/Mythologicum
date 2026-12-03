using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Runtime menu wiring leaves authored scenes intact.</summary>
    public sealed class GameSaveMenu : MonoBehaviour
    {
        private static GameSaveMenu instance;
        public static bool IsOpen => instance != null && instance.overlay != null && instance.overlay.activeSelf;
        public static void TogglePause() { if(!SceneTransition.IsLoading)instance?.Toggle(); }
        private BuildModeController park;
        private GameObject overlay;
        private PauseMenuPresentation pausePresentation;
        private GameObject confirmation;
        private Text message;
        private float previousScale = 1f;
#if UNITY_EDITOR
        private Button developerModeButton;
#endif
        public static void Attach(BuildModeController controller)
        {
            if (instance != null) return;
            instance = controller.gameObject.AddComponent<GameSaveMenu>(); instance.park = controller; instance.CreatePause();
            if (ParkSaveStore.Pending == null) ParkSaveStore.BeginNewPark();
            ParkAutosave.Attach(controller);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            instance = null; ParkSaveStore.Pending = null; ParkSaveStore.LoadError = null; Time.timeScale = 1f;
            SceneManager.sceneLoaded -= OnSceneLoaded; SceneManager.sceneLoaded += OnSceneLoaded;
        }
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "MainMenuScene") return;
            if(!SceneTransition.IsLoading)Time.timeScale = 1f;
            var canvas = SceneTransition.GameplayCanvas; if (canvas == null) return;
            var component = canvas.gameObject.AddComponent<GameSaveMenu>(); instance = component;
            var navigation = FindFirstObjectByType<SceneNavigation>();
            if(navigation==null)navigation=canvas.gameObject.AddComponent<SceneNavigation>();
            var menu=MainMenuPresentation.Create(canvas,navigation,component.Load,component.ContinueLatest);
            component.message = menu.Message;
            component.message.text = ParkSaveStore.LoadError ?? ""; ParkSaveStore.LoadError = null;
        }
        private void CreatePause()
        {
            var canvas = SceneTransition.GameplayCanvas;
            // The bottom toolbar now owns Pause; hide the older authored navigation button.
            foreach (var button in canvas.GetComponentsInChildren<Button>(true))
                for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                    if (button.onClick.GetPersistentMethodName(i) == "MainMenu")
                    {
                        button.gameObject.SetActive(false);
                        break;
                    }
            pausePresentation = PauseMenuPresentation.Create(canvas, ExecutePauseAction,
                () => SceneTransition.IsLoading || SettingsPresentation.IsOpen || SaveBrowserPresentation.IsOpen || confirmation != null);
            overlay = pausePresentation.OverlayRoot;
            message = pausePresentation.Message;
#if UNITY_EDITOR
            developerModeButton = pausePresentation.ButtonFor(PauseMenuActionKind.DeveloperMode);
            DeveloperMode.Changed += RefreshDeveloperMode;
            RefreshDeveloperMode(DeveloperMode.Enabled);
#endif
            UIThemeApplicator.ApplyAll(canvas);
        }

        private void ExecutePauseAction(PauseMenuActionKind action)
        {
            switch (action)
            {
                case PauseMenuActionKind.Resume: Toggle(); break;
                case PauseMenuActionKind.SaveGame: Save(); break;
                case PauseMenuActionKind.LoadGame: Load(); break;
                case PauseMenuActionKind.Settings: SettingsPresentation.Open(SceneTransition.GameplayCanvas); break;
#if UNITY_EDITOR
                case PauseMenuActionKind.DeveloperMode: DeveloperMode.Toggle(); break;
#endif
                case PauseMenuActionKind.QuitToMainMenu:
                    Confirm("ui.pause.return_confirmation", () => Navigate("MainMenuScene")); break;
                case PauseMenuActionKind.QuitGame:
                    Confirm("ui.pause.quit_confirmation", () => { Time.timeScale = 1f; FindFirstObjectByType<SceneNavigation>().QuitGame(); }); break;
            }
        }
#if UNITY_EDITOR
        private void RefreshDeveloperMode(bool enabled)
        {
            pausePresentation?.RefreshCaptions();
        }
#endif
        private void Update()
        {
            if (SceneTransition.IsLoading || GameInput.BlocksGameplayInput) return;
            if (Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame
                || (!SaveBrowserPresentation.EditingName && GameInput.Pressed(GameplayAction.Pause))))
            {
                if(SettingsPresentation.IsOpen){SettingsPresentation.CloseActive();return;}
                if (confirmation != null) { CloseConfirmation(); return; }
                if (SaveBrowserPresentation.IsOpen) { SaveBrowserPresentation.CloseActive(); return; }
                if(park==null)return;
                if (!IsOpen && park.CloseManagementWindow()) return;
                Toggle();
            }
        }
        private void Toggle()
        {
            if(SettingsPresentation.IsOpen){SettingsPresentation.CloseActive();return;}
            if (confirmation != null) { CloseConfirmation(); return; }
            if (SaveBrowserPresentation.IsOpen) { SaveBrowserPresentation.CloseActive(); return; }
            if (overlay == null) return;
            if (IsOpen) { pausePresentation.Close(); Time.timeScale = previousScale; }
            else
            {
                previousScale = SceneTransition.IsLoading && Time.timeScale <= 0 ? SimulationSpeed.SelectedSpeed : Time.timeScale;
                Time.timeScale = 0f;
                pausePresentation.Open(Camera.main);
            }
        }
        private void Save()
        {
            if(SceneTransition.IsLoading)return;
            OpenBrowser(true);
        }
        private void Write()
        {
            try { ParkSaveStore.Write(park.CapturePark()); Loc.Set(message, "ui.save.saved"); }
            catch (Exception error) { Loc.Set(message, "ui.save.save_failed", error.Message); Debug.LogException(error); }
        }
        private void Load()
        {
            if(SettingsPresentation.IsOpen||SceneTransition.IsLoading)return;
            if (!ParkSaveStore.Exists) { Loc.Set(message, "ui.save.no_saved_game"); return; }
            OpenBrowser(false);
        }
        private void ContinueLatest()
        {
            if (SettingsPresentation.IsOpen || SceneTransition.IsLoading) return;
            try
            {
                foreach (var slot in ParkSaveStore.ListSlots())
                    if (slot.IsValid) { LoadSlot(slot, false); return; }
                Loc.Set(message, "ui.save.no_saved_game");
            }
            catch (Exception error)
            {
                Loc.Set(message, "ui.save.folder_unavailable");
                Debug.LogWarning("Cannot continue saved park: " + error.Message);
            }
        }
        private void OpenBrowser(bool saving)
        {
            var canvas = SceneTransition.GameplayCanvas;
            SaveBrowserPresentation.Open(canvas, saving, LoadSlot, SaveSlot);
        }
        private void SaveSlot(string id, string name)
        {
            if (park == null || SceneTransition.IsLoading || !park.IsReady) return;
            Action write = () =>
            {
                try
                {
                    ParkSaveData data = park.CapturePark(); park.ValidateSave(data);
                    ParkSaveStore.WriteSlot(data, id, name);
                    SaveSlotPreview.Write(Application.persistentDataPath, id, pausePresentation?.Backdrop?.CapturedTexture,
                        SaveBrowserDefinition.Current.previewWidth);
                    park.GetComponent<ParkAutosave>()?.ResetSchedule();
                    SaveBrowserPresentation.ShowFeedback("ui.save.saved_named", ParkSaveStore.CleanName(name));
                    SaveBrowserPresentation.SelectActiveSlot(id);
                    Loc.Set(message, "ui.save.saved");
                }
                catch (Exception error)
                {
                    SaveBrowserPresentation.ShowFeedback("ui.save.failed_preserved");
                    Debug.LogException(error);
                }
            };
            SaveSlotInfo existing = null;
            try { foreach (SaveSlotInfo slot in ParkSaveStore.ListSlots()) if (slot.Id == id) { existing = slot; break; } }
            catch (Exception error)
            {
                SaveBrowserPresentation.ShowFeedback("ui.save.folder_unavailable");
                Debug.LogWarning("Cannot inspect save slots: " + error.Message);
                return;
            }
            if (existing != null) Confirm("ui.save.overwrite_confirmation", () => write(), existing.Name);
            else write();
        }
        private void LoadSlot(SaveSlotInfo slot, bool backup)
        {
            if(SceneTransition.IsLoading)return;
            Action read = () =>
            {
                if(SceneTransition.IsLoading)return;
                try
                {
                    ParkSaveData data = ParkSaveStore.ReadSlot(slot.Id, backup);
                    if (park != null) park.ValidateSave(data);
                    ParkSaveStore.AdoptParkName(data);
                    ParkSaveStore.Pending = data;
                    SaveBrowserPresentation.CloseActive(); Navigate("GameScene");
                }
                catch (Exception error)
                {
                    if (SaveBrowserPresentation.IsOpen) SaveBrowserPresentation.ShowFeedback("ui.save.load_failed_recovery");
                    else if (message != null) Loc.Set(message, "ui.save.load_failed_recovery");
                    Debug.LogWarning("Load failed: " + error.Message);
                }
            };
            if (park != null) Confirm("ui.save.load_confirmation", () => read());
            else read();
        }
        private void Read()
        {
            if(SceneTransition.IsLoading)return;
            try
            {
                var data = ParkSaveStore.Read(); if (park != null) park.ValidateSave(data);
                ParkSaveStore.AdoptParkName(data);
                ParkSaveStore.Pending = data; Navigate("GameScene");
            }
            catch (Exception error) { Loc.Set(message, "ui.save.load_failed", error.Message); Debug.LogException(error); }
        }
        private void Navigate(string scene) { SceneTransition.Load(scene); }
        private void Confirm(string question, UnityEngine.Events.UnityAction action, params object[] arguments)
        {
            CloseConfirmation();
            if (SaveBrowserPresentation.ConfirmActive(question, action, arguments)) return;
            var host = SaveBrowserPresentation.ActiveRoot ?? (overlay != null ? overlay.transform : transform);
            confirmation = ConfirmationDialog.Create(host, "Confirm action", question,
                () => { CloseConfirmation(); action?.Invoke(); }, CloseConfirmation, arguments: arguments).gameObject;
        }

        private void CloseConfirmation()
        {
            if (confirmation == null) return;
            var previous = confirmation.GetComponent<ConfirmationDialog>()?.PreviousSelection;
            confirmation.SetActive(false); Destroy(confirmation); confirmation = null;
            if (previous != null && previous.activeInHierarchy && UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(previous);
        }
        public static void ShowMessage(string value)
        {
            if (instance == null) return;
            if (!IsOpen && instance.park != null) instance.Toggle();
            if (instance.message != null) instance.message.text = Loc.Resolve(value);
        }
        private void OnDestroy()
        {
#if UNITY_EDITOR
            DeveloperMode.Changed -= RefreshDeveloperMode;
#endif
            if (instance == this) { instance = null; if(!SceneTransition.IsLoading)Time.timeScale = 1f; }
        }
    }
}
