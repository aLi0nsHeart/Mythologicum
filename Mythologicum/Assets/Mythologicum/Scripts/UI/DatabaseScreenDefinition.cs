using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName = "Mythologicum/UI/Database screens", fileName = "ArtDecoDatabase")]
    public sealed class DatabaseScreenDefinition : ScriptableObject
    {
        public static DatabaseScreenDefinition Current => Resources.Load<DatabaseScreenDefinition>("ArtDecoDatabase");
        public Font font;
        public Sprite frame, header, goldBar, leftBird, rightBird, bluePattern, previous, next, progressPattern;
        public Texture2D banner;
        public Vector2 referenceSize = new Vector2(1000, 1020);
        public Rect navigationRect = new Rect(28, 124, 254, 836);
        public Rect contentRect = new Rect(330, 124, 630, 836);
        [Header("Frame alignment")]
        [Tooltip("Optical caption offset in reference pixels; positive Y moves the title down.")]
        public Vector2 titleOffset = new Vector2(0, 10);
        [Min(1)] public float ornamentWidth = 300;
        [Tooltip("How far the side ornament overlaps the panel's vertical trim.")]
        public float ornamentOverlap = 52;
        [Min(1)] public float footerHeight = 50;
        [Min(0)] public float footerOverlap = 40;
        [Range(.5f, 1)] public float screenFraction = .97f;
        [Min(.1f)] public float maximumScale = 1.1f;
        [Header("Background blur")]
        [Min(0)] public float blurRadius = 6;
        [Range(0, 1)] public float backdropDarkening = .2f;
        [HideInInspector] public float backdropRefreshSeconds = .2f; // Legacy serialized setting; blur now updates with the camera.
        [Min(16)] public int titleSize = 52, headingSize = 34, bodySize = 25, navigationSize = 25, smallSize = 21;
        public Color background = new Color(.075f, .025f, .025f, 1);
        public Color gold = new Color(.88f, .73f, .40f, 1);
        public Color text = new Color(1, .95f, .86f, 1);
        public Color selected = new Color(.55f, .08f, .05f, 1);
        public Color disabled = new Color(.45f, .41f, .33f, 1);
    }
}
