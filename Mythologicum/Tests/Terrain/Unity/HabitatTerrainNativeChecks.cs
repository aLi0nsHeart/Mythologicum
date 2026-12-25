using System;
using System.Linq;
using Mythologicum;
using UnityEngine;
using Object=UnityEngine.Object;

/// <summary>Called from the habitat integration fixture in a disposable Play-mode project.</summary>
public static class HabitatTerrainNativeChecks
{
    public static int RunChecks()
    {
        int checks=0;
        void Check(bool value,string why){if(!value)throw new Exception(why);checks++;}
        var art=Resources.Load<TerrainArtDefinition>("Terrain/TerrainArt");
        var grid=new SquareBuildGrid(new Vector3(60000,0,60000),2,24,24,new GridHeightField(24,24,2));
        var parent=new GameObject("Biome native validation");
        using(var ground=new ParkTerrainSurface(grid,art.grass,art.cliff,art.soil))
        using(var surface=new HabitatTerrainSurface(grid,art,parent.transform))
        {
            var original=ground.Root.GetComponentInChildren<MeshCollider>().sharedMesh;
            foreach(HabitatBiome biome in Enum.GetValues(typeof(HabitatBiome)))
            {
                Check(grid.Habitat.PaintBiome(new Vector2(3.5f,3.5f),.49f,biome,null,out _),"Paint "+biome);
                surface.Refresh();
                var renderer=surface.Root.GetComponentInChildren<MeshRenderer>();
                var ids=(Texture2D)renderer.sharedMaterial.GetTexture("_BiomeMap");
                Check(Mathf.RoundToInt(ids.GetPixel(3,3).r*255)==(int)biome,"GPU map stores exclusive "+biome);
            }
            Check(ReferenceEquals(original,ground.Root.GetComponentInChildren<MeshCollider>().sharedMesh),"Painting does not recook colliders");
            Check(surface.Root.GetComponentsInChildren<Collider>().Length==0,"Biome display adds no obstacles");
            Check(surface.Root.GetComponentsInChildren<MeshRenderer>().All(r=>r.sharedMaterial.shader.name=="Mythologicum/Blended Tile Biomes"),"All chunks share the border-blending shader");
            Check(!surface.Root.GetComponentsInChildren<MeshRenderer>().Any(r=>r.name.StartsWith("Pond water")),"No old water geometry");
            var state=new TerrainEditingPresentation(SceneTransition.GameplayCanvas,_=>{},()=>{});
            Check(Mathf.Approximately(state.Radius,2f),"Default two-metre brush");
            foreach(var mode in TerrainBrushRules.Available){state.SetMode(mode);Check(state.Mode==mode,"Ribbon tool selects "+mode);}
        }
        Object.Destroy(parent);return checks;
    }
}
