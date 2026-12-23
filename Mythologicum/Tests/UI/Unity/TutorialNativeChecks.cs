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

[InitializeOnLoad] public static class TutorialNativeChecks
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static IEnumerator steps;
    private static double began;
    private static readonly List<string> results = new List<string>();
    private static string Result => Path.Combine(Directory.GetCurrentDirectory(), "TutorialResults.txt");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);
    private static Vector2Int V(int x, int z) => new Vector2Int(x, z);
    private static void Check(bool yes, string why) { if (!yes) throw new Exception(why); results.Add("PASS: " + why); }
    static TutorialNativeChecks()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("TutorialChecks.running", false)) return;
            SessionState.SetBool("TutorialChecks.running", false); steps = Run(); began = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += () => {
            if (steps == null || !Application.isPlaying) return;
            try {
                if (EditorApplication.timeSinceStartup - began > 360) throw new Exception("Timed out");
                EditorApplication.QueuePlayerLoopUpdate(); if (steps.MoveNext()) return;
                steps = null; results.Add("PASS: " + results.Count + " tutorial, real gameplay checks, UI and save continuity assertions.");
                File.WriteAllLines(Result, results); EditorApplication.Exit(0);
            } catch (Exception error) {
                (steps as IDisposable)?.Dispose(); steps = null; results.Add("FAIL: " + error);
                File.WriteAllLines(Result, results); Debug.LogException(error); EditorApplication.Exit(1);
            }
        };
    }
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        PlayerSettings.companyName = "MythologicumValidation"; PlayerSettings.productName = "TutorialValidation";
        CreateDefinition();
        if (File.Exists(Result)) File.Delete(Result); SessionState.SetBool("TutorialChecks.running", true);
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity"); EditorApplication.EnterPlaymode();
    }
    public static void CreateDefinition()
    {
        const string folder = "Assets/Mythologicum/Resources/Tutorial";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Mythologicum/Resources", "Tutorial");
        const string path = folder + "/FirstParkTutorial.asset";
        var existing = AssetDatabase.LoadAssetAtPath<TutorialDefinition>(path);
        if (existing != null) return;
        var definition = ScriptableObject.CreateInstance<TutorialDefinition>();
        definition.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Mythologicum/UI/Fonts/BebasNeue.ttf");
        definition.managerPortrait = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Mythologicum/UI/Art/Silhouette.png");
        definition.steps = TutorialDefinition.FirstParkSteps(); AssetDatabase.CreateAsset(definition, path); AssetDatabase.SaveAssets();
    }
    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        var main = Object.FindFirstObjectByType<MainMenuPresentation>();
        main.GetComponentsInChildren<Button>(true).Single(b => b.name == "New Game").onClick.Invoke();
        var button = main.GetComponentsInChildren<Button>(true).Single(b => b.name == "Tutorial");
        Check(button.gameObject.activeInHierarchy && button.interactable, "The real main-menu Tutorial button is enabled"); button.onClick.Invoke();
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        var tutorial = park.Tutorial; tutorial.enabled = false;
        var grid = Field<SquareBuildGrid>(park, "grid"); var world = Field<CreatureWorld>(park, "creatureWorld");
        var definition = tutorial.Definition;
        Check(tutorial != null && grid.Width == 32 && grid.Depth == 32 && grid.CityPark && park.MapOptions.seed == 1851, "Tutorial starts directly on its fixed small city-park map");
        Check(park.MapOptions.ponds == NaturalPondMode.None && park.Economy.Balance == definition.startingFunds, "Training map has no ponds and uses its dedicated finite starting capital");
        Check(definition.managerPortrait != null && tutorial.View.Portrait.sprite == definition.managerPortrait && definition.font.name == "BebasNeue", "Imported silhouette and BebasNeue are used by the manager dialogue");
        Check(definition.steps.Length == 31 && definition.steps.Select(s => s.id).Distinct().Count() == 31, "All tutorial steps have stable unique IDs");
        Check(definition.steps.All(s => Loc.Has(s.title) && Loc.Has(s.dialogue) && Loc.Has(s.objective)), "Every title, instruction and objective has an English localization ID");
        Check(tutorial.View.GetComponentsInChildren<ScrollRect>(true).Length == 0, "Tutorial instructions need no scrolling");
        void Poll() { typeof(TutorialController).GetField("nextCheck", Hidden).SetValue(tutorial, 0f); Call(tutorial, "Update"); }
        void Begin(string id) { Check(tutorial.Current.id == id, "Reached tutorial task: " + id); tutorial.View.ContinueButton.onClick.Invoke(); }
        void Passed(string id) { Poll(); Check(tutorial.State.completed.Contains(id), "Actual gameplay completes task: " + id); }
        Poll();
        Check(tutorial.View.DialogueText.text.Contains("Director") && tutorial.View.ObjectiveText.text.Contains("Continue"), "Manager welcomes the new director and the top-left box shows the current objective");
        Canvas.ForceUpdateCanvases(); Check(tutorial.View.ReviewButton.GetComponentInChildren<Text>().cachedTextGenerator.vertexCount > 0, "The compact Briefing button has visible glyphs");
        var portraitRect = tutorial.View.Portrait.rectTransform; var portraitFrame = (RectTransform)portraitRect.parent;
        Check(Vector3.Distance(portraitRect.TransformPoint(portraitRect.rect.center), portraitFrame.TransformPoint(portraitFrame.rect.center)) < .01f,
            "The manager silhouette remains centered in its frame");
        Check(!tutorial.View.DialogueText.GetComponentInParent<ExhibitionSurface>().Burgundy, "Dialogue text uses the blue exhibition surface instead of red fabric");
        var dialogueCorners = new Vector3[4]; var dockCorners = new Vector3[4];
        tutorial.View.Dialogue.GetWorldCorners(dialogueCorners); Object.FindFirstObjectByType<GameHudPresentation>().LeftDock.GetWorldCorners(dockCorners);
        Check(dialogueCorners[0].x > dockCorners[2].x, "The right-shifted dialogue clears the construction and action buttons");
        Check(!Loc.Text("tutorial.enclosure.dialogue").Contains("Ctrl") && !Loc.Text("tutorial.creature.dialogue").Contains("developer"), "Player briefings explain the visible undo button and omit developer mode");
        Capture(tutorial.View, "Tutorial-Welcome", 1280, 720);
        Begin("welcome"); Begin("camera_move");
        var camera = park.GetComponent<IsometricCameraController>(); camera.enabled = false;
        camera.FocusOn(camera.SavedFocus + Vector3.right * (definition.cameraMoveDistance + 1)); Passed("camera_move");
        Begin("camera_rotate"); camera.RestorePose(camera.SavedFocus, camera.SavedYaw + definition.cameraRotateDegrees + 1, camera.SavedZoom); Passed("camera_rotate");
        Begin("camera_zoom"); camera.RestorePose(camera.SavedFocus, camera.SavedYaw, camera.SavedZoom + definition.cameraZoomDistance + 1); Passed("camera_zoom");
        foreach (var name in new[] { "Enrichment trees", "Natural rocks" }) {
            var root = GameObject.Find(name); if (root != null) foreach (var target in root.GetComponentsInChildren<DemolitionTarget>()) target.Demolish();
        }
        Begin("entrance"); Poll(); Check(tutorial.Current.id == "entrance", "An unfulfilled construction objective cannot be clicked through");
        var buildings = Field<BuildingConstruction>(park, "buildingConstruction"); var paths = Field<PathConstruction>(park, "paths");
        var catalog = Field<BuildingDefinition[]>(park, "buildingCatalog");
        var entrance = grid.SnapEntrance(catalog.Single(b => b.kind == BuildingKind.ParkEntrance), grid.CellCenter(V(16, 0)));
        Check(buildings.TryPlace(entrance), "Place the actual boundary park entrance"); Passed("entrance");
        Begin("paths"); Check(paths.TryPlace(entrance.AccessCell), "Lay the entrance's public access tile"); buildings.Network.Refresh(); Passed("paths");
        void Connect(Vector2Int goal) {
            var route = new VisitorNavigation(grid, park.Barriers).FindPath(entrance.AccessCell, goal, true);
            Check(route.Count > 0, "Find a physical public approach to " + goal);
            foreach (var cell in route) if (grid.ContentAt(cell) == BuildCellContent.Empty) Check(paths.TryPlace(cell), "Construct public path " + cell);
            buildings.Network.Refresh();
        }
        ParkBuildingRecord Place(BuildingKind kind, int x, int z) {
            var profile = catalog.Single(b => b.kind == kind);
            var footprint = kind == BuildingKind.ExpeditionCentre ? grid.SnapEntrance(profile, grid.CellCenter(V(x, z))) : new BuildingFootprint(profile, V(x, z), 0);
            Check(buildings.TryPlace(footprint), "Place actual " + kind + " footprint"); var record = buildings.Network.Records.Last(); Connect(footprint.AccessCell); return record;
        }
        Begin("laboratory"); var lab = Place(BuildingKind.ResearchCentre, 3, 8); Passed("laboratory");
        Begin("researchers"); Check(park.Personnel.TryHire(lab), "Hire a real researcher"); Passed("researchers");
        Check(park.Personnel.Staff.All(w => w.Actor.Health.Invulnerable && w.Actor.PredatorDeterrent), "Tutorial researchers are protected immediately when hired");
        var researcherActor = park.Personnel.Staff.First().Actor; float healthBefore = researcherActor.Health.Current;
        Check(researcherActor.Health.Damage(100000) == 0 && world.ApplyDamage(researcherActor, 100000) == 0 && researcherActor.Health.Current == healthBefore && researcherActor.Alive,
            "Both direct predator damage and world damage leave tutorial staff alive");
        var progressionView = Field<ProgressionPresentation>(park, "management");
        void Research(string step, string id) {
            Begin(step); progressionView.OpenResearch(lab);
            var researchView = Field<TechnologyResearchPresentation>(progressionView, "researchUI");
            Check(researchView.SelectedTechnologyId == id && researchView.ItemButtons.Count(p => p.Value.interactable) == 1
                && researchView.ItemButtons.Single(p => p.Value.interactable).Key.id == id, "Only the required technology is selectable: " + id);
            Check(researchView.CategoryButtons.Count(b => b.interactable) == 1, "Unrelated research categories are greyed out");
            float balance = park.Economy.Balance;
            Check(!park.Progression.StartResearch(lab, "deep-fences") && park.Economy.Balance == balance, "Unrelated research is also blocked before spending money");
            Check(park.Progression.StartResearch(lab, id), "Start real technology " + id); park.Progression.AdvanceResearch(lab, 10000); Passed(step); progressionView.Close();
        }
        Research("food_research", "food-service"); Begin("kiosk"); Place(BuildingKind.Kiosk, 9, 8); Passed("kiosk");
        Research("rest_research", "visitor-rest"); Begin("rest_area"); Place(BuildingKind.RestArea, 3, 14); Passed("rest_area");
        Research("containment_research", "spiked-fences"); Begin("enclosure");
        var fences = Field<FenceConstruction>(park, "fences");
        for (int x = 19; x < 30; x++) { Check(fences.TryPlace(new FenceEdge(V(x, 15), true), FenceKind.Spiked), "South enclosure fence"); Check(fences.TryPlace(new FenceEdge(V(x, 27), true), FenceKind.Spiked), "North enclosure fence"); }
        for (int z = 15; z < 27; z++) { Check(fences.TryPlace(new FenceEdge(V(19, z), false), FenceKind.Spiked), "West enclosure fence"); Check(fences.TryPlace(new FenceEdge(V(30, z), false), FenceKind.Spiked), "East enclosure fence"); }
        park.Enclosures.Refresh(buildings.Network.IsPathConnected); Passed("enclosure");
        Begin("keeper_station"); var hut = Place(BuildingKind.ZookeeperHut, 9, 15); Passed("keeper_station");
        Begin("keepers"); Check(park.Personnel.TryHire(hut), "Hire a real zookeeper"); Passed("keepers");
        var keeperActor = park.Personnel.Staff.Single(w => w.Role == StaffRole.Zookeeper).Actor;
        Check(keeperActor.Health.Invulnerable && keeperActor.Health.Damage(100000) == 0 && keeperActor.Alive, "Newly hired tutorial zookeepers cannot be killed");
        Begin("staff_gate"); Check(fences.TryPlaceGate(new FenceEdge(V(19, 20), false)), "Mount a gate on the secure enclosure"); Connect(V(18, 20));
        park.Enclosures.Refresh(buildings.Network.IsPathConnected); Passed("staff_gate");
        Begin("habitat"); var trees = Field<TreeConstruction>(park, "trees");
        Check(trees.TryPlace(V(21, 17)) && trees.TryPlace(V(26, 17)), "Add climbing/sleeping trees");
        Check(Field<WaterTroughConstruction>(park, "waterTroughs").TryPlace(V(21, 24)), "Add a filled water trough");
        var feeder = new BuildingFootprint(catalog.Single(b => b.kind == BuildingKind.GoatDispenser), V(25, 23), 0);
        Check(buildings.TryPlace(feeder), "Add an enclosure goat feeder without requiring a path"); buildings.Network.Refresh(); park.Enclosures.Refresh(buildings.Network.IsPathConnected); Passed("habitat");
        Begin("expedition_centre"); var centre = Place(BuildingKind.ExpeditionCentre, 0, 23); Passed("expedition_centre");
        Begin("expedition"); progressionView.OpenExpeditions(centre);
        var mapPins = Field<List<KeyValuePair<ExpeditionRegion, Button>>>(progressionView, "pins");
        var difficultyChoices = Field<List<KeyValuePair<ExpeditionDifficulty, Button>>>(progressionView, "difficulties");
        Check(mapPins.Count(p => p.Value.interactable) == 1 && mapPins.Single(p => p.Value.interactable).Key.id == "central-america", "Only the training expedition region is selectable");
        Check(difficultyChoices.Count(p => p.Value.interactable) == 1 && difficultyChoices.Single(p => p.Value.interactable).Key.id == "survey", "Only the Survey difficulty is selectable");
        float expeditionBalance = park.Economy.Balance;
        Check(!park.Progression.BuyAccess(centre, "north-america") && !park.Progression.Launch(centre, "central-america", "capture", 1)
            && park.Economy.Balance == expeditionBalance, "Wrong expedition purchases cannot spend training funds");
        Check(park.Progression.BuyTeam(centre) && park.Progression.BuyAccess(centre, "central-america"), "Buy the actual training team and permit");
        expeditionBalance = park.Economy.Balance;
        Check(!park.Progression.BuyTeam(centre) && park.Economy.Balance == expeditionBalance, "Extra team purchases are restricted to the configured training limit");
        Check(park.Progression.Launch(centre, "central-america", "survey", 1), "Launch the actual training-region Survey"); Passed("expedition"); progressionView.Close();
        Begin("capture"); park.Progression.ReturnReservedCreature("Chupacabra", "central-america"); Passed("capture");
        Begin("delivery"); var species = Resources.Load<CreatureDefinition>("Creatures/Chupacabra");
        Check(world.TrySpawn(species, V(22, 21)) && world.TrySpawn(species, V(26, 21)), "Create two actual owned creatures in the prepared enclosure"); Passed("delivery");
        Check(keeperActor.PredatorDeterrent && !world.CanSee(world.Agents.First(a => a.Definition == species), keeperActor, 1000), "Chupacabras exclude protected tutorial keepers from hunting");
        Begin("creature"); var actor = world.Agents.First(a => a.Definition == species);
        Call(park, "TryInspectObject", actor.GetComponent<Collider>()); Passed("creature");
        Begin("study");
        var buildingPanel = Field<BuildingInspection>(park, "buildingInspection"); buildingPanel.Select(lab); buildingPanel.SetInspecting(true); buildingPanel.ChooseStudyButton.onClick.Invoke(); buildingPanel.Refresh();
        Check(buildingPanel.StudyPickerButtons.Count(b => b.gameObject.activeSelf && b.interactable) == 1, "The species study picker greys out unrelated creatures");
        Check(!park.Personnel.SetResearchTarget(lab, Resources.Load<CreatureDefinition>("Creatures/Goat")), "The study restriction is enforced outside its UI too");
        Check(park.Personnel.SetResearchTarget(lab, species), "Assign the actual species study target"); Passed("study"); buildingPanel.SetInspecting(false);
        Begin("encyclopedia"); Field<CreatureInspection>(park, "creatureInspection").EncyclopediaButton.onClick.Invoke(); Passed("encyclopedia"); Field<EncyclopediaPresentation>(park, "encyclopedia").Close();
        Begin("visitors"); var visitor = park.Visitors.TrySpawn(); Check(visitor != null, "The actual exhibition admits a visitor");
        Check(!visitor.Actor.Health.Invulnerable && visitor.Actor.Health.Damage(1) == 1, "Tutorial protection does not make visitors invincible");
        Call(park, "TryInspectObject", visitor.Actor.GetComponent<Collider>()); Passed("visitors");
        Begin("sedation"); Check(world.Sedate(actor), "Sedate the real creature for the safe drill"); Passed("sedation");
        Begin("relocation"); Check(park.Personnel.RequestMove(actor, V(23, 21)), "Queue a genuine keeper relocation order"); Passed("relocation");
        Begin("transport"); Poll(); Check(tutorial.Current.id == "transport", "A queued move is not mistaken for completed transportation");
        const float customTilt = 61.25f;
        camera.RestorePose(camera.SavedFocus, camera.SavedYaw, camera.SavedZoom, customTilt);
        var snapshot = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark())); park.ValidateSave(snapshot);
        Check(snapshot.tilt == customTilt, "Park JSON preserves a custom camera tilt");
        Check(snapshot.hasTutorial && snapshot.tutorial != null && snapshot.tutorial.hasRelocationDestination && snapshot.tutorial.step == "transport", "Actual park JSON preserves the current objective, dismissed briefing and relocation drill target");
        var previous = park; ParkSaveStore.Pending = snapshot; SceneTransition.Load("GameScene");
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>() == previous || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0; tutorial = park.Tutorial; tutorial.enabled = false;
        if (GameSaveMenu.IsOpen) GameSaveMenu.TogglePause(); Time.timeScale = 0;
        Check(park.GetComponent<IsometricCameraController>().SavedTilt == customTilt, "A scene reload restores the saved camera tilt");
        Check(tutorial.Current.id == "transport" && tutorial.State.briefingDismissed && tutorial.State.hasRelocationDestination, "A real scene reload resumes the tutorial without resetting or granting fresh funds");
        Check(park.Personnel.Staff.All(w => w.Actor.Health.Invulnerable && w.Actor.PredatorDeterrent), "Loading an active tutorial reapplies staff protection");
        tutorial.Review(); Check(tutorial.View.Dialogue.gameObject.activeSelf, "The current manager briefing can be reopened after loading");
        foreach (var step in definition.steps) {
            tutorial.View.Show(step, true, 0, definition.steps.Length); Canvas.ForceUpdateCanvases();
            var label = tutorial.View.DialogueText;
            Check(!label.text.Contains("tutorial.") && label.preferredHeight <= label.rectTransform.rect.height + 2,
                "The localized briefing fits without scrolling: " + step.id + " (" + label.preferredHeight + "/" + label.rectTransform.rect.height + ")");
        }
        tutorial.View.Show(tutorial.Current, true, tutorial.State.completed.Count, definition.steps.Length);
        Capture(tutorial.View, "Tutorial-Creature-Drill", 1920, 1080);
        tutorial.View.EndButton.onClick.Invoke(); var confirmation = tutorial.View.GetComponentInChildren<ConfirmationDialog>();
        Check(confirmation != null, "Ending the tutorial requires confirmation"); confirmation.CancelButton.onClick.Invoke(); yield return null;
        Check(!tutorial.State.finished && tutorial.View.GetComponentInChildren<ConfirmationDialog>() == null, "Cancelling End tutorial removes the modal and keeps progress");
        tutorial.View.EndButton.onClick.Invoke(); tutorial.View.GetComponentInChildren<ConfirmationDialog>().ConfirmButton.onClick.Invoke(); yield return null;
        Check(tutorial.State.finished && park.CapturePark().tutorial.finished, "Ending tutorial hides guidance and persists the decision while keeping the park playable");
        Check(!park.Personnel.TutorialProtectionEnabled && park.Personnel.Staff.All(w => !w.Actor.Health.Invulnerable) && park.Progression.GuidedChoices == null,
            "Ending the lesson removes its staff protection and progression restrictions");
        // Resume the checkpoint and let the existing keeper job actually finish.
        typeof(TutorialController).GetProperty("State").SetValue(tutorial, snapshot.tutorial.Copy()); tutorial.Review(); tutorial.Continue();
        world = Field<CreatureWorld>(park, "creatureWorld");
        for (int n = 0; n < 1800 && tutorial.Current.id == "transport"; n++) {
            world.Tick(.1f); park.Personnel.Tick(.1f); Poll(); yield return null;
        }
        Check(tutorial.Current.id == "finances", "A real restored keeper transport completes the relocation objective");
        Begin("finances"); Call(park, "OpenParkManagement"); Passed("finances"); Field<ParkManagementPresentation>(park, "parkManagement").Close();
        Begin("finish"); Check(tutorial.State.finished && tutorial.State.completed.Count == definition.steps.Length, "The final manager briefing completes every tutorial task");
        Check(park.Progression.AllowsResearchChoice("deep-fences") && park.Progression.AllowsRegionChoice("north-america") && park.Progression.AllowsDifficultyChoice("dangerous"), "Completing tutorial restores normal progression choices");
        SceneTransition.Load("MainMenuScene"); while (SceneTransition.IsLoading) yield return null;
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions { width = 32, depth = 32, seed = 41, relief = 0, forestDensity = 0 });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        Check(park.Tutorial == null && park.Economy.Balance == Field<ParkBalanceDefinition>(park, "parkSettings").economy.startingFunds, "Free Play does not inherit tutorial guidance or training funds");
        Check(!park.Personnel.TutorialProtectionEnabled && park.Progression.GuidedChoices == null, "Free Play receives neither invincibility nor tutorial choice restrictions");
        var freeSave = JsonUtility.FromJson<ParkSaveData>(JsonUtility.ToJson(park.CapturePark())); park.ValidateSave(freeSave);
        Check(!freeSave.hasTutorial, "Free Play JSON explicitly marks tutorial progress absent");
        previous = park; ParkSaveStore.Pending = freeSave; SceneTransition.Load("GameScene");
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>() == previous || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        Check(Object.FindFirstObjectByType<BuildModeController>().Tutorial == null, "Loading Free Play ignores Unity's empty nested tutorial object");
    }
    private static void Capture(TutorialPresentation view, string name, int width, int height)
    {
        typeof(ExhibitionStyleNativeChecks).GetMethod("Capture", Hidden).Invoke(null, new object[] { name, SceneTransition.GameplayCanvas.gameObject, width, height });
    }
}
