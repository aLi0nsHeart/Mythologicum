using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Mythologicum
{
    /// <summary>One shared mesh per completed cage/pool; no collider or per-cell scene objects.</summary>
    internal sealed class SpecialEnclosureVisuals : IDisposable
    {
        private readonly SquareBuildGrid grid;
        private readonly SpecialEnclosureRules rules;
        private readonly GameObject root;
        private readonly IronworkPalette ironwork;
        private readonly Material glassMaterial;
        private readonly List<GameObject> generated = new List<GameObject>();
        private int revision = -1, style, habitatRevision = -1, waterSignature;

        public SpecialEnclosureVisuals(SquareBuildGrid grid, Transform parent, Material source, SpecialEnclosureRules rules)
        {
            this.grid = grid; this.rules = rules;
            root = new GameObject("Completed aviaries and aquariums");
            if (parent != null) root.transform.SetParent(parent, true);
            ironwork = new IronworkPalette(source);
            glassMaterial = AquariumMaterials.Glass("Aquarium retaining glass", rules.aquariumWallColor, false);
        }
        public void Refresh(SpecialEnclosureMap map)
        {
            int currentStyle = rules.cageBarWidth.GetHashCode() ^ rules.cageMeshSpacing.GetHashCode()
                ^ rules.cageColor.GetHashCode() ^ rules.aquariumWallColor.GetHashCode() ^ rules.aquariumWallFreeboard.GetHashCode();
            int signature = waterSignature;
            if (habitatRevision != grid.Habitat.Revision || revision != map.Revision)
            {
                signature = 17;
                unchecked
                {
                    foreach (var record in map.Records) if (record.Kind == FenceKind.Aquarium)
                        foreach (var cell in record.Cells) if (grid.Habitat.HasWaterSurface(cell))
                        { signature = signature * 31 + cell.GetHashCode(); signature = signature * 31 + grid.Habitat.WaterLevel(cell).GetHashCode();
                            signature = signature * 31 + grid.Habitat.TankFloor(cell).GetHashCode(); }
                }
                habitatRevision = grid.Habitat.Revision;
            }
            if (revision == map.Revision && style == currentStyle && signature == waterSignature) return;
            waterSignature = signature;
            revision = map.Revision; style = currentStyle;
            ironwork.SetWireColor(rules.cageColor); glassMaterial.color = rules.aquariumWallColor;
            foreach (var item in generated) { item.SetActive(false); Object.Destroy(item); } generated.Clear();
            foreach (var record in map.Records)
                if (record.Kind == FenceKind.Aviary) CreateCage(record); else CreatePoolWalls(record);
        }
        private void AddMesh(Mesh mesh, Material material, Vector3 origin = default)
        {
            var item = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer), typeof(RuntimeGroundMesh)) { layer = 2 };
            item.transform.SetParent(root.transform, false);
            item.transform.position = origin;
            generated.Add(item);
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = material == glassMaterial ? ShadowCastingMode.Off : ShadowCastingMode.On;
            item.GetComponent<RuntimeGroundMesh>().Set(mesh);
        }
        private void CreateCage(SpecialEnclosureRecord record)
        {
            var cage = new AviaryIronwork(grid, rules, record);
            AddMesh(cage.Build("Complete aviary roof " + record.Key), ironwork.Material, grid.Origin);
        }
        private void CreatePoolWalls(SpecialEnclosureRecord record)
        {
            float surface = float.NegativeInfinity;
            foreach (var cell in record.Cells)
                if (grid.Habitat.HasWaterSurface(cell)) surface = Math.Max(surface, grid.Habitat.WaterLevel(cell));
            if (float.IsNegativeInfinity(surface)) return;
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            // The terrain cut and its collider stay on the grid boundary. Set the
            // glass just inside the tank, still under the aquarium fence sill.
            float inset = Mathf.Min(.04f, grid.CellSize * .1f);
            Vector3 GlassCorner(Vector2Int node, Vector2Int inside, Vector2Int outside, Vector2Int along)
            {
                var offset = inside - outside;
                // Shorten convex corners and extend re-entrant ones to meet the next pane.
                if (!record.Contains(inside + along)) offset -= along;
                else if (record.Contains(outside + along)) offset += along;
                return grid.NodePosition(node) + new Vector3(offset.x * inset, 0, offset.y * inset);
            }
            foreach (var edge in record.Boundary)
            {
                bool insideA = record.Contains(edge.CellA);
                var cell = insideA ? edge.CellA : edge.CellB;
                var outside = insideA ? edge.CellB : edge.CellA;
                var along = edge.End - edge.Start;
                var a = GlassCorner(edge.Start, cell, outside, -along);
                var b = GlassCorner(edge.End, cell, outside, along);
                var c = b; var d = a;
                a.y = b.y = grid.Habitat.HasTankFloor(cell) ? grid.Habitat.TankFloor(cell) : surface - rules.aquariumDepth;
                c.y = Math.Max(c.y, surface + rules.aquariumWallFreeboard);
                d.y = Math.Max(d.y, surface + rules.aquariumWallFreeboard);
                GroundMeshBuilder.AddQuad(vertices, triangles, a, b, c, d);
                GroundMeshBuilder.AddQuad(vertices, triangles, d, c, b, a);
            }
            if (triangles.Count > 0) AddMesh(GroundMeshBuilder.Finish("Complete aquarium walls " + record.Key, vertices, triangles), glassMaterial);
        }
        public void Dispose()
        { Object.Destroy(root); ironwork.Dispose(); Object.Destroy(glassMaterial); }
    }
}
