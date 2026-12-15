using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
[InitializeOnLoad] public static class BiomeBlendingNativeChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private const string Running="BiomeBlendingNativeChecks.running";
    private static IEnumerator steps;private static int checks;private static double began;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"BiomeBlendingNativeChecksResults.txt");
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static int Property(object target,string name)=>(int)target.GetType().GetProperty(name,Hidden).GetValue(target);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;Debug.Log("BLEND PASS: "+why);}
    static BiomeBlendingNativeChecks()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);checks=0;began=EditorApplication.timeSinceStartup;steps=Run();}};
        EditorApplication.update+=()=>{if(steps==null||!Application.isPlaying)return;try{if(EditorApplication.timeSinceStartup-began>360)throw new Exception("Timed out");if(steps.MoveNext())return;steps=null;File.WriteAllText(Result,"PASS: "+checks+" biome blending, live settings, local updates, shader, aquarium and save checks.");EditorApplication.Exit(0);}catch(Exception error){steps=null;Debug.LogException(error);File.WriteAllText(Result,"FAIL after "+checks+": "+error);EditorApplication.Exit(1);}};
    }
    public static void Start()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable validation project required.");
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="BiomeBlendingValidation";
        if(File.Exists(Result))File.Delete(Result);SessionState.SetBool(Running,true);EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static void Capture(string name)
    {typeof(ExhibitionStyleNativeChecks).GetMethod("Capture",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{name,SceneTransition.GameplayCanvas.gameObject,1280,720});}
    private static IEnumerator Run()
    {
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=93742,relief=0,forestDensity=0,featureSize=28});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;park.GetComponent<IsometricCameraController>().enabled=false;
        foreach(var name in new[]{"Enrichment trees","Natural rocks"}){var root=GameObject.Find(name);if(root!=null)foreach(var obstacle in root.GetComponentsInChildren<DemolitionTarget>())obstacle.Demolish();}
        var grid=Field<SquareBuildGrid>(park,"grid");var surface=Field<HabitatTerrainSurface>(park,"habitatSurface");var blends=Field<object>(surface,"blends");
        var art=Resources.Load<TerrainArtDefinition>("Terrain/TerrainArt");
        Check(art!=null&&art.biomeBorderBlend==1.6f&&art.biomeBlendPixelsPerTile==4&&art.biomeBlendWarp==.28f&&art.biomeBlendNoiseScale==5,"Unity imports the blend radius, resolution and boundary variation settings");
        var renderer=surface.Root.GetComponentInChildren<MeshRenderer>();var material=renderer.sharedMaterial;
        var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
        var texture=(Texture2D)material.GetTexture("_BiomeWeights0");var second=(Texture2D)material.GetTexture("_BiomeWeights1");
        Check(texture.width==grid.Width*4&&texture.filterMode==FilterMode.Bilinear,"visual blend maps have the configured resolution and smooth sampling");
        Check(material.shader.isSupported&&!ShaderUtil.ShaderHasError(material.shader),"the real URP ground shader imports successfully");
        Check(texture.GetPixelBilinear(.5f,.5f).r>.99f,"a uniform grass map remains pure grass");
        var heights=grid.Terrain.Capture().heights;
        grid.Habitat.SeedBiomes(cell=>cell.x>=25&&cell.y>=25?HabitatBiome.Stone:HabitatBiome.Grass);surface.Refresh();
        float Stone(float x,float z)=>texture.GetPixelBilinear(x/grid.Width,z/grid.Depth).a;
        Check(Stone(24.4f,35)>.01f&&Stone(25.8f,35)<.99f,"feathering extends beyond the former narrow tile-edge strip");
        Check(Stone(24.7f,24.7f)>.01f&&Stone(25.2f,25.2f)>Stone(24.7f,24.7f),"rounded corners blend diagonally across neighbouring tiles");
        Check(Stone(30,35)>.99f,"the interior of a broad biome patch keeps its full texture");
        bool normalized=true;
        for(int z=0;z<texture.height;z+=7)for(int x=0;x<texture.width;x+=7){var a=texture.GetPixel(x,z);var b=second.GetPixel(x,z);normalized&=Mathf.Abs(a.r+a.g+a.b+a.a+b.r+b.g+b.b-1)<.02f;}
        Check(normalized,"visual weights remain normalized across edges and corners");
        Check(grid.Habitat.BiomeAt(new Vector2Int(24,24))==HabitatBiome.Grass&&grid.Habitat.BiomeAt(new Vector2Int(25,25))==HabitatBiome.Stone,"habitat queries still return exactly one discrete biome per tile");
        int revision=Property(blends,"Revision");for(int i=0;i<100;i++){surface.Refresh();surface.RefreshVisualSettings();}
        Check(Property(blends,"Revision")==revision,"unchanged frames do not rebuild or upload blend maps");
        grid.Habitat.PaintBiome(new Vector2(9.5f,9.5f),.49f,HabitatBiome.Dirt,null,out _);surface.Refresh();
        Check(Property(blends,"LastBakedPixels")<texture.width*texture.height/10,"a single painted tile only recalculates its nearby blend region");
        Check(ReferenceEquals(mesh,renderer.GetComponent<MeshFilter>().sharedMesh)&&ReferenceEquals(material,renderer.sharedMaterial),"painting reuses the existing ground mesh and material");
        Check(surface.Root.GetComponentsInChildren<Collider>().Length==0&&heights.SequenceEqual(grid.Terrain.Capture().heights),"visual blending adds no colliders and never changes terrain heights");
        var ids=(Texture2D)material.GetTexture("_BiomeMap");Check(Mathf.RoundToInt(ids.GetPixel(9,9).r*255)==(int)HabitatBiome.Dirt,"the GPU ID map preserves the newly painted exclusive biome");
        art.biomeBorderBlend=2.2f;art.biomeBlendPixelsPerTile=2;art.biomeBlendWarp=.1f;surface.RefreshVisualSettings();
        Check(((Texture2D)material.GetTexture("_BiomeWeights0")).width==grid.Width*2&&Mathf.Approximately(material.GetFloat("_BiomeWarp"),.1f),"Inspector blend settings apply live without restarting or repainting terrain");
        Check(grid.Habitat.BiomeAt(new Vector2Int(9,9))==HabitatBiome.Dirt,"live visual tuning does not alter ecology");
        art.biomeBorderBlend=1.6f;art.biomeBlendPixelsPerTile=4;art.biomeBlendWarp=.28f;surface.RefreshVisualSettings();
        Check(grid.Habitat.TryApplyTankWaterSurfaces(new[]{new WaterSurfaceEdit(new Vector2Int(40,40),true,1)},out _,-3),"create a separate constructed aquarium cell");surface.Refresh();
        texture=(Texture2D)material.GetTexture("_BiomeWeights0");second=(Texture2D)material.GetTexture("_BiomeWeights1");
        Check(grid.Habitat.BiomeAt(new Vector2Int(40,40))==HabitatBiome.Aquarium&&second.GetPixel(40*4+2,40*4+2).b>.99f,"aquarium floors retain their dedicated biome and structural boundary");
        Check(Mathf.RoundToInt(ids.GetPixel(40,40).r*255)==6,"the shader receives the exact aquarium floor mask");
        var saved=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark()));park.ValidateSave(saved);
        Check(saved.habitat.biomes.All(item=>Enum.IsDefined(typeof(HabitatBiome),item.biome)),"production saves contain discrete biomes rather than visual blend weights");
        grid.Habitat.SeedBiomes(cell=>{
            if((cell.x-17)*(cell.x-17)+(cell.y-24)*(cell.y-24)<42)return HabitatBiome.Dirt;
            if(cell.x>25&&cell.y>19&&cell.x+cell.y<69)return HabitatBiome.Stone;
            if(cell.y>30&&cell.x<24)return HabitatBiome.Thicket;
            if(cell.x>29&&cell.y<20)return HabitatBiome.Sand;
            return HabitatBiome.Grass;});surface.Refresh();
        var center=grid.CellCenter(new Vector2Int(24,25));Camera.main.transform.position=center+new Vector3(12,35,-28);Camera.main.transform.LookAt(center);
        yield return null;Capture("Biome-Feathering-Overview");
        Camera.main.transform.position=center+new Vector3(3,14,-10);Camera.main.transform.LookAt(center);yield return null;Capture("Biome-Feathering-Closeup");
        var previous=park;ParkSaveStore.Pending=saved;SceneTransition.Load("GameScene");
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()==previous||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;grid=Field<SquareBuildGrid>(park,"grid");surface=Field<HabitatTerrainSurface>(park,"habitatSurface");
        Check(grid.Habitat.BiomeAt(new Vector2Int(9,9))==HabitatBiome.Dirt&&grid.Habitat.BiomeAt(new Vector2Int(40,40))==HabitatBiome.Aquarium,"actual scene load restores painted biomes and aquarium floors");
        material=surface.Root.GetComponentInChildren<MeshRenderer>().sharedMaterial;
        Check(material.GetTexture("_BiomeWeights0")!=null&&!ShaderUtil.ShaderHasError(material.shader),"scene loading regenerates the visual blend maps from saved tile IDs");
    }
}
