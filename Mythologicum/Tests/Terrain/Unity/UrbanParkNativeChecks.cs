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
[InitializeOnLoad] public static class UrbanParkNativeChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private const string Running="UrbanParkNativeChecks.running";
    private static IEnumerator steps;private static int checks;private static double began;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"UrbanParkNativeChecksResults.txt");
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Hidden).Invoke(target,args);
    private static void Set(object target,string name,object value)
    {var property=target.GetType().GetProperty(name,Hidden);if(property!=null)property.SetValue(target,value);else target.GetType().GetField(name,Hidden).SetValue(target,value);}
    private static Vector2Int V(int x,int y)=>new Vector2Int(x,y);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;Debug.Log("URBAN PASS: "+why);}
    static UrbanParkNativeChecks()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);checks=0;began=EditorApplication.timeSinceStartup;steps=Run();}};
        EditorApplication.update+=()=>{if(steps==null||!Application.isPlaying)return;try{if(EditorApplication.timeSinceStartup-began>600)throw new Exception("Timed out");if(steps.MoveNext())return;steps=null;File.WriteAllText(Result,"PASS: "+checks+" urban generation, city, boundary, entrances, visitors, ponds, aquariums and save checks.");EditorApplication.Exit(0);}catch(Exception error){steps=null;Debug.LogException(error);File.WriteAllText(Result,"FAIL after "+checks+": "+error);EditorApplication.Exit(1);}};
    }
    public static void Start()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable validation project required.");
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="UrbanParkValidation";
        if(File.Exists(Result))File.Delete(Result);SessionState.SetBool(Running,true);EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static void Capture(string name)
    {typeof(ExhibitionStyleNativeChecks).GetMethod("Capture",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{name,SceneTransition.GameplayCanvas.gameObject,1280,720});}
    private static IEnumerator Run()
    {
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        var navigation=Object.FindFirstObjectByType<SceneNavigation>();
        NewGameSetup.Open(SceneTransition.GameplayCanvas,options=>navigation.StartConfiguredGame(options));var setup=Object.FindFirstObjectByType<NewGameSetup>();
        Check(setup.CurrentOptions.cityPark&&setup.PondButtons.Count==3,"new-game menu defaults to a city park and exposes three pond choices");
        setup.PondButtons[2].onClick.Invoke();setup.FlushPreview();var options=setup.CurrentOptions;
        Check(options.ponds==NaturalPondMode.CentralPond&&UrbanLandscapeGeneration.HasPond(options),"central pond selection changes the real generation options");
        yield return null;Capture("Urban-Map-Generation");setup.CreateButton.onClick.Invoke();
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;park.GetComponent<IsometricCameraController>().enabled=false;
        var grid=Field<SquareBuildGrid>(park,"grid");var construction=Field<BuildingConstruction>(park,"buildingConstruction");var network=construction.Network;var paths=Field<PathConstruction>(park,"paths");var visitors=Field<VisitorWorld>(park,"visitorWorld");
        var urban=Field<UrbanParkSurroundings>(park,"urbanSurroundings");
        var imported=Resources.Load<UrbanParkDefinition>("Terrain/UrbanPark");
        Check(imported!=null&&imported==UrbanParkDefinition.Current&&imported.flatBorderCells==6&&imported.cityRows==3&&Mathf.Approximately(imported.naturalWaterLevel,1.5f),"Unity imports the urban settings asset and its later serialized fields");
        Check(imported.borderFeatherCells==9&&imported.simplifiedCityRows==2&&imported.facadeCityRows==4&&imported.horizonGroundExtent>=2000,"Unity imports the feathering and distant city settings");
        Check(UrbanLandscapeGeneration.BorderBlend(6,25,50,50,2471)==0&&UrbanLandscapeGeneration.BorderBlend(8,25,50,50,2471)<UrbanLandscapeGeneration.BorderBlend(12,25,50,50,2471),"the protected strip has a broad gradual transition rather than a three-cell step");
        Check(Mathf.Abs(UrbanLandscapeGeneration.BorderBlend(10,18,50,50,2471)-UrbanLandscapeGeneration.BorderBlend(10,30,50,50,2471))>.001f,"the feathered inner edge varies along the boundary");
        Check(MapGenerationMenuDefinition.Current.pondButtonSize.y==36,"Unity imports editable pond control dimensions");
        Check(grid.CityPark&&urban!=null,"the configured game builds its city surround");
        Check(urban.Root.GetComponentsInChildren<MeshRenderer>().Length<=12&&urban.Root.GetComponentsInChildren<Collider>().All(c=>!c.enabled),"city geometry is batched and has no gameplay colliders");
        var facadeView=urban.Root.transform.Find("Distant city facade images");
        Check(facadeView!=null&&facadeView.GetComponent<MeshFilter>().sharedMesh.vertexCount>0&&facadeView.GetComponent<MeshFilter>().sharedMesh.vertexCount<15000,"distant city rows use inexpensive textured facade geometry");
        var facadeMaterial=facadeView.GetComponent<MeshRenderer>().sharedMaterial;
        Check(facadeMaterial.shader.isSupported&&facadeMaterial.GetTexture("_BaseMap")!=null,"the facade atlas and build-safe URP shader are present");
        Check(urban.Root.transform.Find("City boulevards").GetComponent<MeshFilter>().sharedMesh.bounds.size.x>4000,"ground extends beyond the visible city instead of ending at a square platform");
        int cityBuilds=UrbanParkSurroundings.CityBuildCount;
        var sharedCityMesh=urban.Root.transform.Find("Parisian stone facades 0").GetComponent<MeshFilter>().sharedMesh;
        var alternateField=new GridHeightField(grid.Width,grid.Depth,grid.CellSize);alternateField.Generate(99817,0,28);
        var alternateGrid=new SquareBuildGrid(Vector3.zero,grid.CellSize,grid.Width,grid.Depth,alternateField);
        var cityMaterial=urban.Root.transform.Find("Parisian stone facades 0").GetComponent<MeshRenderer>().sharedMaterial;
        var alternateCity=new UrbanParkSurroundings(alternateGrid,new ParkBuildingNetwork(alternateGrid,new FenceLayout(alternateGrid,park.Barriers.Rules)),cityMaterial);
        Check(alternateCity.UsedCachedGeometry&&UrbanParkSurroundings.CityBuildCount==cityBuilds,"a different terrain seed reuses the already generated skyline");alternateCity.Dispose();alternateCity.Dispose();
        Check(sharedCityMesh!=null&&facadeMaterial!=null,"disposing another city instance, even twice, does not destroy shared meshes or materials");
        Check(!sharedCityMesh.isReadable,"cached city meshes release their redundant CPU geometry after upload");
        int originalCitySeed=imported.citySeed;imported.citySeed++;
        alternateCity=new UrbanParkSurroundings(alternateGrid,new ParkBuildingNetwork(alternateGrid,new FenceLayout(alternateGrid,park.Barriers.Rules)),cityMaterial);
        Check(!alternateCity.UsedCachedGeometry&&UrbanParkSurroundings.CityBuildCount==cityBuilds+1,"changing city settings invalidates cached geometry");alternateCity.Dispose();imported.citySeed=originalCitySeed;cityBuilds=UrbanParkSurroundings.CityBuildCount;
        Check(!park.Barriers.Edges.Any(),"the decorative iron perimeter does not create gameplay fence segments");
        bool flat=true;int band=UrbanParkDefinition.Current.flatBorderCells;
        for(int z=0;z<=grid.Depth;z++)for(int x=0;x<=grid.Width;x++)if(Mathf.Min(x,z,grid.Width-x,grid.Depth-z)<=band)flat&=Mathf.Abs(grid.Terrain.Node(x,z)-UrbanParkDefinition.Current.borderHeight)<.001f;
        Check(flat,"the full entrance strip stays flat under the woodland");
        Check(!grid.Terrain.TryEdit(grid,new Vector2(1,1),2,3,TerrainBrushMode.Lower,0,out _),"terraforming cannot distort the city boundary strip");
        Check(!grid.Terrain.TryPlanEnclosedBasin(grid,new[]{V(1,1),V(2,1),V(1,2),V(2,2)},3,2,null,out _,out _),"aquarium excavation also preserves the city boundary strip");
        var wet=grid.Habitat.WaterSurfaceCells.ToArray();float water=grid.Origin.y+UrbanParkDefinition.Current.naturalWaterLevel;
        Check(wet.Length>0&&wet.All(cell=>grid.Habitat.WaterLevel(cell)==water&&!grid.Habitat.HasTankFloor(cell)&&grid.Habitat.BiomeAt(cell)!=HabitatBiome.Aquarium),"the central natural pond shares one level and has no constructed aquarium floor");
        bool dryBanks=true;var biomes=new HashSet<HabitatBiome>();
        for(int z=0;z<grid.Depth;z++)for(int x=0;x<grid.Width;x++)
        {var cell=V(x,z);biomes.Add(grid.Habitat.BiomeAt(cell));if(!grid.Habitat.HasWaterSurface(cell))dryBanks&=grid.Origin.y+Mathf.Min(grid.Terrain.Node(x,z),grid.Terrain.Node(x+1,z),grid.Terrain.Node(x,z+1),grid.Terrain.Node(x+1,z+1))>=water-.001f;}
        Check(dryBanks&&biomes.Count>=5,"dry pond banks stand above the common water level and natural biomes vary across the map");
        var small=new MapGenerationOptions{width=32,depth=32,cityPark=true,ponds=NaturalPondMode.None,relief=0,forestDensity=0,seed=12};
        var smallField=small.CreateHeightField();var model=new SquareBuildGrid(Vector3.zero,2,32,32,smallField){CityPark=true};model.Habitat.ConfigureNaturalWater(true,UrbanParkDefinition.Current.naturalWaterLevel);
        Check(!model.Habitat.WaterCells.Any(),"None creates a pond-free initial landscape");
        Check(smallField.TryEdit(model,new Vector2(16,16),3,2,TerrainBrushMode.Lower,0,out _)&&model.Habitat.IsNaturalPond(V(16,16)),"lowering interior terrain below the common level creates natural water");
        Check(model.Habitat.TryApplyTankWaterSurfaces(new[]{new WaterSurfaceEdit(V(20,20),true,8)},out _,0)&&model.Habitat.WaterLevel(V(20,20))==8&&model.Habitat.WaterLevel(V(16,16))==UrbanParkDefinition.Current.naturalWaterLevel,"an aquarium can retain a different water level from the natural pond");
        bool automaticWet=false,automaticDry=false;
        for(int seed=0;seed<30;seed++){small.seed=seed;small.ponds=NaturalPondMode.Automatic;if(UrbanLandscapeGeneration.HasPond(small))automaticWet=true;else automaticDry=true;}
        Check(automaticWet&&automaticDry,"automatic seeds produce both pond and pond-free maps");
        var definition=Field<BuildingDefinition[]>(park,"buildingCatalog").Single(d=>d.kind==BuildingKind.ParkEntrance);
        foreach(var point in new[]{V(grid.Width/2,0),V(0,grid.Depth/2),V(grid.Width/2,grid.Depth-1),V(grid.Width-1,grid.Depth/2)})
        {
            var snapped=grid.SnapEntrance(definition,grid.CellCenter(point));
            Check(grid.BoundaryEntrance(snapped)&&grid.Contains(snapped.AccessCell)&&!grid.OnMapEdge(snapped.AccessCell),"all four boundary orientations face their path door inward: "+point);
            Check(snapped.Cells().All(c=>park.Environment.TreesAt(c)==0)&&park.Environment.TreesAt(snapped.AccessCell)==0,"central entrance and door path are tree-free at "+point);
        }
        Check(!construction.CanPlace(new BuildingFootprint(definition,V(20,20),0)),"interior entrance placement is rejected");
        float stars=0;network.StarRating=()=>stars;
        var first=grid.SnapEntrance(definition,grid.CellCenter(V(grid.Width/2,0)));
        Check(grid.BoundaryEntrance(first)&&construction.TryPlace(first),"entrance snaps to the south boundary with its path door inside");var entranceA=network.Entrances.Last();entranceA.SetPrice(2);
        Check(!network.CanAddEntrance&&visitors.MaximumVisitors==0,"zero-star park has one slot and a disconnected entrance admits no visitors");
        visitors.Definition.maximumVisitors=2;
        for(int x=first.AccessCell.x-6;x<=first.AccessCell.x+6;x++)Check(paths.TryPlace(V(x,first.AccessCell.y)),"south public paths "+x);network.Refresh();
        Check(entranceA.IsOpen&&visitors.MaximumVisitors==2,"one open entrance uses the base visitor capacity");
        stars=1;Check(network.CanAddEntrance&&network.EntranceLimit==2,"one full star unlocks a second entrance slot");
        var second=grid.SnapEntrance(definition,grid.CellCenter(V(0,grid.Depth/2)));
        if(!construction.CanPlace(second))Debug.Log("URBAN diagnostic west: network="+network.CanPlace(second)+" foundation="+grid.Terrain.TryPlanFoundation(second,grid,out _)+" size="+second.Width+","+second.Depth+" anchor="+second.Anchor+" hits="+string.Join(",",Physics.OverlapBox(construction.PreviewPosition(second)+Vector3.up*definition.height*.5f,new Vector3(second.Width*grid.CellSize*.5f-.05f,definition.height*.5f-.01f,second.Depth*grid.CellSize*.5f-.05f)).Select(hit=>hit.name)));
        Check(construction.TryPlace(second),"place the west entrance");var entranceB=network.Entrances.Last();entranceB.SetPrice(3);Check(paths.TryPlace(second.AccessCell),"west public door path");network.Refresh();
        Check(visitors.MaximumVisitors==4&&network.IsPathConnected(first.AccessCell)&&network.IsPathConnected(second.AccessCell),"separate entrances both seed public access and the second doubles capacity");
        var firstGuest=visitors.TrySpawn();var secondGuest=visitors.TrySpawn();
        Check(firstGuest!=null&&secondGuest!=null&&firstGuest.Actor.Cell!=secondGuest.Actor.Cell&&entranceA.Revenue==2&&entranceB.Revenue==3,"admissions use both entrances and charge the corresponding ticket prices");
        Set(firstGuest.Actor,"Cell",V(first.AccessCell.x-5,first.AccessCell.y));firstGuest.Actor.transform.position=grid.ActorPosition(firstGuest.Actor.Cell,firstGuest.Actor.Definition.bodyScale.y);
        Set(secondGuest.Actor,"Cell",V(first.AccessCell.x-4,first.AccessCell.y));secondGuest.Actor.transform.position=grid.ActorPosition(secondGuest.Actor.Cell,secondGuest.Actor.Definition.bodyScale.y);
        var third=grid.SnapEntrance(definition,grid.CellCenter(V(grid.Width/2,grid.Depth-1)));
        Check(!construction.CanPlace(third),"a third entrance requires another full star");stars=2;
        Check(construction.TryPlace(third)&&paths.TryPlace(third.AccessCell),"two stars permit the north entrance");network.Refresh();
        Check(visitors.MaximumVisitors==8,"a third open entrance doubles the capacity again");stars=0;
        Check(network.Entrances.Count==3&&visitors.MaximumVisitors==8&&!network.CanAddEntrance,"rating loss preserves existing entrances without granting another slot");
        Set(firstGuest.Actor,"Cell",second.AccessCell);firstGuest.Actor.transform.position=grid.ActorPosition(second.AccessCell,firstGuest.Actor.Definition.bodyScale.y);Set(firstGuest,"LeavingPark",true);
        Check((bool)Call(visitors,"RouteToExit",firstGuest),"a visitor can route to a secondary exit");
        Set(firstGuest,"Activity",VisitorActivity.Leaving);Set(visitors,"arrivalTimer",999f);visitors.Tick(.1f);
        Check(!visitors.Visitors.Contains(firstGuest),"a visitor can depart through the secondary entrance");
        Check(paths.TryRemove(first.AccessCell),"close the original entrance by removing its door path");network.Refresh();Call(visitors,"UpdateAdmissionCapacity");visitors.RefreshReputation();
        Check(!entranceA.IsOpen&&network.OpenEntranceCount==2&&visitors.MaximumVisitors==4,"secondary entrance caches and capacity remain active when the original entrance closes");
        Check(paths.TryPlace(first.AccessCell),"reconnect the original entrance");network.Refresh();
        bool preservedBorder=true;
        for(int z=0;z<=grid.Depth;z++)for(int x=0;x<=grid.Width;x++)if(grid.CityBorderNode(x,z))preservedBorder&=Mathf.Abs(grid.Terrain.Node(x,z)-imported.borderHeight)<.001f;
        Check(preservedBorder,"entrance foundations preserve the complete flat boundary strip");
        var oldMesh=urban.Root.transform.Find("Decorative cast-iron park boundary").GetComponent<MeshFilter>().sharedMesh;urban.Refresh();var newMesh=urban.Root.transform.Find("Decorative cast-iron park boundary").GetComponent<MeshFilter>().sharedMesh;
        Check(oldMesh!=newMesh,"adding entrances cuts matching gaps into the decorative boundary");
        var center=grid.Origin+new Vector3(grid.Width*grid.CellSize*.5f,6,grid.Depth*grid.CellSize*.5f);var camera=Camera.main;camera.transform.position=center+new Vector3(70,75,-90);camera.transform.LookAt(center);
        yield return null;Capture("Urban-Park-City");
        var cameraControls=park.GetComponent<IsometricCameraController>();
        var corners=new[]{V(1,1),V(1,grid.Depth-2),V(grid.Width-2,grid.Depth-2),V(grid.Width-2,1)};
        for(int i=0;i<corners.Length;i++)
        {cameraControls.RestorePose(grid.CellCenter(corners[i]),225+i*90,grid.Width*grid.CellSize*.4f);yield return null;Capture("Urban-Horizon-"+i);}
        var snapshot=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark()));park.ValidateSave(snapshot);
        Check(snapshot.cityPark&&snapshot.habitat.naturalWaterEnabled&&snapshot.buildings.Count(b=>b.kind==BuildingKind.ParkEntrance)==3,"park JSON retains urban layout, natural water and multiple entrances");
        var previous=park;ParkSaveStore.Pending=snapshot;SceneTransition.Load("GameScene");
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()==previous||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;
        grid=Field<SquareBuildGrid>(park,"grid");network=Field<BuildingConstruction>(park,"buildingConstruction").Network;visitors=Field<VisitorWorld>(park,"visitorWorld");
        Check(grid.CityPark&&network.Entrances.Count==3&&network.OpenEntranceCount==3&&grid.Habitat.WaterSurfaceCells.Count()==wet.Length,"actual scene load restores the city, entrance roots and the deterministic pond shoreline");
        Check(visitors.MaximumVisitors==8&&network.EntranceLimit==1,"saved extra entrances remain operational after loading at a lower star rating");
        urban=Field<UrbanParkSurroundings>(park,"urbanSurroundings");
        Check(urban.UsedCachedGeometry&&UrbanParkSurroundings.CityBuildCount==cityBuilds&&urban.Root.transform.Find("Parisian stone facades 0").GetComponent<MeshFilter>().sharedMesh==sharedCityMesh,"actual scene reload reuses the same city meshes instead of regenerating them");
        yield return null;
    }
}
