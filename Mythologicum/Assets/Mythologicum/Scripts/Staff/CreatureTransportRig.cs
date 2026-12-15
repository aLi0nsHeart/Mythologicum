using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    /// <summary>A shared, creature-sized transport cart. Ownership and movement stay with CreatureWorld.</summary>
    public sealed class CreatureTransportRig:MonoBehaviour
    {
        private CreatureAgent cargo,driver;
        private CreatureTransportDefinition settings;
        private Transform container,waterVolume;
        private readonly List<Transform> panels=new List<Transform>(),wheels=new List<Transform>();
        private readonly List<Mesh> ownedMeshes=new List<Mesh>();
        private Material waterMaterial;
        private Bounds bodyBounds;
        private float wheelAngle,workClock;
        private Vector3 previousPosition;
        private bool positioned,previousResting,disposed;
        public bool IsTank {get;private set;}
        public Vector3 InteriorSize {get;private set;}
        public float AssemblyProgress {get;private set;}
        public float UnpackProgress {get;private set;}
        public bool Unpacking {get;private set;}
        public Transform Container=>container;
        public Vector2Int SourceCell {get;internal set;}
        public float SpeedMultiplier=>settings.travelSpeedMultiplier;
        public float AvoidanceRadius {
            get {
                float across=InteriorSize.x*.5f+.18f,along=InteriorSize.z*.5f+settings.driverGap+.55f;
                return Mathf.Lerp(CrowdAvoidance.PersonRadius(driver),Mathf.Sqrt(across*across+along*along),AssemblyProgress*(1-UnpackProgress));
            }
        }
        public void Initialize(CreatureAgent cargo,CreatureAgent driver,Material material)
        {
            this.cargo=cargo;this.driver=driver;settings=CreatureTransportDefinition.Current;
            SourceCell=cargo.Cell;IsTank=cargo.Definition.Aquatic.canSwim;bodyBounds=MeasureBody(cargo);
            InteriorSize=Vector3.Max(settings.minimumInterior,bodyBounds.size+Vector3.one*(settings.bodyPadding*2));
            previousResting=driver.ExternalResting;driver.DrivingTransport=this;
            container=new GameObject(IsTank?"Portable transport tank":"Creature transport cage").transform;container.SetParent(transform,false);
            Build(material);PoseCargo();
        }
        private static Bounds MeasureBody(CreatureAgent actor)
        {
            bool found=false;Bounds result=default;
            foreach(var renderer in actor.Body.GetComponentsInChildren<Renderer>(true))
            {
                if(!renderer.enabled||!renderer.gameObject.activeInHierarchy||renderer is ParticleSystemRenderer||renderer is TrailRenderer||renderer is LineRenderer)continue;
                var bounds=renderer.bounds;
                for(int i=0;i<8;i++)
                {
                    var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    var point=actor.transform.InverseTransformPoint(corner);
                    if(!found){result=new Bounds(point,Vector3.zero);found=true;}else result.Encapsulate(point);
                }
            }
            return found?result:new Bounds(Vector3.zero,actor.Definition.bodyScale*2);
        }
        public bool AdvanceAssembly(float dt)
        {AssemblyProgress=Mathf.Clamp01(AssemblyProgress+dt/Mathf.Max(.1f,settings.assemblySeconds));workClock+=dt;PoseCargo();return AssemblyProgress>=1;}
        public bool AdvanceUnpacking(float dt)
        {Unpacking=true;UnpackProgress=Mathf.Clamp01(UnpackProgress+dt/Mathf.Max(.1f,settings.unpackSeconds));workClock+=dt;PoseCargo();return UnpackProgress>=1;}
        public void RestoreProgress(float assembly,float unpack,bool unpacking)
        {AssemblyProgress=Mathf.Clamp01(assembly);UnpackProgress=Mathf.Clamp01(unpack);Unpacking=unpacking;PoseCargo();}
        public void PoseCargo()
        {
            if(disposed||driver==null||cargo==null||container==null)return;
            var rotation=driver.transform.rotation;
            float ground=driver.transform.position.y-driver.Definition.bodyScale.y;
            float floor=settings.wheelRadius*2+settings.deckThickness;
            float lift=Mathf.SmoothStep(0,1,AssemblyProgress)*(1-Mathf.SmoothStep(0,1,UnpackProgress));
            float rootHeight=Mathf.Lerp(cargo.Definition.bodyScale.y,floor+settings.bodyPadding-bodyBounds.min.y,lift);
            var horizontalCenter=rotation*new Vector3(bodyBounds.center.x,0,bodyBounds.center.z);
            cargo.transform.SetPositionAndRotation(new Vector3(driver.transform.position.x,ground+rootHeight,driver.transform.position.z)-horizontalCenter,rotation);
            container.position=new Vector3(driver.transform.position.x,ground,driver.transform.position.z);container.rotation=rotation;
            float built=Mathf.SmoothStep(0,1,AssemblyProgress)*(1-Mathf.SmoothStep(0,1,UnpackProgress));
            foreach(var panel in panels)panel.localScale=new Vector3(1,Mathf.Max(.015f,built),1);
            if(waterVolume!=null)waterVolume.localScale=new Vector3(1,Mathf.Max(.001f,built),1);
            if(positioned)wheelAngle+=Vector3.Distance(driver.transform.position,previousPosition)/Mathf.Max(.05f,settings.wheelRadius)*Mathf.Rad2Deg;
            previousPosition=driver.transform.position;positioned=true;
            foreach(var wheel in wheels)wheel.localRotation=Quaternion.Euler(wheelAngle,0,90);
            driver.ExternalResting=AssemblyProgress>=1&&!Unpacking;
        }
        internal void PoseDriver()
        {
            if(disposed||driver?.Body==null)return;
            driver.Body.localPosition+=new Vector3(0,AssemblyProgress>=1&&!Unpacking ? .25f : 0,-InteriorSize.z*.5f-settings.driverGap);
            if(AssemblyProgress<1||Unpacking)
                driver.Body.localRotation*=Quaternion.Euler(22+Mathf.Sin(workClock*12)*9,0,Mathf.Sin(workClock*6)*4);
        }
        private void Build(Material solid)
        {
            float w=InteriorSize.x,h=InteriorSize.y,d=InteriorSize.z,floor=settings.wheelRadius*2+settings.deckThickness;
            Transform Group(string name,Vector3 at)
            {var group=new GameObject(name).transform;group.SetParent(container,false);group.localPosition=at;return group;}
            void Box(Transform owner,string name,Vector3 at,Vector3 size,Color color,Material material=null)
                =>AquariumAttractionVisuals.Part(owner,name,at,size,material!=null?material:solid,color);
            var baseGroup=Group("Cart chassis",Vector3.zero);
            Box(baseGroup,"Deck",new Vector3(0,floor-settings.deckThickness*.5f,0),new Vector3(w+.16f,settings.deckThickness,d+.16f),settings.deck);
            Box(baseGroup,"Driver platform",new Vector3(0,floor*.7f,-d*.5f-settings.driverGap),new Vector3(1.1f,.14f,settings.driverGap*2),settings.deck);
            Combine(baseGroup,solid,settings.deck);
            var engine=Group("Motor and controls",Vector3.zero);
            Box(engine,"Motor",new Vector3(0,floor*.5f,-d*.5f-settings.driverGap),new Vector3(.65f,.4f,.7f),settings.frame);
            Box(engine,"Control column",new Vector3(0,floor+.55f,-d*.5f-.25f),new Vector3(.08f,.9f,.08f),settings.frame);
            Box(engine,"Handlebar",new Vector3(0,floor+1,-d*.5f-.25f),new Vector3(.65f,.08f,.08f),settings.frame);
            Combine(engine,solid,settings.frame);
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
            {
                var wheel=AquariumAttractionVisuals.Part(container,"Cart wheel",new Vector3(x*(w*.5f+.1f),settings.wheelRadius,z*d*.35f),
                    new Vector3(settings.wheelRadius*2,.12f,settings.wheelRadius*2),solid,new Color(.08f,.09f,.1f),PrimitiveType.Cylinder);
                wheel.localRotation=Quaternion.Euler(0,0,90);wheels.Add(wheel);
            }
            for(int side=0;side<4;side++)
            {
                bool across=side<2;float length=across?w:d;
                var panel=Group("Rising transport wall "+side,new Vector3(across?0:(side==2?-w:w)*.5f,floor,across?(side==0?-d:d)*.5f:0));
                panel.localRotation=Quaternion.Euler(0,across?0:90,0);panels.Add(panel);
                for(int end=-1;end<=1;end+=2)Box(panel,"Corner post",new Vector3(end*length*.5f,h*.5f,0),new Vector3(.08f,h,.08f),settings.frame);
                Box(panel,"Top rail",new Vector3(0,h,0),new Vector3(length,.08f,.08f),settings.frame);
                if(!IsTank)
                {
                    int count=Mathf.Clamp(Mathf.CeilToInt(length/Mathf.Max(.15f,settings.barSpacing)),2,32);
                    for(int i=1;i<count;i++)Box(panel,"Cage bar",new Vector3(-length*.5f+length*i/count,h*.5f,0),new Vector3(.045f,h,.045f),settings.frame);
                }
                Combine(panel,solid,settings.frame);
                if(IsTank)Box(panel,"Tank glazing",new Vector3(0,h*.5f,0),new Vector3(length,h,.035f),settings.glass,AttractionVisuals.ViewingGlassMaterial());
            }
            var roof=Group("Sliding transport roof",new Vector3(0,floor,0));panels.Add(roof);
            Box(roof,"Roof front",new Vector3(0,h,-d*.5f),new Vector3(w,.08f,.08f),settings.trim);
            Box(roof,"Roof back",new Vector3(0,h,d*.5f),new Vector3(w,.08f,.08f),settings.trim);
            int roofBars=Mathf.Clamp(Mathf.CeilToInt(w/Mathf.Max(.15f,settings.barSpacing)),2,24);
            for(int i=0;i<=roofBars;i++)Box(roof,"Roof bar",new Vector3(-w*.5f+w*i/roofBars,h,0),new Vector3(.045f,.06f,d),settings.trim);
            Combine(roof,solid,settings.trim);
            if(IsTank)
            {
                waterMaterial=AquariumMaterials.Water("Portable tank water",null,Color.white);
                waterVolume=Group("Portable tank water",new Vector3(0,floor,0));float height=h*settings.waterFill;
                Box(waterVolume,"Water",new Vector3(0,height*.5f,0),new Vector3(w-.06f,height,d-.06f),settings.water,waterMaterial);
            }
        }
        private void Combine(Transform group,Material material,Color color)
        {
            var parts=group.GetComponentsInChildren<MeshFilter>();var combine=new CombineInstance[parts.Length];
            for(int i=0;i<parts.Length;i++)
            {
                combine[i]=new CombineInstance{mesh=parts[i].sharedMesh,transform=group.worldToLocalMatrix*parts[i].transform.localToWorldMatrix};
                parts[i].GetComponent<Renderer>().enabled=false;Destroy(parts[i].gameObject);
            }
            var mesh=new Mesh{name="Combined transport geometry"};mesh.CombineMeshes(combine);ownedMeshes.Add(mesh);
            group.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=group.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",color);block.SetColor("_Color",color);renderer.SetPropertyBlock(block);
        }
        public void Release()=>Cleanup(true);
        private void Cleanup(bool removeComponent)
        {
            if(disposed)return;disposed=true;
            if(driver!=null&&driver.DrivingTransport==this){driver.DrivingTransport=null;driver.ExternalResting=previousResting;}
            if(container!=null){container.gameObject.SetActive(false);Destroy(container.gameObject);}
            foreach(var mesh in ownedMeshes)if(mesh!=null)Destroy(mesh);ownedMeshes.Clear();if(waterMaterial!=null)Destroy(waterMaterial);
            if(removeComponent)Destroy(this);
        }
        private void OnDestroy(){Cleanup(false);}
    }
}
