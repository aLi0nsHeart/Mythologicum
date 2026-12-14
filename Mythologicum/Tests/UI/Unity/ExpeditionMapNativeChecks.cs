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
using Object=UnityEngine.Object;
[InitializeOnLoad] public static class ExpeditionMapNativeChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    private const string Running="ExpeditionMapNativeChecks.running";
    private static IEnumerator steps;private static int checks;private static double began;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"ExpeditionMapNativeChecksResults.txt");
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;Debug.Log("EXPEDITION MAP PASS: "+why);}
    private static void Click(Button button){Check(button!=null&&button.isActiveAndEnabled&&button.interactable,"available action: "+button?.name);button.onClick.Invoke();Canvas.ForceUpdateCanvases();}
    static ExpeditionMapNativeChecks()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);checks=0;began=EditorApplication.timeSinceStartup;steps=Run();}};
        EditorApplication.update+=()=>{if(steps==null||!Application.isPlaying)return;try{if(EditorApplication.timeSinceStartup-began>240)throw new Exception("Timed out");if(steps.MoveNext())return;steps=null;File.WriteAllText(Result,"PASS: "+checks+" expedition artwork, 23 markers, native controls, multi-team missions, progress, inventory and save checks.");EditorApplication.Exit(0);}catch(Exception error){steps=null;Debug.LogException(error);File.WriteAllText(Result,"FAIL after "+checks+": "+error);EditorApplication.Exit(1);}};
    }
    public static void Start()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable validation project required.");
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="ExpeditionMapValidation";
        if(File.Exists(Result))File.Delete(Result);SessionState.SetBool(Running,true);EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static Rect Bounds(RectTransform rect,RectTransform relative)
    {
        var corners=new Vector3[4];rect.GetWorldCorners(corners);var points=corners.Select(c=>relative.InverseTransformPoint(c)).ToArray();
        return Rect.MinMaxRect(points.Min(c=>c.x),points.Min(c=>c.y),points.Max(c=>c.x),points.Max(c=>c.y));
    }
    private static void Capture(string name,ExpeditionMapPresentation view,int width=1920,int height=1080)
    {
        typeof(ExhibitionStyleNativeChecks).GetMethod("Capture",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{name,view.gameObject,width,height});
        foreach(var button in view.GetComponentsInChildren<Button>())
        {
            var label=button.GetComponentInChildren<Text>();
            if(label!=null&&!label.canvasRenderer.cull)Check(label.rectTransform.rect.width>0&&label.rectTransform.rect.height>0&&label.canvasRenderer.GetMesh().vertexCount>0,"visible caption: "+button.name);
        }
        var heading=Field<Text>(Object.FindFirstObjectByType<BuildModeController>().GetType().GetField("management",Hidden).GetValue(Object.FindFirstObjectByType<BuildModeController>()),"regionHeading");
        Check(heading.canvasRenderer.GetMesh().vertexCount>0,"selected region heading renders visible glyphs");
    }
    private static IEnumerator Run()
    {
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=220617,relief=0,forestDensity=0,featureSize=28});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;park.GetComponent<IsometricCameraController>().enabled=false;Time.timeScale=0;
        var ui=Field<ProgressionPresentation>(park,"management");ui.OpenExpeditions(null);var view=Field<ExpeditionMapPresentation>(ui,"mapView");
        Check(view.Definition==Resources.Load<ExpeditionMapDefinition>("ArtDecoExpeditions")&&view.Definition.font.name=="BebasNeue","Unity imports the editable expedition definition and BebasNeue");
        Check(AssetDatabase.GetAssetPath(view.WorldMap.texture)=="Assets/Mythologicum/UI/World Map/Expedition-WorldMap.png","the supplied world map is the actual displayed texture");
        Check(view.WorldMap.texture.width==1672&&view.WorldMap.texture.height==941,"Unity preserves the non-power-of-two source dimensions");
        Check(view.Definition.stretchMapToFrame&&view.WorldMap.uvRect==new Rect(0,0,1,1),"the complete new map is stretched into the frame without cropping");
        Check(view.MapArea.rect.width==view.Definition.mapRect.width-view.Definition.mapInset*2
            &&view.MapArea.rect.height==view.Definition.mapRect.height-view.Definition.mapInset*2,"map fills both axes up to the inside of the gold border");
        Check(view.GetComponentsInChildren<ScrollRect>(true).Length==0&&view.GetComponentsInChildren<UIFramedPanel>(true).Length==0,"the map has no old frame or scrolling menus");
        Check(view.Definition.anchors.Length==23&&view.Definition.anchors.Select(a=>a.region).OrderBy(a=>a).SequenceEqual(WorldRegionCatalog.RegionIds.OrderBy(a=>a)),"all visual anchors match the existing 23 canonical regions");
        var pins=Field<List<KeyValuePair<ExpeditionRegion,Button>>>(ui,"pins");Check(pins.Count==23,"all 23 regions are present simultaneously");
        var occupied=new List<Rect>();
        foreach(var pin in pins)
        {
            var bounds=Bounds((RectTransform)pin.Value.transform,view.MapArea);
            Check(bounds.xMin>=view.MapArea.rect.xMin-1&&bounds.xMax<=view.MapArea.rect.xMax+1&&bounds.yMin>=view.MapArea.rect.yMin-1&&bounds.yMax<=view.MapArea.rect.yMax+1,"marker remains inside the map: "+pin.Key.id);
            Check(!occupied.Any(r=>r.Overlaps(bounds)),"marker is independently clickable: "+pin.Key.id);occupied.Add(bounds);
            var symbol=pin.Value.transform.Find("Expedition destination icon")?.GetComponent<Image>();
            Check(symbol!=null&&symbol.sprite==view.Definition.markerIcon&&symbol.preserveAspect&&!symbol.raycastTarget,"destination uses the configured flag icon: "+pin.Key.id);
            Check(pin.Value.GetComponentsInChildren<Text>().Length==0,"destination has no visible number: "+pin.Key.id);
            var destination=view.Definition.Position(pin.Key);var rect=(RectTransform)pin.Value.transform;
            var displayed=new Vector2(rect.anchoredPosition.x+rect.rect.width*.5f,-rect.anchoredPosition.y+rect.rect.height);
            var intended=new Vector2(destination.x*view.MapArea.rect.width,(1-destination.y)*view.MapArea.rect.height);
            var dot=pin.Value.transform.Find("Geographic anchor") as RectTransform;
            if((displayed-intended).sqrMagnitude>1)
            {
                Check(dot!=null&&dot.gameObject.activeSelf,"crowded marker retains a precise geographic anchor: "+pin.Key.id);
                var anchor=new Vector2(rect.anchoredPosition.x+dot.anchoredPosition.x+dot.rect.width*.5f,-rect.anchoredPosition.y-dot.anchoredPosition.y+dot.rect.height*.5f);
                Check((anchor-intended).sqrMagnitude<.01f,"connector ends at the exact region position: "+pin.Key.id);
            }
            Click(pin.Value);Check(Field<string>(ui,"selectedRegion")==pin.Key.id,"marker selects exactly "+pin.Key.id);
            if(!park.Progression.RegionHasCreatures(pin.Key.id))Check(!Field<Button>(ui,"buyRegion").interactable&&!Field<Button>(ui,"send").interactable,"future region stays locked: "+pin.Key.id);
        }
        var sourceMap=new Texture2D(2,2);
        sourceMap.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(view.WorldMap.texture)));
        foreach(var pin in pins)
        {
            var point=view.Definition.Position(pin.Key);
            var terrain=sourceMap.GetPixelBilinear(point.x,point.y);
            Check(pin.Key.id=="antarctica"?terrain.grayscale>.45f:terrain.r>terrain.b,"geographic anchor sits on visible land or ice: "+pin.Key.id+"; sample="+terrain);
        }
        Object.Destroy(sourceMap);
        Check(view.MapArea.Find("Antarctica inset")==null,"the obsolete Antarctica inset is removed");
        var antarctica=view.Definition.Position(pins.Single(p=>p.Key.id=="antarctica").Key);
        Check(antarctica.x>.4f&&antarctica.x<.8f&&antarctica.y<.15f,"Antarctica is anchored on the visible southern continent");
        Check(view.CloseButton.GetComponentInChildren<Text>().text==Loc.Text("ui.common.close"),"map uses the shared Close caption instead of an X");
        var closeBounds=Bounds((RectTransform)view.CloseButton.transform,view.Window);
        Check(Mathf.Abs(closeBounds.center.x-view.Window.rect.center.x)<1&&closeBounds.yMax<view.Window.rect.yMin+110,
            "Close is centered in the bottom footer");
        var roster=ui.RegionDetails;
        Check(roster.PageSize==view.Definition.regionRosterColumns*view.Definition.regionRosterRows
            &&roster.Root.rect.height==view.Definition.regionRect.height&&view.Definition.regionRosterRect.height>0,
            "Unity imports the bounded roster geometry and page capacity");
        var stressRegion=pins[0].Key;var originalSpecies=stressRegion.species;
        var stressSpecies=park.Progression.Rules.regions.SelectMany(r=>r.species).Distinct().Take(17).ToArray();
        try
        {
            Check(stressSpecies.Length>roster.PageSize*2,"stress roster spans several pages of real creatures");
            stressRegion.species=stressSpecies;Click(pins[0].Value);ui.Refresh();yield return null;
            Canvas.ForceUpdateCanvases();
            var rosterTitle=roster.Root.Find("Region creature heading").GetComponent<Text>();
            Check(rosterTitle.cachedTextGenerator.vertexCount>0&&roster.CreatureLabels.All(text=>text.cachedTextGenerator.vertexCount>0),"roster heading and creature names render within their imported bounds");
            var resolver=Field<Func<string,string>>(roster,"speciesName");var seen=new List<string>();
            Check(roster.Page==0&&!roster.Previous.interactable&&roster.Next.interactable,"a long roster starts on page one with bounded arrows");
            while(true)
            {
                var visible=roster.CreatureLabels.Where(text=>text.gameObject.activeSelf).ToArray();
                Check(visible.Length<=roster.PageSize&&visible.All(text=>!string.IsNullOrWhiteSpace(text.text)),"each creature page is bounded and populated");
                seen.AddRange(visible.Select(text=>text.text));
                if(!roster.Next.interactable)break;Click(roster.Next);
            }
            Check(seen.SequenceEqual(stressSpecies.Select(resolver)),"all creature names are reachable once without a growing text block");
            Check(!roster.Next.interactable&&roster.Previous.interactable,"last page disables only its forward arrow");
            Click(pins[1].Value);Check(roster.Page==0,"changing region resets the creature page");
            Click(pins[0].Value);Check(roster.Page==0,"returning to a region opens its first creature page");
            Capture("Expedition-Region-Roster",view,1280,720);Capture("Expedition-Region-Roster-Small",view,1000,600);
        }
        finally {stressRegion.species=originalSpecies;ui.Refresh();}
        var missionBriefing=Field<Text>(ui,"missionPreview");
        Check(!missionBriefing.text.Contains("expedition.view.")&&!missionBriefing.text.Contains("{0"),"mission briefing resolves the compact eligible-species count");
        Click(pins.Single(p=>p.Key.id=="north-america").Value);
        Check(!Field<Button>(ui,"buyTeam").interactable&&!Field<Button>(ui,"send").interactable,"purchases and launch require an operating expedition centre");
        foreach(var text in view.GetComponentsInChildren<Text>(true))Check(text.font==view.Definition.font,"configured font: "+text.name);
        yield return null;Capture("Expedition-Overview",view);Capture("Expedition-Overview-1280",view,1280,720);
        var blur=view.GetComponent<ModalGameBackdrop>();blur.Backdrop.GetType().GetMethod("LateUpdate",Hidden).Invoke(blur.Backdrop,null);
        Check(blur.Backdrop!=null&&blur.Backdrop.isActiveAndEnabled&&SceneTransition.GameplayCanvas.renderMode==RenderMode.ScreenSpaceCamera,"the expedition map shares the live scene/HUD blur");
        var trees=GameObject.Find("Enrichment trees");if(trees!=null)foreach(var target in trees.GetComponentsInChildren<DemolitionTarget>())target.Demolish();
        var rocks=GameObject.Find("Natural rocks");if(rocks!=null)foreach(var target in rocks.GetComponentsInChildren<DemolitionTarget>())target.Demolish();
        var construction=Field<BuildingConstruction>(park,"buildingConstruction");var paths=Field<PathConstruction>(park,"paths");
        ParkBuildingRecord Place(BuildingKind kind,int x)
        {
            var definition=Field<BuildingDefinition[]>(park,"buildingCatalog").Single(d=>d.kind==kind).Copy();definition.width=definition.depth=1;definition.entranceColumn=0;definition.visualPrefab=null;definition.useVisualCatalogFallback=false;
            Check(construction.TryPlace(new BuildingFootprint(definition,new Vector2Int(x,4),0)),"places real "+kind);return construction.Network.Records.Last();
        }
        Place(BuildingKind.ParkEntrance,4);var home=Place(BuildingKind.ExpeditionCentre,8);
        for(int x=4;x<=8;x++)Check(paths.TryPlace(new Vector2Int(x,3)),"connects workplace access");construction.Network.Refresh();ui.Refresh();
        float cost=park.Progression.NextTeamCost,balance=park.Economy.Balance;Click(Field<Button>(ui,"buyTeam"));
        Check(park.Progression.Teams==1&&Mathf.Abs(park.Economy.Balance-(balance-cost))<.01f,"team purchase charges actual displayed cost");
        Click(Field<Button>(ui,"buyTeam"));Click(Field<Button>(ui,"buyRegion"));
        Check(park.Progression.HasAccess("north-america")&&!Field<Button>(ui,"buyRegion").interactable,"permit purchase unlocks exactly the selected region once");
        var difficulty=Field<List<KeyValuePair<ExpeditionDifficulty,Button>>>(ui,"difficulties").First(p=>park.Progression.Eligible("north-america",p.Key.id).Count>0);Click(difficulty.Value);
        Click(Field<Button>(ui,"moreTeams"));float launchBalance=park.Economy.Balance;Click(Field<Button>(ui,"send"));
        var mission=park.Progression.ActiveMission("north-america");
        Check(mission!=null&&mission.teams==2&&park.Progression.AvailableTeams==0&&Mathf.Abs(park.Economy.Balance-(launchBalance-2*difficulty.Key.costPerTeam))<.01f,"dispatch reserves both teams and pays the correct cost");
        Check(!Field<Button>(ui,"send").interactable&&!Field<Button>(ui,"moreTeams").interactable&&Field<List<KeyValuePair<ExpeditionDifficulty,Button>>>(ui,"difficulties").All(d=>!d.Value.interactable),"only one expedition can run at this region");
        Check(ui.TeamIcons.Count==2&&ui.TeamIcons.All(i=>i.color.r<.4f),"busy teams are greyed out");
        park.Progression.Tick(mission.duration*.5f);ui.Refresh();Check(Mathf.Abs(ui.MissionProgressFill.fillAmount-.5f)<.01f,"selected mission shows real 50 percent progress");
        yield return null;Capture("Expedition-Active",view);Capture("Expedition-Active-Ultrawide",view,2560,1080);
        Click(pins.Single(p=>p.Key.id=="caribbean").Value);Check(ui.MissionProgressFill.fillAmount==0,"another location has its own mission state");
        Click(pins.Single(p=>p.Key.id=="north-america").Value);Check(Mathf.Abs(ui.MissionProgressFill.fillAmount-.5f)<.01f,"returning to the location restores its progress");
        var save=park.CapturePark();park.ValidateSave(save);Check(save.progression.missions.Count==1,"the real park save retains the running mission");
        int before=park.Progression.Rules.regions.SelectMany(r=>r.species).Distinct().Sum(id=>park.Progression.Stock(id));mission.succeeds=true;park.Progression.Tick(mission.remaining+1);ui.Refresh();
        int after=park.Progression.Rules.regions.SelectMany(r=>r.species).Distinct().Sum(id=>park.Progression.Stock(id));
        Check(after-before==mission.quantity&&park.Progression.AvailableTeams==2&&park.Progression.ActiveMission("north-america")==null,"successful missions return teams and add real specimen inventory");
        ui.Close();typeof(LiveBackdropCanvasLayer).GetMethod("Refresh",Hidden).Invoke(SceneTransition.GameplayCanvas.GetComponent<LiveBackdropCanvasLayer>(),null);yield return null;Check(!blur.Backdrop.isActiveAndEnabled&&SceneTransition.GameplayCanvas.renderMode==RenderMode.ScreenSpaceOverlay,"closing the map restores the normal HUD canvas");
    }
}
