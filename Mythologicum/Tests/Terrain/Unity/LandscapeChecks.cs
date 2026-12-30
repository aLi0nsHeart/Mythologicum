using System;
using System.IO;
using System.Linq;
using Mythologicum;
using UnityEngine;
using UnityEditor;

// Editor-only. Copy into Assets/Editor in a disposable project and run
// -executeMethod LandscapeChecks.Run. Uses the real imported terrain settings.
public static class LandscapeChecks
{
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    public static void Run()
    {
        if (!Directory.GetCurrentDirectory().Replace('\\','/').Contains("/LocalCache/"))
            throw new Exception("Disposable project required");
        try
        {
            var art = Resources.Load<TerrainArtDefinition>("Terrain/TerrainArt");
            var settings = UrbanParkDefinition.Current;
            Check(settings.flatBorderCells == 1, "perimeter width");
            var entrance = BuildingDefinition.Defaults().Single(d => d.kind == BuildingKind.ParkEntrance);
            foreach (int size in new[]{32,50,72})
            foreach (float relief in new[]{0,7,14})
            {
                for (int i = 0; i < 32; i++)
                {
                    int seed = i == 0 ? 2471 : i == 1 ? int.MaxValue : i == 2 ? int.MinValue : (i - 16) * 7139;
                    string tag = $"{size} {relief} {seed}";
                    var options = new MapGenerationOptions { cityPark=true, seed=seed, width=size, depth=size,
                        featureSize=relief==14 ? 18 : 28, relief=relief };
                    var field = options.CreateHeightField();
                    var grid = new SquareBuildGrid(Vector3.zero, field.CellSize, size, size, field) { CityPark=true };
                    UrbanLandscapeGeneration.PrepareHabitat(grid);
                    var forest = options.Clone();
                    forest.seed ^= art.forest.seed;
                    var plan = UrbanLandscapeGeneration.Nature(forest,field);
                    var occupied = plan.Trees.Concat(plan.Rocks).ToHashSet();
                    Check(occupied.Count == plan.Trees.Count + plan.Rocks.Count, "overlap " + tag);
                    Check(occupied.All(c => !grid.OnMapEdge(c) && grid.GroundWalkable(c)), "invalid planting " + tag);
                    Check(!grid.CityBorderNode(2,2), "second tile locked");
                    int cliffs=0, wet=0, square=0, changing=0;
                    var empty = new int[size+1,size+1];
                    for (int z=0;z<=size;z++)
                    for (int x=0;x<=size;x++)
                    {
                        if (grid.CityBorderNode(x,z))
                            Check(field.Node(x,z)==settings.borderHeight, "uneven edge " + tag);
                        else if (field.Node(x,z)!=settings.borderHeight) changing++;
                        if (x==size || z==size) continue;
                        var cell = new Vector2Int(x,z);
                        if (field.IsCliff(cell)) cliffs++;
                        if (grid.Habitat.IsWater(cell)) wet++;
                        if (!occupied.Contains(cell) && grid.Habitat.BiomeAt(cell)==HabitatBiome.Grass
                            && grid.GroundWalkable(cell) && field.Walkable(cell,true))
                        {
                            empty[x+1,z+1]=1+Math.Min(empty[x,z],Math.Min(empty[x+1,z],empty[x,z+1]));
                            square=Math.Max(square,empty[x+1,z+1]);
                        }
                    }
                    int gates=0;
                    foreach(var side in new[]{new Vector2Int(size/2,0), new Vector2Int(0,size/2),
                        new Vector2Int(size/2,size-1), new Vector2Int(size-1,size/2)})
                    {
                        var gate = grid.SnapEntrance(entrance, grid.CellCenter(side));
                        if (!gate.Cells().Any(occupied.Contains) && !occupied.Contains(gate.AccessCell)
                            && field.TryPlanFoundation(gate,grid,out _)) gates++;
                    }
                    Debug.Log($"LAND {tag} {cliffs} {wet} {square} {plan.Trees.Count} {plan.Rocks.Count} {gates} {changing}");
                    Check(gates == 4, "blocked entrance " + tag);
                    Check(square >= 7, "missing buildable grass clearing " + tag);
                    if (relief == 0) Check(cliffs == 0 && wet == 0 && changing == 0, "flat preset " + tag);
                    else Check(cliffs > 0 && wet > 0 && changing > size * size / 2, "terrain variety " + tag);
                    if (i==0)
                    {
                        var repeat=options.CreateHeightField();
                        Check(field.Capture().heights.SequenceEqual(repeat.Capture().heights), "repeatable terrain " + tag);
                        Check(plan.Trees.SequenceEqual(UrbanLandscapeGeneration.Nature(forest,repeat).Trees), "repeatable trees " + tag);
                        forest.forestDensity=0;
                        Check(UrbanLandscapeGeneration.Nature(forest,repeat).Trees.Count==0, "tree slider " + tag);
                    }
                }
            }
            Debug.Log("LANDSCAPE PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }
}
