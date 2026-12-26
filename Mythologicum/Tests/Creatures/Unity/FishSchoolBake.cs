using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Run once in a disposable LocalCache project. Stage FishV1..4.fbx and PolyPackFish.png in Assets/FishInput.
// Only the four generated folders under Assets/Mythologicum need to ship.
public static class FishSchoolBake
{
    const string Root = "Assets/Mythologicum/";
    const string Folder = "/Creatures/FishSchool/";
    const string Input = "Assets/FishInput/";
    static readonly Vector3[] Formation = {
        new Vector3(.04f, .03f, .64f), new Vector3(-.38f, .13f, .32f),
        new Vector3(.41f, -.11f, .19f), new Vector3(-.06f, -.12f, -.19f),
        new Vector3(-.61f, -.06f, -.42f), new Vector3(.62f, .12f, -.52f),
        new Vector3(.23f, .08f, -.74f)
    };
    static readonly float[] Yaw = { 1, 7, -4, -3, 5, -8, 2 };
    static readonly float[] Length = { .86f, .78f, .82f, .73f, .66f, .74f, .71f };

    public static void Run()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))
            throw new Exception("Use a disposable project.");
        foreach (var category in new[]{"Models","Materials","Textures","Prefabs"})
            Directory.CreateDirectory(Root + category + Folder);
        AssetDatabase.Refresh();
        var texturePath = Root+"Textures"+Folder+"PolyPackFish.png";
        if (!File.Exists(texturePath) && !AssetDatabase.CopyAsset(Input+"PolyPackFish.png",texturePath))
            throw new Exception("Missing fish palette");
        var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
        material.SetFloat("_Smoothness",.18f);
        material.SetFloat("_Cull",0);
        AssetDatabase.CreateAsset(material,Root+"Materials"+Folder+"FishSchool.mat");
        for (int i=1;i<=4;i++)
        {
            string id="FishV"+i;
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Input+id+".fbx");
            var school=Combine(model.GetComponentInChildren<MeshFilter>().sharedMesh);
            school.name=id+"School";
            AssetDatabase.CreateAsset(school,Root+"Models"+Folder+school.name+".asset");
            var go=new GameObject(school.name);
            var skin=go.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=school;
            skin.sharedMaterial=material;
            skin.localBounds=school.bounds;
            var path=Root+"Prefabs"+Folder+school.name+".prefab";
            PrefabUtility.SaveAsPrefabAsset(go,path);
            Object.DestroyImmediate(go);
            Debug.Log("FISH BAKED "+path+" "+school.bounds);
        }
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }

    static Mesh Combine(Mesh source)
    {
        // Imported fish face -X. Scene models face +Z with the origin below the body.
        var verts=new List<Vector3>(); var normals=new List<Vector3>();
        var uvs=new List<Vector2>(); var triangles=new List<int>();
        var sine=new List<Vector3>(); var cosine=new List<Vector3>();
        var positions=source.vertices; var directions=source.normals;
        for(int i=0;i<Formation.Length;i++)
        {
            int start=verts.Count;
            var yaw=Quaternion.Euler(0,Yaw[i],0);
            var rotate=yaw*Quaternion.Euler(0,90,0);
            var scale=Length[i]/source.bounds.size.x;
            var centre=Formation[i]+Vector3.up*.45f;
            float phase=i*2.4f;
            for(int j=0;j<positions.Length;j++)
            {
                var point=positions[j];
                verts.Add(centre+rotate*(point-source.bounds.center)*scale);
                normals.Add(rotate*directions[j]);
                // A travelling lateral wave grows towards the caudal fin. A second,
                // smaller component moves the whole fish a little within the shoal.
                float t=Mathf.InverseLerp(source.bounds.min.x,source.bounds.max.x,point.x);
                float bend=phase-t*4.4f;
                Vector3 fin=yaw*Vector3.right*(.145f*Length[i]*t*t);
                Vector3 drift=new Vector3(.018f,.012f,0);
                sine.Add(fin*Mathf.Cos(bend)+drift*Mathf.Cos(phase));
                cosine.Add(fin*Mathf.Sin(bend)+drift*Mathf.Sin(phase));
            }
            uvs.AddRange(source.uv);
            foreach(var index in source.triangles) triangles.Add(start+index);
        }
        var result=new Mesh();
        result.SetVertices(verts); result.SetNormals(normals); result.SetUVs(0,uvs);
        result.SetTriangles(triangles,0); result.RecalculateTangents();
        result.AddBlendShapeFrame("SwimSin",100,sine.ToArray(),null,null);
        result.AddBlendShapeFrame("SwimCos",100,cosine.ToArray(),null,null);
        var bounds=result.bounds; bounds.Expand(new Vector3(.32f,.04f,0.06f)); result.bounds=bounds;
        return result;
    }
}
