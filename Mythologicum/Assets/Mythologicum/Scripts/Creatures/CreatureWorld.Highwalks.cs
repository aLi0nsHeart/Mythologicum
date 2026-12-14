using System.Collections.Generic;
using UnityEngine;
namespace Mythologicum
{
    internal sealed class HighwalkHuntState
    {
        internal SavedHighwalk Record;
        internal Vector3 Support,Origin;
        internal int Phase;
        internal float Elapsed,RefreshAfter;
        internal Vector2Int TargetCell;
        internal List<Vector3> Route=new List<Vector3>();
    }
    public sealed partial class CreatureWorld
    {
        private SavedHighwalk HighwalkOf(CreatureAgent actor)
        {
            if(actor==null||grid.Highwalks.Records.Count==0)return null;
            var record=grid.Highwalks.At(grid.WorldToCell(actor.transform.position));
            return record!=null&&actor.transform.position.y>=record.level+actor.Definition.bodyScale.y-.5f?record:null;
        }
        private bool CanReachHighwalk(CreatureAgent actor)=>FlightEnabled(actor)||actor.Definition.canClimbWoodenFences;
        public bool HighwalkThreatRelevant(CreatureAgent visitor,CreatureAgent threat)=>HighwalkOf(visitor)==null||CanReachHighwalk(threat);
        private bool ElevatedContactAllowed(CreatureAgent attacker,CreatureAgent target)
        {
            if(HighwalkOf(target)!=null||attacker.HighwalkHunt?.Phase==2)
                return CanReachHighwalk(attacker)&&Vector3.Distance(attacker.transform.position,target.transform.position)<=attacker.Definition.interactionRange;
            return Mathf.Abs(target.Elevation)<=.01f&&Mathf.Abs(attacker.Elevation)<=.01f;
        }
        private bool TryStartHighwalkHunt(CreatureAgent actor)
        {
            if(actor.HighwalkHunt!=null)return true;
            if(FlightEnabled(actor)||!actor.Definition.canClimbWoodenFences||!actor.Definition.HuntsPrey)return false;
            CreatureAgent closest=null;float nearest=float.MaxValue;
            foreach(var prey in agents)
                if(prey!=actor&&prey.Alive&&(actor.Definition.EdiblePreyTags&prey.Definition.tags)!=0&&prey.CapturedBy==null&&CanSee(actor,prey,actor.Definition.visionRange))
                {float distance=(prey.transform.position-actor.transform.position).sqrMagnitude;if(distance<nearest){nearest=distance;closest=prey;}}
            var record=HighwalkOf(closest);if(record==null)return false;
            var support=grid.Highwalks.GroundSupport(record,actor.transform.position,actor.Definition.bodyScale.y);
            if(!SetGoal(actor,support))return false;
            actor.Prey=closest;actor.HighwalkHunt=new HighwalkHuntState{Record=record,Support=support};actor.Activity=CreatureActivity.Hunting;return true;
        }
        private bool TickHighwalkHunt(CreatureAgent actor,float dt)
        {
            var state=actor.HighwalkHunt;if(state==null)return false;
            var prey=actor.Prey;
            bool valid=prey!=null&&prey.CarriedBy==null&&!prey.SafetySheltered&&!prey.PredatorDeterrent&&grid.Highwalks.At(grid.WorldToCell(state.Support))==state.Record
                &&(!prey.Alive||HighwalkOf(prey)==state.Record)&&actor.NoiseFearRate<=0;
            if(state.Phase==0)
            {
                if(!valid||actor.Activity!=CreatureActivity.Hunting){actor.HighwalkHunt=null;return false;}
                if(HorizontalDistance(actor.transform.position,state.Support)>Mathf.Max(.3f,actor.Definition.interactionRange*.5f))return false;
                actor.ClearMovementPath();actor.Goal=null;state.Phase=1;state.Origin=actor.transform.position;state.Elapsed=0;
            }
            if(!valid&&state.Phase!=3){state.Phase=3;state.Origin=actor.transform.position;state.Elapsed=0;}
            if(state.Phase==1||state.Phase==3)
            {
                state.Elapsed+=dt;var target=state.Phase==1?new Vector3(state.Support.x,state.Record.level+actor.Definition.bodyScale.y,state.Support.z)
                    :grid.ActorPosition(grid.WorldToCell(actor.transform.position),actor.Definition.bodyScale.y);
                actor.Activity=state.Phase==1?CreatureActivity.ClimbingHighwalk:CreatureActivity.DescendingHighwalk;
                actor.transform.position=Vector3.Lerp(state.Origin,target,Mathf.SmoothStep(0,1,state.Elapsed/Mathf.Max(.1f,HighwalkDefinition.Current.creatureClimbSeconds)));
                actor.Cell=grid.WorldToCell(actor.transform.position);actor.Elevation=Mathf.Max(0,actor.transform.position.y-grid.ActorPosition(actor.Cell,actor.Definition.bodyScale.y).y);
                if(state.Elapsed>=HighwalkDefinition.Current.creatureClimbSeconds)
                {
                    if(state.Phase==3){actor.HighwalkHunt=null;actor.Elevation=0;ReleaseClaim(actor);actor.Activity=CreatureActivity.Searching;actor.DecisionTimer=0;}
                    else {state.Phase=2;state.RefreshAfter=0;actor.Activity=CreatureActivity.Hunting;}
                }
                return true;
            }
            if(CanInteract(actor,prey))
            {actor.Motion.Velocity=Vector3.zero;Feed(actor,dt);return true;}
            var targetCell=grid.WorldToCell(prey.transform.position);
            if(state.Route.Count==0||time>=state.RefreshAfter&&targetCell!=state.TargetCell)
            {
                state.Route=grid.Highwalks.DeckRoute(state.Record,actor.transform.position,prey.transform.position,actor.Definition.bodyScale.y);
                state.TargetCell=targetCell;state.RefreshAfter=time+actor.Definition.Locomotion.pursuitRefreshSeconds;
            }
            else state.Route[state.Route.Count-1]=new Vector3(prey.transform.position.x,state.Record.level+actor.Definition.bodyScale.y,prey.transform.position.z);
            while(state.Route.Count>0&&Vector3.Distance(actor.transform.position,state.Route[0])<.15f)state.Route.RemoveAt(0);
            if(state.Route.Count>0)
            {
                var previous=actor.transform.position;float speed=Mathf.MoveTowards(actor.Motion.Speed,actor.Definition.runSpeed,LocomotionProfile(actor).acceleration*dt);
                actor.transform.position=Vector3.MoveTowards(previous,state.Route[0],Mathf.Max(.1f,speed)*dt);
                var direction=actor.transform.position-previous;direction.y=0;
                if(direction.sqrMagnitude>.0001f)actor.transform.rotation=Quaternion.RotateTowards(actor.transform.rotation,Quaternion.LookRotation(direction),LocomotionProfile(actor).maximumTurnDegrees*dt);
                actor.Motion.Velocity=(actor.transform.position-previous)/Mathf.Max(.001f,dt);actor.Motion.RequestedSpeed=speed;
                actor.Cell=grid.WorldToCell(actor.transform.position);actor.Elevation=Mathf.Max(0,actor.transform.position.y-grid.ActorPosition(actor.Cell,actor.Definition.bodyScale.y).y);
            }
            actor.Activity=CreatureActivity.Hunting;return true;
        }
    }
}
