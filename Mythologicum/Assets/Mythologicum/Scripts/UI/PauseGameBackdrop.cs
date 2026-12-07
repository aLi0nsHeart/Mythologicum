using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>A frozen, GPU-only view of the current park, softly blurred behind the pause controls.</summary>
    [DisallowMultipleComponent]
    public sealed class PauseGameBackdrop : MonoBehaviour
    {
        private readonly BackdropGaussianBlur blur = new BackdropGaussianBlur();
        private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
        private readonly List<CanvasState> canvasStates = new List<CanvasState>();
        private struct CanvasState
        {
            public Canvas canvas;
            public Camera camera;
            public RenderMode mode;
            public float distance;
        }
        private RectTransform area;
        private Canvas canvas;
        private RawImage image;
        private Image shade;
        private bool blurDirty;
        private RenderTexture captured;
        private float radius;
        public RenderTexture CapturedTexture => captured;
        public bool HasCapture => captured != null && captured.IsCreated();
        public int CaptureCount { get; private set; }

        public static PauseGameBackdrop Attach(RectTransform parent)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            var go = new GameObject("Paused game background", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false); Stretch(rect); rect.SetAsFirstSibling();
            var result = go.AddComponent<PauseGameBackdrop>();
            result.area = rect; result.canvas = go.GetComponentInParent<Canvas>();
            var picture = new GameObject("Frozen park", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            picture.transform.SetParent(rect, false); Stretch((RectTransform)picture.transform);
            result.image = picture.GetComponent<RawImage>(); result.image.raycastTarget = false; result.image.enabled = false;
            UIThemeElement.Mark(picture, UIThemeRole.Ignore);
            var dimming = new GameObject("Paused park dimming", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dimming.transform.SetParent(rect, false); Stretch((RectTransform)dimming.transform);
            result.shade = dimming.GetComponent<Image>(); result.shade.raycastTarget = false;
            result.shade.color = new Color(0, 0, 0, .2f);
            UIThemeElement.Mark(dimming, UIThemeRole.Ignore);
            return result;
        }

        private static void Stretch(RectTransform target)
        {
            target.anchorMin = Vector2.zero; target.anchorMax = Vector2.one;
            target.offsetMin = target.offsetMax = Vector2.zero;
        }

        /// <summary>Pause captures omit the HUD. Other modals can request a reusable capture including the interface.</summary>
        public bool Capture(Camera gameplayCamera, float blurRadiusPixels, float darken, int maxCaptureHeight,
            bool includeInterface = false)
        {
            if (!includeInterface) Clear();
            radius = Mathf.Max(0, blurRadiusPixels);
            if (shade != null) shade.color = new Color(0, 0, 0, Mathf.Clamp01(darken));
            if (gameplayCamera == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return false;
            var request = new UniversalRenderPipeline.SingleCameraRequest();
            if (!RenderPipeline.SupportsRenderRequest(gameplayCamera, request)) return false;

            int limit = Mathf.Max(1, SystemInfo.maxTextureSize);
            int sourceHeight = Mathf.Max(1, gameplayCamera.pixelHeight);
            int height = Mathf.Min(sourceHeight, maxCaptureHeight > 0 ? maxCaptureHeight : sourceHeight, limit);
            float aspect = Mathf.Max(.001f, gameplayCamera.aspect);
            int width = Mathf.Max(1, Mathf.RoundToInt(height * aspect));
            if (width > limit) { width = limit; height = Mathf.Max(1, Mathf.RoundToInt(width / aspect)); }
            // A cached pause/save preview captures the unblurred scene once. Do not
            // run the live modal effect again inside this separate render request.
            LiveGameBackdrop.BeginSnapshot();
            var previousTarget = gameplayCamera.targetTexture;
            var previousActive = RenderTexture.active;
            try
            {
                if (captured != null && (captured.width != width || captured.height != height)) Clear();
                if (captured == null) captured = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = "Frozen paused park", hideFlags = HideFlags.HideAndDontSave,
                    useMipMap = false, autoGenerateMips = false, antiAliasing = 1,
                    filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                if (!captured.IsCreated() && !captured.Create()) { Clear(); return false; }
                // Camera-space and world-space UI can render into camera requests. Suppress
                // those canvases only for this synchronous request and restore every one.
                foreach (var target in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (target.enabled && target.isRootCanvas)
                    {
                        if (includeInterface && target.renderMode == RenderMode.ScreenSpaceOverlay)
                        {
                            canvasStates.Add(new CanvasState { canvas = target, camera = target.worldCamera, mode = target.renderMode, distance = target.planeDistance });
                            target.renderMode = RenderMode.ScreenSpaceCamera; target.worldCamera = gameplayCamera;
                            target.planeDistance = gameplayCamera.nearClipPlane + .1f;
                        }
                        else if (!includeInterface && target.renderMode != RenderMode.ScreenSpaceOverlay)
                        { hiddenCanvases.Add(target); target.enabled = false; }
                    }
                if (includeInterface) Canvas.ForceUpdateCanvases();
                request.destination = captured;
                RenderPipeline.SubmitRenderRequest(gameplayCamera, request);
                image.color = Color.white; image.enabled = true; blurDirty = true;
                CaptureCount++; Refresh();
                return true;
            }
            catch (Exception error)
            {
                Clear();
                Debug.LogWarning("Cannot capture the paused park: " + error.Message);
                return false;
            }
            finally
            {
                LiveGameBackdrop.EndSnapshot();
                if (gameplayCamera != null) gameplayCamera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                foreach (var target in hiddenCanvases) if (target != null) target.enabled = true;
                hiddenCanvases.Clear();
                foreach (var state in canvasStates) if (state.canvas != null)
                {
                    state.canvas.renderMode = state.mode; state.canvas.worldCamera = state.camera; state.canvas.planeDistance = state.distance;
                }
                if (canvasStates.Count > 0) Canvas.ForceUpdateCanvases();
                canvasStates.Clear();
            }
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (!HasCapture || image == null || area == null) return;
            float width = Mathf.Max(1, area.rect.width), height = Mathf.Max(1, area.rect.height);
            float viewportAspect = width / height, imageAspect = (float)captured.width / captured.height;
            float visibleWidth = Mathf.Min(1, viewportAspect / imageAspect);
            float visibleHeight = Mathf.Min(1, imageAspect / viewportAspect);
            image.uvRect = new Rect((1 - visibleWidth) * .5f, (1 - visibleHeight) * .5f, visibleWidth, visibleHeight);
            float scale = canvas != null ? Mathf.Max(.001f, canvas.rootCanvas.scaleFactor) : 1;
            var deviation = new Vector2(visibleWidth * radius * captured.width / (width * scale), visibleHeight * radius * captured.height / (height * scale));
            image.texture = blur.Apply(captured, captured.width, captured.height, deviation, blurDirty);
            blurDirty = false;
        }

        public void Clear()
        {
            if (image != null) { image.enabled = false; image.texture = null; image.material = null; }
            if (captured != null) { captured.Release(); Release(captured); captured = null; }
            blur.Dispose(); blurDirty = false;
        }

        private void OnDisable() => Clear();
        private void OnDestroy() => Clear();

        private static void Release(UnityEngine.Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target); else DestroyImmediate(target);
        }
    }
}
