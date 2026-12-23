using System;
using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName = "Mythologicum/UI/Expedition map", fileName = "ArtDecoExpeditions")]
    public sealed class ExpeditionMapDefinition : ScriptableObject
    {
        public static ExpeditionMapDefinition Current => Resources.Load<ExpeditionMapDefinition>("ArtDecoExpeditions");
        public Font font;
        public Texture2D worldMap;
        public Sprite bluePattern, redPattern, crest, buttonPattern, selectedButtonPattern, teamIcon, locationIcon, sendIcon;
        public Sprite markerIcon;
        public Vector2 referenceSize = new Vector2(1920, 1120);
        [Range(.5f, 1)] public float screenFraction = .96f;
        public Rect frameRect = new Rect(52, 72, 1816, 1020);
        public Rect titleRect = new Rect(550, 68, 820, 100);
        public Rect mapRect = new Rect(100, 190, 1120, 640);
        [Tooltip("Fill the inside of the map frame with the complete image, including a small aspect-ratio adjustment.")]
        public bool stretchMapToFrame = true;
        [Min(0), Tooltip("Inset from the outside of the gold border, in reference-layout units.")]
        public float mapInset = 4;
        public Rect regionRect = new Rect(100, 850, 1120, 160);
        public Rect fundsRect = new Rect(1260, 190, 550, 60);
        public Rect teamsRect = new Rect(1260, 256, 550, 32);
        public Rect teamStripRect = new Rect(1260, 292, 550, 40);
        public Rect buyTeamRect = new Rect(1260, 344, 550, 48);
        public Rect buyRegionRect = new Rect(1260, 404, 550, 48);
        public Rect difficultyHeadingRect = new Rect(1260, 470, 550, 34);
        public Rect difficultyRect = new Rect(1260, 510, 550, 50);
        public Rect assignedRect = new Rect(1260, 578, 550, 48);
        public Rect previewRect = new Rect(1260, 646, 550, 162);
        public Rect requirementsRect = new Rect(1260, 824, 550, 48);
        public Rect sendRect = new Rect(1260, 890, 550, 64);
        public Rect progressRect = new Rect(1260, 980, 478, 20);
        public Rect closeRect = new Rect(790, 1040, 340, 44);
        [Header("Selected region and paged creature roster")]
        public Rect regionHeadingRect = new Rect(52,8,552,34);
        public Rect regionRosterHeadingRect = new Rect(612,8,132,34);
        public Rect regionRosterRect = new Rect(52,52,656,80);
        public Rect regionPermitRect = new Rect(790,12,310,32);
        public Rect regionMissionRect = new Rect(790,62,310,80);
        public Rect regionPreviousRect = new Rect(10,52,28,98);
        public Rect regionPageRect = new Rect(52,134,656,20);
        public Rect regionNextRect = new Rect(720,52,28,98);
        [Min(1)] public int regionRosterColumns=2, regionRosterRows=2;
        public Vector2 regionRosterGap = new Vector2(24,4);
        [Min(12)] public int regionRosterMinimumFontSize=20;
        [Min(0)] public float regionRosterIconSize=32, regionRosterIconGap=8;
        public Sprite regionRosterIcon;
        public Vector2 pinSize = new Vector2(44, 50);
        public int titleSize = 50, headingSize = 34, bodySize = 27, smallSize = 23;
        public Color gold = new Color(.89f,.73f,.39f,1), text = new Color(1,.94f,.79f,1);
        public Color recess = new Color(.09f,.025f,.025f,1), blue = new Color(.32f,.52f,.57f,1);
        public Color red = new Color(.6f,.25f,.2f,1), selected = new Color(1,.79f,.28f,1);
        public Color progressColor = new Color(.35f,.75f,.63f,1);
        public float blurRadius = 6, backdropDarkening = .2f;
        [HideInInspector] public float backdropRefreshSeconds = .2f; // Legacy serialized capture interval.
        [Tooltip("Normalized positions on this artwork (bottom-left origin). Visual anchors do not change saved region IDs or creature pools.")]
        public ExpeditionMapAnchor[] anchors;
        public Vector2 Position(ExpeditionRegion region)
        {
            if (anchors != null) foreach (var anchor in anchors) if (anchor.region == region.id) return anchor.position;
            return region.mapPosition;
        }
    }
    [Serializable] public sealed class ExpeditionMapAnchor { public string region; public Vector2 position; }
}
