using System;
using System.Linq;
using Mythologicum;
using UnityEngine;

// Keep the old fixture entry point as a regression guard for the removed water layer.
public static class HabitatWaterGeometryChecks
{
    private static int checks;
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;}
    public static void Main()
    {
        foreach(float origin in new[]{0f,60000f,-60000f})
        {
            var field=new GridHeightField(24,24,2);
            var grid=new SquareBuildGrid(new Vector3(origin,17,origin),2,24,24,field);
            var before=field.Capture().heights;
            Check(grid.Habitat.AddWater(new Vector2(10.5f,11.5f),3,17,1.2f,_=>true,out _),"Legacy authoring API maps to swamp");
            Check(grid.Habitat.SwampCells.Any(),"Legacy wet cells become exclusive swamp tiles");
            Check(!grid.Habitat.WaterSurfaceCells.Any()&&!grid.Habitat.WaterCells.Any(),"No separate water surface can be rendered");
            Check(field.Capture().heights.SequenceEqual(before),"Retired water tool never creates earthworks");
            Check(grid.Habitat.SwampCells.All(c=>Math.Abs(grid.Habitat.HabitatSurfaceHeight(c)-grid.GroundHeight(grid.CellCenter(c)))<.002f),"Swamp dive surface follows terrain at large map origins");
            var saved=grid.Habitat.Capture();grid.Habitat.Restore(saved);
            Check(saved.water.Count==0&&grid.Habitat.SwampCells.Count()==saved.biomes.Count,"New saves never recreate the removed water layer");
        }
        Console.WriteLine("PASS: "+checks+" retired-water, swamp surface and large-origin migration checks.");
    }
}
