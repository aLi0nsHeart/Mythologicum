using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Mythologicum
{
    /// <summary>Low polygon shared scenery meshes; generated once, with no physics.</summary>
    internal sealed class CityAmbienceMeshes
    {
        private readonly List<Vector3> vertices=new List<Vector3>();
        private readonly List<int> indices=new List<int>();
        private readonly List<Color> colors=new List<Color>();
        private readonly List<Vector2> gait=new List<Vector2>();
        private void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color,float leg=0)
        {
            int start=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            for(int i=0;i<4;i++){colors.Add(color);gait.Add(new Vector2(leg,Mathf.Clamp01((.8f-vertices[start+i].y)/.65f)));}
            indices.Add(start);indices.Add(start+1);indices.Add(start+2);indices.Add(start);indices.Add(start+2);indices.Add(start+3);
        }
        private void Box(Vector3 center,Vector3 size,Color color,float leg=0)
        {
            var lo=center-size*.5f;var hi=center+size*.5f;
            Quad(new Vector3(lo.x,lo.y,lo.z),new Vector3(lo.x,hi.y,lo.z),new Vector3(hi.x,hi.y,lo.z),new Vector3(hi.x,lo.y,lo.z),color,leg);
            Quad(new Vector3(hi.x,lo.y,hi.z),new Vector3(hi.x,hi.y,hi.z),new Vector3(lo.x,hi.y,hi.z),new Vector3(lo.x,lo.y,hi.z),color,leg);
            Quad(new Vector3(lo.x,lo.y,hi.z),new Vector3(lo.x,hi.y,hi.z),new Vector3(lo.x,hi.y,lo.z),new Vector3(lo.x,lo.y,lo.z),color,leg);
            Quad(new Vector3(hi.x,lo.y,lo.z),new Vector3(hi.x,hi.y,lo.z),new Vector3(hi.x,hi.y,hi.z),new Vector3(hi.x,lo.y,hi.z),color,leg);
            Quad(new Vector3(lo.x,hi.y,lo.z),new Vector3(lo.x,hi.y,hi.z),new Vector3(hi.x,hi.y,hi.z),new Vector3(hi.x,hi.y,lo.z),color,leg);
            Quad(new Vector3(lo.x,lo.y,hi.z),new Vector3(lo.x,lo.y,lo.z),new Vector3(hi.x,lo.y,lo.z),new Vector3(hi.x,lo.y,hi.z),color,leg);
        }
        private Mesh Finish(string name)
        {
            var result=new Mesh{name=name,indexFormat=IndexFormat.UInt32};result.SetVertices(vertices);result.SetColors(colors);result.SetUVs(0,gait);result.SetTriangles(indices,0);result.RecalculateBounds();
            var bounds=result.bounds;bounds.Expand(.4f);result.bounds=bounds;result.UploadMeshData(true);return result;
        }
        private static Color Fixed(Color color)=>new Color(color.r,color.g,color.b,0);
        public static Mesh Person()
        {
            var b=new CityAmbienceMeshes();var coat=Color.white;var skin=Fixed(new Color(.65f,.45f,.3f));var dark=Fixed(new Color(.065f,.075f,.085f));
            b.Box(new Vector3(0,1.04f,0),new Vector3(.43f,.65f,.26f),coat);
            b.Box(new Vector3(0,1.53f,0),new Vector3(.25f,.28f,.25f),skin);
            b.Box(new Vector3(0,1.69f,0),new Vector3(.35f,.07f,.32f),dark);
            b.Box(new Vector3(0,1.78f,0),new Vector3(.25f,.16f,.24f),dark);
            for(int side=-1;side<=1;side+=2){
                b.Box(new Vector3(side*.12f,.4f,0),new Vector3(.15f,.7f,.18f),dark,side);
                b.Box(new Vector3(side*.12f,.08f,.055f),new Vector3(.17f,.12f,.29f),dark,side);
                b.Box(new Vector3(side*.285f,1.02f,0),new Vector3(.12f,.57f,.16f),coat);
            }
            return b.Finish("Shared decorative city pedestrian");
        }
        public static Mesh Tram(CityAmbienceDefinition settings)
        {
            var b=new CityAmbienceMeshes();var size=settings.tramSize;float w=Mathf.Max(1,size.x),h=Mathf.Max(2,size.y),l=Mathf.Max(3,size.z);
            var body=Fixed(settings.tramBody);var trim=Fixed(settings.tramTrim);var glass=Fixed(settings.tramWindows);var roof=Fixed(new Color(.12f,.16f,.17f));
            b.Box(Vector3.up*(h*.51f),new Vector3(w,h*.78f,l),body);
            b.Box(Vector3.up*(h*.66f),new Vector3(w+.025f,h*.34f,l-.3f),glass);
            b.Box(Vector3.up*(h*.92f),new Vector3(w+.22f,.24f,l+.25f),roof);
            b.Box(Vector3.up*(h*.41f),new Vector3(w+.08f,.12f,l+.08f),trim);
            b.Box(Vector3.up*.27f,new Vector3(w+.1f,.2f,l+.1f),roof);
            for(float z=-l*.4f;z<=l*.41f;z+=l*.2f)b.Box(new Vector3(0,h*.66f,z),new Vector3(w+.06f,h*.36f,.09f),trim);
            for(int side=-1;side<=1;side+=2)for(int axle=-1;axle<=1;axle+=2)
                b.Box(new Vector3(side*w*.45f,.2f,axle*l*.3f),new Vector3(.25f,.4f,.55f),roof);
            b.Box(Vector3.up*(h+ .24f),new Vector3(.12f,.6f,.12f),trim);
            b.Box(Vector3.up*(h+.51f),new Vector3(w*.8f,.08f,.08f),trim);
            return b.Finish("Decorative city loop tram");
        }
        public static Mesh Rails(UrbanCityLoop loop,CityAmbienceDefinition settings)
        {
            var b=new CityAmbienceMeshes();int count=Mathf.CeilToInt(loop.Length/Mathf.Max(.5f,settings.railSegmentLength));var color=Fixed(new Color(.14f,.17f,.18f));
            for(int i=0;i<count;i++){
                var a=loop.Evaluate(i*loop.Length/count,out var af);var c=loop.Evaluate((i+1)*loop.Length/count,out var cf);
                a.y-=.03f;c.y-=.03f;
                var ar=Vector3.Cross(Vector3.up,af);var cr=Vector3.Cross(Vector3.up,cf);
                for(int side=-1;side<=1;side+=2){float offset=side*Mathf.Max(.5f,settings.trackGauge)*.5f;
                    b.Quad(a+ar*(offset-.045f),c+cr*(offset-.045f),c+cr*(offset+.045f),a+ar*(offset+.045f),color);}
            }
            return b.Finish("Embedded rails on second city boulevard");
        }
    }
}
