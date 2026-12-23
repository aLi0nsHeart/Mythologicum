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

[InitializeOnLoad] public static class SecurityTechnologyNativeChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    private const string Running="SecurityTechnologyNativeChecks.running";
    private static IEnumerator steps;private static int checks;private static double began;
    private static string Result=>Path.Combine(Directory.GetCurrentDirectory(),"SecurityTechnologyNativeChecksResults.txt");
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Hidden).Invoke(target,args);
    private static Vector2Int V(int x,int y)=>new Vector2Int(x,y);
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;Debug.Log("SECURITY PASS: "+why);}
    static SecurityTechnologyNativeChecks()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Running,false)){SessionState.SetBool(Running,false);checks=0;began=EditorApplication.timeSinceStartup;steps=Run();}};
        EditorApplication.update+=()=>{if(steps==null||!Application.isPlaying)return;try{if(EditorApplication.timeSinceStartup-began>240)throw new Exception("Timed out");if(steps.MoveNext())return;steps=null;File.WriteAllText(Result,"PASS: "+checks+" security research, hiring, weapons, keeper protection, evacuation, UI and save checks.");EditorApplication.Exit(0);}catch(Exception error){steps=null;Debug.LogException(error);File.WriteAllText(Result,"FAIL after "+checks+": "+error);EditorApplication.Exit(1);}};
    }
    public static void Start()
    {
        if(!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))throw new Exception("Disposable validation project required.");
        PlayerSettings.companyName="MythologicumValidation";PlayerSettings.productName="SecurityTechnologyValidation";
        if(File.Exists(Result))File.Delete(Result);SessionState.SetBool(Running,true);EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");EditorApplication.EnterPlaymode();
    }
    private static void Capture(string name,GameObject root)=>typeof(ExhibitionStyleNativeChecks).GetMethod("Capture",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{name,root,1280,720});
    private static IEnumerator Run()
    {
        while(Object.FindFirstObjectByType<MainMenuPresentation>()==null)yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions{width=50,depth=50,seed=220617,relief=0,forestDensity=0,featureSize=28});
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        var park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;
        foreach(var name in new[]{"Enrichment trees","Natural rocks"})
        {var parent=GameObject.Find(name);if(parent!=null)foreach(var obstacle in parent.GetComponentsInChildren<DemolitionTarget>())obstacle.Demolish();}
        var grid=Field<SquareBuildGrid>(park,"grid");var construction=Field<BuildingConstruction>(park,"buildingConstruction");
        var paths=Field<PathConstruction>(park,"paths");var staff=park.Personnel;var creatures=Field<CreatureWorld>(park,"creatureWorld");
        var visitors=Field<VisitorWorld>(park,"visitorWorld");var progression=park.Progression;
        var tuning=Resources.Load<StaffDefinition>("Staff/DefaultStaff");
        Check(tuning.shotgunner.damage>tuning.mercenaryDamage&&tuning.shotgunner.range<tuning.shootingRange&&tuning.sniper.range>tuning.shootingRange,"Unity imports distinct editable shotgun and sniper tuning");
        foreach(string id in new[]{"shotgunners","watchtowers","bunkers","keeper-deterrent"})
        {
            var technology=progression.Technology(id);var artwork=ResearchPresentationDefinition.Current.Item(id);
            Check(technology!=null&&technology.cost>0&&technology.workSeconds>0&&technology.prerequisites.Length==0,"imported research definition: "+id);
            Check(artwork?.icon!=null&&artwork.categoryId=="staff"&&Loc.Has(technology.name)&&Loc.Has(technology.description),"localized research and icon: "+id);
        }
        Check(progression.Rules.technologies.All(t=>!t.prerequisites.Contains("attractions"))&&progression.Technology("attractions").legacyOnly,"base attraction prerequisite is retired while its save ID remains valid");
        Check(!visitors.SetParkAlarm(true)&&!progression.BuildingUnlocked(BuildingKind.Watchtower)&&!progression.BuildingUnlocked(BuildingKind.Bunker),"research locks alarm and new construction");
        ParkBuildingRecord Place(BuildingKind kind,int x)
        {
            var definition=Field<BuildingDefinition[]>(park,"buildingCatalog").Single(d=>d.kind==kind).Copy();
            definition.width=definition.depth=1;definition.entranceColumn=0;definition.visualPrefab=null;definition.useVisualCatalogFallback=false;
            if(kind==BuildingKind.Bunker)definition.bunkerCapacity=1;
            Check(construction.TryPlace(new BuildingFootprint(definition,V(x,5),0)),"places "+kind);
            return construction.Network.Records.Last();
        }
        var entrance=Place(BuildingKind.ParkEntrance,2);
        for(int x=2;x<=34;x++)Check(paths.TryPlace(V(x,4)),"public escape route "+x);
        var hq=Place(BuildingKind.MercenaryHQ,6);var lab=Place(BuildingKind.ResearchCentre,10);var keeperHome=Place(BuildingKind.ZookeeperHut,14);
        construction.Network.Refresh();
        Check(staff.TryHire(lab)&&staff.TryHire(keeperHome),"hire researcher and keeper");
        float initialFunds=park.Economy.Balance;
        Check(!staff.TryHire(hq,MercenaryType.Shotgunner)&&park.Economy.Balance==initialFunds&&hq.HiredCount==0,"locked specialist cannot charge money or consume capacity");
        var keeper=staff.Staff.Single(w=>w.Role==StaffRole.Zookeeper);
        var chupacabra=Field<CreatureDefinition[]>(park,"creatureCatalog").Single(s=>s.name=="Chupacabra");
        Check(creatures.TrySpawn(chupacabra,V(15,4)),"spawn a predator beside the keeper");var predator=creatures.Agents.Last();
        Check(creatures.CanSee(predator,keeper.Actor,100),"keeper is huntable before deterrent research");
        foreach(string id in new[]{"shotgunners","watchtowers","bunkers","keeper-deterrent"})
        {Check(progression.StartResearch(lab,id),"start real project: "+id);progression.AdvanceResearch(lab,10000);Check(progression.Completed(id),"finish real project: "+id);}
        staff.Tick(.01f);
        Check(keeper.Actor.PredatorDeterrent&&!creatures.CanSee(predator,keeper.Actor,100),"research protects an existing keeper from predator acquisition");
        Check(staff.TryHire(keeperHome)&&staff.Staff.Where(w=>w.Role==StaffRole.Zookeeper).All(w=>w.Actor.PredatorDeterrent),"newly hired keepers inherit deterrent protection immediately");
        var civilian=creatures.SpawnExternal(keeper.Actor.Definition,V(16,4));
        Check(creatures.CanSee(predator,civilian,100),"protection is per employee, not a change to every human profile");creatures.RemoveExternal(civilian);
        Check(staff.TryHire(hq)&&staff.TryHire(hq,MercenaryType.Shotgunner),"headquarters can hire both rifle and shotgun mercenaries");
        var shotgunner=staff.Staff.Single(w=>w.MercenaryType==MercenaryType.Shotgunner);
        Check(shotgunner.Role==StaffRole.Mercenary&&shotgunner.Actor.Definition.damage==tuning.shotgunner.damage,"shotgunner keeps the shared mercenary role with specialist combat stats");
        Check(Mathf.Abs(hq.SalariesPerSecond-hq.Footprint.Definition.staffSalaryPerSecond*(1+tuning.shotgunner.salaryMultiplier))<.001f,"specialist salary is included in the live building ledger");
        var inspection=Field<BuildingInspection>(park,"buildingInspection");inspection.Select(hq);
        var selector=Field<AmenityInspectionRow>(inspection,"mercenaryTypeRow");selector.NextButton.onClick.Invoke();
        Check(selector.ValueText.text==Loc.Text("security.mercenary.Shotgunner"),"headquarters selector controls the next employee type");
        Capture("Security-Headquarters",inspection.PanelRect.gameObject);inspection.Select(null);
        for(int n=0;n<3;n++)Check(staff.TryHire(hq,MercenaryType.Shotgunner),"hire within shared capacity");
        Check(hq.HiredCount==5&&!staff.TryHire(hq),"specialists share the existing five-person limit");
        Check(staff.Fire(hq)&&hq.HiredCount==4,"dismiss specialist without changing other employees");
        var tower=Place(BuildingKind.Watchtower,20);construction.Network.Refresh();for(int n=0;n<12;n++)staff.Tick(.1f);
        var sniper=staff.Staff.Single(w=>w.Home==tower);
        Check(tower.GarrisonInitialized&&sniper.MercenaryType==MercenaryType.Sniper&&sniper.Actor.transform.position.y>tower.Footprint.Center(grid).y+5,"connected watchtower automatically stations its sniper above the ground");
        int garrison=staff.Staff.Count;staff.Tick(.01f);Check(staff.Staff.Count==garrison,"automatic garrison is created only once");
        Check(creatures.TrySpawn(chupacabra,V(22,4)),"spawn watchtower target");var target=creatures.Agents.Last();
        Check(staff.RequestRetire(target),"retirement request accepts a sniper target");
        for(int n=0;n<100&&target.Alive;n++)staff.Tick(.1f);
        Check(!target.Alive&&Field<List<Vector2Int>>(sniper.Actor,"Route").Count==0&&sniper.Actor.transform.position.y>5,"watchtower fights from its elevated post without joining patrol navigation");
        // Remove remaining animals so evacuation checks cannot be affected by live predators.
        foreach(var actor in creatures.Agents.ToArray())if(!Field<bool>(actor,"ExternallyControlled"))creatures.ApplyDamage(actor,100000);
        var bunker=Place(BuildingKind.Bunker,29);construction.Network.Refresh();
        var near=(VisitorAgent)Call(visitors,"RestoreGuestWithType",V(28,4),VisitorType.Children);
        var overflow=(VisitorAgent)Call(visitors,"RestoreGuestWithType",V(30,4),VisitorType.Adventurers);
        Check(near!=null&&overflow!=null&&visitors.SetParkAlarm(true),"researched alarm begins evacuation");
        Check(visitors.TrySpawn()==null,"admissions stop during the alarm");
        for(int n=0;n<150&&visitors.ShelteredVisitors<1;n++)visitors.Tick(.1f);
        Check(visitors.ShelteredVisitors==1&&visitors.BunkerOccupancy(bunker)==1,"bunker capacity reserves one place and shelters the arriving visitor");
        var shelteredBefore=visitors.Visitors.Single(v=>v.SafetyShelter!=null);
        Check(shelteredBefore.Actor.SafetySheltered&&!shelteredBefore.Actor.gameObject.activeSelf&&visitors.Visitors.Count(v=>v.SafetyShelter==null)==1,"sheltered visitors are hidden from predators; overflow guests use another escape destination");
        var management=Field<ParkManagementPresentation>(park,"parkManagement");management.OpenSafety();
        Check(management.AlarmButton.interactable&&management.AlarmButton.GetComponentInChildren<Text>().text==Loc.Text("security.ui.all_clear"),"Park Management exposes the active alarm and all-clear action");
        Check(Field<Text>(management,"safetyPopulation").text.Contains("\n")&&!Field<Text>(management,"safetyPopulation").text.Contains("\\n"),"shelter report renders separate localized metric lines");
        Capture("Security-Park-Safety",management.View.gameObject);management.Close();
        var snapshot=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark()));park.ValidateSave(snapshot);
        Check(snapshot.parkAlarmActive&&snapshot.visitors.Any(v=>v.hasSafetyShelter)&&snapshot.staff.Any(w=>w.mercenaryType==MercenaryType.Shotgunner),"real JSON park save includes alarm, occupied bunker and mercenary types");
        var previousPark=park;ParkSaveStore.Pending=snapshot;SceneTransition.Load("GameScene");
        while(SceneTransition.IsLoading||Object.FindFirstObjectByType<BuildModeController>()==previousPark||Object.FindFirstObjectByType<BuildModeController>()?.IsReady!=true)yield return null;
        park=Object.FindFirstObjectByType<BuildModeController>();park.enabled=false;Time.timeScale=0;
        staff=park.Personnel;visitors=Field<VisitorWorld>(park,"visitorWorld");
        Check(visitors.AlarmActive&&visitors.ShelteredVisitors==1&&staff.Staff.Any(w=>w.MercenaryType==MercenaryType.Shotgunner),"real park restore resumes evacuation and specialist employment");
        staff.Tick(.01f);Check(staff.Staff.Count(w=>w.Home.Footprint.Definition.kind==BuildingKind.Watchtower)==1,"restoring a garrison does not duplicate its guard");
        var sheltered=visitors.Visitors.Single(v=>v.SafetyShelter!=null);
        Check(visitors.SetParkAlarm(false)&&!sheltered.Actor.SafetySheltered&&sheltered.Actor.gameObject.activeSelf,"all-clear releases living visitors at their bunker entrance");
        var savedLegacy=JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(snapshot));savedLegacy.parkAlarmActive=false;
        foreach(var guest in savedLegacy.visitors)guest.hasSafetyShelter=false;
        foreach(var employee in savedLegacy.staff)employee.mercenaryType=MercenaryType.Rifleman;
        park.ValidateSave(savedLegacy);Check(true,"legacy default staff types and no-alarm saves remain valid");
        construction=Field<BuildingConstruction>(park,"buildingConstruction");paths=Field<PathConstruction>(park,"paths");
        bunker=construction.Network.Records.Single(b=>b.Footprint.Definition.kind==BuildingKind.Bunker);
        Check(visitors.SetParkAlarm(true),"alarm can be activated again after an all-clear");
        for(int n=0;n<20&&visitors.ShelteredVisitors<1;n++)visitors.Tick(.1f);
        Check(visitors.ShelteredVisitors>=1,"nearby released guests can use the bunker again");
        Check(paths.TryRemove(bunker.Footprint.AccessCell),"disconnect the occupied bunker");
        visitors.Tick(.1f);
        Check(visitors.ShelteredVisitors>=1,"a disconnected bunker keeps existing occupants sheltered while refusing new arrivals");
        Check(paths.TryPlace(bunker.Footprint.AccessCell),"restore the bunker path");
        Check((bool)Call(construction,"TryRemove",bunker),"an occupied bunker can be demolished safely");
        visitors.Tick(.1f);
        Check(visitors.ShelteredVisitors==0&&visitors.Visitors.All(v=>!v.Actor.SafetySheltered),"demolition releases occupants for evacuation instead of leaving invisible visitors");
        var stranded=visitors.Visitors.FirstOrDefault();
        if(stranded!=null)
        {
            for(int x=2;x<=34;x++)paths.TryRemove(V(x,4));
            visitors.Tick(1.1f);
            Check(stranded.Activity==VisitorActivity.Stranded&&!stranded.Actor.SafetySheltered,"disconnected exits strand guests visibly instead of teleporting them to safety");
        }
        yield return null;
    }
}
