using UnityEngine;

namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private bool AmbushCover(Vector2Int cell) => foragePlants?.HasAmbushCover(cell)==true;
        private bool AquaticAmbushConceals(CreatureAgent actor,Vector3 observer)
        {
            if(actor.Activity!=CreatureActivity.Ambushing || !actor.Definition.Aquatic.ambushFromWater || !IsSwimming(actor))return false;
            var water=actor.Definition.Aquatic;
            float range=AmbushCover(actor.Cell)?water.ambushCoverDetectionRange:water.ambushOpenDetectionRange;
            return HorizontalDistance(actor.transform.position,observer)>range;
        }
        private bool AmbushSite(CreatureAgent actor,Vector2Int cell)
        {
            if(!HuntingWaterValid(actor,cell))return false;
            if(AmbushCover(cell))return true;
            foreach(var d in ShelterDirections)
                if(grid.GroundWalkable(cell+d) && grid.ContentAt(cell+d)!=BuildCellContent.Building
                    && StrictNavigation(actor).CanCross(cell,cell+d))return true;
            return false;
        }
        private bool HuntAquaticAmbush(CreatureAgent actor)
        {
            var tuning=actor.Definition.Aquatic;
            if(tuning.preferAmbushCover && actor.Activity!=CreatureActivity.Hunting && actor.AmbushCell.HasValue
                && !AmbushCover(actor.AmbushCell.Value) && foragePlants!=null && time>=actor.AmbushCoverSearchAfter)
            {
                actor.AmbushCoverSearchAfter=time+tuning.ambushSiteRetrySeconds;
                foreach(var plant in foragePlants.FoodPlants)
                    if(AmbushCover(plant.Cell) && HuntingWaterValid(actor,plant.Cell)
                        && HorizontalDistance(actor.transform.position,grid.CellCenter(plant.Cell))<=tuning.waterSearchRadius
                        && StrictRegion(actor).Contains(plant.Cell)) { actor.AmbushCell=null;break; }
            }
            // A strike permits only a short pursuit near the chosen shoreline.
            if(actor.Activity==CreatureActivity.Hunting && actor.AmbushCell.HasValue)
            {
                var prey=actor.Prey;
                if(time<actor.AmbushChaseUntil && AquaticPreyAvailable(actor,prey)
                    && HorizontalDistance(grid.CellCenter(actor.AmbushCell.Value),prey.transform.position)<=tuning.ambushChaseDistance
                    && CanSee(actor,prey,actor.Definition.visionRange) && StrictRegion(actor).Contains(prey.Cell)
                    && SetGoal(actor,prey.transform.position,true))return true;
                ReleaseClaim(actor);actor.ClearMovementPath();actor.Goal=null;
                actor.AmbushReadyAt=0;
            }
            if(!actor.AmbushCell.HasValue || !AmbushSite(actor,actor.AmbushCell.Value)
                || !StrictRegion(actor).Contains(actor.AmbushCell.Value))
            {
                actor.AmbushCell=null;
                if(time<actor.AmbushRetryAt)return false;
                actor.AmbushRetryAt=time+tuning.ambushSiteRetrySeconds;
                var reachable=StrictRegion(actor);float best=float.MaxValue;Vector2Int? site=null;bool coveredSite=false;
                TryLocalSampleBounds(grid,actor.transform.position,tuning.waterSearchRadius,out var min,out var max);
                for(int y=min.y;y<=max.y;y++)for(int x=min.x;x<=max.x;x++)
                {
                    var cell=new Vector2Int(x,y);
                    if(!reachable.Contains(cell) || !AmbushSite(actor,cell))continue;
                    float distance=HorizontalDistance(grid.CellCenter(cell),actor.transform.position);
                    if(distance>tuning.waterSearchRadius)continue;
                    bool covered=AmbushCover(cell);
                    if(tuning.preferAmbushCover && coveredSite && !covered)continue;
                    bool food=foragePlants?.HasPlantFood(cell)==true;
                    if(!food)foreach(var d in ShelterDirections)if(foragePlants?.HasPlantFood(cell+d)==true){food=true;break;}
                    float score=distance-(AmbushCover(cell)?tuning.ambushCoverPreference:0)-(food?tuning.ambushFoodPreference:0);
                    if(tuning.preferAmbushCover && covered && !coveredSite)best=float.MaxValue;
                    if(score>=best)continue;best=score;site=cell;coveredSite=covered;
                }
                if(!site.HasValue)return false;
                actor.AmbushCell=site;actor.AmbushReadyAt=0;
            }
            var target=actor.AmbushCell.Value;
            if(actor.Cell!=target || HorizontalDistance(actor.transform.position,GroundPosition(actor,target))
                > Mathf.Max(simulation.navigationArrivalDistance,simulation.navigationProjectionDistance))
            {
                if(actor.MovementWaypointCount==0 && !SetGoal(actor,target,true)){actor.AmbushCell=null;return false;}
                actor.Activity=CreatureActivity.Searching;return true;
            }
            actor.ClearMovementPath();actor.Goal=null;actor.Activity=CreatureActivity.Ambushing;
            if(actor.AmbushReadyAt<=0)actor.AmbushReadyAt=time+tuning.ambushSettleSeconds;
            if(time<actor.AmbushReadyAt)return true;
            CreatureAgent victim=null;float nearest=float.MaxValue;
            foreach(var prey in agents)
            {
                if(!AquaticPreyAvailable(actor,prey))continue;
                float distance=HorizontalDistance(actor.transform.position,prey.transform.position);
                if(distance>tuning.ambushStrikeRange || distance>=nearest || !CanSee(actor,prey,tuning.ambushStrikeRange)
                    || !StrictRegion(actor).Contains(prey.Cell))continue;
                nearest=distance;victim=prey;
            }
            if(victim!=null && SetGoal(actor,victim.transform.position,true))
            {
                actor.Prey=victim;actor.LastSeenPreyCell=victim.Cell;actor.PreyLastSeen=time;
                actor.AmbushChaseUntil=time+tuning.ambushChaseSeconds;actor.Activity=CreatureActivity.Hunting;
            }
            return true;
        }
    }
}
