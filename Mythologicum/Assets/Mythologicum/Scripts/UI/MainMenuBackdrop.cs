using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    [Serializable]
    public sealed class MainMenuBackgroundAppearance
    {
        [Tooltip("Time an image remains fully visible before the next image fades in.")]
        [Min(0.1f)] public float holdSeconds = 12f;
        [Min(0f)] public float crossfadeSeconds = 2f;
        [Tooltip("Soft blur radius in screen pixels. Zero leaves the photographs sharp.")]
        [Range(0f, 12f)] public float blurRadiusPixels = 3f;
        [Tooltip("Maximum gentle drift as a fraction of the visible image. Movement stays inside the image edges.")]
        [Range(0f, .08f)] public float panFraction = .012f;
        [Min(1f)] public float minimumZoom = 1.04f;
        [Min(1f)] public float maximumZoom = 1.07f;
        [Tooltip("Duration of a complete gentle background drift. Larger values move more slowly.")]
        [Min(1f)] public float motionCycleSeconds = 96f;
        [Range(0f, 1f)] public float darken = .12f;
        public Color tint = Color.white;
        [Tooltip("Optional image used only when the MainMenuBackgrounds folder has no images.")]
        public Texture2D fallback;
    }

    /// <summary>Two lightweight, softly blurred image layers; no readable textures or render-target copies.</summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuBackdrop : MonoBehaviour
    {
        private static readonly int BlurStep = Shader.PropertyToID("_BlurStep");
        private readonly List<Texture2D> images = new List<Texture2D>();
        private RectTransform area;
        private Canvas canvas;
        private RawImage current, incoming;
        private Image shade;
        private Material currentMaterial, incomingMaterial;
        private MainMenuBackgroundAppearance appearance;
        private double began;
        public int CurrentImageIndex { get; private set; }
        public int NextImageIndex { get; private set; }
        public float TransitionAlpha { get; private set; }
        public int ImageCount => images.Count;

        public static MainMenuBackdrop Attach(RectTransform parent, MainMenuBackgroundAppearance settings)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            var go = new GameObject("Main menu backgrounds", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false); Stretch(rect); rect.SetAsFirstSibling();
            var result = go.AddComponent<MainMenuBackdrop>();
            result.Initialize(rect, settings ?? new MainMenuBackgroundAppearance());
            return result;
        }

        private static void Stretch(RectTransform target)
        {
            target.anchorMin = Vector2.zero; target.anchorMax = Vector2.one;
            target.offsetMin = target.offsetMax = Vector2.zero;
        }

        private void Initialize(RectTransform target, MainMenuBackgroundAppearance settings)
        {
            area = target; canvas = GetComponentInParent<Canvas>(); appearance = settings;
            var catalog = MainMenuBackgroundCatalog.Current;
            if (catalog != null && catalog.images != null)
                foreach (var texture in catalog.images) if (texture != null) images.Add(texture);
            if (images.Count == 0 && appearance.fallback != null) images.Add(appearance.fallback);
            var backing = new GameObject("Background fallback colour", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            backing.transform.SetParent(area, false); Stretch((RectTransform)backing.transform);
            var fill = backing.GetComponent<Image>(); fill.color = new Color(.075f, .06f, .05f); fill.raycastTarget = false;
            UIThemeElement.Mark(backing, UIThemeRole.Ignore);
            var shader = Resources.Load<Shader>("UI/MainMenuBackdropBlur");
            current = CreateLayer("Current background", shader, out currentMaterial);
            incoming = CreateLayer("Incoming background", shader, out incomingMaterial);
            var dim = new GameObject("Background dimming", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dim.transform.SetParent(area, false); Stretch((RectTransform)dim.transform);
            shade = dim.GetComponent<Image>(); shade.raycastTarget = false;
            UIThemeElement.Mark(dim, UIThemeRole.Ignore);
            began = Time.unscaledTimeAsDouble;
            Refresh();
        }

        private RawImage CreateLayer(string name, Shader shader, out Material material)
        {
            var layer = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            layer.transform.SetParent(area, false); Stretch((RectTransform)layer.transform);
            var graphic = layer.GetComponent<RawImage>(); graphic.raycastTarget = false;
            material = shader != null ? new Material(shader) { hideFlags = HideFlags.HideAndDontSave } : null;
            graphic.material = material;
            UIThemeElement.Mark(layer, UIThemeRole.Ignore);
            return graphic;
        }

        private void Update() => Refresh();

        private void Refresh()
        {
            if (area == null || appearance == null) return;
            shade.color = new Color(0, 0, 0, Mathf.Clamp01(appearance.darken));
            current.enabled = images.Count > 0;
            incoming.enabled = images.Count > 1;
            if (images.Count == 0) { TransitionAlpha = 0; return; }
            double elapsed = Math.Max(0, Time.unscaledTimeAsDouble - began);
            double hold = Math.Max(.1, appearance.holdSeconds), fade = Math.Max(0, appearance.crossfadeSeconds);
            double cycleLength = hold + fade;
            double cycle = Math.Floor(elapsed / cycleLength), withinCycle = elapsed - cycle * cycleLength;
            CurrentImageIndex = images.Count > 1 ? (int)(cycle % images.Count) : 0;
            NextImageIndex = images.Count > 1 ? (CurrentImageIndex + 1) % images.Count : 0;
            TransitionAlpha = images.Count > 1 && fade > 0
                ? Mathf.SmoothStep(0, 1, (float)((withinCycle - hold) / fade)) : 0;
            incoming.enabled = images.Count > 1 && TransitionAlpha > 0;
            Paint(current, currentMaterial, images[CurrentImageIndex], 1, elapsed, CurrentImageIndex);
            if (images.Count > 1) Paint(incoming, incomingMaterial, images[NextImageIndex], TransitionAlpha, elapsed, NextImageIndex);
        }

        private void Paint(RawImage layer, Material material, Texture2D texture, float alpha, double elapsed, int imageIndex)
        {
            if (texture == null) { layer.enabled = false; return; }
            if (layer.texture != texture) layer.texture = texture;
            Color tint = appearance.tint; tint.a *= alpha; layer.color = tint;
            float width = Mathf.Max(1f, area.rect.width), height = Mathf.Max(1f, area.rect.height);
            float viewportAspect = width / height, imageAspect = (float)texture.width / Mathf.Max(1, texture.height);
            float minimumZoom = Mathf.Max(1f, appearance.minimumZoom);
            float maximumZoom = Mathf.Max(minimumZoom, appearance.maximumZoom);
            // A continuous phase for each photograph avoids a pan/zoom restart at the end of its crossfade.
            double motionCycle = Math.Max(1f, appearance.motionCycleSeconds);
            float phase = (float)(elapsed / motionCycle) * (Mathf.PI * 2f) + imageIndex * 1.618034f;
            float zoom = Mathf.Lerp(minimumZoom, maximumZoom, .5f + .5f * Mathf.Sin(phase * .73f));
            float visibleWidth = Mathf.Min(1f, viewportAspect / imageAspect) / zoom;
            float visibleHeight = Mathf.Min(1f, imageAspect / viewportAspect) / zoom;
            float xMargin = (1f - visibleWidth) * .5f, yMargin = (1f - visibleHeight) * .5f;
            float pan = Mathf.Clamp(appearance.panFraction, 0, .08f);
            float x = xMargin + Mathf.Sin(phase) * Mathf.Min(xMargin, visibleWidth * pan);
            float y = yMargin + Mathf.Cos(phase * .81f) * Mathf.Min(yMargin, visibleHeight * pan);
            layer.uvRect = new Rect(x, y, visibleWidth, visibleHeight);
            if (material != null)
            {
                float scale = canvas != null ? Mathf.Max(.001f, canvas.rootCanvas.scaleFactor) : 1f;
                float radius = Mathf.Clamp(appearance.blurRadiusPixels, 0, 12);
                material.SetVector(BlurStep, new Vector4(visibleWidth * radius / (width * scale), visibleHeight * radius / (height * scale), 0, 0));
            }
        }

        private void OnDestroy()
        {
            Release(currentMaterial); Release(incomingMaterial);
        }

        private static void Release(UnityEngine.Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target); else DestroyImmediate(target);
        }
    }
}
