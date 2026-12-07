using System;
using System.Linq;
using System.IO;
using Mythologicum;
using UnityEngine;

public static class TankFloorChecks
{
    private static int checks;
    private static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;}
    public static void Main()
    {
        var field=new GridHeightField(40,36,2); field.Generate(172,18,8);
        var grid=new SquareBuildGrid(new Vector3(144000,30,-144000),2,40,36,field);
        var cells=Enumerable.Range(5,22).SelectMany(x=>Enumerable.Range(4,17).Select(z=>new Vector2Int(x,z))).ToArray();
        var heights=field.Capture().heights; var cached=grid.CellCenter(cells[0]);
        var outside=new Vector2Int(4,10);var outsidePoint=grid.CellCenter(outside);
        float water=32,floor=28;var before=grid.Habitat.Capture();int events=0;grid.Habitat.Changed+=()=>events++;
        Check(grid.Habitat.TryApplyTankWaterSurfaces(cells.Select(c=>new WaterSurfaceEdit(c,true,water)).ToArray(),out _,floor),"Large hilly tank transaction succeeds");
        Check(events==1&&grid.Habitat.FloorRevision==1,"Floor and water invalidate consumers once as one transaction");
        Check(heights.SequenceEqual(field.Capture().heights),"Outside/shared terrain heights are untouched");
        Check(grid.CellCenter(outside)==outsidePoint,"Neighbouring path elevation remains unchanged");
        Check(grid.CellCenter(cells[0]).y==floor&&grid.CellCenter(cells[0]).y!=cached.y,"Cached centre height updates when a floor changes");
        Check(cells.All(c=>grid.CellCenter(c).y==floor&&Math.Abs(grid.Habitat.WaterDepth(c)-4)<.001f),"Every tank tile has the same flat floor and depth despite underlying hills");
        Check(cells.All(c=>grid.CameraSurfaceHeight(grid.CellCenter(c))==water),"Flying camera follows water instead of the excavated tank floor");
        Check(grid.CameraSurfaceHeight(outsidePoint)==grid.GroundHeight(outsidePoint),"Camera keeps ordinary ground following outside tanks");
        Check(cells.All(c=>grid.GroundHeightInCell(c,c.x,c.y)==floor&&grid.GroundHeightInCell(c,c.x+1,c.y+1)==floor),"Floor extends all the way to each wall and corner");
        Check(grid.NodePosition(new Vector2Int(5,10)).y==grid.Origin.y+field.Node(5,10),"Fence nodes keep their outside terrain height");
        var saved=grid.Habitat.Capture();Check(saved.version==4&&saved.floors.Count==cells.Length,"Flat floors are saved explicitly");
        var other=new SquareBuildGrid(grid.Origin,2,40,36,field);other.Habitat.Restore(saved);
        Check(cells.All(c=>other.CellCenter(c).y==floor&&other.Habitat.WaterLevel(c)==water),"Restoration reproduces exact floor and water levels");
        Check(cells.All(c=>other.CameraSurfaceHeight(other.CellCenter(c))==water),"Loaded tanks preserve the camera's water-surface height");
        grid.Habitat.PaintBiome(new Vector2(1.5f,1.5f),.49f,HabitatBiome.Swamp,null,out _);
        Check(new HabitatUndoPatch(before,saved).TryRevert(grid.Habitat.Capture(),out var undone),"Tank undo accepts unrelated later landscaping");
        grid.Habitat.Restore(undone);
        Check(cells.All(c=>!grid.Habitat.HasTankFloor(c)&&!grid.Habitat.HasWaterSurface(c))&&grid.Habitat.IsSwamp(new Vector2Int(1,1)),"Undo restores natural ground and preserves a separate swamp");
        var invalid=new[]{new WaterSurfaceEdit(cells[0],true,water)};
        Check(!grid.Habitat.TryApplyTankWaterSurfaces(invalid,out _,water+1)&&!grid.Habitat.HasTankFloor(cells[0]),"Invalid floor rejects atomically");
        saved.floors.Add(saved.floors[0]);bool rejected=false;try{grid.Habitat.Restore(saved);}catch(InvalidDataException){rejected=true;}
        Check(rejected&&!grid.Habitat.HasTankFloor(cells[0]),"Invalid saved floor cannot partially replace the live park");
        var legacy=new SavedHabitatTerrain{version=3};legacy.water.Add(new SavedWaterCell{cell=cells[0],level=10});
        grid.Habitat.Restore(legacy);Check(grid.Habitat.HasWaterSurface(cells[0])&&!grid.Habitat.HasTankFloor(cells[0]),"Previous real-water saves retain water until their tank migration creates a floor");
        var bankField=new GridHeightField(5,5,2);var bankGrid=new SquareBuildGrid(Vector3.zero,2,5,5,bankField);
        var wetCell=new Vector2Int(2,2);var bankCell=new Vector2Int(3,2);
        bankGrid.Habitat.TryApplyTankWaterSurfaces(new[]{new WaterSurfaceEdit(wetCell,true,.08f)},out _,-3.92f);
        var swimmer=new CreatureNavigation(bankGrid,new FenceLayout(bankGrid),canSwim:true);
        Check(swimmer.CanCross(wetCell,bankCell),"A swimmer can leave through a breach at waterline ground height");
        var rim=new FenceLayout(bankGrid);
        var rimEdges=new[]{new FenceEdge(wetCell,true),new FenceEdge(wetCell,false),
            new FenceEdge(wetCell+Vector2Int.up,true),new FenceEdge(wetCell+Vector2Int.right,false)};
        foreach(var edge in rimEdges)
        {
            rim.TryAdd(edge,FenceKind.Aquarium);
            Check(Math.Abs(rim.Center(edge).y-.08f)<.001f,"Fence centre is supported above water for either ownership of a shared edge");
        }
        bankField.ImportHeights(Enumerable.Repeat(12f,36).ToArray());
        Check(!swimmer.CanCross(wetCell,bankCell),"A swimmer cannot use a broken wall as a ladder up the high retaining cliff");
        Check(rimEdges.All(e=>Math.Abs(rim.Center(e).y-12)<.001f),"High surrounding ground remains the supporting height when it is above water");
        Console.WriteLine("PASS: "+checks+" hilly tank floor, exact wall edge, cache, migration, atomicity and undo checks.");
    }
}
