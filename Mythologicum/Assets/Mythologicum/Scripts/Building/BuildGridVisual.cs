using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mythologicum
{
    public sealed class BuildGridVisual
    {
        private readonly SquareBuildGrid grid;
        private readonly List<(RectInt cells, RuntimeGroundMesh chunk)> chunks = new List<(RectInt, RuntimeGroundMesh)>();

        public BuildGridVisual(SquareBuildGrid grid, Transform parent, Material material)
        {
            this.grid = grid;
            for (int z = 0; z < grid.Depth; z += 16)
            for (int x = 0; x < grid.Width; x += 16)
            {
                var cells = new RectInt(x, z, Mathf.Min(16, grid.Width - x), Mathf.Min(16, grid.Depth - z));
                var item = new GameObject($"Grid [{x}, {z}]", typeof(MeshFilter), typeof(MeshRenderer), typeof(RuntimeGroundMesh));
                item.transform.SetParent(parent, false);
                var renderer = item.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                chunks.Add((cells, item.GetComponent<RuntimeGroundMesh>()));
            }
            Refresh(null);
        }

        internal void Refresh(RectInt? region)
        {
            foreach (var (cells, chunk) in chunks)
                if (!region.HasValue || cells.Overlaps(region.Value))
                    chunk.Set(CreateMesh(grid, cells));
        }

        // Thin horizontal strips work with the same URP material as the ground.
        public static Mesh CreateMesh(SquareBuildGrid grid) => CreateMesh(grid, new RectInt(0, 0, grid.Width, grid.Depth));

        private static Mesh CreateMesh(SquareBuildGrid grid, RectInt cells)
        {
            // Each chunk owns its left and bottom lines. Only the outer chunks also draw the far border.
            int columns = cells.width + (cells.xMax == grid.Width ? 1 : 0);
            int rows = cells.height + (cells.yMax == grid.Depth ? 1 : 0);
            int vertical = grid.Terrain == null ? 1 : cells.height * GridHeightField.Subdivisions;
            int horizontal = grid.Terrain == null ? 1 : cells.width * GridHeightField.Subdivisions;
            int count = columns * vertical + rows * horizontal;
            var vertices = new List<Vector3>(count * 4);
            var triangles = new List<int>(count * 6);
            float width = cells.width * grid.CellSize / horizontal;
            float depth = cells.height * grid.CellSize / vertical;
            float thickness = Mathf.Min(0.035f, grid.CellSize * 0.02f);
            Vector3 Point(float x, float z)
            {
                var vertex = new Vector3(x, 0, z);
                if (grid.Terrain != null) vertex.y = grid.GroundHeight(grid.Origin + vertex) - grid.Origin.y;
                return vertex;
            }
            // Consecutive strips share the same end heights. Keep the four vertices per
            // segment so the original flat normals and triangle winding stay intact.
            for (int x = cells.x; x < cells.x + columns; x++)
            {
                float left = x * grid.CellSize - thickness / 2;
                float bottom = cells.y * grid.CellSize;
                var a = Point(left, bottom);
                var d = Point(left + thickness, bottom);
                for (int z = 1; z <= vertical; z++)
                {
                    var b = Point(left, bottom + z * depth);
                    var c = Point(left + thickness, bottom + z * depth);
                    GroundMeshBuilder.AddQuad(vertices, triangles, a, b, c, d);
                    a = b; d = c;
                }
            }
            for (int z = cells.y; z < cells.y + rows; z++)
            {
                float bottom = z * grid.CellSize - thickness / 2;
                float left = cells.x * grid.CellSize;
                var a = Point(left, bottom);
                var b = Point(left, bottom + thickness);
                for (int x = 1; x <= horizontal; x++)
                {
                    var c = Point(left + x * width, bottom + thickness);
                    var d = Point(left + x * width, bottom);
                    GroundMeshBuilder.AddQuad(vertices, triangles, a, b, c, d);
                    a = d; b = c;
                }
            }
            var mesh = new Mesh { name = "Build Grid", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

    }
}
