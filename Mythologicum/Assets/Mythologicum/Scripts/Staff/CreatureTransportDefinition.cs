using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName="Mythologicum/Creature transport",fileName="CreatureTransport")]
    public sealed class CreatureTransportDefinition:ScriptableObject
    {
        private static CreatureTransportDefinition current;
        public static CreatureTransportDefinition Current
        {get{if(current==null){current=Resources.Load<CreatureTransportDefinition>("Staff/CreatureTransport");if(current==null){current=CreateInstance<CreatureTransportDefinition>();current.hideFlags=HideFlags.HideAndDontSave;}}return current;}}
        [Min(.1f)] public float assemblySeconds=2.5f,unpackSeconds=1.5f;
        [Min(.05f)] public float bodyPadding=.25f,wheelRadius=.24f,deckThickness=.15f,barSpacing=.45f;
        public Vector3 minimumInterior=new Vector3(1.2f,1.1f,1.6f);
        [Min(.1f)] public float driverGap=.7f;
        [Range(.1f,1)] public float travelSpeedMultiplier=.8f;
        [Range(.1f,.95f)] public float waterFill=.85f;
        public Color frame=new Color(.18f,.25f,.27f),deck=new Color(.42f,.29f,.16f),trim=new Color(.74f,.57f,.24f);
        public Color glass=new Color(.46f,.8f,.85f,.18f),water=new Color(.12f,.55f,.65f,.2f);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetSession()=>current=null;
    }
}
