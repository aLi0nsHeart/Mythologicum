using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed class ParkBuildingRecord
    {
        private static int nextId;
        private int hiredCount;
        private readonly ParkEconomy operatingFinance = new ParkEconomy(0f) { UnlimitedFunds = true };
        private readonly Dictionary<string, string> choices = new Dictionary<string, string>(StringComparer.Ordinal);
        public BuildingFootprint Footprint { get; }
        public bool IsOpen { get; internal set; }
        public int RuntimeId { get; }
        internal float SpecialistSalaryPerSecond;
        public bool GarrisonInitialized {get; internal set;}
        public bool SpeakerMuted {get;set;}
        public float SalariesPerSecond => Bounded(HiredCount*(double)Amount(Footprint.Definition.staffSalaryPerSecond)+SpecialistSalaryPerSecond);
        public float Price { get; private set; }
        public float Revenue { get; private set; }
        public float Expenses { get; private set; }
        public float Profit => Revenue - Expenses;
        /// <summary>Actual operating income minus operating costs during the last 60 simulation seconds.</summary>
        public float ProfitPerMinute => operatingFinance.ProfitPerMinute;
        public const int EmployeeCapacity = 5;
        public int Capacity => Math.Max(0, Footprint.Definition.staffCapacity);
        public int HiredCount
        {
            get => hiredCount;
            internal set => hiredCount = Footprint.Definition.IsEmployeeBuilding
                ? Math.Max(0, value > hiredCount ? Math.Max(hiredCount, Math.Min(Capacity, value)) : value) : 0;
        }
        // Existing staff stay employed when a balance edit lowers the hiring limit. New hires still use Capacity.
        internal void RestoreEmployeeCount(int value)
            => hiredCount = Footprint.Definition.IsEmployeeBuilding ? Math.Max(0, value) : 0;
        public float UpkeepPerSecond => Bounded((double)Amount(Footprint.Definition.operatingCostPerSecond)
            + SalariesPerSecond);
        public int FeedStock { get; private set; }
        public void RestoreAccounts(float price, float revenue, float expenses, int stock)
        {
            SetPrice(price); Revenue = Amount(revenue); Expenses = Amount(expenses);
            FeedStock = Math.Max(0, Math.Min(Footprint.Definition.feederCapacity, stock));
            operatingFinance.Restore(0f, 0f, 0f, true);
        }
        public ParkBuildingRecord(BuildingFootprint footprint)
        {
            Footprint = footprint;
            RuntimeId = System.Threading.Interlocked.Increment(ref nextId);
            Price = footprint.Definition.kind == BuildingKind.ParkEntrance ? Amount(footprint.Definition.admissionPrice)
                : footprint.Definition.kind == BuildingKind.Kiosk ? Amount(footprint.Definition.foodPrice)
                : footprint.Definition.kind == BuildingKind.RestArea ? Amount(footprint.Definition.restPrice)
                : footprint.Definition.IsAttraction ? Amount(footprint.Definition.attractionPrice) : 0f;
            if (footprint.Definition.IsCreatureDispenser) RestockFeed();
        }
        public bool SetPrice(float value)
        {
            if (!Footprint.Definition.CanSetPrice || !Valid(value)) return false;
            Price = value; return true;
        }
        public void RecordRevenue(float amount)
        {
            if (!Valid(amount)) return;
            Revenue = Bounded((double)Revenue + amount); operatingFinance.Earn(amount);
        }
        // Hiring, construction and research remain in lifetime accounts, without
        // masquerading as the building's current operating margin.
        public void RecordExpense(float amount) { if (Valid(amount)) Expenses = Bounded((double)Expenses + amount); }
        public void RecordOperatingExpense(float amount)
        {
            if (!Valid(amount)) return;
            RecordExpense(amount); operatingFinance.Tick(1f, amount, ParkTransactionCategory.Supplies);
        }
        public void AdvanceFinance(float dt) => operatingFinance.Advance(dt);
        public FinanceSnapshot CaptureFinance() => operatingFinance.CaptureFinance();
        public void RestoreFinance(FinanceSnapshot snapshot) => operatingFinance.RestoreFinance(snapshot);
        public AmenityOption Choice(string groupId)
            => AmenityCustomizationDefinition.Current.Option(Footprint.Definition.kind, groupId,
                groupId != null && choices.TryGetValue(groupId, out string selected) ? selected : null);
        public string ChoiceId(string groupId) => Choice(groupId)?.id;
        public bool SetChoice(string groupId, string optionId)
        {
            var groups = AmenityCustomizationDefinition.Current.Profile(Footprint.Definition.kind).groups;
            if (groups == null || string.IsNullOrEmpty(groupId) || string.IsNullOrEmpty(optionId)) return false;
            foreach (var group in groups)
            {
                if (group == null || group.id != groupId || group.options == null) continue;
                foreach (var option in group.options)
                    if (option != null && option.id == optionId) { choices[groupId] = optionId; return true; }
            }
            return false;
        }
        public AmenityChoiceSelection[] CaptureChoices()
        {
            var result = new List<AmenityChoiceSelection>();
            var groups = AmenityCustomizationDefinition.Current.Profile(Footprint.Definition.kind).groups;
            if (groups != null) foreach (var group in groups)
            {
                if (group == null || string.IsNullOrEmpty(group.id)) continue;
                var selected = Choice(group.id);
                if (selected != null) result.Add(new AmenityChoiceSelection { groupId = group.id, optionId = selected.id });
            }
            return result.ToArray();
        }
        public void RestoreChoices(IEnumerable<AmenityChoiceSelection> saved)
        {
            choices.Clear();
            if (saved != null) foreach (var choice in saved)
                if (choice != null) SetChoice(choice.groupId, choice.optionId);
            // Missing or removed definitions resolve to the current first/default option.
        }
        public bool ConsumeFeed()
        {
            if (!Footprint.Definition.IsCreatureDispenser || FeedStock <= 0) return false;
            FeedStock--; return true;
        }
        public void RestockFeed()
        {
            if (Footprint.Definition.IsCreatureDispenser) FeedStock = Math.Max(1, Footprint.Definition.feederCapacity);
        }
        private static bool Valid(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
        private static float Amount(float value) => Valid(value) ? value : 0f;
        private static float Bounded(double value) => (float)Math.Min(float.MaxValue, Math.Max(0d, value));
    }

    /// <summary>Footprint reservations and path reachability, without scene dependencies.</summary>
    public sealed class ParkBuildingNetwork
    {
        private readonly SquareBuildGrid grid;
        private readonly FenceLayout fences;
        private readonly List<ParkBuildingRecord> records = new List<ParkBuildingRecord>();
        public IReadOnlyList<ParkBuildingRecord> Records => records;
        public ParkBuildingRecord Entrance { get; private set; }
        private readonly List<ParkBuildingRecord> entrances=new List<ParkBuildingRecord>();
        public IReadOnlyList<ParkBuildingRecord> Entrances=>entrances;
        public Func<float> StarRating {get;set;}
        public int EntranceLimit=>grid.CityPark?1+Math.Max(0,Math.Min(5,(int)Math.Floor(StarRating?.Invoke()??0))):1;
        public bool CanAddEntrance=>entrances.Count<EntranceLimit;
        public int OpenEntranceCount {get{int count=0;foreach(var entry in entrances)if(entry.IsOpen)count++;return count;}}
        public ParkBuildingRecord ExitAt(Vector2Int cell)
        {foreach(var entry in entrances)if(entry.IsOpen&&entry.Footprint.AccessCell==cell)return entry;return null;}
        public bool HasEntrance => Entrance != null;
        internal bool RestoringSave { get; set; }
        private int lastGridRevision = -1, lastFenceRevision = -1;
        private readonly HashSet<Vector2Int> connected = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> staffConnected = new HashSet<Vector2Int>();
        public bool IsPathConnected(Vector2Int cell) => connected.Contains(cell);
        public bool IsStaffPathConnected(Vector2Int cell)=>staffConnected.Contains(cell);
        public bool Contains(ParkBuildingRecord record) => record != null && records.Contains(record);

        public ParkBuildingNetwork(SquareBuildGrid grid, FenceLayout fences)
        { this.grid = grid; this.fences = fences; }

        public bool CanPlace(BuildingFootprint footprint)
        {
            if (RestoringSave)
            {
                if (!grid.CityPark&&footprint.Definition.kind == BuildingKind.ParkEntrance && HasEntrance) return false;
            }
            else if (footprint.Definition.kind == BuildingKind.ParkEntrance?!CanAddEntrance:!HasEntrance) return false;
            if (!RestoringSave && grid.CityPark && footprint.Definition.kind == BuildingKind.ExpeditionCentre
                && !grid.BoundaryEntrance(footprint)) return false;
            if(grid.CityPark)
            {
                if(footprint.Definition.kind==BuildingKind.ParkEntrance&&!grid.BoundaryEntrance(footprint))return false;
                if(footprint.Definition.kind!=BuildingKind.ParkEntrance&&footprint.Definition.kind!=BuildingKind.ExpeditionCentre)
                    foreach(var cell in footprint.Cells())if(grid.OnMapEdge(cell))return false;
            }
            foreach(var cell in footprint.Cells())if(grid.Tunnels.BankReserved(cell))return false;
            if(footprint.Definition.IsAquariumAttraction&&!footprint.IsFenceMounted)return false;
            if (!grid.Contains(footprint.AccessCell) || grid.ContentAt(footprint.AccessCell) == BuildCellContent.Building || (footprint.Definition.requiresWater ? !grid.Habitat.IsWater(footprint.AccessCell) : grid.Habitat.IsWater(footprint.AccessCell))) return false;
            if (footprint.Definition.requiresWater && fences.HasFence(footprint.EntranceEdge)) return false;
            if (footprint.IsFenceMounted)
            {
                if (!grid.Contains(footprint.RearAccessCell) || grid.ContentAt(footprint.RearAccessCell) == BuildCellContent.Building) return false;
                foreach (Vector2Int cell in footprint.Cells()) if (!grid.IsAvailable(cell, footprint.Definition.requiresWater||footprint.Definition.IsAquariumAttraction)
                    ||footprint.Definition.IsAquariumAttraction&&(!grid.Habitat.HasTankFloor(cell)||grid.Habitat.WaterDepth(cell)<footprint.Definition.attraction.minimumWaterDepth)) return false;
                foreach (var edge in footprint.AttachmentEdges())
                {
                    if (!fences.Contains(edge)) return false;
                    if(!RestoringSave&&(grid.Highwalks.Uses(edge)||grid.Tunnels.Uses(edge)||footprint.Definition.IsAquariumAttraction&&fences.KindAt(edge)!=FenceKind.Aquarium))return false;
                    if (!RestoringSave && (!fences.HasFence(edge) || fences.IsGate(edge) || fences.HasWindow(edge))) return false;
                }
                foreach (ParkBuildingRecord existing in records)
                {
                    if (footprint.Contains(existing.Footprint.AccessCell)
                        || existing.Footprint.IsFenceMounted && footprint.Contains(existing.Footprint.RearAccessCell)) return false;
                    if (!existing.Footprint.IsFenceMounted && existing.Footprint.Definition.kind != BuildingKind.PettingZoo) continue;
                    foreach (var edge in footprint.AttachmentEdges())
                    foreach (var occupied in existing.Footprint.AttachmentEdges())
                        if (edge.Equals(occupied)) return false;
                }
                // Existing boundary segments stay intact; a fence cannot split the interior viewing room.
                foreach (var cell in footprint.Cells())
                {
                    var right = cell + Vector2Int.right;
                    var up = cell + Vector2Int.up;
                    if (footprint.Contains(right) && fences.HasFence(new FenceEdge(right, false))) return false;
                    if (footprint.Contains(up) && fences.HasFence(new FenceEdge(up, true))) return false;
                }
                return true;
            }
            foreach (Vector2Int cell in footprint.Cells()) if (!grid.IsAvailable(cell, footprint.Definition.requiresWater)) return false;
            foreach (ParkBuildingRecord existing in records)
                if (footprint.Contains(existing.Footprint.AccessCell)
                    || existing.Footprint.IsFenceMounted && footprint.Contains(existing.Footprint.RearAccessCell)) return false;
            // Boundary fences may border buildings; internal fences cannot run through them.
            for (int x = footprint.Anchor.x; x < footprint.Anchor.x + footprint.Width; x++)
            for (int z = footprint.Anchor.y; z < footprint.Anchor.y + footprint.Depth; z++)
            {
                if (x > footprint.Anchor.x && fences.HasFence(new FenceEdge(new Vector2Int(x, z), false))) return false;
                if (z > footprint.Anchor.y && fences.HasFence(new FenceEdge(new Vector2Int(x, z), true))) return false;
            }
            return true;
        }

        public ParkBuildingRecord TryPlace(BuildingFootprint footprint)
        {
            if (!CanPlace(footprint)) return null;
            foreach (Vector2Int cell in footprint.Cells()) grid.TryOccupy(cell, inWater: footprint.Definition.requiresWater||footprint.Definition.IsAquariumAttraction);
            var record = new ParkBuildingRecord(footprint);
            records.Add(record);
            if (footprint.Definition.kind == BuildingKind.ParkEntrance){entrances.Add(record);if(Entrance==null)Entrance = record;}
            lastGridRevision = -1;
            Refresh();
            return record;
        }

        public bool Remove(ParkBuildingRecord record)
        {
            if (!records.Remove(record)) return false;
            foreach (Vector2Int cell in record.Footprint.Cells()) grid.TryRemove(cell, BuildCellContent.Building);
            entrances.Remove(record);if (Entrance == record) Entrance = entrances.Count>0?entrances[0]:null;
            record.IsOpen = false;
            lastGridRevision = -1;
            Refresh();
            return true;
        }

        public bool Refresh()
        {
            if (lastGridRevision == grid.Revision && lastFenceRevision == fences.Revision) return false;
            lastGridRevision = grid.Revision;
            lastFenceRevision = fences.Revision;
            connected.Clear();
            staffConnected.Clear();
            var pending = new Queue<Vector2Int>();
            foreach(var entry in entrances)if(HasUsableDoor(entry)&&grid.IsPublicPath(entry.Footprint.AccessCell)&&connected.Add(entry.Footprint.AccessCell))pending.Enqueue(entry.Footprint.AccessCell);
            while (pending.Count > 0)
                foreach (Vector2Int next in ConstructionRouteGraph.PathNeighbors(pending.Dequeue(), grid, fences))
                    if (grid.IsPublicPath(next) && connected.Add(next)) pending.Enqueue(next);
            foreach(var entry in entrances)if(HasUsableDoor(entry)&&staffConnected.Add(entry.Footprint.AccessCell))pending.Enqueue(entry.Footprint.AccessCell);
            while(pending.Count>0)
                foreach(var next in ConstructionRouteGraph.PathNeighbors(pending.Dequeue(),grid,fences))
                    if(grid.ContentAt(next)==BuildCellContent.Path&&staffConnected.Add(next))pending.Enqueue(next);
            foreach (ParkBuildingRecord record in records)
            {
                record.IsOpen = (!record.Footprint.Definition.RequiresPathConnection
                    || (HasUsableDoor(record) && (record.Footprint.Definition.IsEmployeeBuilding?staffConnected:connected).Contains(record.Footprint.AccessCell)))
                    && (!record.Footprint.Definition.requiresWater || grid.Habitat.IsWater(record.Footprint.Anchor)
                        && grid.Habitat.IsWater(record.Footprint.AccessCell));
                if(record.Footprint.Definition.IsAquariumAttraction)
                    foreach(var edge in record.Footprint.AttachmentEdges())
                        record.IsOpen &= fences.HasFence(edge)&&fences.KindAt(edge)==FenceKind.Aquarium&&!fences.IsGate(edge)
                            &&grid.Habitat.IsWater(record.Footprint.RearAccessCell);
            }
            return true;
        }

        private bool HasUsableDoor(ParkBuildingRecord record) =>
            grid.ContentAt(record.Footprint.AccessCell) == BuildCellContent.Path
                && (record.Footprint.IsFenceMounted || !fences.BlocksPath(record.Footprint.EntranceEdge));
    }
}
