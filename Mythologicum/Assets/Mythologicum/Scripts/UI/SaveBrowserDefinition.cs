using UnityEngine;

namespace Mythologicum
{
    [CreateAssetMenu(menuName = "Mythologicum/UI/Save browser", fileName = "ArtDecoSaveBrowser")]
    public sealed class SaveBrowserDefinition : ScriptableObject
    {
        private static SaveBrowserDefinition current;
        public static SaveBrowserDefinition Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<SaveBrowserDefinition>("ArtDecoSaveBrowser");
                if (current == null) { current = CreateInstance<SaveBrowserDefinition>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
        [Header("Options-style controls and window")]
        public OptionsMenuDefinition controls;
        public Vector2 referenceSize = new Vector2(1920, 1080);
        public Vector2 position;
        [Range(.5f, 1.5f)] public float scale = 1;
        public Sprite frame, header, crest, leftStatue, rightStatue;
        public Rect frameCrop = new Rect(.2089844f, 0, .5820313f, .7089844f);
        public Vector4 frameBorder = new Vector4(104, 32, 104, 72);
        public Rect headerCrop = new Rect(.01953125f, 0, .9628906f, .78125f);
        public Vector4 headerBorder = new Vector4(48, 4, 48, 48);
        public Rect crestCrop = new Rect(.015625f, 0, .96875f, .8359375f);
        public Rect statueCrop = new Rect(0, .4111328f, 1, .5888672f);
        public Rect frameRect = new Rect(170, 170, 1580, 830);
        public Rect bodyFillRect = new Rect(252, 194, 1416, 780);
        public Rect headerRect = new Rect(250, 174, 1420, 100);
        public Rect crestRect = new Rect(810, 42, 300, 129);
        public Rect leftStatueRect = new Rect(560, 32, 86, 239);
        public Rect rightStatueRect = new Rect(1274, 32, 86, 239);
        public Rect titleRect = new Rect(650, 191, 620, 62);
        [Header("List and selected park")]
        public Rect listPaneRect = new Rect(244, 266, 1046, 582);
        public Rect viewportRect = new Rect(260, 282, 980, 550);
        public Rect scrollbarRect = new Rect(1246, 282, 30, 550);
        public Rect detailRect = new Rect(1310, 266, 350, 582);
        public Rect previewRect = new Rect(16, 16, 318, 156);
        public Rect selectedNameRect = new Rect(16, 186, 318, 56);
        public Rect selectedKindRect = new Rect(16, 246, 318, 26);
        public Rect selectedStatsRect = new Rect(20, 292, 310, 226);
        public Rect backupButtonRect = new Rect(16, 530, 318, 36);
        public Rect nameLabelRect = new Rect(260, 860, 170, 42);
        public Rect nameInputRect = new Rect(440, 860, 800, 42);
        [Range(1, 5)] public int nameCaretWidth = 3;
        [Range(.1f, 4f)] public float nameCaretBlinkRate = .85f;
        public Rect feedbackRect = new Rect(360, 902, 1200, 30);
        public Rect primaryButtonRect = new Rect(460, 944, 330, 48);
        public Rect deleteButtonRect = new Rect(800, 944, 320, 48);
        public Rect backButtonRect = new Rect(1130, 944, 330, 48);
        public Rect confirmationRect = new Rect(520, 360, 880, 330);
        [Header("Save rows")]
        [Min(32)] public float rowHeight = 80;
        [Min(0)] public float rowGap = 12;
        [Min(0)] public float rowRadius = 40;
        public Sprite rowPattern, selectedRowPattern, parkIcon;
        public Rect rowCrop = new Rect(.01953125f, 0, .9628906f, .78125f);
        public Rect iconCrop = new Rect(0, 0, 1, 1);
        public Rect rowIconRect = new Rect(18, 22, 32, 36);
        public Rect rowNameRect = new Rect(64, 10, 326, 60);
        public Rect rowFundsRect = new Rect(416, 10, 150, 60);
        public Rect rowSizeRect = new Rect(586, 10, 150, 60);
        public Rect rowDateRect = new Rect(756, 10, 210, 60);
        [Header("Typography and colours")]
        public Font titleFont, bodyFont;
        [Min(12)] public int titleFontSize = 46;
        [Min(12)] public int rowFontSize = 26;
        [Min(12)] public int metadataFontSize = 20;
        [Min(12)] public int detailFontSize = 22;
        [Min(12)] public int actionFontSize = 26;
        public Color textColor = new Color(.97f, .94f, .86f, 1);
        public Color goldColor = new Color(.89f, .77f, .49f, 1);
        public Color backgroundColor = new Color(.105f, .055f, .05f, 1);
        public Color selectedColor = new Color(.4f, .7f, .65f, 1);
        [Min(0)] public float paneRadius = 22;
        [Min(0)] public float trimThickness = 2;
        [Range(0, 1)] public float darkening = .55f;
        [Header("Save preview")]
        [Range(128, 1024)] public int previewWidth = 512;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => current = null;
    }
}
