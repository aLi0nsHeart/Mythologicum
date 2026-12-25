using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Copy into Assets/Editor in a disposable project. Run with a graphics device
// and -executeMethod CityCameraValidation.Start, without -quit.
[InitializeOnLoad]
public static class CityCameraValidation
{
    private const int Width = 1152, Height = 648;
    private const string Running = "CityCameraValidation.running";
    private static string Output => Path.Combine(Directory.GetCurrentDirectory(), "LocalCache", "CityCamera");
    private static string Report => Path.Combine(Output, "Report.txt");
    private static IEnumerator steps;
    private static double began;

    static CityCameraValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false);
            began = EditorApplication.timeSinceStartup;
            steps = Run();
        };
        EditorApplication.update += Advance;
    }

    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/"))
            throw new InvalidOperationException("Run CityCameraValidation only in a disposable LocalCache project.");
        Directory.CreateDirectory(Output);
        File.WriteAllText(Report, $"City views at {Width} x {Height}\n");
        PlayerSettings.companyName = "MythologicumValidation";
        PlayerSettings.productName = "CityCameraValidation";
        EditorSceneManager.OpenScene("Assets/Mythologicum/Scenes/MainMenuScene.unity");
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Advance()
    {
        if (steps == null || !Application.isPlaying) return;
        try
        {
            if (SceneTransition.HasFailed || EditorApplication.timeSinceStartup - began > 240)
                throw new InvalidOperationException("City camera validation timed out or the park failed to load.");
            if (steps.MoveNext()) return;
            steps = null;
            File.AppendAllText(Report, "Finished capture. Inspect the PNGs for skyline gaps and missing walls.\n");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            steps = null;
            Debug.LogException(error);
            File.AppendAllText(Report, "FAIL " + error + "\n");
            EditorApplication.Exit(1);
        }
    }

    private static IEnumerator Run()
    {
        while (Object.FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        foreach (int side in new[] { 50, 72, 32 })
        {
            NewGameSetup.Pending = new MapGenerationOptions {
                width = side, depth = side, seed = 93742, relief = 0, forestDensity = .12f,
                featureSize = 28, cityPark = true, ponds = NaturalPondMode.None
            };
            if (!SceneTransition.Load("GameScene")) throw new InvalidOperationException("GameScene was not loaded.");
            while (SceneTransition.IsLoading || Object.FindFirstObjectByType<BuildModeController>()?.IsReady != true)
                yield return null;
            var park = Object.FindFirstObjectByType<BuildModeController>();
            var controller = park.GetComponent<IsometricCameraController>();
            var camera = park.GetComponent<Camera>();
            var grid = (SquareBuildGrid)typeof(BuildModeController).GetField("grid",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(park);
            if (!grid.CityPark || grid.Width != side || grid.Depth != side)
                throw new InvalidOperationException($"Expected a {side} x {side} city park.");
            Time.timeScale = 0;
            controller.enabled = false;
            park.enabled = false; // Hide the initial construction preview.
            File.AppendAllText(Report, $"Park {side} x {side}, {park.Weather.Current}, {QualitySettings.names[QualitySettings.GetQualityLevel()]}\n");
            yield return null;

            VerifyWalls(camera, controller, grid);
            float span = grid.Width * grid.CellSize;
            Vector3 At(float x, float z) => grid.Origin + new Vector3(x, 0, z);
            // Let RestorePose clamp this to the real park-specific maximum.
            const float wide = 1000f;
            if (side == 50)
            {
                controller.RestorePose(At(span / 2, span / 2), 45, 20, 15);
                yield return null;
                Capture("01-Skyline", camera, controller, grid);

                // This used to move the eye behind the first row on the south boulevard.
                controller.RestorePose(At(span * .4f, 3), 0, wide, 44);
                yield return null;
                Capture("02-RearWalls", camera, controller, grid);

                controller.RestorePose(At(span - 3, span - 3), 45, wide, 80);
                yield return null;
                Capture("03-HighCorner", camera, controller, grid);

                controller.RestorePose(At(span / 2, span / 2), 0, 20, 15);
                controller.FocusOn(At(span / 2, span - 3));
                yield return null;
                Capture("04-Edge", camera, controller, grid);

                // A large selection at a corner needs less zoom distance to keep
                // its centre in the space left by the inspector, even while paused.
                var subject = new GameObject("Corner inspection");
                subject.transform.position = At(2, 2) + Vector3.up * 5;
                controller.RestorePose(At(span / 2, span / 2), 45, wide, 15);
                controller.Follow(subject.transform, new Bounds(subject.transform.position, Vector3.one * 22), .35f, .65f);
                controller.enabled = true;
                var streets = new UrbanCityStreets(grid, UrbanParkDefinition.Current);
                double start = EditorApplication.timeSinceStartup;
                do
                {
                    yield return null;
                    var eye = camera.transform.position - grid.Origin;
                    if (Mathf.Min(eye.x, eye.z) < -streets.CameraBoundary - .01f)
                        throw new Exception("Inspection crossed the corner wall");
                } while (EditorApplication.timeSinceStartup - start < 1.5);
                Vector3 framed = camera.WorldToViewportPoint(subject.transform.position);
                if (framed.z <= 0 || Vector2.Distance(new Vector2(framed.x, framed.y), new Vector2(.35f, .65f)) > .01f)
                    throw new Exception($"Inspection lost the subject at the corner: {framed}");
                File.AppendAllText(Report, $"Corner inspection kept the subject at {framed:F3}\n");
                controller.enabled = false;
                controller.StopFollowing();
                Object.Destroy(subject);

                controller.RestorePose(At(span - 4, span - 4), 35, wide, 24);
                yield return null;
                var withHaze = Capture("06-Rooftops", camera, controller, grid);
                var haze = GameObject.Find("City smog").GetComponent<MeshRenderer>();
                if (!haze.sharedMaterial.shader.isSupported || RenderSettings.fog)
                    throw new Exception("City haze must work with global fog disabled");
                haze.enabled = false;
                var clear = Capture("Control-NoHaze", camera, controller, grid);
                haze.enabled = true;
                int skyline = 0, parkChanged = 0;
                for (int i = 0; i < clear.Length; i++)
                {
                    if (Math.Abs(clear[i].r - withHaze[i].r) + Math.Abs(clear[i].g - withHaze[i].g)
                        + Math.Abs(clear[i].b - withHaze[i].b) < 12) continue;
                    if (i / Width > Height * .7f) skyline++;
                    if (i / Width < Height * .25f && Math.Abs(i % Width - Width / 2) < Width / 6) parkChanged++;
                }
                File.AppendAllText(Report, $"Haze changes {skyline} skyline pixels and {parkChanged} central foreground pixels\n");
                if (skyline < Width * 10 || parkChanged > 20) throw new Exception("Unexpected haze coverage");
                foreach (var kind in new[] { WeatherKind.Rainy, WeatherKind.Dry, WeatherKind.Foggy })
                {
                    var state = park.Weather.Capture();
                    state.current = kind;
                    park.Weather.Restore(state);
                    park.WeatherVisuals.RefreshWeather(true);
                    yield return null;
                    Capture("Skyline-" + kind, camera, controller, grid);
                }
            }
            else if (side == 72)
            {
                controller.RestorePose(At(2, 2), 45, wide, 15);
                yield return null;
                Capture("05-LargeDiagonal", camera, controller, grid);
            }
            else
            {
                int original = QualitySettings.GetQualityLevel();
                int mobile = Array.IndexOf(QualitySettings.names, "Mobile");
                if (mobile >= 0) QualitySettings.SetQualityLevel(mobile, true);
                controller.RestorePose(At(span / 2, span / 2), 12, wide, 21);
                yield return null;
                Capture("07-Small", camera, controller, grid);
                QualitySettings.SetQualityLevel(original, true);
            }
        }
    }

    private static void VerifyWalls(Camera camera, IsometricCameraController controller, SquareBuildGrid grid)
    {
        var streets = new UrbanCityStreets(grid, UrbanParkDefinition.Current);
        float margin = streets.FirstBuildingFront - 1.49f;
        var span = new Vector3(grid.Width * grid.CellSize, 0, grid.Depth * grid.CellSize);
        int checks = 0;
        void CheckPosition()
        {
            var p = camera.transform.position - grid.Origin;
            if (!(p.x >= -margin && p.z >= -margin && p.x <= span.x + margin && p.z <= span.z + margin))
                throw new Exception($"Camera crossed the inner row: {p}");
            checks++;
        }
        foreach (int heading in new[] { 0, 45, 90, 135, 180, 225, 270, 315 })
        foreach (int tilt in new[] { 15, 35, 55, 80 })
        foreach (float x in new[] { 2, span.x - 2 })
        foreach (float z in new[] { 2, span.z - 2 })
        {
            var target = grid.Origin + new Vector3(x, 0, z);
            controller.RestorePose(target, heading, 1000, tilt);
            CheckPosition();
            if (controller.SavedTilt != tilt || Mathf.Abs(controller.SavedZoom - Mathf.Max(35, span.x * .4f)) > .01f)
                throw new Exception("An ordinary pan or restore changed the requested viewing angle or zoom");
            controller.FocusOn(target);
            CheckPosition();
            if (Vector3.ProjectOnPlane(controller.SavedFocus - target, Vector3.up).sqrMagnitude > .001f)
                throw new Exception("A location link could not centre its target");
        }
        File.AppendAllText(Report, $"{checks} boundary checks passed\n");
    }

    private static Color32[] Capture(string name, Camera camera, IsometricCameraController controller, SquareBuildGrid grid)
    {
        var oldTarget = camera.targetTexture;
        var oldActive = RenderTexture.active;
        var target = RenderTexture.GetTemporary(Width, Height, 24);
        var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(Output, name + ".png"), image.EncodeToPNG());
            float furthest = 0;
            for (int x = 0; x <= grid.Width; x += grid.Width)
                for (int z = 0; z <= grid.Depth; z += grid.Depth)
                {
                    var corner = grid.Origin + new Vector3(x * grid.CellSize, grid.Terrain.Node(x, z), z * grid.CellSize);
                    furthest = Mathf.Max(furthest, camera.WorldToViewportPoint(corner).z);
                }
            File.AppendAllText(Report, $"{name} position={camera.transform.position:F2} focus={controller.SavedFocus:F2} " +
                $"yaw={controller.SavedYaw:F1} tilt={controller.SavedTilt:F1} zoom={controller.SavedZoom:F1} " +
                $"FoV={camera.fieldOfView:F1} far={camera.farClipPlane:F1} deepestParkCorner={furthest:F2}\n");
            if (furthest >= camera.farClipPlane) throw new Exception("The camera clips a park corner");
            return image.GetPixels32();
        }
        finally
        {
            RenderTexture.active = oldActive;
            camera.targetTexture = oldTarget;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(image);
        }
    }
}
