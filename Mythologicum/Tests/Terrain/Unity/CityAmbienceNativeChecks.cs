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
[InitializeOnLoad] public static class CityAmbienceNativeChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private const string Running="CityAmbienceNativeChecks.running";
    private static IEnumerator steps;private static int checks;private static double began;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"CityAmbienceResults.txt");
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static void Set(object target,string name,object value)=>target.GetType().GetField(name,Hidden).SetValue(target,value);
    private static void Check(bool good,string why){if(!good)throw new Exception(why);checks++;Debug.Log("CITY PASS: "+why);}
    static CityAmbienceNativeChecks()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);checks=0;began=EditorApplication.timeSinceStartup;steps=Run();}};
        EditorApplication.update+=()=>{if(steps==null||!Application.isPlaying)return;try{if(EditorApplication.timeSinceStartup-began>600||SceneTransition.HasFailed)throw new Exception("Timed out/loading failed");if(steps.MoveNext())return;steps=null;File.AppendAllText(Result,"PASS: "+checks+" city corner, route, visibility, quality, bounded cost and presentation checks.\n");EditorApplication.Exit(0);}catch(Exception error){steps=null;Debug.LogException(error);File.AppendAllText(Result,"FAIL after "+checks+": "+error);EditorApplication.Exit(1);}};
    }
    public static void Start()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable project required");
        EditorUserBuildSettings.standaloneBuildSubtarget=StandaloneBuildSubtarget.Player; PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="CityAmbienceValidation";
        PlayerPrefs.DeleteKey("Mythologicum.Settings.QualityName");PlayerPrefs.SetInt("Mythologicum.Settings.Quality",0);
        File.WriteAllText(Result,"");SessionState.SetBool(Running,true);EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static void Refresh(UrbanCityAmbience ambience,Camera camera,float dt)
    {Set(ambience,"nextVisibility",0f);Set(ambience,"nextMovement",0f);ambience.Tick(camera,dt);}
    private static IEnumerator Run()
    {
        var settings=Resources.Load<CityAmbienceDefinition>("Terrain/CityAmbience");
        Check(settings!=null&&settings.maximumPedestrians==48&&settings.disabledQualityLevels.Contains("Mobile")&&settings.tramRing==1&&settings.tramSize.z==7.5f&&settings.pedestrianModelVariants==4&&settings.metresPerWalkCycle==1.4f,"Unity imports all ambience asset fields, including later serialized values");
        var variants=Resources.Load<ShaderVariantCollection>("Terrain/CityAmbienceVariants");
        Check(variants!=null&&variants.variantCount==4,"build-included shader collection retains regular and instanced variants for scenery and reused visitors");
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=93742,relief=0,forestDensity=0,featureSize=28,cityPark=true,ponds=NaturalPondMode.None});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;park.GetComponent<IsometricCameraController>().enabled=false;
        var grid=Field<SquareBuildGrid>(park,"grid");var city=Field<UrbanParkSurroundings>(park,"urbanSurroundings");var plan=new UrbanCityStreets(grid,UrbanParkDefinition.Current);
        Check(GameSettings.Quality==1&&PlayerPrefs.GetString("Mythologicum.Settings.QualityName")=="PC","legacy desktop PC index-zero preference migrates without downgrading quality");
        var camera=Camera.main;camera.farClipPlane=1400;camera.transform.position=grid.Origin+new Vector3(12,48,12);camera.transform.LookAt(grid.Origin+new Vector3(-50,7,-50));
        File.AppendAllText(Result,"Quality presets: "+string.Join(", ",QualitySettings.names)+"; target "+EditorUserBuildSettings.standaloneBuildSubtarget+"\n");Check(QualitySettings.names.Length==2&&QualitySettings.names[0]=="Mobile"&&QualitySettings.names[1]=="PC","both lower-cost Mobile and PC presets are available for desktop play");var state=UnityEngine.Random.state;
        int colliders=Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Length,animators=Object.FindObjectsByType<Animator>(FindObjectsSortMode.None).Length,objects=Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length;
        int agents=Field<CreatureWorld>(park,"creatureWorld").Agents.Count,visitors=Field<VisitorWorld>(park,"visitorWorld").Visitors.Count;
        GameSettings.SetQuality(0);yield return null;
        typeof(GameSettings).GetField("loaded",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,false);
        Check(GameSettings.Quality==0&&PlayerPrefs.GetString("Mythologicum.Settings.QualityName")=="Mobile","an explicitly selected low preset reloads by name and stays low");
        var activity=new UrbanCityAmbience(grid,UrbanParkDefinition.Current,city.Root.transform.position.y);activity.Tick(camera,1);
        Check(!activity.Initialized&&activity.DrawCalls==0&&activity.VisiblePedestrians==0&&!activity.TramVisible,"initial low quality creates no meshes, material, people, tram or draw submissions");
        GameSettings.SetQuality(1);yield return null;
        colliders=Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Length;
        animators=Object.FindObjectsByType<Animator>(FindObjectsSortMode.None).Length;
        objects=Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length;state=UnityEngine.Random.state;
        Refresh(activity,camera,0);
        Check(activity.Initialized&&activity.VisiblePedestrians>0&&activity.VisiblePedestrians<=48&&activity.DrawCalls<=activity.MaximumDrawCalls,$"visible city creates a capped nearby crowd (people {activity.VisiblePedestrians}, draws {activity.DrawCalls}, draw budget {activity.MaximumDrawCalls})");
        Check(activity.TramVisible&&activity.TramLoop.Ring==1,"the decorative tram starts visibly on the second boulevard");
        Check(activity.PedestrianModels.Count==4&&activity.PedestrianModels.AnimatedModels==4,"all four reused visitor models have actual sampled walking animation");
        var peopleCatalog=Field<VisitorWorld>(park,"visitorWorld").Definition.people;
        Check(activity.PedestrianModels.Sources.All(model=>peopleCatalog.adultVisitors.Contains(model)),"city pedestrians use the actual park adult visitor prefabs");
        Check(city.Ambience.PedestrianModels.Sources.SequenceEqual(activity.PedestrianModels.Sources),"city preparation and subsequent views reuse the same visitor catalog");
        CheckSharedModels(activity.PedestrianModels,city.Ambience.PedestrianModels);
        Check(Field<Mesh>(activity,"tramMesh").vertexCount<900,"the tram remains a shared low polygon mesh");
        Check(Field<Material>(activity,"material").shader.isSupported&&!ShaderUtil.ShaderHasError(Field<Material>(activity,"material").shader),"the actual instanced shader compiles on the native rendering device");
        Check(city.Root.GetComponentsInChildren<MeshRenderer>().Length<=12,"corner infill adds no extra city renderers");
        Check(Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Length==colliders&&Object.FindObjectsByType<Animator>(FindObjectsSortMode.None).Length==animators&&Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length==objects,"initializing and drawing activity creates no scene actors, colliders or animators");
        Check(JsonUtility.ToJson(UnityEngine.Random.state)==JsonUtility.ToJson(state),"activity initialization and movement do not advance gameplay random state");
        // Every outer corner square is occupied, outside the adjacent ring road.
        for(int side=0;side<4;side++)for(int row=0;row<plan.Rows;row++) {
            var corner=plan.CornerBounds(side,row,20);var local=corner.center-grid.Origin;
            float front=plan.RowFront(row),depth=plan.RowDepth(row);
            float across=side==0?local.x:side==1?local.z:side==2?grid.Width*grid.CellSize-local.x:grid.Depth*grid.CellSize-local.z;
            Check(Mathf.Abs(across+front+depth*.5f)<.001f&&Mathf.Abs(corner.size.x-depth)<.001f,"outer corner block meets both side rows: "+side+"/"+row);
        }
        var loop=activity.TramLoop;float halfWidth=settings.tramSize.x*.5f+.25f;bool clear=true,smooth=true;
        var previous=loop.Evaluate(0,out var lastDirection);
        for(float t=1;t<=loop.Length;t+=1) {
            var point=loop.Evaluate(t,out var direction);smooth&=Vector3.Distance(previous,point)<1.02f&&Vector3.Dot(lastDirection,direction)>.97f;
            for(int side=0;side<4;side++)for(int row=0;row<plan.Rows;row++) {
                var b=plan.CornerBounds(side,row,20);b.Expand(new Vector3(halfWidth*2,0,halfWidth*2));point.y=b.center.y;if(b.Contains(point))clear=false;
            }
            point=loop.Evaluate(t,out _);previous=point;lastDirection=direction;
        }
        Check(clear&&smooth&&Vector3.Distance(loop.Evaluate(0,out _),loop.Evaluate(loop.Length,out _))<.001f,"second-ring tram is a closed smooth loop and clears every corner block");
        Capture("City-Corner",camera,activity);
        var savedPosition=camera.transform.position;var savedRotation=camera.transform.rotation;var tramPosition=loop.Evaluate(0,out _);
        camera.transform.position=tramPosition+Vector3.up*35;camera.transform.rotation=Quaternion.Euler(90,0,0);Capture("City-Activity-Detail",camera,activity);
        camera.transform.position=tramPosition+new Vector3(24,62,30);
        camera.transform.LookAt(tramPosition+Vector3.up*2);
        Capture("City-Second-Ring-Tram",camera,activity);
        var pedestrianPosition=(Vector3)Field<Matrix4x4[]>(activity,"people")[0].GetColumn(3);
        camera.transform.position=pedestrianPosition+new Vector3(1.7f,2.4f,3.8f);camera.transform.LookAt(pedestrianPosition+Vector3.up*.85f);Capture("City-Reused-People",camera,activity);
        camera.transform.SetPositionAndRotation(savedPosition,savedRotation);Refresh(activity,camera,0);
        var matrices=(Matrix4x4[])Field<Matrix4x4[]>(activity,"people").Clone();float clock=activity.VisualTime;
        Refresh(activity,camera,0);Check(activity.VisualTime==clock&&Field<Matrix4x4[]>(activity,"people")[0]==matrices[0]&&activity.DrawCalls>0,"pause freezes people and tram while retaining their rendering");
        Refresh(activity,camera,2);Check(activity.VisualTime>clock&&Field<Matrix4x4[]>(activity,"people")[0]!=matrices[0],"pedestrians advance along sidewalks without simulation agents");
        var material=Field<Material>(activity,"material");GameSettings.SetQuality(0);yield return null;activity.Tick(camera,3);
        Check(activity.DrawCalls==0&&activity.VisiblePedestrians==0&&!activity.TramVisible&&activity.VisualTime==clock+2,"switching to low stops all ambient updates and draw submissions");
        GameSettings.SetQuality(1);yield return null;Refresh(activity,camera,0);
        Check(Field<Material>(activity,"material")==material,"re-enabling quality reuses the bounded scenery resources");
        int oldCap=settings.maximumPedestrians;settings.maximumPedestrians=5;Refresh(activity,camera,0);Check(activity.VisiblePedestrians<=5,"live designer crowd cap is respected");settings.maximumPedestrians=oldCap;
        settings.enabled=false;activity.Tick(camera,1);Check(activity.DrawCalls==0,"designer master switch disables all activity");settings.enabled=true;
        camera.transform.position=grid.Origin+new Vector3(50,16,50);camera.transform.rotation=Quaternion.Euler(90,0,0);Refresh(activity,camera,0);
        Check(activity.VisiblePedestrians==0&&!activity.TramVisible&&activity.DrawCalls==0,"looking down inside the park submits no people, tram or rails");
        camera.transform.position=grid.Origin+new Vector3(88,48,88);camera.transform.LookAt(grid.Origin+new Vector3(150,7,150));Refresh(activity,camera,0);
        Check(activity.VisiblePedestrians>0&&activity.VisiblePedestrians<=48,"moving to the opposite city corner keeps the same bounded crowd pool");
        Capture("City-Opposite-Corner",camera,activity);
        // Native allocation/timing sample across actual frames, including visibility and movement refreshes.
        long allocated=0;double milliseconds=0;const int frames=120;
        for(int frame=0;frame<frames;frame++) {
            long before=GC.GetAllocatedBytesForCurrentThread();var stamp=System.Diagnostics.Stopwatch.GetTimestamp();
            activity.Tick(camera,1f/60);
            milliseconds+=(System.Diagnostics.Stopwatch.GetTimestamp()-stamp)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            allocated+=GC.GetAllocatedBytesForCurrentThread()-before;yield return null;
        }
        File.AppendAllText(Result,$"Native activity Tick sample: {milliseconds/frames:F4} ms/frame, {allocated} managed bytes over {frames} frames; cap {settings.maximumPedestrians}, {activity.PedestrianModels.Count} existing models, at most {activity.MaximumDrawCalls} draw submissions.\n");
        Check(activity.VisiblePedestrians<=48&&activity.DrawCalls<=activity.MaximumDrawCalls,"steady-state city activity stays within its hard crowd and draw budgets");
        Check(Field<CreatureWorld>(park,"creatureWorld").Agents.Count==agents&&Field<VisitorWorld>(park,"visitorWorld").Visitors.Count==visitors,"activity never joins park creature or visitor simulations");
        activity.Dispose();activity.Dispose();Check(activity.DrawCalls==0,"scenery resources dispose safely, including repeated cleanup");
    }
    private static void CheckSharedModels(CityPedestrianModels first,CityPedestrianModels second)
    {
        var groups=Field<System.Collections.IList>(first,"groups");var others=Field<System.Collections.IList>(second,"groups");
        for(int i=0;i<groups.Count;i++) {
            var model=Field<object>(groups[i],"model");Check(ReferenceEquals(model,Field<object>(others[i],"model")),"one cached pose set is shared between city views: "+i);
            var parts=Field<System.Collections.IList>(model,"parts");
            foreach(var part in parts) {
                var mesh=Field<Mesh>(part,"mesh");var source=Field<Mesh>(part,"sourceMesh");
                Check(mesh.vertexCount==source.vertexCount&&!mesh.isReadable&&mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord7),"original model geometry is preserved and all eight walking poses uploaded");
                Check(Field<Material[]>(part,"materials").All(material=>material.GetTexture("_BaseMap")!=null&&material.shader.isSupported&&!ShaderUtil.ShaderHasError(material.shader)),"original visitor palette is shared and the walk shader compiles");
            }
        }
    }
    private static void Capture(string name,Camera camera,UrbanCityAmbience activity)
    {
        Refresh(activity,camera,0);var target=new RenderTexture(1280,720,24);var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
        camera.targetTexture=target;camera.Render();RenderTexture.active=target;
        var texture=new Texture2D(1280,720,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1280,720),0,0);texture.Apply();File.WriteAllBytes(name+".png",texture.EncodeToPNG());
        RenderTexture.active=oldActive;camera.targetTexture=oldTarget;Object.Destroy(texture);Object.Destroy(target);
    }
}
