using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object=UnityEngine.Object;
[InitializeOnLoad]public static class UtilityPanelsNativeChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    private const string Running="UtilityPanelsNativeChecks.running";
    private static IEnumerator steps;private static double began;private static int checks;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"UtilityPanelsNativeChecksResults.txt");
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;Debug.Log("UTILITY PANEL PASS: "+why);}
    private static void Click(Button button){Check(button!=null&&button.isActiveAndEnabled&&button.interactable,"available action: "+button?.name);button.onClick.Invoke();Canvas.ForceUpdateCanvases();}
    private static void Capture(string name,GameObject root,int width=1280,int height=720)
    {
        typeof(SteampunkUIIntegrationValidation).GetMethod("Capture",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{name,root,width,height});
        foreach(var text in root.GetComponentsInChildren<Text>())if(text.isActiveAndEnabled&&!text.canvasRenderer.cull&&!string.IsNullOrWhiteSpace(text.text))Check(text.canvasRenderer.GetMesh()!=null&&text.canvasRenderer.GetMesh().vertexCount>0,"visible lettering: "+text.name);
    }
    static UtilityPanelsNativeChecks()
    {
        EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);checks=0;began=EditorApplication.timeSinceStartup;steps=Run();}};
        EditorApplication.update+=()=>{if(steps==null||!Application.isPlaying)return;try{if(EditorApplication.timeSinceStartup-began>240)throw new Exception("Timed out");if(steps.MoveNext())return;steps=null;File.WriteAllText(Result,"PASS: "+checks+" utility artwork, confirmations, fence letters, terrain, autosave and input checks.");EditorApplication.Exit(0);}catch(Exception e){steps=null;Debug.LogException(e);File.WriteAllText(Result,"FAIL after "+checks+": "+e);EditorApplication.Exit(1);}};
    }
    public static void Start()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable project required");
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="UtilityPanelValidation";
        if(File.Exists(Result))File.Delete(Result);SessionState.SetBool(Running,true);EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=218704,relief=0,forestDensity=0,featureSize=28});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;park.GetComponent<IsometricCameraController>().enabled=false;Time.timeScale=0;
        var canvas=SceneTransition.GameplayCanvas;var definition=UtilityPanelDefinition.Current;
        Check(definition!=null&&definition.font.name=="BebasNeue"&&definition.pattern!=null&&definition.headerPattern!=null,"Unity imports the shared utility definition, font and artwork");
        Check(UITheme.Current.bodyFont==definition.font&&UITheme.Current.headingFont==definition.font&&UITheme.Current.titleFont==definition.font,"remaining default typography uses BebasNeue");
        int accepted=0,cancelled=0;ConfirmationDialog dialog=null;
        Action close=()=>{dialog.gameObject.SetActive(false);Object.Destroy(dialog.gameObject);};
        dialog=ConfirmationDialog.Create(canvas.transform,"Confirmation visual fixture","ui.pause.return_confirmation",()=>{accepted++;close();},()=>{cancelled++;close();});
        Check(EventSystem.current.currentSelectedGameObject==dialog.CancelButton.gameObject,"Cancel receives safe default keyboard focus");
        Check(dialog.GetComponentsInChildren<ScrollRect>(true).Length==0&&dialog.GetComponentsInChildren<UIFramedPanel>(true).Length==0,"confirmation has one compact Art Deco frame without legacy frames or scroll fields");
        yield return null;Capture("Utility-Confirmation",dialog.gameObject);Capture("Utility-Confirmation-1920",dialog.gameObject,1920,1080);
        Click(dialog.CancelButton);Check(accepted==0&&cancelled==1,"Cancel dismisses without executing the action");
        yield return null;
        dialog=ConfirmationDialog.Create(canvas.transform,"Confirmation callback fixture","ui.pause.quit_confirmation",()=>{accepted++;close();},()=>{cancelled++;close();});
        var confirm=dialog.ConfirmButton;Click(confirm);confirm.onClick.Invoke();Check(accepted==1&&cancelled==1,"Confirm executes once even when a stale callback is forced again");
        yield return null;
        foreach(var panel in canvas.GetComponentsInChildren<UIFramedPanel>(true))Check(panel.GetComponent<UtilityPanelArt>()!=null,"remaining panel uses shared Art Deco artwork: "+panel.name);
        var terrain=Field<TerrainEditingPresentation>(park,"terrainEditing");terrain.SetActive(true);terrain.SetMode(TerrainBrushMode.Water);
        var terrainRoot=Field<GameObject>(terrain,"root");var previousRadius=terrain.Radius;
        Click(terrainRoot.GetComponentsInChildren<Button>().Single(b=>b.name==Loc.InternalName("park.terrain_editing_presentation.radius_2")));
        Check(terrain.Radius>previousRadius,"the existing terrain-radius control remains functional");
        yield return null;Capture("Utility-Terrain",terrainRoot);terrain.SetActive(false);
        foreach(string name in new[]{"Enrichment trees","Natural rocks"}){var group=GameObject.Find(name);if(group!=null)foreach(var target in group.GetComponentsInChildren<DemolitionTarget>())target.Demolish();}
        var fences=Field<FenceConstruction>(park,"fences");var map=Field<EnclosureMap>(park,"enclosureMap");var enclosure=Field<EnclosurePresentation>(park,"enclosurePresentation");
        for(int i=18;i<23;i++)
        {
            Check(fences.TryPlace(new FenceEdge(new Vector2Int(i,18),true)),"places enclosure south perimeter");
            Check(fences.TryPlace(new FenceEdge(new Vector2Int(i,23),true)),"places enclosure north perimeter");
            Check(fences.TryPlace(new FenceEdge(new Vector2Int(18,i),false)),"places enclosure west perimeter");
            Check(fences.TryPlace(new FenceEdge(new Vector2Int(23,i),false)),"places enclosure east perimeter");
        }
        map.Refresh(_=>false);enclosure.Select(new Vector2Int(20,20));enclosure.Refresh();Check(enclosure.Selected!=null&&enclosure.Selected.IsSecured,"real enclosure provides its inspection panel");
        yield return null;Capture("Utility-Enclosure",enclosure.PanelRect.gameObject);
        Click(enclosure.GroundButton);Check(enclosure.ShowingGround&&enclosure.InformationText.text.Contains(Loc.Enum(HabitatBiome.Grass)),"ground tab retains habitat information");
        park.Progression.Inbox.MarkAllRead();Check(fences.Layout.TryRemove(new FenceEdge(new Vector2Int(18,18),true)),"opening a real fence triggers containment change");
        map.Refresh(_=>false);enclosure.Refresh();
        Check(park.Progression.Inbox.Entries.Any(n=>n.kind==ParkNoticeKind.FenceOpened)&&park.Progression.Inbox.UnreadCount>0,"fence opening still produces an unread letter");
        var enclosureRoot=Field<GameObject>(enclosure,"root");
        Check(!enclosureRoot.GetComponentsInChildren<Text>(true).Any(t=>!t.transform.IsChildOf(enclosure.PanelRect)),"no standalone fence warning is created above the park");
        Check(!GameSaveMenu.IsOpen&&Time.timeScale==0,"a fence warning neither opens a popup nor changes simulation speed");
        enclosure.Select(null);
        Check(park.GetComponent<ParkAutosave>().TrySave(),"real autosave completes in the isolated save directory");
        var status=Field<Text>(park.GetComponent<ParkAutosave>(),"status");UIThemeApplicator.ApplyAll(canvas);Canvas.ForceUpdateCanvases();
        Check(status.font==definition.font&&status.rectTransform.anchorMin.x==.5f,"autosave status uses the new font and stays clear of the HUD docks");
        yield return null;Capture("Utility-Autosave",status.transform.parent.gameObject);
        var autosave=park.GetComponent<ParkAutosave>();
        autosave.GetType().GetField("hideAt",Hidden).SetValue(autosave,0f);
        autosave.GetType().GetMethod("Update",Hidden).Invoke(autosave,null);
        var hint=Field<Image>(status.GetComponent<UIThemeElement>(),"hintBacking");
        Check(!status.gameObject.activeSelf&&hint!=null&&!hint.gameObject.activeSelf,"expired autosave feedback leaves no empty backing behind");
    }
}

