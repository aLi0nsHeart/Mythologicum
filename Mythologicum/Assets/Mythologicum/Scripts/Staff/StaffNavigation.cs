using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Employees use clear ground and authorized staff gates; patrols can be limited to paths.</summary>
    public sealed class StaffNavigation
    {
        private static readonly Vector2Int[] Directions =
            { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
        private readonly SquareBuildGrid grid;
        private readonly FenceLayout fences;
        private readonly Predicate<Vector2Int> clear;
        private readonly CreatureNavigation sight;
        private readonly Func<bool> swimmingUnlocked;
        private readonly bool waterOnly;

        public StaffNavigation(SquareBuildGrid grid, FenceLayout fences, Predicate<Vector2Int> clear = null, Func<bool> swimmingUnlocked = null, bool waterOnly = false)
        {
            this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
            this.fences = fences ?? throw new ArgumentNullException(nameof(fences));
            this.clear = clear;
            this.swimmingUnlocked = swimmingUnlocked;
            this.waterOnly = waterOnly;
            sight = new CreatureNavigation(grid, fences, clear);
        }

        public bool IsWalkable(Vector2Int cell, bool pathsOnly = false) => grid.Contains(cell)
            && (!waterOnly && (grid.Highwalks.Contains(cell)||grid.GroundWalkable(cell,pathsOnly)) || !pathsOnly && swimmingUnlocked?.Invoke() == true && grid.Habitat.IsWater(cell))
            && grid.ContentAt(cell) != BuildCellContent.Building
            && (!pathsOnly || grid.ContentAt(cell) == BuildCellContent.Path)
            && (grid.Highwalks.Contains(cell)||clear == null || clear(cell));

        public bool CanCross(Vector2Int from, Vector2Int to, bool pathsOnly = false)
        {
            if (Distance(from,to) != 1 || !IsWalkable(from,pathsOnly) || !IsWalkable(to,pathsOnly)) return false;
            if(grid.Highwalks.Contains(from)||grid.Highwalks.Contains(to))return grid.Highwalks.CanCross(from,to);
            FenceEdge edge = from.x != to.x
                ? new FenceEdge(new Vector2Int(Math.Max(from.x,to.x),from.y),false)
                : new FenceEdge(new Vector2Int(from.x,Math.Max(from.y,to.y)),true);
            bool fromWater = grid.Habitat.IsWater(from), toWater = grid.Habitat.IsWater(to);
            // Crossing a tank bank uses the ladder at a staff gate, never a glass wall or cliff.
            if (fromWater != toWater) return swimmingUnlocked?.Invoke() == true
                && fences.HasFence(edge) && fences.IsGate(edge) && fences.KindAt(edge) == FenceKind.Aquarium;
            if (!fromWater && !grid.CanTraverse(from,to,pathsOnly)) return false;
            return !fences.HasFence(edge) || fences.IsGate(edge);
        }

        public List<Vector2Int> FindPath(Vector2Int start, Vector2Int goal, bool pathsOnly = false) =>
            ConstructionRouteFinder.Find(start,goal,cell => Neighbors(cell,pathsOnly),
                cell => IsWalkable(cell,pathsOnly),Distance,
                (from,to) => grid.Habitat.IsWater(from) || grid.Habitat.IsWater(to) ? 1f : grid.MovementCost(from,to));

        public List<Vector2Int> Reachable(Vector2Int start, bool pathsOnly = false)
        {
            var result = new List<Vector2Int>();
            FillReachable(start, pathsOnly, result, new Queue<Vector2Int>(), new HashSet<Vector2Int>());
            return result;
        }

        /// <summary>Fills caller-owned scratch buffers in the same BFS order as Reachable.</summary>
        internal void FillReachable(Vector2Int start, bool pathsOnly, List<Vector2Int> result,
            Queue<Vector2Int> pending, HashSet<Vector2Int> visited)
        {
            result.Clear(); pending.Clear(); visited.Clear();
            if (!IsWalkable(start,pathsOnly)) return;
            visited.Add(start); pending.Enqueue(start);
            while (pending.Count > 0)
            {
                Vector2Int cell = pending.Dequeue(); result.Add(cell);
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = cell + direction;
                    if (!CanCross(cell, next, pathsOnly)) continue;
                    if (visited.Add(next)) pending.Enqueue(next);
                }
            }
        }

        public bool HasLineOfSight(Vector2Int start, Vector2Int end) => sight.HasLineOfSight(start,end);
        /// <summary>Unlike observing an exhibit, a shot must not cross a fence or closed gate.</summary>
        public bool HasClearShot(Vector2Int start, Vector2Int end)
        {
            if (!HasLineOfSight(start,end)) return false;
            int dx=end.x-start.x, dy=end.y-start.y;
            int nx=Math.Abs(dx), ny=Math.Abs(dy), sx=Math.Sign(dx), sy=Math.Sign(dy), ix=0, iy=0;
            Vector2Int cell=start;
            while (ix<nx || iy<ny)
            {
                long crossing=(1L+2L*ix)*ny-(1L+2L*iy)*nx;
                if (crossing==0)
                {
                    Vector2Int horizontal=cell+new Vector2Int(sx,0), vertical=cell+new Vector2Int(0,sy);
                    Vector2Int diagonal=cell+new Vector2Int(sx,sy);
                    if (!ShotEdgeOpen(cell,horizontal) || !ShotEdgeOpen(cell,vertical)
                        || !ShotEdgeOpen(horizontal,diagonal) || !ShotEdgeOpen(vertical,diagonal)) return false;
                    cell=diagonal; ix++; iy++;
                }
                else if (crossing<0)
                {
                    Vector2Int next=cell+new Vector2Int(sx,0);
                    if (!ShotEdgeOpen(cell,next)) return false;
                    cell=next; ix++;
                }
                else
                {
                    Vector2Int next=cell+new Vector2Int(0,sy);
                    if (!ShotEdgeOpen(cell,next)) return false;
                    cell=next; iy++;
                }
            }
            return true;
        }
        private bool ShotEdgeOpen(Vector2Int from,Vector2Int to)
        {
            var edge=from.x!=to.x ? new FenceEdge(new Vector2Int(Math.Max(from.x,to.x),from.y),false)
                : new FenceEdge(new Vector2Int(from.x,Math.Max(from.y,to.y)),true);
            return !fences.HasFence(edge);
        }
        private IEnumerable<Vector2Int> Neighbors(Vector2Int cell,bool pathsOnly)
        {
            foreach (Vector2Int direction in Directions)
            {
                Vector2Int next = cell + direction;
                if (CanCross(cell,next,pathsOnly)) yield return next;
            }
        }
        private static int Distance(Vector2Int a,Vector2Int b) => Math.Abs(a.x-b.x)+Math.Abs(a.y-b.y);
    }
}
