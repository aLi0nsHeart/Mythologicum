using System;
using UnityEngine.InputSystem;

namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        /// <summary>Shared purchase/journal boundary for an atomic construction placement.</summary>
        private bool TryPlaceConstruction(Func<bool> place, string actionId, float cost = 0, params object[] arguments)
        {
            if (cost > 0 && !economy.CanAfford(cost)) return false;
            BeginLocalizedConstructionAction(actionId, arguments);
            if (!place()) { CancelConstructionAction(); return false; }
            if (cost > 0) economy.TrySpend(cost, ParkTransactionCategory.Construction);
            CommitConstructionAction(cost);
            CompletePlacement();
            return true;
        }

        /// <summary>Finish this placement, keeping the tool, selected item and rotation for another copy.</summary>
        private void CompletePlacement() => ResetPlacementPreview();

        private void ResetPlacementPreview()
        {
            ResetStroke();
            tunnelStart=null;
            highwalkStart=null;
            pathSelection.Reset(); fenceSelection.Reset();
            if (modelPreview != null) { modelPreview.SetActive(false); Destroy(modelPreview); modelPreview = null; }
            HideRoutePreviews();
            if (preview != null) preview.SetActive(false);
            if (entrancePreview != null) entrancePreview.SetActive(false);
        }

        /// <summary>Cancel before UI, viewport, ground-hit and individual tool input checks.</summary>
        private bool HandlePlacementCancelInput(Mouse mouse)
        {
            if (mouse == null || !mouse.rightButton.wasPressedThisFrame
                || tool == Tool.None && palette?.IsOpen != true) return false;
            SelectTool(Tool.None);
            return true;
        }
    }
}
