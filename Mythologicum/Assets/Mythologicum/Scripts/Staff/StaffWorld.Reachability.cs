using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class StaffWorld
    {
        private sealed class ReachabilityEntry
        {
            internal StaffNavigation Navigation;
            internal Vector2Int Start;
            internal bool PathsOnly, Valid;
            internal long Used;
            internal readonly List<Vector2Int> Cells = new List<Vector2Int>();
            internal readonly HashSet<Vector2Int> Visited = new HashSet<Vector2Int>();
        }
        private readonly List<ReachabilityEntry> reachabilityEntries = new List<ReachabilityEntry>();
        private long reachabilityUse;
        private void InvalidateWorkReachability()
        { foreach (var entry in reachabilityEntries) entry.Valid = false; }
        private ReachabilityEntry WorkReachability(StaffNavigation navigation, Vector2Int start, bool pathsOnly)
        {
            int capacity = Mathf.Clamp(tuning.reachabilityCacheEntries, 1, 64);
            int count = Mathf.Min(capacity, reachabilityEntries.Count);
            ReachabilityEntry reuse = null;
            for (int i = 0; i < count; i++)
            {
                var entry = reachabilityEntries[i];
                if (entry.Valid && entry.Navigation == navigation && entry.Start == start && entry.PathsOnly == pathsOnly)
                { entry.Used = ++reachabilityUse; return entry; }
                if (reuse == null || !entry.Valid || reuse.Valid && entry.Used < reuse.Used) reuse = entry;
            }
            if (count < capacity && (reuse == null || reuse.Valid)) { reuse = new ReachabilityEntry(); reachabilityEntries.Add(reuse); }
            navigation.FillReachable(start, pathsOnly, reuse.Cells, workPending, reuse.Visited);
            reuse.Navigation = navigation; reuse.Start = start; reuse.PathsOnly = pathsOnly; reuse.Valid = true;
            reuse.Used = ++reachabilityUse; return reuse;
        }
    }
}
