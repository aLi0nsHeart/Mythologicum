using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class StaffWorld
    {
        private sealed class LadderTravel
        {
            internal Vector3[] Points;
            internal int Index;
            internal float Speed;
            internal Vector3 Origin;
            internal Vector2Int From, To;
            internal bool Returning;
            internal Vector2Int? PendingGoal;
            internal bool PendingPathsOnly;
        }
        private readonly Dictionary<StaffAgent, LadderTravel> ladderTravels = new Dictionary<StaffAgent, LadderTravel>();

        private void StopLadder(StaffAgent worker)
        {
            if (!ladderTravels.TryGetValue(worker, out var travel) || travel.Returning) return;
            // Retrace the already travelled segments; do not jump from mid-climb
            // to a tile centre when a job, gate or research permission changes.
            var retreat = new Vector3[travel.Index + 1];
            for (int i = 0; i < travel.Index; i++) retreat[i] = travel.Points[travel.Index - 1 - i];
            retreat[retreat.Length - 1] = travel.Origin;
            travel.Points = retreat; travel.Index = 0; travel.Returning = true; travel.PendingGoal = null;
        }
        private void ForgetLadder(StaffAgent worker)
        {
            ladderTravels.Remove(worker);
            if (worker.Actor != null) worker.Actor.AttractionPoseControlled = false;
        }
        private bool ContinueLadder(StaffAgent worker, float dt)
        {
            if (!ladderTravels.TryGetValue(worker, out var travel)) return false;
            var actor = worker.Actor;
            if (!travel.Returning && !NavigationFor(worker).CanCross(travel.From, travel.To)) StopLadder(worker);
            Vector3 origin = actor.transform.position;
            float remaining = dt;
            while (remaining > .000001f && travel.Index < travel.Points.Length)
            {
                float step = Mathf.Min(CreatureLocomotion.MaximumStep, remaining); remaining -= step;
                var goal = travel.Points[travel.Index]; var delta = goal - actor.transform.position;
                float distance = delta.magnitude;
                if (distance < .005f) { actor.transform.position = goal; travel.Index++; continue; }
                float desired = Mathf.Min(Mathf.Max(.1f, tuning.ladderSpeed), Mathf.Sqrt(2 * Mathf.Max(.1f, tuning.ladderBraking) * distance));
                travel.Speed = Mathf.MoveTowards(travel.Speed, desired,
                    Mathf.Max(.1f, desired < travel.Speed ? tuning.ladderBraking : tuning.ladderAcceleration) * step);
                actor.transform.position = Vector3.MoveTowards(actor.transform.position, goal, travel.Speed * step);
                delta.y = 0;
                if (delta.sqrMagnitude > .0001f) actor.transform.rotation = Quaternion.RotateTowards(actor.transform.rotation,
                    Quaternion.LookRotation(delta), tuning.turningDegreesPerSecond * step);
            }
            actor.Motion.Velocity = (actor.transform.position - origin) / Mathf.Max(.001f, dt);
            if (travel.Index < travel.Points.Length) return true;
            actor.Cell = travel.Returning ? travel.From : travel.To;
            if (travel.Returning) { actor.Route.Clear(); actor.Goal = null; }
            else if (actor.Route.Count > 0 && actor.Route[0] == travel.To) actor.Route.RemoveAt(0);
            ForgetLadder(worker); worker.DecisionTimer = 0;
            if (travel.PendingGoal.HasValue) SetGoal(worker, travel.PendingGoal.Value, travel.PendingPathsOnly);
            return true;
        }

        private bool MoveOnLadder(StaffAgent worker, Vector2Int next, float dt)
        {
            var actor = worker.Actor;
            bool fromWater = grid.Habitat.IsWater(actor.Cell), toWater = grid.Habitat.IsWater(next);
            if (fromWater == toWater) return false;
            if (!ladderTravels.TryGetValue(worker, out var travel))
            {
                var edge = actor.Cell.x != next.x
                    ? new FenceEdge(new Vector2Int(Mathf.Max(actor.Cell.x,next.x),actor.Cell.y),false)
                    : new FenceEdge(new Vector2Int(actor.Cell.x,Mathf.Max(actor.Cell.y,next.y)),true);
                var bank = Position(actor, fromWater ? next : actor.Cell);
                var water = Position(actor, fromWater ? actor.Cell : next);
                var ladder = (grid.CellCenter(actor.Cell) + grid.CellCenter(next)) * .5f;
                var inward = water - bank; inward.y = 0; inward.Normalize();
                ladder += inward * SpecialEnclosureDefinition.Current.rules.ladderInset;
                var top = ladder; top.y = Mathf.Max(bank.y, grid.FenceSupportHeight(edge,ladder,FenceKind.Aquarium) + actor.Definition.bodyScale.y);
                var bottom = ladder; bottom.y = water.y;
                travel = new LadderTravel { Points = fromWater ? new[] { bottom, top, bank } : new[] { top, bottom, water },
                    Origin = actor.transform.position, From = actor.Cell, To = next };
                ladderTravels[worker] = travel;
                actor.AttractionPoseControlled = true;
            }
            return ContinueLadder(worker, dt);
        }
    }
}
