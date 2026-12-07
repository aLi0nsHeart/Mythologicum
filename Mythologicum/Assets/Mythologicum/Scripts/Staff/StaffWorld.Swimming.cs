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
        }
        private readonly Dictionary<StaffAgent, LadderTravel> ladderTravels = new Dictionary<StaffAgent, LadderTravel>();

        private void StopLadder(StaffAgent worker)
        {
            if (!ladderTravels.Remove(worker) || worker.Actor == null) return;
            worker.Actor.AttractionPoseControlled = false;
            worker.Actor.transform.position = Position(worker.Actor, worker.Actor.Cell);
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
                travel = new LadderTravel { Points = fromWater ? new[] { bottom, top, bank } : new[] { top, bottom, water } };
                ladderTravels[worker] = travel;
                actor.AttractionPoseControlled = true;
            }
            var goal = travel.Points[travel.Index];
            actor.transform.position = Vector3.MoveTowards(actor.transform.position, goal, Mathf.Max(.1f,tuning.ladderSpeed)*dt);
            if ((actor.transform.position-goal).sqrMagnitude < .0001f && ++travel.Index == travel.Points.Length)
            {
                actor.Cell = next; actor.Route.RemoveAt(0);
                StopLadder(worker);
            }
            return true;
        }
    }
}
