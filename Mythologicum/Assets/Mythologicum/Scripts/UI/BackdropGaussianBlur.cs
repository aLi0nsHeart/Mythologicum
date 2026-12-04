using System;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Cached, separable Gaussian convolution. No CPU readback or per-frame texture allocation.</summary>
    public sealed class BackdropGaussianBlur : IDisposable
    {
        // Adjacent Gaussian weights share one bilinear sample, with a matching sample on the other side.
        private const int MaxPairs = 24;
        private static readonly int Direction = Shader.PropertyToID("_Direction");
        private static readonly int CenterWeight = Shader.PropertyToID("_CenterWeight");
        private static readonly int PairCount = Shader.PropertyToID("_PairCount");
        private static readonly int Samples = Shader.PropertyToID("_GaussianSamples");
        private readonly Vector4[] samples = new Vector4[MaxPairs];
        private Material material;
        private RenderTexture output;
        private Texture source;
        private Vector2 sigma;
        public int RenderCount { get; private set; }

        public Texture Apply(Texture image, int width, int height, Vector2 standardDeviation, bool force = false)
        {
            if (image == null) return null;
            standardDeviation = new Vector2(Mathf.Clamp(standardDeviation.x, 0, 16), Mathf.Clamp(standardDeviation.y, 0, 16));
            if (standardDeviation.sqrMagnitude < .0001f) { source = null; return image; }
            if (material == null)
            {
                var shader = Resources.Load<Shader>("UI/MainMenuBackdropBlur");
                if (shader == null || !shader.isSupported) return image;
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            int limit = Mathf.Max(1, SystemInfo.maxTextureSize);
            width = Mathf.Clamp(width, 1, limit); height = Mathf.Clamp(height, 1, limit);
            if (!force && source == image && output != null && output.IsCreated()
                && output.width == width && output.height == height && sigma == standardDeviation) return output;
            if (output == null || output.width != width || output.height != height)
            {
                ReleaseOutput();
                output = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = "Gaussian blurred UI background", hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                    useMipMap = false, autoGenerateMips = false, antiAliasing = 1
                };
            }
            if (!output.IsCreated() && !output.Create()) { ReleaseOutput(); return image; }
            var previous = RenderTexture.active;
            var temporary = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            temporary.filterMode = FilterMode.Bilinear; temporary.wrapMode = TextureWrapMode.Clamp;
            try
            {
                // Resample once, then convolve at the output texel spacing. The paired taps
                // always read a bilinear texture, even when the source has point filtering.
                Graphics.Blit(image, output);
                SetKernel(standardDeviation.x, new Vector2(1f / width, 0));
                Graphics.Blit(output, temporary, material);
                SetKernel(standardDeviation.y, new Vector2(0, 1f / height));
                Graphics.Blit(temporary, output, material);
                source = image; sigma = standardDeviation; RenderCount++;
                return output;
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(temporary); }
        }

        private void SetKernel(float deviation, Vector2 direction)
            => ConfigureKernel(material, samples, deviation, direction);

        internal static void ConfigureKernel(Material material, Vector4[] samples, float deviation, Vector2 direction)
        {
            int radius = deviation > .001f ? Mathf.Min(MaxPairs * 2, Mathf.CeilToInt(3 * deviation)) : 0;
            float denominator = Mathf.Max(.000001f, 2 * deviation * deviation);
            float total = 1;
            for (int i = 1; i <= radius; i++) total += 2 * Mathf.Exp(-i * i / denominator);
            int count = 0;
            for (int i = 1; i <= radius; i += 2)
            {
                float a = Mathf.Exp(-i * i / denominator);
                float b = i + 1 <= radius ? Mathf.Exp(-(i + 1) * (i + 1) / denominator) : 0;
                float weight = a + b;
                samples[count++] = new Vector4(weight > 0 ? i + b / weight : i, weight / total, 0, 0);
            }
            material.SetVector(Direction, direction);
            material.SetFloat(CenterWeight, 1 / total);
            material.SetInt(PairCount, count);
            material.SetVectorArray(Samples, samples);
        }

        private void ReleaseOutput()
        {
            if (output == null) return;
            output.Release(); Release(output); output = null;
        }
        public void Dispose() { ReleaseOutput(); Release(material); material = null; source = null; }
        private static void Release(UnityEngine.Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(target); else UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
