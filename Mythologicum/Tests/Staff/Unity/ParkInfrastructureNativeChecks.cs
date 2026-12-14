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
using UnityEngine.UI;
using Object=UnityEngine.Object;
[InitializeOnLoad] public static class ParkInfrastructureNativeChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private const string Running="ParkInfrastructureNativeChecks.running";
    private static IEnumerator steps;private static int checks;private static double began;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"ParkInfrastructureNativeChecksResults.txt");
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Hidden).Invoke(target,args);
    private static void Set(object target,string property,object value)
    {var member=target.GetType().GetProperty(property,Hidden);if(member!=null)member.SetValue(target,value);else target.GetType().GetField(property,Hidden).SetValue(target,value);}
    private static Vector2Int V(int x,int y)=>new Vector2Int(x,y);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;Debug.Log("INFRASTRUCTURE PASS: "+why);}
    static ParkInfrastructureNativeChecks()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);checks=0;began=EditorApplication.timeSinceStartup;steps=Run();}};
        EditorApplication.update+=()=>{if(steps==null||!Application.isPlaying)return;try{if(EditorApplication.timeSinceStartup-began>600)throw new Exception("Timed out");if(steps.MoveNext())return;steps=null;File.WriteAllText(Result,"PASS: "+checks+" paths, access, highwalks, climbing, flight, sound, transport and save checks.");EditorApplication.Exit(0);}catch(Exception error){steps=null;Debug.LogException(error);File.WriteAllText(Result,"FAIL after "+checks+": "+error);EditorApplication.Exit(1);}};
    }
    public static void Start()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable validation project required.");
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="ParkInfrastructureValidation";
        if(File.Exists(Result))File.Delete(Result);SessionState.SetBool(Running,true);EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static void PlaceActor(SquareBuildGrid grid,CreatureAgent actor,Vector2Int cell,bool deck=false)
    {Set(actor,"Cell",cell);actor.transform.position=deck?grid.Highwalks.Position(cell,actor.Definition.bodyScale.y):grid.ActorPosition(cell,actor.Definition.bodyScale.y);Set(actor,"Elevation",deck?actor.transform.position.y-grid.ActorPosition(cell,actor.Definition.bodyScale.y).y:0f);}
    private static IEnumerator Run()
    {
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=220617,relief=0,forestDensity=0,featureSize=28});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;
        foreach(var name in new[]{"Enrichment trees","Natural rocks"}){var root=GameObject.Find(name);if(root!=null)foreach(var obstacle in root.GetComponentsInChildren<DemolitionTarget>())obstacle.Demolish();}
        var grid=Field<SquareBuildGrid>(park,"grid");var paths=Field<PathConstruction>(park,"paths");var construction=Field<BuildingConstruction>(park,"buildingConstruction");
        var creatures=Field<CreatureWorld>(park,"creatureWorld");var visitors=Field<VisitorWorld>(park,"visitorWorld");var staff=park.Personnel;var progression=park.Progression;
        Check(PathTypeDefinition.Current.paths.Length==4&&PathTypeDefinition.Current.For(PathKind.Scenic).scenicEnjoymentPerSecond>0,"Unity imports the editable four path profiles");
        Check(HighwalkDefinition.Current.clearance>=4&&HighwalkDefinition.Current.costPerTile>0,"Unity imports the editable highwalk profile");
        ParkBuildingRecord Place(BuildingKind kind,int x,int z=4)
        {
            var definition=Field<BuildingDefinition[]>(park,"buildingCatalog").Single(d=>d.kind==kind).Copy();definition.width=definition.depth=1;definition.entranceColumn=0;definition.visualPrefab=null;definition.useVisualCatalogFallback=false;
            Check(construction.TryPlace(new BuildingFootprint(definition,V(x,z),0)),"places "+kind);return construction.Network.Records.Last();
        }
        var entrance=Place(BuildingKind.ParkEntrance,2);
        for(int x=2;x<=30;x++)Check(paths.TryPlace(V(x,3)),"public approach "+x);
        var lab=Place(BuildingKind.ResearchCentre,6);var centre=Place(BuildingKind.ExpeditionCentre,8);
        construction.Network.Refresh();Check(staff.TryHire(lab),"hire a researcher for infrastructure projects");
        foreach(var id in new[]{"ornamental-paths","staff-paths","scenic-paths","highwalks","acoustic-deterrents"})
        {
            Check(progression.StartResearch(lab,id),"start infrastructure research: "+id);progression.AdvanceResearch(lab,10000);
            Check(progression.Completed(id)&&ResearchPresentationDefinition.Current.Item(id)?.icon!=null,"unlock has an actual imported icon: "+id);
        }
        Check(paths.TryPlace(V(10,3),PathKind.Ornamental)&&paths.TryPlace(V(11,3),PathKind.Scenic),"existing public paths can be repaved");
        var hq=Place(BuildingKind.MercenaryHQ,18,8);var kiosk=Place(BuildingKind.Kiosk,17,8);
        for(int z=4;z<=7;z++)Check(paths.TryPlace(V(18,z),PathKind.StaffOnly),"staff-only branch "+z);
        Check(paths.TryPlace(V(17,7),PathKind.StaffOnly),"staff path beside visitor facility");construction.Network.Refresh();
        Check(hq.IsOpen&&!kiosk.IsOpen&&construction.Network.IsStaffPathConnected(V(18,7))&&!construction.Network.IsPathConnected(V(18,7)),"staff paths open employee workplaces without opening visitor facilities");
        var visitorNav=new VisitorNavigation(grid,park.Barriers);var staffNav=new StaffNavigation(grid,park.Barriers);
        Check(visitorNav.FindPath(V(18,3),V(18,7)).Count==0&&staffNav.FindPath(V(18,3),V(18,7)).Count>0,"only staff can navigate the service branch");
        var guest=(VisitorAgent)Call(visitors,"RestoreGuestWithType",V(11,3),VisitorType.Wonderlust);
        guest.Mood.Restore(50,0,0,false);Call(visitors,"AppreciateScenery",guest,10f,false);
        Check(guest.Mood.Satisfaction>50,"scenic paving improves actual visitor enjoyment");
        Check(progression.BuyTeam(centre)&&progression.BuyAccess(centre,"north-america")&&progression.Launch(centre,"north-america","survey",1),"launch a real expedition before transport research");
        var mission=progression.ActiveMission("north-america");int original=mission.quantity;
        Check(progression.StartResearch(lab,"field-transport"),"start field transport research");progression.AdvanceResearch(lab,10000);
        Check(mission.quantity==original&&progression.ExpeditionQuantity(progression.Difficulty("survey"))==original+1,"transport upgrades apply to new missions without rewriting an active cargo manifest");
        mission.succeeds=true;int stock=progression.Stock(mission.species);string species=mission.species;progression.Tick(mission.duration+1);
        Check(progression.Stock(species)==stock+original,"existing expedition returns exactly its original specimen count");
        Check(progression.StartResearch(lab,"heavy-transport"),"start heavy transport research");progression.AdvanceResearch(lab,10000);
        Check(progression.Launch(centre,"north-america","survey",1)&&progression.ActiveMission("north-america").quantity==original+3,"transport tiers stack in newly dispatched cargo");
        for(int z=4;z<=14;z++){Check(paths.TryPlace(V(19,z)),"west bridge approach "+z);Check(paths.TryPlace(V(30,z)),"east bridge approach "+z);}
        var fences=Field<FenceConstruction>(park,"fences");
        for(int x=20;x<30;x++){Check(fences.TryPlace(new FenceEdge(V(x,10),true),FenceKind.Wooden),"south enclosure edge "+x);Check(fences.TryPlace(new FenceEdge(V(x,18),true),FenceKind.Wooden),"north enclosure edge "+x);}
        for(int z=10;z<18;z++){Check(fences.TryPlace(new FenceEdge(V(20,z),false),FenceKind.Wooden),"west enclosure edge "+z);Check(fences.TryPlace(new FenceEdge(V(30,z),false),FenceKind.Wooden),"east enclosure edge "+z);}
        var first=new FenceEdge(V(20,14),false);var second=new FenceEdge(V(30,14),false);
        var plan=grid.Highwalks.Plan(first,second);Check(plan!=null&&plan.cells.Count==10&&plan.level>=HighwalkDefinition.Current.clearance,"plan a raised span between path-backed fence pieces");
        Check(paths.TryPlaceHighwalk(plan),"build a highwalk with generated deck, stairs and stilts");var span=grid.Highwalks.Records.Single();construction.Network.Refresh();
        Check(!grid.Terrain.TryEdit(grid,new Vector2(25,14),1,10,TerrainBrushMode.Raise,0,out _),"terrain sculpting cannot invalidate the fixed supports of a highwalk");
        Check(park.Barriers.HasFence(first)&&park.Barriers.HasFence(second)&&!park.Barriers.IsGate(first),"highwalk leaves animal containment fences intact");
        Check(!park.Barriers.TrySetGate(first)&&!park.Barriers.TrySetWindow(second,0),"bridge entrances cannot be overwritten by gates or windows");
        Check(visitorNav.FindPath(V(19,14),V(30,14)).Any(grid.Highwalks.Contains),"visitors can cross the elevated span between its stair entrances");
        Check(!visitorNav.CanCross(V(25,13),V(25,14),true),"ground visitors cannot enter the deck through its side");
        Check(!new CreatureNavigation(grid,park.Barriers).CanCross(V(19,14),V(20,14)),"ground creature navigation still respects the fence beneath the stairs");
        PlaceActor(grid,guest.Actor,V(19,14));var guestRoute=Field<List<Vector2Int>>(guest.Actor,"Route");guestRoute.Clear();
        guestRoute.AddRange(visitorNav.FindPath(V(19,14),V(30,14)).Skip(1));
        float visitorHeight=0;
        for(int n=0;n<1500&&guestRoute.Count>0;n++)
        {Call(visitors,"Move",guest,.1f);visitorHeight=Mathf.Max(visitorHeight,guest.Actor.transform.position.y);}
        Check(guestRoute.Count==0&&guest.Actor.Cell==V(30,14)&&visitorHeight>span.level&&Field<float>(guest.Actor,"Elevation")<.01f,"visitor climbs the stairs, crosses the real deck and descends back to ground height");
        var worker=staff.Staff.First();PlaceActor(grid,worker.Actor,V(19,14));var workerRoute=Field<List<Vector2Int>>(worker.Actor,"Route");workerRoute.Clear();
        workerRoute.AddRange(new StaffNavigation(grid,park.Barriers).FindPath(V(19,14),V(30,14)).Skip(1));
        float workerHeight=0;
        for(int n=0;n<1500&&workerRoute.Count>0;n++)
        {Call(staff,"Move",worker,.1f);workerHeight=Mathf.Max(workerHeight,worker.Actor.transform.position.y);}
        Check(workerRoute.Count==0&&worker.Actor.Cell==V(30,14)&&workerHeight>span.level&&Mathf.Abs(worker.Actor.transform.position.y-grid.ActorPosition(worker.Actor.Cell,worker.Actor.Definition.bodyScale.y).y)<.01f,"staff use the same stairs without dropping through the deck");
        Set(guest,"LeavingPark",false);PlaceActor(grid,guest.Actor,V(25,14),true);
        Check(!(bool)Call(paths,"TryRemoveHighwalk",span),"demolition refuses an occupied visitor walkway");
        var speaker=Place(BuildingKind.Loudspeaker,38,30);Check(speaker.IsOpen&&speaker.Footprint.Definition.speakerRange>0,"speaker works without a path and has editable range");
        speaker.SpeakerMuted=true;
        var ux=ParkUxRefinementChecks.Run(park,lab,centre,Check);while(ux.MoveNext())yield return ux.Current;
        var snapshot=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark()));park.ValidateSave(snapshot);
        Check(snapshot.highwalks.Count==1&&snapshot.pathKinds.Any(p=>p.kind==PathKind.StaffOnly)&&snapshot.buildings.Any(b=>b.kind==BuildingKind.Loudspeaker&&b.speakerMuted),"actual park JSON stores bridge geometry, path access and speaker power state");
        var previous=park;ParkSaveStore.Pending=snapshot;SceneTransition.Load("GameScene");
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()==previous||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;
        grid=Field<SquareBuildGrid>(park,"grid");paths=Field<PathConstruction>(park,"paths");creatures=Field<CreatureWorld>(park,"creatureWorld");visitors=Field<VisitorWorld>(park,"visitorWorld");
        construction=Field<BuildingConstruction>(park,"buildingConstruction");span=grid.Highwalks.Records.Single();speaker=construction.Network.Records.Single(b=>b.Footprint.Definition.kind==BuildingKind.Loudspeaker);
        guest=visitors.Visitors.Single();
        Check(speaker.SpeakerMuted&&grid.PathKindAt(V(18,7))==PathKind.StaffOnly&&guest.Actor.transform.position.y>span.level,"park reload preserves specialist paths and restores the visitor above the deck");
        if(GameSaveMenu.IsOpen)GameSaveMenu.TogglePause();Time.timeScale=0;
        park.GetComponent<IsometricCameraController>().enabled=false;var camera=Camera.main;var bridgeCenter=grid.Highwalks.Position(V(25,14),0);
        camera.transform.position=bridgeCenter+new Vector3(18,22,-24);camera.transform.LookAt(bridgeCenter);
        yield return null;
        typeof(ExhibitionStyleNativeChecks).GetMethod("Capture",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{"Infrastructure-Highwalk",SceneTransition.GameplayCanvas.gameObject,1280,720});
        var catalog=Field<CreatureDefinition[]>(park,"creatureCatalog");var chupacabra=catalog.Single(c=>c.name=="Chupacabra");
        Check(chupacabra.canClimbWoodenFences&&chupacabra.noiseSensitivity>0,"imported climbing predator receives sound sensitivity defaults");
        Check(creatures.TrySpawn(chupacabra,V(23,14)),"spawn a climber beneath the highwalk");var hunter=creatures.Agents.Last();hunter.Vitals.Restore(100,0,0);
        var ordinary=Object.Instantiate(chupacabra);ordinary.canClimbWoodenFences=false;
        Check(creatures.TrySpawn(ordinary,V(26,13)),"spawn a ground-only predator below the deck");var groundHunter=creatures.Agents.Last();
        Check(!creatures.CanSee(groundHunter,guest.Actor,100)&&!(bool)Call(creatures,"CanInteract",groundHunter,guest.Actor),"ground-only predators cannot hunt or hit a visitor six metres above them");
        Check(!(bool)Call(park.Personnel,"IsExposed",groundHunter),"a public deck does not mark the contained animals below it as escaped");
        bool climbed=false;
        for(int n=0;n<350&&guest.Actor.Alive;n++)
        {creatures.Tick(.1f);climbed|=hunter.Activity==CreatureActivity.ClimbingHighwalk||hunter.transform.position.y>span.level;yield return null;}
        Check(climbed&&!guest.Actor.Alive,"climber scales the supports and attacks a visitor on the actual elevated deck; climbed="+climbed+" activity="+hunter.Activity+" position="+hunter.transform.position+" visitor="+guest.Actor.transform.position+" health="+guest.Actor.Health.Current+" hunger="+hunter.Vitals.Hunger+" energy="+hunter.Energy.Energy+" state="+Field<object>(hunter,"HighwalkHunt")+" canSee="+creatures.CanSee(hunter,guest.Actor,100));
        var flyerDefinition=catalog.First(c=>c.Flight.canFly);Check(creatures.TrySpawn(flyerDefinition,V(24,16)),"spawn a flying predator near the highwalk");var flyer=creatures.Agents.Last();
        var person=creatures.SpawnExternal(guest.Actor.Definition,V(24,13));PlaceActor(grid,person,V(25,14),true);PlaceActor(grid,flyer,V(25,14),true);
        Check(creatures.CanSee(flyer,person,100)&&(bool)Call(creatures,"CanInteract",flyer,person),"flying predators retain physical access to elevated visitors");creatures.RemoveExternal(person);creatures.ApplyDamage(flyer,100000);
        speaker.SpeakerMuted=false;var goat=catalog.Single(c=>c.name=="Goat");Check(creatures.TrySpawn(goat,V(39,30)),"spawn goat in speaker range");var frightened=creatures.Agents.Last();
        for(int n=0;n<12;n++){creatures.Tick(.1f);yield return null;}
        Check(frightened.Vitals.Fear>0&&frightened.Activity==CreatureActivity.Fleeing,"active loudspeaker raises fear and invokes normal fleeing behaviour");
        float fear=frightened.Vitals.Fear;speaker.SpeakerMuted=true;
        for(int n=0;n<12;n++){creatures.Tick(.1f);yield return null;}
        Check(frightened.Vitals.Fear<fear,"muting a loudspeaker allows fear to recover");
        Check(park.Progression.ExpeditionQuantity(park.Progression.Difficulty("survey"))==original+3,"transport unlock effects survive the real park load");
        yield return null;
    }
}
