using UnityEngine;

namespace Mythologicum
{
    public sealed partial class VisitorWorld
    {
        private readonly CrowdAvoidance visitorCrowd = new CrowdAvoidance();
        private float NextVisitorDecision(VisitorAgent guest)
        {
            float interval = Mathf.Max(.05f, Definition.decisionInterval);
            float phase = (unchecked((uint)guest.CrowdSeed) % 32) / 32f * interval;
            return Mathf.Max(.001f, interval - Mathf.Repeat(time - phase, interval));
        }
        private bool CrowdControlled(VisitorAgent guest)
        {
            var actor = guest.Actor;
            if (grid.Highwalks.Contains(actor.Cell)||guest.TunnelTransit || actor.AttractionPoseControlled || actor.CapturedBy != null || actor.CarriedBy != null
                || actor.IsSedated || !actor.Alive) return true;
            var visit = guest.Attraction;
            // Walking to an attraction still uses ordinary crowd movement. Only the
            // final door approach and the scripted visit retain their exact poses.
            return visit != null && (visit.Phase != VisitorAttractionPhase.Approaching
                || actor.Route.Count <= 1 && (actor.Cell == visit.Access || actor.Route.Count == 1 && actor.Route[0] == visit.Access));
        }
        private float CrowdExtent(VisitorAgent guest) => Mathf.Max(0, grid.CellSize * .5f
            - CrowdAvoidance.Radius(guest.Actor) - Mathf.Max(.05f, Definition.pathEdgeMargin));
        private Vector3 CrowdPosition(VisitorAgent guest, Vector2Int cell)
        {
            var point = Position(guest.Actor, cell);
            // Scripted entries, seats, ladders and tunnel lips retain their exact authored pose.
            if (CrowdControlled(guest) || guest.LeavingPark && buildings.ExitAt(cell)!=null) return point;
            uint hash = unchecked((uint)(guest.CrowdSeed ^ cell.x * 73856093 ^ cell.y * 19349663));
            hash ^= hash >> 16; hash *= 2246822519u; hash ^= hash >> 13;
            float spread = Mathf.Min(CrowdExtent(guest), grid.CellSize * Mathf.Clamp(Definition.walkingOffsetTiles, 0, .4f));
            Vector3 offset = new Vector3((hash & 65535) / 32767.5f - 1, 0, (hash >> 16) / 32767.5f - 1) * spread;
            if (guest.Actor.Route.Count > 0)
            {
                var heading = grid.CellCenter(cell) - grid.CellCenter(guest.Actor.Cell); heading.y = 0;
                float bias = Mathf.Clamp01(Definition.passingLanePreference);
                if (heading.sqrMagnitude > .01f) offset = offset * (1 - bias) + Vector3.Cross(Vector3.up, heading.normalized) * spread * bias;
            }
            point += offset;
            return grid.ProjectToGround(point, guest.Actor.Definition.bodyScale.y);
        }
        private void SettleCrowd(VisitorAgent guest, float dt)
        {
            guest.Actor.Motion.Velocity = Vector3.zero;
            guest.Actor.Motion.CrowdRecovery.Reset();
            if (CrowdControlled(guest) || guest.LeavingPark || guest.Activity == VisitorActivity.Lured) return;
            // Initially spread into the viewing tile so arrivals do not block its edge.
            // Afterwards an occupied ideal spot is no longer a destination to circle.
            if(!guest.CrowdSettling)guest.CrowdSettleUntil=time+Mathf.Max(.1f,Definition.crowdSettleSeconds);
            var goal=time<guest.CrowdSettleUntil?CrowdPosition(guest,guest.Actor.Cell):guest.Actor.transform.position;
            MoveInCrowd(guest,goal,Mathf.Max(.01f,Definition.crowdSettlingSpeed),dt,guest.Actor.Cell,true);
        }
        private void MoveInCrowd(VisitorAgent guest, Vector3 goal, float speed, float dt, Vector2Int next, bool settling=false)
        {
            var actor = guest.Actor; var origin = actor.transform.position;
            Vector3 preferred = Vector3.MoveTowards(origin, goal, speed * dt) - origin;
            if (CrowdControlled(guest))
            { actor.Motion.CrowdRecovery.Reset();guest.HasCrowdGoal=false;guest.CrowdBlockedSeconds=0;actor.transform.position = origin + preferred; actor.Motion.Velocity = dt > 0 ? preferred / dt : Vector3.zero; return; }
            var toGoal=goal-origin;toGoal.y=0;float distance=toGoal.magnitude;
            bool recovering=actor.Motion.CrowdRecovery.Tick(origin,goal,dt,creatures.RecoverySettings,!settling&&distance>.01f);
            if(settling!=guest.CrowdSettling||!guest.HasCrowdGoal||(!settling&&(guest.CrowdGoal-goal).sqrMagnitude>.0001f)) {
                guest.CrowdSettling=settling;guest.HasCrowdGoal=true;guest.CrowdGoal=goal;
                guest.CrowdBestDistance=distance;guest.CrowdBlockedSeconds=0;guest.AvoidanceAfter=0;guest.CrowdBypassSide=0;
            }
            else if(!settling) {
                if(distance<guest.CrowdBestDistance-Mathf.Max(.005f,Definition.crowdProgressDistance))
                {guest.CrowdBestDistance=distance;guest.CrowdBlockedSeconds=0;}
                else guest.CrowdBlockedSeconds+=dt;
            }
            if(!settling) {
                // A fixed right-hand preference can trap someone against a staff member
                // at the path edge. Commit to the other side instead of orbiting it.
                if(guest.CrowdBlockedSeconds>=Mathf.Max(.1f,Definition.crowdedWaypointPatience)&&grid.WorldToCell(origin)!=next) {
                    guest.CrowdBypassSide=guest.CrowdBypassSide<0?1:-1;
                    guest.CrowdBlockedSeconds=0;guest.CrowdBestDistance=distance;guest.AvoidanceAfter=0;
                }
                if(!recovering&&guest.CrowdBypassSide!=0) {
                    var bypassHeading=grid.CellCenter(next)-grid.CellCenter(actor.Cell);bypassHeading.y=0;
                    if(bypassHeading.sqrMagnitude>.01f) {
                        var side=Vector3.Cross(Vector3.up,bypassHeading.normalized);
                        var bypass=goal+side*(guest.CrowdBypassSide*CrowdExtent(guest)-Vector3.Dot(goal-grid.CellCenter(next),side));
                        preferred=Vector3.MoveTowards(origin,bypass,speed*dt)-origin;
                    }
                }
            }
            var tuning = Definition.avoidance;
            if (!recovering && time >= guest.AvoidanceAfter)
            {
                float phase = (unchecked((uint)guest.CrowdSeed) % 17) / 16f;
                guest.AvoidanceAfter = time + Mathf.Max(.05f, tuning?.refreshSeconds ?? .12f) * Mathf.Lerp(.85f, 1.15f, phase);
                guest.AvoidanceCorrection = visitorCrowd.Correction(actor, preferred / Mathf.Max(.001f, dt), tuning, false,guest.CrowdBypassSide<0?-1:1);
            }
            Vector3 velocity = preferred / Mathf.Max(.001f, dt);
            // Separation also works while waiting. It never relocates someone instantly.
            if (!recovering && tuning != null && tuning.enabled)
                velocity += guest.AvoidanceCorrection * speed;
            velocity = Vector3.ClampMagnitude(velocity, speed);
            Vector3 proposed = recovering ? origin + velocity * dt : visitorCrowd.ConstrainStep(actor, origin, origin + velocity * dt, tuning);
            Vector2Int cell = grid.WorldToCell(proposed);
            if (cell != actor.Cell && cell != next) proposed = origin;
            else
            {
                // Along a route permit motion over the shared edge, but keep the body clear of the outer edges.
                Vector3 a = grid.CellCenter(actor.Cell), b = grid.CellCenter(next);
                float extent = CrowdExtent(guest);
                // Advancing a crowded waypoint can leave the visitor near its tile's
                // entry edge. Permit a parallel/inward escape from there; do not clamp
                // them forward into the blocker as the route corridor changes.
                // Along travel, the shared path edge is traversable. Reserving a body
                // radius there prevents the small backward arc needed to pass a blocker.
                float extentX=Mathf.Abs(a.x-b.x)>.01f?grid.CellSize*.5f-.01f:extent;
                float extentZ=Mathf.Abs(a.z-b.z)>.01f?grid.CellSize*.5f-.01f:extent;
                float minX=Mathf.Min(Mathf.Min(a.x,b.x)-extentX,origin.x),maxX=Mathf.Max(Mathf.Max(a.x,b.x)+extentX,origin.x);
                float minZ=Mathf.Min(Mathf.Min(a.z,b.z)-extentZ,origin.z),maxZ=Mathf.Max(Mathf.Max(a.z,b.z)+extentZ,origin.z);
                var beforeClamp=proposed;
                proposed.x = Mathf.Clamp(proposed.x,minX,maxX);
                proposed.z = Mathf.Clamp(proposed.z,minZ,maxZ);
                proposed = Vector3.MoveTowards(origin, proposed, speed * dt);
                // Clamping a slide back onto a narrow path can push it into the very
                // body it avoided. Recheck contact, yielding if both constraints conflict.
                if(!recovering&&(proposed-beforeClamp).sqrMagnitude>.000001f)proposed=visitorCrowd.ConstrainStep(actor,origin,proposed,tuning);
                if(proposed.x<minX-.001f||proposed.x>maxX+.001f||proposed.z<minZ-.001f||proposed.z>maxZ+.001f)proposed=origin;
                proposed = grid.ProjectToGround(proposed, actor.Definition.bodyScale.y);
            }
            actor.transform.position = proposed; actor.Motion.Velocity = (proposed - origin) / Mathf.Max(.001f, dt);
            var heading = actor.Motion.Velocity; heading.y = 0;
            if (heading.sqrMagnitude > .0025f) actor.transform.rotation = Quaternion.RotateTowards(actor.transform.rotation, Quaternion.LookRotation(heading), Mathf.Max(1, Definition.turningDegreesPerSecond) * dt);
        }
    }
}
