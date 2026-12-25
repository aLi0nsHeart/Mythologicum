using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Assets/Editor in a disposable LocalCache project only. Run with a graphics device
// and -batchmode -executeMethod ParkOverviewValidation.Start without -quit.
[InitializeOnLoad]
public static class ParkOverviewValidation
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string Running = "ParkOverviewValidation.running";
    private static string Output => Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "ParkOverview");
    private static string Report => Path.Combine(Output, "Report.txt");
    private static IEnumerator steps;
    private static double began;
    private static int checks;
    private static BuildModeController park;
    private static SimulationSpeedControls controls;
    private static Transform root;
    private static T Field<T>(string name) => (T)typeof(BuildModeController).GetField(name, Instance).GetValue(park);
    private static object Call(object owner, string method, params object[] args) =>
        owner.GetType().GetMethod(method, Instance).Invoke(owner, args);
    private static void Set(object owner, string property, object value) =>
        owner.GetType().GetProperty(property, Instance).SetValue(owner, value);

    static ParkOverviewValidation()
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
        File.WriteAllText(Report, "Park overview checks\n");
        PlayerSettings.companyName = "MythologicumValidation";
        PlayerSettings.productName = "ParkOverviewValidation";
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
                throw new Exception("Park load failed or overview checks timed out.");
            EditorApplication.QueuePlayerLoopUpdate();
            if (steps.MoveNext()) return;
            steps = null;
            File.AppendAllText(Report, $"PASS: {checks} overview checks.\n");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            (steps as IDisposable)?.Dispose();
            steps = null;
            Debug.LogException(error);
            File.AppendAllText(Report, $"FAIL after {checks} checks: {error}\n");
            EditorApplication.Exit(1);
        }
    }

    private static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
        File.AppendAllText(Report, "PASS: " + description + "\n");
        checks++;
    }

    private static void Refresh()
    {
        Call(park, "RefreshOverview");
        Canvas.ForceUpdateCanvases();
    }

    private static Transform[] Bubbles(bool includeInactive = false) => root.GetComponentsInChildren<Transform>(includeInactive)
        .Where(t => t.name.EndsWith(" bubble", StringComparison.Ordinal)).ToArray();
    private static Text Label(Transform bubble, string name) => bubble.GetComponentsInChildren<Text>().Single(t => t.name == name);

    private static IEnumerator Run()
    {
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        Loc.SetLanguage(GameLanguage.ENGLISH);
        Object.FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions {
            width = 50, depth = 50, seed = 891144, relief = 0, forestDensity = 0, featureSize = 28,
            ponds = NaturalPondMode.None
        });
        while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        park = Object.FindFirstObjectByType<BuildModeController>();
        controls = Object.FindFirstObjectByType<SimulationSpeedControls>();
        var camera = park.GetComponent<IsometricCameraController>();
        // Drive the real input and late refresh explicitly, leaving simulation actors at the test poses.
        camera.enabled = park.enabled = controls.enabled = false;
        Time.timeScale = 0;
        var grid = Field<SquareBuildGrid>("grid");
        var world = Field<CreatureWorld>("creatureWorld");
        var buildings = Field<BuildingConstruction>("buildingConstruction");
        foreach (string name in new[] { "Enrichment trees", "Natural rocks" })
        {
            var group = GameObject.Find(name);
            if (group != null) foreach (var target in group.GetComponentsInChildren<DemolitionTarget>()) target.Demolish();
        }
        GameObject.Find("Prototype Landmarks")?.SetActive(false);
        Physics.SyncTransforms();
        void Place(BuildingKind kind, int x)
        {
            var definition = Field<BuildingDefinition[]>("buildingCatalog").Single(b => b.kind == kind).Copy();
            definition.width = definition.depth = 1; definition.entranceColumn = 0;
            definition.visualPrefab = null; definition.useVisualCatalogFallback = false;
            Check(buildings.TryPlace(new BuildingFootprint(definition, new Vector2Int(x, 4), 0)), "Placed " + kind);
        }
        Place(BuildingKind.ParkEntrance, 4);
        Place(BuildingKind.ZookeeperHut, 12);
        var paths = Field<PathConstruction>("paths");
        for (int x = 14; x <= 36; x++) paths.TryPlace(new Vector2Int(x, 22));

        // Use the real save restoration paths, including a school of fish without constructing a tank.
        CreatureAgent Spawn(string id, int x, int z)
        {
            Check(world.TrySpawn(Resources.Load<CreatureDefinition>("Creatures/" + id), new Vector2Int(x, z)), "Spawned " + id);
            var actor = world.Agents.Last();
            actor.transform.rotation = Quaternion.Euler(0, x < 25 ? 130 : 215, 0);
            return actor;
        }
        Set(world, "RestoringSave", true);
        var visitor = (VisitorAgent)Call(park.Visitors, "RestoreGuestWithType", new Vector2Int(23, 22), VisitorType.Adventurers);
        var staff = (StaffAgent)Call(park.Personnel, "RestoreEmployee", buildings.Network.Records.Last(), new Vector2Int(29, 22), MercenaryType.Rifleman);
        Check(visitor != null && staff != null, "Registered a guest and a zookeeper");
        var animal = Spawn("Chupacabra", 20, 26);
        var oni = Spawn("Oni", 28, 27);
        Spawn("Goat", 25, 24);
        Set(world, "RestoringSave", false);
        Set(visitor, "Activity", VisitorActivity.Watching);
        visitor.Mood.Restore(94, 20, 0, false);
        Set(staff, "Task", StaffTask.Patrolling);
        Set(animal, "Activity", CreatureActivity.Stalking);
        animal.Wellbeing.Restore(28, .5f);
        oni.Wellbeing.Restore(90, 0);
        staff.Actor.transform.rotation = Quaternion.Euler(0, -90, 0);
        var focus = grid.CellCenter(new Vector2Int(25, 24));
        camera.RestorePose(focus, -15, 11, 34);
        foreach (var actor in world.Agents)
        {
            var animator = actor.GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Update(.1f);
            }
        }
        park.RefreshInterfacePresentation();
        yield return null;

        var previous = InputSystem.settings;
        var settings = Object.Instantiate(previous);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var update = typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic,
            null, new[] { typeof(InputUpdateType) }, null);
        void Keys(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            update.Invoke(null, new object[] { InputUpdateType.Dynamic });
            keyboard.MakeCurrent();
            Call(controls, "Update");
            Refresh();
        }
        IEnumerator Hold(Key key)
        {
            Keys(key);
            float start = Time.unscaledTime;
            do { yield return null; Keys(key); }
            while (!controls.OverviewHeld && Time.unscaledTime - start < 1f);
            Check(controls.OverviewHeld, "Holding " + key + " reveals the overview");
        }
        const GameplayAction action = GameplayAction.ToggleSimulationPause;
        var original = GameInput.GetKey(action);
        try
        {
            Keys();
            Check(GameInput.DefaultKey(action) == Key.Space && GameInput.TrySetKey(action, Key.Space, out _),
                "Space is the default simulation key");
            Keys(Key.Space);
            Check(!controls.OverviewHeld && Time.timeScale == 0, "Press alone neither resumes nor opens the overlay");
            Keys();
            Check(Time.timeScale == SimulationSpeed.SelectedSpeed && !controls.OverviewHeld, "A short tap resumes the simulation");
            Keys(Key.Space); Keys();
            Check(Time.timeScale == 0 && !controls.OverviewHeld, "Another tap pauses it");
            var hold = Hold(Key.Space);
            while (hold.MoveNext()) yield return hold.Current;
            root = SceneTransition.GameplayCanvas.transform.Find("Park status bubbles");
            Check(root.gameObject.activeInHierarchy && Time.timeScale == 0, "Overview is visible while paused");
            Capture("Overview", 1920, 1080);
            var bubbles = Bubbles();
            Check(bubbles.Length == 4 && bubbles.Count(t => t.name == "Creature bubble") == 2, "Two creatures and two people, no goat");
            Check(bubbles.All(t => t.GetComponentsInChildren<Graphic>().Any(g => g.name == "Mood")), "All four bubbles have mood indicators");
            Check(root.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget), "Overview does not intercept clicks");
            Check(bubbles.All(b => !string.IsNullOrWhiteSpace(Label(b, "Identity").text)), "Every bubble identifies its actor");
            var guest = bubbles.Single(t => t.name == "Visitor bubble");
            var worker = bubbles.Single(t => t.name == "Staff bubble");
            Check(Label(guest, "Activity").text.Contains(Loc.Enum(visitor.Activity)), "Visitor activity reflects guest decisions");
            Check(Label(worker, "Activity").text.Contains(Loc.Enum(staff.Task)), "Staff activity reflects the actual task");
            var creature = bubbles.Single(t => Label(t, "Identity").text.Contains(animal.Definition.DisplayName));
            Check(Label(creature, "Activity").text.Contains(Loc.Enum(animal.Activity)), "Creature activity reflects the simulation");
            Check(Label(creature, "Activity").text.Contains(Loc.Text("ui.overview.agitated"))
                && Label(guest, "Activity").text.Contains(Loc.Text("ui.overview.happy"))
                && Label(worker, "Activity").text.Contains(Loc.Text("ui.overview.calm")), "Mood words match wellbeing, satisfaction and staff condition");
            Check(CreaturePreviewCache.TryGet(animal.Definition, out var image) && creature.GetComponentsInChildren<RawImage>()
                .Any(i => i.name == "Portrait" && i.texture == image.Portrait), "The headshot comes from the existing preview cache");

            Set(world, "RestoringSave", true);
            var fish = Spawn("FishSchool", 21, 22);
            Set(world, "RestoringSave", false);
            Refresh();
            Check(Bubbles().Length == 4, "Fish schools do not get bubbles");
            fish.gameObject.SetActive(false);
            int capacity = Bubbles(true).Length;
            var before = ((RectTransform)creature).anchoredPosition;
            camera.RestorePose(focus + Vector3.right * 2, 12, 13, 47);
            Set(animal, "Activity", CreatureActivity.Sleeping);
            float changed = Time.unscaledTime;
            do { yield return null; Keys(Key.Space); } while (Time.unscaledTime - changed < .5f);
            Check(((RectTransform)creature).anchoredPosition != before, "Camera pan, tilt and zoom reproject the bubble");
            Check(Label(creature, "Activity").text.Contains(Loc.Enum(animal.Activity)), "Activity updates during a hold");
            Capture("Overview-Zoom", 1280, 720);
            var management = Field<ParkManagementPresentation>("parkManagement");
            management.Open();
            Refresh();
            Check(!root.gameObject.activeInHierarchy, "Management hides the overlay");
            management.Close();
            Refresh();
            Check(root.gameObject.activeInHierarchy, "Returning to the park while holding restores the overlay");
            Set(oni, "Alive", false);
            Refresh();
            Check(Bubbles().Length == 3, "Dead creatures lose their bubbles");
            Set(oni, "Alive", true);
            Keys();
            Check(!root.gameObject.activeInHierarchy && !controls.OverviewHeld && Time.timeScale == 0,
                "Releasing a long hold hides the overview without resuming");
            Check(GameInput.TrySetKey(action, Key.N, out _), "Rebind the shared simulation shortcut");
            SimulationSpeed.Select(2);
            hold = Hold(Key.N);
            while (hold.MoveNext()) yield return hold.Current;
            Check(Bubbles().Length == 4 && Bubbles(true).Length == capacity, "A second hold reuses the pooled bubbles");
            Set(visitor, "Activity", VisitorActivity.Fleeing);
            Refresh();
            Check(Bubbles().Single(t => t.name == "Visitor bubble").GetComponentsInChildren<Text>()
                .Any(t => t.text.Contains(Loc.Text("ui.overview.scared"))), "Panic overrides a high satisfaction score");
            camera.RestorePose(focus, -15, 11, 34);
            Set(world, "RestoringSave", true);
            for (int i = 0; i < 12; i++)
            {
                var extra = (VisitorAgent)Call(park.Visitors, "RestoreGuestWithType", new Vector2Int(10 + i, 19), (VisitorType)(1 + i % 4));
                Check(extra != null, "Registered additional visitor " + i);
                extra.Actor.transform.position = visitor.Actor.transform.position +
                    new Vector3((i + 1) * .72f, 0, (i % 2 - .5f) * .7f);
            }
            Set(world, "RestoringSave", false);
            Refresh();
            Capture("Overview-Crowd", 1280, 720);
            var crowded = Bubbles();
            var markers = root.GetComponentsInChildren<Graphic>().Where(g => g.name == "Crowd mood").ToArray();
            Check(markers.Length > 0 && crowded.Length + markers.Length == 16, "Every actor in the crowd has a label or compact marker");
            var boxes = crowded.Cast<RectTransform>().Select(t => new Rect(t.anchoredPosition, t.rect.size)).ToArray();
            Check(!boxes.Where((a, i) => boxes.Skip(i + 1).Any(a.Overlaps)).Any(), "Full status labels never overlap");
            var screen = park.GetComponent<Camera>();
            Vector2 Head(VisitorAgent subject) => screen.WorldToViewportPoint(subject.Actor.transform.position +
                Vector3.up * subject.Actor.Definition.bodyScale.y);
            var size = ((RectTransform)root).rect.size;
            var target = park.Visitors.Visitors.OrderBy(v => (Head(v) * size + Vector2.up * 11 -
                markers[0].rectTransform.anchoredPosition).sqrMagnitude).First();
            Set(target, "Activity", VisitorActivity.Eating);
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = screen.ViewportToScreenPoint(
                    markers[0].rectTransform.anchoredPosition / size) });
                update.Invoke(null, new object[] { InputUpdateType.Dynamic });
                mouse.MakeCurrent();
                Refresh();
                Check(Bubbles().Any(t => Label(t, "Activity").text.Contains(Loc.Enum(VisitorActivity.Eating))),
                    "Hovering a compact face reveals the corresponding guest's activity");
            }
            finally { InputSystem.RemoveDevice(mouse); }
            Keys();
            Check(!root.gameObject.activeInHierarchy && Time.timeScale == 2, "Releasing the remapped hold preserves running speed");
            Keys(Key.N);
            Call(controls, "OnApplicationFocus", false);
            Keys();
            Check(!controls.OverviewHeld && Time.timeScale == 2, "Losing focus cancels a tap without pausing");
        }
        finally
        {
            GameInput.TrySetKey(action, original, out _);
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = previous;
            Object.DestroyImmediate(settings);
        }
    }

    private static void Capture(string name, int width, int height)
    {
        var camera = park.GetComponent<Camera>();
        var canvas = SceneTransition.GameplayCanvas;
        var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
        var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera; float oldDistance = canvas.planeDistance;
        var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        try
        {
            camera.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera; canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            park.RefreshInterfacePresentation();
            UIThemeApplicator.ApplyAll(canvas);
            Refresh();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target;
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(Output, name + ".png"), pixels.EncodeToPNG());
            Object.DestroyImmediate(pixels);
            Check(Bubbles().All(b => Label(b, "Activity").canvasRenderer.GetMesh().vertexCount > 0),
                $"Activities render visible glyphs at {width}x{height}");
            Check(Bubbles().All(b => b.GetComponent<CanvasRenderer>()?.GetMesh()?.vertexCount > 0
                && b.Find("Mood").GetComponent<CanvasRenderer>()?.GetMesh()?.vertexCount > 0),
                $"Bubble frames and mood faces render geometry at {width}x{height}");
        }
        finally
        {
            camera.targetTexture = oldTarget; canvas.renderMode = oldMode; canvas.worldCamera = oldCamera;
            canvas.planeDistance = oldDistance; RenderTexture.active = oldActive;
            RenderTexture.ReleaseTemporary(target); Canvas.ForceUpdateCanvases();
            Refresh();
        }
    }
}
