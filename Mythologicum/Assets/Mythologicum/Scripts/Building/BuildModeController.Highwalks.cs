using UnityEngine;
using UnityEngine.InputSystem;
namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        private FenceEdge? highwalkStart;
        private FenceEdge? highwalkPlanStart,highwalkPlanEnd;
        private int highwalkGridRevision=-1,highwalkFenceRevision=-1;
        private SavedHighwalk highwalkPlan;
        private void ApplyHighwalk(Mouse mouse,Vector3 point)
        {
            if(!Progression.Completed("highwalks")){SelectTool(Tool.None);return;}
            var edge=AquariumPointedEdge(mouse,point);
            bool available=grid.Highwalks.TryBank(edge,out _,out _)&&!grid.Highwalks.Uses(edge)&&!grid.Tunnels.Uses(edge)&&FenceAttachedBuildingAt(edge)==null;
            status.text=Loc.Text(highwalkStart.HasValue?"paths.highwalk.end":"paths.highwalk.start");
            if(!highwalkStart.HasValue)
            {if(available&&mouse.leftButton.wasPressedThisFrame)highwalkStart=edge;if(!available)status.text=Loc.Text("paths.highwalk.invalid");return;}
            if(!System.Nullable.Equals(highwalkPlanStart,highwalkStart)||!highwalkPlanEnd.HasValue||!highwalkPlanEnd.Value.Equals(edge)
                ||highwalkGridRevision!=grid.Revision||highwalkFenceRevision!=fences.Layout.Revision)
            {
                highwalkPlanStart=highwalkStart;highwalkPlanEnd=edge;
                highwalkGridRevision=grid.Revision;highwalkFenceRevision=fences.Layout.Revision;
                highwalkPlan=available?grid.Highwalks.Plan(highwalkStart.Value,edge):null;
            }
            var plan=available?highwalkPlan:null;HideRoutePreviews();
            if(plan==null){status.text=Loc.Text("paths.highwalk.invalid");return;}
            previewMaterial.color=ValidPreviewColor;
            foreach(var cell in plan.cells)ShowRoutePreview(new Vector3(grid.CellCenter(cell).x,plan.level,grid.CellCenter(cell).z),Quaternion.identity,parent=>
            {var deck=GameObject.CreatePrimitive(PrimitiveType.Cube);deck.transform.SetParent(parent,false);deck.transform.localScale=new Vector3(grid.CellSize,.15f,grid.CellSize);deck.GetComponent<Collider>().enabled=false;});
            float cost=plan.cells.Count*HighwalkDefinition.Current.costPerTile;status.text+=Loc.Format("park.build_mode_controller.cost",cost);
            if(mouse.leftButton.wasPressedThisFrame)TryPlaceConstruction(()=>paths.TryPlaceHighwalk(plan),"paths.highwalk.place",cost);
        }
    }
    public sealed partial class ConstructionPalette
    {
        private UnityEngine.UI.Button highwalkChoice;
        public void ConfigureHighwalk(System.Action choose)
        {highwalkChoice=MakeButton(buttonTemplate,groups[ConstructionCategory.Paths].transform,"paths.highwalk",Vector2.zero,()=>{Close();choose();},true,stableName:"Highwalk");}
    }
}
