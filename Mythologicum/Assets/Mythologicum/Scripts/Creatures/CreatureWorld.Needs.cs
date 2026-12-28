using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private DecorationConstruction foragePlants;
        public void ConfigureForagePlants(DecorationConstruction value) => foragePlants=value;
        private bool TrySeekFood(CreatureAgent actor)
        {
            var definition = actor.Definition;
            if (!definition.needsFood || actor.Vitals.Hunger < definition.huntThreshold)
            {Interactions.Release(actor,InteractionKind.Grazing);return false;}
            if (definition.feedsOnFear && SeekScare(actor)) return true;
            if (definition.HuntsPrey) return Hunt(actor);
            if (definition.diet != CreatureDiet.Herbivore) return false;
            if(foragePlants==null)return false;
            if(Interactions.TryGet(actor,InteractionKind.Grazing,time,out var held)&&foragePlants.HasPlantFood(held.Source)
                &&InteractionPositionClear(actor,held.Anchor,held.Position)
                &&ReserveInteraction(actor,InteractionKind.Grazing,held.Source,held.Anchor,held.Position)) {
                if(ContinuePlantJourney(actor,held.Position))return true;
                if(actor.Motion.Result==CreaturePathResult.Unreachable)RejectMovementGoal(actor,held.Position);
            }
            Interactions.Release(actor,InteractionKind.Grazing);
            var reachable=StrictRegion(actor);Vector2Int? best=null;int distance=int.MaxValue;Vector3 bestPosition=default;
            foreach(var plant in foragePlants.FoodPlants)
            {
                int steps=ConstructionRouteGraph.CellDistance(actor.Cell,plant.Cell);
                if(steps>=distance || steps>definition.Behaviour.grazingSearchSteps || !reachable.Contains(plant.Cell)
                    || !foragePlants.HasPlantFood(plant.Cell) || MovementGoalBlocked(actor, GroundPosition(actor, plant.Cell)))continue;
                var anchor=ProjectAquaticPosition(actor,plant.Root!=null?plant.Root.transform.position:grid.CellCenter(plant.Cell));
                float standOff=CrowdAvoidance.Radius(actor)+Mathf.Max(.1f,InteractionSettings.plantStandOff);
                if(!TryResourceSpot(actor,InteractionKind.Grazing,plant.Cell,anchor,standOff,out var point))continue;
                distance=steps;best=plant.Cell;bestPosition=point;
            }
            if(best.HasValue&&ContinuePlantJourney(actor,bestPosition))return true;
            if(best.HasValue&&actor.Motion.Result==CreaturePathResult.Unreachable)RejectMovementGoal(actor,bestPosition);
            Interactions.Release(actor,InteractionKind.Grazing);
            return false;
        }
        private bool ContinuePlantJourney(CreatureAgent actor,Vector3 position)
        {
            // A normal flight goal converts a ground point to cruising height. Land at the reserved feeding spot.
            bool flying = FlightEnabled(actor);
            if (InteractionReached(actor,position) && (!flying || FlightState(actor).Landed))
            { actor.Activity=CreatureActivity.Grazing; actor.Goal=null; return true; }
            if (flying ? !PlanAir(actor, FlightBase(actor.Definition, position), true) : !SetGoal(actor,position,true))
                return false;
            actor.Activity=CreatureActivity.Searching;return true;
        }

        private bool SleepAttemptHasProgress(CreatureAgent actor)
        {
            if (actor.Activity == CreatureActivity.Sleeping || actor.Activity == CreatureActivity.ClimbingTree
                || actor.Activity == CreatureActivity.DescendingTree || actor.Activity == CreatureActivity.EnteringGrave
                || actor.Activity == CreatureActivity.LeavingGrave || actor.Activity == CreatureActivity.EnteringBurrow
                || actor.Activity == CreatureActivity.LeavingBurrow) return true;
            return actor.Activity == CreatureActivity.SeekingSleep && (actor.MovementWaypointCount > 0
                || actor.FlightState != null && actor.FlightState.LandingForSleep && actor.IsAirborne);
        }

        private bool TrySleepForNeeds(CreatureAgent actor)
        {
            // A real sleeper keeps its site and completes recovery using the existing shelter rules.
            if (actor.Activity == CreatureActivity.Sleeping)
            { SeekSleep(actor); return true; }
            if (time < actor.SleepRetryAfter) return false;
            SeekSleep(actor);
            if (SleepAttemptHasProgress(actor)) return true;
            // Recheck missing/blocked shelter without performing an impossible search every decision.
            actor.SleepRetryAfter = time + actor.Definition.Behaviour.sleepSearchRetrySeconds;
            return false;
        }
    }
}
