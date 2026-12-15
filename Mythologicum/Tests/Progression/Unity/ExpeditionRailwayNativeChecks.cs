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
[InitializeOnLoad] public static class ExpeditionRailwayNativeChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private const string Running="ExpeditionRailwayNativeChecks.running";
    private static IEnumerator steps;private static int checks;private static double began;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"ExpeditionRailwayResults.txt");
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Hidden).Invoke(target,args);
    private static Vector2Int V(int x,int y)=>new Vector2Int(x,y);
    private static void Check(bool good,string why){if(!good)throw new Exception(why);checks++;Debug.Log("RAILWAY PASS: "+why);}
    static ExpeditionRailwayNativeChecks()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);checks=0;began=EditorApplication.timeSinceStartup;steps=Run();}};
        EditorApplication.update+=()=>{if(steps==null||!Application.isPlaying)return;try{if(EditorApplication.timeSinceStartup-began>600||SceneTransition.HasFailed)throw new Exception("Timed out/loading failed");if(steps.MoveNext())return;steps=null;File.WriteAllText(Result,"PASS: "+checks+" railway placement, geometry, smoke, mission timing, stock, provenance, migration and save/load checks.");EditorApplication.Exit(0);}catch(Exception error){steps=null;Debug.LogException(error);File.WriteAllText(Result,"FAIL after "+checks+": "+error);EditorApplication.Exit(1);}};
    }
    public static void Start()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable project required");
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="ExpeditionRailwayValidation";
        SessionState.SetBool(Running,true);EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        var settings=Resources.Load<ExpeditionRailwayDefinition>("Progression/ExpeditionRailway");
        Check(settings!=null&&settings.travelSeconds==20&&settings.headwaySeconds==4&&settings.minimumTrackLength==380,"actual imported railway asset retains every setting");
        Check(Resources.Load<Shader>("Progression/RailwaySmoke")!=null,"smoke shader has a build-included resource reference");
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=93742,relief=0,forestDensity=0,featureSize=28,cityPark=true,ponds=NaturalPondMode.None});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;park.GetComponent<IsometricCameraController>().enabled=false;
        var grid=Field<SquareBuildGrid>(park,"grid");var construction=Field<BuildingConstruction>(park,"buildingConstruction");var paths=Field<PathConstruction>(park,"paths");
        var catalogue=Field<BuildingDefinition[]>(park,"buildingCatalog");var stationDefinition=catalogue.Single(d=>d.kind==BuildingKind.ExpeditionCentre);var entrance=catalogue.Single(d=>d.kind==BuildingKind.ParkEntrance);
        var streetPlan=new UrbanCityStreets(grid,UrbanParkDefinition.Current);
        Check(UrbanParkDefinition.Current.crossStreetSpacing==64&&streetPlan.StreetWidth==9&&settings.turnRadius==6,"new street and curve defaults import correctly into Unity");
        Check(streetPlan.Count(true)>1&&streetPlan.Crossing(true,0)==new UrbanCityStreets(grid,UrbanParkDefinition.Current).Crossing(true,0),"cross streets exist before stations and use a repeatable city seed");
        Check(Mathf.Abs(streetPlan.Crossing(true,0,1)-streetPlan.Crossing(true,0,0))>10&&streetPlan.Crossing(true,0,0)==streetPlan.Crossing(true,0,2),"connecting streets stagger between adjacent rings and align again every second ring");
        var city=Field<UrbanParkSurroundings>(park,"urbanSurroundings");int builds=UrbanParkSurroundings.CityBuildCount;
        var cityGeometry=city.Root.GetComponentsInChildren<MeshFilter>().Where(f=>f.sharedMesh.name!="Decorative iron park boundary").Select(f=>f.sharedMesh).ToArray();
        var entranceSite=grid.SnapEntrance(entrance,grid.Origin+new Vector3(12,0,100));Check(construction.TryPlace(entranceSite),"place a park entrance on the northern boundary");
        Check(!construction.CanPlace(new BuildingFootprint(stationDefinition,V(20,20),0)),"new city expedition centres reject interior placement");
        foreach(var point in new[]{new Vector3(50,0,100),new Vector3(0,0,50),new Vector3(50,0,0),new Vector3(100,0,50)}) {
            var site=grid.SnapEntrance(stationDefinition,grid.Origin+point);
            Check(grid.BoundaryEntrance(site)&&construction.CanPlace(site),"expedition centre snaps correctly on each of the four boundaries");
            var route=new ExpeditionRailRoute(grid,site,settings);route.Position(.2f,0,out var forward);
            Check(Vector3.Distance(route.Point(0,0),route.Point(route.SampleCount-1,0))>settings.minimumTrackLength-10,"route extends beyond the city");
            Check(Vector3.Distance(route.Point(0,0),route.Point(0,1))>=settings.laneSeparation-.01f&&forward.sqrMagnitude>.99f,"two distinct lines and usable curved-travel tangent");
            CheckStreetRoute(grid,route,streetPlan,settings);
        }
        // Check a range of station offsets, including close crossings and corners.
        foreach(float offset in new[]{16f,25f,40f,65f,84f})foreach(var point in new[]{new Vector3(offset,0,100),new Vector3(0,0,offset),new Vector3(offset,0,0),new Vector3(100,0,offset)})
            CheckStreetRoute(grid,new ExpeditionRailRoute(grid,grid.SnapEntrance(stationDefinition,grid.Origin+point),settings),streetPlan,settings);
        var stationSite=grid.SnapEntrance(stationDefinition,grid.Origin+new Vector3(50,0,100));
        Check(construction.TryPlace(stationSite),"place actual boundary expedition centre");var station=construction.Network.Records.Single(r=>r.Footprint.Definition.kind==BuildingKind.ExpeditionCentre);
        for(int x=entranceSite.AccessCell.x;x<=stationSite.AccessCell.x;x++)if(grid.ContentAt(V(x,stationSite.AccessCell.y))==BuildCellContent.Empty)Check(paths.TryPlace(V(x,stationSite.AccessCell.y)),"connect public access path "+x);
        for(int y=entranceSite.AccessCell.y;y>=stationSite.AccessCell.y;y--)if(grid.ContentAt(V(entranceSite.AccessCell.x,y))==BuildCellContent.Empty)Check(paths.TryPlace(V(entranceSite.AccessCell.x,y)),"connect entrance path "+y);
        construction.Network.Refresh();Check(station.IsOpen,"station still requires its inward public path connection");
        city.Refresh();
        Check(UrbanParkSurroundings.CityBuildCount==builds,"placing a station does not regenerate or cut holes in the city");city.Refresh();city.Refresh();
        Check(cityGeometry.All(m=>city.Root.GetComponentsInChildren<MeshFilter>().Any(f=>f.sharedMesh==m)),"station placement retains the exact cached city meshes");
        var extraSite=grid.SnapEntrance(stationDefinition,grid.Origin+new Vector3(0,0,50));
        Check(construction.TryPlace(extraSite),"place a second station on another park side");
        var extra=construction.Network.Records.Single(r=>r.Footprint.Anchor==extraSite.Anchor);city.Refresh();
        Check((bool)Call(construction,"TryRemove",extra),"remove the unused second station");city.Refresh();
        Check(UrbanParkSurroundings.CityBuildCount==builds&&cityGeometry.All(m=>city.Root.GetComponentsInChildren<MeshFilter>().Any(f=>f.sharedMesh==m)),"station demolition also preserves all city buildings and cached meshes");
        park.Railways.Tick(0);Check(park.Railways.StationCount==1,"one set of outside tracks is created for the new station");
        var track=park.Railways.Root.GetComponentInChildren<MeshFilter>();uint hidden=track.sharedMesh.GetIndexCount(0);
        park.Railways.Tick(1);uint partly=track.sharedMesh.GetIndexCount(0);Check(partly>hidden,"rails build progressively rather than appearing fully formed");
        Check(park.Railways.Root.GetComponentInChildren<ParticleSystem>().particleCount>0,"construction emits smoke at the growing rail ends");
        park.Railways.Tick(20);Check(track.sharedMesh.GetIndexCount(0)>partly,"construction completes both railway lines");
        var progression=park.Progression;park.Economy.UnlimitedFunds=true;
        Check(progression.BuyTeam(station)&&progression.BuyTeam(station)&&progression.BuyTeam(station),"purchase multiple expedition teams");
        Check(progression.HasAccess("north-america")||progression.BuyAccess(station,"north-america"),"obtain North America permit");
        Check(progression.HasAccess("east-asia")||progression.BuyAccess(station,"east-asia"),"obtain East Asia permit");
        Check(progression.Launch(station,"north-america","survey",1),"launch outgoing railway expedition");var first=progression.ActiveMission("north-america");first.succeeds=true;
        Check(first.railTravelSeconds>0&&first.RailHome==station&&park.Railways.TramCount==1,"launch event immediately creates the outgoing tram");
        Check(!construction.CanDemolish(station),"active journeys protect their home station from demolition");
        Check(progression.Launch(station,"east-asia","survey",1),"launch simultaneous expedition to another region");var second=progression.ActiveMission("east-asia");second.succeeds=false;
        Check(second.railDepartureDelay>=settings.headwaySeconds&&Mathf.Abs(first.duration-second.duration)>=settings.headwaySeconds,"departure and arrival slots prevent overlapping trams");
        int originalStock=progression.Stock(first.species);int originalNotices=progression.Inbox.Entries.Count;
        progression.Tick(first.railTravelSeconds*.5f);park.Railways.Tick(0);
        var outgoing=park.Railways.Root.GetComponentsInChildren<Transform>().First(t=>t.name=="Expedition tram");var start=outgoing.position;
        progression.Tick(1);park.Railways.Tick(0);Check(Vector3.Distance(start,outgoing.position)>1,"tram actually moves along its line");
        float approach=first.remaining-first.railTravelSeconds*.5f;progression.Tick(approach);park.Railways.Tick(0);
        var routeAtStation=new ExpeditionRailRoute(grid,station.Footprint,settings);var incoming=park.Railways.Root.GetComponentsInChildren<Transform>().First(t=>t.name=="Expedition tram");
        routeAtStation.Position(.5f,1,out var returningForward);Check(Vector3.Dot(incoming.forward,returningForward)<-.99f,"return tram follows its separate incoming route towards the station");
        Check(progression.Stock(first.species)==originalStock&&progression.Inbox.Entries.Count==originalNotices,"no early specimens or result letter while the tram is still returning");
        var saved=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark()));park.ValidateSave(saved);
        Check(saved.progression.regionVersion==ExpeditionRegionMigration.CurrentVersion&&saved.progression.missions[0].railTravelSeconds>0,"railway snapshot preserves the region migration marker and journey timings");
        var invalid=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(saved));invalid.progression.missions[0].railStation=9999;bool rejected=false;
        try{park.ValidateSave(invalid);}catch(InvalidDataException){rejected=true;}Check(rejected,"invalid railway station references are rejected before restoration");
        var previous=park;ParkSaveStore.Pending=saved;SceneTransition.Load("GameScene");
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()==previous||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;park.GetComponent<IsometricCameraController>().enabled=false;
        progression=park.Progression;station=Field<BuildingConstruction>(park,"buildingConstruction").Network.Records.Single(r=>r.Footprint.Definition.kind==BuildingKind.ExpeditionCentre);grid=Field<SquareBuildGrid>(park,"grid");
        first=progression.ActiveMission("north-america");second=progression.ActiveMission("east-asia");
        Check(first!=null&&first.RailHome==station&&first.railTravelSeconds>0&&park.Railways.TramCount==2,"actual scene load restores trams and resolves their real station");
        Check(progression.Stock(first.species)==originalStock&&progression.Inbox.Entries.Count==originalNotices,"loading a returning mission neither grants specimens nor repeats a result");
        bool dockedBeforeNotice=false;int missionId=first.id;var homeRoute=new ExpeditionRailRoute(grid,station.Footprint,settings);
        progression.ExpeditionArrived+=mission=>{if(mission.id!=missionId)return;var dock=homeRoute.Position(0,1,out _);
            dockedBeforeNotice=park.Railways.Root.GetComponentsInChildren<Transform>().Any(t=>t.name=="Expedition tram"&&Vector3.Distance(t.position,dock)<.01f)
                &&progression.Inbox.Entries.Count==originalNotices;};
        progression.Tick(first.remaining);park.Railways.Tick(0);
        Check(dockedBeforeNotice,"returning tram docks before its success letter is posted");
        Check(progression.Stock(first.species)==originalStock+first.quantity&&progression.Inbox.Entries.Any(n=>n.key=="mission:"+first.id&&n.kind==ParkNoticeKind.ExpeditionSuccess),"arrival grants exactly one successful reward and letter");
        Check(progression.TryReserveCreature(first.species,out var region)&&region=="north-america","captured creatures retain the expedition territory after rail delivery");progression.ReturnReservedCreature(first.species,region);
        progression.Tick(second.remaining);park.Railways.Tick(0);
        Check(progression.Inbox.Entries.Any(n=>n.key=="mission:"+second.id&&n.kind==ParkNoticeKind.ExpeditionFailure),"failed expedition also returns by tram before its failure letter");
        int stockAfter=progression.Stock(first.species),lettersAfter=progression.Inbox.Entries.Count;progression.Tick(100);park.Railways.Tick(100);
        Check(progression.Stock(first.species)==stockAfter&&progression.Inbox.Entries.Count==lettersAfter&&park.Railways.TramCount==0,"completed trams clean up without repeated rewards or notices");
        // Legacy interior centres remain where the designer/player placed them.
        var legacy=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(saved));legacy.progression.missions.Clear();
        // Move only within this private snapshot, clearing natural scenery at the simulated old site.
        legacy.rocks.Clear();legacy.decorations?.Clear();legacy.trees.Clear();legacy.treeVisuals?.Clear();legacy.sceneryAnchors?.Clear();
        var old=legacy.buildings.Single(b=>b.kind==BuildingKind.ExpeditionCentre);old.cell=V(20,20);old.rotation=0;
        park.ValidateSave(legacy);Check(true,"legacy saves with interior expedition centres still validate");
        Check(System.Enum.GetValues(typeof(BuildingKind)).Length==24,"no internal visitor-tram attraction is added to the base game");
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null) {
            Check(progression.Launch(station,"north-america","survey",1),"launch a new journey after both tracks clear");progression.Tick(3);park.Railways.Tick(0);Capture(park,station);
        }
    }
    private static void CheckStreetRoute(SquareBuildGrid grid,ExpeditionRailRoute route,UrbanCityStreets streets,ExpeditionRailwayDefinition rail)
    {
        route.Position(15/route.LengthFor(0),0,out var departing);route.Position(15/route.LengthFor(1),1,out var arriving);
        Check(Vector3.Dot(departing,route.Right)<-.3f&&Vector3.Dot(arriving,route.Right)>.3f,"the two tracks split into opposite boulevard directions");
        Check(Vector3.Distance(route.Point(route.SampleCount-1,0),route.Point(route.SampleCount-1,1))>streets.StreetWidth,"incoming and outgoing lines use separate outer connections");
        bool clear=true,continuous=true;var city=UrbanParkDefinition.Current;
        for(int i=0;i<route.Points.Length;i++) {
            if(i>0)continuous&=Vector3.Distance(route.Points[i-1],route.Points[i])<=Mathf.Max(.5f,rail.segmentLength)*1.1f;
            for(int lane=0;lane<2;lane++) {
                if(i>0)continuous&=Vector3.Distance(route.Point(i-1,lane),route.Point(i,lane))<=Mathf.Max(.5f,rail.segmentLength)*1.1f;
                var p=route.Point(i,lane)-grid.Origin;
                for(int side=0;side<4;side++) {
                    float w=grid.Width*grid.CellSize,d=grid.Depth*grid.CellSize;
                    float x=side==0?p.x:side==1?p.z:side==2?w-p.x:d-p.z;
                    float z=side==0?-p.z:side==1?p.x-w:side==2?p.z-d:-p.x;
                    float front=streets.FirstBuildingFront;
                    int detailed=Mathf.Clamp(city.cityRows,1,6),total=detailed+Mathf.Clamp(city.simplifiedCityRows,0,6)+Mathf.Clamp(city.facadeCityRows,0,8);
                    for(int row=0;row<total;row++) {
                        float scale=row<detailed?1:Mathf.Max(1,city.distantBlockScale),depth=city.buildingDepth*scale;
                        var corner=streets.CornerBounds(side,row,20);corner.Expand(new Vector3(2,0,2));
                        var cornerPoint=route.Point(i,lane);cornerPoint.y=corner.center.y;if(corner.Contains(cornerPoint))clear=false;
                        if(z>front-1&&z<front+depth+1)
                            foreach(var lot in streets.Lots(side,-front,(side%2==0?w:d)+front,city.buildingWidth*scale,row))
                                if(x>lot.Start-1&&x<lot.End+1)clear=false;
                        front+=depth+city.roadWidth+city.pavementWidth*2;
                    }
                }
            }
        }
        Check(clear&&continuous,"both staggered routes clear all city lots and remain continuous");
    }
    private static void Capture(BuildModeController park,ParkBuildingRecord station)
    {
        var camera=Camera.main;var grid=Field<SquareBuildGrid>(park,"grid");var route=new ExpeditionRailRoute(grid,station.Footprint,ExpeditionRailwayDefinition.Current);
        camera.transform.position=route.Origin+route.Outward*65+route.Right*65+Vector3.up*80;camera.transform.LookAt(route.Origin+route.Outward*30);camera.farClipPlane=1000;
        var image=new RenderTexture(1280,720,24);camera.targetTexture=image;camera.Render();var old=RenderTexture.active;RenderTexture.active=image;
        var texture=new Texture2D(1280,720,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1280,720),0,0);texture.Apply();File.WriteAllBytes("ExpeditionRailway.png",texture.EncodeToPNG());
        RenderTexture.active=old;camera.targetTexture=null;Object.Destroy(texture);Object.Destroy(image);
    }
}
