using System;
using System.Collections;
using System.Collections.Generic;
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

/// <summary>Production portrait inspectors and selection routing. Disposable Unity project only.</summary>
[InitializeOnLoad]
public static class PortraitInspectionValidation
{
    private const string Running = "PortraitInspectionValidation.running";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static BuildModeController park;
    private static int checks;
    private static double began;
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "PortraitInspectionValidationResults.txt");
    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, args);
    private static void Set(object owner, string name, object value) => owner.GetType().GetProperty(name, Hidden).SetValue(owner, value);
    private static SquareBuildGrid Grid => Field<SquareBuildGrid>(park, "grid");
    private static BuildingConstruction Buildings => Field<BuildingConstruction>(park, "buildingConstruction");
    private static CreatureWorld Creatures => Field<CreatureWorld>(park, "creatureWorld");
    private static CreatureInspection Creature => Field<CreatureInspection>(park, "creatureInspection");
    private static VisitorPresentation Visitor => Field<VisitorPresentation>(park, "visitorPresentation");
    private static StaffInspection Staff => Field<StaffInspection>(park, "staffInspection");
    private static Vector2Int C(int x, int y) => new Vector2Int(x, y);
    private static void Check(bool yes, string why)
    { if (!yes) throw new Exception(why); checks++; Debug.Log("PORTRAIT INSPECTION PASS: " + why); }
    private static void Click(Button button)
    {
        Check(button != null && button.gameObject.activeInHierarchy && button.interactable,
            "the real control is available: " + (button == null ? "missing" : button.name));
        button.onClick.Invoke(); Canvas.ForceUpdateCanvases();
    }
    private static void Inspect(CreatureAgent actor)
    {
        Call(park, "SelectTool", Enum.ToObject(typeof(BuildModeController).GetNestedType("Tool", BindingFlags.NonPublic), 0));
        Check((bool)Call(park, "TryInspectObject", actor.GetComponent<Collider>()), "actual collider selection routes " + actor.Definition.DisplayName);
        park.RefreshInterfacePresentation(); Canvas.ForceUpdateCanvases();
    }
    private static ParkBuildingRecord PlaceBuilding(BuildingKind kind, int x, int width = 1, int depth = 1, float height = 1)
    {
        var item = Field<BuildingDefinition[]>(park, "buildingCatalog").Single(value => value.kind == kind).Copy();
        item.width = width; item.depth = depth; item.entranceColumn = 0; item.height = height;
        item.visualPrefab = null; item.useVisualCatalogFallback = false;
        Check(Buildings.TryPlace(new BuildingFootprint(item, C(x, 4), 0)), "a real " + kind + " supplies the fixture's workplace");
        return Buildings.Network.Records.Last();
    }
    private static string Visible(RectTransform panel) => string.Join("\n", panel.GetComponentsInChildren<Text>()
        .Where(text => text.isActiveAndEnabled).Select(text => text.text));
    private static void Portrait(RectTransform panel, string name)
    {
        var creatureFrame = panel.GetComponent<CreaturePopupPresentation>();
        Check(panel.gameObject.activeInHierarchy && creatureFrame != null && panel.rect.height > panel.rect.width,
            name + " uses the requested portrait information frame");
        Check(creatureFrame.Definition == CreaturePopupDefinition.Current && creatureFrame.Definition.leftBird != null
            && creatureFrame.Definition.rightBird != null && creatureFrame.Definition.font.name == "BebasNeue",
            name + " shares the creature portrait artwork and font");
        Check(panel.GetComponentsInChildren<UIFramedPanel>(true).Length == 0,
            name + " has no old generic information frame");
        Check(panel.Find("Creature blue title plaque") != null && panel.Find("Burgundy bird niche") != null
            && panel.Find("Creature info plaque") != null, name + " retains the title, bird niche and red information card");
        Check(panel.GetComponentsInChildren<Text>(true).All(t => t.font == creatureFrame.Definition.font),
            name + " uses shared typography for normal and developer content");
        Check(panel.GetComponentsInChildren<ScrollRect>(true).Length == 0, name + " contains no ordinary or hidden scrolling fields");
        var style = creatureFrame.Definition;
        Check(Mathf.Abs(creatureFrame.ArtworkArea.y - style.headerRect.yMax - style.sectionGap) < .01f
            && Mathf.Abs(creatureFrame.InformationArea.y - creatureFrame.ArtworkArea.yMax - style.sectionGap) < .01f,
            name + " uses the same gap from title to portrait and portrait to facts");
        if (panel.Find("Creature actions surround") != null)
            Check(Mathf.Abs(creatureFrame.ActionsArea.y - creatureFrame.InformationArea.yMax - style.sectionGap) < .01f,
                name + " uses the same gap between the facts and actions borders");
        Check(panel.GetComponentsInChildren<LoadingScreenRoundedGraphic>(true).Count(graphic => graphic.name == "Left divider") >= 3,
            name + " uses centered fact headings with decorative divider lines");
    }
    private static void OnlyPanel(RectTransform expected)
    {
        foreach (var panel in new[] { Creature.PanelRect, Visitor.PanelRect, Staff.PanelRect,
            Field<BuildingInspection>(park, "buildingInspection").PanelRect, Field<EnclosurePresentation>(park, "enclosurePresentation").PanelRect })
            Check(panel.gameObject.activeSelf == (panel == expected), "selection shows only its matching inspector: " + panel.name);
    }
    private static void Capture(string name, RectTransform target, int width = 1280, int height = 720)
    {
        Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "SteampunkUIValidation"));
        var helper = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("SteampunkUIIntegrationValidation", false)).First(type => type != null);
        helper.GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { name, target.gameObject, width, height });
        foreach (var divider in target.GetComponentsInChildren<LoadingScreenRoundedGraphic>().Where(graphic => graphic.name == "Left divider" || graphic.name == "Right divider")) {
            var adjusted = divider.GetPixelAdjustedRect();
            Check(adjusted.width > 0 && adjusted.height > 0, name + " fact divider survives pixel rounding: " + divider.transform.parent.name);
        }
        var lines = target.GetComponentsInChildren<Text>().Select(text => text.name + ": font=" + text.fontSize
            + ", fitted=" + text.cachedTextGenerator.fontSizeUsedForBestFit + ", rect=" + text.rectTransform.rect + ", preferred=" + text.preferredHeight);
        File.WriteAllLines(Path.Combine(Directory.GetCurrentDirectory(), "LocalCache/SteampunkUIValidation/" + name + "-TextLayout.txt"), lines);
    }
    private static string CollectPages(Text text, Button next, int count)
    {
        var pages = new List<string>();
        for (int page = 0; page < count; page++)
        { Check(UIReportPages.Fits(text, text.text), "the current report page fits its actual text rectangle"); pages.Add(text.text); if (page + 1 < count) Click(next); }
        return Regex.Replace(string.Join("\n", pages), @"\s+", " ");
    }
    private static void HiddenDiagnostics(RectTransform panel, string subject)
    {
        string visible = Visible(panel);
        foreach (string value in new[] { "Health:", "Hunger:", "Energy:", "Fear:", "Patience:", "Willingness", "Decision:", "Shot:" })
            Check(!visible.Contains(value), subject + " hides " + value + " in ordinary play");
    }
    private static IEnumerator Frame(CreatureAgent actor, RectTransform panel)
    {
        var camera = park.GetComponent<IsometricCameraController>();
        camera.RestorePose(Grid.CellCenter(actor.Cell), 45, 18); camera.enabled = true;
        Inspect(actor);
        for (int frame = 0; frame < 10; frame++) yield return null;
        var corners = new Vector3[4]; panel.GetWorldCorners(corners);
        float left = RectTransformUtility.WorldToScreenPoint(null, corners[0]).x / Screen.width;
        var point = camera.GetComponent<Camera>().WorldToViewportPoint(actor.GetComponent<Collider>().bounds.center);
        Check(camera.IsFollowing && camera.FollowingTarget == actor.transform && point.z > 0 && point.x > .05f
            && point.x < left - .01f && point.y > .05f && point.y < .95f,
            "the camera follows its selected person or creature beside the portrait panel");
        camera.enabled = false;
    }
    static PortraitInspectionValidation()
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
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "PortraitInspectionValidation";
        if (File.Exists(Result)) File.Delete(Result);
        SessionState.SetBool(Running, true); EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 300) throw new Exception("Portrait inspection preparation failed or timed out.");
            if (steps.MoveNext()) return;
            steps = null; DeveloperMode.SetEnabled(false);
            File.WriteAllText(Result, "PASS: " + checks + " portrait creature, visitor, staff, workplace navigation, developer pages, camera and selection checks.");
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
            { width = 50, depth = 50, seed = 891144, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false;
        park.GetComponent<IsometricCameraController>().enabled = false; Time.timeScale = 0; DeveloperMode.SetEnabled(false);
        Check(ParkSaveStore.SavePath.Contains("PortraitInspectionValidation"), "the fixture uses its own isolated save identity");
        foreach (string name in new[] { "Enrichment trees", "Natural rocks" })
        {
            var group = GameObject.Find(name);
            if (group != null) foreach (var target in group.GetComponentsInChildren<DemolitionTarget>()) target.Demolish();
        }
        GameObject.Find("Prototype Landmarks")?.SetActive(false); Physics.SyncTransforms();
        PlaceBuilding(BuildingKind.ParkEntrance, 4);
        var workplace = PlaceBuilding(BuildingKind.ZookeeperHut, 12);
        var researcherHome = PlaceBuilding(BuildingKind.ResearchCentre, 20);
        for (int x = 4; x <= 20; x++) Check(Field<PathConstruction>(park, "paths").TryPlace(C(x, 3)), "public staff access connects tile " + C(x, 3));
        Buildings.Network.Refresh();
        Check(park.Personnel.TryHire(workplace) && park.Personnel.TryHire(researcherHome), "actual workplaces hire a keeper and researcher");
        var worker = park.Personnel.Staff.Single(item => item.Role == StaffRole.Zookeeper);
        Set(worker, "Task", StaffTask.Repairing); Set(worker, "Status", "staff.status.going_to_repair_a_damaged_fence");
        Set(worker.Actor, "Activity", CreatureActivity.Resting);
        var species = Resources.Load<CreatureDefinition>("Creatures/Chupacabra");
        Check(Creatures.TrySpawn(species, C(25, 16)), "a real creature supplies its own portrait inspector");
        var animal = Creatures.Agents.Last();
        Inspect(animal); Portrait(Creature.PanelRect, "Creature"); OnlyPanel(Creature.PanelRect);
        Check(Visible(Creature.PanelRect).Contains(species.DisplayName) && Creature.Information.Text.Contains(species.Origin)
            && Creature.MoveButton.gameObject.activeInHierarchy, "the restored portrait keeps creature identity and all actions");
        HiddenDiagnostics(Creature.PanelRect, "Creature"); yield return null;
        foreach(CreatureActivity activity in Enum.GetValues(typeof(CreatureActivity))) {
            Set(animal,"Activity",activity);Creature.Refresh();Canvas.ForceUpdateCanvases();
            var label=Creature.Information.Fields["activity"].Value;
            label.cachedTextGenerator.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size));
            Check(label.text==Loc.Enum(activity)&&label.cachedTextGenerator.vertexCount>4,"current activity actually renders visible glyphs: "+activity);
        }
        var personality=Creature.Information.Fields["personality"].Value;
        personality.cachedTextGenerator.Populate(personality.text,personality.GetGenerationSettings(personality.rectTransform.rect.size));
        Check(personality.text==animal.Personality.Name&&personality.cachedTextGenerator.vertexCount>4,"personality retains its own readable cell beside activity");
        Set(animal,"Activity",CreatureActivity.Resting);Creature.Refresh();Canvas.ForceUpdateCanvases();
        Capture("Portrait-Creature", Creature.PanelRect); Capture("Portrait-Creature-1920", Creature.PanelRect, 1920, 1080);
        var creatureFrame = Frame(animal, Creature.PanelRect); while (creatureFrame.MoveNext()) yield return creatureFrame.Current;

        park.Visitors.Definition.maximumVisitors = 8; VisitorAgent guest = null;
        for (int attempt = 0; attempt < 20 && guest == null; attempt++) guest = park.Visitors.TrySpawn();
        Check(guest != null, "the actual admission system creates a selected visitor");
        Set(guest, "Activity", VisitorActivity.SeekingFood); Set(guest, "Status", "visitor.status.walking_to_a_kiosk");
        Inspect(guest.Actor); Portrait(Visitor.PanelRect, "Visitor"); OnlyPanel(Visitor.PanelRect); HiddenDiagnostics(Visitor.PanelRect, "Visitor");
        Check(Visitor.Information.Text.Contains(guest.TypeSettings.DisplayName) && Visitor.Information.Text.Contains(Loc.Enum(guest.Activity))
            && Visitor.Information.Text.Contains(guest.Status) && Visitor.Information.Fields.ContainsKey("satisfaction"),
            "visitor information shows type, intent, real activity and satisfaction");
        Check(!Visitor.DeveloperTabButton.gameObject.activeInHierarchy && !Visitor.DeveloperDetailsRoot.activeInHierarchy,
            "ordinary visitors expose no developer controls or hidden statistics");
        Check(Visitor.PanelRect.Find("Creature actions surround") == null && Visitor.InfoPageCount == 1,
            "visitor information fits one red card without an empty actions box");
        Check(Visitor.Information.Fields.Values.All(field => field.Value.resizeTextForBestFit), "visitor fact values fit their individual sections");
        yield return null; Capture("Portrait-Visitor", Visitor.PanelRect); Capture("Portrait-Visitor-1920", Visitor.PanelRect, 1920, 1080);
        Set(guest, "PriceComplaint", "The current admission price feels expensive for this visit."); Visitor.Refresh();
        Check(Visitor.Information.Fields["feedback"].Value.gameObject.activeInHierarchy && Visitor.Information.Fields["feedback"].Value.text.Contains("expensive"), "visitor feedback appears as its own section when present");
        yield return null; Capture("Portrait-Visitor-Feedback", Visitor.PanelRect, 1024, 768);
        Set(guest, "PriceComplaint", ""); Visitor.Refresh();
        Check(!Visitor.Information.Fields["feedback"].Value.gameObject.activeInHierarchy, "empty feedback leaves no blank heading or divider");
        Loc.SetLanguage(GameLanguage.GERMAN); Visitor.Refresh();
        yield return null; Capture("Portrait-Visitor-German-Fallback", Visitor.PanelRect);
        Check(!Visitor.Information.Text.Contains("portrait.fact."), "new portrait captions fall back to English without exposing IDs");
        Loc.SetLanguage(GameLanguage.ENGLISH); Visitor.Refresh();
        var visitorFrame = Frame(guest.Actor, Visitor.PanelRect); while (visitorFrame.MoveNext()) yield return visitorFrame.Current;
        var inspectionCamera = park.GetComponent<IsometricCameraController>();
        float visitorZoom = (float)Call(inspectionCamera, "SelectionZoom");

        DeveloperMode.SetEnabled(true); Visitor.ShowDeveloperDetails(true);
        Check(Visitor.DeveloperDetailsRoot.activeInHierarchy && !Visitor.InfoRoot.activeInHierarchy && Visitor.PanelRect.GetComponentsInChildren<ScrollRect>(true).Length == 0,
            "visitor diagnostic pages replace ordinary content without scrolling");
        string visitorReport = CollectPages(Visitor.DeveloperDetailsText, Visitor.NextDetailsButton, Visitor.DetailsPageCount);
        Check(visitorReport.Contains("Health:") && visitorReport.Contains("Hunger:") && visitorReport.Contains("Patience left:"),
            "visitor quantitative data survives in developer pages; report=" + visitorReport);
        yield return null; Capture("Portrait-Visitor-Developer", Visitor.PanelRect);
        DeveloperMode.SetEnabled(false);
        Check(Visitor.InfoRoot.activeInHierarchy && !Visitor.DeveloperDetailsRoot.activeInHierarchy && !Visitor.DeveloperTabButton.gameObject.activeInHierarchy,
            "switching developer mode off immediately restores ordinary visitor information");

        Inspect(worker.Actor); Portrait(Staff.PanelRect, "Staff"); OnlyPanel(Staff.PanelRect); HiddenDiagnostics(Staff.PanelRect, "Staff");
        Check(Staff.Selected == worker && Staff.Information.Text.Contains(Loc.Enum(worker.Role)) && Staff.Information.Text.Contains(Loc.Enum(worker.Task))
            && Staff.Information.Text.Contains(worker.Status) && Staff.Information.Text.Contains(workplace.Footprint.Definition.DisplayName)
            && !Staff.Information.Text.Contains(Loc.Enum(CreatureActivity.Resting)),
            "staff display their real work task/status and workplace rather than generic actor locomotion");
        Check(Staff.WorkplaceButton.interactable, "a living employee has a valid workplace navigation action");
        Check(Staff.PanelRect.Find("Creature actions surround") != null
            && Staff.WorkplaceButton.GetComponent<ExhibitionButtonSkin>() != null,
            "staff workplace navigation uses the creature-style actions card and button");
        Check(Staff.Information.Fields.Values.All(field => field.Value.resizeTextForBestFit), "staff fact values fit their individual sections");
        yield return null; Capture("Portrait-Staff", Staff.PanelRect); Capture("Portrait-Staff-1920", Staff.PanelRect, 1920, 1080);
        var staffFrame = Frame(worker.Actor, Staff.PanelRect); while (staffFrame.MoveNext()) yield return staffFrame.Current;
        var savedTask = worker.Task; var savedStatus = worker.Status;
        Click(Staff.WorkplaceButton);
        var buildingPanel = Field<BuildingInspection>(park, "buildingInspection").PanelRect;
        var workplaceTransform = (Transform)Call(Buildings, "TransformFor", workplace);
        Check(!Staff.PanelRect.gameObject.activeSelf && Staff.Selected == null && buildingPanel.gameObject.activeSelf
            && Field<ParkBuildingRecord>(Field<BuildingInspection>(park, "buildingInspection"), "selected") == workplace,
            "Go to workplace opens the employee's exact building and closes staff inspection");
        Check(park.GetComponent<IsometricCameraController>().FollowingTarget == workplaceTransform && worker.Task == savedTask && worker.Status == savedStatus,
            "workplace navigation follows the building without cancelling or changing the employee's work");
        Check(Mathf.Abs((float)Call(inspectionCamera, "SelectionZoom") - visitorZoom) < .001f,
            "workplace navigation uses the same close inspection zoom as a visitor");

        var largeBuilding = PlaceBuilding(BuildingKind.ResearchCentre, 30, 8, 6, 12);
        var largeTransform = (Transform)Call(Buildings, "TransformFor", largeBuilding);
        inspectionCamera.RestorePose(largeTransform.position, 45, 30);
        Check((bool)Call(park, "TryInspectObject", largeTransform.GetComponent<Collider>()), "actual selection opens a large building's inspector");
        Check(Mathf.Abs((float)Call(inspectionCamera, "SelectionZoom") - visitorZoom) < .001f,
            "large building dimensions and horizontal panel height do not increase selection zoom");
        inspectionCamera.enabled = true;
        for (int i = 0; i < 180 && Mathf.Abs(inspectionCamera.SavedZoom - visitorZoom) > .025f; i++) yield return null;
        inspectionCamera.enabled = false;
        Check(inspectionCamera.IsFollowing && inspectionCamera.FollowingTarget == largeTransform
            && Mathf.Abs(inspectionCamera.SavedZoom - visitorZoom) < .05f,
            "the live camera zooms in to visitor distance while continuing to follow the selected large building");

        Inspect(worker.Actor); DeveloperMode.SetEnabled(true);
        string longStatus = string.Join("\n", Enumerable.Range(0, 35).Select(index => "Staff marker " + index.ToString("D2")));
        Set(worker, "Status", longStatus); Staff.Refresh(); Staff.ShowDeveloperDetails(true);
        Check(Staff.DeveloperDetailsRoot.activeInHierarchy && Staff.DetailsPageCount > 1, "long staff diagnostics use multiple measured pages");
        string staffReport = CollectPages(Staff.DeveloperDetailsText, Staff.NextDetailsButton, Staff.DetailsPageCount);
        foreach (int marker in Enumerable.Range(0, 35)) Check(staffReport.Contains("Staff marker " + marker.ToString("D2")), "staff report preserves status line " + marker);
        Check(staffReport.Contains("Health:") && staffReport.Contains("Decision:"), "staff diagnostic vitals and job timers remain developer-only");
        Set(worker, "Status", savedStatus); Staff.Refresh();
        yield return null; Capture("Portrait-Staff-Developer", Staff.PanelRect);
        DeveloperMode.SetEnabled(false);
        Check(Staff.InfoRoot.activeInHierarchy && !Staff.DeveloperDetailsRoot.activeInHierarchy && !Staff.DeveloperTabButton.gameObject.activeInHierarchy,
            "switching developer mode off immediately restores ordinary staff information");

        Check((bool)Call(Buildings, "TryRemove", workplace), "ordinary demolition removes the selected employee's workplace in the disposable park");
        Staff.Refresh();
        Check(Staff.PanelRect.gameObject.activeSelf && !Staff.WorkplaceButton.interactable
            && Staff.Information.Text.Contains(Loc.Text("staff.inspection.no_workplace")), "a removed workplace disables navigation immediately without dereferencing destroyed artwork");
        Staff.WorkplaceButton.onClick.Invoke();
        Check(Staff.Selected == worker && !buildingPanel.gameObject.activeSelf, "a stale disabled workplace click cannot open a destroyed building");
        worker.Actor.Health.Damage(worker.Actor.Health.Maximum); Staff.Refresh();
        Check(!Staff.PanelRect.gameObject.activeSelf, "zero-health staff disappear from inspection before delayed simulation cleanup");
        Inspect(guest.Actor); OnlyPanel(Visitor.PanelRect);
        Inspect(animal); OnlyPanel(Creature.PanelRect);
        yield return null;
    }
}
