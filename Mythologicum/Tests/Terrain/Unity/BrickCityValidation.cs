using System;
using System.IO;
using System.Linq;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Run in a disposable LocalCache project with -batchmode -executeMethod BrickCityValidation.Start.
public static class BrickCityValidation
{
    public static void Start()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))
            throw new InvalidOperationException("Use a disposable validation project.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        foreach (var path in AssetDatabase.GetDependencies("Assets/Mythologicum/Resources/Terrain/BrickCity.asset", true))
            if (path.StartsWith("Assets/") && !path.StartsWith("Assets/Mythologicum/"))
                throw new Exception("External dependency " + path);

        var grid = new SquareBuildGrid(Vector3.zero, 2, 50, 50, new GridHeightField(50,50,2));
        var buildings = new ParkBuildingNetwork(grid, new FenceLayout(grid));
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        var city = new UrbanParkSurroundings(grid, buildings, material);
        var cached = new UrbanParkSurroundings(grid, buildings, material);
        if (!cached.UsedCachedGeometry || city.Root.transform.childCount != cached.Root.transform.childCount)
            throw new Exception("City reuse failed");
        city.Root.SetActive(false);
        var config = Resources.Load<BrickCityDefinition>("Terrain/BrickCity");
        var models = config.houses.Concat(config.hedges).Concat(new[] {
            config.church, config.tree, config.table, config.bench, config.parasol, config.chair, config.lamp
        }).Select(p => p.GetComponent<MeshFilter>()).ToArray();
        foreach (var model in models)
        {
            if (!model.sharedMesh || model.sharedMesh.vertexCount < 1 ||
                model.GetComponent<MeshRenderer>().sharedMaterials.Any(m => !m || !m.shader.isSupported))
                throw new Exception("Invalid model " + model.name);
        }
        if (cached.Root.GetComponentsInChildren<Renderer>().Length > 12 || cached.Root.GetComponentInChildren<Collider>())
            throw new Exception("City created extra renderers or colliders");
        if (!config.street.mainTexture || !config.pavement.mainTexture || config.palettes.Any(m => !m.mainTexture))
            throw new Exception("Missing city textures");
        Debug.Log("BRICK models " + models.Length + " vertices " + models.Sum(m => m.sharedMesh.vertexCount));

        var light = new GameObject("Sun").AddComponent<Light>();
        light.type = LightType.Directional;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = .85f;
        light.transform.rotation = Quaternion.Euler(44, 153, 0);
        light.intensity = 1.15f;
        RenderSettings.sun = light;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.gray;
        var cam = new GameObject("Camera").AddComponent<Camera>();
        cam.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
        cam.backgroundColor = new Color(.55f,.81f,.94f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        var rt = RenderTexture.GetTemporary(1000, 560, 24);
        cam.targetTexture = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        void Shot(string file, Vector3 eye, Vector3 target)
        {
            cam.transform.position = eye;
            cam.transform.LookAt(target);
            RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest {destination = rt});
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            tex.Apply();
            File.WriteAllBytes(file + ".png",tex.EncodeToPNG());
            RenderTexture.active = null;
        }
        // Warm up the render pipeline before capturing material variations.
        RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest {destination = rt});
        Shot("BrickCity", new Vector3(15,9,4), new Vector3(-5,7,-18));
        Shot("BrickStreet", new Vector3(34,4,-4), new Vector3(21,4,-16));
        Shot("BrickSkyline", new Vector3(38,37,23), new Vector3(18,6,-22));
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        Debug.Log("BRICK draws " + cached.BrickDrawCalls);
        if (cached.BrickDrawCalls < 1 || cached.BrickDrawCalls > 36) throw new Exception("Unexpected batch count");
        EditorApplication.Exit(0);
    }
}
