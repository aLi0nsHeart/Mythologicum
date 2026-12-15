using System;
using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    public sealed partial class VisitorWorld
    {
        private int admissionEntranceIndex,baseActorLimit,lastVisitorCapacity=-1;
        private readonly Dictionary<Vector2Int,VisitorArrivalPaths> entrancePaths=new Dictionary<Vector2Int,VisitorArrivalPaths>();
        private readonly Stack<VisitorArrivalPaths> spareEntrancePaths=new Stack<VisitorArrivalPaths>();
        private readonly List<Vector2Int> obsoleteEntrancePaths=new List<Vector2Int>();
        private VisitorArrivalPaths PathsFromEntrance(Vector2Int cell)
            =>buildings.Entrance!=null&&buildings.Entrance.Footprint.AccessCell==cell?arrivalPaths:entrancePaths[cell];
        private void PrepareEntrancePaths()
        {
            using var sample=PathPreparationProfile.Auto();
            obsoleteEntrancePaths.Clear();
            foreach(var pair in entrancePaths)if(buildings.ExitAt(pair.Key)==null||buildings.Entrance?.Footprint.AccessCell==pair.Key)obsoleteEntrancePaths.Add(pair.Key);
            foreach(var cell in obsoleteEntrancePaths){spareEntrancePaths.Push(entrancePaths[cell]);entrancePaths.Remove(cell);}
            int budget=Mathf.Max(1,Definition.arrivalPathCellsPerFrame/Mathf.Max(1,buildings.OpenEntranceCount));
            foreach(var entry in buildings.Entrances)
            {
                if(!entry.IsOpen)continue;var cell=entry.Footprint.AccessCell;
                if(entry!=buildings.Entrance&&!entrancePaths.ContainsKey(cell))entrancePaths.Add(cell,spareEntrancePaths.Count>0?spareEntrancePaths.Pop():new VisitorArrivalPaths(grid,fences,navigation));
                PathsFromEntrance(cell).Prepare(cell,budget);
            }
        }
        public int MaximumVisitors
        {
            get
            {
                if(!grid.CityPark)return Definition.maximumVisitors;
                int count=buildings.OpenEntranceCount;if(count==0)return 0;
                return (int)Math.Min(int.MaxValue,(long)Math.Max(0,Definition.maximumVisitors)*(1L<<Math.Min(20,count-1)));
            }
        }
        private ParkBuildingRecord AdmissionEntrance()
        {
            var entries=buildings.Entrances;
            for(int i=0;i<entries.Count;i++)
            {int index=(admissionEntranceIndex+i)%entries.Count;if(entries[index].IsOpen){admissionEntranceIndex=(index+1)%entries.Count;return entries[index];}}
            return null;
        }
        private float EntranceAcceptance()
        {
            float sum=0;int count=0;
            foreach(var entry in buildings.Entrances)if(entry.IsOpen){sum+=Reputation.PriceAcceptance(entry.Price);count++;}
            return count==0?0:sum/count;
        }
        private bool RouteToExit(VisitorAgent guest)
        {
            ParkBuildingRecord nearest=null;float best=float.MaxValue;
            foreach(var entry in buildings.Entrances)
            {
                if(!entry.IsOpen)continue;
                float distance=(grid.CellCenter(entry.Footprint.AccessCell)-guest.Actor.transform.position).sqrMagnitude;
                if(distance<best){best=distance;nearest=entry;}
            }
            if(nearest!=null&&SetRoute(guest,nearest.Footprint.AccessCell))return true;
            foreach(var entry in buildings.Entrances)if(entry!=nearest&&entry.IsOpen&&SetRoute(guest,entry.Footprint.AccessCell))return true;
            return false;
        }
        private void UpdateAdmissionCapacity()
        {
            PrepareEntrancePaths();
            if(!grid.CityPark)return;int capacity=MaximumVisitors;if(lastVisitorCapacity==capacity)return;lastVisitorCapacity=capacity;
            long limit=(long)baseActorLimit+Math.Max(0,capacity-Definition.maximumVisitors);
            creatures.PopulationLimit=(int)Math.Min(int.MaxValue,Math.Max(creatures.Population,limit));
        }
    }
}
