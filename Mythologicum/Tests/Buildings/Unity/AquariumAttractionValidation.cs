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

/// <summary>Disposable project only: real aquarium tools, guest poses, shows and production disk/scene loading.</summary>
[InitializeOnLoad]public static class AquariumAttractionValidation
{
    private const string Running="AquariumAttractionValidation.running";
    private const BindingFlags Members=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static IEnumerator steps;private static double started;private static int checks;private static string slot;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"AquariumAttractionResults.txt");
    private static T Field<T>(object value,string name)=>(T)value.GetType().GetField(name,Members).GetValue(value);
    private static void Set(object value,string name,object item)=>value.GetType().GetField(name,Members).SetValue(value,item);
    private static object Call(object value,string name,params object[] args)=>value.GetType().GetMethod(name,Members).Invoke(value,args);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;Debug.Log("AQUARIUM ATTRACTION PASS: "+why);}
    private static Vector2Int C(int x,int y)=>new Vector2Int(x,y);
    static AquariumAttractionValidation()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);started=EditorApplication.timeSinceStartup;checks=0;steps=Run();}};
        EditorApplication.update+=Tick;
    }
    public static void Start()
    {
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="AquariumAttractionValidation";
        SessionState.SetBool(Running,true);if(File.Exists(Result))File.Delete(Result);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        if(steps==null||!Application.isPlaying)return;
        try
        {
            if(EditorApplication.timeSinceStartup-started>300||SceneTransition.HasFailed)throw new Exception("Aquarium preparation failed or timed out.");
            if(steps.MoveNext())return;steps=null;Cleanup();File.WriteAllText(Result,"PASS: "+checks+" aquarium attraction imports, research, tunnels, visitor movement, predation protection, diving cycles, feeding, Undo and production save/load checks.");EditorApplication.Exit(0);
        }
        catch(Exception e){steps=null;Cleanup();File.WriteAllText(Result,"FAIL after "+checks+": "+e);Debug.LogException(e);EditorApplication.Exit(1);}
    }
    private static void Refresh(BuildModeController park){Call(park,"RefreshSpecialEnclosures");Call(park,"RefreshTerrainAttachments");Physics.SyncTransforms();}
    private static IEnumerator Run()
    {
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=8356,relief=0,forestDensity=0,featureSize=28});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;park.Economy.UnlimitedFunds=true;
        Call(park,"SelectTool",Enum.ToObject(typeof(BuildModeController).GetNestedType("Tool",BindingFlags.NonPublic),0));
        foreach(var name in new[]{"Enrichment trees","Natural rocks"}){var group=GameObject.Find(name);if(group!=null)foreach(var target in group.GetComponentsInChildren<DemolitionTarget>())target.Demolish();}
        GameObject.Find("Prototype Landmarks")?.SetActive(false);Physics.SyncTransforms();
        var grid=Field<SquareBuildGrid>(park,"grid");var buildings=Field<BuildingConstruction>(park,"buildingConstruction");var paths=Field<PathConstruction>(park,"paths");
        var fences=Field<FenceConstruction>(park,"fences");var world=Field<CreatureWorld>(park,"creatureWorld");var definitions=Field<BuildingDefinition[]>(park,"buildingCatalog");
        Check(Resources.Load<AquariumAttractionDefinition>("Buildings/AquariumAttractions").feedingFish==Resources.Load<CreatureDefinition>("Creatures/FishSchool"),"Editable aquarium settings import the actual fish-school reference");
        ParkBuildingRecord Basic(BuildingKind kind,int x)
        {var d=definitions.Single(a=>a.kind==kind).Copy();d.width=d.depth=1;d.height=1;d.entranceColumn=0;d.visualPrefab=null;Check(buildings.TryPlace(new BuildingFootprint(d,C(x,2),0)),"Place "+kind);return buildings.Network.Records.Last();}
        Basic(BuildingKind.ParkEntrance,2);var lab=Basic(BuildingKind.ResearchCentre,6);
        for(int x=2;x<=34;x++)Check(paths.TryPlace(C(x,1)),"Public entrance road placed");
        for(int y=2;y<=20;y++)Check(paths.TryPlace(C(14,y)),"Left public approach placed");
        for(int y=2;y<=20;y++)Check(paths.TryPlace(C(34,y)),"Right public approach placed");
        for(int x=15;x<=33;x++)Check(paths.TryPlace(C(x,11)),"Aquarium attraction frontage placed");
        buildings.Network.Refresh();Check(park.Personnel.TryHire(lab),"Hire researcher");
        foreach(var id in new[]{"aquariums","attractions","underwater-gallery","underwater-tunnels","aquatic-feeding","diving-bell"})
        {Check(park.Progression.StartResearch(lab,id),"Research starts "+id);park.Progression.AdvanceResearch(lab,10000);Check(park.Progression.Completed(id),"Research completes "+id);}
        foreach(var id in new[]{"underwater-gallery","underwater-tunnels","aquatic-feeding","diving-bell"})
            Check(ResearchPresentationDefinition.Current.CategoryFor(id).id=="attractions"&&ResearchPresentationDefinition.Current.Item(id).icon!=null,"Research icon and attraction category assigned: "+id);
        for(int x=16;x<32;x++){Check(fences.TryPlace(new FenceEdge(C(x,12),true),FenceKind.Aquarium),"South tank wall");Check(fences.TryPlace(new FenceEdge(C(x,28),true),FenceKind.Aquarium),"North tank wall");}
        for(int y=12;y<28;y++){Check(fences.TryPlace(new FenceEdge(C(16,y),false),FenceKind.Aquarium),"West tank wall");Check(fences.TryPlace(new FenceEdge(C(32,y),false),FenceKind.Aquarium),"East tank wall");}
        Refresh(park);Check(grid.Habitat.HasTankFloor(C(24,20))&&grid.Habitat.WaterDepth(C(24,20))>3.9f,"Actual enclosure system creates the tank floor");
        var first=new FenceEdge(C(16,20),false);var second=new FenceEdge(C(32,20),false);
        Check(paths.TryPlace(C(15,20))&&paths.TryPlace(C(32,20))&&paths.TryPlace(C(33,20)),"Both stairwell banks have public paths");
        var plan=grid.Tunnels.Plan(first,second);Check(plan!=null,"Real wall-to-wall underwater path plans");
        Call(park,"BeginConstructionAction","aquarium.tunnel.place");Check(paths.TryPlaceTunnel(plan),"Player path construction builds the sealed route");Call(park,"CommitConstructionAction",0f);
        Check(park.UndoLastConstruction()&&!grid.Tunnels.Contains(C(24,20))&&grid.Habitat.IsWater(C(24,20)),"Construction Undo removes the complete tunnel without draining the tank");
        Check(paths.TryPlaceTunnel(plan),"Tunnel can be rebuilt after Undo");
        buildings.Network.Refresh();Check(buildings.Network.IsPathConnected(C(24,20)),"Park path connectivity traverses underwater stairs and glass corridor");
        Check(!fences.CanPlaceGate(first)&&!fences.CanPlaceWindow(first),"Tunnel portals reserve their fence pieces");
        foreach(var kind in new[]{BuildingKind.UnderwaterGallery,BuildingKind.AquaticFeedingPlatform,BuildingKind.DivingBell})
        {
            var d=definitions.Single(a=>a.kind==kind);int x=kind==BuildingKind.UnderwaterGallery?18:kind==BuildingKind.AquaticFeedingPlatform?23:28;
            Check(d.attraction.requiresAquaticCreatures&&d.attraction.kind!=AttractionKind.None,"Imported aquarium exhibit requirement: "+kind);
            Check(buildings.TryPlace(new BuildingFootprint(d,C(x,11),0,true)),"Aquarium attraction attaches to its real glass walls: "+kind);
        }
        fences.Refresh();buildings.Network.Refresh();
        var gallery=buildings.Network.Records.Single(r=>r.Footprint.Definition.kind==BuildingKind.UnderwaterGallery);
        var feeding=buildings.Network.Records.Single(r=>r.Footprint.Definition.kind==BuildingKind.AquaticFeedingPlatform);
        var bell=buildings.Network.Records.Single(r=>r.Footprint.Definition.kind==BuildingKind.DivingBell);
        Check(gallery.IsOpen&&feeding.IsOpen&&bell.IsOpen,"All aquarium attractions connect to the public park entrance");
        var whale=Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Illhveli"));whale.name="Illhveli";
        whale.needsFood=false;whale.initialHunger=whale.hungerPerSecond=whale.energyDrainPerSecond=0;whale.initialEnergy=100;whale.preyTags=CreatureTags.None;whale.Thirst.needsWater=false;whale.pauseMinSeconds=whale.pauseMaxSeconds=600;
        Check(world.TrySpawn(whale,C(24,17)),"Aquatic exhibit placed in the tank");var animal=world.Agents.Last();
        park.Visitors.Definition.maximumVisitors=0;park.Visitors.Definition.hungerPerSecond=park.Visitors.Definition.energyDrainPerSecond=0;
        Check(park.Visitors.AttractionAvailabilityReason(gallery)==""&&park.Visitors.AttractionAvailabilityReason(feeding)=="","Real aquatic creatures make the galleries and feeding show available");
        var traveller=(VisitorAgent)Call(park.Visitors,"RestoreGuestWithType",C(15,20),VisitorType.Adventurers);
        var nav=new VisitorNavigation(grid,fences.Layout,world.IsClear);var route=nav.FindPath(C(15,20),C(32,20));
        Check(route.Count==18,"Actual visitor route joins the two public banks along the tank bottom");
        Field<List<Vector2Int>>(traveller.Actor,"Route").AddRange(route.Skip(1));
        bool underground=false;for(int i=0;i<1000&&traveller.Actor.Cell!=C(32,20);i++)
        {world.Tick(.05f);Call(park.Visitors,"Move",traveller,.05f);underground|=traveller.Actor.transform.position.y<grid.Habitat.WaterLevel(C(24,20))-2;}
        Check(underground&&traveller.Actor.Cell==C(32,20),"Visitor physically descends, walks the bottom and climbs the second stairwell");
        var tunnelCell=plan.cells[5];Set(traveller.Actor,"<Cell>k__BackingField",tunnelCell);traveller.Actor.transform.position=grid.ActorPosition(tunnelCell,traveller.Actor.Definition.bodyScale.y);
        Set(traveller,"DecisionTimer",1000f);Set(traveller,"StateTimer",1000f);
        Check(!world.CanSee(animal,traveller.Actor,100),"Glass tunnel protects visitors from aquatic predation");
        Check(!paths.TryRemove(tunnelCell),"Demolition refuses an occupied tunnel");
        VisitorAgent Enter(ParkBuildingRecord building,VisitorType type)
        {
            var guest=(VisitorAgent)Call(park.Visitors,"RestoreGuestWithType",building.Footprint.AccessCell,type);Check(guest!=null,"Visitor arrives at aquarium attraction");
            var saved=new VisitorAttractionSave{building=buildings.Network.Records.ToList().IndexOf(building),hasInterior=true,insideInterior=true,hasQuote=true,
                phase=VisitorAttractionPhase.EnteringAttraction,access=building.Footprint.AccessCell,interior=building.Footprint.DoorCell,seat=0,seatCapacity=building.Footprint.Definition.serviceCapacity,quotedPrice=building.Price,interest=1,remaining=building.Footprint.Definition.attraction.entrySeconds};
            park.Visitors.RestoreAttraction(guest,saved,buildings.Network.Records);return guest;
        }
        var galleryGuest=Enter(gallery,VisitorType.Wonderlust);
        for(int i=0;i<100&&park.Visitors.CaptureAttraction(galleryGuest,buildings.Network.Records).phase!=VisitorAttractionPhase.Visiting;i++)park.Visitors.Tick(.05f);
        Check(galleryGuest.Actor.transform.position.y<grid.Habitat.WaterLevel(gallery.Footprint.RearAccessCell)-2,"Gallery passenger stands on the tank-floor viewing level");
        Check(!world.CanSee(animal,galleryGuest.Actor,100),"Gallery passenger remains protected in the occupied water building");Set(galleryGuest,"StateTimer",1000f);
        var showGuest=Enter(feeding,VisitorType.ThrillSeekers);
        for(int i=0;i<230;i++){world.Tick(.05f);park.Visitors.Tick(.05f);}
        Check(world.Agents.Any(a=>a.Alive&&a.Definition.name=="FishSchool"&&Field<ParkBuildingRecord>(a,"SourceDispenser")==feeding)&&feeding.Expenses>0,"Attended feeding show releases paid fish schools through normal prey simulation");
        Set(showGuest,"StateTimer",1000f);
        var bellGuest=Enter(bell,VisitorType.Adventurers);bool submerged=false;
        for(int i=0;i<600&&!submerged;i++){world.Tick(.05f);park.Visitors.Tick(.05f);submerged=park.Visitors.CaptureRide(bell)?.phase==AttractionRidePhase.Riding&&bellGuest.Actor.transform.position.y<grid.Habitat.WaterLevel(bell.Footprint.RearAccessCell)-1;}
        Check(submerged,"Boarded diving bell actually lowers its passengers below the waterline");
        var savedPark=park.CapturePark();park.ValidateSave(savedPark);
        var savedTunnelVisitor=savedPark.visitors.Single(a=>grid.Tunnels.Contains(a.cell));
        Check(savedPark.aquariumTunnels.Count==1&&savedPark.paths.All(c=>!grid.Tunnels.Contains(c))&&savedPark.visitors.Any(a=>grid.Tunnels.Contains(a.cell)),"Save distinguishes ordinary paths, the tunnel route and underwater guests");
        slot=ParkSaveStore.NewManualSlotId();ParkSaveStore.WriteSlot(savedPark,slot,"Aquarium attractions validation");ParkSaveStore.Pending=ParkSaveStore.ReadSlot(slot);
        Check(SceneTransition.Load("GameScene"),"Load the real saved park through scene transition");
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;
        grid=Field<SquareBuildGrid>(park,"grid");world=Field<CreatureWorld>(park,"creatureWorld");buildings=Field<BuildingConstruction>(park,"buildingConstruction");
        var restored=park.CapturePark();park.ValidateSave(restored);
        Check(restored.aquariumTunnels.Count==1&&grid.Tunnels.Contains(tunnelCell)&&park.Visitors.Visitors.Any(g=>g.Actor.Cell==savedTunnelVisitor.cell),
            "Production save restores tunnel geometry, paths and its visitor on the tank floor: saved="+savedTunnelVisitor.cell+", loaded="+string.Join(";",park.Visitors.Visitors.Select(g=>g.Actor.Cell.ToString()))+", tunnels="+restored.aquariumTunnels.Count);
        bell=buildings.Network.Records.Single(r=>r.Footprint.Definition.kind==BuildingKind.DivingBell);
        Check(park.Visitors.CaptureRide(bell).phase==AttractionRidePhase.Riding&&park.Visitors.Visitors.Any(g=>g.Actor.Cell==bell.Footprint.DoorCell&&g.Actor.transform.position.y<grid.Habitat.WaterLevel(bell.Footprint.RearAccessCell)-1),"Diving ride progress and submerged passenger positions survive disk and scene loading");
        var rideGuest=park.Visitors.Visitors.Single(g=>g.Actor.Cell==bell.Footprint.DoorCell);float before=bell.Revenue;
        for(int i=0;i<1200&&park.Visitors.CaptureAttraction(rideGuest,buildings.Network.Records).insideInterior;i++)park.Visitors.Tick(.05f);
        Check(rideGuest.Actor.Cell==bell.Footprint.AccessCell&&bell.Revenue>before,"Loaded diving bell resurfaces, unloads and charges the saved ticket once");
        Object.Destroy(whale);
    }
    private static void Cleanup()
    {
        if(slot==null)return;string directory=Path.GetFullPath(Path.GetDirectoryName(ParkSaveStore.SavePath));string path=Path.GetFullPath(SaveSlotPaths.Resolve(directory,slot));
        if(!SaveSlotPaths.IsManual(slot)||!path.StartsWith(directory+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("Validation cleanup escaped its owned save slot.");
        foreach(var suffix in new[]{"",".bak",".tmp"})if(File.Exists(path+suffix))File.Delete(path+suffix);slot=null;
    }
}
