using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Real research selection, purchasing, workplace progress and overflow without any scroll controls.</summary>
[InitializeOnLoad]
public static class ResearchGridNativeChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "ResearchGridResults.txt");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static void Check(bool yes, string why) { checks++; if (!yes) throw new Exception(why); }
    static ResearchGridNativeChecks()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("ResearchGrid.running", false)) return;
            SessionState.SetBool("ResearchGrid.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 240) throw new Exception("Research grid validation timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " imported research, no-scroll layout, pointer input, project purchasing, progress and overflow checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                (steps as IDisposable)?.Dispose(); steps = null;
                File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "ResearchGridValidation";
        checks = 0; if (File.Exists(Result)) File.Delete(Result); SessionState.SetBool("ResearchGrid.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static void Click(Button button)
    { Check(button.gameObject.activeInHierarchy && button.interactable, "The action is available: " + button.name); button.onClick.Invoke(); Canvas.ForceUpdateCanvases(); }
    private static void Select(TechnologyResearchPresentation ui, string id)
    {
        string category = ui.Catalog.CategoryFor(id).id;
        Click(ui.CategoryButtons.Single(button => button.name == "Research category " + category));
        Click(ui.ItemButtons.Single(pair => pair.Key.id == id).Value);
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Loc.SetLanguage(GameLanguage.ENGLISH);
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions { width = 50, depth = 50, seed = 891144, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; park.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0;
        var presentation = Field<ProgressionPresentation>(park, "management");
        var ui = Field<TechnologyResearchPresentation>(presentation, "researchUI"); ui.Open();
        var background = ui.Root.GetComponentsInChildren<RawImage>().Single(image => image.name == "Loading screen background pattern");
        Check(background.texture == LoadingScreenDefinition.Current.backgroundTexture && background.color.a == LoadingScreenDefinition.Current.backgroundTextureOpacity, "Research uses the loading screen's actual patterned background and opacity");
        var iconsCard = (RectTransform)ui.View.Content.Find("Research icons card");
        var detailsCard = (RectTransform)ui.View.Content.Find("Selected research details card");
        Check(Mathf.Abs(iconsCard.anchoredPosition.y) < .01f && Mathf.Abs(detailsCard.anchoredPosition.y) < .01f,
            "Both middle cards reach the top of the category area");
        Check(Mathf.Abs(iconsCard.anchoredPosition.y - iconsCard.rect.height - detailsCard.anchoredPosition.y + detailsCard.rect.height) < .01f, "The icon and description cards have precisely aligned bottom borders");
        Check(ui.SelectionTitleText.transform.IsChildOf(detailsCard) && ui.DescriptionText.transform.IsChildOf(detailsCard), "The selected subject title and paragraph both belong inside the description card");
        Check(!ui.Root.GetComponentsInChildren<Text>(true).Any(text => text.name == "Research category name"), "The selected category is not repeated above the icon grid");
        Check(detailsCard.Find("Research overview heading heading line") != null && detailsCard.Find("Research availability heading heading line") != null
            && detailsCard.Find("Research facts card") != null, "The description uses encyclopedia-style section headings, divider lines and a facts card");
        foreach (var button in ui.Root.GetComponentsInChildren<ArtDecoPatternButton>(true))
            Check(button.colors.highlightedColor == Color.white && button.colors.selectedColor == Color.white && button.colors.pressedColor == Color.white,
                "Shared report button text stays white on gold hover and selection: " + button.name);
        Check(ui.Root.GetComponentsInChildren<ScrollRect>(true).Length == 0 && ui.Root.GetComponentsInChildren<Scrollbar>(true).Length == 0, "Research contains no scrolling controls, including hidden ones");
        Check(ui.Catalog == Resources.Load<ResearchPresentationDefinition>("ResearchPresentation") && ui.Catalog.gridColumns == 3 && ui.Catalog.gridRows == 5
            && ui.View.ReferenceSize == new Vector2(1480, 1000), "Unity imports the intended landscape research layout and 3 x 5 grid");
        Check(!ui.StartButton.interactable && ui.Home == null, "Browsing without a research centre remains possible without buying research");
        var current = ui.CurrentProjectText.rectTransform;
        var nowHeading = (RectTransform)ui.Root.GetComponentsInChildren<Text>().Single(text => text.name == "Now researching heading").transform.parent;
        Check(current.anchoredPosition.x + current.rect.width * .5f == nowHeading.anchoredPosition.x + nowHeading.rect.width * .5f
            && ui.CurrentProjectText.alignment == TextAnchor.MiddleCenter, "No project is centered directly under Now researching");
        var progressHeading = Field<Text>(ui, "progressText");
        Check(progressHeading.text == Loc.Text("research.view.progress_heading") && !progressHeading.text.Contains("%")
            && progressHeading.fontSize == ui.Root.GetComponentsInChildren<Text>().Single(text => text.name == "Now researching heading").fontSize,
            "Progress uses the same section heading style without a percentage");
        Check(ui.Catalog.items.Length == park.Progression.Rules.technologies.Length && park.Progression.Rules.technologies.All(technology => ui.Catalog.Item(technology.id)?.icon != null), "Every technology retains its imported unique icon assignment");
        var seen = new HashSet<string>();
        foreach (string category in ui.CategoryIds.ToArray())
        {
            Click(ui.CategoryButtons.Single(button => button.name == "Research category " + category));
            Check(ui.ItemPageCount == 1 && !ui.NextItemsButton.gameObject.activeInHierarchy, "The current category fits without scrolling or paging: " + category);
            var buttons = ui.ItemButtons.Select(pair => pair.Value).ToArray();
            Click(ui.CategoryButtons.Single(button => button.name == "Research category " + category));
            Check(buttons.SequenceEqual(ui.ItemButtons.Select(pair => pair.Value)), "Clicking the same category does not collapse or recreate its catalogue");
            foreach (var item in ui.ItemButtons.ToArray())
            {
                float money = park.Economy.Balance; int projects = park.Progression.Projects.Count;
                Click(item.Value); seen.Add(item.Key.id);
                Check(ui.SelectedTechnologyId == item.Key.id && ui.DescriptionText.text == item.Key.Description
                    && ui.SelectionTitleText.text == item.Key.DisplayName, "The icon selects its own complete short description: " + item.Key.id);
                Check(park.Economy.Balance == money && park.Progression.Projects.Count == projects, "Selection never purchases a project");
                var rect = (RectTransform)item.Value.transform;
                Check(Mathf.Abs(rect.rect.width - rect.rect.height) < .01f, "Research icon tiles remain square");
                Check(item.Value is ArtDecoPatternButton && item.Value.GetComponentsInChildren<RawImage>().Single().texture == ui.View.Definition.actionHighlightPattern.texture,
                    "A selected research icon uses the same golden patterned background as the categories");
            }
        }
        Check(seen.SetEquals(park.Progression.Rules.technologies.Select(technology => technology.id)), "All existing technologies are reachable through fixed categories and icons");
        Select(ui, "balloon-ride"); yield return null;
        Capture("Research-Attractions-1280", ui, 1280, 720);
        Capture("Research-Attractions-800", ui, 800, 600);
        var hoverTile = ui.ItemButtons[0].Value;
        ExecuteEvents.Execute(hoverTile.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
        Check(hoverTile.GetComponentsInChildren<RawImage>().Single().texture == ui.View.Definition.actionHighlightPattern.texture, "Research icon hover uses the shared gold artwork");
        ExecuteEvents.Execute(hoverTile.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
        Check(hoverTile.GetComponentsInChildren<RawImage>().Single().texture == ui.View.Definition.actionPattern.texture, "Leaving an unselected research icon restores its blue artwork");
        PointerClick(ui.ItemButtons[0].Value);
        Check(ui.SelectedTechnologyId == ui.ItemButtons[0].Key.id, "A real UI raycast and mouse click selects the research icon");

        var network = park.Personnel.Buildings; var paths = Field<PathConstruction>(park, "paths");
        var catalogue = BuildingCatalogDefinition.Current.CreateRuntimeCatalog();
        ParkBuildingRecord Place(BuildingKind kind, int x)
        {
            var definition = catalogue.Single(item => item.kind == kind).Copy(); definition.width = definition.depth = 1; definition.entranceColumn = 0;
            var record = network.TryPlace(new BuildingFootprint(definition, new Vector2Int(x, 4), 0));
            Check(record != null, "The real workplace network accepts " + kind); return record;
        }
        var entrance = Place(BuildingKind.ParkEntrance, 4); var first = Place(BuildingKind.ResearchCentre, 20); var second = Place(BuildingKind.ResearchCentre, 24);
        for (int x = 4; x <= 24; x++) Check(paths.TryPlace(new Vector2Int(x, 3)), "The workplace receives public path access");
        network.Refresh(); ui.Open(first); Select(ui, "food-service");
        Check(!ui.StartButton.interactable && ui.Home == first, "An unstaffed selected centre cannot start a project");
        Check(park.Personnel.TryHire(first) && park.Personnel.TryHire(second), "Both actual research workplaces can hire a researcher");
        ui.Refresh(); var food = park.Progression.Technology("food-service"); float before = park.Economy.Balance;
        Check(Field<Text>(ui, "centreText").text == Loc.Format("ui.park.value.capacity", 1, 2)
            && Field<Text>(ui, "researchersText").text == Loc.Format("ui.park.value.capacity", first.HiredCount, first.Capacity),
            "The top bar separates selected centre and researcher counts into their own columns");
        Click(ui.StartButton);
        Check(park.Progression.ActiveProject(first)?.Definition == food && park.Economy.Balance == before - food.cost, "Start Research buys exactly the selected project once for the selected workplace");
        Check(!ui.StartButton.interactable, "The active project cannot be bought a second time");
        park.Progression.AdvanceResearch(first, food.workSeconds * .5f); ui.Refresh();
        Check(Mathf.Abs(ui.ProgressFill.fillAmount - .5f) < .001f && ui.CurrentProjectText.text == food.DisplayName, "The bottom strip follows the real current project's progress");
        Capture("Research-Active-1920", ui, 1920, 1080);
        Click(ui.NextCentreButton); Check(ui.Home == second && ui.CurrentProjectText.text == Loc.Text("research.view.none"), "Changing centres displays that centre's own current project");
        Select(ui, "visitor-rest"); Click(ui.StartButton);
        Check(park.Progression.ActiveProject(second)?.Definition.id == "visitor-rest" && park.Progression.ActiveProject(first)?.Definition == food, "Multiple centres retain independent research projects");
        Click(ui.PreviousCentreButton); park.Progression.AdvanceResearch(first, food.workSeconds); ui.Refresh();
        Check(park.Progression.Completed(food.id) && ui.ProgressFill.fillAmount == 0, "Completed research updates the bottom strip and technology state");
        Select(ui, "reinforced-fences"); Check(!ui.StartButton.interactable, "Unmet technology prerequisites still prevent purchasing");

        Select(ui, "food-service"); string original = food.description;
        string longReport = string.Join(" ", Enumerable.Range(1, 150).Select(index => "Research detail number " + index + "."));
        try
        {
            food.description = longReport; ui.Refresh(); var next = Field<Button>(ui, "nextDescription"); var previous = Field<Button>(ui, "previousDescription");
            Check(next.gameObject.activeInHierarchy && !previous.interactable, "An unusually long future description uses explicit pages");
            var pages = new List<string>();
            for (int i = 0; i < 100; i++)
            {
                pages.Add(ui.DescriptionText.text); Check(ui.DescriptionText.preferredHeight <= ui.DescriptionText.rectTransform.rect.height + 3, "Each text page fits its fixed description area");
                if (!next.interactable) break; Click(next);
            }
            Check(string.Join(" ", pages) == longReport && pages.Count > 1, "Description pages preserve every word without scroll fields");
            while (previous.interactable) Click(previous);
            Check(ui.DescriptionText.text == pages[0], "Description paging returns to the first page");
        }
        finally { food.description = original; ui.Refresh(); }

        int oldRows = ui.Catalog.gridRows;
        try
        {
            ui.Catalog.gridRows = 1; ui.Refresh(); SelectCategory(ui, "attractions"); var paged = new HashSet<string>();
            for (int i = 0; i < 100; i++)
            {
                foreach (var item in ui.ItemButtons) Check(paged.Add(item.Key.id), "Overflow icon pages do not repeat technologies");
                if (!ui.NextItemsButton.interactable) break; Click(ui.NextItemsButton);
            }
            Check(paged.SetEquals(park.Progression.Rules.technologies.Where(item => ui.Catalog.CategoryFor(item.id).id == "attractions").Select(item => item.id)), "Future catalogue overflow retains every project through page arrows");
        }
        finally { ui.Catalog.gridRows = oldRows; ui.Refresh(); }
        int oldCategories = ui.Catalog.categoriesPerPage;
        try
        {
            ui.Catalog.categoriesPerPage = 2; ui.Refresh(); var next = Field<Button>(ui, "nextCategories"); var collected = new HashSet<string>();
            for (int i = 0; i < 10; i++)
            {
                foreach (string id in ui.CategoryIds) Check(collected.Add(id), "Category pages have no duplicated entries");
                if (!next.interactable) break; Click(next);
            }
            Check(collected.SetEquals(park.Progression.Rules.technologies.Select(item => ui.Catalog.CategoryFor(item.id).id)), "Future category overflow remains accessible without scrolling");
        }
        finally { ui.Catalog.categoriesPerPage = oldCategories; ui.Refresh(); }
        Loc.SetLanguage(GameLanguage.GERMAN); ui.Refresh(); Check(!ui.SelectionTitleText.text.StartsWith("research."), "Localization fallback remains intact"); Loc.SetLanguage(GameLanguage.ENGLISH); ui.Refresh();
        Check(ui.Root.GetComponentsInChildren<ScrollRect>(true).Length == 0, "All research states remain free of scroll views");
        Click(ui.View.Exit); Check(!ui.IsOpen, "The shared Close button dismisses research");
        var management = Field<ParkManagementPresentation>(park, "parkManagement"); management.Open();
        Check(management.View.ReferenceSize == management.View.Definition.referenceSize && management.View.NavigationScroll != null, "Research geometry does not change the other database menus"); management.Close();
        var setup = NewGameSetup.Open(SceneTransition.GameplayCanvas, options => { });
        foreach (var button in setup.GetComponentsInChildren<ArtDecoPatternButton>(true))
            Check(button.colors.highlightedColor == Color.white && button.colors.selectedColor == Color.white, "Map-generation buttons also retain white text on gold: " + button.name);
        setup.Close();
    }
    private static void SelectCategory(TechnologyResearchPresentation ui, string category)
        => Click(ui.CategoryButtons.Single(button => button.name == "Research category " + category));
    private static void PointerClick(Button button)
    {
        Canvas.ForceUpdateCanvases(); var rect = (RectTransform)button.transform; var canvas = button.GetComponentInParent<Canvas>();
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
            position = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, rect.TransformPoint(rect.rect.center)) };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
        Check(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == button.gameObject, "The research icon is reachable by actual UI raycasting");
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }
    private static void Capture(string name, TechnologyResearchPresentation ui, int width, int height)
    {
        var begin = typeof(LiveGameBackdrop).GetMethod("BeginSnapshot", BindingFlags.NonPublic | BindingFlags.Static);
        var end = typeof(LiveGameBackdrop).GetMethod("EndSnapshot", BindingFlags.NonPublic | BindingFlags.Static);
        begin.Invoke(null, null); // The camera-only capture needs all UI on one canvas; production blur is unchanged.
        var canvas = ui.Root.GetComponentInParent<Canvas>(); var camera = Camera.main;
        var oldTarget = camera.targetTexture; var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera;
        float distance = canvas.planeDistance; var target = new RenderTexture(width, height, 24); target.Create();
        var active = RenderTexture.active; Texture2D image = null;
        try
        {
            camera.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases(); ui.View.RefreshLayout(); Canvas.ForceUpdateCanvases(); ui.Refresh();
            foreach (var layout in ui.Root.GetComponentsInChildren<UILayoutElement>()) layout.Refresh();
            Canvas.ForceUpdateCanvases(); var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            Check(Mathf.Abs(ui.View.Footer.anchoredPosition.x - ui.View.ReferenceSize.x * .5f) < 1, "The landscape footer stays centered alongside existing portrait-menu designer overrides");
            foreach (var text in ui.Root.GetComponentsInChildren<Text>()) if (text.enabled && !string.IsNullOrWhiteSpace(text.text))
            {
                Check(text.rectTransform.rect.height + 4 >= text.preferredHeight, "Research text fits at " + name + ": " + text.name + " (" + text.rectTransform.rect.height + "/" + text.preferredHeight + ")");
                Check(text.canvasRenderer.GetMesh() != null && text.canvasRenderer.GetMesh().vertexCount > 0, "Research lettering is actually rendered at " + name + ": " + text.name);
            }
            RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            string directory = Path.Combine(Directory.GetCurrentDirectory(), "LocalCache/ResearchGrid"); Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = active; camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera;
            canvas.planeDistance = distance; if (image != null) Object.Destroy(image); target.Release(); Object.Destroy(target); end.Invoke(null, null);
        }
    }
}
