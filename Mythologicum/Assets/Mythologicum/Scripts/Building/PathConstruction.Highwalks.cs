using System;
using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    public sealed partial class PathConstruction
    {
        private readonly Dictionary<SavedHighwalk,GameObject> highwalkViews=new Dictionary<SavedHighwalk,GameObject>();
        public Func<SavedHighwalk,bool> CanRemoveHighwalk {get;set;}
        public bool TryPlaceHighwalk(SavedHighwalk plan,bool restoring=false)
        {
            if(!grid.Highwalks.Add(plan,restoring))return false;
            var record=grid.Highwalks.At(plan.cells[0]);var root=new GameObject("Highwalk");root.transform.SetParent(parent,false);
            var settings=HighwalkDefinition.Current;float size=grid.CellSize;
            void Part(Transform owner,string name,Vector3 position,Vector3 scale,Color color)
                =>AquariumAttractionVisuals.Part(owner,name,position,scale,material,color);
            foreach(var cell in record.cells)
            {
                var tile=new GameObject("Highwalk ["+cell.x+", "+cell.y+"]");tile.transform.SetParent(root.transform,false);
                tile.transform.position=grid.Highwalks.Position(cell,0);
                var hit=tile.AddComponent<BoxCollider>();hit.isTrigger=true;hit.size=new Vector3(size,settings.railingHeight,size);hit.center=Vector3.up*settings.railingHeight*.5f;
                Part(tile.transform,"Timber deck",Vector3.down*settings.deckThickness*.5f,new Vector3(size,settings.deckThickness,size),settings.deckColor);
                foreach(var dir in new[]{Vector2Int.right,Vector2Int.left,Vector2Int.up,Vector2Int.down})
                {
                    var next=cell+dir;
                    bool end=(cell==record.cells[0]&&next==record.firstBank)||(cell==record.cells[record.cells.Count-1]&&next==record.secondBank);
                    if(end||grid.Highwalks.CanCross(cell,next))continue;
                    var center=new Vector3(dir.x*size*.48f,settings.railingHeight,dir.y*size*.48f);
                    Part(tile.transform,"Guard rail",center,new Vector3(dir.x==0?size:.06f,.06f,dir.y==0?size:.06f),settings.structureColor);
                }
                float height=Mathf.Max(0,record.level-grid.CellCenter(cell).y);
                for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                    Part(tile.transform,"Support stilt",new Vector3(x*size*.43f,-height*.5f,z*size*.43f),new Vector3(settings.stiltWidth,height,settings.stiltWidth),settings.structureColor);
            }
            void Stairs(Vector2Int bank,Vector2Int inside)
            {
                var a=grid.CellCenter(bank);var b=grid.Highwalks.Position(inside,0);var direction=b-a;direction.y=0;
                var rotation=Quaternion.LookRotation(direction);int steps=Mathf.Max(12,Mathf.CeilToInt((b.y-a.y)/.22f));
                for(int i=0;i<steps;i++)
                {
                    var position=Vector3.Lerp(a,b,(i+.5f)/steps);var step=AquariumAttractionVisuals.Part(root.transform,"Highwalk stair",position,new Vector3(size*.75f,.08f,size/steps*1.1f),material,settings.deckColor);step.rotation=rotation;
                }
                for(int side=-1;side<=1;side+=2)
                {
                    var offset=rotation*Vector3.right*(side*size*.4f);var bottom=a+offset+Vector3.up*settings.railingHeight;var top=b+offset+Vector3.up*settings.railingHeight;
                    var rail=AquariumAttractionVisuals.Part(root.transform,"Stair handrail",(bottom+top)*.5f,new Vector3(.06f,.06f,Vector3.Distance(bottom,top)),material,settings.structureColor);rail.rotation=Quaternion.LookRotation(top-bottom);
                }
            }
            Stairs(record.firstBank,record.cells[0]);Stairs(record.secondBank,record.cells[record.cells.Count-1]);
            highwalkViews.Add(record,root);
            root.AddComponent<DemolitionTarget>().Initialize(ConstructionSite.Path(record.cells[0]),
                () => { grid.Highwalks.Remove(record); highwalkViews.Remove(record); }, () => CanRemoveHighwalk?.Invoke(record) ?? true);
            return true;
        }
        public bool TryRemoveHighwalk(SavedHighwalk record)=>record!=null&&highwalkViews.TryGetValue(record,out var root)&&root.GetComponent<DemolitionTarget>().Demolish();
    }
}
