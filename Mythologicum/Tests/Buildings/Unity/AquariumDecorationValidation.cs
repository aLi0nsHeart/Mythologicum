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

/// <summary>Disposable project only: imported decoration data and real construction/simulation/save integration.</summary>
[InitializeOnLoad]public static class AquariumDecorationValidation
{
    private const string Running="AquariumDecorationValidation.running";
    private const BindingFlags Members=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static IEnumerator steps;private static double started;private static int checks;private static string slot;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"AquariumDecorationResults.txt");
    private static T Field<T>(object value,string name)=>(T)value.GetType().GetField(name,Members).GetValue(value);
    private static void Set(object value,string name,object item)=>value.GetType().GetField(name,Members).SetValue(value,item);
    private static object Call(object value,string name,params object[] args)=>value.GetType().GetMethod(name,Members).Invoke(value,args);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;Debug.Log("DECORATION PASS: "+why);}
    private static Vector2Int C(int x,int y)=>new Vector2Int(x,y);
    static AquariumDecorationValidation()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);started=EditorApplication.timeSinceStartup;checks=0;steps=Run();}};
        EditorApplication.update+=Tick;
    }
    public static void Start()
    {
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="AquariumDecorationValidation";
        SessionState.SetBool(Running,true);if(File.Exists(Result))File.Delete(Result);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        if(steps==null||!Application.isPlaying)return;
        try
        {
            if(EditorApplication.timeSinceStartup-started>300||SceneTransition.HasFailed)throw new Exception("Decoration preparation failed or timed out.");
            if(steps.MoveNext())return;steps=null;Cleanup();File.WriteAllText(Result,"PASS: "+checks+" decoration import, construction, aquarium floor, swimming, scenery rewards, bounded rendering, Undo, demolition and production disk/scene save/load checks.");EditorApplication.Exit(0);
        }
        catch(Exception e){steps=null;Cleanup();File.WriteAllText(Result,"FAIL after "+checks+": "+e);Debug.LogException(e);EditorApplication.Exit(1);}
    }
    private static void Reject(Action action,string why)
    {bool rejected=false;try{action();}catch(InvalidDataException){rejected=true;}Check(rejected,why);}
    private static void Refresh(BuildModeController park){Call(park,"RefreshSpecialEnclosures");Call(park,"RefreshTerrainAttachments");Physics.SyncTransforms();}
    private static IEnumerator Run()
    {
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=8356,relief=0,forestDensity=0,featureSize=28});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;
        park.GetComponent<IsometricCameraController>().enabled=false;
        Call(park,"SelectTool",Enum.ToObject(typeof(BuildModeController).GetNestedType("Tool",BindingFlags.NonPublic),0));
        foreach(var name in new[]{"Enrichment trees","Natural rocks"}){var group=GameObject.Find(name);if(group!=null)foreach(var target in group.GetComponentsInChildren<DemolitionTarget>())target.Demolish();}
        GameObject.Find("Prototype Landmarks")?.SetActive(false);Physics.SyncTransforms();
        var grid=Field<SquareBuildGrid>(park,"grid");var buildings=Field<BuildingConstruction>(park,"buildingConstruction");var paths=Field<PathConstruction>(park,"paths");
        var fences=Field<FenceConstruction>(park,"fences");var world=Field<CreatureWorld>(park,"creatureWorld");var decorations=Field<DecorationConstruction>(park,"decorations");
        var catalogue=Resources.Load<DecorationDefinition>("Decorations/DefaultDecorations");
        var groups=Field<System.Collections.Generic.Dictionary<ConstructionCategory,GameObject>>(Field<ConstructionPalette>(park,"palette"),"groups");
        foreach(var id in new[]{"coral","seaweed","sunken-boat"})
        {
            Check(groups[ConstructionCategory.Enclosures].GetComponentsInChildren<UnityEngine.UI.Button>(true).Any(b=>b.name=="Decoration "+id),"Aquarium scenery appears in Enclosures: "+id);
            Check(!groups[ConstructionCategory.Decorations].GetComponentsInChildren<UnityEngine.UI.Button>(true).Any(b=>b.name=="Decoration "+id),"Aquarium scenery is absent from public Decorations: "+id);
        }
        Check(catalogue.decorations.Length==10&&catalogue.decorations.Count(d=>d.aquariumOnly)==3,"Actual imported YAML contains park scenery, three aquarium items and two forage plants");
        Check(catalogue.scenerySamplesPerFrame==8&&catalogue.scenerySampleInterval==3&&catalogue.scenerySatisfactionPerSecond==.12f,"Actual imported scenery balance values are correct");
        foreach(var item in decorations.Catalogue)
        {
            Check(Loc.Resolve(item.displayName)!=item.displayName,"English localization resolves "+item.id);
            var source=File.ReadAllText("Assets/Mythologicum/UI/Resources/ConstructionIcons.asset");
            Check(source.Contains("id: decoration."+item.id),"Construction icon is assigned for "+item.id);
        }
        var entrance=Field<BuildingDefinition[]>(park,"buildingCatalog").Single(a=>a.kind==BuildingKind.ParkEntrance).Copy();
        entrance.width=entrance.depth=1;entrance.height=1;entrance.entranceColumn=0;entrance.visualPrefab=null;
        Check(buildings.TryPlace(new BuildingFootprint(entrance,C(2,2),0)),"Place park entrance");
        for(int x=2;x<=20;x++)Check(paths.TryPlace(C(x,1)),"Main public path");
        for(int y=2;y<=5;y++)Check(paths.TryPlace(C(4,y)),"Scenery approach");
        for(int x=5;x<=20;x++)Check(paths.TryPlace(C(x,5)),"Scenery frontage");
        buildings.Network.Refresh();
        bool Place(string id,Vector2Int cell,int rotation=0)
        {Call(park,"SelectDecoration",decorations.Get(id));Set(park,"buildingRotation",rotation);Physics.SyncTransforms();return (bool)Call(park,"PlaceDecoration",cell);}
        int index=0;
        foreach(var item in decorations.Catalogue.Where(d=>!d.aquariumOnly&&!d.isFoodPlant))
        {
            var cell=C(4+index*4,6);float before=park.Economy.Balance;
            Check(Place(item.id,cell,index%4),"Player tool places "+item.id);
            Check(Mathf.Abs(before-park.Economy.Balance-item.constructionCost)<.01f,"Normal purchase price charged "+item.id);
            Check(Field<object>(park,"tool").ToString()=="Decoration","Repeated placement remains selected");index++;
        }
        Check(!Place("coral",C(22,6)),"Coral cannot be placed on dry ground");
        Check(!decorations.CanPlace(decorations.Get("flowerbed"),C(4,5)),"Decorations cannot overwrite visitor paths");
        for(int x=24;x<36;x++){Check(fences.TryPlace(new FenceEdge(C(x,14),true),FenceKind.Aquarium),"South aquarium wall");Check(fences.TryPlace(new FenceEdge(C(x,26),true),FenceKind.Aquarium),"North aquarium wall");}
        for(int y=14;y<26;y++){Check(fences.TryPlace(new FenceEdge(C(24,y),false),FenceKind.Aquarium),"West aquarium wall");Check(fences.TryPlace(new FenceEdge(C(36,y),false),FenceKind.Aquarium),"East aquarium wall");}
        Refresh(park);Check(grid.Habitat.HasTankFloor(C(28,18)),"Real aquarium closure excavates the floor");
        var camera=park.GetComponent<IsometricCameraController>();float cameraHeight=0;
        for(int x=23;x<=36;x++)
        {
            var point=grid.CellCenter(C(x,20));camera.FocusOn(point);
            float surface=grid.Habitat.HasWaterSurface(C(x,20))?grid.Habitat.WaterLevel(C(x,20)):grid.GroundHeight(point);
            Check(Mathf.Abs(camera.SavedFocus.y-surface)<.001f,"Free camera follows visible land/water surface across pool at x="+x);
            if(x==23)cameraHeight=camera.transform.position.y-surface;
            Check(Mathf.Abs(camera.transform.position.y-surface-cameraHeight)<.001f,"Pool crossing preserves camera altitude above the visible surface at x="+x);
        }
        Check(Mathf.Abs(grid.GroundHeight(grid.CellCenter(C(28,18)))-grid.Habitat.TankFloor(C(28,18)))<.001f,"Camera correction preserves the real ground sampler for actors and construction");
        Check(!decorations.CanPlace(decorations.Get("fountain"),C(28,18)),"Land decorations cannot be placed underwater");
        var shallow=new SquareBuildGrid(Vector3.zero,2,4,4);
        Check(shallow.Habitat.TryApplyTankWaterSurfaces(new[]{new WaterSurfaceEdit(C(1,1),true,1)},out _,0),"Create shallow-water test cell");
        Check(!DecorationConstruction.SuitableGround(shallow,decorations.Get("coral"),C(1,1)),"Too-shallow water rejects underwater artwork");
        int aqIndex=0;
        foreach(var item in decorations.Catalogue.Where(d=>d.aquariumOnly))
        {
            var cell=C(26+aqIndex*3,17);
            Check(Place(item.id,cell,aqIndex),"Player tool places aquarium "+item.id);
            var record=decorations.RecordAt(cell);
            Check(Mathf.Abs(record.Root.transform.position.y-grid.Habitat.TankFloor(cell))<.001f,"Artwork rests on tank floor: "+item.id);
            Check(grid.ContentAt(cell)==BuildCellContent.AquariumDecoration,"Only the construction floor is reserved");
            Check(record.Root.GetComponent<BoxCollider>().isTrigger,"Picking collider does not block swimmers");
            Check(!decorations.CanPlace(item,cell),"No overlapping aquarium floor decorations");aqIndex++;
        }
        Check(park.UndoLastConstruction()&&decorations.RecordAt(C(32,17))==null&&grid.Habitat.IsWater(C(32,17)),"Undo removes wreck without draining or altering tank");
        yield return null;
        Check(Place("sunken-boat",C(32,17),3),"Wreck can be replaced after Undo");
        Check(decorations.TryRemove(C(29,17))&&grid.ContentAt(C(29,17))==BuildCellContent.Empty,"Shared demolition frees the aquarium floor");
        yield return null;Check(Place("seaweed",C(29,17),1),"Seaweed can be replaced after demolition");
        yield return null;Physics.SyncTransforms();
        foreach(var record in decorations.Records)
        {
            var renderers=record.Root.GetComponentsInChildren<MeshRenderer>();
            Check(renderers.Length>0&&renderers.Length<=3,"Generated artwork is combined into at most three renderers: "+record.Definition.id);
            foreach(var filter in record.Root.GetComponentsInChildren<MeshFilter>())
                Check(filter.sharedMesh.normals.All(n=>!float.IsNaN(n.x)&&n.sqrMagnitude>.8f),"Generated meshes have finite normals: "+record.Definition.id);
            if(record.Definition.visualKind!=DecorationVisualKind.Streetlamp)
                Check(renderers.All(r=>!r.sharedMaterial.IsKeywordEnabled("_EMISSION")),"Non-lamp scenery has no inherited emission");
        }
        var whale=Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Illhveli"));whale.name="Illhveli";
        whale.needsFood=false;whale.initialHunger=whale.hungerPerSecond=whale.energyDrainPerSecond=0;whale.initialEnergy=100;whale.preyTags=CreatureTags.None;whale.Thirst.needsWater=false;
        Check(world.TrySpawn(whale,C(26,17)),"Whale spawns above coral rather than losing its swimming space");
        var navigation=new CreatureNavigation(grid,fences.Layout,canSwim:true,waterOnly:true);
        Check(navigation.FindPath(C(26,17),C(32,17)).Count==7,"Aquatic route crosses coral, seaweed and boat cells");

        // Isolate a single scenery type for duplicate and occlusion checks, then restore tuning.
        var scores=decorations.Catalogue.ToDictionary(d=>d.id,d=>d.scenicValue);
        foreach(var d in decorations.Catalogue)d.scenicValue=d.id=="winged-statue"?3:0;
        var eye=grid.CellCenter(C(16,5))+Vector3.up*1.3f;
        Check(Mathf.Abs(decorations.VisibleSceneryScore(eye)-3)<.001f,"Visible nearby statue contributes its scenic value");
        Check(Place("winged-statue",C(17,6)),"Place a duplicate statue");
        Check(Mathf.Abs(decorations.VisibleSceneryScore(eye)-3)<.001f,"Duplicate scenery does not multiply the reward");
        var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);blocker.transform.position=eye+Vector3.forward;blocker.transform.localScale=new Vector3(8,5,.3f);Physics.SyncTransforms();
        Check(decorations.VisibleSceneryScore(eye)==0,"Solid obstruction blocks scenery appreciation");
        blocker.SetActive(false);Object.Destroy(blocker);
        foreach(var d in decorations.Catalogue)d.scenicValue=scores[d.id];
        var guest=(VisitorAgent)Call(park.Visitors,"RestoreGuestWithType",C(16,5),VisitorType.Wonderlust);
        guest.Mood.Restore(50,0,0,false);
        Call(park.Visitors,"BeginSceneryTick");Call(park.Visitors,"AppreciateScenery",guest,1f,false);
        float gained=guest.Mood.Satisfaction-50;
        Check(gained>0&&gained<=catalogue.scenerySatisfactionPerSecond+.001f,"Visitor receives a bounded scenery satisfaction reward");
        float happy=guest.Mood.Satisfaction;Call(park.Visitors,"AppreciateScenery",guest,1f,true);
        Check(guest.Mood.Satisfaction==happy,"Danger prevents scenery rewards");
        Check(decorations.VisibleSceneryScore(grid.CellCenter(C(48,48))+Vector3.up)==0,"Far-away decorations do not reward visitors");
        var saved=park.CapturePark();park.ValidateSave(saved);
        Check(saved.decorations.Count==9&&saved.creatures.Any(c=>c.cell==C(26,17)),"Save accepts a swimmer sharing the water column with coral");
        var invalid=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(saved));invalid.decorations.Single(d=>d.id=="coral").cell=C(42,42);
        Reject(()=>park.ValidateSave(invalid),"Save validation rejects aquarium scenery on land");
        invalid=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(saved));invalid.decorations.Add(invalid.decorations[0]);
        Reject(()=>park.ValidateSave(invalid),"Save validation rejects duplicate decoration reservations");
        slot=ParkSaveStore.NewManualSlotId();ParkSaveStore.WriteSlot(saved,slot,"Aquarium decoration validation");ParkSaveStore.Pending=ParkSaveStore.ReadSlot(slot);
        Check(SceneTransition.Load("GameScene"),"Load the saved park through production scene transition");
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;
        grid=Field<SquareBuildGrid>(park,"grid");decorations=Field<DecorationConstruction>(park,"decorations");
        var restored=park.CapturePark();park.ValidateSave(restored);
        Check(restored.decorations.Count==saved.decorations.Count,"All land and aquarium decorations survive actual save/load");
        foreach(var item in saved.decorations)
        {
            var record=decorations.RecordAt(item.cell);
            Check(record!=null&&record.Definition.id==item.id&&record.Rotation==item.rotation,"Saved ID, location and rotation survive: "+item.id);
            if(record.Definition.aquariumOnly)Check(Mathf.Abs(record.Root.transform.position.y-grid.Habitat.TankFloor(item.cell))<.001f,"Restored artwork remains on the tank floor");
        }
        Check(restored.creatures.Any(c=>c.species=="Illhveli"&&c.cell==C(26,17)),"Whale above coral survives load");
    }
    private static void Cleanup()
    {if(slot==null)return;try{ParkSaveStore.DeleteSlot(slot);}catch(Exception e){Debug.LogException(e);}slot=null;}
}
