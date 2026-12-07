using UnityEngine;

namespace Mythologicum
{
    [CreateAssetMenu(menuName="Mythologicum/Buildings/Aquarium attractions",fileName="AquariumAttractions")]
    public sealed class AquariumAttractionDefinition:ScriptableObject
    {
        private static AquariumAttractionDefinition current;
        public static AquariumAttractionDefinition Current
        {get{if(current==null){current=Resources.Load<AquariumAttractionDefinition>("Buildings/AquariumAttractions");if(current==null){current=CreateInstance<AquariumAttractionDefinition>();current.hideFlags=HideFlags.HideAndDontSave;}}return current;}}
        [Min(.5f)] public float tunnelHeight=2.3f;
        [Min(0)] public float tunnelCostPerTile=35;
        [Min(.1f)] public float galleryHeight=2.5f;
        [Min(.1f)] public float feedingInterval=8;
        [Min(1)] public int feedingSchoolLimit=2;
        [Min(0)] public float fishCostPerSchool=3;
        public CreatureDefinition feedingFish;
        [Range(0,1)] public float glassOpacity=.2f;
        public Color frameColor=new Color(.65f,.5f,.25f);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]private static void ResetSession()=>current=null;
    }
}
