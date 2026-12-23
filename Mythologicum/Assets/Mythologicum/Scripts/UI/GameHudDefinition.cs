using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName = "Mythologicum/UI/Game HUD", fileName = "ArtDecoGameHud")]
    public sealed class GameHudDefinition : ScriptableObject
    {
        public static GameHudDefinition Current => Resources.Load<GameHudDefinition>("ArtDecoGameHud");
        public Font font;
        [Tooltip("Shared portrait palette, burgundy buttons and teal panel styling.")] public ExhibitionSkinDefinition skin;
        [Header("Legacy frame artwork (references retained)")]
        public Sprite leftFrame, rightFrame;
        [Header("Top-bar ornaments")] public Sprite leftCorner, rightCorner;
        public Sprite leftTabTop, leftTabMiddle, leftTabBottom, rightTabTop, rightTabMiddle, rightTabBottom;
        [Header("PictoIcon navigation")]
        public Sprite construction, management, encyclopedia, research, expeditions, mail, unreadMail, stop;
        public Sprite speed, undo, overlays, play, hold, previous, next;
        [Header("PictoIcon counters: thrill seekers, wonderlust, adventurers, children")]
        public Sprite money, thrillSeekers, wonderlust, adventurers, children, zookeepers, mercenaries, creatures;
        [Header("Geometry in canvas units")]
        public float topBarHeight = 48;
        public float metricsWidth = 1065;
        [Min(32)] public float weatherCounterWidth = 48;
        public Vector2 leftDockSize = new Vector2(396, 268);
        public Vector2 rightDockSize = new Vector2(350, 265);
        public Vector2 leftDockOffset, rightDockOffset;
        public Vector2 referenceScreen = new Vector2(1280, 720);
        [Header("Attached buttons and top-bar decoration")]
        [Tooltip("Left sidebar meets the construction recess at this X coordinate inside the dock.")]
        public float leftActionRailX = 342;
        [Min(0)] public float topOrnamentGap = 8;
        public Vector2 pauseButtonSize = new Vector2(54, 50);
        [Tooltip("Offset from the top bar's bottom-right corner. Negative Y moves the pause tab down.")]
        public Vector2 pauseButtonOffset;
        [Header("Compact visitor group")]
        [Min(60)] public float visitorCounterWidth = 72;
        [Min(0)] public float visitorCounterGap = 2;
        [Min(0)] public float visitorGroupGap = 24;
        [Header("Construction dock decoration")]
        public Sprite constructionFrame;
        [Tooltip("Normalized crop removes the frame texture's transparent margins.")]
        public Rect constructionFrameCrop = new Rect(.33984375f, .123046875f, .64453125f, .82421875f);
        public Vector4 constructionFrameBorder = new Vector4(140, 90, 180, 145);
        [Min(.1f)] public float constructionFrameArtworkScale = 3;
        public Vector2 constructionFrameOverhang = new Vector2(26, 38);
        [Header("Construction choices")]
        [Min(104)] public float choicesHeight = 124;
        [Min(0)] public float choiceGap = 4;
        [Min(12)] public float choicePageArrowWidth = 20;
        [Min(0)] public float choicePanelPadding = 4, choicePageArrowGap = 4, choiceDockGap = 6;
        [Min(10)] public int choiceFontSize = 12;
        [Min(20)] public float choiceCaptionHeight = 24;
        [Min(0)] public float choiceIconPadding = 4;
        [Header("Square construction categories")]
        [Min(1)] public int categoryColumns = 4;
        [Min(32), Tooltip("Shared square size for category buttons and construction item buttons.")] public float categorySide = 72;
        [Min(0)] public float categoryGap = 8;
        [Min(0)] public float categoryIconPadding = 12;
        [Header("Placement instructions")]
        public Vector2 placementHintSize = new Vector2(1100, 56);
        [Min(0)] public float placementHintBottom = 8;
        [Min(0)] public float placementHintDockGap = 12;
        public Vector2 placementHintPadding = new Vector2(13, 7);
        [Header("Sliding controls and tooltips")]
        [Min(.05f)] public float slideSeconds = .22f;
        [Min(12)] public int tooltipFontSize = 18;
        [Min(0)] public float tooltipCornerRadius = 8;
        [Range(.5f, 2)] public float maximumScale = 1;
        [Min(16)] public int counterFontSize = 26;
        [Min(14)] public int labelFontSize = 22;
        [Min(.05f), Tooltip("Count live actors at this real-time interval, rather than scanning the park every frame.")]
        public float censusInterval = .25f;
        [Header("Legacy palette (use the shared Skin palette)")]
        public Color background = new Color(.07f, .025f, .025f, .99f);
        public Color gold = new Color(.88f, .72f, .38f, 1);
        public Color text = new Color(1, .95f, .80f, 1);
        public Color selected = new Color(.56f, .92f, .79f, 1);
        public Color disabled = new Color(.34f, .32f, .28f, 1);
        [Header("Unread notification badge")] public Color alert = new Color(.85f, .19f, .12f, 1);
    }
}
