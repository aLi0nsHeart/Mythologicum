using System;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Compare a hierarchy suffix without building a path string or visiting unrelated ancestors.</summary>
    internal static class UIHierarchyMatch
    {
        internal static bool Matches(Transform target, string targetName, string wanted, StringComparison comparison)
        {
            if (wanted.IndexOf('/') < 0) return string.Equals(targetName, wanted, comparison);
            int remaining = wanted.Length;
            for (var part = target; part != null; part = part.parent)
            {
                string name = part == target ? targetName : part.name;
                int count = Math.Min(name.Length, remaining);
                if (string.Compare(name, name.Length - count, wanted, remaining - count, count, comparison) != 0) return false;
                remaining -= count;
                // Names themselves can contain slashes. Preserve the old joined-path
                // suffix rules, including a suffix starting inside such a name.
                if (remaining == 0) return name.Length == count || name[name.Length - count - 1] == '/';
                if (wanted[remaining - 1] != '/') return false;
                remaining--;
            }
            return false;
        }
    }
}
