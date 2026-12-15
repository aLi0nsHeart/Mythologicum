using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace Mythologicum
{
    public sealed partial class ExpeditionRailwayWorld
    {
        private sealed class TrackMesh
        {
            internal readonly List<Vector3> Vertices=new List<Vector3>();
            internal readonly List<int> Steel=new List<int>(),Wood=new List<int>();
            internal void Box(Vector3 center,Vector3 size,Quaternion rotation,bool steel)
            {
                var half=size*.5f;
                var corners=new[]{new Vector3(-half.x,-half.y,-half.z),new Vector3(half.x,-half.y,-half.z),new Vector3(half.x,half.y,-half.z),new Vector3(-half.x,half.y,-half.z),
                    new Vector3(-half.x,-half.y,half.z),new Vector3(half.x,-half.y,half.z),new Vector3(half.x,half.y,half.z),new Vector3(-half.x,half.y,half.z)};
                int[] faces={0,3,2,1,5,6,7,4,4,7,3,0,1,2,6,5,3,7,6,2,4,0,1,5};var indices=steel?Steel:Wood;
                for(int face=0;face<6;face++) {
                    int first=Vertices.Count;for(int n=0;n<4;n++)Vertices.Add(center+rotation*corners[faces[face*4+n]]);
                    indices.Add(first);indices.Add(first+1);indices.Add(first+2);indices.Add(first);indices.Add(first+2);indices.Add(first+3);
                }
            }
        }
        private Station CreateStation(ParkBuildingRecord record)
        {
            var station=new Station{Route=new ExpeditionRailRoute(grid,record.Footprint,settings)};
            station.Root=new GameObject("Twin city tracks "+record.RuntimeId,typeof(MeshFilter),typeof(MeshRenderer));station.Root.transform.SetParent(root.transform,false);
            var route=station.Route;int count=route.Points.Length-1;
            station.RailCounts=new int[count+1];station.SleeperCounts=new int[count+1];var data=new TrackMesh();
            var nextSleeper=new float[2];
            for(int i=1;i<=count;i++) {
                for(int lane=0;lane<2;lane++) {
                    Vector3 from=route.Point(i-1,lane),to=route.Point(i,lane),forward=(to-from).normalized;
                    var right=Vector3.Cross(Vector3.up,forward);var rotation=Quaternion.LookRotation(forward);
                    for(int rail=0;rail<2;rail++)data.Box((from+to)*.5f+right*((rail==0?-1:1)*Mathf.Max(.5f,settings.trackGauge)*.5f)+Vector3.up*.11f,
                        new Vector3(.075f,.13f,Vector3.Distance(from,to)+.025f),rotation,true);
                }
                for(int lane=0;lane<2;lane++)
                    while(nextSleeper[lane]<=route.Distance(i,lane)) {
                        var point=route.Position(nextSleeper[lane]/route.LengthFor(lane),lane,out var forward);
                        data.Box(point,new Vector3(Mathf.Max(.5f,settings.trackGauge)+.7f,.12f,.22f),Quaternion.LookRotation(forward),false);
                        nextSleeper[lane]+=Mathf.Max(.5f,settings.sleeperSpacing);
                    }
                station.RailCounts[i]=data.Steel.Count;station.SleeperCounts[i]=data.Wood.Count;
            }
            var mesh=station.Mesh=new Mesh{name="Progressively built twin railway",indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(data.Vertices);mesh.subMeshCount=2;mesh.SetTriangles(data.Steel,0);mesh.SetTriangles(data.Wood,1);mesh.RecalculateNormals();mesh.RecalculateBounds();
            station.SleeperStart=(int)mesh.GetIndexStart(1);
            station.Root.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=station.Root.GetComponent<MeshRenderer>();renderer.sharedMaterials=new[]{rails,sleepers};renderer.shadowCastingMode=ShadowCastingMode.Off;
            return station;
        }
        private void Reveal(Station station)
        {
            // Both lines have uniformly spaced samples along their own lengths.
            int count=System.Array.BinarySearch(station.Route.Distances,station.Built*station.Route.Length);
            if(count<0)count=~count;
            count=Mathf.Clamp(count,0,station.RailCounts.Length-1);
            if(count==station.Revealed)return;station.Revealed=count;
            station.Mesh.SetSubMesh(0,new SubMeshDescriptor(0,station.RailCounts[count]){firstVertex=0,vertexCount=station.Mesh.vertexCount,bounds=station.Mesh.bounds},MeshUpdateFlags.DontRecalculateBounds);
            station.Mesh.SetSubMesh(1,new SubMeshDescriptor(station.SleeperStart,station.SleeperCounts[count]){firstVertex=0,vertexCount=station.Mesh.vertexCount,bounds=station.Mesh.bounds},MeshUpdateFlags.DontRecalculateBounds);
        }
        private GameObject CreateTram()
        {
            GameObject tram;
            if(settings.tramPrefab!=null)tram=Object.Instantiate(settings.tramPrefab,root.transform);
            else {
                tram=new GameObject("Temporary expedition tram");tram.transform.SetParent(root.transform,false);
                var size=settings.placeholderSize;
                void Box(string name,Vector3 position,Vector3 dimensions,Material material) {
                    var part=GameObject.CreatePrimitive(PrimitiveType.Cube);part.name=name;part.transform.SetParent(tram.transform,false);part.transform.localPosition=position;part.transform.localScale=dimensions;
                    var collider=part.GetComponent<Collider>();collider.enabled=false;Object.Destroy(collider);part.GetComponent<Renderer>().sharedMaterial=material;
                }
                Box("Carriage",Vector3.up*(size.y*.48f),new Vector3(size.x,size.y*.7f,size.z*.84f),body);
                Box("Cream window band",Vector3.up*(size.y*.66f),new Vector3(size.x+.03f,size.y*.34f,size.z*.85f),trim);
                Box("Roof",Vector3.up*(size.y*.91f),new Vector3(size.x+.25f,.2f,size.z*.97f),body);
                Box("Undercarriage",Vector3.up*.34f,new Vector3(size.x*.85f,.45f,size.z*.92f),rails);
                for(int side=0;side<2;side++)for(int window=0;window<5;window++)
                    Box("Window",new Vector3((side==0?-1:1)*(size.x*.5f+.025f),size.y*.67f,(window-2)*size.z*.15f),new Vector3(.045f,size.y*.25f,size.z*.115f),windows);
                for(int end=0;end<2;end++)Box("Driver window",new Vector3(0,size.y*.68f,(end==0?-1:1)*size.z*.43f),new Vector3(size.x*.7f,size.y*.25f,.06f),windows);
            }
            tram.name="Expedition tram";tram.transform.localScale=Vector3.Scale(tram.transform.localScale,settings.tramScale);
            foreach(var collider in tram.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            foreach(var animator in tram.GetComponentsInChildren<Animator>(true))animator.applyRootMotion=false;
            foreach(var rigidbody in tram.GetComponentsInChildren<Rigidbody>(true)){rigidbody.isKinematic=true;rigidbody.detectCollisions=false;}
            foreach(var agent in tram.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true))agent.enabled=false;
            foreach(var renderer in tram.GetComponentsInChildren<Renderer>(true))renderer.shadowCastingMode=ShadowCastingMode.Off;
            tram.SetActive(false);return tram;
        }
        private void CreateSmoke()
        {
            var go=new GameObject("Railway smoke puffs");go.transform.SetParent(root.transform,false);smoke=go.AddComponent<ParticleSystem>();smoke.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=smoke.main;main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startLifetime=Mathf.Max(.1f,settings.smokeLifetime);main.startSize=Mathf.Max(.1f,settings.smokeSize);main.startSpeed=.6f;main.maxParticles=512;
            var emission=smoke.emission;emission.enabled=false;var shape=smoke.shape;shape.enabled=false;
            var growth=smoke.sizeOverLifetime;growth.enabled=true;growth.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.35f,1,2));
            var fade=smoke.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.8f,.15f),new GradientAlphaKey(0,1)});fade.color=gradient;
            var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=smokeMaterial;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;smoke.Play();
        }
        private void Puff(Vector3 position,int count)
        {
            for(int i=0;i<count;i++) {
                // Decorative variation must not advance Unity.Random and change simulation decisions.
                float phase=(i*2.399963f+position.x*.17f+position.z*.11f);
                smoke.Emit(new ParticleSystem.EmitParams{position=position+new Vector3(Mathf.Cos(phase),.15f,Mathf.Sin(phase))*.55f,
                    velocity=new Vector3(Mathf.Cos(phase)*.3f,.6f,Mathf.Sin(phase)*.3f),startColor=settings.smokeColor},1);
            }
        }
    }
}
