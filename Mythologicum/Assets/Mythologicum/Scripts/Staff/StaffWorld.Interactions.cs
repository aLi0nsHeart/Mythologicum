using UnityEngine;

namespace Mythologicum
{
    public sealed partial class StaffWorld
    {
        private bool ApproachTreatmentSpot(StaffAgent worker,CreatureAgent target)
        {
            var actor=worker.Actor;var settings=creatures.InteractionSettings;var anchor=target.transform.position;
            bool reserved=creatures.Interactions.TryGet(actor,InteractionKind.Treatment,creatures.SimulationTime,out var spot)
                &&spot.Target==target&&(anchor-spot.Anchor).sqrMagnitude<=settings.movingTargetTolerance*settings.movingTargetTolerance
                &&NavigationFor(worker).IsWalkable(grid.WorldToCell(spot.Position))
                &&creatures.InteractionPositionClear(actor,anchor,spot.Position)
                &&creatures.ReserveInteraction(actor,InteractionKind.Treatment,target.Cell,anchor,spot.Position,target);
            if(!reserved) {
                creatures.Interactions.Release(actor,InteractionKind.Treatment);
                ReachableWorkCells(actor.Cell,worker:worker);
                float radius=CrowdAvoidance.PersonRadius(actor)+CrowdAvoidance.PersonRadius(target)+settings.bodyGap;
                var towards=actor.transform.position-anchor;towards.y=0;
                float start=towards.sqrMagnitude>.001f?Mathf.Atan2(towards.z,towards.x):0;
                int count=Mathf.Clamp(settings.candidateCount,4,24);
                for(int i=0;i<count;i++) {
                    float angle=start+i*Mathf.PI*2/count;
                    var point=creatures.ProjectAquaticPosition(actor,anchor+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius);
                    var cell=grid.WorldToCell(point);
                    if(!workVisited.Contains(cell)||!NavigationFor(worker).IsWalkable(cell)||!creatures.InteractionPositionClear(actor,anchor,point)
                        ||!creatures.ReserveInteraction(actor,InteractionKind.Treatment,target.Cell,anchor,point,target))continue;
                    creatures.Interactions.TryGet(actor,InteractionKind.Treatment,creatures.SimulationTime,out spot);reserved=true;break;
                }
            }
            if(!reserved) {worker.SetLocalizedStatus("staff.status.waiting_for_space_to_treat");return false;}
            if(!SetGoal(worker,grid.WorldToCell(spot.Position))) {
                creatures.Interactions.Release(actor,InteractionKind.Treatment);
                Block(worker,"staff.status.hands_on_access_blocked_add_a_staff_gate");return false;
            }
            if(actor.Route.Count!=0||!AtNode(worker))return false;
            var facing=anchor-actor.transform.position;facing.y=0;
            if(facing.sqrMagnitude>.001f)actor.transform.rotation=Quaternion.LookRotation(facing);
            return Distance(actor.transform.position,anchor)<=Mathf.Max(tuning.handsOnRange,
                CrowdAvoidance.PersonRadius(actor)+CrowdAvoidance.PersonRadius(target)+settings.bodyGap+settings.arrivalDistance);
        }
    }
}
