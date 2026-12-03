using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Database rendering, report continuity, real pricing, research and inbox actions. Disposable Unity project only.</summary>
[InitializeOnLoad]
public static class DatabaseScreenNativeChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string Running = "DatabaseScreenNativeChecks.running";
    private static IEnumerator steps;
    private static BuildModeController park;
    private static int checks;
    private static double began;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "DatabaseScreenNativeChecksResults.txt");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);
    private static void Check(bool yes, string message) { if (!yes) throw new Exception(message); checks++; Debug.Log("DATABASE PASS: " + message); }
    private static void Click(Button button)
    { Check(button != null && button.gameObject.activeInHierarchy && button.interactable, "the real action is available: " + button?.name); button.onClick.Invoke(); Canvas.ForceUpdateCanvases(); }
    private static void Capture(string name, DatabaseScreen screen, int width = 1920, int height = 1080)
    {
        Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "SteampunkUIValidation"));
        typeof(SteampunkUIIntegrationValidation).GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { name, screen.gameObject, width, height });
        var title = screen.Window.GetComponentsInChildren<Text>().Single(t => t.transform.parent == screen.Window);
        var titleMesh = title.canvasRenderer.GetMesh();
        Check(titleMesh != null && titleMesh.vertexCount > 0, "database heading has rendered glyphs");
        var vertices = titleMesh.vertices;
        float left = vertices.Min(v => screen.Window.InverseTransformPoint(title.transform.TransformPoint(v)).x);
        float right = vertices.Max(v => screen.Window.InverseTransformPoint(title.transform.TransformPoint(v)).x);
        float low = vertices.Min(v => screen.Window.InverseTransformPoint(title.transform.TransformPoint(v)).y);
        float high = vertices.Max(v => screen.Window.InverseTransformPoint(title.transform.TransformPoint(v)).y);
        // Window has a centred pivot; the header's artwork spans reference Y=12..112.
        Check(Mathf.Abs((left + right) * .5f) < 3, "visible heading is horizontally centred");
        // Glyph quads include the font atlas's invisible bearings; review optical centring
        // in the exported image, and check here that the lettering stays inside the header.
        Check(low >= screen.Window.rect.yMax - 112 && high <= screen.Window.rect.yMax - 12,
            $"heading fits its patterned header without clipping (glyph bounds {low:0.##}..{high:0.##})");
        foreach (var button in screen.GetComponentsInChildren<Button>())
        {
            var label = button.GetComponentInChildren<Text>(true);
            if (label == null || !label.isActiveAndEnabled || label.canvasRenderer.cull || string.IsNullOrWhiteSpace(label.text)) continue;
            Check(label.canvasRenderer.GetMesh().vertexCount > 0, "the rendered action has visible lettering: " + button.name);
        }
    }
    private static void Shape(DatabaseScreen screen)
    {
        Check(screen.Definition == Resources.Load<DatabaseScreenDefinition>("ArtDecoDatabase") && screen.Definition.font.name == "BebasNeue"
            && screen.Definition.frame != null && screen.Definition.banner != null && screen.Definition.leftBird != null && screen.Definition.rightBird != null,
            "Unity imports the shared database artwork, banner and BebasNeue");
        Check(screen.Navigation.rect.width > 0 && screen.Content.rect.width > 0, "Unity imports the database navigation and content rectangles");
        Check(!screen.GetComponentsInChildren<Button>(true).Any(b => b.name == "Previous database page" || b.name == "Next database page"), "database footer has no paging buttons");
        Check(screen.Window.Find("Database footer gold bar").localScale.y == -1, "footer artwork has its rounded edge at the bottom");
        var footer = (RectTransform)screen.Window.Find("Database footer gold bar");
        float footerTop = -footer.anchoredPosition.y - footer.rect.height * .5f;
        foreach (string name in new[] { "Left database bird", "Right database bird" })
        {
            var bird = screen.Window.Find(name).GetComponent<Image>();
            var rect = bird.rectTransform;
            Check(Mathf.Abs(rect.rect.width / rect.rect.height - bird.sprite.rect.width / bird.sprite.rect.height) < .001f,
                "side ornament has no aspect-ratio padding: " + name);
            Check(Mathf.Abs(-rect.anchoredPosition.y + rect.rect.height - footerTop) <= 2,
                "side ornament meets the footer without a hole: " + name);
        }
        Check(!screen.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Scroll gold outline"), "catalogue has no hand-drawn legacy scrollbar");
        Check(Mathf.Abs(((RectTransform)screen.Exit.transform).anchoredPosition.x + 170 - screen.Definition.referenceSize.x * .5f) < .01f, "Exit is centered in the footer");
        Check(screen.Exit.GetComponent<Image>().sprite.texture == OptionsMenuDefinition.Current.tabMiddle.texture, "Exit uses the Reset defaults button artwork");
        foreach (var text in screen.GetComponentsInChildren<Text>(true)) Check(text.font == screen.Definition.font, "database text uses its configured font: " + text.name);
    }
    static DatabaseScreenNativeChecks()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); checks = 0; began = EditorApplication.timeSinceStartup; steps = Run();
        };
        EditorApplication.update += Tick;
    }
    public static void Start()
    {
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "DatabaseScreenValidation";
        if (File.Exists(Result)) File.Delete(Result); SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 300) throw new Exception("Database validation failed to prepare or timed out.");
            if (steps.MoveNext()) return;
            steps = null; DeveloperMode.SetEnabled(false); File.WriteAllText(Result, "PASS: " + checks + " shared database, typography, research icons, pricing, biography, scrolling, full-screen blur and unread inbox checks."); EditorApplication.Exit(0);
        }
        catch (Exception error)
        { steps = null; Debug.LogException(error); File.WriteAllText(Result, "FAIL after " + checks + " checks: " + error); EditorApplication.Exit(1); }
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions { width = 50, depth = 50, seed = 891144, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; park.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0;
        Check(ParkSaveStore.SavePath.Contains("DatabaseScreenValidation"), "database checks use an isolated save identity");
        var management = Field<ParkManagementPresentation>(park, "parkManagement"); management.Open(); Shape(management.View);
        var tabs = Field<Button[]>(management, "tabs");
        Check(tabs.Length == 4 && !management.View.GetComponentsInChildren<Button>(true).Any(b => b.name == "Research" || b.name == "Expeditions" || b.name == "Map overlays"),
            "management keeps its four reports and removes the redundant research, expedition and overlay shortcuts");
        yield return null;
        // Batch-mode Editor callbacks have no Game view; explicitly initialize the real renderer.
        var warmup = new RenderTexture(64, 64, 24); warmup.Create();
        var initialTarget = Camera.main.targetTexture;
        UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(Camera.main, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = warmup });
        Camera.main.targetTexture = initialTarget; warmup.Release(); Object.Destroy(warmup);
        var blur = management.View.GetComponent<ModalGameBackdrop>();
        Call(blur, "LateUpdate");
        // Editor update callbacks can precede the first rendered frame after a scene switch.
        for (int wait = 0; wait < 100 && (blur.Backdrop == null || !blur.Backdrop.HasCapture); wait++)
        { yield return null; blur.GetType().GetField("nextCapture", Hidden).SetValue(blur, 0f); Call(blur, "LateUpdate"); }
        Check(blur.Backdrop != null && blur.Backdrop.HasCapture, "the database has a GPU background capture; component=" + blur.isActiveAndEnabled
            + "; backdrop=" + (blur.Backdrop != null) + "; camera=" + Camera.main + "; graphics=" + SystemInfo.graphicsDeviceType
            + "; pipeline=" + UnityEngine.Rendering.RenderPipelineManager.currentPipeline
            + "; visibility=" + Field<CanvasGroup>(blur, "panelVisibility") + "; canvas=" + blur.GetComponentInParent<Canvas>()
            + "; active=" + string.Join(",", Object.FindObjectsByType<ModalGameBackdrop>(FindObjectsSortMode.None).Select(x => x.name)));
        var markerRoot = new GameObject("Capture-only HUD marker", typeof(RectTransform), typeof(Image));
        var markerRect = (RectTransform)markerRoot.transform; markerRect.SetParent(SceneTransition.GameplayCanvas.transform, false);
        markerRect.anchorMin = markerRect.anchorMax = markerRect.pivot = new Vector2(0, 1); markerRect.anchoredPosition = Vector2.zero; markerRect.sizeDelta = new Vector2(80, 80);
        var hudMarker = markerRoot.GetComponent<Image>();
        hudMarker.color = Color.red; UIThemeElement.Mark(hudMarker.gameObject, UIThemeRole.Ignore);
        hudMarker.transform.SetAsLastSibling();
        var foregroundRoot = new GameObject("Excluded foreground marker", typeof(RectTransform), typeof(Image));
        var foregroundRect = (RectTransform)foregroundRoot.transform; foregroundRect.SetParent(management.View.transform, false);
        foregroundRect.anchorMin = foregroundRect.anchorMax = foregroundRect.pivot = new Vector2(.5f, .5f);
        foregroundRect.anchoredPosition = Vector2.zero; foregroundRect.sizeDelta = new Vector2(100, 100);
        foregroundRoot.GetComponent<Image>().color = Color.blue; UIThemeElement.Mark(foregroundRoot, UIThemeRole.Ignore);
        blur.GetType().GetField("nextCapture", Hidden).SetValue(blur, 0f);
        var cameraTarget = Camera.main.targetTexture; var mode = SceneTransition.GameplayCanvas.renderMode;
        Call(blur, "LateUpdate");
        var capture = blur.Backdrop.CapturedTexture;
        var active = RenderTexture.active; RenderTexture.active = capture;
        var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false); pixel.ReadPixels(new Rect(10, capture.height - 10, 1, 1), 0, 0); pixel.Apply();
        Color sampled = pixel.GetPixel(0, 0);
        pixel.ReadPixels(new Rect(capture.width / 2, capture.height / 2, 1, 1), 0, 0); pixel.Apply();
        Color foregroundSample = pixel.GetPixel(0, 0); Object.Destroy(pixel); RenderTexture.active = active;
        Check(sampled.r > .9f && sampled.g < .1f && sampled.b < .1f, "the blur capture includes screen-space HUD pixels");
        Check(!(foregroundSample.b > .9f && foregroundSample.r < .1f && foregroundSample.g < .1f), "the foreground panel is excluded from its own blur capture");
        Check(Camera.main.targetTexture == cameraTarget && SceneTransition.GameplayCanvas.renderMode == mode && management.View.GetComponent<CanvasGroup>().alpha == 1,
            "capturing restores the camera, canvas and foreground panel");
        var texture = blur.Backdrop.CapturedTexture; blur.GetType().GetField("nextCapture", Hidden).SetValue(blur, 0f); Call(blur, "LateUpdate");
        Check(blur.Backdrop.CapturedTexture == texture, "live blur reuses its GPU texture");
        Object.Destroy(foregroundRoot); Object.Destroy(hudMarker.gameObject); yield return null;
        blur.GetType().GetField("nextCapture", Hidden).SetValue(blur, 0f); Call(blur, "LateUpdate");
        Capture("Database-Management", management.View); Capture("Database-Management-1280", management.View, 1280, 720);
        Click(tabs[1]); yield return null; Capture("Database-Finances", management.View);
        management.Close();
        Check(!blur.Backdrop.HasCapture, "closing the modal releases its GPU capture");

        var encyclopedia = Field<EncyclopediaPresentation>(park, "encyclopedia"); var species = Resources.Load<CreatureDefinition>("Creatures/Chupacabra");
        float knowledge = park.Personnel.Research.Progress(species);
        Check(encyclopedia.OpenSpecies(species), "the existing creature link opens its exact species biography"); Shape(encyclopedia.View);
        Check(park.Personnel.Research.Progress(species) == knowledge, "browsing a biography does not grant knowledge");
        var article = Field<Text>(encyclopedia, "article");
        Check(article.text == park.Personnel.Research.Description(species), "the biography uses the actual research-gated description");
        yield return null; Capture("Database-Encyclopedia", encyclopedia.View);
        string longReport = string.Join("\n", Enumerable.Range(0, 160).Select(i => "Database marker " + i.ToString("D3") + " report continuity."));
        encyclopedia.View.SetReport(article, longReport, true);
        var articleScroll = article.GetComponentInParent<ScrollRect>();
        Check(articleScroll.vertical && articleScroll.verticalScrollbar.gameObject.activeSelf, "long articles show a right-hand scrollbar");
        var navigationRail = encyclopedia.View.NavigationScroll.verticalScrollbar.GetComponent<Image>();
        var articleRail = articleScroll.verticalScrollbar.GetComponent<Image>();
        var navigationThumb = encyclopedia.View.NavigationScroll.verticalScrollbar.targetGraphic as Image;
        var articleThumb = articleScroll.verticalScrollbar.targetGraphic as Image;
        Check(navigationRail.sprite.texture == articleRail.sprite.texture && navigationRail.type == articleRail.type
            && navigationThumb.sprite.texture == articleThumb.sprite.texture && navigationThumb.type == articleThumb.type,
            "catalogue and article scrollbars use exactly the same rail and thumb artwork");
        Check(encyclopedia.View.NavigationScroll.verticalScrollbar.GetComponentsInChildren<Button>().Length == 2,
            "category scrollbar has matching working arrow controls");
        foreach (int i in Enumerable.Range(0, 160)) Check(article.text.Contains("Database marker " + i.ToString("D3")), "scrolling preserves marker " + i);
        Canvas.ForceUpdateCanvases(); articleScroll.verticalNormalizedPosition = .35f;
        float offset = article.rectTransform.anchoredPosition.y;
        encyclopedia.View.SetReport(article, longReport);
        Check(Mathf.Abs(offset - article.rectTransform.anchoredPosition.y) < .1f && offset > 0, "live report refresh preserves the reading position");
        encyclopedia.View.SetReport(article, "Short article.", true);
        Check(!articleScroll.vertical && !articleScroll.verticalScrollbar.gameObject.activeSelf && article.rectTransform.anchoredPosition.y == 0, "short articles hide their scrollbar and return to the top");
        encyclopedia.View.SetReport(article, longReport, true);
        yield return null; Capture("Database-Long-Article", encyclopedia.View);
        encyclopedia.Close();

        var progressionUI = Field<ProgressionPresentation>(park, "management"); var research = Field<TechnologyResearchPresentation>(progressionUI, "researchUI"); research.Open(); Shape(research.View);
        var projects = park.Progression.Rules.technologies;
        var icons = projects.Select(t => research.Catalog.Item(t.id)?.icon).ToArray();
        Check(icons.All(icon => icon != null) && icons.Distinct().Count() == projects.Length, "every researchable technology has its own imported, unique icon");
        Check(icons.All(icon => AssetDatabase.GetAssetPath(icon).Contains("PictoIcon_512")), "technology icons use the integrated PictoIcon artwork");
        Check(research.Home == null && !research.StartButton.interactable, "the database retains the missing-research-centre requirement");
        yield return null; Capture("Database-Research", research.View); research.Close();

        var notices = Field<NotificationPresentation>(park, "notifications");
        park.Progression.Inbox.Post("database-letter", ParkNoticeKind.FenceOpened, "Opened fence", longReport, new Vector2Int(12, 12));
        notices.Toggle(); Shape(notices.View); Check(park.ManagementOpen, "letters block construction shortcuts like the other database windows");
        Check(notices.View.Navigation.GetComponentInChildren<Text>().text == Loc.Text("ui.letters.unread")
            && !notices.View.Navigation.GetComponentsInChildren<Button>().Any(b => b.name.Contains("Filter")), "letters have one fixed Unread category");
        var letter = notices.View.Navigation.GetComponentsInChildren<Button>().Single(b => b.name.StartsWith("Letter ", StringComparison.Ordinal)); Click(letter);
        var letterBody = Field<Text>(notices, "article");
        Check(park.Progression.Inbox.UnreadCount == 0 && park.Progression.Inbox.Entries.Count == 0 && notices.IsOpen && letterBody.text == longReport,
            "reading deletes the inbox entry while retaining its current article");
        Check(letterBody.GetComponentInParent<ScrollRect>().vertical, "a long letter scrolls rather than using pages");
        yield return null; Capture("Database-Letters", notices.View); Capture("Database-Letters-1280", notices.View, 1280, 720);
        Check(!Field<Button>(notices, "markAll").interactable, "Mark all read is disabled when no unread letters remain");
        var restoredInbox = new NotificationInbox(); restoredInbox.Restore(0, new[] {
            new ParkNotice { id = 4, title = "Read legacy mail", read = true }, new ParkNotice { id = 2, title = "Unread legacy mail" } });
        Check(restoredInbox.Entries.Count == 1 && restoredInbox.Entries[0].id == 2, "legacy read mail is discarded when restoring");
        restoredInbox.Post("new", ParkNoticeKind.ResearchFinished, "New", "Body");
        Check(restoredInbox.Entries.Last().id == 5, "legacy deletion preserves the saved ID high-water mark");
        restoredInbox.MarkAllRead(); var reloaded = new NotificationInbox(); reloaded.Restore(0, restoredInbox.Entries);
        Check(reloaded.Entries.Count == 0, "cleared letters remain deleted after restoring");
        notices.Close();

        foreach (string name in new[] { "Enrichment trees", "Natural rocks" })
        { var group = GameObject.Find(name); if (group != null) foreach (var target in group.GetComponentsInChildren<DemolitionTarget>()) target.Demolish(); }
        var buildings = Field<BuildingConstruction>(park, "buildingConstruction"); var paths = Field<PathConstruction>(park, "paths");
        ParkBuildingRecord Place(BuildingKind kind, int x)
        {
            var definition = Field<BuildingDefinition[]>(park, "buildingCatalog").Single(d => d.kind == kind).Copy();
            definition.width = definition.depth = 1; definition.entranceColumn = 0; definition.visualPrefab = null; definition.useVisualCatalogFallback = false;
            Check(buildings.TryPlace(new BuildingFootprint(definition, new Vector2Int(x, 4), 0)), "a real building provides " + kind); return buildings.Network.Records.Last();
        }
        var entrance = Place(BuildingKind.ParkEntrance, 4); var lab = Place(BuildingKind.ResearchCentre, 20);
        for (int x = 4; x <= 20; x++) Check(paths.TryPlace(new Vector2Int(x, 3)), "public access is placed"); buildings.Network.Refresh();
        for (int x = 5; x < 13; x++) Place(BuildingKind.Kiosk, x);
        management.Open(); Click(tabs[2]);
        var prices = Field<System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<ParkBuildingRecord, InputField>>>(management, "prices");
        var entry = prices.Single(p => p.Key == entrance); entry.Value.text = "27.5";
        Click(management.View.GetComponentsInChildren<Button>().Single(b => b.name == "Apply price " + entrance.RuntimeId));
        Check(Mathf.Abs(entrance.Price - 27.5f) < .001f, "the database applies prices through the real building setter");
        var priceScroll = Field<ScrollRect>(management, "priceScroll");
        Check(priceScroll.vertical && prices.Count == 9, "all revenue buildings remain in one scrolling price list");
        priceScroll.verticalNormalizedPosition = 0; management.Refresh();
        Check(priceScroll.content.anchoredPosition.y > 0, "the final building prices can be reached by scrolling");
        yield return null; Capture("Database-Prices", management.View); management.Close();
        Check(park.Personnel.TryHire(lab), "a real researcher is hired for the real research workflow");
        research.Open(lab); Check(research.StartButton.interactable, "an open staffed centre enables the selected project");
        var technology = park.Progression.Technology(research.SelectedTechnologyId); float before = park.Economy.Balance;
        Click(research.StartButton); Check(park.Progression.ActiveProject(lab)?.Definition.id == technology.id && Mathf.Abs(park.Economy.Balance - (before - technology.cost)) < .01f,
            "Start Research buys exactly the selected project once");
        park.Progression.AdvanceResearch(lab, technology.workSeconds * .5f); research.Refresh();
        Check(research.ProgressFill.fillAmount > .49f && research.ProgressFill.fillAmount < .51f, "the new progress strip follows actual research work");
        yield return null; Capture("Database-Research-Active", research.View);
        park.Progression.AdvanceResearch(lab, technology.workSeconds + 1); research.Refresh();
        Check(park.Progression.Completed(technology.id) && !research.StartButton.interactable, "completion unlocks the real technology and prevents a duplicate purchase"); research.Close();
    }
}
