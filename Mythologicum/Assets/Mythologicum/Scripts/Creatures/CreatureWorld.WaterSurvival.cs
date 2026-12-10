using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private bool DryLand(Vector2Int cell) => grid.GroundWalkable(cell) && !grid.Habitat.IsAquaticHabitat(cell)
            && grid.ContentAt(cell)!=BuildCellContent.Building;

        private bool TickAquaticSurvival(CreatureAgent actor,float dt)
        {
            var water=actor.Definition.Aquatic;
            if(!water.canSwim || actor.CarriedBy!=null)return actor.Alive;
            float previous=actor.InvalidAquaticExposure;
            actor.InvalidAquaticExposure=water.waterOnly && !water.IsSwimmable(grid,actor.Cell)
                ? Mathf.Min(1000000,previous+dt):0;
            float damageSeconds=Mathf.Max(0,actor.InvalidAquaticExposure-water.invalidHabitatGraceSeconds)
                - Mathf.Max(0,previous-water.invalidHabitatGraceSeconds);
            if(damageSeconds>0)ApplyDamage(actor,damageSeconds*water.invalidHabitatDamagePerSecond);
            if(!actor.Alive)return false;
            if(!water.requiresLand){actor.AquariumExposure=0;return true;}
            previous=actor.AquariumExposure;
            if(grid.Habitat.IsWater(actor.Cell))actor.AquariumExposure=Mathf.Min(1000000,previous+dt);
            else if(DryLand(actor.Cell))actor.AquariumExposure=Mathf.Max(0,previous-dt*water.landRecoveryPerSecond);
            damageSeconds=grid.Habitat.IsWater(actor.Cell)
                ? Mathf.Max(0,actor.AquariumExposure-water.maximumAquariumSeconds)-Mathf.Max(0,previous-water.maximumAquariumSeconds):0;
            if(damageSeconds>0)ApplyDamage(actor,damageSeconds*water.drowningDamagePerSecond);
            return actor.Alive;
        }

        private bool TrySeekDryLand(CreatureAgent actor)
        {
            var water=actor.Definition.Aquatic;
            if(!water.requiresLand || actor.AquariumExposure<=0)return false;
            bool returning=actor.Activity==CreatureActivity.SeekingLand;
            if(!returning && actor.AquariumExposure<water.maximumAquariumSeconds*water.seekLandAtFraction)return false;
            if(actor.WaterHuntActive)StopAquaticHunt(actor);
            ReleaseClaim(actor);actor.AmbushCell=null;
            if(DryLand(actor.Cell))
            {
                actor.ClearMovementPath();actor.Goal=null;actor.Activity=CreatureActivity.SeekingLand;
                return true; // Remain safely ashore until immersion exposure has recovered.
            }
            if(returning && actor.MovementWaypointCount>0 && actor.Goal.HasValue && DryLand(actor.Goal.Value))return true;
            actor.Activity=CreatureActivity.SeekingLand;
            if(time<actor.LandSearchAfter)return true;
            actor.LandSearchAfter=time+water.landSearchRetrySeconds;
            Vector2Int? best=null;int distance=int.MaxValue;
            foreach(var cell in StrictRegion(actor))
            {
                int steps=ConstructionRouteGraph.CellDistance(actor.Cell,cell);
                if(steps>=distance || !DryLand(cell))continue;
                distance=steps;best=cell;
            }
            if(best.HasValue && SetGoal(actor,best.Value,true))actor.Activity=CreatureActivity.SeekingLand;
            else{actor.ClearMovementPath();actor.Goal=null;}
            return true;
        }
    }
}
