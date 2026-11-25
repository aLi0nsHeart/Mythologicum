using System;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Editor Play-mode tools. Session state is never loaded from a player save.</summary>
    public static class DeveloperMode
    {
        public static bool Available
        {
            get
            {
#if UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        private static bool enabled;
        public static bool Enabled => Available && enabled;
        public static event Action<bool> Changed;

        public static void SetEnabled(bool value)
        {
            bool next = Available && value;
            if (enabled == next) return;
            enabled = next;
            Changed?.Invoke(next);
        }

        public static void Toggle() => SetEnabled(!Enabled);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            enabled = false;
            Changed = null;
        }
    }
}
