using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed class FenceConstruction
    {
        public const float Height = 1.6f;
        public const float SpikedHeight = 2.15f;
        public const float HeavyHeight = 2.7f;
        public const float Thickness = 0.14f;
        public FenceLayout Layout { get; }
        private readonly SquareBuildGrid grid;
        private readonly Transform parent;
        private readonly Material material;
        private readonly Material gateMaterial;
        private readonly FenceVisualCatalog visuals;
        private readonly Dictionary<FenceEdge, GameObject> objects = new Dictionary<FenceEdge, GameObject>();
        private static Mesh spikeMesh;
        private readonly Dictionary<FenceKind,Material> terrainMaterials=new Dictionary<FenceKind,Material>();
        private Material windowGlassMaterial;
        private Material windowFrameMaterial;
        private Material deepFoundationMaterial;
        private readonly FenceFoundationVisual deepFoundation;
        private System.Func<IEnumerable<ParkBuildingRecord>> pettingBuildings;
        private readonly HashSet<FenceEdge> pettingPortals = new HashSet<FenceEdge>();
        private readonly HashSet<FenceEdge> viewingBuildings = new HashSet<FenceEdge>();
        private readonly Dictionary<FenceEdge, bool> visualGates = new Dictionary<FenceEdge, bool>();
        private readonly List<FenceEdge> removedObjects = new List<FenceEdge>(), changedObjects = new List<FenceEdge>();
        private int supportFloorRevision=-1,supportWaterRevision=-1;
        public void ConfigurePettingEntrances(System.Func<IEnumerable<ParkBuildingRecord>> records) => pettingBuildings = records;
        public static float HeightFor(FenceKind kind) => kind == FenceKind.Heavy ? HeavyHeight
            : kind == FenceKind.Spiked || kind == FenceKind.Sanctified ? SpikedHeight : Height;

        public FenceConstruction(SquareBuildGrid grid, Transform parent, Material material, Material gateMaterial = null, FenceVisualCatalog visuals = null, FenceRules rules = null)
        {
            this.grid = grid;
            this.parent = parent;
            this.material = material;
            this.visuals = visuals;
            deepFoundation = visuals != null && visuals.deepFoundation != null ? visuals.deepFoundation : new FenceFoundationVisual();
            deepFoundation.Validate();
            this.gateMaterial = gateMaterial != null ? gateMaterial : material;
            Layout = new FenceLayout(grid, rules);
        }

        public bool CanPlace(FenceEdge edge, FenceKind kind = FenceKind.Wooden)
        {
            if (!Layout.Contains(edge)) return false;
            if (Layout.HasFence(edge)) return !Layout.IsGate(edge);
            if (Layout.WouldSplitPath(edge)) return false;
            float height = HeightFor(kind);
            Vector3 half = edge.AlongX ? new Vector3(grid.CellSize / 2f - 0.01f, height / 2f - 0.01f, Thickness / 2f)
                : new Vector3(Thickness / 2f, height / 2f - 0.01f, grid.CellSize / 2f - 0.01f);
            return !Physics.CheckBox(Layout.Center(edge) + Vector3.up * height / 2f, half,
                Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        public bool TryPlace(FenceEdge edge, FenceKind kind = FenceKind.Wooden)
        {
            if (!CanPlace(edge, kind)) return false;
            if (Layout.HasFence(edge))
            {
                if (Layout.KindAt(edge) == kind) return true;
                if (!Layout.TrySetKind(edge, kind)) return false;
                RemoveObject(edge);
            }
            else if (!Layout.TryAdd(edge, kind)) return false;
            CreateObject(edge, false);
            return true;
        }

        public bool CanPlaceGate(FenceEdge edge) => !grid.Tunnels.Uses(edge) && Layout.HasFence(edge) && !Layout.IsGate(edge) && !Layout.HasWindow(edge) && !pettingPortals.Contains(edge) && !viewingBuildings.Contains(edge);
        public bool CanPlaceWindow(FenceEdge edge) => !grid.Tunnels.Uses(edge) && Layout.HasFence(edge) && !Layout.IsGate(edge) && !Layout.HasWindow(edge) && !pettingPortals.Contains(edge) && !viewingBuildings.Contains(edge);

        public bool TryPlaceWindow(FenceEdge edge, float price)
        {
            if (!CanPlaceWindow(edge) || !Layout.TrySetWindow(edge, price)) return false;
            RemoveObject(edge); CreateObject(edge, false); return true;
        }

        internal bool RestoreSegment(FenceEdge edge, FenceKind kind, bool gate, float health)
        {
            if (!Layout.TryAdd(edge, kind)) return false;
            if (gate && !Layout.TrySetGate(edge)) { Layout.TryRemove(edge); return false; }
            if (!Layout.RestoreHealth(edge, health)) { Layout.TryRemove(edge); return false; }
            CreateObject(edge, gate); return true;
        }

        public bool TryPlaceGate(FenceEdge edge)
        {
            if (!CanPlaceGate(edge) || !Layout.TrySetGate(edge)) return false;
            RemoveObject(edge);
            CreateObject(edge, true);
            return true;
        }

        // Replacing the visual must not invoke demolition's layout-removal callback.
        private void RemoveObject(FenceEdge edge)
        {
            if (!objects.TryGetValue(edge, out GameObject old)) return;
            foreach (Collider collider in old.GetComponentsInChildren<Collider>()) collider.enabled = false;
            old.SetActive(false);
            Object.Destroy(old);
            objects.Remove(edge);
            visualGates.Remove(edge);
        }

        /// <summary>Synchronizes simulation damage with visuals; partial damage does not rebuild imported models.</summary>
        public void Refresh(Camera camera = null)
        {
            if(supportFloorRevision!=grid.Habitat.FloorRevision||supportWaterRevision!=grid.Habitat.WaterRevision)RefreshTerrain();
            pettingPortals.Clear();
            viewingBuildings.Clear();
            if (pettingBuildings != null)
                foreach (var record in pettingBuildings())
                {
                    if (record.Footprint.Definition.kind == BuildingKind.PettingZoo && Layout.HasFence(record.Footprint.RearEdge)
                        && !Layout.HasWindow(record.Footprint.RearEdge)) pettingPortals.Add(record.Footprint.RearEdge);
                    if (record.Footprint.IsFenceMounted && record.Footprint.Definition.HasFenceRoom)
                    {
                        foreach (var edge in record.Footprint.AttachmentEdges()) viewingBuildings.Add(edge);
                        // The doorway needs a visible opening, while the logical fence
                        // remains closed to animals and ordinary navigation.
                        if (record.Footprint.Definition.kind==BuildingKind.ViewingWindow && Layout.HasFence(record.Footprint.RearEdge) && !Layout.HasWindow(record.Footprint.RearEdge))
                            pettingPortals.Add(record.Footprint.RearEdge);
                    }
                }
            removedObjects.Clear(); changedObjects.Clear();
            foreach (var pair in objects)
            {
                FenceEdge edge = pair.Key;
                if (!Layout.HasFence(edge)) removedObjects.Add(edge);
                else if (visualGates.TryGetValue(edge, out bool wasGate) && wasGate != (Layout.IsGate(edge) || pettingPortals.Contains(edge))) changedObjects.Add(edge);
            }
            foreach (FenceEdge edge in removedObjects) RemoveObject(edge);
            foreach (FenceEdge edge in changedObjects) { RemoveObject(edge); CreateObject(edge, Layout.IsGate(edge)); }
        }

        private void CreateObject(FenceEdge edge, bool gate)
        {
            gate |= pettingPortals.Contains(edge);
            FenceKind kind = Layout.KindAt(edge);
            float height = HeightFor(kind);
            var root = new GameObject($"{kind} {(gate ? "gate" : "fence")} [{edge.Start.x}, {edge.Start.y}] {(edge.AlongX ? "X" : "Z")}");
            root.transform.SetParent(parent);
            root.transform.position = Layout.Center(edge);
            root.transform.rotation = Quaternion.Euler(0f, edge.AlongX ? 0f : 90f, 0f);
            if (Layout.HasWindow(edge)) CreateWindowVisual(root.transform, kind, edge);
            else CreateVisual(root.transform, kind, gate, edge);
            var collider = root.AddComponent<BoxCollider>();
            collider.center = Vector3.up * height / 2f;
            collider.size = new Vector3(grid.CellSize, height, Thickness);
            collider.isTrigger = true;
            // Separate solid barrier: ignored by construction raycasts, available to future physical agents.
            var barrier = new GameObject("Closed barrier") { layer = 2 };
            barrier.transform.SetParent(root.transform, false);
            var solid = barrier.AddComponent<BoxCollider>();
            solid.center = collider.center;
            solid.size = collider.size;
            if(grid.Terrain!=null)
            {
                solid.enabled=false;barrier.AddComponent<MeshFilter>();barrier.AddComponent<MeshCollider>();barrier.AddComponent<RuntimeGroundMesh>();
                FitTerrain(edge,root);
            }
            objects[edge] = root;
            RefreshLadder(edge, root);
            visualGates[edge] = gate;
            root.AddComponent<FenceSegment>().Initialize(edge);
            root.AddComponent<DemolitionTarget>().Initialize(() =>
            {
                Layout.TryRemove(edge);
                objects.Remove(edge);
                visualGates.Remove(edge);
            });
        }

        public void CreateVisual(Transform parent, FenceKind kind, bool gate = false, FenceEdge? edge = null)
        {
            if (kind == FenceKind.Aquarium && (grid.Terrain != null || visuals == null || visuals.aquarium == null))
            {
                EnsureWindowMaterials();
                if (grid.Terrain != null)
                {
                    var glassWall = new GameObject(gate ? "Conforming aquarium gate" : "Conforming aquarium wall");
                    glassWall.transform.SetParent(parent, false);
                    glassWall.AddComponent<GroundConformingVisual>().Initialize(grid, windowFrameMaterial, true, kind, gate, true, windowGlassMaterial, edge: edge);
                }
                else
                {
                    CreateWindowVisual(parent, kind, edge);
                    if (gate)
                        AddPart(parent, new Vector3(0, HeightFor(kind) * .5f, .06f), new Vector3(grid.CellSize * .8f, .08f, .08f));
                }
                return;
            }
            if(grid.Terrain!=null)
            {
                if(!terrainMaterials.TryGetValue(kind,out var shared))
                {
                    shared=new Material(material){color=kind==FenceKind.Heavy?new Color(.28f,.32f,.36f):kind==FenceKind.Sanctified
                        ?new Color(.78f,.78f,.86f):kind==FenceKind.Aviary?new Color(.48f,.53f,.56f):new Color(.38f,.25f,.14f)};terrainMaterials[kind]=shared;
                }
                var visual=new GameObject(gate?"Conforming gate":"Conforming fence");visual.transform.SetParent(parent,false);
                visual.AddComponent<GroundConformingVisual>().Initialize(grid,shared,true,kind,gate,
                    foundationMaterial:kind==FenceKind.Deep?DeepFoundationMaterial():null,foundation:deepFoundation,edge:edge);return;
            }
            bool spiked = !gate && kind == FenceKind.Spiked;
            float height = HeightFor(kind);
            // Appearance is a gate; protection and health remain those of its underlying fence kind.
            GameObject prefab = visuals == null ? null : gate ? visuals.gate : kind == FenceKind.Heavy ? visuals.heavy
                : kind == FenceKind.Sanctified ? visuals.sanctified
                : kind == FenceKind.Deep ? visuals.deep
                : kind == FenceKind.Aviary ? visuals.aviary : kind == FenceKind.Aquarium ? visuals.aquarium
                : spiked ? visuals.spiked : visuals.normal;
            if (prefab != null)
            {
                float yaw = gate ? visuals.gateYaw : kind == FenceKind.Heavy ? visuals.heavyYaw : kind == FenceKind.Sanctified ? visuals.sanctifiedYaw
                    : kind == FenceKind.Deep ? visuals.deepYaw
                    : kind == FenceKind.Aviary ? visuals.aviaryYaw : kind == FenceKind.Aquarium ? visuals.aquariumYaw
                    : spiked ? visuals.spikedYaw : visuals.normalYaw;
                CreateModel(parent, prefab, yaw, height);
            }
            else
            {
                AddPart(parent, new Vector3(-grid.CellSize / 2f + Thickness / 2f, height / 2f, 0f),
                    new Vector3(Thickness, height, Thickness));
                AddPart(parent, new Vector3(grid.CellSize / 2f - Thickness / 2f, height / 2f, 0f),
                    new Vector3(Thickness, height, Thickness));
                AddPart(parent, new Vector3(0f, height * 0.35f, 0f), new Vector3(grid.CellSize, 0.12f, 0.09f));
                AddPart(parent, new Vector3(0f, height * 0.8f, 0f), new Vector3(grid.CellSize, 0.12f, 0.09f));
                if (kind == FenceKind.Aviary)
                    for (int i = 1; i < 8; i++)
                        AddPart(parent, new Vector3(Mathf.Lerp(-grid.CellSize / 2f, grid.CellSize / 2f, i / 8f), height / 2f, 0),
                            new Vector3(.035f, height, .035f));
                if (spiked)
                {
                    int count = Mathf.Max(3, Mathf.CeilToInt(grid.CellSize / 0.3f));
                    for (int i = 0; i <= count; i++)
                    {
                        float x = Mathf.Lerp(-grid.CellSize / 2f + Thickness / 2f,
                            grid.CellSize / 2f - Thickness / 2f, (float)i / count);
                        AddPart(parent, new Vector3(x, Height / 2f, 0f), new Vector3(0.08f, Height, 0.08f));
                        AddSpike(parent, new Vector3(x, Height, 0f));
                    }
                }
                if (gate)
                {
                    var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    leaf.name = "Staff gate";
                    leaf.GetComponent<Collider>().enabled = false;
                    leaf.transform.SetParent(parent, false);
                    leaf.transform.localPosition = Vector3.up * height / 2f;
                    leaf.transform.localScale = new Vector3(grid.CellSize - Thickness * 2f, height * 0.65f, 0.1f);
                    leaf.GetComponent<MeshRenderer>().sharedMaterial = gateMaterial;
                }
            }
            if (kind == FenceKind.Deep) CreateFoundationVisual(parent);
        }

        public void CreateWindowVisual(Transform parent, FenceKind kind, FenceEdge? edge = null)
        {
            EnsureWindowMaterials();
            if(grid.Terrain!=null)
            {
                var visual=new GameObject("Conforming viewing window");visual.transform.SetParent(parent,false);
                visual.AddComponent<GroundConformingVisual>().Initialize(grid,windowFrameMaterial,true,kind,false,true,windowGlassMaterial,
                    kind==FenceKind.Deep?DeepFoundationMaterial():null,deepFoundation,edge);
                return;
            }
            float height=HeightFor(kind),post=kind==FenceKind.Heavy?.24f:.14f,half=grid.CellSize/2f;
            void Part(string name,Vector3 at,Vector3 scale,Material shared)
            {
                var part=GameObject.CreatePrimitive(PrimitiveType.Cube);part.name=name;part.transform.SetParent(parent,false);
                part.transform.localPosition=at;part.transform.localScale=scale;part.GetComponent<Collider>().enabled=false;
                part.GetComponent<MeshRenderer>().sharedMaterial=shared;
            }
            foreach(float x in new[]{-half+post/2,half-post/2})
                Part("Viewing window frame",new Vector3(x,height/2,0),new Vector3(post,height,post),windowFrameMaterial);
            foreach(float y in new[]{.15f,.85f})
                Part("Viewing window rail",new Vector3(0,height*y,0),new Vector3(grid.CellSize,post,post),windowFrameMaterial);
            Part("Viewing glass",new Vector3(0,height*.5f,0),new Vector3(grid.CellSize-2*post,height*.7f,.025f),windowGlassMaterial);
            if(kind==FenceKind.Spiked)
                for(int i=0;i<=6;i++)AddSpike(parent,new Vector3(Mathf.Lerp(-half+post,half-post,i/6f),Height,0));
            if(kind==FenceKind.Sanctified)
                foreach(float x in new[]{-half+post/2,half-post/2})
                {
                    Part("Sanctified window cross",new Vector3(x,height+.1f,0),new Vector3(.1f,.5f,.1f),windowFrameMaterial);
                    Part("Sanctified window cross",new Vector3(x,height+.15f,0),new Vector3(.5f,.1f,.1f),windowFrameMaterial);
                }
            if (kind == FenceKind.Deep) CreateFoundationVisual(parent);
        }
        private Material DeepFoundationMaterial()
        {
            if (deepFoundationMaterial == null)
                deepFoundationMaterial = new Material(material) { name = "Deep fence foundation", color = deepFoundation.color };
            return deepFoundationMaterial;
        }
        private void CreateFoundationVisual(Transform parent)
        {
            var foundation = GameObject.CreatePrimitive(PrimitiveType.Cube);
            foundation.name = "Deep foundation";
            foundation.transform.SetParent(parent, false);
            foundation.transform.localPosition = Vector3.up * ((deepFoundation.visibleHeight - deepFoundation.buriedDepth) / 2f);
            foundation.transform.localScale = new Vector3(grid.CellSize, deepFoundation.visibleHeight + deepFoundation.buriedDepth, deepFoundation.width);
            foundation.GetComponent<Collider>().enabled = false;
            foundation.GetComponent<MeshRenderer>().sharedMaterial = DeepFoundationMaterial();
        }
        private void EnsureWindowMaterials()
        {
            if(windowFrameMaterial!=null)return;
            var settings=ViewingWindowDefinition.Current;
            windowFrameMaterial=new Material(material){name="Viewing window frame",color=settings.frameColor};
            windowGlassMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Standard"))
                {name="Viewing glass",color=settings.glassColor,renderQueue=3000};
            if(windowGlassMaterial.HasProperty("_BaseColor"))windowGlassMaterial.SetColor("_BaseColor",settings.glassColor);
            windowGlassMaterial.SetOverrideTag("RenderType","Transparent");
            windowGlassMaterial.SetFloat("_Surface",1);windowGlassMaterial.SetFloat("_ZWrite",0);
            windowGlassMaterial.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            windowGlassMaterial.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            windowGlassMaterial.SetFloat("_Cull",(float)UnityEngine.Rendering.CullMode.Off);
            windowGlassMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            windowGlassMaterial.EnableKeyword("_ALPHABLEND_ON");
        }

        private void CreateModel(Transform parent, GameObject prefab, float yaw, float height)
        {
            var wrapper = new GameObject("Fence model");
            wrapper.transform.SetParent(parent, false);
            var model = Object.Instantiate(prefab, wrapper.transform, false);
            model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            Bounds bounds = LocalBounds(wrapper.transform, renderers);
            wrapper.transform.localScale = new Vector3(grid.CellSize / Mathf.Max(0.001f, bounds.size.x),
                height / Mathf.Max(0.001f, bounds.size.y), Thickness / Mathf.Max(0.001f, bounds.size.z));
            // Account for source pivots after fitting to the cell edge and gameplay barrier height.
            wrapper.transform.localPosition = -Vector3.Scale(bounds.center, wrapper.transform.localScale) + Vector3.up * height / 2f;
        }
        private void FitTerrain(FenceEdge edge,GameObject root)
        {
            root.transform.position=Layout.Center(edge);
            root.GetComponentInChildren<GroundConformingVisual>().Refresh();
            float h=HeightFor(Layout.KindAt(edge)),half=grid.CellSize/2;
            Vector3 Point(float x,float z,float height)
            {var p=root.transform.TransformPoint(new Vector3(x,0,z));p.y=grid.FenceSupportHeight(edge,p,Layout.KindAt(edge))+height;return root.transform.InverseTransformPoint(p);}
            var v=new List<Vector3>();var t=new List<int>();float d=Thickness/2;
            var a=Point(-half,-d,0);var b=Point(-half,d,0);var c=Point(half,d,0);var e=Point(half,-d,0);
            GroundMeshBuilder.AddQuad(v,t,e,c,b,a);GroundMeshBuilder.AddQuad(v,t,b+Vector3.up*h,c+Vector3.up*h,e+Vector3.up*h,a+Vector3.up*h);
            GroundMeshBuilder.AddQuad(v,t,a+Vector3.up*h,e+Vector3.up*h,e,a);GroundMeshBuilder.AddQuad(v,t,c,c+Vector3.up*h,b+Vector3.up*h,b);
            GroundMeshBuilder.AddQuad(v,t,b,b+Vector3.up*h,a+Vector3.up*h,a);GroundMeshBuilder.AddQuad(v,t,e+Vector3.up*h,c+Vector3.up*h,c,e);
            root.transform.Find("Closed barrier").GetComponent<RuntimeGroundMesh>().Set(GroundMeshBuilder.Finish("Sloping closed barrier",v,t));
            float low=Mathf.Min(a.y,b.y,c.y,e.y),high=Mathf.Max(a.y,b.y,c.y,e.y)+h;
            var collider=root.GetComponent<BoxCollider>();collider.center=Vector3.up*((low+high)/2);collider.size=new Vector3(grid.CellSize,high-low,Thickness);
        }
        public void RefreshTerrain()
        {
            if(grid.Terrain!=null)foreach(var pair in objects)if(Layout.HasFence(pair.Key))FitTerrain(pair.Key,pair.Value);
            foreach(var pair in objects) RefreshLadder(pair.Key,pair.Value);
            supportFloorRevision=grid.Habitat.FloorRevision;supportWaterRevision=grid.Habitat.WaterRevision;
        }
        private void RefreshLadder(FenceEdge edge, GameObject root)
        {
            const string label = "Aquarium staff ladder";
            var old = root.transform.Find(label);
            if(old != null) { old.gameObject.SetActive(false); old.name = "Old ladder"; Object.Destroy(old.gameObject); }
            if(!Layout.HasFence(edge) || !Layout.IsGate(edge) || Layout.KindAt(edge)!=FenceKind.Aquarium) return;
            bool a=grid.Habitat.IsWater(edge.CellA), b=grid.Habitat.IsWater(edge.CellB);
            if(a==b) return;
            var rules=SpecialEnclosureDefinition.Current.rules;
            var waterCell=a?edge.CellA:edge.CellB;
            var centre=Layout.Center(edge);
            var inward=grid.CellCenter(waterCell)-centre;inward.y=0;inward.Normalize();
            centre+=inward*rules.ladderInset;
            float top=grid.FenceSupportHeight(edge,centre,FenceKind.Aquarium)+rules.ladderHandrailHeight;
            float bottom=grid.CellCenter(waterCell).y+.15f;
            var ladder=new GameObject(label);ladder.transform.SetParent(root.transform,false);
            var across=Vector3.Cross(Vector3.up,inward);
            void Part(string name,Vector3 position,Vector3 scale)
            {
                var part=GameObject.CreatePrimitive(PrimitiveType.Cube);part.name=name;
                part.GetComponent<Collider>().enabled=false;part.transform.SetParent(ladder.transform,false);
                part.transform.position=position;part.transform.rotation=root.transform.rotation;part.transform.localScale=scale;
                part.GetComponent<MeshRenderer>().sharedMaterial=gateMaterial;
            }
            for(int side=-1;side<=1;side+=2)
            {var point=centre+across*(rules.ladderWidth*.5f*side);point.y=(top+bottom)*.5f;
                Part("Ladder rail",point,new Vector3(.06f,top-bottom,.06f));}
            int rungs=Mathf.Clamp(Mathf.CeilToInt((top-bottom)/Mathf.Max(.1f,rules.ladderRungSpacing)),1,256);
            for(int i=0;i<rungs;i++)
            {var point=centre;point.y=Mathf.Lerp(bottom,top,(i+.5f)/rungs);Part("Ladder rung",point,new Vector3(rules.ladderWidth,.045f,.06f));}
        }
        public void Dispose()
        {
            foreach(var m in terrainMaterials.Values)Object.Destroy(m);terrainMaterials.Clear();
            if(windowFrameMaterial!=null)Object.Destroy(windowFrameMaterial);
            if(windowGlassMaterial!=null)Object.Destroy(windowGlassMaterial);
            if(deepFoundationMaterial!=null)Object.Destroy(deepFoundationMaterial);
        }

        private static Bounds LocalBounds(Transform parent, Renderer[] renderers)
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

        private void AddSpike(Transform parent, Vector3 position)
        {
            if (spikeMesh == null)
            {
                const int sides = 6;
                var vertices = new Vector3[sides * 3];
                var triangles = new int[sides * 3];
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
                    vertices[i * 3] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    vertices[i * 3 + 1] = Vector3.up;
                    vertices[i * 3 + 2] = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                    triangles[i * 3] = i * 3;
                    triangles[i * 3 + 1] = i * 3 + 1;
                    triangles[i * 3 + 2] = i * 3 + 2;
                }
                spikeMesh = new Mesh { name = "Fence spike", vertices = vertices, triangles = triangles };
                spikeMesh.RecalculateNormals();
                spikeMesh.RecalculateBounds();
            }
            var spike = new GameObject("Climb deterrent spike");
            spike.transform.SetParent(parent, false);
            spike.transform.localPosition = position;
            spike.transform.localScale = new Vector3(0.1f, SpikedHeight - Height, 0.1f);
            spike.AddComponent<MeshFilter>().sharedMesh = spikeMesh;
            spike.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void AddPart(Transform parent, Vector3 position, Vector3 scale)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = "Fence Part";
            part.GetComponent<Collider>().enabled = false;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
