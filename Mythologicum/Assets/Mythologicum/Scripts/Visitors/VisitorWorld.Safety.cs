using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    public sealed partial class VisitorWorld
    {
        public bool AlarmActive {get;private set;}
        public ParkProgression SafetyProgression {get;set;}
        public bool CanActivateAlarm=>SafetyProgression?.ParkAlarmUnlocked==true;
        public int ShelteredVisitors {get {int total=0;foreach(var guest in visitors)if(guest.SafetyShelter!=null)total++;return total;}}
        public int BunkerOccupancy(ParkBuildingRecord bunker)
        {int count=0;foreach(var guest in visitors)if(guest.SafetyShelter==bunker||guest.EvacuationTarget==bunker)count++;return count;}
        public bool SetParkAlarm(bool enabled)
        {
            if(enabled&&!CanActivateAlarm)return false;
            if(AlarmActive==enabled)return true;
            AlarmActive=enabled;
            foreach(var guest in visitors)
            {
                if(!enabled)ReleaseSafetyShelter(guest);
                else {CancelLure(guest);InterruptAttraction(guest);}
                guest.EvacuationTarget=null;guest.DecisionTimer=0;
                if(guest.Attraction==null&&guest.Actor.CapturedBy==null){guest.Actor.Route.Clear();guest.Actor.Goal=null;}
            }
            return true;
        }
        internal void RestoreSafetyShelter(VisitorAgent guest,ParkBuildingRecord bunker)
        {
            if(!AlarmActive||bunker==null||!buildings.Contains(bunker)||bunker.Footprint.Definition.kind!=BuildingKind.Bunker)return;
            guest.SafetyShelter=guest.EvacuationTarget=bunker;guest.Actor.Cell=bunker.Footprint.AccessCell;
            guest.Actor.Route.Clear();guest.Actor.Goal=null;
            creatures.SetSafetySheltered(guest.Actor,true);
            SetActivity(guest,VisitorActivity.Sheltered,"security.visitor.sheltered");
        }
        private bool HandleSafetyShelter(VisitorAgent guest)
        {
            if(guest.SafetyShelter==null)return false;
            if(AlarmActive&&buildings.Contains(guest.SafetyShelter))return true;
            ReleaseSafetyShelter(guest);return false;
        }
        private void ReleaseSafetyShelter(VisitorAgent guest)
        {
            bool evacuated=guest.SafetyShelter!=null||guest.Activity==VisitorActivity.Evacuating||guest.Activity==VisitorActivity.Sheltered;
            if(guest.SafetyShelter!=null)
            {
                guest.Actor.Cell=guest.SafetyShelter.Footprint.AccessCell;
                guest.Actor.transform.position=Position(guest.Actor,guest.Actor.Cell);
                creatures.SetSafetySheltered(guest.Actor,false);
            }
            guest.SafetyShelter=guest.EvacuationTarget=null;guest.DecisionTimer=0;
            if(evacuated){guest.Panicked=false;SetActivity(guest,VisitorActivity.Arriving,"security.visitor.all_clear");}
        }
        private bool TickEvacuation(VisitorAgent guest,float dt)
        {
            CancelLure(guest);if(guest.Attraction?.Interrupted!=true)InterruptAttraction(guest);ReleaseService(guest);
            // Guests inside rides/rooms must use their real exit transition first.
            if(guest.Attraction!=null){TickAttraction(guest);Move(guest,dt);creatures.RefreshExternal(guest.Actor);return true;}
            var actor=guest.Actor;
            if(guest.EvacuationTarget!=null&&(!buildings.Contains(guest.EvacuationTarget)||!guest.EvacuationTarget.IsOpen))
            {guest.EvacuationTarget=null;actor.Route.Clear();actor.Goal=null;guest.DecisionTimer=0;}
            if(guest.DecisionTimer<=0||guest.Activity!=VisitorActivity.Evacuating)
            {
                guest.DecisionTimer=Mathf.Max(.1f,Definition.decisionInterval);
                if(actor.Route.Count==0||guest.EvacuationTarget==null)
                {
                    var target=ChooseEvacuationTarget(guest,out bool ground);
                    guest.EvacuationTarget=target;
                    if(target==null||!SetRoute(guest,target.Footprint.AccessCell,ground))
                    {SetActivity(guest,VisitorActivity.Stranded,"security.visitor.no_safe_route");return true;}
                }
            }
            SetActivity(guest,VisitorActivity.Evacuating,"security.visitor.evacuating");Move(guest,dt);
            var destination=guest.EvacuationTarget;
            if(destination!=null&&actor.Route.Count==0&&actor.Cell==destination.Footprint.AccessCell)
            {
                if(destination.Footprint.Definition.kind==BuildingKind.Bunker)RestoreSafetyShelter(guest,destination);
                else
                {visitors.Remove(guest);DepartedCount++;Reputation.ReportDeparture(guest.Mood.Satisfaction);creatures.RemoveExternal(actor);return true;}
            }
            if(actor.Alive&&guest.SafetyShelter==null)creatures.RefreshExternal(actor);
            return true;
        }
        private ParkBuildingRecord ChooseEvacuationTarget(VisitorAgent guest,out bool ground)
        {
            ParkBuildingRecord best=null;int length=int.MaxValue;ground=false;
            var from=guest.Actor.Route.Count>0?guest.Actor.Route[0]:guest.Actor.Cell;
            foreach(var building in buildings.Records)
            {
                var kind=building.Footprint.Definition.kind;
                if(!building.IsOpen||(kind!=BuildingKind.ParkEntrance&&kind!=BuildingKind.Bunker))continue;
                if(kind==BuildingKind.Bunker&&guest.EvacuationTarget!=building&&BunkerOccupancy(building)>=building.Footprint.Definition.bunkerCapacity)continue;
                bool offPath=false;var route=navigation.FindPath(from,building.Footprint.AccessCell);
                if(route.Count==0){offPath=true;route=navigation.FindPath(from,building.Footprint.AccessCell,true);}
                if(route.Count==0||route.Count>=length)continue;
                best=building;length=route.Count;ground=offPath;
            }
            return best;
        }
    }
}
