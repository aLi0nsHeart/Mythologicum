using System;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        private SceneryAnchor sceneryAnchor;
        private Func<SceneryAnchor,bool> sceneryAllowed;
        private SceneryAnchor AnchorAt(Vector2Int cell)=>sceneryAnchor.Cell==cell?sceneryAnchor:new SceneryAnchor(cell);
        private bool CanPlaceScenery(SceneryAnchor anchor)
        {
            if(HabitatFeatureAt(anchor.Cell))return false;
            return tool==Tool.Tree?trees.CanPlace(anchor):tool==Tool.Gravestone?graves.CanPlace(anchor):tool==Tool.Scarecrow?scarecrows.CanPlace(anchor)
                :tool==Tool.Rock?rocks.CanPlace(anchor):tool==Tool.Decoration&&decorations.CanPlace(selectedDecoration,anchor,buildingRotation);
        }
        private Vector2Int? rockPreviewCell;
        private void ApplyRock(Mouse mouse,Vector2Int cell)
        {
            if (rockPreviewCell != cell)
            {
                rockPreviewCell = cell;
                ResetPlacementPreview();
            }
            var anchor=AnchorAt(cell);bool valid=CanPlaceScenery(anchor);
            previewMaterial.color=valid?ValidPreviewColor:new Color(.95f,.15f,.12f);
            ShowModelPreview(anchor.Position(grid),Quaternion.identity,parent=>rocks.CreateVisual(parent,cell));
            if(valid&&mouse.leftButton.wasPressedThisFrame)TryPlaceConstruction(()=>rocks.TryPlaceSelected(anchor),"scenery.rock.place");
        }
    }
}
