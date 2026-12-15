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
using UnityEngine.InputSystem;
using Object=UnityEngine.Object;
[InitializeOnLoad] public static class CreatureTransportNativeChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private const string Running="CreatureTransportNativeChecks.running";
    private static IEnumerator steps;private static int checks;private static double began;
    private static BuildModeController park;private static SquareBuildGrid grid;private static CreatureWorld creatures;
    private static BuildingConstruction buildings;private static PathConstruction paths;private static CreatureDefinition[] catalog;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"CreatureTransportNativeChecksResults.txt");
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Hidden).Invoke(target,args);
    private static void Set(object target,string property,object value)
    {var member=target.GetType().GetProperty(property,Hidden);if(member!=null)member.SetValue(target,value);else target.GetType().GetField(property,Hidden).SetValue(target,value);}
    private static Vector2Int V(int x,int y)=>new Vector2Int(x,y);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;Debug.Log("TRANSPORT PASS: "+why);}
    static CreatureTransportNativeChecks()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);checks=0;began=EditorApplication.timeSinceStartup;steps=Run();}};
        EditorApplication.update+=()=>{if(steps==null||!Application.isPlaying)return;try{if(EditorApplication.timeSinceStartup-began>600)throw new Exception("Timed out");if(steps.MoveNext())return;steps=null;File.WriteAllText(Result,"PASS: "+checks+" cage/tank transport, tunnel preview, loading, movement, unloading, provenance and save checks.");EditorApplication.Exit(0);}catch(Exception error){steps=null;Debug.LogException(error);File.WriteAllText(Result,"FAIL after "+checks+": "+error);EditorApplication.Exit(1);}};
    }
    public static void Start()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable validation project required.");
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="CreatureTransportValidation";
        if(File.Exists(Result))File.Delete(Result);SessionState.SetBool(Running,true);EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static void Bind()
    {
        park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;park.GetComponent<IsometricCameraController>().enabled=false;
        grid=Field<SquareBuildGrid>(park,"grid");creatures=Field<CreatureWorld>(park,"creatureWorld");buildings=Field<BuildingConstruction>(park,"buildingConstruction");paths=Field<PathConstruction>(park,"paths");catalog=Field<CreatureDefinition[]>(park,"creatureCatalog");
        if(GameSaveMenu.IsOpen)GameSaveMenu.TogglePause();Time.timeScale=0;
    }
    private static IEnumerator Reload()
    {
        var saved=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark()));park.ValidateSave(saved);
        var previous=park;ParkSaveStore.Pending=saved;SceneTransition.Load("GameScene");
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()==previous||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;Bind();
    }
    private static void Simulate(float dt){creatures.Tick(dt);park.Personnel.Tick(dt);park.Deliveries.Tick(dt);}
    private static ParkBuildingRecord Place(BuildingKind kind,int x)
    {
        var definition=Field<BuildingDefinition[]>(park,"buildingCatalog").Single(d=>d.kind==kind).Copy();definition.width=definition.depth=1;definition.entranceColumn=0;definition.visualPrefab=null;definition.useVisualCatalogFallback=false;
        Check(buildings.TryPlace(new BuildingFootprint(definition,V(x,4),0)),"places "+kind);return buildings.Network.Records.Last();
    }
    private static void Capture(string name,CreatureAgent cargo)
    {
        var point=cargo.TransportRig.Container.position+Vector3.up*1.5f;
        var camera=Camera.main;camera.transform.position=point+new Vector3(8,7,-10);camera.transform.LookAt(point);
        typeof(ExhibitionStyleNativeChecks).GetMethod("Capture",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{name,SceneTransition.GameplayCanvas.gameObject,1280,720});
    }
    private static IEnumerator Run()
    {
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=220617,relief=0,forestDensity=0,featureSize=28});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;Bind();
        foreach(var name in new[]{"Enrichment trees","Natural rocks"}){var root=GameObject.Find(name);if(root!=null)foreach(var obstacle in root.GetComponentsInChildren<DemolitionTarget>())obstacle.Demolish();}
        Place(BuildingKind.ParkEntrance,2);var hut=Place(BuildingKind.ZookeeperHut,6);Place(BuildingKind.ExpeditionCentre,10);
        for(int x=2;x<=11;x++)Check(paths.TryPlace(V(x,3)),"public approach "+x);buildings.Network.Refresh();
        Check(CreatureTransportDefinition.Current.assemblySeconds>0&&CreatureTransportDefinition.Current.bodyPadding>0,"Unity imports the editable transport settings");
        Check(park.Personnel.TryHire(hut),"hire a keeper");var keeper=park.Personnel.Staff.Single();
        var goat=catalog.Single(d=>d.name=="Goat");Check(creatures.TrySpawn(goat,V(14,10)),"spawn animal for relocation");var target=creatures.Agents.Last();
        Check(creatures.Sedate(target,100),"sedate animal");Set(keeper.Actor,"Cell",target.Cell);keeper.Actor.transform.position=grid.ActorPosition(target.Cell,keeper.Actor.Definition.bodyScale.y);
        Check(park.Personnel.RequestMove(target,V(20,10)),"request the normal keeper move job");
        for(int i=0;i<6;i++)Simulate(.1f);
        Check(target.CarriedBy==keeper.Actor&&target.TransportRig!=null&&!target.TransportRig.IsTank&&target.TransportRig.AssemblyProgress<1&&keeper.Task==StaffTask.LoadingCreature,"keeper stops to assemble a sized cage around the sedated animal");
        var bounds=Field<Bounds>(target.TransportRig,"bodyBounds");
        Check(target.TransportRig.InteriorSize.x>bounds.size.x&&target.TransportRig.InteriorSize.y>bounds.size.y&&target.TransportRig.InteriorSize.z>bounds.size.z,"the cage is padded around the actual posed model bounds");
        float progress=target.TransportRig.AssemblyProgress;var source=target.TransportRig.SourceCell;
        yield return null;Capture("Transport-Cage-Assembling",target);
        var reload=Reload();while(reload.MoveNext())yield return reload.Current;
        target=creatures.Agents.Single(a=>a.Definition.name=="Goat");keeper=park.Personnel.Staff.Single();
        Check(target.CarriedBy==keeper.Actor&&Mathf.Abs(target.TransportRig.AssemblyProgress-progress)<.001f&&target.TransportRig.SourceCell==source,"a real scene save/load restores keeper cargo and partial cage assembly exactly once");
        for(int i=0;i<40&&target.TransportRig.AssemblyProgress<1;i++)Simulate(.1f);
        var driverBody=Field<Transform>(keeper.Actor,"Body");
        Check(target.TransportRig.AssemblyProgress==1&&driverBody.localPosition.z<-.5f,"the keeper operates the wheeled cart from behind the cage");
        var pose=driverBody.localPosition;for(int i=0;i<50;i++)creatures.RefreshExternal(keeper.Actor);
        Check(Vector3.Distance(pose,driverBody.localPosition)<.001f,"repeated pose refreshes do not accumulate driver offsets");
        yield return null;Capture("Transport-Cage-Driving",target);Vector3 cageSize=target.TransportRig.InteriorSize;
        var actual=new Bounds();bool firstRenderer=true;
        foreach(var renderer in Field<Transform>(target,"Body").GetComponentsInChildren<Renderer>())
        {
            var box=renderer.bounds;
            for(int i=0;i<8;i++){var corner=box.center+Vector3.Scale(box.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));var local=target.TransportRig.Container.InverseTransformPoint(corner);if(firstRenderer){actual=new Bounds(local,Vector3.zero);firstRenderer=false;}else actual.Encapsulate(local);}
        }
        float deck=CreatureTransportDefinition.Current.wheelRadius*2+CreatureTransportDefinition.Current.deckThickness;
        Check(actual.min.y>=deck-.05f&&actual.max.y<=deck+cageSize.y,"rendered animal remains inside the assembled cage; actual="+actual+" cached="+Field<Bounds>(target.TransportRig,"bodyBounds")+" interior="+cageSize);
        // A resumed route can begin with a correction to the driver's own tile.
        var correctionCell=keeper.Actor.Cell;var correctionGoal=grid.ActorPosition(correctionCell,keeper.Actor.Definition.bodyScale.y);
        keeper.Actor.transform.position=correctionGoal+new Vector3(.3f,0,.2f);var correctionRoute=Field<List<Vector2Int>>(keeper.Actor,"Route");correctionRoute.Clear();correctionRoute.Add(correctionCell);Set(keeper.Actor,"Goal",(Vector2Int?)V(20,10));
        float correctionDistance=Vector3.Distance(keeper.Actor.transform.position,correctionGoal);Simulate(.1f);
        Check(Vector3.Distance(keeper.Actor.transform.position,correctionGoal)<correctionDistance,"transport recentres within its current tile instead of rejecting a same-cell waypoint");
        var transportFence=Field<FenceConstruction>(park,"fences");var narrowGate=new FenceEdge(V(18,10),false);
        for(int z=9;z<=11;z++)Check(transportFence.TryPlace(new FenceEdge(V(18,z),false)),"narrow transport gate surround "+z);
        Check(transportFence.TryPlaceGate(narrowGate),"one-tile staff gate admits the route even when the cage is wider");
        var crowdProfile=ScriptableObject.CreateInstance<CreatureDefinition>();crowdProfile.name="Stationary transport regression crowd";
        crowdProfile.diet=CreatureDiet.None;crowdProfile.tags=CreatureTags.Visitor;crowdProfile.maximumHealth=50;crowdProfile.bodyScale=new Vector3(.45f,.85f,.45f);crowdProfile.threat=0;
        var blockers=new List<CreatureAgent>();
        for(int i=0;i<16;i++) {
            var blocker=creatures.SpawnExternal(crowdProfile,V(30+i%8,6+i/8));Check(blocker!=null,"stationary gate crowd actor "+i);Set(blocker,"Cell",V(17+i%2,10));
            blocker.transform.position=grid.ActorPosition(blocker.Cell,blocker.Definition.bodyScale.y)+new Vector3((i%4-1.5f)*.16f,0,(i/4-1.5f)*.18f);blockers.Add(blocker);
        }
        bool unpacked=false;
        for(int i=0;i<800&&target.CarriedBy!=null;i++){Simulate(.1f);unpacked|=keeper.Task==StaffTask.UnloadingCreature;}
        Check(unpacked&&target.CarriedBy==null&&target.Cell==V(20,10)&&target.TransportRig==null,"the cart crosses the dense crowd and narrow fenced gate, then unpacks at its destination");
        Check(park.Barriers.HasFence(narrowGate)&&park.Barriers.IsGate(narrowGate),"transport clipping leaves the actual gate and containment untouched");
        foreach(var blocker in blockers)creatures.RemoveExternal(blocker);Object.Destroy(crowdProfile);
        for(int z=9;z<=11;z++)park.Barriers.TryRemove(new FenceEdge(V(18,z),false));
        Check(Field<object>(keeper.Actor,"DrivingTransport")==null,"driver controls are released after unloading");
        Check(park.Personnel.RequestMove(target,V(21,12)),"queue another move to test cancellation");
        for(int i=0;i<8;i++)Simulate(.1f);
        Check(target.TransportRig!=null,"the next job creates a fresh transport");
        Check(park.Personnel.RequestRetire(target)&&target.TransportRig==null&&target.CarriedBy==null&&Field<object>(keeper.Actor,"DrivingTransport")==null,"cancelling a move removes its crate and releases both actors");Set(target,"RetirementRequested",false);
        var centre=buildings.Network.Records.Single(r=>r.Footprint.Definition.kind==BuildingKind.ExpeditionCentre);
        var wolpertinger=catalog.Single(d=>d.name=="Wolpertinger");park.Progression.ReturnReservedCreature(wolpertinger.name,"western-europe");
        Check(park.Deliveries.Request(centre,wolpertinger,V(20,14)),"claim expedition cargo through the real delivery system");park.Deliveries.Tick(.1f);
        var delivery=park.Deliveries.Deliveries.Single();
        Check(delivery.Cargo.TransportRig!=null&&!delivery.Cargo.TransportRig.IsTank&&delivery.Cargo.TransportRig.AssemblyProgress<1&&park.Personnel.Staff.Count==1,"expedition couriers assemble cages without becoming permanent employees");
        var cargoRegion=delivery.CaptureRegion;reload=Reload();while(reload.MoveNext())yield return reload.Current;
        delivery=park.Deliveries.Deliveries.Single();
        Check(delivery.Cargo.TransportRig.AssemblyProgress<1&&delivery.Cargo.CaptureRegion==cargoRegion&&park.Progression.Stock("Wolpertinger")==0,"delivery reload preserves container progress, reserved stock and capture provenance");
        for(int i=0;i<1200&&delivery.Phase!=CreatureDeliveryPhase.Returning;i++)Simulate(.1f);
        var delivered=creatures.Agents.Single(a=>a.Definition.name=="Wolpertinger");
        Check(delivery.Phase==CreatureDeliveryPhase.Returning&&delivered.CarriedBy==null&&delivered.TransportRig==null&&delivered.CaptureRegion==cargoRegion,"expedition cargo is unloaded once at the destination");
        for(int i=0;i<1200&&park.Deliveries.Deliveries.Count>0;i++)Simulate(.1f);
        Check(park.Deliveries.Deliveries.Count==0&&creatures.Agents.All(a=>a.GetComponent<CreatureDeliveryCourier>()==null),"temporary courier returns to the centre and despawns");
        var fences=Field<FenceConstruction>(park,"fences");
        for(int x=25;x<37;x++){Check(fences.TryPlace(new FenceEdge(V(x,20),true),FenceKind.Aquarium),"south pool wall "+x);Check(fences.TryPlace(new FenceEdge(V(x,32),true),FenceKind.Aquarium),"north pool wall "+x);}
        for(int z=20;z<32;z++){Check(fences.TryPlace(new FenceEdge(V(25,z),false),FenceKind.Aquarium),"west pool wall "+z);Check(fences.TryPlace(new FenceEdge(V(37,z),false),FenceKind.Aquarium),"east pool wall "+z);}
        Call(park,"RefreshSpecialEnclosures");Call(park,"RefreshTerrainAttachments");Physics.SyncTransforms();
        Check(grid.Habitat.IsWater(V(25,26)),"completed aquarium creates a real water destination");
        Field<HashSet<string>>(park.Progression,"completed").Add("underwater-tunnels");
        var tool=Enum.Parse(park.GetType().GetNestedType("Tool",BindingFlags.NonPublic),"AquariumTunnel");Call(park,"SelectTool",tool);
        var mouse=Mouse.current??InputSystem.AddDevice<Mouse>("Tunnel preview validation mouse");
        Call(park,"ApplyAquariumTunnel",mouse,park.Barriers.Center(new FenceEdge(V(25,24),false)));
        Check(Field<GameObject[]>(park,"highwalkAttachments").Any(item=>item!=null&&item.activeSelf),"underwater tunnel shows its fence attachment before its first click");
        Call(park,"SelectTool",Enum.Parse(tool.GetType(),"None"));
        Check(fences.TryPlaceGate(new FenceEdge(V(25,26),false)),"add the authorized pool access gate");Call(park,"RefreshSpecialEnclosures");
        var whale=catalog.Single(d=>d.name=="Illhveli");centre=buildings.Network.Records.Single(r=>r.Footprint.Definition.kind==BuildingKind.ExpeditionCentre);
        park.Progression.ReturnReservedCreature(whale.name,"northern-europe");
        Check(park.Deliveries.Request(centre,whale,V(25,26)),"request an aquatic expedition delivery");park.Deliveries.Tick(.1f);delivery=park.Deliveries.Deliveries.Single();
        Check(delivery.Cargo.TransportRig.IsTank&&delivery.Cargo.TransportRig.Container.Find("Portable tank water")!=null,"aquatic cargo receives a glazed portable water tank");
        Check(delivery.Cargo.TransportRig.InteriorSize.magnitude>cageSize.magnitude,"the whale's transport scales above the goat cage size");
        for(int i=0;i<40&&delivery.Cargo.TransportRig.AssemblyProgress<1;i++)Simulate(.1f);
        yield return null;Capture("Transport-Portable-Tank",delivery.Cargo);
        Check(delivery.Cargo.TransportRig.Container.GetComponentsInChildren<Renderer>().Count(r=>r.enabled)<=20,"combined transport geometry keeps the tank renderer count bounded");
        reload=Reload();while(reload.MoveNext())yield return reload.Current;delivery=park.Deliveries.Deliveries.Single();
        Check(delivery.Cargo.TransportRig.IsTank&&delivery.Cargo.CarriedBy!=null,"an aquatic animal can be saved on dry land inside its portable tank");
        for(int i=0;i<2000&&delivery.Phase!=CreatureDeliveryPhase.Returning;i++)Simulate(.1f);
        var fish=creatures.Agents.Single(a=>a.Definition.name=="Illhveli");
        Check(delivery.Phase==CreatureDeliveryPhase.Returning&&fish.CarriedBy==null&&grid.Habitat.IsWater(fish.Cell)&&fish.CaptureRegion=="northern-europe","the aquatic courier releases the whale into water with its original provenance");
        for(int i=0;i<1200&&park.Deliveries.Deliveries.Count>0;i++)Simulate(.1f);
        fences=Field<FenceConstruction>(park,"fences");
        for(int x=10;x<17;x++){Check(fences.TryPlace(new FenceEdge(V(x,30),true),FenceKind.Aquarium),"second pool south "+x);Check(fences.TryPlace(new FenceEdge(V(x,37),true),FenceKind.Aquarium),"second pool north "+x);}
        for(int z=30;z<37;z++){Check(fences.TryPlace(new FenceEdge(V(10,z),false),FenceKind.Aquarium),"second pool west "+z);Check(fences.TryPlace(new FenceEdge(V(17,z),false),FenceKind.Aquarium),"second pool east "+z);}
        Call(park,"RefreshSpecialEnclosures");Call(park,"RefreshTerrainAttachments");Check(fences.TryPlaceGate(new FenceEdge(V(17,33),false)),"second pool authorized gate");Call(park,"RefreshSpecialEnclosures");
        foreach(var technology in park.Progression.Rules.technologies.Where(t=>t.keepersCanSwim))Field<HashSet<string>>(park.Progression,"completed").Add(technology.id);
        keeper=park.Personnel.Staff.Single();park.Personnel.Tick(.1f);Check(creatures.Sedate(fish,200),"a swimming animal can be tranquilized before tank transfer");
        Set(keeper.Actor,"Cell",fish.Cell);keeper.Actor.transform.position=creatures.ProjectAquaticPosition(keeper.Actor,grid.CellCenter(fish.Cell));
        Check(park.Personnel.RequestMove(fish,V(16,33)),"portable tanks allow a keeper to request movement between separate pools");
        for(int i=0;i<1200&&(fish.CarriedBy==null||grid.Habitat.IsWater(fish.CarriedBy.Cell));i++)Simulate(.1f);
        Check(fish.CarriedBy!=null&&fish.TransportRig.IsTank&&!grid.Habitat.IsWater(fish.CarriedBy.Cell),"keeper drives the filled tank over dry land between pools");
        reload=Reload();while(reload.MoveNext())yield return reload.Current;
        fish=creatures.Agents.Single(a=>a.Definition.name=="Illhveli");
        Check(fish.CarriedBy!=null&&fish.TransportRig.IsTank&&fish.CaptureRegion=="northern-europe","keeper aquatic cargo also survives a dry-land save/load");
        for(int i=0;i<1800&&fish.CarriedBy!=null;i++)Simulate(.1f);
        Check(fish.CarriedBy==null&&fish.Cell==V(16,33)&&fish.TransportRig==null,"keeper finishes the cross-pool tank transfer and unpacks it");
        yield return null;
    }
}
