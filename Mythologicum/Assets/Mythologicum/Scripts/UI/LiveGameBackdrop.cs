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
        private readonly List<Registration> registrations = new List<Registration>();
        private UniversalRenderPipelineAsset pipeline;
        private float radius, darkening;
        private int maximumHeight;
        public int RenderCount { get; private set; }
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
            var current = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (current == null || pipeline == current) return;
            pipeline = current;
            // These feature instances exist only for this scene. No renderer asset is
            // saved, and all original renderer features/settings are left in place.
            foreach (var data in current.rendererDataList)
            {
                if (data == null || registrations.Exists(r => r.data == data)) continue;
                var feature = ScriptableObject.CreateInstance<BlurFeature>();
                feature.name = "Live building inspector blur"; feature.hideFlags = HideFlags.HideAndDontSave;
                feature.owner = this;
                data.rendererFeatures.Add(feature); data.SetDirty();
                registrations.Add(new Registration { data = data, feature = feature });
            }
        }

        private bool ShouldRender(Camera camera) => isActiveAndEnabled && camera == Camera.main
            && camera.cameraType == CameraType.Game && !SceneTransition.IsLoading
            && !GameSaveMenu.IsOpen && !SettingsPresentation.IsOpen && !ModalGameBackdrop.Covers(transform);

        private void OnDestroy()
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
        }

        private sealed class BlurFeature : ScriptableRendererFeature
        {
            public LiveGameBackdrop owner;
            private BlurPass pass;
            public override void Create() { pass?.Dispose(); pass = new BlurPass(); }
            public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
            {
                if (owner == null || !owner.ShouldRender(renderingData.cameraData.camera)) return;
                pass.owner = owner; renderer.EnqueuePass(pass);
            }
            protected override void Dispose(bool disposing) { pass?.Dispose(); pass = null; }
        }

        private sealed class BlurPass : ScriptableRenderPass
        {
            public LiveGameBackdrop owner;
            private Material horizontal, vertical;
            private readonly Vector4[] weights = new Vector4[24];
            private RTHandle temporary;
            private Vector2 configuredSigma = new Vector2(-1, -1);
            private Vector2Int configuredSize;
            private float configuredDarkening = -1;
            public BlurPass()
            { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing; requiresIntermediateTexture = true; }

            private bool Prepare(int sourceWidth, int sourceHeight, out int width, out int height)
            {
                height = Mathf.Min(sourceHeight, owner.maximumHeight);
                width = Mathf.Max(1, Mathf.RoundToInt((float)sourceWidth * height / Mathf.Max(1, sourceHeight)));
                if (horizontal == null)
                {
                    var shader = Resources.Load<Shader>("UI/LiveGameBackdropBlur");
                    if (shader == null || !shader.isSupported) return false;
                    horizontal = CoreUtils.CreateEngineMaterial(shader); vertical = CoreUtils.CreateEngineMaterial(shader);
                }
                float scale = owner.GetComponentInParent<Canvas>()?.rootCanvas.scaleFactor ?? 1;
                var sigma = new Vector2(Mathf.Min(16, owner.radius * scale * width / Mathf.Max(1, sourceWidth)),
                    Mathf.Min(16, owner.radius * scale * height / Mathf.Max(1, sourceHeight)));
                if (sigma != configuredSigma || configuredSize != new Vector2Int(width, height) || owner.darkening != configuredDarkening)
                {
                    BackdropGaussianBlur.ConfigureKernel(horizontal, weights, sigma.x, new Vector2(1f / width, 0));
                    BackdropGaussianBlur.ConfigureKernel(vertical, weights, sigma.y, new Vector2(0, 1f / height));
                    horizontal.SetFloat("_Darkening", 0); vertical.SetFloat("_Darkening", owner.darkening);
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
                desc.msaaSamples = MSAASamples.None; desc.clearBuffer = false; desc.name = "Live inspector Gaussian intermediate";
                desc.filterMode = FilterMode.Bilinear;
                var intermediate = graph.CreateTexture(desc);
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, intermediate, horizontal, 0), "Inspector Gaussian horizontal");
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(intermediate, source, vertical, 0), "Inspector Gaussian vertical");
                owner.RenderCount++;
            }

#pragma warning disable CS0618, CS0672 // URP compatibility path alongside RecordRenderGraph.
            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
            {
                var desc = renderingData.cameraData.cameraTargetDescriptor;
                if (!Prepare(desc.width, desc.height, out int width, out int height)) return;
                desc.width = width; desc.height = height; desc.depthBufferBits = 0; desc.msaaSamples = 1;
                RenderingUtils.ReAllocateHandleIfNeeded(ref temporary, desc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "Live inspector Gaussian intermediate");
            }
            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (horizontal == null || temporary == null) return;
                var source = renderingData.cameraData.renderer.cameraColorTargetHandle;
                var cmd = CommandBufferPool.Get("Live inspector Gaussian");
                try
                {
                    Blitter.BlitCameraTexture(cmd, source, temporary, horizontal, 0);
                    Blitter.BlitCameraTexture(cmd, temporary, source, vertical, 0);
                    context.ExecuteCommandBuffer(cmd); owner.RenderCount++;
                }
                finally { CommandBufferPool.Release(cmd); }
            }
#pragma warning restore CS0618, CS0672
            public void Dispose()
            { CoreUtils.Destroy(horizontal); CoreUtils.Destroy(vertical); horizontal = vertical = null; temporary?.Release(); temporary = null; }
        }
    }
}
