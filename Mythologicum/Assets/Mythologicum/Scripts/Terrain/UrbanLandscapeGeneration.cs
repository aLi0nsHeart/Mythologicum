using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    // All layout coordinates are in tiles. The same seed describes the land,
    // the clearings and the preview, independently of the vegetation slider.
    public static class UrbanLandscapeGeneration
    {
        private static float Smooth(float lo, float hi, float value)
        {
            float t = Mathf.InverseLerp(lo, hi, value);
            return t * t * (3 - 2 * t);
        }

        // Make room for a five-tile entrance and its door on each side.
        // These approaches remain editable beyond the protected perimeter tile.
        private static float EntranceDistance(float x, float z, int size)
        {
            float dx = Mathf.Abs(x - size * .5f), dz = Mathf.Abs(z - size * .5f);
            return Mathf.Max(Mathf.Min(dx, dz) - 3.5f, size * .5f - Mathf.Max(dx, dz) - 6.5f);
        }

        public static float BorderBlend(float x, float z, int width, int depth, int seed)
        {
            var settings = UrbanParkDefinition.Current;
            float edge = Mathf.Min(Mathf.Min(x, width - x), Mathf.Min(z, depth - z));
            float reach = settings.borderFeatherCells * (1 + settings.borderFeatherVariation *
                (2 * NatureGeneration.Noise(x * .13f, z * .13f, seed + 431) - 1));
            return Smooth(0, reach, edge - settings.flatBorderCells);
        }

        // A broad clearing opens directly onto one approach. Larger parks have
        // a second clearing on the far side. Noise breaks up the grass margins.
        internal readonly struct Clearings
        {
            private readonly int size, seed;
            private readonly Vector2 first, second;

            public Clearings(int size, int seed)
            {
                this.size = size;
                this.seed = seed;
                var random = new System.Random(seed ^ 71821);
                var axis = new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left }[random.Next(4)];
                var across = new Vector2(axis.y, -axis.x);
                var middle = Vector2.one * (size * .5f);
                first = middle + axis * (size * .5f - 10) + across * random.Next(-3,4);
                second = middle - axis * (size * .21f) + across * (size * (random.Next(2) == 0 ? .21f : -.21f));
            }

            public float Distance(float x, float z)
            {
                var point = new Vector2(x, z);
                float distance = Vector2.Distance(point, first) - 6;
                if (size >= 50) distance = Mathf.Min(distance, Vector2.Distance(point, second) - 5);
                return distance + 2 * (NatureGeneration.Noise(x * .17f, z * .17f, seed + 723) - .5f);
            }

            // Include the one-node shoulder that the foundation planner grades.
            public float TerrainWeight(float x, float z) =>
                Smooth(-1, 3, Distance(x,z)) * Smooth(.5f, 3.5f, EntranceDistance(x,z,size));

            public bool Open(int x, int z) => EntranceDistance(x + .5f,z + .5f,size) <= .5f
                || Distance(x + .5f,z + .5f) < 1;
        }

        private readonly struct Landform
        {
            public readonly Vector2 centre;
            public readonly float radius;
            private readonly Vector2 along;
            private readonly bool ridge;

            public Landform(Vector2 centre, float radius, float angle, bool ridge)
            {
                this.centre = centre;
                this.radius = radius;
                this.ridge = ridge;
                along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            public float Offset(Vector2 point, float warp, float relief, UrbanParkDefinition settings)
            {
                var delta = point - centre;
                float u = Vector2.Dot(delta, along) / radius;
                float v = along.x * delta.y - along.y * delta.x;
                if (ridge)
                {
                    // A long curved scarp with one steep lip and a gentler back slope.
                    float across = v + radius * (.39f * u * u + .19f * warp);
                    float length = 1 - Smooth(.55f, 1.35f, Mathf.Abs(u));
                    float face = Smooth(-.56f,.56f,across);
                    float back = 1 - Smooth(.1f, 1, across / radius);
                    return relief * .63f * length * face * back;
                }
                float side = v * 1.35f / radius;
                float distance = Mathf.Sqrt(u*u + side*side) + .21f * warp;
                float cut = settings.borderHeight - settings.naturalWaterLevel + settings.pondDepth;
                return -cut * Mathf.Clamp01(relief / 4) * (1 - Smooth(.05f, 1.18f, distance));
            }
        }

        private static List<Landform> Features(MapGenerationOptions options, GridHeightField field, Clearings grass)
        {
            var settings = UrbanParkDefinition.Current;
            int size = options.width;
            int pairs = size / 22;
            var random = new System.Random(options.seed ^ 3417);
            var result = new List<Landform>();
            for (int i = 0; i < pairs * 2; i++)
            {
                bool ridge = i % 2 == 1;
                float span = ridge ? Mathf.Clamp(options.featureSize / field.CellSize * .65f, 6, size * .22f)
                    : Mathf.Clamp(size * settings.pondRadiusFraction, 4.5f, 8);
                float radius = span * (.84f + .32f * (float)random.NextDouble());
                // Prefer valleys for water and high ground for scarps, leaving
                // space between features and avoiding the building approaches.
                float best = float.NegativeInfinity;
                Vector2 centre = default;
                for (int j = 0; j < 80; j++)
                {
                    int x = random.Next(5, size - 4), z = random.Next(5, size - 4);
                    var candidate = new Vector2(x,z);
                    float gap = Mathf.Min(grass.Distance(x,z), EntranceDistance(x,z,size));
                    foreach (var other in result)
                        gap = Mathf.Min(gap, Vector2.Distance(candidate, other.centre) - other.radius);
                    float height = field.Node(x,z) / options.relief;
                    float score = Mathf.Min(1, gap / radius) + (ridge ? height : 1 - height) * .75f;
                    // Give the first scarp room to run before it reaches the city.
                    if (i == 1)
                    {
                        float margin = Mathf.Min(Mathf.Min(x,z), Mathf.Min(size-x,size-z));
                        score += .8f * Smooth(4, radius * 1.5f, margin);
                    }
                    if (score > best) { best = score; centre = candidate; }
                }
                result.Add(new Landform(centre, radius, (float)random.NextDouble() * 2 * Mathf.PI, ridge));
            }
            return result;
        }

        public static void Shape(GridHeightField field, MapGenerationOptions options)
        {
            if (!options.cityPark) return;
            var settings = UrbanParkDefinition.Current;
            var heights = field.Capture().heights;
            int size = options.width, seed = options.seed;
            var grass = new Clearings(size, seed);
            var features = options.relief > 0 ? Features(options, field, grass) : new List<Landform>();
            for (int z = 0; z <= size; z++)
            for (int x = 0; x <= size; x++)
            {
                int index = z * (size + 1) + x;
                float roughness = NatureGeneration.Noise(x*.16f,z*.16f,seed+641) - .5f;
                float warp = NatureGeneration.Noise(x*.22f,z*.22f,seed+971) * 2 - 1;
                // Centre the rolling terrain around street level so a slope can
                // lead either up to a ridge or down to the shared water table.
                float offset = .72f * (heights[index] - options.relief * .5f)
                    + options.relief * (.29f * roughness + .045f * warp);
                foreach (var feature in features)
                    offset += feature.Offset(new Vector2(x,z), warp, options.relief, settings);
                float weight = BorderBlend(x,z,size,size,seed) * grass.TerrainWeight(x,z);
                heights[index] = settings.borderHeight + weight * offset;
            }
            field.ImportHeights(heights);
        }

        public static void PrepareHabitat(SquareBuildGrid grid)
        {
            var grass = new Clearings(grid.Width, grid.Terrain.Seed);
            var habitat = grid.Habitat;
            habitat.ConfigureNaturalWater(true,grid.Origin.y + UrbanParkDefinition.Current.naturalWaterLevel);
            habitat.SeedBiomes(cell =>
            {
                bool shore = habitat.IsNaturalPond(cell) || habitat.IsNaturalPond(cell + Vector2Int.up)
                    || habitat.IsNaturalPond(cell + Vector2Int.down) || habitat.IsNaturalPond(cell + Vector2Int.left)
                    || habitat.IsNaturalPond(cell + Vector2Int.right);
                if (!shore && grass.Distance(cell.x + .5f,cell.y + .5f) < 1) return HabitatBiome.Grass;
                return Biome(cell.x, cell.y, grid.Terrain.Seed, shore);
            });
        }

        private static HabitatBiome Biome(float x,float z,int seed,bool shore)
        {
            if(shore){float value=NatureGeneration.Noise(x*.24f,z*.24f,seed+181);return value>.75f?HabitatBiome.Swamp:value>.45f?HabitatBiome.Sand:HabitatBiome.Dirt;}
            float broad=NatureGeneration.Noise(x*.12f,z*.12f,seed+601),detail=NatureGeneration.Noise(x*.23f,z*.23f,seed+317);
            if(broad>.7f)return HabitatBiome.Stone;
            if(broad<.3f)return HabitatBiome.Dirt;
            if(detail>.67f)return HabitatBiome.Thicket;
            if(detail<.22f&&broad>.55f)return HabitatBiome.Sand;
            return HabitatBiome.Grass;
        }

        public static NatureLayout Nature(MapGenerationOptions options, GridHeightField terrain)
        {
            var result = new NatureLayout();
            var settings = UrbanParkDefinition.Current;
            int size = options.width, seed = options.seed;
            var grass = new Clearings(size, terrain.Seed);
            var land = new List<Vector2Int>();
            var available = new HashSet<Vector2Int>();
            int band = settings.flatBorderCells;
            for (int z = band; z < size - band; z++)
            for (int x = band; x < size - band; x++)
            {
                var cell = new Vector2Int(x,z);
                if (grass.Open(x,z) || !terrain.Walkable(cell) || terrain.Sample(x+.5f,z+.5f) <= settings.naturalWaterLevel) continue;
                float stone = NatureGeneration.Noise(x*.17f,z*.17f,seed+97);
                if (NatureGeneration.Hash(x,z,seed+733) < .004f + .085f * Mathf.Max(0,stone-.52f))
                { result.Rocks.Add(cell); continue; }
                land.Add(cell);
                available.Add(cell);
            }

            // Grow each grove from a shuffled dry site, then leave a gap before
            // starting another family. Density changes the budget, not the seed.
            var random = new System.Random(seed ^ 24817);
            for (int i = land.Count - 1; i > 0; i--)
            {
                int slot = random.Next(i+1);
                (land[i], land[slot]) = (land[slot], land[i]);
            }
            int target = Mathf.RoundToInt(land.Count * settings.woodlandCoverage * options.forestDensity * .65f);
            var frontier = new List<Vector2Int>();
            int grove = random.Next(3);
            foreach (var centre in land)
            {
                if (result.Trees.Count >= target) break;
                if (!available.Remove(centre)) continue;
                int start = result.Trees.Count;
                int end = Mathf.Min(target, start + random.Next(5,16));
                frontier.Clear();
                frontier.Add(centre);
                while (frontier.Count > 0 && result.Trees.Count < end)
                {
                    int slot = random.Next(frontier.Count);
                    var cell = frontier[slot];
                    frontier[slot] = frontier[frontier.Count - 1];
                    frontier.RemoveAt(frontier.Count - 1);
                    result.Trees.Add(cell);
                    result.Groves.Add(cell, grove);
                    for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        var neighbour = cell + new Vector2Int(dx,dz);
                        if (available.Remove(neighbour)) frontier.Add(neighbour);
                    }
                }
                grove++;
            }
            return result;
        }
    }
}
