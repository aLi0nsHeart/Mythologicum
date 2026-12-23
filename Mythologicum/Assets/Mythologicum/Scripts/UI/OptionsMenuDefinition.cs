using UnityEngine;

namespace Mythologicum
{
    /// <summary>Art Deco options artwork, typography and native-image safe crops.</summary>
    [CreateAssetMenu(menuName = "Mythologicum/UI/Options menu", fileName = "ArtDecoOptions")]
    public sealed class OptionsMenuDefinition : ScriptableObject
    {
        private static OptionsMenuDefinition current;
        public static OptionsMenuDefinition Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<OptionsMenuDefinition>("ArtDecoOptions");
                if (current == null)
                {
                    current = CreateInstance<OptionsMenuDefinition>();
                    current.hideFlags = HideFlags.HideAndDontSave;
                }
                return current;
            }
        }

        [Header("Reference layout")]
        public Vector2 referenceSize = new Vector2(1920, 1080);
        public Vector2 position;
        [Range(.5f, 1.5f)] public float scale = 1;
        public Sprite frame, header;
        public Rect frameRect = new Rect(-63, -134, 2048, 1024);
        public Rect headerRect = new Rect(448, 162, 1024, 128);
        public Rect bodyRect = new Rect(466, 290, 989, 594);
        public Rect titleRect = new Rect(650, 202, 620, 64);
        [Header("Stacked options layout")]
        [Tooltip("Visible list rectangle, relative to the body rectangle's top left.")]
        public Rect viewportRect = new Rect(34, 24, 900, 520);
        public Rect scrollbarRect = new Rect(958, 4, 30, 586);
        [Min(100)] public float contentWidth = 900;
        [Min(20)] public float sectionHeadingHeight = 48;
        [Min(12)] public int sectionHeadingFontSize = 36;
        [Min(40)] public float rowHeight = 52;
        [Min(0)] public float sectionGap = 16;
        [Header("Section divider lines")]
        [Min(0)] public float sectionHeadingInset = 30;
        [Min(0)] public float sectionDividerGap = 18;
        [Min(1)] public float sectionDividerThickness = 3;
        [Range(.2f,.9f)] public float sectionHeadingMaximumWidth = .65f;
        [Header("Aligned option controls")]
        public Rect labelRectInRow = new Rect(30, 8, 390, 36);
        public Rect sliderRectInRow = new Rect(444, 0, 410, 52);
        public Rect dropdownRectInRow = new Rect(444, 3, 410, 46);
        [Tooltip("Cancel, Reset defaults and Apply, in that order. Reference-layout coordinates.")]
        public Rect[] actionRects =
        {
            new Rect(526, 891, 260, 40), new Rect(790, 891, 340, 40), new Rect(1136, 891, 262, 40)
        };
        public Rect feedbackRect = new Rect(506, 844, 900, 32);
        [Min(12)] public int feedbackFontSize = 16;
        [Header("Typography and colours")]
        public Font titleFont, bodyFont;
        [Min(12)] public int bodyFontSize = 22;
        [Min(12)] public int titleFontSize = 48;
        public Color textColor = new Color(.97f, .94f, .86f, 1);
        public Color goldColor = new Color(.89f, .77f, .49f, 1);
        public Color backgroundColor = new Color(.105f, .055f, .05f, 1);
        public Color highlightedColor = new Color(1, .95f, .79f, 1);
        public Color pressedColor = new Color(.76f, .59f, .29f, 1);
        public Color disabledColor = new Color(.43f, .40f, .31f, 1);
        [Range(0, 1)] public float darkening = .55f;
        [Min(0)] public float colourFadeSeconds = .12f;
        [Header("Bottom action artwork")]
        public Sprite tabLeft, tabMiddle, tabRight;
        public Sprite tabLeftSelected, tabMiddleSelected, tabRightSelected;
        [Tooltip("Normalized crops remove empty padding from the source PNGs without editing their artwork.")]
        public Rect tabLeftCrop = new Rect(0, .328125f, .511719f, .671875f);
        public Rect tabMiddleCrop = new Rect(.160156f, .328125f, .677734f, .671875f);
        public Rect tabRightCrop = new Rect(.488281f, .328125f, .511719f, .671875f);
        public Vector4 tabBorder = new Vector4(78, 2, 78, 2);
        public Sprite actionButton;
        [Header("Sliders")]
        public Sprite sliderFrame, sliderTrack, sliderFill, sliderHandle;
        public Rect sliderFrameCrop = new Rect(.2421875f, .0625f, .7578125f, .875f);
        public Rect sliderTrackCrop = new Rect(.1953125f, .1875f, .609375f, .625f);
        public Rect sliderFillCrop = new Rect(.1953125f, .15625f, .609375f, .65625f);
        public Rect sliderHandleCrop = new Rect(.203125f, .203125f, .59375f, .609375f);
        [Tooltip("Track position as a fraction of the full slider rectangle, bottom-left origin.")]
        public Rect sliderTrackArea = new Rect(.1572165f, .3392857f, .7938144f, .3214286f);
        [Min(12)] public float sliderHandleSize = 34;
        [Header("Dropdowns")]
        public Sprite dropdownFrame, dropdownOpen, checkmark;
        public Rect dropdownCrop = new Rect(.207031f, .28125f, .585938f, .71875f);
        public Rect dropdownOpenCrop = new Rect(.207031f, .207031f, .585938f, .585938f);
        [Min(18)] public float dropdownRowHeight = 28;
        [Min(12)] public int dropdownFontSize = 20;
        [Header("Gold scrollbar")]
        public Sprite scrollRail, scrollThumb;
        public Rect scrollRailCrop = new Rect(.0625f, 0, .9375f, 1);
        public Rect scrollThumbCrop = new Rect(0, .015625f, 1, .96875f);
        public Vector4 scrollRailBorder = new Vector4(2, 34, 2, 34);
        public Vector4 scrollThumbBorder = new Vector4(6, 7, 6, 7);
        [Tooltip("Left, bottom, right and top space between the rail and its sliding handle.")]
        public Vector4 scrollTrackInsets = new Vector4(7, 34, 7, 34);
        [Min(16)] public float scrollButtonHeight = 32;
        [Min(1)] public float scrollSensitivity = 42;
        [Min(1)] public float scrollButtonStep = 86;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => current = null;
    }
}
