using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mythologicum
{
    /// <summary>Chunked, collider-free habitat overlays. Biome painting never rebuilds physical ground meshes.</summary>
    public sealed class HabitatTerrainSurface : IDisposable
    {
        private readonly SquareBuildGrid grid;
        private readonly GameObject root;
        private readonly List<RuntimeGroundMesh> chunks = new List<RuntimeGroundMesh>();
        private readonly Material material;
        private readonly Texture2D biomeMap;
        private readonly Color32[] pixels;
        private readonly TerrainArtDefinition art;
        private readonly BiomeBlendMap blends;
        private float warp=float.NaN,noiseScale=float.NaN;
        private int habitatRevision = -1, terrainRevision = -1;
        private readonly Material waterMaterial;
        private readonly Dictionary<Vector2Int, RuntimeGroundMesh> waterChunks = new Dictionary<Vector2Int, RuntimeGroundMesh>();
        private int waterRevision = -1;
        private int floorRevision = -1;
        public GameObject Root => root;

        public HabitatTerrainSurface(SquareBuildGrid grid, TerrainArtDefinition art, Transform parent = null)
        {
            this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
            this.art=art;
            root = new GameObject("Habitat terrain surfaces");
            if (parent != null) root.transform.SetParent(parent, true);
            waterMaterial = AquariumMaterials.Water("Aquarium pool water", art != null ? art.water : null,
                art != null ? art.waterTint : new Color(.13f, .47f, .61f, .7f));
            var shader = Resources.Load<Shader>("Terrain/BiomeGround");
            if (shader == null) throw new InvalidOperationException("Missing terrain biome shader.");
            material = new Material(shader) { name = "Blended tile biomes" };
            biomeMap = new Texture2D(grid.Width, grid.Depth, TextureFormat.RGBA32, false, true)
                { name = "Exclusive tile biome IDs", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            pixels = new Color32[grid.Width * grid.Depth];
            blends=new BiomeBlendMap(grid.Width,grid.Depth,pixels,art!=null?art.biomeBorderBlend:1.6f,art!=null?art.biomeBlendPixelsPerTile:4);
            BindBlends();
            material.SetTexture("_BiomeMap", biomeMap);
            material.SetVector("_Grid", new Vector4(grid.Origin.x, grid.Origin.z, grid.CellSize, 0));
            material.SetVector("_MapSize", new Vector4(grid.Width, grid.Depth, 0, 0));
            void Set(int index, Material source, Color tint)
            {
                string textureProperty = source != null && source.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                var texture = source != null && source.HasProperty(textureProperty) ? source.GetTexture(textureProperty) : null;
                material.SetTexture("_Biome" + index, texture != null ? texture : Texture2D.whiteTexture);
                material.SetColor("_Tint" + index, tint);
                var scale = source != null && source.HasProperty(textureProperty) ? source.GetTextureScale(textureProperty) : Vector2.one;
                var offset = source != null && source.HasProperty(textureProperty) ? source.GetTextureOffset(textureProperty) : Vector2.zero;
                material.SetVector("_UV" + index, new Vector4(scale.x, scale.y, offset.x, offset.y));
            }
            Color Tint(Material source, Color fallback) => source != null ? source.color : fallback;
            var grass = art != null ? art.grass : null;
            var soil = art != null ? art.soil : null; var thicket = art != null ? art.thicket : null;
            var stone = art != null ? art.stone : null; var sand = art != null ? art.sand : null;
            var swamp = art != null ? art.swamp : null;
            Set(0, grass, Tint(grass, new Color(.35f,.5f,.2f)));
            Set(1, soil != null ? soil : grass, Tint(soil, art != null ? art.dirtTint : new Color(.45f,.29f,.16f)));
            Set(2, thicket != null ? thicket : grass, Tint(thicket, art != null ? art.thicketTint : new Color(.18f,.32f,.12f)));
            Set(3, stone != null ? stone : grass, Tint(stone, art != null ? art.stoneTint : new Color(.53f,.55f,.53f)));
            Set(4, sand != null ? sand : grass, Tint(sand, art != null ? art.sandTint : new Color(.82f,.72f,.44f)));
            material.SetVector("_Greyscale",new Vector4(soil == null ? 1 : 0, stone == null ? 1 : 0, sand == null ? 1 : 0, swamp == null ? 1 : 0));
            Set(5, swamp != null ? swamp : grass, Tint(swamp, art != null ? art.swampTint : new Color(.2f,.29f,.15f)));
            var floor = art != null ? art.aquariumFloor : null;
            Set(6, floor != null ? floor : sand, Tint(floor, art != null ? art.aquariumFloorTint : new Color(.63f,.65f,.56f)));
            for (int z = 0; z < grid.Depth; z += 16) for (int x = 0; x < grid.Width; x += 16)
            {
                var child = new GameObject("Blended biomes [" + x + ", " + z + "]", typeof(MeshFilter), typeof(MeshRenderer), typeof(RuntimeGroundMesh)) { layer = 2 };
                child.transform.SetParent(root.transform, false);
                var renderer = child.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                chunks.Add(child.GetComponent<RuntimeGroundMesh>());
            }
            Refresh();
        }
        public void Refresh()
        {
            RefreshVisualSettings();
            int currentTerrain = grid.Terrain?.Revision ?? 0;
            if (habitatRevision == grid.Habitat.Revision && terrainRevision == currentTerrain) return;
            if (waterRevision != grid.Habitat.WaterRevision) RefreshWater();
            // Exclusive IDs remain authoritative. The two display-only weight maps derive
            // from those IDs; no fractional biome state enters ecology or saved data.
            if (habitatRevision != grid.Habitat.Revision)
            {
                bool initial=habitatRevision<0;
                var minimum=new Vector2Int(grid.Width,grid.Depth);var maximum=new Vector2Int(-1,-1);
                var cells = grid.Habitat.CellsSince(habitatRevision, terrainRevision);
                for (int z = cells.yMin; z < cells.yMax; z++) for (int x = cells.xMin; x < cells.xMax; x++)
                {
                    int index=z*grid.Width+x;var cell=new Vector2Int(x,z);byte id=(byte)grid.Habitat.BiomeAt(cell);
                    if(!initial&&pixels[index].r==id)continue;
                    pixels[index]=new Color32(id,0,0,255);minimum=Vector2Int.Min(minimum,cell);maximum=Vector2Int.Max(maximum,cell);
                }
                if(maximum.x>=0){biomeMap.SetPixels32(pixels);biomeMap.Apply(false,false);blends.Update(minimum,maximum);}
                habitatRevision = grid.Habitat.Revision;
            }
            // Painting updates only the small ID texture: no collider cooking or mesh allocation.
            if (terrainRevision != currentTerrain || floorRevision != grid.Habitat.FloorRevision)
            {
                var region = floorRevision == grid.Habitat.FloorRevision ? grid.Terrain?.EditedCellsSince(terrainRevision) : null;
                int index = 0;
                for (int z = 0; z < grid.Depth; z += 16) for (int x = 0; x < grid.Width; x += 16)
                {
                    var chunk = chunks[index++];
                    if (region.HasValue && !region.Value.Overlaps(new RectInt(x,z,16,16))) continue;
                    chunk.Set(GroundMeshBuilder.Surface(grid, x, z, Math.Min(16, grid.Width-x), Math.Min(16, grid.Depth-z), Vector3.zero, .012f));
                }
                terrainRevision = currentTerrain;
                floorRevision = grid.Habitat.FloorRevision;
            }
        }
        private void BindBlends(){material.SetTexture("_BiomeWeights0",blends.First);material.SetTexture("_BiomeWeights1",blends.Second);}
        public void RefreshVisualSettings()
        {
            if(blends.Configure(art!=null?art.biomeBorderBlend:1.6f,art!=null?art.biomeBlendPixelsPerTile:4))
            {BindBlends();blends.Update(Vector2Int.zero,new Vector2Int(grid.Width-1,grid.Depth-1));}
            float nextWarp=art!=null?Mathf.Clamp(art.biomeBlendWarp,0,.5f):.28f,nextScale=art!=null?Mathf.Max(.5f,art.biomeBlendNoiseScale):5;
            if(warp==nextWarp&&noiseScale==nextScale)return;warp=nextWarp;noiseScale=nextScale;
            material.SetFloat("_BiomeWarp",warp);material.SetFloat("_BiomeNoiseScale",noiseScale);
        }
        private void RefreshWater()
        {
            var groups = new Dictionary<Vector2Int, List<Vector2Int>>();
            foreach (var cell in grid.Habitat.WaterSurfaceCells)
            {
                var key = new Vector2Int(cell.x / 16, cell.y / 16);
                if (!groups.TryGetValue(key, out var cells)) groups.Add(key, cells = new List<Vector2Int>());
                cells.Add(cell);
            }
            foreach (var pair in waterChunks) if (!groups.ContainsKey(pair.Key)) pair.Value.gameObject.SetActive(false);
            foreach (var group in groups)
            {
                if (!waterChunks.TryGetValue(group.Key, out var chunk))
                {
                    var item = new GameObject("Pond water [" + group.Key.x + ", " + group.Key.y + "]",
                        typeof(MeshFilter), typeof(MeshRenderer), typeof(RuntimeGroundMesh)) { layer = 2 };
                    item.transform.SetParent(root.transform, false);
                    var renderer = item.GetComponent<MeshRenderer>(); renderer.sharedMaterial = waterMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    waterChunks.Add(group.Key, chunk = item.GetComponent<RuntimeGroundMesh>());
                }
                var vertices = new List<Vector3>(); var triangles = new List<int>();
                foreach (var cell in group.Value)
                {
                    var a = grid.Origin + new Vector3(cell.x * grid.CellSize, 0, cell.y * grid.CellSize);
                    a.y = grid.Habitat.WaterLevel(cell);
                    GroundMeshBuilder.AddQuad(vertices, triangles, a, a + Vector3.forward * grid.CellSize,
                        a + new Vector3(grid.CellSize, 0, grid.CellSize), a + Vector3.right * grid.CellSize);
                }
                chunk.gameObject.SetActive(true); chunk.Set(GroundMeshBuilder.Finish(chunk.name, vertices, triangles));
            }
            waterRevision = grid.Habitat.WaterRevision;
        }
        public void Dispose()
        {
            if (root != null) UnityEngine.Object.Destroy(root);
            UnityEngine.Object.Destroy(material); UnityEngine.Object.Destroy(biomeMap);
            blends.Dispose();
            UnityEngine.Object.Destroy(waterMaterial);
        }
    }
}
