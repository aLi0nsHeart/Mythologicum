using System;
using System.IO;
using DynamicWeatherSystem;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Creates only the new weather assets in the disposable project; never edits a designer scene or imported source asset.</summary>
public static class WeatherVisualAssetBuilder
{
    private const string Folder = "Assets/Mythologicum/Resources/Weather/";
    public static void Build()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\', '/').Contains("/LocalCache/")) throw new Exception("Disposable project required");
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sky = new Material(Shader.Find("Mythologicum/Weather Sky")) { name = "Weather sky" };
            sky.SetTexture("_Sunny", AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/skybox DEMO/textures/2048x1024/20.png"));
            sky.SetTexture("_Rainy", AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/skybox DEMO/textures/2048x1024/18.png"));
            sky.SetTexture("_Dry", AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/skybox DEMO/textures/4096x2048/4.png"));
            sky.SetTexture("_Foggy", AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/skybox DEMO/textures/2048x1024/19.png"));
            sky.SetColor("_Tint", new Color(.5f, .5f, .5f)); sky.SetFloat("_Exposure", 1);
            Save(sky, "WeatherSky.mat");
            var rain = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Weather rain" };
            WeatherParticleUtility.MakeAlphaBlended(rain); rain.SetColor("_BaseColor", Color.white);
            Save(rain, "Rain.mat");
            var sunny = State("Sunny", new Color(1, .95f, .83f), 1.3f, new Color(.56f, .63f, .72f),
                new Color(.64f, .75f, .82f), .0035f, new Color(.5f, .5f, .5f), 1, 0);
            var rainy = State("Rainy", new Color(.72f, .81f, .96f), .65f, new Color(.4f, .46f, .54f),
                new Color(.49f, .57f, .64f), .0065f, new Color(.5f, .53f, .58f), .9f, .8f);
            var dry = State("Dry", new Color(1, .66f, .35f), 1.25f, new Color(.68f, .57f, .45f),
                new Color(.82f, .7f, .48f), .0045f, new Color(.58f, .5f, .4f), 1, 0);
            var foggy = State("Foggy", new Color(.85f, .91f, 1), .8f, new Color(.58f, .64f, .68f),
                new Color(.68f, .75f, .78f), .015f, new Color(.5f, .53f, .56f), .9f, 0);
            var root = new GameObject("Park weather rig");
            var manager = root.AddComponent<WeatherManager>(); manager.DefaultTransitionDuration = 12;
            root.AddComponent<LightModule>(); root.AddComponent<FogModule>(); root.AddComponent<ParkWeatherSkyModule>();
            var anchor = new GameObject("Rain anchor"); anchor.transform.SetParent(root.transform, false);
            var emitter = new GameObject("Rain emitter"); emitter.transform.SetParent(root.transform, false);
            var module = emitter.AddComponent<RainModule>(); var serialized = new SerializedObject(module);
            serialized.FindProperty("followTarget").objectReferenceValue = anchor.transform;
            serialized.FindProperty("maxEmissionRate").intValue = 1000;
            serialized.FindProperty("spawnHeight").floatValue = 40;
            serialized.FindProperty("spawnRadius").floatValue = 70;
            serialized.FindProperty("rainMaterial").objectReferenceValue = rain;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "WeatherRig.prefab"); UnityEngine.Object.DestroyImmediate(root);
            var definition = ScriptableObject.CreateInstance<WeatherVisualDefinition>();
            definition.rig = prefab; definition.skyMaterial = sky;
            definition.sunny = sunny; definition.rainy = rainy; definition.dry = dry; definition.foggy = foggy;
            Save(definition, "WeatherVisuals.asset");
            AssetDatabase.SaveAssets();
            File.WriteAllText("WeatherVisualAssetResults.txt", "PASS: Created four weather appearances, a blended sky, rain material, runtime rig and editable visual settings.");
            EditorApplication.Exit(0);
        }
        catch (Exception error) { File.WriteAllText("WeatherVisualAssetResults.txt", error.ToString()); Debug.LogException(error); EditorApplication.Exit(1); }
    }
    private static void Save(UnityEngine.Object asset, string name)
    {
        string path = Folder + name;
        if (File.Exists(path)) throw new Exception("Refusing to overwrite an existing weather asset: " + path);
        AssetDatabase.CreateAsset(asset, path);
    }
    private static WeatherStateData State(string name, Color light, float intensity, Color ambient, Color fog, float density, Color tint, float exposure, float rain)
    {
        var state = ScriptableObject.CreateInstance<WeatherStateData>(); state.name = name; state.stateName = name;
        state.lightColor = light; state.lightIntensity = intensity; state.ambientColor = ambient;
        state.fogEnabled = true; state.fogColor = fog; state.fogDensity = density;
        state.skyboxTint = tint; state.skyboxExposure = exposure; state.rainIntensity = rain;
        state.rainColor = new Color(.75f, .85f, 1, .55f); state.rainSpeed = 12;
        state.windStrength = rain > 0 ? .15f : .03f; state.windDirection = 45;
        state.ambientClip = null; state.ambientVolume = 0;
        Save(state, name + ".asset"); return state;
    }
}
