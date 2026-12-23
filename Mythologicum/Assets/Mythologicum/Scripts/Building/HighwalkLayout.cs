using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Mythologicum
{
    [Serializable] public sealed class SavedHighwalk
    {
        public Vector2Int first,second,firstBank,secondBank;
        public bool firstAlongX,secondAlongX;
        public float level;
        public List<Vector2Int> cells=new List<Vector2Int>();
        public FenceEdge First=>new FenceEdge(first,firstAlongX);
        public FenceEdge Second=>new FenceEdge(second,secondAlongX);
        public SavedHighwalk Copy()=>new SavedHighwalk{first=first,second=second,firstBank=firstBank,secondBank=secondBank,firstAlongX=firstAlongX,secondAlongX=secondAlongX,level=level,cells=new List<Vector2Int>(cells)};
    }
    /// <summary>Visitor deck authoring. Animals continue to navigate the world below it.</summary>
    public sealed class HighwalkLayout
    {
        private static readonly Vector2Int[] directions={Vector2Int.right,Vector2Int.up,Vector2Int.left,Vector2Int.down};
        private readonly SquareBuildGrid grid;
        private FenceLayout fences;
        private readonly List<SavedHighwalk> records=new List<SavedHighwalk>();
        private readonly Dictionary<Vector2Int,SavedHighwalk> owners=new Dictionary<Vector2Int,SavedHighwalk>();
        private readonly Dictionary<Vector2Int,int> indices=new Dictionary<Vector2Int,int>();
        public IReadOnlyList<SavedHighwalk> Records=>records;
        public Predicate<Vector2Int> Clearance {get;set;}
        public HighwalkLayout(SquareBuildGrid grid)=>this.grid=grid;
        internal void Bind(FenceLayout value)=>fences=value;
        public bool Contains(Vector2Int cell)=>owners.ContainsKey(cell);
        public bool ProtectsTerrainNode(int x,int z)
        {
            for(int dx=-1;dx<=0;dx++)for(int dz=-1;dz<=0;dz++)if(Contains(new Vector2Int(x+dx,z+dz)))return true;
            foreach(var record in records)
                if(x>=record.firstBank.x&&x<=record.firstBank.x+1&&z>=record.firstBank.y&&z<=record.firstBank.y+1
                    ||x>=record.secondBank.x&&x<=record.secondBank.x+1&&z>=record.secondBank.y&&z<=record.secondBank.y+1)return true;
            return false;
        }
        public SavedHighwalk At(Vector2Int cell)=>owners.TryGetValue(cell,out var value)?value:null;
        public bool Uses(FenceEdge edge)=>records.Any(r=>r.First.Equals(edge)||r.Second.Equals(edge));
        public bool TryBank(FenceEdge edge,out Vector2Int bank,out Vector2Int inside)
        {
            bank=inside=default;
            if(fences==null||!fences.HasFence(edge)||fences.IsGate(edge)||fences.HasWindow(edge)||!grid.Contains(edge.CellA)||!grid.Contains(edge.CellB))return false;
            bool a=grid.IsPublicPath(edge.CellA)&&!Contains(edge.CellA)&&!grid.Tunnels.Contains(edge.CellA);
            bool b=grid.IsPublicPath(edge.CellB)&&!Contains(edge.CellB)&&!grid.Tunnels.Contains(edge.CellB);
            if(a==b)return false;
            bank=a?edge.CellA:edge.CellB;inside=a?edge.CellB:edge.CellA;
            return grid.ContentAt(inside)!=BuildCellContent.Building;
        }
        private bool Available(Vector2Int cell)=>grid.Contains(cell)&&grid.ContentAt(cell)==BuildCellContent.Empty&&!Contains(cell)&&!grid.Tunnels.Contains(cell)&&(Clearance==null||Clearance(cell));
        public SavedHighwalk Plan(FenceEdge first,FenceEdge second)
        {
            if(first.Equals(second)||Uses(first)||Uses(second)||!TryBank(first,out var bankA,out var start)||!TryBank(second,out var bankB,out var goal))return null;
            IEnumerable<Vector2Int> Neighbors(Vector2Int cell)
            {foreach(var direction in directions){var next=cell+direction;if(Available(next)&&!fences.HasFence(AquariumTunnelLayout.Crossing(cell,next)))yield return next;}}
            var path=ConstructionRouteFinder.Find(start,goal,Neighbors,Available,ConstructionRouteGraph.CellDistance);
            if(path.Count<2||path.Count>HighwalkDefinition.Current.maximumTiles)return null;
            float high=Mathf.Max(grid.CellCenter(bankA).y,grid.CellCenter(bankB).y);
            foreach(var cell in path)high=Mathf.Max(high,grid.CameraSurfaceHeight(grid.CellCenter(cell)));
            return new SavedHighwalk{first=first.Start,firstAlongX=first.AlongX,second=second.Start,secondAlongX=second.AlongX,
                firstBank=bankA,secondBank=bankB,level=high+HighwalkDefinition.Current.clearance,cells=path};
        }
        public bool IsOpen(SavedHighwalk record)=>record!=null&&fences.HasFence(record.First)&&fences.HasFence(record.Second)
            &&!fences.IsGate(record.First)&&!fences.IsGate(record.Second)&&!fences.HasWindow(record.First)&&!fences.HasWindow(record.Second)&&grid.IsPublicPath(record.firstBank)&&grid.IsPublicPath(record.secondBank);
        public bool CanCross(Vector2Int from,Vector2Int to)
        {
            if(ConstructionRouteGraph.CellDistance(from,to)!=1)return false;
            var a=At(from);var b=At(to);
            if(a!=null&&a==b)return Mathf.Abs(indices[from]-indices[to])==1;
            var record=a??b;if(record==null)return false;
            var deck=a!=null?from:to;var bank=a!=null?to:from;
            bool endpoint=deck==record.cells[0]&&bank==record.firstBank||deck==record.cells[record.cells.Count-1]&&bank==record.secondBank;
            return endpoint&&(a!=null||IsOpen(record));
        }
        private bool ValidEnd(FenceEdge edge,Vector2Int inside,Vector2Int bank)=>fences.Contains(edge)
            &&(edge.CellA==inside&&edge.CellB==bank||edge.CellB==inside&&edge.CellA==bank)&&grid.Contains(bank)&&!Contains(bank)&&!grid.Tunnels.Contains(bank)
            &&grid.ContentAt(bank)!=BuildCellContent.Building;
        public bool Add(SavedHighwalk value,bool restoring=false)
        {
            if(value?.cells==null||value.cells.Count<2||value.cells.Count>grid.Width*grid.Depth||value.First.Equals(value.Second)
                ||Uses(value.First)||Uses(value.Second)||float.IsNaN(value.level)||float.IsInfinity(value.level))return false;
            var visited=new HashSet<Vector2Int>();
            for(int i=0;i<value.cells.Count;i++)
            {
                var cell=value.cells[i];
                if(!visited.Add(cell)||!Available(cell)||grid.CameraSurfaceHeight(grid.CellCenter(cell))>value.level-1
                    ||i>0&&(ConstructionRouteGraph.CellDistance(value.cells[i-1],cell)!=1||fences.HasFence(AquariumTunnelLayout.Crossing(value.cells[i-1],cell))))return false;
            }
            if(!ValidEnd(value.First,value.cells[0],value.firstBank)||!ValidEnd(value.Second,value.cells[value.cells.Count-1],value.secondBank)
                ||!restoring&&!IsOpen(value))return false;
            var copy=value.Copy();records.Add(copy);
            for(int i=0;i<copy.cells.Count;i++){var cell=copy.cells[i];owners.Add(cell,copy);indices.Add(cell,i);grid.TryOccupy(cell,BuildCellContent.Path,grid.Habitat.IsWater(cell));}
            grid.NotifyPhysicalChange();return true;
        }
        public bool Remove(SavedHighwalk record)
        {if(!records.Remove(record))return false;foreach(var cell in record.cells){owners.Remove(cell);indices.Remove(cell);grid.TryRemove(cell,BuildCellContent.Path);}grid.NotifyPhysicalChange();return true;}
        public List<SavedHighwalk> Capture()=>records.Select(r=>r.Copy()).ToList();
        public Vector3 Position(Vector2Int cell,float offset)
        {var point=grid.CellCenter(cell);var record=At(cell);if(record!=null)point.y=record.level;return point+Vector3.up*offset;}
        public Vector3 GroundSupport(SavedHighwalk record,Vector3 from,float offset)
        {Vector3 best=from;float nearest=float.MaxValue;foreach(var cell in record.cells){var point=grid.ActorPosition(cell,offset);float distance=(point-from).sqrMagnitude;if(distance<nearest){nearest=distance;best=point;}}return best;}
        public List<Vector3> DeckRoute(SavedHighwalk record,Vector3 from,Vector3 target,float offset)
        {
            var result=new List<Vector3>();
            int a=record.cells.IndexOf(grid.WorldToCell(from)),b=record.cells.IndexOf(grid.WorldToCell(target));
            if(a<0||b<0)return result;
            int direction=a<=b?1:-1;
            for(int index=a;index!=b;index+=direction)result.Add(Position(record.cells[index],offset));
            target.y=record.level+offset;result.Add(target);return result;
        }
    }
}
