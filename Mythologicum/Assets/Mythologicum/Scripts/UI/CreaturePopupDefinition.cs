using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName = "Mythologicum/UI/Creature popup", fileName = "ArtDecoCreaturePopup")]
    public sealed class CreaturePopupDefinition : ScriptableObject
    {
        public static CreaturePopupDefinition Current => Resources.Load<CreaturePopupDefinition>("ArtDecoCreaturePopup");
        public Font font;
        public Sprite pattern, bluePattern, burgundyPattern, crest, leftBird, rightBird;
        [Tooltip("Opaque part of the plaque textures, excluding transparent padding.")]
        public Rect plaqueCrop = new Rect(.08f, .02f, .84f, .60f);
        public Rect leftBirdCrop = new Rect(.30078125f, 0, .697265625f, .674804688f);
        public Rect rightBirdCrop = new Rect(.001953125f, 0, .697265625f, .674804688f);
        public Vector2 referenceSize = new Vector2(450, 900);
        public Rect headerRect = new Rect(50, 20, 350, 52);
        public Rect crestRect = new Rect(145, -45, 160, 80);
        public Rect artworkRect = new Rect(90, 84, 270, 240);
        public Rect infoRect = new Rect(30, 350, 390, 184);
        public Rect actionsRect = new Rect(30, 538, 390, 284);
        [Header("People inspection sections")]
        public Rect visitorInfoRect = new Rect(30, 350, 390, 472);
        public Rect staffInfoRect = new Rect(30, 350, 390, 340);
        public Rect staffActionsRect = new Rect(30, 694, 390, 128);
        public Rect contentRect = new Rect(50, 350, 350, 520);
        [Tooltip("Space around the panel in canvas units.")]
        public Vector2 screenMargin = new Vector2(24, 24);
        [Range(.5f, 1)] public float screenHeightFraction = .94f;
        [Min(.1f)] public float maximumScale = 1.15f;
        [Min(.5f)] public float fontScale = 1;
        [Min(12)] public int titleFontSize = 32, bodyFontSize = 21, headingFontSize = 24, actionFontSize = 25;
        public Color teal = new Color(.40f, .62f, .62f, 1);
        public Color recess = new Color(.12f, .035f, .035f, 1);
        public Color gold = new Color(.88f, .70f, .34f, 1);
        public Color highlight = new Color(1, .9f, .58f, 1);
        public Color text = new Color(1, .94f, .79f, 1);
        public Color disabledText = new Color(.43f, .40f, .34f, 1);
        [Min(0)] public float cornerRadius = 28;
        [Min(1)] public float frameWidth = 6;
        [Min(.5f)] public float trim = 2;
    }
}
