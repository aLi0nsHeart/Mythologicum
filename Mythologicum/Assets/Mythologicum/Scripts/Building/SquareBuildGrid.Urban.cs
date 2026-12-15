using UnityEngine;
namespace Mythologicum
{
    public sealed partial class SquareBuildGrid
    {
        public bool CityPark {get;set;}
        public bool CityBorderNode(int x,int z)=>CityPark&&Mathf.Min(Mathf.Min(x,z),Mathf.Min(Width-x,Depth-z))<=UrbanParkDefinition.Current.flatBorderCells;
        public bool OnMapEdge(Vector2Int cell)=>cell.x==0||cell.y==0||cell.x==Width-1||cell.y==Depth-1;
        public bool BoundaryEntrance(BuildingFootprint footprint)
        {
            if(!CityPark)return true;
            return footprint.Rotation==0&&footprint.Anchor.y+footprint.Depth==Depth
                ||footprint.Rotation==1&&footprint.Anchor.x==0
                ||footprint.Rotation==2&&footprint.Anchor.y==0
                ||footprint.Rotation==3&&footprint.Anchor.x+footprint.Width==Width;
        }
        public BuildingFootprint SnapEntrance(BuildingDefinition definition,Vector3 point)
        {
            var cell=WorldToCell(point);float[] distance={Depth-cell.y,cell.x,cell.y,Width-cell.x};int side=0;
            for(int i=1;i<4;i++)if(distance[i]<distance[side])side=i;
            int width=side%2==0?definition.width:definition.depth,depth=side%2==0?definition.depth:definition.width;
            var anchor=new Vector2Int(Mathf.Clamp(cell.x-width/2,1,Mathf.Max(1,Width-width-1)),Mathf.Clamp(cell.y-depth/2,1,Mathf.Max(1,Depth-depth-1)));
            if(side==0)anchor.y=Depth-depth;else if(side==1)anchor.x=0;else if(side==2)anchor.y=0;else anchor.x=Width-width;
            return new BuildingFootprint(definition,anchor,side);
        }
    }
}
