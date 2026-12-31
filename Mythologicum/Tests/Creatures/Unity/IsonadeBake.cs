// Run IsonadeBake.Run in a disposable LocalCache project with SharkV1.fbx in Assets/FishInput.
// The resulting prefab uses one material, one skinned mesh and no dependencies on the import folder.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class IsonadeBake
{
    const string Root = "Assets/Mythologicum/";
    const string Folder = "/Creatures/Isonade/";
    const string Source = "Assets/FishInput/SharkV1.fbx";
    const string Model = Root + "Models" + Folder + "Isonade.asset";
    const string MaterialPath = Root + "Materials" + Folder + "Isonade.mat";
    const string Palette = Root + "Textures" + Folder + "Isonade.asset";
    const string Prefab = Root + "Prefabs" + Folder + "Isonade.prefab";

    // Midnight blue, turquoise countershading, ivory, mouth, eyes, aged gold and bone.
    static readonly string[] Colors = {
        "233555", "2B5970", "308A91", "B4DFD6", "E4EBDA", "953847", "371A35", "FFF1C9",
        "FFB12C", "100F24", "CA8A47", "F2CD80", "FFF3D6", "132642", "4EC2B1", "EB6945"
    };

    public static void Run()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))
            throw new InvalidOperationException("Use an isolated LocalCache project.");
        try
        {
            foreach (string dir in new[] {"Models","Textures","Materials","Prefabs"})
                Directory.CreateDirectory(Root + dir + Folder);
            AssetDatabase.Refresh();
            var mesh = AssetDatabase.LoadAssetAtPath<GameObject>(Source).GetComponentInChildren<MeshFilter>().sharedMesh;
            if (mesh.vertexCount != 2850 || mesh.bounds.size.x < 5.8f) throw new Exception("Unexpected SharkV1 geometry");
            var palette = new Texture2D(Colors.Length, 1, TextureFormat.RGBA32, false)
                { name = "Isonade", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < Colors.Length; i++)
            {
                if (!ColorUtility.TryParseHtmlString("#" + Colors[i], out var color)) throw new Exception(Colors[i]);
                palette.SetPixel(i, 0, color);
            }
            palette.Apply();
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Isonade" };
            material.SetTexture("_BaseMap", Store(palette, Palette));
            material.SetFloat("_Smoothness", .32f);
            material.SetFloat("_Cull", 0);
            var body = new GameObject("Isonade");
            var skin = body.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = Store(Build(mesh), Model);
            skin.sharedMaterial = Store(material, MaterialPath);
            skin.localBounds = skin.sharedMesh.bounds;
            var saved = PrefabUtility.SaveAsPrefabAsset(body, Prefab);
            Object.DestroyImmediate(body);
            AssetDatabase.SaveAssets();
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(saved, out string guid, out long id);
            Debug.Log($"ISONADE PREFAB {{fileID: {id}, guid: {guid}, type: 3}}");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static T Store<T>(T value, string path) where T : Object
    {
        var old = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!old) { AssetDatabase.CreateAsset(value, path); return value; }
        EditorUtility.CopySerialized(value, old);
        EditorUtility.SetDirty(old);
        Object.DestroyImmediate(value);
        return old;
    }

    // Work in the source shark's frame: negative X is the nose, positive X the tail.
    static Vector3 Shape(Vector3 p)
    {
        float tail = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.7f, 2.55f, p.x));
        p.y += .51f * tail * (p.y - .2f);
        p.x += Mathf.Max(0, p.x - 1.65f) * .32f;
        return new Vector3(p.z, p.y + .92f, -p.x);
    }

    static int Pigment(Vector3 p, float u)
    {
        // Original palette islands keep the teeth, gums, eyes and underbelly distinct.
        if (u < .01f) return 7;
        if (u < .1f) return 8;
        if (u > .95f) return 7;
        if (u > .9f) return 4;
        if (u > .69f) return 5;
        if (u < .60f) return 6;
        if (p.y > .98f || Mathf.Abs(p.z) > .94f || p.x > 2.75f) return 14;
        if (p.x > 2.18f) return p.y < .1f || p.y > .55f ? 2 : 1;
        if (p.y > .38f || Mathf.Abs(p.z) > .55f) return 0;
        return p.y > .15f ? 1 : p.y > -.04f ? 2 : 3;
    }

    static Mesh Build(Mesh source)
    {
        var points = new List<Vector3>();
        var uvs = new List<Vector2>();
        var indices = new List<int>();
        void Triangle(Vector3 a, Vector3 b, Vector3 c, int color)
        {
            int n = points.Count;
            points.Add(Shape(a)); points.Add(Shape(b)); points.Add(Shape(c));
            for (int k = 0; k < 3; k++) { indices.Add(n + k); uvs.Add(new Vector2((color + .5f) / Colors.Length, .5f)); }
        }
        var vertices = source.vertices;
        var uv = source.uv;
        var faces = source.triangles;
        for (int i = 0; i < faces.Length; i += 3)
        {
            var a = vertices[faces[i]]; var b = vertices[faces[i+1]]; var c = vertices[faces[i+2]];
            Triangle(a, b, c, Pigment((a+b+c)/3, uv[faces[i]].x));
        }

        // A broad root and a recurved ivory tip. Each hook is embedded in the
        // caudal fin and deforms with the same wave as the adjacent skin.
        void Hook(Vector3 root, Vector3 direction, Vector3 curl, float length)
        {
            var axis = direction.normalized;
            var side = Vector3.Cross(axis, curl).normalized;
            var up = Vector3.Cross(side, axis);
            var bend = root + length * (.66f * axis + .08f * up);
            var tip = root + length * (.77f * axis + .58f * up);
            for (int k = 0; k < 5; k++)
            {
                Vector3 Ring(int n) => (Mathf.Cos(n * 2 * Mathf.PI / 5) * up + Mathf.Sin(n * 2 * Mathf.PI / 5) * side) * length;
                var a = root + Ring(k) * .24f; var b = root + Ring(k+1) * .24f;
                var c = bend + Ring(k+1) * .15f; var d = bend + Ring(k) * .15f;
                Triangle(a,b,c,10); Triangle(a,c,d,11); Triangle(d,c,tip,12);
            }
        }
        for (int i=0; i<8; i++)
        {
            float y = -.29f + .148f*i;
            float x = 2.48f + Mathf.Max(0, y-.26f)*.51f + Mathf.Max(0,-y)*.38f;
            Hook(new Vector3(x,y,0), new Vector3(1,y-.2f,0), Vector3.up, .24f + Mathf.Abs(y-.18f)*.22f);
        }

        foreach (int side in new[]{-1,1})
        {
            for(int i=0; i<6; i++)
            {
                float y = -.235f + i*.195f;
                Hook(new Vector3(2.36f+Mathf.Abs(y-.19f)*.47f,y,side*.018f),
                    new Vector3(.42f,y-.2f,side),Vector3.left,.22f + .14f*Mathf.Abs(y-.2f));
            }
            // Warm amber eye with a dark slit and a swept brow on each side.
            Vector3 eye = new Vector3(-2.427f,.187f,side*.269f);
            var outward = new Vector3(-.44f,.24f,side).normalized;
            var tangent = Vector3.Cross(Vector3.up,outward).normalized;
            var vertical = Vector3.Cross(outward,tangent);
            for(int k=0;k<8;k++)
            {
                Vector3 Iris(int i) => eye + tangent * (.085f*Mathf.Cos(i*Mathf.PI/4)) + vertical * (.057f*Mathf.Sin(i*Mathf.PI/4));
                Triangle(eye + outward*.044f, Iris(k), Iris(k+1),8);
            }
            var pupil=eye+outward*.046f;
            Triangle(pupil+vertical*.042f,pupil-tangent*.014f,pupil-vertical*.042f,9);
            Triangle(pupil+vertical*.042f,pupil-vertical*.042f,pupil+tangent*.014f,9);
            Hook(new Vector3(-2.46f,.248f,.197f*side),new Vector3(1,.35f,side*.46f),Vector3.up,.31f);
        }

        var skin = new Mesh { name = "Isonade" };
        skin.SetVertices(points); skin.SetUVs(0,uvs); skin.SetTriangles(indices,0);
        skin.RecalculateNormals(); skin.RecalculateTangents();
        var sin = new Vector3[points.Count]; var cos = new Vector3[points.Count];
        for (int i=0;i<points.Count;i++)
        {
            float t = Mathf.InverseLerp(3,-3.65f,points[i].z);
            float swing = .06f + .83f*t*t*t;
            sin[i] = Vector3.right*(swing*Mathf.Cos(4.5f*t));
            cos[i] = Vector3.right*(-swing*Mathf.Sin(4.5f*t));
        }
        skin.AddBlendShapeFrame("SwimSin",100,sin,null,null);
        skin.AddBlendShapeFrame("SwimCos",100,cos,null,null);
        // The tail sweep stays within the pectoral fin span.
        var bounds=skin.bounds; bounds.Expand(new Vector3(.28f,.02f,0)); skin.bounds=bounds;
        return skin;
    }
}
