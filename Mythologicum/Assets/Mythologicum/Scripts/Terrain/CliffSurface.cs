using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mythologicum
{
    // One combined rock mesh per occupied terrain chunk. The underlying terrain
    // remains the pickable surface and the source of all gameplay elevations.
    internal sealed class CliffSurface
    {
        private readonly SquareBuildGrid grid;
        private readonly TerrainArtDefinition art;
        private readonly Material groundMaterial;
        private readonly Dictionary<Mesh, Tile> tiles = new Dictionary<Mesh, Tile>();
        private readonly Dictionary<RuntimeGroundMesh, RuntimeGroundMesh> chunks = new Dictionary<RuntimeGroundMesh, RuntimeGroundMesh>();

        private enum Shape { Straight, Diagonal, Convex, Concave }

        // All six source meshes have the same end profile, but different origins.
        // Normalize it once so a straight and a bend share exactly the same seam.
        private sealed class Tile
        {
            public readonly Vector3[] points;
            public readonly Vector2[] uv;
            public readonly List<int> rock = new List<int>(), rim = new List<int>();
            public readonly List<(int a, int b)> border = new List<(int, int)>();

            public Tile(Mesh mesh, Shape shape)
            {
                points = mesh.vertices;
                uv = mesh.uv;
                var indices = mesh.triangles;
                // The models split vertices at every flat-shaded facet and palette seam.
                // Match by position to find just the open perimeter of the source.
                var welded = new Dictionary<Vector3, int>();
                var corners = new int[points.Length];
                for (int i = 0; i < points.Length; i++)
                {
                    if (!welded.TryGetValue(points[i], out int id)) welded.Add(points[i], id = i);
                    corners[i] = id;
                    points[i] = Normalize(points[i], shape);
                }
                var edges = new HashSet<(int, int)>();
                for (int i = 0; i < indices.Length; i += 3)
                {
                    int a = indices[i], b = indices[i+1], c = indices[i+2];
                    var faces = points[a].y > .75f || points[b].y > .75f || points[c].y > .75f ? rim : rock;
                    faces.Add(a); faces.Add(b); faces.Add(c);
                    Edge(a,b); Edge(b,c); Edge(c,a);
                }
                border.AddRange(edges);

                void Edge(int a, int b)
                {
                    a = corners[a]; b = corners[b];
                    if (!edges.Remove((b,a))) edges.Add((a,b));
                }
            }

            private static Vector3 Normalize(Vector3 p, Shape shape)
            {
                float height = (p.y - .084f) / (14.407f - .084f);
                // Keep the pillars in front of the sloping terrain. The top of
                // the profile starts on the rear edge, the foot stays in the tile.
                float Depth(float distance) => Mathf.Clamp(distance / 14.6f + .29f * (1 - height), 0, .985f);
                Vector2 plan;
                if (shape == Shape.Convex)
                {
                    var offset = new Vector2(p.x + 10, p.z);
                    plan = offset.normalized * Depth(offset.magnitude);
                }
                else if (shape == Shape.Concave)
                {
                    var offset = new Vector2(-p.x, 10 - p.z);
                    float radius = offset.magnitude;
                    // The rear of this tile includes two full sides of the plateau.
                    plan = Vector2.one - (radius >= 20 ? offset / 20 : offset.normalized * (1 - Depth(20 - radius)));
                }
                else
                {
                    float u = Mathf.Clamp01(1 + p.x / 20);
                    plan = new Vector2(u, Depth(p.z + 10 - (shape == Shape.Diagonal ? 10 * (1 - u) : 0)));
                }
                // Remove import roundoff at shared edges, including rotated corners.
                float Snap(float v) => Mathf.Clamp01(Mathf.Round(v * 10000) / 10000);
                return new Vector3(Snap(plan.x), Snap(height), Snap(plan.y));
            }
        }

        private sealed class Batch
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>(), profile = new List<Vector2>();
            public readonly List<int> rock = new List<int>(), rim = new List<int>();

            public void Add(Vector3 position, Vector2 palette, float height)
            {
                vertices.Add(position);
                uv.Add(palette);
                profile.Add(new Vector2(1, height));
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32, subMeshCount = 2 };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetUVs(1, profile);
                mesh.SetTriangles(rock, 0);
                mesh.SetTriangles(rim, 1);
                mesh.RecalculateNormals();
                return mesh;
            }
        }

        public CliffSurface(SquareBuildGrid grid, TerrainArtDefinition art, Material groundMaterial)
        {
            this.grid = grid;
            this.art = art;
            this.groundMaterial = groundMaterial;
        }

        public void Refresh(RuntimeGroundMesh ground, int x, int z)
        {
            if (grid.Terrain == null || !art || !art.cliffFace || art.cliffTiles == null || art.cliffTiles.Length == 0) return;
            chunks.TryGetValue(ground, out var chunk);
            Batch batch = null;
            if (grid.Terrain.HasCliffs)
            for (int j = z; j < Mathf.Min(z + 16, grid.Depth); j++)
            for (int i = x; i < Mathf.Min(x + 16, grid.Width); i++)
            {
                var cell = new Vector2Int(i, j);
                if (!grid.Terrain.IsCliff(cell) || grid.Habitat.HasTankFloor(cell)) continue;
                batch ??= new Batch();
                Append(cell, batch);
            }
            if (batch == null || batch.vertices.Count == 0)
            {
                if (chunk) { chunk.Set(null); chunk.gameObject.SetActive(false); }
                return;
            }
            if (!chunk)
            {
                var go = new GameObject($"Cliff faces [{x}, {z}]", typeof(MeshFilter), typeof(MeshRenderer), typeof(RuntimeGroundMesh)) { layer = 2 };
                go.transform.SetParent(ground.transform, false);
                go.GetComponent<MeshRenderer>().sharedMaterials = new[] { art.cliffFace, groundMaterial };
                chunks.Add(ground, chunk = go.GetComponent<RuntimeGroundMesh>());
            }
            chunk.Set(batch.Build(chunk.name));
            chunk.gameObject.SetActive(true);
        }

        private void Append(Vector2Int cell, Batch batch)
        {
            // Rotate the four nodes together. In local space +x runs along
            // the crest, +z points down the face, and a is always a high corner.
            var a = grid.NodePosition(cell);
            var b = grid.NodePosition(cell + Vector2Int.right);
            var c = grid.NodePosition(cell + Vector2Int.one);
            var d = grid.NodePosition(cell + Vector2Int.up);
            float mid = (Mathf.Max(Mathf.Max(a.y,b.y), Mathf.Max(c.y,d.y)) +
                Mathf.Min(Mathf.Min(a.y,b.y), Mathf.Min(c.y,d.y))) * .5f;
            for (int turn = 0; turn < 4; turn++)
            {
                if (a.y > mid && b.y <= mid && d.y <= mid)
                {
                    AppendTile(batch, art.convexCliff, Shape.Convex, a,b,c,d);
                    // A saddle has two opposing high corners.
                    if (c.y > mid) AppendTile(batch, art.convexCliff, Shape.Convex, c,d,a,b);
                    return;
                }
                if (a.y > mid && b.y > mid && c.y <= mid)
                {
                    if (d.y > mid)
                        AppendTile(batch, art.concaveCliff, Shape.Concave, a,b,c,d);
                    else
                    {
                        bool diagonal = art.diagonalCliff && Mathf.Abs(a.y + d.y - b.y - c.y) > .55f * (a.y + b.y - c.y - d.y);
                        int choice = Mathf.Min(art.cliffTiles.Length - 1, (int)(NatureGeneration.Hash(cell.x, cell.y, grid.Terrain.Seed) * art.cliffTiles.Length));
                        AppendTile(batch, diagonal ? art.diagonalCliff : art.cliffTiles[choice],
                            diagonal ? Shape.Diagonal : Shape.Straight, a,b,c,d);
                    }
                    return;
                }
                (a,b,c,d) = (b,c,d,a);
            }
        }

        private void AppendTile(Batch batch, Mesh source, Shape shape, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            if (!source) return;
            if (!tiles.TryGetValue(source, out var tile)) tiles.Add(source, tile = new Tile(source, shape));
            var right = b - a; right.y = 0;
            var forward = d - a; forward.y = 0;
            int start = batch.vertices.Count;
            for (int i = 0; i < tile.points.Length; i++)
            {
                var p = tile.points[i];
                float high, low;
                if (shape == Shape.Convex)
                {
                    high = a.y;
                    low = Mathf.Lerp(d.y, b.y, p.x / Mathf.Max(.0001f, p.x + p.z));
                }
                else if (shape == Shape.Concave)
                {
                    // Project to the two rear edges along a ray from the low corner.
                    float divisor = Mathf.Max(.0001f, 1 - Mathf.Min(p.x, p.z));
                    high = a.y + (b.y - a.y) * (1 - (1 - p.x) / divisor)
                        + (d.y - a.y) * (1 - (1 - p.z) / divisor);
                    low = c.y;
                }
                else
                {
                    high = Mathf.Lerp(a.y, b.y, p.x);
                    low = Mathf.Lerp(d.y, c.y, p.x);
                }
                var position = a + right * p.x + forward * p.z;
                position.y = Mathf.Lerp(low - .1f, high + HabitatTerrainSurface.GroundLift, p.y);
                // The pack's rear edge and the terrain use different subdivisions.
                // Bury the contact row in the bank so those edges never just touch.
                bool rear = shape == Shape.Convex ? p.x == 0 && p.z == 0
                    : shape == Shape.Concave ? p.x == 0 || p.z == 0 : p.z == 0;
                if (rear) position.y = grid.NaturalGroundHeight(position) - .015f;
                batch.Add(position, tile.uv[i], p.y);
            }
            foreach (int i in tile.rock) batch.rock.Add(start + i);
            foreach (int i in tile.rim) batch.rim.Add(start + i);

            // Close each tile independently, including ends at the map boundary.
            // Use the exact perimeter of the imported facets. A simple rectangular
            // cap would leave gaps around the ledges and overhangs.
            float floor = Mathf.Min(Mathf.Min(a.y,b.y), Mathf.Min(c.y,d.y)) - .18f;
            var centre = (a+c)*.5f; centre.y = floor;
            int bottom = batch.vertices.Count;
            var grey = new Vector2(.5f, .9f);
            batch.Add(centre, grey, 0);
            foreach (var edge in tile.border)
            {
                int index = batch.vertices.Count;
                var first = batch.vertices[start + edge.a];
                var last = batch.vertices[start + edge.b];
                batch.Add(first, grey, 0);
                batch.Add(last, grey, 0);
                batch.Add(Foot(tile.points[edge.a]), grey, 0);
                batch.Add(Foot(tile.points[edge.b]), grey, 0);
                Triangle(index+1, index, index+2);
                Triangle(index+1, index+2, index+3);
                Triangle(index+3, index+2, bottom);
            }

            Vector3 Foot(Vector3 p)
            {
                // Project the stepped side outline in height order to avoid
                // overlapping triangles under the lip of an overhang.
                float depth = .6f * (1 - p.y);
                if (shape == Shape.Convex)
                {
                    if (p.x == 0) p.z = depth;
                    else if (p.z == 0) p.x = depth;
                }
                else if (shape == Shape.Concave)
                {
                    if (p.x == 1) p.z = depth;
                    else if (p.z == 1) p.x = depth;
                }
                else if (p.x == 0 || p.x == 1) p.z = depth;
                var point = a + right * p.x + forward * p.z;
                point.y = floor;
                return point;
            }

            void Triangle(int i, int j, int k)
            {
                batch.rock.Add(i);
                batch.rock.Add(j);
                batch.rock.Add(k);
            }
        }
    }
}
