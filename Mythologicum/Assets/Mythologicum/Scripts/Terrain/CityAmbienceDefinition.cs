using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName="Mythologicum/City ambience",fileName="CityAmbience")]
    public sealed class CityAmbienceDefinition:ScriptableObject
    {
        private static CityAmbienceDefinition current;
        public static CityAmbienceDefinition Current {
            get {if(current!=null)return current;current=Resources.Load<CityAmbienceDefinition>("Terrain/CityAmbience");
                if(current==null){current=CreateInstance<CityAmbienceDefinition>();current.hideFlags=HideFlags.HideAndDontSave;}return current;}
        }
        public bool enabled=true;
        [Tooltip("Quality preset names which disable all city activity. Names survive player-build quality index remapping.")]
        public string[] disabledQualityLevels={"Mobile","Low","Very Low"};
        [Header("Decorative pedestrians (no actors, physics or navigation)")]
        [Range(0,128)] public int maximumPedestrians=48;
        [Range(1,6)] public int pedestrianRows=3;
        [Min(10)] public float visibleDistance=160;
        [Min(.05f)] public float visibilityRefreshSeconds=.25f;
        [Range(5,60)] public int movementUpdatesPerSecond=20;
        [Min(2)] public float metresPerPedestrian=9;
        [Min(.1f)] public float walkingSpeed=.85f;
        [Range(1,8),Tooltip("Number of existing adult visitor models reused by the city crowd.")]
        public int pedestrianModelVariants=4;
        [Min(.1f),Tooltip("Distance travelled during one walking-animation cycle.")]
        public float metresPerWalkCycle=1.4f;
        [Header("City tram loop")]
        public bool tramEnabled=true;
        [Min(0),Tooltip("0 = boulevard at the park fence; 1 = second street ring.")]
        public int tramRing=1;
        [Min(.1f)] public float tramSpeed=5;
        [Min(1)] public float tramTurnRadius=6;
        [Min(.5f)] public float railSegmentLength=2;
        [Min(.5f)] public float trackGauge=1.4f;
        public Color tramBody=new Color(.37f,.12f,.09f),tramTrim=new Color(.8f,.7f,.44f),tramWindows=new Color(.12f,.2f,.23f);
        public Vector3 tramSize=new Vector3(2.4f,3.4f,7.5f);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetSession()=>current=null;
    }
}
