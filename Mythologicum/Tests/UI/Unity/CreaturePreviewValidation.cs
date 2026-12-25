using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Place in Assets/Editor in a disposable LocalCache project. Use a graphics device
// and -batchmode -executeMethod CreaturePreviewValidation.Start without -quit.
[InitializeOnLoad]
public static class CreaturePreviewValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Running = "CreaturePreviewValidation.running";
    private static string Output => Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "CreaturePreviews");
    private static string Report => Path.Combine(Output, "Report.txt");
    private static IEnumerator steps;
    private static BuildModeController park;
    private static double began;
    private static int checks;
    private static T Field<T>(string name) => (T)typeof(BuildModeController).GetField(name, Hidden).GetValue(park);

    static CreaturePreviewValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false);
            began = EditorApplication.timeSinceStartup;
            steps = Run();
        };
        EditorApplication.update += Tick;
    }

    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/"))
            throw new InvalidOperationException("Run only in a disposable LocalCache project.");
        Directory.CreateDirectory(Output);
        File.WriteAllText(Report, "Creature preview checks\n");
        PlayerSettings.companyName = "MythologicumValidation";
        PlayerSettings.productName = "CreaturePreviewValidation";
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 240)
                throw new Exception("Could not load the park or preview validation timed out.");
            if (steps.MoveNext()) return;
            steps = null;
            File.AppendAllText(Report, $"PASS: {checks} creature preview checks.\n");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            steps = null;
            Debug.LogException(error);
            File.AppendAllText(Report, $"FAIL after {checks} checks: {error}\n");
            EditorApplication.Exit(1);
        }
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception(message);
        checks++;
    }

    private static RawImage Graphic(Transform parent, string name)
    {
        var image = parent.GetComponentsInChildren<RawImage>().SingleOrDefault(i => i.name == name);
        Check(image != null && image.isActiveAndEnabled && image.texture != null && !image.raycastTarget,
            name + " is missing, untextured, or blocks clicks");
        return image;
    }

    private static IEnumerator Run()
    {
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Loc.SetLanguage(GameLanguage.ENGLISH);
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions {
            width = 50, depth = 50, seed = 891144, relief = 0, forestDensity = 0, featureSize = 28,
            cityPark = true, ponds = NaturalPondMode.None
        });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>();
        park.enabled = false;
        var camera = park.GetComponent<IsometricCameraController>();
        camera.enabled = false;
        Time.timeScale = 0;
        DeveloperMode.SetEnabled(false);
        var world = Field<CreatureWorld>("creatureWorld");
        var inspector = Field<CreatureInspection>("creatureInspection");
        var book = Field<EncyclopediaPresentation>("encyclopedia");
        var article = book.CreatureArticle;
        var catalog = Field<CreatureDefinition[]>("creatureCatalog");
        Check(catalog.Length > 0, "Empty creature catalogue");
        Check(CreaturePreviewCache.Human != null && Mathf.Abs(CreaturePreviewCache.HumanSize.y - 1.8f) < .001f,
            "The 1.8 m reference person was not generated");
        long bytes = Profiler.GetRuntimeMemorySizeLong(CreaturePreviewCache.Human);
        foreach (var species in catalog)
        {
            Check(CreaturePreviewCache.TryGet(species, out var item) && item.Portrait != null && item.Silhouette != null,
                "Missing startup preview for " + species.name);
            bytes += Profiler.GetRuntimeMemorySizeLong(item.Portrait) + Profiler.GetRuntimeMemorySizeLong(item.Silhouette);
        }
        File.AppendAllText(Report, $"{catalog.Length} species ready at park startup. Texture memory reported by Unity: {bytes / 1048576d:F2} MiB.\n");
        ContactSheet(catalog, false);
        ContactSheet(catalog, true);

        int x = 20;
        foreach (string id in new[] { "Chupacabra", "Oni", "Wolpertinger" })
        {
            var species = catalog.Single(item => item.name == id);
            CreaturePreviewCache.TryGet(species, out var cached);
            float knowledge = park.Personnel.Research.Progress(species);
            Check(world.TrySpawn(species, new Vector2Int(x, 24)), "Failed to place " + id);
            x += 5;
            var actor = world.Agents.Last();
            camera.RestorePose(actor.transform.position, 145, 5, 25);
            Check((bool)typeof(BuildModeController).GetMethod("TryInspectObject", Hidden)
                .Invoke(park, new object[] { actor.GetComponent<Collider>() }), "Creature selection failed for " + id);
            park.RefreshInterfacePresentation();
            yield return null;
            var portrait = Graphic(inspector.PanelRect, "Creature portrait");
            Check(inspector.Selected == actor && portrait.texture == cached.Portrait && inspector.EncyclopediaButton.interactable
                && inspector.Information.Text.Contains(species.Origin), "Wrong portrait, facts or unavailable actions for " + id);
            for (int i = 0; i < 10; i++) inspector.Refresh();
            Check(portrait.texture == cached.Portrait, "Refreshing the inspector replaced the cached headshot");
            Capture(id + "-Profile", inspector.PanelRect, portrait);
            inspector.EncyclopediaButton.onClick.Invoke();
            yield return null;
            Check(book.IsOpen && book.SelectedSpecies == species && !string.IsNullOrEmpty(article.Overview.text),
                "The encyclopedia button did not open the right overview for " + id);
            var shape = Graphic(article.Scroll.content, "Creature silhouette");
            var human = Graphic(article.Scroll.content, "Human silhouette");
            Check(shape.texture == cached.Silhouette && human.texture == CreaturePreviewCache.Human, "Wrong comparison for " + id);
            Capture(id + "-Scale", book.View.Window, shape, human);
            float ratio = shape.rectTransform.rect.height / human.rectTransform.rect.height;
            File.AppendAllText(Report, $"{id} model {cached.Size:F2} m, silhouette height relative to human {ratio:F3}.\n");
            Check(Mathf.Abs(ratio * CreaturePreviewCache.HumanSize.y - cached.Size.y) < .02f,
                "The chart and reference figure use different scales for " + id);
            Check(article.UnlockedStages == park.Personnel.Research.UnlockedStages(species)
                && park.Personnel.Research.Progress(species) == knowledge, "Browsing exposed or changed research");
            article.Scroll.verticalNormalizedPosition = 0;
            Canvas.ForceUpdateCanvases();
            Check(article.Scroll.content.anchoredPosition.y > 0, "The rest of the care article cannot be reached");
            book.View.Exit.onClick.Invoke();
            Check(!book.IsOpen && book.OpenSpecies(species), "Failed to reopen the same species");
            Check(Graphic(article.Scroll.content, "Creature silhouette").texture == cached.Silhouette
                && Mathf.Abs(article.Scroll.content.anchoredPosition.y) < .1f, "Reopening lost the cache or initial scroll position");
            book.Close();
        }
        foreach (var species in catalog)
        {
            Check(book.OpenSpecies(species) && CreaturePreviewCache.TryGet(species, out var item)
                && Graphic(article.Scroll.content, "Creature silhouette").texture == item.Silhouette,
                "Article retained the wrong comparison for " + species.name);
        }
        Check(book.OpenGuide("ui.encyclopedia.guide.getting_started.article") && !article.Scroll.gameObject.activeInHierarchy,
            "The creature chart leaked into a handbook article");
        book.Close();
        CreaturePreviewCache.TryGet(catalog[0], out var first);
        var humanTexture = CreaturePreviewCache.Human;
        NewGameSetup.Pending = new MapGenerationOptions {
            width = 32, depth = 32, seed = 891145, relief = 0, forestDensity = 0, featureSize = 28,
            cityPark = true, ponds = NaturalPondMode.None
        };
        Check(SceneTransition.Load("GameScene"), "Could not load a second park");
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>();
        Check(CreaturePreviewCache.TryGet(Field<CreatureDefinition[]>("creatureCatalog")[0], out var reused)
            && ReferenceEquals(reused, first) && reused.Portrait != null && reused.Silhouette != null
            && humanTexture != null && CreaturePreviewCache.Human == humanTexture, "A second park discarded or regenerated the cache");
    }

    // Test-only labelled grids make clipping, mismatched poses and blank renders easy to spot.
    private static void ContactSheet(CreatureDefinition[] species, bool silhouettes)
    {
        const int columns = 7;
        int rows = (species.Length + columns - 1) / columns;
        RectTransform Box(Transform owner, string name, float x, float y, float w, float h)
        {
            var box = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            box.SetParent(owner, false);
            box.anchorMin = new Vector2(x, y); box.anchorMax = new Vector2(x + w, y + h);
            box.offsetMin = box.offsetMax = Vector2.zero;
            UIThemeElement.Mark(box.gameObject, UIThemeRole.Ignore);
            return box;
        }
        string title = silhouettes ? "All-Silhouettes" : "All-Portraits";
        var sheet = Box(SceneTransition.GameplayCanvas.transform, title, 0, 0, 1, 1);
        var style = CreaturePopupDefinition.Current;
        sheet.gameObject.AddComponent<Image>().color = silhouettes ? new Color(.03f, .16f, .15f) : style.recess;
        for (int i = 0; i < species.Length; i++)
        {
            var cell = Box(sheet, species[i].name, (i % columns) / (float)columns, 1 - (1 + i / columns) / (float)rows,
                1f / columns, 1f / rows);
            CreaturePreviewCache.TryGet(species[i], out var preview);
            Texture texture = silhouettes ? preview.Silhouette : preview.Portrait;
            var slot = Box(cell, "Slot", .04f, .17f, .92f, .8f);
            var image = Box(slot, "Preview", 0, 0, 1, 1).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            var fit = image.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = (float)texture.width / texture.height;
            var text = Box(cell, "Name", .02f, .01f, .96f, .15f).gameObject.AddComponent<Text>();
            text.font = style.font; text.color = style.gold; text.text = species[i].DisplayName;
            text.resizeTextForBestFit = true; text.resizeTextMaxSize = 24; text.alignment = TextAnchor.MiddleCenter;
        }
        try { Capture(title, sheet); }
        finally { Object.DestroyImmediate(sheet.gameObject); }
    }

    // Render the live URP view with its actual canvas, then prove each preview contributes
    // visible pixels by rendering that region again with just its image hidden.
    private static void Capture(string name, RectTransform focus, params RawImage[] images)
    {
        // The live backdrop otherwise keeps database articles on a second overlay,
        // outside the camera target. Restore ordinary canvas routing after the export.
        const BindingFlags hiddenStatic = BindingFlags.Static | BindingFlags.NonPublic;
        typeof(LiveGameBackdrop).GetMethod("BeginSnapshot", hiddenStatic).Invoke(null, null);
        try { Export(name, focus, images); }
        finally
        {
            typeof(LiveGameBackdrop).GetMethod("EndSnapshot", hiddenStatic).Invoke(null, null);
            foreach (var layer in Object.FindObjectsByType<LiveBackdropCanvasLayer>(FindObjectsSortMode.None))
                if (layer.enabled) typeof(LiveBackdropCanvasLayer).GetMethod("Refresh", Hidden).Invoke(layer, null);
        }
    }

    private static void Export(string name, RectTransform focus, RawImage[] images)
    {
        const int width = 1792, height = 1024;
        var camera = park.GetComponent<Camera>();
        var canvas = focus.GetComponentInParent<Canvas>().rootCanvas;
        var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
        var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera; float oldDistance = canvas.planeDistance;
        var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
        void Render()
        {
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target;
        }
        Texture2D Read(RectTransform rect, int padding)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            Vector3 a = camera.WorldToScreenPoint(corners[0]), b = camera.WorldToScreenPoint(corners[2]);
            Vector3 min = Vector3.Min(a, b), max = Vector3.Max(a, b);
            int x = Mathf.Max(0, Mathf.FloorToInt(min.x) - padding), y = Mathf.Max(0, Mathf.FloorToInt(min.y) - padding);
            int w = Mathf.Min(width, Mathf.CeilToInt(max.x) + padding) - x, h = Mathf.Min(height, Mathf.CeilToInt(max.y) + padding) - y;
            Check(w > 0 && h > 0, "Offscreen " + rect.name);
            var pixels = new Texture2D(w, h, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(x, y, w, h), 0, 0); pixels.Apply();
            return pixels;
        }
        try
        {
            camera.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera; canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            foreach (var view in canvas.GetComponentsInChildren<DatabaseScreen>()) view.RefreshLayout();
            park.RefreshInterfacePresentation();
            UIThemeApplicator.ApplyAll(canvas);
            Render(); Render(); Render();
            var shot = Read(focus, 42);
            File.WriteAllBytes(Path.Combine(Output, name + ".png"), shot.EncodeToPNG());
            Object.DestroyImmediate(shot);
            foreach (var image in images)
            {
                var shown = Read(image.rectTransform, 0);
                image.enabled = false; Render();
                var hidden = Read(image.rectTransform, 0);
                image.enabled = true; Render();
                var a = shown.GetPixels32(); var b = hidden.GetPixels32();
                Object.DestroyImmediate(shown); Object.DestroyImmediate(hidden);
                int changed = 0;
                for (int i = 0; i < a.Length; i++)
                    if (Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b) > 24) changed++;
                File.AppendAllText(Report, $"{name} {image.name} changed {changed}/{a.Length} pixels.\n");
                Check(changed > a.Length / 100, image.name + " did not render visibly in " + name);
            }
        }
        finally
        {
            camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera;
            canvas.planeDistance = oldDistance; RenderTexture.active = oldActive;
            RenderTexture.ReleaseTemporary(target); Canvas.ForceUpdateCanvases();
        }
    }
}
