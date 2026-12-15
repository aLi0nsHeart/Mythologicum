using System;
using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    public sealed partial class HabitatTerrain
    {
        private readonly HashSet<Vector2Int> naturalWater=new HashSet<Vector2Int>(),naturalScratch=new HashSet<Vector2Int>();
        public bool NaturalWaterEnabled {get;private set;}
        public float NaturalWaterLevel {get;private set;}
        public bool IsNaturalPond(Vector2Int cell)=>naturalWater.Contains(cell);
        public void ConfigureNaturalWater(bool enabled,float worldLevel)
        {bool changed=NaturalWaterLevel!=worldLevel;NaturalWaterEnabled=enabled;NaturalWaterLevel=worldLevel;RefreshNaturalWater();if(changed){WaterRevision++;Touch(Vector2Int.zero,new Vector2Int(grid.Width-1,grid.Depth-1));}}
        private void RefreshNaturalWater()
        {
            naturalScratch.Clear();
            if(NaturalWaterEnabled&&grid.Terrain!=null)
                for(int z=0;z<grid.Depth;z++)for(int x=0;x<grid.Width;x++)
                {
                    var cell=new Vector2Int(x,z);if(tankWater.ContainsKey(cell)||tankFloors.ContainsKey(cell))continue;
                    float low=Mathf.Min(Mathf.Min(grid.Terrain.Node(x,z),grid.Terrain.Node(x+1,z)),Mathf.Min(grid.Terrain.Node(x,z+1),grid.Terrain.Node(x+1,z+1)));
                    if(grid.Origin.y+low<NaturalWaterLevel-.001f)naturalScratch.Add(cell);
                }
            if(naturalScratch.SetEquals(naturalWater))return;
            naturalWater.Clear();naturalWater.UnionWith(naturalScratch);WaterRevision++;Touch(Vector2Int.zero,new Vector2Int(grid.Width-1,grid.Depth-1));
        }
        public void SeedBiomes(Func<Vector2Int,HabitatBiome> choose)
        {
            for(int z=0;z<grid.Depth;z++)for(int x=0;x<grid.Width;x++)
            {var cell=new Vector2Int(x,z);int i=Index(cell);biomes[i]=choose(cell);painted[i]=true;}
            Touch(Vector2Int.zero,new Vector2Int(grid.Width-1,grid.Depth-1));
        }
    }
}
