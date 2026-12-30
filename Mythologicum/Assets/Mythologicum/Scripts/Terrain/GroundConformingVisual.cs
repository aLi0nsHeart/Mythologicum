using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    /// <summary>Generated construction meshes share the ground sampler used by navigation and creature feet.</summary>
    public sealed class GroundConformingVisual : MonoBehaviour
    {
        private SquareBuildGrid grid;
        private bool fence,gate,window;
        private FenceKind kind;
        private RuntimeGroundMesh owner;
        private RuntimeGroundMesh windowPane;
        private RuntimeGroundMesh foundationMesh;
        private FenceFoundationVisual foundation;
        private Vector3 lastPosition;
        private Quaternion lastRotation;
        private int lastRevision=-1;
        private int lastFloorRevision=-1,lastWaterRevision=-1;
        private FenceEdge? edge;
        public void Initialize(SquareBuildGrid grid,Material material,bool fence=false,FenceKind kind=FenceKind.Wooden,bool gate=false,bool window=false,Material paneMaterial=null,
            Material foundationMaterial=null,FenceFoundationVisual foundation=null,FenceEdge? edge=null)
        {
            this.edge=edge;
            this.grid=grid;this.fence=fence;this.kind=kind;this.gate=gate;this.window=window;
            gameObject.AddComponent<MeshFilter>();gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;owner=gameObject.AddComponent<RuntimeGroundMesh>();
            if(fence&&kind==FenceKind.Deep)
            {
                this.foundation=foundation??new FenceFoundationVisual();this.foundation.Validate();
                var footing=new GameObject("Deep foundation");footing.transform.SetParent(transform,false);footing.AddComponent<MeshFilter>();
                footing.AddComponent<MeshRenderer>().sharedMaterial=foundationMaterial??material;foundationMesh=footing.AddComponent<RuntimeGroundMesh>();
            }
            if(window)
            {
                var pane=new GameObject("Viewing glass");pane.transform.SetParent(transform,false);pane.AddComponent<MeshFilter>();
                var paneRenderer=pane.AddComponent<MeshRenderer>();paneRenderer.sharedMaterial=paneMaterial??material;
                paneRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;paneRenderer.receiveShadows=false;
                windowPane=pane.AddComponent<RuntimeGroundMesh>();
            }
            Refresh();
        }
        public void Refresh()
        {
            if(lastRevision==grid.Terrain.Revision&&lastFloorRevision==grid.Habitat.FloorRevision&&lastWaterRevision==grid.Habitat.WaterRevision
                &&lastPosition==transform.position&&lastRotation==transform.rotation)return;
            lastPosition=transform.position;lastRotation=transform.rotation;lastRevision=grid.Terrain.Revision;
            lastFloorRevision=grid.Habitat.FloorRevision;lastWaterRevision=grid.Habitat.WaterRevision;
            var v=new List<Vector3>();var t=new List<int>();
            var owningCell=grid.WorldToCell(transform.position);
            Vector3 Ground(float x,float z,float lift=0)
            {
                var point=transform.TransformPoint(new Vector3(x,0,z));
                float height=fence ? edge.HasValue ? grid.FenceSupportHeight(edge.Value,point,kind) : grid.NaturalGroundHeight(point)
                    : grid.GroundHeightInCell(owningCell,(point.x-grid.Origin.x)/grid.CellSize,(point.z-grid.Origin.z)/grid.CellSize);
                point.y=height+lift;return transform.InverseTransformPoint(point);
            }
            if(!fence)
            {
                int n=GridHeightField.Subdivisions;float half=grid.CellSize/2,s=grid.CellSize/n;
                for(int z=0;z<n;z++)for(int x=0;x<n;x++)
                {
                    float a=-half+x*s,b=-half+z*s;
                    GroundMeshBuilder.AddQuad(v,t,Ground(a,b,PathConstruction.Height),Ground(a,b+s,PathConstruction.Height),Ground(a+s,b+s,PathConstruction.Height),Ground(a+s,b,PathConstruction.Height));
                }
            }
            else
            {
                float height=FenceConstruction.HeightFor(kind),half=grid.CellSize/2,post=kind==FenceKind.Heavy?.16f:.125f;
                var panel = new FencePanelMesh(kind, Ground(-half,0), Ground(half,0));
                owner.Set(panel.Build(kind, gate, window));
                if(window)
                {
                    Vector3 a=Ground(-half+post,0,height*.15f),b=Ground(-half+post,0,height*.85f),
                        c=Ground(half-post,0,height*.85f),d=Ground(half-post,0,height*.15f);
                    GroundMeshBuilder.AddQuad(v,t,a,b,c,d);
                    windowPane.Set(GroundMeshBuilder.Finish("Terrain-following viewing glass",v,t));
                }
                if(foundationMesh!=null)
                {
                    var footing=new List<Vector3>();var triangles=new List<int>();
                    float centre=(foundation.visibleHeight-foundation.buriedDepth)/2f;
                    for(int i=0;i<GridHeightField.Subdivisions;i++)
                    {
                        float a=-half+i*grid.CellSize/GridHeightField.Subdivisions,b=a+grid.CellSize/GridHeightField.Subdivisions;
                        GroundMeshBuilder.Beam(footing,triangles,Ground(a,0,centre),Ground(b,0,centre),foundation.width,foundation.visibleHeight+foundation.buriedDepth);
                    }
                    foundationMesh.Set(GroundMeshBuilder.Finish("Terrain-following deep foundation",footing,triangles));
                }
            }
            if(!fence) owner.Set(GroundMeshBuilder.Finish("Terrain-following path",v,t));
        }
    }
}
