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

/// <summary>Run only in the disposable validation project. Exercises real navigation and progression controls.</summary>
[InitializeOnLoad]
public static class ParkManagementProgressionValidation
{
    private const string Running = "ParkManagementProgressionValidation.running";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static double started;
    private static int checks;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "ParkManagementProgressionValidationResults.txt");
    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    private static object Call(object owner, string name, params object[] values) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, values);
    private static void Check(bool value, string why)
    { if (!value) throw new Exception(why); checks++; Debug.Log("MANAGEMENT PROGRESSION PASS: " + why); }
    private static Vector2Int C(int x, int z) => new Vector2Int(x, z);
    private static Button Button(Transform root, string name) => root.GetComponentsInChildren<Button>(true).Single(item => item.name == name);
    private static void Click(Button button)
    { Check(button != null && button.interactable && button.gameObject.activeInHierarchy, "the actual control is available: " + (button == null ? "missing" : button.name)); button.onClick.Invoke(); }

    static ParkManagementProgressionValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false); started = EditorApplication.timeSinceStartup; checks = 0; steps = Run();
        };
        EditorApplication.update += Tick;
    }
    public static void Start()
    {
        PlayerSettings.companyName = "MythologicumValidation";
        PlayerSettings.productName = "ParkManagementProgressionValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - started > 240)
                throw new Exception("Management progression validation failed scene preparation or timed out.");
            if (steps.MoveNext()) return;
            steps = null; DeveloperMode.SetEnabled(false);
            File.WriteAllText(Result, "PASS: " + checks + " management navigation, three-column research, rendered text, workplace ownership, top team icons, per-location mission progress and single-mission dispatch checks.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            steps = null; DeveloperMode.SetEnabled(false);
            File.WriteAllText(Result, "FAIL after " + checks + " checks: " + error);
            Debug.LogException(error); EditorApplication.Exit(1);
        }
    }

    private static ProgressionPresentation Open(BuildModeController park, string link)
    {
        var palette = Field<ConstructionPalette>(park, "palette");
        Click(Button(palette.Root.transform, "Park Management"));
        var management = Field<ParkManagementPresentation>(park, "parkManagement");
        var root = Field<GameObject>(management, "root");
        Check(management.IsOpen, "the bottom-left management icon opens Park Management");
        var navigation = Field<Button[]>(management, "tabs")
            .Concat(new[] { Field<Button>(management, "expeditionButton"), Field<Button>(management, "researchButton") }).ToArray();
        var parent = (RectTransform)navigation[0].transform.parent; Canvas.ForceUpdateCanvases();
        foreach (var button in navigation) Check(Fits((RectTransform)button.transform, parent), "the management navigation fits its panel: " + button.name);
        Click(Button(root.transform, link));
        var presentation = Field<ProgressionPresentation>(park, "management");
        Check(presentation.IsOpen && !management.IsOpen && !palette.IsOpen, "the management link opens one progression screen and closes the preceding menu: " + link);
        Check(Field<GameObject>(presentation, "map").activeSelf == (link == "Expeditions")
            && Field<GameObject>(presentation, "research").activeSelf == (link == "Research"), "only the requested progression screen is active");
        return presentation;
    }
    private static bool Fits(RectTransform child, RectTransform parent)
    {
        var corners = new Vector3[4]; child.GetWorldCorners(corners);
        return corners.All(corner =>
        {
            Vector2 local = parent.InverseTransformPoint(corner);
            return local.x >= parent.rect.xMin - .5f && local.x <= parent.rect.xMax + .5f
                && local.y >= parent.rect.yMin - .5f && local.y <= parent.rect.yMax + .5f;
        });
    }
    private static Rect BoundsIn(RectTransform child, RectTransform parent)
    {
        var corners = new Vector3[4]; child.GetWorldCorners(corners);
        var local = corners.Select(corner => (Vector2)parent.InverseTransformPoint(corner)).ToArray();
        return Rect.MinMaxRect(local.Min(point => point.x), local.Min(point => point.y),
            local.Max(point => point.x), local.Max(point => point.y));
    }
    private static void NoScrolling(ProgressionPresentation presentation)
    {
        foreach (string name in new[] { "map", "research" })
            Check(Field<GameObject>(presentation, name).GetComponentsInChildren<ScrollRect>(true).Length == 0,
                name + " uses fixed sections and pages, without scrolling text");
    }
    private static void CheckTeamIcons(ProgressionPresentation presentation, ParkProgression progression)
    {
        var icons = presentation.TeamIcons.Where(icon => icon.gameObject.activeInHierarchy).ToArray();
        Check(icons.Length == progression.Teams, "the top team strip displays one icon for each owned team");
        Check(icons.All(icon => icon.sprite != null && icon.preserveAspect), "team status uses actual artwork without stretching it");
        int greyed = icons.Count(icon => icon.color.grayscale < .75f
            && Mathf.Abs(icon.color.r - icon.color.g) < .02f && Mathf.Abs(icon.color.g - icon.color.b) < .02f);
        Check(greyed == progression.Teams - progression.AvailableTeams,
            "exactly the teams currently on expeditions are greyed out");
        var root = (RectTransform)Field<GameObject>(presentation, "map").transform;
        var mapBounds = BoundsIn(Field<RectTransform>(presentation, "mapArea"), root);
        Check(icons.All(icon => BoundsIn(icon.rectTransform, root).yMin >= mapBounds.yMax),
            "the available-team icons sit above the world map");
    }
    private static TechnologyResearchPresentation Research(ProgressionPresentation presentation)
        => Field<TechnologyResearchPresentation>(presentation, "researchUI");
    private static Button[] VisibleResearchActions(ProgressionPresentation presentation)
        => Research(presentation).StartButton.gameObject.activeInHierarchy
            ? new[] { Research(presentation).StartButton } : Array.Empty<Button>();
    private static int GlyphGeometry(IList<UIVertex> vertices, out Rect bounds)
    {
        int count = 0;
        float minimumX = float.PositiveInfinity, minimumY = float.PositiveInfinity;
        float maximumX = float.NegativeInfinity, maximumY = float.NegativeInfinity;
        for (int i = 0; i + 3 < vertices.Count; i += 4)
        {
            float left = float.PositiveInfinity, bottom = float.PositiveInfinity;
            float right = float.NegativeInfinity, top = float.NegativeInfinity;
            for (int corner = i; corner < i + 4; corner++)
            {
                Vector3 position = vertices[corner].position;
                left = Mathf.Min(left, position.x); right = Mathf.Max(right, position.x);
                bottom = Mathf.Min(bottom, position.y); top = Mathf.Max(top, position.y);
            }
            // Spaces and the generator's trailing NUL quad have no ink. A clipped
            // glyph can also retain metadata while its mesh is absent/degenerate.
            if (right - left <= .0001f || top - bottom <= .0001f) continue;
            count++;
            minimumX = Mathf.Min(minimumX, left); maximumX = Mathf.Max(maximumX, right);
            minimumY = Mathf.Min(minimumY, bottom); maximumY = Mathf.Max(maximumY, top);
        }
        bounds = count == 0 ? Rect.zero : Rect.MinMaxRect(minimumX, minimumY, maximumX, maximumY);
        return count;
    }
    private static void CheckRenderedText(Text details, string context)
    {
        if (details == null || !details.isActiveAndEnabled || string.IsNullOrWhiteSpace(details.text)) return;
        string raw = details.text;
        int hardLines = raw.Split('\n').Count(line => !string.IsNullOrWhiteSpace(line));
        // Metadata alone is insufficient: Truncate can retain every character/line
        // while dropping the final line's glyph mesh. Compare actual ink to the same
        // generator with overflow permitted, using UGUI Text.OnPopulateMesh's extents.
        var reference = new TextGenerator();
        try
        {
            Canvas.ForceUpdateCanvases();
            var settings = details.GetGenerationSettings(details.rectTransform.rect.size);
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            reference.Populate(raw, settings);
            Canvas.ForceUpdateCanvases();
            var actual = details.cachedTextGenerator;
            var vertices = actual.verts;
            int actualGlyphs = GlyphGeometry(vertices, out Rect actualBounds);
            int fullGlyphs = GlyphGeometry(reference.verts, out Rect fullBounds);
            float geometryTolerance = .02f * Mathf.Max(1f, details.pixelsPerUnit);
            string diagnostic = $"context={context}, text={raw.Replace("\r", "\\r").Replace("\n", "\\n")}, rawLength={raw.Length}, "
                + $"preferredH={details.preferredHeight:R}, rectH={details.rectTransform.rect.height:R}, rectW={details.rectTransform.rect.width:R}, "
                + $"pixelRect={details.GetPixelAdjustedRect()}, font={details.font.name}, fontSize={details.fontSize}, fontNativeSize={details.font.fontSize}, fontLineHeight={details.font.lineHeight}, "
                + $"lineSpacing={details.lineSpacing:R}, bestFit={details.resizeTextForBestFit}, supportRichText={details.supportRichText}, overflow={details.verticalOverflow}, "
                + $"actualLines={actual.lineCount}, hardLines={hardLines}, fullLines={reference.lineCount}, actualVisibleChars={actual.characterCountVisible}, fullVisibleChars={reference.characterCountVisible}, "
                + $"actualCharacters={actual.characters.Count}, lastLineStart={(actual.lines.Count == 0 ? -1 : actual.lines[actual.lines.Count - 1].startCharIdx)}, "
                + $"actualGlyphs={actualGlyphs}, fullGlyphs={fullGlyphs}, actualInkBounds={actualBounds}, fullInkBounds={fullBounds}, pixelsPerUnit={details.pixelsPerUnit:R}, "
                + $"vertexMinY={(vertices.Count == 0 ? 0 : vertices.Min(vertex => vertex.position.y)):R}, vertexMaxY={(vertices.Count == 0 ? 0 : vertices.Max(vertex => vertex.position.y)):R}";
            Debug.Log("TECHNOLOGY RENDER FIT: " + diagnostic);
            Check(actual.lineCount >= hardLines && actual.characterCountVisible >= reference.characterCountVisible
                && actualGlyphs == fullGlyphs && fullGlyphs > 0
                && Mathf.Abs(actualBounds.yMin - fullBounds.yMin) <= geometryTolerance
                && Mathf.Abs(actualBounds.yMax - fullBounds.yMax) <= geometryTolerance
                && Mathf.Abs(actualBounds.xMin - fullBounds.xMin) <= geometryTolerance
                && Mathf.Abs(actualBounds.xMax - fullBounds.xMax) <= geometryTolerance
                && details.preferredHeight <= details.rectTransform.rect.height + 1f,
                "selected research information is actually rendered without truncation; " + diagnostic);
        }
        finally { ((IDisposable)reference).Dispose(); }
    }
    private static void InspectOnly(BuildModeController park, ParkBuildingRecord record)
    {
        var selection = Object.FindObjectsByType<BuildingSelection>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(item => item.Record == record);
        Check((bool)Call(park, "TryInspectObject", selection.GetComponent<Collider>()), "the real object-selection route inspects " + record.Footprint.Definition.kind);
        var inspection = Field<BuildingInspection>(park, "buildingInspection");
        Check(Field<GameObject>(inspection, "panel").activeSelf && !Field<ProgressionPresentation>(park, "management").IsOpen,
            "clicking the workplace opens its normal inspector rather than a global progression screen");
        Check(Field<GameObject>(inspection, "panel").GetComponentsInChildren<Button>(true).All(button =>
            button.name != "Open expedition world map" && button.name != "Technology research"), "the inspector has no obsolete progression-launch buttons");
    }
    private static void SelectTechnology(ProgressionPresentation presentation, TechnologyDefinition technology, BuildModeController park)
    {
        var ui = Research(presentation);
        string categoryId = ui.Catalog.CategoryFor(technology.id).id;
        Click(ui.CategoryButtons.Single(button => button.name == "Research category " + categoryId));
        for (int i = 0; ui.PreviousItemsButton.interactable && i <= 100; i++) Click(ui.PreviousItemsButton);
        for (int i = 0; i <= 100; i++)
        {
            var item = ui.ItemButtons.FirstOrDefault(pair => pair.Key.id == technology.id && pair.Value.gameObject.activeInHierarchy);
            if (item.Value != null)
            {
                float balance = park.Economy.Balance; int projects = park.Progression.Projects.Count;
                Click(item.Value); presentation.Refresh(); Canvas.ForceUpdateCanvases();
                Check(ui.SelectedTechnologyId == technology.id && ui.SelectedCategoryId == categoryId,
                    "an icon selects its own technology and category: " + technology.id);
                Check(ui.SelectionTitleText.text.Contains(technology.DisplayName) && ui.DescriptionText.text.Contains(technology.Description),
                    "the right-hand information belongs to the selected icon: " + technology.id);
                Check(Mathf.Approximately(balance, park.Economy.Balance) && projects == park.Progression.Projects.Count,
                    "selecting an icon never purchases research: " + technology.id);
                CheckRenderedText(ui.DescriptionText, technology.id + " description");
                CheckRenderedText(ui.StateText, technology.id + " state");
                return;
            }
            if (!ui.NextItemsButton.interactable) break;
            Click(ui.NextItemsButton);
        }
        throw new Exception("Technology is not reachable through its category and icon pages: " + technology.id);
    }
    private static void SelectCentre(ProgressionPresentation presentation, ParkBuildingRecord record)
    {
        var ui = Research(presentation);
        for (int i = 0; i < 20 && ui.Home != record; i++) Click(ui.NextCentreButton);
        Check(ui.Home == record, "the screen selects the intended researcher workplace without clicking its building");
    }
    private static void CheckImportedCatalog(TechnologyResearchPresentation ui, ParkProgression progression)
    {
        Check(ui.Catalog != null && ui.Catalog == Resources.Load<ResearchPresentationDefinition>("ResearchPresentation")
            && ui.Catalog.gridColumns == 3 && ui.Catalog.gridRows == 4,
            "Unity imports the shipped research catalogue with its intended three-column, four-row icon grid");
        var expected = new Dictionary<string, int>
            { { "amenities", 2 }, { "attractions", 10 }, { "containment", 6 }, { "staff", 1 }, { "expeditions", 2 }, { "other", 0 } };
        Check(progression.Rules.technologies.Length == 21 && ui.Catalog.items.Length == 21
            && ui.Catalog.items.Select(item => item.technologyId).Distinct().Count() == 21,
            "Unity imports all twenty-one individual technology icon assignments without discarded YAML entries");
        foreach (var category in expected)
            Check(progression.Rules.technologies.Count(technology => ui.Catalog.CategoryFor(technology.id).id == category.Key) == category.Value,
                "the imported research category has its complete intended membership: " + category.Key + " = " + category.Value);
        foreach (var technology in progression.Rules.technologies)
        {
            var item = ui.Catalog.Item(technology.id);
            Check(item != null && item.icon != null && ui.Catalog.IconFor(technology.id) == item.icon
                && AssetDatabase.GetAssetPath(item.icon).StartsWith("Assets/Mythologicum/UI/", StringComparison.Ordinal),
                "the imported technology uses its own assigned project UI sprite: " + technology.id);
        }
        Check(ui.Catalog.CategoryFor("validation-future-technology").id == "other"
            && ui.Catalog.IconFor("validation-future-technology") != null,
            "a future unassigned technology retains a usable fallback category and theme icon");
    }
    private static string NormalizeWords(string value)
        => string.Join(" ", value.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries));
    private static void CheckLongDescription(ProgressionPresentation presentation, TechnologyDefinition technology, BuildModeController park)
    {
        SelectTechnology(presentation, technology, park);
        var ui = Research(presentation); string original = technology.description;
        string longText = string.Join(" ", Enumerable.Range(1, 120).Select(index => "Research-description-" + index));
        try
        {
            technology.description = longText; presentation.Refresh(); Canvas.ForceUpdateCanvases();
            var next = Field<Button>(ui, "nextDescription"); var previous = Field<Button>(ui, "previousDescription");
            Check(next.gameObject.activeInHierarchy && next.interactable && !previous.interactable,
                "a future long description gains explicit page controls without creating a text scroller");
            var pages = new List<string>();
            for (int page = 0; page < 200; page++)
            {
                pages.Add(ui.DescriptionText.text); CheckRenderedText(ui.DescriptionText, "long description page " + page);
                if (!next.interactable) break;
                Click(next); Canvas.ForceUpdateCanvases();
            }
            Check(pages.Count > 1 && !next.interactable && previous.interactable
                && NormalizeWords(string.Join(" ", pages)) == NormalizeWords(longText),
                "description pages preserve every word exactly once and stop at the final page");
            Check(ui.Root.GetComponentsInChildren<ScrollRect>(true).Length == 0,
                "even long future research descriptions use pages and never introduce a scrolling text field");
            while (previous.interactable) Click(previous);
            Check(ui.DescriptionText.text == pages[0], "the previous-description control returns to the original first page");
        }
        finally { technology.description = original; presentation.Refresh(); }
    }

    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions
            { width = 50, depth = 50, seed = 778899, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        DeveloperMode.SetEnabled(true); park.Visitors.Definition.maximumVisitors = 0;
        Call(park, "SelectTool", Enum.ToObject(typeof(BuildModeController).GetNestedType("Tool", BindingFlags.NonPublic), 0));
        Check(Application.companyName == "MythologicumValidation" && Application.productName == "ParkManagementProgressionValidation"
            && ParkSaveStore.SavePath.Contains("ParkManagementProgressionValidation"), "the fixture uses an isolated save and settings identity");
        var presentation = Open(park, "Expeditions"); NoScrolling(presentation);
        var pins = Field<List<KeyValuePair<ExpeditionRegion, Button>>>(presentation, "pins");
        Check(pins.Count == 23 && pins.All(pair => pair.Value.gameObject.activeInHierarchy)
            && new HashSet<string>(pins.Select(pair => pair.Key.id)).SetEquals(WorldRegionCatalog.RegionIds), "all twenty-three permanent regions remain visible at once");
        Check(!Field<Button>(presentation, "buyTeam").interactable && !Field<Button>(presentation, "buyRegion").interactable
            && !Field<Button>(presentation, "send").interactable, "the map opens before construction but cannot dispatch without an expedition centre");
        Check(park.CloseManagementWindow() && !presentation.IsOpen && !GameSaveMenu.IsOpen, "the normal Escape close route dismisses the map without opening Pause");
        presentation = Open(park, "Research");
        CheckImportedCatalog(Research(presentation), park.Progression);
        Check(Research(presentation).Home == null && !string.IsNullOrWhiteSpace(Research(presentation).StateText.text),
            "research opens before construction and explains its missing workplace");
        var missingCentreActions = VisibleResearchActions(presentation);
        Check(missingCentreActions.Length > 0 && missingCentreActions.All(button => !button.interactable),
            "no research purchase is available without a research centre");
        presentation.Close();

        foreach (string groupName in new[] { "Enrichment trees", "Natural rocks" })
        {
            var group = GameObject.Find(groupName);
            if (group != null) foreach (var item in group.GetComponentsInChildren<DemolitionTarget>()) item.Demolish();
        }
        GameObject.Find("Prototype Landmarks")?.SetActive(false); Physics.SyncTransforms();
        var buildings = Field<BuildingConstruction>(park, "buildingConstruction"); var paths = Field<PathConstruction>(park, "paths");
        var definitions = Field<BuildingDefinition[]>(park, "buildingCatalog");
        ParkBuildingRecord Place(BuildingKind kind, int x)
        {
            var definition = definitions.Single(item => item.kind == kind).Copy();
            definition.width = definition.depth = 1; definition.entranceColumn = 0; definition.visualPrefab = null;
            Check(buildings.TryPlace(new BuildingFootprint(definition, C(x, 3), 0)), "the ordinary placer constructs " + kind);
            return buildings.Network.Records.Last();
        }
        Place(BuildingKind.ParkEntrance, 2); var expedition = Place(BuildingKind.ExpeditionCentre, 5);
        var labOne = Place(BuildingKind.ResearchCentre, 8); var labTwo = Place(BuildingKind.ResearchCentre, 11);
        for (int x = 1; x <= 12; x++) Check(paths.TryPlace(C(x, 1)), "the public backbone path places normally");
        foreach (int x in new[] { 2, 5, 8, 11 }) Check(paths.TryPlace(C(x, 2)), "a separate path branch connects each workplace");
        buildings.Network.Refresh(); Check(expedition.IsOpen && labOne.IsOpen && labTwo.IsOpen, "both systems retain their ordinary entrance-connected building requirement");
        InspectOnly(park, expedition); InspectOnly(park, labOne);
        presentation = Open(park, "Research");
        var unstaffedActions = VisibleResearchActions(presentation);
        Check(Research(presentation).Home != null && unstaffedActions.Length > 0 && unstaffedActions.All(button => !button.interactable),
            "an open but unstaffed research centre still requires a researcher");
        Check(park.Personnel.TryHire(labOne) && park.Personnel.TryHire(labTwo), "ordinary staff hiring supplies both research workplaces");
        presentation.Refresh(); presentation.Close();

        presentation = Open(park, "Expeditions");
        while (park.Progression.Teams < 4) Click(Field<Button>(presentation, "buyTeam"));
        CheckTeamIcons(presentation, park.Progression);
        foreach (string region in new[] { "north-america", "east-asia", "western-europe" })
        {
            Click(pins.Single(pair => pair.Key.id == region).Value);
            if (!park.Progression.HasAccess(region)) Click(Field<Button>(presentation, "buyRegion"));
            var difficulties = Field<List<KeyValuePair<ExpeditionDifficulty, Button>>>(presentation, "difficulties");
            Click(difficulties.First(pair => park.Progression.Eligible(region, pair.Key.id).Count > 0).Value);
            Click(Field<Button>(presentation, "send"));
            Check(park.Progression.Missions.Last().region == region, "a real management-launched expedition uses the selected canonical region");
            CheckTeamIcons(presentation, park.Progression);
            Check(!Field<Button>(presentation, "send").interactable && park.Progression.AvailableTeams > 0,
                "an occupied location prevents dispatch even while spare teams remain available: " + region);
            int missionCount = park.Progression.Missions.Count, availableTeams = park.Progression.AvailableTeams;
            float balance = park.Economy.Balance;
            Field<Button>(presentation, "send").onClick.Invoke(); presentation.Refresh();
            Check(park.Progression.Missions.Count == missionCount && park.Progression.AvailableTeams == availableTeams
                && Mathf.Approximately(park.Economy.Balance, balance),
                "even a forced dispatch callback cannot duplicate an occupied location or charge for it: " + region);
        }
        Check(park.Progression.Missions.Count == 3 && park.Progression.Missions.Select(mission => mission.region).Distinct().Count() == 3,
            "missions to different locations can coexist through the global controls");
        park.Progression.Tick(park.Progression.Missions.Min(mission => mission.duration) * .25f); presentation.Refresh();
        foreach (var mission in park.Progression.Missions)
        {
            Click(pins.Single(pair => pair.Key.id == mission.region).Value);
            Check(Field<Text>(presentation, "regionText").text.Contains(park.Progression.Region(mission.region).DisplayName),
                "clicking the location shows the selected mission's region without a mission pager");
            Check(presentation.MissionProgressFill.gameObject.activeInHierarchy && presentation.MissionProgressFill.type == Image.Type.Filled
                && presentation.MissionProgressFill.fillMethod == Image.FillMethod.Horizontal
                && Mathf.Approximately(presentation.MissionProgressFill.fillAmount, 1 - mission.remaining / mission.duration)
                && !string.IsNullOrWhiteSpace(presentation.MissionProgressText.text)
                && !string.IsNullOrWhiteSpace(presentation.MissionStatusText.text),
                "the selected location displays its real running mission and live progress: " + mission.region);
            CheckRenderedText(presentation.MissionProgressText, mission.region + " expedition progress");
            CheckRenderedText(presentation.MissionStatusText, mission.region + " expedition status");
            CheckRenderedText(Field<Text>(presentation, "regionText"), mission.region + " expedition region");
            CheckRenderedText(Field<Text>(presentation, "missionPreview"), mission.region + " expedition preview");
        }
        Click(pins.First(pair => park.Progression.ActiveMission(pair.Key.id) == null).Value);
        Check(Mathf.Approximately(presentation.MissionProgressFill.fillAmount, 0),
            "selecting an idle location does not display progress belonging to another region");
        Click(pins.Single(pair => pair.Key.id == park.Progression.Missions.Last().region).Value);
        park.Progression.Tick(park.Progression.Missions.Max(mission => mission.remaining) + 1); presentation.Refresh();
        Check(park.Progression.Missions.Count == 0 && Mathf.Approximately(presentation.MissionProgressFill.fillAmount, 0)
            && Field<Button>(presentation, "send").interactable,
            "mission completion clears the selected location's progress and permits another expedition");
        CheckTeamIcons(presentation, park.Progression);
        presentation.Close();

        presentation = Open(park, "Research"); NoScrolling(presentation);
        var ui = Research(presentation); var seen = new HashSet<string>();
        var categories = ui.CategoryButtons.Where(button => button.gameObject.activeInHierarchy).Select(button => button.name).ToArray();
        Check(categories.Length >= 5, "the left-hand category list exposes the park's distinct research subjects");
        foreach (string category in categories)
        {
            Click(ui.CategoryButtons.Single(button => button.name == category));
            Canvas.ForceUpdateCanvases();
            var items = ui.ItemButtons.Where(pair => pair.Value.gameObject.activeInHierarchy).ToArray();
            Check(ui.ItemPage == 0 && ui.ItemPageCount == 1
                && !ui.PreviousItemsButton.gameObject.activeInHierarchy && !ui.NextItemsButton.gameObject.activeInHierarchy,
                "the complete current category fits in one grid without visible item paging: " + category);
            Check(items.Length > 0 && items.Length == park.Progression.Rules.technologies.Count(technology =>
                ui.Catalog.CategoryFor(technology.id).id == ui.SelectedCategoryId),
                "all current items in the selected category are visible together: " + category);
            if (items.Length >= 3)
            {
                var firstRow = items.Take(3).Select(item => BoundsIn((RectTransform)item.Value.transform, (RectTransform)ui.Root.transform).center).ToArray();
                Check(firstRow[0].x < firstRow[1].x && firstRow[1].x < firstRow[2].x
                    && Mathf.Abs(firstRow[0].y - firstRow[1].y) < .01f && Mathf.Abs(firstRow[1].y - firstRow[2].y) < .01f,
                    "the research grid shows three square icon tiles side by side: " + category);
            }
            for (int left = 0; left < items.Length; left++) for (int right = left + 1; right < items.Length; right++)
            {
                var firstBounds = BoundsIn((RectTransform)items[left].Value.transform, (RectTransform)ui.Root.transform);
                var secondBounds = BoundsIn((RectTransform)items[right].Value.transform, (RectTransform)ui.Root.transform);
                Check(!firstBounds.Overlaps(secondBounds), "neighbouring research icon tiles never overlap: "
                    + items[left].Key.id + " / " + items[right].Key.id);
            }
            foreach (var technology in items.Select(pair => pair.Key))
            {
                var item = ui.ItemButtons.Single(pair => pair.Key.id == technology.id);
                var rect = (RectTransform)item.Value.transform;
                Check(Mathf.Abs(rect.rect.width - rect.rect.height) < .01f && Fits(rect, (RectTransform)rect.parent),
                    "the centre research icon is square and fits its grid: " + item.Key.id);
                Check(item.Value.GetComponentsInChildren<Image>().Any(image => image != item.Value.targetGraphic
                    && image.sprite != null && image.preserveAspect), "the technology has actual icon artwork: " + item.Key.id);
                Check(seen.Add(item.Key.id), "each technology appears only once across categories: " + item.Key.id);
                float before = park.Economy.Balance; int projects = park.Progression.Projects.Count;
                Click(item.Value); presentation.Refresh(); Canvas.ForceUpdateCanvases();
                Check(ui.SelectedTechnologyId == item.Key.id && ui.SelectionTitleText.text.Contains(item.Key.DisplayName)
                    && ui.DescriptionText.text.Contains(item.Key.Description), "selecting a square updates its right-hand details: " + item.Key.id);
                Check(Mathf.Approximately(before, park.Economy.Balance) && park.Progression.Projects.Count == projects,
                    "browsing an icon spends no money and starts no project: " + item.Key.id);
                CheckRenderedText(ui.DescriptionText, item.Key.id + " description");
            }
            foreach (var text in ui.Root.GetComponentsInChildren<Text>())
                CheckRenderedText(text, category + " / " + text.name);
        }
        Check(seen.SetEquals(park.Progression.Rules.technologies.Select(item => item.id)),
            "all twenty-one current technologies remain reachable exactly once without item paging");
        CheckLongDescription(presentation, park.Progression.Technology("food-service"), park);
        var first = ui.Home; var second = first == labOne ? labTwo : labOne;
        var reinforced = park.Progression.Technology("reinforced-fences"); SelectTechnology(presentation, reinforced, park);
        Check(reinforced.prerequisites.Any(id => !park.Progression.Completed(id)) && !ui.StartButton.interactable,
            "a locked technology can be inspected but its unfinished prerequisite prevents starting it in a free staffed centre");
        var food = park.Progression.Technology("food-service");
        SelectTechnology(presentation, food, park);
        DeveloperMode.SetEnabled(false); float originalBalance = park.Economy.Balance;
        park.Economy.Restore(0, 0, 0, false); presentation.Refresh();
        Check(!ui.StartButton.interactable, "a selected available technology cannot be purchased without its cost");
        park.Economy.Restore(originalBalance, 0, 0, false); presentation.Refresh();
        Check(ui.StartButton.interactable, "an eligible selected technology becomes available when funds return");
        Click(ui.StartButton); presentation.Refresh();
        var firstProject = park.Progression.ActiveProject(first);
        Check(firstProject != null && firstProject.Definition == food, "starting a project from management assigns the selected research centre");
        SelectCentre(presentation, second);
        var rest = park.Progression.Technology("visitor-rest"); SelectTechnology(presentation, rest, park); Click(ui.StartButton); presentation.Refresh();
        var secondProject = park.Progression.ActiveProject(second);
        Check(secondProject != null && secondProject.Definition == rest && park.Progression.Projects.Count == 2,
            "two research centres retain independent projects without selecting their world objects");
        park.Progression.AdvanceResearch(first, 5); presentation.Refresh();
        Check(firstProject.Work == 5 && secondProject.Work == 0, "research work cannot cross from one selected workplace to another");
        SelectCentre(presentation, first);
        Check(ui.CurrentProjectText.text.Contains(food.DisplayName)
            && ui.ProgressFill.type == Image.Type.Filled && ui.ProgressFill.fillMethod == Image.FillMethod.Horizontal
            && Mathf.Approximately(ui.ProgressFill.fillAmount, firstProject.Work / food.workSeconds),
            "the bottom progress band displays the selected centre's real current project and work fraction");
        SelectTechnology(presentation, park.Progression.Technology("reinforced-fences"), park);
        Check(ui.CurrentProjectText.text.Contains(food.DisplayName) && Mathf.Approximately(ui.ProgressFill.fillAmount, firstProject.Work / food.workSeconds)
            && park.Progression.ActiveProject(first) == firstProject && !ui.StartButton.interactable,
            "browsing a different locked item changes details without replacing the current research or its bottom progress");
        SelectCentre(presentation, second);
        park.Progression.AdvanceResearch(second, 3); presentation.Refresh(); float workBeforeDisconnect = secondProject.Work;
        var branch = Field<Dictionary<Vector2Int, GameObject>>(paths, "tiles")[second.Footprint.AccessCell];
        Check(branch.GetComponent<DemolitionTarget>().Demolish(), "the normal demolition tool can disconnect only the selected research workplace");
        buildings.Network.Refresh(); presentation.Refresh();
        Check(!second.IsOpen && first.IsOpen && ui.Home == second, "a disconnected selected centre remains inspectable while another centre stays open");
        park.Progression.AdvanceResearch(second, 5);
        var disconnectedActions = VisibleResearchActions(presentation);
        Check(secondProject.Work == workBeforeDisconnect && disconnectedActions.Length > 0 && disconnectedActions.All(button => !button.interactable)
            && Mathf.Approximately(ui.ProgressFill.fillAmount, workBeforeDisconnect / rest.workSeconds),
            "disconnection pauses the same project and disables research actions; work=" + secondProject.Work.ToString("R")
                + ", visible actions=" + disconnectedActions.Length + ", enabled=" + string.Join(", ", disconnectedActions.Where(button => button.interactable).Select(button => button.name)));
        Check(paths.TryPlace(second.Footprint.AccessCell), "the same branch can be rebuilt"); buildings.Network.Refresh(); presentation.Refresh();
        park.Progression.AdvanceResearch(second, 2); Check(secondProject.Work == workBeforeDisconnect + 2, "reconnection resumes the existing project without re-purchasing it");
        var secondSelection = Object.FindObjectsByType<BuildingSelection>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(item => item.Record == second);
        Check(secondSelection.GetComponent<DemolitionTarget>().Demolish(), "the selected centre can be demolished normally");
        park.Progression.Tick(.1f); presentation.Refresh();
        Check(ui.Home == first && park.Progression.ActiveProject(first) == firstProject
            && park.Progression.ActiveProject(second) == null, "demolition selects a surviving centre without moving or duplicating the lost project");
        Check(!ui.PreviousCentreButton.interactable && !ui.NextCentreButton.interactable,
            "a single surviving research centre has no misleading selector action");
        park.Progression.AdvanceResearch(first, food.workSeconds + 1); presentation.Refresh();
        Check(park.Progression.Completed(food.id) && park.Progression.ActiveProject(first) == null && ui.ProgressFill.fillAmount == 0,
            "finishing the actual work completes the technology and releases the selected centre");
        SelectTechnology(presentation, food, park);
        Check(!ui.StartButton.interactable, "completed technology remains inspectable but cannot be purchased twice");
        var firstSelection = Object.FindObjectsByType<BuildingSelection>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(item => item.Record == first);
        Check(firstSelection.GetComponent<DemolitionTarget>().Demolish(), "the final research workplace can be removed");
        park.Progression.Tick(.1f); presentation.Refresh();
        Check(ui.Home == null && presentation.IsOpen && park.Progression.Projects.Count == 0,
            "removing all centres leaves an informative research screen instead of a missing-reference error");
        Check(park.CloseManagementWindow() && !presentation.IsOpen && !GameSaveMenu.IsOpen, "the ordinary close route dismisses global research without pausing");
        presentation = Open(park, "Expeditions");
        var expeditionSelection = Object.FindObjectsByType<BuildingSelection>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(item => item.Record == expedition);
        Check(expeditionSelection.GetComponent<DemolitionTarget>().Demolish(), "the expedition centre can also be removed while its global screen is open");
        presentation.Refresh();
        Check(!Field<Button>(presentation, "buyTeam").interactable && !Field<Button>(presentation, "send").interactable && presentation.IsOpen,
            "the world map remains usable for preview while missing-centre actions are disabled");
        Check(park.CloseManagementWindow() && !presentation.IsOpen, "the global map still closes normally after its centre is removed");
    }
}
