using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    public enum ConstructionCategory { Buildings, Paths, Fences, Creatures, Enclosures, Terrain, Attractions, Decorations }

    /// <summary>A curved icon dock with compact construction flyouts.</summary>
    public sealed partial class ConstructionPalette
    {
        public GameObject Root { get; }
        public Text Status { get; }
        public bool IsOpen => hud != null ? expanded.HasValue : buildingMenu.activeSelf;
        public Func<float> DockHeight { get; set; }
        private readonly GameObject buildingMenu;
        private readonly Dictionary<ConstructionCategory, GameObject> groups = new Dictionary<ConstructionCategory, GameObject>();
        private readonly List<KeyValuePair<BuildingDefinition, Button>> buildingButtons = new List<KeyValuePair<BuildingDefinition, Button>>();
        private readonly Button pathsCategory, fencesCategory, pathChoice, fenceChoice, spikedFenceChoice, heavyFenceChoice, sanctifiedFenceChoice, deepFenceChoice, aviaryChoice, aquariumChoice, gateChoice;
        private readonly Button creaturesCategory;
        private readonly Button windowChoice, windowAttractionChoice, attractionsChoice, decorationsCategory;
        private readonly Button buttonTemplate;
        private readonly List<KeyValuePair<DecorationItemDefinition, Button>> decorationButtons = new List<KeyValuePair<DecorationItemDefinition, Button>>();
        private Action<DecorationItemDefinition> selectDecoration;
        private readonly Dictionary<Button, VegetationDefinition.TreeSpecies> speciesButtons = new();
        public void ConfigureTrees(VegetationDefinition vegetation, Action<VegetationDefinition.TreeSpecies> choose)
        {
            if (vegetation == null) return;
            foreach (var species in vegetation.species)
            {
                if (species.variants == null || species.variants.Length == 0) continue;
                var button = MakeButton(buttonTemplate, groups[ConstructionCategory.Enclosures].transform,
                    species.title, Vector2.zero, () => { Close(); choose(species); }, true, stableName: "Tree " + species.title);
                speciesButtons.Add(button, species);
            }
            hudButtons.Clear();
        }
        public void ConfigureDecorations(DecorationDefinition catalogue, Action<DecorationItemDefinition> choose)
        {
            hudButtons.Clear(); hudSignature = 0;
            selectDecoration = choose;
            foreach (var pair in decorationButtons)
            {
                pair.Value.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(pair.Value.gameObject);
            }
            decorationButtons.Clear();
            foreach (var definition in catalogue?.decorations ?? Array.Empty<DecorationItemDefinition>())
            {
                if (definition == null || string.IsNullOrEmpty(definition.id)) continue;
                var button = MakeButton(buttonTemplate, groups[definition.isFoodPlant || definition.aquariumOnly ? ConstructionCategory.Enclosures : ConstructionCategory.Decorations].transform,
                    definition.displayName, Vector2.zero,
                    () => { Close(); selectDecoration?.Invoke(definition); }, true, stableName: "Decoration " + definition.id);
                decorationButtons.Add(new KeyValuePair<DecorationItemDefinition, Button>(definition, button));
            }
            Refresh(hasEntrance);
        }
        private Action selectViewingWindow;
        private Button tunnelChoice;
        public void ConfigureAquariumTunnel(Action choose)
        {
            tunnelChoice=MakeButton(buttonTemplate,groups[ConstructionCategory.Paths].transform,"aquarium.tunnel.name",Vector2.zero,()=>{Close();choose();},true,stableName:"Underwater tunnel");
            hudButtons.Clear();hudSignature=0;Refresh(hasEntrance);
        }
        public void ConfigureWindowTool(Action choose) { selectViewingWindow = choose; Refresh(hasEntrance); }
        private readonly Button enclosuresCategory, treeChoice, gravestoneChoice, scarecrowChoice;
        private readonly Button troughChoice, caveChoice;
        private Action selectTrough, selectCave;
        private Button rockChoice;
        private Sprite rockIcon;
        public void ConfigureRockTool(Action choose, Sprite icon)
        {
            rockIcon=icon;
            rockChoice=MakeButton(buttonTemplate,groups[ConstructionCategory.Enclosures].transform,"scenery.rocks",Vector2.zero,()=>{Close();choose();},true);
            hudButtons.Clear();hudSignature=0;Refresh(hasEntrance);
        }
        private Action openCreatureHolding;
        public void ConfigureCreatureHolding(Action open) => openCreatureHolding = open;
        public void ConfigureHabitatTools(Action trough, Action cave)
        { selectTrough = trough; selectCave = cave; Refresh(hasEntrance); }
        private readonly List<KeyValuePair<CreatureDefinition,Button>> creatureButtons = new List<KeyValuePair<CreatureDefinition,Button>>();
        public Func<bool> EntranceAvailable {get;set;}
        private bool CanChooseEntrance=>EntranceAvailable?.Invoke()??!hasEntrance;
        private readonly Dictionary<Button, TerrainBrushMode> terrainButtons = new Dictionary<Button, TerrainBrushMode>();
        private ParkProgression progression;
        public void ConfigureProgression(ParkProgression value) { progression=value; Refresh(hasEntrance); }
        private readonly Action categoryOpened;
        private bool hasEntrance;
        private ConstructionCategory? expanded;
        private readonly GameplayAction[] categoryActions = { GameplayAction.Buildings, GameplayAction.Enclosures, GameplayAction.Terrain,
            GameplayAction.Paths, GameplayAction.Fences, GameplayAction.Attractions, GameplayAction.Decorations, GameplayAction.Demolish, GameplayAction.Creatures };
        private readonly string[] categoryNames = { "park.construction_palette.buildings", "park.construction_palette.enclosures", "park.construction_palette.terrain", "park.construction_palette.paths", "park.construction_palette.fences", "attraction.palette.attractions", "park.construction_palette.decorations", "park.construction_palette.demolish", "park.construction_palette.creatures" };

        public ConstructionPalette(Canvas canvas, Button template, BuildingDefinition[] definitions,
            Action<BuildingDefinition> selectBuilding, Action selectPath, Action<FenceKind> selectFence, Action selectGate, Action demolish, Action categoryOpened,
            CreatureDefinition[] creatures, Action<CreatureDefinition> selectCreature, Action selectTree, Action selectGravestone = null,Action<TerrainBrushMode> selectTerrain=null,Action openParkManagement=null,
            Action openEncyclopedia=null,Action openPause=null,Action selectScarecrow=null,bool externalDock=false)
        {
            this.categoryOpened = categoryOpened;
            buttonTemplate = template;
            Root = new GameObject("Construction Palette", typeof(RectTransform));
            Root.transform.SetParent(canvas.transform, false);
            var rootRect = (RectTransform)Root.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;
            if (!externalDock) {
            MakeDockButton(template, "park.construction_palette.building", new Vector2(56, 150), UIIconKind.Building, ToggleBuilding);
            MakeDockButton(template, "park.construction_palette.park_management", new Vector2(126, 146), UIIconKind.ParkManagement,
                () => { Close(); openParkManagement?.Invoke(); });
            MakeDockButton(template, "park.construction_palette.encyclopedia", new Vector2(196, 126), UIIconKind.Encyclopedia,
                () => { Close(); openEncyclopedia?.Invoke(); });
            // Mail occupies the fourth point of the same arc, at (266, 90).
            MakeDockButton(template, "park.construction_palette.pause", new Vector2(336, 44), UIIconKind.Pause,
                () => { Close(); openPause?.Invoke(); });
            }
            buildingMenu = new GameObject("Building tools", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            buildingMenu.transform.SetParent(Root.transform, false);
            var menuRect = (RectTransform)buildingMenu.transform;
            menuRect.anchorMin = menuRect.anchorMax = menuRect.pivot = Vector2.zero;
            menuRect.anchoredPosition = new Vector2(24,210);
            buildingMenu.GetComponent<Image>().color = new Color(.05f,.08f,.1f,.95f);
            MakeButton(template, buildingMenu.transform, "park.construction_palette.buildings_b", new Vector2(-420f,0f), () => Toggle(ConstructionCategory.Buildings),true,134);
            enclosuresCategory = MakeButton(template, buildingMenu.transform, "park.construction_palette.enclosures_h", new Vector2(-280f,0f), () => Toggle(ConstructionCategory.Enclosures),true,134);
            MakeButton(template,buildingMenu.transform,"park.construction_palette.terrain_t",new Vector2(-140f,0f),()=>Toggle(ConstructionCategory.Terrain),true,134);
            pathsCategory = MakeButton(template, buildingMenu.transform, "park.construction_palette.paths_p", Vector2.zero, () => Toggle(ConstructionCategory.Paths),true,134);
            fencesCategory = MakeButton(template, buildingMenu.transform, "park.construction_palette.fences_f", new Vector2(140f,0f), () => Toggle(ConstructionCategory.Fences),true,134);
            attractionsChoice = MakeButton(template, buildingMenu.transform, "attraction.palette.attractions", Vector2.zero,
                () => Toggle(ConstructionCategory.Attractions), true, 134, stableName: "Attractions");
            decorationsCategory = MakeButton(template, buildingMenu.transform, "park.construction_palette.decorations", Vector2.zero,
                () => Toggle(ConstructionCategory.Decorations), true, 134, stableName: "Decorations");
            MakeButton(template, buildingMenu.transform, "park.construction_palette.demolish_x", new Vector2(420f,0f), () => { Close(); demolish(); },true,134);
            creaturesCategory = MakeButton(template, buildingMenu.transform, "park.construction_palette.creatures_c", new Vector2(280f,0f), () => Toggle(ConstructionCategory.Creatures),true,134);
            buildingMenu.SetActive(false);
            foreach (ConstructionCategory category in Enum.GetValues(typeof(ConstructionCategory)))
            {
                var group = new GameObject(category + " Choices", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                group.transform.SetParent(Root.transform, false);
                var rect = (RectTransform)group.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
                rect.anchoredPosition = new Vector2(24, 342);
                group.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.1f, 0.95f);
                groups.Add(category, group);
                group.SetActive(false);
            }
            foreach(TerrainBrushMode mode in TerrainBrushRules.Available)
            {
                var selected=mode;
                var button = MakeButton(template,groups[ConstructionCategory.Terrain].transform,"enum.TerrainBrushMode."+mode,Vector2.zero,
                    ()=>{Close();selectTerrain?.Invoke(selected);},true);
                terrainButtons.Add(button, mode);
            }
            treeChoice = MakeButton(template, groups[ConstructionCategory.Enclosures].transform, "park.construction_palette.place_trees",Vector2.zero,
                () => { Close(); selectTree(); }, true);
            gravestoneChoice = MakeButton(template, groups[ConstructionCategory.Enclosures].transform, "park.construction_palette.place_gravestones",Vector2.zero,
                () => { Close(); selectGravestone?.Invoke(); }, true);
            scarecrowChoice = MakeButton(template, groups[ConstructionCategory.Enclosures].transform, "enclosure.scarecrow.place", Vector2.zero,
                () => { Close(); selectScarecrow?.Invoke(); }, true);
            troughChoice = MakeButton(template, groups[ConstructionCategory.Enclosures].transform, "habitat.trough.name", Vector2.zero,
                () => { Close(); selectTrough?.Invoke(); }, true);
            caveChoice = MakeButton(template, groups[ConstructionCategory.Enclosures].transform, "habitat.cave.name", Vector2.zero,
                () => { Close(); selectCave?.Invoke(); }, true);
            for (int i = 0; i < definitions.Length; i++)
            {
                BuildingDefinition definition = definitions[i];
                // The viewing building has one shared entry here and in Fences below.
                if (definition.kind == BuildingKind.ViewingWindow) continue;
                bool enrichment = definition.IsCreatureDispenser||definition.kind==BuildingKind.Loudspeaker;
                string stableName=string.Format(System.Globalization.CultureInfo.InvariantCulture,Loc.InternalName("park.construction_palette.x_tiles_cost"),
                    Loc.InternalName(definition.displayName),definition.width,definition.depth,definition.constructionCost);
                Button button = MakeButton(template, groups[enrichment ? ConstructionCategory.Enclosures : definition.IsAttraction ? ConstructionCategory.Attractions : ConstructionCategory.Buildings].transform,
                    Loc.Format("park.construction_palette.x_tiles_cost", definition.DisplayName, definition.width, definition.depth, definition.constructionCost),
                    Vector2.zero, () => { Close(); selectBuilding(definition); }, true,stableName:stableName);
                buildingButtons.Add(new KeyValuePair<BuildingDefinition, Button>(definition, button));
            }
            pathChoice = MakeButton(template, groups[ConstructionCategory.Paths].transform, "park.construction_palette.basic_path", Vector2.zero,
                () => { Close(); selectPath(); }, true);
            fenceChoice = MakeButton(template, groups[ConstructionCategory.Fences].transform, "park.construction_palette.wooden_fence", Vector2.zero,
                () => { Close(); selectFence(FenceKind.Wooden); }, true);
            spikedFenceChoice = MakeButton(template, groups[ConstructionCategory.Fences].transform, "park.construction_palette.spiked_fence", Vector2.zero,
                () => { Close(); selectFence(FenceKind.Spiked); }, true);
            heavyFenceChoice = MakeButton(template, groups[ConstructionCategory.Fences].transform, "park.construction_palette.reinforced_fence", Vector2.zero,
                () => { Close(); selectFence(FenceKind.Heavy); }, true);
            sanctifiedFenceChoice = MakeButton(template, groups[ConstructionCategory.Fences].transform, "park.construction_palette.sanctified_fence", Vector2.zero,
                () => { Close(); selectFence(FenceKind.Sanctified); }, true);
            deepFenceChoice = MakeButton(template, groups[ConstructionCategory.Fences].transform, "park.construction_palette.deep_fence", Vector2.zero,
                () => { Close(); selectFence(FenceKind.Deep); }, true);
            aviaryChoice = MakeButton(template, groups[ConstructionCategory.Fences].transform, "construction.aviary_fence", Vector2.zero,
                () => { Close(); selectFence(FenceKind.Aviary); }, true);
            aquariumChoice = MakeButton(template, groups[ConstructionCategory.Fences].transform, "construction.aquarium_wall", Vector2.zero,
                () => { Close(); selectFence(FenceKind.Aquarium); }, true);
            gateChoice = MakeButton(template, groups[ConstructionCategory.Fences].transform, "park.construction_palette.staff_gate", Vector2.zero,
                () => { Close(); selectGate(); }, true);
            windowChoice = MakeButton(template, groups[ConstructionCategory.Fences].transform, "attraction.window.name", Vector2.zero,
                () => { Close(); selectViewingWindow?.Invoke(); }, true);
            windowAttractionChoice = MakeButton(template, groups[ConstructionCategory.Attractions].transform, "attraction.window.name", Vector2.zero,
                () => { Close(); selectViewingWindow?.Invoke(); }, true, stableName:"Viewing window attraction");
            var placeable = new List<CreatureDefinition>();
            foreach (CreatureDefinition creature in creatures) if (creature.manuallyPlaceable) placeable.Add(creature);
            for (int i = 0; i < placeable.Count; i++)
            {
                CreatureDefinition creature = placeable[i];
                creatureButtons.Add(new KeyValuePair<CreatureDefinition,Button>(creature,MakeButton(template, groups[ConstructionCategory.Creatures].transform, creature.displayName,
                    Vector2.zero, () => { Close(); selectCreature(creature); }, true)));
            }
            var statusObject = new GameObject("Construction status", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            statusObject.transform.SetParent(Root.transform, false);
            Status = statusObject.GetComponent<Text>();
            Status.font = template.GetComponentInChildren<Text>().font;
            Status.fontSize = 21;
            Status.color = new Color(0.94f, 0.86f, 0.66f);
            Status.alignment = TextAnchor.MiddleCenter;
            Status.raycastTarget = false;
            Status.rectTransform.anchorMin = Status.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            Status.rectTransform.anchoredPosition = new Vector2(0f, 43f);
            Status.rectTransform.sizeDelta = new Vector2(1100f, 56f);
            Status.resizeTextForBestFit = true; Status.resizeTextMinSize = 14; Status.resizeTextMaxSize = Status.fontSize;
            Status.horizontalOverflow = HorizontalWrapMode.Wrap; Status.verticalOverflow = VerticalWrapMode.Truncate;
            UILayoutElement.Attach(rootRect).RefreshLayout = LayoutFlyouts;
            Refresh(false);
        }

        private void MakeDockButton(Button template, string title, Vector2 position, UIIconKind icon, Action clicked)
        {
            var button = MakeButton(template, Root.transform, title, position, clicked);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = new Vector2(64, 64);
            UIIcon.AttachStandalone(button, icon, title);
            UILayoutBinding binding = icon == UIIconKind.Building ? UILayoutBinding.BuildingIcon
                : icon == UIIconKind.ParkManagement ? UILayoutBinding.ManagementIcon
                : icon == UIIconKind.Encyclopedia ? UILayoutBinding.EncyclopediaIcon : UILayoutBinding.PauseIcon;
            UILayoutElement.Bind(rect, binding);
        }

        private void LayoutFlyouts()
        {
            if (hud != null) { LayoutHud(); return; }
            var canvasSize = ((RectTransform)Root.transform.parent).rect.size;
            var layout = UILayoutSettings.Current;
            LayoutGrid(buildingMenu, layout.categoryColumns, layout.categoryCellSize);
            float dockTop = DockHeight?.Invoke() ?? 0;
            ((RectTransform)buildingMenu.transform).anchoredPosition = new Vector2(layout.categoryPosition.x, Mathf.Max(layout.categoryPosition.y, dockTop));
            bool besideCategories = canvasSize.y < layout.compactThreshold;
            foreach (var group in groups.Values)
            {
                int columns = besideCategories ? layout.compactColumns : layout.choiceColumns;
                LayoutGrid(group, columns, layout.choiceCellSize);
                var rect = (RectTransform)group.transform;
                rect.anchoredPosition = besideCategories ? layout.compactPosition : layout.choicePosition;
                if (dockTop > 0) rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, Mathf.Max(rect.anchoredPosition.y, dockTop));
                if (!besideCategories)
                {
                    // The Editor's extra creature category can add a third row.
                    // Keep choices above the complete category grid at any row count.
                    float categoryTop = ((RectTransform)buildingMenu.transform).anchoredPosition.y + ((RectTransform)buildingMenu.transform).rect.height;
                    var position = rect.anchoredPosition;
                    position.y = Mathf.Max(position.y, categoryTop + layout.flyoutGap);
                    rect.anchoredPosition = position;
                }
                float availableWidth = Mathf.Max(100, canvasSize.x - rect.anchoredPosition.x - 20);
                float availableHeight = Mathf.Max(80, canvasSize.y - rect.anchoredPosition.y - 100);
                rect.localScale = Vector3.one * Mathf.Min(1f, availableWidth / rect.rect.width, availableHeight / rect.rect.height);
            }
        }

        private static void LayoutGrid(GameObject group, int maximumColumns, Vector2 cellSize)
        {
            float padding = UILayoutSettings.Current.flyoutPadding, gap = UILayoutSettings.Current.flyoutGap;
            var buttons = new List<Button>();
            foreach (Transform child in group.transform)
                if (child.gameObject.activeSelf && child.TryGetComponent<Button>(out var button)) buttons.Add(button);
            int columns = Mathf.Clamp(buttons.Count, 1, Mathf.Max(1,maximumColumns));
            int rows = Mathf.Max(1, Mathf.CeilToInt(buttons.Count / (float)columns));
            ((RectTransform)group.transform).sizeDelta = new Vector2(
                padding * 2 + columns * cellSize.x + (columns - 1) * gap,
                padding * 2 + rows * cellSize.y + (rows - 1) * gap);
            for (int i = 0; i < buttons.Count; i++)
            {
                var rect = (RectTransform)buttons[i].transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = new Vector2(padding + i % columns * (cellSize.x + gap),
                    -padding - i / columns * (cellSize.y + gap));
                rect.sizeDelta = cellSize;
            }
        }

        private static Button MakeButton(Button template, Transform parent, string title, Vector2 position,
            Action clicked, bool submenu = false, float width = 0f,string stableName=null)
        {
            Button button = UnityEngine.Object.Instantiate(template, parent);
            button.name = stableName??Loc.InternalName(title);
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => clicked());
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, submenu ? 0.5f : 0f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width > 0f ? width : submenu ? 290f : 165f, 52f);
            Text label = button.GetComponentInChildren<Text>();
            if(Loc.Has(title))Loc.Set(label,title);else label.text=Loc.Resolve(title);
            label.fontSize = submenu ? 18 : 19;
            label.rectTransform.sizeDelta = rect.sizeDelta;
            return button;
        }

        public void Toggle(ConstructionCategory category)
        {
            if (category == ConstructionCategory.Creatures && !DeveloperMode.Enabled)
            { Close(); openCreatureHolding?.Invoke(); return; }
            if (!hasEntrance && category != ConstructionCategory.Buildings && category != ConstructionCategory.Terrain) return;
            bool wasOpen = expanded == category;
            categoryOpened?.Invoke();
            CloseChoices();
            buildingMenu.SetActive(true);
            if (!wasOpen) { expanded = category; groups[category].SetActive(true); }
            if (hud != null) Refresh(hasEntrance);
        }

        public void ToggleBuilding()
        {
            if (hud != null) { Toggle(ConstructionCategory.Buildings); return; }
            bool wasOpen = IsOpen;
            categoryOpened?.Invoke();
            Close();
            if (!wasOpen) buildingMenu.SetActive(true);
        }

        public void Close()
        {
            CloseChoices();
            buildingMenu.SetActive(hud != null);
        }

        private void CloseChoices()
        {
            expanded = null;
            hudChoicePage = 0; hud?.ShowChoices(null);
            foreach (GameObject group in groups.Values) if (group != null) group.SetActive(false);
        }

        public void Refresh(bool entranceExists)
        {
            creaturesCategory.gameObject.SetActive(DeveloperMode.Enabled);
            if (!DeveloperMode.Enabled && expanded == ConstructionCategory.Creatures) CloseChoices();
            hasEntrance = entranceExists;
            if(highwalkChoice!=null)highwalkChoice.interactable=hasEntrance&&progression?.Completed("highwalks")==true;
            foreach(var path in pathTypeButtons){path.Value.interactable=hasEntrance&&(string.IsNullOrEmpty(path.Key.technology)||progression?.Completed(path.Key.technology)==true);}
            var categoryButtons = buildingMenu.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < categoryButtons.Length && i < categoryActions.Length; i++)
                categoryButtons[i].GetComponentInChildren<Text>().text = Loc.Format("park.construction_palette.format", Loc.Text(categoryNames[i]), GameInput.KeyCaption(categoryActions[i]));
            if (hud != null) creaturesCategory.GetComponentInChildren<Text>().text = Loc.Format("park.construction_palette.format", Loc.Text(categoryNames[8]), GameInput.KeyCaption(categoryActions[8]));
            pathsCategory.interactable = fencesCategory.interactable = pathChoice.interactable = fenceChoice.interactable
                = spikedFenceChoice.interactable = heavyFenceChoice.interactable = sanctifiedFenceChoice.interactable = deepFenceChoice.interactable = aviaryChoice.interactable = aquariumChoice.interactable = gateChoice.interactable = hasEntrance;
            creaturesCategory.interactable = hasEntrance;
            enclosuresCategory.interactable = treeChoice.interactable = gravestoneChoice.interactable = scarecrowChoice.interactable = hasEntrance;
            if(rockChoice!=null)rockChoice.interactable=hasEntrance;
            foreach (var button in speciesButtons.Keys) button.interactable = hasEntrance;
            troughChoice.interactable = hasEntrance && selectTrough != null;
            caveChoice.interactable = hasEntrance && selectCave != null;
            if(tunnelChoice!=null)
            {
                tunnelChoice.interactable=hasEntrance&&progression?.Completed("underwater-tunnels")==true;
                UIHoverTooltip.Attach(tunnelChoice,Loc.Text(tunnelChoice.interactable?"aquarium.tunnel.start":"aquarium.tunnel.research"));
            }
            troughChoice.GetComponentInChildren<Text>().text = Loc.Format("habitat.trough.place_cost", WaterTroughDefinition.Current.constructionCost);
            caveChoice.GetComponentInChildren<Text>().text = Loc.Format("habitat.cave.place_cost", ShelterDefinition.Current.caveConstructionCost);
            attractionsChoice.interactable = hasEntrance;
            decorationsCategory.interactable = hasEntrance && selectDecoration != null && decorationButtons.Count > 0;
            foreach (var pair in decorationButtons)
            {
                pair.Value.interactable = hasEntrance && selectDecoration != null;
                pair.Value.GetComponentInChildren<Text>().text = Loc.Format("decoration.palette.place_cost", pair.Key.DisplayName, pair.Key.constructionCost);
                UIHoverTooltip.Attach(pair.Value, !hasEntrance ? Loc.Text("park.construction_palette.place_the_park_entrance_first")
                    : Loc.Format("decoration.controls", pair.Key.DisplayName, GameInput.KeyCaption(GameplayAction.RotateBuilding), pair.Key.constructionCost));
            }
            bool windowUnlocked = progression?.Completed("viewing-window") ?? false;
            foreach (var button in new[] { windowChoice, windowAttractionChoice })
            {
                button.interactable = hasEntrance && windowUnlocked && selectViewingWindow != null;
                button.GetComponentInChildren<Text>().text = windowUnlocked
                    ? Loc.Format("attraction.window.place_cost", ViewingWindowDefinition.Current.constructionCost)
                    : Loc.Format("park.construction_palette.locked_research", Loc.Text("attraction.window.name"), Loc.Text("attraction.window.name"));
                UIHoverTooltip.Attach(button, !hasEntrance ? Loc.Text("park.construction_palette.place_the_park_entrance_first")
                    : !windowUnlocked ? Loc.Text("attraction.window.research_required") : Loc.Text("attraction.window.controls"));
            }
            Loc.Set(scarecrowChoice.GetComponentInChildren<Text>(), "enclosure.scarecrow.place_cost", ScarecrowDefinition.Current.constructionCost);
            spikedFenceChoice.interactable &= progression?.FenceUnlocked(FenceKind.Spiked) ?? true;
            heavyFenceChoice.interactable &= progression?.FenceUnlocked(FenceKind.Heavy) ?? true;
            sanctifiedFenceChoice.interactable &= progression?.FenceUnlocked(FenceKind.Sanctified) ?? true;
            deepFenceChoice.interactable &= progression?.FenceUnlocked(FenceKind.Deep) ?? true;
            aviaryChoice.interactable &= progression?.FenceUnlocked(FenceKind.Aviary) ?? true;
            aquariumChoice.interactable &= progression?.FenceUnlocked(FenceKind.Aquarium) ?? true;
            SetFenceLabel(spikedFenceChoice,"park.construction_palette.spiked_fence",FenceKind.Spiked);
            SetFenceLabel(heavyFenceChoice,"park.construction_palette.reinforced_fence",FenceKind.Heavy);
            SetFenceLabel(sanctifiedFenceChoice,"park.construction_palette.sanctified_fence",FenceKind.Sanctified);
            SetFenceLabel(deepFenceChoice,"park.construction_palette.deep_fence",FenceKind.Deep);
            SetFenceLabel(aviaryChoice,"construction.aviary_fence",FenceKind.Aviary);
            SetFenceLabel(aquariumChoice,"construction.aquarium_wall",FenceKind.Aquarium);
            foreach (var pair in creatureButtons)
            {
                pair.Value.interactable = hasEntrance && DeveloperMode.Enabled;
                UIHoverTooltip.Attach(pair.Value, !hasEntrance ? Loc.Text("park.construction_palette.place_the_park_entrance_first")
                    : pair.Key.DisplayName);
                pair.Value.GetComponentInChildren<Text>().text = Loc.Format("park.construction_palette.unlimited_specimens", pair.Key.DisplayName, pair.Key.rating);
            }
            foreach (var pair in buildingButtons)
            {
                bool unlocked=progression?.BuildingUnlocked(pair.Key.kind)??true;
                pair.Value.interactable = unlocked && (pair.Key.kind == BuildingKind.ParkEntrance ? CanChooseEntrance : hasEntrance);
                pair.Value.GetComponentInChildren<Text>().text=unlocked?Loc.Format("park.construction_palette.x_tiles_cost", pair.Key.DisplayName, pair.Key.width, pair.Key.depth, pair.Key.constructionCost)
                    :Loc.Format("park.construction_palette.locked_research", pair.Key.DisplayName, progression.BuildingResearch(pair.Key.kind));
                UIHoverTooltip.Attach(pair.Value, !unlocked ? Loc.Format("park.construction_palette.research_required", progression.BuildingResearch(pair.Key.kind))
                    : pair.Key.kind == BuildingKind.ParkEntrance && !CanChooseEntrance ? Loc.Text("urban.entrance.limit")
                    : !hasEntrance && pair.Key.kind != BuildingKind.ParkEntrance ? Loc.Text("park.construction_palette.place_the_park_entrance_first") : pair.Key.DisplayName);
            }
            foreach (var button in new[] { pathsCategory, fencesCategory, creaturesCategory, enclosuresCategory, attractionsChoice, decorationsCategory, pathChoice, fenceChoice, gateChoice, treeChoice, gravestoneChoice, scarecrowChoice })
                UIHoverTooltip.Attach(button, !hasEntrance ? Loc.Text("park.construction_palette.place_the_park_entrance_first") : button.GetComponentInChildren<Text>().text);
            if (hud != null) RefreshHudTiles();
            LayoutFlyouts();
        }
        private void SetFenceLabel(Button button,string title,FenceKind kind)
        {
            bool unlocked=progression?.FenceUnlocked(kind)??true;
            button.GetComponentInChildren<Text>().text=Loc.Format("park.construction_palette.format_3", Loc.Resolve(title), (unlocked?"":Loc.Text("park.construction_palette.research_required_3")));
            UIHoverTooltip.Attach(button, !hasEntrance ? Loc.Text("park.construction_palette.place_the_park_entrance_first") : !unlocked ? Loc.Format("park.construction_palette.technology_research_required", Loc.Resolve(title)) : Loc.Resolve(title));
        }
    }
}
