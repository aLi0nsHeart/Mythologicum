using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName = "Mythologicum/UI/Enclosure popup", fileName = "ArtDecoEnclosurePopup")]
    public sealed class EnclosurePopupDefinition : ScriptableObject
    {
        public static EnclosurePopupDefinition Current => Resources.Load<EnclosurePopupDefinition>("ArtDecoEnclosurePopup");
        [Tooltip("Shared exhibition frame. Duplicate the referenced style to give enclosures independent frame dimensions or artwork.")]
        public BuildingPopupDefinition frame;
        [Min(0)] public float columnGap = 16, cardPadding = 14;
        [Min(1)] public float headingHeight = 38, rowHeight = 31, biomeBarHeight = 4;
        [Range(.2f, .8f)] public float metricLabelFraction = .45f;
        [Min(12)] public int headingSize = 24, labelSize = 19, valueSize = 21, statusSize = 20, specialStatusSize = 17;
        [Header("Enclosure occupants")]
        [Min(1)] public float metricRowHeight = 28;
        [Min(0)] public float metricIconSize = 20, metricIconGap = 6;
        [Min(.05f), Tooltip("Count occupants at this real-time interval, only while the enclosure is inspected.")]
        public float censusInterval = .25f;
        public Sprite carnivores, herbivores, zookeepers, mercenaries, visitors;
        public Sprite PopulationIcon(string metric) => metric == "carnivores" ? carnivores : metric == "herbivores" ? herbivores
            : metric == "zookeepers" ? zookeepers : metric == "mercenaries" ? mercenaries : metric == "visitors" ? visitors : null;
        public Color[] biomeColors = {
            new Color(.52f, .72f, .3f), new Color(.65f, .43f, .26f), new Color(.22f, .49f, .28f),
            new Color(.64f, .69f, .72f), new Color(.88f, .75f, .41f), new Color(.46f, .57f, .24f),
            new Color(.35f, .73f, .83f)
        };
    }
}
