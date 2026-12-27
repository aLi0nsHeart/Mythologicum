using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Walkable graveyard enrichment and Yurei sleep sites, separate from grid occupancy.</summary>
    public sealed class GravestoneConstruction : IDisposable
    {
        private readonly SquareBuildGrid grid;
        private readonly EnvironmentGrid environment;
        private readonly Transform parent;
        private readonly Material stoneMaterial;
        private readonly Dictionary<Vector2Int, GameObject> stones = new Dictionary<Vector2Int, GameObject>();
        private bool disposed;
        public EnrichmentVariants Variants { get; } = new EnrichmentVariants(ParkSceneryDefinition.Load()?.gravestones);

        public GravestoneConstruction(SquareBuildGrid grid, EnvironmentGrid environment, Transform parent, Material material)
        {
            this.grid = grid; this.environment = environment; this.parent = parent;
            if (Variants.Count == 0)
                stoneMaterial = new Material(material) { name = "Gravestone stone", color = new Color(.46f, .48f, .49f) };
        }

        public bool Occupies(Vector2Int cell) => stones.ContainsKey(cell);
        internal bool TryRemove(Vector2Int cell) => stones.TryGetValue(cell, out var root) && root.GetComponent<DemolitionTarget>().Demolish();
        public void RefreshTerrain(){foreach(var pair in stones)pair.Value.transform.position=grid.Scenery.Get(SceneryKind.Gravestone,pair.Key).Position(grid);}
        public bool CanPlace(Vector2Int cell)=>CanPlace(new SceneryAnchor(cell));
        public bool CanPlace(SceneryAnchor anchor)
        {
            var cell=anchor.Cell;
            if(!grid.Scenery.Available(anchor))return false;
            if (disposed || !grid.IsAvailable(cell) || Occupies(cell) || environment.GravestonesAt(cell) > 0
                || environment.TreesAt(cell) > 0 || environment.ScarecrowsAt(cell) > 0) return false;
            float half = Mathf.Max(.01f, grid.CellSize / 2f - .08f);
            if(anchor.AtVertex)return SceneryPlacement.Clear(grid,anchor,new Vector3(grid.CellSize*.75f,1.2f,grid.CellSize*.6f));
            return !Physics.CheckBox(grid.CellCenter(cell) + Vector3.up * .65f,
                new Vector3(half, .64f, half), Quaternion.identity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        public bool TryPlace(Vector2Int cell)=>TryPlace(new SceneryAnchor(cell));
        public bool TryPlace(SceneryAnchor anchor, string savedModel = null)
        {
            var cell=anchor.Cell;
            Physics.SyncTransforms();
            if (!CanPlace(anchor) || !environment.AddGravestone(cell)) return false;
            grid.Scenery.Add(SceneryKind.Gravestone,anchor);
            var root = new GameObject($"Gravestone [{cell.x}, {cell.y}]");
            root.transform.SetParent(parent, false); root.transform.position = anchor.Position(grid);
            CreateVisual(root.transform, cell, savedModel);
            float top = 0f;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                top = Mathf.Max(top, renderer.bounds.max.y - root.transform.position.y);
            grid.Scenery.SetStoneTop(cell,top);
            var collider = root.AddComponent<BoxCollider>();
            float height = Mathf.Max(1.2f, root.GetComponentInChildren<Renderer>(true).bounds.size.y);
            collider.isTrigger = true; collider.center = Vector3.up * (height * .5f);
            collider.size = new Vector3(grid.CellSize * .75f, height, grid.CellSize * .6f);
            stones.Add(cell, root);
            root.AddComponent<DemolitionTarget>().Initialize(() =>
            { environment.RemoveGravestone(cell); stones.Remove(cell); Variants.Remove(cell); grid.Scenery.Remove(SceneryKind.Gravestone,cell); });
            return true;
        }

        public void CreateVisual(Transform parent) => CreateVisual(parent, null, null);
        private void CreateVisual(Transform parent, Vector2Int? cell, string savedModel)
        {
            if (Variants.Count > 0) { Variants.Show(parent, 1.5f, 1.7f, cell, savedModel); return; }
            float width = Mathf.Min(1f, grid.CellSize * .65f);
            Part(parent, "Stone base", PrimitiveType.Cube, new Vector3(0f,.12f,0f), new Vector3(width * 1.2f,.24f,.55f));
            Part(parent, "Headstone", PrimitiveType.Cube, new Vector3(0f,.62f,0f), new Vector3(width,.75f,.22f));
            Part(parent, "Rounded crown", PrimitiveType.Sphere, new Vector3(0f,.97f,0f), new Vector3(width,.4f,.22f));
            Part(parent, "Cross upright", PrimitiveType.Cube, new Vector3(0f,.68f,-.13f), new Vector3(.065f,.32f,.04f));
            Part(parent, "Cross arm", PrimitiveType.Cube, new Vector3(0f,.74f,-.13f), new Vector3(.23f,.065f,.04f));
        }

        private void Part(Transform parent, string name, PrimitiveType primitive, Vector3 position, Vector3 scale)
        {
            GameObject part = GameObject.CreatePrimitive(primitive); part.name = name;
            part.transform.SetParent(parent, false); part.transform.localPosition = position; part.transform.localScale = scale;
            part.GetComponent<Collider>().enabled = false;
            part.GetComponent<MeshRenderer>().sharedMaterial = stoneMaterial;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var entry in stones)
            { environment.RemoveGravestone(entry.Key);grid.Scenery.Remove(SceneryKind.Gravestone,entry.Key); if (entry.Value != null) UnityEngine.Object.Destroy(entry.Value); }
            stones.Clear(); UnityEngine.Object.Destroy(stoneMaterial);
        }
    }
}
