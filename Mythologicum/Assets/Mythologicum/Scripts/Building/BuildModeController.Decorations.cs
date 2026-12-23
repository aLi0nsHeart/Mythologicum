using UnityEngine;
using UnityEngine.InputSystem;

namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        private DecorationConstruction decorations;
        private DecorationItemDefinition selectedDecoration;

        private void CreateDecorations()
        {
            var root = new GameObject("Park decorations");
            root.transform.SetParent(buildings.transform, false);
            decorations = new DecorationConstruction(grid, root.transform, buildingMaterial,
                occupied: cell => trees.Occupies(cell) || graves.Occupies(cell) || scarecrows.Occupies(cell)
                    || rocks.Occupies(cell) || HabitatFeatureAt(cell) || ReservedBuildingAccess(cell) || HabitatActorAt(cell));
            visitorWorld.ConfigureScenery(decorations);
            creatureWorld.ConfigureForagePlants(decorations);
        }

        private void SelectDecoration(DecorationItemDefinition definition)
        {
            if (definition == null || !buildingConstruction.Network.HasEntrance || decorations.Get(definition.id) == null) return;
            selectedDecoration = decorations.Get(definition.id);
            buildingRotation = 0;
            SelectTool(Tool.Decoration);
        }

        private string DecorationControls() => selectedDecoration == null ? ""
            : Loc.Format("decoration.controls", selectedDecoration.DisplayName,
                GameInput.KeyCaption(GameplayAction.RotateBuilding), selectedDecoration.constructionCost);

        private void ApplyDecoration(Mouse mouse, Vector2Int cell)
        {
            if (selectedDecoration == null) { SelectTool(Tool.None); return; }
            var anchor=AnchorAt(cell);bool valid = decorations.CanPlace(selectedDecoration, anchor,buildingRotation);
            bool affordable = economy.CanAfford(selectedDecoration.constructionCost);
            previewMaterial.color = valid && affordable ? ValidPreviewColor : new Color(.95f, .15f, .12f);
            ShowModelPreview(anchor.Position(grid), Quaternion.Euler(0, -90 * buildingRotation, 0),
                parent => decorations.CreateVisual(parent, selectedDecoration));
            status.text = !valid ? Loc.Text(selectedDecoration.swampOnly ? "habitat.reeds.blocked" : selectedDecoration.aquariumOnly ? "decoration.aquarium.blocked" : "decoration.blocked") : !affordable
                ? Loc.Format("decoration.insufficient_funds", selectedDecoration.constructionCost) : DecorationControls();
            if (mouse.leftButton.wasPressedThisFrame) PlaceDecoration(cell);
        }

        private bool PlaceDecoration(Vector2Int cell)
        {
            if (tool != Tool.Decoration || selectedDecoration == null || !buildingConstruction.Network.HasEntrance
                || !economy.CanAfford(selectedDecoration.constructionCost) || !decorations.CanPlace(selectedDecoration, AnchorAt(cell),buildingRotation)) return false;
            return TryPlaceConstruction(() => decorations.TryPlace(selectedDecoration, AnchorAt(cell), buildingRotation),
                "park.build_mode_controller.place", selectedDecoration.constructionCost, selectedDecoration.displayName);
        }
    }
}
