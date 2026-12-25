using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Mythologicum
{
    /// <summary>Decorative city and park railings outside the simulation grid. No enclosure fences or scene edits.</summary>
    public sealed partial class UrbanParkSurroundings:IDisposable
    {
        private readonly SquareBuildGrid grid;
        private readonly ParkBuildingNetwork buildings;
        private readonly UrbanParkDefinition settings;
        private readonly Material source;
        private readonly Material smog;
        private readonly GameObject root,fenceRoot;
        private readonly List<Mesh> meshes=new List<Mesh>();
        private Mesh fenceMesh;
        private int entranceSignature=int.MinValue;
        private bool disposed;
        private readonly UrbanCityAmbience ambience;
        public GameObject Root=>root;
        public UrbanCityAmbience Ambience=>ambience;
        private sealed class Batch
        {
            internal readonly List<Vector3> vertices=new List<Vector3>();
            internal readonly List<int> triangles=new List<int>();
            internal readonly List<Vector2> uv=new List<Vector2>();
            internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);for(int n=0;n<4;n++)uv.Add(Vector2.zero);triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);triangles.Add(i);triangles.Add(i+2);triangles.Add(i+3);}
            internal void Facade(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int tile)
            {
                Quad(a,b,c,d);int i=uv.Count-4;float left=(tile%4+.008f)/4,right=(tile%4+.992f)/4,bottom=(tile/4+.004f)/2,top=(tile/4+.996f)/2;
                uv[i]=new Vector2(left,bottom);uv[i+1]=new Vector2(left,top);uv[i+2]=new Vector2(right,top);uv[i+3]=new Vector2(right,bottom);
            }
            internal void Box(Vector3 center,Vector3 size)
            {
                var lo=center-size*.5f;var hi=center+size*.5f;
                Quad(new Vector3(lo.x,lo.y,lo.z),new Vector3(lo.x,hi.y,lo.z),new Vector3(hi.x,hi.y,lo.z),new Vector3(hi.x,lo.y,lo.z));
                Quad(new Vector3(hi.x,lo.y,hi.z),new Vector3(hi.x,hi.y,hi.z),new Vector3(lo.x,hi.y,hi.z),new Vector3(lo.x,lo.y,hi.z));
                Quad(new Vector3(lo.x,lo.y,hi.z),new Vector3(lo.x,hi.y,hi.z),new Vector3(lo.x,hi.y,lo.z),new Vector3(lo.x,lo.y,lo.z));
                Quad(new Vector3(hi.x,lo.y,lo.z),new Vector3(hi.x,hi.y,lo.z),new Vector3(hi.x,hi.y,hi.z),new Vector3(hi.x,lo.y,hi.z));
                Quad(new Vector3(lo.x,hi.y,lo.z),new Vector3(lo.x,hi.y,hi.z),new Vector3(hi.x,hi.y,hi.z),new Vector3(hi.x,hi.y,lo.z));
                Quad(new Vector3(lo.x,lo.y,hi.z),new Vector3(lo.x,lo.y,lo.z),new Vector3(hi.x,lo.y,lo.z),new Vector3(hi.x,lo.y,hi.z));
            }
            internal Mesh Mesh(string name)
            {var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;}
            internal void Roof(Vector3 center,Vector3 size)
            {
                var b=size*.5f;float y=center.y-b.y,top=center.y+b.y;
                var a=new Vector3(center.x-b.x,y,center.z-b.z);var c=new Vector3(center.x+b.x,y,center.z+b.z);
                var ta=new Vector3(center.x-b.x*.78f,top,center.z-b.z*.78f);var tc=new Vector3(center.x+b.x*.78f,top,center.z+b.z*.78f);
                Quad(a,ta,new Vector3(tc.x,top,ta.z),new Vector3(c.x,y,a.z));Quad(c,tc,new Vector3(ta.x,top,tc.z),new Vector3(a.x,y,c.z));
                Quad(new Vector3(a.x,y,c.z),new Vector3(ta.x,top,tc.z),ta,a);Quad(new Vector3(c.x,y,a.z),new Vector3(tc.x,top,ta.z),tc,c);
                Quad(ta,new Vector3(ta.x,top,tc.z),tc,new Vector3(tc.x,top,ta.z));
            }
            internal void Spike(Vector3 bottom)
            {
                var tip=bottom+Vector3.up*.22f;float r=.07f;
                Quad(bottom+new Vector3(-r,0,-r),tip,tip,bottom+new Vector3(r,0,-r));Quad(bottom+new Vector3(r,0,r),tip,tip,bottom+new Vector3(-r,0,r));
                Quad(bottom+new Vector3(-r,0,r),tip,tip,bottom+new Vector3(-r,0,-r));Quad(bottom+new Vector3(r,0,-r),tip,tip,bottom+new Vector3(r,0,r));
            }
        }
        public UrbanParkSurroundings(SquareBuildGrid grid,ParkBuildingNetwork buildings,Material material,PeopleDefinition people=null)
        {
            this.grid=grid;this.buildings=buildings;source=new Material(material){name="City surroundings"};settings=UrbanParkDefinition.Current;
            if(source.HasProperty("_BaseMap"))source.SetTexture("_BaseMap",Texture2D.whiteTexture);if(source.HasProperty("_MainTex"))source.SetTexture("_MainTex",Texture2D.whiteTexture);
            source.DisableKeyword("_EMISSION");if(source.HasProperty("_EmissionColor"))source.SetColor("_EmissionColor",Color.black);
            root=new GameObject("City surrounding the park");root.transform.position=grid.Origin+Vector3.up*(grid.Terrain?.Node(0,0)??settings.borderHeight);
            fenceRoot=new GameObject("Decorative cast-iron park boundary",typeof(MeshFilter),typeof(MeshRenderer));fenceRoot.transform.SetParent(root.transform,false);
            BuildOrReuseCity();
            Refresh();
            smog = CreateSmog();
            RenderPipelineManager.beginCameraRendering += PrepareCityView;
            ambience=new UrbanCityAmbience(grid,settings,root.transform.position.y,people);
        }
        private void PrepareCityView(ScriptableRenderContext context, Camera camera)
        {
            if (disposed || !root)
            {
                RenderPipelineManager.beginCameraRendering -= PrepareCityView;
                return;
            }
            if (!root.activeInHierarchy || (camera.cullingMask & 1) == 0) return;
            var sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_WeatherWeights"))
                smog.CopyMatchingPropertiesFromMaterial(sky);
            if (brickCity != null) DrawBrickCity(camera);
        }
        private Material CreateSmog()
        {
            // Draw only beyond the first boulevard. Opaque park geometry and the
            // foreground street reject this pass before it samples scene depth.
            var streets = new UrbanCityStreets(grid, settings);
            float start = streets.FirstBuildingFront - .5f;
            float width = grid.Width * grid.CellSize, depth = grid.Depth * grid.CellSize;
            var shell = new Batch();
            shell.Box(new Vector3(width, 0, depth) * .5f, new Vector3(width + start * 2, 2000, depth + start * 2));
            var mesh = shell.Mesh("City haze boundary");
            mesh.UploadMeshData(true);
            meshes.Add(mesh);
            var material = new Material(Resources.Load<Shader>("Terrain/CitySmog")) { name = "City smog" };
            material.SetVector("_Park", new Vector4(grid.Origin.x + width * .5f, grid.Origin.z + depth * .5f, width * .5f, depth * .5f));
            material.SetVector("_HazeRange", new Vector4(start, Mathf.Max(start + 1, streets.SmogEnd), 0, 0));
            var go = new GameObject("City smog", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var hazeRenderer = go.GetComponent<MeshRenderer>();
            hazeRenderer.sharedMaterial = material;
            hazeRenderer.shadowCastingMode = ShadowCastingMode.Off;
            return material;
        }
        public void TickAmbience(Camera camera,float deltaTime)=>ambience?.Tick(camera,deltaTime);
        private void View(string name,Batch batch,Color color,bool facade=false)
        {
            if(batch.vertices.Count==0)return;
            bool tiled=StreetMaterial(name)!=null;
            if(tiled)
                for(int i=0;i<batch.vertices.Count;i++)
                {
                    var point=batch.vertices[i];
                    batch.uv[i]=new Vector2(point.x,point.z)*.25f;
                }
            var mesh=batch.Mesh(name);
            if(tiled)mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            if(cityCache!=null)cityCache.Parts.Add(new CityPart{name=name,mesh=mesh,color=color,facade=facade});else meshes.Add(mesh);
            ShowCityMesh(name,mesh,color,facade);
        }
        private void ShowCityMesh(string name,Mesh mesh,Color color,bool facade)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(root.transform,false);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=facade?facadeMaterial:source;renderer.shadowCastingMode=ShadowCastingMode.Off;
            var surface=StreetMaterial(name);
            if(surface!=null)
            {
                renderer.sharedMaterial=surface;
                return;
            }
            var tint=new MaterialPropertyBlock();tint.SetColor("_BaseColor",color);tint.SetColor("_Color",color);renderer.SetPropertyBlock(tint);
        }
        private void BuildCity()
        {
            var streets=new UrbanCityStreets(grid,settings);
            float w=grid.Width*grid.CellSize,d=grid.Depth*grid.CellSize;
            var road=new Batch();var paving=new Batch();var roof=new Batch();var windows=new Batch();var trim=new Batch();var distant=new Batch();var stone=new[]{new Batch(),new Batch(),new Batch()};
            int detailedRows=Mathf.Clamp(settings.cityRows,1,6),solidRows=detailedRows+Mathf.Clamp(settings.simplifiedCityRows,0,6),totalRows=solidRows+Mathf.Clamp(settings.facadeCityRows,0,8);
            for(int side=0;side<4;side++)
            {
                Vector3 start=side==0?Vector3.zero:side==1?new Vector3(w,0,0):side==2?new Vector3(w,0,d):new Vector3(0,0,d);
                Vector3 along=side==0?Vector3.right:side==1?Vector3.forward:side==2?Vector3.left:Vector3.back;
                Vector3 outward=side==0?Vector3.back:side==1?Vector3.right:side==2?Vector3.forward:Vector3.left;
                float length=side%2==0?w:d;bool horizontal=side%2==0;
                Vector3 At(float x,float y,float z)=>start+along*x+Vector3.up*y+outward*z;
                Vector3 Size(float x,float y,float z)=>horizontal?new Vector3(x,y,z):new Vector3(z,y,x);
                float outer=Mathf.Max(settings.horizonGroundExtent,settings.pavementWidth+totalRows*(settings.roadWidth+settings.buildingDepth+settings.pavementWidth*2)*settings.distantBlockScale);
                road.Box(At(length*.5f,-.2f,outer*.5f),Size(length+(horizontal?outer*2:0),.3f,outer));
                paving.Box(At(length*.5f,-.01f,settings.pavementWidth*.5f),Size(length,.2f,settings.pavementWidth));
                // Each side owns the square at its starting corner.
                float pavement=settings.pavementWidth;
                paving.Box(At(-pavement*.5f,-.01f,pavement*.5f),Size(pavement,.2f,pavement));
                float front=streets.FirstBuildingFront;
                for(int row=0;row<totalRows;row++)
                {
                    bool detailed=row<detailedRows,solid=row<solidRows;
                    float scale=detailed?1:Mathf.Max(1,settings.distantBlockScale),blockWidth=settings.buildingWidth*scale,blockDepth=settings.buildingDepth*scale;
                    // Both axes must extend into corners. Extending only the horizontal
                    // streets leaves a triangular hole when looking diagonally outwards.
                    float extension=front;
                    // The city owns its streets. Stations use this layout without deleting buildings.
                    if(solid) {
                        foreach(var frontage in streets.Frontages(side,-extension,length+extension,0,row))
                            paving.Box(At(frontage.Center,.01f,front-settings.pavementWidth*.5f),Size(frontage.Width,.2f,settings.pavementWidth));
                        foreach(float crossing in streets.Crossings(side,-extension,length+extension,row)) {
                            if(crossing<-extension||crossing>length+extension)continue;
                            for(int edge=-1;edge<=1;edge+=2)
                                paving.Box(At(crossing+edge*(streets.StreetWidth+settings.pavementWidth)*.5f,.01f,front+blockDepth*.5f),Size(settings.pavementWidth,.2f,blockDepth));
                        }
                    }
                    if(detailed && brickCity!=null)
                    {
                        PlanBrickRow(streets,side,row,front,blockWidth,blockDepth,paving);
                        front+=blockDepth+settings.roadWidth+settings.pavementWidth*2;
                        continue;
                    }
                    int lotIndex=0;
                    foreach(var lot in streets.Lots(side,-extension,length+extension,blockWidth,row))
                    {
                        int i=lotIndex++;float x=lot.Center;int seed=settings.citySeed+side*971+row*131+i*37;
                        float width=lot.Width,depth=blockDepth;
                        int floors=3+(int)(NatureGeneration.Noise(i*.63f,row+.13f,seed)*4);float height=floors*3.1f;
                        if(!detailed)
                        {
                            height*=Mathf.Lerp(1,scale,.65f);int tile=(int)((uint)seed%8);
                            if(solid)
                            {
                                stone[(int)((uint)seed%3)].Box(At(x,height*.5f,front+depth*.5f),Size(width,height,depth));
                                roof.Roof(At(x,height+1.1f,front+depth*.5f),Size(width+.2f,2.2f,depth+.2f));
                                distant.Facade(At(x-width*.5f,0,front-.04f),At(x-width*.5f,height+2.2f,front-.04f),At(x+width*.5f,height+2.2f,front-.04f),At(x+width*.5f,0,front-.04f),tile);
                            }
                            else
                            {
                                // Distant buildings are facade images on five-quad shells.
                                // Their roofs give the skyline volume from high camera angles.
                                float top=height+3;float left=x-width*.5f,right=x+width*.5f,back=front+depth;
                                distant.Facade(At(left,0,front),At(left,top,front),At(right,top,front),At(right,0,front),tile);
                                distant.Facade(At(right,0,back),At(right,top,back),At(left,top,back),At(left,0,back),tile);
                                distant.Facade(At(left,0,back),At(left,top,back),At(left,top,front),At(left,0,front),tile);
                                distant.Facade(At(right,0,front),At(right,top,front),At(right,top,back),At(right,0,back),tile);
                                roof.Quad(At(left+width*.12f,top*.94f,front+depth*.12f),At(left+width*.12f,top*.94f,back-depth*.12f),At(right-width*.12f,top*.94f,back-depth*.12f),At(right-width*.12f,top*.94f,front+depth*.12f));
                            }
                            continue;
                        }
                        if(settings.cityPrefabs!=null&&settings.cityPrefabs.Length>0)
                        {
                            var prefab=settings.cityPrefabs[(int)((uint)seed%(uint)settings.cityPrefabs.Length)];
                            if(prefab!=null){var model=UnityEngine.Object.Instantiate(prefab,root.transform);model.transform.localPosition=At(x,0,front+depth*.5f);model.transform.localRotation=Quaternion.LookRotation(-outward);var modelScale=model.transform.localScale;modelScale.x*=width/Mathf.Max(1,blockWidth-.5f);model.transform.localScale=modelScale;foreach(var collider in model.GetComponentsInChildren<Collider>())collider.enabled=false;continue;}
                        }
                        var facade=stone[(int)((uint)seed%3)];facade.Box(At(x,height*.5f,front+depth*.5f),Size(width,height,depth));
                        // Slate mansard roof, narrow upper tier and cream dormer windows.
                        roof.Roof(At(x,height+1.1f,front+depth*.5f),Size(width+.2f,2.2f,depth+.2f));
                        roof.Box(At(x,height+2.35f,front+depth*.5f),Size(width-1.6f,.5f,depth-1.6f));
                        for(int floor=1;floor<=floors;floor++)
                        {
                            float y=floor*3.1f-1.6f;
                            for(float column=-width*.5f+1.45f;column<width*.5f-1;column+=2.6f)
                            {
                                windows.Box(At(x+column,y,front-.035f),Size(1.05f,1.8f,.12f));
                                trim.Box(At(x+column,y-1,front-.18f),Size(1.35f,.12f,.4f));
                                if(floor==2||floor==floors)trim.Box(At(x+column,y-.5f,front-.4f),Size(1.4f,.06f,.06f));
                                if(floor==floors){facade.Box(At(x+column,height+1,front+.18f),Size(1.6f,1.9f,.6f));windows.Box(At(x+column,height+1,front-.14f),Size(.9f,1.25f,.08f));}
                            }
                            if(floor==2||floor==floors)trim.Box(At(x,floor*3.1f,front-.13f),Size(width,.18f,.3f));
                        }
                        trim.Box(At(x,height+.05f,front+depth*.5f),Size(width+.5f,.25f,depth+.5f));
                    }
                    // Adjacent side rows meet at their inner corner only. Fill the
                    // remaining outer square, keeping both surrounding ring roads clear.
                    int cornerSeed=settings.citySeed+side*971+row*131+7919;
                    float cornerHeight=(3+(int)(NatureGeneration.Noise(side*.63f,row+.13f,cornerSeed)*4))*3.1f;
                    if(!detailed)cornerHeight*=Mathf.Lerp(1,scale,.65f);
                    var corner=streets.CornerBounds(side,row,cornerHeight);var center=corner.center-grid.Origin;
                    if(solid)stone[(int)((uint)cornerSeed%3)].Box(center,corner.size);
                    roof.Roof(center+Vector3.up*(cornerHeight*.5f+1.1f),new Vector3(blockDepth+.2f,2.2f,blockDepth+.2f));
                    if(detailed) {
                        for(int face=0;face<2;face++) {
                            var normal=face==0?-outward:along;var axis=face==0?along:outward;
                            var faceCenter=center-Vector3.up*cornerHeight*.5f+normal*(blockDepth*.5f+.035f);
                            for(float y=1.5f;y<cornerHeight;y+=3.1f)for(float x=-blockDepth*.5f+1.45f;x<blockDepth*.5f-1;x+=2.6f) {
                                var point=faceCenter+axis*x+Vector3.up*y;
                                windows.Box(point,new Vector3(Mathf.Abs(axis.x)*1.05f+Mathf.Abs(normal.x)*.12f,1.8f,Mathf.Abs(axis.z)*1.05f+Mathf.Abs(normal.z)*.12f));
                            }
                        }
                    }
                    else {
                        float half=blockDepth*.5f,top=cornerHeight+2.2f;var baseCenter=center-Vector3.up*cornerHeight*.5f;
                        for(int face=0;face<4;face++) {
                            var normal=face==0?Vector3.right:face==1?Vector3.forward:face==2?Vector3.left:Vector3.back;
                            var axis=Vector3.Cross(normal,Vector3.up);var mid=baseCenter+normal*(half+.04f);
                            distant.Facade(mid-axis*half,mid-axis*half+Vector3.up*top,mid+axis*half+Vector3.up*top,mid+axis*half,(int)((uint)cornerSeed%8));
                        }
                    }
                    front+=blockDepth+settings.roadWidth+settings.pavementWidth*2;
                }
            }
            View("City boulevards",road,settings.street);View("City pavements",paving,settings.stone*.9f);
            for(int i=0;i<stone.Length;i++)View("Parisian stone facades "+i,stone[i],settings.stone*(.9f+i*.08f));
            View("Slate mansard roofs",roof,settings.roof);View("City windows",windows,settings.windows);View("Cornices and balconies",trim,settings.stone*1.1f);
            View("Distant city facade images",distant,Color.white,true);
        }
        private bool Opening(Vector3 point)
        {
            foreach(var entry in buildings.Records)
            {
                if(entry.Footprint.Definition.kind!=BuildingKind.ParkEntrance&&entry.Footprint.Definition.kind!=BuildingKind.ExpeditionCentre)continue;
                var footprint=entry.Footprint;if(!grid.BoundaryEntrance(footprint))continue;
                var lo=new Vector3(footprint.Anchor.x*grid.CellSize,0,footprint.Anchor.y*grid.CellSize);var hi=lo+new Vector3(footprint.Width*grid.CellSize,0,footprint.Depth*grid.CellSize);
                if(point.x>=lo.x-.05f&&point.x<=hi.x+.05f&&point.z>=lo.z-.05f&&point.z<=hi.z+.05f)return true;
            }
            return false;
        }
        public void Refresh()
        {
            int signature=17;
            foreach(var entry in buildings.Records)
                if((entry.Footprint.Definition.kind==BuildingKind.ParkEntrance||entry.Footprint.Definition.kind==BuildingKind.ExpeditionCentre)&&grid.BoundaryEntrance(entry.Footprint))
                    signature=unchecked(signature*31+entry.RuntimeId);
            if(signature==entranceSignature)return;entranceSignature=signature;
            var scenery = ParkSceneryDefinition.Load();
            if (scenery != null && scenery.fencePanel && scenery.fencePillar)
            {
                BuildParkFence(scenery);
                return;
            }
            var batch=new Batch();float w=grid.Width*grid.CellSize,d=grid.Depth*grid.CellSize,h=settings.fenceHeight;
            for(int side=0;side<4;side++)
            {
                Vector3 start=side==0?Vector3.zero:side==1?new Vector3(w,0,0):side==2?new Vector3(w,0,d):new Vector3(0,0,d);
                Vector3 along=side==0?Vector3.right:side==1?Vector3.forward:side==2?Vector3.left:Vector3.back;float length=side%2==0?w:d;
                for(float x=.2f;x<length;x+=.4f)
                {
                    var point=start+along*x;if(Opening(point))continue;
                    batch.Box(point+Vector3.up*h*.5f,new Vector3(.045f,h,.045f));
                    batch.Spike(point+Vector3.up*h);
                    for(int rail=0;rail<2;rail++)batch.Box(point+Vector3.up*(rail==0?.3f:h-.25f),new Vector3(side%2==0?.42f:.06f,.065f,side%2==0?.06f:.42f));
                    if(Mathf.Repeat(x,2)<.41f)batch.Box(point+Vector3.up*h*.5f,new Vector3(.13f,h+.2f,.13f));
                }
            }
            if(fenceMesh!=null)UnityEngine.Object.Destroy(fenceMesh);fenceMesh=batch.Mesh("Decorative iron park boundary");
            var filter=fenceRoot.GetComponent<MeshFilter>();filter.sharedMesh=fenceMesh;
            var renderer=fenceRoot.GetComponent<MeshRenderer>();renderer.sharedMaterial=source;
            var tint=new MaterialPropertyBlock();tint.SetColor("_BaseColor",settings.iron);tint.SetColor("_Color",settings.iron);renderer.SetPropertyBlock(tint);renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
        // Each panel includes its final post. Adjacent runs can share that post at a corner.
        // A run following a doorway needs one extra pillar at its open end.
        private void BuildParkFence(ParkSceneryDefinition scenery)
        {
            var panel = scenery.fencePanel.GetComponent<MeshFilter>().sharedMesh;
            var pillar = scenery.fencePillar.GetComponent<MeshFilter>().sharedMesh;
            float scale = settings.fenceHeight / panel.bounds.size.y;
            float inset = pillar.bounds.extents.x * scale;
            var parts = new List<CombineInstance>();
            float w = grid.Width * grid.CellSize, d = grid.Depth * grid.CellSize;
            var corners = new[] { Vector3.zero, new Vector3(w,0,0), new Vector3(w,0,d), new Vector3(0,0,d) };
            for (int side=0; side<4; side++)
            {
                var start = corners[side];
                var direction = (corners[(side+1)%4] - start).normalized;
                var rotation = Quaternion.Euler(0, -90 * side, 0);
                int cells = side%2==0 ? grid.Width : grid.Depth;
                int first = 0;
                for (int i=0; i<=cells; i++)
                {
                    if (i<cells && !Opening(start + direction * ((i+.5f)*grid.CellSize))) continue;
                    if (i>first)
                    {
                        bool afterOpening = first>0 || Opening(start + (corners[(side+3)%4]-start).normalized * (.5f*grid.CellSize));
                        float from = first * grid.CellSize + (first>0 ? inset : 0);
                        float to = i * grid.CellSize - (i<cells ? inset : 0);
                        if (afterOpening)
                            parts.Add(new CombineInstance { mesh = pillar, transform = Matrix4x4.TRS(
                                start + direction*from, rotation, Vector3.one*scale) });
                        int count = Mathf.Max(1, Mathf.RoundToInt((to-from)/(scenery.panelSpan*scale)));
                        float pitch = (to-from)/count;
                        float stretch = pitch/scenery.panelSpan;
                        for (int n=1; n<=count; n++)
                        {
                            float offset = from + pitch*n - scenery.panelPostOffset*stretch;
                            parts.Add(new CombineInstance { mesh = panel, transform = Matrix4x4.TRS(
                                start + direction*offset, rotation, new Vector3(stretch,scale,scale)) });
                        }
                    }
                    first = i+1;
                }
            }
            if (fenceMesh) UnityEngine.Object.Destroy(fenceMesh);
            fenceMesh = new Mesh { name = "Decorative iron park boundary", indexFormat = IndexFormat.UInt32 };
            fenceMesh.CombineMeshes(parts.ToArray(), true, true);
            fenceMesh.UploadMeshData(true);
            fenceRoot.GetComponent<MeshFilter>().sharedMesh = fenceMesh;
            var renderer = fenceRoot.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = scenery.fencePanel.GetComponent<MeshRenderer>().sharedMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.On;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RenderPipelineManager.beginCameraRendering -= PrepareCityView;
            ambience?.Dispose();
            if (root != null) UnityEngine.Object.Destroy(root);
            foreach (var mesh in meshes) UnityEngine.Object.Destroy(mesh);
            ReleaseCity();
            if (fenceMesh != null) UnityEngine.Object.Destroy(fenceMesh);
            if (source != null) UnityEngine.Object.Destroy(source);
            if (smog != null) UnityEngine.Object.Destroy(smog);
        }
    }
}
