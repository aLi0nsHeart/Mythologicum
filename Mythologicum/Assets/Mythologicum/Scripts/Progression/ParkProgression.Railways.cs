using System;
using System.Collections.Generic;
using System.IO;
namespace Mythologicum
{
    public readonly struct ExpeditionRailTiming
    {
        public readonly float travelSeconds, headwaySeconds;
        public ExpeditionRailTiming(float travelSeconds,float headwaySeconds){this.travelSeconds=travelSeconds;this.headwaySeconds=headwaySeconds;}
    }
    public sealed partial class ParkProgression
    {
        public Func<ParkBuildingRecord,ExpeditionRailTiming> RailwayTiming {get;set;}
        public event Action<ExpeditionMission> ExpeditionLaunched, ExpeditionArrived;
        public bool RailwayInUse(ParkBuildingRecord home)
        {foreach(var mission in missions)if(mission.railTravelSeconds>0&&mission.RailHome==home)return true;return false;}
        public float PlannedMissionSeconds(ParkBuildingRecord home,ExpeditionDifficulty difficulty)=>PlanRailJourney(home,difficulty).duration;
        private (float duration,float travelSeconds,float departureDelay) PlanRailJourney(ParkBuildingRecord home,ExpeditionDifficulty difficulty)
        {
            float duration=MissionSeconds(difficulty);var timing=RailwayTiming?.Invoke(home)??default;
            float travel=Finite(timing.travelSeconds)?Math.Max(0,Math.Min(timing.travelSeconds,duration*.4f)):0;
            if(travel<=0)return(duration,0,0);
            float headway=Finite(timing.headwaySeconds)?Math.Max(0,Math.Min(duration,timing.headwaySeconds)):0,delay=0;
            foreach(var other in missions)if(other.railTravelSeconds>0&&other.RailHome==home)
                delay=Math.Max(delay,other.railDepartureDelay-(other.duration-other.remaining)+headway);
            duration+=delay;
            // Reserve a non-overlapping arrival slot too. Repeated passes handle any mission-list order.
            for(int pass=0;pass<=missions.Count;pass++) {
                bool changed=false;
                foreach(var other in missions)if(other.railTravelSeconds>0&&other.RailHome==home&&Math.Abs(duration-other.remaining)<headway)
                {duration=other.remaining+headway;changed=true;}
                if(!changed)break;
            }
            return(duration,travel,delay);
        }
        private static int RailStationIndex(IReadOnlyList<ParkBuildingRecord> records,ParkBuildingRecord home)
        {for(int i=0;i<records.Count;i++)if(records[i]==home)return i;throw new InvalidOperationException("An active railway expedition lost its station.");}
        private static void ValidateRailJourney(ExpeditionMission mission,IReadOnlyList<ParkBuildingRecord> records)
        {
            if(mission==null)return; // The ordinary mission validator reports this.
            if(!Finite(mission.railTravelSeconds)||!Finite(mission.railDepartureDelay)||mission.railTravelSeconds<0||mission.railDepartureDelay<0
                ||mission.railTravelSeconds>0&&(mission.railStation<0||mission.railStation>=records.Count
                    ||records[mission.railStation].Footprint.Definition.kind!=BuildingKind.ExpeditionCentre
                    ||mission.railDepartureDelay+mission.railTravelSeconds*2>mission.duration+.001f)
                ||mission.railTravelSeconds==0&&mission.railDepartureDelay!=0)
                throw new InvalidDataException(Loc.Text("railway.save.invalid"));
        }
    }
}
