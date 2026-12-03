using System;
using System.IO;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Optional manual-save pictures. Missing or damaged pictures never prevent loading a park.</summary>
    public static class SaveSlotPreview
    {
        public static string PathFor(string directory, string id, bool backup = false)
            => SaveSlotPaths.Resolve(directory, id) + ".preview.png" + (backup ? ".bak" : "");

        public static void Write(string directory, string id, RenderTexture source, int width)
        {
            string path = PathFor(directory, id);
            var oldActive = RenderTexture.active;
            RenderTexture small = null;
            Texture2D pixels = null;
            try
            {
                // Rotate only after the park JSON has been written successfully. A missing new
                // capture clears the primary picture instead of showing the previous park's view.
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
                if (File.Exists(path)) File.Move(path, path + ".bak");
                if (source == null || !source.IsCreated()) return;
                width = Mathf.Clamp(width, 128, 1024);
                int height = Mathf.Clamp(Mathf.RoundToInt(width * (float)source.height / source.width), 1, 1024);
                small = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(source, small); RenderTexture.active = small;
                pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply();
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                File.WriteAllBytes(path + ".tmp", pixels.EncodeToPNG());
                File.Move(path + ".tmp", path);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is UnityException)
            { Debug.LogWarning("Cannot store optional park preview: " + error.Message); }
            finally
            {
                RenderTexture.active = oldActive;
                if (small != null) RenderTexture.ReleaseTemporary(small);
                if (pixels != null) UnityEngine.Object.Destroy(pixels);
            }
        }

        public static Texture2D Read(string directory, string id, bool backup = false)
        {
            string path = PathFor(directory, id, backup);
            Texture2D result = null;
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length > 4 * 1024 * 1024) return null;
                var bytes = File.ReadAllBytes(path);
                if (bytes.Length < 24 || bytes[0] != 137 || bytes[1] != 80 || bytes[2] != 78 || bytes[3] != 71) return null;
                // Check the PNG header before decoding, to bound optional preview allocations.
                int width = Dimension(bytes, 16), height = Dimension(bytes, 20);
                if (width < 1 || height < 1 || width > 1024 || height > 1024) return null;
                result = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Saved park preview", hideFlags = HideFlags.HideAndDontSave };
                if (result.LoadImage(bytes, true)) return result;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is UnityException)
            { Debug.LogWarning("Cannot read optional park preview: " + error.Message); }
            if (result != null) UnityEngine.Object.Destroy(result);
            return null;
        }
        private static int Dimension(byte[] bytes, int offset)
            => bytes[offset] << 24 | bytes[offset + 1] << 16 | bytes[offset + 2] << 8 | bytes[offset + 3];
    }
}
