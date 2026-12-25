using System;
using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    public sealed partial class UrbanParkSurroundings
    {
        private sealed class CityPart
        {internal string name;internal Mesh mesh;internal Color color;internal bool facade;}
        private sealed class CityCache
        {
            internal readonly List<CityPart> Parts=new List<CityPart>();
            internal readonly Dictionary<(Mesh,int,Material),List<(Matrix4x4 matrix,Bounds bounds)>> BuildingsAndProps=new();
            internal Material material;internal Texture2D ownedAtlas;
            internal int references,lastUse;
        }
        private static readonly Dictionary<Hash128,CityCache> cityCaches=new Dictionary<Hash128,CityCache>();
        private static int cityBuildCount,cacheClock;
        private CityCache cityCache;
        private Material facadeMaterial;
        private Texture2D ownedFacadeAtlas;
        public bool UsedCachedGeometry {get;private set;}
        public static int CityBuildCount=>cityBuildCount;
        private void BuildOrReuseCity()
        {
            bool custom=false;
            if(settings.cityPrefabs!=null)foreach(var prefab in settings.cityPrefabs)if(prefab!=null){custom=true;break;}
            if(!custom)brickCity=Resources.Load<BrickCityDefinition>("Terrain/BrickCity");
            // The skyline has its own stable seed. Terrain seeds do not require new city meshes.
            var key=Hash128.Compute(JsonUtility.ToJson(settings)+"|"+grid.Width+"|"+grid.Depth+"|"+grid.CellSize.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
            if(!custom&&cityCaches.TryGetValue(key,out cityCache))
            {
                UsedCachedGeometry=true;cityCache.references++;cityCache.lastUse=++cacheClock;facadeMaterial=cityCache.material;
                foreach(var part in cityCache.Parts)ShowCityMesh(part.name,part.mesh,part.color,part.facade);
                return;
            }
            facadeMaterial=CreateFacadeMaterial(out ownedFacadeAtlas);
            if(!custom)
            {
                cityCache=new CityCache{material=facadeMaterial,ownedAtlas=ownedFacadeAtlas,references=1,lastUse=++cacheClock};
                ownedFacadeAtlas=null;cityCaches.Add(key,cityCache);
            }
            cityBuildCount++;BuildCity();PruneCityCache();
        }
        private static void DestroyCache(CityCache entry)
        {
            foreach(var part in entry.Parts)if(part.mesh!=null)UnityEngine.Object.Destroy(part.mesh);
            if(entry.material!=null)UnityEngine.Object.Destroy(entry.material);
            if(entry.ownedAtlas!=null)UnityEngine.Object.Destroy(entry.ownedAtlas);
        }
        private static void PruneCityCache()
        {
            // Retain the three supported map sizes. Never evict geometry still used by a park.
            while(cityCaches.Count>3)
            {
                CityCache oldest=null;Hash128 key=default;
                foreach(var pair in cityCaches)if(pair.Value.references==0&&(oldest==null||pair.Value.lastUse<oldest.lastUse)){oldest=pair.Value;key=pair.Key;}
                if(oldest==null)break;cityCaches.Remove(key);DestroyCache(oldest);
            }
        }
        private void ReleaseCity()
        {
            if(cityCache!=null){cityCache.references--;cityCache=null;PruneCityCache();}
            else {if(facadeMaterial!=null)UnityEngine.Object.Destroy(facadeMaterial);if(ownedFacadeAtlas!=null)UnityEngine.Object.Destroy(ownedFacadeAtlas);}
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCityCache()
        {foreach(var entry in cityCaches.Values)DestroyCache(entry);cityCaches.Clear();cityBuildCount=cacheClock=0;}
        private Material CreateFacadeMaterial(out Texture2D generated)
        {
            generated=null;var atlas=settings.farFacadeAtlas;
            if(atlas==null){generated=MakeFacadeAtlas();atlas=generated;}
            var shader=Resources.Load<Shader>("Terrain/CityFacade");
            if(shader==null)throw new InvalidOperationException("Missing city facade shader.");
            var material=new Material(shader){name="Distant city facade atlas"};material.SetTexture("_BaseMap",atlas);return material;
        }
        private Texture2D MakeFacadeAtlas()
        {
            const int tileWidth=128,tileHeight=256,width=tileWidth*4,height=tileHeight*2;
            var pixels=new Color32[width*height];
            for(int tile=0;tile<8;tile++)for(int y=0;y<tileHeight;y++)for(int x=0;x<tileWidth;x++)
            {
                float u=(x+.5f)/tileWidth,v=(y+.5f)/tileHeight;
                bool roof=v>.76f;float inset=roof?.025f+(v-.76f)*.65f:.025f;
                if(u<inset||u>1-inset||v>.98f)continue;
                var color=roof?settings.roof:settings.stone*(.86f+(tile%3)*.08f);
                if(!roof)
                {
                    float floor=Mathf.Repeat(v/.76f*(4+tile%3),1),column=Mathf.Repeat(u*4,1);
                    if(floor>.12f&&floor<.86f&&column>.22f&&column<.78f)color=settings.stone*1.14f;
                    if(floor>.17f&&floor<.81f&&column>.28f&&column<.72f)
                        color=column>.48f&&column<.52f||Mathf.Abs(floor-.54f)<.015f?settings.stone:settings.windows;
                    if(floor<.045f)color=settings.stone*1.16f;
                    if(u<.065f||u>.935f)color*=.86f;
                }
                else if(Mathf.Repeat(u*12,1)<.05f)color*=.8f;
                color*=.97f+.06f*NatureGeneration.Hash(x,y,settings.citySeed+tile);color.a=1;
                pixels[(tile/4*tileHeight+y)*width+tile%4*tileWidth+x]=color;
            }
            var texture=new Texture2D(width,height,TextureFormat.RGBA32,true){name="Cached Parisian facade images",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels32(pixels);texture.Apply(true,true);return texture;
        }
    }
}
