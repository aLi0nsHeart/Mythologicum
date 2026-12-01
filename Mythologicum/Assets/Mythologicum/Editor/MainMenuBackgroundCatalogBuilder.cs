using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Mythologicum.Editor
{
    /// <summary>Includes folder contents in player builds without runtime filesystem or Editor dependencies.</summary>
    [InitializeOnLoad]
    public sealed class MainMenuBackgroundCatalogBuilder : AssetPostprocessor, IPreprocessBuildWithReport
    {
        private static bool queued;
        public int callbackOrder => -1000;

        static MainMenuBackgroundCatalogBuilder() => Schedule();

        private static bool IsBackgroundPath(string path) => path == MainMenuBackgroundCatalog.SourceFolder
            || path.StartsWith(MainMenuBackgroundCatalog.SourceFolder + "/", StringComparison.Ordinal);

        private void OnPreprocessTexture()
        {
            if (!IsBackgroundPath(assetPath) || !assetImporter.importSettingsMissing) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.sRGBTexture = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] previous)
        {
            if (imported.Any(IsBackgroundPath) || deleted.Any(IsBackgroundPath)
                || moved.Any(IsBackgroundPath) || previous.Any(IsBackgroundPath)
                || deleted.Contains(MainMenuBackgroundCatalog.AssetPath)) Schedule();
        }

        private static void Schedule()
        {
            if (queued) return;
            queued = true;
            EditorApplication.delayCall += RebuildWhenReady;
        }

        private static void RebuildWhenReady()
        {
            queued = false;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Schedule(); return; }
            Rebuild();
        }

        public void OnPreprocessBuild(BuildReport report) => Rebuild();

        /// <summary>Idempotent; saving only changed references avoids import loops and asset churn.</summary>
        public static void Rebuild()
        {
            var images = AssetDatabase.IsValidFolder(MainMenuBackgroundCatalog.SourceFolder)
                ? AssetDatabase.FindAssets("t:Texture2D", new[] { MainMenuBackgroundCatalog.SourceFolder })
                    .Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(path => path, StringComparer.Ordinal)
                    .Select(AssetDatabase.LoadAssetAtPath<Texture2D>).Where(image => image != null).ToArray()
                : Array.Empty<Texture2D>();
            var catalog = AssetDatabase.LoadAssetAtPath<MainMenuBackgroundCatalog>(MainMenuBackgroundCatalog.AssetPath);
            if (catalog == null)
            {
                EnsureFolder("Assets/Mythologicum/UI/Resources");
                catalog = ScriptableObject.CreateInstance<MainMenuBackgroundCatalog>();
                catalog.name = MainMenuBackgroundCatalog.ResourceName;
                catalog.images = images;
                AssetDatabase.CreateAsset(catalog, MainMenuBackgroundCatalog.AssetPath);
                return;
            }
            if (catalog.images != null && catalog.images.SequenceEqual(images)) return;
            catalog.images = images;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
