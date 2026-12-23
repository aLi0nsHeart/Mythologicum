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
using Object=UnityEngine.Object;
[InitializeOnLoad] public static class ResearchTunnelNativeChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    private static IEnumerator steps;private static double began;private static int checks;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"ResearchTunnelResults.txt");
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static void Check(bool yes,string why){if(!yes)throw new Exception(why);checks++;Debug.Log("TUNNEL RESEARCH PASS: "+why);}
    static ResearchTunnelNativeChecks()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("ResearchTunnel.running",false)){SessionState.SetBool("ResearchTunnel.running",false);checks=0;began=EditorApplication.timeSinceStartup;steps=Run();}};
        EditorApplication.update+=()=>{if(steps==null||!Application.isPlaying)return;try{if(EditorApplication.timeSinceStartup-began>300||SceneTransition.HasFailed)throw new Exception("Loading failed/timed out");if(steps.MoveNext())return;steps=null;File.WriteAllText(Result,"PASS: "+checks+" imported research flag, tunnel visibility, prerequisite, purchase, unlock and save checks.");EditorApplication.Exit(0);}catch(Exception error){steps=null;Debug.LogException(error);File.WriteAllText(Result,"FAIL after "+checks+": "+error);EditorApplication.Exit(1);}};
    }
    public static void Start()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable project required");
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="ResearchTunnelValidation";
        File.WriteAllText(Result,"");SessionState.SetBool("ResearchTunnel.running",true);EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static void Select(TechnologyResearchPresentation ui,string id)
    {
        string category=ui.Catalog.CategoryFor(id).id;
        ui.CategoryButtons.Single(button=>button.name=="Research category "+category).onClick.Invoke();
        while(ui.ItemPage>0)ui.PreviousItemsButton.onClick.Invoke();
        while(!ui.ItemButtons.Any(item=>item.Key.id==id)&&ui.NextItemsButton.interactable)ui.NextItemsButton.onClick.Invoke();
        var tile=ui.ItemButtons.Single(item=>item.Key.id==id);
        Check(tile.Value.gameObject.activeInHierarchy,"the real research tile is visible: "+id);tile.Value.onClick.Invoke();Canvas.ForceUpdateCanvases();
        Check(ui.SelectedTechnologyId==id&&ui.SelectionTitleText.text==tile.Key.DisplayName,"click selects the research name and description: "+id);
    }
    private static IEnumerator Run()
    {
        var imported=Resources.Load<ProgressionDefinition>("Progression/DefaultProgression");var defaults=new ProgressionRules();
        foreach(var technology in imported.rules.technologies) {
            var expected=defaults.technologies.Single(item=>item.id==technology.id);
            Check(technology.legacyOnly==expected.legacyOnly&&technology.unlockShotgunners==expected.unlockShotgunners
                &&technology.unlockParkAlarm==expected.unlockParkAlarm&&technology.keeperPredatorDeterrent==expected.keeperPredatorDeterrent
                &&technology.expeditionCapacityBonus==expected.expeditionCapacityBonus&&technology.keepersCanSwim==expected.keepersCanSwim,
                "Unity imports flags for the technology ID rather than inheriting another default array slot: "+technology.id);
        }
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=220617,relief=0,forestDensity=0,featureSize=28,cityPark=false,ponds=NaturalPondMode.None});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;park.GetComponent<IsometricCameraController>().enabled=false;
        var progression=park.Progression;var presentation=Field<ProgressionPresentation>(park,"management");var ui=Field<TechnologyResearchPresentation>(presentation,"researchUI");ui.Open();
        var tunnel=progression.Technology("underwater-tunnels");
        Check(tunnel!=null&&!tunnel.legacyOnly&&tunnel.cost==550&&tunnel.workSeconds==60&&tunnel.prerequisites.SequenceEqual(new[]{"underwater-gallery"}),"the imported tunnel retains its original price, effort and prerequisite, and is not retired");
        Select(ui,"underwater-tunnels");
        Check(ui.SelectedCategoryId=="attractions"&&ui.ItemPageCount==1&&ui.Catalog.IconFor(tunnel.id)!=null,"the tunnel appears on the first Attractions page with its existing icon");
        Check(!ui.StartButton.interactable&&ui.Root.GetComponentsInChildren<ScrollRect>(true).Length==0,"it can be inspected before unlocking and requires no scrolling");
        var seen=new System.Collections.Generic.HashSet<string>();
        foreach(string category in ui.CategoryIds.ToArray()) {
            ui.CategoryButtons.Single(button=>button.name=="Research category "+category).onClick.Invoke();
            do {foreach(var item in ui.ItemButtons)seen.Add(item.Key.id);if(!ui.NextItemsButton.interactable)break;ui.NextItemsButton.onClick.Invoke();}while(true);
        }
        Check(seen.SetEquals(progression.Rules.technologies.Where(item=>!item.legacyOnly).Select(item=>item.id)),"every active technology is reachable in the real menu");
        var buildings=Field<BuildingConstruction>(park,"buildingConstruction");var paths=Field<PathConstruction>(park,"paths");
        var catalog=Field<BuildingDefinition[]>(park,"buildingCatalog");
        ParkBuildingRecord Place(BuildingKind kind,int x) {
            var item=catalog.Single(value=>value.kind==kind).Copy();item.width=item.depth=1;item.entranceColumn=0;
            var record=buildings.Network.TryPlace(new BuildingFootprint(item,new Vector2Int(x,4),0));Check(record!=null,"place real research fixture workplace: "+kind);return record;
        }
        Place(BuildingKind.ParkEntrance,4);var home=Place(BuildingKind.ResearchCentre,20);
        for(int x=4;x<=20;x++)Check(paths.TryPlace(new Vector2Int(x,3)),"connect research access "+x);
        buildings.Network.Refresh();Check(park.Personnel.TryHire(home),"hire a researcher");ui.Open(home);Select(ui,tunnel.id);
        Check(!ui.StartButton.interactable,"the tunnel remains locked before Underwater Gallery is researched");
        foreach(string id in new[]{"aquariums","underwater-gallery","underwater-tunnels"}) {
            Select(ui,id);Check(ui.StartButton.interactable,"the next project becomes researchable: "+id);
            float balance=park.Economy.Balance;ui.StartButton.onClick.Invoke();var project=progression.ActiveProject(home);
            Check(project!=null&&project.Definition.id==id&&Mathf.Approximately(park.Economy.Balance,balance-project.Definition.cost),"the real button buys exactly the selected project: "+id);
            progression.AdvanceResearch(home,project.Definition.workSeconds);ui.Refresh();Check(progression.Completed(id),"actual research completion unlocks: "+id);
        }
        var palette=Field<ConstructionPalette>(park,"palette");palette.Refresh(true);
        Check(Field<Button>(palette,"tunnelChoice").interactable,"completing the project enables underwater tunnel placement");
        var saved=park.CapturePark();park.ValidateSave(saved);
        Check(saved.progression.technologies.Contains("underwater-tunnels"),"the tunnel unlock retains its existing save ID");
    }
}
