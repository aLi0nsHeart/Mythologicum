using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

/// <summary>Disposable project only: imported taxonomy, live aquatic feeding, real couriers and disk/scene loading.</summary>
[InitializeOnLoad]public static class TurtleTaxonomyValidation
{
    private const string Running="TurtleTaxonomyValidation.running";
    private const BindingFlags Members=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static IEnumerator steps;private static double started;private static int checks;private static string slot;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"TurtleTaxonomyResults.txt");
    private static T Field<T>(object value,string name)=>(T)value.GetType().GetField(name,Members).GetValue(value);
    private static void Set(object value,string name,object item)=>value.GetType().GetField(name,Members).SetValue(value,item);
    private static object Call(object value,string name,params object[] args)=>value.GetType().GetMethod(name,Members).Invoke(value,args);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;Debug.Log("TURTLE TAXONOMY PASS: "+why);}
    private static Vector2Int C(int x,int y)=>new Vector2Int(x,y);
    static TurtleTaxonomyValidation()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);started=EditorApplication.timeSinceStartup;checks=0;steps=Run();}};
        EditorApplication.update+=Tick;
    }
    public static void Start()
    {
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="TurtleTaxonomyValidation";
        SessionState.SetBool(Running,true);if(File.Exists(Result))File.Delete(Result);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        if(steps==null||!Application.isPlaying)return;
        try
        {
            if(EditorApplication.timeSinceStartup-started>300||SceneTransition.HasFailed)throw new Exception("Turtle/taxonomy preparation failed or timed out.");
            if(steps.MoveNext())return;steps=null;Cleanup();File.WriteAllText(Result,"PASS: "+checks+" imported classifications, juvenile turtle geometry, fish-only feeding, expedition capture provenance, cancellation, physical delivery, UI fit, discovery migration and production save/load checks.");EditorApplication.Exit(0);
        }
        catch(Exception e){steps=null;Cleanup();File.WriteAllText(Result,"FAIL after "+checks+": "+e);Debug.LogException(e);EditorApplication.Exit(1);}
    }
    private static IEnumerator Run()
    {
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=8356,relief=0,forestDensity=0,featureSize=28});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;park.Economy.UnlimitedFunds=true;
        park.GetComponent<IsometricCameraController>().enabled=false;
        Call(park,"SelectTool",Enum.ToObject(typeof(BuildModeController).GetNestedType("Tool",BindingFlags.NonPublic),0));
        foreach(var name in new[]{"Enrichment trees","Natural rocks"}){var group=GameObject.Find(name);if(group!=null)foreach(var target in group.GetComponentsInChildren<DemolitionTarget>())target.Demolish();}
        GameObject.Find("Prototype Landmarks")?.SetActive(false);Physics.SyncTransforms();
        var grid=Field<SquareBuildGrid>(park,"grid");var buildings=Field<BuildingConstruction>(park,"buildingConstruction");
        var fences=Field<FenceConstruction>(park,"fences");var world=Field<CreatureWorld>(park,"creatureWorld");
        var catalogue=Field<CreatureDefinition[]>(park,"creatureCatalog");var definitions=Field<BuildingDefinition[]>(park,"buildingCatalog");
        foreach(var profile in catalogue)
        {
            Check(profile.mythology!=CreatureMythology.Unspecified,"Actual imported mythology assigned: "+profile.name);
            Check(profile.Territory!="Unknown"&&profile.Territory!=profile.territory,"Actual imported localized territory: "+profile.name);
            Check(profile.Origin!=profile.OriginKey&&CreatureTaxonomy.ValidCaptureRegion(profile.territoryRegion),"Origin and region resolve independently: "+profile.name);
            Check(Loc.Enum(profile.DietCategory)!="enum.CreatureDiet."+profile.DietCategory&&Loc.Enum(profile.HabitatCategory)!="enum.CreatureHabitatCategory."+profile.HabitatCategory,"Fixed diet/habitat labels resolve: "+profile.name);
        }
        var turtle=catalogue.Single(d=>d.name=="Aspidochelone");var kappa=catalogue.Single(d=>d.name=="Kappa");
        Check(kappa.Territory=="Japan"&&kappa.mythology==CreatureMythology.Yokai&&kappa.DietCategory==CreatureDiet.Carnivore&&kappa.HabitatCategory==CreatureHabitatCategory.Amphibious,"Kappa has the requested categories while retaining carnivorous ambush feeding");
        Check(turtle.DietCategory==CreatureDiet.Pescatarian&&turtle.EdiblePreyTags==CreatureTags.Fish&&turtle.Aquatic.waterOnly&&!turtle.Aquatic.requiresLand,"Imported juvenile turtle requires aquarium water and fish only");
        Check(turtle.mythology==CreatureMythology.MedievalBestiary&&turtle.territoryRegion=="british-isles"&&turtle.placeholderKind==CreaturePlaceholderKind.Aspidochelone,"Imported creature has bestiary origin, British Isles region and turtle artwork");
        Check(turtle.minimumSpace==260&&turtle.Aquatic.preferredWaterArea==240&&turtle.maximumHealth==450,"Later balance fields survive actual contiguous YAML import");
        ParkBuildingRecord Basic(BuildingKind kind,int x)
        {var d=definitions.Single(a=>a.kind==kind).Copy();d.width=d.depth=1;d.height=1;d.entranceColumn=0;d.visualPrefab=null;Check(buildings.TryPlace(new BuildingFootprint(d,C(x,2),0)),"Place "+kind);return buildings.Network.Records.Last();}
        Basic(BuildingKind.ParkEntrance,2);var home=Basic(BuildingKind.ExpeditionCentre,6);
        var paths=Field<PathConstruction>(park,"paths");for(int x=2;x<=24;x++)Check(paths.TryPlace(C(x,1)),"Main public road");
        for(int y=2;y<=20;y++)Check(paths.TryPlace(C(24,y)),"Aquarium bank access");
        for(int x=25;x<39;x++){Check(fences.TryPlace(new FenceEdge(C(x,15),true),FenceKind.Aquarium),"South tank wall");Check(fences.TryPlace(new FenceEdge(C(x,29),true),FenceKind.Aquarium),"North tank wall");}
        for(int y=15;y<29;y++){Check(fences.TryPlace(new FenceEdge(C(25,y),false),FenceKind.Aquarium),"West tank wall");Check(fences.TryPlace(new FenceEdge(C(39,y),false),FenceKind.Aquarium),"East tank wall");}
        Call(park,"RefreshSpecialEnclosures");Call(park,"RefreshTerrainAttachments");Check(fences.TryPlaceGate(new FenceEdge(C(25,20),false)),"Aquarium delivery gate");Physics.SyncTransforms();buildings.Network.Refresh();
        Check(!world.CanSpawn(turtle,C(10,10)),"Juvenile turtle rejects dry land");
        grid.Habitat.PaintBiome(new Vector2(12.5f,12.5f),.49f,HabitatBiome.Swamp,_=>true,out _);
        Check(!world.CanSpawn(turtle,C(12,12)),"Juvenile turtle rejects swamp");
        Check(park.Progression.BuyTeam(home)&&park.Progression.BuyAccess(home,"british-isles"),"Buy team and existing-region access");
        Check(park.Progression.Launch(home,"british-isles","dangerous",1),"Actual expedition launches for juvenile island turtle");
        var mission=park.Progression.Missions.Last();Check(mission.species=="Aspidochelone","British Isles reward pool resolves the actual imported species");mission.succeeds=true;
        park.Progression.Tick(mission.duration+1);Check(park.Progression.Stock(turtle.name)==2,"Successful expedition supplies two juvenile specimens");
        Check(park.Progression.Capture(buildings.Network.Records).captures.Single(c=>c.species==turtle.name).region=="british-isles","Expedition reward records capture territory");
        Check(park.Deliveries.Request(home,turtle,C(25,20)),"Actual expedition delivery reserves a turtle");
        Check(park.Deliveries.Deliveries.Single().CaptureRegion=="british-isles","Queued delivery retains source region");
        ((Transform)Call(buildings,"TransformFor",home)).GetComponent<DemolitionTarget>().Demolish();park.Deliveries.PrepareSnapshot();
        Check(park.Deliveries.Deliveries.Count==0&&park.Progression.Stock(turtle.name)==2,"Cancellation returns exactly one specimen");
        Check(park.Progression.Capture(buildings.Network.Records).captures.Single(c=>c.species==turtle.name).count==2,"Cancellation returns its capture provenance too");
        yield return null;home=Basic(BuildingKind.ExpeditionCentre,6);buildings.Network.Refresh();
        Check(park.Deliveries.Request(home,turtle,C(25,20)),"Reserve replacement delivery");bool carried=false;
        for(int i=0;i<2000&&park.Deliveries.Deliveries.Any(d=>d.Phase!=CreatureDeliveryPhase.Returning);i++)
        {
            park.Deliveries.Tick(.05f);world.Tick(.05f);
            carried|=park.Deliveries.Deliveries.Any(d=>d.Cargo!=null&&d.Cargo.CaptureRegion=="british-isles");
        }
        var animal=world.Agents.Single(a=>a.Definition.name==turtle.name);
        Check(carried&&animal.CarriedBy==null&&grid.Habitat.IsWater(animal.Cell),"Courier physically carries and releases turtle in real tank water");
        Check(animal.CaptureRegion=="british-isles"&&animal.Territory=="North Atlantic","Released creature retains region and its matching specific territory");
        for(int i=0;i<1000&&park.Deliveries.Deliveries.Count>0;i++){park.Deliveries.Tick(.05f);world.Tick(.05f);}
        Check(park.Deliveries.Deliveries.Count==0,"Temporary courier returns and despawns");
        foreach(var filter in animal.GetComponentsInChildren<MeshFilter>(true))
            Check(filter.sharedMesh.normals.All(n=>!float.IsNaN(n.x)&&n.sqrMagnitude>.8f)&&filter.sharedMesh.tangents.All(t=>!float.IsNaN(t.x)),"Juvenile turtle mesh has finite nonzero surface bases");
        var inspection=Field<CreatureInspection>(park,"creatureInspection");
        var original=animal.Definition;
        foreach(var profile in catalogue)
        {
            Set(animal,"<Definition>k__BackingField",profile);Set(animal,"<CaptureRegion>k__BackingField","");inspection.Select(animal);Canvas.ForceUpdateCanvases();
            Check(inspection.InfoText.text.Contains("Territory:")&&inspection.InfoText.text.Contains("Diet:")&&inspection.InfoText.text.Contains("Habitat:"),"Creature panel shows all standardized fields: "+profile.name);
            Check(inspection.InfoText.preferredHeight<=inspection.InfoText.rectTransform.rect.height+.5f,"Five-line classification fits the existing portrait panel: "+profile.name+" ("+inspection.InfoText.preferredHeight+" / "+inspection.InfoText.rectTransform.rect.height+")");
        }
        Set(animal,"<Definition>k__BackingField",original);Set(animal,"<CaptureRegion>k__BackingField","british-isles");inspection.Select(animal);
        var encyclopedia=Field<EncyclopediaPresentation>(park,"encyclopedia");Check(encyclopedia.OpenSpecies(turtle),"Encyclopedia includes new creature");Canvas.ForceUpdateCanvases();
        var summary=Field<Text>(encyclopedia,"articleSummary");Check(summary.text.Contains("Pescatarian")&&summary.text.Contains("Aquatic")&&summary.preferredHeight<=summary.rectTransform.rect.height+.5f,"Encyclopedia summary shows taxonomy without clipping");encyclopedia.Close();inspection.Select(null);
        var feeder=definitions.Single(d=>d.kind==BuildingKind.FishDispenser);
        Check(buildings.TryPlace(new BuildingFootprint(feeder,C(31,20),0)),"Existing fish dispenser places in turtle tank");
        for(int i=0;i<150&&animal.IsSedated;i++)world.Tick(.05f);
        animal.Vitals.Restore(100,0);bool foundFish=false;
        for(int i=0;i<3500&&animal.Vitals.Hunger>=turtle.huntThreshold;i++)
        {world.Tick(.05f);foundFish|=world.Agents.Any(a=>(a.Definition.tags&CreatureTags.Fish)!=0);}
        Check(foundFish&&animal.Vitals.Hunger<turtle.huntThreshold,"Juvenile turtle hunts fish released by the existing dispenser and relieves hunger");
        var copy=Object.Instantiate(turtle);copy.preyTags=CreatureTags.Goat|CreatureTags.Visitor|CreatureTags.Staff|CreatureTags.Fish;
        Check(copy.EdiblePreyTags==CreatureTags.Fish,"Pescatarian hunting excludes land prey even if tags are accidentally broadened");Object.Destroy(copy);
        Check(park.Progression.ReturnReservedCreature("Kappa","east-asia"),"Prepare another known-region specimen");
        Check(park.Deliveries.Request(home,kappa,C(12,12)),"Second source-labelled delivery queues for swamp habitat");
        var guest=(VisitorAgent)Call(park.Visitors,"RestoreGuestWithType",C(4,1),VisitorType.Adventurers);
        guest.ObservedSpecies.Add("Unicorn");guest.ObservedSpecies.Add("Waldschrat");guest.ObservedOrigins.Add("creature.origin.central_europe");
        var saved=park.CapturePark();park.ValidateSave(saved);
        Check(saved.creatures.Single(c=>c.species==turtle.name).captureRegion=="british-isles"&&saved.creatureDeliveries.Single().captureRegion=="east-asia","Save retains live creature and queued capture regions");
        slot=ParkSaveStore.NewManualSlotId();ParkSaveStore.WriteSlot(saved,slot,"Turtle taxonomy validation");ParkSaveStore.Pending=ParkSaveStore.ReadSlot(slot);
        Check(SceneTransition.Load("GameScene"),"Production save loads through scene transition");
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;
        var restored=park.CapturePark();park.ValidateSave(restored);
        Check(restored.creatures.Single(c=>c.species==turtle.name).captureRegion=="british-isles","Living turtle keeps actual capture region after disk/scene loading");
        Check(restored.creatureDeliveries.Single().captureRegion=="east-asia"&&restored.progression.inventory.Single(s=>s.species==turtle.name).count==1,"Queued specimen and unclaimed stock retain ownership and provenance");
        var restoredGuest=park.Visitors.Visitors.Single();Check(restoredGuest.ObservedOrigins.Contains("creature.origin.medieval_bestiary")&&restoredGuest.ObservedOrigins.Contains("creature.origin.germanic")&&!restoredGuest.ObservedOrigins.Contains("creature.origin.central_europe"),"Legacy visitor discoveries migrate from geography to actual observed mythologies without new rewards");
    }
    private static void Cleanup()
    {if(slot==null)return;try{ParkSaveStore.DeleteSlot(slot);}catch(Exception e){Debug.LogException(e);}slot=null;}
}
