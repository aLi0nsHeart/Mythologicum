using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    /// <summary>Shared, station-independent street plan used by both city blocks and expedition tracks.</summary>
    public sealed class UrbanCityStreets
    {
        public readonly struct Interval
        {
            public readonly float Start,End;
            public float Width=>End-Start;
            public float Center=>(Start+End)*.5f;
            public Interval(float start,float end){Start=start;End=end;}
        }
        private readonly SquareBuildGrid grid;
        private readonly UrbanParkDefinition settings;
        public UrbanCityStreets(SquareBuildGrid grid,UrbanParkDefinition settings){this.grid=grid;this.settings=settings;}
        public float BoulevardDepth=>settings.pavementWidth+settings.roadWidth*.5f;
        public float FirstBuildingFront=>settings.pavementWidth*2+settings.roadWidth;
        // Keep the eye on the boulevard, clear of the cornices and window trim.
        public float CameraBoundary => Mathf.Max(0, FirstBuildingFront - 1.5f);
        public float SmogEnd => Mathf.Min(settings.smogDistance, RowFront(Rows - 1) + RowDepth(Rows - 1));
        public float StreetWidth=>Mathf.Max(6,Mathf.Min(settings.crossStreetWidth,Mathf.Min(Pitch(true),Pitch(false))*.5f));
        public int Count(bool xAxis)=>Mathf.Max(1,Mathf.RoundToInt(Extent(xAxis)/Mathf.Max(24,settings.crossStreetSpacing)));
        public float Extent(bool xAxis)=>(xAxis?grid.Width:grid.Depth)*grid.CellSize;
        private float Pitch(bool xAxis)=>Extent(xAxis)/Count(xAxis);
        public int Rows=>Mathf.Clamp(settings.cityRows,1,6)+Mathf.Clamp(settings.simplifiedCityRows,0,6)+Mathf.Clamp(settings.facadeCityRows,0,8);
        public float RowScale(int row)=>row<Mathf.Clamp(settings.cityRows,1,6)?1:Mathf.Max(1,settings.distantBlockScale);
        public float RowDepth(int row)=>settings.buildingDepth*RowScale(row);
        public float RowFront(int row)
        {float front=FirstBuildingFront;for(int i=0;i<row;i++)front+=RowDepth(i)+settings.roadWidth+settings.pavementWidth*2;return front;}
        public float Boulevard(int row)=>RowFront(row)-settings.pavementWidth-settings.roadWidth*.5f;
        public float SideLength(int side)=>Extent(side%2==0);
        public Bounds CornerBounds(int side,int row,float height)
        {
            float front=RowFront(row),depth=RowDepth(row);
            var center=StreetPoint(side,-front-depth*.5f,front+depth*.5f)+Vector3.up*(height*.5f);
            return new Bounds(center,new Vector3(depth,height,depth));
        }
        public float Perimeter(int row)=>2*(Extent(true)+Extent(false)+4*Boulevard(row));
        public float SideStart(int side,int row)
        {float start=0;for(int i=0;i<side;i++)start+=SideLength(i)+2*Boulevard(row);return start;}
        public float StreetPosition(int side,float coordinate,int row)=>SideStart(side,row)+Boulevard(row)+coordinate;
        public Vector3 StreetPoint(int side,float coordinate,float depth)
        {
            float w=Extent(true),d=Extent(false);
            return grid.Origin+(side==0?new Vector3(coordinate,0,-depth):side==1?new Vector3(w+depth,0,coordinate):
                side==2?new Vector3(w-coordinate,0,d+depth):new Vector3(-depth,0,d-coordinate));
        }
        public Vector3 PerimeterPoint(float position,int row)
        {
            position=Mathf.Repeat(position,Perimeter(row));float depth=Boulevard(row);
            for(int side=0;side<4;side++) {
                float length=SideLength(side)+2*depth;
                if(position<=length||side==3)return StreetPoint(side,position-depth,depth);
                position-=length;
            }
            return default;
        }
        public float Crossing(bool xAxis,int index,int row=0)
        {
            float pitch=Pitch(xAxis);
            float jitter=(NatureGeneration.Noise(index*1.713f,xAxis ? .17f : .83f,settings.citySeed+517)*2-1)
                *Mathf.Clamp(settings.crossStreetJitter,0,.2f)*pitch;
            // Alternating half-block offsets create T junctions, while every street
            // remains straight across its own ring of buildings.
            return (index+.5f+(row%2==0?-.5f:.5f)*Mathf.Clamp(settings.crossStreetStagger,0,.5f))*pitch+jitter;
        }
        public float NearestCrossing(bool xAxis,float coordinate,int row=0)
        {
            float best=Crossing(xAxis,0,row),distance=Mathf.Abs(best-coordinate);
            for(int i=1;i<Count(xAxis);i++){float value=Crossing(xAxis,i,row),next=Mathf.Abs(value-coordinate);if(next<distance){best=value;distance=next;}}
            return best;
        }
        public List<float> Crossings(int side,float start,float end,int row=0)
        {
            bool xAxis=side%2==0,reverse=side>=2;float length=Extent(xAxis),pitch=Pitch(xAxis);
            float lo=reverse?length-end:start,hi=reverse?length-start:end;
            var result=new List<float>();
            for(int i=Mathf.FloorToInt(lo/pitch)-2;i<=Mathf.CeilToInt(hi/pitch)+2;i++){
                float value=Crossing(xAxis,i,row);result.Add(reverse?length-value:value);
            }
            result.Sort();return result;
        }
        public IEnumerable<Interval> Frontages(int side,float start,float end,float sidewalk,int row=0)
        {
            var crossings=Crossings(side,start,end,row);float margin=StreetWidth*.5f+Mathf.Max(0,sidewalk);
            for(int i=0;i<crossings.Count-1;i++){
                float a=Mathf.Max(start,crossings[i]+margin),b=Mathf.Min(end,crossings[i+1]-margin);
                if(b>a+.01f)yield return new Interval(a,b);
            }
        }
        public IEnumerable<Interval> Lots(int side,float start,float end,float nominalWidth,int row=0)
        {
            foreach(var frontage in Frontages(side,start,end,settings.pavementWidth,row)){
                if(frontage.Width<6)continue;
                int count=Mathf.Max(1,Mathf.RoundToInt(frontage.Width/Mathf.Max(6,nominalWidth)));
                float width=frontage.Width/count;
                for(int i=0;i<count;i++)yield return new Interval(frontage.Start+i*width+.25f,frontage.Start+(i+1)*width-.25f);
            }
        }
        public float CityDepth
        {
            get {
                int detailed=Mathf.Clamp(settings.cityRows,1,6),outer=Mathf.Clamp(settings.simplifiedCityRows,0,6)+Mathf.Clamp(settings.facadeCityRows,0,8);
                return FirstBuildingFront+detailed*(settings.buildingDepth+settings.roadWidth+settings.pavementWidth*2)
                    +outer*(settings.buildingDepth*Mathf.Max(1,settings.distantBlockScale)+settings.roadWidth+settings.pavementWidth*2);
            }
        }
    }
}
