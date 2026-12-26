using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

public static class ParkUxRefinementChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    private static T Field<T>(object target,string name)=>(T)target.GetType().GetField(name,Hidden).GetValue(target);
    private static void Set(object target,string name,object value)=>target.GetType().GetField(name,Hidden).SetValue(target,value);
    private static object Call(object target,string name,params object[] args)=>target.GetType().GetMethod(name,Hidden).Invoke(target,args);
    private static readonly MethodInfo UpdateInput=typeof(InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(InputUpdateType)},null);
    private static void Click(Mouse mouse,Action action)
    {
        foreach(ushort buttons in new ushort[]{0,1})
        {InputSystem.QueueStateEvent(mouse,new MouseState{position=new Vector2(-2000,-2000),buttons=buttons});UpdateInput.Invoke(null,new object[]{InputUpdateType.Dynamic});mouse.MakeCurrent();}
        if(!mouse.leftButton.wasPressedThisFrame)throw new Exception("Validation mouse did not receive a press edge");
        action();InputSystem.QueueStateEvent(mouse,new MouseState());UpdateInput.Invoke(null,new object[]{InputUpdateType.Dynamic});
    }
    private static void Tool(BuildModeController park,string name)=>Call(park,"SelectTool",Enum.Parse(park.GetType().GetNestedType("Tool",BindingFlags.NonPublic),name));
    private static void Capture(string name)
    {typeof(ExhibitionStyleNativeChecks).GetMethod("Capture",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{name,SceneTransition.GameplayCanvas.gameObject,1280,720});}
    public static IEnumerator Run(BuildModeController park,ParkBuildingRecord lab,ParkBuildingRecord centre,Action<bool,string> check)
    {
        var oldInput=InputSystem.settings;var input=UnityEngine.Object.Instantiate(oldInput);input.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        input.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;InputSystem.settings=input;
        var grid=Field<SquareBuildGrid>(park,"grid");var economy=Field<ParkEconomy>(park,"economy");var mouse=InputSystem.AddDevice<Mouse>("Park UX validation mouse");
        check(PathTypeDefinition.Current.For(PathKind.Basic).cost==1&&new[]{PathKind.Ornamental,PathKind.StaffOnly,PathKind.Scenic}.All(k=>PathTypeDefinition.Current.For(k).cost==2),"Unity imports the one-dollar basic and two-dollar advanced paving costs");
        check(FenceBalanceDefinition.Current.rules.wooden.constructionCost==1&&FenceBalanceDefinition.Current.rules.spiked.constructionCost==2,"Unity imports the corresponding fence costs");
        float money=economy.Balance;Tool(park,"Path");Set(park,"selectedPathKind",PathKind.Basic);
        Click(mouse,()=>Call(park,"ApplyPathRoute",mouse,new Vector2Int(35,40)));Click(mouse,()=>Call(park,"ApplyPathRoute",mouse,new Vector2Int(38,40)));
        check(economy.Balance==money-4&&grid.ContentAt(new Vector2Int(38,40))==BuildCellContent.Path,"real path placement charges all four newly placed tiles; before="+money+" after="+economy.Balance+" cell="+grid.ContentAt(new Vector2Int(38,40))+" status="+Field<Text>(park,"status").text+" tool="+Field<object>(park,"tool"));
        float paid=economy.Balance;
        Click(mouse,()=>Call(park,"ApplyPathRoute",mouse,new Vector2Int(35,40)));Click(mouse,()=>Call(park,"ApplyPathRoute",mouse,new Vector2Int(38,40)));
        check(economy.Balance==paid,"repeating an unchanged path route does not charge again");
        Set(park,"selectedPathKind",PathKind.Ornamental);
        Click(mouse,()=>Call(park,"ApplyPathRoute",mouse,new Vector2Int(35,40)));Click(mouse,()=>Call(park,"ApplyPathRoute",mouse,new Vector2Int(38,40)));
        check(economy.Balance==paid-8&&grid.PathKindAt(new Vector2Int(36,40))==PathKind.Ornamental,"advanced repaving charges two dollars per changed tile");
        check(park.UndoLastConstruction()&&economy.Balance==paid&&grid.PathKindAt(new Vector2Int(36,40))==PathKind.Basic,"undo refunds repaving and restores its previous path type");
        Tool(park,"Fence");Set(park,"selectedFenceKind",FenceKind.Wooden);var a=new FenceEdge(new Vector2Int(35,43),true);var b=new FenceEdge(new Vector2Int(38,43),true);
        money=economy.Balance;Click(mouse,()=>Call(park,"ApplyFenceRoute",mouse,park.Barriers.Center(a)));Click(mouse,()=>Call(park,"ApplyFenceRoute",mouse,park.Barriers.Center(b)));
        check(economy.Balance==money-4&&park.Barriers.HasFence(b),"real fence route placement charges one dollar per new segment");
        Click(mouse,()=>Call(park,"ApplyFenceRoute",mouse,park.Barriers.Center(a)));Click(mouse,()=>Call(park,"ApplyFenceRoute",mouse,park.Barriers.Center(b)));
        check(economy.Balance==money-4,"unchanged fence segments are free to retain");
        check(park.UndoLastConstruction()&&economy.Balance==money&&!park.Barriers.HasFence(b),"undo refunds the fence purchase");
        Tool(park,"Path");money=economy.Balance;economy.TrySpend(money-1,ParkTransactionCategory.Construction);
        Click(mouse,()=>Call(park,"ApplyPathRoute",mouse,new Vector2Int(35,46)));Click(mouse,()=>Call(park,"ApplyPathRoute",mouse,new Vector2Int(38,46)));
        check(economy.Balance==1&&grid.ContentAt(new Vector2Int(35,46))==BuildCellContent.Empty,"insufficient money rejects the whole route before placing anything");economy.Earn(money-1);Tool(park,"None");
        var palette=Field<ConstructionPalette>(park,"palette");palette.Refresh(true);
        foreach(var category in new[]{ConstructionCategory.Buildings,ConstructionCategory.Enclosures,ConstructionCategory.Creatures})
        {
            if(category==ConstructionCategory.Creatures&&!DeveloperMode.Enabled)DeveloperMode.Toggle();
            palette.Toggle(category);Canvas.ForceUpdateCanvases();palette.Refresh(true);
            var group=Field<Dictionary<ConstructionCategory,GameObject>>(palette,"groups")[category];
            check(group.transform.localScale==Vector3.one&&group.GetComponentsInChildren<Button>().All(button=>button.transform.localScale==Vector3.one),"HUD retains full-size "+category+" tiles");
        }
        if(DeveloperMode.Enabled)DeveloperMode.Toggle();palette.Close();
        Tool(park,"Highwalk");Call(park,"ApplyHighwalk",mouse,park.Barriers.Center(new FenceEdge(new Vector2Int(20,12),false)));
        check(Field<GameObject[]>(park,"highwalkAttachments").Any(item=>item!=null&&item.activeSelf),"hovering a fence before the first highwalk click shows its attachment preview");Tool(park,"None");
        var inspection=Field<BuildingInspection>(park,"buildingInspection");inspection.Select(lab);inspection.ChooseStudyButton.onClick.Invoke();
        check(inspection.StudyPickerRoot.activeInHierarchy&&!inspection.PreviousSpeciesButton.gameObject.activeSelf,"research species opens a picker instead of cycling arrows");
        yield return null;Capture("UX-Study-Picker");inspection.StudySearch.text=Resources.LoadAll<CreatureDefinition>("Creatures").Single(c=>c.name=="Goat").DisplayName;
        check(inspection.StudyPickerButtons.Count(button=>button.gameObject.activeSelf)==1,"species search narrows the available study choices");
        inspection.StudyPickerButtons.First(button=>button.gameObject.activeSelf).onClick.Invoke();
        check(!inspection.StudyPickerRoot.activeSelf&&park.Personnel.ResearchTarget(lab).name=="Goat","clicking a result sets the study target immediately");
        inspection.Select(centre);yield return null;Capture("UX-Captured-Creatures");
        check(inspection.HoldingRows.Count>0&&inspection.HoldingRows.All(row=>row.NameText.transform.parent.GetComponent<ExhibitionSurface>()!=null),"captured stock uses the shared exhibition cards");inspection.Select(null);
        var management=Field<ProgressionPresentation>(park,"management");management.OpenExpeditions(centre);
        Call(management,"SelectRegion",park.Progression.Region("east-asia"));var region=management.RegionDetails;
        check(region.Heading.alignment==TextAnchor.MiddleCenter&&((RectTransform)region.Previous.transform).rect.height>((RectTransform)region.Previous.transform).rect.width,"map roster has a centered title and tall narrow paging arrows");
        yield return null;Capture("UX-Map-Roster");var id=region.SpeciesIds[region.Page*region.PageSize];region.CreatureLinks[0].onClick.Invoke();
        var encyclopedia=Field<EncyclopediaPresentation>(park,"encyclopedia");
        check(encyclopedia.IsOpen&&encyclopedia.SelectedSpecies.name==id&&!management.IsOpen,"map creature icon opens the correct encyclopedia page and closes the map");encyclopedia.Close();
        var project=park.Progression.Rules.technologies.First(t=>!t.legacyOnly&&!park.Progression.Completed(t.id)&&t.expeditionCapacityBonus==0&&t.prerequisites.All(park.Progression.Completed));
        check(park.Progression.StartResearch(lab,project.id),"start a real project for the progress-card layout");management.OpenResearch(lab);
        var research=Field<TechnologyResearchPresentation>(management,"researchUI");research.Refresh();
        check(research.CurrentProjectText.alignment==TextAnchor.MiddleCenter&&!Field<Text>(research,"projectStateText").gameObject.activeSelf&&research.CurrentProjectText.rectTransform.rect.height>=70,"current project fills the centered research area without a redundant state label");
        yield return null;Capture("UX-Research-Progress");management.Close();park.Progression.AdvanceResearch(lab,10000);
        InputSystem.RemoveDevice(mouse);InputSystem.settings=oldInput;UnityEngine.Object.Destroy(input);
    }
}
