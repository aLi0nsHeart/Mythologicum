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

/// <summary>Disposable project only. Uses real construction, creature decisions and production saves.</summary>
[InitializeOnLoad]public static class WetlandEcosystemValidation
{
    private const string Running="WetlandEcosystemValidation.running";
    private const BindingFlags Members=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static IEnumerator steps;private static double started;private static int checks;private static string slot;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"WetlandEcosystemResults.txt");
    private static T Field<T>(object value,string name)=>(T)value.GetType().GetField(name,Members).GetValue(value);
    private static void Set(object value,string name,object item)=>value.GetType().GetField(name,Members).SetValue(value,item);
    private static object Call(object value,string name,params object[] args)=>value.GetType().GetMethod(name,Members).Invoke(value,args);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;Debug.Log("WETLAND PASS: "+why);}
    private static Vector2Int C(int x,int y)=>new Vector2Int(x,y);
    static WetlandEcosystemValidation()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);started=EditorApplication.timeSinceStartup;checks=0;steps=Run();}};
        EditorApplication.update+=Tick;
    }
    public static void Start()
    {
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="WetlandEcosystemValidation";
        SessionState.SetBool(Running,true);if(File.Exists(Result))File.Delete(Result);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        if(steps==null||!Application.isPlaying)return;
        try
        {
            if(EditorApplication.timeSinceStartup-started>300||SceneTransition.HasFailed)throw new Exception("Wetland preparation failed or timed out.");
            if(steps.MoveNext())return;steps=null;Cleanup();File.WriteAllText(Result,"PASS: "+checks+" imported species/plant rules, fixed aquarium biome, natural plant foraging/regrowth, reed ambush, capture/feeding, swamp versus aquarium survival, dry-land recovery and production save/load checks.");EditorApplication.Exit(0);
        }
        catch(Exception e){steps=null;Cleanup();File.WriteAllText(Result,"FAIL after "+checks+": "+e);Debug.LogException(e);EditorApplication.Exit(1);}
    }
    private static CreatureDefinition Profile(string id,bool hungry)
    {
        var d=Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/"+id));d.name=id;
        d.needsFood=hungry;d.initialHunger=hungry?100:0;d.hungerPerSecond=0;
        d.energyDrainPerSecond=0;d.initialEnergy=100;d.Thirst.needsWater=false;
        d.randomEscapeChance=d.hungryEscapeChance=d.agitatedEscapeChance=d.crowdedEscapeChance=0;
        d.settlingSeconds=0;return d;
    }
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
        var grid=Field<SquareBuildGrid>(park,"grid");var buildings=Field<BuildingConstruction>(park,"buildingConstruction");
        var fences=Field<FenceConstruction>(park,"fences");var world=Field<CreatureWorld>(park,"creatureWorld");var plants=Field<DecorationConstruction>(park,"decorations");
        Check(Resources.Load<CreatureDefinition>("Creatures/Nokk").Aquatic.requiresLand,"Imported Nokk requires land");
        Check(Resources.Load<CreatureDefinition>("Creatures/Illhveli").Aquatic.waterOnly&&!Resources.Load<CreatureDefinition>("Creatures/Illhveli").Aquatic.swimInSwamp,"Imported whale requires actual aquarium water");
        foreach(var id in new[]{"Kappa","Nokk","Dingonek","Inkanyamba","NinkiNanka","Kalupelik"})
            Check(Resources.Load<CreatureDefinition>("Creatures/"+id).Aquatic.ambushFromWater,"Imported shoreline ambush: "+id);
        Check(plants.Get("reeds").isFoodPlant&&plants.Get("reeds").swampOnly&&plants.Get("reeds").providesAmbushCover,"Imported reeds provide swamp forage and cover");
        Check(plants.Get("food-bush").plantRegrowthSeconds==30&&plants.Get("reeds").plantRegrowthSeconds==25,"Actual imported plant regrowth values");
        var entrance=Field<BuildingDefinition[]>(park,"buildingCatalog").Single(a=>a.kind==BuildingKind.ParkEntrance).Copy();
        entrance.width=entrance.depth=1;entrance.height=1;entrance.entranceColumn=0;entrance.visualPrefab=null;
        Check(buildings.TryPlace(new BuildingFootprint(entrance,C(2,2),0)),"Place park entrance");
        for(int x=12;x<=16;x++)for(int y=14;y<=18;y++)Check(grid.Habitat.PaintBiome(new Vector2(x+.5f,y+.5f),.49f,HabitatBiome.Swamp,_=>true,out _),"Paint shallow wetland");
        Check(!plants.CanPlace(plants.Get("reeds"),C(20,16)),"Reeds reject dry ground");
        Call(park,"SelectDecoration",plants.Get("reeds"));
        Check((bool)Call(park,"PlaceDecoration",C(14,16)),"Player places reeds in swamp");
        Check(grid.ContentAt(C(14,16))==BuildCellContent.ForagePlant&&world.CanOccupy(Resources.Load<CreatureDefinition>("Creatures/Goat"),C(14,16)),"Herbivores can reach the plant tile");
        var kappaProfile=Profile("Kappa",true);kappaProfile.pauseMinSeconds=kappaProfile.pauseMaxSeconds=0;
        Check(world.TrySpawn(kappaProfile,C(14,16)),"Kappa can hide in reeds");var kappa=world.Agents.Last();
        for(int i=0;i<60;i++)world.Tick(.05f);
        Check(kappa.Activity==CreatureActivity.Ambushing&&kappa.Cell==C(14,16),"Hungry kappa waits in cover instead of roaming after distant prey: "+kappa.Activity);
        var goatProfile=Profile("Goat",true);
        Check(world.TrySpawn(goatProfile,C(20,16)),"Hungry goat starts away from the water");var goat=world.Agents.Last();
        Check(!world.CanSee(goat,kappa,30),"Reeds conceal waiting predator from distant prey");
        float nearest=1000;bool capture=false;
        for(int i=0;i<1500&&kappa.Vitals.Hunger>=kappaProfile.huntThreshold;i++)
        {
            world.Tick(.05f);nearest=Mathf.Min(nearest,Vector3.Distance(goat.transform.position,grid.CellCenter(C(14,16))));
            capture|=Field<bool>(kappa,"WaterHuntActive");
        }
        Check(nearest<5,"Goat naturally approaches reeds to eat");
        Check(capture,"Waiting predator launches a real capture and drag sequence");
        Check(!goat.Alive&&kappa.Vitals.Hunger<kappaProfile.huntThreshold,"Ambush ends with actual predation and hunger relief");

        var hungry=Profile("Goat",true);
        Check(world.TrySpawn(hungry,C(4,38)),"Goat placed on ordinary grass without food plants");var unfed=world.Agents.Last();
        for(int i=0;i<160;i++)world.Tick(.05f);
        Check(unfed.Vitals.Hunger==100,"Bare grass never relieves herbivore hunger");
        Check(plants.TryPlace(plants.Get("food-bush"),C(38,35)),"Place edible bush");
        bool Editable(Vector2Int tile) => (bool)Call(park, "HabitatGroundEditable", tile);
        Check(grid.Habitat.PaintBiome(new Vector2(38.5f,35.5f),.49f,HabitatBiome.Dirt,Editable,out _),
            "The player can paint under a food bush");
        Check(!grid.Habitat.PaintBiome(new Vector2(14.5f,16.5f),.49f,HabitatBiome.Dirt,Editable,out _)
            && grid.Habitat.IsSwamp(C(14,16)), "The player cannot invalidate the swamp beneath reeds");
        Check(world.TrySpawn(hungry,C(40,35)),"Second hungry goat placed near bush");var browser=world.Agents.Last();
        for(int i=0;i<500&&browser.Vitals.Hunger==100;i++)world.Tick(.05f);
        Check(browser.Vitals.Hunger<100&&plants.RecordAt(C(38,35)).FoodRecoveryRemaining>0,"Herbivore walks to bush, browses and depletes it");
        Check(!plants.TryEatPlant(C(38,35)),"Depleted plant cannot feed a second animal immediately");
        plants.TickPlantFood(31);Check(plants.HasPlantFood(C(38,35)),"Edible plants regrow");

        for(int x=26;x<36;x++){Check(fences.TryPlace(new FenceEdge(C(x,12),true),FenceKind.Aquarium),"South tank wall");Check(fences.TryPlace(new FenceEdge(C(x,24),true),FenceKind.Aquarium),"North tank wall");}
        for(int y=12;y<24;y++){Check(fences.TryPlace(new FenceEdge(C(26,y),false),FenceKind.Aquarium),"West tank wall");Check(fences.TryPlace(new FenceEdge(C(36,y),false),FenceKind.Aquarium),"East tank wall");}
        Call(park,"RefreshSpecialEnclosures");Call(park,"RefreshTerrainAttachments");Physics.SyncTransforms();
        Check(grid.Habitat.BiomeAt(C(30,18))==HabitatBiome.Aquarium,"Completed tank derives aquarium floor biome");
        foreach(HabitatBiome biome in Enum.GetValues(typeof(HabitatBiome)))
            Check(!grid.Habitat.PaintBiome(new Vector2(30.5f,18.5f),.49f,biome,_=>true,out _),"Tank floor refuses brush: "+biome);
        Check(!plants.CanPlace(plants.Get("food-bush"),C(30,18)),"Land forage cannot be planted on the aquarium floor");
        Check(!grid.Habitat.TrySetWater(C(30,18),0),"Legacy swamp-writing API cannot repaint a tank floor");
        var habitatSave=grid.Habitat.Capture();habitatSave.biomes.Add(new SavedBiomeCell{cell=C(30,18),biome=HabitatBiome.Grass});
        var scratch=new SquareBuildGrid(grid.Origin,grid.CellSize,grid.Width,grid.Depth);scratch.Habitat.Restore(habitatSave);
        Check(scratch.Habitat.BiomeAt(C(30,18))==HabitatBiome.Aquarium,"Older saved land paint beneath a tank migrates to fixed aquarium biome");
        var inventory=new EnvironmentGrid(grid).SampleEnclosure(new[]{C(30,18)});
        Check(inventory.BiomePercent(HabitatBiome.Aquarium)==100&&inventory.BiomePercent(HabitatBiome.Grass)==0,"Tank ecology reports aquarium, not land or swamp");
        var whaleProfile=Profile("Illhveli",false);
        Check(!world.CanSpawn(whaleProfile,C(13,15))&&world.TrySpawn(whaleProfile,C(30,20)),"Whale rejects swamp and accepts actual tank water");var whale=world.Agents.Last();
        whaleProfile.Aquatic.invalidHabitatGraceSeconds=0;float hp=whale.Health.Current;
        Set(whale,"<Cell>k__BackingField",C(12,14));whale.transform.position=grid.CellCenter(C(12,14));world.Tick(.2f);
        Check(whale.Health.Current<hp,"Stranded water-only creature loses health in swamp");
        Set(whale,"<Cell>k__BackingField",C(30,20));whale.transform.position=world.ProjectAquaticPosition(whale,grid.CellCenter(C(30,20)));
        var nokkProfile=Profile("Nokk",false);nokkProfile.Aquatic.maximumAquariumSeconds=4;nokkProfile.Aquatic.drowningDamagePerSecond=20;
        Check(world.TrySpawn(nokkProfile,C(30,16)),"Nokk enters aquarium water");var nokk=world.Agents.Last();hp=nokk.Health.Current;
        for(int i=0;i<110;i++)world.Tick(.05f);
        Check(nokk.Activity==CreatureActivity.SeekingLand&&nokk.ReachableDryLandArea==0,"Nokk seeks land when confined to an all-water tank");
        Check(nokk.Health.Current<hp&&nokk.Alive,"Trapped amphibian takes progressive drowning damage");
        Set(nokk,"<Cell>k__BackingField",C(40,28));nokk.transform.position=grid.CellCenter(C(40,28));hp=nokk.Health.Current;
        for(int i=0;i<50;i++)world.Tick(.05f);
        Check(nokk.AquariumExposure==0&&nokk.Health.Current==hp,"Dry land clears immersion exposure and stops drowning");
        Check(nokkProfile.Aquatic.IsSwimmable(grid,C(13,15)),"Nokk can still dive in shallow swamp");
        plants.TryEatPlant(C(38,35));plants.TickPlantFood(2);float regrowth=plants.RecordAt(C(38,35)).FoodRecoveryRemaining;
        Set(nokk,"<AquariumExposure>k__BackingField",3.25f);
        var saved=park.CapturePark();park.ValidateSave(saved);
        Check(saved.decorations.Single(d=>d.id=="food-bush").foodRecoveryRemaining==regrowth,"Save records remaining plant regrowth");
        Check(saved.creatures.Single(c=>c.species=="Nokk").aquariumExposure==3.25f,"Save records aquatic immersion exposure");
        slot=ParkSaveStore.NewManualSlotId();ParkSaveStore.WriteSlot(saved,slot,"Wetland ecosystem validation");ParkSaveStore.Pending=ParkSaveStore.ReadSlot(slot);
        Check(SceneTransition.Load("GameScene"),"Load production save through scene transition");
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;
        var restored=park.CapturePark();park.ValidateSave(restored);
        Check(restored.decorations.Single(d=>d.id=="food-bush").foodRecoveryRemaining==regrowth,"Plant recovery survives actual scene/disk load");
        Check(restored.creatures.Single(c=>c.species=="Nokk").aquariumExposure==3.25f,"Loading cannot reset immersion time");
        grid=Field<SquareBuildGrid>(park,"grid");Check(grid.Habitat.BiomeAt(C(30,18))==HabitatBiome.Aquarium,"Fixed aquarium biome survives save/load");
        Check(grid.Habitat.BiomeAt(C(38,35))==HabitatBiome.Dirt && grid.Habitat.IsSwamp(C(14,16)),
            "Painted and protected ground beneath plants survive save/load");
        var shader=Resources.Load<Shader>("Terrain/BiomeGround");Check(ShaderUtil.GetShaderMessages(shader).All(m=>m.severity.ToString()!="Error"),"Seven-biome terrain shader imports without errors");
    }
    private static void Cleanup()
    {if(slot==null)return;try{ParkSaveStore.DeleteSlot(slot);}catch(Exception e){Debug.LogException(e);}slot=null;}
}
