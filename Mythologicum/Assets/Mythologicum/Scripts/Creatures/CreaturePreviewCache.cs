using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Mythologicum
{
    /// <summary>One still pair per visual variant. Size is the visible side view in world metres.</summary>
    public sealed class CreaturePreview
    {
        public Texture2D Portrait { get; }
        private Sprite portraitIcon;
        // The construction ribbon uses Image. Share the profile texture without a CPU copy.
        internal Sprite PortraitIcon
        {
            get
            {
                if (portraitIcon == null && Portrait != null)
                    portraitIcon = Sprite.Create(Portrait, new Rect(0, 0, Portrait.width, Portrait.height),
                        new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
                return portraitIcon;
            }
        }
        public Texture2D Silhouette { get; }
        public Vector2 Size { get; }
        internal CreaturePreview(Texture2D portrait, Texture2D silhouette, Vector2 size)
        { Portrait = portrait; Silhouette = silhouette; Size = size; }

        internal void Release()
        {
            if (portraitIcon != null) Object.Destroy(portraitIcon);
            if (Portrait != null) Object.Destroy(Portrait);
            if (Silhouette != null) Object.Destroy(Silhouette);
        }
    }

    public static class CreaturePreviewCache
    {
        private static readonly Dictionary<(string, int), CreaturePreview> images = new Dictionary<(string, int), CreaturePreview>();
        public static Texture2D Human { get; private set; }
        public static Vector2 HumanSize { get; private set; }
        private const float ReferenceHeight = 1.8f;

        public static bool TryGet(CreatureDefinition definition, out CreaturePreview image, int variant = 0)
        {
            image = null;
            return definition != null && images.TryGetValue((definition.name, variant), out image);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Initialize()
        {
            Clear();
            Application.quitting -= Clear;
            Application.quitting += Clear;
        }

        private static void Clear()
        {
            foreach (var image in images.Values) image.Release();
            images.Clear();
            if (Human != null) Object.Destroy(Human);
            Human = null;
        }

        internal static IEnumerator Prepare(CreatureWorld world, CreatureDefinition[] species, PeopleDefinition people)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            if (Human != null && Array.TrueForAll(species, d => d == null || images.ContainsKey((d.name, d.VisualVariantCount-1)))) yield break;
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var shader = Resources.Load<Shader>("CreaturePreview");
            if (shader == null || !shader.isSupported) yield break;
            var adult = people != null && people.adultVisitors != null
                ? Array.Find(people.adultVisitors, item => item != null) : null;
            double activeMs = 0;
            int frames = 1;
            using (var studio = new CreaturePreviewStudio(shader))
            {
                if (Human == null && adult != null)
                {
                    try
                    {
                        Human = studio.Reference(adult, out var dimensions);
                        HumanSize = dimensions * (ReferenceHeight / dimensions.y);
                    }
                    catch (Exception error) { Debug.LogWarning("Human silhouette unavailable. " + error.Message); }
                }
                foreach (var definition in species)
                for (int variant = 0; definition != null && variant < definition.VisualVariantCount; variant++)
                {
                    var key = (definition.name, variant);
                    if (images.ContainsKey(key)) continue;
                    try { images.Add(key, studio.Capture(world, definition, variant)); }
                    catch (Exception error)
                    {
                        // A missing model must never stop the park from opening.
                        Debug.LogWarning($"Preview unavailable for {definition.name}. {error.Message}", definition);
                    }
                    if (timer.ElapsedMilliseconds < 6) continue;
                    activeMs += timer.Elapsed.TotalMilliseconds;
                    yield return null;
                    timer.Restart();
                    frames++;
                }
            }
#if UNITY_EDITOR
            Debug.Log($"[Creature previews] {images.Count} models. {activeMs + timer.Elapsed.TotalMilliseconds:F1} ms of preparation across {frames} loading frames.");
#endif
        }
    }
}
