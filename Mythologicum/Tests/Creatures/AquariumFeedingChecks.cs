using System;
using System.Linq;
using Mythologicum;
using UnityEngine;

public static class AquariumFeedingChecks
{
    private static int checks;
    private static void Check(bool value,string why) { if(!value)throw new Exception(why);checks++; }
    private static Vector2Int C(int x,int y)=>new Vector2Int(x,y);
    public static void Main()
    {
        var grid=new SquareBuildGrid(Vector3.zero,2,16,16);var fences=new FenceLayout(grid);
        var pool=Enumerable.Range(5,6).SelectMany(x=>Enumerable.Range(5,6).Select(y=>new WaterSurfaceEdit(C(x,y),true,0))).ToArray();
        Check(grid.Habitat.TryApplyTankWaterSurfaces(pool,out _,-4),"Actual tank water is created");
        var fish=new CreatureAquaticSettings{canSwim=true,waterOnly=true};
        Check(fish.CanOccupy(grid,C(7,7)),"Fully aquatic species can occupy tank water");
        Check(!fish.CanOccupy(grid,C(3,3)),"Fully aquatic species cannot be placed on land");
        grid.Habitat.PaintBiome(new Vector2(2.5f,2.5f),.49f,HabitatBiome.Swamp,null,out _);
        Check(!fish.CanOccupy(grid,C(2,2)),"Swamp is not a substitute for a whale tank");
        var staffSwimming=new CreatureAquaticSettings{canSwim=true,swimInSwamp=false};
        Check(staffSwimming.CanOccupy(grid,C(2,2))&&!staffSwimming.IsSwimmable(grid,C(2,2)),"Keepers walk across swamp without sinking");
        var swim=new CreatureNavigation(grid,fences,canSwim:true,waterOnly:true);
        var amphibian=new CreatureNavigation(grid,fences,canSwim:true);
        Check(swim.FindPath(C(6,6),C(9,9)).Count>0,"Fish can traverse their pool");
        Check(swim.FindPath(C(6,6),C(4,6)).Count==0,"Fish cannot leave even an unfenced tank");
        Check(amphibian.IsWalkable(C(2,2)),"Existing amphibians retain swamp support");
        var edge=new FenceEdge(C(5,7),false);Check(fences.TryAdd(edge,FenceKind.Aquarium),"Glass bank fence added");
        bool research=false;var keeper=new StaffNavigation(grid,fences,null,()=>research);var mercenary=new StaffNavigation(grid,fences);
        Check(!keeper.IsWalkable(C(6,6)),"Keepers cannot swim before research");
        research=true;
        Check(!keeper.CanCross(C(4,7),C(5,7)),"Swimming alone does not bypass glass walls");
        Check(fences.TrySetGate(edge),"Staff gate opens an authorized access edge");
        Check(keeper.CanCross(C(4,7),C(5,7))&&keeper.CanCross(C(5,7),C(4,7)),"Researched keeper can use ladder in both directions");
        Check(keeper.FindPath(C(3,7),C(9,7)).Count>0,"Ladder connects bank and pool navigation");
        Check(!mercenary.CanCross(C(4,7),C(5,7)),"Upgrade grants no swimming access to mercenaries");
        Check(!keeper.IsWalkable(C(6,6),true),"Path-only patrols cannot travel through water");
        var carrying=new StaffNavigation(grid,fences,null,()=>research,waterOnly:true);
        Check(carrying.FindPath(C(6,6),C(9,9)).Count>0&&!carrying.IsWalkable(C(4,7)),"Keeper carrying a water-only patient keeps it in connected water");
        Check(!keeper.CanCross(C(4,8),C(5,8)),"Missing glass does not turn a retaining cliff into staff access");
        Check(fences.TryRemoveGate(edge) && fences.HasFence(edge) && fences.KindAt(edge) == FenceKind.Aquarium,
            "Removing the staff gate leaves a glass tank wall");
        Check(!keeper.CanCross(C(4,7),C(5,7)),"Demolishing the ladder revokes pool access");
        research=false;Check(!keeper.FindPath(C(4,7),C(8,7)).Any(),"Research permission is checked dynamically");
        var buildings=new ParkBuildingNetwork(grid,fences);
        Check(buildings.TryPlace(new BuildingFootprint(new BuildingDefinition{kind=BuildingKind.ParkEntrance,width=1,depth=1},C(1,1),0))!=null,"Entrance placed");
        var definition=BuildingDefinition.Defaults().Single(d=>d.kind==BuildingKind.FishDispenser);
        var footprint=new BuildingFootprint(definition,C(8,8),0);
        Check(!footprint.RequiresFoundation&&!definition.RequiresPathConnection,"Floating dispenser neither flattens nor needs a visitor path");
        Check(!buildings.CanPlace(new BuildingFootprint(definition,C(2,3),0)),"Fish dispenser rejected on dry land");
        Check(!buildings.CanPlace(new BuildingFootprint(new BuildingDefinition{kind=BuildingKind.GoatDispenser,width=1,depth=1},C(8,8),0)),"Goat feeder is still rejected in water");
        var building=buildings.TryPlace(footprint);
        Check(building!=null&&building.IsOpen&&grid.ContentAt(C(8,8))==BuildCellContent.Building,"Fish dispenser occupies pool cell without flattening");
        Check(grid.Habitat.TankFloor(C(8,8))==-4&&footprint.Center(grid).y==0,"Feeder floats at surface and preserves floor");
        Check(building.FeedStock==definition.feederCapacity&&building.ConsumeFeed(),"Fish feeder shares finite stock handling");
        var stock=building.FeedStock;building.RestoreAccounts(0,0,0,stock);
        Check(building.FeedStock==stock,"Stock survives account restoration");building.RestockFeed();
        Check(building.FeedStock==definition.feederCapacity,"Keeper delivery replenishes fish stock");
        Check(buildings.Remove(building)&&grid.ContentAt(C(8,8))==BuildCellContent.Empty&&grid.Habitat.IsWater(C(8,8)),"Demolition frees occupancy and preserves pool water");
        var rules=new ProgressionRules();var technology=rules.technologies.Single(t=>t.keepersCanSwim);
        Check(technology.id=="keeper-swimming"&&technology.prerequisites.Contains("aquariums"),"Keeper swimming is a separate aquarium-dependent project");
        Check(rules.technologies.Single(t=>t.id=="aquariums").buildings.Contains(BuildingKind.FishDispenser),"Fish feeder unlocks with aquariums");
        Check(WorldRegionCatalog.CreateDefaults().Single(r=>r.id=="northern-europe").species.Contains("Illhveli"),"Whale belongs to existing Northern Europe region");
        Check(WorldRegionCatalog.RegionIds.Count==23,"Region schema remains unchanged");
        Console.WriteLine("PASS: "+checks+" aquarium feeding, water-only movement, staff permission, ladder, placement and stock checks.");
    }
}
