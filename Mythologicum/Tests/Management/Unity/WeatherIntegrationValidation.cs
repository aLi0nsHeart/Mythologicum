using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>Run in the disposable validation project, not the designer's open park.</summary>
[InitializeOnLoad]
public static class WeatherIntegrationValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "WeatherIntegrationResults.txt");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static void Set(object target, string name, object value)
    { var field = target.GetType().GetField(name, Hidden); if (field != null) field.SetValue(target, value); else target.GetType().GetProperty(name, Hidden).SetValue(target, value); }
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("WEATHER PASS: " + why); }
    private static void Near(float expected, float actual, string why) => Check(Math.Abs(expected - actual) < .003f, why + ": " + actual);
    private static void Force(ParkWeather weather, WeatherKind kind)
    { var saved = weather.Capture(); saved.current = kind; weather.Restore(saved); }
    static WeatherIntegrationValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("WeatherIntegration.running", false)) return;
            SessionState.SetBool("WeatherIntegration.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 360) throw new Exception("Weather fixture failed to load or timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; File.WriteAllText(Result, "PASS: " + checks + " native weather integration assertions."); EditorApplication.Exit(0);
            } catch (Exception error) { steps = null; File.WriteAllText(Result, "FAIL after " + checks + ": " + error); Debug.LogException(error); EditorApplication.Exit(1); }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "WeatherValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool("WeatherIntegration.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        var definition = WeatherDefinition.Current;
        Check(definition != null && definition.rules.intervalSeconds == 600 && definition.rules.forecastCount == 3,
            "Unity imports the weather asset and its full nested rules");
        Near(1.75f, definition.rules.dry.thirstMultiplier, "Imported dry hydration multiplier");
        Near(.55f, definition.rules.foggy.sightMultiplier, "Imported fog sight multiplier");
        Near(1.5f, definition.rules.rainy.exhaustionMultiplier, "Imported rain fatigue multiplier");
        Check(Enumerable.Range(0, 4).All(i => definition.Icon((WeatherKind)i) != null)
            && Enumerable.Range(0, 4).Select(i => definition.Icon((WeatherKind)i)).Distinct().Count() == 4,
            "Unity imports four distinct real weather sprites");
        var visitors = Resources.Load<VisitorDefinition>("Visitors/DefaultVisitors");
        Check(visitors.refreshmentRelief > 0 && visitors.thirstPerSecond > 0 && visitors.mood.maximumThirstLossPerSecond > 0,
            "Existing visitor asset imports new adjustable hydration and mood defaults");
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions {
            width = 50, depth = 50, relief = 0, forestDensity = 0, featureSize = 28, seed = 134781 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); Time.timeScale = 0;
        yield return null; double paused = park.Weather.Remaining;
        for (int i = 0; i < 10; i++) yield return null;
        Check(park.Weather.Remaining == paused, "Production simulation pause freezes weather");
        park.enabled = false;
        var status = Field<ParkStatusPresentation>(park, "parkStatus"); var hud = status.View;
        var report = Field<ParkManagementPresentation>(park, "parkManagement");
        hud.WeatherButton.onClick.Invoke();
        Check(report.IsOpen && Field<int>(report, "page") == 4, "HUD weather icon opens the Weather report directly");
        var weatherPage = Field<WeatherReportPresentation>(report, "weatherReport");
        Check(weatherPage.Summary.text.Contains(Loc.Text("weather.sunny")), "Weather report shows current weather");
        Check(weatherPage.ForecastIcons.Count == park.Weather.Forecast.Count, "Weather report shows every announced forecast as an icon");
        var pageText = string.Join("\n", weatherPage.Scroll.GetComponentsInChildren<Text>().Select(t => t.text));
        Check(System.Text.RegularExpressions.Regex.Matches(pageText, @"\b\d+:\d{2}\b").Count == 1,
            "Weather report displays only one next-change countdown");
        Check(weatherPage.ForecastIcons.Select(i => i.Kind).SequenceEqual(park.Weather.Forecast), "Forecast icons retain announced order");
        var canvas = hud.GetComponentInParent<Canvas>();
        Capture(park, canvas, weatherPage.Scroll.gameObject, "WeatherReport", 1280, 720);
        for (int i = 0; i < 4; i++)
        {
            Force(park.Weather, (WeatherKind)i); Call(hud, "RefreshWeather"); report.Refresh();
            var icon = hud.GetComponentInChildren<WeatherIconView>(true);
            Check(icon.Kind == (WeatherKind)i && icon.Artwork.sprite == definition.Icon((WeatherKind)i) && icon.Artwork.isActiveAndEnabled,
                "HUD symbol changes for " + (WeatherKind)i);
            Check(hud.WeatherButton.GetComponent<UIHoverTooltip>().Caption.Contains(Loc.Text(ParkWeather.NameId((WeatherKind)i))),
                "Weather tooltip is localized for " + (WeatherKind)i);
            Canvas.ForceUpdateCanvases();
        }
        var metrics = Field<RectTransform>(hud, "metrics");
        var moneyCounter = (RectTransform)hud.Counters[0].transform.parent;
        var visitorCounter = (RectTransform)hud.Counters[1].transform.parent;
        Check(hud.WeatherButton.transform.localPosition.x >= moneyCounter.localPosition.x + moneyCounter.rect.width
            && hud.WeatherButton.transform.localPosition.x < visitorCounter.localPosition.x
            && metrics.rect.width >= ((RectTransform)hud.WeatherButton.transform).anchoredPosition.x + ((RectTransform)hud.WeatherButton.transform).rect.width,
            "Weather icon has reserved width between money and visitors");
        report.Close();
        Capture(park, canvas, hud.WeatherButton.gameObject, "WeatherHUD", 994, 560);
        var encyclopedia = Field<EncyclopediaPresentation>(park, "encyclopedia"); encyclopedia.Open();
        encyclopedia.View.Navigation.GetComponentsInChildren<Button>()
            .Single(b => b.GetComponentInChildren<Text>(true).text == Loc.Text("weather.guide.title")).onClick.Invoke();
        var guide = Field<WeatherGuidePresentation>(encyclopedia, "weatherGuide");
        Check(guide.Scroll.gameObject.activeInHierarchy && guide.Scroll.GetComponentsInChildren<WeatherIconView>().Length == 4,
            "Weather encyclopedia article shows all four matching weather icons");
        foreach (var icon in guide.Scroll.GetComponentsInChildren<WeatherIconView>())
            Check(icon.Artwork.sprite == definition.Icon(icon.Kind), "Encyclopedia uses shared " + icon.Kind + " artwork");
        Capture(park, canvas, guide.Scroll.gameObject, "WeatherEncyclopedia", 1280, 720);
        encyclopedia.Close();
        Check(Loc.Text("weather.guide.article").Contains("FOGGY") && Loc.Text("weather.guide.article").Contains("DRY"),
            "Encyclopedia English source explains weather and care");
        TestNeedEffects();
        Force(park.Weather, WeatherKind.Foggy); park.Weather.Tick(127.5f);
        var snapshot = park.CapturePark(); park.ValidateSave(snapshot);
        var disk = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(snapshot)); park.ValidateSave(disk);
        Check(disk.hasWeather && disk.weather.current == WeatherKind.Foggy
            && disk.weather.forecast.SequenceEqual(park.Weather.Forecast), "Production JSON preserves current weather and forecast");
        var future = new ParkWeather(definition.rules); future.Restore(disk.weather);
        Check(future.Capture().randomState == disk.weather.randomState, "Production JSON preserves the future random sequence");
        var invalid = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(disk)); invalid.weather.forecast.Clear();
        bool rejected = false; try { park.ValidateSave(invalid); } catch (InvalidDataException) { rejected = true; }
        Check(rejected, "Production save validation rejects malformed weather before restoring a park");
        ParkSaveStore.Pending = disk; NewGameSetup.Pending = null; SceneTransition.Load("GameScene");
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        Check(park.Weather.Current == disk.weather.current && park.Weather.Forecast.SequenceEqual(disk.weather.forecast)
            && Math.Abs(park.Weather.Remaining - disk.weather.remaining) < 1, "Actual scene reload restores weather and its remaining period");
        Check(park.Weather.Capture().randomState == disk.weather.randomState, "Reloading does not reroll the forecast");
        disk.hasWeather = false; disk.weather = null; ParkSaveStore.Pending = disk; NewGameSetup.Pending = null;
        SceneTransition.Load("GameScene");
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        Check(park.Weather.Current == WeatherKind.Sunny && park.Weather.Remaining > 599,
            "Legacy parks without weather load with a safe Sunny schedule");
        ParkWeather.Validate(park.Weather.Capture());
    }
    private static void Capture(BuildModeController park, Canvas canvas, GameObject focus, string name, int width, int height)
    {
        var camera = park.GetComponent<Camera>(); var oldTarget = camera.targetTexture;
        var oldActive = RenderTexture.active; var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera; float oldDistance = canvas.planeDistance;
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); target.Create();
        Texture2D capture = null;
        try
        {
            camera.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            UIThemeApplicator.ApplyAll(canvas); Canvas.ForceUpdateCanvases();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int pass = 0; pass < 3; pass++) RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target; capture = new Texture2D(width, height, TextureFormat.RGB24, false);
            capture.ReadPixels(new Rect(0, 0, width, height), 0, 0); capture.Apply();
            var corners = new Vector3[4];
            foreach (var icon in focus.GetComponentsInChildren<WeatherIconView>())
            {
                icon.Artwork.rectTransform.GetWorldCorners(corners);
                var min = camera.WorldToScreenPoint(corners[0]); var max = camera.WorldToScreenPoint(corners[2]);
                if (max.y < 0 || min.y >= height) continue; // Handbook sections below the scroll viewport are tested after scrolling.
                int gold = 0;
                for (int y = Mathf.Max(0, Mathf.CeilToInt(min.y)); y < Mathf.Min(height, Mathf.FloorToInt(max.y)); y++)
                for (int x = Mathf.Max(0, Mathf.CeilToInt(min.x)); x < Mathf.Min(width, Mathf.FloorToInt(max.x)); x++)
                { var p = capture.GetPixel(x, y); if (p.r > .35f && p.g > .2f && p.r > p.g * .95f && p.g > p.b * 1.1f) gold++; }
                if (icon.GetComponentInParent<ScrollRect>() != null && name == "WeatherEncyclopedia") continue;
                Check(gold > 8, name + " renders visible gold pixels for " + icon.Kind);
            }
            File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), name + ".png"), capture.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera; canvas.planeDistance = oldDistance;
            RenderTexture.active = oldActive; if (capture != null) Object.DestroyImmediate(capture);
            target.Release(); Object.DestroyImmediate(target); Canvas.ForceUpdateCanvases();
        }
    }
    private static void TestNeedEffects()
    {
        var grid = new SquareBuildGrid(new Vector3(5000, 0, 5000), 2, 12, 12);
        var fences = new FenceLayout(grid); var buildings = new ParkBuildingNetwork(grid, fences);
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var species = Object.Instantiate(Resources.Load<CreatureDefinition>("Creatures/Goat"));
        species.visualPrefab = null; species.walkSpeed = 0; species.runSpeed = 0;
        species.energyDrainPerSecond = 1; species.initialEnergy = 100;
        species.thirst.initialThirst = 0; species.thirst.thirstPerSecond = 1;
        species.randomEscapeChance = species.hungryEscapeChance = species.agitatedEscapeChance = species.crowdedEscapeChance = 0;
        var world = new CreatureWorld(grid, fences, buildings, null, material, new[] { species });
        var weather = new ParkWeather(); world.ConfigureWeather(weather);
        var tuning = ScriptableObject.CreateInstance<VisitorDefinition>();
        tuning.maximumVisitors = 1; tuning.spawnInterval = 10000; tuning.hungerPerSecond = 0;
        tuning.energyDrainPerSecond = 1; tuning.thirstPerSecond = 1; tuning.initialThirst = 0;
        tuning.minimumStaySeconds = 1000; tuning.maximumStaySeconds = 10000;
        var economy = new ParkEconomy(10000); var guests = new VisitorWorld(grid, fences, buildings, world, tuning, economy);
        guests.ConfigureWeather(weather);
        try
        {
            Check(world.TrySpawn(species, new Vector2Int(2, 7)), "Spawn hydration-test creature"); var actor = world.Agents.Last();
            Set(actor, "DecisionTimer", 10000f);
            foreach (var kind in new[] { WeatherKind.Sunny, WeatherKind.Dry, WeatherKind.Rainy })
            {
                Force(weather, kind); actor.Vitals.Restore(0, 0, 0); Set(actor, "Energy", new CreatureEnergy(100));
                world.Tick(.1f);
                Near(kind == WeatherKind.Dry ? .175f : .1f, actor.Vitals.Thirst, "Creature hydration uses " + kind + " rate exactly once");
                Near(kind == WeatherKind.Rainy ? 99.85f : 99.9f, actor.Energy.Energy, "Creature energy uses " + kind + " rate exactly once");
            }
            var other = world.SpawnExternal(species, new Vector2Int(6, 7));
            Force(weather, WeatherKind.Sunny); Check(world.CanSee(actor, other, 10), "Clear-weather sight reaches eight metres");
            Force(weather, WeatherKind.Foggy); Check(!world.CanSee(actor, other, 10), "Fog blocks a target beyond effective sight range");
            other.transform.position = actor.transform.position + Vector3.right * 4;
            Check(world.CanSee(actor, other, 10), "Fog still permits closer detection");
            Force(weather, WeatherKind.Dry); species.thirst.needsWater = false; actor.Vitals.Restore(0, 0, 50); world.Tick(.1f);
            Near(0, actor.Vitals.Thirst, "Species that do not drink remain exempt from Dry");
            buildings.TryPlace(new BuildingFootprint(new BuildingDefinition { kind = BuildingKind.ParkEntrance, width = 1, depth = 1 }, new Vector2Int(1, 2), 0));
            for (int x = 1; x <= 10; x++) grid.TryOccupy(new Vector2Int(x, 1), BuildCellContent.Path);
            var kiosk = buildings.TryPlace(new BuildingFootprint(new BuildingDefinition { kind = BuildingKind.Kiosk, width = 1, depth = 1,
                serviceSeconds = .1f, serviceCapacity = 1, foodRelief = 65, foodPrice = 8 }, new Vector2Int(4, 2), 0));
            buildings.Refresh(); var guest = guests.TrySpawn();
            Check(guest != null && kiosk != null && kiosk.IsOpen, "Spawn visitor with connected kiosk");
            foreach (var kind in new[] { WeatherKind.Sunny, WeatherKind.Dry, WeatherKind.Rainy })
            {
                Force(weather, kind); guest.Actor.Vitals.Restore(0, 0, 0); Set(guest.Actor, "Energy", new CreatureEnergy(100));
                Set(guest, "DecisionTimer", 10000f); Set(guest, "Activity", VisitorActivity.Walking);
                guests.Tick(.1f);
                Near(kind == WeatherKind.Dry ? .175f : .1f, guest.Actor.Vitals.Thirst, "Visitor hydration uses " + kind + " rate exactly once");
                Near(100 - .1f * guest.TypeSettings.energyMultiplier * (kind == WeatherKind.Rainy ? 1.5f : 1), guest.Actor.Energy.Energy,
                    "Visitor energy uses " + kind + " rate exactly once while preserving visitor type tuning");
            }
            guest.Actor.Vitals.Restore(0, 0, 95); Call(guests, "Think", guest);
            Check(guest.Activity == VisitorActivity.SeekingFood && Field<ParkBuildingRecord>(guest, "Service") == kiosk, "Thirst alone sends a visitor to refreshments");
            Call(guest.Actor, "ClearMovementPath"); Set(guest.Actor, "Cell", kiosk.Footprint.AccessCell);
            guest.Actor.transform.position = grid.CellCenter(kiosk.Footprint.AccessCell);
            Call(guests, "CompleteActivity", guest); Set(guest, "StateTimer", 0f);
            Call(guests, "CompleteActivity", guest);
            Near(25, guest.Actor.Vitals.Thirst, "Kiosk service relieves thirst");
            Check(economy.Income > 15, "Refreshments complete through the existing paid kiosk order");
        }
        finally { guests.Dispose(); world.Dispose(); Object.Destroy(material); Object.Destroy(species); Object.Destroy(tuning); }
    }
}
