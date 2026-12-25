using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName="Mythologicum/Urban park",fileName="UrbanPark")]
    public sealed class UrbanParkDefinition:ScriptableObject
    {
        private static UrbanParkDefinition current;
        public static UrbanParkDefinition Current
        {get{if(current==null){current=Resources.Load<UrbanParkDefinition>("Terrain/UrbanPark");if(current==null){current=CreateInstance<UrbanParkDefinition>();current.hideFlags=HideFlags.HideAndDontSave;}}return current;}}
        [Min(6)] public int flatBorderCells=6;
        [Min(2),Tooltip("Width in cells over which the flat entrance strip blends into the landscape.")]
        public float borderFeatherCells=9;
        [Range(0,.8f)] public float borderFeatherVariation=.4f;
        public float borderHeight=3,naturalWaterLevel=1.5f;
        [Range(0,1)] public float pondChance=.55f;
        [Range(.08f,.3f)] public float pondRadiusFraction=.18f;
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
        private void OnValidate(){flatBorderCells=Mathf.Max(6,flatBorderCells);borderHeight=Mathf.Max(naturalWaterLevel+.5f,borderHeight);cityRows=Mathf.Clamp(cityRows,1,6);buildingWidth=Mathf.Max(6,buildingWidth);buildingDepth=Mathf.Max(6,buildingDepth);}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetSession()=>current=null;
    }
    public enum NaturalPondMode { Automatic, None, CentralPond }
    public static class UrbanLandscapeGeneration
    {
        public static bool HasPond(MapGenerationOptions options)=>options.cityPark&&options.ponds!=NaturalPondMode.None
            &&(options.ponds==NaturalPondMode.CentralPond||NatureGeneration.Noise(.13f,.61f,options.seed^1949)<UrbanParkDefinition.Current.pondChance);
        public static void Shape(GridHeightField field,MapGenerationOptions options)
        {
            if(!options.cityPark)return;var settings=UrbanParkDefinition.Current;var heights=field.Capture().heights;
            float radius=Mathf.Min(options.width,options.depth)*settings.pondRadiusFraction;
            float cx=options.width*(.43f+.14f*NatureGeneration.Noise(.5f,.2f,options.seed)),cz=options.depth*(.43f+.14f*NatureGeneration.Noise(.2f,.5f,options.seed+71));
            bool pond=HasPond(options);
            for(int z=0;z<=options.depth;z++)for(int x=0;x<=options.width;x++)
            {
                int index=z*(options.width+1)+x;
                float height=settings.borderHeight+heights[index]*.7f;
                if(pond)
                {
                    float dx=(x-cx)/(radius*1.12f),dz=(z-cz)/(radius*.9f);
                    float distance=Mathf.Sqrt(dx*dx+dz*dz)/( .88f+.22f*NatureGeneration.Noise(x*.19f,z*.19f,options.seed+983));
                    if(distance<1)
                    {float bed=settings.naturalWaterLevel-settings.pondDepth*(1-distance*distance);height=Mathf.Lerp(height,bed,1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,1,distance)));}
                }
                float interior=BorderBlend(x,z,options.width,options.depth,options.seed);
                heights[index]=Mathf.Lerp(settings.borderHeight,height,interior);
            }
            field.ImportHeights(heights);
        }
        public static float BorderBlend(float x,float z,int width,int depth,int seed)
        {
            var settings=UrbanParkDefinition.Current;
            float band=settings.flatBorderCells;
            // Separate side weights round off corners; broad noise moves the inner
            // transition instead of drawing another rectangle parallel to the fence.
            float reach=Mathf.Min(Mathf.Max(2,settings.borderFeatherCells),Mathf.Min(width,depth)*.24f);
            float variation=1+settings.borderFeatherVariation*(NatureGeneration.Noise(x*.105f,z*.105f,seed+431)*2-1);
            float Feather(float distance)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(band,band+reach*variation,distance));
            return Feather(x)*Feather(z)*Feather(width-x)*Feather(depth-z);
        }
        public static HabitatBiome Biome(float x,float z,int seed,bool shore=false)
        {
            if(shore){float value=NatureGeneration.Noise(x*.24f,z*.24f,seed+181);return value>.75f?HabitatBiome.Swamp:value>.45f?HabitatBiome.Sand:HabitatBiome.Dirt;}
            float broad=NatureGeneration.Noise(x*.12f,z*.12f,seed+601),detail=NatureGeneration.Noise(x*.23f,z*.23f,seed+317);
            if(broad>.7f)return HabitatBiome.Stone;
            if(broad<.3f)return HabitatBiome.Dirt;
            if(detail>.67f)return HabitatBiome.Thicket;
            if(detail<.22f&&broad>.55f)return HabitatBiome.Sand;
            return HabitatBiome.Grass;
        }
        public static NatureLayout Nature(MapGenerationOptions options, GridHeightField terrain)
        {
            var result=new NatureLayout();var settings=UrbanParkDefinition.Current;
            float WaterDepth(int x,int z) => terrain == null ? 0f :
                settings.naturalWaterLevel-terrain.Sample(x+.5f,z+.5f);

            // Keep the original seed's dry tree count and rock positions. The terrain
            // feather influences the count only, never where we plant those trees.
            int treeCount=0;
            for(int z=0;z<options.depth;z++)for(int x=0;x<options.width;x++)
            {
                if(Mathf.Min(x,options.width-1-x)<settings.flatBorderCells ||
                   Mathf.Min(z,options.depth-1-z)<settings.flatBorderCells)continue;
                float patch=NatureGeneration.Noise(x*.14f,z*.14f,options.seed+981);
                float feather=BorderBlend(x+.5f,z+.5f,options.width,options.depth,options.seed);
                float treeChance=options.forestDensity*settings.woodlandCoverage*(patch>.5f?1.5f:.25f)*feather;
                if(NatureGeneration.Hash(x,z,options.seed+713)<treeChance)
                {
                    if(WaterDepth(x,z)<=HabitatTerrain.ActiveWaterDepth)treeCount++;
                }
                else if(NatureGeneration.Hash(x,z,options.seed+733)<.015f*feather)result.Rocks.Add(new Vector2Int(x,z));
            }
            if(treeCount==0)return result;

            // Shuffle within small plots, then sample at equal intervals through
            // the list. Each plot gets a share proportional to its usable land.
            const int plotSize=5;
            var rocks=new HashSet<Vector2Int>(result.Rocks);
            var land=new List<Vector2Int>(options.width*options.depth);
            var random=new System.Random(options.seed^24817);
            for(int top=1;top<options.depth-1;top+=plotSize)
            for(int left=1;left<options.width-1;left+=plotSize)
            {
                int start=land.Count;
                for(int z=top;z<top+plotSize && z<options.depth-1;z++)
                for(int x=left;x<left+plotSize && x<options.width-1;x++)
                {
                    // Leave the fence line and a central entrance with path access on each side clear.
                    if(Mathf.Min(z,options.depth-1-z)<settings.flatBorderCells && Mathf.Abs(x-options.width/2)<=3 ||
                       Mathf.Min(x,options.width-1-x)<settings.flatBorderCells && Mathf.Abs(z-options.depth/2)<=3)continue;
                    var cell=new Vector2Int(x,z);
                    if(WaterDepth(x,z)>0 || rocks.Contains(cell))continue;
                    land.Add(cell);
                }
                for(int i=land.Count-1;i>start;i--)
                {
                    int slot=random.Next(start,i+1);
                    (land[i],land[slot])=(land[slot],land[i]);
                }
            }
            treeCount=Mathf.Min(treeCount,land.Count);
            int offset=random.Next(land.Count);
            for(int i=0;i<treeCount;i++)result.Trees.Add(land[(i*land.Count+offset)/treeCount]);
            return result;
        }
    }
}
