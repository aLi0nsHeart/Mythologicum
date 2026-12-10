using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private static readonly Vector2Int[] DispenserDirections = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        private readonly Dictionary<Vector2Int, HashSet<Vector2Int>> dispenserRegions = new Dictionary<Vector2Int, HashSet<Vector2Int>>();
        private int dispenserFenceRevision = -1;

        // Stocking is a habitat query, not a creature route. Buildings, trees and terrain
        // must not split one enclosure's stock into several independent feeder quotas.
        private HashSet<Vector2Int> DispenserRegion(Vector2Int start)
        {
            if (dispenserFenceRevision != fences.Revision)
            { dispenserRegions.Clear(); dispenserFenceRevision = fences.Revision; }
            if (dispenserRegions.TryGetValue(start, out var known)) return known;
            var region = new HashSet<Vector2Int> { start }; var pending = new Queue<Vector2Int>(); pending.Enqueue(start);
            while (pending.Count > 0)
            {
                var cell = pending.Dequeue();
                foreach (var direction in DispenserDirections)
                {
                    var next = cell + direction;
                    if (!grid.Contains(next)) continue;
                    var edge = cell.x != next.x ? new FenceEdge(new Vector2Int(Math.Max(cell.x, next.x), cell.y), false)
                        : new FenceEdge(new Vector2Int(cell.x, Math.Max(cell.y, next.y)), true);
                    // Closed staff gates still contain goats; a broken/removed fence joins the areas.
                    if (!fences.HasFence(edge) && region.Add(next)) pending.Enqueue(next);
                }
            }
            foreach (var cell in region) dispenserRegions[cell] = region;
            return region;
        }
        private int LivingDispenserStock(ParkBuildingRecord building, CreatureDefinition species, HashSet<Vector2Int> region)
        {
            int count = 0;
            foreach (var actor in agents)
            {
                if (!actor.Alive || actor.Health == null || !actor.Health.Alive) continue;
                if (region == null) { if (actor.SourceDispenser == building) count++; continue; }
                if (!region.Contains(actor.Cell) || species == null) continue;
                bool sameSpecies = (species.tags & CreatureTags.Goat) != 0 ? (actor.Definition.tags & CreatureTags.Goat) != 0
                    : actor.Definition == species || !string.IsNullOrEmpty(species.name) && actor.Definition.name == species.name;
                if (sameSpecies) count++;
            }
            return count;
        }
        private IEnumerable<Vector2Int> DispenserReleaseCells(ParkBuildingRecord building, CreatureDefinition species, HashSet<Vector2Int> region)
        {
            var movement = DispenserNavigation(species); var start = building.Footprint.AccessCell;
            if (region != null && (!region.Contains(start) || !movement.IsWalkable(start)))
            {
                // A feeder placed against a fence must release in its own enclosure, even if its door faces the fence.
                Vector2Int? alternative = null;
                foreach (var cell in building.Footprint.Cells())
                {
                    foreach (var direction in DispenserDirections)
                    {
                        var next = cell + direction;
                        if (region.Contains(next) && movement.IsWalkable(next)) { alternative = next; break; }
                    }
                    if (alternative.HasValue) break;
                }
                if (!alternative.HasValue) yield break;
                start = alternative.Value;
            }
            foreach (var cell in movement.Reachable(start, building.Footprint.Definition.dispenseSearchSteps))
                if (region == null || region.Contains(cell)) yield return cell;
        }
    }
}
