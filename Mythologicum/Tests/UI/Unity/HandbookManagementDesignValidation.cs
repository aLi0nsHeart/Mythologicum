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
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

/// <summary>Real handbook navigation, park reports, prices and weather using isolated application data.</summary>
[InitializeOnLoad]
public static class HandbookManagementDesignValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "HandbookManagementResults.txt");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static void Check(bool yes, string why) { checks++; if (!yes) throw new Exception(why); }
    static HandbookManagementDesignValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("HandbookManagement.running", false)) return;
            SessionState.SetBool("HandbookManagement.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 240) throw new Exception("Handbook/management validation timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " handbook, live finance, pricing, weather and layout checks."); EditorApplication.Exit(0);
            } catch (Exception error) {
                (steps as IDisposable)?.Dispose(); steps = null;
                File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "HandbookManagementValidation";
        checks = 0; if (File.Exists(Result)) File.Delete(Result); SessionState.SetBool("HandbookManagement.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Loc.SetLanguage(GameLanguage.ENGLISH);
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions { width = 50, depth = 50, seed = 891144, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; park.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0;
        var encyclopedia = Field<EncyclopediaPresentation>(park, "encyclopedia");
        foreach (string guide in new[] { "getting_started", "paths_building_access", "terrain_enclosures", "expeditions", "research", "economy_prices", "staff", "creature_care", "visitor_welfare" })
        {
            Check(encyclopedia.OpenGuide("ui.encyclopedia.guide." + guide + ".article"), "Open handbook guide " + guide);
            var article = encyclopedia.HandbookArticle;
            Check(article.Bodies.Count >= 4 && article.Bodies.All(body => !string.IsNullOrWhiteSpace(body.text) && !body.text.StartsWith("ui.")), "Guide sections are localized and populated: " + guide);
            Check(!article.Text.Contains("{0"), "Research arguments are resolved: " + guide);
            Check(article.Article.Scroll.GetComponentsInChildren<Text>().Where(text => text.name.Contains("heading")).All(text => text.alignment == TextAnchor.MiddleCenter), "Guide headings are centered: " + guide);
        }
        encyclopedia.OpenGuide("ui.encyclopedia.guide.expeditions.article");
        Check(encyclopedia.HandbookArticle.Text.Contains("delivery") && !encyclopedia.HandbookArticle.Text.Contains("Select Building, then Creatures"), "The guide explains actual expedition-centre delivery");
        Capture("Expeditions", encyclopedia.View, 1280, 720);
        encyclopedia.OpenGuide("ui.encyclopedia.guide.research.article"); Capture("ResearchGuide", encyclopedia.View, 800, 600);
        encyclopedia.OpenGuide("weather.guide.article");
        var weatherGuide = Field<WeatherGuidePresentation>(encyclopedia, "weatherGuide");
        Check(weatherGuide.Scroll.GetComponentsInChildren<WeatherIconView>().Length == 4, "Weather handbook retains all four weather symbols");
        Capture("WeatherGuide", encyclopedia.View, 1280, 720); encyclopedia.Close();

        var management = Field<ParkManagementPresentation>(park, "parkManagement");
        var network = Field<ParkBuildingNetwork>(management, "buildings");
        var catalog = BuildingCatalogDefinition.Current.CreateRuntimeCatalog();
        var entrance = network.TryPlace(new BuildingFootprint(catalog.Single(d => d.kind == BuildingKind.ParkEntrance), new Vector2Int(4, 4), 0));
        var kiosk = network.TryPlace(new BuildingFootprint(catalog.Single(d => d.kind == BuildingKind.Kiosk), new Vector2Int(15, 4), 0));
        Check(entrance != null && kiosk != null, "The pricing fixture places real building records");
        park.Economy.Advance(10); park.Economy.Earn(120, ParkTransactionCategory.Admission); park.Economy.TrySpend(45, ParkTransactionCategory.Construction);
        management.Open(); var tabs = Field<Button[]>(management, "tabs");
        Check(tabs.Length == 5, "All five management pages remain available");
        var overview = Field<DatabaseArticlePresentation.Metrics>(management, "overviewCard");
        Check(overview.Values[0].text == Loc.Format("ui.park.value.money", park.Economy.Balance), "The framed overview shows actual current funds");
        var activeArticle = Field<DatabaseArticlePresentation[]>(management, "reportArticles")[0];
        var activation = activeArticle.Scroll.gameObject.AddComponent<HandbookReportActivationProbe>();
        for (int i = 0; i < 10; i++) management.Refresh();
        Check(activation.Disables == 0, "Ordinary report refreshes do not disable and rebuild the active hierarchy");
        Capture("Statistics", management.View, 1280, 720);
        tabs[1].onClick.Invoke(); management.Refresh();
        var cash = Field<DatabaseArticlePresentation.Metrics>(management, "cashCard");
        Check(cash.Values[1].text == Loc.Format("ui.park.value.money", park.Economy.IncomePerMinute)
            && cash.Values[3].text == Loc.Format("ui.park.value.money", park.Economy.ProfitPerMinute), "Finance cards use real income and net cash flow");
        var expenses = Field<DatabaseArticlePresentation.Metrics>(management, "expensesCard");
        Check(expenses.Values[3].text == Loc.Format("ui.park.value.money", park.Economy.ExpensesInWindow(ParkTransactionCategory.Construction)), "Construction remains visible as a separate expense category");
        Capture("Finances", management.View, 1280, 720);
        tabs[2].onClick.Invoke(); management.Refresh();
        // A newly created control needs a rendered canvas before GraphicRaycaster
        // receives its native depth. Match the first visible frame before clicking.
        yield return null;
        Capture("PricingInitial", management.View, 1280, 720);
        var decrease = management.View.GetComponentsInChildren<Button>().Single(button => button.name == "Decrease price " + kiosk.RuntimeId);
        var increase = management.View.GetComponentsInChildren<Button>().Single(button => button.name == "Increase price " + kiosk.RuntimeId);
        Check(increase is ArtDecoPatternButton && decrease is ArtDecoPatternButton, "Price arrows retain the park report button artwork");
        Check(management.View.GetComponentsInChildren<InputField>().Length == 0
            && !management.View.GetComponentsInChildren<Button>().Any(button => button.name.StartsWith("Apply price ")), "Prices apply immediately without text entry or an Apply button");
        var profile = AmenityCustomizationDefinition.Current.Profile(BuildingKind.Kiosk);
        float oldStep = profile.priceStep, oldMin = profile.minPrice, oldMax = profile.maxPrice, entrancePrice = entrance.Price;
        try
        {
            profile.priceStep = .5f; profile.minPrice = 0; profile.maxPrice = 20;
            kiosk.SetPrice(17.5f); management.Refresh();
            ClickPrice(increase); Check(kiosk.Price == 18, "A real pointer click increases the actual building price immediately by the configured fractional step");
            ClickPrice(decrease); Check(kiosk.Price == 17.5f && entrance.Price == entrancePrice, "The left arrow changes only its own building price");
            kiosk.SetPrice(0); management.Refresh();
            Check(!decrease.interactable && increase.interactable, "The decrease arrow disables at the minimum");
            ExecuteEvents.Execute(decrease.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
            Check(kiosk.Price == 0, "A disabled arrow cannot lower the price past its minimum");
            kiosk.SetPrice(20); management.Refresh(); Check(!increase.interactable, "The increase arrow disables at the maximum");
            kiosk.SetPrice(100); management.Refresh(); ClickPrice(decrease);
            Check(kiosk.Price == 99.5f && !increase.interactable, "Legacy prices above the maximum can be lowered gradually, matching building inspection");
            kiosk.SetPrice(17.5f); management.Refresh();
            var displayed = management.View.GetComponentsInChildren<Text>().Single(text => text.name == "Current price " + kiosk.RuntimeId);
            Check(displayed.text == Loc.Format("amenity.ui.money", 17.5f), "The current price label stays synchronized with the actual record");
        }
        finally { profile.priceStep = oldStep; profile.minPrice = oldMin; profile.maxPrice = oldMax; management.Refresh(); }
        Capture("Pricing", management.View, 1280, 720);
        tabs[3].onClick.Invoke(); management.Refresh();
        Check(Field<StarRatingGraphic>(management, "stars").gameObject.activeInHierarchy, "The rating report retains its live star graphic");
        Capture("Rating", management.View, 800, 600);
        management.OpenWeather();
        var weather = Field<WeatherReportPresentation>(management, "weatherReport");
        Check(weather.ForecastIcons.Select(icon => icon.Kind).SequenceEqual(park.Weather.Forecast), "Forecast icons retain their announced order");
        Check(weather.Summary.text == WeatherReport.Summary(park.Weather), "Only the current next-change countdown is shown");
        Capture("WeatherReport", management.View, 1280, 720);
        Loc.SetLanguage(GameLanguage.GERMAN); management.Refresh();
        Check(!weather.Summary.text.StartsWith("weather."), "The redesigned reports retain localization fallback");
        Loc.SetLanguage(GameLanguage.ENGLISH); management.Close();
        encyclopedia.OpenGuide("ui.encyclopedia.guide.staff.article"); Capture("StaffGuide", encyclopedia.View, 1920, 1080); encyclopedia.Close();
        yield return null;
    }
    private static void ClickPrice(Button button)
    {
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)button.transform;
        var canvas = button.GetComponentInParent<Canvas>();
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
            position = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, rect.TransformPoint(rect.rect.center)) };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
        Check(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == button.gameObject,
            "The price arrow is reachable through actual UI raycasting: " + button.name
            + "; hits=" + string.Join(", ", hits.Select(hit => hit.gameObject.name)) + "; position=" + pointer.position
            + "; culled=" + button.GetComponent<CanvasRenderer>().cull + "; depth=" + button.GetComponent<Image>().depth
            + "; target=" + button.GetComponent<Image>().raycastTarget + "; valid=" + button.GetComponent<Image>().Raycast(pointer.position, null)
            + "; masks=" + string.Join(", ", button.GetComponentsInParent<RectMask2D>().Select(mask => mask.name + ":" + mask.IsRaycastLocationValid(pointer.position, null))));
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }
    private static void Capture(string name, DatabaseScreen screen, int width, int height)
    {
        var canvas = screen.GetComponentInParent<Canvas>(); var camera = Camera.main;
        var oldTarget = camera.targetTexture; var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera;
        float distance = canvas.planeDistance; var target = new RenderTexture(width, height, 24); target.Create();
        var active = RenderTexture.active; Texture2D image = null;
        try
        {
            camera.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases(); screen.RefreshLayout(); Canvas.ForceUpdateCanvases();
            foreach (var layout in screen.GetComponentsInChildren<UILayoutElement>()) layout.Refresh();
            Canvas.ForceUpdateCanvases();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            foreach (var text in screen.GetComponentsInChildren<Text>())
                Check(text.rectTransform.rect.height + 4 >= text.preferredHeight, "Report text fits at " + name + ": " + text.name
                    + " (" + text.rectTransform.rect.height + "/" + text.preferredHeight + ")");
            RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            string directory = Path.Combine(Directory.GetCurrentDirectory(), "LocalCache/HandbookManagement"); Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = active; camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera;
            canvas.planeDistance = distance; if (image != null) Object.Destroy(image); target.Release(); Object.Destroy(target);
        }
    }
}

public sealed class HandbookReportActivationProbe : MonoBehaviour
{
    public int Disables { get; private set; }
    private void OnDisable() => Disables++;
}
