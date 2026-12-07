using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Mythologicum
{
    [Serializable] public sealed class SavedAquariumTunnel
    {
        public Vector2Int first, second;
        public bool firstAlongX, secondAlongX;
        public float height;
        public List<Vector2Int> cells = new List<Vector2Int>();
        public FenceEdge First => new FenceEdge(first,firstAlongX);
        public FenceEdge Second => new FenceEdge(second,secondAlongX);
        public SavedAquariumTunnel Copy() => new SavedAquariumTunnel {first=first,second=second,firstAlongX=firstAlongX,secondAlongX=secondAlongX,height=height,cells=new List<Vector2Int>(cells)};
    }

    /// <summary>A sealed visitor path layer on the tank floor. It never opens an animal fence edge.</summary>
    public sealed class AquariumTunnelLayout
    {
        private readonly SquareBuildGrid grid;
        private FenceLayout fences;
        private readonly List<SavedAquariumTunnel> records=new List<SavedAquariumTunnel>();
        private readonly Dictionary<Vector2Int,SavedAquariumTunnel> owners=new Dictionary<Vector2Int,SavedAquariumTunnel>();
        public IReadOnlyList<SavedAquariumTunnel> Records=>records;
        public float MinimumWaterDepth {get;set;}=2.6f;
        public AquariumTunnelLayout(SquareBuildGrid grid){this.grid=grid;}
        internal void Bind(FenceLayout layout)=>fences=layout;
        public bool Contains(Vector2Int cell)=>owners.ContainsKey(cell);
        public SavedAquariumTunnel At(Vector2Int cell)=>owners.TryGetValue(cell,out var value)?value:null;
        public bool Uses(FenceEdge edge)=>records.Any(r=>r.First.Equals(edge)||r.Second.Equals(edge));
        public bool BankReserved(Vector2Int cell)=>records.Any(r=>Bank(r.First,r.cells[0])==cell||Bank(r.Second,r.cells[r.cells.Count-1])==cell);
        public bool TryBank(FenceEdge edge,out Vector2Int bank,out Vector2Int water)
        {
            bank=water=default;
            if(fences==null||!fences.HasFence(edge)||fences.KindAt(edge)!=FenceKind.Aquarium||fences.IsGate(edge)||fences.HasWindow(edge)
                ||!grid.Contains(edge.CellA)||!grid.Contains(edge.CellB)||grid.Habitat.IsWater(edge.CellA)==grid.Habitat.IsWater(edge.CellB))return false;
            water=grid.Habitat.IsWater(edge.CellA)?edge.CellA:edge.CellB;bank=water==edge.CellA?edge.CellB:edge.CellA;
            return grid.ContentAt(bank)!=BuildCellContent.Building&&grid.GroundWalkable(bank,true);
        }
        private Vector2Int Bank(FenceEdge edge,Vector2Int water)=>edge.CellA==water?edge.CellB:edge.CellA;
        private bool Intact(SavedAquariumTunnel record)=>TryBank(record.First,out _,out var first)&&first==record.cells[0]
            &&TryBank(record.Second,out _,out var second)&&second==record.cells[record.cells.Count-1];
        public bool IsOpen(SavedAquariumTunnel record)=>record!=null&&Intact(record)
            &&grid.ContentAt(Bank(record.First,record.cells[0]))==BuildCellContent.Path
            &&grid.ContentAt(Bank(record.Second,record.cells[record.cells.Count-1]))==BuildCellContent.Path;
        public bool CanCross(Vector2Int from,Vector2Int to)
        {
            if(ConstructionRouteGraph.CellDistance(from,to)!=1)return false;
            var a=At(from);var b=At(to);
            if(a!=null&&a==b)
                return grid.Habitat.IsWater(from)&&grid.Habitat.IsWater(to)&&!fences.HasFence(Crossing(from,to));
            var record=a??b;if(record==null)return false;
            bool endpoint=(record.cells[0]==(a!=null?from:to)&&Bank(record.First,record.cells[0])==(a!=null?to:from))
                ||(record.cells[record.cells.Count-1]==(a!=null?from:to)&&Bank(record.Second,record.cells[record.cells.Count-1])==(a!=null?to:from));
            // Existing passengers can leave a closed tunnel; new entry requires both intact exits.
            return endpoint&&(a!=null||IsOpen(record));
        }
        public static FenceEdge Crossing(Vector2Int a,Vector2Int b)=>a.x!=b.x
            ?new FenceEdge(new Vector2Int(Math.Max(a.x,b.x),a.y),false):new FenceEdge(new Vector2Int(a.x,Math.Max(a.y,b.y)),true);
        public SavedAquariumTunnel Plan(FenceEdge first,FenceEdge second)
        {
            if(first.Equals(second)||Uses(first)||Uses(second)||!TryBank(first,out _,out var start)||!TryBank(second,out _,out var goal))return null;
            bool Available(Vector2Int cell)=>grid.IsAvailable(cell,true)&&grid.Habitat.HasTankFloor(cell)&&grid.Habitat.WaterDepth(cell)>=MinimumWaterDepth;
            IEnumerable<Vector2Int> Neighbors(Vector2Int cell)
            {
                foreach(var dir in new[]{Vector2Int.right,Vector2Int.up,Vector2Int.left,Vector2Int.down})
                {var next=cell+dir;if(Available(next)&&!fences.HasFence(Crossing(cell,next))&&Mathf.Abs(grid.CellCenter(cell).y-grid.CellCenter(next).y)<.1f)yield return next;}
            }
            var path=ConstructionRouteFinder.Find(start,goal,Neighbors,Available,ConstructionRouteGraph.CellDistance);
            return path.Count<2?null:new SavedAquariumTunnel{first=first.Start,firstAlongX=first.AlongX,second=second.Start,secondAlongX=second.AlongX,height=MinimumWaterDepth-.3f,cells=path};
        }
        public bool Add(SavedAquariumTunnel data,bool restoring=false)
        {
            if(data?.cells==null||data.cells.Count<2||data.cells.Count>grid.Width*grid.Depth||records.Any(r=>r.First.Equals(data.First)||r.Second.Equals(data.First)||r.First.Equals(data.Second)||r.Second.Equals(data.Second)))return false;
            float height=data.height==0?MinimumWaterDepth-.3f:data.height;
            if(float.IsNaN(height)||float.IsInfinity(height)||height<.5f)return false;
            var unique=new HashSet<Vector2Int>();
            for(int i=0;i<data.cells.Count;i++)
            {
                var cell=data.cells[i];
                if(!unique.Add(cell)||!grid.IsAvailable(cell,true)||!grid.Habitat.HasTankFloor(cell)
                    ||grid.Habitat.WaterDepth(cell)<height+.3f
                    ||i>0&&(ConstructionRouteGraph.CellDistance(data.cells[i-1],cell)!=1||fences.HasFence(Crossing(data.cells[i-1],cell))||Mathf.Abs(grid.CellCenter(data.cells[i-1]).y-grid.CellCenter(cell).y)>.1f))return false;
            }
            if(data.First.Equals(data.Second)||!Endpoint(data.First,data.cells[0])||!Endpoint(data.Second,data.cells[data.cells.Count-1])||!restoring&&!Intact(data))return false;
            var copy=data.Copy();copy.height=height;records.Add(copy);
            foreach(var cell in copy.cells){grid.TryOccupy(cell,BuildCellContent.Path,true);owners.Add(cell,copy);}grid.NotifyPhysicalChange();return true;
        }
        private bool Endpoint(FenceEdge edge,Vector2Int cell)=>fences.Contains(edge)&&(edge.CellA==cell||edge.CellB==cell)
            &&grid.Contains(Bank(edge,cell))&&!grid.Habitat.IsWater(Bank(edge,cell))&&grid.ContentAt(Bank(edge,cell))!=BuildCellContent.Building;
        public bool Remove(SavedAquariumTunnel record)
        {
            if(!records.Remove(record))return false;
            foreach(var cell in record.cells){owners.Remove(cell);grid.TryRemove(cell,BuildCellContent.Path);}grid.NotifyPhysicalChange();return true;
        }
        public List<SavedAquariumTunnel> Capture()=>records.Select(r=>r.Copy()).ToList();
        public void Restore(IEnumerable<SavedAquariumTunnel> saved)
        {if(saved!=null)foreach(var record in saved)if(!Add(record,true))throw new InvalidDataException(Loc.Text("aquarium.tunnel.invalid_save"));}
    }
}
