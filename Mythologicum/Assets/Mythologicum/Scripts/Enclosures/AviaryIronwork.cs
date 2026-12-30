using System.Collections.Generic;
using UnityEngine;
using static Mythologicum.Finish;

namespace Mythologicum
{
    // One openwork mesh per loop. The simulation ceiling meets the eaves.
    // Vaulted ribs and the ventilated lantern above it are decorative.
    internal sealed class AviaryIronwork
    {
        private readonly SquareBuildGrid grid;
        private readonly SpecialEnclosureRules rules;
        private readonly SpecialEnclosureRecord record;
        private readonly IronworkMesh mesh = new();
        private readonly float eaves, wire;
        private readonly int divisions;
        private readonly Dictionary<Vector2Int, int> joints = new();

        public AviaryIronwork(SquareBuildGrid grid, SpecialEnclosureRules rules, SpecialEnclosureRecord record)
        {
            this.grid = grid;
            this.rules = rules;
            this.record = record;
            // Work relative to the park so fine wires keep their thickness far from world zero.
            eaves = record.RoofHeight - grid.Origin.y;
            wire = rules.cageBarWidth * .6f;
            divisions = Mathf.Clamp(Mathf.CeilToInt(grid.CellSize / rules.cageMeshSpacing), 1, 16);
        }

        public Mesh Build(string name)
        {
            foreach (var edge in record.Boundary)
            {
                int axis = edge.AlongX ? 1 : 2;
                joints.TryGetValue(edge.Start, out int a);
                joints.TryGetValue(edge.End, out int b);
                joints[edge.Start] = a | axis;
                joints[edge.End] = b | axis;
                Bay(grid.NodePosition(edge.Start) - grid.Origin, grid.NodePosition(edge.End) - grid.Origin);
            }
            foreach (var joint in joints) Column(grid.NodePosition(joint.Key) - grid.Origin, joint.Value == 3);
            Roof();
            return mesh.Build(name);
        }

        private Vector3 AtEaves(Vector3 point) => new Vector3(point.x, eaves, point.z);

        private void Column(Vector3 foot, bool corner)
        {
            Vector3 top = AtEaves(foot);
            float width = corner ? .215f : .133f;
            mesh.Beam(foot,top,width,width,Teal);
            mesh.Lathe(foot,.48f,width*.96f,width*.78f,Graphite,8);
            mesh.Lathe(foot+Vector3.up*.48f,.09f,width*.86f,width*.86f,Brass,8);
            mesh.Lathe(top-Vector3.up*.36f,.21f,width*.75f,width*1.14f,Patina,8);
            mesh.Lathe(top-Vector3.up*.15f,.085f,width*1.2f,width*1.2f,Brass,8);
            float spring = Mathf.Min((eaves - foot.y - FenceConstruction.Height) * .75f, grid.CellSize * .72f);
            if (spring > .45f)
                mesh.Lathe(top - Vector3.up*(spring+.057f),.114f,width*.9f,width*.9f,Brass,8);
            if (!corner) return;
            mesh.Lathe(top,.16f,.255f,.16f,Teal,8);
            mesh.Lathe(top+Vector3.up*.16f,.095f,.156f,.17f,Gold,8);
            mesh.Lathe(top+Vector3.up*.255f,.38f,.17f,.033f,Copper,8);
            mesh.Lathe(top+Vector3.up*.63f,.12f,.081f,.012f,Gold);
        }

        private void Bay(Vector3 a, Vector3 b)
        {
            var left = AtEaves(a);
            var right = AtEaves(b);
            mesh.Beam(left,right,.15f,.18f,Teal);
            mesh.Beam(left+Vector3.up*.1f,right+Vector3.up*.1f,.18f,.05f,Brass);
            float available = eaves - Mathf.Max(a.y,b.y) - FenceConstruction.Height;
            if (available < .1f) return;
            float spring = Mathf.Min(available * .75f, grid.CellSize * .72f);
            float sill = FenceConstruction.Height - .21f;
            int courses = Mathf.Clamp(Mathf.CeilToInt((eaves - Mathf.Min(a.y,b.y) - sill) / rules.cageMeshSpacing),1,256);
            for (int i=1;i<courses;i++)
            {
                float f = (float)i/courses;
                mesh.Beam(Vector3.Lerp(a + Vector3.up*sill,left,f), Vector3.Lerp(b + Vector3.up*sill,right,f),wire,wire,Wire);
            }
            int bars = Mathf.Max(4, divisions);
            for(int i=1;i<bars;i++)
            {
                var basePoint = Vector3.Lerp(a,b,(float)i/bars) + Vector3.up*sill;
                mesh.Beam(basePoint,AtEaves(basePoint),wire,wire,Wire);
            }
            // Brass-lined round arch, with a keystone and a collar at each spring.
            var down = Vector3.down;
            var l = left + down*spring;
            var r = right + down*spring;
            mesh.Beam(l,r,.068f,.083f,Teal);
            var previous = l;
            for(int i=1;i<=10;i++)
            {
                float angle = Mathf.PI*i/10;
                var p = Vector3.Lerp(l,r,.5f-.5f*Mathf.Cos(angle)) + Vector3.up*((spring-.1f)*Mathf.Sin(angle));
                mesh.Beam(previous,p,.096f,.092f,Teal);
                mesh.Beam(previous+down*.09f,p+down*.09f,.055f,.043f,Gold);
                previous = p;
            }
            var centre = (left+right)*.5f;
            mesh.Lathe(centre+down*.31f,.29f,.07f,.145f,Brass);
        }

        // A distance field over the enclosed grid nodes gives every crossing the same
        // vaulted height, even at re-entrant corners or around a courtyard.
        private void Roof()
        {
            if (record.Cells.Count == 1)
            {
                PavilionRoof();
                return;
            }
            var distances = new Dictionary<Vector2Int,int>();
            var queue = new Queue<Vector2Int>();
            var rows = new Dictionary<int,List<int>>();
            var columns = new Dictionary<int,List<int>>();
            Vector2 centre = Vector2.zero;
            foreach (var cell in record.Cells)
            {
                centre += (Vector2)cell + Vector2.one * .5f;
                for (int i=0;i<=divisions;i++)
                {
                    Add(rows,cell.y*divisions+i,cell.x);
                    Add(columns,cell.x*divisions+i,cell.y);
                }
                distances[cell] = distances[cell+Vector2Int.up] = distances[cell+Vector2Int.right] = distances[cell+Vector2Int.one] = -1;
            }
            centre /= record.Cells.Count;
            foreach(var node in joints.Keys) { distances[node]=0; queue.Enqueue(node); }
            int deepest = 0;
            Vector2Int peak = record.Anchor;
            float best = float.PositiveInfinity;
            while(queue.Count>0)
            {
                var node=queue.Dequeue();
                int d=distances[node];
                float score=((Vector2)node-centre).sqrMagnitude;
                if(d>deepest || d==deepest && (score<best || score==best && (node.x<peak.x || node.x==peak.x && node.y<peak.y)))
                { deepest=d; best=score; peak=node; }
                for(int dx=-1;dx<=1;dx++) for(int dz=-1;dz<=1;dz++)
                {
                    var next = node+new Vector2Int(dx,dz);
                    if(!distances.TryGetValue(next,out int value) || value>=0)continue;
                    distances[next]=d+1;
                    queue.Enqueue(next);
                }
            }

            float rise = Mathf.Min(2.4f,deepest*grid.CellSize*.39f);
            float Height(Vector2Int node)
            {
                if (deepest==0) return eaves;
                float t = (float)distances[node]/deepest;
                return eaves + rise * t * (2-t);
            }
            Vector3 Node(Vector2Int p) => new Vector3(p.x*grid.CellSize, Height(p), p.y*grid.CellSize);

            void Runs(Dictionary<int,List<int>> lines,bool alongX)
            {
                foreach(var line in lines)
                {
                    var cells=line.Value;
                    cells.Sort();
                    bool rib = line.Key%divisions==0;
                    int cross = line.Key/divisions;
                    float fraction = (float)(line.Key%divisions)/divisions;
                    Vector3 Sample(int i)
                    {
                        var node=alongX?new Vector2Int(i,cross):new Vector2Int(cross,i);
                        if(rib)return Node(node);
                        return Vector3.Lerp(Node(node),Node(node+(alongX?Vector2Int.up:Vector2Int.right)),fraction);
                    }

                    // Merge level sections into continuous runs instead of generating one beam per tile.
                    float width = rib ? .076f : wire;
                    var finish = rib ? Teal : Wire;
                    Vector3 start=Sample(cells[0]), last=start;
                    int end=cells[0];
                    foreach(int cell in cells)
                    {
                        if(cell<end)continue;
                        var next=Sample(cell+1);
                        if(cell!=end || !Mathf.Approximately(last.y,next.y) || !Mathf.Approximately(start.y,last.y))
                        {
                            mesh.Beam(start,last,width,width,finish);
                            start=Sample(cell);
                        }
                        end=cell+1;
                        last=next;
                    }
                    mesh.Beam(start,last,width,width,finish);
                }
            }
            Runs(rows,true);
            Runs(columns,false);
            if (deepest > 0)
            {
                var location = Node(peak);
                // Centre the lantern between the two middle ribs on odd-width spans.
                var dx = centre.x > peak.x ? Vector2Int.right : Vector2Int.left;
                var dz = centre.y > peak.y ? Vector2Int.up : Vector2Int.down;
                bool Level(Vector2Int p) => distances.TryGetValue(p, out var d) && d == deepest;
                if (Level(peak+dx) && Level(peak+dz) && Level(peak+dx+dz))
                {
                    location.x += Mathf.Clamp(centre.x-peak.x,-.5f,.5f) * grid.CellSize;
                    location.z += Mathf.Clamp(centre.y-peak.y,-.5f,.5f) * grid.CellSize;
                }
                Lantern(location,Mathf.Min(grid.CellSize*.48f,1f));
            }
        }

        // A single bay has no interior grid node to lift. Run the ribs directly
        // from the four cornices to a small central lantern.
        private void PavilionRoof()
        {
            var centre = AtEaves(grid.CellCenter(record.Anchor) - grid.Origin);
            float radius = grid.CellSize * .5f;
            var peak = centre + Vector3.up * (radius * .72f);
            int count = Mathf.Max(2, divisions);
            foreach (var edge in record.Boundary)
            {
                var a = AtEaves(grid.NodePosition(edge.Start) - grid.Origin);
                var b = AtEaves(grid.NodePosition(edge.End) - grid.Origin);
                // Follow the perimeter in order so each corner gets a single rib.
                if (Vector3.Cross(a - centre, b - centre).y < 0) (a,b) = (b,a);
                Vector3 Shoulder(Vector3 p) => Vector3.Lerp(p, centre, .42f) + Vector3.up * (radius * .49f);
                mesh.Beam(Shoulder(a), Shoulder(b), wire, wire, Brass);
                for (int i = 0; i < count; i++)
                {
                    var foot = Vector3.Lerp(a, b, (float)i / count);
                    float width = i == 0 ? .076f : wire;
                    mesh.Beam(foot, Shoulder(foot), width, width, Teal);
                    mesh.Beam(Shoulder(foot), peak, width, width, Teal);
                }
            }
            Lantern(peak, Mathf.Min(radius * .46f, .65f));
        }

        private static void Add(Dictionary<int,List<int>> lines,int line,int cell)
        {
            if(!lines.TryGetValue(line,out var spans))lines.Add(line,spans=new List<int>());
            spans.Add(cell);
        }

        private void Lantern(Vector3 point,float size)
        {
            void Tier(float y,float height,float r,float end,Finish color)
                => mesh.Lathe(point+Vector3.up*(y*size),height*size,r*size,end*size,color,8);
            Tier(-.045f,.17f,.8f,.68f,Teal);
            Tier(.125f,.06f,.7f,.7f,Gold);
            Tier(.185f,.46f,.53f,.53f,Graphite);
            for (int i=0;i<8;i++)
            {
                float angle = Mathf.PI*i/4;
                var foot = point + new Vector3(.56f*Mathf.Cos(angle),.185f,.56f*Mathf.Sin(angle))*size;
                mesh.Beam(foot,foot+Vector3.up*(.46f*size),.075f*size,.075f*size,Brass);
            }
            Tier(.645f,.08f,.77f,.77f,Brass);
            Tier(.725f,.25f,.8f,.47f,Patina);
            Tier(.975f,.42f,.47f,.15f,Teal);
            Tier(1.395f,.13f,.19f,.15f,Gold);
            Tier(1.525f,.49f,.12f,.012f,Brass);
        }
    }
}
