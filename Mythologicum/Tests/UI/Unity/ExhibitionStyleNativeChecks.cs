using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object=UnityEngine.Object;

/// <summary>Exercises the shared style through real front-end and park windows in a disposable project.</summary>
[InitializeOnLoad]
public static class ExhibitionStyleNativeChecks
{
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static IEnumerator steps;
    static int checks;
    static double began;
    static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"ExhibitionStyleResults.txt");
    static T Field<T>(object owner,string name)=>(T)owner.GetType().GetField(name,Hidden).GetValue(owner);
    static void Check(bool yes,string message){if(!yes)throw new Exception(message);checks++;Debug.Log("STYLE PASS: "+message);}
    static ExhibitionStyleNativeChecks()
    {
        EditorApplication.playModeStateChanged+=state=>{
            if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("ExhibitionStyle.running",false))return;
            SessionState.SetBool("ExhibitionStyle.running",false);steps=Run();began=EditorApplication.timeSinceStartup;
        };
        EditorApplication.update+=()=>{
            if(steps==null||!Application.isPlaying)return;
            try{
                if(SceneTransition.HasFailed||EditorApplication.timeSinceStartup-began>300)throw new Exception("Style checks timed out");
                EditorApplication.QueuePlayerLoopUpdate();if(steps.MoveNext())return;
                steps=null;File.WriteAllText(Result,"PASS: "+checks+" shared style, navigation, pointer, selection and layout checks.");EditorApplication.Exit(0);
            }catch(Exception error){steps=null;Debug.LogException(error);File.WriteAllText(Result,"FAIL after "+checks+": "+error);EditorApplication.Exit(1);}
        };
    }
    public static void StartOptions(){SessionState.SetBool("ExhibitionStyle.optionsOnly",true);Start();}
    public static void Start()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable checkout required");
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="ExhibitionStyleValidation";
        if(File.Exists(Result))File.Delete(Result);SessionState.SetBool("ExhibitionStyle.running",true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    static void Click(Button button){Check(button!=null&&button.isActiveAndEnabled&&button.IsInteractable(),"action available: "+button?.name);button.onClick.Invoke();}
    static void Inspect(GameObject root,string name)
    {
        UIThemeApplicator.ApplyAll(root.GetComponentInParent<Canvas>());Canvas.ForceUpdateCanvases();
        foreach(var button in root.GetComponentsInChildren<Button>(true)){
            if(button.name=="Scroll up"||button.name=="Scroll down"||button.GetComponentInParent<Scrollbar>()!=null||button.GetComponentInChildren<ExpeditionPinGraphic>()!=null)continue;
            var skin=button.GetComponent<ExhibitionButtonSkin>();
            bool goldMenu=button.GetComponentInParent<MainMenuPresentation>()!=null||button.GetComponentInParent<PauseMenuPresentation>()!=null;
            if(goldMenu)Check(skin==null&&button.targetGraphic is Text,name+" preserves the designer's original gold lettering: "+button.name);
            else Check(skin!=null&&skin.Surface.Burgundy&&skin.Definition==ExhibitionSkinDefinition.Current,name+" uses the common burgundy action: "+button.name);
            if(!goldMenu)Check(button.transition==Selectable.Transition.None,name+" has one owner for button state: "+button.name);
            foreach(var text in button.GetComponentsInChildren<Text>(true))Check(text.font!=null,name+" retains its font: "+text.name);
            if(!button.isActiveAndEnabled||!button.IsInteractable())continue;
            var rect=(RectTransform)button.transform;var pointer=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center))};
            if(pointer.position.x<0||pointer.position.x>Screen.width||pointer.position.y<0||pointer.position.y>Screen.height)continue;
            if(button.GetComponentsInParent<RectMask2D>().Any(mask=>!RectTransformUtility.RectangleContainsScreenPoint((RectTransform)mask.transform,pointer.position,null)))continue;
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);
            var hit=hits.FirstOrDefault(value=>value.module is GraphicRaycaster);
            Check(hit.gameObject!=null&&hit.gameObject.GetComponentInParent<Button>()==button,name+" keeps its actual pointer target: "+button.name);
        }
        foreach(var surface in root.GetComponentsInChildren<ExhibitionSurface>(true))
            Check(surface.Pattern.texture!=null&&surface.Pattern.uvRect.width>0&&surface.Pattern.uvRect.height>0,name+" has valid aspect-safe artwork: "+surface.name);
    }
    static void Capture(string name,GameObject root,int width=1280,int height=720)
    {
        typeof(LiveGameBackdrop).GetMethod("BeginSnapshot",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
        var canvas=root.GetComponentInParent<Canvas>().rootCanvas;var camera=Object.FindFirstObjectByType<Camera>();
        var oldMode=canvas.renderMode;var oldCamera=canvas.worldCamera;var oldDistance=canvas.planeDistance;var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
        var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.Create();Texture2D pixels=null;
        try{
            camera.targetTexture=target;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();foreach(var layout in canvas.GetComponentsInChildren<UILayoutElement>())layout.RefreshLayout?.Invoke();
            foreach(var options in canvas.GetComponentsInChildren<SettingsPresentation>())options.RefreshLayout();
            foreach(var text in canvas.GetComponentsInChildren<Text>())text.SetAllDirty();Canvas.ForceUpdateCanvases();
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};for(int i=0;i<3;i++)RenderPipeline.SubmitRenderRequest(camera,request);
            RenderTexture.active=target;pixels=new Texture2D(width,height,TextureFormat.RGBA32,false);pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();
            Directory.CreateDirectory("LocalCache/ExhibitionStyle");File.WriteAllBytes("LocalCache/ExhibitionStyle/"+name+".png",pixels.EncodeToPNG());
        }finally{camera.targetTexture=oldTarget;canvas.renderMode=oldMode;canvas.worldCamera=oldCamera;canvas.planeDistance=oldDistance;RenderTexture.active=oldActive;target.Release();Object.DestroyImmediate(target);if(pixels!=null)Object.DestroyImmediate(pixels);Canvas.ForceUpdateCanvases();
            foreach(var options in canvas.GetComponentsInChildren<SettingsPresentation>())options.RefreshLayout();
            typeof(LiveGameBackdrop).GetMethod("EndSnapshot",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
            foreach(var layer in Object.FindObjectsByType<LiveBackdropCanvasLayer>(FindObjectsSortMode.None).Where(layer=>layer.enabled))
                typeof(LiveBackdropCanvasLayer).GetMethod("Refresh",Hidden).Invoke(layer,null);
        }
    }
    static IEnumerator Run()
    {
        bool optionsOnly=SessionState.GetBool("ExhibitionStyle.optionsOnly",false);SessionState.SetBool("ExhibitionStyle.optionsOnly",false);
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Loc.SetLanguage(GameLanguage.ENGLISH);
        var menu=Object.FindFirstObjectByType<MainMenuPresentation>();var canvas=menu.GetComponentInParent<Canvas>();
        float backdropReady=Time.unscaledTime+.6f;while(Time.unscaledTime<backdropReady)yield return null;
        Check(ExhibitionSkinDefinition.Current.dropdownArrow!=null,"shared dropdown icon imports correctly");
        Inspect(menu.LayoutRoot.gameObject,"Main menu");Capture("Main-menu",menu.gameObject);
        Click(menu.MenuButtons.Single(b=>b.name=="New Game"));yield return null;
        Inspect(menu.LayoutRoot.gameObject,"Mode selection");Check(menu.ChoosingMode,"new game keeps its mode selection");
        Click(menu.ModeButtons.Single(b=>b.name=="Back"));yield return null;
        var settings=SettingsPresentation.Open(canvas);yield return null;
        var clone=Object.Instantiate(settings.ApplyButton.gameObject,settings.LayoutRoot);clone.SetActive(false);
        var clonedSkin=clone.GetComponent<ExhibitionButtonSkin>();
        Check(clonedSkin.Definition==ExhibitionSkinDefinition.Current&&clonedSkin.Surface.transform.IsChildOf(clone.transform),"cloned buttons retain their own shared artwork references");
        int clonedSurfaces=clone.GetComponentsInChildren<ExhibitionSurface>(true).Length;
        ExhibitionButtonSkin.Apply(clone.GetComponent<Button>(),ExhibitionSkinDefinition.Current,clone.GetComponentInChildren<Text>(true));
        Check(clone.GetComponentsInChildren<ExhibitionSurface>(true).Length==clonedSurfaces,"adopting a cloned button does not duplicate its artwork");Object.DestroyImmediate(clone);
        Inspect(settings.LayoutRoot.gameObject,"Settings");Capture("Settings",settings.gameObject);
        var dropdown=settings.GetComponentsInChildren<Dropdown>().First();dropdown.Show();yield return null;
        Check(dropdown.GetComponentsInChildren<Toggle>().Length>0,"dropdown options still open");dropdown.Hide();
        if(optionsOnly)
        {
            settings.ScrollTo("Controls section");yield return null;Inspect(settings.LayoutRoot.gameObject,"Settings controls");Capture("Settings-controls",settings.gameObject);
            settings.ScrollTo("Keyboard shortcuts section");yield return null;Inspect(settings.LayoutRoot.gameObject,"Settings shortcuts");Capture("Settings-shortcuts",settings.gameObject);
            settings.SettingsScroll.verticalNormalizedPosition=1;yield return null;Capture("Settings-small",settings.gameObject,800,600);
        }
        settings.ResetDefaults();settings.Cancel();yield return null;
        if(optionsOnly)yield break;
        var setup=NewGameSetup.Open(canvas,options=>{});yield return null;
        Inspect(setup.LayoutRoot.gameObject,"Map setup");Capture("Map-setup",setup.gameObject);setup.Close();yield return null;
        foreach(string id in new[]{ParkSaveStore.NewManualSlotId(),ParkSaveStore.NewManualSlotId()})ParkSaveStore.WriteSlot(new ParkSaveData{version=1,width=50,depth=50,cellSize=2,balance=15000,savedAt=DateTime.UtcNow.ToString("O")},id,id);
        var browser=SaveBrowserPresentation.Open(canvas,true,null,(id,name)=>{});yield return null;
        Inspect(browser.LayoutRoot.gameObject,"Save browser");
        foreach(var slot in browser.SlotButtons){Click(slot);Check(browser.SelectedSlot!=null,"selecting a different save remains selected");}
        browser.ChooseNewSave();browser.NameInput.text="Shared style park";Check(browser.NameInput.text=="Shared style park","name editing remains available");
        Capture("Save-browser",browser.gameObject);
        bool confirmed=false;SaveBrowserPresentation.ConfirmActive("ui.pause.confirm",()=>confirmed=true);yield return null;
        var confirmation=browser.GetComponentInChildren<ConfirmationDialog>();Inspect(confirmation.Window.gameObject,"Confirmation");Capture("Confirmation",confirmation.gameObject);Click(confirmation.CancelButton);
        Check(!confirmed&&!SaveBrowserPresentation.ConfirmationOpen,"cancel keeps save action uncommitted");SaveBrowserPresentation.CloseActive();yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=891144,relief=0,forestDensity=0,featureSize=28});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.GetComponent<IsometricCameraController>().enabled=false;Time.timeScale=0;
        var hud=park.GetComponentInChildren<GameHudPresentation>();if(hud==null)hud=Object.FindFirstObjectByType<GameHudPresentation>();
        Click(hud.ManagementButton);yield return null;
        var management=Field<ParkManagementPresentation>(park,"parkManagement");Inspect(management.View.gameObject,"Park management");Capture("Park-management",management.View.gameObject);park.CloseManagementWindow();
        Click(hud.EncyclopediaButton);yield return null;
        var handbook=Field<EncyclopediaPresentation>(park,"encyclopedia");Inspect(handbook.View.gameObject,"Encyclopedia");Capture("Encyclopedia",handbook.View.gameObject);park.CloseManagementWindow();
        Click(hud.ResearchButton);yield return null;
        var progression=Field<ProgressionPresentation>(park,"management");var research=Field<TechnologyResearchPresentation>(progression,"researchUI");
        Inspect(research.Root,"Research");Capture("Research",research.Root);
        Check(research.Root.GetComponentsInChildren<ScrollRect>(true).Length==0,"research retains its scroll-free layout");
        foreach(var button in research.Root.GetComponentsInChildren<ArtDecoPatternButton>().Where(b=>b.name.StartsWith("Research category ")).ToArray()){Click(button);yield return null;Inspect(research.Root,"Research category");}
        park.CloseManagementWindow();Click(hud.ExpeditionsButton);yield return null;
        var map=Object.FindFirstObjectByType<ExpeditionMapPresentation>();Inspect(map.gameObject,"Expeditions");Capture("Expeditions",map.gameObject);park.CloseManagementWindow();
        park.Progression.Inbox.Post("style-check",ParkNoticeKind.ResearchFinished,"Style check","A real unread notice");park.RefreshInterfacePresentation();
        var inbox=Field<NotificationPresentation>(park,"notifications");Click(inbox.LetterButton);yield return null;Inspect(inbox.View.gameObject,"Letters");Capture("Letters",inbox.View.gameObject);park.CloseManagementWindow();
        var buildings=Field<BuildingConstruction>(park,"buildingConstruction");var profile=BuildingCatalogDefinition.Current.CreateRuntimeCatalog().Single(b=>b.kind==BuildingKind.Kiosk).Copy();
        profile.width=profile.depth=1;profile.entranceColumn=0;profile.visualPrefab=null;profile.useVisualCatalogFallback=false;
        var entranceProfile=BuildingCatalogDefinition.Current.CreateRuntimeCatalog().Single(b=>b.kind==BuildingKind.ParkEntrance).Copy();
        entranceProfile.width=entranceProfile.depth=1;entranceProfile.entranceColumn=0;
        Check(buildings.Network.TryPlace(new BuildingFootprint(entranceProfile,new Vector2Int(4,4),0))!=null,"fixture places the mandatory entrance first");
        var kiosk=buildings.Network.TryPlace(new BuildingFootprint(profile,new Vector2Int(12,4),0));Check(kiosk!=null,"real kiosk record supplies the building inspector");
        var inspector=Field<BuildingInspection>(park,"buildingInspection");inspector.Select(kiosk);inspector.SetInspecting(true);yield return null;
        Inspect(inspector.PanelRect.gameObject,"Building inspector");Capture("Building",inspector.PanelRect.gameObject);inspector.SetInspecting(false);
        var creatures=Field<CreatureWorld>(park,"creatureWorld");Check(creatures.TrySpawn(Resources.Load<CreatureDefinition>("Creatures/Goat"),new Vector2Int(34,25)),"real creature can be placed");
        var creature=Field<CreatureInspection>(park,"creatureInspection");creature.Select(creatures.Agents.Last());creature.SetInspecting(true);yield return null;
        Inspect(creature.PanelRect.gameObject,"Creature inspector");Capture("Creature",creature.PanelRect.gameObject);creature.SetInspecting(false);
        Click(hud.PauseButton);yield return null;var pause=Object.FindFirstObjectByType<PauseMenuPresentation>();Inspect(pause.LayoutRoot.gameObject,"Pause");Capture("Pause",pause.gameObject);GameSaveMenu.TogglePause();
        var root=SceneTransition.GameplayCanvas;int surfaces=root.GetComponentsInChildren<ExhibitionSurface>(true).Length;
        for(int i=0;i<20;i++)UIThemeApplicator.ApplyAll(root);
        Check(root.GetComponentsInChildren<ExhibitionSurface>(true).Length==surfaces,"repeated UI maintenance does not duplicate style graphics");
    }
}