using System;
using System.IO;
using System.Linq;
using Mythologicum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>Disposable project only. Inspect the actual scene material and generated aquatic meshes.</summary>
[InitializeOnLoad]
public static class AquariumVisualValidation
{
    private const string Running="AquariumVisualValidation.running";
    private static int wait;
    private static bool ready;
    static AquariumVisualValidation()
    {
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool(Running,false))return;
            SessionState.SetBool(Running,false);ready=true;wait=0;
        };
        EditorApplication.update+=()=>
        {
            if(!ready||!Application.isPlaying||++wait<5)return;ready=false;
            try {Run();EditorApplication.Exit(0);}catch(Exception e){File.WriteAllText("AquariumVisualResults.txt",e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        };
    }
    public static void Start()
    {
        SessionState.SetBool(Running,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    private static void Run()
    {
        Directory.CreateDirectory("LocalCache/AquariumVisuals");
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.3f,.3f,.3f);
        var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.3f;sun.transform.rotation=Quaternion.Euler(50,-30,0);
        var source=AssetDatabase.LoadAssetAtPath<Material>("Assets/Mythologicum/Materials/Vegetation/MeadowGround.mat");
        var shared=new Material(source);shared.name="Actual placeholder source";
        var camera=new GameObject("Aquatic visual camera").AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.1f,.1f,.1f);camera.allowHDR=true;
        camera.transform.position=new Vector3(8,7,-10);camera.transform.LookAt(Vector3.zero);camera.orthographic=true;camera.orthographicSize=4.5f;
        var root=new GameObject("Whale visual");var definition=Resources.Load<CreatureDefinition>("Creatures/Illhveli");
        AquariumCreatureVisuals.TryCreate(root.transform,definition,shared,out var body,out var renderer);
        var mesh=body.GetComponent<MeshFilter>().sharedMesh;
        int zero=mesh.normals.Count(n=>n.sqrMagnitude<.5f);
        string report=$"shader={shared.shader.name}, emission keyword={shared.IsKeywordEnabled("_EMISSION")}, emission={shared.GetColor("_EmissionColor")}, zero normals={zero}/{mesh.vertexCount}, uv count={mesh.uv.Length}, tangents={mesh.tangents.Length}\n";
        foreach(var id in new[]{"Illhveli","FishSchool"})
        {
            var sample=new GameObject(id+" geometry check");
            AquariumCreatureVisuals.TryCreate(sample.transform,Resources.Load<CreatureDefinition>("Creatures/"+id),shared,out var shape,out _);
            var geometry=shape.GetComponent<MeshFilter>().sharedMesh;
            if(geometry.normals.Any(n=>!float.IsFinite(n.x)||!float.IsFinite(n.y)||!float.IsFinite(n.z)||Mathf.Abs(n.sqrMagnitude-1)>.001f))
                throw new Exception(id+" contains invalid or zero-length lighting normals.");
            if(geometry.tangents.Length!=geometry.vertexCount||geometry.uv.Length!=geometry.vertexCount)
                throw new Exception(id+" lacks a complete lighting basis or texture coordinates.");
            var points=geometry.vertices;var indices=geometry.triangles;var ns=geometry.normals;
            for(int i=0;i<indices.Length;i+=3)
            {
                var a=indices[i];var b=indices[i+1];var c=indices[i+2];var face=Vector3.Cross(points[b]-points[a],points[c]-points[a]);
                if(face.sqrMagnitude<1e-12f||Vector3.Dot(face,ns[a]+ns[b]+ns[c])<=0)
                    throw new Exception(id+" has a degenerate triangle or reversed lighting normal.");
            }
            report+="PASS: "+id+" has finite unit normals, matching face orientation, nondegenerate triangles, UVs and tangents.\n";
            sample.SetActive(false);Object.Destroy(sample);
        }
        var rt=new RenderTexture(640,480,24,RenderTextureFormat.ARGBFloat);var previous=RenderTexture.active;
        var pixels=new Texture2D(640,480,TextureFormat.RGBAFloat,false,true);
        try
        {
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
            RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,640,480),0,0);pixels.Apply();
            var colors=pixels.GetPixels();int nonfinite=colors.Count(c=>!float.IsFinite(c.r)||!float.IsFinite(c.g)||!float.IsFinite(c.b));
            float peak=colors.Where(c=>float.IsFinite(c.r)&&float.IsFinite(c.g)&&float.IsFinite(c.b)).Max(c=>Mathf.Max(c.r,c.g,c.b));
            report+=$"nonfinite pixels={nonfinite}, peak HDR={peak}\n";
            if(nonfinite!=0)throw new Exception("Whale rendering produces invalid HDR pixels: "+nonfinite);
            if(peak>2)throw new Exception("Non-emissive whale unexpectedly produces HDR bloom energy: "+peak);
            var ldr=new Texture2D(640,480,TextureFormat.RGB24,false);ldr.SetPixels(colors);ldr.Apply();File.WriteAllBytes("LocalCache/AquariumVisuals/Whale.png",ldr.EncodeToPNG());Object.Destroy(ldr);
            var volume=new GameObject("Production daylight bloom").AddComponent<Volume>();volume.isGlobal=true;
            volume.sharedProfile=AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Mythologicum/Settings/DaylightVolume.asset");
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
            RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,640,480),0,0);pixels.Apply();
            if(pixels.GetPixels().Any(c=>!float.IsFinite(c.r)||!float.IsFinite(c.g)||!float.IsFinite(c.b)))
                throw new Exception("Whale rendering becomes invalid with the production bloom settings.");
            var bloomImage=new Texture2D(640,480,TextureFormat.RGB24,false);bloomImage.SetPixels(pixels.GetPixels());bloomImage.Apply();
            File.WriteAllBytes("LocalCache/AquariumVisuals/WhaleWithBloom.png",bloomImage.EncodeToPNG());Object.Destroy(bloomImage);
            report+="PASS: production bloom and tonemapping produce finite pixels.\n";
        }
        finally{RenderTexture.active=previous;rt.Release();Object.Destroy(rt);Object.Destroy(pixels);}
        File.WriteAllText("AquariumVisualResults.txt",report);Debug.Log(report);
    }
}
