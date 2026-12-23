using System;
using UnityEngine;

namespace Mythologicum
{
    [CreateAssetMenu(menuName = "Mythologicum/UI/Map generation menu", fileName = "ArtDecoMapGeneration")]
    public sealed class MapGenerationMenuDefinition : ScriptableObject
    {
        private static MapGenerationMenuDefinition current;
        public static MapGenerationMenuDefinition Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<MapGenerationMenuDefinition>("ArtDecoMapGeneration");
                if (current == null) { current = CreateInstance<MapGenerationMenuDefinition>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
        [Header("Art Deco artwork")]
        public OptionsMenuDefinition controls;
        public Texture2D backgroundTexture;
        public Sprite panelPattern, buttonPattern, selectedButtonPattern, crest, leftStatue, rightStatue;
        public Rect buttonCrop = new Rect(.01953125f, 0, .9628906f, .78125f);
        public Rect crestCrop = new Rect(.015625f, 0, .96875f, .8359375f);
        public Rect statueCrop = new Rect(0, .4111328f, 1, .5888672f);
        [Header("Reference layout - rectangles measured from the top left")]
        public Vector2 referenceSize = new Vector2(1920, 1080);
        public Vector2 position;
        [Range(.5f, 1.5f)] public float scale = 1;
        public Rect frameRect = new Rect(95, 105, 1730, 900);
        public Rect crestRect = new Rect(810, 13, 300, 129);
        public Rect titleRect = new Rect(560, 83, 800, 112);
        public Rect leftStatueRect = new Rect(48, 302, 155, 380);
        public Rect rightStatueRect = new Rect(1717, 302, 155, 380);
        public Rect settingsRect = new Rect(205, 225, 815, 650);
        public Rect previewPaneRect = new Rect(1045, 225, 660, 650);
        public Rect previewHeadingRect = new Rect(1180, 239, 390, 60);
        public Rect previewRect = new Rect(1135, 322, 480, 480);
        public Rect previewSummaryRect = new Rect(1099, 817, 552, 48);
        public Rect cancelRect = new Rect(220, 920, 300, 64);
        public Rect createRect = new Rect(1380, 920, 320, 64);
        public Rect entranceHintRect = new Rect(584, 926, 700, 54);
        public Rect errorRect = new Rect(255, 883, 1400, 32);
        [Header("Controls - relative to the settings panel")]
        public Rect sizeHeadingRect = new Rect(50, 22, 700, 40);
        public Vector2 sizeButtonOrigin = new Vector2(50, 70);
        public Vector2 sizeButtonSize = new Vector2(230, 70);
        [Min(0)] public float buttonGap = 12;
        public Rect seedHeadingRect = new Rect(50, 154, 700, 40);
        public Rect seedInputRect = new Rect(50, 202, 460, 54);
        public Rect randomSeedRect = new Rect(534, 202, 230, 54);
        public Rect styleHeadingRect = new Rect(50, 274, 700, 40);
        public Vector2 styleButtonOrigin = new Vector2(50, 322);
        public Vector2 styleButtonSize = new Vector2(230, 60);
        public Rect advancedRect = new Rect(24, 410, 767, 238);
        public Rect advancedHeadingRect = new Rect(50, 388, 700, 44);
        public Rect reliefLabelRect = new Rect(50, 450, 240, 40);
        public Rect widthLabelRect = new Rect(50, 504, 240, 40);
        public Rect forestLabelRect = new Rect(50, 558, 240, 40);
        public Rect reliefSliderRect = new Rect(300, 448, 450, 44);
        public Rect widthSliderRect = new Rect(300, 502, 450, 44);
        public Rect forestSliderRect = new Rect(300, 556, 450, 44);
        public Rect pondLabelRect = new Rect(50,600,240,36);
        public Vector2 pondButtonOrigin = new Vector2(300,600);
        public Vector2 pondButtonSize = new Vector2(144,36);
        [Min(0)] public float pondButtonGap = 8;
        [Header("Typography")]
        public Font font;
        [Min(12)] public int titleFontSize = 56;
        [Min(12)] public int headingFontSize = 36;
        [Min(12)] public int buttonFontSize = 30;
        [Min(12)] public int sizeButtonFontSize = 24;
        [Min(12)] public int bodyFontSize = 28;
        [Min(12)] public int previewFontSize = 20;
        [Min(12)] public int feedbackFontSize = 24;
        [Min(0)] public float headingLineGap = 18;
        [Min(1)] public float headingLineThickness = 3;
        [Header("Colours and trim")]
        public Color backgroundColor = new Color(.035f, .11f, .115f, 1);
        public Color backgroundTint = new Color(.4f, .62f, .62f, 1);
        public Color frameTint = new Color(.42f, .64f, .64f, 1);
        public Color buttonTint = new Color(.43f, .59f, .63f, 1);
        public Color goldColor = new Color(.89f, .73f, .39f, 1);
        public Color goldHighlight = new Color(1, .9f, .63f, 1);
        public Color recessColor = new Color(.13f, .045f, .045f, 1);
        public Color textColor = new Color(1, .94f, .79f, 1);
        public Color selectedTextColor = Color.white;
        public Color disabledColor = new Color(.44f, .42f, .34f, 1);
        public Color errorColor = new Color(1, .6f, .36f, 1);
        [Min(0)] public float frameRadius = 70;
        [Min(0)] public float paneRadius = 28;
        [Min(0)] public float trimThickness = 3;
        [Min(0)] public float frameTrimThickness = 8;
        [Min(0)] public float buttonRadius = 25;
        [Min(0)] public float colourFadeSeconds = .12f;
        [Header("Presets and slider ranges - must satisfy MapGenerationOptions validation")]
        public MapTerrainPreset[] terrainPresets =
        {
            new MapTerrainPreset("Flat", "ui.new_game_setup.flat", 0, 28),
            new MapTerrainPreset("Rolling hills", "ui.new_game_setup.rolling_hills", 7, 28),
            new MapTerrainPreset("Rugged", "ui.new_game_setup.rugged", 14, 18)
        };
        public Vector2 reliefRange = new Vector2(0, 20);
        public Vector2 featureRange = new Vector2(12, 64);
        [Header("Live preview")]
        [Range(64, 512)] public int previewPixels = 192;
        [Min(0), Tooltip("Real seconds of settling after a control changes. Initial preview and Create are immediate.")]
        public float previewDebounceSeconds = .08f;
        public Color lowGroundColor = new Color(.31f, .47f, .24f, 1);
        public Color highGroundColor = new Color(.75f, .7f, .47f, 1);
        public Color soilColor = new Color(.46f, .37f, .24f, 1);
        public Color forestColor = new Color(.09f, .24f, .1f, 1);
        public Color rockColor = new Color(.47f, .48f, .46f, 1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => current = null;
    }
    [Serializable]
    public sealed class MapTerrainPreset
    {
        public string name, titleId;
        public float relief, featureSize;
        public MapTerrainPreset(string name, string titleId, float relief, float featureSize)
        { this.name = name; this.titleId = titleId; this.relief = relief; this.featureSize = featureSize; }
    }
}
