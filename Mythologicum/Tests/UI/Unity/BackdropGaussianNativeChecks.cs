using System;
using Mythologicum;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>GPU convolution, edge behavior and cache lifetime checks; called by the native menu fixture.</summary>
public static class BackdropGaussianNativeChecks
{
    public static void Run(Action<bool, string> check)
    {
        const int size = 65, middle = 32;
        var image = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
        { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        var pixels = new Color[size * size];
        var blur = new BackdropGaussianBlur();
        try
        {
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) pixels[y * size + x] = x == middle ? Color.white : Color.black;
            image.SetPixels(pixels); image.Apply();
            check(blur.Apply(image, size, size, Vector2.zero) == image && blur.RenderCount == 0,
                "zero Gaussian blur returns the unmodified source without rendering");
            var output = blur.Apply(image, size, size, Vector2.one * 3);
            var sampled = Read(output);
            float normalizer = 0;
            for (int x = -9; x <= 9; x++) normalizer += Mathf.Exp(-x * x / 18f);
            for (int x = 0; x <= 10; x++)
            {
                float actual = sampled[middle * size + middle + x].r;
                float expected = x <= 9 ? Mathf.Exp(-x * x / 18f) / normalizer : 0;
                check(Mathf.Abs(actual - expected) < .012f,
                    "GPU Gaussian matches the normalized CPU kernel at distance " + x + " (" + actual + " / " + expected + ")");
                check(Mathf.Abs(actual - sampled[middle * size + middle - x].r) < .005f,
                    "Gaussian is symmetric at distance " + x);
            }
            check(blur.Apply(image, size, size, Vector2.one * 3) == output && blur.RenderCount == 1,
                "unchanged Gaussian input reuses the GPU result without another convolution");
            blur.Apply(image, size, size, Vector2.one * 3, true);
            check(blur.RenderCount == 2, "a refreshed park capture explicitly invalidates the blur cache");
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            image.SetPixels(pixels); image.Apply();
            sampled = Read(blur.Apply(image, size, size, Vector2.one * 12, true));
            check(sampled[middle * size + middle].r > .985f && sampled[0].r > .985f,
                "wide Gaussian blur preserves constant brightness, including image corners");
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) pixels[y * size + x] = x == 0 ? Color.white : Color.black;
            image.SetPixels(pixels); image.Apply();
            sampled = Read(blur.Apply(image, size, size, Vector2.one * 3, true));
            check(sampled[middle * size].r > .4f && sampled[middle * size + size - 1].r < .01f,
                "Gaussian clamps image edges without wrapping light to the opposite edge");
            var resized = blur.Apply(image, 130, 130, Vector2.one * 3) as RenderTexture;
            check(resized != null && resized.width == 130 && resized.height == 130,
                "resizing recreates the Gaussian output at the requested display resolution");
            blur.Dispose();
            check(resized == null || !resized.IsCreated(), "disposing the blur releases its GPU output");
        }
        finally { blur.Dispose(); Object.Destroy(image); }
    }

    private static Color[] Read(Texture image)
    {
        var previous = RenderTexture.active;
        var linear = RenderTexture.GetTemporary(image.width, image.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var pixels = new Texture2D(image.width, image.height, TextureFormat.RGBA32, false, true);
        try
        {
            Graphics.Blit(image, linear); RenderTexture.active = linear;
            pixels.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0); pixels.Apply();
            return pixels.GetPixels();
        }
        finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(linear); Object.Destroy(pixels); }
    }
}
