using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Mythologicum
{
    public static class GroundMeshBuilder
    {
        public static Mesh Surface(SquareBuildGrid grid,int startX,int startZ,int width,int depth,Vector3 origin,float lift=0,bool skirts=false,bool separateSkirts=false,bool naturalSoil=false,bool biomeOverlay=false)
        {
            int n = grid.Terrain == null ? 1 : GridHeightField.Subdivisions;
            var samples = new Vector3[(n + 1) * (n + 1)];
            int quads = width * depth * n * n;
            var profile = biomeOverlay ? new Vector2[quads * 4] : null;
            var v=new List<Vector3>(quads * 4);var t=new List<int>(quads * 6);var soilTriangles=new List<int>();var soilVertices=new List<int>();
            for(int z=startZ;z<startZ+depth;z++)for(int x=startX;x<startX+width;x++)
            {
                int firstVertex=v.Count;
                bool soil=naturalSoil&&NatureGeneration.GroundIsSoil(x+.5f,z+.5f,grid.Terrain?.Seed??0);
                AddCell(grid,new Vector2Int(x,z),origin,lift,v,soil ? soilTriangles : t,samples);
                if (biomeOverlay && grid.Terrain?.IsCliff(new Vector2Int(x,z)) == true)
                {
                    // The blend shader also runs on the rock rims. Flag the underlying
                    // surface as ground and feather the stone out at both ends of a drop.
                    float low = v[firstVertex].y, high = low;
                    for (int i = firstVertex + 1; i < v.Count; i++)
                    { low = Mathf.Min(low, v[i].y); high = Mathf.Max(high, v[i].y); }
                    for (int i = firstVertex; i < v.Count; i++)
                        profile[i].y = Mathf.InverseLerp(low, high, v[i].y);
                }
                if(soil)for(int i=firstVertex;i<v.Count;i+=4)soilVertices.Add(i);
            }
            int topTriangles=t.Count,topVertices=v.Count;
            if(skirts)
            {
                // Tank cells have their own flat floor. Their shared boundary vertices
                // remain at natural terrain height on the outside of the wall.
                for(int z=startZ;z<startZ+depth;z++)for(int x=startX;x<startX+width;x++)
                    AddTankCuts(grid,new Vector2Int(x,z),origin,v,t);
                void Skirt(Vector2Int first,Vector2Int second)
                {
                    var a=grid.NodePosition(first)-origin;var d=grid.NodePosition(second)-origin;var b=a;var c=d;
                    b.y=c.y=Mathf.Min(grid.Origin.y-origin.y-3f,Mathf.Min(a.y,d.y)-3f);AddQuad(v,t,a,b,c,d);
                }
                for(int z=startZ;z<startZ+depth;z++)
                {if(startX==0)Skirt(new Vector2Int(0,z),new Vector2Int(0,z+1));if(startX+width==grid.Width)Skirt(new Vector2Int(grid.Width,z+1),new Vector2Int(grid.Width,z));}
                for(int x=startX;x<startX+width;x++)
                {if(startZ==0)Skirt(new Vector2Int(x+1,0),new Vector2Int(x,0));if(startZ+depth==grid.Depth)Skirt(new Vector2Int(x,grid.Depth),new Vector2Int(x+1,grid.Depth));}
            }
            int skirtTriangles = t.Count - topTriangles;
            if (naturalSoil) t.AddRange(soilTriangles);
            var mesh=Finish("Terrain surface",v,t);
            if (biomeOverlay)
            {
                if (grid.Terrain?.HasCliffs == true)
                    MarkCliffEdges(grid, startX, startZ, width, depth, n, profile);
                mesh.uv2 = profile;
            }
            if(separateSkirts||naturalSoil)
            {
                mesh.subMeshCount=naturalSoil?3:2;
                mesh.SetTriangles(t,0,topTriangles,0);mesh.SetTriangles(t,topTriangles,skirtTriangles,1);
                if(naturalSoil)mesh.SetTriangles(soilTriangles,2);
                var uv=mesh.uv;
                for(int i=topVertices;i<uv.Length;i+=4){uv[i]=new Vector2(0,1);uv[i+1]=new Vector2(0,0);uv[i+2]=new Vector2(1,0);uv[i+3]=new Vector2(1,1);}
                foreach(int i in soilVertices){uv[i]=new Vector2(0,0);uv[i+1]=new Vector2(0,1);uv[i+2]=new Vector2(1,1);uv[i+3]=new Vector2(1,0);}
                mesh.uv=uv;
            }
            return mesh;
        }
        // Mark both sides of the contact line, including the soil in the adjacent
        // chunk. The shader blends their lighting into the rim over a short distance.
        private static void MarkCliffEdges(SquareBuildGrid grid, int startX, int startZ, int width, int depth,
            int n, Vector2[] profile)
        {
            bool Rock(int x, int z)
            {
                var cell = new Vector2Int(x,z);
                return grid.Terrain.IsCliff(cell) && !grid.Habitat.HasTankFloor(cell);
            }

            int index = 0;
            for (int z = startZ; z < startZ + depth; z++)
            for (int x = startX; x < startX + width; x++)
            {
                bool face = Rock(x,z);
                bool left = face || Rock(x-1,z), right = face || Rock(x+1,z);
                bool back = face || Rock(x,z-1), front = face || Rock(x,z+1);
                // Match AddCell's four vertices per sub-quad.
                for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++, index += 4)
                {
                    if (left && i == 0) profile[index].x = profile[index+1].x = -1;
                    if (right && i == n-1) profile[index+2].x = profile[index+3].x = -1;
                    if (back && j == 0) profile[index].x = profile[index+3].x = -1;
                    if (front && j == n-1) profile[index+1].x = profile[index+2].x = -1;
                }
            }
        }

        public static Mesh Cells(SquareBuildGrid grid,IEnumerable<Vector2Int> cells,float lift)
        {
            int n = grid.Terrain == null ? 1 : GridHeightField.Subdivisions;
            var samples = new Vector3[(n + 1) * (n + 1)];
            var v=new List<Vector3>();var t=new List<int>();foreach(var cell in cells)AddCell(grid,cell,Vector3.zero,lift,v,t,samples);
            return Finish("Draped grid cells",v,t);
        }
        private static void AddCell(SquareBuildGrid grid,Vector2Int cell,Vector3 origin,float lift,List<Vector3> v,List<int> t,Vector3[] samples)
        {
            int subdivisions=grid.Terrain!=null?GridHeightField.Subdivisions:1;
            // Reuse shared samples inside a tile only. Across a tank wall the two sides can differ.
            int stride = subdivisions + 1;
            for (int z = 0; z <= subdivisions; z++) for (int x = 0; x <= subdivisions; x++)
            {
                float u = cell.x + (float)x / subdivisions, w = cell.y + (float)z / subdivisions;
                var point = grid.Origin + new Vector3(u * grid.CellSize, 0, w * grid.CellSize);
                point.y = grid.GroundHeightInCell(cell, u, w) + lift;
                samples[z * stride + x] = point - origin;
            }
            for(int z=0;z<subdivisions;z++)for(int x=0;x<subdivisions;x++)
            {
                int i = z * stride + x;
                AddQuad(v,t,samples[i],samples[i+stride],samples[i+stride+1],samples[i+1]);
            }
        }
        private static void AddTankCuts(SquareBuildGrid grid,Vector2Int cell,Vector3 origin,List<Vector3> v,List<int> t)
        {
            if(!grid.Habitat.HasTankFloor(cell))return;
            float floor=grid.Habitat.TankFloor(cell);
            void Side(Vector2Int neighbour,Vector2Int start,Vector2Int end)
            {
                var a=grid.NodePosition(start)-origin;var b=grid.NodePosition(end)-origin;
                if(grid.Habitat.HasTankFloor(neighbour))
                {
                    float other=grid.Habitat.TankFloor(neighbour);
                    if(other<=floor)return;
                    a.y=b.y=other-origin.y;
                }
                var c=b;var d=a;c.y=d.y=floor-origin.y;
                AddQuad(v,t,a,b,c,d);AddQuad(v,t,d,c,b,a);
            }
            Side(cell+Vector2Int.left,cell,cell+Vector2Int.up);
            Side(cell+Vector2Int.up,cell+Vector2Int.up,cell+Vector2Int.one);
            Side(cell+Vector2Int.right,cell+Vector2Int.one,cell+Vector2Int.right);
            Side(cell+Vector2Int.down,cell+Vector2Int.right,cell);
        }
        public static void AddQuad(List<Vector3> v,List<int> t,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            int i=v.Count;v.Add(a);v.Add(b);v.Add(c);v.Add(d);
            t.Add(i);t.Add(i+1);t.Add(i+2);t.Add(i);t.Add(i+2);t.Add(i+3);
        }
        public static Mesh Finish(string name,List<Vector3> v,List<int> t)
        {
            var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};mesh.SetVertices(v);mesh.SetTriangles(t,0);
            var uv=new List<Vector2>(v.Count);foreach(var p in v)uv.Add(new Vector2(p.x,p.z));mesh.SetUVs(0,uv);
            mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        public static void Beam(List<Vector3> v,List<int> t,Vector3 a,Vector3 b,float width,float depth)
        {
            Vector3 direction=(b-a).normalized;
            Vector3 side=Vector3.Cross(direction,Vector3.up).normalized;if(side.sqrMagnitude<.001f)side=Vector3.right;
            Vector3 up=Vector3.Cross(side,direction).normalized;side*=width/2;up*=depth/2;
            // Avoid a temporary vertex array per bar when rebuilding long fences and aviary roofs.
            Vector3 a0=a-side-up,a1=a-side+up,a2=a+side+up,a3=a+side-up;
            Vector3 b0=b-side-up,b1=b-side+up,b2=b+side+up,b3=b+side-up;
            // This basis is right handed; faces must wind away from the beam's centre.
            AddQuad(v,t,a3,a2,a1,a0);AddQuad(v,t,b0,b1,b2,b3);
            AddQuad(v,t,a1,b1,b0,a0);AddQuad(v,t,a2,b2,b1,a1);
            AddQuad(v,t,a3,b3,b2,a2);AddQuad(v,t,a0,b0,b3,a3);
        }
    }
    /// <summary>Live, chunked ground colliders. Layer 2 excludes ground from obstacle queries, not from ground picking.</summary>
    public sealed class ParkTerrainSurface : System.IDisposable
    {
        private readonly SquareBuildGrid grid;
        private readonly GameObject root;
        private readonly List<RuntimeGroundMesh> chunks=new List<RuntimeGroundMesh>();
        private readonly bool separateSkirts;
        private readonly bool naturalSoil;
        private int floorRevision, terrainRevision;
        public GameObject Root=>root;
        public ParkTerrainSurface(SquareBuildGrid grid,Material material,Material cliff=null,Material soil=null)
        {
            this.grid=grid;root=new GameObject("Park terrain");
            separateSkirts=cliff!=null;naturalSoil=soil!=null;
            for(int z=0;z<grid.Depth;z+=16)for(int x=0;x<grid.Width;x+=16)
            {
                var go=new GameObject($"Terrain [{x}, {z}]",typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider),typeof(RuntimeGroundMesh)){layer=2};
                go.transform.SetParent(root.transform,false);go.GetComponent<MeshRenderer>().sharedMaterials=soil!=null?new[]{material,cliff!=null?cliff:material,soil}:cliff!=null?new[]{material,cliff}:new[]{material};
                var chunk=go.GetComponent<RuntimeGroundMesh>();chunks.Add(chunk);
                chunk.Set(GroundMeshBuilder.Surface(grid,x,z,Mathf.Min(16,grid.Width-x),Mathf.Min(16,grid.Depth-z),Vector3.zero,skirts:true,separateSkirts:separateSkirts,naturalSoil:naturalSoil));
            }
            terrainRevision=grid.Terrain.Revision;
            grid.Terrain.Changed+=Rebuild;
            floorRevision=grid.Habitat.FloorRevision;grid.Habitat.Changed+=RefreshFloors;
        }
        private void RefreshFloors(){if(floorRevision!=grid.Habitat.FloorRevision)Rebuild();}
        private void Rebuild()
        {
            var region = floorRevision == grid.Habitat.FloorRevision ? grid.Terrain.EditedCellsSince(terrainRevision) : null;
            terrainRevision=grid.Terrain.Revision;
            floorRevision=grid.Habitat.FloorRevision;
            int index=0;
            for(int z=0;z<grid.Depth;z+=16)for(int x=0;x<grid.Width;x+=16)
            {
                var chunk=chunks[index++];
                if (region.HasValue && !region.Value.Overlaps(new RectInt(x,z,16,16))) continue;
                chunk.Set(GroundMeshBuilder.Surface(grid,x,z,Mathf.Min(16,grid.Width-x),Mathf.Min(16,grid.Depth-z),Vector3.zero,skirts:true,separateSkirts:separateSkirts,naturalSoil:naturalSoil));
            }
        }
        public bool Raycast(Ray ray,out RaycastHit hit,float distance)
        {
            hit=default;bool found=false;
            foreach(var chunk in chunks)if(chunk.GetComponent<MeshCollider>().Raycast(ray,out var candidate,distance)&&(!found||candidate.distance<hit.distance))
            {hit=candidate;found=true;}
            return found;
        }
        public void Dispose(){grid.Terrain.Changed-=Rebuild;grid.Habitat.Changed-=RefreshFloors;if(root!=null)Object.Destroy(root);}
    }
}
