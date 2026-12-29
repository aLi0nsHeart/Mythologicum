using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mythologicum;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Copy into the disposable project's Assets for Editor/player checks; never ship this harness.
public sealed class AquariumRenderSmoke : MonoBehaviour
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private int checks;
    private static string Folder => Application.isEditor ? Directory.GetCurrentDirectory() : Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    private static string Result => Path.Combine(Folder, Application.isEditor ? "AquariumRenderEditorResults.txt" : "AquariumRenderPlayerResults.txt");
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);
    private static Vector2Int C(int x, int z) => new Vector2Int(x, z);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        bool run = Environment.GetCommandLineArgs().Contains("--aquarium-render-smoke");
#if UNITY_EDITOR
        run |= UnityEditor.SessionState.GetBool("AquariumRenderSmoke", false);
        UnityEditor.SessionState.SetBool("AquariumRenderSmoke", false);
#endif
        if (!run || FindFirstObjectByType<AquariumRenderSmoke>() != null) return;
        var root = new GameObject("Aquarium rendering checks"); DontDestroyOnLoad(root); root.AddComponent<AquariumRenderSmoke>();
    }
    private void Start() => StartCoroutine(Guard(Run()));
    private IEnumerator Guard(IEnumerator run)
    {
        var began = DateTime.UtcNow;
        while (true)
        {
            bool more = false; object current = null; Exception failure = null;
            try {
                if ((DateTime.UtcNow - began).TotalSeconds > 180) throw new Exception("Aquarium rendering checks timed out");
                more = run.MoveNext(); if (more) current = run.Current;
            } catch (Exception error) { failure = error; }
            if (failure != null || !more) {
                File.WriteAllText(Result, failure == null ? "PASS: " + checks + " aquarium shader, placement, draw-order and multi-angle pixel checks." : "FAIL after " + checks + ": " + failure);
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(failure == null ? 0 : 1);
#else
                Application.Quit(failure == null ? 0 : 1);
#endif
                yield break;
            }
            yield return current;
        }
    }
    private void Check(bool yes, string why)
    { checks++; if (!yes) throw new Exception(why); Debug.Log("AQUARIUM RENDER PASS: " + why); }
    private IEnumerator Run()
    {
        while (FindFirstObjectByType<MainMenuPresentation>() == null) yield return null;
        FindFirstObjectByType<SceneNavigation>().StartConfiguredGame(new MapGenerationOptions {
            width = 50, depth = 50, seed = 134781, relief = 0, forestDensity = 0, featureSize = 28 });
        while (SceneTransition.IsLoading || FindFirstObjectByType<BuildModeController>()?.IsReady != true) yield return null;
        var park = FindFirstObjectByType<BuildModeController>(); park.enabled = false; Time.timeScale = 0;
        var controller = park.GetComponent<IsometricCameraController>(); controller.enabled = false; controller.StopFollowing();
        park.Visitors.Definition.maximumVisitors = 0;
        var weather = park.Weather.Capture(); weather.current = WeatherKind.Sunny; park.Weather.Restore(weather); park.WeatherVisuals.RefreshWeather(true);
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) canvas.gameObject.SetActive(false);
        foreach (string name in new[] { "Enrichment trees", "Natural rocks" }) {
            var group = GameObject.Find(name); if (group != null) foreach (var target in group.GetComponentsInChildren<DemolitionTarget>()) target.Demolish();
        }
        GameObject.Find("Prototype Landmarks")?.SetActive(false); Physics.SyncTransforms();
        var grid = Field<SquareBuildGrid>(park, "grid"); var buildings = Field<BuildingConstruction>(park, "buildingConstruction");
        var paths = Field<PathConstruction>(park, "paths"); var fences = Field<FenceConstruction>(park, "fences");
        var definitions = Field<BuildingDefinition[]>(park, "buildingCatalog");
        var entrance = definitions.Single(d => d.kind == BuildingKind.ParkEntrance).Copy();
        entrance.width = entrance.depth = 1; entrance.entranceColumn = 0; entrance.visualPrefab = null;
        Check(buildings.TryPlace(new BuildingFootprint(entrance, C(2, 2), 0)), "a normal building still places in the player");
        for (int x = 16; x < 32; x++) {
            Check(fences.TryPlace(new FenceEdge(C(x, 12), true), FenceKind.Aquarium), "south tank wall " + x);
            Check(fences.TryPlace(new FenceEdge(C(x, 28), true), FenceKind.Aquarium), "north tank wall " + x);
        }
        for (int z = 12; z < 28; z++) {
            Check(fences.TryPlace(new FenceEdge(C(16, z), false), FenceKind.Aquarium), "west tank wall " + z);
            Check(fences.TryPlace(new FenceEdge(C(32, z), false), FenceKind.Aquarium), "east tank wall " + z);
        }
        Call(park, "RefreshSpecialEnclosures"); Call(park, "RefreshTerrainAttachments"); Physics.SyncTransforms();
        Field<GroundVegetation>(park, "groundVegetation").Refresh();
        Check(grid.Habitat.WaterDepth(C(24, 20)) > 3.9f, "completed walls excavate the real tank");
        var galleryDefinition = definitions.Single(d => d.kind == BuildingKind.UnderwaterGallery).Copy();
        galleryDefinition.visualPrefab = null;
        var footprint = new BuildingFootprint(galleryDefinition, C(18, 11), 0, true);
        var previewRoot = new GameObject("Aquarium build preview");
        int originalCount = buildings.Network.Records.Count;
        var preview = buildings.CreateVisual(previewRoot.transform, galleryDefinition, footprint);
        Check(preview.GetComponentsInChildren<MeshRenderer>().Any(r => r.name == "Gallery glass roof") && buildings.Network.Records.Count == originalCount,
            "glass preview renders without reserving or corrupting building occupancy");
        previewRoot.SetActive(false); Destroy(previewRoot);
        Check(buildings.TryPlace(footprint), "underwater gallery places after its glass preview");
        var gallery = (Transform)Call(buildings, "TransformFor", buildings.Network.Records.Last());
        var plan = grid.Tunnels.Plan(new FenceEdge(C(16, 20), false), new FenceEdge(C(32, 20), false));
        Check(plan != null && paths.TryPlaceTunnel(plan), "real underwater tunnel construction succeeds");
        yield return null;
        var glass = gallery.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial.name == "Viewing bay glass").ToArray();
        var tunnelGlass = GameObject.Find("Underwater tunnel").GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial.name == "Viewing bay glass").ToArray();
        Check(glass.Length >= 4 && tunnelGlass.Length > 10, "gallery and tunnel retain all glazing renderers");
        var waterRenderer = GameObject.Find("Habitat terrain surfaces").GetComponentsInChildren<MeshRenderer>()
            .First(r => r.sharedMaterial.name == "Aquarium pool water");
        var water = waterRenderer.sharedMaterial;
        Check(water.shader.name == "Mythologicum/Low Poly Water" && water.GetTexture("_ShoreTex") != null
            && water.GetFloat("_WaveHeight") > 0, "the terrain material includes waves and shore foam");
        Check(water.shader.isSupported && water.GetFloat("_ZWrite") == 0 && water.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"),
            "the built player retains a transparent, non-depth-writing water shader variant");
        foreach (var renderer in glass.Concat(tunnelGlass)) {
            var material = renderer.sharedMaterial;
            Check(material.shader.isSupported && material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")
                && material.GetFloat("_ZWrite") == 0 && material.GetFloat("_Cull") == 0 && material.renderQueue < water.renderQueue,
                "glazing is double sided and consistently ordered below water: " + renderer.name);
        }
        foreach (var subject in new[] { glass, tunnelGlass }) {
            var bounds = subject[0].bounds; foreach (var renderer in subject) bounds.Encapsulate(renderer.bounds); Vector3 center = bounds.center;
            for (int angle = 0; angle < 6; angle++) {
                var camera = Camera.main; camera.transform.position = center + Quaternion.Euler(0, angle * 60, 0) * new Vector3(0, angle % 2 == 0 ? 20 : 10, -20);
                camera.transform.LookAt(center); camera.nearClipPlane = .1f;
                string name = (subject == glass ? "Gallery" : "Tunnel") + "-" + angle;
                var visible = Capture(name); foreach (var renderer in subject) renderer.enabled = false;
                var hidden = Capture(null); foreach (var renderer in subject) renderer.enabled = true;
                Check(visible.Count(p => p.r > .9f && p.b > .9f && p.g < .1f) < visible.Length / 1000, name + " has no missing-shader magenta");
                int pixels = visible.Where((p, i) => Mathf.Abs(p.r - hidden[i].r) + Mathf.Abs(p.g - hidden[i].g) + Mathf.Abs(p.b - hidden[i].b) > .006f).Count();
                Check(pixels > 15, name + " glazing is actually visible from this camera angle; pixels=" + pixels);
                yield return null;
            }
        }
        Check(paths.TryRemoveTunnel(grid.Tunnels.Records.Single()), "glass tunnel remains demolishable");

        var pond = C(10, 36);
        float level = grid.Origin.y - .1f;
        Check(grid.Terrain.TryExcavateBasin(grid, new Vector2(pond.x, pond.y), 7, 0, 2.5f, null, out _),
            "excavated a shallow basin across a chunk boundary");
        grid.Habitat.ConfigureNaturalWater(true, level);
        Call(park, "RefreshTerrainAttachments");
        Field<GroundVegetation>(park, "groundVegetation").Refresh();
        yield return null;
        var surface = Field<HabitatTerrainSurface>(park, "habitatSurface");
        var pondMeshes = surface.Root.GetComponentsInChildren<MeshRenderer>()
            .Where(r => r.sharedMaterial == water && r.bounds.center.y < grid.Origin.y - .05f)
            .Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray();
        Check(grid.Habitat.IsNaturalPond(pond) && pondMeshes.Length >= 2, "natural ponds share the pool shader");
        var weights = new Dictionary<Vector3, byte>();
        foreach (var mesh in pondMeshes)
        {
            var vertices = mesh.vertices;
            var colors = mesh.colors32;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (weights.TryGetValue(vertices[i], out byte previous) && previous != colors[i].a)
                    throw new Exception("Inconsistent wave weights at " + vertices[i]);
                weights[vertices[i]] = colors[i].a;
            }
        }
        Check(weights.Values.Contains((byte)0) && weights.Values.Contains((byte)255),
            "pond edges stay fixed while interior vertices can move");
        Vector3 focus = grid.CellCenter(pond);
        focus.y = level;
        Camera.main.transform.position = focus + new Vector3(9, 15, -20);
        Camera.main.transform.LookAt(focus);
        var pondImage = Capture("NaturalPond");
        Check(pondImage.Count(p => p.r > .9f && p.b > .9f && p.g < .1f) < pondImage.Length / 1000,
            "natural pond renders without missing-shader magenta");
        float height = water.GetFloat("_WaveHeight");
        water.SetFloat("_WaveHeight", 0);
        var flat = Capture(null);
        water.SetFloat("_WaveHeight", height);
        Check(pondImage.Where((p, i) => Mathf.Abs(p.g - flat[i].g) > .01f).Count() > 100,
            "wave displacement changes the rendered pond");
        float strength = water.GetFloat("_FoamStrength");
        water.SetFloat("_FoamStrength", 0);
        var still = Capture(null);
        water.SetFloat("_FoamStrength", strength);
        Check(pondImage.Where((p, i) => p.r - still[i].r > .04f).Count() > 100,
            "depth-based shore foam is visible");
    }
    private static Color[] Capture(string name)
    {
        var camera = Camera.main; const int width = 640, height = 480;
        var previous = camera.targetTexture; var active = RenderTexture.active;
        var target = new RenderTexture(width, height, 24); target.Create(); Texture2D image = null;
        try {
            camera.targetTexture = target;
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            for (int i = 0; i < 2; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            if (name != null) { var folder = Path.Combine(Folder, Application.isEditor ? "AquariumEditorCaptures" : "AquariumPlayerCaptures"); Directory.CreateDirectory(folder); File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG()); }
            return image.GetPixels();
        } finally { camera.targetTexture = previous; RenderTexture.active = active; if (image != null) DestroyImmediate(image); target.Release(); DestroyImmediate(target); }
    }
}
