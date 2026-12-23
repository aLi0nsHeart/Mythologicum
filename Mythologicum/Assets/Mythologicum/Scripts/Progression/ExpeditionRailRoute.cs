using System;
using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    /// <summary>Two separate routes through the city street network, independent of park navigation.</summary>
    public sealed class ExpeditionRailRoute
    {
        public readonly Vector3 Origin,Outward,Right;
        // Both lines have the same number of samples, each spaced uniformly along its own length.
        public Vector3[] Points=>lines[0];
        public float[] Distances=>distances[0];
        public float Length=>LengthFor(0);
        public int SampleCount=>lines[0].Length;
        private readonly Vector3[][] lines=new Vector3[2][];
        private readonly float[][] distances=new float[2][];
        public float LengthFor(int lane)=>distances[lane][distances[lane].Length-1];
        public float Distance(int index,int lane)=>distances[lane][index];
        public static bool TryFrame(SquareBuildGrid grid,BuildingFootprint footprint,out Vector3 origin,out Vector3 outward,out Vector3 right)
        {
            origin=outward=right=default;
            if(!grid.CityPark||footprint.Definition.kind!=BuildingKind.ExpeditionCentre||!grid.BoundaryEntrance(footprint))return false;
            outward=Quaternion.Euler(0,-90*footprint.Rotation,0)*Vector3.forward;right=Vector3.Cross(Vector3.up,outward);
            origin=footprint.Center(grid)+outward*(footprint.Definition.depth*grid.CellSize*.5f);
            origin.y=grid.Origin.y+(grid.Terrain?.Node(0,0)??UrbanParkDefinition.Current.borderHeight)+.14f;
            return true;
        }
        public ExpeditionRailRoute(SquareBuildGrid grid,BuildingFootprint footprint,ExpeditionRailwayDefinition settings)
        {
            if(!TryFrame(grid,footprint,out Origin,out Outward,out Right))throw new ArgumentException("Railways require a boundary expedition centre.");
            var streets=new UrbanCityStreets(grid,UrbanParkDefinition.Current);
            int homeSide=Outward.z<-.5f?0:Outward.x>.5f?1:Outward.z>.5f?2:3;
            var relative=Origin-grid.Origin;
            float coordinate=homeSide==0?relative.x:homeSide==1?relative.z:homeSide==2?streets.Extent(true)-relative.x:streets.Extent(false)-relative.z;
            var reserved=new (int side,float coordinate)[streets.Rows];
            var raw=new List<Vector3>[2];
            float separation=Mathf.Max(2,settings.laneSeparation);
            float radius=Mathf.Min(Mathf.Max(2,settings.turnRadius),Mathf.Max(2,UrbanParkDefinition.Current.pavementWidth+UrbanParkDefinition.Current.roadWidth*.5f-1));
            float segment=Mathf.Max(.5f,settings.segmentLength);
            for(int lane=0;lane<2;lane++) {
                int preference=lane==0?1:-1,side=homeSide;float across=coordinate+preference*separation*.5f;
                var corners=new List<Vector3>();
                Vector3 Level(Vector3 p){p.y=Origin.y;return p;}
                corners.Add(Origin-Right*(preference*separation*.5f)-Outward*Mathf.Max(0,settings.stationInset));
                corners.Add(Level(streets.StreetPoint(side,across,streets.Boulevard(0))));
                for(int row=0;row<streets.Rows;row++) {
                    float perimeter=streets.Perimeter(row),start=streets.StreetPosition(side,across,row);
                    float best=float.PositiveInfinity,travel=0;int selectedSide=0;float selected=0;
                    for(int candidateSide=0;candidateSide<4;candidateSide++)
                        foreach(float crossing in streets.Crossings(candidateSide,0,streets.SideLength(candidateSide),row)) {
                            // Corner blocks from the adjacent side must also stay clear.
                            if(crossing<streets.StreetWidth*.5f+2||crossing>streets.SideLength(candidateSide)-streets.StreetWidth*.5f-2)continue;
                            if(lane==1&&reserved[row].side==candidateSide&&Mathf.Abs(reserved[row].coordinate-crossing)<.01f)continue;
                            float target=streets.StreetPosition(candidateSide,crossing,row);
                            float clockwise=Mathf.Repeat(target-start,perimeter),counter=Mathf.Repeat(start-target,perimeter);
                            int direction=row==0?preference:clockwise<counter?1:-1;
                            if(Mathf.Abs(clockwise-counter)<.01f)direction=preference;
                            float distance=direction>0?clockwise:counter;
                            if(distance<radius*2.1f)continue;
                            float score=distance+(direction==preference?0:.001f);
                            if(score>=best)continue;
                            best=score;travel=distance*direction;selectedSide=candidateSide;selected=crossing;
                        }
                    if(float.IsPositiveInfinity(best))throw new InvalidOperationException("City street plan has no usable railway connection.");
                    if(lane==0)reserved[row]=(selectedSide,selected);
                    // Walk the ring road, inserting its corners if the next connection is on another side.
                    var bends=new List<float>();
                    for(int corner=0;corner<4;corner++) {
                        float position=streets.SideStart(corner,row);
                        float distance=travel>0?Mathf.Repeat(position-start,perimeter):-Mathf.Repeat(start-position,perimeter);
                        if(Mathf.Abs(distance)>.01f&&Mathf.Abs(distance)<Mathf.Abs(travel)-.01f)bends.Add(distance);
                    }
                    bends.Sort((a,b)=>Mathf.Abs(a).CompareTo(Mathf.Abs(b)));
                    foreach(float bend in bends)corners.Add(Level(streets.PerimeterPoint(start+bend,row)));
                    corners.Add(Level(streets.StreetPoint(selectedSide,selected,streets.Boulevard(row))));
                    corners.Add(Level(streets.StreetPoint(selectedSide,selected,streets.Boulevard(row+1))));
                    side=selectedSide;across=selected;
                }
                corners.Add(Level(streets.StreetPoint(side,across,Mathf.Max(settings.minimumTrackLength,streets.CityDepth+60))));
                raw[lane]=Round(corners,radius,segment);
            }
            // A common normalized sample index lets one mesh reveal both independently sized routes.
            int samples=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(PathLength(raw[0]),PathLength(raw[1]))/segment),16,4096);
            for(int lane=0;lane<2;lane++) {
                var input=raw[lane];var lengths=new float[input.Count];
                for(int i=1;i<input.Count;i++)lengths[i]=lengths[i-1]+Vector3.Distance(input[i-1],input[i]);
                lines[lane]=new Vector3[samples+1];distances[lane]=new float[samples+1];int at=0;
                for(int i=0;i<=samples;i++) {
                    float distance=lengths[lengths.Length-1]*i/samples;
                    while(at<input.Count-2&&lengths[at+1]<distance)at++;
                    lines[lane][i]=Vector3.Lerp(input[at],input[at+1],Mathf.InverseLerp(lengths[at],lengths[at+1],distance));
                    if(i>0)distances[lane][i]=distances[lane][i-1]+Vector3.Distance(lines[lane][i-1],lines[lane][i]);
                }
            }
        }
        private static float PathLength(List<Vector3> points)
        {float length=0;for(int i=1;i<points.Count;i++)length+=Vector3.Distance(points[i-1],points[i]);return length;}
        private static List<Vector3> Round(List<Vector3> corners,float radius,float segment)
        {
            var result=new List<Vector3>();
            void Add(Vector3 p){if(result.Count==0||(result[result.Count-1]-p).sqrMagnitude>.000001f)result.Add(p);}
            void Line(Vector3 a,Vector3 b){int count=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/segment));for(int i=0;i<=count;i++)Add(Vector3.Lerp(a,b,i/(float)count));}
            var previous=corners[0];
            for(int i=1;i<corners.Count-1;i++) {
                var a=corners[i-1];var b=corners[i];var c=corners[i+1];
                if(Vector3.Dot((b-a).normalized,(c-b).normalized)>.999f){Line(previous,b);previous=b;continue;}
                float r=Mathf.Min(radius,Mathf.Min(Vector3.Distance(a,b),Vector3.Distance(b,c))*.45f);
                var entry=b+(a-b).normalized*r;var exit=b+(c-b).normalized*r;
                Line(previous,entry);int count=Mathf.Max(8,Mathf.CeilToInt(r*2/segment));
                for(int n=1;n<=count;n++){float t=n/(float)count;Add((1-t)*(1-t)*entry+2*(1-t)*t*b+t*t*exit);}
                previous=exit;
            }
            Line(previous,corners[corners.Count-1]);return result;
        }
        public Vector3 Point(int index,int lane)=>lines[lane][index];
        public Vector3 Position(float progress,int lane,out Vector3 forward)
        {
            var length=distances[lane];float distance=Mathf.Clamp01(progress)*LengthFor(lane);int index=Array.BinarySearch(length,distance);
            if(index<0)index=~index-1;index=Mathf.Clamp(index,0,SampleCount-2);
            float t=Mathf.InverseLerp(length[index],length[index+1],distance);
            var a=Point(index,lane);var b=Point(index+1,lane);
            forward=Vector3.Lerp((b-Point(Mathf.Max(0,index-1),lane)).normalized,
                (Point(Mathf.Min(SampleCount-1,index+2),lane)-a).normalized,t).normalized;
            return Vector3.Lerp(a,b,t);
        }
    }
}