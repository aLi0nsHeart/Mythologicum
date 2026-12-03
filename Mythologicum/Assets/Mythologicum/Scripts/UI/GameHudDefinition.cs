using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName = "Mythologicum/UI/Game HUD", fileName = "ArtDecoGameHud")]
    public sealed class GameHudDefinition : ScriptableObject
    {
        public static GameHudDefinition Current => Resources.Load<GameHudDefinition>("ArtDecoGameHud");
        public Font font;
        [Header("Art Deco frame artwork")]
        public Sprite leftFrame, rightFrame, leftCorner, rightCorner;
        public Sprite leftTabTop, leftTabMiddle, leftTabBottom, rightTabTop, rightTabMiddle, rightTabBottom;
        [Header("PictoIcon navigation")]
        public Sprite construction, management, encyclopedia, research, expeditions, mail, unreadMail, stop;
        public Sprite speed, undo, overlays, play, hold, previous, next;
        [Header("PictoIcon counters: thrill seekers, wonderlust, adventurers, children")]
        public Sprite money, thrillSeekers, wonderlust, adventurers, children, zookeepers, mercenaries, creatures;
        [Header("Geometry in canvas units")]
        public float topBarHeight = 48;
        public float metricsWidth = 1150;
        public Vector2 leftDockSize = new Vector2(414, 268);
        public Vector2 rightDockSize = new Vector2(350, 265);
        public Vector2 leftDockOffset, rightDockOffset;
        public Vector2 referenceScreen = new Vector2(1280, 720);
        [Header("Compact visitor group")]
        [Min(60)] public float visitorCounterWidth = 72;
        [Min(0)] public float visitorCounterGap = 2;
        [Min(0)] public float visitorGroupGap = 24;
        [Header("Construction choices")]
        [Min(140)] public float choicesHeight = 244;
        public Vector2 choiceMinimumSize = new Vector2(164, 60);
        [Min(0)] public float choiceGap = 6;
        [Min(12)] public int choiceFontSize = 18;
        [Header("Sliding controls and tooltips")]
        [Min(.05f)] public float slideSeconds = .22f;
        [Min(12)] public int tooltipFontSize = 18;
        [Min(0)] public float tooltipCornerRadius = 8;
        [Range(.5f, 2)] public float maximumScale = 1;
        [Min(16)] public int counterFontSize = 26;
        [Min(14)] public int labelFontSize = 22;
        [Min(.05f), Tooltip("Count live actors at this real-time interval, rather than scanning the park every frame.")]
        public float censusInterval = .25f;
        [Header("Colours")]
        public Color background = new Color(.07f, .025f, .025f, .99f);
        public Color gold = new Color(.88f, .72f, .38f, 1);
        public Color text = new Color(1, .95f, .80f, 1);
        public Color selected = new Color(.56f, .92f, .79f, 1);
        public Color disabled = new Color(.34f, .32f, .28f, 1);
        public Color alert = new Color(.85f, .19f, .12f, 1);
    }
}
