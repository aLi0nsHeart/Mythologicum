using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Art Deco park setup. Preview and creation share the actual generation options.</summary>
    public sealed class NewGameSetup : MonoBehaviour
    {
        private static NewGameSetup active;
        private static MapGenerationOptions lastUsed;
        public static MapGenerationOptions Pending;
        public static bool IsOpen => active != null && active.gameObject.activeSelf;
        public MapGenerationOptions CurrentOptions => options.Clone();
        public MapGenerationMenuDefinition Definition { get; private set; }
        public RectTransform LayoutRoot { get; private set; }
        public InputField SeedField => seedInput;
        public Slider ReliefSlider => hills;
        public Slider FeatureSlider => hillWidth;
        public Slider ForestSlider => forest;
        public Button CreateButton => create;
        public Button CancelButton { get; private set; }
        public Button RandomSeedButton { get; private set; }
        public IReadOnlyList<Button> SizeButtons => sizeButtons;
        public IReadOnlyList<Button> StyleButtons => styleButtons;
        public IReadOnlyList<Button> PondButtons=>pondButtons;
        private readonly List<Button> pondButtons=new List<Button>();
        public RawImage PreviewImage => preview;
        public GridHeightField PreviewField => previewField;
        public int PreviewGenerationCount { get; private set; }
        private MapGenerationOptions options, previewOptions;
        private Action<MapGenerationOptions> start;
        private ArtDecoSettingsControls art;
        private RectTransform canvasRect;
        private RawImage background;
        private InputField seedInput;
        private Slider hills, hillWidth, forest;
        private Text hillsLabel, widthLabel, forestLabel, previewSummary, errorLabel;
        private RawImage preview;
        private Texture2D previewTexture;
        private GridHeightField previewField;
        private Color[] previewColors;
        private Button create;
        private readonly Button[] sizeButtons = new Button[3];
        private readonly List<Button> styleButtons = new List<Button>();
        private readonly Dictionary<string, Sprite> cropped = new Dictionary<string, Sprite>();
        private readonly List<GameObject> underlyingMenus = new List<GameObject>();
        private bool refreshing, previewDirty, submitted;
        private float previewAt;
        private static readonly int[] Sizes = { 32, 50, 72 };
        private static readonly string[] SizeNames = { "ui.new_park.size.small", "ui.new_park.size.standard", "ui.new_park.size.large" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() { active = null; Pending = null; lastUsed = null; }

        public static NewGameSetup Open(Canvas canvas, Action<MapGenerationOptions> start)
        {
            if (canvas == null) throw new ArgumentNullException(nameof(canvas));
            if (start == null) throw new ArgumentNullException(nameof(start));
            if (IsOpen) { active.transform.SetAsLastSibling(); return active; }
            Canvas.ForceUpdateCanvases();
            var root = ManagementWidgets.Modal(canvas, "New park setup");
            UIThemeElement.Mark(root, UIThemeRole.Ignore);
            active = root.AddComponent<NewGameSetup>();
            active.options = lastUsed?.Clone() ?? new MapGenerationOptions{cityPark=true}; active.start = start;
            active.Build(canvas); root.SetActive(true); root.transform.SetAsLastSibling();
            active.Refresh(); active.FlushPreview(); UIThemeApplicator.ApplyAll(canvas);
            Canvas.ForceUpdateCanvases(); active.RefreshLayout();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(active.CancelButton.gameObject);
            return active;
        }

        private void Build(Canvas canvas)
        {
            Definition = MapGenerationMenuDefinition.Current;
            art = new ArtDecoSettingsControls(Definition.controls != null ? Definition.controls : OptionsMenuDefinition.Current);
            canvasRect = (RectTransform)canvas.transform;
            GetComponent<Image>().color = Definition.backgroundColor;
            foreach (var menu in canvas.GetComponentsInChildren<MainMenuPresentation>()) HideMenu(menu.LayoutRoot);
            var bg = ManagementWidgets.Rect(transform, "Map setup patterned background", Vector2.zero, Vector2.zero);
            Stretch(bg); background = bg.gameObject.AddComponent<RawImage>(); background.raycastTarget = false;
            background.texture = Definition.backgroundTexture; background.color = Definition.backgroundTint;
            UIThemeElement.Mark(bg.gameObject, UIThemeRole.Ignore);
            LayoutRoot = ManagementWidgets.Rect(transform, "Art Deco map setup layout", Vector2.zero, Definition.referenceSize);
            LayoutRoot.anchorMin = LayoutRoot.anchorMax = LayoutRoot.pivot = new Vector2(.5f, .5f);
            Panel(LayoutRoot, "Map setup exhibition frame", Definition.frameRect, Definition.frameRadius, Definition.frameTrimThickness,
                Definition.panelPattern, new Rect(0, 0, 1, 1), Definition.frameTint);
            Picture("Map setup crest", Definition.crestRect, Definition.crest, Definition.crestCrop);
            Panel(LayoutRoot, "Title plaque", Definition.titleRect, Definition.paneRadius, Definition.trimThickness,
                Definition.buttonPattern, Definition.buttonCrop, Definition.buttonTint);
            Label(LayoutRoot, "New park title", Inset(Definition.titleRect, 20), Definition.titleFontSize,
                "ui.new_game_setup.create_a_new_park", TextAnchor.MiddleCenter);
            Picture("Left exhibition statue", Definition.leftStatueRect, Definition.leftStatue, Definition.statueCrop);
            Picture("Right exhibition statue", Definition.rightStatueRect, Definition.rightStatue, Definition.statueCrop);
            var settings = Panel(LayoutRoot, "Generation settings panel", Definition.settingsRect, Definition.paneRadius, Definition.trimThickness);
            Panel(LayoutRoot, "Map preview panel", Definition.previewPaneRect, Definition.paneRadius, Definition.trimThickness);
            Heading(settings, "Map size", Definition.sizeHeadingRect, "ui.new_game_setup.map_size");
            for (int i = 0; i < Sizes.Length; i++)
            {
                int size = Sizes[i];
                var pos = Definition.sizeButtonOrigin + Vector2.right * i * (Definition.sizeButtonSize.x + Definition.buttonGap);
                sizeButtons[i] = Button(settings, "Map size " + size, "", new Rect(pos, Definition.sizeButtonSize),
                    () => { options.width = options.depth = size; Refresh(); });
                var caption = sizeButtons[i].GetComponentInChildren<Text>();
                caption.fontSize = caption.resizeTextMaxSize = Definition.sizeButtonFontSize;
                caption.resizeTextMinSize = Mathf.Max(12, Definition.sizeButtonFontSize - 6);
            }
            Heading(settings, "Map seed", Definition.seedHeadingRect, "ui.new_game_setup.map_seed");
            var input = Panel(settings, "Map seed input", Definition.seedInputRect, Definition.buttonRadius, Definition.trimThickness);
            var hit = input.gameObject.AddComponent<Image>(); hit.color = Color.clear; UIThemeElement.Mark(input.gameObject, UIThemeRole.Ignore);
            seedInput = input.gameObject.AddComponent<InputField>(); seedInput.targetGraphic = hit;
            var entered = Label(input, "Entered seed", new Rect(18, 3, Definition.seedInputRect.width - 36, Definition.seedInputRect.height - 6), Definition.bodyFontSize);
            seedInput.textComponent = entered; seedInput.characterValidation = InputField.CharacterValidation.Integer;
            seedInput.characterLimit = 11; seedInput.lineType = InputField.LineType.SingleLine;
            seedInput.SetTextWithoutNotify(options.seed.ToString(CultureInfo.InvariantCulture));
            seedInput.onValueChanged.AddListener(value =>
            {
                if (refreshing) return;
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed)) options.seed = seed;
                Refresh();
            });
            RandomSeedButton = Button(settings, "Random seed", "ui.new_game_setup.random_seed", Definition.randomSeedRect, () =>
            {
                options.seed = Guid.NewGuid().GetHashCode(); seedInput.SetTextWithoutNotify(options.seed.ToString(CultureInfo.InvariantCulture)); Refresh();
            });
            Heading(settings, "Terrain style", Definition.styleHeadingRect, "ui.new_game_setup.terrain_style");
            var presets = Definition.terrainPresets ?? Array.Empty<MapTerrainPreset>();
            for (int i = 0; i < presets.Length; i++)
            {
                var preset = presets[i]; if (preset == null) continue;
                var pos = Definition.styleButtonOrigin + Vector2.right * i * (Definition.styleButtonSize.x + Definition.buttonGap);
                styleButtons.Add(Button(settings, preset.name, preset.titleId, new Rect(pos, Definition.styleButtonSize), () =>
                { options.relief = preset.relief; options.featureSize = preset.featureSize; Refresh(); }));
            }
            Panel(settings, "Advanced terrain panel", Definition.advancedRect, Definition.paneRadius, Definition.trimThickness * .65f);
            Heading(settings, "Advanced terrain", Definition.advancedHeadingRect, "ui.new_game_setup.advanced_terrain");
            hillsLabel = Label(settings, "Hill height", Definition.reliefLabelRect, Definition.bodyFontSize);
            widthLabel = Label(settings, "Hill width", Definition.widthLabelRect, Definition.bodyFontSize);
            forestLabel = Label(settings, "Forest density", Definition.forestLabelRect, Definition.bodyFontSize);
            hills = Slider(settings, "Hill height slider", Definition.reliefSliderRect, Definition.reliefRange.x, Definition.reliefRange.y, value => { options.relief = value; Refresh(); });
            hillWidth = Slider(settings, "Hill width slider", Definition.widthSliderRect, Definition.featureRange.x, Definition.featureRange.y, value => { options.featureSize = value; Refresh(); });
            forest = Slider(settings, "Forest density slider", Definition.forestSliderRect, 0, 1, value => { options.forestDensity = value; Refresh(); });
            Label(settings,"Natural pond label",Definition.pondLabelRect,Definition.bodyFontSize,"urban.setup.pond",TextAnchor.MiddleCenter);
            for(int i=0;i<3;i++)
            {
                var mode=(NaturalPondMode)i;
                var position=Definition.pondButtonOrigin+Vector2.right*i*(Definition.pondButtonSize.x+Definition.pondButtonGap);
                var button=Button(settings,"Natural pond "+mode,"urban.setup.pond."+mode,new Rect(position,Definition.pondButtonSize),()=>{options.ponds=mode;Refresh();});
                Loc.Set(button.GetComponentInChildren<Text>(),"urban.setup.pond."+mode);pondButtons.Add(button);
            }
            Panel(LayoutRoot, "Map preview title plaque", Definition.previewHeadingRect, Definition.paneRadius, Definition.trimThickness,
                Definition.buttonPattern, Definition.buttonCrop, Definition.buttonTint);
            Label(LayoutRoot, "Map preview heading", Inset(Definition.previewHeadingRect, 6), Definition.headingFontSize, "ui.new_game_setup.map_preview", TextAnchor.MiddleCenter);
            var frame = Panel(LayoutRoot, "Map preview frame", Definition.previewRect, 0, Definition.trimThickness);
            var picture = ManagementWidgets.Rect(frame, "Generated map preview", Vector2.one * Definition.trimThickness,
                Definition.previewRect.size - Vector2.one * Definition.trimThickness * 2);
            preview = picture.gameObject.AddComponent<RawImage>(); preview.raycastTarget = false;
            UIThemeElement.Mark(picture.gameObject, UIThemeRole.Ignore);
            previewSummary = Label(LayoutRoot, "Map preview summary", Definition.previewSummaryRect, Definition.previewFontSize, null, TextAnchor.MiddleCenter);
            errorLabel = Label(LayoutRoot, "Map setup error", Definition.errorRect, Definition.feedbackFontSize, null, TextAnchor.MiddleCenter);
            errorLabel.color = Definition.errorColor;
            CancelButton = Button(LayoutRoot, "Cancel", "ui.new_game_setup.cancel", Definition.cancelRect, Close);
            create = Button(LayoutRoot, "Create park", "ui.new_game_setup.create_park", Definition.createRect, CreatePark);
            Label(LayoutRoot, "Entrance placement hint", Definition.entranceHintRect, Definition.bodyFontSize,
                "ui.new_game_setup.place_the_park_entrance_anywhere_you_choose", TextAnchor.MiddleCenter);
            RefreshLayout();
        }
        private void Heading(Transform parent, string name, Rect rectangle, string key)
        {
            var root = ManagementWidgets.Rect(parent, name + " heading line", rectangle.position, rectangle.size);
            var layout = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter; layout.childControlWidth = true;
            layout.childControlHeight = layout.childForceExpandHeight = layout.childForceExpandWidth = false;
            Divider("Left divider");
            var caption = ManagementWidgets.Rect(root, name + " heading backing", Vector2.zero, rectangle.size);
            var fill = caption.gameObject.AddComponent<Image>(); fill.color = Color.clear; fill.raycastTarget = false;
            ExhibitionSurface.Fill(caption,"Heading blue plaque",ExhibitionSkinDefinition.Current,false,false).UseBluePlaque();
            UIThemeElement.Mark(caption.gameObject, UIThemeRole.Ignore);
            var captionLayout = caption.gameObject.AddComponent<HorizontalLayoutGroup>();
            int gap = Mathf.RoundToInt(Definition.headingLineGap);
            captionLayout.padding = new RectOffset(gap, gap, 0, 0);
            captionLayout.childControlWidth = captionLayout.childControlHeight = true;
            captionLayout.childForceExpandWidth = captionLayout.childForceExpandHeight = false;
            captionLayout.childAlignment = TextAnchor.MiddleCenter;
            var label = Label(caption, name + " heading", new Rect(Vector2.zero, rectangle.size), Definition.headingFontSize, key, TextAnchor.MiddleCenter);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            Divider("Right divider");
            void Divider(string side)
            {
                var line = Shape(root, side, new Rect(0, 0, 0, Definition.headingLineThickness), Definition.goldColor, 0);
                line.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            }
        }
        private Text Label(Transform parent, string name, Rect rectangle, int size, string key = null, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var text = art.Label(parent, name, rectangle, size); text.text = "";
            text.font = Definition.font != null ? Definition.font : (Definition.controls ?? OptionsMenuDefinition.Current).bodyFont;
            text.color = Definition.textColor; text.alignment = alignment; text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true; text.resizeTextMinSize = Mathf.Max(12, size - 6); text.resizeTextMaxSize = size;
            if (!string.IsNullOrEmpty(key)) Loc.Set(text, key);
            return text;
        }
        private Button Button(Transform parent, string name, string key, Rect rectangle, Action clicked)
        {
            var panel=ManagementWidgets.Rect(parent,name,rectangle.position,rectangle.size);
            panel.gameObject.AddComponent<Image>();
            var result=panel.gameObject.AddComponent<ArtDecoPatternButton>();
            var text=Label(panel,name+" caption",new Rect(8,3,rectangle.width-16,rectangle.height-6),Definition.buttonFontSize,key,TextAnchor.MiddleCenter);
            result.targetGraphic=text;result.navigation=new Navigation {mode=Navigation.Mode.Automatic};UIIcon.Attach(result,UIIconKind.None);
            result.onClick.AddListener(()=>{if(result.interactable&&!submitted)clicked?.Invoke();});result.UseExhibitionSkin();return result;
        }
        private void SetSelected(Button button, bool selected)
        {
            if (button is ArtDecoPatternButton patterned) patterned.SetChosen(selected);
        }
        private Slider Slider(Transform parent, string name, Rect rect, float minimum, float maximum, Action<float> changed)
        {
            var result = art.Slider(parent, name, rect, minimum, maximum, value => { if (!refreshing) changed(value); });
            return result;
        }
        private RectTransform Panel(Transform parent, string name, Rect rectangle, float radius, float stroke,
            Sprite pattern = null, Rect crop = default, Color? tint = null)
        {
            var surface=ExhibitionSurface.Create(parent,name,rectangle,ExhibitionSkinDefinition.Current,false,false,radius);
            if(name.Contains("plaque"))surface.UseBluePlaque();
            surface.Edge.outline=stroke;surface.Edge.enabled=stroke>0;
            return (RectTransform)surface.transform;
        }
        private LoadingScreenRoundedGraphic Shape(Transform parent, string name, Rect rect, Color tint, float radius, float outline = 0)
        {
            var graphic = ManagementWidgets.Rect(parent, name, rect.position, rect.size).gameObject.AddComponent<LoadingScreenRoundedGraphic>();
            graphic.color = tint; graphic.radius = radius; graphic.outline = outline; graphic.raycastTarget = false;
            UIThemeElement.Mark(graphic.gameObject, UIThemeRole.Ignore); return graphic;
        }
        private void Picture(string name, Rect rect, Sprite source, Rect normalized)
        {
            if (source == null) return;
            string key = source.GetInstanceID() + "|" + normalized;
            if (!cropped.TryGetValue(key, out var sprite))
            {
                var original = source.rect;
                var area = new Rect(original.x + original.width * normalized.x, original.y + original.height * normalized.y,
                    original.width * normalized.width, original.height * normalized.height);
                sprite = Sprite.Create(source.texture, area, new Vector2(.5f, .5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                sprite.name = source.name + " map setup crop"; sprite.hideFlags = HideFlags.HideAndDontSave; cropped.Add(key, sprite);
            }
            var image = ManagementWidgets.Rect(LayoutRoot, name, rect.position, rect.size).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false;
            UIThemeElement.Mark(image.gameObject, UIThemeRole.Ignore);
        }
        private static Rect Inset(Rect rect, float inset)
            => new Rect(rect.position + Vector2.one * inset, rect.size - Vector2.one * inset * 2);
        private static void Cover(RawImage image, Rect sprite, Rect normalized)
        {
            if (image.texture == null) return;
            if (sprite.width <= 0) sprite = new Rect(0, 0, image.texture.width, image.texture.height);
            if (normalized.width <= 0 || normalized.height <= 0) normalized = new Rect(0, 0, 1, 1);
            var area = new Rect((sprite.x + sprite.width * normalized.x) / image.texture.width,
                (sprite.y + sprite.height * normalized.y) / image.texture.height,
                sprite.width * normalized.width / image.texture.width, sprite.height * normalized.height / image.texture.height);
            float targetAspect = image.rectTransform.rect.width / Mathf.Max(1, image.rectTransform.rect.height);
            float sourceAspect = image.texture.width * area.width / (image.texture.height * area.height);
            float width = area.width * Mathf.Min(1, targetAspect / sourceAspect), height = area.height * Mathf.Min(1, sourceAspect / targetAspect);
            image.uvRect = new Rect(area.x + (area.width - width) * .5f, area.y + (area.height - height) * .5f, width, height);
        }
        private static void Stretch(RectTransform target)
        { target.anchorMin = Vector2.zero; target.anchorMax = Vector2.one; target.offsetMin = target.offsetMax = Vector2.zero; }
        private void HideMenu(RectTransform menu)
        { if (menu != null && menu.gameObject.activeSelf) { underlyingMenus.Add(menu.gameObject); menu.gameObject.SetActive(false); } }
        private void RestoreMenus()
        { foreach (var menu in underlyingMenus) if (menu != null) menu.SetActive(true); underlyingMenus.Clear(); }

        private void CreatePark()
        {
            if (submitted || !gameObject.activeInHierarchy) return;
            if (!int.TryParse(seedInput.text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
            { Loc.Set(errorLabel, "ui.new_park.seed_range"); create.interactable = false; return; }
            options.seed = seed;
            if (!options.Validate(out string error)) { errorLabel.text = error; create.interactable = false; return; }
            var selected = options.Clone(); lastUsed = selected.Clone(); submitted = true;
            var callback = start; Close(); callback(selected);
        }
        public void Close()
        { gameObject.SetActive(false); if (active == this) active = null; Destroy(gameObject); }
        private void OnEnable() => Loc.Changed += Refresh;
        private void OnDisable() { Loc.Changed -= Refresh; RestoreMenus(); }
        private void Update() { if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Close(); }
        private void Refresh()
        {
            if (refreshing || hills == null) return;
            refreshing = true;
            try
            {
                hills.SetValueWithoutNotify(options.relief); hillWidth.SetValueWithoutNotify(options.featureSize); forest.SetValueWithoutNotify(options.forestDensity);
                Loc.Set(hillsLabel, "ui.new_park.hill_height_value", options.relief);
                Loc.Set(widthLabel, "ui.new_park.hill_width_value", options.featureSize);
                Loc.Set(forestLabel, "ui.new_park.forest_density_value", options.forestDensity * 100);
                for(int i=0;i<pondButtons.Count;i++)SetSelected(pondButtons[i],(int)options.ponds==i);
                for (int i = 0; i < sizeButtons.Length; i++)
                {
                    SetSelected(sizeButtons[i], options.width == Sizes[i]);
                    Loc.Set(sizeButtons[i].GetComponentInChildren<Text>(), "ui.new_park.size_option", Loc.Text(SizeNames[i]), Sizes[i] * MapGenerationOptions.PreviewCellSize);
                }
                int button = 0;
                foreach (var preset in Definition.terrainPresets ?? Array.Empty<MapTerrainPreset>())
                {
                    if (preset == null) continue;
                    SetSelected(styleButtons[button++], Mathf.Abs(options.relief - preset.relief) < .01f && Mathf.Abs(options.featureSize - preset.featureSize) < .01f);
                }
                bool validSeed = int.TryParse(seedInput.text, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
                bool validOptions = options.Validate(out string error);
                create.interactable = validSeed && validOptions;
                if (!validSeed) Loc.Set(errorLabel, "ui.new_park.seed_example"); else errorLabel.text = validOptions ? "" : error;
                if (validSeed && validOptions && !SameOptions(options, previewOptions))
                { previewDirty = true; previewAt = Time.unscaledTime + Mathf.Max(0, Definition.previewDebounceSeconds); }
            }
            finally { refreshing = false; }
        }
        private static bool SameOptions(MapGenerationOptions a, MapGenerationOptions b)
            => a != null && b != null && a.seed == b.seed && a.width == b.width && a.depth == b.depth
                && a.relief == b.relief && a.featureSize == b.featureSize && a.forestDensity == b.forestDensity&&a.cityPark==b.cityPark&&a.ponds==b.ponds;
        public void FlushPreview()
        { if (previewDirty && create != null && create.interactable) RegeneratePreview(); }
        private void RegeneratePreview()
        {
            previewField = options.CreateHeightField();
            int pixels = Mathf.Clamp(Definition.previewPixels, 64, 512);
            if (previewTexture == null || previewTexture.width != pixels)
            {
                if (previewTexture != null) Destroy(previewTexture);
                previewTexture = new Texture2D(pixels, pixels, TextureFormat.RGBA32, false)
                { name = "New park terrain preview", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                preview.texture = previewTexture; previewColors = new Color[pixels * pixels];
            }
            for (int z = 0; z < pixels; z++) for (int x = 0; x < pixels; x++)
            {
                float u = (x + .5f) / pixels * options.width, v = (z + .5f) / pixels * options.depth;
                float h = previewField.Sample(u, v);
                float dx = previewField.Sample(u + .2f, v) - previewField.Sample(u - .2f, v);
                float dz = previewField.Sample(u, v + .2f) - previewField.Sample(u, v - .2f);
                float shade = Mathf.Clamp(.9f + (dz - dx) * .45f, .62f, 1.16f);
                var color = Color.Lerp(Definition.lowGroundColor, Definition.highGroundColor, Mathf.Clamp01(h / 20f));
                if (NatureGeneration.GroundIsSoil(Mathf.Floor(u) + .5f, Mathf.Floor(v) + .5f, options.seed)) color = Color.Lerp(color, Definition.soilColor, .55f);
                if(options.cityPark)
                {
                    var biome=UrbanLandscapeGeneration.Biome(u,v,options.seed);
                    if(biome==HabitatBiome.Dirt)color=Definition.soilColor;
                    else if(biome==HabitatBiome.Thicket)color=Definition.forestColor;
                    else if(biome==HabitatBiome.Stone)color=Definition.rockColor;
                    else if(biome==HabitatBiome.Sand)color=new Color(.65f,.6f,.37f);
                    if(h<UrbanParkDefinition.Current.naturalWaterLevel)color=new Color(.12f,.4f,.53f);
                }
                previewColors[z * pixels + x] = color * shade; previewColors[z * pixels + x].a = 1;
            }
            var terrainArt = Resources.Load<TerrainArtDefinition>("Terrain/TerrainArt");
            int band = terrainArt?.forest?.enabled == true ? terrainArt.forest.widthInCells : 0, forestSeed = terrainArt?.forest?.seed ?? 819;
            var nature = options.cityPark?UrbanLandscapeGeneration.Nature(new MapGenerationOptions{width=options.width,depth=options.depth,forestDensity=options.forestDensity,seed=options.seed^forestSeed,cityPark=true}):NatureGeneration.Plan(options.width, options.depth, band, options.forestDensity, options.seed ^ forestSeed);
            foreach (var cell in nature.Trees)if(!options.cityPark||previewField.Sample(cell.x+.5f,cell.y+.5f)>UrbanParkDefinition.Current.naturalWaterLevel)Dot(cell, Definition.forestColor, 1);
            foreach (var cell in nature.Rocks)if(!options.cityPark||previewField.Sample(cell.x+.5f,cell.y+.5f)>UrbanParkDefinition.Current.naturalWaterLevel)Dot(cell, Definition.rockColor, 0);
            void Dot(Vector2Int cell, Color color, int radius)
            {
                int cx = (int)((cell.x + .5f) / options.width * pixels), cz = (int)((cell.y + .5f) / options.depth * pixels);
                for (int z = Mathf.Max(0, cz - radius); z <= Mathf.Min(pixels - 1, cz + radius); z++)
                    for (int x = Mathf.Max(0, cx - radius); x <= Mathf.Min(pixels - 1, cx + radius); x++) previewColors[z * pixels + x] = color;
            }
            previewTexture.SetPixels(previewColors); previewTexture.Apply(false, false);
            Loc.Set(previewSummary, "ui.new_park.preview_summary", options.width * MapGenerationOptions.PreviewCellSize,
                options.depth * MapGenerationOptions.PreviewCellSize, options.seed);
            previewOptions = options.Clone(); previewDirty = false; PreviewGenerationCount++;
        }
        public void RefreshLayout()
        {
            if (LayoutRoot == null || canvasRect == null) return;
            var size = Vector2.Max(Vector2.one, Definition.referenceSize);
            LayoutRoot.sizeDelta = size; LayoutRoot.anchoredPosition = Definition.position;
            LayoutRoot.localScale = Vector3.one * Mathf.Max(.01f, Mathf.Min(canvasRect.rect.width / size.x, canvasRect.rect.height / size.y) * Definition.scale);
            Cover(background, Rect.zero, new Rect(0, 0, 1, 1));
        }
        private void LateUpdate()
        {
            RefreshLayout(); if (previewDirty && Time.unscaledTime >= previewAt) FlushPreview();
        }
        private void OnDestroy()
        {
            RestoreMenus(); art?.Dispose(); if (previewTexture != null) Destroy(previewTexture);
            foreach (var sprite in cropped.Values) if (sprite != null) Destroy(sprite);
            cropped.Clear(); if (active == this) active = null;
        }
    }
}
