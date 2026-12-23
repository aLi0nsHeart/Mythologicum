using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Ordinary guests use paths and staff gates; frightened guests can run across clear ground.</summary>
    public sealed class VisitorNavigation
    {
        private static readonly Vector2Int[] Directions =
            { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
        private readonly SquareBuildGrid grid;
        private readonly FenceLayout fences;
        private readonly Predicate<Vector2Int> clear;
        private readonly bool cacheConnections;
        private byte[] pathConnections, groundConnections;
        private int cachedGridRevision = -1, cachedFenceRevision = -1;
        private int[] searchQueue, searchVisited;
        private int searchStamp;

        public VisitorNavigation(SquareBuildGrid grid, FenceLayout fences, Predicate<Vector2Int> clear = null,
            bool cacheConnections = false)
        {
            this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
            this.fences = fences ?? throw new ArgumentNullException(nameof(fences));
            this.clear = clear;
            // Opt in only when physical changes are reported through grid.NotifyPhysicalChange.
            // Standalone callers with arbitrary mutable predicates keep uncached semantics.
            this.cacheConnections = cacheConnections;
        }

        public bool IsWalkable(Vector2Int cell, bool allowGround = false) => grid.Contains(cell)
            && grid.PathKindAt(cell)!=PathKind.StaffOnly
            && (grid.Highwalks.Contains(cell)||grid.Tunnels.Contains(cell)||grid.GroundWalkable(cell,!allowGround))
            && grid.ContentAt(cell) != BuildCellContent.Building
            && (allowGround || grid.ContentAt(cell) == BuildCellContent.Path)
            && (grid.Highwalks.Contains(cell)||grid.Tunnels.Contains(cell)||clear == null || clear(cell));

        public bool CanCross(Vector2Int from, Vector2Int to, bool allowGround = false)
        {
            if (Distance(from, to) != 1 || !IsWalkable(from, allowGround) || !IsWalkable(to, allowGround)) return false;
            if(grid.Highwalks.Contains(from)||grid.Highwalks.Contains(to))return grid.Highwalks.CanCross(from,to);
            if(grid.Tunnels.Contains(from)||grid.Tunnels.Contains(to))return grid.Tunnels.CanCross(from,to);
            FenceEdge edge = from.x != to.x
                ? new FenceEdge(new Vector2Int(Math.Max(from.x, to.x), from.y), false)
                : new FenceEdge(new Vector2Int(from.x, Math.Max(from.y, to.y)), true);
            // Panic never opens a physical barrier. Normal path travel can use authorized gates.
            return allowGround ? !fences.HasFence(edge) : !fences.BlocksPath(edge);
        }

        public List<Vector2Int> FindPath(Vector2Int start, Vector2Int goal, bool allowGround = false) =>
            ConstructionRouteFinder.Find(start, goal, cell => Neighbors(cell, allowGround),
                cell => IsWalkable(cell, allowGround), Distance,
                (from,to)=>grid.Tunnels.Contains(from)||grid.Tunnels.Contains(to)?1f:grid.MovementCost(from,to));

        public List<Vector2Int> Reachable(Vector2Int start, bool allowGround = false)
        {
            var result = new List<Vector2Int>();
            FillReachable(start, allowGround, result);
            return result;
        }

        /// <summary>Same ordered BFS, using one map-sized workspace shared by synchronous guest decisions.</summary>
        internal void FillReachable(Vector2Int start, bool allowGround, List<Vector2Int> result)
        {
            result.Clear();
            if (!IsWalkable(start, allowGround)) return;
            int capacity = checked(grid.Width * grid.Depth);
            if (searchQueue == null) { searchQueue = new int[capacity]; searchVisited = new int[capacity]; }
            if (searchStamp == int.MaxValue) { Array.Clear(searchVisited, 0, capacity); searchStamp = 0; }
            int stamp = ++searchStamp, head = 0, tail = 0, first = Index(start);
            searchQueue[tail++] = first; searchVisited[first] = stamp;
            while (head < tail)
            {
                int index = searchQueue[head++];
                var cell = new Vector2Int(index % grid.Width, index / grid.Width); result.Add(cell);
                int connections = cacheConnections ? Connections(cell, allowGround) : 0;
                for (int direction = 0; direction < Directions.Length; direction++)
                {
                    Vector2Int next = cell + Directions[direction];
                    if (!grid.Contains(next)) continue;
                    int nextIndex = Index(next);
                    if (searchVisited[nextIndex] == stamp) continue;
                    if (cacheConnections ? (connections & (1 << direction)) == 0 : !CanCross(cell, next, allowGround)) continue;
                    searchVisited[nextIndex] = stamp; searchQueue[tail++] = nextIndex;
                }
            }
        }

        private IEnumerable<Vector2Int> Neighbors(Vector2Int cell, bool allowGround)
        {
            int connections = cacheConnections ? Connections(cell, allowGround) : 0;
            for (int direction = 0; direction < Directions.Length; direction++)
            {
                Vector2Int next = cell + Directions[direction];
                if (cacheConnections ? (connections & (1 << direction)) != 0 : CanCross(cell, next, allowGround)) yield return next;
            }
        }
        /// <summary>Explicit invalidation for an opted-in caller whose physical-clearance predicate changes.</summary>
        public void Invalidate() { cachedGridRevision = cachedFenceRevision = -1; }
        private int Index(Vector2Int cell) => cell.y * grid.Width + cell.x;
        private int Connections(Vector2Int cell, bool allowGround)
        {
            if (!grid.Contains(cell)) return 0;
            if (cachedGridRevision != grid.Revision || cachedFenceRevision != fences.Revision) {
                if (pathConnections != null) Array.Clear(pathConnections, 0, pathConnections.Length);
                if (groundConnections != null) Array.Clear(groundConnections, 0, groundConnections.Length);
                cachedGridRevision = grid.Revision; cachedFenceRevision = fences.Revision;
            }
            int capacity = checked(grid.Width * grid.Depth);
            if (allowGround && groundConnections == null) groundConnections = new byte[capacity];
            if (!allowGround && pathConnections == null) pathConnections = new byte[capacity];
            var entries = allowGround ? groundConnections : pathConnections;
            int index = Index(cell), mask = entries[index];
            if ((mask & 16) != 0) return mask;
            mask = 16; // Upper bit distinguishes a fully blocked cell from an unsampled cell.
            for (int direction = 0; direction < Directions.Length; direction++)
                if (CanCross(cell, cell + Directions[direction], allowGround)) mask |= 1 << direction;
            entries[index] = (byte)mask;
            return mask;
        }
        private static int Distance(Vector2Int from, Vector2Int to) => Math.Abs(from.x - to.x) + Math.Abs(from.y - to.y);
    }
}
