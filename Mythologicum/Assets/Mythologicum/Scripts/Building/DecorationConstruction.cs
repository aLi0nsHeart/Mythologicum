using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mythologicum
{
    [Serializable]
    public sealed class SavedDecoration
    {
        public string id;
        public Vector2Int cell;
        public int rotation;
        public float foodRecoveryRemaining;
    }

    public sealed class DecorationRecord
    {
        public DecorationItemDefinition Definition { get; internal set; }
        public Vector2Int Cell { get; internal set; }
        public int Rotation { get; internal set; }
        public GameObject Root { get; internal set; }
        public float FoodRecoveryRemaining { get; internal set; }
    }

    /// <summary>One-square park and tank-floor scenery with shared construction and saving.</summary>
    public sealed partial class DecorationConstruction : IDisposable
    {
        private readonly SquareBuildGrid grid;
        private readonly Transform parent;
        private readonly Material sourceMaterial;
        private readonly Predicate<Vector2Int> occupied;
        private readonly Dictionary<string, DecorationItemDefinition> definitions = new Dictionary<string, DecorationItemDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, Material[]> materials = new Dictionary<string, Material[]>(StringComparer.Ordinal);
        private readonly List<DecorationRecord> records = new List<DecorationRecord>();
        private readonly List<DecorationRecord> foodPlants = new List<DecorationRecord>();
        public IReadOnlyList<DecorationRecord> FoodPlants => foodPlants;
        private readonly Dictionary<Vector2Int, DecorationRecord> cells = new Dictionary<Vector2Int, DecorationRecord>();
        private bool disposed;
        public DecorationDefinition Settings { get; }
        public IReadOnlyList<DecorationRecord> Records => records;
        public DecorationItemDefinition[] Catalogue { get; }

        public DecorationConstruction(SquareBuildGrid grid, Transform parent, Material material,
            DecorationDefinition settings = null, Predicate<Vector2Int> occupied = null)
        {
            this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
            this.parent = parent; sourceMaterial = material ?? throw new ArgumentNullException(nameof(material));
            this.occupied = occupied; Settings = settings != null ? settings : DecorationDefinition.Current;
            Catalogue = Settings.CreateRuntimeCatalog();
            foreach (var item in Catalogue) definitions.Add(item.id, item);
        }

        public DecorationItemDefinition Get(string id) => id != null && definitions.TryGetValue(id, out var item) ? item : null;
        public bool Occupies(Vector2Int cell) => cells.ContainsKey(cell);
        public DecorationRecord RecordAt(Vector2Int cell) => cells.TryGetValue(cell, out var record) ? record : null;
        public static BuildCellContent Content(DecorationItemDefinition item)
            => item.aquariumOnly ? BuildCellContent.AquariumDecoration : item.isFoodPlant ? BuildCellContent.ForagePlant : BuildCellContent.Building;
        public static bool SuitableGround(SquareBuildGrid grid, DecorationItemDefinition item, Vector2Int cell)
            => item != null && grid.Contains(cell) && (item.aquariumOnly
                ? grid.Habitat.IsWater(cell) && grid.Habitat.HasTankFloor(cell)
                    && grid.Habitat.WaterDepth(cell) >= Mathf.Max(item.minimumWaterDepth, Mathf.Max(item.height * item.visualScale.y, item.colliderSize.y) + .4f)
                : grid.GroundWalkable(cell) && !grid.Habitat.IsWater(cell)
                    && (!item.isFoodPlant || !grid.Habitat.IsAquariumFloor(cell)) && (!item.swampOnly || grid.Habitat.IsSwamp(cell)));
        public bool CanPlace(DecorationItemDefinition definition,Vector2Int cell)=>CanPlace(definition,new SceneryAnchor(cell));
        public bool CanPlace(DecorationItemDefinition definition,SceneryAnchor anchor,int rotation=0)
        {
            var cell=anchor.Cell;
            if(!grid.Scenery.Available(anchor))return false;
            var actual = definition != null ? Get(definition.id) : null;
            if (disposed || actual == null || !grid.IsAvailable(cell, actual.aquariumOnly)
                || !SuitableGround(grid, actual, cell) || grid.Tunnels.BankReserved(cell)
                || Occupies(cell) || (occupied?.Invoke(cell) ?? false)) return false;
            float radius = Mathf.Max(.01f, grid.CellSize * .5f - .08f);
            float height = actual.colliderSize.y;
            if(anchor.AtVertex)return SceneryPlacement.Clear(grid,anchor,new Vector3(Mathf.Min(actual.colliderSize.x,grid.CellSize-.1f),height,Mathf.Min(actual.colliderSize.z,grid.CellSize-.1f)),rotation);
            // ParkTerrainSurface puts only its terrain chunks on layer 2, which
            // DefaultRaycastLayers excludes. Walkable hills therefore remain
            // buildable; rocks and other RuntimeGroundMesh obstacles still count.
            return !Physics.CheckBox(grid.CellCenter(cell) + Vector3.up * (height * .5f + .01f),
                new Vector3(radius, height * .5f, radius), Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        public bool TryPlace(DecorationItemDefinition definition,Vector2Int cell,int rotation=0)=>TryPlace(definition,new SceneryAnchor(cell),rotation);
        public bool TryPlace(DecorationItemDefinition definition,SceneryAnchor anchor,int rotation=0)
        {
            var cell=anchor.Cell;
            if (definition == null) return false;
            Physics.SyncTransforms();
            var actual = Get(definition.id);
            if (!CanPlace(definition, anchor,rotation) || !grid.TryOccupy(cell, Content(actual), actual.aquariumOnly)) return false;
            grid.Scenery.Add(SceneryKind.Decoration,anchor);
            rotation = NormalizeRotation(rotation);
            var root = new GameObject("Decoration " + actual.id + " [" + cell.x + ", " + cell.y + "]");
            root.transform.SetParent(parent, false); root.transform.position = anchor.Position(grid);
            root.transform.rotation = Quaternion.Euler(0, -90 * rotation, 0);
            CreateVisual(root.transform, actual);
            var collider = root.AddComponent<BoxCollider>();
            // Reserve the floor for construction, but allow swimming in the water column above.
            // Trigger picking keeps the shared demolition tool working without blocking aquatic navigation.
            collider.isTrigger = actual.aquariumOnly || actual.isFoodPlant;
            float maximumWidth = Mathf.Max(.01f, grid.CellSize - .1f);
            collider.size = new Vector3(Mathf.Min(actual.colliderSize.x, maximumWidth), actual.colliderSize.y,
                Mathf.Min(actual.colliderSize.z, maximumWidth));
            collider.center = Vector3.up * collider.size.y * .5f;
            var record = new DecorationRecord { Definition = actual, Cell = cell, Rotation = rotation, Root = root };
            records.Add(record); cells.Add(cell, record);
            if(actual.isFoodPlant) foodPlants.Add(record);
            root.AddComponent<DemolitionTarget>().Initialize(new ConstructionSite(ConstructionPart.Decoration, cell), () =>
            {
                cells.Remove(cell); records.Remove(record); foodPlants.Remove(record); grid.TryRemove(cell, Content(actual));grid.Scenery.Remove(SceneryKind.Decoration,cell);
            });
            return true;
        }

        public static int NormalizeRotation(int rotation) => (rotation % 4 + 4) % 4;
        public bool TryRemove(Vector2Int cell) => cells.TryGetValue(cell, out var record)
            && record.Root != null && record.Root.GetComponent<DemolitionTarget>().Demolish();
        public void RefreshTerrain()
        { foreach (var record in records) if (record.Root != null) record.Root.transform.position = grid.Scenery.Get(SceneryKind.Decoration,record.Cell).Position(grid); }
        public List<SavedDecoration> Capture()
        {
            var result = new List<SavedDecoration>(records.Count);
            foreach (var item in records) result.Add(new SavedDecoration { id = item.Definition.id, cell = item.Cell, rotation = item.Rotation,
                foodRecoveryRemaining = item.FoodRecoveryRemaining });
            return result;
        }

        public GameObject CreateVisual(Transform parent, DecorationItemDefinition definition)
        {
            if (disposed || definition == null || Get(definition.id) == null) return null;
            var item = Get(definition.id);
            var visual = new GameObject("Decoration artwork"); visual.transform.SetParent(parent, false);
            if (item.visualPrefab != null)
            {
                var model = Object.Instantiate(item.visualPrefab, visual.transform);
                model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
                foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                foreach (var light in model.GetComponentsInChildren<Light>(true)) light.enabled = false;
            }
            else
            {
                var palette = Palette(item);
                switch (item.visualKind)
                {
                    case DecorationVisualKind.Streetlamp: Lamp(visual.transform, item.height, palette); break;
                    case DecorationVisualKind.WoodenSign: Sign(visual.transform, item.height, palette); break;
                    default: Scenery(visual.transform, item, palette); break;
                }
                CombineArtwork(visual.transform, palette);
            }
            visual.transform.localScale = item.visualScale;
            visual.transform.localRotation = Quaternion.Euler(0, item.visualYaw, 0);
            return visual;
        }

        private Material[] Palette(DecorationItemDefinition item)
        {
            if (materials.TryGetValue(item.id, out var value)) return value;
            var frame = new Material(sourceMaterial) { name = "Decoration " + item.id + " frame", color = item.frameColor };
            var accent = new Material(sourceMaterial) { name = "Decoration " + item.id + " trim", color = item.accentColor };
            var panel = new Material(sourceMaterial) { name = "Decoration " + item.id + " panel", color = item.panelColor };
            foreach (var material in new[] { frame, accent, panel })
            {
                material.DisableKeyword("_EMISSION");
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
            }
            if (item.visualKind == DecorationVisualKind.Streetlamp && panel.HasProperty("_EmissionColor"))
            { panel.EnableKeyword("_EMISSION"); panel.SetColor("_EmissionColor", item.panelColor * item.emissionIntensity); }
            value = new[] { frame, accent, panel }; materials.Add(item.id, value); return value;
        }

        private static void Sign(Transform parent, float h, Material[] palette)
        {
            Part(parent, "Foot", PrimitiveType.Cylinder, new Vector3(0, h * .025f, 0), new Vector3(h * .24f, h * .025f, h * .24f), palette[1]);
            Part(parent, "Wooden post", PrimitiveType.Cylinder, new Vector3(0, h * .45f, 0), new Vector3(h * .065f, h * .45f, h * .065f), palette[0]);
            Part(parent, "Sign board", PrimitiveType.Cube, new Vector3(-h * .07f, h * .8f, 0), new Vector3(h * .57f, h * .25f, h * .055f), palette[2]);
            // A rotated square gives the timber arrow a pointed end without text labels.
            var point = Part(parent, "Arrow point", PrimitiveType.Cube, new Vector3(h * .21f, h * .8f, 0), new Vector3(h * .176f, h * .176f, h * .056f), palette[2]);
            point.transform.localRotation = Quaternion.Euler(0, 0, 45);
            foreach (float x in new[] { -.26f, .08f }) foreach (float y in new[] { .73f, .87f })
                Part(parent, "Brass rivet", PrimitiveType.Sphere, new Vector3(h * x, h * y, -h * .033f), Vector3.one * h * .024f, palette[1]);
        }

        private static void Lamp(Transform parent, float h, Material[] palette)
        {
            Part(parent, "Brass foot", PrimitiveType.Cylinder, new Vector3(0, h * .025f, 0), new Vector3(h * .2f, h * .025f, h * .2f), palette[1]);
            Part(parent, "Iron base", PrimitiveType.Cylinder, new Vector3(0, h * .09f, 0), new Vector3(h * .115f, h * .065f, h * .115f), palette[0]);
            Part(parent, "Iron column", PrimitiveType.Cylinder, new Vector3(0, h * .43f, 0), new Vector3(h * .043f, h * .34f, h * .043f), palette[0]);
            Part(parent, "Collar", PrimitiveType.Cylinder, new Vector3(0, h * .72f, 0), new Vector3(h * .09f, h * .025f, h * .09f), palette[1]);
            Part(parent, "Lantern base", PrimitiveType.Cube, new Vector3(0, h * .77f, 0), new Vector3(h * .19f, h * .035f, h * .19f), palette[1]);
            Part(parent, "Warm lantern glass", PrimitiveType.Cube, new Vector3(0, h * .85f, 0), new Vector3(h * .125f, h * .13f, h * .125f), palette[2]);
            foreach (float x in new[] { -.079f, .079f }) foreach (float z in new[] { -.079f, .079f })
                Part(parent, "Lantern frame", PrimitiveType.Cube, new Vector3(h * x, h * .85f, h * z), new Vector3(h * .022f, h * .17f, h * .022f), palette[0]);
            Part(parent, "Lantern roof", PrimitiveType.Sphere, new Vector3(0, h * .94f, 0), new Vector3(h * .23f, h * .06f, h * .23f), palette[0]);
            Part(parent, "Finial", PrimitiveType.Sphere, new Vector3(0, h * .984f, 0), Vector3.one * h * .035f, palette[1]);
        }

        private static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(type); part.name = name; part.transform.SetParent(parent, false);
            part.transform.localPosition = position; part.transform.localScale = scale;
            part.GetComponent<Collider>().enabled = false; part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
        }

        public void Dispose()
        {
            if (disposed) return; disposed = true;
            foreach (var item in records)
            {
                grid.TryRemove(item.Cell, Content(item.Definition));
                grid.Scenery.Remove(SceneryKind.Decoration,item.Cell);
                if (item.Root == null) continue;
                foreach (var collider in item.Root.GetComponentsInChildren<Collider>()) collider.enabled = false;
                Object.Destroy(item.Root);
            }
            records.Clear(); cells.Clear(); foodPlants.Clear();
            foreach (var palette in materials.Values) foreach (var material in palette) Object.Destroy(material);
            materials.Clear();
        }
    }
}
