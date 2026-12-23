using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Profiling;
namespace Mythologicum
{
    /// <summary>Camera-local scenery. Fixed sidewalk segments and an analytical tram loop;
    /// never creates visitors, actors, colliders, navigation queries or animators.</summary>
    public sealed class UrbanCityAmbience:IDisposable
    {
        private static readonly ProfilerMarker Profile=new ProfilerMarker("Mythologicum.CityAmbience");
        private readonly SquareBuildGrid grid;
        private readonly UrbanParkDefinition city;
        private readonly CityAmbienceDefinition settings;
        private readonly PeopleDefinition catalog;
        private readonly string[] qualityNames=QualitySettings.names;
        private readonly float ground;
        private readonly Plane[] planes=new Plane[6];
        private readonly Bounds[] railViews=new Bounds[4];
        private readonly Matrix4x4[] people=new Matrix4x4[128],single=new Matrix4x4[1];
        private readonly Vector4[] walkPhases=new Vector4[128];
        private readonly int[] appearances=new int[128];
        private readonly List<Walk> walks=new List<Walk>();
        private readonly int[] nearest=new int[24];
        private readonly float[] distances=new float[24];
        private Mesh tramMesh,rails;
        private CityPedestrianModels crowd;
        private Material material;
        private UrbanCityLoop loop;
        private float clock,nextVisibility,nextMovement;
        private bool disposed;
        private bool railsVisible;
        public int VisiblePedestrians {get;private set;}
        public bool TramVisible {get;private set;}
        public int DrawCalls {get;private set;}
        public bool Initialized=>material!=null;
        public float VisualTime=>clock;
        public UrbanCityLoop TramLoop=>loop;
        public CityPedestrianModels PedestrianModels=>crowd;
        public int MaximumDrawCalls=>(crowd?.MaximumDrawCalls??0)+2;
        private readonly struct Walk
        {
            public readonly Vector3 a,b;
            public readonly float length;
            public readonly Bounds bounds;
            public Walk(Vector3 a,Vector3 b){this.a=a;this.b=b;length=Vector3.Distance(a,b);bounds=new Bounds((a+b)*.5f+Vector3.up, new Vector3(Mathf.Abs(b.x-a.x)+2,3,Mathf.Abs(b.z-a.z)+2));}
        }
        public UrbanCityAmbience(SquareBuildGrid grid,UrbanParkDefinition city,float ground,PeopleDefinition people=null)
        {this.grid=grid;this.city=city;this.ground=ground;settings=CityAmbienceDefinition.Current;catalog=people??Resources.Load<VisitorDefinition>("Visitors/DefaultVisitors")?.people??Resources.Load<PeopleDefinition>("People/People");}
        public IEnumerator PrepareModels()
        {
            if(!Allowed||disposed)yield break;
            if(crowd==null)crowd=new CityPedestrianModels(catalog,settings.pedestrianModelVariants);
            var preparation=crowd.Prepare();while(preparation.MoveNext())yield return preparation.Current;
        }
        private bool Allowed {
            get {
                if(!settings.enabled||!SystemInfo.supportsInstancing)return false;
                int quality=QualitySettings.GetQualityLevel();
                if(quality<0||quality>=qualityNames.Length)return false;
                if(settings.disabledQualityLevels!=null)foreach(var name in settings.disabledQualityLevels)
                    if(string.Equals(name,qualityNames[quality],StringComparison.OrdinalIgnoreCase))return false;
                return true;
            }
        }
        private static float Hash(int value){uint x=unchecked((uint)value);x^=x>>16;x*=0x7feb352d;x^=x>>15;x*=0x846ca68b;x^=x>>16;return (x&0xffffff)/16777216f;}
        private void Initialize()
        {
            var template=Resources.Load<Material>("Terrain/CitySceneryMaterial");
            var shader=template!=null?template.shader:Resources.Load<Shader>("Terrain/CityAmbience");if(shader==null||!shader.isSupported)return;
            material=template!=null?new Material(template):new Material(shader);
            material.name="Instanced decorative city activity";material.enableInstancing=true;
            if(crowd==null)crowd=new CityPedestrianModels(catalog,settings.pedestrianModelVariants);
            crowd.PrepareImmediately();tramMesh=CityAmbienceMeshes.Tram(settings);
            loop=new UrbanCityLoop(grid,city,settings.tramRing,settings.tramTurnRadius,ground+.01f);
            rails=CityAmbienceMeshes.Rails(loop,settings);
            var streets=new UrbanCityStreets(grid,city);
            float railDepth=streets.Boulevard(loop.Ring),padding=Mathf.Max(1,settings.tramTurnRadius)*2;
            for(int side=0;side<4;side++) {
                var a=streets.StreetPoint(side,-railDepth,railDepth);var b=streets.StreetPoint(side,streets.SideLength(side)+railDepth,railDepth);
                var center=(a+b)*.5f;center.y=ground;
                railViews[side]=new Bounds(center,new Vector3(Mathf.Abs(b.x-a.x)+padding,.4f,Mathf.Abs(b.z-a.z)+padding));
            }
            for(int row=0;row<Mathf.Min(streets.Rows,Mathf.Clamp(settings.pedestrianRows,1,6));row++)for(int side=0;side<4;side++) {
                float front=streets.RowFront(row);
                foreach(var span in streets.Frontages(side,-front,streets.SideLength(side)+front,0,row)) {
                    if(span.Width<3)continue;
                    var a=streets.StreetPoint(side,span.Start+.6f,front-city.pavementWidth*.5f);
                    var b=streets.StreetPoint(side,span.End-.6f,front-city.pavementWidth*.5f);a.y=b.y=ground+.12f;
                    walks.Add(new Walk(a,b));
                }
            }
            for(int i=0;i<nearest.Length;i++)nearest[i]=-1;
        }
        public void Tick(Camera camera,float deltaTime)
        {using(Profile.Auto())TickVisible(camera,deltaTime);}
        private void TickVisible(Camera camera,float deltaTime)
        {
            DrawCalls=0;
            if(disposed||!Allowed||camera==null||!camera.isActiveAndEnabled){VisiblePedestrians=0;TramVisible=false;return;}
            if(material==null)Initialize();if(material==null)return;
            clock+=Mathf.Max(0,deltaTime);material.SetFloat("_CityClock",clock);
            if(Time.unscaledTime>=nextVisibility) {
                nextVisibility=Time.unscaledTime+Mathf.Max(.05f,settings.visibilityRefreshSeconds);
                GeometryUtility.CalculateFrustumPlanes(camera,planes);ChooseSidewalks(camera);nextMovement=0;
            }
            if(Time.unscaledTime>=nextMovement) {
                nextMovement=Time.unscaledTime+1f/Mathf.Clamp(settings.movementUpdatesPerSecond,5,60);
                MovePeople(camera);
            }
            if(VisiblePedestrians>0)DrawCalls+=crowd.Draw(camera,clock);
            TramVisible=false;
            if(settings.tramEnabled) {
                var position=loop.Evaluate(clock*Mathf.Max(.1f,settings.tramSpeed),out var direction);
                var bounds=new Bounds(position+Vector3.up*settings.tramSize.y*.5f,Vector3.one*settings.tramSize.magnitude);
                TramVisible=InView(camera,bounds);
                if(TramVisible){single[0]=Matrix4x4.TRS(position,Quaternion.LookRotation(direction),Vector3.one);Draw(tramMesh,single,1,camera,null);DrawCalls++;}
                // One static mesh for both embedded rails. The renderer culls it per camera.
                if(railsVisible){Graphics.DrawMesh(rails,Matrix4x4.identity,material,0,camera,0,null,ShadowCastingMode.Off,false,null,LightProbeUsage.Off);DrawCalls++;}
            }
        }
        private void Draw(Mesh mesh,Matrix4x4[] matrices,int count,Camera camera,MaterialPropertyBlock block)
        {Graphics.DrawMeshInstanced(mesh,0,material,matrices,count,block,ShadowCastingMode.Off,false,0,camera,LightProbeUsage.Off);}
        private bool InView(Camera camera,Bounds bounds)
        {var offset=bounds.ClosestPoint(camera.transform.position)-camera.transform.position;return offset.sqrMagnitude<=Mathf.Pow(Mathf.Max(10,settings.visibleDistance),2)&&GeometryUtility.TestPlanesAABB(planes,bounds);}
        private void ChooseSidewalks(Camera camera)
        {
            railsVisible=false;
            for(int side=0;side<railViews.Length;side++)if(InView(camera,railViews[side])){railsVisible=true;break;}
            for(int i=0;i<nearest.Length;i++){nearest[i]=-1;distances[i]=float.MaxValue;}
            for(int index=0;index<walks.Count;index++) {
                var walk=walks[index];if(!InView(camera,walk.bounds))continue;
                float distance=(walk.bounds.ClosestPoint(camera.transform.position)-camera.transform.position).sqrMagnitude;
                for(int slot=0;slot<nearest.Length;slot++)if(distance<distances[slot]) {
                    for(int j=nearest.Length-1;j>slot;j--){nearest[j]=nearest[j-1];distances[j]=distances[j-1];}
                    nearest[slot]=index;distances[slot]=distance;break;
                }
            }
        }
        private void MovePeople(Camera camera)
        {
            VisiblePedestrians=0;int limit=crowd.Count>0?Mathf.Clamp(settings.maximumPedestrians,0,people.Length):0;
            for(int slot=0;slot<nearest.Length&&VisiblePedestrians<limit;slot++) {
                int index=nearest[slot];if(index<0)break;var walk=walks[index];
                int count=Mathf.Max(1,Mathf.FloorToInt(walk.length/Mathf.Max(2,settings.metresPerPedestrian)));
                for(int person=0;person<count&&VisiblePedestrians<limit;person++) {
                    int seed=unchecked(city.citySeed+index*7919+person*97);float phase=Hash(seed)*walk.length*2;
                    float travel=Mathf.Repeat(clock*Mathf.Max(.1f,settings.walkingSpeed)*( .85f+Hash(seed+1)*.3f)+phase,walk.length*2);
                    bool returning=travel>walk.length;float t=(returning?2*walk.length-travel:travel)/walk.length;
                    var forward=(walk.b-walk.a).normalized*(returning?-1:1);
                    var position=Vector3.Lerp(walk.a,walk.b,t)+Vector3.Cross(Vector3.up,forward)*(.3f+Hash(seed+3)*.35f);
                    if(!InView(camera,new Bounds(position+Vector3.up, new Vector3(.8f,2,.8f))))continue;
                    float size=.88f+Hash(seed+2)*.24f;int n=VisiblePedestrians++;
                    people[n]=Matrix4x4.TRS(position,Quaternion.LookRotation(forward),Vector3.one*size);
                    appearances[n]=Mathf.Min(crowd.Count-1,(int)(Hash(seed+4)*crowd.Count));
                    walkPhases[n]=new Vector4(Hash(seed+5),Mathf.Max(.1f,settings.walkingSpeed)*(.85f+Hash(seed+1)*.3f)/Mathf.Max(.1f,settings.metresPerWalkCycle),0,0);
                }
            }
            crowd.SetPeople(people,walkPhases,appearances,VisiblePedestrians);
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            crowd?.Dispose();if(tramMesh!=null)UnityEngine.Object.Destroy(tramMesh);
            if(rails!=null)UnityEngine.Object.Destroy(rails);if(material!=null)UnityEngine.Object.Destroy(material);
            VisiblePedestrians=0;TramVisible=false;DrawCalls=0;
        }
    }
}
