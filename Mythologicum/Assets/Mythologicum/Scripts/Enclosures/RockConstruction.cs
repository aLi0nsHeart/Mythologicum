using System;
using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    [Serializable] public sealed class SavedRockVisual
    {
        public Vector2Int cell;
        public string prefab;
    }

    /// <summary>One-cell obstacles with a seeded natural model or a player-selected variant.</summary>
    public sealed class RockConstruction : IDisposable
    {
        private readonly SquareBuildGrid grid;
        private readonly Transform parent;
        private readonly Material material;
        private readonly int seed;
        private readonly GameObject[] models;
        private readonly Predicate<Vector2Int> occupied;
        private readonly Dictionary<Vector2Int,GameObject> rocks=new Dictionary<Vector2Int,GameObject>();
        private readonly Dictionary<Vector2Int,string> selections=new Dictionary<Vector2Int,string>();
        public int Variant { get; private set; }
        public int VariantCount => Math.Max(1,models?.Length ?? 0);
        public void NextVariant() => Variant = (Variant+1)%VariantCount;
        private bool disposed;
        public event Action Changed;
        public RockConstruction(SquareBuildGrid grid,Transform parent,Material material,int seed=0,Predicate<Vector2Int> occupied=null)
        {
            this.grid=grid;this.parent=parent;this.material=material;this.seed=seed;this.occupied=occupied;
            models=Resources.Load<VegetationDefinition>("Environment/Vegetation")?.rocks;
        }
        public bool Occupies(Vector2Int cell)=>rocks.ContainsKey(cell);
        internal bool TryRemove(Vector2Int cell)=>rocks.TryGetValue(cell,out var root)&&root.GetComponent<DemolitionTarget>().Demolish();
        public bool CanPlace(Vector2Int cell)=>CanPlace(new SceneryAnchor(cell));
        public bool CanPlace(SceneryAnchor anchor)
        {
            var cell=anchor.Cell;
            if(!grid.Scenery.Available(anchor))return false;
            if(disposed||!grid.IsAvailable(cell)||Occupies(cell)||(occupied?.Invoke(cell)??false))return false;
            if(anchor.AtVertex)return SceneryPlacement.Clear(grid,anchor,new Vector3(grid.CellSize*.76f,1.3f,grid.CellSize*.76f));
            return !Physics.CheckBox(grid.CellCenter(cell)+Vector3.up*.65f,
                new Vector3(grid.CellSize*.38f,.64f,grid.CellSize*.38f),Quaternion.identity,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }
        public bool TryPlace(Vector2Int cell)=>TryPlace(new SceneryAnchor(cell));
        public bool TryPlaceSelected(SceneryAnchor anchor) => TryPlace(anchor, models?.Length > 0 ? models[Variant].name : null);
        public bool TryPlace(SceneryAnchor anchor, string prefab=null)
        {
            var cell=anchor.Cell;Physics.SyncTransforms();if(!CanPlace(anchor))return false;
            grid.Scenery.Add(SceneryKind.Rock,anchor);
            var root=new GameObject($"Rock [{cell.x}, {cell.y}]",typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider),typeof(RuntimeGroundMesh));
            root.transform.SetParent(parent,false);root.transform.position=grid.CellCenter(cell);
            root.GetComponent<MeshRenderer>().sharedMaterial=material;
            root.GetComponent<MeshCollider>().convex=true;
            var block=new MaterialPropertyBlock();
            float tint=NatureGeneration.Hash(cell.x,cell.y,seed+29);
            var color=Color.Lerp(new Color(.35f,.37f,.34f),new Color(.58f,.53f,.45f),tint);
            block.SetColor("_BaseColor",color);block.SetColor("_Color",color);root.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            int variant = string.IsNullOrEmpty(prefab) || models == null ? -1 : Array.FindIndex(models,m=>m && m.name==prefab);
            if(variant>=0)selections.Add(cell,prefab);
            rocks.Add(cell,root);Rebuild(cell,root,true,variant);
            root.AddComponent<DemolitionTarget>().Initialize(()=>{rocks.Remove(cell);selections.Remove(cell);grid.Scenery.Remove(SceneryKind.Rock,cell);Changed?.Invoke();});
            Changed?.Invoke();return true;
        }
        public void CreateVisual(Transform parent,Vector2Int cell)
        {
            var root=new GameObject("Rock preview",typeof(MeshFilter),typeof(MeshRenderer),typeof(RuntimeGroundMesh));root.transform.SetParent(parent,false);
            root.GetComponent<MeshRenderer>().sharedMaterial=material;Rebuild(cell,root,false,Variant);
        }
        private void Rebuild(Vector2Int cell,GameObject root,bool place=true,int variant=-1)
        {
            if(place)root.transform.position=grid.Scenery.Get(SceneryKind.Rock,cell).Position(grid);
            float height=.65f+NatureGeneration.Hash(cell.x,cell.y,seed+137)*.85f;
            if (place) grid.Scenery.SetStoneTop(cell,height);
            float radius=grid.CellSize*(.28f+.09f*NatureGeneration.Hash(cell.x,cell.y,seed+149));
            float yaw=NatureGeneration.Hash(cell.x,cell.y,seed+163)*(float)(Math.PI*2);
            // Keep the lightweight terrain-fitted collision hull for navigation and demolition.
            if (models != null && models.Length > 0 && root.transform.childCount == 0)
            {
                int index = variant>=0 ? variant : Mathf.Min(models.Length - 1, (int)(NatureGeneration.Hash(cell.x, cell.y, seed + 191) * models.Length));
                var art = UnityEngine.Object.Instantiate(models[index], root.transform, false);
                var size = art.GetComponent<MeshFilter>().sharedMesh.bounds.size;
                float span = 2 * radius / Mathf.Max(size.x, size.z, .01f);
                art.transform.localScale = new Vector3(span, (height + .14f) / Mathf.Max(.01f, size.y), span);
                art.transform.localRotation = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0);
                art.transform.localPosition = Vector3.down * .14f;
                root.GetComponent<MeshRenderer>().enabled = false;
                if (!place) return;
            }
            var vertices=new List<Vector3>();var triangles=new List<int>();
            var bottom=new Vector3[6];var middle=new Vector3[6];
            for(int i=0;i<6;i++)
            {
                float angle=yaw+i*(float)(Math.PI/3);
                float r=radius*(.82f+.18f*NatureGeneration.Hash(cell.x+i,cell.y,seed+181));
                var p=new Vector3((float)Math.Cos(angle)*r,0,(float)Math.Sin(angle)*r);
                float floor=grid.GroundHeight(root.transform.position+p)-root.transform.position.y;
                bottom[i]=new Vector3(p.x*.8f,floor-.08f,p.z*.8f);
                middle[i]=new Vector3(p.x,floor+height*(.32f+.13f*NatureGeneration.Hash(cell.x+i,cell.y,seed+193)),p.z);
            }
            var top=new Vector3(radius*.12f,height,-radius*.13f);var basePoint=new Vector3(0,-.08f,0);
            var centre=new Vector3(0,height*.4f,0);
            void Triangle(Vector3 a,Vector3 b,Vector3 c)
            {
                if(Vector3.Dot(Vector3.Cross(b-a,c-a),(a+b+c)/3-centre)<0){var temporary=b;b=c;c=temporary;}
                int index=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);triangles.Add(index);triangles.Add(index+1);triangles.Add(index+2);
            }
            for(int i=0;i<6;i++)
            {
                int next=(i+1)%6;
                Triangle(basePoint,bottom[next],bottom[i]);
                Triangle(bottom[i],bottom[next],middle[next]);Triangle(bottom[i],middle[next],middle[i]);
                Triangle(middle[i],middle[next],top);
            }
            root.GetComponent<RuntimeGroundMesh>().Set(GroundMeshBuilder.Finish("Natural rock",vertices,triangles));
        }
        public void RefreshTerrain(RectInt? area = null)
        {
            foreach (var pair in rocks)
                if (!area.HasValue || area.Value.Contains(pair.Key)) Rebuild(pair.Key, pair.Value);
        }
        public List<Vector2Int> Capture()=>new List<Vector2Int>(rocks.Keys);
        public List<SavedRockVisual> CaptureVisuals()
        {
            var result=new List<SavedRockVisual>(selections.Count);
            foreach(var pair in selections)result.Add(new SavedRockVisual{cell=pair.Key,prefab=pair.Value});
            return result;
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            foreach(var root in rocks.Values)
            {
                if(root==null)continue;foreach(var collider in root.GetComponentsInChildren<Collider>())collider.enabled=false;
                UnityEngine.Object.Destroy(root);
            }
            bool changed=rocks.Count>0;foreach(var cell in rocks.Keys)grid.Scenery.Remove(SceneryKind.Rock,cell);rocks.Clear();selections.Clear();if(changed)Changed?.Invoke();
        }
    }
}
