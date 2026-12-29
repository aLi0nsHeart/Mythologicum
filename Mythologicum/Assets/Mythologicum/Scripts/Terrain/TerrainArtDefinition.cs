using System;
using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    [Serializable] public sealed class ForestBorderSettings
    {
        public bool enabled = true;
        [Range(0,8)] public int widthInCells = 3;
        [Range(0f,1f)] public float density = .88f;
        [Min(.1f)] public float minimumHeight = 5f, maximumHeight = 7f;
        public int seed = 819;
    }
    [CreateAssetMenu(menuName="Mythologicum/Terrain art",fileName="TerrainArt")]
    public sealed class TerrainArtDefinition : ScriptableObject
    {
        public Material grass,cliff,soil;
        [Header("Steep terrain")]
        public Material cliffFace;
        public Mesh[] cliffTiles;
        public Mesh diagonalCliff;
        public Mesh convexCliff, concaveCliff;
        [Header("Painted habitats (optional materials; empty uses tinted existing ground art)")]
        public Material thicket,stone,sand,swamp;
        [Header("Natural ponds and aquarium pools")]
        [Tooltip("Surface material. Leave empty to use flat transparent water.")] public Material water;
        [Tooltip("Optional fixed aquarium-floor material. Empty uses tinted sand artwork.")] public Material aquariumFloor;
        public Color aquariumFloorTint = new Color(.63f,.65f,.56f);
        public Color swampTint = new Color(.2f,.29f,.15f);
        [Header("Visual biome transitions (gameplay still uses one biome per tile)")]
        [Range(.2f,3f),Tooltip("Radius in tiles of the rounded visual blend. Larger values feather across more neighbouring tiles.")]
        public float biomeBorderBlend = 1.6f;
        [Range(2,8)] public int biomeBlendPixelsPerTile=4;
        [Range(0,.5f),Tooltip("World-space boundary distortion, in tiles. Zero keeps smooth but regular boundaries.")]
        public float biomeBlendWarp=.28f;
        [Min(.5f),Tooltip("Size in metres of the broad boundary undulations.")]
        public float biomeBlendNoiseScale=5;
        public Color dirtTint=new Color(.45f,.29f,.16f),thicketTint=new Color(.18f,.32f,.12f),stoneTint=new Color(.53f,.55f,.53f),sandTint=new Color(.82f,.72f,.44f);
        [Tooltip("Deep water colour and opacity. Adjust the shallows, waves and foam on the water material.")]
        public Color waterTint=new Color(.13f,.47f,.61f,.7f);
        [Min(1f)] public float thicketCoverScale=1.45f;
        public GameObject[] borderTrees = Array.Empty<GameObject>();
        [Tooltip("Mature trees planted in new city parks. Manual planting uses the full vegetation catalogue.")]
        public GameObject[] urbanTrees = Array.Empty<GameObject>();
        public ForestBorderSettings forest = new ForestBorderSettings();
    }
    public static class ForestBorderLayout
    {
        public static List<Vector2Int> Cells(int width,int depth,int band,float density,int seed)
        {
            var result=new List<Vector2Int>();band=Math.Max(0,Math.Min(band,(Math.Min(width,depth)-1)/2));
            if(band==0||density<=0||float.IsNaN(density))return result;
            var random=new System.Random(seed);
            for(int z=0;z<depth;z++)for(int x=0;x<width;x++)
            {
                int edge=Math.Min(Math.Min(x,width-1-x),Math.Min(z,depth-1-z));
                if(edge<band&&random.NextDouble()<density)result.Add(new Vector2Int(x,z));
            }
            return result;
        }
    }
    [Serializable] public sealed class SavedTreeVisual
    {
        public Vector2Int cell;
        public string prefab;
        public float height,yaw;
    }
}
