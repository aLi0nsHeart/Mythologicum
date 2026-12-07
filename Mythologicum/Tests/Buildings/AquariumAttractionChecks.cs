using System;
using System.Linq;
using Mythologicum;
using UnityEngine;

public static class AquariumAttractionChecks
{
    private static int checks;
    private static Vector2Int C(int x,int y)=>new Vector2Int(x,y);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;}
    public static void Main()
    {
        var grid=new SquareBuildGrid(Vector3.zero,2,20,20);var fences=new FenceLayout(grid);
        var pool=Enumerable.Range(5,8).SelectMany(x=>Enumerable.Range(5,8).Select(y=>C(x,y))).ToArray();
        Check(grid.Habitat.TryApplyTankWaterSurfaces(pool.Select(c=>new WaterSurfaceEdit(c,true,0)).ToArray(),out _,-4),"Flat bottomed tank created");
        var first=new FenceEdge(C(5,8),false);var second=new FenceEdge(C(13,8),false);
        Check(fences.TryAdd(first,FenceKind.Aquarium)&&fences.TryAdd(second,FenceKind.Aquarium),"Two aquarium walls available");
        var plan=grid.Tunnels.Plan(first,second);
        Check(plan!=null&&plan.cells.Count==8&&plan.cells.First()==C(5,8)&&plan.cells.Last()==C(12,8),"Wall-to-wall route covers the actual tank floor");
        Check(grid.Tunnels.Add(plan),"Tunnel transaction occupies water path cells");
        Check(pool.Where(c=>c.y==8).All(grid.Tunnels.Contains)&&grid.Habitat.IsWater(C(8,8))&&grid.Habitat.TankFloor(C(8,8))==-4,"Tunnel preserves water and floor");
        Check(!grid.Tunnels.IsOpen(grid.Tunnels.Records[0]),"Both ends need public paths before admission");
        Check(grid.TryOccupy(C(4,8),BuildCellContent.Path)&&grid.TryOccupy(C(13,8),BuildCellContent.Path),"Dry paths connect to stair entrances");
        var nav=new VisitorNavigation(grid,fences,c=>!grid.Habitat.IsWater(c));
        Check(nav.FindPath(C(4,8),C(13,8)).Count==10,"Visitors use the protected tunnel despite normal ground clearance rejecting water");
        Check(ConstructionRouteGraph.PathNeighbors(C(4,8),grid,fences).Contains(C(5,8)),"Building path connectivity recognizes the stair portal");
        Check(!new CreatureNavigation(grid,fences,canSwim:true,waterOnly:true).CanCross(C(4,8),C(5,8)),"Tunnel entrance never opens an animal fence edge");
        Check(new CreatureNavigation(grid,fences,canSwim:true,waterOnly:true).CanCross(C(8,8),C(9,8)),"Aquatic creatures retain their swimming layer above tunnel cells");
        Check(!nav.CanCross(C(8,8),C(8,9),true),"Panicking visitors cannot leave the glass corridor into water");
        Check(grid.Tunnels.Plan(first,second)==null&&!grid.Tunnels.Add(plan),"Overlapping tunnels and reused portals are rejected");
        var saved=grid.Tunnels.Capture();saved[0].cells.Clear();
        Check(grid.Tunnels.Records[0].cells.Count==8,"Snapshot cells are independent of live routes");
        Check(fences.TryRemove(second)&&!grid.Tunnels.IsOpen(grid.Tunnels.Records[0]),"Broken endpoint closes new tunnel admission");
        Check(!nav.CanCross(C(4,8),C(5,8))&&nav.CanCross(C(5,8),C(4,8)),"Existing passengers can evacuate a closed tunnel");
        var restoration=new SquareBuildGrid(Vector3.zero,2,20,20);var otherFences=new FenceLayout(restoration);
        restoration.Tunnels.MinimumWaterDepth=6;
        restoration.Habitat.Restore(grid.Habitat.Capture());otherFences.TryAdd(first,FenceKind.Aquarium);
        restoration.Tunnels.Restore(grid.Tunnels.Capture());
        Check(restoration.Tunnels.Contains(C(8,8))&&!restoration.Tunnels.IsOpen(restoration.Tunnels.Records[0]),"Saved closed tunnel restores without recreating a destroyed wall");
        Check(Mathf.Abs(restoration.Tunnels.Records[0].height-2.3f)<.001f,"Existing tunnel height survives later increases in designer defaults");
        Check(grid.Tunnels.BankReserved(C(4,8))&&grid.Tunnels.BankReserved(C(13,8)),"Both public stairwell banks are reserved against building footprints");
        Check(grid.Tunnels.Remove(grid.Tunnels.Records[0])&&grid.ContentAt(C(8,8))==BuildCellContent.Empty&&grid.Habitat.IsWater(C(8,8)),"Whole tunnel demolition frees paths and retains tank water");
        foreach(var kind in new[]{BuildingKind.UnderwaterGallery,BuildingKind.AquaticFeedingPlatform,BuildingKind.DivingBell})
        {
            var definition=AttractionDefinition.Building(kind);definition.Validate();
            Check(definition.HasFenceRoom&&definition.IsAquariumAttraction&&definition.IsAttraction&&definition.CanSetPrice,"Aquarium attraction is a configurable paid fence room: "+kind);
            var room=new BuildingFootprint(definition,C(7,4),0,true);
            Check(room.Cells().Count()==2&&room.Cells().All(room.Contains)&&room.DoorCell==room.RearAccessCell&&!room.RequiresFoundation,"Water room footprint has interior access and no flattening");
            Check(room.AttachmentEdges().Count()==2,"Two-wide room reserves both attachment segments");
            Check(definition.attraction.requiresAquaticCreatures&&definition.attraction.minimumWaterDepth>2,"Aquarium rooms require actual aquatic exhibits and headroom");
        }
        var rules=new ProgressionRules();
        Check(new[]{"underwater-gallery","underwater-tunnels","aquatic-feeding","diving-bell"}.All(id=>rules.technologies.Any(t=>t.id==id)),"All aquarium experiences are research projects");
        Check(AttractionDefinition.Building(BuildingKind.DivingBell).attraction.rideHeight>0,"Diving bells have a configurable dive distance");
        Check((int)BuildingKind.FishDispenser==17&&(int)BuildingKind.UnderwaterGallery==18,"Existing building save identities are stable");
        Console.WriteLine("PASS: "+checks+" aquarium tunnel graph, protected navigation, occupancy, save, breach and attraction data checks.");
    }
}
