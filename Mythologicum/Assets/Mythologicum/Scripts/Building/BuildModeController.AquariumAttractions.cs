using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        private FenceEdge? tunnelStart;
        private FenceEdge AquariumPointedEdge(Mouse mouse,Vector3 point)
        {
            var edge=fences.Layout.NearestEdge(point);
            if(Physics.Raycast(view.ScreenPointToRay(mouse.position.ReadValue()),out var hit,view.farClipPlane,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))
            {var fence=hit.collider.GetComponentInParent<FenceSegment>();if(fence!=null)edge=fence.Edge;}
            return edge;
        }
        private void ApplyAquariumAttraction(Mouse mouse,Vector3 point)
        {
            var edge=AquariumPointedEdge(mouse,point);BuildingFootprint footprint=default;bool found=false;
            for(int step=0;step<4&&!found;step++)
            {
                int rotation=(buildingRotation+step)%4;if(edge.AlongX!=(rotation%2==0))continue;
                var bank=rotation==0||rotation==3?edge.CellB:edge.CellA;
                var basis=new BuildingFootprint(selectedBuilding,bank,rotation,true);
                for(int column=0;column<selectedBuilding.width;column++)
                {
                    var candidate=new BuildingFootprint(selectedBuilding,bank-basis.AlongFenceDirection*column,rotation,true);
                    if(footprint.Definition==null)footprint=candidate;
                    if(!buildingConstruction.CanPlace(candidate)||creatureWorld.Occupies(candidate))continue;
                    footprint=candidate;found=true;break;
                }
            }
            bool valid=found&&Progression.BuildingUnlocked(selectedBuilding.kind)&&economy.CanAfford(selectedBuilding.constructionCost);
            previewMaterial.color=valid?ValidPreviewColor:new Color(.95f,.15f,.12f);
            if(footprint.Definition!=null&&grid.Habitat.IsWater(footprint.RearAccessCell))
                ShowModelPreview(footprint.Center(grid),Quaternion.Euler(0,-90*footprint.Rotation,0),parent=>buildingConstruction.CreateVisual(parent,selectedBuilding,footprint));
            status.text=Loc.Text("aquarium.attraction.controls")+Loc.Format("park.build_mode_controller.cost",selectedBuilding.constructionCost);
            if(!found)status.text=Loc.Text("aquarium.attraction.invalid");
            if(valid&&mouse.leftButton.wasPressedThisFrame)TryPlaceConstruction(()=>buildingConstruction.TryPlace(footprint),"aquarium.attraction.place",selectedBuilding.constructionCost);
        }
        private void ApplyAquariumTunnel(Mouse mouse,Vector3 point)
        {
            if(!Progression.Completed("underwater-tunnels")){SelectTool(Tool.None);return;}
            var edge=AquariumPointedEdge(mouse,point);
            bool available=grid.Tunnels.TryBank(edge,out _,out _)&&!grid.Tunnels.Uses(edge)&&FenceAttachedBuildingAt(edge)==null;
            status.text=Loc.Text(tunnelStart.HasValue?"aquarium.tunnel.end":"aquarium.tunnel.start");
            if(tunnelStart.HasValue)ShowHighwalkAttachment(tunnelStart.Value,0,true);
            ShowHighwalkAttachment(edge,tunnelStart.HasValue?1:0,available);
            if(!tunnelStart.HasValue)
            {
                if(available&&mouse.leftButton.wasPressedThisFrame)tunnelStart=edge;
                if(!available)status.text=Loc.Text("aquarium.tunnel.invalid");return;
            }
            var plan=available?grid.Tunnels.Plan(tunnelStart.Value,edge):null;
            if(plan!=null)
            {
                previewMaterial.color=ValidPreviewColor;
                foreach(var cell in plan.cells)ShowRoutePreview(grid.CellCenter(cell)+Vector3.up*.12f,Quaternion.identity,parent=>paths.CreateVisual(parent));
                float cost=plan.cells.Count*AquariumAttractionDefinition.Current.tunnelCostPerTile;
                status.text+=Loc.Format("park.build_mode_controller.cost",cost);
                if(mouse.leftButton.wasPressedThisFrame)TryPlaceConstruction(()=>paths.TryPlaceTunnel(plan),"aquarium.tunnel.place",cost);
            }
            else status.text=Loc.Text("aquarium.tunnel.invalid");
        }
    }
}
