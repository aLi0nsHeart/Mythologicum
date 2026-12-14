using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    public sealed partial class PathConstruction
    {
        private readonly Dictionary<PathKind,Material> pavingMaterials=new Dictionary<PathKind,Material>();
        private readonly List<Texture2D> pavingTextures=new List<Texture2D>();
        public void DisposePathMaterials()
        {foreach(var value in pavingMaterials.Values)Object.Destroy(value);foreach(var value in pavingTextures)Object.Destroy(value);pavingMaterials.Clear();pavingTextures.Clear();}
        private Material PavingMaterial(PathKind kind)
        {
            var settings=PathTypeDefinition.Current.For(kind);if(settings.material!=null)return settings.material;
            if(pavingMaterials.TryGetValue(kind,out var found))return found;
            var texture=new Texture2D(128,128,TextureFormat.RGBA32,false){name=kind+" paving",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
            var pixels=new Color[128*128];
            for(int y=0;y<128;y++)for(int x=0;x<128;x++)
            {
                int shifted=x+((y/32)%2)*16;bool joint=y%32<2||shifted%32<2;
                if(kind==PathKind.StaffOnly)joint=x<6||x>121;
                float grain=Mathf.PerlinNoise(x*.23f,y*.23f)*.1f+.95f;
                pixels[y*128+x]=(joint?settings.joint:settings.stone)*grain;
            }
            texture.SetPixels(pixels);texture.Apply(false,true);pavingTextures.Add(texture);
            found=new Material(material){name=kind+" path material"};found.mainTexture=texture;
            if(found.HasProperty("_BaseMap"))found.SetTexture("_BaseMap",texture);
            if(found.HasProperty("_BaseColor"))found.SetColor("_BaseColor",Color.white);found.color=Color.white;
            pavingMaterials[kind]=found;return found;
        }
        private void CreateTypedPathVisual(Transform owner,PathKind kind)
        {
            var visual=new GameObject(kind+" paving");visual.transform.SetParent(owner,false);
            if(grid.Terrain!=null)visual.AddComponent<GroundConformingVisual>().Initialize(grid,PavingMaterial(kind));
            else
            {
                var tile=GameObject.CreatePrimitive(PrimitiveType.Cube);tile.transform.SetParent(visual.transform,false);
                tile.transform.localScale=new Vector3(grid.CellSize,Height,grid.CellSize);tile.GetComponent<Collider>().enabled=false;
                tile.GetComponent<MeshRenderer>().sharedMaterial=PavingMaterial(kind);
            }

        }
    }
}
