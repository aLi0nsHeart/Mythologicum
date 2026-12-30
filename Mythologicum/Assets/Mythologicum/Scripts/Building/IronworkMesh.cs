using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mythologicum
{
    internal enum Finish { Iron, Graphite, Brass, Gold, Copper, Teal, Patina, Oak, Cedar, Ivory, Slate, Wire, Enamel }

    // Point-sampled swatches keep the metalwork in one opaque draw per mesh.
    internal sealed class IronworkPalette : System.IDisposable
    {
        private readonly Texture2D texture;
        public readonly Material Material;

        public IronworkPalette(Material source)
        {
            texture = new Texture2D(16, 1, TextureFormat.RGBA32, false)
            { name = "Park metalwork", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(new Color32[] {
                new(32,43,48,255), new(66,81,89,255), new(193,126,49,255), new(250,198,98,255),
                new(167,81,42,255), new(28,85,87,255), new(66,146,136,255), new(113,57,31,255),
                new(173,96,44,255), new(238,222,179,255), new(89,105,117,255), new(56,76,73,255),
                new(137,35,28,255), Color.black, Color.black, Color.black
            });
            texture.Apply(false);
            Material = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            Material.name = "Victorian park ironwork";
            Material.color = Color.white;
            Material.mainTexture = texture;
            Material.mainTextureScale = Vector2.one;
            Material.mainTextureOffset = Vector2.zero;
            if (Material.HasProperty("_Smoothness")) Material.SetFloat("_Smoothness", .32f);
        }

        public void SetWireColor(Color color)
        {
            color.a = 1;
            texture.SetPixel((int)Finish.Wire, 0, color);
            texture.Apply(false);
        }

        public void Dispose()
        {
            Object.Destroy(Material);
            Object.Destroy(texture);
        }
    }

    internal sealed class IronworkMesh
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<int> indices = new();
        private readonly List<Vector2> uv = new();

        private void Paint(Finish finish)
        {
            var swatch = new Vector2(((int)finish + .5f) / 16, .5f);
            while (uv.Count < vertices.Count) uv.Add(swatch);
        }

        public void Beam(Vector3 a, Vector3 b, float width, float depth, Finish finish)
        {
            if ((b - a).sqrMagnitude < .000001f) return;
            GroundMeshBuilder.Beam(vertices, indices, a, b, width, depth);
            Paint(finish);
        }

        // Turned posts, column collars, finials and lantern roofs.
        public void Lathe(Vector3 foot, float height, float lower, float upper, Finish finish, int sides = 6)
        {
            var top = foot + Vector3.up * height;
            var previous = Vector3.right;
            for (int i = 1; i <= sides; i++)
            {
                float angle = 2 * Mathf.PI * i / sides;
                var next = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var a = foot + previous * lower;
                var b = foot + next * lower;
                var c = top + next * upper;
                var d = top + previous * upper;
                GroundMeshBuilder.AddQuad(vertices, indices, a, d, c, b);
                Triangle(foot, a, b);
                Triangle(top, c, d);
                previous = next;
            }
            Paint(finish);
        }

        private void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.SetUVs(0, uv);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
