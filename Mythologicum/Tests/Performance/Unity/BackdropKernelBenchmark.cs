using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>Paired GPU-completed measurements of old/new blur commands, excluding park and UI workload.</summary>
public static class BackdropKernelBenchmark
{
    [Serializable] private sealed class Report
    {
        public string note = "Render Graph: previous two passes plus final display blit versus two reduced passes plus final display blit. Seven paired batches of sixteen operations, with blocking GPU readback. Includes submission/synchronization overhead. Not player FPS.";
        public string device;
        public int[] height = { 720, 1080, 2160 };
        public double[] oldMs = new double[3], optimizedMs = new double[3];
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        try { Run(); EditorApplication.Exit(0); }
        catch (Exception error) { UnityEngine.Debug.LogException(error); EditorApplication.Exit(1); }
    }
    private static void Run()
    {
        var report = new Report { device = SystemInfo.graphicsDeviceName };
        var shader = Resources.Load<Shader>("UI/LiveGameBackdropBlur");
        var horizontal = CoreUtils.CreateEngineMaterial(shader);
        var vertical = CoreUtils.CreateEngineMaterial(shader);
        var optimizedHorizontal = CoreUtils.CreateEngineMaterial(shader);
        var optimizedVertical = CoreUtils.CreateEngineMaterial(shader);
        var composite = CoreUtils.CreateEngineMaterial(shader);
        var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        var kernel = typeof(BackdropGaussianBlur).GetMethod("ConfigureKernel", BindingFlags.Static | BindingFlags.NonPublic);
        void Configure(Material material, float sigma, Vector2 direction)
            => kernel.Invoke(null, new object[] { material, new Vector4[24], sigma, direction });
        RTHandle Allocate(int width, int height) => RTHandles.Alloc(width, height,
            colorFormat: GraphicsFormat.R16G16B16A16_SFloat, filterMode: FilterMode.Bilinear, wrapMode: TextureWrapMode.Clamp);
        try
        {
            if (Blitter.GetBlitMaterial(TextureDimension.Tex2D) == null)
            {
                var shaders = GraphicsSettings.GetRenderPipelineSettings<UniversalRenderPipelineRuntimeShaders>();
                Blitter.Initialize(shaders.coreBlitPS, shaders.coreBlitColorAndDepthPS);
            }
            for (int size = 0; size < report.height.Length; size++)
            {
                int height = report.height[size], width = height * 16 / 9;
                int oldHeight = Math.Min(720, height), oldWidth = width * oldHeight / height;
                int newHeight = Math.Min(720, height / 2), newWidth = width * newHeight / height;
                var source = Allocate(width, height); var output = Allocate(width, height); var display = Allocate(width, height);
                var oldIntermediate = Allocate(oldWidth, oldHeight);
                var temporary = Allocate(newWidth, newHeight); var blurred = Allocate(newWidth, newHeight);
                var clear = new CommandBuffer();
                CoreUtils.SetRenderTarget(clear, source, ClearFlag.Color, Color.white);
                Graphics.ExecuteCommandBuffer(clear); clear.Dispose();
                Configure(horizontal, 6f * oldHeight / height, new Vector2(1f / oldWidth, 0));
                Configure(vertical, 6f * oldHeight / height, new Vector2(0, 1f / oldHeight));
                Configure(optimizedHorizontal, 6f * newHeight / height, new Vector2(1f / newWidth, 0));
                Configure(optimizedVertical, 6f * newHeight / height, new Vector2(0, 1f / newHeight));
                var oldCommand = new CommandBuffer { name = "Previous blur batch" };
                var newCommand = new CommandBuffer { name = "Optimized blur batch" };
                for (int i = 0; i < 16; i++)
                {
                    Blitter.BlitCameraTexture(oldCommand, source, oldIntermediate, horizontal, 0);
                    Blitter.BlitCameraTexture(oldCommand, oldIntermediate, output, vertical, 0);
                    Blitter.BlitCameraTexture(oldCommand, output, display, composite, 1);
                    Blitter.BlitCameraTexture(newCommand, source, temporary, optimizedHorizontal, 0);
                    Blitter.BlitCameraTexture(newCommand, temporary, blurred, optimizedVertical, 0);
                    Blitter.BlitCameraTexture(newCommand, blurred, display, composite, 1);
                }
                double Measure(CommandBuffer command)
                {
                    var timer = Stopwatch.StartNew(); Graphics.ExecuteCommandBuffer(command);
                    var previous = RenderTexture.active;
                    try { RenderTexture.active = display.rt; pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); pixel.Apply(); }
                    finally { RenderTexture.active = previous; }
                    timer.Stop(); return timer.Elapsed.TotalMilliseconds / 16;
                }
                // Compile shaders and settle resource allocation before sampling.
                for (int warm = 0; warm < 3; warm++) { Measure(oldCommand); Measure(newCommand); }
                var oldSamples = new double[7]; var newSamples = new double[7];
                for (int sample = 0; sample < oldSamples.Length; sample++)
                    if (sample % 2 == 0) { oldSamples[sample] = Measure(oldCommand); newSamples[sample] = Measure(newCommand); }
                    else { newSamples[sample] = Measure(newCommand); oldSamples[sample] = Measure(oldCommand); }
                Array.Sort(oldSamples); Array.Sort(newSamples);
                report.oldMs[size] = oldSamples[3]; report.optimizedMs[size] = newSamples[3];
                oldCommand.Dispose(); newCommand.Dispose();
                source.Release(); output.Release(); display.Release(); oldIntermediate.Release(); temporary.Release(); blurred.Release();
            }
        }
        finally
        {
            CoreUtils.Destroy(horizontal); CoreUtils.Destroy(vertical); CoreUtils.Destroy(composite);
            CoreUtils.Destroy(optimizedHorizontal); CoreUtils.Destroy(optimizedVertical); Object.DestroyImmediate(pixel);
        }
        File.WriteAllText("BackdropKernelBenchmark.json", JsonUtility.ToJson(report, true));
    }
}
