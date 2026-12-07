using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    /// <summary>One collider-free mesh per school or whale. A school has one AI, not one AI per fish.</summary>
    public static class AquariumCreatureVisuals
    {
        public static bool TryCreate(Transform parent, CreatureDefinition definition, Material material,
            out GameObject body, out MeshRenderer renderer)
        {
            body = null; renderer = null;
            bool school = definition.placeholderKind == CreaturePlaceholderKind.FishSchool;
            bool turtle = definition.placeholderKind == CreaturePlaceholderKind.Aspidochelone;
            if (!school && !turtle && definition.placeholderKind != CreaturePlaceholderKind.Illhveli) return false;
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            var normals = new List<Vector3>(); var tangents = new List<Vector4>(); var uv = new List<Vector2>();
            void Ellipsoid(Vector3 center, Vector3 radius)
            {
                const int rings = 6, sides = 10; int start = vertices.Count;
                for (int ring = 0; ring <= rings; ring++) for (int side = 0; side <= sides; side++)
                {
                    float latitude = Mathf.PI * ring / rings, longitude = 2 * Mathf.PI * side / sides;
                    var direction = new Vector3(Mathf.Sin(latitude)*Mathf.Cos(longitude), Mathf.Cos(latitude), Mathf.Sin(latitude)*Mathf.Sin(longitude));
                    vertices.Add(center + Vector3.Scale(radius,direction));
                    // Analytic ellipsoid normals remain well-defined at the duplicated seam and poles.
                    normals.Add(new Vector3(direction.x/radius.x,direction.y/radius.y,direction.z/radius.z).normalized);
                    var tangent = new Vector3(-radius.x*Mathf.Sin(longitude),0,radius.z*Mathf.Cos(longitude)).normalized;
                    tangents.Add(new Vector4(tangent.x,tangent.y,tangent.z,1));
                    uv.Add(new Vector2((float)side/sides,1f-(float)ring/rings));
                }
                for (int ring=0;ring<rings;ring++) for(int side=0;side<sides;side++)
                {
                    int a=start+ring*(sides+1)+side,b=a+sides+1;
                    if(ring>0)triangles.AddRange(new[]{a,a+1,b});
                    if(ring<rings-1)triangles.AddRange(new[]{a+1,b+1,b});
                }
            }
            void Fin(Vector3 a,Vector3 b,Vector3 c)
            {
                int start=vertices.Count;
                var normal=Vector3.Cross(b-a,c-a).normalized; var tangent=(b-a).normalized;
                // Each face needs its own vertices. Opposite triangles sharing vertices cancel
                // RecalculateNormals to zero; normalizing those zeros in URP creates NaN pixels.
                vertices.AddRange(new[]{a,b,c,a,c,b});
                normals.AddRange(new[]{normal,normal,normal,-normal,-normal,-normal});
                for(int i=0;i<6;i++)tangents.Add(new Vector4(tangent.x,tangent.y,tangent.z,i<3?1:-1));
                uv.AddRange(new[]{Vector2.zero,Vector2.right,new Vector2(.5f,1),Vector2.zero,new Vector2(.5f,1),Vector2.right});
                triangles.AddRange(new[]{start,start+1,start+2,start+3,start+4,start+5});
            }
            if(turtle)
            {
                // Juvenile island turtle: domed carapace, broad swimming flippers and rocky shell scutes.
                Ellipsoid(new Vector3(0,.08f,0),new Vector3(1.15f,.48f,1.35f));
                Ellipsoid(new Vector3(0,-.17f,.08f),new Vector3(1.06f,.27f,1.3f));
                Ellipsoid(new Vector3(0,-.02f,1.45f),new Vector3(.38f,.28f,.57f));
                Ellipsoid(new Vector3(0,.01f,1.86f),new Vector3(.3f,.23f,.25f));
                foreach(int side in new[]{-1,1})
                {
                    Ellipsoid(new Vector3(side*1.12f,-.2f,.56f),new Vector3(.8f,.12f,.35f));
                    Ellipsoid(new Vector3(side*.95f,-.22f,-.91f),new Vector3(.56f,.1f,.32f));
                }
                Fin(new Vector3(0,-.15f,-1.15f),new Vector3(-.2f,-.2f,-1.8f),new Vector3(.2f,-.2f,-1.8f));
                for(int i=0;i<5;i++)
                {
                    float angle=i*Mathf.PI*.4f;
                    Ellipsoid(new Vector3(Mathf.Cos(angle)*.54f,.43f,Mathf.Sin(angle)*.67f),new Vector3(.32f,.11f,.36f));
                }
                Ellipsoid(new Vector3(0,.52f,0),new Vector3(.39f,.17f,.45f));
            }
            else if (school)
            {
                for(int i=0;i<7;i++)
                {
                    var p=new Vector3((i%3-1)*.52f,(i%2)*.22f-.1f,(i/3-1)*.55f);
                    Ellipsoid(p,new Vector3(.16f,.2f,.4f));
                    Fin(p+new Vector3(0,0,-.3f),p+new Vector3(0,.27f,-.65f),p+new Vector3(0,-.27f,-.65f));
                }
            }
            else
            {
                Ellipsoid(new Vector3(0,0,.1f),new Vector3(.85f,.7f,1.8f));
                Ellipsoid(new Vector3(0,.03f,1.3f),new Vector3(.74f,.62f,.85f));
                Ellipsoid(new Vector3(0,-.05f,-1.55f),new Vector3(.34f,.25f,.9f));
                Fin(new Vector3(0,0,-2.25f),new Vector3(-1.25f,0,-2.65f),new Vector3(-.25f,.08f,-1.85f));
                Fin(new Vector3(0,0,-2.25f),new Vector3(1.25f,0,-2.65f),new Vector3(.25f,.08f,-1.85f));
                Fin(new Vector3(-.6f,-.22f,.65f),new Vector3(-1.6f,-.4f,-.5f),new Vector3(-.7f,-.3f,-.5f));
                Fin(new Vector3(.6f,-.22f,.65f),new Vector3(1.6f,-.4f,-.5f),new Vector3(.7f,-.3f,-.5f));
                Fin(new Vector3(0,.55f,-.25f),new Vector3(0,1.15f,-.9f),new Vector3(0,.5f,-1.15f));
            }
            body=new GameObject(turtle ? "Juvenile Aspidochelone" : school ? "Fish school" : "Illhveli whale");body.transform.SetParent(parent,false);body.transform.localScale=definition.bodyScale;
            body.AddComponent<MeshFilter>();renderer=body.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            var mesh=new Mesh {name=body.name};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetTangents(tangents);mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
            body.AddComponent<RuntimeGroundMesh>().Set(mesh);
            var tint=new MaterialPropertyBlock();tint.SetColor("_BaseColor",definition.color);tint.SetColor("_Color",definition.color);renderer.SetPropertyBlock(tint);
            return true;
        }
    }
}
