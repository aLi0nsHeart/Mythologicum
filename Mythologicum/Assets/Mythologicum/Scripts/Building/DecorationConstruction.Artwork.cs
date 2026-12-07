using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mythologicum
{
    public sealed partial class DecorationConstruction
    {
        private static void Scenery(Transform parent, DecorationItemDefinition item, Material[] p)
        {
            float h = item.height;
            switch (item.visualKind)
            {
                case DecorationVisualKind.Fountain:
                    Part(parent, "Stone basin", PrimitiveType.Cylinder, new Vector3(0,.1f,0), new Vector3(1.7f,.1f,1.7f), p[0]);
                    Part(parent, "Water", PrimitiveType.Cylinder, new Vector3(0,.21f,0), new Vector3(1.45f,.015f,1.45f), p[2]);
                    Part(parent, "Pedestal", PrimitiveType.Cylinder, new Vector3(0,h*.32f,0), new Vector3(.26f,h*.24f,.26f), p[1]);
                    Part(parent, "Upper bowl", PrimitiveType.Sphere, new Vector3(0,h*.58f,0), new Vector3(.8f,.16f,.8f), p[0]);
                    Part(parent, "Upper water", PrimitiveType.Cylinder, new Vector3(0,h*.63f,0), new Vector3(.66f,.02f,.66f), p[2]);
                    Part(parent, "Spout", PrimitiveType.Cylinder, new Vector3(0,h*.75f,0), new Vector3(.09f,h*.12f,.09f), p[1]);
                    Part(parent, "Water plume", PrimitiveType.Sphere, new Vector3(0,h*.91f,0), new Vector3(.16f,h*.16f,.16f), p[2]);
                    break;
                case DecorationVisualKind.WingedStatue:
                    Part(parent, "Plinth", PrimitiveType.Cube, new Vector3(0,h*.08f,0), new Vector3(1.2f,h*.16f,1), p[0]);
                    Part(parent, "Brass base", PrimitiveType.Cube, new Vector3(0,h*.18f,0), new Vector3(.9f,h*.05f,.75f), p[1]);
                    Part(parent, "Bird body", PrimitiveType.Sphere, new Vector3(0,h*.49f,0), new Vector3(.43f,h*.5f,.5f), p[2]);
                    Part(parent, "Head", PrimitiveType.Sphere, new Vector3(0,h*.79f,-.08f), new Vector3(.32f,.32f,.32f), p[2]);
                    Part(parent, "Beak", PrimitiveType.Cube, new Vector3(0,h*.78f,-.28f), new Vector3(.13f,.1f,.27f), p[1]);
                    for (int side=-1;side<=1;side+=2) for (int i=0;i<5;i++)
                    {
                        var feather=Part(parent,"Wing feather",PrimitiveType.Capsule,new Vector3(side*(.24f+i*.095f),h*(.64f+i*.025f),.09f+i*.035f),new Vector3(.14f,h*(.12f+i*.025f),.1f),p[2]);
                        feather.transform.localRotation=Quaternion.Euler(0,0,-side*(25+i*7));
                    }
                    break;
                case DecorationVisualKind.Flowerbed:
                    Part(parent,"Planter",PrimitiveType.Cylinder,new Vector3(0,.08f,0),new Vector3(1.6f,.08f,1.6f),p[0]);
                    for(int i=0;i<13;i++)
                    {
                        float angle=i*2.399963f,r=i==0?0:.28f+(i%3)*.13f;
                        var pos=new Vector3(Mathf.Cos(angle)*r,h*.48f,Mathf.Sin(angle)*r);
                        Part(parent,"Leaves",PrimitiveType.Sphere,pos,new Vector3(.37f,h*.55f,.34f),p[1]);
                        Part(parent,"Flower",PrimitiveType.Sphere,pos+Vector3.up*h*.3f,new Vector3(.18f,.12f,.18f),p[2]);
                    }
                    break;
                case DecorationVisualKind.Coral:
                    Part(parent,"Reef base",PrimitiveType.Sphere,new Vector3(0,.08f,0),new Vector3(1.4f,.22f,1.2f),p[0]);
                    for(int i=0;i<5;i++)
                    {
                        float x=(i-2)*.24f,z=(i%2-.5f)*.38f,top=h*(.55f+(i%3)*.16f);
                        Branch(parent,new Vector3(x,.12f,z),new Vector3(x,top,z),.11f,p[1+i%2]);
                        Branch(parent,new Vector3(x,top*.55f,z),new Vector3(x-.18f,top*.9f,z+.14f),.07f,p[1+i%2]);
                        Branch(parent,new Vector3(x,top*.7f,z),new Vector3(x+.18f,top,z-.1f),.07f,p[1+i%2]);
                    }
                    break;
                case DecorationVisualKind.Seaweed:
                    Part(parent,"Pebble bed",PrimitiveType.Sphere,new Vector3(0,.06f,0),new Vector3(1.1f,.16f,1),p[0]);
                    for(int i=0;i<7;i++)
                    {
                        float x=(i%3-1)*.27f,z=(i/3-1)*.28f,top=h*(.65f+(i%3)*.14f);
                        var a=new Vector3(x,.08f,z);var b=new Vector3(x+.12f,top*.55f,z);var c=new Vector3(x-.06f,top,z+.1f);
                        Branch(parent,a,b,.065f,p[1]);Branch(parent,b,c,.05f,p[1]);
                        var leaf=Part(parent,"Kelp frond",PrimitiveType.Sphere,b,new Vector3(.2f,top*.65f,.06f),p[2]);
                        leaf.transform.localRotation=Quaternion.Euler(12,30*i,-20);
                    }
                    break;
                case DecorationVisualKind.SunkenBoat:
                    var hull=new GameObject("Wrecked rowboat");hull.transform.SetParent(parent,false);hull.transform.localRotation=Quaternion.Euler(0,0,9);
                    var t=hull.transform;
                    Part(t,"Keel",PrimitiveType.Cube,new Vector3(0,.12f,0),new Vector3(1.6f,.13f,.48f),p[0]);
                    for(int i=-2;i<=2;i++)
                    {
                        float x=i*.28f,width=.65f-Mathf.Abs(i)*.1f;
                        Part(t,"Hull rib",PrimitiveType.Cube,new Vector3(x,.24f,0),new Vector3(.07f,.18f,width),p[1]);
                    }
                    for(int side=-1;side<=1;side+=2)
                    {
                        Branch(t,new Vector3(-.72f,.28f,side*.17f),new Vector3(-.3f,.45f,side*.43f),.11f,p[0]);
                        Branch(t,new Vector3(-.3f,.45f,side*.43f),new Vector3(.53f,.43f,side*.35f),.11f,p[0]);
                        Branch(t,new Vector3(.53f,.43f,side*.35f),new Vector3(.86f,.31f,0),.11f,p[1]);
                    }
                    Part(t,"Broken seat",PrimitiveType.Cube,new Vector3(-.28f,.42f,0),new Vector3(.16f,.07f,.78f),p[1]);
                    Branch(t,new Vector3(.1f,.15f,0),new Vector3(.45f,h*.89f,.08f),.08f,p[0]);
                    Part(t,"Algae",PrimitiveType.Sphere,new Vector3(-.5f,.26f,.26f),new Vector3(.35f,.2f,.25f),p[2]);
                    break;
                case DecorationVisualKind.FoodBush:
                    Part(parent,"Woody stem",PrimitiveType.Cylinder,new Vector3(0,h*.25f,0),new Vector3(.15f,h*.25f,.15f),p[0]);
                    for(int i=0;i<5;i++)
                    {
                        float angle=i*Mathf.PI*.4f;
                        Part(parent,"Edible leaves",PrimitiveType.Sphere,new Vector3(Mathf.Cos(angle)*.35f,h*(.45f+(i%2)*.12f),Mathf.Sin(angle)*.35f),new Vector3(.8f,h*.65f,.8f),p[1+i%2]);
                    }
                    break;
                case DecorationVisualKind.Reeds:
                    for(int i=0;i<9;i++)
                    {
                        float x=(i%3-1)*.34f,z=(i/3-1)*.34f,top=h*(.68f+(i%3)*.13f);
                        Branch(parent,new Vector3(x,0,z),new Vector3(x+.08f,top,z),.045f,p[1]);
                        var leaf=Part(parent,"Reed leaf",PrimitiveType.Sphere,new Vector3(x-.08f,top*.55f,z),new Vector3(.09f,top*.7f,.06f),p[2]);
                        leaf.transform.localRotation=Quaternion.Euler(0,0,20);
                        Part(parent,"Cattail",PrimitiveType.Capsule,new Vector3(x+.08f,top*.92f,z),new Vector3(.1f,top*.085f,.1f),p[0]);
                    }
                    break;
            }
        }

        private static void Branch(Transform parent, Vector3 start, Vector3 end, float width, Material material)
        {
            var delta=end-start;
            var part=Part(parent,"Branch or timber",PrimitiveType.Cylinder,(start+end)*.5f,new Vector3(width,delta.magnitude*.5f,width),material);
            part.transform.localRotation=Quaternion.FromToRotation(Vector3.up,delta.normalized);
        }

        // Generated scenery uses at most three renderers, rather than one draw for every flower or coral branch.
        // RuntimeGroundMesh also releases the combined meshes of temporary placement previews.
        private static void CombineArtwork(Transform root, Material[] palette)
        {
            var filters=root.GetComponentsInChildren<MeshFilter>();
            foreach(var material in palette)
            {
                var parts=new List<CombineInstance>();
                foreach(var filter in filters)
                    if(filter.sharedMesh!=null && filter.GetComponent<Renderer>().sharedMaterial==material)
                        parts.Add(new CombineInstance{mesh=filter.sharedMesh,transform=root.worldToLocalMatrix*filter.transform.localToWorldMatrix});
                if(parts.Count==0)continue;
                var mesh=new Mesh{name="Combined decoration artwork"};mesh.CombineMeshes(parts.ToArray(),true,true);mesh.RecalculateBounds();
                var combined=new GameObject(material.name);combined.transform.SetParent(root,false);
                combined.AddComponent<MeshFilter>();combined.AddComponent<MeshRenderer>().sharedMaterial=material;
                combined.AddComponent<RuntimeGroundMesh>().Set(mesh);
            }
            foreach(var filter in filters){filter.gameObject.SetActive(false);Object.Destroy(filter.gameObject);}
        }
    }
}
