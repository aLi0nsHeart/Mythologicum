using System;
using UnityEngine;
namespace Mythologicum
{
    /// <summary>Render-only weights. Exclusive tile IDs remain the habitat and save authority.</summary>
    internal sealed class BiomeBlendMap:IDisposable
    {
        private readonly int width,depth;
        private readonly Color32[] ids;
        private Color32[] first,second;
        private readonly float[] weights=new float[7];
        private int resolution;
        private float radius;
        public Texture2D First {get;private set;}
        public Texture2D Second {get;private set;}
        public int LastBakedPixels {get;private set;}
        public int Revision {get;private set;}
        public BiomeBlendMap(int width,int depth,Color32[] ids,float radius,int resolution)
        {this.width=width;this.depth=depth;this.ids=ids;Configure(radius,resolution);}
        public bool Configure(float newRadius,int newResolution)
        {
            newRadius=Mathf.Clamp(newRadius,.2f,3);newResolution=Mathf.Clamp(newResolution,2,8);
            if(First!=null&&radius==newRadius&&resolution==newResolution)return false;
            radius=newRadius;
            if(First!=null&&resolution==newResolution)return true;
            resolution=newResolution;DisposeTextures();
            First=MakeTexture("Biome blend: grass dirt thicket stone");Second=MakeTexture("Biome blend: sand swamp aquarium");
            first=new Color32[width*depth*resolution*resolution];second=new Color32[first.Length];return true;
        }
        private Texture2D MakeTexture(string name)=>new Texture2D(width*resolution,depth*resolution,TextureFormat.RGBA32,false,true)
            {name=name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        public void Update(Vector2Int minimum,Vector2Int maximum)
        {
            // Only recompute pixels within the changed tiles' kernel support. Uploads
            // reuse two small fixed buffers; painting never allocates per-pixel objects.
            int reach=Mathf.CeilToInt(radius)+1;
            int x0=Mathf.Max(0,(minimum.x-reach)*resolution),z0=Mathf.Max(0,(minimum.y-reach)*resolution);
            int x1=Mathf.Min(width*resolution,(maximum.x+reach+1)*resolution),z1=Mathf.Min(depth*resolution,(maximum.y+reach+1)*resolution);
            float radiusSquared=radius*radius,sigma=Mathf.Max(.12f,radius*.42f),inverse=1/(2*sigma*sigma),cutoff=Mathf.Exp(-radiusSquared*inverse);
            LastBakedPixels=(x1-x0)*(z1-z0);
            for(int z=z0;z<z1;z++)for(int x=x0;x<x1;x++)
            {
                Array.Clear(weights,0,weights.Length);float cx=(x+.5f)/resolution,cz=(z+.5f)/resolution;
                int owner=ids[Mathf.Clamp((int)cz,0,depth-1)*width+Mathf.Clamp((int)cx,0,width-1)].r;
                if(owner==6)weights[6]=1;
                else
                {
                    int bx=(int)Mathf.Floor(cx-.5f),bz=(int)Mathf.Floor(cz-.5f);float total=0;
                    for(int dz=-reach;dz<=reach;dz++)for(int dx=-reach;dx<=reach;dx++)
                    {
                        int nx=bx+dx,nz=bz+dz;float sx=nx+.5f-cx,sz=nz+.5f-cz,distance=sx*sx+sz*sz;
                        if(distance>=radiusSquared)continue;
                        int biome=ids[Mathf.Clamp(nz,0,depth-1)*width+Mathf.Clamp(nx,0,width-1)].r;
                        if(biome>=6)continue; // Constructed pool floors have a structural edge.
                        float value=Mathf.Exp(-distance*inverse)-cutoff;weights[biome]+=value;total+=value;
                    }
                    if(total<=.00001f)weights[Mathf.Clamp(owner,0,5)]=1;
                    else for(int i=0;i<6;i++)weights[i]/=total;
                }
                int index=z*width*resolution+x;
                first[index]=new Color(weights[0],weights[1],weights[2],weights[3]);second[index]=new Color(weights[4],weights[5],weights[6],0);
            }
            First.SetPixels32(first);First.Apply(false,false);Second.SetPixels32(second);Second.Apply(false,false);Revision++;
        }
        private void DisposeTextures(){if(First!=null)UnityEngine.Object.Destroy(First);if(Second!=null)UnityEngine.Object.Destroy(Second);}
        public void Dispose()=>DisposeTextures();
    }
}
