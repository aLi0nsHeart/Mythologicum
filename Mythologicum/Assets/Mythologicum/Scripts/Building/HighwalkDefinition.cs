using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName="Mythologicum/Construction/Highwalk",fileName="Highwalk")]
    public sealed class HighwalkDefinition:ScriptableObject
    {
        private static HighwalkDefinition current;
        public static HighwalkDefinition Current
        {get{if(current!=null)return current;current=Resources.Load<HighwalkDefinition>("Buildings/Highwalk");if(current==null){current=CreateInstance<HighwalkDefinition>();current.hideFlags=HideFlags.HideAndDontSave;}return current;}}
        [Min(2)] public float clearance=6;
        [Min(0)] public float costPerTile=12;
        [Min(2)] public int maximumTiles=80;
        [Min(.05f)] public float deckThickness=.18f;
        [Min(.5f)] public float railingHeight=1.1f;
        [Min(.05f)] public float stiltWidth=.16f;
        [Min(.1f)] public float creatureClimbSeconds=3;
        public Color deckColor=new Color(.58f,.42f,.25f),structureColor=new Color(.22f,.3f,.3f);
    }
}
