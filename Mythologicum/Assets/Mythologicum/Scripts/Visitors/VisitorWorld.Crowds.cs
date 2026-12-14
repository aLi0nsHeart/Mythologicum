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
            if (CrowdControlled(guest) || guest.LeavingPark && buildings.Entrance != null && cell == buildings.Entrance.Footprint.AccessCell) return point;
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
            if (CrowdControlled(guest) || guest.LeavingPark || guest.Activity == VisitorActivity.Lured) return;
            MoveInCrowd(guest, CrowdPosition(guest, guest.Actor.Cell), Mathf.Max(.01f, Definition.crowdSettlingSpeed), dt, guest.Actor.Cell);
        }
        private void MoveInCrowd(VisitorAgent guest, Vector3 goal, float speed, float dt, Vector2Int next)
        {
            var actor = guest.Actor; var origin = actor.transform.position;
            Vector3 preferred = Vector3.MoveTowards(origin, goal, speed * dt) - origin;
            if (CrowdControlled(guest))
            { actor.transform.position = origin + preferred; actor.Motion.Velocity = dt > 0 ? preferred / dt : Vector3.zero; return; }
            var tuning = Definition.avoidance;
            if (time >= guest.AvoidanceAfter)
            {
                float phase = (unchecked((uint)guest.CrowdSeed) % 17) / 16f;
                guest.AvoidanceAfter = time + Mathf.Max(.05f, tuning?.refreshSeconds ?? .12f) * Mathf.Lerp(.85f, 1.15f, phase);
                guest.AvoidanceCorrection = visitorCrowd.Correction(actor, preferred / Mathf.Max(.001f, dt), tuning, false);
            }
            Vector3 velocity = preferred / Mathf.Max(.001f, dt);
            // Separation also works while waiting. It never relocates someone instantly.
            if (tuning != null && tuning.enabled)
                velocity += guest.AvoidanceCorrection * speed;
            velocity = Vector3.ClampMagnitude(velocity, speed);
            Vector3 proposed = visitorCrowd.ConstrainStep(actor, origin, origin + velocity * dt, tuning);
            Vector2Int cell = grid.WorldToCell(proposed);
            if (cell != actor.Cell && cell != next) proposed = origin;
            else
            {
                // Along a route permit motion over the shared edge, but keep the body clear of the outer edges.
                Vector3 a = grid.CellCenter(actor.Cell), b = grid.CellCenter(next);
                float extent = CrowdExtent(guest);
                proposed.x = Mathf.Clamp(proposed.x, Mathf.Min(a.x, b.x) - extent, Mathf.Max(a.x, b.x) + extent);
                proposed.z = Mathf.Clamp(proposed.z, Mathf.Min(a.z, b.z) - extent, Mathf.Max(a.z, b.z) + extent);
                proposed = Vector3.MoveTowards(origin, proposed, speed * dt);
                proposed = grid.ProjectToGround(proposed, actor.Definition.bodyScale.y);
            }
            actor.transform.position = proposed; actor.Motion.Velocity = (proposed - origin) / Mathf.Max(.001f, dt);
            var heading = actor.Motion.Velocity; heading.y = 0;
            if (heading.sqrMagnitude > .0025f) actor.transform.rotation = Quaternion.RotateTowards(actor.transform.rotation, Quaternion.LookRotation(heading), Mathf.Max(1, Definition.turningDegreesPerSecond) * dt);
        }
    }
}
