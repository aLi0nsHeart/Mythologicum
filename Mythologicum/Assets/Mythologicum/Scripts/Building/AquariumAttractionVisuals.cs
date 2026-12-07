using UnityEngine;

namespace Mythologicum
{
    public static class AquariumAttractionVisuals
    {
        internal static Transform Part(Transform parent,string name,Vector3 position,Vector3 size,Material material,Color color,PrimitiveType shape=PrimitiveType.Cube)
        {
            var part=GameObject.CreatePrimitive(shape);part.name=name;part.transform.SetParent(parent,false);part.transform.localPosition=position;part.transform.localScale=size;
            part.GetComponent<Collider>().enabled=false;var renderer=part.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
            var tint=new MaterialPropertyBlock();tint.SetColor("_BaseColor",color);tint.SetColor("_Color",color);renderer.SetPropertyBlock(tint);return part.transform;
        }
        internal static Transform Anchor(Transform parent,string name,Vector3 position)
        {var result=new GameObject(name).transform;result.SetParent(parent,false);result.localPosition=position;return result;}
        public static GameObject Create(Transform parent,BuildingDefinition definition,SquareBuildGrid grid,BuildingFootprint footprint,Material material)
        {
            var settings=AquariumAttractionDefinition.Current;float width=definition.width*grid.CellSize-.16f,depth=definition.depth*grid.CellSize-.16f;
            float bed=grid.CellCenter(footprint.RearAccessCell).y-grid.Habitat.WaterLevel(footprint.RearAccessCell)+.12f;
            var root=new GameObject("Aquarium attraction visual");root.transform.SetParent(parent,false);
            var frame=settings.frameColor;var glass=new Color(.25f,.7f,.8f,settings.glassOpacity);
            void Box(Transform owner,string name,Vector3 p,Vector3 s,bool transparent=false)=>Part(owner,name,p,s,transparent?AttractionVisuals.ViewingGlassMaterial():material,transparent?glass:frame);
            bool gallery=definition.kind==BuildingKind.UnderwaterGallery, bell=definition.kind==BuildingKind.DivingBell;
            var entrance=new Vector3((definition.DoorColumn+.5f-definition.width*.5f)*grid.CellSize,
                grid.CellCenter(footprint.AccessCell).y-grid.Habitat.WaterLevel(footprint.RearAccessCell),-(definition.depth+1)*grid.CellSize*.5f);
            Anchor(root.transform,"Entrance anchor",entrance);
            Box(root.transform,"Surface landing",new Vector3(0,.1f,0),new Vector3(width,.2f,depth));
            float seating=gallery?bed:.22f;
            Transform moving=bell?Anchor(root.transform,"Moving rig",new Vector3(0,.22f,0)):root.transform;
            if(gallery)
            {
                Box(root.transform,"Gallery floor",new Vector3(0,bed,0),new Vector3(width,.15f,depth));
                Box(root.transform,"Gallery glass roof",new Vector3(0,bed+settings.galleryHeight,0),new Vector3(width,.06f,depth),true);
                Box(root.transform,"Gallery glazing",new Vector3(0,bed+settings.galleryHeight*.5f,depth*.5f),new Vector3(width,settings.galleryHeight,.06f),true);
                for(int side=-1;side<=1;side+=2)
                    Box(root.transform,"Glass side",new Vector3(side*width*.5f,bed+settings.galleryHeight*.5f,0),new Vector3(.06f,settings.galleryHeight,depth),true);
                for(int i=0;i<16;i++)
                {float t=(i+.5f)/16;var p=Vector3.Lerp(entrance,new Vector3(entrance.x,bed,0),t);Box(root.transform,"Gallery stair",p,new Vector3(grid.CellSize*.7f,.1f,grid.CellSize/16));}
            }
            else if(bell)
            {
                Box(moving,"Observation bell",new Vector3(0,1.05f,0),new Vector3(width*.85f,2.1f,depth*.9f),true);
                Box(moving,"Bell floor",Vector3.zero,new Vector3(width*.88f,.16f,depth*.93f));
                Box(root.transform,"Winch mast",new Vector3(width*.48f,1.6f,0),new Vector3(.16f,3.2f,.16f));
                Box(root.transform,"Winch beam",new Vector3(0,3.1f,0),new Vector3(width,.16f,.16f));
            }
            else
            {
                Box(root.transform,"Feeding rail",new Vector3(0,1,depth*.5f),new Vector3(width,.12f,.1f));
                Part(root.transform,"Fish feed drum",new Vector3(width*.38f,.65f,-depth*.2f),new Vector3(.6f,1,.6f),material,new Color(.2f,.35f,.38f),PrimitiveType.Cylinder);
            }
            var seats=Anchor(moving,"Passenger anchors",Vector3.zero);
            for(int i=0;i<definition.serviceCapacity;i++)
            {
                float x=Mathf.Lerp(-width*.35f,width*.35f,(i+.5f)/definition.serviceCapacity);
                var seat=new Vector3(x,bell?0:seating,0);Anchor(seats,"Passenger "+i,seat);
                var route=Anchor(root.transform,"Entry route "+i,Vector3.zero);
                Anchor(route,"Landing",new Vector3(entrance.x,entrance.y, -depth*.6f));
                Anchor(route,"Stairs",new Vector3(entrance.x,seating,-depth*.1f));
            }
            Anchor(moving,"Ride anchor",new Vector3(0,bell?0:seating,0));
            var animator=root.AddComponent<AttractionVisualAnimator>();animator.Initialize(definition);
            animator.ConfigurePassengerLayout(new Vector3(0,bell?0:seating,0),new Vector2(width*.7f,depth*.5f),0,false,false);
            animator.ConfigureAquariumDepth(Mathf.Max(0,-bed+.1f));
            return root;
        }
    }
}
