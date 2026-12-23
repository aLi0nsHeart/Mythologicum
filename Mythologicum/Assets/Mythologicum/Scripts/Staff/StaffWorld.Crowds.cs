using UnityEngine;

namespace Mythologicum
{
    public sealed partial class StaffWorld
    {
        private readonly CrowdAvoidance staffCrowd=new CrowdAvoidance();
        private Vector3 StaffStopPosition(StaffAgent worker)
        {
            if(creatures.Interactions.TryGet(worker.Actor,InteractionKind.Treatment,creatures.SimulationTime,out var spot)
                &&grid.WorldToCell(spot.Position)==worker.Actor.Cell)return spot.Position;
            return worker.HasCrowdStop&&worker.CrowdStopCell==worker.Actor.Cell?worker.CrowdStop:Position(worker.Actor,worker.Actor.Cell);
        }
        private bool PreciseStaffStep(StaffAgent worker,Vector2Int next)
        {
            var actor=worker.Actor;
            if(grid.Highwalks.Contains(actor.Cell)||grid.Highwalks.Contains(next)||grid.Tunnels.Contains(actor.Cell)||grid.Tunnels.Contains(next))return true;
            if(actor.Route.Count<=1&&(worker.Task==StaffTask.FetchingCreature||worker.Task==StaffTask.CarryingCreature
                ||worker.Task==StaffTask.LoadingCreature||worker.Task==StaffTask.UnloadingCreature))return true;
            if(actor.Cell==next)return false;
            var edge=actor.Cell.x!=next.x?new FenceEdge(new Vector2Int(Mathf.Max(actor.Cell.x,next.x),actor.Cell.y),false)
                :new FenceEdge(new Vector2Int(actor.Cell.x,Mathf.Max(actor.Cell.y,next.y)),true);
            return fences.HasFence(edge)&&fences.IsGate(edge);
        }
        private float StaffExtent(StaffAgent worker)=>Mathf.Max(0,grid.CellSize*.5f-CrowdAvoidance.Radius(worker.Actor)-Mathf.Max(.01f,tuning.pathEdgeMargin));
        private void SettleStaff(StaffAgent worker,float dt)
        {
            var actor=worker.Actor;actor.Motion.Velocity=Vector3.zero;actor.Motion.RequestedSpeed=0;
            actor.Motion.CrowdRecovery.Reset();
            if(actor.DrivingTransport!=null||actor.AttractionPoseControlled||worker.Task==StaffTask.Healing||worker.Task==StaffTask.Repairing
                ||worker.Task==StaffTask.Restocking||worker.Task==StaffTask.RefillingWater)return;
            var from=actor.transform.position;
            var correction=staffCrowd.Correction(actor,Vector3.zero,tuning.avoidance,false);
            var point=from+correction*Mathf.Max(.01f,tuning.crowdSettlingSpeed)*dt;
            var center=grid.CellCenter(actor.Cell);float extent=StaffExtent(worker);
            point.x=Mathf.Clamp(point.x,Mathf.Min(from.x,center.x-extent),Mathf.Max(from.x,center.x+extent));
            point.z=Mathf.Clamp(point.z,Mathf.Min(from.z,center.z-extent),Mathf.Max(from.z,center.z+extent));
            if((point-from).sqrMagnitude<.00000001f||grid.WorldToCell(point)!=actor.Cell||!creatures.InteractionPositionClear(actor,from,point))return;
            actor.transform.position=creatures.ProjectAquaticPosition(actor,point);actor.Motion.Velocity=(actor.transform.position-from)/Mathf.Max(.001f,dt);
            worker.CrowdStop=actor.transform.position;worker.CrowdStopCell=actor.Cell;worker.HasCrowdStop=true;
        }
        private void MoveStaffInCrowd(StaffAgent worker,Vector2Int next,Vector3 centerGoal,float speed,float dt)
        {
            var actor=worker.Actor;var from=actor.transform.position;
            if(actor.DrivingTransport!=null) {
                // The route still authorizes each gate/ladder crossing. The visual
                // crate may overlap crowds, gate posts and adjacent fence pieces;
                // its full body radius must not prevent the driver following that route.
                var position=Vector3.MoveTowards(from,centerGoal,speed*dt);
                actor.transform.position=grid.Highwalks.Contains(next)||grid.Highwalks.Contains(actor.Cell)?position:creatures.ProjectAquaticPosition(actor,position);
                actor.Motion.Velocity=(actor.transform.position-from)/Mathf.Max(.001f,dt);
                worker.CrowdCorrection=Vector3.zero;worker.CrowdBlockedSeconds=0;worker.CrowdBypassSide=0;
                if(Distance(actor.transform.position,centerGoal)<.01f&&grid.WorldToCell(actor.transform.position)==next)CompleteStaffStep(worker,next);
                return;
            }
            bool precise=PreciseStaffStep(worker,next);
            Vector3 goal=centerGoal;
            bool treatment=creatures.Interactions.TryGet(actor,InteractionKind.Treatment,creatures.SimulationTime,out var spot)
                &&grid.WorldToCell(spot.Position)==next;
            if(treatment)goal=spot.Position;
            else if(!precise) {
                var heading=grid.CellCenter(next)-grid.CellCenter(actor.Cell);heading.y=0;
                float offset=Mathf.Min(StaffExtent(worker),grid.CellSize*Mathf.Clamp(tuning.walkingOffsetTiles,0,.4f));
                bool rangedArrival=actor.Route.Count==1&&worker.Target!=null&&(worker.Task==StaffTask.Researching
                    ||worker.Task==StaffTask.Hunting||worker.Task==StaffTask.Retiring||worker.Task==StaffTask.Sedating);
                if(rangedArrival) {
                    // The selected tile centre is within working range. An ordinary
                    // passing offset away from the specimen could put the worker outside it.
                    var towards=worker.Target.transform.position-goal;towards.y=0;
                    if(towards.sqrMagnitude>.01f)goal+=towards.normalized*offset;
                }
                else if(heading.sqrMagnitude>.01f)goal+=Vector3.Cross(Vector3.up,heading.normalized)*offset;
            }
            float distance=Distance(from,goal);
            bool recovering=actor.Motion.CrowdRecovery.Tick(from,goal,dt,creatures.RecoverySettings,
                actor.Alive&&!actor.IsSedated&&actor.CarriedBy==null&&actor.CapturedBy==null&&distance>.01f);
            if(!worker.HasCrowdGoal||(worker.CrowdGoal-goal).sqrMagnitude>.0001f) {
                worker.HasCrowdGoal=true;worker.CrowdGoal=goal;worker.CrowdBestDistance=distance;worker.CrowdBlockedSeconds=0;worker.CrowdBypassSide=0;worker.AvoidanceAfter=0;
            }
            else if(distance<worker.CrowdBestDistance-Mathf.Max(.005f,tuning.crowdProgressDistance))
            {worker.CrowdBestDistance=distance;worker.CrowdBlockedSeconds=0;}
            else worker.CrowdBlockedSeconds+=dt;
            bool stalled=worker.CrowdBlockedSeconds>=Mathf.Max(.1f,tuning.crowdedWaypointPatience);
            var steeringGoal=goal;
            if(stalled&&!precise&&!treatment&&grid.WorldToCell(from)!=next) {
                worker.CrowdBypassSide=worker.CrowdBypassSide<0?1:-1;worker.CrowdBlockedSeconds=0;worker.AvoidanceAfter=0;
            }
            if(!recovering&&worker.CrowdBypassSide!=0&&!precise&&!treatment) {
                var heading=grid.CellCenter(next)-grid.CellCenter(actor.Cell);heading.y=0;
                if(heading.sqrMagnitude>.01f) {
                    var side=Vector3.Cross(Vector3.up,heading.normalized);
                    steeringGoal+=side*(worker.CrowdBypassSide*StaffExtent(worker)-Vector3.Dot(goal-grid.CellCenter(next),side));
                }
            }
            var preferred=Vector3.MoveTowards(from,steeringGoal,speed*dt)-from;
            CreatureAgent ignore=worker.Task==StaffTask.FetchingCreature&&worker.Target!=null&&worker.Target.IsSedated?worker.Target:null;
            if(!recovering&&workQueryTime>=worker.AvoidanceAfter) {
                worker.AvoidanceAfter=workQueryTime+Mathf.Max(.05f,tuning.avoidance?.refreshSeconds??.12f);
                var lookAheadVelocity=preferred/Mathf.Max(.001f,dt);
                if(treatment||actor.Route.Count==1)lookAheadVelocity=Vector3.ClampMagnitude(lookAheadVelocity,distance/Mathf.Max(.05f,tuning.avoidance?.anticipationSeconds??.45f));
                worker.CrowdCorrection=staffCrowd.Correction(actor,lookAheadVelocity,tuning.avoidance,false,worker.CrowdBypassSide<0?-1:1,ignore);
            }
            var velocity=preferred/Mathf.Max(.001f,dt);
            if(!recovering&&!precise&&tuning.avoidance?.enabled==true)velocity+=worker.CrowdCorrection*speed;
            var desired=from+Vector3.ClampMagnitude(velocity,speed)*dt;
            var proposed=recovering?desired:staffCrowd.ConstrainStep(actor,from,desired,tuning.avoidance,ignore);
            if(precise) {
                if((proposed-desired).sqrMagnitude>.000001f) {proposed=from;actor.Motion.RequestedSpeed=0;} // Queue at exact gates/portals, never slide into their fence.
            }
            else {
                var a=grid.CellCenter(actor.Cell);var b=grid.CellCenter(next);float extent=StaffExtent(worker);
                float ex=Mathf.Abs(a.x-b.x)>.01f?grid.CellSize*.5f-.01f:extent,ez=Mathf.Abs(a.z-b.z)>.01f?grid.CellSize*.5f-.01f:extent;
                float minX=Mathf.Min(Mathf.Min(a.x,b.x)-ex,from.x),maxX=Mathf.Max(Mathf.Max(a.x,b.x)+ex,from.x);
                float minZ=Mathf.Min(Mathf.Min(a.z,b.z)-ez,from.z),maxZ=Mathf.Max(Mathf.Max(a.z,b.z)+ez,from.z);
                var unclamped=proposed;proposed.x=Mathf.Clamp(proposed.x,minX,maxX);proposed.z=Mathf.Clamp(proposed.z,minZ,maxZ);
                if(!recovering&&(proposed-unclamped).sqrMagnitude>.000001f)proposed=staffCrowd.ConstrainStep(actor,from,proposed,tuning.avoidance,ignore);
                var cell=grid.WorldToCell(proposed);
                if((cell!=actor.Cell&&cell!=next)||proposed.x<minX-.001f||proposed.x>maxX+.001f||proposed.z<minZ-.001f||proposed.z>maxZ+.001f
                    ||!recovering&&!creatures.InteractionPositionClear(actor,from,proposed))proposed=from;
            }
            actor.transform.position=grid.Highwalks.Contains(next)||grid.Highwalks.Contains(actor.Cell)?proposed:creatures.ProjectAquaticPosition(actor,proposed);
            actor.Motion.Velocity=(actor.transform.position-from)/Mathf.Max(.001f,dt);
            var facing=actor.Motion.Velocity;facing.y=0;
            if(facing.sqrMagnitude>.0025f)actor.transform.rotation=Quaternion.RotateTowards(actor.transform.rotation,Quaternion.LookRotation(facing),tuning.turningDegreesPerSecond*dt);
            bool reached=Distance(actor.transform.position,goal)<(precise||treatment ? .01f : Mathf.Max(.01f,tuning.arrivalDistance));
            if(!precise&&!treatment&&stalled&&grid.WorldToCell(actor.transform.position)==next)reached=true;
            if(reached&&grid.WorldToCell(actor.transform.position)==next) {
                CompleteStaffStep(worker,next);
            }
        }
        private static void CompleteStaffStep(StaffAgent worker,Vector2Int next)
        {
            var actor=worker.Actor;actor.Cell=next;actor.Route.RemoveAt(0);
            worker.CrowdStop=actor.transform.position;worker.CrowdStopCell=next;worker.HasCrowdStop=true;worker.HasCrowdGoal=false;
        }
    }
}
