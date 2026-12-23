using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Walkable enrichment, tracked separately from path and building occupancy.</summary>
    public sealed class TreeConstruction : IDisposable
    {
        private readonly SquareBuildGrid grid;
        private readonly EnvironmentGrid environment;
        private readonly Transform parent;
        private readonly Material trunkMaterial, leafMaterial;
        private readonly Dictionary<Vector2Int, GameObject> trees = new Dictionary<Vector2Int, GameObject>();
        private readonly Dictionary<Vector2Int,SavedTreeVisual> appearances=new Dictionary<Vector2Int,SavedTreeVisual>();
        private bool disposed;
        private readonly VegetationDefinition vegetation;
        private readonly System.Random random = new System.Random();

        public TreeConstruction(SquareBuildGrid grid, EnvironmentGrid environment, Transform parent, Material baseMaterial, VegetationDefinition vegetation = null)
        {
            this.grid = grid;
            this.environment = environment;
            this.parent = parent;
            this.vegetation = vegetation ?? Resources.Load<VegetationDefinition>("Environment/Vegetation");
            trunkMaterial = new Material(baseMaterial) { name = "Tree bark", color = new Color(0.36f, 0.22f, 0.12f) };
            leafMaterial = new Material(baseMaterial) { name = "Tree leaves", color = new Color(0.16f, 0.43f, 0.21f) };
        }

        public bool Occupies(Vector2Int cell) => trees.ContainsKey(cell);
        internal bool TryRemove(Vector2Int cell) => trees.TryGetValue(cell, out var root) && root.GetComponent<DemolitionTarget>().Demolish();
        public void RefreshTerrain(){foreach(var pair in trees)pair.Value.transform.position=grid.Scenery.Get(SceneryKind.Tree,pair.Key).Position(grid);}

        public bool CanPlace(Vector2Int cell)=>CanPlace(new SceneryAnchor(cell));
        public bool CanPlace(SceneryAnchor anchor)
        {
            var cell=anchor.Cell;
            if(!grid.Scenery.Available(anchor))return false;
            if (disposed || !grid.IsAvailable(cell) || Occupies(cell) || environment.TreesAt(cell) > 0
                || environment.GravestonesAt(cell) > 0 || environment.ScarecrowsAt(cell) > 0) return false;
            if(anchor.AtVertex)return SceneryPlacement.Clear(grid,anchor,new Vector3(1.6f,3,1.6f));
            return !Physics.CheckBox(grid.CellCenter(cell) + Vector3.up * 1.5f,
                new Vector3(Mathf.Max(0.01f, grid.CellSize / 2f - 0.08f), 1.49f,
                    Mathf.Max(0.01f, grid.CellSize / 2f - 0.08f)),
                Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        public bool TryPlace(Vector2Int cell,GameObject prefab=null,float height=3.4f,float yaw=0)=>TryPlace(new SceneryAnchor(cell),prefab,height,yaw);
        public bool TryPlace(SceneryAnchor anchor,GameObject prefab=null,float height=3.4f,float yaw=0)
        {
            var cell=anchor.Cell;
            Physics.SyncTransforms();
            if (!CanPlace(anchor) || !environment.AddTree(cell)) return false;
            grid.Scenery.Add(SceneryKind.Tree,anchor);
            var root = new GameObject($"Tree [{cell.x}, {cell.y}]");
            root.transform.SetParent(parent, false);
            root.transform.position = anchor.Position(grid);
            if(prefab!=null){nextPrefab=prefab;nextHeight=height;nextYaw=yaw;}
            CreateVisual(root.transform);
            float treeHeight=nextPrefab!=null?nextHeight:3f;
            environment.SetTreeHeight(cell, treeHeight);
            appearances[cell]=new SavedTreeVisual{cell=cell,prefab=nextPrefab!=null?nextPrefab.name:null,height=treeHeight,yaw=nextYaw};
            nextPrefab = null;
            var collider = root.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(1.6f, treeHeight, 1.6f);
            collider.center = Vector3.up * treeHeight/2;
            trees.Add(cell, root);
            root.AddComponent<DemolitionTarget>().Initialize(() =>
            {
                environment.RemoveTree(cell);
                trees.Remove(cell);
                appearances.Remove(cell);
                grid.Scenery.Remove(SceneryKind.Tree,cell);
            });
            return true;
        }

        private GameObject nextPrefab;
        private float nextHeight, nextYaw;

        public void CreateVisual(Transform parent)
        {
            if (nextPrefab!=null || vegetation != null && vegetation.trees != null && vegetation.trees.Length > 0)
            {
                if (nextPrefab == null)
                {
                    nextPrefab = vegetation.trees[random.Next(vegetation.trees.Length)];
                    nextHeight = vegetation.treeHeight * (0.9f + (float)random.NextDouble() * 0.2f);
                    nextYaw = (float)random.NextDouble() * 360f;
                }
                VegetationVisuals.Create(nextPrefab, parent, nextHeight,
                    nextYaw, true);
            }
            else
            {
                Part(parent, "Trunk", PrimitiveType.Cylinder, new Vector3(0f, 1f, 0f),
                    new Vector3(0.28f, 1f, 0.28f), trunkMaterial);
                Part(parent, "Canopy", PrimitiveType.Sphere, new Vector3(0f, 2.15f, 0f),
                    new Vector3(1.6f, 1.8f, 1.6f), leafMaterial);
            }
        }
        public int SeedBorder(TerrainArtDefinition art,int terrainSeed)
        {
            var settings=art.forest;
            if(settings==null||!settings.enabled||art.borderTrees==null||art.borderTrees.Length==0)return 0;
            var random=new System.Random(settings.seed^terrainSeed);int count=0;
            foreach(var cell in ForestBorderLayout.Cells(grid.Width,grid.Depth,settings.widthInCells,settings.density,settings.seed^terrainSeed))
            {
                if(!CanPlace(cell))continue;
                var prefab=art.borderTrees[random.Next(art.borderTrees.Length)];
                if(prefab!=null&&TryPlace(cell,prefab,Mathf.Lerp(settings.minimumHeight,settings.maximumHeight,(float)random.NextDouble()),(float)random.NextDouble()*360f))count++;
            }
            return count;
        }
        public List<SavedTreeVisual> CaptureVisuals()
        {
            var result=new List<SavedTreeVisual>();foreach(var a in appearances.Values)result.Add(new SavedTreeVisual{cell=a.cell,prefab=a.prefab,height=a.height,yaw=a.yaw});return result;
        }
        public bool RestoreTree(Vector2Int cell,SavedTreeVisual appearance)=>RestoreTree(new SceneryAnchor(cell),appearance);
        public bool RestoreTree(SceneryAnchor anchor,SavedTreeVisual appearance)
        {
            GameObject prefab=null;
            if(appearance!=null&&vegetation?.trees!=null)foreach(var choice in vegetation.trees)if(choice!=null&&choice.name==appearance.prefab){prefab=choice;break;}
            return TryPlace(anchor,prefab,appearance?.height??3.4f,appearance?.yaw??0);
        }

        private static void Part(Transform parent, string name, PrimitiveType primitive, Vector3 position,
            Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Collider>().enabled = false;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var pair in trees)
            {
                environment.RemoveTree(pair.Key);
                grid.Scenery.Remove(SceneryKind.Tree,pair.Key);
                if (pair.Value != null) UnityEngine.Object.Destroy(pair.Value);
            }
            trees.Clear();
            appearances.Clear();
            UnityEngine.Object.Destroy(trunkMaterial);
            UnityEngine.Object.Destroy(leafMaterial);
        }
    }
}
