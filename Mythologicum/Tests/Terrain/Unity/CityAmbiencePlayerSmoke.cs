using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;
// Copy into the disposable player's Assets only. Never include in the game project.
public sealed class CityAmbiencePlayerSmoke:MonoBehaviour
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    private int checks;
    private static string Folder=>Path.GetFullPath(Path.Combine(Application.dataPath,".."));
    private static string Result=>Path.Combine(Folder,"CityPlayerResults.txt");
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static void Set(object target,string name,object value)=>target.GetType().GetField(name,Hidden).SetValue(target,value);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Boot()
    {
        if(!Environment.GetCommandLineArgs().Contains("--city-smoke")||FindFirstObjectByType<CityAmbiencePlayerSmoke>()!=null)return;
        var root=new GameObject("City standalone render verification");DontDestroyOnLoad(root);root.AddComponent<CityAmbiencePlayerSmoke>();
    }
    private void Start(){File.WriteAllText(Result,"");StartCoroutine(Guard(Run()));}
    private IEnumerator Guard(IEnumerator run)
    {
        var began=DateTime.UtcNow;
        while(true) {
            object current=null;bool more=false;Exception failure=null;
            try{if((DateTime.UtcNow-began).TotalSeconds>240)throw new Exception("Standalone test timed out");more=run.MoveNext();if(more)current=run.Current;}
            catch(Exception error){failure=error;}
            if(failure!=null||!more){File.AppendAllText(Result,failure==null?"PASS: "+checks+" standalone city rendering, walking models, tram and quality assertions.":"FAIL after "+checks+": "+failure);Application.Quit(failure==null?0:1);yield break;}
            yield return current;
        }
    }
    private void Check(bool yes,string why){if(!yes)throw new Exception(why);checks++;Debug.Log("CITY PLAYER PASS: "+why);}
    private static void Refresh(UrbanCityAmbience ambience,Camera camera)
    {Set(ambience,"nextVisibility",0f);Set(ambience,"nextMovement",0f);ambience.Tick(camera,0);}
    private IEnumerator Run()
    {
        while(FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        int pc=Array.IndexOf(QualitySettings.names,"PC");Check(pc>=0,"PC quality is included in the exported player");GameSettings.SetQuality(pc);
        FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=93742,relief=0,forestDensity=0,featureSize=28,cityPark=true,ponds=NaturalPondMode.None});
        while(SceneTransition.IsLoading||FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;park.GetComponent<IsometricCameraController>().enabled=false;
        SceneTransition.GameplayCanvas.gameObject.SetActive(false);
        var camera=park.GetComponent<Camera>();camera.enabled=true;camera.farClipPlane=1400;
        var urban=Field<UrbanParkSurroundings>(park,"urbanSurroundings");var ambience=urban.Ambience;var settings=CityAmbienceDefinition.Current;
        File.AppendAllText(Result,"Device: "+SystemInfo.graphicsDeviceName+"; API "+SystemInfo.graphicsDeviceType+"; instancing "+SystemInfo.supportsInstancing+"; quality "+QualitySettings.names[QualitySettings.GetQualityLevel()]+"\n");
        Check(urban!=null&&settings.enabled&&settings.tramEnabled,"the exported park has an enabled city ambience definition");
        Check(SystemInfo.supportsInstancing,"the runtime graphics device supports instancing");
        Check(Resources.Load<Shader>("Terrain/CityAmbience")?.isSupported==true&&Resources.Load<Shader>("Terrain/CityPeople")?.isSupported==true,"both city shaders are present and supported in the player");
        Check(Resources.Load<Material>("Terrain/CitySceneryMaterial")?.enableInstancing==true&&Resources.Load<Material>("Terrain/CityPeopleMaterial")?.enableInstancing==true,"serialized material templates declare instancing before build-time stripping");
        Refresh(ambience,camera);Check(ambience.Initialized&&ambience.PedestrianModels.Count==4&&ambience.PedestrianModels.AnimatedModels==4,"actual visitor models and walking poses prepare in the player");
        var tram=ambience.TramLoop.Evaluate(ambience.VisualTime*settings.tramSpeed,out _);
        settings.maximumPedestrians=0;settings.visibleDistance=28;
        camera.transform.position=tram+Vector3.up*30;camera.transform.rotation=Quaternion.Euler(90,0,0);
        yield return null;
        var clear=Capture(camera);yield return null;
        Refresh(ambience,camera);Check(ambience.TramVisible&&ambience.VisiblePedestrians==0&&ambience.DrawCalls==1,"the production culler selects only the tram for its isolated image");
        var rendered=Capture(camera,"CityPlayer-Tram.png");int tramPixels=Difference(clear,rendered);
        File.AppendAllText(Result,"Tram changed pixels: "+tramPixels+"\n");Check(tramPixels>100,"the tram actually changes rendered pixels after player stripping");
        settings.tramEnabled=false;settings.maximumPedestrians=48;settings.visibleDistance=160;
        var grid=Field<SquareBuildGrid>(park,"grid");var streets=new UrbanCityStreets(grid,UrbanParkDefinition.Current);
        var street=streets.StreetPoint(0,20,streets.RowFront(0)-UrbanParkDefinition.Current.pavementWidth*.5f);street.y=urban.Root.transform.position.y;
        camera.transform.position=street+new Vector3(0,18,10);camera.transform.LookAt(street+Vector3.up);
        yield return null;clear=Capture(camera);yield return null;
        Refresh(ambience,camera);Check(ambience.VisiblePedestrians>0&&!ambience.TramVisible,"the production crowd culler selects pedestrians independently of the tram");
        rendered=Capture(camera,"CityPlayer-People.png");int peoplePixels=Difference(clear,rendered);
        File.AppendAllText(Result,"People changed pixels: "+peoplePixels+"; people "+ambience.VisiblePedestrians+"; submissions "+ambience.DrawCalls+"\n");
        Check(peoplePixels>25,"existing visitor models actually render in the standalone city");
        Check(rendered.Count(pixel=>pixel.r>.9f&&pixel.b>.9f&&pixel.g<.1f)<rendered.Length/1000,"the standalone crowd has no missing-shader magenta");
        int low=Array.IndexOf(QualitySettings.names,"Mobile");Check(low>=0,"low graphics remains available");GameSettings.SetQuality(low);yield return null;
        ambience.Tick(camera,1);Check(ambience.DrawCalls==0&&ambience.VisiblePedestrians==0&&!ambience.TramVisible,"low graphics still disables all city activity in the player");
    }
    private static int Difference(Color[] a,Color[] b)=>a.Where((pixel,i)=>Mathf.Abs(pixel.r-b[i].r)+Mathf.Abs(pixel.g-b[i].g)+Mathf.Abs(pixel.b-b[i].b)>.035f).Count();
    private static Color[] Capture(Camera camera,string name=null)
    {
        const int width=640,height=360;var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.Create();
        var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;Texture2D texture=null;
        try {
            camera.targetTexture=target;var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};RenderPipeline.SubmitRenderRequest(camera,request);
            RenderTexture.active=target;texture=new Texture2D(width,height,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();
            if(name!=null)File.WriteAllBytes(Path.Combine(Folder,name),texture.EncodeToPNG());return texture.GetPixels();
        }
        finally{camera.targetTexture=oldTarget;RenderTexture.active=oldActive;if(texture!=null)Object.Destroy(texture);target.Release();Object.Destroy(target);}
    }
}
