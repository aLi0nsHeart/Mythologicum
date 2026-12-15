using UnityEngine;
namespace Mythologicum
{
    /// <summary>Analytical rounded rectangle on a city boulevard; no route finding or scene objects.</summary>
    public sealed class UrbanCityLoop
    {
        private static readonly Vector3[] along={Vector3.right,Vector3.forward,Vector3.left,Vector3.back};
        private static readonly Vector3[] inward={Vector3.forward,Vector3.left,Vector3.back,Vector3.right};
        private readonly UrbanCityStreets streets;
        private readonly float depth,radius,height;
        public readonly int Ring;
        public readonly float Length;
        public UrbanCityLoop(SquareBuildGrid grid,UrbanParkDefinition city,int ring,float radius,float height)
        {
            streets=new UrbanCityStreets(grid,city);Ring=Mathf.Clamp(ring,0,streets.Rows);
            depth=streets.Boulevard(Ring);this.radius=Mathf.Clamp(radius,1,Mathf.Min(depth-1,city.roadWidth*.5f+city.pavementWidth-1));this.height=height;
            Length=streets.Perimeter(Ring)-8*this.radius+2*Mathf.PI*this.radius;
        }
        public Vector3 Evaluate(float distance,out Vector3 forward)
        {
            distance=Mathf.Repeat(distance,Length);
            for(int side=0;side<4;side++) {
                float straight=streets.SideLength(side)+2*depth-2*radius;
                var start=streets.StreetPoint(side,-depth+radius,depth);start.y=height;
                if(distance<=straight){forward=along[side];return start+forward*distance;}
                distance-=straight;float arc=Mathf.PI*.5f*radius;
                if(distance<=arc||side==3) {
                    float angle=distance/radius;var center=start+along[side]*straight+inward[side]*radius;
                    forward=along[side]*Mathf.Cos(angle)+inward[side]*Mathf.Sin(angle);
                    return center+(-inward[side]*Mathf.Cos(angle)+along[side]*Mathf.Sin(angle))*radius;
                }
                distance-=arc;
            }
            forward=Vector3.right;return default;
        }
    }
}
