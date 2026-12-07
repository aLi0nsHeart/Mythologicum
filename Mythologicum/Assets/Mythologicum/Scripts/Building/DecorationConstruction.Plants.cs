using UnityEngine;

namespace Mythologicum
{
    public sealed partial class DecorationConstruction
    {
        public bool HasPlantFood(Vector2Int cell) => cells.TryGetValue(cell,out var plant)
            && plant.Root!=null && plant.Definition.isFoodPlant && plant.FoodRecoveryRemaining<=0;
        public bool HasAmbushCover(Vector2Int cell) => cells.TryGetValue(cell,out var plant)
            && plant.Root!=null && plant.Definition.providesAmbushCover && plant.FoodRecoveryRemaining<=0;
        public bool TryEatPlant(Vector2Int cell)
        {
            if(!HasPlantFood(cell))return false;
            var plant=cells[cell];RestorePlantFood(plant,plant.Definition.plantRegrowthSeconds);return true;
        }
        public void RestorePlantFood(DecorationRecord plant,float remaining)
        {
            if(plant==null || !plant.Definition.isFoodPlant)return;
            plant.FoodRecoveryRemaining=Mathf.Max(0,remaining);
            if(plant.Root!=null && plant.Root.transform.childCount>0)
                plant.Root.transform.GetChild(0).localScale=plant.Definition.visualScale*(remaining>0?.6f:1f);
        }
        public void TickPlantFood(float dt)
        {
            foreach(var plant in foodPlants)
            {
                if(plant.FoodRecoveryRemaining<=0)continue;
                plant.FoodRecoveryRemaining=Mathf.Max(0,plant.FoodRecoveryRemaining-dt);
                if(plant.FoodRecoveryRemaining<=0)RestorePlantFood(plant,0);
            }
        }
    }
}
