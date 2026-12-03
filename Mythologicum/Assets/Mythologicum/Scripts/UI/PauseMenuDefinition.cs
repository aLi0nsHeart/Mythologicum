using System;
using UnityEngine;

namespace Mythologicum
{
    public enum PauseMenuActionKind { Resume, SaveGame, LoadGame, Settings, DeveloperMode, QuitToMainMenu, QuitGame }

    [Serializable]
    public sealed class PauseMenuActionAppearance
    {
        public PauseMenuActionKind action;
        public string localizationId;
        [Tooltip("Position and size measured from the reference layout's top left.")]
        public Rect rectangle;
        [Min(12)] public int fontSize = 40;
    }

    [CreateAssetMenu(menuName = "Mythologicum/UI/Pause menu", fileName = "ArtDecoPauseMenu")]
    public sealed class PauseMenuDefinition : ScriptableObject
    {
        private static PauseMenuDefinition current;
        public static PauseMenuDefinition Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<PauseMenuDefinition>("ArtDecoPauseMenu");
                if (current == null)
                {
                    current = CreateInstance<PauseMenuDefinition>();
                    current.hideFlags = HideFlags.HideAndDontSave;
                }
                return current;
            }
        }
        [Tooltip("Shares the main menu's artwork, font, colours and proportional reference layout.")]
        public MainMenuDefinition appearance;
        public MainMenuDefinition Appearance => appearance != null ? appearance : MainMenuDefinition.Current;
        [Header("Actions, in keyboard navigation order")]
        public PauseMenuActionAppearance[] actions =
        {
            Action(PauseMenuActionKind.Resume, "ui.pause.resume", 279, 84, 52),
            Action(PauseMenuActionKind.SaveGame, "ui.pause.save_game", 387, 56),
            Action(PauseMenuActionKind.LoadGame, "ui.pause.load_game", 451, 56),
            Action(PauseMenuActionKind.Settings, "ui.menu.options", 515, 56),
            Action(PauseMenuActionKind.DeveloperMode, "ui.pause.developer_mode", 578, 56, 30),
            Action(PauseMenuActionKind.QuitToMainMenu, "ui.pause.quit_to_menu", 651, 58, 34),
            Action(PauseMenuActionKind.QuitGame, "ui.pause.quit_game", 725, 64)
        };
        [Header("Feedback")]
        public Rect messageRect = new Rect(765, 799, 390, 30);
        [Min(12)] public int messageFontSize = 20;
        [Header("Paused game background")]
        [Range(0, 12)] public float blurRadiusPixels = 6;
        [Range(0, 1)] public float darken = .2f;
        [Tooltip("Maximum height of the GPU screenshot. Lower values reduce memory use.")]
        [Range(256, 2160)] public int maxCaptureHeight = 900;

        private static PauseMenuActionAppearance Action(PauseMenuActionKind action, string id, float y, float height, int fontSize = 40)
            => new PauseMenuActionAppearance { action = action, localizationId = id,
                rectangle = new Rect(790, y, 340, height), fontSize = fontSize };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => current = null;
    }
}
