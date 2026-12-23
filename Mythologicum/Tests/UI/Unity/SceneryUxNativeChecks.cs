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
[InitializeOnLoad] public static class SceneryUxNativeChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private const string Running="SceneryUxNativeChecks.running";
    private static IEnumerator steps;private static int checks;private static double began;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"SceneryUxNativeChecksResults.txt");
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Hidden).Invoke(target,args);
    private static void Set(object target,string name,object value){var property=target.GetType().GetProperty(name,Hidden);if(property!=null)property.SetValue(target,value);else target.GetType().GetField(name,Hidden).SetValue(target,value);}
    private static Vector2Int V(int x,int y)=>new Vector2Int(x,y);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;Debug.Log("SCENERY PASS: "+why);}
    static SceneryUxNativeChecks()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);checks=0;began=EditorApplication.timeSinceStartup;steps=Run();}};
        EditorApplication.update+=()=>{if(steps==null||!Application.isPlaying)return;try{if(EditorApplication.timeSinceStartup-began>600)throw new Exception("Timed out");if(steps.MoveNext())return;steps=null;File.WriteAllText(Result,"PASS: "+checks+" corner placement, enrichment, undo, actor picking, fog and scene save/load checks.");EditorApplication.Exit(0);}catch(Exception error){steps=null;Debug.LogException(error);File.WriteAllText(Result,"FAIL after "+checks+": "+error);EditorApplication.Exit(1);}};
    }
    public static void Start()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable validation project required.");
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="SceneryUxValidation";
        if(File.Exists(Result))File.Delete(Result);SessionState.SetBool(Running,true);EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=93742,relief=0,forestDensity=0,featureSize=28});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;park.GetComponent<IsometricCameraController>().enabled=false;
        foreach(var name in new[]{"Enrichment trees","Natural rocks"}){var root=GameObject.Find(name);if(root!=null)foreach(var obstacle in root.GetComponentsInChildren<DemolitionTarget>())obstacle.Demolish();}
        var grid=Field<SquareBuildGrid>(park,"grid");var paths=Field<PathConstruction>(park,"paths");var construction=Field<BuildingConstruction>(park,"buildingConstruction");
        var decorations=Field<DecorationConstruction>(park,"decorations");var trees=Field<TreeConstruction>(park,"trees");var graves=Field<GravestoneConstruction>(park,"graves");var crows=Field<ScarecrowConstruction>(park,"scarecrows");var rocks=Field<RockConstruction>(park,"rocks");var creatures=Field<CreatureWorld>(park,"creatureWorld");
        var entrance=Field<BuildingDefinition[]>(park,"buildingCatalog").Single(item=>item.kind==BuildingKind.ParkEntrance);
        Check(construction.TryPlace(new BuildingFootprint(entrance,V(2,2),0)),"place the park entrance");
        Check(paths.TryPlace(V(13,10)),"place a path next to the intended lamp corner");
        var lamp=decorations.Get("streetlamp");var node=grid.Origin+new Vector3(13*grid.CellSize,0,11*grid.CellSize);
        var anchor=SceneryPlacement.Snap(grid,node+new Vector3(-.05f,0,-.05f),site=>decorations.CanPlace(lamp,site));
        Check(anchor.AtVertex&&anchor.Vertex==V(13,11)&&anchor.Cell==V(12,10),"a pointer near a corner snaps there using the adjacent free ground");
        var center=SceneryPlacement.Snap(grid,grid.CellCenter(V(16,10)),site=>decorations.CanPlace(lamp,site));
        Check(!center.AtVertex&&center.Cell==V(16,10),"a pointer near a tile centre retains centre snapping");
        Call(park,"SelectDecoration",lamp);Set(park,"sceneryAnchor",anchor);Set(park,"buildingRotation",1);
        Check((bool)Call(park,"PlaceDecoration",anchor.Cell),"place a corner lamp through the real construction and economy pipeline");
        var record=decorations.RecordAt(anchor.Cell);
        Check(Vector3.Distance(record.Root.transform.position,anchor.Position(grid))<.001f&&grid.IsPublicPath(V(13,10)),"lamp stands on the path edge without replacing the path");
        Check(!decorations.CanPlace(lamp,new SceneryAnchor(V(13,11),anchor.Vertex)),"another owner cell cannot duplicate the occupied vertex");
        Check(park.UndoLastConstruction()&&grid.Scenery.Available(anchor),"undo releases the corner reservation");
        yield return null;
        Call(park,"SelectDecoration",lamp);Set(park,"sceneryAnchor",anchor);Set(park,"buildingRotation",1);
        Check((bool)Call(park,"PlaceDecoration",anchor.Cell),"the same corner can be used after undo");
        var tree=new SceneryAnchor(V(20,10),V(21,11));var grave=new SceneryAnchor(V(25,10),V(26,11));var crow=new SceneryAnchor(V(30,10),V(31,11));var rock=new SceneryAnchor(V(35,10),V(36,11));
        Check(trees.TryPlace(tree)&&graves.TryPlace(grave)&&crows.TryPlace(crow)&&rocks.TryPlace(rock),"trees, gravestones, scarecrows and rocks share corner placement");
        Check(!graves.CanPlace(new SceneryAnchor(rock.Cell,rock.Cell)),"different corner positions cannot create conflicting enrichment registrations in the same cell");
        Check(park.Environment.TreesAt(tree.Cell)==1&&park.Environment.GravestonesAt(grave.Cell)==1&&park.Environment.ScarecrowsAt(crow.Cell)==1,"corner enrichment is counted once in its habitat cell");
        Check(grid.WorldToCell(grid.Scenery.ResourcePosition(grid,tree.Cell))==tree.Cell&&Vector3.Distance(grid.Scenery.ResourcePosition(grid,tree.Cell),tree.Position(grid))<.12f,"tree interaction targets stay near the real trunk and inside their registered habitat cell");
        trees.RefreshTerrain();graves.RefreshTerrain();crows.RefreshTerrain();rocks.RefreshTerrain();decorations.RefreshTerrain();
        Check(Vector3.Distance(Field<Dictionary<Vector2Int,GameObject>>(trees,"trees")[tree.Cell].transform.position,tree.Position(grid))<.001f,"terrain attachment refresh preserves a tree's corner position");
        var bush=new SceneryAnchor(V(15,20),V(16,21));Check(decorations.TryPlace(decorations.Get("food-bush"),bush),"food plants also accept corner placement");
        var water=new List<WaterSurfaceEdit>();for(int z=30;z<36;z++)for(int x=31;x<37;x++)water.Add(new WaterSurfaceEdit(V(x,z),true,1));
        Check(grid.Habitat.TryApplyTankWaterSurfaces(water,out _,-4),"create an aquarium floor");var coral=new SceneryAnchor(V(33,32),V(34,33));
        Check(decorations.TryPlace(decorations.Get("coral"),coral),"aquarium coral can use an interior vertex");
        Check(Mathf.Abs(decorations.RecordAt(coral.Cell).Root.transform.position.y+4)<.001f,"corner aquarium scenery rests on its owner's excavated floor");
        var visuals=Object.FindFirstObjectByType<ParkWeatherVisuals>();var weather=WeatherVisualDefinition.Current;
        Check(!RenderSettings.fog,"distance fog is disabled during park gameplay");
        foreach(WeatherKind kind in Enum.GetValues(typeof(WeatherKind))){var state=weather.State(kind);visuals.Manager.ApplyBlend(state,state,1);Check(!RenderSettings.fog,"weather changes do not re-enable distance haze: "+kind);}
        var goat=Resources.Load<CreatureDefinition>("Creatures/Goat");Check(creatures.TrySpawn(goat,V(14,26)),"spawn a creature for picking checks");var actor=creatures.Agents.Last();var body=actor.GetComponent<Collider>();var size=body.bounds.size;int colliders=actor.GetComponentsInChildren<Collider>().Length;
        var oldCell=actor.Cell;var oldPosition=actor.transform.position;Set(actor,"Cell",tree.Cell);actor.transform.position=grid.CellCenter(tree.Cell);
        Check(!(bool)Call(creatures,"AtResource",actor,tree.Cell),"being in the tree's logical tile does not count as reaching a corner trunk");
        actor.transform.position=grid.Scenery.ResourcePosition(grid,tree.Cell);Check((bool)Call(creatures,"AtResource",actor,tree.Cell),"resource arrival recognizes the real corner interaction point");Set(actor,"Cell",oldCell);actor.transform.position=oldPosition;
        var camera=Camera.main;camera.transform.position=body.bounds.center+new Vector3(0,10,-10);camera.transform.LookAt(body.bounds.center);Physics.SyncTransforms();
        Vector3 screen=camera.WorldToScreenPoint(body.bounds.center);float right=float.MinValue;
        for(int i=0;i<8;i++){var p=body.bounds.center+Vector3.Scale(body.bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));right=Mathf.Max(right,camera.WorldToScreenPoint(p).x);}
        float padding=CreatureSimulationDefinition.Current.inspectionPaddingPixels*camera.pixelHeight/1080f;
        var pointer=new Vector2(right+padding*.6f,screen.y);
        Check(!body.Raycast(camera.ScreenPointToRay(pointer),out _,camera.farClipPlane),"the tolerant click genuinely misses the physical creature collider");
        Check(ActorPicking.Pick(camera,creatures.Agents,pointer,null,CreatureSimulationDefinition.Current.inspectionPaddingPixels)==body,"padded screen-space picking finds the creature before enclosure fallback");
        Check((bool)Call(park,"TryInspectObject",body)&&Field<CreatureAgent>(Field<CreatureInspection>(park,"creatureInspection"),"selected")==actor,"the selected collider opens the creature info panel");Call(park,"ClearInspections");
        Check(actor.GetComponentsInChildren<Collider>().Length==colliders&&body.bounds.size==size,"selection tolerance adds no collider and changes no physical body size");
        var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);blocker.transform.position=Vector3.Lerp(camera.transform.position,body.bounds.center,.5f);blocker.transform.localScale=Vector3.one*3;blocker.AddComponent<BuildingSelection>().Initialize(construction.Network.Entrance);Physics.SyncTransforms();
        Check(ActorPicking.Pick(camera,creatures.Agents,pointer,blocker.GetComponent<Collider>(),CreatureSimulationDefinition.Current.inspectionPaddingPixels)==null,"padded picking does not select creatures hidden behind a building");Object.Destroy(blocker);yield return null;
        var saved=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark()));park.ValidateSave(saved);
        Check(saved.sceneryAnchors.Count==7,"production saves retain all seven corner placements separately from legacy cell coordinates");
        var invalid=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(saved));invalid.sceneryAnchors[0].vertex+=V(8,8);bool rejected=false;try{park.ValidateSave(invalid);}catch(InvalidDataException){rejected=true;}Check(rejected,"invalid corner metadata is rejected");
        var previous=park;ParkSaveStore.Pending=saved;SceneTransition.Load("GameScene");
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()==previous||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;grid=Field<SquareBuildGrid>(park,"grid");decorations=Field<DecorationConstruction>(park,"decorations");
        Check(grid.Scenery.Capture().Count==7&&Vector3.Distance(decorations.RecordAt(anchor.Cell).Root.transform.position,anchor.Position(grid))<.001f,"actual scene load restores corner reservations and the lamp position");
        Check(Vector3.Distance(decorations.RecordAt(coral.Cell).Root.transform.position,coral.Position(grid))<.001f&&!RenderSettings.fog,"aquarium corner scenery and disabled haze survive loading");
        Check(decorations.TryRemove(anchor.Cell)&&grid.Scenery.Available(anchor)&&grid.IsPublicPath(V(13,10)),"demolition frees a loaded corner without removing its neighboring path");
    }
}
