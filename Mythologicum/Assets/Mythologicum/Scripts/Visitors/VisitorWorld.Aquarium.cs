using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class VisitorWorld
    {
        private readonly Dictionary<ParkBuildingRecord,float> aquariumFeedingTimers=new Dictionary<ParkBuildingRecord,float>();
        private readonly List<ParkBuildingRecord> obsoleteFeedings=new List<ParkBuildingRecord>();
        private void TickAquariumFeedings(float dt)
        {
            var settings=AquariumAttractionDefinition.Current;
            foreach(var building in buildings.Records)
            {
                if(building.Footprint.Definition.kind!=BuildingKind.AquaticFeedingPlatform)continue;
                if(!building.IsOpen||AttractionOccupancy(building)==0)continue;
                if(!aquariumFeedingTimers.TryGetValue(building,out var timer))timer=settings.feedingInterval;
                timer-=dt;
                if(timer<=0)
                {
                    int living=0;foreach(var animal in creatures.Agents)if(animal.Alive&&animal.SourceDispenser==building)living++;
                    var fish=settings.feedingFish!=null?settings.feedingFish:Resources.Load<CreatureDefinition>("Creatures/FishSchool");
                    if(living<settings.feedingSchoolLimit&&fish!=null&&economy.CanAfford(settings.fishCostPerSchool))
                    {
                        var footprint=building.Footprint;
                        for(int distance=footprint.Definition.depth+1;distance<=footprint.Definition.depth+3;distance++)
                        {
                            var cell=footprint.Anchor+footprint.InwardDirection*distance;
                            if(!creatures.TrySpawn(fish,cell,building))continue;
                            economy.TrySpend(settings.fishCostPerSchool,ParkTransactionCategory.Supplies);building.RecordOperatingExpense(settings.fishCostPerSchool);break;
                        }
                    }
                    timer=Mathf.Max(.1f,settings.feedingInterval);
                }
                aquariumFeedingTimers[building]=timer;
            }
            obsoleteFeedings.Clear();foreach(var building in aquariumFeedingTimers.Keys)if(!buildings.Contains(building))obsoleteFeedings.Add(building);
            foreach(var building in obsoleteFeedings)aquariumFeedingTimers.Remove(building);
        }
    }
}
