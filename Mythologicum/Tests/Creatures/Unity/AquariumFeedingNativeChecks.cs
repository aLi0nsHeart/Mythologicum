using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEngine;
using Object = UnityEngine.Object;

public static class AquariumFeedingNativeChecks
{
    private static int checks;
    private static readonly BindingFlags Members=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static T Field<T>(object value,string name)=>(T)value.GetType().GetField(name,Members).GetValue(value);
    private static void Set(object value,string name,object item)=>value.GetType().GetProperty(name,Members).SetValue(value,item);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;Debug.Log("AQUARIUM FEEDING PASS: "+why);}
    private static Vector2Int C(int x,int y)=>new Vector2Int(x,y);
    public static int RunChecks()
    {
        checks=0;
        var fishResource=Resources.Load<CreatureDefinition>("Creatures/FishSchool");
        var whaleResource=Resources.Load<CreatureDefinition>("Creatures/Illhveli");
        Check(fishResource!=null&&fishResource.active&&fishResource.IsDomestic&&fishResource.manuallyPlaceable&&fishResource.tags==CreatureTags.Fish,"Fish school imports as domestic feeder prey available for developer placement");
        Check(whaleResource!=null&&whaleResource.Aquatic.waterOnly&&whaleResource.Aquatic.canSwim&&whaleResource.Shelter.mode==CreatureShelterMode.Water,"Illhveli imports as a water-only whale with aquatic shelter");
        Check(whaleResource.origin=="creature.origin.nordic"&&(whaleResource.preyTags&CreatureTags.Fish)!=0&&whaleResource.damage>=fishResource.maximumHealth,"Whale imports Nordic origin and lethal fish diet");
        var catalog=BuildingCatalogDefinition.Current.CreateRuntimeCatalog();var definition=catalog.Single(d=>d.kind==BuildingKind.FishDispenser).Copy();
        Check(definition.requiresWater&&definition.dispensedCreature==fishResource&&definition.feederCapacity==6&&definition.dispenseInterval==35,"Real building catalogue retains authored water, stock, interval and fish reference");
        Check(Loc.Text("creature.name.illhveli")=="Illhveli"&&Loc.Text("building.fish_dispenser")=="Fish dispenser","New English localization imports");
        var root=new GameObject("Aquarium feeding fixture");
        var material=new Material(Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard"));
        var grid=new SquareBuildGrid(new Vector3(-20000,0,-20000),2,22,20,new GridHeightField(22,20,2));
        var fenceConstruction=new FenceConstruction(grid,root.transform,material);
        var buildings=new BuildingConstruction(grid,fenceConstruction.Layout,root.transform,material,material);
        var fish=Object.Instantiate(fishResource);fish.name=fishResource.name;
        var whale=Object.Instantiate(whaleResource);whale.name=whaleResource.name;
        fish.minimumCompanions=0;fish.maximumCompanions=-1;fish.minimumSpace=0;fish.Aquatic.preferredWaterArea=0;
        whale.initialHunger=100;whale.hungerPerSecond=0;whale.energyDrainPerSecond=0;whale.initialEnergy=100;whale.minimumSpace=0;whale.Aquatic.preferredWaterArea=0;
        // Isolate fish feeding from the whale's equally valid opportunity to eat the swimming keeper.
        whale.preyTags=CreatureTags.Fish;
        whale.minimumCompanions=0;whale.maximumCompanions=-1;whale.Thirst.needsWater=false;whale.feedingSeconds=.3f;whale.attackSeconds=.1f;
        var tuning=Object.Instantiate(Resources.Load<StaffDefinition>("Staff/DefaultStaff"));
        var economy=new ParkEconomy(100000);CreatureWorld world=null;StaffWorld staff=null;
        try
        {
            ParkBuildingRecord Place(BuildingKind kind,Vector2Int cell)
            {
                var d=catalog.Single(item=>item.kind==kind).Copy();d.width=d.depth=1;d.height=1;d.visualPrefab=null;d.attraction=new AttractionDefinition();
                Check(buildings.TryPlace(new BuildingFootprint(d,cell,0)),"Native building places "+kind);
                return buildings.Network.Records.Last();
            }
            Place(BuildingKind.ParkEntrance,C(1,1));var lab=Place(BuildingKind.ResearchCentre,C(4,1));var home=Place(BuildingKind.ZookeeperHut,C(6,1));
            for(int x=1;x<=6;x++)Check(grid.TryOccupy(C(x,0),BuildCellContent.Path),"Workplace path added");buildings.Network.Refresh();
            var cells=Enumerable.Range(8,8).SelectMany(x=>Enumerable.Range(6,8).Select(y=>C(x,y))).ToArray();
            foreach(var cell in cells)foreach(var dir in new[]{Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down})
            {
                var next=cell+dir;if(cells.Contains(next))continue;
                var edge=dir.x!=0?new FenceEdge(C(Math.Max(cell.x,next.x),cell.y),false):new FenceEdge(C(cell.x,Math.Max(cell.y,next.y)),true);
                if(!fenceConstruction.Layout.HasFence(edge))Check(fenceConstruction.TryPlace(edge,FenceKind.Aquarium),"Tank wall placed");
            }
            var gate=new FenceEdge(C(8,9),false);Check(fenceConstruction.TryPlaceGate(gate),"Aquarium staff gate placed before water exists");
            Check(grid.Habitat.TryApplyTankWaterSurfaces(cells.Select(cell=>new WaterSurfaceEdit(cell,true,0)).ToArray(),out _,-4),"Native tank receives real water and flat floor");
            fenceConstruction.RefreshTerrain();
            var ladders=root.GetComponentsInChildren<Transform>().Where(t=>t.name=="Aquarium staff ladder"&&t.gameObject.activeSelf).ToArray();
            Check(ladders.Length==1&&ladders[0].GetComponentsInChildren<MeshRenderer>().Length>5,"Pool completion generates the gate's inside ladder");
            var rung=ladders[0].GetComponentsInChildren<Transform>().First(t=>t.name=="Ladder rung");
            Check(grid.Habitat.IsWater(grid.WorldToCell(rung.position)),"Ladder is on the pool side of the glass");
            definition.dispensedCreature=fish;definition.dispenseInterval=.5f;definition.maximumDispensed=1;
            Check(buildings.TryPlace(new BuildingFootprint(definition,C(13,10),0)),"Floating fish dispenser places in completed tank");
            var feeder=buildings.Network.Records.Last();while(feeder.ConsumeFeed()){};
            var view=root.GetComponentsInChildren<BuildingSelection>().Single(s=>s.Record==feeder);
            Check(Mathf.Abs(view.transform.position.y)<.001f&&Mathf.Abs(grid.CellCenter(C(13,10)).y+4)<.001f,"Dispenser floats and does not flatten the tank floor");
            Physics.SyncTransforms();world=new CreatureWorld(grid,fenceConstruction.Layout,buildings.Network,null,material,new[]{fish,whale});
            staff=new StaffWorld(grid,fenceConstruction.Layout,buildings.Network,world,economy,null,new[]{fish,whale},tuning);
            var rules=JsonUtility.FromJson<ProgressionRules>(JsonUtility.ToJson(Resources.Load<ProgressionDefinition>("Progression/DefaultProgression").rules));
            Check(rules.technologies.Where(t=>t.keepersCanSwim).Select(t=>t.id).SequenceEqual(new[]{"keeper-swimming"}),"Only the swimming project imports the swimming permission, independent of default array order");
            var progression=new ParkProgression(rules,economy,buildings.Network,new Dictionary<string,int>{{fish.name,1},{whale.name,5}});staff.Progression=progression;
            Check(staff.TryHire(lab),"Researcher hired for staff training");
            Check(staff.TryHire(home),"Keeper can be hired through ordinary staff system");
            var keeper=staff.Staff.Single(s=>s.Role==StaffRole.Zookeeper);
            for(int i=0;i<100;i++){world.Tick(.1f);staff.Tick(.1f);}
            Check(feeder.FeedStock==0&&!grid.Habitat.IsWater(keeper.Actor.Cell),"Untrained keeper cannot refill tank feeder");
            Check(progression.StartResearch(lab,"aquariums"),"Aquarium project starts");progression.AdvanceResearch(lab,10000);
            Check(progression.StartResearch(lab,"keeper-swimming"),"Swimming training project starts");progression.AdvanceResearch(lab,10000);
            Check(progression.KeepersCanSwim&&ResearchPresentationDefinition.Current.CategoryFor("keeper-swimming").id=="staff","Completed upgrade unlocks keeper-only swimming in staff research category");
            bool climbed=false,swam=false;
            for(int i=0;i<2400&&feeder.FeedStock==0;i++)
            {
                world.Tick(.05f);staff.Tick(.05f);
                climbed|=Field<bool>(keeper.Actor,"AttractionPoseControlled");swam|=world.IsSwimming(keeper.Actor);
            }
            Check(climbed&&swam&&feeder.FeedStock==definition.feederCapacity,"Keeper physically traverses ladder, swims to feeder and delivers supplies");
            int before=feeder.FeedStock;for(int i=0;i<40&&!world.Agents.Any(a=>(a.Definition.tags&CreatureTags.Fish)!=0);i++)world.Tick(.05f);
            var school=world.Agents.Single(a=>(a.Definition.tags&CreatureTags.Fish)!=0);
            Check(Field<ParkBuildingRecord>(school,"SourceDispenser")==feeder&&world.IsSwimming(school)&&feeder.FeedStock==before-1,"Supply unit releases one actual swimming school with dispenser ownership");
            var schoolBody=Field<Transform>(school,"Body");
            Check(schoolBody.GetComponentsInChildren<Renderer>().Length==1&&schoolBody.GetComponent<SkinnedMeshRenderer>().sharedMesh.blendShapeCount==2,"A whole school uses one animated mesh and one creature agent");
            for(int i=0;i<80;i++)world.Tick(.05f);
            Check(world.Agents.Count(a=>a.Alive&&(a.Definition.tags&CreatureTags.Fish)!=0)==1&&feeder.FeedStock==before-1,"Living-school cap prevents runaway spawning and supply consumption");
            Check(!world.TrySpawn(whale,C(2,10)),"Illhveli is rejected on land");
            Check(world.TrySpawn(whale,C(10,9)),"Hungry Illhveli spawns inside tank");var hunter=world.Agents.Last();
            bool fed=false;for(int i=0;i<2400&&!fed;i++){world.Tick(.05f);fed=hunter.Vitals.Hunger<90;}
            Check(fed&&(school==null||!school.Alive),"Whale hunts a school, kills it and relieves hunger through normal feeding behavior");
            Check(world.IsSwimming(hunter)&&grid.Habitat.IsWater(hunter.Cell),"Whale remains in tank throughout hunting");
            Check(Field<Transform>(hunter,"Body").GetComponentsInChildren<MeshRenderer>().Length==1,"Basic whale uses one recognizable generated body mesh");
            Check(world.Sedate(hunter,600),"Aquatic patient can be sedated");
            var destination=cells.First(cell=>ConstructionRouteGraph.CellDistance(cell,hunter.Cell)>3&&staff.CanMoveTo(hunter,cell));
            Check(staff.RequestMove(hunter,destination),"Keeper accepts an aquatic relocation request");
            bool carried=false,stayedInWater=true;for(int i=0;i<2400&&hunter.MoveRequestedDestination.HasValue;i++)
            {world.Tick(.05f);staff.Tick(.05f);carried|=hunter.CarriedBy!=null;stayedInWater&=grid.Habitat.IsWater(hunter.Cell);}
            Check(stayedInWater,"Water-only patient remains in water during relocation");
            Check(carried&&hunter.Cell==destination&&hunter.CarriedBy==null&&!hunter.MoveRequestedDestination.HasValue,
                $"Keeper collects and relocates sedated whale entirely through water: carried={carried}, animal={hunter.Cell}, destination={destination}, carrier={hunter.CarriedBy!=null}, worker={keeper.Actor.Cell}, task={keeper.Task}, status={keeper.Status}, route={Field<List<Vector2Int>>(keeper.Actor,"Route").Count}, position={keeper.Actor.transform.position}");
        }
        finally
        {staff?.Dispose();world?.Dispose();fenceConstruction.Dispose();Object.DestroyImmediate(root);Object.DestroyImmediate(material);Object.DestroyImmediate(fish);Object.DestroyImmediate(whale);Object.DestroyImmediate(tuning);Physics.SyncTransforms();}
        return checks;
    }
}
