using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mythologicum
{
    // Saved values. A gate and a fence, or a path and a mounted entrance, can share a cell.
    public enum ConstructionPart
    {
        None, Path, Building, MountedX, MountedZ, FenceX, FenceZ, GateX, GateZ,
        Decoration, Cave, Trough, Scarecrow
    }

    [Serializable]
    public struct ConstructionSite : IEquatable<ConstructionSite>
    {
        public ConstructionPart part;
        public Vector2Int cell;

        public ConstructionSite(ConstructionPart part, Vector2Int cell)
        { this.part = part; this.cell = cell; }

        public static ConstructionSite Path(Vector2Int cell) => new ConstructionSite(ConstructionPart.Path, cell);
        public static ConstructionSite Fence(FenceEdge edge, bool gate = false) => new ConstructionSite(
            gate ? (edge.AlongX ? ConstructionPart.GateX : ConstructionPart.GateZ)
                 : (edge.AlongX ? ConstructionPart.FenceX : ConstructionPart.FenceZ), edge.Start);

        public static ConstructionSite Building(BuildingFootprint footprint)
        {
            if (!footprint.IsFenceMounted) return new ConstructionSite(ConstructionPart.Building, footprint.Anchor);
            var edge = footprint.RearEdge;
            return new ConstructionSite(edge.AlongX ? ConstructionPart.MountedX : ConstructionPart.MountedZ, edge.Start);
        }

        public bool Equals(ConstructionSite other) => part == other.part && cell == other.cell;
        public override bool Equals(object obj) => obj is ConstructionSite other && Equals(other);
        public override int GetHashCode() => (int)part * 397 ^ cell.GetHashCode();
    }

    [Serializable]
    public struct ConstructionPurchase
    {
        public ConstructionSite site;
        public float paid;
    }

    // Only player purchases have value. Generated scenery and creature-built shelters
    // have no receipt. The undo stack can expire without losing the price paid.
    internal sealed class ConstructionPurchases
    {
        private readonly Dictionary<ConstructionSite, float> prices = new Dictionary<ConstructionSite, float>();

        public float Refund(ConstructionSite site, float percent)
        {
            if (!prices.TryGetValue(site, out float paid) || !(percent > 0)) return 0;
            return paid * (Math.Min(100f, percent) * .01f);
        }

        public void Set(ConstructionSite site, float paid)
        {
            if (paid > 0 && !float.IsInfinity(paid)) prices[site] = paid;
            else prices.Remove(site);
        }

        public void Sell(ConstructionSite site, float percent, ParkEconomy economy)
        {
            float refund = Refund(site, percent);
            if (prices.Remove(site) && refund > 0 && !economy.UnlimitedFunds)
                economy.Earn(refund, ParkTransactionCategory.Other);
        }

        public List<ConstructionPurchase> Record(List<ConstructionSite> sites, float cost, bool charged)
        {
            if (sites.Count == 0) return null;
            // Each route uses one material. Unchanged tiles were skipped at checkout.
            float unitCost = charged ? cost / sites.Count : 0f;
            var previous = new List<ConstructionPurchase>(sites.Count);
            foreach (var site in sites)
            {
                prices.TryGetValue(site, out float oldPrice);
                previous.Add(new ConstructionPurchase { site = site, paid = oldPrice });
                Set(site, unitCost);
            }
            return previous;
        }

        public void Restore(List<ConstructionPurchase> previous)
        {
            if (previous != null) foreach (var item in previous) Set(item.site, item.paid);
        }

        public List<ConstructionPurchase> Capture()
        {
            var result = new List<ConstructionPurchase>(prices.Count);
            foreach (var entry in prices) result.Add(new ConstructionPurchase { site = entry.Key, paid = entry.Value });
            return result;
        }

        public static void Validate(List<ConstructionPurchase> items, int width, int depth)
        {
            if (items == null) return;
            var seen = new HashSet<ConstructionSite>();
            foreach (var item in items)
            {
                var cell = item.site.cell;
                if (item.site.part <= ConstructionPart.None || item.site.part > ConstructionPart.Scarecrow ||
                    cell.x < 0 || cell.x > width || cell.y < 0 || cell.y > depth ||
                    !(item.paid > 0) || float.IsInfinity(item.paid) || !seen.Add(item.site))
                    throw new InvalidDataException(Loc.Text("park.construction.invalid_purchase"));
            }
        }
    }
}
