using System;
using System.IO;
using System.Linq;
using Mythologicum;
using UnityEngine;

public static class HabitatTerrainChecks
{
    private static int checks;
    private static void Check(bool value, string why) { if (!value) throw new Exception(why); checks++; }
    private static Vector2Int C(int x,int y) => new Vector2Int(x,y);
    private static void Paint(SquareBuildGrid grid,int x,int y,HabitatBiome biome)
        => grid.Habitat.PaintBiome(new Vector2(x+.5f,y+.5f),.49f,biome,null,out _);
    private static void Reject(Action action,string why)
    { try { action(); } catch(InvalidDataException) { checks++; return; } throw new Exception(why); }
    private static void CheckOccupiedPainting()
    {
        var grid = new SquareBuildGrid(Vector3.zero, 2, 12, 12, new GridHeightField(12, 12, 2));
        Check(grid.Terrain.TryEdit(grid, new Vector2(1,1), 2f, .5f, TerrainBrushMode.Lower, 0, out _),
            "Lower a pond away from the occupied tiles");
        grid.Habitat.ConfigureNaturalWater(true, -.1f);
        Check(grid.Habitat.IsNaturalPond(C(1,1)), "The fixture includes a natural pond");
        var decorations = new System.Collections.Generic.Dictionary<Vector2Int, DecorationItemDefinition>
        {
            [C(4,5)] = new DecorationItemDefinition(),
            [C(5,5)] = new DecorationItemDefinition { isFoodPlant = true },
            [C(6,5)] = new DecorationItemDefinition { isFoodPlant = true, swampOnly = true }
        };
        Paint(grid, 6, 5, HabitatBiome.Swamp);
        foreach (var item in decorations)
            Check(grid.TryOccupy(item.Key, DecorationConstruction.Content(item.Value)), "Reserve scenery tile");
        Check(grid.TryOccupy(C(3,5), BuildCellContent.Path) && grid.TryOccupy(C(7,5), BuildCellContent.Building), "Reserve path and building");
        bool Editable(Vector2Int cell) => !decorations.TryGetValue(cell, out var item) || !item.RequiresFixedBiome;
        var center = new Vector2(5.5f, 5.5f);
        var before = grid.Habitat.Capture();
        int heightRevision = grid.Terrain.Revision;
        Check(grid.Habitat.PaintBiome(center, 2.1f, HabitatBiome.Dirt, Editable, out _), "Paint an occupied area in one stroke");
        foreach (int x in new[] { 3, 4, 5, 7 })
            Check(grid.Habitat.BiomeAt(C(x,5)) == HabitatBiome.Dirt, "Paint reaches the ground under " + grid.ContentAt(C(x,5)));
        Check(grid.Habitat.IsSwamp(C(6,5)), "Reeds keep their required swamp biome");
        Check(grid.Terrain.Revision == heightRevision && !grid.Terrain.TryEdit(grid, center, 2.1f, .1f, TerrainBrushMode.Raise, 0, out _),
            "Painting leaves terrain heights and building sculpt protection intact");
        var after = grid.Habitat.Capture();
        var patch = new HabitatUndoPatch(before, after);
        Check(patch.TryRevert(after, out var undone), "Occupied ground can be undone");
        grid.Habitat.Restore(undone);
        Check(grid.Habitat.BiomeAt(C(4,5)) == HabitatBiome.Grass, "Undo restores the ground beneath the decoration");
        Check(grid.Habitat.IsNaturalPond(C(1,1)) && grid.Habitat.NaturalWaterLevel == -.1f,
            "Undoing a paint stroke preserves natural ponds and their water level");
        grid.Habitat.Restore(after);
        foreach (var item in decorations)
            Check(grid.ContentAt(item.Key) == DecorationConstruction.Content(item.Value) &&
                DecorationConstruction.SuitableGround(grid, item.Value, item.Key), "Painted scenery remains in place on valid ground");
        Check(grid.TryRemove(C(4,5), BuildCellContent.Building) && grid.Habitat.BiomeAt(C(4,5)) == HabitatBiome.Dirt,
            "Removing the decoration reveals its saved painted ground");
    }
    public static void Main()
    {
        CheckOccupiedPainting();
        var grid=new SquareBuildGrid(new Vector3(20,7,-30),2,12,12,new GridHeightField(12,12,2));
        var habitat=grid.Habitat;var cell=C(5,5);int revision=grid.Revision;
        Check(Enum.GetValues(typeof(HabitatBiome)).Length==7,"Exclusive biomes include swamp and a fixed aquarium floor");
        foreach(HabitatBiome biome in Enum.GetValues(typeof(HabitatBiome)))
        {
            if(biome==HabitatBiome.Aquarium){Check(!habitat.PaintBiome(new Vector2(5.5f,5.5f),.49f,biome,null,out _),"Aquarium cannot be painted onto land");continue;}
            Check(habitat.PaintBiome(new Vector2(5.5f,5.5f),.49f,biome,null,out _),"Paint "+biome);
            Check(habitat.BiomeAt(cell)==biome&&habitat.Capture().biomes.Count==1,"Repainting replaces rather than layers "+biome);
            Check(habitat.Capture().water.Count==0,"No physical water layer remains");
        }
        Check(grid.Revision>revision,"Painting invalidates ecology and navigation");
        Check(!habitat.PaintBiome(new Vector2(5.5f,5.5f),.49f,HabitatBiome.Swamp,null,out _),"Identical brush does not invalidate caches repeatedly");
        Check(grid.GroundWalkable(cell)&&grid.IsAvailable(cell),"Swamp is walkable ground for wildlife and staff");
        var fences=new FenceLayout(grid);var land=new CreatureNavigation(grid,fences);var aquatic=new CreatureNavigation(grid,fences,canSwim:true);
        Check(land.CanCross(C(4,5),cell)&&aquatic.CanCross(C(4,5),cell),"Both land and aquatic routes enter swamp");
        var swimmer=new CreatureAquaticSettings{canSwim=true};var goat=new CreatureAquaticSettings();
        Check(swimmer.IsSwimmable(grid,cell)&&!goat.IsSwimmable(grid,cell)&&goat.CanOccupy(grid,cell),"Only swimmers dive; goats walk");
        Check(!swimmer.IsSwimmable(grid,C(4,5)),"Dry biome is not a dive site");
        Check(grid.TryOccupy(cell,BuildCellContent.Path),"Paths can be placed over swamp ground");grid.TryRemove(cell,BuildCellContent.Path);
        var heights=grid.Terrain.Capture().heights;
        Paint(grid,3,3,HabitatBiome.Swamp);
        Check(heights.SequenceEqual(grid.Terrain.Capture().heights),"Swamp painting never digs or flattens");
        Paint(grid,3,3,HabitatBiome.Stone);
        Check(!habitat.IsSwamp(C(3,3)),"Repainting removes swamp habitat immediately");
        var all=Enum.GetValues(typeof(HabitatBiome)).Cast<HabitatBiome>().Where(b=>b!=HabitatBiome.Aquarium).ToArray();
        for(int i=0;i<all.Length;i++)Paint(grid,i,8,all[i]);
        var stats=new EnvironmentGrid(grid).SampleEnclosure(Enumerable.Range(0,6).Select(i=>C(i,8)));
        Check(Math.Abs(all.Sum(b=>stats.BiomePercent(b))-100)<.001f,"All biome percentages total exactly 100");
        Check(all.All(b=>Math.Abs(stats.BiomePercent(b)-100f/6)<.001f),"Swamp uses the same denominator as other biomes");
        var before=habitat.Capture();Paint(grid,8,8,HabitatBiome.Swamp);var after=habitat.Capture();
        var patch=new HabitatUndoPatch(before,after);Paint(grid,9,9,HabitatBiome.Sand);
        Check(patch.TryRevert(habitat.Capture(),out var undone),"Undo supports a swamp stroke after unrelated painting");habitat.Restore(undone);
        Check(!habitat.IsSwamp(C(8,8))&&habitat.BiomeAt(C(9,9))==HabitatBiome.Sand,"Undo restores edited tiles only");
        Paint(grid,8,8,HabitatBiome.Dirt);Check(!patch.TryRevert(habitat.Capture(),out _),"Undo rejects overwritten stroke");
        var legacy=new SavedHabitatTerrain{version=1};legacy.biomes.Add(new SavedBiomeCell{cell=cell,biome=HabitatBiome.Sand});
        legacy.water.Add(new SavedWaterCell{cell=cell,level=22});habitat.Restore(legacy);
        Check(habitat.IsSwamp(cell)&&habitat.Capture().biomes.Count==1&&habitat.Capture().water.Count==0,"Old overlapping water/ground normalizes to one swamp tile");
        Check(habitat.Capture().version==4&&heights.SequenceEqual(grid.Terrain.Capture().heights),"Migration records schema four and preserves terrain");
        var snapshot=habitat.Capture();habitat.Restore(snapshot);Check(habitat.IsSwamp(cell),"Swamp round-trips");
        legacy.water.Add(legacy.water[0]);Reject(()=>habitat.Restore(legacy),"Duplicate legacy water must reject");
        Check(habitat.IsSwamp(cell),"Invalid save cannot partially clear current state");
        var invalid=new SavedHabitatTerrain();invalid.biomes.Add(new SavedBiomeCell{cell=cell,biome=(HabitatBiome)99});Reject(()=>habitat.Restore(invalid),"Unknown biome rejected");
        invalid=new SavedHabitatTerrain();invalid.water.Add(new SavedWaterCell{cell=cell,level=float.NaN});Reject(()=>habitat.Restore(invalid),"Nonfinite legacy level rejected");
        Check(!habitat.PaintBiome(new Vector2(5,5),float.NaN,HabitatBiome.Dirt,null,out _),"Nonfinite brush rejected");
        Check(!habitat.PaintBiome(new Vector2(5,5),1,(HabitatBiome)99,null,out _),"Unknown brush biome rejected");
        Check(TerrainBrushRules.Available.Length==10&&!TerrainBrushRules.Available.Contains(TerrainBrushMode.Water)&&!TerrainBrushRules.Available.Contains(TerrainBrushMode.RemoveWater),"Only four sculpt and six biome tools remain");
        foreach(var mode in TerrainBrushRules.Available)Check(TerrainBrushRules.IsSculpting(mode)||TerrainBrushRules.TryBiome(mode,out _),"Explicit tool mapping: "+mode);
        habitat.Restore(null);Check(!habitat.SwampCells.Any()&&habitat.BiomeAt(cell)==HabitatBiome.Grass,"Pre-habitat saves retain default grass");
        Console.WriteLine("PASS: "+checks+" exclusive biome, swamp, routes, migration, undo and environment checks.");
    }
}
