using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    // Values are persisted in park saves; append new kinds without reordering existing ones.
    public enum FenceKind { Wooden = 0, Spiked = 1, Heavy = 2, Sanctified = 3, Deep = 4, Aviary = 5, Aquarium = 6 }

    /// <summary>A paid viewing point attached to a physical fence segment.</summary>
    public sealed class FenceWindowRecord
    {
        private readonly ParkEconomy operatingFinance = new ParkEconomy(0f) { UnlimitedFunds = true };
        public FenceEdge Edge { get; }
        public float Price { get; private set; }
        public float Revenue { get; private set; }
        public float Expenses { get; private set; }
        public float Profit => Revenue - Expenses;
        public float ProfitPerMinute => operatingFinance.ProfitPerMinute;
        public FenceWindowRecord(FenceEdge edge, float price) { Edge = edge; SetPrice(price); }
        public bool SetPrice(float value)
        {
            if (!Valid(value)) return false;
            Price = value; return true;
        }
        public void RecordRevenue(float value)
        { if (Valid(value)) { Revenue = Bounded((double)Revenue + value); operatingFinance.Earn(value); } }
        public void RecordExpense(float value)
        { if (Valid(value)) { Expenses = Bounded((double)Expenses + value); operatingFinance.Tick(1f, value, ParkTransactionCategory.BuildingUpkeep); } }
        public void AdvanceFinance(float dt) => operatingFinance.Advance(dt);
        public FinanceSnapshot CaptureFinance() => operatingFinance.CaptureFinance();
        public void RestoreFinance(FinanceSnapshot snapshot) => operatingFinance.RestoreFinance(snapshot);
        public void RestoreAccounts(float price, float revenue, float expenses)
        {
            SetPrice(price); Revenue = Valid(revenue) ? revenue : 0; Expenses = Valid(expenses) ? expenses : 0;
            operatingFinance.Restore(0f, 0f, 0f, true);
        }
        private static bool Valid(float value) => value >= 0 && !float.IsNaN(value) && !float.IsInfinity(value);
        private static float Bounded(double value) => (float)Math.Min(float.MaxValue, value);
    }

    /// <summary>A canonical grid edge, shared by the cells on either side.</summary>
    public readonly struct FenceEdge : IEquatable<FenceEdge>
    {
        public Vector2Int Start { get; }
        public bool AlongX { get; }
        public Vector2Int End => Start + (AlongX ? Vector2Int.right : Vector2Int.up);
        public Vector2Int CellA => Start;
        public Vector2Int CellB => Start + (AlongX ? Vector2Int.down : Vector2Int.left);

        public FenceEdge(Vector2Int start, bool alongX) { Start = start; AlongX = alongX; }

        public static FenceEdge FromNodes(Vector2Int a, Vector2Int b)
        {
            if (Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y) != 1)
                throw new ArgumentException("Fence endpoints must be adjacent grid nodes.");
            return new FenceEdge(new Vector2Int(Math.Min(a.x, b.x), Math.Min(a.y, b.y)), a.y == b.y);
        }

        public bool Equals(FenceEdge other) => Start == other.Start && AlongX == other.AlongX;
        public override bool Equals(object obj) => obj is FenceEdge other && Equals(other);
        public override int GetHashCode() => unchecked(Start.GetHashCode() * 397 ^ AlongX.GetHashCode());

        public static IEnumerable<FenceEdge> Between(FenceEdge from, FenceEdge to)
        {
            yield return from;
            Vector2Int a = from.Start, b = to.Start;
            int distance = int.MaxValue;
            foreach (Vector2Int source in new[] { from.Start, from.End })
            foreach (Vector2Int target in new[] { to.Start, to.End })
            {
                int candidate = Math.Abs(source.x - target.x) + Math.Abs(source.y - target.y);
                if (candidate < distance) { a = source; b = target; distance = candidate; }
            }
            Vector2Int previous = a;
            foreach (Vector2Int node in GridStroke.Between(a, b))
            {
                if (node != previous) yield return FromNodes(previous, node);
                previous = node;
            }
            if (!from.Equals(to)) yield return to;
        }
    }

    public sealed class FenceLayout
    {
        private static readonly FenceRules DefaultRules = new FenceRules();
        public event Action<FenceEdge> Opened;
        public int Revision { get; private set; }
        private readonly SquareBuildGrid grid;
        public FenceRules Rules { get; }
        private readonly HashSet<FenceEdge> edges = new HashSet<FenceEdge>();
        private readonly HashSet<FenceEdge> gates = new HashSet<FenceEdge>();
        private readonly Dictionary<FenceEdge, FenceWindowRecord> windows = new Dictionary<FenceEdge, FenceWindowRecord>();
        private readonly Dictionary<FenceEdge, FenceKind> kinds = new Dictionary<FenceEdge, FenceKind>();
        private readonly Dictionary<FenceEdge, float> health = new Dictionary<FenceEdge, float>();
        public IEnumerable<FenceEdge> Edges => edges;
        public IEnumerable<FenceEdge> Gates => gates;
        public IEnumerable<FenceEdge> Windows => windows.Keys;
        public FenceLayout(SquareBuildGrid grid, FenceRules rules = null)
        { this.grid = grid; Rules = rules ?? new FenceRules(); Rules.Validate(); grid.Tunnels.Bind(this);grid.Highwalks.Bind(this); }

        public bool Contains(FenceEdge edge) => edge.Start.x >= 0 && edge.Start.y >= 0
            && (edge.AlongX ? edge.Start.x < grid.Width && edge.Start.y <= grid.Depth
                : edge.Start.x <= grid.Width && edge.Start.y < grid.Depth);
        public bool HasFence(FenceEdge edge) => edges.Contains(edge);
        public bool IsGate(FenceEdge edge) => gates.Contains(edge);
        public bool HasWindow(FenceEdge edge) => windows.ContainsKey(edge);
        public FenceWindowRecord WindowAt(FenceEdge edge) => windows.TryGetValue(edge, out var window) ? window : null;
        public bool TrySetWindow(FenceEdge edge, float price)
        {
            if(grid.Highwalks.Uses(edge))return false;
            if (!HasFence(edge) || IsGate(edge) || HasWindow(edge) || price < 0 || float.IsNaN(price) || float.IsInfinity(price)) return false;
            windows.Add(edge, new FenceWindowRecord(edge, price)); Revision++; return true;
        }
        public FenceKind KindAt(FenceEdge edge) => kinds.TryGetValue(edge, out FenceKind kind) ? kind : FenceKind.Wooden;
        public bool CanClimb(FenceEdge edge) => HasFence(edge) && !IsGate(edge) && Rules.For(KindAt(edge)).allowsClimbing;
        public bool CanPhase(FenceEdge edge) => HasFence(edge) && !Rules.For(KindAt(edge)).blocksPhasing;
        public bool CanBreak(FenceEdge edge) => HasFence(edge) && !Rules.For(KindAt(edge)).resistsCreatureDamage;
        public bool CanBurrow(FenceEdge edge) => HasFence(edge) && !Rules.For(KindAt(edge)).blocksBurrowing;
        public float HealthAt(FenceEdge edge) => health.TryGetValue(edge, out float remaining) ? remaining : 0f;
        public float MaximumHealthAt(FenceEdge edge) => HasFence(edge) ? Rules.For(KindAt(edge)).maximumHealth : 0f;
        // Compatibility helper for callers without a live layout; live fences use their injected Rules.
        public static float MaximumHealth(FenceKind kind) => DefaultRules.For(kind).maximumHealth;
        /// <summary>Creature strikes cannot breach reinforced barriers. Destruction immediately releases the edge.</summary>
        public float TryDamage(FenceEdge edge, float damage)
        {
            if (!CanBreak(edge) || damage <= 0f
                || float.IsNaN(damage) || float.IsInfinity(damage)) return 0f;
            float dealt = Math.Min(HealthAt(edge), damage);
            float remaining = HealthAt(edge) - dealt;
            if (remaining <= 0f) TryRemove(edge);
            else health[edge] = remaining;
            return dealt;
        }
        /// <summary>Repairs an existing segment only. Completely destroyed fences must be rebuilt.</summary>
        public float TryRepair(FenceEdge edge, float amount)
        {
            if (!HasFence(edge) || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return 0f;
            float restored = Math.Max(0f, Math.Min(MaximumHealthAt(edge) - HealthAt(edge), amount));
            health[edge] = HealthAt(edge) + restored;
            return restored;
        }
        // Save restoration is not a creature attack; immunity must not erase saved damage.
        internal bool RestoreHealth(FenceEdge edge, float value)
        {
            if (!HasFence(edge) || value <= 0f || float.IsNaN(value) || float.IsInfinity(value)) return false;
            health[edge] = Math.Min(MaximumHealthAt(edge), value);
            return true;
        }
        // Closed gates contain creatures, but provide an authorized staff/path connection.
        public bool BlocksPath(FenceEdge edge) => HasFence(edge) && !IsGate(edge);
        public bool TrySetGate(FenceEdge edge)
        {
            if(grid.Highwalks.Uses(edge))return false;
            if (!HasFence(edge) || HasWindow(edge) || !gates.Add(edge)) return false;
            Revision++;
            return true;
        }
        public bool TryRemoveGate(FenceEdge edge)
        {
            // Staff access changes, but the same damaged or intact barrier stays in place.
            if (!gates.Remove(edge)) return false;
            Revision++;
            return true;
        }
        public bool TryAdd(FenceEdge edge, FenceKind kind = FenceKind.Wooden)
        {
            if (!Contains(edge) || !edges.Add(edge)) return false;
            kinds.Add(edge, kind);
            health.Add(edge, Rules.For(kind).maximumHealth);
            Revision++;
            return true;
        }
        public bool TrySetKind(FenceEdge edge, FenceKind kind)
        {
            if (!HasFence(edge) || KindAt(edge) == kind) return false;
            kinds[edge] = kind;
            health[edge] = Rules.For(kind).maximumHealth;
            Revision++;
            return true;
        }
        public bool TryRemove(FenceEdge edge)
        {
            if (!edges.Remove(edge)) return false;
            gates.Remove(edge);
            windows.Remove(edge);
            kinds.Remove(edge);
            health.Remove(edge);
            Revision++;
            Opened?.Invoke(edge);
            return true;
        }

        public FenceEdge NearestEdge(Vector3 position)
        {
            double x = (position.x - grid.Origin.x) / grid.CellSize;
            double z = (position.z - grid.Origin.z) / grid.CellSize;
            int nx = (int)Math.Round(x, MidpointRounding.AwayFromZero);
            int nz = (int)Math.Round(z, MidpointRounding.AwayFromZero);
            if (Math.Abs(z - nz) <= Math.Abs(x - nx))
                return new FenceEdge(new Vector2Int(Math.Max(0, Math.Min(grid.Width - 1, (int)Math.Floor(x))), nz), true);
            return new FenceEdge(new Vector2Int(nx, Math.Max(0, Math.Min(grid.Depth - 1, (int)Math.Floor(z)))), false);
        }

        public Vector3 Center(FenceEdge edge)
        {
            var p=grid.Origin+new Vector3((edge.Start.x+(edge.AlongX?.5f:0))*grid.CellSize,0,
                (edge.Start.y+(edge.AlongX?0:.5f))*grid.CellSize);
            p.y=grid.FenceSupportHeight(edge,p,KindAt(edge));return p;
        }

        public bool WouldSplitPath(FenceEdge edge) => grid.ContentAt(edge.CellA) == BuildCellContent.Path
            && grid.ContentAt(edge.CellB) == BuildCellContent.Path;

        public bool WouldConnectAcrossFence(Vector2Int cell)
        {
            foreach (FenceEdge edge in new[] { new FenceEdge(cell, true), new FenceEdge(cell, false),
                new FenceEdge(cell + Vector2Int.up, true), new FenceEdge(cell + Vector2Int.right, false) })
            {
                Vector2Int neighbor = edge.CellA == cell ? edge.CellB : edge.CellA;
                if (BlocksPath(edge) && grid.ContentAt(neighbor) == BuildCellContent.Path) return true;
            }
            return false;
        }
    }
}
