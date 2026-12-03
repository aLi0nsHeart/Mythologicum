using UnityEngine;
using UnityEngine.InputSystem;

namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        private void OpenCreatureHolding()
        {
            SelectTool(Tool.None);
            management?.Close(); parkManagement?.Close(); encyclopedia?.Close(); notifications?.Close();
            buildingConstruction.Network.Refresh();
            ParkBuildingRecord home = null;
            foreach (var building in buildingConstruction.Network.Records)
                if (building.Footprint.Definition.kind == BuildingKind.ExpeditionCentre
                    && (home == null || !home.IsOpen && building.IsOpen)) home = building;
            if (home == null) { status.text = Loc.Text("delivery.build_centre"); return; }
            ClearInspections();
            buildingInspection.Select(home);
            var target = buildingConstruction.TransformFor(home);
            if (target != null && target.GetComponent<Collider>() != null) FollowInspectedObject(target, default);
        }

        private void BeginCreatureDelivery(ParkBuildingRecord home, CreatureDefinition definition)
        {
            if (Deliveries == null) return;
            string block = Deliveries.ClaimBlock(home, definition);
            if (!string.IsNullOrEmpty(block)) { status.text = block; return; }
            selectedCreature = definition;
            SelectTool(Tool.DeliverCreature);
            deliveryHome = home;
            status.text = Loc.Format("delivery.choose_destination", definition.DisplayName);
        }

        private bool ConfirmCreatureDelivery(Vector2Int destination)
        {
            if (tool != Tool.DeliverCreature || Deliveries == null || selectedCreature == null || deliveryHome == null) return false;
            if (!Deliveries.Request(deliveryHome, selectedCreature, destination))
            {
                status.text = Deliveries.DeliveryBlock(deliveryHome, selectedCreature, destination);
                return false;
            }
            CompletePlacement();
            return true;
        }

        private void ApplyCreatureDelivery(Mouse mouse, Vector2Int cell)
        {
            if (Deliveries == null || selectedCreature == null || deliveryHome == null)
            { SelectTool(Tool.None); return; }
            string block = Deliveries.DeliveryBlock(deliveryHome, selectedCreature, cell);
            bool valid = string.IsNullOrEmpty(block);
            previewMaterial.color = valid ? ValidPreviewColor : new Color(.95f, .15f, .12f);
            var point = grid.CellCenter(cell);
            if (selectedCreature.Aquatic.IsSwimmable(grid, cell))
                point.y = grid.Habitat.HabitatSurfaceHeight(cell) + selectedCreature.Aquatic.swimmingBodyOffset - selectedCreature.Aquatic.swampSubmersion;
            ShowModelPreview(point + Vector3.up * selectedCreature.bodyScale.y, Quaternion.identity,
                parent => creatureWorld.CreateVisual(parent, selectedCreature, selectedCreature.visualPrefab, out _));
            status.text = valid ? Loc.Format("delivery.choose_destination", selectedCreature.DisplayName) : block;
            if (valid && mouse.leftButton.wasPressedThisFrame) ConfirmCreatureDelivery(cell);
        }
    }
}
