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
            if (!definition.needsFood || actor.Vitals.Hunger < definition.huntThreshold) return false;
            if (definition.feedsOnFear && SeekScare(actor)) return true;
            if (definition.HuntsPrey) return Hunt(actor);
            if (definition.diet != CreatureDiet.Herbivore) return false;
            if (foragePlants?.HasPlantFood(actor.Cell) == true && AtResource(actor,actor.Cell) && actor.MovementWaypointCount == 0)
            { actor.Activity = CreatureActivity.Grazing; actor.Goal = null; return true; }
            if (actor.Activity == CreatureActivity.Searching && actor.MovementWaypointCount > 0 && actor.Goal.HasValue
                && foragePlants?.HasPlantFood(actor.Goal.Value) == true) return true;
            if(foragePlants==null)return false;
            var reachable=StrictRegion(actor);Vector2Int? best=null;int distance=int.MaxValue;
            foreach(var plant in foragePlants.FoodPlants)
            {
                int steps=ConstructionRouteGraph.CellDistance(actor.Cell,plant.Cell);
                if(steps>=distance || steps>definition.Behaviour.grazingSearchSteps || !reachable.Contains(plant.Cell)
                    || !foragePlants.HasPlantFood(plant.Cell) || MovementGoalBlocked(actor, GroundPosition(actor, plant.Cell)))continue;
                distance=steps;best=plant.Cell;
            }
            if(best.HasValue && SetGoal(actor,best.Value)) { actor.Activity=CreatureActivity.Searching;return true; }
            if (best.HasValue && actor.Motion.Result == CreaturePathResult.Unreachable) RejectMovementGoal(actor, GroundPosition(actor, best.Value));
            return false;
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
