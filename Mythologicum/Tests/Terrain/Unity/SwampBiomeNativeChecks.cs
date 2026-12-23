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
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class SwampBiomeNativeChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Running = "SwampBiomeNativeChecks.running";
    private static IEnumerator steps;
    private static int checks;
    private static double began;
    private static string slot;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "SwampBiomeNativeChecksResults.txt");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static void Check(bool value, string why)
    { if (!value) throw new Exception(why); checks++; Debug.Log("SWAMP PASS: " + why); }
    static SwampBiomeNativeChecks()
    {
        EditorApplication.playModeStateChanged += s => {
            if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); checks = 0; began = EditorApplication.timeSinceStartup; steps = Run();
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 240) throw new Exception("Timed out");
                if (steps.MoveNext()) return;
                steps = null; Cleanup(); File.WriteAllText(Result, "PASS: " + checks + " native biome, shader, creature, aquarium and scene persistence checks."); EditorApplication.Exit(0);
            } catch (Exception e) {
                steps = null; Cleanup(); Debug.LogException(e); File.WriteAllText(Result, "FAIL after " + checks + ": " + e); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "SwampBiomeValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true); EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions {
            width = 50, depth = 50, seed = 93742, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        park.Visitors.Definition.maximumVisitors = 0; park.Economy.UnlimitedFunds = true;
        var grid = Field<SquareBuildGrid>(park, "grid"); var world = Field<CreatureWorld>(park, "creatureWorld");
        foreach (var name in new[] { "Enrichment trees", "Natural rocks" }) {
            var group = GameObject.Find(name);
            if (group != null) foreach (var target in group.GetComponentsInChildren<DemolitionTarget>()) target.Demolish();
        }
        var state = Field<TerrainEditingPresentation>(park, "terrainEditing"); state.SetMode(TerrainBrushMode.Swamp);
        Check(Mathf.Approximately(state.Radius, 2) && state.Mode == TerrainBrushMode.Swamp, "Unity imports the two-metre starting radius");
        Check(SceneTransition.GameplayCanvas.GetComponentsInChildren<Text>(true).All(t => t.text != "Radius: 3 tiles"), "No obsolete terrain tuning panel is generated");
        var before = grid.Terrain.Capture().heights;
        var biomes = ((HabitatBiome[])Enum.GetValues(typeof(HabitatBiome))).Where(b=>b!=HabitatBiome.Aquarium).ToArray();
        for (int i = 0; i < biomes.Length; i++) {
            Check(grid.Habitat.PaintBiome(new Vector2(10.5f+i*3, 17.5f), 1.4f, biomes[i], _=>true, out _), "Real brush paints " + biomes[i]);
            Check(grid.Habitat.BiomeAt(new Vector2Int(10+i*3,17)) == biomes[i], "Exactly one biome is stored for " + biomes[i]);
        }
        Check(before.SequenceEqual(grid.Terrain.Capture().heights), "Biome brushes preserve the real terrain heights");
        var surface = Field<HabitatTerrainSurface>(park, "habitatSurface"); surface.Refresh();
        var renderer = surface.Root.GetComponentInChildren<MeshRenderer>();
        var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
        Check(renderer.sharedMaterial.shader.name == "Mythologicum/Blended Tile Biomes" && !ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader), "Real URP biome shader imports and compiles");
        var ids = (Texture2D)renderer.sharedMaterial.GetTexture("_BiomeMap");
        for (int i=0;i<biomes.Length;i++) Check(Mathf.RoundToInt(ids.GetPixel(10+i*3,17).r*255)==i, "GPU tile ID matches ecology: " + biomes[i]);
        grid.Habitat.PaintBiome(new Vector2(10.5f,17.5f),.49f,HabitatBiome.Stone,_=>true,out _); surface.Refresh();
        Check(ReferenceEquals(mesh,renderer.GetComponent<MeshFilter>().sharedMesh), "Painting changes the ID map without regenerating ground meshes");
        Check(surface.Root.GetComponentsInChildren<Collider>(true).Length == 0, "Blending creates no extra colliders");
        Check(!surface.Root.GetComponentsInChildren<MeshRenderer>().Any(r=>r.name.StartsWith("Pond water")), "There is no physical water rendering");
        var wet = new Vector2Int(24,25);
        Check(grid.Habitat.PaintBiome(new Vector2(24.5f,25.5f),3,HabitatBiome.Swamp,_=>true,out _), "A broad swamp can be painted without a basin");
        var kappa = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Kappa")); kappa.name="Kappa";
        kappa.visualPrefab=null; kappa.initialHunger=0; kappa.hungerPerSecond=0; kappa.initialEnergy=0;
        kappa.energyDrainPerSecond=0; kappa.sleepRecoveryPerSecond=0;
        kappa.randomEscapeChance=kappa.hungryEscapeChance=kappa.agitatedEscapeChance=kappa.crowdedEscapeChance=0;
        Check(kappa.Aquatic.swampSubmersion>0 && kappa.Aquatic.IsSwimmable(grid,wet), "Kappa imports submersion rules and accepts swamp");
        Check(world.TrySpawn(kappa,wet), "Kappa spawns in the new habitat");
        var actor=world.Agents.Last();
        for(int i=0;i<250&&actor.Activity!=CreatureActivity.Sleeping;i++)world.Tick(.05f);
        Check(actor.NearbyBiomeFractions.Length==6&&actor.NearbyBiomeFractions[(int)HabitatBiome.Swamp]>0,"Creature ecology samples the sixth biome");
        Check(world.IsSwimming(actor)&&actor.Activity==CreatureActivity.Sleeping, "Kappa dives and sleeps in swamp shelter");
        var ordinary=grid.ProjectToGround(actor.transform.position,kappa.bodyScale.y);
        Check(actor.transform.position.y<ordinary.y-.5f, "Swamp actually lowers the creature's visible body pose");
        Check(new CreatureNavigation(grid,Field<FenceConstruction>(park,"fences").Layout).IsWalkable(wet), "Land animals and staff can still walk into swamp");
        var saved=park.CapturePark();park.ValidateSave(saved);
        Check(saved.habitat.version==4&&saved.habitat.water.Count==0&&saved.creatures.Single().shelterSleeping, "Production save contains exclusive biomes and submerged sleep");
        // Emulate an older park with an overlapping underwater ground biome and water layer.
        saved.habitat.version=1;
        saved.habitat.biomes.RemoveAll(b=>b.cell==wet);
        saved.habitat.biomes.Add(new SavedBiomeCell{cell=wet,biome=HabitatBiome.Sand});
        saved.habitat.water.Add(new SavedWaterCell{cell=wet,level=grid.Origin.y+2});
        park.ValidateSave(saved);Check(true,"Legacy wet saves pass the production validation path");
        slot=ParkSaveStore.NewManualSlotId();ParkSaveStore.WriteSlot(saved,slot,"Swamp migration validation");ParkSaveStore.Pending=ParkSaveStore.ReadSlot(slot);
        Check(SceneTransition.Load("GameScene"),"Load legacy park through the production scene transition");
        while(SceneTransition.IsLoading)yield return null;
        park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;
        grid=Field<SquareBuildGrid>(park,"grid");world=Field<CreatureWorld>(park,"creatureWorld");
        var loaded=park.CapturePark();park.ValidateSave(loaded);
        Check(grid.Habitat.IsSwamp(wet)&&loaded.habitat.version==4&&loaded.habitat.water.Count==0,"Real scene load migrates old water to exclusive swamp");
        Check(world.Agents.Single().Activity==CreatureActivity.Sleeping&&world.IsSwimming(world.Agents.Single()),"Kappa retains its swamp shelter after loading");
        var restoredHunter=world.Agents.Single();
        typeof(CreatureAgent).GetProperty("Energy").SetValue(restoredHunter,new CreatureEnergy(100));
        restoredHunter.Vitals.Restore(100,0,0);
        var goat=Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Goat"));goat.name="Goat";
        goat.visualPrefab=null;goat.walkSpeed=.15f;goat.runSpeed=.15f;goat.fearRange=.1f;
        goat.initialHunger=0;goat.hungerPerSecond=0;goat.initialEnergy=100;goat.energyDrainPerSecond=0;
        Check(world.TrySpawn(goat,new Vector2Int(22,25)),"A land prey animal can enter the swamp habitat");
        var prey=world.Agents.Last();bool captureSeen=false;
        for(int i=0;i<2200&&prey.Alive;i++){world.Tick(.05f);captureSeen|=Field<CreatureAgent>(prey,"CapturedBy")==restoredHunter;}
        for(int i=0;i<300&&restoredHunter.Vitals.Hunger>=90;i++)world.Tick(.05f);
        Check(captureSeen&&!prey.Alive&&restoredHunter.Vitals.Hunger<90,"Aquatic capture, swamp dragging and feeding still complete");
        Object.Destroy(goat);
        Object.Destroy(kappa);
        // A complete aquarium paints swamp once and never excavates or repaints after a breach.
        var small=new SquareBuildGrid(new Vector3(60000,0,60000),2,12,12,new GridHeightField(12,12,2));
        var fence=new FenceLayout(small);var map=new SpecialEnclosureMap(small,fence,new SpecialEnclosureRules());
        for(int i=3;i<8;i++) {
            fence.TryAdd(new FenceEdge(new Vector2Int(i,3),true),FenceKind.Aquarium);
            fence.TryAdd(new FenceEdge(new Vector2Int(i,8),true),FenceKind.Aquarium);
            fence.TryAdd(new FenceEdge(new Vector2Int(3,i),false),FenceKind.Aquarium);
            fence.TryAdd(new FenceEdge(new Vector2Int(8,i),false),FenceKind.Aquarium);
        }
        var original=small.Terrain.Capture().heights;
        using(var special=new SpecialEnclosureConstruction(small,map,null,null)) {
            special.Refresh();Check(small.Habitat.WaterCells.Count()==25 && !small.Habitat.SwampCells.Any(),"Completed aquarium contains physical water independently of swamp");
            Check(original.SequenceEqual(small.Terrain.Capture().heights) && small.Habitat.Capture().floors.Count==25,"Aquarium floors cut down without altering shared terrain nodes");
            fence.TryRemove(new FenceEdge(new Vector2Int(3,3),true));special.Refresh();
            Check(small.Habitat.WaterCells.Count()==25,"Breach preserves pool water");
            small.Habitat.PaintBiome(new Vector2(5.5f,5.5f),.49f,HabitatBiome.Sand,null,out _);
            fence.TryAdd(new FenceEdge(new Vector2Int(3,3),true),FenceKind.Aquarium);special.Refresh();
            Check(small.Habitat.BiomeAt(new Vector2Int(5,5))==HabitatBiome.Sand,"Repair does not overwrite later painting");
        }
        surface=Field<HabitatTerrainSurface>(park,"habitatSurface");surface.Refresh();
        // Capture the real terrain with a dedicated camera for visual review.
        var captureCamera=new GameObject("Biome capture",typeof(Camera));var camera=captureCamera.GetComponent<Camera>();
        camera.transform.position=grid.Origin+new Vector3(36,60,44);camera.transform.rotation=Quaternion.Euler(90,0,0);
        camera.orthographic=true;camera.orthographicSize=23;camera.farClipPlane=200;
        var rt=new RenderTexture(1280,720,24);camera.targetTexture=rt;camera.Render();
        var previous=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
        Directory.CreateDirectory("LocalCache/SwampValidation");File.WriteAllBytes("LocalCache/SwampValidation/Biomes.png",image.EncodeToPNG());
        RenderTexture.active=previous;camera.targetTexture=null;Object.Destroy(rt);Object.Destroy(image);Object.Destroy(captureCamera);
        yield return null;
    }
    private static void Cleanup()
    {
        if(slot==null)return;
        string directory=Path.GetFullPath(Path.GetDirectoryName(ParkSaveStore.SavePath)); string path=Path.GetFullPath(SaveSlotPaths.Resolve(directory,slot)); if(!SaveSlotPaths.IsManual(slot)||!path.StartsWith(directory+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("Invalid test slot"); foreach(string suffix in new[]{"",".bak",".tmp"})if(File.Exists(path+suffix))File.Delete(path+suffix);
        slot=null;
    }
}


