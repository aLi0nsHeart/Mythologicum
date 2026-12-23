using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class PathConstruction
    {
        private readonly Dictionary<SavedAquariumTunnel,GameObject> tunnelViews=new Dictionary<SavedAquariumTunnel,GameObject>();
        public Func<SavedAquariumTunnel,bool> CanRemoveTunnel {get;set;}
        public bool TryPlaceTunnel(SavedAquariumTunnel plan,bool restoring=false)
        {
            if(!grid.Tunnels.Add(plan,restoring))return false;
            var record=grid.Tunnels.At(plan.cells[0]);var root=new GameObject("Underwater tunnel");root.transform.SetParent(parent,false);
            var settings=AquariumAttractionDefinition.Current;float size=grid.CellSize,height=record.height;
            var glass=new Color(.3f,.65f,.75f,settings.glassOpacity);var frame=settings.frameColor;
            void Part(Transform owner,string name,Vector3 p,Vector3 s,bool transparent=false)
                =>AquariumAttractionVisuals.Part(owner,name,p,s,transparent?AttractionVisuals.ViewingGlassMaterial():material,transparent?glass:frame);
            foreach(var cell in record.cells)
            {
                var tile=new GameObject("Tunnel path ["+cell.x+", "+cell.y+"]");tile.transform.SetParent(root.transform,false);tile.transform.position=grid.CellCenter(cell);
                var collider=tile.AddComponent<BoxCollider>();collider.isTrigger=true;collider.size=new Vector3(size,height,size);collider.center=Vector3.up*(height*.5f);
                Part(tile.transform,"Walkway",Vector3.up*.04f,new Vector3(size,.08f,size));
                Part(tile.transform,"Glass roof",Vector3.up*height,new Vector3(size,.05f,size),true);
                foreach(var dir in new[]{Vector2Int.right,Vector2Int.left,Vector2Int.up,Vector2Int.down})
                {
                    if(grid.Tunnels.At(cell+dir)==record)continue;
                    var p=new Vector3(dir.x*size*.5f,height*.5f,dir.y*size*.5f);
                    Part(tile.transform,"Tunnel glazing",p,new Vector3(dir.x!=0?.04f:size,height,dir.y!=0?.04f:size),true);
                }
                for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                    Part(tile.transform,"Brass rib",new Vector3(x*size*.48f,height*.5f,z*size*.48f),new Vector3(.06f,height,.06f));
            }
            void Stairs(FenceEdge edge,Vector2Int water)
            {
                var bank=edge.CellA==water?edge.CellB:edge.CellA;var a=grid.CellCenter(bank);var b=grid.CellCenter(water);
                var shaft=new GameObject("Sealed tunnel stairwell").transform;shaft.SetParent(root.transform,false);
                var across=(b-a);across.y=0;var turn=Quaternion.LookRotation(across);
                for(int i=0;i<20;i++)
                {
                    float t=(i+.5f)/20;var step=AquariumAttractionVisuals.Part(shaft,"Stair",shaft.InverseTransformPoint(Vector3.Lerp(a,b,t)),new Vector3(size*.75f,.08f,size/20),material,frame);step.rotation=turn;
                }
                // Glass stairwell encloses the full vertical cut; its fence remains intact.
                float low=Mathf.Min(a.y,b.y),high=Mathf.Max(a.y,b.y)+height;
                for(int side=-1;side<=1;side+=2)
                {var p=(a+b)*.5f;p.y=(low+high)*.5f;p+=turn*Vector3.right*(side*size*.42f);
                    var wall=AquariumAttractionVisuals.Part(shaft,"Stairwell glass",shaft.InverseTransformPoint(p),new Vector3(.05f,high-low,size),AttractionVisuals.ViewingGlassMaterial(),glass);wall.rotation=turn;}
            }
            Stairs(record.First,record.cells[0]);Stairs(record.Second,record.cells[record.cells.Count-1]);
            tunnelViews.Add(record,root);
            root.AddComponent<DemolitionTarget>().Initialize(ConstructionSite.Path(record.cells[0]),
                () => { grid.Tunnels.Remove(record); tunnelViews.Remove(record); }, () => CanRemoveTunnel?.Invoke(record) ?? true);
            return true;
        }
        public bool TryRemoveTunnel(SavedAquariumTunnel record)=>record!=null&&tunnelViews.TryGetValue(record,out var root)&&root.GetComponent<DemolitionTarget>().Demolish();
    }
}
