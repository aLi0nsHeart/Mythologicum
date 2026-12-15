using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName="Mythologicum/Expedition railway",fileName="ExpeditionRailway")]
    public sealed class ExpeditionRailwayDefinition:ScriptableObject
    {
        private static ExpeditionRailwayDefinition current;
        public static ExpeditionRailwayDefinition Current {
            get {if(current!=null)return current;current=Resources.Load<ExpeditionRailwayDefinition>("Progression/ExpeditionRailway");
                if(current==null){current=CreateInstance<ExpeditionRailwayDefinition>();current.hideFlags=HideFlags.HideAndDontSave;}return current;}
        }
        public bool enabled=true;
        [Min(1)] public float travelSeconds=20;
        [Min(1),Tooltip("Minimum spacing between trams on the same station's line. Included in mission countdowns.")]
        public float headwaySeconds=4;
        [Min(.1f)] public float constructionSeconds=6,dockingSeconds=3;
        [Header("Tracks on city streets")]
        [Min(30)] public float minimumTrackLength=380;
        [Min(.5f)] public float segmentLength=2,sleeperSpacing=1.8f;
        [Min(.5f)] public float trackGauge=1.4f;
        [Min(.5f),Tooltip("Distance between the two track mouths at the station. The lines split left and right onto separate city routes.")]
        public float laneSeparation=4;
        [Min(2),Tooltip("Preferred curve radius at boulevard/cross-street junctions. Limited by available street space.")]
        public float turnRadius=6;
        [Min(0)] public float stationInset=4;
        // Retain serialized values from the original railway prototype without exposing unused controls.
        [HideInInspector] public float bendOffset=3,bendLength=24,avenueMargin=2;
        public Color railColor=new Color(.18f,.21f,.22f),sleeperColor=new Color(.22f,.16f,.1f);
        [Header("Replaceable tram model")]
        public GameObject tramPrefab;
        public Vector3 tramScale=Vector3.one;
        public float tramYaw;
        public Vector3 placeholderSize=new Vector3(2.4f,3.4f,7.5f);
        public Color bodyColor=new Color(.12f,.29f,.22f),trimColor=new Color(.75f,.63f,.35f),windowColor=new Color(.16f,.24f,.27f);
        [Header("Construction / arrival smoke")]
        public Color smokeColor=new Color(.7f,.68f,.6f,.7f);
        [Min(.1f)] public float smokeLifetime=1.6f,smokeSize=1.4f;
        [Min(.02f)] public float smokeInterval=.12f;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetSession()=>current=null;
    }
}
