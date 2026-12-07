using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Mythologicum
{
    /// <summary>Blurs the current camera colour, never a periodically recaptured photograph of the park.</summary>
    public sealed class LiveGameBackdrop : MonoBehaviour
    {
        private static readonly List<LiveGameBackdrop> active = new List<LiveGameBackdrop>();
        private static readonly List<Registration> registrations = new List<Registration>();
        private static UniversalRenderPipelineAsset pipeline;
        private static int snapshotDepth;
        private LiveBackdropCanvasLayer layer;
        private float radius, darkening;
        private int maximumHeight;
        public int RenderCount { get; private set; }
        public Vector2Int WorkingSize { get; private set; }
        private sealed class Registration
        {
            public ScriptableRendererData data;
            public BlurFeature feature;
        }

        public static LiveGameBackdrop Attach(GameObject panel, float radius, float darkening, int maximumHeight)
        {
            var result = panel.AddComponent<LiveGameBackdrop>();
            result.radius = Mathf.Max(0, radius); result.darkening = Mathf.Clamp01(darkening);
            result.maximumHeight = Mathf.Max(128, maximumHeight);
            return result;
        }

        private void LateUpdate()
        {
            if (!active.Contains(this)) active.Add(this);
            if (layer == null) layer = LiveBackdropCanvasLayer.For(transform);
            if (layer != null) layer.Refresh();
            var current = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (current == null || pipeline == current) return;
            ReleaseFeatures();
            pipeline = current;
            // These feature instances exist only for this scene. No renderer asset is
            // saved, and all original renderer features/settings are left in place.
            foreach (var data in current.rendererDataList)
            {
                if (data == null || registrations.Exists(r => r.data == data)) continue;
                var feature = ScriptableObject.CreateInstance<BlurFeature>();
                feature.name = "Shared live UI Gaussian blur"; feature.hideFlags = HideFlags.HideAndDontSave;
                data.rendererFeatures.Add(feature); data.SetDirty();
                registrations.Add(new Registration { data = data, feature = feature });
            }
        }

        internal static bool Suspended => snapshotDepth > 0 || SceneTransition.IsLoading || GameSaveMenu.IsOpen || SettingsPresentation.IsOpen;
        internal static IReadOnlyList<LiveGameBackdrop> Active => active;
        internal static void BeginSnapshot()
        {
            snapshotDepth++;
            foreach (var request in active) if (request != null && request.layer != null) request.layer.Refresh();
        }
        internal static void EndSnapshot() { snapshotDepth = Mathf.Max(0, snapshotDepth - 1); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            ReleaseFeatures(); active.Clear(); snapshotDepth = 0;
        }
        private bool ShouldRender(Camera camera) => isActiveAndEnabled && camera == Camera.main
            && camera.cameraType == CameraType.Game && !SceneTransition.IsLoading
            && !Suspended && layer != null && layer.Top == this;

        private void OnDisable()
        {
            active.Remove(this);
            // The layer restores hierarchy in LateUpdate, after Unity finishes
            // deactivating this window (reparenting during parent deactivation is invalid).
            if (active.Count == 0) ReleaseFeatures();
        }
        private void OnDestroy() => OnDisable();

        private static void ReleaseFeatures()
        {
            foreach (var registration in registrations)
            {
                if (registration.data != null)
                { registration.data.rendererFeatures.Remove(registration.feature); registration.data.SetDirty(); }
                if (registration.feature != null)
                {
                    registration.feature.Dispose();
                    if (Application.isPlaying) Destroy(registration.feature); else DestroyImmediate(registration.feature);
                }
            }
            registrations.Clear();
            pipeline = null;
        }

        private sealed class BlurFeature : ScriptableRendererFeature
        {
            private BlurPass pass;
            public override void Create() { pass?.Dispose(); pass = new BlurPass(); }
            public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
            {
                foreach (var owner in active)
                {
                    if (owner == null || !owner.ShouldRender(renderingData.cameraData.camera)) continue;
                    pass.owner = owner; renderer.EnqueuePass(pass); break;
                }
            }
            protected override void Dispose(bool disposing) { pass?.Dispose(); pass = null; }
        }

        private sealed class BlurPass : ScriptableRenderPass
        {
            public LiveGameBackdrop owner;
            private Material horizontal, vertical, composite;
            private readonly Vector4[] weights = new Vector4[24];
            private RTHandle temporary, blurred;
            private Vector2 configuredSigma = new Vector2(-1, -1);
            private Vector2Int configuredSize;
            private float configuredDarkening = -1;
            public BlurPass()
            { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing; requiresIntermediateTexture = true; }

            private bool Prepare(int sourceWidth, int sourceHeight, out int width, out int height)
            {
                // Both expensive convolutions run at half resolution, capped by the designer's limit.
                height = Mathf.Max(1, Mathf.Min((sourceHeight + 1) / 2, owner.maximumHeight));
                width = Mathf.Max(1, Mathf.RoundToInt((float)sourceWidth * height / Mathf.Max(1, sourceHeight)));
                owner.WorkingSize = new Vector2Int(width, height);
                if (horizontal == null)
                {
                    var shader = Resources.Load<Shader>("UI/LiveGameBackdropBlur");
                    if (shader == null || !shader.isSupported) return false;
                    horizontal = CoreUtils.CreateEngineMaterial(shader); vertical = CoreUtils.CreateEngineMaterial(shader);
                    composite = CoreUtils.CreateEngineMaterial(shader);
                }
                float scale = owner.GetComponentInParent<Canvas>()?.rootCanvas.scaleFactor ?? 1;
                var sigma = new Vector2(Mathf.Min(16, owner.radius * scale * width / Mathf.Max(1, sourceWidth)),
                    Mathf.Min(16, owner.radius * scale * height / Mathf.Max(1, sourceHeight)));
                if (sigma != configuredSigma || configuredSize != new Vector2Int(width, height) || owner.darkening != configuredDarkening)
                {
                    BackdropGaussianBlur.ConfigureKernel(horizontal, weights, sigma.x, new Vector2(1f / width, 0));
                    BackdropGaussianBlur.ConfigureKernel(vertical, weights, sigma.y, new Vector2(0, 1f / height));
                    horizontal.SetFloat("_Darkening", 0); vertical.SetFloat("_Darkening", owner.darkening);
                    composite.SetFloat("_Darkening", 0);
                    configuredSigma = sigma; configuredSize = new Vector2Int(width, height); configuredDarkening = owner.darkening;
                }
                return true;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;
                var source = resources.activeColorTexture;
                var desc = graph.GetTextureDesc(source);
                if (!Prepare(desc.width, desc.height, out int width, out int height)) return;
                desc.width = width; desc.height = height; desc.depthBufferBits = DepthBits.None;
                desc.msaaSamples = MSAASamples.None; desc.clearBuffer = false; desc.name = "Live UI Gaussian horizontal";
                desc.filterMode = FilterMode.Bilinear;
                var intermediate = graph.CreateTexture(desc);
                desc.name = "Live UI Gaussian vertical";
                var result = graph.CreateTexture(desc);
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, intermediate, horizontal, 0), "UI Gaussian horizontal");
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(intermediate, result, vertical, 0), "UI Gaussian vertical");
                // URP's existing final blit already scales the camera colour to
                // the display. Hand it the small result instead of copying back
                // to the full-size source and upscaling the same image twice.
                resources.cameraColor = result;
                owner.RenderCount++;
            }

#pragma warning disable CS0618, CS0672 // URP compatibility path alongside RecordRenderGraph.
            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
            {
                var desc = renderingData.cameraData.cameraTargetDescriptor;
                if (!Prepare(desc.width, desc.height, out int width, out int height)) return;
                desc.width = width; desc.height = height; desc.depthBufferBits = 0; desc.msaaSamples = 1;
                RenderingUtils.ReAllocateHandleIfNeeded(ref temporary, desc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "Live UI Gaussian intermediate");
                RenderingUtils.ReAllocateHandleIfNeeded(ref blurred, desc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "Live UI Gaussian result");
            }
            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (horizontal == null || temporary == null || blurred == null) return;
                var source = renderingData.cameraData.renderer.cameraColorTargetHandle;
                var cmd = CommandBufferPool.Get("Live inspector Gaussian");
                try
                {
                    Blitter.BlitCameraTexture(cmd, source, temporary, horizontal, 0);
                    Blitter.BlitCameraTexture(cmd, temporary, blurred, vertical, 0);
                    Blitter.BlitCameraTexture(cmd, blurred, source, composite, 1);
                    context.ExecuteCommandBuffer(cmd); owner.RenderCount++;
                }
                finally { CommandBufferPool.Release(cmd); }
            }
#pragma warning restore CS0618, CS0672
            public void Dispose()
            {
                CoreUtils.Destroy(horizontal); CoreUtils.Destroy(vertical); CoreUtils.Destroy(composite);
                horizontal = vertical = composite = null;
                temporary?.Release(); temporary = null; blurred?.Release(); blurred = null;
            }
        }
    }
}
