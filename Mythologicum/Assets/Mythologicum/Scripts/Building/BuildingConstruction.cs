using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mythologicum
{
    public sealed class BuildingConstruction
    {
        private sealed class View
        {
            public Transform Root;
            public AttractionVisualAnimator Ride;
            public MeshRenderer Body;
            public MeshRenderer Marker;
            public bool? LastOpen;
        }
        public ParkBuildingNetwork Network { get; }
        private readonly SquareBuildGrid grid;
        private readonly Transform parent;
        private readonly Material material, entranceMaterial;
        private readonly Dictionary<ParkBuildingRecord, View> views = new Dictionary<ParkBuildingRecord, View>();
        private readonly Collider[] pettingOverlap = new Collider[64];
        public Func<ParkBuildingRecord, int> AttractionOccupancy { get; set; }
        public Func<ParkBuildingRecord, bool> CanDemolish { get; set; }

        public BuildingConstruction(SquareBuildGrid grid, FenceLayout fences, Transform parent,
            Material material, Material entranceMaterial)
        {
            this.grid = grid;
            this.parent = parent;
            this.material = material;
            this.entranceMaterial = entranceMaterial;
            Network = new ParkBuildingNetwork(grid, fences);
        }

        public bool CanPlace(BuildingFootprint footprint)
        {
            if (!Network.CanPlace(footprint)) return false;
            if(grid.Terrain!=null&&footprint.RequiresFoundation&&!Network.RestoringSave&&!grid.Terrain.TryPlanFoundation(footprint,grid,out _))return false;
            Vector3 half = new Vector3(footprint.Width * grid.CellSize / 2f - 0.05f,
                footprint.Definition.height / 2f - 0.01f, footprint.Depth * grid.CellSize / 2f - 0.05f);
            if (footprint.IsFenceMounted && !footprint.Definition.HasFenceRoom)
                half = footprint.RearEdge.AlongX ? new Vector3(grid.CellSize / 2f - .05f, half.y, FenceConstruction.Thickness / 2f)
                    : new Vector3(FenceConstruction.Thickness / 2f, half.y, grid.CellSize / 2f - .05f);
            Vector3 center = PreviewPosition(footprint) + Vector3.up * footprint.Definition.height / 2f;
            if (footprint.Definition.attraction?.kind == AttractionKind.PettingZoo)
            {
                int count = Physics.OverlapBoxNonAlloc(center, half, pettingOverlap, Quaternion.identity,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool blocked = count >= pettingOverlap.Length;
                for (int i = 0; i < count; i++)
                {
                    var collider = pettingOverlap[i]; pettingOverlap[i] = null;
                    var fence = collider != null ? collider.GetComponentInParent<FenceSegment>() : null;
                    if (fence == null || !fence.Edge.Equals(footprint.RearEdge)) blocked = true;
                }
                if (blocked) return false;
            }
            else if (Physics.CheckBox(center, half, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            return !Physics.CheckBox(AccessPosition(footprint) + Vector3.up * 0.5f,
                new Vector3(grid.CellSize / 2f - 0.05f, 0.49f, grid.CellSize / 2f - 0.05f),
                Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        public bool TryPlace(BuildingFootprint footprint)
        {
            Physics.SyncTransforms();
            if (!CanPlace(footprint)) return false;
            ParkBuildingRecord record = Network.TryPlace(footprint);
            if (record == null) return false;
            if(grid.Terrain!=null&&footprint.RequiresFoundation)
            {
                if(!Network.RestoringSave)
                {
                    if(!grid.Terrain.TryPlanFoundation(footprint,grid,out var plan)){Network.Remove(record);return false;}
                    grid.Terrain.Apply(plan);
                }
                if(!grid.Terrain.RegisterFoundation(record,footprint)){Network.Remove(record);return false;}
            }
            BuildingDefinition definition = footprint.Definition;
            var root = new GameObject(Loc.InternalName(definition.displayName));
            root.AddComponent<BuildingSelection>().Initialize(record);
            root.transform.SetParent(parent);
            root.transform.position = PreviewPosition(footprint);
            root.transform.rotation = Quaternion.Euler(0f, -90f * footprint.Rotation, 0f);
            Vector3 size = new Vector3(definition.width * grid.CellSize - 0.16f,
                definition.height, definition.depth * grid.CellSize - 0.16f);
            var collider = root.AddComponent<BoxCollider>();
            collider.size = footprint.IsFenceMounted && !definition.HasFenceRoom ? new Vector3(grid.CellSize - .1f, definition.height, FenceConstruction.Thickness) : size;
            collider.isTrigger = footprint.IsFenceMounted && !definition.HasFenceRoom;
            collider.center = Vector3.up * definition.height / 2f;
            GameObject body = CreateVisual(root.transform, definition, footprint);
            var ride = body.GetComponent<AttractionVisualAnimator>();
            if (ride == null && definition.IsAttraction)
            { ride = body.AddComponent<AttractionVisualAnimator>(); ride.Initialize(definition); }
            if (ride != null) ride.Bind(() => Network.Contains(record) ? AttractionOccupancy?.Invoke(record) ?? 0 : 0);
            float doorX = (definition.DoorColumn + 0.5f - definition.width / 2f) * grid.CellSize;
            GameObject marker = Part(root.transform, definition.RequiresPathConnection ? "Connect a path here" : "Animal release point",
                footprint.IsFenceMounted ? root.transform.InverseTransformPoint(grid.CellCenter(footprint.AccessCell) + Vector3.up * .14f)
                    : new Vector3(doorX, 0.14f, -(definition.depth + 1) * grid.CellSize / 2f),
                new Vector3(grid.CellSize * 0.6f, 0.08f, grid.CellSize * 0.6f), entranceMaterial);
            views.Add(record, new View { Root = root.transform, Ride = ride, Body = definition.visualPrefab == null ? body.GetComponent<MeshRenderer>() : null,
                Marker = marker.GetComponent<MeshRenderer>() });
            root.AddComponent<DemolitionTarget>().Initialize(ConstructionSite.Building(footprint), () =>
            {
                Network.Remove(record);
                grid.Terrain?.ReleaseFoundation(record);
                views.Remove(record);
            }, () => CanDemolish?.Invoke(record) ?? true);
            return true;
        }
        private Vector3 AccessPosition(BuildingFootprint footprint)
        { var p = grid.CellCenter(footprint.AccessCell); if (footprint.Definition.requiresWater) p.y = grid.Habitat.WaterLevel(footprint.AccessCell); return p; }

        public Vector3 PreviewPosition(BuildingFootprint footprint)
        {
            var position=footprint.Center(grid);
            if(grid.Terrain!=null&&footprint.RequiresFoundation&&!Network.RestoringSave&&grid.Terrain.TryPlanFoundation(footprint,grid,out var plan))position.y=grid.Origin.y+plan.Level;
            return position;
        }

        internal bool TryRemove(ParkBuildingRecord record)
        {
            if (record == null || !Network.Contains(record)) return false;
            foreach (var selection in parent.GetComponentsInChildren<BuildingSelection>())
                if (selection.Record == record) return selection.GetComponent<DemolitionTarget>().Demolish();
            return false;
        }

        internal Transform TransformFor(ParkBuildingRecord record) => views.TryGetValue(record, out var view) ? view.Root : null;
        public AttractionVisualAnimator AttractionVisualFor(ParkBuildingRecord record) => views.TryGetValue(record, out var view) ? view.Ride : null;

        // Shared by placement and its ghost; creates no occupancy, labels or gameplay components.
        public GameObject CreateVisual(Transform parent, BuildingDefinition definition, BuildingFootprint? footprint = null)
        {
            if(definition.IsAquariumAttraction&&footprint.HasValue)return AquariumAttractionVisuals.Create(parent,definition,grid,footprint.Value,material);
            Vector3 size = new Vector3(definition.width * grid.CellSize - 0.16f,
                definition.height, definition.depth * grid.CellSize - 0.16f);
            bool resting = definition.kind == BuildingKind.RestArea;
            GameObject body;
            if (definition.visualPrefab != null)
                body = CreateModel(parent, definition, size);
            else if (definition.IsAttraction)
                return AttractionVisuals.Create(parent, definition, size, material);
            else if(definition.kind==BuildingKind.Loudspeaker)
            {
                body=Part(parent,"Speaker mast",Vector3.up*size.y*.45f,new Vector3(.18f,size.y*.9f,.18f),material);
                for(int side=-1;side<=1;side+=2)
                    Part(parent,"Directional speaker",new Vector3(side*.3f,size.y*.8f,0),new Vector3(.6f,.5f,.5f),entranceMaterial);
                return body;
            }
            else if(definition.kind==BuildingKind.Watchtower)
            {
                float platform=Mathf.Max(.5f,definition.height-(Resources.Load<StaffDefinition>("Staff/DefaultStaff")?.watchtowerPlatformInset??.5f));
                body=Part(parent,"Sniper platform",Vector3.up*(platform-.15f),new Vector3(size.x,.3f,size.z),material);
                for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                    Part(parent,"Tower support",new Vector3(x*size.x*.4f,platform*.5f,z*size.z*.4f),new Vector3(.3f,platform,.3f),material);
                Part(parent,"Rear parapet",new Vector3(0,platform+.35f,size.z*.46f),new Vector3(size.x,.7f,.2f),entranceMaterial);
                for(int x=-1;x<=1;x+=2)
                    Part(parent,"Side parapet",new Vector3(x*size.x*.46f,platform+.35f,0),new Vector3(.2f,.7f,size.z),entranceMaterial);
                Part(parent,"Access ladder",new Vector3(0,platform*.5f,-size.z*.4f),new Vector3(.7f,platform,.15f),entranceMaterial);
                return body;
            }
            else if (definition.kind == BuildingKind.FishDispenser)
            {
                body = Part(parent, "Floating fish feeder", Vector3.up * .08f,
                    new Vector3(size.x, .16f, size.z), material);
                Part(parent, "Fish supply hopper", Vector3.up * .45f, new Vector3(size.x*.55f, .65f, size.z*.55f), entranceMaterial);
                Part(parent, "Fish release chute", new Vector3(0,-.18f,-size.z*.4f), new Vector3(.3f,.6f,.3f), material);
                return body;
            }
            else if (resting)
            {
                float benchWidth = size.x * 0.8f;
                body = Part(parent, "Bench seat", new Vector3(0f, 0.65f, 0.2f),
                    new Vector3(benchWidth, 0.18f, 0.7f), material);
                Part(parent, "Bench back", new Vector3(0f, 1.03f, 0.51f),
                    new Vector3(benchWidth, 0.5f, 0.15f), material);
                for (int side = -1; side <= 1; side += 2)
                    Part(parent, "Bench support", new Vector3(side * benchWidth * 0.4f, 0.3f, 0.2f),
                        new Vector3(0.18f, 0.6f, 0.6f), material);
            }
            else body = Part(parent, "Building", Vector3.up * definition.height / 2f, size, material);
            float doorX = (definition.DoorColumn + 0.5f - definition.width / 2f) * grid.CellSize;
            if (!resting && definition.visualPrefab == null)
                Part(parent, "Dedicated entrance", new Vector3(doorX, 0.8f, -definition.depth * grid.CellSize / 2f),
                    new Vector3(grid.CellSize * 0.5f, 1.6f, 0.12f), entranceMaterial);
            return body;
        }

        private static GameObject CreateModel(Transform parent, BuildingDefinition definition, Vector3 size)
        {
            GameObject model = Object.Instantiate(definition.visualPrefab, parent, false);
            model.transform.localRotation = Quaternion.Euler(0f, definition.visualYaw, 0f);
            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return model;
            Bounds bounds = ModelBounds(parent, renderers);
            float scale = Mathf.Min(size.x / Mathf.Max(0.001f, bounds.size.x),
                size.y / Mathf.Max(0.001f, bounds.size.y), size.z / Mathf.Max(0.001f, bounds.size.z));
            model.transform.localScale *= scale;
            bounds = ModelBounds(parent, renderers);
            model.transform.localPosition += new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            return model;
        }

        private static Bounds ModelBounds(Transform parent, Renderer[] renderers)
        {
            Bounds bounds = new Bounds();
            bool initialized = false;
            foreach (Renderer renderer in renderers)
            {
                Bounds local = renderer.localBounds;
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                        {
                            Vector3 corner = local.center + Vector3.Scale(local.extents, new Vector3(x, y, z));
                            Vector3 point = parent.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                            if (!initialized) { bounds = new Bounds(point, Vector3.zero); initialized = true; }
                            else bounds.Encapsulate(point);
                        }
            }
            return bounds;
        }

        private static GameObject Part(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.GetComponent<Collider>().enabled = false;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        public void Refresh(Camera camera)
        {
            Network.Refresh();
            foreach (var pair in views)
            {
                ParkBuildingRecord record = pair.Key;
                View view = pair.Value;
                if (record.Footprint.IsFenceMounted || record.Footprint.Definition.requiresWater)
                {
                    view.Root.position = record.Footprint.Center(grid);
                    view.Marker.transform.position = AccessPosition(record.Footprint) + Vector3.up * .14f;
                }
                if (view.LastOpen == record.IsOpen) continue;
                view.LastOpen = record.IsOpen;
                Color color = record.IsOpen ? record.Footprint.Definition.openColor : new Color(0.85f, 0.12f, 0.1f);
                var properties = new MaterialPropertyBlock();
                properties.SetColor("_BaseColor", color);
                properties.SetColor("_Color", color);
                if (view.Body != null) view.Body.SetPropertyBlock(properties);
                // Keep the model's authored palette; mark only entrances still needing a path.
                properties.SetColor("_BaseColor", record.IsOpen ? entranceMaterial.color : new Color(0.85f, 0.12f, 0.1f));
                properties.SetColor("_Color", record.IsOpen ? entranceMaterial.color : new Color(0.85f, 0.12f, 0.1f));
                view.Marker.SetPropertyBlock(properties);
                view.Marker.enabled = record.Footprint.Definition.RequiresPathConnection && !record.IsOpen;
            }
        }
    }
}
