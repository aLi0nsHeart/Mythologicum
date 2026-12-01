using System;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Build-safe references collected automatically from the designer's background folder.</summary>
    public sealed class MainMenuBackgroundCatalog : ScriptableObject
    {
        public const string SourceFolder = "Assets/Mythologicum/UI/MainMenuBackgrounds";
        public const string ResourceName = "MainMenuBackgroundCatalog";
        public const string AssetPath = "Assets/Mythologicum/UI/Resources/MainMenuBackgroundCatalog.asset";

        [Tooltip("Generated from MainMenuBackgrounds. Add or remove images in that folder instead of editing this list.")]
        public Texture2D[] images = Array.Empty<Texture2D>();

        private static MainMenuBackgroundCatalog fallback;
        public static MainMenuBackgroundCatalog Current
        {
            get
            {
                var catalog = Resources.Load<MainMenuBackgroundCatalog>(ResourceName);
                if (catalog != null) return catalog;
                if (fallback == null)
                {
                    fallback = CreateInstance<MainMenuBackgroundCatalog>();
                    fallback.hideFlags = HideFlags.HideAndDontSave;
                }
                return fallback;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => fallback = null;
    }
}
