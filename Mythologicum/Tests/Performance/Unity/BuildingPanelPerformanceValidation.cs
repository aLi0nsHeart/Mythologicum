using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

/// <summary>Measures real building inspection and GPU backdrop submission in a disposable park.</summary>
[InitializeOnLoad]
public static class BuildingPanelPerformanceValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string Running = "BuildingPanelPerformanceValidation.running";
    private static IEnumerator steps;
    private static double began;
    private static int cameraRenders;
    private static T Field<T>(object target,string name) => (T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static object Call(object target,string name,params object[] args) => target.GetType().GetMethod(name,Hidden).Invoke(target,args);
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(),"BuildingPanelPerformanceResults.txt");
    [Serializable] private sealed class Report
    {
        public string note = "CPU callback/submission timings in batch-mode Unity, not player FPS or GPU completion times.";
        public string unity;
        public double normalPanelRefreshMs, renderSubmissionMedianMs;
        public int requestedFrames, cameraRenders, liveBlurFrames;
        public bool compatibilityMode;
        public string graphicsDevice;
        public double[] synchronizedRenderMs;
    }
    static BuildingPanelPerformanceValidation()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool(Running,false))return;
            SessionState.SetBool(Running,false);began=EditorApplication.timeSinceStartup;steps=Run();
        };
        EditorApplication.update += () => {
            if(steps==null||!Application.isPlaying)return;
            try {
                if(EditorApplication.timeSinceStartup-began>240)throw new Exception("Timed out");
                if(steps.MoveNext())return;steps=null;EditorApplication.Exit(0);
            } catch(Exception e){steps=null;File.WriteAllText(Result,"FAIL: "+e);Debug.LogException(e);EditorApplication.Exit(1);}
        };
    }
    public static void Start()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable project required");
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="BuildingPanelPerformance";
        if(File.Exists(Result))File.Delete(Result);SessionState.SetBool(Running,true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    public static void StartCompatibility() { SessionState.SetBool("BuildingPanelPerformance.compatibility",true); Start(); }
    private static IEnumerator Run()
    {
        var renderSettings=GraphicsSettings.GetRenderPipelineSettings<RenderGraphSettings>();
        renderSettings.enableRenderCompatibilityMode=SessionState.GetBool("BuildingPanelPerformance.compatibility",false);
        SessionState.SetBool("BuildingPanelPerformance.compatibility",false);
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,relief=0,forestDensity=0,seed=49172,featureSize=28});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;
        park.GetComponent<IsometricCameraController>().enabled=false;
        foreach(string name in new[]{"Enrichment trees","Natural rocks"}) {
            var group=GameObject.Find(name);if(group!=null)foreach(var target in group.GetComponentsInChildren<DemolitionTarget>())target.Demolish();
        }
        var buildings=Field<BuildingConstruction>(park,"buildingConstruction");
        var definition=Field<BuildingDefinition[]>(park,"buildingCatalog").Single(d=>d.kind==BuildingKind.ParkEntrance).Copy();
        definition.width=definition.depth=1;definition.entranceColumn=0;definition.visualPrefab=null;definition.useVisualCatalogFallback=false;
        if(!buildings.TryPlace(new BuildingFootprint(definition,new Vector2Int(4,4),0)))throw new Exception("Cannot place fixture entrance");
        var inspector=Field<BuildingInspection>(park,"buildingInspection");inspector.Select(buildings.Network.Records.Last());
        var pipeline=(UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        var originalFeatures=pipeline.rendererDataList.ToArray().Where(d=>d!=null).ToDictionary(d=>d,d=>d.rendererFeatures.Count);
        var live=inspector.PanelRect.GetComponent<LiveGameBackdrop>();Call(live,"LateUpdate");
        var camera=Camera.main;var savedTarget=camera.targetTexture;
        var warmup=new RenderTexture(1280,720,24);warmup.Create();
        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=warmup});camera.targetTexture=savedTarget;
        yield return null;
        var report=new Report{unity=Application.unityVersion,compatibilityMode=renderSettings.enableRenderCompatibilityMode};
        var timer=Stopwatch.StartNew();for(int i=0;i<100;i++)inspector.Refresh();timer.Stop();report.normalPanelRefreshMs=timer.Elapsed.TotalMilliseconds/100;
        var times=new double[12];int before=live.RenderCount;cameraRenders=0;
        RenderPipelineManager.beginCameraRendering+=CountCamera;
        for(int i=0;i<times.Length;i++) {
            timer.Restart();
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=warmup});camera.targetTexture=savedTarget;
            timer.Stop();times[i]=timer.Elapsed.TotalMilliseconds;
            yield return null;
        }
        RenderPipelineManager.beginCameraRendering-=CountCamera;
        report.requestedFrames=times.Length;report.cameraRenders=cameraRenders;report.liveBlurFrames=live.RenderCount-before;
        Array.Sort(times);report.renderSubmissionMedianMs=times[times.Length/2];
        if(report.cameraRenders!=times.Length||report.liveBlurFrames!=times.Length)
            throw new Exception("Every scene frame must get one live blur, with no second camera render: "+JsonUtility.ToJson(report));
        if(inspector.PanelRect.GetComponent<ModalGameBackdrop>()!=null)throw new Exception("Building still has a snapshot component");
        // The camera is stationary: animation still has to appear in the live backdrop.
        var marker=GameObject.CreatePrimitive(PrimitiveType.Cube);
        marker.transform.position=camera.transform.position+camera.transform.forward*6;
        marker.transform.localScale=Vector3.one;
        var material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));material.SetColor("_BaseColor",Color.magenta);
        marker.GetComponent<Renderer>().sharedMaterial=material;
        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=warmup});camera.targetTexture=savedTarget;
        var beforeMotion=ReadCentre(warmup);
        marker.transform.position+=camera.transform.right*4;
        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=warmup});camera.targetTexture=savedTarget;
        var afterMotion=ReadCentre(warmup);
        if(Vector4.Distance(beforeMotion,afterMotion)<.1f)throw new Exception("Stationary-camera backdrop did not show a moving object");
        Object.Destroy(marker);Object.Destroy(material);
        // A blocking 1px GPU read waits for the render to finish. These controlled
        // camera+blur timings are more useful than CPU submission alone, but remain
        // batch-mode measurements, not an FPS guarantee for a player's park.
        report.graphicsDevice=SystemInfo.graphicsDeviceName;
        report.synchronizedRenderMs=new double[3];
        var hud=SceneTransition.GameplayCanvas;bool hudEnabled=hud.enabled;hud.enabled=false;
        int[] heights={720,1080,2160};
        for(int size=0;size<heights.Length;size++)
        {
            var target=new RenderTexture(heights[size]*16/9,heights[size],24);target.Create();
            var samples=new double[7];
            for(int sample=0;sample<samples.Length;sample++)
            {
                timer.Restart();
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});camera.targetTexture=savedTarget;
                ReadCentre(target);timer.Stop();samples[sample]=timer.Elapsed.TotalMilliseconds;
            }
            Array.Sort(samples);report.synchronizedRenderMs[size]=samples[samples.Length/2];
            target.Release();Object.Destroy(target);
        }
        hud.enabled=hudEnabled;
        inspector.Refresh();
        if(!inspector.PanelRect.gameObject.activeSelf||string.IsNullOrEmpty(inspector.ProfitText.text)||Time.timeScale!=0)
            throw new Exception("Live blur must preserve panel updates and simulation speed");
        string folder="LocalCache/Performance";Directory.CreateDirectory(folder);
        File.WriteAllText(folder+"/BuildingPanel.json",JsonUtility.ToJson(report,true));
        File.WriteAllText(Result,"PASS: real building panel/backdrop measured.\n"+JsonUtility.ToJson(report,true));
        inspector.Select(null);int closed=live.RenderCount;
        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=warmup});camera.targetTexture=savedTarget;
        if(live.RenderCount!=closed)throw new Exception("Closed inspector still blurs the park");
        warmup.Release();Object.Destroy(warmup);
        Object.Destroy(live);yield return null;
        foreach(var entry in originalFeatures)if(entry.Key.rendererFeatures.Count!=entry.Value)
            throw new Exception("Temporary renderer features were not removed");
    }
    private static void CountCamera(ScriptableRenderContext context,Camera camera) => cameraRenders++;
    private static Color ReadCentre(RenderTexture source)
    {
        var old=RenderTexture.active;var pixel=new Texture2D(1,1,TextureFormat.RGBA32,false);
        try {RenderTexture.active=source;pixel.ReadPixels(new Rect(source.width/2,source.height/2,1,1),0,0);pixel.Apply();return pixel.GetPixel(0,0);}
        finally {RenderTexture.active=old;Object.Destroy(pixel);}
    }
}
