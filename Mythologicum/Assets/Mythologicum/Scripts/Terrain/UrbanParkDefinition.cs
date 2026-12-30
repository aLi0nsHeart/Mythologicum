using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName="Mythologicum/Urban park",fileName="UrbanPark")]
    public sealed class UrbanParkDefinition:ScriptableObject
    {
        private static UrbanParkDefinition current;
        public static UrbanParkDefinition Current
        {get{if(current==null){current=Resources.Load<UrbanParkDefinition>("Terrain/UrbanPark");if(current==null){current=CreateInstance<UrbanParkDefinition>();current.hideFlags=HideFlags.HideAndDontSave;}}return current;}}
        [Min(1)] public int flatBorderCells=1;
        [Min(2),Tooltip("Width in cells over which the flat entrance strip blends into the landscape.")]
        public float borderFeatherCells=3;
        [Range(0,.8f)] public float borderFeatherVariation=.4f;
        public float borderHeight=3,naturalWaterLevel=1.5f;

        [Range(.08f,.3f)] public float pondRadiusFraction=.135f;
        [Min(.5f)] public float pondDepth=3;
        [Range(0,1)] public float woodlandCoverage=.22f;
        [Min(1)] public int cityRows=3;
        [Header("Distant city backdrop")]
        public int citySeed=1847;
        [Range(0,6)] public int simplifiedCityRows=2;
        [Range(0,8)] public int facadeCityRows=4;
        [Min(1)] public float distantBlockScale=1.5f;
        [Min(100),Tooltip("Extends the ground behind the skyline so no square platform edge is visible.")]
        public float horizonGroundExtent=2000;
        [Min(20), Tooltip("Metres beyond the park where the skyline disappears into the weather haze. Limited to the last building row.")]
        public float smogDistance = 165f;
        [Tooltip("Optional 4 by 2 atlas of building facades, transparent above roof silhouettes. Empty generates an atlas once alongside the cached city meshes.")]
        public Texture2D farFacadeAtlas;
        [Min(6)] public float buildingWidth=12,buildingDepth=12;
        [Min(2)] public float pavementWidth=4,roadWidth=7;
        [Header("Connecting city streets")]
        [Min(24),Tooltip("Approximate spacing of cross streets joining the city rings. Independent of expedition-centre placement.")]
        public float crossStreetSpacing=64;
        [Min(6)] public float crossStreetWidth=9;
        [Range(0,.2f),Tooltip("Seeded variation in cross-street spacing, as a fraction of a city block.")]
        public float crossStreetJitter=.12f;
        [Range(.2f,.5f),Tooltip("Alternating offset between connecting streets in neighbouring city rings, as a fraction of a block.")]
        public float crossStreetStagger=.5f;
        [Min(1)] public float fenceHeight=2.4f;
        public Color iron=new Color(.065f,.085f,.075f),stone=new Color(.64f,.6f,.49f),roof=new Color(.16f,.22f,.26f),windows=new Color(.15f,.23f,.25f),street=new Color(.23f,.25f,.25f);
        [Tooltip("Optional city buildings for a future art pass. Empty uses generated Paris-inspired blocks.")]
        public GameObject[] cityPrefabs=System.Array.Empty<GameObject>();
        private void OnValidate(){flatBorderCells=Mathf.Max(1,flatBorderCells);borderHeight=Mathf.Max(naturalWaterLevel+.5f,borderHeight);cityRows=Mathf.Clamp(cityRows,1,6);buildingWidth=Mathf.Max(6,buildingWidth);buildingDepth=Mathf.Max(6,buildingDepth);}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetSession()=>current=null;
    }
    public enum NaturalPondMode { Automatic, None, CentralPond }
}
