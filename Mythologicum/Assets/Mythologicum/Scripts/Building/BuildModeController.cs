using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Mythologicum
{
    [RequireComponent(typeof(Camera))]
    public sealed partial class BuildModeController : MonoBehaviour
    {
        [SerializeField] private Collider ground;
        [SerializeField] private GameObject pathTilePrefab;
        [SerializeField, Min(0.25f)] private float cellSize = 2f;
        [SerializeField, Min(0.25f)] private float buildingHeight = 2f;
        [SerializeField, Tooltip("Optional catalogue override. Empty uses Resources/Buildings/DefaultBuildings.")]
        private BuildingCatalogDefinition buildingSettings;
        [SerializeField, Tooltip("Optional park balance override. Empty uses Resources/Management/DefaultParkBalance.")]
        private ParkBalanceDefinition parkSettings;
        [SerializeField, HideInInspector] private BuildingDefinition[] buildingCatalog = BuildingDefinition.Defaults();
        [SerializeField] private VisitorDefinition visitorSettings;
        private SquareBuildGrid grid;
        private Camera view;
        private GameObject gridObject;
        private GameObject preview;
        private GameObject modelPreview;
        private static readonly Color ValidPreviewColor = new Color(0.6f, 0.62f, 0.64f);
        private GameObject buildings;
        private ConstructionPalette palette;
        private BuildingConstruction buildingConstruction;
        private BuildingDefinition selectedBuilding;
        private CreatureDefinition[] creatureCatalog;
        private CreatureDefinition selectedCreature;
        private int selectedCreatureVariant;
        private CreatureWorld creatureWorld;
        private TreeConstruction trees;
        private GravestoneConstruction graves;
        private ScarecrowConstruction scarecrows;
        private GroundVegetation groundVegetation;
        private CreatureInspection creatureInspection;
        private VisitorWorld visitorWorld;
        private VisitorPresentation visitorPresentation;
        private StaffInspection staffInspection;
        private ParkEconomy economy;
        private StaffWorld staffWorld;
        private BuildingInspection buildingInspection;
        private CreatureAgent movingCreature;
        private ParkBuildingRecord deliveryHome;
        public CreatureDeliveryWorld Deliveries { get; private set; }
        public StaffWorld Personnel => staffWorld;
        private bool ownsVisitorSettings;
        public VisitorWorld Visitors => visitorWorld;
        public ParkEconomy Economy => economy;
        private int buildingRotation;
        private GameObject entrancePreview;
        private Text status;
        private BuildGridVisual buildGrid;
        private Material gridMaterial;
        private Material previewMaterial;
        private Material buildingMaterial;
        private Material pathMaterial;
        private Material fenceMaterial;
        private Material entranceMaterial;
        private PathConstruction paths;
        private FenceConstruction fences;
        private FenceKind selectedFenceKind = FenceKind.Wooden;
        private FenceKind? gatePreviewKind;
        private EnclosureMap enclosureMap;
        private EnclosurePresentation enclosurePresentation;
        public EnvironmentGrid Environment { get; private set; }
        public EnclosureMap Enclosures => enclosureMap;
        public FenceLayout Barriers => fences?.Layout;
        private enum Tool { None, Building, Path, Fence, Gate, Demolish, Creature, Tree, Gravestone, MoveCreature, Terraform, Scarecrow, ViewingWindow, WaterTrough, Cave, DeliverCreature, Decoration, AquariumTunnel, Highwalk, Rock }
        private Tool tool;
        private bool dragging;
        private readonly ConstructionRouteSelection<Vector2Int> pathSelection = new ConstructionRouteSelection<Vector2Int>();
        private readonly ConstructionRouteSelection<FenceEdge> fenceSelection = new ConstructionRouteSelection<FenceEdge>();
        private readonly List<GameObject> routePreviews = new List<GameObject>();
        private readonly List<GameObject> gatePreviews = new List<GameObject>();
        private int visiblePreviews, visibleGatePreviews;
        private readonly HashSet<FenceEdge> demolishedGates = new HashSet<FenceEdge>();
        private Vector2 previousPointer;
        private bool ready, preparationFailed;
        private static readonly ProfilerMarker CreatureTickProfile = new ProfilerMarker("Mythologicum.Creatures");
        private static readonly ProfilerMarker StaffTickProfile = new ProfilerMarker("Mythologicum.Staff");
        private static readonly ProfilerMarker VisitorTickProfile = new ProfilerMarker("Mythologicum.Visitors");
        private static readonly ProfilerMarker InterfaceProfile = new ProfilerMarker("Mythologicum.InterfaceReports");
        public bool IsReady => ready;

        private IEnumerator Start()
        {
            SceneTransition.BeginPreparation();
            // The loader must receive a rendered frame before generating terrain or habitat art.
            yield return null;
            yield return null;
            var preparation=PreparePark();
            while(true)
            {
                bool moved=false;object current=null;Exception failure=null;
                try { moved=preparation.MoveNext();if(moved)current=preparation.Current; }
                catch(Exception error) { failure=error; }
                if(failure!=null)
                {
                    preparationFailed=true;ready=false;enabled=false;
                    SceneTransition.FailPreparation(failure);
                    yield break;
                }
                if(!moved)break;
                yield return current;
            }
            if(preparationFailed)yield break;
            ready=true;
            SceneTransition.ReportPreparation(1f,"ui.loading.ready");
            yield return null;
            SceneTransition.CompletePreparation();
        }

        private IEnumerator PreparePark()
        {
            startingTutorial = ParkSaveStore.Pending == null && TutorialController.NewGameRequested;
            loadingTutorial = ParkSaveStore.Pending?.hasTutorial == true ? ParkSaveStore.Pending.tutorial : null;
            TutorialController.NewGameRequested = false;
            SceneTransition.ReportPreparation(.05f,"ui.loading.terrain");
            yield return null;
            if (ground == null)
            {
                throw new InvalidOperationException("Build mode requires a ground collider.");
            }
            view = GetComponent<Camera>();
            if (buildingSettings == null) buildingSettings = BuildingCatalogDefinition.Current;
            buildingCatalog = buildingSettings.CreateRuntimeCatalog();
            if (parkSettings == null) parkSettings = ParkBalanceDefinition.Current;
            var buildingVisuals = Resources.Load<BuildingVisualCatalog>("Buildings/BuildingVisuals");
            buildingVisuals?.ApplyTo(buildingCatalog);
            creatureCatalog = Resources.LoadAll<CreatureDefinition>("Creatures");
            Array.Sort(creatureCatalog, (a, b) => string.CompareOrdinal(a.DisplayName, b.DisplayName));
            Bounds bounds = ground.bounds;
            ChooseMap(bounds,out int mapWidth,out int mapDepth,out Vector3 origin);
            grid = new SquareBuildGrid(origin,cellSize,mapWidth,mapDepth,CreateTerrain(mapWidth,mapDepth));
            grid.CityPark=ParkSaveStore.Pending!=null?ParkSaveStore.Pending.cityPark:mapOptions?.cityPark==true;
            if(grid.CityPark&&ParkSaveStore.Pending==null)
            {
                grid.Habitat.ConfigureNaturalWater(true,grid.Origin.y+UrbanParkDefinition.Current.naturalWaterLevel);
                grid.Habitat.SeedBiomes(cell=>UrbanLandscapeGeneration.Biome(cell.x,cell.y,mapOptions?.seed??grid.Terrain.Seed,
                    grid.Habitat.IsNaturalPond(cell)||grid.Habitat.IsNaturalPond(cell+Vector2Int.up)||grid.Habitat.IsNaturalPond(cell+Vector2Int.down)||grid.Habitat.IsNaturalPond(cell+Vector2Int.left)||grid.Habitat.IsNaturalPond(cell+Vector2Int.right)));
            }
            Material groundMaterial = ground.GetComponent<Renderer>().sharedMaterial;
            CreateTerrainSurface(groundMaterial);
            SceneTransition.ReportPreparation(.3f,"ui.loading.services");
            yield return null;
            gridMaterial = new Material(groundMaterial) { color = new Color(0.2f, 0.3f, 0.35f) };
            previewMaterial = new Material(groundMaterial.shader) { color = ValidPreviewColor };
            buildingMaterial = new Material(groundMaterial) { color = new Color(0.65f, 0.48f, 0.25f) };
            pathMaterial = new Material(groundMaterial) { color = new Color(0.73f, 0.68f, 0.53f) };
            fenceMaterial = new Material(groundMaterial) { color = new Color(0.32f, 0.21f, 0.12f) };
            entranceMaterial = new Material(groundMaterial) { color = new Color(0.1f, 0.85f, 0.95f) };
            gridObject = new GameObject("Build Grid");
            gridObject.transform.position = origin + Vector3.up * 0.1f;
            buildGrid = new BuildGridVisual(grid, gridObject.transform, gridMaterial);
            preview = GameObject.CreatePrimitive(PrimitiveType.Cube);
            preview.name = "Build Preview";
            preview.GetComponent<Collider>().enabled = false;
            preview.GetComponent<MeshRenderer>().sharedMaterial = previewMaterial;
            preview.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            preview.transform.localScale = new Vector3(cellSize * 0.9f, buildingHeight, cellSize * 0.9f);
            buildings = new GameObject("Placed Buildings");
            var pathRoot = new GameObject("Paths");
            pathRoot.transform.SetParent(buildings.transform);
            paths = new PathConstruction(grid, pathRoot.transform, pathMaterial, pathTilePrefab);
            var fenceRoot = new GameObject("Fences");
            fenceRoot.transform.SetParent(buildings.transform);
            fences = new FenceConstruction(grid, fenceRoot.transform, fenceMaterial, entranceMaterial,
                Resources.Load<FenceVisualCatalog>("Fences/FenceVisuals"), FenceBalanceDefinition.Current.rules);
            buildingConstruction = new BuildingConstruction(grid, fences.Layout, buildings.transform, buildingMaterial, entranceMaterial);
            fences.ConfigurePettingEntrances(() => buildingConstruction.Network.Records);
            var vegetation = Resources.Load<VegetationDefinition>("Environment/Vegetation");
            Environment = new EnvironmentGrid(grid, vegetation != null ? vegetation.forestCoveragePerTree : .5f);
            creatureWorld = new CreatureWorld(grid, fences.Layout, buildingConstruction.Network, view, buildingMaterial, creatureCatalog, Environment);
            Weather = new ParkWeather(WeatherDefinition.Current?.rules,
                mapOptions?.seed ?? ParkSaveStore.Pending?.terrain?.seed ?? grid.Terrain.Seed);
            creatureWorld.ConfigureWeather(Weather);
            if (visitorSettings == null) visitorSettings = Resources.Load<VisitorDefinition>("Visitors/DefaultVisitors");
            if (visitorSettings == null)
            { visitorSettings = ScriptableObject.CreateInstance<VisitorDefinition>(); ownsVisitorSettings = true; }
            economy = new ParkEconomy(parkSettings.economy);
            if (startingTutorial) economy.Restore(TutorialDefinition.Current.startingFunds, 0, 0, false);
            DeveloperMode.Changed += ApplyDeveloperMode;
            ApplyDeveloperMode(DeveloperMode.Enabled);
            visitorWorld = new VisitorWorld(grid, fences.Layout, buildingConstruction.Network, creatureWorld, visitorSettings, economy,
                new ParkReputation(parkSettings.reputation));
            visitorWorld.ConfigureWeather(Weather);
            creatureWorld.ConfigureLuring(visitorWorld);
            buildingConstruction.AttractionOccupancy = visitorWorld.AttractionOccupancy;
            buildingConstruction.CanDemolish = record=>visitorWorld.CanDemolishAttraction(record)
                &&!(Progression?.RailwayInUse(record)??false)&&!(Railways?.Occupies(record)??false);
            visitorWorld.ConfigureAttractionVisuals(buildingConstruction.AttractionVisualFor);
            SceneTransition.ReportPreparation(.4f, "ui.loading.services");
            var visitorPreparation = visitorWorld.PrepareModels(view);
            try { while (visitorPreparation.MoveNext()) yield return visitorPreparation.Current; }
            finally { (visitorPreparation as System.IDisposable)?.Dispose(); }
            staffWorld = new StaffWorld(grid, fences.Layout, buildingConstruction.Network, creatureWorld, economy,
                visitorSettings.people != null ? visitorSettings.people : Resources.Load<PeopleDefinition>("People/People"), creatureCatalog);
            InitializeProgression();
            Deliveries = new CreatureDeliveryWorld(grid, fences.Layout, buildingConstruction.Network, creatureWorld, Progression,
                visitorSettings.people != null ? visitorSettings.people : Resources.Load<PeopleDefinition>("People/People"), creatureCatalog);
            var treeRoot = new GameObject("Enrichment trees"); treeRoot.transform.SetParent(buildings.transform);
            trees = new TreeConstruction(grid, Environment, treeRoot.transform, buildingMaterial, vegetation);
            var graveRoot = new GameObject("Graveyard gravestones"); graveRoot.transform.SetParent(buildings.transform);
            graves = new GravestoneConstruction(grid, Environment, graveRoot.transform, buildingMaterial);
            var scarecrowRoot = new GameObject("Enrichment scarecrows"); scarecrowRoot.transform.SetParent(buildings.transform);
            scarecrows = new ScarecrowConstruction(grid, Environment, scarecrowRoot.transform, buildingMaterial, buildings: buildingConstruction.Network);
            var rockRoot=new GameObject("Natural rocks");rockRoot.transform.SetParent(buildings.transform);
            rocks=new RockConstruction(grid,rockRoot.transform,terrainArt!=null&&terrainArt.cliff!=null?terrainArt.cliff:buildingMaterial,
                mapOptions?.seed??ParkSaveStore.Pending?.terrain?.seed??grid.Terrain.Seed,cell=>trees.Occupies(cell)||graves.Occupies(cell)||scarecrows.Occupies(cell)||HabitatFeatureAt(cell));
            rocks.Changed+=grid.NotifyPhysicalChange;
            CreateHabitatFeatures();
            CreateDecorations();
            CreateSpecialEnclosures();
            SceneTransition.ReportPreparation(.55f,"ui.loading.forests");
            yield return null;
            SeedBorderForest();
            groundVegetation = new GroundVegetation(grid, Environment, vegetation,rocks.Occupies);
            var previews = CreaturePreviewCache.Prepare(creatureWorld, creatureCatalog,
                visitorSettings.people != null ? visitorSettings.people : Resources.Load<PeopleDefinition>("People/People"));
            while (previews.MoveNext()) yield return previews.Current;
            SceneTransition.ReportPreparation(.75f,"ui.loading.services");
            yield return null;
            entrancePreview = GameObject.CreatePrimitive(PrimitiveType.Cube);
            entrancePreview.name = "Building Entrance Preview";
            entrancePreview.GetComponent<Collider>().enabled = false;
            entrancePreview.GetComponent<MeshRenderer>().sharedMaterial = entranceMaterial;
            entrancePreview.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            entrancePreview.SetActive(false);
            CreateUI();
            creatureInspection = new CreatureInspection(SceneTransition.GameplayCanvas, status.font);
            creatureInspection.ConfigureStaffActions(actor => { staffWorld.RequestRetire(actor); },
                actor => { staffWorld.RequestSedate(actor); }, BeginCreatureMove);
            creatureInspection.ConfigureResearch(staffWorld.Research.Description);
            creatureInspection.ConfigureStaffAvailability(() => HasInspectionStaff(StaffRole.Mercenary),
                () => HasInspectionStaff(StaffRole.Zookeeper));
            creatureInspection.ConfigureEncyclopedia(OpenCreatureEncyclopedia, species => encyclopedia?.HasSpecies(species) == true);
            buildingInspection = new BuildingInspection(SceneTransition.GameplayCanvas,status.font,staffWorld,staffWorld.Research,creatureCatalog);
            buildingInspection.ConfigureAttractions(visitorWorld.AttractionOccupancy, visitorWorld.AttractionAvailabilityReason);
            buildingInspection.ConfigureCreatureHolding(Progression, Deliveries, BeginCreatureDelivery);
            visitorPresentation = new VisitorPresentation(SceneTransition.GameplayCanvas, status.font, visitorWorld, economy);
            staffInspection = new StaffInspection(SceneTransition.GameplayCanvas, status.font);
            staffInspection.ConfigureWorkplace(OpenStaffWorkplace, record => buildingConstruction.Network.Contains(record));
            enclosureMap = new EnclosureMap(grid, fences.Layout, Environment);
            visitorWorld.ConfigureAttractions(staffWorld.Research, Progression, PettingEntrance);
            staffWorld.AuthorizedPettingCreature = IsSafePettingCreature;
            enclosurePresentation = new EnclosurePresentation(enclosureMap, grid, SceneTransition.GameplayCanvas, status.font, groundMaterial);
            enclosurePresentation.ConfigurePopulation(creatureWorld, staffWorld, visitorWorld);
            enclosurePresentation.ConfigureSpecialEnclosures(specialEnclosureMap, specialEnclosures);
            enclosurePresentation.ConfigureSpace(cell => rocks.Occupies(cell) || HabitatFeatureAt(cell),
                () => shelters.Registry.Revision);
            SelectTool(Tool.None);
            foreach (BuildingDefinition definition in buildingCatalog)
                if (definition.kind == BuildingKind.ParkEntrance) { SelectBuilding(definition); break; }
            CreateManagementUI();
            GameSaveMenu.Attach(this);
            if (ParkSaveStore.Pending != null)
            {
                SceneTransition.ReportPreparation(.9f,"ui.loading.restore");
                yield return null;
                ParkSaveData saved = ParkSaveStore.Pending;
                ParkSaveStore.Pending = null;
                RestorePark(saved);
            }
            if(grid.CityPark) {
                urbanSurroundings=new UrbanParkSurroundings(grid,buildingConstruction.Network,buildingMaterial,visitorSettings.people);
                var preparation=urbanSurroundings.Ambience.PrepareModels();
                while(preparation.MoveNext())yield return preparation.Current;
            }
            Railways?.RestoreViews();
            WeatherVisuals = ParkWeatherVisuals.Attach(Weather, GetComponent<IsometricCameraController>());
            if (startingTutorial || loadingTutorial != null) Tutorial = TutorialController.Attach(this, loadingTutorial);
        }

        private void ApplyDeveloperMode(bool enabled)
        {
            if (economy != null) economy.UnlimitedFunds = DeveloperMode.Enabled;
            if (!enabled && tool == Tool.Creature) SelectTool(Tool.None);
            if (ready) RefreshCreatureAvailability();
            palette?.Refresh(buildingConstruction.Network.HasEntrance);
        }

        private void CreateUI()
        {
            Canvas canvas = SceneTransition.GameplayCanvas;
            Button template = canvas.GetComponentInChildren<Button>();
            palette = new ConstructionPalette(canvas, template, Array.FindAll(buildingCatalog, creatureWorld.CanOfferBuilding), SelectBuilding,
                () => SelectTool(Tool.Path), SelectFence,
                () => SelectTool(Tool.Gate),
                () => SelectTool(tool == Tool.Demolish ? Tool.None : Tool.Demolish), OpenConstructionMenu,
                creatureCatalog, SelectCreature, () => SelectTree(null), () => SelectTool(Tool.Gravestone),
                SelectTerrainBrush,OpenParkManagement,OpenEncyclopedia,OpenPauseMenu,() => SelectTool(Tool.Scarecrow),externalDock:true);
            palette.ConfigureWindowTool(SelectViewingWindow);
            palette.ConfigureAquariumTunnel(()=>SelectTool(Tool.AquariumTunnel));
            palette.ConfigureHighwalk(()=>SelectTool(Tool.Highwalk));
            grid.Highwalks.Clearance=cell=>trees.Occupies(cell)||creatureWorld.IsClear(cell);
            paths.CanRemoveHighwalk=record=>!creatureWorld.Agents.Any(a=>a.Alive&&a.ExternallyControlled&&(record.cells.Contains(a.Cell)||a.Route.Any(record.cells.Contains)));
            palette.ConfigurePathTypes(kind=>{selectedPathKind=kind;SelectTool(Tool.Path);});
            paths.CanRemoveTunnel=record=>!creatureWorld.Agents.Any(a=>a.Alive&&a.ExternallyControlled&&!a.Definition.Aquatic.canSwim&&(record.cells.Contains(a.Cell)||a.Route.Any(record.cells.Contains)));
            palette.ConfigureHabitatTools(() => SelectTool(Tool.WaterTrough), () => SelectTool(Tool.Cave));
            var vegetation = Resources.Load<VegetationDefinition>("Environment/Vegetation");
            palette.ConfigureRockTool(()=>SelectTool(Tool.Rock), vegetation?.rockIcon);
            palette.ConfigureCreatureHolding(OpenCreatureHolding);
            palette.ConfigureDecorations(decorations.Settings, SelectDecoration);
            palette.ConfigureTrees(vegetation, SelectTree);
            status = palette.Status;
            palette.EntranceAvailable=()=>buildingConstruction.Network.CanAddEntrance;
            CreateTerrainEditingUI(canvas);
            foreach (Text label in canvas.GetComponentsInChildren<Text>())
                if (label.text.Contains("WASD"))
                    label.gameObject.SetActive(false);
        }

        private void SelectBuilding(BuildingDefinition definition)
        {
            if (!Progression.BuildingUnlocked(definition.kind)) return;
            if (definition.kind == BuildingKind.ParkEntrance?!buildingConstruction.Network.CanAddEntrance:!buildingConstruction.Network.HasEntrance) return;
            selectedBuilding = definition;
            buildingRotation = 0;
            SelectTool(Tool.Building);
        }

        private void SelectCreature(CreatureDefinition definition)
        {
            if (!DeveloperMode.Enabled || definition == null || !definition.manuallyPlaceable) return;
            selectedCreature = definition;
            selectedCreatureVariant = 0;
            SelectTool(Tool.Creature);
        }

        private void SelectFence(FenceKind kind)
        {
            if (!Progression.FenceUnlocked(kind)) return;
            selectedFenceKind = kind;
            SelectTool(Tool.Fence);
        }

        private void SelectTool(Tool selected)
        {
            if (terrainStroke) ResetTerrainStroke();
            if (selected != Tool.MoveCreature) movingCreature = null;
            if (selected != Tool.DeliverCreature) deliveryHome = null;
            if(selected==Tool.Rock&&!buildingConstruction.Network.HasEntrance)return;
            if ((selected == Tool.Highwalk || selected == Tool.AquariumTunnel || selected == Tool.Path || selected == Tool.Fence || selected == Tool.Gate || selected == Tool.ViewingWindow || selected == Tool.Creature || selected == Tool.DeliverCreature || selected == Tool.Tree || selected == Tool.Gravestone || selected == Tool.Scarecrow || selected == Tool.WaterTrough || selected == Tool.Cave || selected == Tool.Decoration)
                && !buildingConstruction.Network.HasEntrance) return;
            tool = selected;
            GetComponent<IsometricCameraController>()?.StopFollowing();
            if (selected != Tool.None) notifications?.Close();
            if (selected == Tool.None && status != null) status.text = "";
            gatePreviewKind = null;
            ResetPlacementPreview();
            ClearRoutePreviews();
            palette?.Close();
            if (gridObject != null) gridObject.SetActive(tool != Tool.None && tool != Tool.Creature);
            terrainEditing?.SetActive(tool==Tool.Terraform);
            if(terrainCursor!=null)terrainCursor.gameObject.SetActive(false);
            enclosurePresentation?.SetInspecting(tool == Tool.None);
            creatureInspection?.SetInspecting(tool == Tool.None);
            visitorPresentation?.SetInspecting(tool == Tool.None);
            staffInspection?.SetInspecting(tool == Tool.None);
            buildingInspection?.SetInspecting(tool == Tool.None);
        }

        private void BeginCreatureMove(CreatureAgent actor)
        {
            if (actor == null || !actor.Alive || !actor.IsSedated || actor.CarriedBy != null) return;
            movingCreature = actor; SelectTool(Tool.MoveCreature);
        }

        private void ResetStroke()
        {
            dragging = false;
            demolishedGates.Clear();
        }

        // After camera movement, so the preview follows the final camera pose.
        private void LateUpdate()
        {
            if (!ready || SceneTransition.IsLoading) { overview?.Hide(); return; }
            urbanSurroundings?.TickAmbience(view,GameSaveMenu.IsOpen?0:Time.deltaTime);
            if (GameSaveMenu.IsOpen)
            {
                overview?.Hide();
                parkStatus?.Refresh();
                ResetTerrainStroke();
                if (terrainCursor != null) terrainCursor.gameObject.SetActive(false);
                return;
            }
            RefreshTerrainAttachments();
            economy.Advance(Time.deltaTime);
            Weather.Tick(Time.deltaTime);
            groundVegetation?.Refresh();
            buildingConstruction.Refresh(view);
            specialEnclosures?.Tick(Time.deltaTime);
            using (CreatureTickProfile.Auto()) creatureWorld.Tick(Time.deltaTime);
            using (StaffTickProfile.Auto()) staffWorld.Tick(Time.deltaTime);
            Deliveries?.Tick(Time.deltaTime);
            waterTroughs?.Refresh();
            Progression.Tick(Time.deltaTime);
            Railways?.Tick(Time.deltaTime);
            fences.Refresh(view);
            using (VisitorTickProfile.Auto()) visitorWorld.Tick(Time.deltaTime);
            BuildingEconomy.Tick(buildingConstruction.Network,economy,Time.deltaTime);
            TickWindowEconomy(Time.deltaTime);
            using (InterfaceProfile.Auto())
            {
                parkStatus?.Refresh();
                creatureInspection.Refresh();
                buildingInspection.Refresh();
                visitorPresentation.Refresh();
                staffInspection.Refresh();
                palette.Refresh(buildingConstruction.Network.HasEntrance);
                enclosureMap.Refresh(buildingConstruction.Network.IsPathConnected);
                enclosurePresentation.Refresh();
                alerts?.Tick(Time.deltaTime);
                overlays?.Refresh();
                management.Refresh();
                parkManagement.Refresh();
                notifications.Refresh();
                parkStatus?.View.SetMailCount(Progression.Inbox.UnreadCount);
                encyclopedia?.Refresh();
                RefreshOverview();
                UpdateConstructionHistoryUI();
            }
            if (terrainStroke && Mouse.current != null && !Mouse.current.leftButton.isPressed) ResetTerrainStroke();
            if (ManagementOpen || GameInput.BlocksGameplayInput) return;
            if (HandlePlacementCancelInput(Mouse.current)) return;
            if(terrainCursor!=null)terrainCursor.gameObject.SetActive(false);
            Keyboard keyboard = Keyboard.current;
            InputField focusedInput = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
                ? EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() : null;
            if (keyboard != null && (focusedInput == null || !focusedInput.isFocused))
            {
                if (HandleConstructionUndoInput()) return;
                if (keyboard.escapeKey.wasPressedThisFrame) { SelectTool(Tool.None); return; }
                if (GameInput.Pressed(GameplayAction.Buildings)) palette.Toggle(ConstructionCategory.Buildings);
                if (GameInput.Pressed(GameplayAction.Paths)) palette.Toggle(ConstructionCategory.Paths);
                if (GameInput.Pressed(GameplayAction.Fences)) palette.Toggle(ConstructionCategory.Fences);
                if (GameInput.Pressed(GameplayAction.Creatures)) palette.Toggle(ConstructionCategory.Creatures);
                if (GameInput.Pressed(GameplayAction.Enclosures)) palette.Toggle(ConstructionCategory.Enclosures);
                if (GameInput.Pressed(GameplayAction.Terrain)) palette.Toggle(ConstructionCategory.Terrain);
                if (GameInput.Pressed(GameplayAction.Attractions)) palette.Toggle(ConstructionCategory.Attractions);
                if (GameInput.Pressed(GameplayAction.Decorations)) palette.Toggle(ConstructionCategory.Decorations);
                if (GameInput.Pressed(GameplayAction.Demolish)) SelectTool(tool == Tool.Demolish ? Tool.None : Tool.Demolish);
                if (GameInput.Pressed(GameplayAction.Gate)) SelectTool(tool == Tool.Gate ? Tool.None : Tool.Gate);
                if ((tool == Tool.Building || tool == Tool.ViewingWindow) && GameInput.Pressed(GameplayAction.RotateBuilding))
                    buildingRotation = (buildingRotation + (selectedBuilding.kind == BuildingKind.PettingZoo || selectedBuilding.kind == BuildingKind.ViewingWindow ? 2 : 1)) % 4;
                if (tool == Tool.Decoration && GameInput.Pressed(GameplayAction.RotateBuilding)) buildingRotation = (buildingRotation + 1) % 4;
                if ((tool == Tool.Rock || tool == Tool.Gravestone || tool == Tool.Scarecrow) && GameInput.Pressed(GameplayAction.RotateBuilding))
                {
                    if (tool == Tool.Rock) rocks.NextVariant();
                    else if (tool == Tool.Gravestone) graves.Variants.Next();
                    else scarecrows.Variants.Next();
                    ResetPlacementPreview();
                }
                if (tool == Tool.Creature && selectedCreature != null && selectedCreature.VisualVariantCount > 1
                    && GameInput.Pressed(GameplayAction.RotateBuilding))
                {
                    selectedCreatureVariant = (selectedCreatureVariant + 1) % selectedCreature.VisualVariantCount;
                    ResetPlacementPreview();
                }
                if (tool == Tool.Tree && trees.SelectedSpecies != null && GameInput.Pressed(GameplayAction.RotateBuilding))
                {
                    trees.SelectSpecies(trees.SelectedSpecies, trees.Variant + 1);
                    ResetPlacementPreview();
                }
            }
            if (tool == Tool.None)
            {
                status.text = buildingConstruction.Network.HasEntrance || palette.IsOpen ? ""
                    : Loc.Text("park.build_mode_controller.place_the_park_entrance_first_building_buildings_park_entr");
                InspectEnclosure();
                return;
            }
            preview.SetActive(false);
            if (modelPreview != null) modelPreview.SetActive(false);
            entrancePreview.SetActive(false);
            HideRoutePreviews();
            status.text = tool == Tool.Building
                ? Loc.Format("park.build_mode_controller.click_place_building_rotate_90_degrees_cyan_tile_path_entr", GameInput.KeyCaption(GameplayAction.RotateBuilding))
                : tool == Tool.Creature && selectedCreature != null && selectedCreature.VisualVariantCount > 1
                    ? Loc.Format("scenery.enrichment.controls", selectedCreature.DisplayName, selectedCreatureVariant + 1,
                        selectedCreature.VisualVariantCount, GameInput.KeyCaption(GameplayAction.RotateBuilding))
                : tool == Tool.Creature ? Loc.Text("park.build_mode_controller.click_place_creature_anywhere_on_clear_ground_esc_cancel")
                : tool == Tool.MoveCreature ? Loc.Text("park.build_mode_controller.choose_a_reachable_drop_off_for_a_zookeeper_staff_gates_pr")
                : tool == Tool.DeliverCreature ? Loc.Format("delivery.choose_destination", selectedCreature?.DisplayName ?? "")
                : tool == Tool.Decoration ? DecorationControls()
                : tool == Tool.Rock ? Loc.Format("scenery.rock.controls", rocks.Variant+1, rocks.VariantCount, GameInput.KeyCaption(GameplayAction.RotateBuilding))
                : tool == Tool.Terraform ? TerrainBrushControls()
                : tool == Tool.Tree ? Loc.Format("park.build_mode_controller.click_plant_tree_tool_remove_trees_esc_finish", GameInput.KeyCaption(GameplayAction.Demolish))
                : tool == Tool.Gravestone ? EnrichmentControls("construction.item.gravestones", graves.Variants)
                : tool == Tool.Scarecrow ? EnrichmentControls("construction.item.scarecrow", scarecrows.Variants)
                : tool == Tool.ViewingWindow ? Loc.Text("attraction.window.controls")
                : tool == Tool.Path
                    ? Loc.Text("park.build_mode_controller.click_a_start_tile_esc_cancel")
                    : tool == Tool.Fence
                        ? Loc.Text("park.build_mode_controller.click_a_start_edge_esc_cancel")
                        : tool == Tool.Gate ? Loc.Text("park.build_mode_controller.click_an_eligible_fence_to_add_a_gate_with_matching_protec")
                        : Loc.Text("park.build_mode_controller.left_click_drag_demolish_construction_esc_finish");
            Mouse mouse = Mouse.current;
            if (mouse == null || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
            { ResetStroke();ResetTerrainStroke(); return; }
            Vector2 pointer = mouse.position.ReadValue();
            if (!view.pixelRect.Contains(pointer)) { ResetStroke(); return; }
            if (tool == Tool.Demolish) { ApplyDemolition(mouse, pointer); return; }
            Ray ray = view.ScreenPointToRay(pointer);
            // Hit only the ground: buildings must not shift the cursor onto their roofs.
            if (!GroundHit(ray, out RaycastHit hit, view.farClipPlane)) { ResetStroke(); return; }
            if(tool==Tool.AquariumTunnel){ApplyAquariumTunnel(mouse,hit.point);return;}
            if(tool==Tool.Highwalk){ApplyHighwalk(mouse,hit.point);return;}
            if(tool==Tool.Building&&selectedBuilding.IsAquariumAttraction){ApplyAquariumAttraction(mouse,hit.point);return;}
            if (tool == Tool.Fence) { ApplyFenceRoute(mouse, hit.point); return; }
            if (tool == Tool.Gate) { ApplyGate(mouse, hit.point); return; }
            if (tool == Tool.ViewingWindow) { ApplyViewingWindow(mouse, hit.point); return; }
            if (tool == Tool.Building && selectedBuilding.kind == BuildingKind.PettingZoo)
            { ApplyPettingEntrance(mouse, hit.point); return; }
            if (tool == Tool.Building && selectedBuilding.kind == BuildingKind.ViewingWindow)
            { ApplyViewingWindow(mouse, hit.point); return; }
            Vector2Int cell = grid.WorldToCell(hit.point);
            if (!grid.Contains(cell)) { ResetStroke(); return; }
            if(tool==Tool.Tree||tool==Tool.Gravestone||tool==Tool.Scarecrow||tool==Tool.Decoration||tool==Tool.Rock)
            {sceneryAllowed??=CanPlaceScenery;sceneryAnchor=SceneryPlacement.Snap(grid,hit.point,sceneryAllowed);cell=sceneryAnchor.Cell;}
            if(tool==Tool.Terraform){ApplyTerrainBrush(mouse,hit.point);return;}
            if (tool == Tool.Path) { ApplyPathRoute(mouse, cell); return; }
            if (tool == Tool.Creature) { ApplyCreature(mouse, cell); return; }
            if (tool == Tool.Tree) { ApplyTree(mouse, cell); return; }
            if (tool == Tool.Rock) { ApplyRock(mouse,cell);return; }
            if (tool == Tool.Gravestone) { ApplyGravestone(mouse, cell); return; }
            if (tool == Tool.Scarecrow) { ApplyScarecrow(mouse, cell); return; }
            if (tool == Tool.WaterTrough) { ApplyWaterTrough(mouse, cell); return; }
            if (tool == Tool.Cave) { ApplyCave(mouse, cell); return; }
            if (tool == Tool.MoveCreature) { ApplyCreatureMove(mouse,cell); return; }
            if (tool == Tool.DeliverCreature) { ApplyCreatureDelivery(mouse,cell); return; }
            if (tool == Tool.Decoration) { ApplyDecoration(mouse, cell); return; }
            ApplyBuilding(mouse, cell);
        }

        private void ApplyCreatureMove(Mouse mouse, Vector2Int cell)
        {
            if (movingCreature == null || !movingCreature.Alive)
            { SelectTool(Tool.None); return; }
            bool valid = staffWorld.CanMoveTo(movingCreature,cell);
            previewMaterial.color = valid ? ValidPreviewColor : new Color(.95f,.15f,.12f);
            ShowModelPreview(grid.CellCenter(cell) + Vector3.up * movingCreature.Definition.bodyScale.y,Quaternion.identity,
                parent => creatureWorld.CreateVisual(parent,movingCreature.Definition,movingCreature.Definition.VisualFor(movingCreature.VisualVariant),out _));
            if (!valid) status.text = Loc.Text(!movingCreature.IsSedated || movingCreature.CarriedBy != null
                ? "construction.placement.move_unavailable" : "park.build_mode_controller.choose_clear_ground_reachable_through_staff_gates_the_crea");
            if (valid && mouse.leftButton.wasPressedThisFrame && staffWorld.RequestMove(movingCreature,cell)) CompletePlacement();
        }

        private void ApplyBuilding(Mouse mouse, Vector2Int cell)
        {
            if (!Progression.BuildingUnlocked(selectedBuilding.kind)) { SelectTool(Tool.None); return; }
            var footprint = new BuildingFootprint(selectedBuilding, cell, buildingRotation);
            if(grid.CityPark&&(selectedBuilding.kind==BuildingKind.ParkEntrance||selectedBuilding.kind==BuildingKind.ExpeditionCentre)
                &&Mathf.Min(cell.x,cell.y,grid.Width-1-cell.x,grid.Depth-1-cell.y)<=UrbanParkDefinition.Current.flatBorderCells+2)
            {footprint=grid.SnapEntrance(selectedBuilding,grid.CellCenter(cell));buildingRotation=footprint.Rotation;}
            bool valid = buildingConstruction.CanPlace(footprint) && !creatureWorld.Occupies(footprint);
            if (selectedBuilding.kind == BuildingKind.PettingZoo && !PettingFootprintValid(footprint)) valid = false;
            foreach (Vector2Int occupied in footprint.Cells()) if (trees.Occupies(occupied) || graves.Occupies(occupied)||scarecrows.Occupies(occupied)||rocks.Occupies(occupied)||HabitatFeatureAt(occupied)) valid = false;
            if (trees.Occupies(footprint.AccessCell) || graves.Occupies(footprint.AccessCell)||scarecrows.Occupies(footprint.AccessCell)||rocks.Occupies(footprint.AccessCell)||HabitatFeatureAt(footprint.AccessCell)) valid = false;
            bool affordable = economy.CanAfford(selectedBuilding.constructionCost);
            previewMaterial.color = valid && affordable ? ValidPreviewColor : new Color(0.95f, 0.15f, 0.12f);
            Vector3 platform=buildingConstruction.PreviewPosition(footprint);
            ShowModelPreview(platform, Quaternion.Euler(0f, -90f * buildingRotation, 0f),
                parent => buildingConstruction.CreateVisual(parent, selectedBuilding));
            entrancePreview.transform.position = grid.CellCenter(footprint.AccessCell) + Vector3.up * 0.14f;
            if(valid){var door=entrancePreview.transform.position;door.y=platform.y+.14f;entrancePreview.transform.position=door;}
            entrancePreview.transform.localScale = new Vector3(cellSize * 0.65f, 0.08f, cellSize * 0.65f);
            entrancePreview.SetActive(true);
            if (valid && !selectedBuilding.RequiresPathConnection)
                status.text = Loc.Text("park.build_mode_controller.click_place_dispenser_r_rotate_cyan_tile_animal_release_po");
            if (!valid) status.text = Loc.Text("park.build_mode_controller.cannot_place_keep_footprint_and_entrance_clear_flattening");
            if(grid.CityPark&&selectedBuilding.kind==BuildingKind.ParkEntrance)status.text=Loc.Format("urban.entrance.controls",buildingConstruction.Network.Entrances.Count,buildingConstruction.Network.EntranceLimit);
            if(grid.CityPark&&selectedBuilding.kind==BuildingKind.ExpeditionCentre)status.text=Loc.Text("railway.placement.controls");
            if (valid) status.text += Loc.Format("park.build_mode_controller.cost", selectedBuilding.constructionCost);
            if (valid && !affordable) status.text = Loc.Format("park.build_mode_controller.not_enough_funds_need_enable_infinite_funds_to_build_freel", selectedBuilding.constructionCost);
            if (valid && affordable && mouse.leftButton.wasPressedThisFrame)
                TryPlaceConstruction(() => buildingConstruction.TryPlace(footprint), "park.build_mode_controller.place",
                    selectedBuilding.constructionCost, selectedBuilding.displayName);
        }

        private void SelectTree(VegetationDefinition.TreeSpecies species)
        {
            trees.SelectSpecies(species);
            SelectTool(Tool.Tree);
        }

        private void ApplyTree(Mouse mouse, Vector2Int cell)
        {
            var anchor=AnchorAt(cell);bool valid = trees.CanPlace(anchor) && !HabitatFeatureAt(cell);
            previewMaterial.color = valid ? ValidPreviewColor : new Color(0.95f, 0.15f, 0.12f);
            ShowModelPreview(anchor.Position(grid), Quaternion.identity, trees.CreateVisual);
            var species = trees.SelectedSpecies;
            if (species != null)
                status.text = Loc.Format("nature.variant", Loc.Resolve(species.title), Loc.Text(trees.GrowthStage),
                    trees.Variant + 1, species.variants.Length, GameInput.KeyCaption(GameplayAction.RotateBuilding));
            if (!valid) status.text = Loc.Text("park.build_mode_controller.choose_clear_natural_ground_without_a_tree_path_or_buildin");
            if (valid && mouse.leftButton.wasPressedThisFrame)
                TryPlaceConstruction(() => trees.TryPlace(anchor), "park.build_mode_controller.plant_tree");
        }

        private static string EnrichmentControls(string title, EnrichmentVariants variants) =>
            Loc.Format("scenery.enrichment.controls", Loc.Text(title), variants.Index + 1, Mathf.Max(1, variants.Count), GameInput.KeyCaption(GameplayAction.RotateBuilding));

        private void ApplyGravestone(Mouse mouse, Vector2Int cell)
        {
            var anchor=AnchorAt(cell);bool valid = graves.CanPlace(anchor) && !HabitatFeatureAt(cell);
            previewMaterial.color = valid ? ValidPreviewColor : new Color(0.95f, 0.15f, 0.12f);
            ShowModelPreview(anchor.Position(grid), Quaternion.identity, graves.CreateVisual);
            if (!valid) status.text = Loc.Text("park.build_mode_controller.choose_clear_ground_without_a_tree_gravestone_path_or_buil");
            if (valid && mouse.leftButton.wasPressedThisFrame)
                TryPlaceConstruction(() => graves.TryPlace(anchor), "park.build_mode_controller.place_gravestone");
        }

        private void ApplyScarecrow(Mouse mouse, Vector2Int cell)
        {
            var anchor=AnchorAt(cell);bool valid = scarecrows.CanPlace(anchor) && !HabitatFeatureAt(cell), affordable = economy.CanAfford(scarecrows.Cost);
            previewMaterial.color = valid && affordable ? ValidPreviewColor : new Color(.95f, .15f, .12f);
            ShowModelPreview(anchor.Position(grid), Quaternion.identity, scarecrows.CreateVisual);
            if (!valid) status.text = Loc.Text("enclosure.scarecrow.blocked");
            else if (!affordable) status.text = Loc.Format("park.build_mode_controller.not_enough_funds_need_enable_infinite_funds_to_build_freel", scarecrows.Cost);
            else status.text += Loc.Format("park.build_mode_controller.cost", scarecrows.Cost);
            if (valid && affordable && mouse.leftButton.wasPressedThisFrame) TryPlaceScarecrow(cell);
        }

        private bool TryPlaceScarecrow(Vector2Int cell)
        {
            var anchor=AnchorAt(cell);
            if (!buildingConstruction.Network.HasEntrance || !economy.CanAfford(scarecrows.Cost) || !scarecrows.CanPlace(anchor) || HabitatFeatureAt(cell)) return false;
            return TryPlaceConstruction(() => scarecrows.TryPlace(anchor), "enclosure.scarecrow.place_action", scarecrows.Cost);
        }

        private void ApplyCreature(Mouse mouse, Vector2Int cell)
        {
            if (!DeveloperMode.Enabled || selectedCreature == null) { SelectTool(Tool.None); return; }
            bool valid = creatureWorld.CanSpawnForTesting(selectedCreature,cell);
            previewMaterial.color = valid ? ValidPreviewColor : new Color(0.95f, 0.15f, 0.12f);
            var previewPoint = grid.CellCenter(cell);
            if (selectedCreature.Aquatic.IsSwimmable(grid,cell))
                previewPoint.y = selectedCreature.Aquatic.SwimmingHeight(grid, previewPoint, selectedCreature.bodyScale.y) - selectedCreature.bodyScale.y;
            ShowModelPreview(previewPoint + Vector3.up * selectedCreature.bodyScale.y, Quaternion.identity,
                parent => creatureWorld.CreateVisual(parent, selectedCreature, selectedCreature.VisualFor(selectedCreatureVariant), out _));
            if (!valid) status.text = Loc.Text(selectedCreature.Aquatic.waterOnly ? "creature.placement.deep_water"
                : "park.build_mode_controller.choose_clear_walkable_ground_away_from_other_creatures_or");
            if (valid && mouse.leftButton.wasPressedThisFrame && creatureWorld.TrySpawnForTesting(selectedCreature, cell, selectedCreatureVariant)) CompletePlacement();
        }

        private void InspectEnclosure()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame
                || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())) return;
            Vector2 pointer = mouse.position.ReadValue();
            if (!view.pixelRect.Contains(pointer)) return;
            Physics.SyncTransforms(); // Selection uses this frame's moving actor poses.
            bool hitObject=Physics.Raycast(view.ScreenPointToRay(pointer),out RaycastHit creatureHit,view.farClipPlane,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide);
            if(hitObject&&creatureHit.collider.GetComponentInParent<CreatureAgent>()!=null&&TryInspectObject(creatureHit.collider))return;
            var padded=ActorPicking.Pick(view,creatureWorld.Agents,pointer,hitObject?creatureHit.collider:null,CreatureSimulationDefinition.Current.inspectionPaddingPixels);
            if(padded!=null&&TryInspectObject(padded))return;
            if(hitObject&&TryInspectObject(creatureHit.collider))return;
            GetComponent<IsometricCameraController>()?.StopFollowing();
            ClearInspections();
            if (GroundHit(view.ScreenPointToRay(pointer), out RaycastHit hit, view.farClipPlane))
                enclosurePresentation.Select(grid.WorldToCell(hit.point));
            else enclosurePresentation.Select(null);
        }

        private bool HasInspectionStaff(StaffRole role)
        {
            if (staffWorld == null) return false;
            for (int i = 0; i < staffWorld.Staff.Count; i++)
            {
                var worker = staffWorld.Staff[i];
                if (worker != null && worker.Role == role && worker.Actor != null && worker.Actor.Alive && worker.Actor.Health.Alive
                    && buildingConstruction.Network.Contains(worker.Home)) return true;
            }
            return false;
        }

        private bool TryInspectObject(Collider hit)
        {
            CreatureAgent creature = hit.GetComponentInParent<CreatureAgent>();
            if (creature != null && creature.Alive)
            {
                StaffAgent employee = creature.GetComponent<StaffAgent>();
                VisitorAgent visitor = creature.GetComponent<VisitorAgent>();
                ClearInspections();
                staffInspection.Select(employee);
                visitorPresentation.Select(employee == null ? visitor : null);
                creatureInspection.Select(visitor == null && employee == null ? creature : null);
                FollowInspectedObject(creature.transform, hit);
                return true;
            }
            BuildingSelection selected = hit.GetComponentInParent<BuildingSelection>();
            if (selected != null)
            {
                ClearInspections(); buildingInspection.Select(selected.Record);
                FollowInspectedObject(selected.transform, hit);
                return true;
            }
            var segment = hit.GetComponentInParent<FenceSegment>();
            var trough = hit.GetComponentInParent<WaterTroughSelection>();
            if (trough != null)
            {
                ClearInspections();
                buildingInspection.SelectTrough(trough.Record, waterTroughs); FollowInspectedObject(trough.transform, hit); return true;
            }
            var pettingEntrance = segment != null ? FenceAttachedBuildingAt(segment.Edge) : null;
            if (pettingEntrance != null)
            {
                ClearInspections();
                buildingInspection.Select(pettingEntrance);
                FollowInspectedObject(buildingConstruction.TransformFor(pettingEntrance), hit); return true;
            }
            if (segment != null && fences.Layout.WindowAt(segment.Edge) is FenceWindowRecord window)
            {
                ClearInspections();
                buildingInspection.SelectWindow(window, fences.Layout); FollowInspectedObject(segment.transform, hit); return true;
            }
            return false;
        }

        private void FollowInspectedObject(Transform target, Collider hit)
        {
            if (target == null) target = hit != null ? hit.transform : null;
            if (target == null) return;
            // Selection may happen between physics ticks, including immediately after spawning.
            Physics.SyncTransforms();
            Collider body = target.GetComponent<Collider>();
            RectTransform info = target.GetComponent<VisitorAgent>() != null ? visitorPresentation.PanelRect
                : target.GetComponent<StaffAgent>() != null ? staffInspection.PanelRect
                : target.GetComponent<BuildingSelection>() != null || target.GetComponent<FenceSegment>() != null || target.GetComponent<WaterTroughSelection>() != null
                    ? buildingInspection.PanelRect : creatureInspection.PanelRect;
            if (info == null) return;
            var illustratedFrame = info.GetComponent<UIFramedPanel>();
            var buildingFrame = info.GetComponent<BuildingPopupPresentation>();
            var creatureFrame = info.GetComponent<CreaturePopupPresentation>();
            if (illustratedFrame != null) illustratedFrame.Refresh();
            if (buildingFrame != null) buildingFrame.RefreshLayout();
            if (creatureFrame != null) creatureFrame.RefreshLayout();
            Canvas.ForceUpdateCanvases();
            var inspectionCanvas = info.GetComponentInParent<Canvas>();
            var uiCamera = inspectionCanvas != null && inspectionCanvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? inspectionCanvas.rootCanvas.worldCamera : null;
            var corners=new Vector3[4];info.GetWorldCorners(corners);
            float left=RectTransformUtility.WorldToScreenPoint(uiCamera,corners[0]).x;
            float viewportX = (left - 24f * status.canvas.scaleFactor) / (2f * view.pixelWidth);
            float viewportY = .5f;
            bool vertical = illustratedFrame != null ? illustratedFrame.Vertical : info.rect.height > info.rect.width;
            if (!vertical)
            {
                float top=RectTransformUtility.WorldToScreenPoint(uiCamera,corners[1]).y/view.pixelHeight;
                viewportX=.5f;viewportY=Mathf.Clamp((top+1f)*.5f,.5f,.9f);
            }
            var bounds = body != null ? body.bounds : hit != null ? hit.bounds : new Bounds(target.position, Vector3.one);
            GetComponent<IsometricCameraController>()?.Follow(target, bounds, viewportX, viewportY,
                fitBounds: info != buildingInspection.PanelRect);
        }

        private FenceEdge PointedFenceEdge(Mouse mouse, Vector3 point)
        {
            if (Physics.Raycast(view.ScreenPointToRay(mouse.position.ReadValue()), out RaycastHit hit,
                view.farClipPlane, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                FenceSegment segment = hit.collider.GetComponentInParent<FenceSegment>();
                if (segment != null) return segment.Edge;
            }
            return fences.Layout.NearestEdge(point);
        }

        private void ApplyGate(Mouse mouse, Vector3 point)
        {
            FenceEdge edge = PointedFenceEdge(mouse, point);
            bool valid = fences.CanPlaceGate(edge);
            FenceKind kind = fences.Layout.KindAt(edge);
            if (gatePreviewKind != kind)
            {
                ClearRoutePreviews();
                gatePreviewKind = kind;
            }
            previewMaterial.color = valid ? ValidPreviewColor : new Color(0.95f, 0.15f, 0.12f);
            ShowFencePreview(edge);
            if (!valid) status.text = Loc.Text("attraction.gate.conflict");
            if(valid)status.text+=Loc.Format("park.build_mode_controller.cost",fences.Layout.Rules.gateConstructionCost);
            if (valid && mouse.leftButton.wasPressedThisFrame)
                TryPlaceConstruction(() => fences.TryPlaceGate(edge), "park.build_mode_controller.place_staff_gate",fences.Layout.Rules.gateConstructionCost);
        }

        private bool CanPlace(Vector2Int cell)
        {
            if(!grid.GroundWalkable(cell,true))return false;
            if (trees.Occupies(cell) || graves.Occupies(cell)||scarecrows.Occupies(cell)||rocks.Occupies(cell)||HabitatFeatureAt(cell)) return false;
            Vector3 center = grid.CellCenter(cell) + Vector3.up * (buildingHeight / 2f);
            Vector3 halfExtents = new Vector3(cellSize / 2f - 0.01f, buildingHeight / 2f - 0.01f, cellSize / 2f - 0.01f);
            return grid.IsAvailable(cell) && !Physics.CheckBox(center, halfExtents,
                Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void ApplyPathRoute(Mouse mouse, Vector2Int cell)
        {
            var profile=PathTypeDefinition.Current.For(selectedPathKind);
            if(!string.IsNullOrEmpty(profile.technology)&&!Progression.Completed(profile.technology)){SelectTool(Tool.None);return;}
            ApplyRoute(mouse, cell, pathSelection,
                node => ConstructionRouteGraph.PathNeighbors(node, grid, fences.Layout),
                node => !grid.Highwalks.Contains(node)&&!grid.Tunnels.Contains(node)
                    &&(selectedPathKind!=PathKind.StaffOnly||grid.PathKindAt(node)==PathKind.StaffOnly||!VisitorUsesPath(node))
                    &&(grid.ContentAt(node) == BuildCellContent.Path || CanPlace(node)),
                ConstructionRouteGraph.CellDistance, ShowPathPreview,
                node => grid.ContentAt(node)==BuildCellContent.Path&&grid.PathKindAt(node)==selectedPathKind || paths.TryPlace(node,selectedPathKind),grid.MovementCost,
                node=>grid.ContentAt(node)==BuildCellContent.Path&&grid.PathKindAt(node)==selectedPathKind?0:profile.cost);
        }

        private bool VisitorUsesPath(Vector2Int cell)
        {
            if(visitorWorld==null)return false;
            foreach(var visitor in visitorWorld.Visitors)
                if(visitor.Actor!=null&&visitor.Actor.Alive&&(visitor.Actor.Cell==cell||visitor.Actor.Route.Contains(cell)))return true;
            return false;
        }

        private void ApplyFenceRoute(Mouse mouse, Vector3 point)
        {
            if (!Progression.FenceUnlocked(selectedFenceKind)) { SelectTool(Tool.None); return; }
            FenceEdge edge = PointedFenceEdge(mouse, point);
            ApplyRoute(mouse, edge, fenceSelection,
                node => ConstructionRouteGraph.FenceNeighbors(node, fences.Layout),
                node => fences.CanPlace(node, selectedFenceKind), ConstructionRouteGraph.EdgeDistance, ShowFencePreview,
                node => fences.TryPlace(node, selectedFenceKind),unitCost:node=>fences.Layout.HasFence(node)&&fences.Layout.KindAt(node)==selectedFenceKind?0:fences.Layout.Rules.For(selectedFenceKind).constructionCost);
            if (tool == Tool.Fence && fences.CanPlace(edge, selectedFenceKind))
            {
                if (selectedFenceKind == FenceKind.Aviary) status.text += "\n" + Loc.Text("construction.aviary.hint");
                if (selectedFenceKind == FenceKind.Aquarium) status.text += "\n" + Loc.Text("construction.aquarium.hint");
            }
        }

        private void ApplyRoute<T>(Mouse mouse, T destination, ConstructionRouteSelection<T> selection,
            Func<T, IEnumerable<T>> neighbors, Predicate<T> canBuild, Func<T, T, int> estimate,
            Action<T> showPreview, Func<T, bool> place, Func<T,T,float> traversalCost=null,Func<T,float> unitCost=null)
        {
            if (!selection.HasStart)
            {
                bool valid = canBuild(destination);
                previewMaterial.color = valid ? ValidPreviewColor : new Color(0.95f, 0.15f, 0.12f);
                showPreview(destination);
                if (!valid) status.text = Loc.Text("park.build_mode_controller.start_blocked_choose_another_start_esc_cancel");
                if (valid && mouse.leftButton.wasPressedThisFrame) selection.Begin(destination);
                return;
            }
            selection.Update(destination, neighbors, canBuild, estimate,traversalCost);
            bool found = selection.Route.Count > 0;
            previewMaterial.color = found ? ValidPreviewColor : new Color(0.95f, 0.15f, 0.12f);
            if (found)
                foreach (T step in selection.Route) showPreview(step);
            else
            { showPreview(selection.Start); showPreview(destination); }
            status.text = found
                ? Loc.Text("park.build_mode_controller.click_an_end_point_build_route_right_click_new_start_esc_c")
                : Loc.Text("park.build_mode_controller.no_clear_route_choose_another_target_right_click_new_start");
            float routeCost=0;
            if(unitCost!=null)foreach(var step in selection.Route)routeCost+=unitCost(step);
            if(found&&routeCost>0)status.text+=Loc.Format("park.build_mode_controller.cost",routeCost);
            if (!found || !mouse.leftButton.wasPressedThisFrame) return;

            // Revalidate the complete route before creating any objects.
            Physics.SyncTransforms();
            foreach (T step in selection.Route)
                if (!canBuild(step))
                { selection.Invalidate(); status.text = Loc.Text("park.build_mode_controller.route_is_now_blocked_choose_the_target_again"); return; }
            if(!economy.CanAfford(routeCost)){status.text=Loc.Text("park.park_progression.insufficient_funds");return;}
            BeginConstructionAction(tool == Tool.Path ? "park.build_mode_controller.build_path_route" : "park.build_mode_controller.build_fence_route");
            if(routeCost>0)economy.TrySpend(routeCost,ParkTransactionCategory.Construction);
            foreach (T step in selection.Route)
                if (!place(step))
                { CommitConstructionAction(); selection.Invalidate(); Debug.LogError("A validated construction route could not be placed.", this); return; }
            CommitConstructionAction(routeCost);
            CompletePlacement();
        }

        private void HideRoutePreviews()
        {
            foreach(var attachment in highwalkAttachments)if(attachment!=null)attachment.SetActive(false);
            foreach (GameObject item in routePreviews)
                if (item != null) item.SetActive(false);
            foreach (GameObject item in gatePreviews)
                if (item != null) item.SetActive(false);
            visiblePreviews = visibleGatePreviews = 0;
        }

        private void ClearRoutePreviews()
        {
            foreach (GameObject item in routePreviews)
                if (item != null) { item.SetActive(false); Destroy(item); }
            foreach (GameObject item in gatePreviews)
                if (item != null) { item.SetActive(false); Destroy(item); }
            routePreviews.Clear();
            gatePreviews.Clear();
            visiblePreviews = visibleGatePreviews = 0;
        }

        private void PreparePreview(GameObject visual)
        {
            foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (Animator animator in visual.GetComponentsInChildren<Animator>(true))
            {
                animator.applyRootMotion = false;
                if (animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
                { animator.Rebind(); animator.Update(0f); }
                animator.enabled = false;
            }
            foreach (Behaviour behaviour in visual.GetComponentsInChildren<Behaviour>(true))
                behaviour.enabled = false;
            foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                var materials = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++) materials[i] = previewMaterial;
                renderer.sharedMaterials = materials;
                renderer.SetPropertyBlock(null);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        private void ShowModelPreview(Vector3 position, Quaternion rotation, Action<Transform> createVisual)
        {
            if (modelPreview == null)
            {
                modelPreview = new GameObject("Placement model preview");
                createVisual(modelPreview.transform);
                foreach (var animation in modelPreview.GetComponentsInChildren<AttractionVisualAnimator>()) animation.enabled = false;
                PreparePreview(modelPreview);
            }
            modelPreview.transform.SetPositionAndRotation(position, rotation);
            foreach(var conformer in modelPreview.GetComponentsInChildren<GroundConformingVisual>(true))conformer.Refresh();
            modelPreview.SetActive(true);
        }

        private void ShowRoutePreview(Vector3 position, Quaternion rotation, Action<Transform> createVisual, bool gate = false)
        {
            // A mixed fence route can cross existing gates at different positions each frame.
            var pool = gate ? gatePreviews : routePreviews;
            int index = gate ? visibleGatePreviews++ : visiblePreviews++;
            if (index == pool.Count)
            {
                var item = new GameObject("Route model preview");
                createVisual(item.transform);
                PreparePreview(item);
                pool.Add(item);
            }
            GameObject visual = pool[index];
            visual.transform.SetPositionAndRotation(position, rotation);
            foreach(var conformer in visual.GetComponentsInChildren<GroundConformingVisual>(true))conformer.Refresh();
            visual.SetActive(true);
        }

        private void ShowPathPreview(Vector2Int cell) => ShowRoutePreview(
            grid.CellCenter(cell) + Vector3.up * (PathConstruction.Height / 2f + 0.02f),
            Quaternion.identity, parent=>paths.CreateVisual(parent,selectedPathKind));

        private void ShowFencePreview(FenceEdge edge)
        {
            bool gate = tool == Tool.Gate || fences.Layout.IsGate(edge);
            FenceKind kind = tool == Tool.Gate ? fences.Layout.KindAt(edge) : selectedFenceKind;
            ShowRoutePreview(fences.Layout.Center(edge), Quaternion.Euler(0f, edge.AlongX ? 0f : 90f, 0f),
                parent => fences.CreateVisual(parent, kind, gate, edge), gate);
        }

        private DemolitionTarget TargetAt(Vector2 pointer)
        {
            if (!Physics.Raycast(view.ScreenPointToRay(pointer), out RaycastHit hit, view.farClipPlane,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)) return null;
            var segment = hit.collider.GetComponentInParent<FenceSegment>();
            var entrance = segment != null ? FenceAttachedBuildingAt(segment.Edge) : null;
            if (entrance != null) return buildingConstruction.TransformFor(entrance).GetComponent<DemolitionTarget>();
            return hit.collider.GetComponentInParent<DemolitionTarget>();
        }

        private bool DemolishOnce(DemolitionTarget target)
        {
            // Multiple drag samples may hit the solid fence restored under a gate.
            if (!target.TryGetComponent<FenceSegment>(out var segment)) return target.Demolish();
            FenceEdge edge = segment.Edge;
            if (demolishedGates.Contains(edge)) return false;
            bool gate = fences.Layout.IsGate(edge);
            if (!target.Demolish()) return false;
            if (gate) demolishedGates.Add(edge);
            return true;
        }

        private void ApplyDemolition(Mouse mouse, Vector2 pointer)
        {
            Physics.SyncTransforms();
            DemolitionTarget target = TargetAt(pointer);
            if (target != null && !target.CanDemolish) status.text = Loc.Text(
                Progression?.RailwayInUse(target.GetComponent<BuildingSelection>()?.Record)==true
                    ||Railways?.Occupies(target.GetComponent<BuildingSelection>()?.Record)==true?"railway.demolition.busy":"attraction.demolition.in_use");
            if (target != null && target.TryGetBounds(out Bounds bounds))
            {
                if (target.CanDemolish)
                {
                    if (target.Site.part == ConstructionPart.GateX || target.Site.part == ConstructionPart.GateZ)
                        status.text = Loc.Text("park.construction.remove_gate");
                    float refund = DemolitionRefund(target);
                    if (refund > 0) status.text += Loc.Format("park.construction.refund", refund);
                }
                preview.transform.position = bounds.center;
                preview.transform.localScale = bounds.size + Vector3.one * 0.04f;
                previewMaterial.color = new Color(0.95f, 0.15f, 0.12f);
                preview.SetActive(true);
            }
            else
            {
                preview.SetActive(false);
                if (target == null) status.text = Loc.Text("park.build_mode_controller.choose_a_path_fence_or_building_esc_finish");
            }
            if (!mouse.leftButton.isPressed) { ResetStroke(); return; }
            if (mouse.leftButton.wasPressedThisFrame)
            {
                demolishedGates.Clear();
                dragging = true;
                previousPointer = pointer;
                TryDemolish(target);
                preview.SetActive(false);
                return;
            }
            if (!dragging) return;
            if (Vector2.Distance(previousPointer, pointer) < 0.5f) return;
            // Sample screen positions to catch narrow fences and paths during fast drags.
            int samples = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(previousPointer, pointer) / 3f), 1, 512);
            for (int i = 1; i <= samples; i++)
            {
                DemolitionTarget selected = TargetAt(Vector2.Lerp(previousPointer, pointer, (float)i / samples));
                TryDemolish(selected);
            }
            previousPointer = pointer;
            preview.SetActive(false);
        }

        private void OnDisable()
        {
            overview?.Hide();
            // Scene/application teardown can destroy the canvas before this controller.
            if (gridObject != null && palette?.Root != null && !SceneTransition.IsLoading) SelectTool(Tool.None);
        }

        private void OnDestroy()
        {
            Railways?.Dispose();
            WeatherVisuals?.Dispose();
            paths?.DisposePathMaterials();
            DeveloperMode.Changed -= ApplyDeveloperMode;
            specialEnclosures?.Dispose();DisposeTerrain();fences?.Dispose();
            terrainEditing?.Dispose();rocks?.Dispose();
            decorations?.Dispose();
            waterTroughs?.Dispose(); shelters?.Dispose(); habitatSurface?.Dispose();
            if(terrainCursor!=null)Destroy(terrainCursor.gameObject);
            if(terrainCursorMaterial!=null)Destroy(terrainCursorMaterial);
            management?.Dispose();
            parkManagement?.Dispose();
            overview?.Dispose();
            parkStatus?.Dispose();
            encyclopedia?.Dispose();
            notifications?.Dispose();
            overlays?.Dispose();
            buildingInspection?.Dispose();
            Deliveries?.Dispose();
            staffWorld?.Dispose();
            visitorPresentation?.Dispose();
            staffInspection?.Dispose();
            visitorWorld?.Dispose();
            creatureInspection?.Dispose();
            groundVegetation?.Dispose();
            trees?.Dispose();
            graves?.Dispose();
            scarecrows?.Dispose();
            creatureWorld?.Dispose();
            enclosurePresentation?.Dispose();
            ClearRoutePreviews();
            if (gridObject != null) Destroy(gridObject);
            if (preview != null) Destroy(preview);
            if (modelPreview != null) Destroy(modelPreview);
            if (palette != null && palette.Root != null) Destroy(palette.Root);
            if (entrancePreview != null) Destroy(entrancePreview);
            if (buildings != null) Destroy(buildings);
            if (gridMaterial != null) Destroy(gridMaterial);
            if (previewMaterial != null) Destroy(previewMaterial);
            if (buildingMaterial != null) Destroy(buildingMaterial);
            if (pathMaterial != null) Destroy(pathMaterial);
            if (fenceMaterial != null) Destroy(fenceMaterial);
            if (entranceMaterial != null) Destroy(entranceMaterial);
            AttractionVisuals.ReleaseSharedMaterials();
            if (ownsVisitorSettings && visitorSettings != null) Destroy(visitorSettings);
        }
    }
}
