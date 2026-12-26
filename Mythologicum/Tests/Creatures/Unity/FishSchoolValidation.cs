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
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

// Run -batchmode -executeMethod FishSchoolValidation.Start in a disposable LocalCache project.
[InitializeOnLoad]
public static class FishSchoolValidation
{
    const string Key = "FishSchoolValidation";
    static IEnumerator run;
    static double deadline;
    static T Field<T>(object target, string name) =>
        (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }

    static FishSchoolValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            deadline = EditorApplication.timeSinceStartup + 300;
            run = Test();
        };
        EditorApplication.update += () =>
        {
            if (run == null || !Application.isPlaying) return;
            try
            {
                Check(!SceneTransition.HasFailed && EditorApplication.timeSinceStartup < deadline, "Scene load failed or timed out");
                if (run.MoveNext()) return;
                run = null;
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { run = null; Debug.LogException(ex); EditorApplication.Exit(1); }
        };
    }

    public static void Start()
    {
        Check(Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"), "Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation";
        PlayerSettings.productName = Key;
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }


    static void CheckPortrait(Texture2D portrait,int index)
    {
        var rt=RenderTexture.GetTemporary(256,256,0,RenderTextureFormat.ARGB32);
        var previous=RenderTexture.active;
        var copy=new Texture2D(256,256,TextureFormat.RGBA32,false);
        try
        {
            Graphics.Blit(portrait,rt);
            RenderTexture.active=rt;
            copy.ReadPixels(new Rect(0,0,256,256),0,0);
            copy.Apply();
            File.WriteAllBytes("FishPortrait"+index+".png",copy.EncodeToPNG());
            Check(copy.GetPixels32().Count(p=>p.a>128)>500,"Visible portrait "+index);
        }
        finally { RenderTexture.active=previous; RenderTexture.ReleaseTemporary(rt); Object.Destroy(copy); }
    }

    static void CheckPlacement(BuildModeController park, CreatureWorld world, CreatureDefinition fish)
    {
        var oldSettings=InputSystem.settings;
        var settings=Object.Instantiate(oldSettings);
        settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings=settings;
        var keyboard=InputSystem.AddDevice<Keyboard>();
        var mouse=InputSystem.AddDevice<Mouse>();
        var inputUpdate=typeof(InputSystem).GetMethod("Update", BindingFlags.Static|BindingFlags.NonPublic,
            null,new[]{typeof(InputUpdateType)},null);
        void Input(bool rotate, bool click)
        {
            InputSystem.QueueStateEvent(keyboard,rotate ? new KeyboardState(GameInput.GetKey(GameplayAction.RotateBuilding)) : new KeyboardState());
            InputSystem.QueueStateEvent(mouse,new MouseState{buttons=(ushort)(click?1:0),position=new Vector2(-500,-500)});
            inputUpdate.Invoke(null,new object[]{InputUpdateType.Dynamic});
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
        }
        try
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var late=typeof(BuildModeController).GetMethod("LateUpdate",flags);
            var apply=typeof(BuildModeController).GetMethod("ApplyCreature",flags);
            typeof(BuildModeController).GetMethod("SelectCreature",flags).Invoke(park,new object[]{fish});
            for(int i=0;i<4;i++)
            {
                var args=new object[]{mouse,new Vector2Int(16+i*4,20)};
                var mesh=fish.VisualFor(i).GetComponent<SkinnedMeshRenderer>().sharedMesh;
                Input(false,false);
                apply.Invoke(park,args);
                var preview=Field<GameObject>(park,"modelPreview").GetComponentInChildren<SkinnedMeshRenderer>();
                Check(preview.sharedMesh==mesh,"Placement preview "+i);
                Input(false,true);
                apply.Invoke(park,args);
                var agent=world.Agents.Last();
                var skin=agent.GetComponentsInChildren<SkinnedMeshRenderer>().Single();
                Check(agent.VisualVariant==i && skin.sharedMesh==mesh && skin.sharedMesh.blendShapeCount==2
                    && skin.sharedMaterial.GetTexture("_BaseMap")!=null, "School renderer "+i);
                Input(true,false);
                late.Invoke(park,null);
                Check(Field<int>(park,"selectedCreatureVariant")==((i+1)%4),"Cycle model after placement "+i);
            }
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            InputSystem.settings=oldSettings;
            Object.Destroy(settings);
        }
    }

    static IEnumerator Test()
    {
        while (!Object.FindFirstObjectByType<MainMenuPresentation>()) yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions {
            cityPark=true,width=50,depth=50,relief=0,forestDensity=0,featureSize=28,seed=711234,ponds=NaturalPondMode.None });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true) yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();
        park.enabled=false;
        Time.timeScale=0;
        var fish=Resources.Load<CreatureDefinition>("Creatures/FishSchool");
        Check(fish.active && fish.IsDomestic && fish.Aquatic.waterOnly && fish.VisualVariantCount==4, "Fish profile");
        Check(AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(fish)).All(p=>!p.StartsWith("Assets/") ||
            p.StartsWith("Assets/Mythologicum/")), "No external fish dependencies");
        var portraits=new HashSet<Texture2D>();
        for(int i=0;i<4;i++)
        {
            var prefab=fish.VisualFor(i);
            Check(prefab.name=="FishV"+(i+1)+"School" && !prefab.GetComponentInChildren<Collider>(), "Model "+i);
            Check(CreaturePreviewCache.TryGet(fish,out var image,i) && portraits.Add(image.Portrait) && image.Silhouette!=null,
                "Distinct portrait and size image "+i);
            CheckPortrait(image.Portrait,i);
        }
        foreach(string name in new[]{"Enrichment trees","Natural rocks"})
        {
            var root=GameObject.Find(name);
            if(root) foreach(var target in root.GetComponentsInChildren<DemolitionTarget>()) target.Demolish();
        }
        yield return null;
        var world=Field<CreatureWorld>(park,"creatureWorld");
        var building=Field<BuildingConstruction>(park,"buildingConstruction");
        var grid=Field<SquareBuildGrid>(park,"grid");
        var gate=Field<BuildingDefinition[]>(park,"buildingCatalog").Single(b=>b.kind==BuildingKind.ParkEntrance);
        Check(building.TryPlace(grid.SnapEntrance(gate,grid.CellCenter(new Vector2Int(24,0)))), "Place gate");
        var fences=Field<FenceConstruction>(park,"fences");
        for(int i=12;i<32;i++)
            foreach(var edge in new[]{new FenceEdge(new Vector2Int(i,12),true),new FenceEdge(new Vector2Int(i,32),true),
                new FenceEdge(new Vector2Int(12,i),false),new FenceEdge(new Vector2Int(32,i),false)})
                Check(fences.TryPlace(edge,FenceKind.Aquarium),"Aquarium fence");
        typeof(BuildModeController).GetMethod("RefreshSpecialEnclosures",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(park,null);
        DeveloperMode.SetEnabled(true);
        Check(!world.TrySpawnForTesting(fish,new Vector2Int(5,5)), "Reject dry land");
        CheckPlacement(park,world,fish);
        DeveloperMode.SetEnabled(false);
        var feeder=Field<BuildingDefinition[]>(park,"buildingCatalog").Single(b=>b.kind==BuildingKind.FishDispenser);
        Check(building.TryPlace(new BuildingFootprint(feeder,new Vector2Int(20,26),0)), "Place dispenser");
        var record=building.Network.Records.Last();
        int before=record.FeedStock;
        var animated=world.Agents.First(a=>a.Definition==fish).GetComponentInChildren<SkinnedMeshRenderer>();
        world.Tick(.05f);
        var mesh=new Mesh();
        animated.BakeMesh(mesh);
        var original=mesh.vertices;
        world.Tick(.15f);
        animated.BakeMesh(mesh);
        Check(mesh.vertices.Where((v,i)=>Vector3.Distance(v,original[i])>.015f).Any(), "Swim deformation");
        Object.Destroy(mesh);
        for(int i=0;i<(feeder.dispenseInterval+2)*10 && record.FeedStock==before;i++) world.Tick(.1f);
        var actors=world.Agents.Where(a=>a.Definition==fish).ToArray();
        Check(record.FeedStock==before-1 && actors.Length==5 && actors.Last().VisualVariant>=0 && actors.Last().VisualVariant<4,
            "Dispenser releases one school");
        var save=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark()));
        park.ValidateSave(save);
        var expected=actors.Select(a=>a.VisualVariant).ToArray();
        ParkSaveStore.Pending=save;
        SceneTransition.Load("GameScene");
        while(SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()==park ||
              Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true) yield return null;
        var loaded=Object.FindFirstObjectByType<BuildModeController>();
        var schools=Field<CreatureWorld>(loaded,"creatureWorld").Agents.Where(a=>a.Definition.name=="FishSchool").ToArray();
        Check(expected.SequenceEqual(schools.Select(a=>a.VisualVariant)),"Restore all variants");
        Check(Field<ParkBuildingRecord>(schools.Last(),"SourceDispenser")!=null, "Restore feeder ownership");
        Debug.Log("FISH PASS portraits, placement, swimming, feeder and save variants "+string.Join(",",expected));
    }
}
