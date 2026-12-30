using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Mythologicum
{
    // Keep portrait studios, minimaps, UI cameras and editor previews out of the pass.
    public sealed class ParkIllustrationFeature : FullScreenPassRendererFeature
    {
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var camera = renderingData.cameraData;
            if (camera.cameraType != CameraType.Game || camera.renderType != CameraRenderType.Base
                || !camera.camera.TryGetComponent<IsometricCameraController>(out _)) return;

            if (GameSettings.CartoonShader) base.AddRenderPasses(renderer, ref renderingData);
        }
    }
}
