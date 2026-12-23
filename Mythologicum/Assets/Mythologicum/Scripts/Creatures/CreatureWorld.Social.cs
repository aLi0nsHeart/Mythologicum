using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private float SocialSpacing(CreatureAgent a,CreatureAgent b)=>CrowdAvoidance.Radius(a)+CrowdAvoidance.Radius(b)
            +Mathf.Max(.05f,Mathf.Max(a.Definition.Behaviour.socialBodyGap,b.Definition.Behaviour.socialBodyGap));
        private bool SociallyAvailable(CreatureAgent actor)=>actor!=null&&actor.Alive&&!actor.ExternallyControlled
            &&!actor.IsSedated&&actor.CarriedBy==null&&actor.CapturedBy==null&&!actor.IsUnderground
            &&actor.Activity==CreatureActivity.Resting&&actor.MovementWaypointCount==0&&!actor.Motion.Recovering
            &&!actor.WantsSleep&&Mathf.Abs(actor.Elevation)<.01f&&!actor.IsAirborne
            &&(!IsSwimming(actor)||!actor.Definition.Aquatic.continuousSwimming)
            &&actor.Vitals.Hunger<actor.Definition.huntThreshold&&actor.Vitals.Fear<actor.Definition.fleeThreshold
            &&actor.Energy.Energy>actor.Definition.sleepThreshold;
        private bool SocialStepClear(CreatureAgent actor,Vector3 position)
        {
            var profile=TravelProfile(actor);var from=actor.transform.position;
            return movementGeometry.CanStand(profile,position)
                &&!movementGeometry.SweepFence(profile,from,position,profile.Radius,out _,out _,out _)
                &&movementGeometry.ClearMotion(profile,from,position,profile.Radius,airborne:IsSwimming(actor));
        }
        private Vector3 SocialGround(CreatureAgent actor,Vector3 point)=>IsSwimming(actor)
            ? waterNavigation.Project(actor.Definition,point):grid.ProjectToGround(point,actor.Definition.bodyScale.y);
        private bool TryBeginSocializing(CreatureAgent actor)
        {
            if(!SociallyAvailable(actor))return false;
            foreach(var other in agents) {
                if(other==actor||other.Definition!=actor.Definition||!SociallyAvailable(other))continue;
                var a=actor.transform.position;var b=other.transform.position;var away=a-b;away.y=0;
                float spacing=SocialSpacing(actor,other),distance=away.magnitude;
                if(distance>Mathf.Max(actor.Definition.Behaviour.socialInteractionRange,spacing)
                    ||Mathf.Abs(a.y-b.y)>Mathf.Max(.6f,actor.Definition.bodyScale.y)
                    ||!StrictRegion(actor).Contains(other.Cell)||!SocialStepClear(actor,b))continue;
                if(away.sqrMagnitude<.0001f) {away=actor.transform.forward;away.y=0;if(away.sqrMagnitude<.01f)away=Vector3.right;}
                away.Normalize();float correction=Mathf.Max(0,spacing-distance);
                var targetA=SocialGround(actor,a+away*correction*.5f);
                var targetB=SocialGround(other,b-away*correction*.5f);
                if(!SocialStepClear(actor,targetA)||!SocialStepClear(other,targetB)) {
                    // Next to a wall, let the creature with available room move the full distance.
                    targetA=SocialGround(actor,a+away*correction);targetB=b;
                    if(!SocialStepClear(actor,targetA)) {targetA=a;targetB=SocialGround(other,b-away*correction);}
                    if(!SocialStepClear(actor,targetA)||!SocialStepClear(other,targetB))continue;
                }
                actor.ClearMovementPath();other.ClearMovementPath();
                actor.SocialPartner=other;other.SocialPartner=actor;
                actor.SocialPosition=targetA;other.SocialPosition=targetB;
                actor.Activity=other.Activity=CreatureActivity.Socializing;
                actor.StateTimer=other.StateTimer=actor.Definition.socializingSeconds;
                return true;
            }
            return false;
        }
        private bool ContinueSocializing(CreatureAgent actor)
        {
            var other=actor.SocialPartner;
            return other!=null&&other.Alive&&!other.IsSedated&&other.CarriedBy==null&&other.CapturedBy==null
                &&other.Activity==CreatureActivity.Socializing&&other.SocialPartner==actor&&actor.StateTimer>0&&other.StateTimer>0
                &&actor.Vitals.Hunger<actor.Definition.huntThreshold
                &&HorizontalDistance(actor.transform.position,other.transform.position)<=Mathf.Max(actor.Definition.Behaviour.socialInteractionRange,SocialSpacing(actor,other))+.1f;
        }
        private void EndSocializing(CreatureAgent actor)
        {
            var other=actor.SocialPartner;actor.SocialPartner=null;
            if(actor.Activity==CreatureActivity.Socializing) {actor.Activity=CreatureActivity.Resting;actor.StateTimer=PauseDuration(actor);}
            if(other!=null&&other.SocialPartner==actor) {
                other.SocialPartner=null;
                if(other.Activity==CreatureActivity.Socializing) {other.Activity=CreatureActivity.Resting;other.StateTimer=PauseDuration(other);}
            }
        }
        private bool MoveSocializing(CreatureAgent actor,float dt)
        {
            if(actor.Activity!=CreatureActivity.Socializing)return false;
            if(!ContinueSocializing(actor)) {EndSocializing(actor);return false;}
            var origin=actor.transform.position;
            var proposed=Vector3.MoveTowards(origin,actor.SocialPosition,actor.Definition.walkSpeed
                *Mathf.Clamp(actor.Definition.Behaviour.socialPositionSpeed,.1f,1)*dt);
            if((proposed-origin).sqrMagnitude<.00000001f) {actor.Motion.Velocity=Vector3.zero;actor.Motion.RequestedSpeed=0;return true;}
            proposed=crowd.ConstrainStep(actor,origin,proposed,actor.Definition.Locomotion.avoidance);
            if(!SocialStepClear(actor,proposed)) {EndSocializing(actor);return false;}
            actor.transform.position=proposed;actor.Cell=grid.WorldToCell(proposed);
            actor.Motion.Velocity=dt>0?(proposed-origin)/dt:Vector3.zero;actor.Motion.RequestedSpeed=0;
            return true;
        }
    }
}
