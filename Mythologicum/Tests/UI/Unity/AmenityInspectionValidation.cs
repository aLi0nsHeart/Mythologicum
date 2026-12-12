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
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Real amenity controls and saved choices. Run only in LocalCache/SaveValidation.</summary>
[InitializeOnLoad]
public static class AmenityInspectionValidation
{
    private const string Running = "AmenityInspectionValidation.running";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static IEnumerator steps;
    private static double started;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "AmenityInspectionValidationResults.txt");
    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    private static object Call(object owner, string name, params object[] arguments)
        => owner.GetType().GetMethod(name, Hidden).Invoke(owner, arguments);
    private static void Check(bool value, string why)
    { if (!value) throw new Exception(why); checks++; Debug.Log("AMENITY INSPECTION PASS: " + why); }
    private static void Equal(float expected, float actual, string why)
        => Check(!float.IsNaN(actual) && Mathf.Abs(expected - actual) < .002f, why + "; expected=" + expected + ", actual=" + actual);
    private static void Click(Button button)
    {
        Check(button != null && button.gameObject.activeInHierarchy && button.interactable,
            "the real amenity control is available: " + (button == null ? "missing" : button.name));
        button.onClick.Invoke(); Canvas.ForceUpdateCanvases();
    }
    private static void Refresh(BuildingInspection inspector)
    {
        UIThemeApplicator.ApplyAll(SceneTransition.GameplayCanvas); Canvas.ForceUpdateCanvases();
        inspector.Refresh(); UIThemeApplicator.ApplyAll(SceneTransition.GameplayCanvas); Canvas.ForceUpdateCanvases();
    }
    private static bool Fits(RectTransform child, RectTransform parent)
    {
        var corners = new Vector3[4]; child.GetWorldCorners(corners);
        return corners.All(corner =>
        {
            Vector2 local = parent.InverseTransformPoint(corner);
            return local.x >= parent.rect.xMin - 1 && local.x <= parent.rect.xMax + 1
                && local.y >= parent.rect.yMin - 1 && local.y <= parent.rect.yMax + 1;
        });
    }
    private static int InkCount(IList<UIVertex> vertices)
    {
        int count = 0;
        for (int index = 0; index + 3 < vertices.Count; index += 4)
        {
            float left = float.PositiveInfinity, right = float.NegativeInfinity, top = float.NegativeInfinity, bottom = float.PositiveInfinity;
            for (int corner = index; corner < index + 4; corner++)
            {
                Vector3 point = vertices[corner].position;
                left = Mathf.Min(left, point.x); right = Mathf.Max(right, point.x);
                top = Mathf.Max(top, point.y); bottom = Mathf.Min(bottom, point.y);
            }
            if (right - left > .0001f && top - bottom > .0001f) count++;
        }
        return count;
    }
    private static void TextFits(Text text, string context)
    {
        if (text == null || !text.isActiveAndEnabled || string.IsNullOrWhiteSpace(text.text)) return;
        Canvas.ForceUpdateCanvases(); var reference = new TextGenerator();
        try
        {
            var settings = text.GetGenerationSettings(text.rectTransform.rect.size);
            settings.verticalOverflow = VerticalWrapMode.Overflow; reference.Populate(text.text, settings);
            Check(InkCount(reference.verts) > 0 && InkCount(reference.verts) == InkCount(text.cachedTextGenerator.verts)
                && (text.resizeTextForBestFit || text.preferredHeight <= text.rectTransform.rect.height + 1),
                context + " renders every glyph at its configured size; label=" + text.name + ", size=" + text.fontSize
                + ", preferred=" + text.preferredHeight + ", rect=" + text.rectTransform.rect + ", text=" + text.text.Replace("\n", " | "));
        }
        finally { ((IDisposable)reference).Dispose(); }
    }
    private static void PlayerPanel(BuildingInspection inspector, string context)
    {
        Refresh(inspector); var panel = Field<GameObject>(inspector, "panel");
        Check(panel.activeInHierarchy && inspector.Presentation.Definition != null,
            context + " uses the editable Art Deco building popup");
        Check(inspector.Presentation.Definition.font == AssetDatabase.LoadAssetAtPath<Font>("Assets/Mythologicum/UI/Fonts/BebasNeue.ttf")
            && inspector.Presentation.Definition.titleFontSize == 32 && inspector.Presentation.Definition.profitFontSize == 28,
            context + " imports BebasNeue and the editable title/profit sizes");
        Check(panel.GetComponentsInChildren<ScrollRect>(true).Length == 0 && panel.GetComponentsInChildren<InputField>(true).Length == 0,
            context + " has no scrolling text and no manual price input");
        Check(!inspector.DeveloperDetailsRoot.activeInHierarchy && !inspector.DeveloperTabButton.gameObject.activeInHierarchy,
            context + " hides operating diagnostics while Developer Mode is off");
        Check(inspector.ProfitText.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(inspector.ProfitText.text),
            context + " exposes the current per-minute profit footer");
        var close = inspector.Presentation.CloseButton;
        Check(close.GetComponentInChildren<Text>().text == Loc.Text("ui.common.close")
            && Mathf.Abs(((RectTransform)close.transform).anchoredPosition.x - inspector.Presentation.Definition.referenceSize.x * .5f
                + ((RectTransform)close.transform).rect.width * .5f) < 1,
            context + " uses a centered bottom Close button");
        Check(Fits((RectTransform)close.transform, inspector.PanelRect), context + " keeps Close inside the popup");
        Check(!inspector.ProfitText.text.Contains("amenity.ui.")
            && panel.GetComponentsInChildren<Text>().All(text => !text.text.Contains("amenity.ui.profit_")),
            context + " resolves both profit localization IDs");
        var icon = panel.GetComponentsInChildren<Image>().Single(image => image.name == "Amenity icon");
        Check(icon.sprite != null && inspector.StatusText.gameObject.activeInHierarchy,
            context + " keeps its construction icon and operational status visible");
        var pattern = panel.GetComponentsInChildren<RawImage>().Single(image => image.transform.parent.parent.name == "Building emblem");
        var style = DatabaseScreenDefinition.Current;
        Check(pattern.texture == style.actionPattern.texture && pattern.uvRect.yMax <= style.actionCrop.yMax + .0001f,
            context + " crops transparent padding out of the blue icon background");
        foreach (var text in panel.GetComponentsInChildren<Text>()) TextFits(text, context);
        var body = inspector.Presentation.Content;
        foreach (var button in panel.GetComponentsInChildren<Button>())
            if (button.transform.IsChildOf(body)) Check(Fits((RectTransform)button.transform, body), context + " keeps its control inside the frame: " + button.name);
    }
    private static void Capture(string name, BuildingInspection inspector, int width = 1280, int height = 720)
    {
        Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "SteampunkUIValidation"));
        var owner = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("SteampunkUIIntegrationValidation", false))
            .FirstOrDefault(type => type != null);
        Check(owner != null, "the disposable project contains the existing GPU capture helper");
        typeof(LiveGameBackdrop).GetMethod("BeginSnapshot", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        var canvas = inspector.PanelRect.GetComponentInParent<Canvas>(); var camera = Camera.main;
        var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera; float oldDistance = canvas.planeDistance;
        var oldTarget = camera.targetTexture;
        var warmup = new RenderTexture(Screen.width, Screen.height, 24); warmup.Create();
        try
        {
            // Restoring the overlay from the live blur resets Graphic depths. Render the
            // capture canvas before the existing helper checks real raycast hit targets.
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            camera.targetTexture = warmup; inspector.Presentation.RefreshLayout(); Canvas.ForceUpdateCanvases();
            var request = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = warmup };
            for (int pass = 0; pass < 3; pass++) UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, request);
            owner.GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null,
                new object[] { name, Field<GameObject>(inspector, "panel"), width, height });
        }
        finally
        {
            camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera; canvas.planeDistance = oldDistance;
            warmup.Release(); Object.Destroy(warmup);
            typeof(LiveGameBackdrop).GetMethod("EndSnapshot", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        }
    }
    private static void CompleteQuotedMeal(BuildModeController park, BuildingInspection inspector, ParkBuildingRecord kiosk)
    {
        Check(kiosk.SetChoice("meal", "skewers") && kiosk.SetChoice("side", "none"),
            "the customer orders a real paid menu rather than the neutral legacy default");
        kiosk.SetPrice(8); inspector.Select(kiosk); Refresh(inspector);
        var quote = AmenityServiceQuote.Capture(kiosk);
        Check(quote.unitCost > 0, "the native customer scenario exercises a nonzero ingredient charge");
        var guest = (VisitorAgent)Call(park.Visitors, "RestoreGuest", kiosk.Footprint.AccessCell);
        Check(guest != null && guest.Actor != null && Field<List<Vector2Int>>(guest.Actor, "Route").Count == 0,
            "the real visitor system provides a customer at the kiosk entrance");
        guest.Actor.Vitals.Restore(100, 0); guest.Mood.Restore(40, 0, 0, false);
        typeof(VisitorAgent).GetField("Service", Hidden).SetValue(guest, kiosk);
        typeof(VisitorAgent).GetProperty("Activity").SetValue(guest, VisitorActivity.SeekingFood);
        float beforeRevenue = kiosk.Revenue, beforeExpense = kiosk.Expenses, parkExpense = park.Economy.Expenses;
        Call(park.Visitors, "CompleteActivity", guest);
        Check(guest.Activity == VisitorActivity.Eating && Field<bool>(guest, "HasServiceQuote"),
            "starting an actual kiosk visit captures its configured menu and charge");
        foreach (var row in inspector.ChoiceRows) Click(row.NextButton);
        Click(inspector.PriceIncreaseButton); Click(inspector.PriceIncreaseButton); Click(inspector.PriceIncreaseButton);
        Check(AmenityServiceQuote.Capture(kiosk).foodReliefBonus != quote.foodReliefBonus,
            "the player changes to a genuinely different meal while the earlier customer is eating");
        Equal(beforeExpense, kiosk.Expenses, "editing a menu during a visit does not consume supplies early");
        typeof(VisitorAgent).GetField("StateTimer", Hidden).SetValue(guest, 0f);
        Call(park.Visitors, "CompleteActivity", guest);
        Equal(beforeRevenue + 8, kiosk.Revenue, "the completed customer pays the originally quoted charge");
        Equal(beforeExpense + quote.unitCost, kiosk.Expenses, "the completed customer consumes the originally quoted ingredients exactly once");
        Equal(parkExpense + quote.unitCost, park.Economy.Expenses, "the real supply expense reaches the park ledger exactly once");
        Equal(Mathf.Max(0, 100 - Mathf.Clamp(kiosk.Footprint.Definition.foodRelief + quote.foodReliefBonus, 0, 100)), guest.Actor.Vitals.Hunger,
            "the original meal's nutrition changes the real visitor hunger stat");
        Equal(40 + (park.Visitors.Definition.mealSatisfactionReward + quote.satisfactionBonus)
            * VisitorInterests.Factor(guest.TypeSettings.serviceRewardMultiplier), guest.Mood.Satisfaction,
            "the original menu's satisfaction bonus reaches the real customer");
        Call(park.Visitors, "CompleteActivity", guest);
        Equal(beforeRevenue + 8, kiosk.Revenue, "refreshing a completed visit cannot charge the customer twice");
        Equal(beforeExpense + quote.unitCost, kiosk.Expenses, "refreshing a completed visit cannot consume ingredients twice");
        Refresh(inspector);
    }
    static AmenityInspectionValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); checks = 0; started = EditorApplication.timeSinceStartup; steps = Run();
        };
        EditorApplication.update += Tick;
    }
    public static void Start()
    {
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "AmenityInspectionValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true); EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - started > 240)
                throw new Exception("Amenity inspection scene preparation failed or validation timed out.");
            if (steps.MoveNext()) return;
            steps = null; DeveloperMode.SetEnabled(false);
            File.WriteAllText(Result, "PASS: " + checks + " amenity arrows, menu choices, current profit, developer pages, staff controls, native imported data and save/load checks.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            steps = null; DeveloperMode.SetEnabled(false); Debug.LogException(error);
            File.WriteAllText(Result, "FAIL after " + checks + " checks: " + error); EditorApplication.Exit(1);
        }
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions
            { width = 50, depth = 50, seed = 314159, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false;
        park.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0;
        DeveloperMode.SetEnabled(false); park.Visitors.Definition.maximumVisitors = 0;
        Check(Application.companyName == "MythologicumValidation" && Application.productName == "AmenityInspectionValidation"
            && ParkSaveStore.SavePath.Contains("AmenityInspectionValidation"), "the fixture uses its own save identity");
        foreach (string name in new[] { "Enrichment trees", "Natural rocks" })
        {
            var group = GameObject.Find(name);
            if (group != null) foreach (var target in group.GetComponentsInChildren<DemolitionTarget>()) target.Demolish();
        }
        GameObject.Find("Prototype Landmarks")?.SetActive(false); Physics.SyncTransforms();
        var grid = Field<SquareBuildGrid>(park, "grid"); var buildings = Field<BuildingConstruction>(park, "buildingConstruction");
        var paths = Field<PathConstruction>(park, "paths"); var fences = Field<FenceConstruction>(park, "fences");
        var inspector = Field<BuildingInspection>(park, "buildingInspection"); inspector.SetInspecting(true);
        var records = new Dictionary<BuildingKind, ParkBuildingRecord>(); int column = 2;
        foreach (BuildingKind kind in Enum.GetValues(typeof(BuildingKind)))
        {
            var definition = Field<BuildingDefinition[]>(park, "buildingCatalog").Single(item => item.kind == kind).Copy();
            // This land-side UI fixture predates tank-only buildings; their placement needs a separate aquarium fixture.
            if (definition.requiresWater || definition.IsAquariumAttraction) continue;
            definition.width = definition.depth = 1; definition.entranceColumn = 0; definition.height = 1;
            definition.visualPrefab = null; definition.useVisualCatalogFallback = false;
            Check(buildings.TryPlace(new BuildingFootprint(definition, new Vector2Int(column, 3), 0)), "the real placer constructs the inspection fixture: " + kind);
            records.Add(kind, buildings.Network.Records.Last()); column += 2;
        }
        for (int x = 1; x <= column; x++) Check(paths.TryPlace(new Vector2Int(x, 2)), "the real public access path places at " + x);
        buildings.Network.Refresh(); Check(records.Values.All(record => record.IsOpen), "the building fixtures are open with real public path connections");
        foreach (var record in records.Values)
        {
            var target = (Transform)Call(buildings, "TransformFor", record);
            var collider = target.GetComponentInChildren<Collider>();
            Check(collider != null && (bool)Call(park, "TryInspectObject", collider),
                "the actual object-click route opens the popup without a legacy frame: " + record.Footprint.Definition.kind);
            Check(park.GetComponent<IsometricCameraController>().FollowingTarget == target,
                "object selection still focuses and follows the selected building");
        }
        Call(park, "FollowInspectedObject", new object[] { null, null });
        Check(inspector.PanelRect.gameObject.activeSelf, "a missing focus target does not interrupt the active popup");
        var catalog = Resources.Load<AmenityCustomizationDefinition>("AmenityCustomization");
        Check(catalog != null && ReferenceEquals(catalog, AmenityCustomizationDefinition.Current), "Unity imports the editable amenity customization asset");
        Check(catalog.profiles.Length == 6 && catalog.profiles.Sum(profile => profile.groups.Length) == 7
            && catalog.profiles.SelectMany(profile => profile.groups).Sum(group => group.options.Length) == 17,
            "Unity imports every authored amenity profile, group and option without losing later YAML entries");
        foreach (var profile in catalog.profiles)
            foreach (var group in profile.groups)
            {
                Check(group.options.Select(option => option.id).Distinct().Count() == group.options.Length,
                    "the imported options have unique stable save IDs: " + profile.kind + "/" + group.id);
                Check(group.options.All(option => option.Icon != null), "every imported option resolves actual existing UI artwork: " + group.id);
                var first = group.options[0];
                Check(first.unitCost == 0 && first.foodReliefBonus == 0 && first.satisfactionBonus == 0 && first.restRecoveryMultiplier == 1,
                    "the default menu preserves the park's existing service balance: " + profile.kind + "/" + group.id);
            }
        Check(catalog.Profile(BuildingKind.Kiosk).groups.Select(group => group.id).SequenceEqual(new[] { "meal", "side" }),
            "the imported kiosk has separate main meal and side selectors");
        foreach (var record in records.Values)
        {
            inspector.Select(record); PlayerPanel(inspector, record.Footprint.Definition.kind.ToString());
            var profile = catalog.Profile(record.Footprint.Definition.kind);
            Check(inspector.ChoiceRows.Count == profile.groups.Length, "the inspector exposes exactly its meaningful authored choices: " + profile.kind);
            Check(inspector.PriceIncreaseButton.gameObject.activeInHierarchy == record.Footprint.Definition.CanSetPrice,
                "only buildings with a paid service expose price controls: " + profile.kind);
            if (record.Footprint.Definition.CanSetPrice)
            {
                float before = record.Price, balance = park.Economy.Balance;
                Click(inspector.PriceIncreaseButton); Equal(Mathf.Min(profile.maxPrice, before + profile.priceStep), record.Price,
                    "the right price arrow applies the designer's increment immediately: " + profile.kind);
                Click(inspector.PriceDecreaseButton); Equal(before, record.Price, "the left price arrow immediately restores the previous charge: " + profile.kind);
                Equal(balance, park.Economy.Balance, "editing a service price never spends park money: " + profile.kind);
            }
            foreach (var row in inspector.ChoiceRows)
            {
                var group = profile.groups.Single(item => item.id == row.GroupId); string before = record.ChoiceId(group.id);
                Check(row.IconImage.sprite != null && row.IconImage.preserveAspect && !row.IconImage.raycastTarget,
                    "a real option icon keeps its proportions and leaves the arrows clickable: " + profile.kind + "/" + group.id);
                if (group.options.Length < 2) continue;
                float balance = park.Economy.Balance;
                Click(row.NextButton); Check(record.ChoiceId(group.id) != before && row.ValueText.text.Contains(record.Choice(group.id).DisplayName),
                    "the right menu arrow applies and displays a different choice immediately: " + profile.kind + "/" + group.id);
                Equal(balance, park.Economy.Balance, "changing a menu does not prematurely charge customer supplies: " + group.id);
                Click(row.PreviousButton); Check(record.ChoiceId(group.id) == before, "the left menu arrow restores the original choice: " + group.id);
            }
        }
        var kiosk = records[BuildingKind.Kiosk]; var kioskProfile = catalog.Profile(BuildingKind.Kiosk);
        inspector.Select(records[BuildingKind.ParkEntrance]); Refresh(inspector);
        Check(inspector.StatusText.text == Loc.Text("park.building_inspection.open"),
            "the badge displays live operating status instead of repeating the building name");
        var oldGoldenIcon = ConstructionIconDefinition.Current.BuildingIcon(BuildingKind.ParkEntrance, park.Progression.Rules);
        Check(inspector.PanelRect.GetComponentsInChildren<Image>().Single(image => image.name == "Amenity icon").sprite == oldGoldenIcon,
            "the park entrance matches its construction palette icon");
        var chargeSurface = inspector.PriceText.transform.parent;
        Check(chargeSurface.name == "Charge value surface" && chargeSurface.Find("Gold trim") != null,
            "the price value has its own complete gold outline");
        yield return null;
        var blur = inspector.PanelRect.GetComponent<LiveGameBackdrop>();
        Call(blur, "LateUpdate");
        // The batch-mode runner explicitly renders its first frame.
        var warmup = new RenderTexture(64, 64, 24); warmup.Create(); var cameraTarget = Camera.main.targetTexture;
        UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(Camera.main, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = warmup });
        Camera.main.targetTexture = cameraTarget; warmup.Release(); Object.Destroy(warmup);
        Check(blur.RenderCount > 0, "building information blurs the current rendered scene");
        var simulationSpeed = Time.timeScale;
        Check(inspector.PanelRect.GetComponent<ModalGameBackdrop>() == null && Time.timeScale == simulationSpeed,
            "building blur needs no snapshot capture and leaves simulation speed unchanged");
        inspector.Select(null); Check(!blur.isActiveAndEnabled, "deselecting the building disables the live blur");
        inspector.Select(records[BuildingKind.ParkEntrance]); Refresh(inspector); Call(blur, "LateUpdate");
        Capture("Amenity-Park-Entrance-Fixed", inspector);
        Capture("Amenity-Park-Entrance-Fixed-1920", inspector, 1920, 1080);
        var access = records[BuildingKind.ResearchCentre].Footprint.AccessCell;
        Check(paths.TryRemove(access), "the status fixture removes the workplace's real access path");
        buildings.Network.Refresh(); inspector.Select(records[BuildingKind.ResearchCentre]); Refresh(inspector);
        Check(!records[BuildingKind.ResearchCentre].IsOpen && inspector.StatusText.text == Loc.Text("amenity.ui.closed"),
            "disconnecting a workplace updates the badge to Closed");
        yield return null;
        Capture("Amenity-Closed-Status", inspector);
        Check(paths.TryPlace(access), "the status fixture restores the actual access path");
        buildings.Network.Refresh(); Refresh(inspector);
        Check(inspector.StatusText.text == Loc.Text("park.building_inspection.open"), "reconnecting the path restores Open status");
        inspector.Select(kiosk); Refresh(inspector);
        kiosk.SetPrice(kioskProfile.minPrice); Refresh(inspector);
        Check(!inspector.PriceDecreaseButton.interactable, "the lower price bound disables the decrease arrow");
        inspector.PriceDecreaseButton.onClick.Invoke(); Equal(kioskProfile.minPrice, kiosk.Price, "a forced lower-bound callback cannot create a negative charge");
        kiosk.SetPrice(kioskProfile.maxPrice); Refresh(inspector);
        Check(!inspector.PriceIncreaseButton.interactable, "the authored upper price bound disables the increase arrow");
        inspector.PriceIncreaseButton.onClick.Invoke(); Equal(kioskProfile.maxPrice, kiosk.Price, "a forced upper-bound callback cannot overrun the configured charge");
        kiosk.SetPrice(11); Refresh(inspector);
        foreach (var row in inspector.ChoiceRows) Click(row.NextButton);
        kiosk.AdvanceFinance(12); kiosk.RecordRevenue(40); kiosk.RecordOperatingExpense(10); kiosk.RecordExpense(500);
        park.Economy.Earn(40, ParkTransactionCategory.Food); park.Economy.Tick(1, 10, ParkTransactionCategory.Supplies);
        Refresh(inspector); Equal(30, kiosk.ProfitPerMinute, "profit is recent operating margin rather than lifetime accounts or investment spend");
        string profit = inspector.ProfitText.text; kiosk.RecordRevenue(7); park.Economy.Earn(7, ParkTransactionCategory.Food); Refresh(inspector);
        Equal(37, kiosk.ProfitPerMinute, "a new sale updates the current building's operating profit");
        Check(inspector.ProfitText.text != profit, "the footer updates when actual recent profit changes");
        yield return null;
        Capture("Amenity-Kiosk-Menu", inspector);
        yield return null;
        Capture("Amenity-Kiosk-Menu-1920", inspector, 1920, 1080);
        var probe = new ParkBuildingRecord(new BuildingFootprint(kiosk.Footprint.Definition.Copy(), new Vector2Int(1, 1), 0));
        probe.RecordRevenue(40); probe.RecordOperatingExpense(10); probe.RecordExpense(500); probe.AdvanceFinance(59);
        Equal(30, probe.ProfitPerMinute, "a sale and its real operating costs remain in the sixty-second window");
        probe.AdvanceFinance(1); Equal(0, probe.ProfitPerMinute, "the current rate expires old sales rather than dividing lifetime profit by elapsed time");
        CompleteQuotedMeal(park, inspector, kiosk);

        DeveloperMode.SetEnabled(true); Refresh(inspector);
        Check(inspector.DeveloperTabButton.gameObject.activeInHierarchy, "the diagnostic tab appears when Editor Developer Mode is enabled");
        Click(inspector.DeveloperTabButton); Refresh(inspector);
        Check(inspector.DeveloperDetailsRoot.activeInHierarchy && !string.IsNullOrWhiteSpace(inspector.DeveloperDetailsText.text),
            "the actual developer tab exposes the detailed operating report");
        TextFits(inspector.DeveloperDetailsText, "developer operating report");
        Check(Field<GameObject>(inspector, "panel").GetComponentsInChildren<ScrollRect>(true).Length == 0,
            "developer reports also use pages rather than scrolling text fields");
        DeveloperMode.SetEnabled(false); PlayerPanel(inspector, "kiosk after disabling Developer Mode");

        foreach (var record in records.Values.Where(record => record.Footprint.Definition.IsEmployeeBuilding))
        {
            inspector.Select(record); Refresh(inspector); int previous = record.HiredCount;
            Click(inspector.StaffHireButton); Check(record.HiredCount == previous + 1, "the normal panel still hires personnel: " + record.Footprint.Definition.kind);
            Click(inspector.StaffFireButton); Check(record.HiredCount == previous, "the normal panel still dismisses personnel: " + record.Footprint.Definition.kind);
            PlayerPanel(inspector, record.Footprint.Definition.kind + " personnel");
        }
        var lab = records[BuildingKind.ResearchCentre]; inspector.Select(lab); Refresh(inspector);
        var oldTarget = park.Personnel.ResearchTarget(lab);
        Click(inspector.NextSpeciesButton); Check(park.Personnel.ResearchTarget(lab) != oldTarget
            && inspector.StudyNameText.text.Contains(park.Personnel.ResearchTarget(lab).DisplayName),
            "research staff can still choose a study species through a normal arrow selector");
        Click(inspector.PreviousSpeciesButton); Check(park.Personnel.ResearchTarget(lab) == oldTarget, "the previous-species arrow restores the original assignment");
        while (lab.HiredCount < lab.Capacity) Click(inspector.StaffHireButton);
        Check(!inspector.StaffHireButton.interactable, "the hiring arrow controls respect the configured personnel capacity");
        PlayerPanel(inspector, "fully staffed research workplace");
        yield return null;
        Capture("Amenity-Research-Personnel", inspector);
        var edge = new FenceEdge(new Vector2Int(42, 10), true);
        Check(fences.TryPlace(edge) && fences.TryPlaceWindow(edge, 6), "the fixture places a real paid fence viewing window");
        var window = fences.Layout.WindowAt(edge); window.AdvanceFinance(8); window.RecordRevenue(12); window.RecordExpense(3);
        inspector.SelectWindow(window, fences.Layout); PlayerPanel(inspector, "fence viewing window");
        float previousWindowPrice = window.Price; Click(inspector.PriceIncreaseButton);
        Check(window.Price > previousWindowPrice, "the same immediate charge arrows work for fence-mounted viewing amenities");
        yield return null;
        Capture("Amenity-Viewing-Window", inspector);

        var heldSpecies = Field<CreatureDefinition[]>(park, "creatureCatalog").Where(profile => profile.manuallyPlaceable && !profile.IsDomestic).Take(8).ToArray();
        foreach (var profile in heldSpecies) Check(park.Progression.ReturnReservedCreature(profile.name), "the holding fixture acquires " + profile.name);
        inspector.Select(records[BuildingKind.ExpeditionCentre]); PlayerPanel(inspector, "expedition holding first page");
        Check(inspector.HoldingRows.Count == 6 && inspector.HoldingPageCount == 2, "holding retains six species per page beside the identity card");
        Capture("Amenity-Expedition-Holding", inspector);
        Click(inspector.NextHoldingButton); PlayerPanel(inspector, "expedition holding second page");
        Check(inspector.HoldingRows.Count == 2, "the holding arrows show the remaining acquired species");
        var troughs = Field<WaterTroughConstruction>(park, "waterTroughs");
        Check(troughs.TryPlace(new Vector2Int(42, 15)), "the UI fixture constructs a real refillable trough");
        var trough = troughs.RecordAt(new Vector2Int(42, 15));
        inspector.SelectTrough(trough, troughs); PlayerPanel(inspector, "filled water trough");
        trough.Consume(trough.Capacity); Refresh(inspector);
        Check(inspector.StatusText.text == Loc.Text("enum.BuildCellContent.Empty"), "an empty trough updates its operational status");
        Capture("Amenity-Empty-Trough", inspector);
        inspector.SelectWindow(window, fences.Layout);
        float expectedKioskProfit = kiosk.ProfitPerMinute;
        var expected = park.CapturePark(); park.ValidateSave(expected);
        var json = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(expected)); park.ValidateSave(json);
        var expectedKiosk = json.buildings.Single(item => item.kind == BuildingKind.Kiosk);
        Check(expectedKiosk.hasFinance && expectedKiosk.finance != null && expectedKiosk.choices.Length == 2,
            "the real park capture serializes menu IDs and the building's recent accounting window");
        Check(json.fences.Single(item => item.window).hasWindowFinance, "the window's current accounting window is explicitly present in the save");
        Click(inspector.Presentation.CloseButton);
        Check(!inspector.PanelRect.gameObject.activeSelf, "the close button clears the active building selection");
        DeveloperMode.SetEnabled(false); ParkSaveStore.Pending = json; SceneTransition.Load("GameScene");
        yield return null;
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var loaded = Object.FindFirstObjectByType<BuildModeController>(); loaded.enabled = false;
        loaded.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0;
        var loadedBuildings = Field<BuildingConstruction>(loaded, "buildingConstruction").Network.Records;
        var loadedKiosk = loadedBuildings.Single(item => item.Footprint.Definition.kind == BuildingKind.Kiosk);
        Equal(expectedKiosk.price, loadedKiosk.Price, "an actual scene load retains the manually chosen charge");
        Equal(expectedKioskProfit, loadedKiosk.ProfitPerMinute, "an actual scene load retains current operating margin instead of resetting it");
        foreach (var choice in expectedKiosk.choices)
            Check(loadedKiosk.ChoiceId(choice.groupId) == choice.optionId, "an actual scene load retains the selected menu option: " + choice.groupId);
        var loadedWindow = Field<FenceConstruction>(loaded, "fences").Layout.WindowAt(edge);
        Equal(window.Price, loadedWindow.Price, "the viewing amenity retains its edited charge through the real save loader");
        Equal(9, loadedWindow.ProfitPerMinute, "the viewing amenity retains its recent operating profit through the real save loader");
        var loadedInspector = Field<BuildingInspection>(loaded, "buildingInspection"); loadedInspector.Select(loadedKiosk);
        PlayerPanel(loadedInspector, "loaded kiosk");
        var legacy = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(json));
        foreach (var building in legacy.buildings) { building.choices = null; building.hasFinance = false; building.finance = null; }
        foreach (var fence in legacy.fences) { fence.hasWindowFinance = false; fence.windowFinance = null; }
        loaded.ValidateSave(legacy); loadedInspector.Select(null); ParkSaveStore.Pending = legacy; SceneTransition.Load("GameScene");
        yield return null;
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        loaded = Object.FindFirstObjectByType<BuildModeController>(); loaded.enabled = false; Time.timeScale = 0;
        loadedKiosk = Field<BuildingConstruction>(loaded, "buildingConstruction").Network.Records.Single(item => item.Footprint.Definition.kind == BuildingKind.Kiosk);
        Equal(expectedKiosk.price, loadedKiosk.Price, "a save predating menu customization keeps its existing charge");
        Equal(expectedKiosk.revenue, loadedKiosk.Revenue, "a legacy save preserves lifetime accounts without fabricating recent income");
        Equal(0, loadedKiosk.ProfitPerMinute, "a legacy save with no recent history starts a fresh operating window");
        foreach (var group in catalog.Profile(BuildingKind.Kiosk).groups)
            Check(loadedKiosk.ChoiceId(group.id) == group.options[0].id, "a legacy save safely adopts the default menu: " + group.id);
        Check(!DeveloperMode.Enabled && !loaded.Economy.UnlimitedFunds, "loading a customized or legacy amenity never enables Developer Mode");
    }
}
