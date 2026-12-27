using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace Mythologicum
{
    public enum SceneryKind { Decoration,Tree,Rock,Gravestone,Scarecrow }
    [Serializable] public sealed class SavedSceneryAnchor {public SceneryKind kind;public Vector2Int cell,vertex;}
    public readonly struct SceneryAnchor
    {
        public Vector2Int Cell {get;}
        public Vector2Int Vertex {get;}
        public bool AtVertex {get;}
        public SceneryAnchor(Vector2Int cell){Cell=cell;Vertex=default;AtVertex=false;}
        public SceneryAnchor(Vector2Int cell,Vector2Int vertex){Cell=cell;Vertex=vertex;AtVertex=true;}
        public bool Valid(SquareBuildGrid grid)=>grid.Contains(Cell)&&(!AtVertex||Vertex.x>=Cell.x&&Vertex.x<=Cell.x+1&&Vertex.y>=Cell.y&&Vertex.y<=Cell.y+1);
        public Vector3 Position(SquareBuildGrid grid)
        {
            if(!AtVertex)return grid.CellCenter(Cell);
            var p=grid.Origin+new Vector3(Vertex.x*grid.CellSize,0,Vertex.y*grid.CellSize);p.y=grid.GroundHeightInCell(Cell,Vertex.x,Vertex.y);return p;
        }
    }
    public sealed class SceneryAnchorRegistry
    {
        private readonly Dictionary<(SceneryKind,Vector2Int),SceneryAnchor> anchors=new Dictionary<(SceneryKind,Vector2Int),SceneryAnchor>();
        private readonly HashSet<Vector2Int> vertices=new HashSet<Vector2Int>();
        // Only constructed scenery has a stable perch. Biome scatter is purely visual.
        private readonly Dictionary<Vector2Int,float> stoneTops = new Dictionary<Vector2Int,float>();
        internal IReadOnlyDictionary<Vector2Int,float> StoneTops => stoneTops;
        internal void SetStoneTop(Vector2Int cell, float height) => stoneTops[cell] = height;
        public SceneryAnchor Get(SceneryKind kind,Vector2Int cell)=>anchors.TryGetValue((kind,cell),out var anchor)?anchor:new SceneryAnchor(cell);
        public bool Available(SceneryAnchor anchor){if(anchor.AtVertex&&vertices.Contains(anchor.Vertex))return false;for(int i=0;i<5;i++)if(anchors.ContainsKey(((SceneryKind)i,anchor.Cell)))return false;return true;}
        public void Add(SceneryKind kind,SceneryAnchor anchor){anchors.Add((kind,anchor.Cell),anchor);if(anchor.AtVertex)vertices.Add(anchor.Vertex);}
        public void Remove(SceneryKind kind,Vector2Int cell)
        {
            if (!anchors.TryGetValue((kind,cell),out var anchor)) return;
            if (anchor.AtVertex) vertices.Remove(anchor.Vertex);
            if (kind == SceneryKind.Rock || kind == SceneryKind.Gravestone) stoneTops.Remove(cell);
            anchors.Remove((kind,cell));
        }
        public bool HasCornerAt(Vector2Int cell){if(vertices.Count==0)return false;for(int i=0;i<5;i++)if(anchors.TryGetValue(((SceneryKind)i,cell),out var anchor)&&anchor.AtVertex)return true;return false;}
        public Vector3 ResourcePosition(SquareBuildGrid grid,Vector2Int cell)
        {
            if(vertices.Count>0)for(int i=0;i<5;i++)if(anchors.TryGetValue(((SceneryKind)i,cell),out var anchor)&&anchor.AtVertex)
            {
                var point=anchor.Position(grid);var inward=grid.CellCenter(cell)-point;inward.y=0;
                // Keep resource approaches just inside their habitat bookkeeping cell.
                return point+inward.normalized*.08f;
            }
            return grid.CellCenter(cell);
        }
        public List<SavedSceneryAnchor> Capture(){var result=new List<SavedSceneryAnchor>();foreach(var item in anchors)if(item.Value.AtVertex)result.Add(new SavedSceneryAnchor{kind=item.Key.Item1,cell=item.Key.Item2,vertex=item.Value.Vertex});return result;}
    }
    public sealed partial class SquareBuildGrid
    {
        public SceneryAnchorRegistry Scenery {get;}=new SceneryAnchorRegistry();
    }
    public static class SceneryPlacement
    {
        public static SceneryAnchor Snap(SquareBuildGrid grid,Vector3 point,Func<SceneryAnchor,bool> allowed)
        {
            var cell=grid.WorldToCell(point);var center=new SceneryAnchor(cell);
            var local=(point-grid.Origin)/grid.CellSize;var vertex=new Vector2Int(Mathf.RoundToInt(local.x),Mathf.RoundToInt(local.z));
            float vx=vertex.x-local.x,vz=vertex.y-local.z,cx=cell.x+.5f-local.x,cz=cell.y+.5f-local.z;
            if(cx*cx+cz*cz<=vx*vx+vz*vz)return center;
            // Choose an adjacent free habitat cell; path occupancy itself stays intact.
            var candidate=new SceneryAnchor(cell,vertex);if(candidate.Valid(grid)&&allowed(candidate))return candidate;
            for(int z=vertex.y-1;z<=vertex.y;z++)for(int x=vertex.x-1;x<=vertex.x;x++)
            {var next=new SceneryAnchor(new Vector2Int(x,z),vertex);if(next.Valid(grid)&&allowed(next))return next;}
            return candidate;
        }
        public static bool Clear(SquareBuildGrid grid,SceneryAnchor anchor,Vector3 size,int rotation=0)
        {
            if(!anchor.Valid(grid)||!grid.Scenery.Available(anchor))return false;
            return !Physics.CheckBox(anchor.Position(grid)+Vector3.up*(size.y*.5f+.01f),size*.5f,Quaternion.Euler(0,-90*rotation,0),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }
        public static SceneryAnchor Saved(ParkSaveData data,SceneryKind kind,Vector2Int cell)
        {if(data.sceneryAnchors!=null)foreach(var anchor in data.sceneryAnchors)if(anchor.kind==kind&&anchor.cell==cell)return new SceneryAnchor(cell,anchor.vertex);return new SceneryAnchor(cell);}
        public static void Validate(ParkSaveData data,SquareBuildGrid grid)
        {
            var keys=new HashSet<(SceneryKind,Vector2Int)>();var vertices=new HashSet<Vector2Int>();
            if(data.sceneryAnchors==null)return;
            foreach(var item in data.sceneryAnchors)
            {
                bool exists=item!=null&&(item.kind==SceneryKind.Tree?data.trees?.Contains(item.cell)==true:item.kind==SceneryKind.Gravestone?data.graves?.Contains(item.cell)==true
                    :item.kind==SceneryKind.Rock?data.rocks?.Contains(item.cell)==true:item.kind==SceneryKind.Scarecrow?data.scarecrows?.Contains(item.cell)==true
                    :item.kind==SceneryKind.Decoration&&data.decorations?.Exists(d=>d!=null&&d.cell==item.cell)==true);
                if(!exists||!Enum.IsDefined(typeof(SceneryKind),item.kind)||!new SceneryAnchor(item.cell,item.vertex).Valid(grid)||!keys.Add((item.kind,item.cell))||!vertices.Add(item.vertex))
                    throw new InvalidDataException(Loc.Text("scenery.save.invalid_anchor"));
            }
        }
    }
}
