using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        private readonly ConstructionPurchases purchases = new ConstructionPurchases();

        private void RecordPurchases(ConstructionUndo action)
        {
            var sites = new List<ConstructionSite>();
            foreach (var building in action.buildings) sites.Add(ConstructionSite.Building(building.Footprint));
            foreach (var item in action.decorations) sites.Add(new ConstructionSite(ConstructionPart.Decoration, item.Cell));
            foreach (var cell in action.troughs) sites.Add(new ConstructionSite(ConstructionPart.Trough, cell));
            foreach (var cell in action.caves) sites.Add(new ConstructionSite(ConstructionPart.Cave, cell));
            foreach (var cell in action.scarecrows) sites.Add(new ConstructionSite(ConstructionPart.Scarecrow, cell));
            foreach (var cell in action.paths)
            {
                // A tunnel or highwalk is bought and removed as one object.
                var route = grid.Tunnels.At(cell)?.cells ?? grid.Highwalks.At(cell)?.cells;
                if (route == null || route[0] == cell) sites.Add(ConstructionSite.Path(cell));
            }
            foreach (var cell in action.repaved) sites.Add(ConstructionSite.Path(cell));
            foreach (var edge in action.fences)
            {
                var current = action.after.fences[edge];
                action.before.fences.TryGetValue(edge, out var previous);
                if (previous == null || previous.kind != current.kind)
                    sites.Add(ConstructionSite.Fence(edge));
                if (current.gate && previous?.gate != true)
                    sites.Add(ConstructionSite.Fence(edge, true));
            }
            action.previousPurchases = purchases.Record(sites, action.cost, action.charged);
        }

        private float DemolitionRefund(DemolitionTarget target) => economy.UnlimitedFunds ? 0f
            : purchases.Refund(target.Site, parkSettings.economy.demolitionRefundPercent);

        private bool TryDemolish(DemolitionTarget target)
        {
            if (target == null || !target.CanDemolish) return false;
            var site = target.Site;
            if (!DemolishOnce(target)) return false;
            purchases.Sell(site, parkSettings.economy.demolitionRefundPercent, economy);
            ResetConstructionHistory("park.build_mode_controller.demolition_clears_construction_undo_history");
            return true;
        }

        private void RestorePurchases(ParkSaveData data)
        {
            if (data.hasConstructionPurchases)
            {
                purchases.Restore(data.constructionPurchases);
                return;
            }

            // Older parks have no purchase history. Use the current catalogue once,
            // excluding unlimited parks and food plants that may have been seeded for free.
            if (data.unlimited) return;
            foreach (var record in buildingConstruction.Network.Records)
                purchases.Set(ConstructionSite.Building(record.Footprint), record.Footprint.Definition.constructionCost);
            foreach (var cell in data.paths)
                purchases.Set(ConstructionSite.Path(cell), PathTypeDefinition.Current.For(grid.PathKindAt(cell)).cost);
            if (data.aquariumTunnels != null) foreach (var route in data.aquariumTunnels)
                purchases.Set(ConstructionSite.Path(route.cells[0]), route.cells.Count * AquariumAttractionDefinition.Current.tunnelCostPerTile);
            if (data.highwalks != null) foreach (var route in data.highwalks)
                purchases.Set(ConstructionSite.Path(route.cells[0]), route.cells.Count * HighwalkDefinition.Current.costPerTile);
            foreach (var edge in fences.Layout.Edges)
            {
                purchases.Set(ConstructionSite.Fence(edge), fences.Layout.Rules.For(fences.Layout.KindAt(edge)).constructionCost);
                if (fences.Layout.IsGate(edge)) purchases.Set(ConstructionSite.Fence(edge, true), fences.Layout.Rules.gateConstructionCost);
            }
            foreach (var item in decorations.Records)
                if (!item.Definition.isFoodPlant) purchases.Set(new ConstructionSite(ConstructionPart.Decoration, item.Cell), item.Definition.constructionCost);
            if (data.scarecrows != null) foreach (var cell in data.scarecrows)
                purchases.Set(new ConstructionSite(ConstructionPart.Scarecrow, cell), scarecrows.Cost);
            if (data.shelters != null) foreach (var shelter in data.shelters)
                if (shelter.kind == ConstructedShelterKind.Cave)
                    purchases.Set(new ConstructionSite(ConstructionPart.Cave, shelter.cell), shelters.CaveCost);
            if (data.waterTroughs != null) foreach (var trough in data.waterTroughs)
                purchases.Set(new ConstructionSite(ConstructionPart.Trough, trough.cell), waterTroughs.Cost);
        }
    }
}
