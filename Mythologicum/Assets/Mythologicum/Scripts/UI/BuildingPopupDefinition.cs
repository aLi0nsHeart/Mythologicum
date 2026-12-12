using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName="Mythologicum/UI/Building popup",fileName="ArtDecoBuildingPopup")]
    public sealed class BuildingPopupDefinition : ScriptableObject
    {
        public static BuildingPopupDefinition Current => Resources.Load<BuildingPopupDefinition>("ArtDecoBuildingPopup");
        public Font font;
        public Sprite pattern, headerPattern, crest;
        [Tooltip("Opaque rectangular portion of the burgundy texture, excluding its transparent padding and rounded artwork edges.")]
        public Rect headerPatternCrop = new Rect(.08f, .02f, .84f, .60f);
        public Rect statusBadgeRect = new Rect(12, 148, 136, 36);
        public Rect identityRect = new Rect(0, 0, 160, 250);
        public Rect emblemRect = new Rect(24, 16, 112, 112);
        public Rect optionsRect = new Rect(184, 0, 520, 270);
        public Color openStatusColor = new Color(.78f, 1, .68f, 1);
        public Color closedStatusColor = new Color(1, .65f, .5f, 1);
        public Vector2 referenceSize = new Vector2(800, 510);
        public Rect contentRect = new Rect(48, 92, 704, 270);
        public Rect headerRect = new Rect(100, 8, 600, 58);
        public Rect crestRect = new Rect(326, -43, 148, 64);
        public Rect closeRect = new Rect(270, 450, 260, 40);
        public Rect profitRect = new Rect(48, 374, 704, 54);
        [Range(.3f,1)] public float screenFraction = .82f;
        [Min(.5f)] public float maximumScale = 1.8f;
        [Header("Background blur")]
        [Min(0)] public float blurRadius = 6;
        [Range(0, 1)] public float backdropDarkening = .2f;
        [Min(128), Tooltip("Maximum live Gaussian intermediate height. The park still updates every rendered frame.")]
        public int maximumBackdropHeight = 720;
        [Min(.5f)] public float fontScale = 1;
        [Min(12)] public int titleFontSize = 32;
        [Min(12)] public int profitFontSize = 28;
        public Color teal = new Color(.4f,.62f,.62f,1);
        public Color recess = new Color(.12f,.035f,.035f,1);
        public Color gold = new Color(.89f,.73f,.39f,1);
        public Color text = new Color(1,.94f,.79f,1);
        [Min(0)] public float radius = 20;
        [Min(0)] public float trim = 2;
    }
}
