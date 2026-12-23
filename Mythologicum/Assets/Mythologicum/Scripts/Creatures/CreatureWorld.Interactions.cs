using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        public InteractionSpots Interactions {get;}=new InteractionSpots();
        public ActorRecoverySettings RecoverySettings => simulation.actorRecovery ?? (simulation.actorRecovery = new ActorRecoverySettings());
        public InteractionSpotSettings InteractionSettings=>simulation.interactionSpots??(simulation.interactionSpots=new InteractionSpotSettings());
        private float interactionCleanupAfter;
        public bool InteractionPositionClear(CreatureAgent actor,Vector3 anchor,Vector3 point)
        {
            var profile=TravelProfile(actor);
            return movementGeometry.CanStand(profile,point)
                &&!movementGeometry.SweepFence(profile,anchor,point,profile.Radius,out _,out _,out _)
                &&movementGeometry.ClearMotion(profile,anchor,point,profile.Radius,IsSwimming(actor));
        }
        public bool ReserveInteraction(CreatureAgent actor,InteractionKind kind,Vector2Int source,Vector3 anchor,Vector3 point,CreatureAgent target=null)
            =>Interactions.Reserve(actor,new InteractionSpots.Spot {Kind=kind,Source=source,Anchor=anchor,Position=point,
                Radius=CrowdAvoidance.Radius(actor),Target=target},InteractionSettings,time);
        private bool TryResourceSpot(CreatureAgent actor,InteractionKind kind,Vector2Int source,Vector3 anchor,float radius,out Vector3 point)
        {
            if(Interactions.TryGet(actor,kind,time,out var existing)&&existing.Source==source
                &&(existing.Anchor-anchor).sqrMagnitude<InteractionSettings.movingTargetTolerance*InteractionSettings.movingTargetTolerance
                &&InteractionPositionClear(actor,anchor,existing.Position)&&ReserveInteraction(actor,kind,source,anchor,existing.Position))
            {point=existing.Position;return true;}
            int count=radius<.001f?1:Mathf.Clamp(InteractionSettings.candidateCount,4,24);
            var toward=actor.transform.position-anchor;toward.y=0;
            float start=toward.sqrMagnitude>.001f?Mathf.Atan2(toward.z,toward.x):0;
            for(int i=0;i<count;i++) {
                // Water slots stay in their authored approach area; plants use a ring beside their foliage.
                float angle=start+i*Mathf.PI*2/count;
                point=anchor+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius;
                point=ProjectAquaticPosition(actor,point);
                if(!InteractionPositionClear(actor,anchor,point)||MovementGoalBlocked(actor,point))continue;
                if(ReserveInteraction(actor,kind,source,anchor,point))return true;
            }
            point=default;return false;
        }
        private bool InteractionReached(CreatureAgent actor,Vector3 point)=>HorizontalDistance(actor.transform.position,point)
            <=Mathf.Max(simulation.navigationArrivalDistance,InteractionSettings.arrivalDistance)&&actor.MovementWaypointCount==0;
        private void RefreshInteractions()
        {if(time>=interactionCleanupAfter){interactionCleanupAfter=time+1;Interactions.Cleanup(time);}}
    }
}
