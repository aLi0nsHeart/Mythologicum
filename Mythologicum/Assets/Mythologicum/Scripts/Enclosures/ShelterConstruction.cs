using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>Walkable cave mouths and persistent burrow mounds, separate from path/building occupancy.</summary>
    public sealed class ShelterConstruction : IDisposable
    {
        private readonly SquareBuildGrid grid;
        private readonly EnvironmentGrid environment;
        private readonly Transform parent;
        private readonly ShelterDefinition settings;
        private readonly Material rock, opening, dirt, twigs;
        private readonly Dictionary<Vector2Int, GameObject> views = new Dictionary<Vector2Int, GameObject>();
        private readonly Predicate<Vector2Int> foreignOccupancy;
        private bool disposed;
        public CreatureShelterRegistry Registry { get; }
        public float CaveCost => settings.caveConstructionCost;
        public IEnumerable<Vector2Int> Cells => Registry.Cells;
        public ShelterConstruction(SquareBuildGrid grid, EnvironmentGrid environment, Transform parent, Material material,
            ShelterDefinition settings = null, Predicate<Vector2Int> foreignOccupancy = null)
        {
            this.grid = grid; this.environment = environment; this.parent = parent;
            this.settings = settings != null ? settings : ShelterDefinition.Current; this.foreignOccupancy = foreignOccupancy;
            Registry = new CreatureShelterRegistry(grid, this.settings.caveCapacity, this.settings.burrowCapacity);
            rock = new Material(material) { name = "Shelter rock", color = this.settings.rockColor };
            opening = new Material(material) { name = "Shelter entrance", color = this.settings.entranceColor };
            dirt = new Material(material) { name = "Burrow soil", color = this.settings.dirtColor };
            twigs = new Material(material) { name = "Nest branches", color = this.settings.twigColor };
        }
        public bool Occupies(Vector2Int cell) => Registry.Occupies(cell);
        public bool CanPlaceCave(Vector2Int cell) => CanPlace(cell);
        private bool CanPlace(Vector2Int cell)
        {
            if (disposed || !grid.IsAvailable(cell) || !grid.GroundWalkable(cell) || Occupies(cell) || foreignOccupancy?.Invoke(cell) == true
                || environment.TreesAt(cell) > 0 || environment.GravestonesAt(cell) > 0 || environment.ScarecrowsAt(cell) > 0) return false;
            float half = Mathf.Max(.01f, grid.CellSize / 2 - .08f);
            return !Physics.CheckBox(grid.CellCenter(cell) + Vector3.up * .65f, new Vector3(half, .64f, half),
                Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }
        public bool TryPlaceCave(Vector2Int cell) => TryPlace(cell, ConstructedShelterKind.Cave);
        public bool TryEnsureBurrow(Vector2Int cell) => Registry.Contains(cell, ConstructedShelterKind.Burrow)
            || CreatureBurrowing.CanDigGround(grid, cell) && TryPlace(cell, ConstructedShelterKind.Burrow);
        public bool CanPlaceNest(Vector2Int cell) => !disposed && grid.IsAvailable(cell) && grid.GroundWalkable(cell)
            && !Registry.Occupies(cell) && foreignOccupancy?.Invoke(cell) != true
            && environment.GravestonesAt(cell) == 0 && environment.ScarecrowsAt(cell) == 0;
        public bool TryEnsureNest(Vector2Int cell, float height) => Registry.Contains(cell, ConstructedShelterKind.Nest) || TryPlace(cell, ConstructedShelterKind.Nest, height);
        private bool TryPlace(Vector2Int cell, ConstructedShelterKind kind, float offset = 0)
        {
            Physics.SyncTransforms();
            bool suitable = kind == ConstructedShelterKind.Nest ? CanPlaceNest(cell) : CanPlace(cell);
            if (!suitable || !Registry.TryAdd(cell, kind, offset)) return false;
            var root = new GameObject(kind == ConstructedShelterKind.Cave ? "Cave shelter" : "Burrow mound");
            root.name = kind == ConstructedShelterKind.Nest ? "Creature-built nest" : root.name;
            root.transform.SetParent(parent, false);
            PositionShelter(root.transform, cell);
            if (kind == ConstructedShelterKind.Cave) CreateCaveVisual(root.transform);
            else CreateWovenShelter(root.transform, cell, kind == ConstructedShelterKind.Burrow);
            var collider = root.AddComponent<BoxCollider>(); collider.isTrigger = true;
            float height = kind == ConstructedShelterKind.Cave ? settings.caveHeight : kind == ConstructedShelterKind.Nest ? .3f : settings.burrowHeight;
            collider.center = Vector3.up * height * .5f; collider.size = new Vector3(grid.CellSize * .88f, height, grid.CellSize * .88f);
            views.Add(cell, root);
            var site = kind == ConstructedShelterKind.Cave ? new ConstructionSite(ConstructionPart.Cave, cell) : default;
            root.AddComponent<DemolitionTarget>().Initialize(site, () => { Registry.TryRemove(cell); views.Remove(cell); });
            return true;
        }
        public bool TryRemove(Vector2Int cell) => views.TryGetValue(cell, out var root) && root != null && root.GetComponent<DemolitionTarget>().Demolish();
        public List<SavedShelter> Capture() => Registry.Capture();
        public bool Restore(SavedShelter saved) => saved != null && Enum.IsDefined(typeof(ConstructedShelterKind), saved.kind) && TryPlace(saved.cell, saved.kind, saved.height);
        public void RefreshTerrain()
        {
            foreach (var pair in views)
                if (pair.Value != null) PositionShelter(pair.Value.transform, pair.Key);
        }
        private void PositionShelter(Transform owner, Vector2Int cell)
        {
            bool nest = Registry.Contains(cell, ConstructedShelterKind.Nest);
            var point = nest ? grid.Scenery.ResourcePosition(grid, cell) : grid.CellCenter(cell);
            owner.position = point + Vector3.up * Registry.HeightAt(cell);
            if (!Registry.Contains(cell, ConstructedShelterKind.Burrow)) return;

            // Keep the entrance flush with the ground, including after terraforming.
            float radius = grid.CellSize * .3f;
            var x = Vector3.right * radius;
            var z = Vector3.forward * radius;
            var normal = new Vector3(grid.GroundHeight(point - x) - grid.GroundHeight(point + x),
                2 * radius, grid.GroundHeight(point - z) - grid.GroundHeight(point + z));
            owner.rotation = Quaternion.FromToRotation(Vector3.up, normal);
        }
        private void CreateWovenShelter(Transform owner, Vector2Int cell, bool burrow)
        {
            // Stable across save/load without consuming the simulation's random stream.
            uint hash = unchecked((uint)cell.x * 73856093u ^ (uint)cell.y * 19349663u);
            var meshes = settings.nestMeshes;
            if (meshes == null || meshes.Length == 0) meshes = ShelterDefinition.Current.nestMeshes;
            var mesh = meshes?.Length > 0 ? meshes[hash % meshes.Length] : null;
            if (mesh != null)
            {
                var bowl = new GameObject(mesh.name);
                bowl.transform.SetParent(owner, false);
                float width = grid.CellSize * (burrow ? .69f : .88f);
                float height = burrow ? settings.burrowHeight : .3f;
                // Bury the rim of the inverted bowl, or seat the nest floor at the bird's landing point.
                float embed = burrow ? .45f : Registry.HeightAt(cell) > 0 ? .32f : .07f;
                bowl.transform.localPosition = Vector3.up * (burrow ? height : -height * embed);
                bowl.transform.localRotation = Quaternion.Euler(burrow ? 180 : 0, (hash >> 8) % 360, 0);
                bowl.transform.localScale = new Vector3(width, height * (1 + embed) / mesh.bounds.size.y, width);
                bowl.AddComponent<MeshFilter>().sharedMesh = mesh;
                bowl.AddComponent<MeshRenderer>().sharedMaterial = burrow ? dirt : twigs;
            }
            if (burrow) CreateBurrowEntrance(owner);
            else if (mesh == null) Part(owner, "Nest lining", PrimitiveType.Sphere, Vector3.zero,
                new Vector3(grid.CellSize * .65f, .15f, grid.CellSize * .65f), twigs);
        }
        public void CreateCaveVisual(Transform owner)
        {
            float width = grid.CellSize * .96f, height = settings.caveHeight;
            Part(owner, "Dark cave mouth", PrimitiveType.Cube, new Vector3(0, height * .36f, -.15f), new Vector3(width * .64f, height * .72f, .2f), opening);
            for (int side = -1; side <= 1; side += 2)
                Part(owner, "Cave rock wall", PrimitiveType.Sphere, new Vector3(side * width * .43f, height * .45f, .12f),
                    new Vector3(width * .42f, height, grid.CellSize * .9f), rock);
            Part(owner, "Cave roof", PrimitiveType.Sphere, new Vector3(0, height * .82f, .2f), new Vector3(width * 1.2f, height * .45f, grid.CellSize), rock);
            Part(owner, "Cave entrance ground", PrimitiveType.Cube, new Vector3(0, .04f, -.05f), new Vector3(width * .82f, .08f, grid.CellSize * .84f), dirt);
        }
        private void CreateBurrowEntrance(Transform owner)
        {
            var entrance = new GameObject("Burrow entrance");
            entrance.transform.SetParent(owner, false);
            entrance.transform.localPosition = Vector3.back * (grid.CellSize * .045f);
            entrance.transform.localScale = new Vector3(grid.CellSize, settings.burrowHeight, grid.CellSize);
            entrance.AddComponent<MeshFilter>().sharedMesh = settings.burrowEntrance != null
                ? settings.burrowEntrance : ShelterDefinition.Current.burrowEntrance;
            entrance.AddComponent<MeshRenderer>().sharedMaterials = new[] { dirt, opening };
        }
        private static void Part(Transform owner, string name, PrimitiveType kind, Vector3 point, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(kind); part.name = name; part.transform.SetParent(owner, false);
            part.transform.localPosition = point; part.transform.localScale = size; part.GetComponent<Collider>().enabled = false;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
        public void Dispose()
        {
            if (disposed) return; disposed = true;
            foreach (var pair in views) { Registry.TryRemove(pair.Key); if (pair.Value != null) UnityEngine.Object.Destroy(pair.Value); }
            views.Clear(); UnityEngine.Object.Destroy(rock); UnityEngine.Object.Destroy(opening); UnityEngine.Object.Destroy(dirt);
            UnityEngine.Object.Destroy(twigs);
        }
    }
}
