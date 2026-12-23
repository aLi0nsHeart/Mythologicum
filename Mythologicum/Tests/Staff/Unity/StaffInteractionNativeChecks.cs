using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
[InitializeOnLoad] public static class StaffInteractionNativeChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private const string Running="StaffInteractionNativeChecks.running";
    private static IEnumerator steps;private static int checks;private static double began;
    private sealed class DirectRoutes:ICreaturePathfinder {
        public int Revision=>0;
        public bool CanTravel(CreatureTravelProfile profile,Vector3 from,Vector3 to)=>true;
        public CreaturePathResult FindPath(CreatureTravelProfile profile,Vector3 from,Vector3 to,CreaturePassage permissions,List<CreatureWaypoint> path)
        {path.Clear();path.Add(new CreatureWaypoint(from));path.Add(new CreatureWaypoint(to));return CreaturePathResult.Complete;}
    }
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Hidden).Invoke(target,args);
    private static void Set(object target,string name,object value) {
        var field=target.GetType().GetField(name,Hidden);if(field!=null)field.SetValue(target,value);else target.GetType().GetProperty(name,Hidden).SetValue(target,value);
    }
    private static Vector2Int V(int x,int y)=>new Vector2Int(x,y);
    private static void Check(bool good,string why){if(!good)throw new Exception(why);checks++;Debug.Log("INTERACTION PASS: "+why);}
    static StaffInteractionNativeChecks() {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);checks=0;began=EditorApplication.timeSinceStartup;steps=Run();}};
        EditorApplication.update+=()=>{if(steps==null||!Application.isPlaying)return;try{if(EditorApplication.timeSinceStartup-began>600)throw new Exception("Timed out");if(steps.MoveNext())return;steps=null;File.WriteAllText("StaffInteractionResults.txt","PASS: "+checks+" staff crowd, transport footprint, resource reservation, feeding, drinking and treatment checks.");EditorApplication.Exit(0);}catch(Exception error){steps=null;Debug.LogException(error);File.WriteAllText("StaffInteractionResults.txt","FAIL after "+checks+": "+error);EditorApplication.Exit(1);}};
    }
    public static void Start() {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable project required");
        SessionState.SetBool(Running,true);EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static CreatureDefinition Profile(string name) {
        var p=ScriptableObject.CreateInstance<CreatureDefinition>();p.name=name;p.displayName="creature.name.goat";
        p.bodyScale=new Vector3(.6f,.5f,.6f);p.visualPrefab=null;p.needsFood=false;p.Thirst.needsWater=false;
        p.maximumHealth=100;p.threat=p.damage=0;p.energyDrainPerSecond=0;p.initialEnergy=100;p.minimumSpace=0;
        p.fearRange=0;p.fearedTags=CreatureTags.None;p.walkSpeed=2;p.runSpeed=3;p.decisionInterval=.1f;
        p.randomEscapeChance=p.hungryEscapeChance=p.agitatedEscapeChance=p.crowdedEscapeChance=0;return p;
    }
    private static void Pose(CreatureAgent actor,SquareBuildGrid grid,Vector2Int cell) {
        Set(actor,"Cell",cell);actor.transform.position=grid.ActorPosition(cell,actor.Definition.bodyScale.y);
        actor.ClearForFixture();
    }
    private static void ClearForFixture(this CreatureAgent actor) {actor.Motion.Clear();Set(actor.Motion,"Velocity",Vector3.zero);Field<List<Vector2Int>>(actor,"Route").Clear();Set(actor,"Goal",null);}
    private static IEnumerator Run() {
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Check(Resources.Load<StaffDefinition>("Staff/DefaultStaff").avoidance.enabled,"existing staff asset imports new crowd defaults");
        Check(Resources.Load<CreatureSimulationDefinition>("Creatures/SimulationSettings").interactionSpots.candidateCount==12,"existing simulation asset imports shared reservation defaults");
        var root=new GameObject("Staff and resource fixture");var material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var profile=Profile("Fixture animal");var waterProfile=Profile("Thirsty herd");var plantProfile=Profile("Hungry herd");
        var simulation=ScriptableObject.CreateInstance<CreatureSimulationDefinition>();simulation.populationLimit=200;simulation.placementSpacingTiles=0;
        var staffSettings=ScriptableObject.CreateInstance<StaffDefinition>();staffSettings.healPerSecond=30;
        var waterSettings=ScriptableObject.CreateInstance<WaterTroughDefinition>();waterSettings.capacity=200;
        var decorationsSettings=ScriptableObject.CreateInstance<DecorationDefinition>();
        CreatureWorld world=null;StaffWorld staff=null;WaterTroughConstruction troughs=null;DecorationConstruction plants=null;
        try {
            var grid=new SquareBuildGrid(new Vector3(2000,0,2000),2,26,22);var fences=new FenceLayout(grid);var buildings=new ParkBuildingNetwork(grid,fences);
            var environment=new EnvironmentGrid(grid);
            buildings.TryPlace(new BuildingFootprint(new BuildingDefinition {kind=BuildingKind.ParkEntrance,width=1,depth=1},V(1,2),0));
            var home=buildings.TryPlace(new BuildingFootprint(new BuildingDefinition {kind=BuildingKind.ZookeeperHut,width=1,depth=1,staffCapacity=5,hireCost=0},V(4,2),0));
            for(int x=1;x<24;x++)grid.TryOccupy(V(x,1),BuildCellContent.Path);buildings.Refresh();
            world=new CreatureWorld(grid,fences,buildings,null,material,new[]{profile},environment,simulation,new DirectRoutes());
            staff=new StaffWorld(grid,fences,buildings,world,new ParkEconomy(10000),null,new[]{profile},staffSettings);
            Check(staff.TryHire(home)&&staff.TryHire(home),"hire two physical keepers");
            var a=staff.Staff[0];var b=staff.Staff[1];var crowd=Field<CrowdAvoidance>(staff,"staffCrowd");
            var move=(Action<StaffAgent,float>)Delegate.CreateDelegate(typeof(Action<StaffAgent,float>),staff,typeof(StaffWorld).GetMethod("Move",Hidden));
            float clock=0;
            void StaffStep(params StaffAgent[] actors) {clock+=.05f;Set(staff,"workQueryTime",clock);crowd.Rebuild(world.Agents);foreach(var worker in actors)move(worker,.05f);}
            Pose(a.Actor,grid,V(3,1));Pose(b.Actor,grid,V(15,1));Set(a,"Task",StaffTask.Returning);Set(b,"Task",StaffTask.Returning);
            Check((bool)Call(staff,"SetGoal",a,V(15,1),false)&&(bool)Call(staff,"SetGoal",b,V(3,1),false),"opposing staff receive their original path routes");
            float closest=100;bool stayedOnPath=true;
            for(int i=0;i<700;i++){StaffStep(a,b);closest=Mathf.Min(closest,Vector3.Distance(a.Actor.transform.position,b.Actor.transform.position));stayedOnPath&=grid.ContentAt(grid.WorldToCell(a.Actor.transform.position))==BuildCellContent.Path&&grid.ContentAt(grid.WorldToCell(b.Actor.transform.position))==BuildCellContent.Path;}
            Check(a.Actor.Cell==V(15,1)&&b.Actor.Cell==V(3,1)&&Field<List<Vector2Int>>(a.Actor,"Route").Count==0&&Field<List<Vector2Int>>(b.Actor,"Route").Count==0,"opposite staff pass and finish without oscillating");
            Check(closest>.45f&&stayedOnPath,"staff retain body separation and stay on the single-tile path: "+closest);
            Pose(b.Actor,grid,V(20,5));Pose(a.Actor,grid,V(3,1));
            var blocker=world.SpawnExternal(profile,V(8,1));blocker.transform.position+=Vector3.back*.45f;
            Call(staff,"SetGoal",a,V(15,1),false);for(int i=0;i<700;i++)StaffStep(a);
            var probeFrom=a.Actor.transform.position;var probe=crowd.ConstrainStep(a.Actor,probeFrom,probeFrom+Vector3.forward*.02f-Vector3.right*.01f,staffSettings.avoidance);
            Check(a.Actor.Cell==V(15,1)&&Field<List<Vector2Int>>(a.Actor,"Route").Count==0,"staff pass a stationary external actor on their preferred side: "+a.Actor.Cell+" "+a.Actor.transform.position+" route="+Field<List<Vector2Int>>(a.Actor,"Route").Count+" bypass="+Field<int>(a,"CrowdBypassSide")+" blocked="+Field<float>(a,"CrowdBlockedSeconds")+" goal="+Field<Vector3>(a,"CrowdGoal")+" probe="+(probe-probeFrom)+" clear="+world.InteractionPositionClear(a.Actor,probeFrom,probe)+" correction="+Field<Vector3>(a,"CrowdCorrection"));
            Pose(blocker,grid,V(21,5));
            // Construct a real cart, not a synthetic radius override.
            Check(world.TrySpawn(profile,V(15,1)),"spawn a specimen for cart-footprint checks");var cargo=world.Agents.Last();
            Check(world.Sedate(cargo,100)&&world.BeginCarry(cargo,a.Actor),"a keeper assembles a real transport rig");
            world.AssembleTransport(cargo,100);
            Check(CrowdAvoidance.Radius(a.Actor)>CrowdAvoidance.PersonRadius(a.Actor)+.5f&&CrowdAvoidance.Radius(a.Actor)>=cargo.TransportRig.InteriorSize.x*.5f,"crowd footprint includes the actual cage and driver platform");
            blocker.transform.position=a.Actor.transform.position+Vector3.right*(CrowdAvoidance.Radius(a.Actor)*.75f);crowd.Rebuild(world.Agents);
            Check(crowd.Correction(blocker,Vector3.zero,staffSettings.avoidance,false).sqrMagnitude>.001f,"other actors give the loaded cart its larger clearance");
            world.CancelCarry(cargo);Pose(cargo,grid,V(20,6));Pose(blocker,grid,V(21,6));
            // Several creatures reserve separate drinking positions at one trough.
            waterProfile.Thirst.needsWater=true;waterProfile.Thirst.initialThirst=80;waterProfile.Thirst.thirstPerSecond=0;waterProfile.Thirst.drinkThreshold=40;
            waterProfile.Thirst.drinkSeconds=4;waterProfile.Thirst.drinkReliefPerSecond=30;
            troughs=new WaterTroughConstruction(grid,environment,root.transform,material,waterSettings,buildings);
            Check(troughs.TryPlace(V(10,9)),"place a real shared water trough");world.ConfigureDrinking(troughs,grid.Habitat.IsWater);
            var drinkers=new List<CreatureAgent>();foreach(var cell in new[]{V(8,9),V(10,7),V(12,9)}){Check(world.TrySpawn(waterProfile,cell),"spawn a thirsty herd member");drinkers.Add(world.Agents.Last());}
            bool sharedWater=false,spaced=true;
            for(int i=0;i<500;i++) {
                world.Tick(.05f);var held=new List<InteractionSpots.Spot>();
                foreach(var actor in drinkers)if(world.Interactions.TryGet(actor,InteractionKind.Drinking,world.SimulationTime,out var spot))held.Add(spot);
                sharedWater|=held.Count>=2;
                for(int x=0;x<held.Count;x++)for(int y=x+1;y<held.Count;y++)spaced&=Vector3.Distance(held[x].Position,held[y].Position)>=held[x].Radius+held[y].Radius+world.InteractionSettings.bodyGap-.01f;
                if(drinkers.All(d=>d.Vitals.Thirst<10))break;
            }
            Check(sharedWater&&spaced,"simultaneous drinkers hold distinct body-sized slots");
            Check(drinkers.All(d=>d.Vitals.Thirst<10),"all drinkers receive water instead of competing for the same centre");
            // Let the earlier drinkers finish and release their still-valid leases.
            for(int i=0;i<20;i++)world.Tick(.05f);
            Check(world.TrySpawn(waterProfile,V(9,7)),"spawn a drinker for reservation changes");var displaced=world.Agents.Last();
            Check((bool)Call(world,"TrySeekWater",displaced)&&world.Interactions.TryGet(displaced,InteractionKind.Drinking,world.SimulationTime,out _),"drinker acquires a water position");
            world.Interactions.TryGet(displaced,InteractionKind.Drinking,world.SimulationTime,out var originalSpot);
            displaced.transform.position=originalSpot.Position;Set(displaced,"Cell",grid.WorldToCell(originalSpot.Position));displaced.ClearForFixture();
            Call(world,"TrySeekWater",displaced);Check(displaced.Activity==CreatureActivity.Drinking,"drinker begins at its reserved position");
            var changedPoint=originalSpot.Anchor-(originalSpot.Position-originalSpot.Anchor);
            Check(world.ReserveInteraction(displaced,InteractionKind.Drinking,originalSpot.Source,originalSpot.Anchor,changedPoint),"reserve a different valid position during a drink");
            Call(world,"TrySeekWater",displaced);
            Check(displaced.Activity==CreatureActivity.SeekingWater&&displaced.Motion.Path.Count>0,"a changed reservation requires walking to the new spot before drinking resumes");
            // Real food plants use the same reservation service and retain source identity.
            decorationsSettings.decorations=new[]{new DecorationItemDefinition {id="fixture-bush",displayName="decoration.food_bush",isFoodPlant=true,visualKind=DecorationVisualKind.FoodBush,plantRegrowthSeconds=1}};
            plants=new DecorationConstruction(grid,root.transform,material,decorationsSettings);world.ConfigureForagePlants(plants);
            Check(plants.TryPlace(plants.Get("fixture-bush"),V(16,12)),"place a shared food bush");
            plantProfile.needsFood=true;plantProfile.diet=CreatureDiet.Herbivore;plantProfile.initialHunger=80;plantProfile.hungerPerSecond=0;plantProfile.huntThreshold=40;plantProfile.foodRelief=100;plantProfile.grazeSeconds=.3f;
            var herbivores=new List<CreatureAgent>();foreach(var cell in new[]{V(14,12),V(16,10),V(18,12)}){Check(world.TrySpawn(plantProfile,cell),"spawn a hungry herbivore");herbivores.Add(world.Agents.Last());}
            bool sharedPlant=false;
            for(int i=0;i<800;i++) {world.Tick(.05f);int count=0;foreach(var actor in herbivores)if(world.Interactions.TryGet(actor,InteractionKind.Grazing,world.SimulationTime,out _))count++;sharedPlant|=count>=2;if(herbivores.All(h=>h.Vitals.Hunger<40))break;}
            Check(sharedPlant&&herbivores.All(h=>h.Vitals.Hunger<40),"herbivores reserve separate positions and take turns eating the same regrowing plant");
            // Treatment must stop beside the animal, never at its centre.
            Check(world.TrySpawn(profile,V(15,5)),"spawn a patient");var patient=world.Agents.Last();patient.Health.Damage(60);world.Sedate(patient,100);
            Pose(a.Actor,grid,V(12,5));Pose(b.Actor,grid,V(22,5));Set(a,"Target",patient);Set(a,"Task",StaffTask.Healing);
            bool treatmentSeen=false;float treatmentDistance=0;
            for(int i=0;i<500;i++) {
                world.Tick(.05f);clock+=.05f;Set(staff,"workQueryTime",clock);crowd.Rebuild(world.Agents);
                Call(staff,"Work",a,.05f);move(a,.05f);
                if(patient.Health.Current>40){treatmentSeen=true;treatmentDistance=Vector3.Distance(a.Actor.transform.position,patient.transform.position);}
                if(patient.Health.Current>=patient.Health.Maximum)break;
            }
            Check(treatmentSeen&&patient.Health.Current==patient.Health.Maximum,"keeper reaches a reserved treatment point and heals the patient");
            Check(treatmentDistance>=CrowdAvoidance.PersonRadius(a.Actor)+CrowdAvoidance.PersonRadius(patient)+world.InteractionSettings.bodyGap-.04f,"keeper treats beside the patient's body: "+treatmentDistance);
            Call(staff,"ClearJob",a);Check(!world.Interactions.TryGet(a.Actor,InteractionKind.Treatment,world.SimulationTime,out _),"clearing a keeper job immediately releases its position");
            var registry=new InteractionSpots();var settings=world.InteractionSettings;
            var position=grid.ActorPosition(V(22,15),.5f);
            Check(registry.Reserve(blocker,new InteractionSpots.Spot {Kind=InteractionKind.Treatment,Position=position,Radius=.3f},settings,0),"reserve a temporary interaction position");
            registry.Cleanup(.1f);Check(registry.Count==1,"an unexpired active reservation remains owned");
            registry.Cleanup(settings.leaseSeconds+1);Check(registry.Count==0,"abandoned reservations expire instead of blocking a resource forever");
            registry.Reserve(blocker,new InteractionSpots.Spot {Kind=InteractionKind.Treatment,Position=position,Radius=.3f},settings,0);
            world.ApplyDamage(blocker,blocker.Health.Maximum);registry.Cleanup(.1f);Check(registry.Count==0,"a dead owner releases its spot before the lease expires");
            // Navigation now bakes asynchronously; advance actual Editor frames rather
            // than invoking the older synchronous pre-navigation-overhaul water helper.
            var real=RealWaterAndStaff();while(real.MoveNext())yield return real.Current;
        }
        finally {staff?.Dispose();plants?.Dispose();troughs?.Dispose();world?.Dispose();Object.Destroy(root);Object.Destroy(material);Object.Destroy(profile);Object.Destroy(waterProfile);Object.Destroy(plantProfile);Object.Destroy(simulation);Object.Destroy(staffSettings);Object.Destroy(waterSettings);Object.Destroy(decorationsSettings);}
        yield return null;
    }
    private static IEnumerator RealWaterAndStaff()
    {
        var root=new GameObject("Real mesh interaction fixture");var material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var species=Profile("Real mesh drinker");species.Thirst.needsWater=true;species.Thirst.initialThirst=80;species.Thirst.thirstPerSecond=0;
        species.Thirst.drinkThreshold=40;species.Thirst.drinkSeconds=4;species.Thirst.drinkReliefPerSecond=25;
        var simulation=ScriptableObject.CreateInstance<CreatureSimulationDefinition>();simulation.placementSpacingTiles=0;simulation.navigationRebuildDelay=.01f;
        var water=ScriptableObject.CreateInstance<WaterTroughDefinition>();water.capacity=20;water.refillThreshold=5;water.refillSeconds=.2f;water.refillCost=7;water.waterUnitsPerThirstPoint=.1f;
        var tuning=ScriptableObject.CreateInstance<StaffDefinition>();tuning.walkSpeed=4;tuning.decisionInterval=.1f;
        CreatureWorld world=null;StaffWorld staff=null;WaterTroughConstruction troughs=null;
        try {
            var grid=new SquareBuildGrid(new Vector3(4000,0,4000),2,22,20);var fences=new FenceLayout(grid);var buildings=new ParkBuildingNetwork(grid,fences);var environment=new EnvironmentGrid(grid);
            buildings.TryPlace(new BuildingFootprint(new BuildingDefinition {kind=BuildingKind.ParkEntrance,width=1,depth=1},V(1,2),0));
            var home=buildings.TryPlace(new BuildingFootprint(new BuildingDefinition {kind=BuildingKind.ZookeeperHut,width=1,depth=1,hireCost=0},V(4,2),0));
            for(int x=1;x<19;x++)grid.TryOccupy(V(x,1),BuildCellContent.Path);
            for(int x=6;x<14;x++){fences.TryAdd(new FenceEdge(V(x,6),true));fences.TryAdd(new FenceEdge(V(x,14),true));}
            for(int y=6;y<14;y++){fences.TryAdd(new FenceEdge(V(6,y),false));fences.TryAdd(new FenceEdge(V(14,y),false));}
            Check(fences.TrySetGate(new FenceEdge(V(6,8),false)),"real-mesh enclosure has a staff gate");buildings.Refresh();
            world=new CreatureWorld(grid,fences,buildings,null,material,new[]{species},environment,simulation);
            troughs=new WaterTroughConstruction(grid,environment,root.transform,material,water,buildings);
            Check(troughs.TryPlace(V(10,9)),"place a finite-stock trough beside the real navigation mesh");
            var trough=troughs.RecordAt(V(10,9));trough.Restore(2,0);world.ConfigureDrinking(troughs,grid.Habitat.IsWater);
            Check(world.TrySpawn(species,V(8,9)),"spawn a drinker using the production pathfinder");var animal=world.Agents.Last();
            for(int i=0;i<800&&trough.Stock>.001f;i++){world.Tick(.05f);yield return null;}
            Check(trough.Stock<.001f&&animal.Vitals.Thirst<80,"real world-space navigation reaches a reserved water position and consumes finite stock: "+animal.Activity+" "+animal.Motion.Result+" thirst="+animal.Vitals.Thirst);
            Check(Mathf.Abs(animal.Vitals.Thirst-60)<.1f,"water stock still matches actual thirst relief");
            var economy=new ParkEconomy(1000);staff=new StaffWorld(grid,fences,buildings,world,economy,null,new[]{species},tuning);staff.ConfigureWaterTroughs(troughs);
            Check(staff.TryHire(home),"hire a keeper for the real gate/refill workflow");
            for(int i=0;i<1200&&trough.Expenses<water.refillCost;i++){world.Tick(.05f);staff.Tick(.05f);yield return null;}
            Check(trough.Expenses==water.refillCost&&trough.Stock>0,"keeper physically enters through the staff gate and refills the trough");
            Check(staff.Staff[0].Actor.Cell.x>=6&&staff.Staff[0].Actor.Cell.y>=6,"the refill was performed from inside the enclosure");
            for(int i=0;i<100;i++){world.Tick(.05f);staff.Tick(.05f);yield return null;}
            Check(economy.Expenses==water.refillCost&&trough.Expenses==water.refillCost,"completed refill charges supplies once and releases its job");
        }
        finally {staff?.Dispose();troughs?.Dispose();world?.Dispose();Object.Destroy(root);Object.Destroy(material);Object.Destroy(species);Object.Destroy(simulation);Object.Destroy(water);Object.Destroy(tuning);}
    }
}
