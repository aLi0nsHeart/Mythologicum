using System;
using UnityEngine;

namespace Mythologicum
{
    public enum MainMenuActionKind { Continue, LoadGame, NewGame, Settings, Quit, GrandExhibition, FreePlay, Tutorial, Back }

    [Serializable]
    public sealed class MainMenuActionAppearance
    {
        public MainMenuActionKind action;
        public string localizationId;
        [Tooltip("Position and size in the reference layout, measured from its top left.")]
        public Rect rectangle;
        [Min(12)] public int fontSize = 44;
    }

    /// <summary>Independent main-menu art and layout; changing it leaves the park's theme untouched.</summary>
    [CreateAssetMenu(menuName = "Mythologicum/UI/Main menu", fileName = "ArtDecoMainMenu")]
    public sealed class MainMenuDefinition : ScriptableObject
    {
        private static MainMenuDefinition current;
        public static MainMenuDefinition Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<MainMenuDefinition>("ArtDecoMainMenu");
                if (current == null)
                {
                    current = CreateInstance<MainMenuDefinition>();
                    current.hideFlags = HideFlags.HideAndDontSave;
                }
                return current;
            }
        }

        [Header("Reference layout")]
        public Vector2 referenceSize = new Vector2(1920, 1080);
        public Vector2 position;
        [Range(.5f, 1.5f)] public float scale = 1;
        [Header("Game title")]
        public string titleId = "ui.menu.title";
        public Rect titleRect = new Rect(440, 16, 1040, 124);
        public Font titleFont;
        [Min(12)] public int titleFontSize = 112;
        [Header("Menu placement beneath the title")]
        public Vector2 panelOffset = new Vector2(0, -64);
        [Range(.5f, 1.5f)] public float panelScale = .9f;
        [Header("Frame")]
        public Sprite artwork;
        public Rect artworkRect = new Rect(286, 56, 1024, 1024);
        public Color artworkTint = Color.white;
        [Header("Text")]
        public Font font;
        public Color textColor = new Color(.89f, .77f, .49f, 1);
        public Color highlightedColor = new Color(1, .95f, .79f, 1);
        public Color pressedColor = new Color(.76f, .59f, .29f, 1);
        public Color disabledColor = new Color(.43f, .40f, .31f, 1);
        [Min(0)] public float colourFadeSeconds = .12f;
        [Header("Actions, in keyboard navigation order")]
        public MainMenuActionAppearance[] actions =
        {
            Action(MainMenuActionKind.Continue, "ui.menu.continue", 276, 92, 52),
            Action(MainMenuActionKind.LoadGame, "ui.menu.load_game", 401, 74),
            Action(MainMenuActionKind.NewGame, "ui.menu.new_game", 481, 74),
            Action(MainMenuActionKind.Settings, "ui.menu.options", 599, 74),
            Action(MainMenuActionKind.Quit, "ui.menu.exit", 725, 74)
        };
        [Header("New-game modes")]
        public Rect modeHeadingRect = new Rect(790, 276, 340, 92);
        [Min(12)] public int modeHeadingFontSize = 48;
        public MainMenuActionAppearance[] modeActions =
        {
            Action(MainMenuActionKind.GrandExhibition, "ui.menu.mode.grand_exhibition", 396, 92, 34),
            Action(MainMenuActionKind.FreePlay, "ui.menu.mode.free_play", 510, 74),
            Action(MainMenuActionKind.Tutorial, "ui.menu.mode.tutorial", 600, 92, 34),
            Action(MainMenuActionKind.Back, "ui.settings.back", 725, 74)
        };
        [Header("Separators")]
        public Sprite separator;
        public Color separatorTint = new Color(.7f, .59f, .37f, 1);
        public Rect[] separators = { new Rect(791, 370, 340, 3), new Rect(791, 715, 340, 3) };
        [Header("Feedback")]
        public Rect messageRect = new Rect(765, 850, 390, 52);
        [Min(12)] public int messageFontSize = 20;
        [Header("Background slideshow")]
        public MainMenuBackgroundAppearance background = new MainMenuBackgroundAppearance();

        private static MainMenuActionAppearance Action(MainMenuActionKind action, string id, float y, float height, int fontSize = 44)
            => new MainMenuActionAppearance { action = action, localizationId = id, rectangle = new Rect(790, y, 340, height), fontSize = fontSize };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => current = null;
    }
}
